"""Двух-трёхэтажный дом: шатровая крыша, фасады со штукатуркой, слуховое окно. Запуск из корня: python Tools/ArtGeneration/lowrise.py

Крыша — один лист на каждую ориентацию дома. RoofTiler режет его по клеткам и повторяет середину: у дома длинной стороной к нам
столбцы, у стоящего торцом — ряды. Клетки земли и стены в игре одного масштаба, поэтому и глубина, и высота здесь 1:1."""
import hashlib
import math
import os
import random
from multiprocessing import Pool
import numpy as np
from PIL import Image, ImageFilter
import guard  # не даёт писать поверх нарисованного
import snow_marks as snow
from draw import Canvas, color
from styles import WALLPAPERS
from yard import CELL, ROOFS, WIDE, shade

# Скат поднимается на пиксель за два: рёбра и волны боковых скатов идут ровными ступеньками 2:1
SLOPE = 0.5
# Свес: сколько пустого места в крайних клетках, как у плоской крыши
SIDE, BACK, FRONT, BOARD = 13, 15, 22, 7
CAP = 4

# Клетки листов: начало, повторяемая середина и конец. Те же числа в RoofTiler
FRONT_COLUMNS, FRONT_ROWS = (16, 16, 15), 29
END_COLUMNS, END_ROWS = 31, (24, 10, 9)
# Дом от четырёх этажей на две клетки глубже, и боковые скаты у него длиннее на клетку
DEEP_COLUMNS, DEEP_ROWS = (17, 16, 16), 31
FACES = FRONT_FACE, BACK_FACE, LEFT_FACE, RIGHT_FACE = 0, 1, 2, 3
LIGHT = {FRONT_FACE: 1.0, BACK_FACE: 0.93, LEFT_FACE: 1.05, RIGHT_FACE: 0.86}


def noise(*key):
    # Не crc32: у соседних листов он даёт почти равные числа, и по скату идут косые полосы
    return int(hashlib.md5(repr(key).encode()).hexdigest()[:8], 16) / 0xffffffff


def faces(w, h):
    """Для каждого пикселя: скат, расстояние вдоль свеса и от свеса, оба в плане."""
    wide, deep = w * CELL - 2 * SIDE, h * CELL - BACK - (CELL - FRONT)
    ys, xs = np.mgrid[0:h * CELL, 0:w * CELL]
    x, up = xs - SIDE + 0.5, (h * CELL - CELL + FRONT) - ys - 0.5
    inside = (x > 0) & (x < wide) & (up > 0) & (up < deep)
    s = SLOPE
    depth = np.stack([up / (1 + s), (up - s * deep) / (1 - s), up - s * x, up - s * (wide - x)])
    # Настоящий скат тот, что из четырёх ниже всех, а значит, точка на нём дальше всех
    face = depth.argmax(0)
    d = depth.max(0)
    # Листы и фальцы начинаются с края клетки: на повторе середины шов приходится на них
    along = np.where(face < 2, xs + 0.5, d)
    climb = np.choose(face, [d, deep - d, x, wide - x])
    return inside, face, along, climb


def slate(face, u, t):
    """Волнистый шифер: волна 8 пикселей, лист шириной в метр, ряд через полтора."""
    wave = (0.955, 0.98, 1.005, 1.025, 1.025, 1.005, 0.98, 0.96)[int(u) % 8]
    # Нижний край листа идёт волной, ряды сдвинуты на пол-листа
    t += int(u) % 8 in (3, 4)
    row = int(t // 90)
    shifted = int((u + 32 * (row % 2)) // 64)
    column = shifted % 5 if face > 1 else shifted
    tone = noise("sheet", face, column, row)
    k = wave * (0.97 + 0.06 * tone)
    inside = t % 90
    if row and inside < 2:
        k *= 0.8
    elif row and inside < 4:
        k *= 1.05
    return "7d7b75", k


def iron(face, u, t):
    """Кровельное железо под суриком: стоячие фальцы через полметра, лежачие вразбежку."""
    strip = int(u // 32) % 10 if face > 1 else int(u // 32)
    k = 0.98 + 0.04 * noise("strip", face, strip)
    seam = u % 32
    if seam < 1:
        k *= 0.62
    elif seam < 3:
        k *= 1.17
    elif seam < 4:
        k *= 0.88
    else:
        shifted = (t + 60 * (strip % 2)) % 120
        # Лежачих фальцев мало, и они слабее стоячих: иначе боковой скат похож на кирпичную кладку
        is_joined = t > 8 and noise("joint", face, strip, int((t + 60 * (strip % 2)) // 120)) < 0.24
        if is_joined and shifted < 1.4:
            k *= 0.91
        elif is_joined and shifted < 2.8:
            k *= 1.035
        # Краска выгорела пятнами
        k *= 0.985 if noise("faded", face, strip, int((t + 60 * (strip % 2)) // 120)) < 0.3 else 1
    return "7b4e41", k


def hip_roof(name, w, h, cover):
    inside, face, along, climb = faces(w, h)
    # Стыки скатов накрыты коньком одной ширины, как бы ни сжимался скат
    label = Image.fromarray((face * 60 + 40).astype(np.uint8))
    size = (CAP + (2 if cover is iron else 0)) * 2 + 1
    is_cap = (np.array(label.filter(ImageFilter.MaxFilter(size))) != np.array(label.filter(ImageFilter.MinFilter(size)))) & inside
    near = np.array(label.filter(ImageFilter.MaxFilter(size + 22))) != np.array(label.filter(ImageFilter.MinFilter(size + 22)))
    ring = np.array(Image.fromarray((is_cap * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3))) == 0
    out = np.zeros((h * CELL, w * CELL, 4), np.uint8)
    base, _ = cover(0, 0, 0)
    cache = {}

    def paint(y, x, tone, k):
        key = tone, round(k, 2)
        if key not in cache:
            cache[key] = color(shade(*key))
        out[y, x] = cache[key]

    for y, x in zip(*np.where(inside)):
        f, u, t = int(face[y, x]), along[y, x], climb[y, x]
        if is_cap[y, x]:
            # Жесть гнутая: свет сверху и слева, другая сторона темнее
            is_lit, is_dark = not is_cap[y - 2, x] or not is_cap[y, x - 2], not is_cap[y + 3, x] or not is_cap[y, x + 3]
            paint(y, x, base, 0.55 if ring[y, x] else 1.32 if is_lit else 0.9 if is_dark else 1.16) if cover is iron else paint(y, x, base, 0.62 if ring[y, x] else 1.24 if is_lit else 0.92 if is_dark else 1.1)
            out[y, x, 3] = snow.UNDER if ring[y, x] and (not is_cap[y - 1, x] or is_cap[y, x - 1] and not is_cap[y, x + 1]) and not is_lit else snow.CREST
            continue
        tone, k = cover(f, u, t)
        if is_cap[y - 1, x] or is_cap[y - 2, x]:
            k *= 0.84
        # К свесу скат темнее: туда стекает грязь
        k *= LIGHT[f] * (0.93 + 0.07 * min(1, t / 300))
        if f != BACK_FACE and t < 3 or f == BACK_FACE and t < 5:
            k *= 1.12 if t > 1 else 0.6
        paint(y, x, tone, k)
        is_under = is_cap[y - 1, x] or is_cap[y - 2, x] or is_cap[y, x - 1] or is_cap[y, x - 2]
        out[y, x, 3] = snow.UNDER if is_under else (snow.KEPT_SHADED if near[y, x] else snow.SHADED) if f in (RIGHT_FACE, BACK_FACE) else snow.KEPT if near[y, x] else snow.FACING
    # Подшитый доской свес спереди и тёмный край по бокам
    front = h * CELL - CELL + FRONT
    for x in range(SIDE, w * CELL - SIDE):
        for i in range(BOARD):
            tone = "2f2925" if i in (0, BOARD - 1) or x in (SIDE, w * CELL - SIDE - 1) else ("7a6a55" if i == 1 else "685a48")
            out[front + i, x] = color(tone)
    for y in range(BACK, front):
        out[y, SIDE] = out[y, w * CELL - SIDE - 1] = color(shade(base, 0.5))
    out[BACK, SIDE:w * CELL - SIDE] = color(shade(base, 0.5))
    os.makedirs(f"{ROOFS}/hip", exist_ok=True)
    Image.fromarray(out).save(f"{ROOFS}/hip/{name}.png")


def roofs():
    sheets = [args for name, cover in (("slate", slate), ("iron", iron))
              for args in ((f"hip_{name}", sum(FRONT_COLUMNS), FRONT_ROWS, cover), (f"hip_{name}_end", END_COLUMNS, sum(END_ROWS), cover),
                           (f"hip_{name}_deep", sum(DEEP_COLUMNS), DEEP_ROWS, cover))]
    with Pool(len(sheets)) as pool:
        pool.starmap(hip_roof, sheets)


# ---------- Слуховое окно ----------

def dormer(name, cover):
    """Слуховое окно 1,1 м шириной с двускатной крышей. Конёк ровный и кончается там, где встречает скат, поэтому уходит вглубь на вдвое большее."""
    half, eave, peak, over = 36, 34, 62, 5
    cast = 10
    w, h = 2 * (half + over + cast) + 2, 3 * peak + 8
    c, middle, ground = Canvas(w, h), w / 2, h - 4
    base, _ = cover(0, 0, 0)

    def top(x):
        return peak - abs(x) * (peak - eave) / half

    for y in range(h):
        for px in range(w):
            x, up = px + 0.5 - middle, ground - y - 0.5
            high = top(x)
            if abs(x) <= half and 0 <= up < high - 1:
                # Дощатый передок, в нём решётка
                k = "3b2f27" if abs(x) > half - 1 or up < 1 else "75665a" if int(x + 100) % 12 else "5d5046"
                if abs(x) < 17 and 8 <= up < 35:
                    k = "2a2320" if abs(x) > 16 or up < 9 or up >= 34 else "8a7a69" if abs(x) > 13 or up < 12 or up >= 32 else "2b2725" if (int(up) - 12) % 5 > 2 else "7c6d5e"
                if up > high - 9:
                    k = "4d4138"
                c.dot(px, y, k)
                continue
            # Крыша окна чуть нависает над передком
            d = up - high + 4
            if abs(x) <= half + over and d >= 0 and high - 2 > SLOPE * d:
                t = half + over - abs(x)
                if abs(x) < 4:
                    k = shade(base, 1.12 if abs(x) < 3 else 0.62)
                elif d < 5:
                    k = "2f2925" if d < 1 else "7a6a55"
                elif t < 1 or high - 2 <= SLOPE * (d + 3.5):
                    k = shade(base, 0.55)
                else:
                    tone, k = cover(2, d + 0.2, t)
                    k = shade(tone, k * (1.05 if x < 0 else 0.86))
                c.dot(px, y, k)
                if d >= 9:
                    # Снег сполз с самой кромки
                    c.im.putpixel((px, y), c.im.getpixel((px, y))[:3] + (snow.CREST if abs(x) < 3 else snow.UNDER if 0 < x < 6 else snow.PLAIN if x < 0 else snow.SHADED,))
    # Жестяной фартук на шифере под передком и тень от него
    left, end = int(middle) - half - 1, int(middle) + half
    c.rect(left, ground - 3, end, ground - 3, "8a9092")
    c.rect(left, ground - 2, end, ground - 1, "5d6163")
    c.rect(left, ground, end, ground, "343332")
    c.rect(left + 1, ground + 1, end + 1, ground + 2, (0, 0, 0, 70))
    # Тень вправо, как у трубы: у низа шире, к вершине сходит на нет, край без уступов
    edge = 0
    for y in range(ground):
        right = max((x for x in range(w) if c.im.getpixel((x, y))[3]), default=0)
        edge = max(edge - 1, right + round(cast * (y + 1) / ground)) if right else 0
        for x in range(right + 1, edge + 1 if right else 0):
            c.dot(x, y, (0, 0, 0, 70))
    c.has_top = True
    os.makedirs(f"{ROOFS}/hip", exist_ok=True)
    c.im.save(f"{ROOFS}/hip/{name}.png")


# ---------- Ржавчина ----------

# Ржавчина рыжее и светлее крашеного железа, темна только в середине
DEEP, MIDDLE, EDGE = "6b3722", "7f4529", "91562f"


def rust(name, size, seed, is_side):
    """Ржавчина вдоль фальца, где стоит вода: рваная полоса, ниже потёки по скату и отдельные точки. Середина рисунка ложится на середину клетки:
    у ската к нам любой, у бокового через одну от края, тогда прямой край пятна совпадает с фальцем крыши."""
    rnd = random.Random(seed)
    w, h = (size, 32 + size // 2) if is_side else (32, size)
    c = Canvas(w, h)
    # Тело: сплошное неровное пятно у фальца. Из его нижнего края растут потёки, каждый тоньше к концу
    body = rnd.randint(15, 18) + size // 12
    widest, bend = rnd.uniform(8.5, 12), rnd.uniform(0, 6)
    flows = [(off, rnd.randint(body + 5, size - 2), wide) for off, wide in ((0, 3), (rnd.randint(3, 4), 2.4), (rnd.randint(6, 7), 2))][:3 if size > 45 else 2]
    drops = {(rnd.randint(2, body + 8), rnd.randint(12, 17)) for _ in range(4)}
    for y in range(h):
        for x in range(w):
            if is_side:
                fall = w - 1 - x
                # Расстояние от свеса, как в faces: 32 пикселя на лист, первые четыре заняты фальцем
                up = CELL / 2 - (CELL - FRONT) + h / 2 - y - 0.5
                d = up - SLOPE * (CELL / 2 - SIDE + x + 0.5 - w / 2)
                rise = (d - (SIDE / 2 + CELL / 4 - (CELL - FRONT)) // 32 * 32 - 4)
            else:
                fall, rise = y, 31.5 - x
            if rise < 0:
                continue
            tone = EDGE if (fall, int(rise)) in drops else None
            k = (fall + 0.5) / body
            if k < 1:
                wide = widest * math.sin(math.pi * min(1, 0.12 + k * 0.88)) ** 0.5 * (1 + 0.2 * math.sin(fall * 0.55 + bend)) + noise(name, fall // 2) * 2 - 1
                if rise < wide:
                    tone = DEEP if rise < wide * 0.45 and 0.15 < k < 0.85 else EDGE if rise > wide - 2 else MIDDLE
            for off, end, root in flows:
                if body * 0.6 <= fall <= end and tone is None:
                    thin = root + (1 - root) * (fall - body * 0.6) / (end - body * 0.6)
                    if off <= rise < off + max(1, thin):
                        tone = MIDDLE if fall < body + 3 else EDGE
            if tone:
                c.dot(x, y, tone)
    os.makedirs(f"{ROOFS}/hip", exist_ok=True)
    c.has_top = True
    c.im.save(f"{ROOFS}/hip/{name}.png")


def rusts():
    # Чётные для скатов по бокам, нечётные для ската к нам
    for i, size in enumerate((62, 50, 40, 66, 80, 34)):
        rust(f"roof_rust_{i}", size, i + 11, i % 2 == 0)


def moss(name, w, h, seed):
    """Мох и лишайник на шифере: подушки с рваным краем."""
    rnd = random.Random(seed)
    c = Canvas(w, h)
    lumps = [(rnd.uniform(0.25, 0.75), rnd.uniform(0.3, 0.7), rnd.uniform(0.14, 0.26)) for _ in range(4)]
    bends = [rnd.uniform(0, 6) for _ in range(3)]
    for y in range(h):
        for x in range(w):
            deep = max(1 - math.hypot((x / w - a), (y / h - b) * 1.25) / r for a, b, r in lumps)
            deep += 0.16 * math.sin(x * 0.7 + bends[1]) * math.sin(y * 0.9 + bends[2]) + 0.3 * (noise(name, x // 2, y // 2) - 0.5)
            if deep > 0.12:
                c.dot(x, y, "747a58" if deep > 0.62 else "656d4c" if deep > 0.36 else "5a6048" if noise(name, x, y) < 0.85 else "868060")
    c.has_top = True
    c.im.save(f"{ROOFS}/hip/{name}.png")


def streak(name, tongues, w, h, seed):
    """Потёк под трубой и слуховым окном. Вода бежит от фартука по впадинам волн, длиннее всего от его углов."""
    rnd = random.Random(seed)
    c = Canvas(w, h)
    # Сырая кромка вдоль всего фартука, у каждой волны своей высоты
    for x in range(w):
        for y in range(rnd.randint(5, 9) if x % 4 == 0 else 6):
            if noise(name, x // 4) * 5 + 4 > y:
                c.dot(x, y, (24, 26, 22, 40))
    for wave, length in tongues:
        for y in range(length):
            # К концу язык тоньше и бледнее
            left, right = wave * 8 + 2, wave * 8 + (6 if y < length * 0.6 else 5)
            for x in range(left + (y > length * 0.8), right):
                c.im.putpixel((x, y), (24, 26, 22, 52 if y < length * 0.4 else 38 if y < length * 0.75 else 24))
    c.has_top = True
    c.im.save(f"{ROOFS}/hip/{name}.png")


def wears():
    for i, w, h in (0, 44, 26), (1, 40, 22), (4, 30, 20), (5, 54, 24), (6, 26, 18), (7, 28, 20):
        moss(f"roof_moss_{i}", w, h, i + 41)
    streak("roof_moss_streak", ((0, 88), (1, 34), (4, 22), (6, 46), (8, 30), (9, 72)), 80, 92, 5)
    streak("roof_moss_streak_short", ((0, 26), (3, 14), (7, 20), (8, 38)), 72, 42, 6)


# ---------- Фасады ----------

HEIGHT, PLINTH, BELT = 192, 40, 10
WHITEWASH = "b3aea2", "9d988c", "6d685f"


def plastered(name, base):
    """Крашеная штукатурка, белёный поясок между этажами. Пятен и трещин нет: они выдают повтор."""
    w = CELL * WIDE
    rnd = random.Random(name)
    light, low = shade(base, 1.05), shade(base, 0.94)
    lower, upper = Canvas(w, HEIGHT), Canvas(w, HEIGHT)
    for c, end in ((lower, HEIGHT - PLINTH), (upper, HEIGHT)):
        c.rect(0, 0, w - 1, HEIGHT - 1, base)
        for _ in range(16):
            cx, cy, tone = rnd.randrange(w), rnd.randrange(20, end - 24), rnd.choice((light, low))
            for _ in range(rnd.randint(4, 9)):
                x, y = cx + rnd.randint(-14, 14), cy + rnd.randint(-6, 6)
                for i in range(rnd.randint(2, 6)):
                    c.dot((x + i) % w, y, tone)
    # Поясок стоит на границе этажей: сверху видна его полка, под ним тень
    upper.rect(0, HEIGHT - BELT, w - 1, HEIGHT - BELT, WHITEWASH[2])
    upper.rect(0, HEIGHT - BELT + 1, w - 1, HEIGHT - BELT + 3, "c4bfb3")
    upper.rect(0, HEIGHT - BELT + 4, w - 1, HEIGHT - 2, WHITEWASH[0])
    upper.rect(0, HEIGHT - 1, w - 1, HEIGHT - 1, WHITEWASH[2])
    for c in (lower, upper):
        c.rect(0, 0, w - 1, 4, shade(base, 0.8))
    top = HEIGHT - PLINTH
    # Над цоколем сыро: краска темнее
    level = 12
    for x in range(w):
        level += rnd.choice((-1, 0, 0, 1)) if x < w - 14 else (12 > level) - (12 < level)
        level = min(18, max(7, level))
        lower.rect(x, top - level, x, top - 1, shade(base, 0.91))
    lower.rect(0, top, w - 1, HEIGHT - 1, "6f6c67")
    lower.rect(0, top, w - 1, top + 2, "8b8780")
    lower.rect(0, top + 3, w - 1, top + 3, "4f4c48")
    level = 9
    for x in range(w):
        level += rnd.choice((-1, 0, 0, 0, 1)) if x < w - 6 else (9 > level) - (9 < level)
        level = min(10, max(6, level))
        lower.rect(x, HEIGHT - level, x, HEIGHT - 1, "615e59")
    for canvas, suffix in ((lower, ""), (upper, "_upper")):
        for i in range(WIDE):
            part = canvas.im.crop((i * CELL, 0, (i + 1) * CELL, HEIGHT)).convert("RGB")
            part.save(f"{WALLPAPERS}/{name}{suffix}_{i}.png")
            part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}{suffix}_lintel_{i}.png")


def facades():
    plastered("facade_plaster_yellow", "a08c5c")
    plastered("facade_plaster_pink", "9b7565")


if __name__ == "__main__":
    roofs()
    dormer("dormer_slate", slate)
    dormer("dormer_iron", iron)
    rusts()
    wears()
    facades()
