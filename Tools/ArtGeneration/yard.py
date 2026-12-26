"""Улица: крыльцо, козырьки, заборы и всё, что стоит во дворах, крыши других цветов и отделка фасадов.
Запуск из корня: python Tools/ArtGeneration/yard.py

Глубина каждого предмета указана в сантиметрах, верх считает top_px. Правила — в скилле takeroot-pixel-art."""
import colorsys
import glob
import math
import os
import random
from PIL import Image
import draw
from draw import SHADOW, Canvas, color, is_in_ellipse, solid, top_px
from worn import NAIL, OAK, OAK_HI, OAK_LINE, OAK_LOW, OAK_MID, Paint, boards, plank, plank_down, shade

draw.OUT = "Assets/Sprites/Outdoors/Yard"
ROOFS = "Assets/Sprites/tiles/Roof"
WALLPAPERS = "Assets/Sprites/tiles/Wallpapers"
CELL = 32
METAL_HI, METAL, METAL_LOW, METAL_LINE = "8a8588", "6b6669", "4f4b4e", "2f2b2d"
BRICK_TOP, BRICK_HI, BRICK, BRICK_LINE = "a07c6c", "8f6557", "7d5449", "4a302b"


def find(name):
    return Image.open(next(p for p in sorted(glob.glob("Assets/Sprites/**/*.png", recursive=True)) if os.path.basename(p) == name + ".png")).convert("RGBA")


def put(c, im, x, bottom):
    im = im.crop(im.getbbox())
    c.im.alpha_composite(im, (x, bottom + 1 - im.height))


def darken(c, x0, y0, x1, y1, k=0.72):
    """Тень на самом предмете: пиксели темнеют, а не заменяются полупрозрачными, иначе в доске будет дыра."""
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            r, g, b, a = c.im.getpixel((x, y))
            c.im.putpixel((x, y), (round(r * k), round(g * k), round(b * k), a))
    c.px = c.im.load()


def fill_holes(c, tone):
    """Закрывает прозрачные точки внутри предмета: в игре сквозь них видна трава."""
    w, h = c.im.size
    outside, stack = set(), [(x, y) for x in range(w) for y in range(h) if x in (0, w - 1) or y in (0, h - 1)]
    while stack:
        p = stack.pop()
        if p in outside or not (0 <= p[0] < w and 0 <= p[1] < h) or c.im.getpixel(p)[3] == 255:
            continue
        outside.add(p)
        stack += [(p[0] + 1, p[1]), (p[0] - 1, p[1]), (p[0], p[1] + 1), (p[0], p[1] - 1)]
    for x in range(w):
        for y in range(h):
            if c.im.getpixel((x, y))[3] < 255 and (x, y) not in outside:
                c.im.putpixel((x, y), color(tone))
    c.px = c.im.load()


# ---------- Крыши ----------

# Мох остаётся зелёным, меняется только цвет самой черепицы: оттенок, насыщенность, яркость
# Красная черепица художника на всю крышу слишком яркая, поэтому «brick» — она же, но приглушённая
ROOF_COLORS = {"brick": (10, 0.8, 0.82), "brown": (20, 0.6, 0.76), "graphite": (215, 0.18, 0.7), "green": (105, 0.36, 0.62), "blue": (208, 0.42, 0.72)}


def paint_roof(im, change):
    out = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a == 0 or 60 < h * 360 < 180:
                continue
            c = colorsys.hsv_to_rgb(change[0] / 360, s * change[1], v * change[2])
            out.putpixel((x, y), tuple(round(k * 255) for k in c) + (a,))
    return out


def soften(im, tiles, amount=0.4):
    """Большой скат не должен спорить с тем, что происходит на улице: черепица ближе к своему среднему цвету."""
    pixels = [p for p in (tiles[13].getpixel((x, y)) for x in range(CELL) for y in range(CELL)) if p[3] == 255]
    mean = [sum(p[i] for p in pixels) / len(pixels) for i in range(3)]
    out = im.copy()
    for x in range(im.width):
        for y in range(im.height):
            r, g, b, a = im.getpixel((x, y))
            h, s, _ = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a == 0 or 60 < h * 360 < 100 and s > 0.4:
                continue
            out.putpixel((x, y), tuple(round(v + (m - v) * amount) for v, m in zip((r, g, b), mean)) + (a,))
    return out


# У черепицы 8 на 16 пикселей: по столько штук на клетку
SHINGLE_W, SHINGLE_H = 8, 16
WORN_ROOFS = 6


def wear_roof(tile, level, rnd):
    """Часть черепиц выгорела, часть потемнела. level — от 1 до WORN_ROOFS."""
    out = tile.copy()
    for sy in range(0, CELL, SHINGLE_H):
        for sx in range(0, CELL, SHINGLE_W):
            if rnd.random() > 0.12 + level * 0.1:
                continue
            tone = rnd.choice((0.86, 0.91, 0.95, 1.05))
            for y in range(sy, sy + SHINGLE_H):
                for x in range(sx, sx + SHINGLE_W):
                    r, g, b, a = out.getpixel((x, y))
                    k = tone
                    out.putpixel((x, y), (min(255, round(r * k)), min(255, round(g * k)), min(255, round(b * k)), a))
    return out


def roofs():
    for name, change in ROOF_COLORS.items():
        tiles = [paint_roof(Image.open(f"{ROOFS}/red_roof_{i}.png").convert("RGBA"), change) for i in range(1, 21)]
        os.makedirs(f"{ROOFS}/{name}", exist_ok=True)
        # После двадцати кусков художника — поношенный ближний скат и дальний
        rnd = random.Random(name)
        worn = [wear_roof(tiles[source - 1], level, rnd) for source in (14, 6) for level in range(1, WORN_ROOFS + 1)]
        for i, tile in enumerate(tiles + worn, 1):
            soften(tile, tiles).save(f"{ROOFS}/{name}/{name}_roof_{i}.png")
        canopy(f"canopy_{name}", tiles)


def canopy(name, tiles):
    """Козырёк на двух столбах. Вынос 70 см: столбы стоят на столько же ближе к нам, чем стена."""
    rnd = random.Random(name)
    reach = top_px(70)
    w = 5 * CELL
    # Стена касается земли на строке ground, столбы — на reach ниже
    ground = 176
    c = Canvas(w, ground + reach + 4)
    for x, side in ((17, 1), (w - 26, -1)):
        c.rect(x - 2, ground + reach - 2, x + 11, ground + reach + 2, SHADOW)
        plank_down(c, x, 46, 9, ground + reach - 46, rnd, is_front=True, nails=False, crack=1)
        c.rect(x + 2, 52, x + 2, ground + reach - 12, OAK_HI)
        plank(c, x - 2, ground + reach - 9, 13, 9, rnd, is_front=True, nails=False)
        # Подкос под балкой
        for i in range(13):
            sx = x + 9 + i if side > 0 else x - 1 - i
            c.rect(sx, 63 - i, sx, 66 - i, OAK)
            c.dot(sx, 62 - i, OAK_HI)
            c.dot(sx, 67 - i, OAK_LINE)
    plank(c, 13, 42, w - 26, 11, rnd, is_front=True)
    c.rect(16, 42, w - 17, 44, OAK_LINE)
    # Под коньком и у свеса черепица художника со мхом
    for i, (upper, lower) in enumerate(((13, 17), (15, 18), (14, 19), (14, 18), (16, 20))):
        c.im.alpha_composite(tiles[upper - 1], (i * CELL, 0))
        c.im.alpha_composite(tiles[lower - 1], (i * CELL, CELL))
    # Примыкание к стене: жестяной фартук с потёками
    for x in range(12, w - 12):
        c.rect(x, 0, x, 1 + (x // 9 % 3 == 0), METAL_LOW)
        c.dot(x, 0, METAL_LINE)
    c.has_top = True
    c.save(name)


# ---------- Фасады ----------

# Через сколько клеток повторяется рисунок фасада и забора
WIDE = 8


def facade(name, base, draw_wall, dirt):
    """Как обои: 180 строк между верхом стены и землёй, рисунок повторяется через WIDE клеток.
    Внизу цоколь из камней разного тона, над ним стена грязнее."""
    rnd = random.Random(name)
    w = CELL * WIDE
    c = Canvas(w, 180)
    c.rect(0, 0, w - 1, 179, base)
    draw_wall(c, rnd, w)
    level = [0] * w
    height = 9
    for x in range(w):
        # К краям куска высота возвращается, чтобы повтор не был виден
        height += rnd.choice((-1, 0, 0, 1)) if x < w - 12 else (9 > height) - (9 < height)
        height = min(16, max(4, height))
        level[x] = height
    for x in range(w):
        for y in range(158 - level[x], 158):
            c.dot(x, y, shade("%02x%02x%02x" % c.im.getpixel((x, y))[:3], dirt if y < 158 - level[x] // 2 else dirt - 0.06))
    for row in range(2):
        y, x = 158 + row * 11, -rnd.randint(4, 20)
        widths = []
        while sum(widths) < w - 20:
            widths.append(rnd.randint(18, 34))
        widths[-1] += w - sum(widths)
        for width in widths:
            tone = rnd.choice(("6e6762", "726b66", "68625d", "766f6a"))
            for i in range(width):
                for j in range(11):
                    k = "4f4a47" if j == 10 or i == width - 1 else shade(tone, 1.1) if j == 0 else tone
                    c.dot((x + i) % w, y + j, k)
            if rnd.random() < 0.4:
                for j in range(4):
                    c.dot((x + width // 2 + j // 2) % w, y + 2 + j, "5b5551")
            x += width
    os.makedirs(WALLPAPERS, exist_ok=True)
    for i in range(WIDE):
        part = c.im.crop((i * CELL, 0, (i + 1) * CELL, 180)).convert("RGB")
        part.save(f"{WALLPAPERS}/{name}_{i}.png")
        part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel_{i}.png")


def plaster(light, dark):
    """Штукатурка спокойная: короткие следы тёрки кучками, без пятен и трещин — они выдают повтор."""
    def draw_wall(c, rnd, w):
        for _ in range(16):
            cx, cy, tone = rnd.randrange(w), rnd.randrange(8, 148), rnd.choice((light, dark))
            for _ in range(rnd.randint(4, 9)):
                x, y = cx + rnd.randint(-14, 14), cy + rnd.randint(-6, 6)
                for i in range(rnd.randint(2, 6)):
                    c.dot((x + i) % w, y, tone)

    return draw_wall


def siding(light, low, line):
    """Обшивка: доски по 10 px со стыками вразбежку, одна потемнела, одна отошла."""
    def draw_wall(c, rnd, w):
        base = c.im.getpixel((0, 0))[:3]
        joint = 0
        for row, y in enumerate(range(0, 158, 10)):
            tone = rnd.choice((1, 1, 0.97, 1.02, 0.93))
            c.rect(0, y, w - 1, y + 8, shade("%02x%02x%02x" % base, tone))
            c.rect(0, y, w - 1, y, light)
            c.rect(0, y + 8, w - 1, y + 8, low)
            c.rect(0, y + 9, w - 1, y + 9, line)
            joint = (joint + rnd.randint(34, 90)) % w
            c.rect(joint, y + 1, joint, y + 8, line)
            for nail in (joint - 3, joint + 3):
                c.dot(nail % w, y + 4, low)
            if rnd.random() < 0.3:
                x = rnd.randrange(w)
                for i in range(rnd.randint(8, 20)):
                    c.dot((x + i) % w, y + 9, low)
                    c.dot((x + i) % w, y + 10, line)

    return draw_wall


def vertical_boards(tones, line):
    def draw_wall(c, rnd, w):
        x = 0
        for width in (13, 16, 15, 17, 14, 18, 12, 23, 16, 14, 19, 13, 15, 17, 12, 22):
            tone = rnd.choice(tones)
            joint = rnd.randrange(30, 130)
            for part, (y0, y1) in enumerate(((0, joint), (joint + 1, 157))):
                k = shade(tone, 1 if part == 0 else rnd.choice((0.95, 1.04)))
                c.rect(x, y0, x + width - 1, y1, k)
                c.rect(x, y0, x, y1, shade(k, 1.09))
                for nail in (x + 3, x + width - 4):
                    c.dot(nail, joint - 3 if part == 0 else joint + 4, line)
                if rnd.random() < 0.6:
                    gy = rnd.randrange(y0 + 4, max(y0 + 5, y1 - 26))
                    gx = x + rnd.randrange(4, width - 4)
                    c.rect(gx, gy, gx, gy + rnd.randint(10, 22), shade(k, 0.88))
            c.rect(x, joint, x + width - 1, joint, line)
            c.rect(x + width - 1, 0, x + width - 1, 157, line)
            if rnd.random() < 0.4:
                ky = rnd.randrange(20, 140)
                c.rect(x + 5, ky - 1, x + 7, ky + 2, shade(tone, 0.84), 1)
                c.rect(x + 5, ky, x + 7, ky + 1, shade(tone, 0.7))
            x += width

    return draw_wall


def facades():
    facade("facade_cream", "a39379", plaster("aa9a7f", "9b8b72"), 0.93)
    facade("facade_white", "aeaaa3", siding("bbb7b0", "a19d96", "87837d"), 0.93)
    facade("facade_ochre", "988058", plaster("9f875f", "907953"), 0.93)
    facade("facade_wood", "735546", vertical_boards(("775a48", "735546", "7a5c49", "6f5344"), "4c392d"), 0.92)
    facade("facade_grey", "828079", plaster("8a8881", "7a7872"), 0.93)


# ---------- Крыльцо ----------

def porch():
    """Дощатая площадка глубиной 100 см и ступенька глубиной 28 см, высота каждой 14 см. Доски как у ящика big_box."""
    rnd = random.Random(8)
    deep, step, riser = top_px(100), top_px(28), 10
    c = Canvas(4 * CELL, deep + step + riser * 2 + 4)
    front = deep + riser
    c.rect(16, front + 2, 113, front + step + riser + 3, SHADOW)
    c.rect(20, front, 107, front + step + riser - 1, OAK_LINE)
    boards(c, 17, front + 1, 94, (8, 8), rnd, joints=False)
    plank(c, 18, front + 1 + step, 92, riser, rnd, is_front=True)
    c.rect(17, front + 1, 110, front + 3, OAK)
    c.rect(2, deep - 2, 125, front, OAK_LINE)
    deck(c, 0, rnd)
    plank(c, 1, deep, 126, riser, rnd, is_front=True)
    fill_holes(c, OAK_LINE)
    c.has_top = True
    c.save("porch")

    # То же крыльцо со двора: ступенька за площадкой, её перед не виден
    rnd = random.Random(12)
    c = Canvas(4 * CELL, deep + step)
    boards(c, 17, 0, 94, (8, 8), rnd, joints=False, tone=0.78)
    c.rect(17, step - 2, 110, step - 1, OAK_LINE)
    deck(c, step, rnd)
    fill_holes(c, OAK_LINE)
    c.has_top = True
    c.save("porch_back")


def deck(c, y, rnd):
    boards(c, 0, y, 4 * CELL, (10, 9, 11, 8, 10, 8), rnd)
    # Доска с проломом
    for i, reach in enumerate((5, 8, 9, 7, 4)):
        c.rect(103 - reach // 2, y + 31 + i, 103 + reach // 2, y + 31 + i, OAK_LINE)
    c.rect(100, y + 30, 104, y + 30, OAK)
    # Половик у двери: плетёный, с бахромой по бокам
    top = y + 12 if y else y + 5
    darken(c, 41, top + 2, 88, top + 21)
    for row in range(19):
        tone = ("7a4f45", "8a5f4a", "7a4f45", "5f4a3c")[row // 3 % 4]
        shift = (0, 0, 1, 0, -1)[row // 4 % 5]
        for x in range(42 + shift, 87 + shift):
            c.dot(x, top + row, shade(tone, 0.9) if (x + row) % 4 == 0 else tone)
        if row % 2:
            for x in (39 + shift, 40 + shift, 41 + shift, 87 + shift, 88 + shift):
                c.dot(x, top + row, "a08a5c")
    c.rect(42, top + 18, 86, top + 18, "4a352c")


def lantern():
    """Уличный фонарь у двери: кронштейн, круглый колпак, стакан. Металл — как у фонарного столба."""
    metal_hi, metal, line = "54595c", "3a3e46", "212227"
    for is_glow in (False, True):
        c = Canvas(16, 30)
        c.rect(7, 1, 8, 7, line)
        c.rect(5, 0, 10, 2, line)
        c.rect(6, 1, 9, 1, metal_hi)
        solid(c, lambda x, y: is_in_ellipse(x, y, 8, 9, 7, 4), line, lambda x, y: metal_hi if x < 8 and y < 9 else metal)
        for y in range(12, 24):
            inset = 3 + (y - 12) // 5
            c.rect(inset, y, 15 - inset, y, line)
            c.rect(inset + 1, y, 14 - inset, y, "8a8466" if y < 18 else "766f56")
        c.rect(5, 13, 5, 19, "b0a988")
        c.rect(7, 15, 8, 18, "5b5441")
        c.rect(5, 24, 10, 25, line)
        c.rect(6, 24, 9, 24, metal)
        c.has_top = True
        if is_glow:
            glow = Canvas(16, 30)
            for y in range(12, 24):
                inset = 3 + (y - 12) // 5
                for x in range(inset + 1, 15 - inset):
                    d = abs(x - 7.5) + abs(y - 17) / 2
                    glow.dot(x, y, "fff8e0" if d < 2.5 else "fff0c0" if d < 4.5 else "f0d49a")
            glow.save("porch_lamp_glow", flat="свечение")
        else:
            c.save("porch_lamp")


FONT = {"0": ("111", "101", "101", "101", "111"), "1": ("010", "110", "010", "010", "111"), "2": ("111", "001", "111", "100", "111"),
        "3": ("111", "001", "111", "001", "111"), "4": ("101", "101", "111", "001", "001"), "5": ("111", "100", "111", "001", "111"),
        "6": ("111", "100", "111", "101", "111"), "7": ("111", "001", "010", "010", "010"), "8": ("111", "101", "111", "101", "111"),
        "9": ("111", "101", "111", "001", "111")}


def numbers():
    for number in range(1, 20, 2):
        text = str(number)
        c = Canvas(24, 18)
        c.framed(0, 0, 23, 16, "3f5670", "23303f")
        c.rect(1, 1, 22, 1, "6b829b")
        x = 12 - len(text) * 4 + 1
        for digit in text:
            for row, line in enumerate(FONT[digit]):
                for i, bit in enumerate(line):
                    if bit == "1":
                        c.rect(x + i * 2, 4 + row * 2, x + i * 2 + 1, 5 + row * 2, "cbc1ba")
            x += 8
        c.save(f"house_number_{number}", flat="жестяная табличка на стене, толщиной меньше сантиметра")


# ---------- Заборы ----------

# Светлый и основной тон краски, волокна, контур. Облезлая краска открывает серое дерево
FENCES = {"white": Paint("b8b0a6", "a69e95", "8d857d", "5a534e"), "wood": Paint(OAK_HI, "7a5633", OAK_MID, OAK_LINE), "green": Paint("6b7a58", "596a4a", "49573d", "2b3423")}
BARE = {"white": "85766a", "wood": "8a735a", "green": "7a6248"}


def fences():
    """Штакетник высотой 90 см, рисунок на WIDE клеток: доски разной ширины и высоты, одной нет, одна сломана.
    Вглубь участка вместо забора растут кусты: с торца штакетник похож на верёвку."""
    height, w = 52, CELL * WIDE
    grass = [find(n) for n in ("grass_big_4", "grass_big_6")]
    for name, paint in FENCES.items():
        rnd = random.Random(name + "1")
        c = Canvas(w, height + 3)
        c.rect(0, height - 1, w - 1, height + 2, SHADOW)
        for y in (15, 35):
            c.rect(0, y, w - 1, y + 5, paint.line)
            c.rect(0, y + 1, w - 1, y + 4, paint.grain)
            c.rect(0, y + 1, w - 1, y + 1, paint.base)
        x, missing, broken = 2, rnd.randrange(3, 8), rnd.randrange(10, 16)
        widths = [12, 10, 11, 12, 11, 10, 12, 11, 11] * 2
        rnd.shuffle(widths)
        for i, width in enumerate(widths):
            if i == missing:
                c.rect(x + 2, 17, x + 3, 18, NAIL)
                c.rect(x + 7, 37, x + 8, 38, NAIL)
            else:
                picket(c, x, rnd.randint(0, 3) + (14 if i == broken else 0), width, height, rnd, paint, BARE[name], i == broken)
            x += width + 3
        # Трава у досок разной высоты, местами её нет
        x = 0
        while x < w:
            if rnd.random() < 0.7:
                for i in range(rnd.randint(4, 12)):
                    blade = rnd.randint(2, 6)
                    c.rect((x + i) % w, height - blade, (x + i) % w, height - 1, rnd.choice(("5b6f34", "4d6129", "68832e")))
            x += rnd.randint(9, 22)
        c.has_top = True
        for i in range(WIDE):
            part = Canvas(CELL, height + 3)
            part.im.paste(c.im.crop((i * CELL, 0, (i + 1) * CELL, height + 3)), (0, 0))
            part.has_top = True
            part.save(f"fence_{name}_{i}")

        # Столб с двускатной шапкой
        rnd = random.Random(name)
        c = Canvas(16, height + 12)
        c.rect(1, height + 7, 14, height + 11, SHADOW)
        plank_down(c, 2, 6, 11, height + 3, rnd, paint=paint, is_front=True, nails=False, crack=1)
        c.rect(4, 10, 4, height + 2, paint.light)
        for i in range(7):
            c.rect(1 + max(0, 3 - i), i, 13 - max(0, 3 - i), i, paint.line)
            if 0 < i < 6:
                c.rect(2 + max(0, 3 - i), i, 12 - max(0, 3 - i), i, paint.light if i < 4 else paint.base)
        put(c, grass[len(name) % 2].crop((0, 14, 12, 33)), 3, height + 9)
        c.has_top = True
        c.save(f"fence_{name}_post")


def picket(c, x, y, w, end, rnd, paint, bare, is_broken):
    tone = rnd.choice((1, 0.95, 1.04))
    light, base, grain, line = (shade(k, tone) for k in (paint.light, paint.base, paint.grain, paint.line))
    cut = rnd.choice(("round", "point", "slant"))
    for i in range(w):
        d = min(i, w - 1 - i)
        drop = {"round": max(0, 3 - d), "point": max(0, w // 2 - d) * 2 // 3, "slant": i // 3}[cut]
        drop = (i * 5 + 3) % 7 if is_broken else drop
        for row in range(y + drop, end):
            is_edge = i in (0, w - 1) or row == y + drop
            k = line if is_edge else light if i == 1 or row < y + drop + 3 else grain if i == w - 2 else base
            # Краска слезла у земли
            if not is_edge and row > end - 5 - (i * 7 + x) % 6:
                k = bare
            c.dot(x + i, row, k)
    for ny in (17, 37):
        if ny > y + 6:
            c.rect(x + w // 2 - 1, ny, x + w // 2, ny + 1, NAIL)
    if rnd.random() < 0.6:
        gx, gy = x + rnd.randint(3, w - 4), rnd.randint(20, 28)
        c.rect(gx, gy, gx, gy + rnd.randint(5, 14), grain)


# ---------- Двор ----------

def mailbox():
    """Почтовый ящик с выпуклой крышкой глубиной 38 см на деревянном столбе."""
    rnd = random.Random(3)
    c = Canvas(CELL, 72)
    c.rect(9, 66, 24, 70, SHADOW)
    plank_down(c, 12, 34, 9, 35, rnd, is_front=True, nails=False, crack=1)
    put(c, find("grass_big_6").crop((0, 12, 12, 33)), 16, 69)
    line, tones = "26343f", ("7c93a1", "6a8292", "587080", "4a606f")
    top = 4 + top_px(38)
    # Крышка — лежащий полуцилиндр: спереди дуга, сверху спина
    for y in range(3, top + 20):
        inset = max(0, 3 - (y - 3))
        c.rect(5 + inset, y, 26 - inset, y, line)
        if y > 3:
            c.rect(6 + inset, y, 25 - inset, y, tones[0] if y < 9 else tones[1] if y < top - 2 else tones[2] if y < top else tones[3])
    c.rect(8, 5, 20, 5, "93a8b4")
    for i in range(20):
        c.dot(6 + i, top - (3 if 5 < i < 14 else 2 if 2 < i < 17 else 1), line)
    c.rect(9, top + 5, 22, top + 7, line)
    c.rect(9, top + 4, 22, top + 4, "8ba3b2")
    # Письмо, которое никто не забрал
    c.rect(12, top + 2, 19, top + 6, "cbc1ba")
    c.rect(12, top + 2, 19, top + 2, "998e8a")
    for x, y, w in ((7, 16, 3), (21, 13, 2), (8, 11, 2)):
        c.rect(x, top + y, x + w, top + y + 1, "69514a")
    c.rect(27, 15, 28, 28, line)
    c.rect(27, 14, 31, 19, "5b2a24")
    c.rect(28, 15, 30, 17, "8c453a")
    c.has_top = True
    c.save("mailbox")


def bench():
    """Скамейка со спинкой, сиденье глубиной 45 см: чугунные ножки, доски разной длины."""
    rnd = random.Random(21)
    c = Canvas(3 * CELL, 74)
    seat = top_px(45)
    c.rect(5, 54, 91, 73, SHADOW)
    for x in (10, 80):
        c.framed(x, 3, x + 5, 30 + seat, METAL_LOW, METAL_LINE)
        c.framed(x, 30 + seat, x + 5, 69, METAL_LOW, METAL_LINE)
        c.framed(x - 2, 68, x + 7, 71, METAL_LOW, METAL_LINE)
        c.rect(x + 1, 58, x + 1, 67, METAL)
    plank(c, 2, 1, 90, 10, rnd, is_front=True)
    plank(c, 4, 13, 90, 10, rnd, is_front=True)
    c.rect(4, 27, 91, 27 + seat, OAK_LINE)
    for y, x, w in ((26, 3, 91), (34, 2, 89), (42, 4, 90)):
        plank(c, x, y, w, 8, rnd)
    plank(c, 3, 50, 90, 6, rnd, is_front=True, nails=False)
    c.has_top = True
    c.save("bench")


def barrel():
    """Дубовая бочка для дождевой воды: клёпки, у краёв уже и темнее, железные обручи, бока выпуклые."""
    rnd = random.Random(6)
    c = Canvas(2 * CELL, 74)
    cx, low, high = 31, 61, 14
    solid(c, lambda x, y: is_in_ellipse(x, y, 35, 63, 22, 10), SHADOW, lambda x, y: SHADOW)
    tones = [rnd.choice((0.93, 1, 1.05)) for _ in range(12)]

    def half(y):
        return 17 + 3.4 * math.sin(math.pi * min(1, max(0, (y - high) / (low - high))))

    for x in range(64):
        for y in range(high, 74):
            # Строка бочки, которой принадлежит точка: горизонтали прогнуты вниз
            u = (x + 0.5 - cx) / half(min(y, low))
            if abs(u) > 1:
                continue
            row = y - 8.5 * math.sqrt(1 - u * u)
            if not high <= row <= low:
                continue
            angle = math.asin(u) / math.pi + 0.5
            stave = angle * 9
            k = shade(OAK_HI, tones[int(stave)] * (0.62 if u < -0.85 else 0.85 if u < -0.6 else 1 if u < 0 else 0.86 if u < 0.4 else 0.7 if u < 0.75 else 0.54))
            if stave % 1 < 0.1 or abs(u) > 0.955 or row > low - 1.2:
                k = OAK_LINE
            for hoop in (high + 7, high + 23, high + 39):
                if hoop <= row < hoop + 4:
                    k = "262321" if row >= hoop + 3 or abs(u) > 0.93 else "6d7275" if -0.65 < u < -0.2 else "4a4e52" if u < 0.4 else "383b3f"
            c.dot(x, y, k)
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, high, 17.5, 8.5), OAK_LINE, lambda x, y: OAK_HI)
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, high + 0.5, 14.5, 6.5), OAK_LINE, lambda x, y: "2f4048" if y < high - 2 else "3f5660")
    c.path([(22, 17), (27, 19), (34, 19)], "6f8a92")
    c.path([(37, 13), (40, 14)], "5b7680")
    c.rect(26, 13, 28, 14, "8a7a35")
    c.dot(29, 13, "a5934a")
    fill_holes(c, OAK_LINE)
    c.has_top = True
    c.save("barrel")


def woodpile():
    """Поленница между двух кольев: торцы разные, часть поленьев колотые, сверху дощатый навес глубиной 40 см."""
    rnd = random.Random(14)
    c = Canvas(3 * CELL, 74)
    deep = top_px(40)
    c.rect(4, 62, 93, 72, SHADOW)
    c.rect(8, 10 + deep, 87, 68, "1f150d")
    # Навес из досок: поленья под ним не видны сверху
    y = 0
    for size in (8, 7, 8):
        plank(c, 1, y, 94, size, rnd)
        y += size
    plank(c, 0, y - 1, 95, 6, rnd, is_front=True)
    darken(c, 8, y + 5, 87, y + 8)
    y = 65
    while y > 14 + deep:
        x = rnd.randint(10, 13)
        while x < 88:
            r = rnd.choice((5, 5.5, 6, 6, 6.5))
            if x + 2 * r > 89:
                break
            log_end(c, x + r - 1, y - rnd.randint(0, 2), r, rnd)
            x += round(2 * r)
        y -= 8
    for sx in (3, 86):
        plank_down(c, sx, deep + 5, 7, 67 - deep, rnd, is_front=True, nails=False)
    fill_holes(c, "1f150d")
    c.has_top = True
    c.save("woodpile")


def log_end(c, cx, cy, r, rnd):
    face = shade("a87f50", rnd.choice((0.85, 0.95, 1, 1.08)))
    ring, bark = shade(face, 0.78), OAK_LOW
    if rnd.random() < 0.35:
        # Колотое: клин корой вниз или вбок
        turn = rnd.uniform(0, 2 * math.pi)
        nx, ny = math.cos(turn), math.sin(turn)
        solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, r + 1, r + 1) and (x + 0.5 - cx) * nx + (y + 0.5 - cy) * ny < r * 0.25, OAK_LINE,
              lambda x, y: face)
        return
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, r, r), bark, lambda x, y: face)
    if r >= 5:
        for i in range(24):
            a = i / 24 * 2 * math.pi
            if rnd.random() < 0.7:
                c.dot(int(cx + math.cos(a) * r * 0.5), int(cy + math.sin(a) * r * 0.5), ring)
    a = rnd.uniform(0, 2 * math.pi)
    for i in range(int(r) - 1):
        c.dot(int(cx + math.cos(a) * i), int(cy + math.sin(a) * i), bark)


def dog_house():
    """Конура глубиной 75 см: дощатая крыша с облезлой краской, под ней перед с лазом. Миска рядом на земле."""
    rnd = random.Random(31)
    c = Canvas(3 * CELL, 92)
    c.rect(8, 60, 78, 91, SHADOW)
    c.rect(9, 42, 70, 87, OAK_LINE)
    for i, w in enumerate((11, 12, 10, 12, 11, 8)):
        plank_down(c, 8 + sum((11, 12, 10, 12, 11, 8)[:i]), 40, w, 48, rnd, is_front=True, nails=False)
    solid(c, lambda x, y: is_in_ellipse(x, y, 40, 67, 14, 14) or 26 <= x < 54 and 67 <= y < 88, OAK_LINE, lambda x, y: "1c130d")
    # Подстилка
    for x in range(28, 52):
        c.rect(x, 86 - (0, 1, 2, 2, 1, 0, 1, 3, 3, 2, 0)[x % 11], x, 87, "76604c" if x % 5 else "5f4c3a")
    paint = Paint("80493f", "6b3a32", "542c27", "331b18")
    c.rect(4, 2, 75, 44, paint.line)
    y = 0
    for i, h in enumerate((9, 8, 9, 8, 8)):
        joint = (0, 41, 0, 27, 52)[i]
        for x, w in ((2, joint), (2 + joint, 76 - joint)) if joint else ((2, 76),):
            plank(c, x + i % 2, y, w - i % 2, h, rnd, paint=paint)
        y += h
    plank(c, 3, 42, 75, 6, rnd, paint=paint, is_front=True, nails=False)
    plank(c, 30, 47, 21, 7, rnd, nails=False, crack=0)
    c.rect(35, 50, 45, 50, OAK)
    solid(c, lambda x, y: is_in_ellipse(x, y, 87, 88, 7, 3), SHADOW, lambda x, y: SHADOW)
    c.cylinder(86, 88, 14, 3, METAL_LOW, METAL, METAL_HI, METAL_LINE)
    solid(c, lambda x, y: is_in_ellipse(x, y, 86, 82.5, 5, 2), "2f4048", lambda x, y: "3f5660")
    c.save("dog_house")


def clothesline():
    """Верёвки между столбами с перекладиной, сверху видна её глубина. Бельё висит неровно: простыня, рубашка, штаны, полотенце."""
    rnd = random.Random(9)
    c = Canvas(5 * CELL, 122)
    for x in (6, 146):
        c.rect(x - 2, 116, x + 11, 121, SHADOW)
        plank_down(c, x, 6, 8, 113, rnd, is_front=True, nails=False, crack=1)
        plank_down(c, x - 1, 0, 10, 15, rnd, nails=False)
        c.rect(x - 1, 15, x + 8, 16, OAK_LINE)

    def rope(x):
        return round(9 + 6 * (1 - ((x - 79.5) / 68) ** 2))

    for x in range(15, 146):
        c.dot(x, rope(x) - 6, "8a8178")
        c.dot(x, rope(x), "a89e92")

    def cloth(x0, w, h, tones, line, cut=lambda i, j: True, slack=1):
        fill, light, dark = tones
        folds = []
        while len(folds) < w:
            folds += [light] * rnd.randint(1, 3) + [fill] * rnd.randint(3, 7) + [dark] * rnd.randint(1, 3)
        for i in range(w):
            y0 = rope(x0 + i)
            end = h + (1 if folds[i] == light else 0) + round(slack * math.sin(i / w * 5))
            for j in range(end + 1):
                if not cut(i, j):
                    continue
                is_edge = not (cut(i - 1, j) and cut(i + 1, j)) or i in (0, w - 1) or j == end or not cut(i, j + 1)
                c.dot(x0 + i, y0 + j, line if is_edge else light if j < 2 else folds[i])
        shadow(x0 + 3, x0 + w)

    def shadow(x0, x1):
        c.rect(x0, 114, x1, 116, SHADOW, 1)

    # Рукава свисают наискось, вырез посередине
    def shirt(i, j):
        side = min(i, 31 - i)
        return side >= 7 and j >= (3 if side >= 12 else 0) or side < 7 and (7 - side) <= j <= 20 - side // 2

    def trousers(i, j):
        return j < 12 or not 8 <= i <= 10 + (j > 30)

    cloth(20, 36, 64, ("b1a99f", "beb6ac", "98908a"), "5d5550", slack=2)
    cloth(60, 32, 40, ("6f7d86", "7f8d95", "5c6971"), "333c42", shirt)
    cloth(96, 19, 47, ("6a5a4c", "786857", "57493d"), "322821", trousers, 0)
    cloth(119, 22, 34, ("8c5f4c", "9a6d58", "764d3d"), "452b22")
    c.rect(120, rope(125) + 26, 139, rope(125) + 27, "b5a38a")
    for x in (24, 50, 69, 82, 98, 111, 122, 137):
        c.rect(x, rope(x) - 2, x + 1, rope(x) + 3, "a87f50")
        c.dot(x + 1, rope(x) + 3, OAK)
    c.has_top = True
    c.save("clothesline")


def vegetable_bed():
    """Грядка из тех же досок и земли, что готовая flower_bed_lv1, с готовой ботвой. Одно место пустое."""
    rnd = random.Random(17)
    source = find("flower_bed_lv1")
    c = Canvas(3 * CELL, 92)
    c.rect(4, 82, 95, 91, SHADOW)
    top, bottom = 30, 74
    soil = source.crop((8, 13, 33, 57))
    for i in range(4):
        c.im.paste((soil if i % 2 else soil.transpose(Image.Transpose.FLIP_LEFT_RIGHT)).crop((0, 0, 25 if i < 3 else 19, 44)), (2 + i * 23, top))
    c.rect(5, top, 90, top + 3, "311207")
    plank(c, 1, top - 9, 93, 9, rnd)
    c.rect(3, top, 91, top, OAK_LINE)
    for x in (2, 87):
        plank_down(c, x, top - 2, 6, bottom - top + 4, rnd, nails=False)
    sprites = {n: find(n) for n in ("potato_tops_1 1", "potato_tops_1 2", "potato_sprout_1 1", "potato_dirt_1 1")}
    for name, x, y in (("potato_tops_1 1", 8, 49), ("potato_sprout_1 1", 40, 48), ("potato_tops_1 2", 60, 50),
                       ("potato_sprout_1 1", 11, 72), ("potato_tops_1 2", 31, 73), ("potato_dirt_1 1", 68, 70)):
        put(c, sprites[name], x, y)
    plank(c, 0, bottom, 95, 8, rnd, is_front=True)
    plank(c, 2, bottom + 7, 92, 8, rnd, is_front=True)
    fill_holes(c, OAK_LINE)
    c.has_top = True
    c.save("vegetable_bed")


def flower_beds():
    """Клумбы собраны из готовых цветов, травы и камней: три разных, чтобы у соседей не повторялись."""
    daisy, pink, blue = find("flowers 2"), find("flower_pink_1"), find("flower_blue_1")
    grass = [find(f"grass_big_{i}") for i in (1, 3, 4, 6)]
    stones = [find(n) for n in ("stone_small_1", "stone_small_2", "stone_small_3", "stone_1 1")]
    for number, plants in enumerate(((daisy, pink, daisy, blue), (pink, pink, blue, pink), (daisy, blue, daisy, daisy)), 1):
        rnd = random.Random(number * 7)
        c = Canvas(3 * CELL, 56)
        wobble = [rnd.uniform(-2, 2) for _ in range(9)]

        def is_soil(x, y):
            return is_in_ellipse(x, y, 48, 43, 42 + wobble[y % 9], 9 + wobble[x // 12])

        soil = find("flower_bed_lv1").crop((9, 14, 32, 30))
        solid(c, is_soil, "311207", lambda x, y: "%02x%02x%02x" % soil.getpixel((x % 23, (y * 3 // 2) % 16))[:3])
        # Дальние камни, растения сзади вперёд, ближние камни
        ring = [(48 + 43 * math.cos(a), 44 + 9 * math.sin(a)) for a in (i / 15 * 2 * math.pi + rnd.uniform(-0.12, 0.12) for i in range(15))]
        for x, y in ring:
            if y < 44:
                put(c, rnd.choice(stones[:3]), round(x) - 4, round(y) + 2)
        spots = [(rnd.randint(15, 62), rnd.randint(38, 49)) for _ in range(9)]
        for i, (x, y) in enumerate(sorted(spots, key=lambda p: p[1])):
            put(c, rnd.choice(grass[2:]).crop((0, 8, 18, 33)), x + rnd.randint(0, 12), y)
            put(c, plants[i % len(plants)], x, y + 1)
        put(c, grass[1], rnd.choice((4, 72)), 47)
        for i, (x, y) in enumerate(ring):
            if y >= 44:
                put(c, stones[3] if i % 5 == 1 else rnd.choice(stones[:3]), min(round(x) - 5, 80), min(55, round(y) + 3))
        c.has_top = True
        c.save(f"flower_bed_{number}")


def chimney():
    """Кирпичная труба 60 на 50 см, сверху видно закопчённое отверстие. Тень ложится на скат справа."""
    rnd = random.Random(2)
    c = Canvas(64, 84)
    for i in range(10):
        c.rect(38, 58 + i, 40 + i, 58 + i, (0, 0, 0, 0x40))
    c.rect(38, 68, 49, 79, (0, 0, 0, 0x40))
    left, right, front, end = 6, 37, 34, 79
    c.rect(left, front, right, end, BRICK_LINE)
    for row, y in enumerate(range(front, end - 1, 6)):
        x = left + 1 - (5 if row % 2 else 0)
        while x < right:
            tone = rnd.choice(("7d5449", "8a6757", "785646", "7d5449", "8d6d59", "6d4a3f"))
            a, b = max(x, left + 1), min(x + 9, right - 1)
            if b >= a:
                c.rect(a, y, b, min(y + 4, end - 1), tone)
                c.rect(a, y, b, y, shade(tone, 1.12))
                if right - 7 < b:
                    c.rect(max(a, right - 6), y, b, min(y + 4, end - 1), shade(tone, 0.8))
            x += 11
    # Выпавший кирпич
    c.rect(15, front + 19, 22, front + 22, "33201c")
    # Оголовок: кирпичи плашмя вокруг отверстия
    c.rect(3, 2, 40, front + 4, BRICK_LINE)
    for y0, y1, tones in ((3, front - 5, ("8f6557", "966e5e", "87604f")), (front - 3, front + 3, ("7d5449", "85604f"))):
        for row, y in enumerate(range(y0, y1, 8)):
            x = 4 - (4 if row % 2 else 0)
            while x < 40:
                tone = rnd.choice(tones)
                c.rect(max(4, x), y, min(39, x + 9), min(y + 6, y1), tone)
                x += 11
    wobble = [rnd.randint(0, 2) for _ in range(40)]
    for x in range(10, 34):
        c.rect(x, 9 - wobble[x], x, 24 + wobble[x], "4a302b")
    c.rect(12, 10, 31, 22, "1d1513")
    c.rect(12, 10, 31, 13, "3a2723")
    # Жестяной фартук вокруг основания
    c.framed(left - 2, end - 4, right + 2, end, METAL_LOW, METAL_LINE)
    c.rect(left - 1, end - 3, right + 1, end - 3, METAL)
    c.has_top = True
    c.save("chimney")


def roof_details():
    """Мансардное окно лежит на скате, рама выступает на 10 см. Антенна — погнутая, на растяжке."""
    c = Canvas(48, 64)
    c.rect(3, 52, 46, 61, SHADOW)
    end = top_px(96)
    c.framed(1, 0, 44, end, METAL, METAL_LINE)
    c.rect(2, 1, 43, 1, METAL_HI)
    c.framed(5, 4, 40, end - 4, "4f626e", METAL_LINE)
    for y in range(5, end - 4):
        for x in range(6, 40):
            d = x + y
            if 30 <= d <= 36 and y < 20 or 58 <= d <= 60 and 28 < y < 36:
                c.dot(x, y, "71848f")
    # Грязь и листья, которые намыло к нижнему краю
    for x in range(6, 40):
        c.rect(x, end - 6 - (x * 5 % 3), x, end - 5, "465768")
    c.rect(9, end - 8, 11, end - 7, "8a7a35")
    c.rect(33, end - 9, 35, end - 8, "735031")
    c.rect(1, end + 1, 44, end + 4, METAL_LOW)
    c.rect(1, end + 1, 44, end + 1, METAL_LINE)
    for x in range(1, 45):
        c.dot(x, end + 5 + (x // 4 % 2), METAL_LINE)
    c.has_top = True
    c.save("skylight")

    c = Canvas(48, 66)
    c.path([(24, 40), (39, 64)], METAL_LINE)
    c.path([(23, 40), (9, 63)], METAL_LINE)
    c.framed(22, 5, 24, 65, METAL_HI, METAL_LINE)
    c.framed(20, 58, 27, 63, METAL_LOW, METAL_LINE)
    c.framed(3, 14, 44, 16, METAL_HI, METAL_LINE)
    # Прутья уходят вглубь: сверху видна их длина
    for i, x in enumerate(range(5, 44, 6)):
        reach = top_px(26 - i * 2) // 2
        near = 0 if i == 4 else reach
        for d in range(-reach, near + 1):
            bend = 1 if i == 1 and d < -reach // 2 else 0
            c.dot(x + bend, 15 + d, METAL_HI)
            c.dot(x + 1 + bend, 15 + d, METAL_LINE)
    c.has_top = True
    c.save("antenna")


def greenery():
    """Готовая трава, но с опорой у земли: растёт у цоколя."""
    for i, source in enumerate(("grass_big_3", "grass_big_4", "grass_big_6", "grass_big_1")):
        im = find(source)
        im.crop(im.getbbox()).save(f"{draw.OUT}/tuft_{i}.png")


def house_shadow():
    """Дом стоит на земле: тень справа и под передней стеной, край рваный, как у травы."""
    rnd = random.Random(5)
    c = Canvas(40, 64)
    reach = 34
    for y in range(64):
        reach = min(38, max(31, reach + rnd.choice((-2, -1, 0, 1, 2)))) if y < 60 else 34
        c.rect(0, y, reach, y, SHADOW)
    c.save("house_shadow_side", flat="тень")
    c = Canvas(64, 12)
    reach = 8
    for x in range(64):
        reach = min(11, max(6, reach + rnd.choice((-1, 0, 0, 1)))) if x < 60 else 8
        c.rect(x, 0, x, reach, SHADOW)
    c.save("house_shadow_front", flat="тень")


def eaves_shadow():
    c = Canvas(CELL, 12)
    for y in range(12):
        c.rect(0, y, CELL - 1, y, (0, 0, 0, 0x50 if y < 7 else 0x28))
    c.save("eaves_shadow", flat="тень")


if __name__ == "__main__":
    roofs()
    facades()
    porch()
    lantern()
    numbers()
    fences()
    mailbox()
    bench()
    barrel()
    woodpile()
    dog_house()
    clothesline()
    vegetable_bed()
    flower_beds()
    chimney()
    roof_details()
    greenery()
    house_shadow()
    eaves_shadow()
