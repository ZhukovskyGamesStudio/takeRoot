"""Спортплощадки и мелочи улицы: щиты, тренажёры, современная остановка и ларьки, знаки, урны, шлагбаум.
Запуск из корня: python Tools/ArtGeneration/street_town.py [--out папка] [имена]

64 px = 1 м. Тела собираются в solids.py, мелкие рисунки на щитках ставятся по пикселям."""
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
from courtyard import CONCRETE_TONES, FLAT, drum, finish, picker, rod, tones
from draw import Canvas
from solids import DEPTH, Scene, box
from street import LETTERS, bus_sign, hexed, shine, text_mask
from yard import CELL

OUT = "Assets/Sprites/Generated/Street"
GRAPHITE, STEEL_GREY, WHITE, RUBBER = tones("4a4e52"), tones("8f9596"), tones("b9b9b3"), tones("333438")
SLATS = tones("93704a")
LETTERS |= {".": "00 00 00 00 00 00 11", "Ф": "01110 10101 10101 10101 01110 00100 00100", "0": "01110 10001 10001 10001 10001 10001 01110", "Щ": "101010 101010 101010 101010 101010 111111 000001"}


# ---------- Баскетбол ----------

def hoop_far():
    """Щит у дальнего края поля, лицом к нам. Кольцо на высоте 3,05 м, стойка сзади."""
    w, h, ground = 4 * CELL, 372, 364
    c, s = Canvas(w, h), Scene(w, h, ground)
    middle, face, back = 64, 36, 104
    s.add(rod((middle, 0, back), (middle, 214, back), 4.5), GRAPHITE, 0)
    s.add(box(middle - 9, middle + 9, 0, 3, back - 9, back + 9), GRAPHITE, 0)
    for low in (206, 232):
        s.add(rod((middle, low - 14, back), (middle, low, face + 4), 3), GRAPHITE, 0)
    s.add(box(middle - 57, middle + 57, 186, 253, face, face + 3), WHITE, 0, picker(board_face(middle)))
    ring(s, middle, face)
    im = finish(c, s, None, back=back + 16, skirt=12)
    # Щит нависает к нам, а стоит предмет на стойке: пустое место под ней срезается
    c.im = im.crop((0, 0, w, 288))
    c.save("hoop_far")


def board_face(middle):
    def rule(x, h, d, n):
        a, b, front = np.floor(np.abs(x - middle)), np.floor(h) - 186, n[2] < -0.6
        inner = (a >= 17) & (a <= 19) & (b >= 9) & (b <= 38) | (a <= 19) & ((b >= 9) & (b <= 11) | (b >= 36) & (b <= 38))
        return [(front, "bfbfb9"), (front & ((a > 53) | (b < 3) | (b > 63)), "8a4038"), (front & inner, "8a4038")]
    return rule


def ring(s, middle, face):
    """Кольцо диаметром 45 см на кронштейне."""
    at = face - 13
    s.add(box(middle - 7, middle + 7, 190, 198, face - 4, face), tones("a5562f"), 0)
    s.add(lambda x, h, d: np.hypot(np.hypot(x - middle, (d - at) / FLAT) - 14, h - 195) - 1.9, tones("a5562f"), 0.3)


def hoop_near():
    """Щит у ближнего края, к нам изнанкой: рама, раскосы и стойка."""
    w, h, ground = 4 * CELL, 330, 322
    c, s = Canvas(w, h), Scene(w, h, ground)
    middle, front, face = 64, 10, 74
    s.add(rod((middle, 0, front), (middle, 214, front), 4.5), GRAPHITE, 0)
    s.add(box(middle - 9, middle + 9, 0, 3, front - 9, front + 9), GRAPHITE, 0)
    for low in (206, 232):
        s.add(rod((middle, low - 14, front), (middle, low, face - 4), 3), GRAPHITE, 0.2, casts=False)
        # Фланец, которым вынос прикручен к раме
        s.add(box(middle - 9, middle + 9, low - 5, low + 6, face - 6, face - 2), GRAPHITE, 0.5)
        s.add(box(middle - 57, middle + 57, low - 1, low + 3, face - 3, face), GRAPHITE, 0.4)
    s.add(box(middle - 57, middle + 57, 186, 253, face, face + 3), STEEL_GREY, 0)
    for x in (middle - 55, middle - 20, middle + 17, middle + 52):
        s.add(box(x, x + 4, 186, 253, face - 3, face), GRAPHITE, 0.4)
    for y in (186, 249):
        s.add(box(middle - 57, middle + 57, y, y + 4, face - 3, face), GRAPHITE, 0.4)
    finish(c, s, "hoop_near", back=face + 12, skirt=12)


# ---------- Тренажёры ----------

TRAINER_COLORS = {"green": "5b7a48", "orange": "a66c3c"}


def pad(x0, x1, h0, h1, d0, d1, r=3, stands=False):
    """Подушка со скруглёнными углами: лежачая скруглена в плане, стоячая спереди."""
    def f(x, h, d):
        low, high, v = (h0, h1, h) if stands else (d0, d1, d)
        a, b = np.maximum(np.maximum(x0 + r - x, x - x1 + r), 0), np.maximum(np.maximum(low + r - v, v - high + r), 0)
        flat = np.maximum(d0 - d, d - d1) if stands else np.maximum(h0 - h, h - h1)
        return np.maximum(np.hypot(a, b) - r, flat)
    return f


PADDING = tones("46494e")
# Верх подушки светлее, передний торец тёмный
SOFT = picker(lambda x, h, d, n: [(n[1] > 0.6, "565a60"), (n[2] < -0.6, "3a3d42")])


def trainer_walker():
    """Воздушный ходок: два маятника с площадками для ног висят на перекладине, сверху поручень."""
    w, h, ground = 4 * CELL, 172, 164
    for name, base in TRAINER_COLORS.items():
        c, s, paint = Canvas(w, h), Scene(w, h, ground), tones(base)
        for x in (18, 110):
            s.add(rod((x, 0, 24), (x, 100, 24), 4.5), GRAPHITE, 0)
            s.add(box(x - 7, x + 7, 0, 3, 16, 32), GRAPHITE, 0)
        s.add(rod((18, 88, 24), (110, 88, 24), 3), paint, 0.2)
        # Поручень дугой над перекладиной
        s.add(rod((36, 88, 24), (36, 118, 16), 2.2), paint, 0)
        s.add(rod((92, 88, 24), (92, 118, 16), 2.2), paint, 0)
        s.add(rod((36, 118, 16), (92, 118, 16), 2.4), paint, 0.2)
        # Один маятник чуть впереди другого
        for x, swing in ((50, -10), (78, 12)):
            s.add(rod((x, 88, 24), (x, 16, 24 + swing), 2.6), paint, -0.2)
            s.add(box(x - 7, x + 7, 11, 15, 6 + swing, 42 + swing), RUBBER, 0.5)
        finish(c, s, f"trainer_walker_{name}", back=70, skirt=12)


def trainer_press():
    """Жим сидя: сиденье и спинка на стойке, сверху качаются рычаги с ручками у груди."""
    w, h, ground = 3 * CELL, 190, 176
    for name, base in TRAINER_COLORS.items():
        c, s, paint = Canvas(w, h), Scene(w, h, ground), tones(base)
        middle = 48
        s.add(rod((middle, 0, 48), (middle, 124, 48), 5), GRAPHITE, 0)
        # Передняя нога держит сиденье, под ней плита
        s.add(box(middle - 11, middle + 11, 0, 3, 12, 30), GRAPHITE, 0)
        s.add(box(middle - 4, middle + 4, 3, 27, 17, 25), GRAPHITE, 0)
        s.add(pad(middle - 16, middle + 16, 27, 32, 8, 36, 5), PADDING, 0, picker(lambda x, h, d, n: [(n[1] > 0.6, "565a60"), ((n[1] > 0.6) & (d > 32), "6c7178"), (n[2] < -0.6, "3a3d42")]))
        s.add(pad(middle - 14, middle + 14, 40, 86, 38, 43, 5, True), PADDING, 0, picker(lambda x, h, d, n: [(n[1] > 0.5, "646870"), (n[2] < -0.6, "4b4e54"), ((n[2] < -0.6) & (np.abs(np.floor(h) - 62) < 1), "3f4247"), ((n[2] < -0.6) & ((x > middle + 11) | (h < 43)), "3a3d42")]))
        s.add(rod((middle - 32, 112, 48), (middle + 32, 112, 48), 3.2), paint, 0.2, merge="arms")
        for side in (-1, 1):
            x = middle + side * 32
            s.add(rod((x, 112, 48), (x, 92, 34), 3), paint, 0, merge="arms")
            s.add(rod((x, 92, 34), (x, 66, 26), 3), paint, 0, merge="arms")
            s.add(rod((x, 66, 26), (x - side * 14, 66, 26), 3.2), RUBBER, 0.8)
        finish(c, s, f"trainer_press_{name}", back=74, skirt=46)


def trainer_bench():
    """Наклонная скамья для пресса: доска поднимается вправо, там валики, за которые цепляют ноги."""
    w, h, ground = 5 * CELL, 116, 108
    for name, base in TRAINER_COLORS.items():
        c, s, paint = Canvas(w, h), Scene(w, h, ground), tones(base)
        near, far, middle = 5, 31, 18
        level = lambda x: 18 + (x - 12) * 0.22
        # Рама: балка вдоль под доской и две опоры с поперечинами на земле
        for x in (26, 118):
            s.add(rod((x, 3, middle), (x, float(level(x)) - 2, middle), 3.4), paint, -0.2)
            s.add(box(x - 4, x + 4, 0, 5, near - 2, far), paint, 0, picker(lambda x, h, d, n: [(n[2] < -0.6, "33363a")]))

        def board(x, h, d, r=4):
            a, b = np.maximum(np.maximum(12 + r - x, x - 122 + r), 0), np.maximum(np.maximum(near + r - d, d - far + r), 0)
            return np.maximum(np.hypot(a, b) - r, np.maximum(h - level(x) - 5, level(x) - h))
        def leather(x, h, d, n):
            """Кант по дальнему и левому краю, два шва через верх и торец, посередине вытерто."""
            top, front, a, row = n[1] > 0.6, n[2] < -0.6, np.floor(x), np.floor(d * DEPTH)
            worn = np.hypot((x - 66) / 15, (d - 18 - 2 * np.sin(x * 0.3)) / 6) < 1
            return [(top, "565a60"), (top & worn, "5d6168"), (front, "3a3d42"), (top & (d > far - 2.6) | top & (a < 15), "6c7178"), (top & ((a == 48) | (a == 85)), "3f4247"), (front & ((a == 48) | (a == 85)), "2b2d31"), (top & ((a == 49) | (a == 86)), "646870")]
        s.add(board, PADDING, 0, picker(leather))
        # Кронштейн с ближней стороны, на нём два валика вглубь
        s.add(rod((116, float(level(116)) + 1, near - 2), (143, 71, near - 2), 3), paint, 0.2)
        for x, y in ((130, 56), (143, 71)):
            s.add(rod((x, y, near + 3), (x, y, far - 2), 4.6), PADDING, 0.2)
            s.add(rod((x - 1, y + 3, near - 5.5), (x - 1, y + 3, near - 4), 1.3), STEEL_GREY, 0.4)
        finish(c, s, f"trainer_bench_{name}", back=46, skirt=44)


# ---------- Остановка из стекла ----------

PANE = "0100fe"


def glazed(size, ground, build, name, **options):
    """Рисует дважды, со стёклами и без, и кладёт поверх полупрозрачное стекло: сквозь него видно лавку и газон."""
    layers = []
    for with_glass in (False, True):
        c, s = Canvas(*size), Scene(*size, ground)
        build(s, with_glass)
        layers.append(finish(c, s, None, **options))
    below, above = layers
    mark = tuple(int(PANE[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
    sheet = Image.new("RGBA", size)
    for y in range(size[1]):
        for x in range(size[0]):
            if above.getpixel((x, y)) == mark:
                slope = (x + y) % 74
                sheet.putpixel((x, y), (196, 212, 214, 120) if slope < 9 or 13 <= slope < 16 else (150, 176, 182, 72))
    below.alpha_composite(sheet)
    c.im = below
    c.save(name)


def pane(s, *sides):
    s.add(box(*sides), WHITE, 0, picker(lambda x, h, d, n: [(x > -999, PANE)]), seam=False, casts=False, line=PANE)


def poster(x0, low, kind):
    """Световой короб с афишей: спереди море и яхта, со спины чашка кофе."""
    title, wide = text_mask("ЛЕТО" if kind == "sea" else "КОФЕ", 1)

    def rule(x, h, d, n):
        a, b, front = np.floor(x) - x0, np.floor(h) - low, n[2] < -0.6
        inside = front & (a >= 3) & (a <= 48) & (b >= 3) & (b <= 90)
        at, line = (51 - wide) // 2 + 1, 26 if kind == "sea" else 86
        text = inside & np.array([(int(i), int(j)) in title for i, j in zip(a - at, line - b)], bool)
        small = inside & ((b == 14) & (a >= 11) & (a <= 40) | (b == 10) & (a >= 16) & (a <= 35))
        glare = inside & ((a - b + 62 >= 0) & (a - b + 62 < 7) | (a - b + 52 >= 0) & (a - b + 52 < 3))
        if kind == "sea":
            tall = b - 48
            shapes = [(inside, "7f9bab"), (inside & (b < 47), "567b8a"), (inside & (b < 45) & (np.mod(a * 3 + b * 7, 19) < 3) & (np.mod(b, 4) == 1), "6f929d"), (inside & (b < 32), "c4b48e"),
                      (inside & (np.hypot(a - 38, b - 80) < 5.5), "d8c98f"),
                      # Парус побольше справа от мачты, поменьше слева, под ними корпус со скошенным носом
                      (inside & (tall >= 0) & (tall < 30) & (a > 24) & (a < 25 + (30 - tall) * 0.45), "cfcdc4"), (inside & (tall >= 2) & (tall < 24) & (a < 23) & (a > 22 - (24 - tall) * 0.4), "b9bbb8"),
                      (inside & (a == 23) & (b >= 47) & (b <= 80), "4a3a30"), (inside & (b >= 42) & (b <= 47) & (a >= 13 + (47 - b) // 2) & (a <= 38 - (47 - b)), "7d4038"), (text, "4a4436"), (small, "8d8166")]
        else:
            cup, steam = np.abs(a - 24) <= np.where(b < 38, 7 + (b - 32) * 0.8, 12), (b >= 62) & (b <= 72)
            shapes = [(inside, "b48a4c"), (inside & (b < 28), "8d683a"), (inside & (np.hypot((a - 24) / 2.6, b - 30) < 7.5), "cfc6ae"), (inside & (np.hypot((a - 24) / 2.6, b - 30) < 5), "b5ac95"),
                      (inside & (np.abs(np.hypot(a - 37, b - 47) - 5) < 1.5) & (a > 34), "ddd5c0"), (inside & cup & (b >= 32) & (b <= 56), "ddd5c0"), (inside & cup & (a > 30) & (b >= 32) & (b <= 56), "c2b9a2"),
                      (inside & (np.hypot((a - 24) / 3.1, b - 56) < 4), "ddd5c0"), (inside & (np.hypot((a - 24) / 3.1, b - 56) < 2.8), "5a3524"),
                      (inside & steam & ((a == 20 + np.mod(b // 3, 2)) | (a == 27 + np.mod(b // 3 + 1, 2))), "d9c9a4"), (text, "4d2f1f"), (small, "cdb482")]
        return [(front, "5b6064")] + shapes + [(glare & (b > 40), None)]

    def paint(x, h, d, n):
        out = np.full(x.shape, None, object)
        for on, k in rule(x, h, d, n):
            if k is not None:
                out[on] = k
                continue
            # Стекло короба: тот же рисунок, но светлее
            for i in np.where(on)[0]:
                out[i] = "".join(f"{round(int(str(out[i])[j:j + 2], 16) * 0.8 + v * 0.2):02x}" for j, v in ((0, 0xd6), (2, 0xe0), (4, 0xe2)))
        return np.zeros(x.shape), list(out)
    return paint


def grime(x, row, at, size, seed):
    """Неровное пятно грязи: край гуляет по углу."""
    turn = np.arctan2(row - at[1], x - at[0])
    edge = 1 + 0.18 * np.sin(turn * 3 + seed) + 0.12 * np.sin(turn * 5 + seed * 2)
    return np.hypot((x - at[0]) / size[0], (row - at[1]) / size[1]) < edge


def stop_roof(s, x0, x1, d0, d1, name):
    """Плоская крыша в бортике: полотна со швами, грязь у водостока. По переднему краю синяя полоса с названием."""
    letters, wide = text_mask(name, 1) if name else (set(), 0)
    at, deep, is_long = (x0 + x1 - wide) // 2, (d1 - d0) * DEPTH, d1 - d0 > x1 - x0
    drain = (x0 + (62 if is_long else 141), deep * (0.62 if is_long else 0.66))

    def rule(x, h, d, n):
        front, top = n[2] < -0.6, n[1] > 0.6
        a, row = np.floor(x), np.floor((d - d0) * DEPTH)
        edge = np.minimum(np.minimum(a - x0, x1 - 1 - a), np.minimum(row, np.floor(deep) - row))
        deck, seam = top & (edge >= 4), np.mod(row, 46) if is_long else np.mod(a - x0, 50)
        grate = deck & (np.abs(a - drain[0]) <= 6) & (np.abs(row - np.floor(drain[1])) <= 4)
        text = np.array([(int(i), int(j)) in letters for i, j in zip(a - at, 157 - np.floor(h))], bool)
        return [(top, "b4b8b8"), (deck, "9a9e9f"), (deck & grime(x, row, drain, (30, 17), 1), "919596"), (deck & grime(x, row, drain, (17, 10), 4), "888c8d"),
                (deck & grime(x, row, (x0 + (28 if is_long else 44), deep * (0.25 if is_long else 0.4)), (15, 9), 2.5), "919596"),
                (deck & (seam == 0), "7f8485"), (deck & (seam == 1), "a8acac"), (deck & (row > np.floor(deep) - 7), "85898a"), (deck & (a == x0 + 4), "85898a"),
                (grate, "a9adad"), (grate & (np.abs(a - drain[0]) <= 5) & (np.abs(row - np.floor(drain[1])) <= 3) & (np.mod(a - np.floor(drain[0]), 3) != 0), "33373a"),
                (front, "36597d"), (front & text, "cfcfc8")]
    s.add(box(x0, x1, 148, 161, d0, d1), WHITE, 0, picker(rule))


def slab(x0, x1, d0, d1):
    """Плита под навесом: у переднего края светло, дальше тень крыши."""
    def rule(x, h, d, n):
        top = n[1] > 0.6
        return np.where(top & (d > d0 + 11) & (x > x0 + 4), -0.5, 0)
    return box(x0, x1, 0, 2, d0, d1), CONCRETE_TONES, 0, rule


def seat(s, x0, x1, d0, along="x"):
    """Лавка: три рейки одним телом, щели между ними нарисованы, поэтому тень под ней сплошная."""
    gaps = lambda across: picker(lambda x, h, d, n: [((n[1] > 0.6) & (np.abs(across(x, d) - k) < 0.75), "4d3a28") for k in (8, 16)])
    if along == "x":
        for x in (x0 + 12, x1 - 16):
            s.add(box(x, x + 4, 2, 27, d0 + 2, d0 + 6), GRAPHITE, 0)
        s.add(box(x0, x1, 27, 30, d0, d0 + 24), SLATS, 0.3, gaps(lambda x, d: d - d0))
        return
    # Торцом к нам: рама из двух ножек с поперечиной
    for x in (x0 + 2, x0 + 18):
        s.add(box(x, x + 4, 2, 27, d0 + 3, d0 + 7), GRAPHITE, 0, merge="leg")
    s.add(box(x0 + 2, x0 + 22, 23, 27, d0 + 3, d0 + 7), GRAPHITE, 0, merge="leg")
    s.add(box(x0, x0 + 24, 27, 30, d0, d0 + 80), SLATS, 0.3, gaps(lambda x, d: x - x0))


def stop_glass():
    """Остановка лицом к нам: задняя стенка из стекла, справа световой щит с афишей."""
    def build(s, with_glass):
        s.add(*slab(2, 198, 2, 92))
        for x in (10, 130, 186):
            s.add(box(x, x + 4, 2, 148, 80, 84), GRAPHITE, 0)
        for x in (10, 186):
            s.add(box(x, x + 4, 2, 148, 14, 18), GRAPHITE, 0)
        for low in (12, 132):
            s.add(box(14, 130, low, low + 3, 81, 83), GRAPHITE, 0)
        s.add(box(134, 186, 12, 106, 78, 86), GRAPHITE, 0, poster(134, 12, "sea"))
        seat(s, 24, 118, 54)
        stop_roof(s, 0, 200, -2, 92, "УЛ. ГАГАРИНА")
        bus_sign(s, 212, 12)
        if with_glass:
            pane(s, 14, 130, 15, 132, 81.5, 82.5)
    glazed((7 * CELL, 254), 246, build, "stop_glass", back=108, skirt=10)


def stop_glass_back():
    """Та же остановка со спины: щит с другой афишей теперь слева."""
    def build(s, with_glass):
        s.add(*slab(2, 198, 2, 92))
        for x in (10, 66, 186):
            s.add(box(x, x + 4, 2, 148, 8, 12), GRAPHITE, 0)
        for x in (10, 186):
            s.add(box(x, x + 4, 2, 148, 74, 78), GRAPHITE, 0)
        for low in (12, 132):
            s.add(box(70, 186, low, low + 3, 9, 11), GRAPHITE, 0)
        s.add(box(14, 66, 12, 106, 6, 14), GRAPHITE, 0, poster(14, 12, "cup"))
        seat(s, 82, 176, 22)
        stop_roof(s, 0, 200, -2, 92, None)
        bus_sign(s, 212, 78)
        if with_glass:
            pane(s, 70, 186, 15, 132, 9.5, 10.5)
    glazed((7 * CELL, 254), 246, build, "stop_glass_back", back=108, skirt=10)


def stop_glass_side():
    """Остановка вдоль улицы, которая идёт вверх по экрану: к нам торцом, открыта вправо."""
    def build(s, with_glass):
        s.add(*slab(2, 92, 2, 158))
        for d in (8, 142):
            for x in (10, 80):
                s.add(box(x, x + 4, 2, 148, d, d + 4), GRAPHITE, 0)
        for low in (12, 132):
            s.add(box(14, 80, low, low + 3, 9, 11), GRAPHITE, 0)
        seat(s, 20, 44, 40, "d")
        stop_roof(s, 0, 94, -2, 160, None)
        bus_sign(s, 112, 6)
        if with_glass:
            pane(s, 14, 80, 15, 132, 9.5, 10.5)
    glazed((4 * CELL, 314), 306, build, "stop_glass_side", back=176, skirt=10)


# ---------- Современный ларёк ----------

def fruit_shelves(rnd, left, right, levels):
    """Ящики с горкой: у каждого своё. Словарь (x, h) -> цвет."""
    out = {}

    def ball(cx, cy, r, k, tall=1.0):
        for x in range(int(cx - r) - 1, int(cx + r) + 2):
            for y in range(int(cy - r * tall) - 1, int(cy + r * tall) + 2):
                away = np.hypot(x - cx, (y - cy) / tall)
                if away <= r:
                    out[x, y] = hexed(tones(k)[2 if away > r - 1 and (y < cy or x > cx) else 4 if x < cx and y > cy + 0.5 and away < r - 0.8 else 3])

    def heap(x, y, kind, half):
        if kind in ("tomato", "apple", "orange"):
            k = {"tomato": "a34a3c", "apple": "7f9a45", "orange": "c08338"}[kind]
            for i in range(2 if half else 3):
                ball(x + 4 + i * 5.5, y + 6, 2.9, k)
            for i in range(0 if half else 2):
                ball(x + 6.8 + i * 5.5, y + 10, 2.9, k)
        elif kind == "cabbage":
            ball(x + 5, y + 8, 4.6, "93a868")
            if not half:
                ball(x + 14, y + 8, 4.6, "86a05c")
        elif kind == "cucumber":
            for left_end, size, up in ((1, 9, 5), (10, 8, 5), (4, 10, 8)) + (() if half else ((2, 8, 11),)):
                for i in range(size):
                    for t in range(3):
                        if t == 1 or 0 < i < size - 1:
                            out[x + left_end + i, y + up + t] = hexed(tones("55753f")[(1, 3, 5 if 2 < i < size - 2 else 4)[t]])
        elif kind == "banana":
            # Гроздь: из одной плодоножки пальцы расходятся вправо
            for reach, end in ((15, 12), (14, 9), (10, 7)):
                for i in range(reach - 1):
                    k = i / (reach - 2)
                    middle = (1 - k) ** 2 * 14 + 2 * k * (1 - k) * (end - 6) + k * k * end
                    for t, tone in ((-1, "8f742c"), (0, "c2a443"), (1, "d6ba58")):
                        if t == 0 or 0 < i < reach - 2:
                            out[x + 3 + i, y + max(5, round(middle)) + t] = tone if i < reach - 2 else "5d4a26"
            for i, t in ((2, 14), (3, 14), (2, 15), (3, 15)):
                out[x + i, y + t] = "5d4a26"
        else:
            for i in range(2 if half else 3):
                ball(x + 4 + i * 5.5, y + 8, 2.7, "5d4060", 1.6)
                out[x + 4 + int(i * 5.5), y + 12] = out[x + 5 + int(i * 5.5), y + 12] = "5f7f45"

    kinds = ["cabbage", "tomato", "cucumber", "banana", "apple", "eggplant", "orange", "tomato", "cabbage", "cucumber", "apple", "orange", "banana", "eggplant", "tomato"]
    for n, y in enumerate(levels):
        x, i = left + 4, 0
        while x + 20 < right:
            # За стойкой окна гроздь не узнать, там лежат яблоки
            kind, split = kinds[(n * 5 + i) % len(kinds)], x < (left + right) // 2 < x + 19
            heap(x, y, "apple" if split and kind == "banana" else kind, rnd.random() < 0.25)
            for a in range(x, x + 19):
                for b in range(y, y + 6):
                    out[a, b] = "9c7b50" if b == y + 5 else "5f4a30" if b == y + 2 else "80633f"
            x += 20 + rnd.choice((1, 2, 3))
            i += 1
    return out


def coffee_shelves(rnd, left, right, levels):
    """Внизу кофемашина и стаканы, выше пакеты с зерном. Словарь (x, h) -> цвет."""
    out = {}

    def fill(x0, x1, y0, y1, k):
        for x in range(x0, x1):
            for y in range(y0, y1):
                out[x, y] = k
    x, y = left + 8, levels[0]
    fill(x, x + 32, y, y + 19, "8f9596")
    fill(x, x + 32, y + 17, y + 19, "b4b9b9")
    fill(x + 3, x + 29, y + 3, y + 11, "3a4043")
    fill(x, x + 32, y, y + 1, "5b6164")
    for a in (x + 8, x + 21):
        fill(a, a + 4, y + 9, y + 11, "b4b9b9")
        fill(a, a + 4, y + 3, y + 7, "d0c8b4")
    for a in range(5):
        fill(x + 4 + a * 4, x + 6 + a * 4, y + 13, y + 15, "9a4a3e" if a == 0 else "4d5356")
    # Стопки стаканов: каждый следующий выглядывает из нижнего
    for a, tall in ((x + 40, 5), (x + 49, 7), (x + 58, 4)):
        for i in range(tall):
            fill(a, a + 6, y + i * 2, y + i * 2 + 1, "a89f8b")
            fill(a, a + 6, y + i * 2 + 1, y + i * 2 + 2, "d0c8b4")
        fill(a + 1, a + 5, y + tall * 2, y + tall * 2 + 4, "c2b9a2")
    x = left + 72
    while x < right - 11:
        fill(x, x + 9, y, y + 8, "a07a4a")
        fill(x, x + 9, y + 7, y + 8, "bd9660")
        x += 11
    for y in levels[1:]:
        x = left + 5
        while x < right - 9:
            k, up = rnd.choice(("6b4632", "7a4a34", "3f4a45", "8a6a48", "a59a86")), rnd.choice((11, 12, 13))
            fill(x, x + 8, y, y + up, k)
            fill(x, x + 8, y + up - 2, y + up, hexed(tones(k)[2]))
            fill(x + 1, x + 7, y + up - 3, y + up - 2, hexed(tones(k)[5]))
            fill(x + 2, x + 6, y + 3, y + 6, "cfc5ad")
            x += 8 + rnd.choice((1, 2, 2, 5))
    return out


def pavilion(name, panel, accent, text, shelves):
    """Павильон из сэндвич-панелей 3 × 2 м: большое окно с прилавком, стеклянная дверь, вывеска во всю ширину."""
    w, h, ground = 7 * CELL, 300, 294
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 12, 212, 128, 170
    paint, trim, rnd = tones(panel), tones(accent), random.Random(name)
    window, door, low, high = (x0 + 12, x0 + 126), (x0 + 144, x0 + 184), 56, 126
    letters, wide = text_mask(text, 2)
    sign_x, sign_y = (x0 + x1 - wide) // 2, tall - 10
    levels = (low + 4, low + 27, low + 49)
    wares = shelves(rnd, *window, levels)
    # Брызги с земли: неровная кромка
    dirt, level = {}, 13
    for x in range(x0, x1 + 1):
        level = min(17, max(11, level + rnd.choice((-1, 0, 0, 0, 1))))
        dirt[x] = level
    faded, scuffs = {rnd.randrange(21): rnd.choice((2, 4)) for _ in range(6)}, [(rnd.randrange(3, 18), rnd.randrange(12, 18)) for _ in range(3)]

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        out[face & (b < np.array([dirt.get(int(k), 0) for k in a]))] = hexed(paint[2])
        # Рейки под окном: шаг один, тон у некоторых свой, у земли потёрты
        slat = face & (a >= window[0] - 3) & (a <= window[1] + 3) & (b < low - 7) & (b > 8)
        number, k = (a - window[0] + 3) // 6, np.mod(a - window[0] + 3, 6)
        out[slat] = hexed(trim[3])
        for i, tone in faded.items():
            out[slat & (number == i)] = hexed(trim[tone])
        for i, up in scuffs:
            out[slat & (number == i) & (b < up) & (k > 1)] = hexed(tones("8a7a64")[3])
        out[slat & (k == 0)] = hexed(trim[1])
        out[slat & (k == 1)] = hexed(trim[5])
        shadow = slat & (b > 29)
        out[shadow] = hexed(trim[2])
        out[shadow & (k == 0)] = hexed(trim[0])
        out[slat & (b < 11)] = hexed(trim[1])
        for (left, right), bottom in ((window, low), (door, 9)):
            out[face & (a >= left - 3) & (a <= right + 3) & (b >= bottom - 3) & (b <= high + 3)] = hexed(GRAPHITE[2])
            glass = face & (a >= left) & (a <= right) & (b >= bottom) & (b <= high)
            out[glass] = "2d3538"
            if left == window[0]:
                for i in np.where(glass)[0]:
                    out[i] = wares.get((int(a[i]), int(b[i])), out[i])
                for base_y in levels:
                    out[glass & (b == base_y - 1)] = "8c8779"
                out[glass & (np.abs(a - (left + right) // 2) <= 0)] = hexed(GRAPHITE[2])
            else:
                out[glass & (b < 40)] = "363f42"
                out[glass & (b < bottom + 3)] = "7f8586"
                out[glass & (a >= right - 5) & (a <= right - 3) & (b > 58) & (b < 82)] = "a7abab"
            shine(out, glass, a - left - (b - bottom) + (0 if left == window[0] else 34))
        return np.zeros(x.shape), list(out)

    patches = [(x0 + 18, 58, 30, 17), (x0 + 88, 16, 22, 21)]
    unit = (x1 - 62, x1 - 18)

    def top(x, y, d, n):
        out = np.full(x.shape, None, object)
        face, up = n[2] < -0.6, n[1] > 0.6
        a, b, row = np.floor(x) - sign_x, sign_y - np.floor(y), np.floor(d * DEPTH)
        for i in np.where(face & (a >= 0) & (a < wide) & (b >= 0) & (b < 14))[0]:
            if (int(a[i]), int(b[i])) in letters:
                out[i] = "dcd6c4"
        deck = up & (x > x0 + 1) & (x < x1 - 1) & (row > 0) & (row < 108)
        out[up & (x > x0) & (x < x1) & (row >= 0) & (row <= 108)] = "55595b"
        out[deck] = "8d9090"
        for px, py, across, along in patches:
            out[deck & (x > px) & (x < px + across) & (row > py) & (row < py + along)] = "838686"
        # Потёк конденсата от блока к переднему краю
        for at, reach, half in ((unit[0] + 15, 18, 2), (unit[0] + 20, 7, 3)):
            out[deck & (np.abs(x - at - np.sin(row * 0.4)) < half) & (row > reach) & (row < 50)] = "7d8081"
        out[deck & (np.mod(row, 36) == 18)] = "727576"
        out[deck & (np.mod(row, 36) == 19)] = "9b9e9e"
        out[deck & (row > 104)] = "787b7c"
        # Тень блока ложится вправо и под него
        out[deck & (x > unit[0] + 3) & (x < unit[1] + 9) & (row > 46) & (row < 68)] = "696c6d"
        return np.zeros(x.shape), list(out)

    def fan(x, y, d, n):
        a, b, face = np.floor(x) - unit[0] - 15, np.floor(y) - tall - 17, n[2] < -0.6
        away = np.hypot(a, b)
        return [(face & (away < 11.5), "4f5557"), (face & (np.abs(away - 7) < 0.8), "7b8182"), (face & (away < 10.5) & ((a == 0) | (b == 0)), "7b8182"), (face & (away < 2.6), "9da2a2"),
                (face & (a >= 15) & (a <= 25) & (np.abs(b) < 9) & (np.mod(b, 3) == 0), "6d7374")]
    s.add(box(x0 + 3, x1 - 3, 0, 7, 3, deep - 3), GRAPHITE, -0.8)
    s.add(box(x0, x1, 7, 136, 0, deep), paint, 0, front)
    s.add(box(window[0] - 5, window[1] + 5, low - 7, low - 3, -12, 0), STEEL_GREY, 0.3)
    s.add(box(x0 - 3, x1 + 3, 136, tall, -5, deep + 3), trim, 0, top, line="2b2e30")
    for x in (unit[0] + 4, unit[1] - 9):
        s.add(box(x, x + 5, tall, tall + 4, 57, 78), GRAPHITE, 0, seam=False)
    s.add(box(*unit, tall + 4, tall + 30, 56, 78), STEEL_GREY, 0.4, picker(fan))
    finish(c, s, name, back=deep + 14, skirt=14)


def pavilions():
    pavilion("pavilion_coffee", "5a5c5e", "6e5138", "КОФЕ", coffee_shelves)
    pavilion("pavilion_fruit", "a3a49e", "4f7048", "ОВОЩИ", fruit_shelves)


# ---------- Знаки ----------

WALKER = ("......###....", "......###....", "......###....", ".............", ".....###.....", "...######....", "..##.####....", ".##..###.##..", ".#...###..##.", ".....###.....", ".....####....", "....##.##....", "...##...##...", "..##....##...", ".##......##..", ".#........##.")
HOUSE = tuple("." * (6 - i) + "#" * (2 + i * 2) + "." * (6 - i) for i in range(7)) + (".############.",) * 2 + (".##...#######.",) * 3 + (".############.",) * 2 + (".######....##.",) * 7
ADULT = ("...###...",) * 3 + (".........", ".#######.", "#########") + ("#.#####.#",) * 4 + ("..#####..",) + ("..##.##..",) * 8
CHILD = ("..##..",) * 2 + ("......", ".####.", "######") + ("#.##.#",) * 2 + (".####.",) + (".#..#.",) * 4
HOME = tuple(house + ".." + child + "." + adult for house, child, adult in zip(HOUSE, ("......",) * 7 + CHILD, ADULT))


def sign_faces():
    """Щитки 40×40: контур и раскраска по смещению от середины."""
    red, blue, white, dark = "8d3530", "2f5a86", "c6c6c0", "26292c"
    square = lambda a, b: (np.abs(a) < 20) & (np.abs(b) < 20)
    disc = lambda a, b, r=20: np.hypot(a, b) < r
    forty, wide = text_mask("40", 2)

    def limit(a, b):
        x, y = np.floor(a + wide / 2), np.floor(7 - b)
        text = np.array([(int(i), int(j)) in forty for i, j in zip(x, y)], bool)
        return [(disc(a, b), red), (disc(a, b, 14.6), white), (text, dark)]

    def picture(rows, a, b, scale=1):
        x, y = np.floor(a / scale + len(rows[0]) / 2), np.floor(len(rows) / 2 - b / scale)
        return np.array([0 <= j < len(rows) and 0 <= i < len(rows[0]) and rows[int(j)][int(i)] == "#" for i, j in zip(x, y)], bool)

    def triangle(a, b, size, flip=1):
        h = b * flip
        return (h > -size * 0.8) & (np.abs(a) < (size - h) * 0.56)
    # Остриё притуплено, иначе краска стекает на стойку
    down = lambda a, b: triangle(a, b + 1, 21, -1) & (b > -18)
    return {
        "crossing": (square, lambda a, b: [(square(a, b), blue), (triangle(a, b + 1.5, 18.5), white), (picture(WALKER, a, b + 6), dark)]),
        "limit": (disc, limit),
        "nostop": (disc, lambda a, b: [(disc(a, b), red), (disc(a, b, 15.5), blue), (disc(a, b, 16) & ((np.abs(a - b) < 3.6) | (np.abs(a + b) < 3.6)), red)]),
        "yield": (down, lambda a, b: [(down(a, b), red), (triangle(a, b - 0.5, 13, -1), white)]),
        "zone": (square, lambda a, b: [(square(a, b), blue), (picture(HOME, a, b), white)]),
        "back_square": (square, lambda a, b: [(square(a, b), "868b8d"), (square(a, b) & (np.abs(np.floor(b)) == 8), "6b7072")]),
        "back_yield": (down, lambda a, b: [(down(a, b), "868b8d"), (down(a, b) & (np.floor(b) == 8), "6b7072")]),
        "back_round": (disc, lambda a, b: [(disc(a, b), "868b8d"), (disc(a, b) & (np.abs(np.floor(b)) == 8), "6b7072")]),
    }


def signs():
    """Дорожные знаки на оцинкованной стойке, низ щитка на 2,1 м. Последние два видны с изнанки."""
    w, h, ground = 2 * CELL, 196, 190
    for name, (outline, face) in sign_faces().items():
        c, s = Canvas(w, h), Scene(w, h, ground)
        is_back = name.startswith("back")
        low = 128 if is_back else 134
        s.add(drum(32, 8, 5, 0, 4), CONCRETE_TONES, 0)
        s.add(rod((32, 0, 8), (32, 170 if is_back else 171, 8), 2.2), STEEL_GREY, 0)
        at = 12 if is_back else 1.5
        s.add(lambda x, y, d, at=at, outline=outline: np.where((np.abs(d - at) < 1.2) & outline(x - 32, y - low - 20), -1.0, 1.0), STEEL_GREY, 0.2,
              picker(lambda x, y, d, n, face=face: face(x - 32, y - low - 20)))
        finish(c, s, f"sign_{name}", back=20, skirt=8)


# ---------- Урны, шлагбаум ----------

def bins():
    """Урны: бетонная с вкладышем и железная опрокидная на стойках."""
    w, h, ground = CELL, 66, 60
    c, s = Canvas(w, h), Scene(w, h, ground)
    s.add(drum(16, 14, 10.5, 0, 34, 13), CONCRETE_TONES, 0.1)
    s.add(drum(16, 14, 8.5, 33.2, 34.2), tones("26272a"), -1, seam=False)
    finish(c, s, "bin_concrete", back=34, skirt=8)
    c, s = Canvas(w, h), Scene(w, h, ground)
    for x in (4, 28):
        s.add(rod((x, 0, 14), (x, 38, 14), 1.8), GRAPHITE, 0)
    s.add(drum(16, 14, 8.5, 7, 37, 9.5), tones("4c6a52"), 0.1)
    s.add(drum(16, 14, 7.5, 36.6, 37.6), tones("26272a"), -1, seam=False)
    s.add(rod((5, 25, 14), (27, 25, 14), 1.4), GRAPHITE, 0)
    finish(c, s, "bin_steel", back=34, skirt=8)


def barrier():
    """Шлагбаум у въезда во двор: тумба слева, стрела 4 м вправо. Второй рисунок — та же стрела поднята."""
    ground, axis = 82, (19, 55)
    for name, size, angle in (("barrier_closed", (9 * CELL, 98), 0), ("barrier_open", (3 * CELL, 342), 80)):
        is_open = angle > 0
        c, s = Canvas(*size), Scene(*size, 326 if is_open else ground)
        cos, sin = np.cos(np.radians(angle)), np.sin(np.radians(angle))

        def bar(s0, s1, half, d0, d1):
            """Брусок вдоль стрелы: s от оси к концу."""
            def f(x, h, d):
                along, across = (x - axis[0]) * cos + (h - axis[1]) * sin, (h - axis[1]) * cos - (x - axis[0]) * sin
                return np.maximum(np.maximum(np.maximum(s0 - along, along - s1), np.abs(across) - half), np.maximum(d0 - d, d - d1))
            return f
        s.add(box(4, 34, 0, 3, 0, 26), CONCRETE_TONES, 0)
        s.add(box(8, 30, 3, 64, 4, 22), tones("a8672f"), 0, picker(lambda x, h, d, n: [((n[2] < -0.6) & (np.floor(h) == 32) & (x > 10) & (x < 28), "7a4a24")]))
        # Хвост с противовесом за осью, дальше белые и красные куски по полметра
        def edge(k):
            """У поднятой стрелы правая грань в тени."""
            return picker(lambda x, h, d, n: [((h - axis[1]) * cos - (x - axis[0]) * sin < -0.8, k)]) if is_open else None
        s.add(bar(-16, 18, 3, -2, 2), WHITE, 0.2, edge("9c9c97"), merge="arm", casts=not is_open)
        for k in range(8):
            s.add(bar(18 + k * 30, min(255, 48 + k * 30), 3, -2, 2), tones("9a3f38") if k % 2 == 0 else WHITE, 0.2, edge("7f322d" if k % 2 == 0 else "9c9c97"), merge="arm", casts=not is_open)
        s.add(bar(-7, 7, 5, -5, 3), GRAPHITE, 0.3, picker(lambda x, h, d, n: [((n[2] < -0.6) & (np.hypot(x - axis[0], h - axis[1]) < 2.6), "9aa0a1")]))
        if not is_open:
            s.add(rod((266, 0, 0), (266, 50, 0), 2.4), GRAPHITE, 0)
            s.add(box(259, 273, 47, 51, -4, 4), GRAPHITE, 0)
        finish(c, s, name, back=44, skirt=60)


THINGS = {"hoop_far": hoop_far, "hoop_near": hoop_near, "trainer_walker": trainer_walker, "trainer_press": trainer_press, "trainer_bench": trainer_bench,
          "stop_glass": stop_glass, "stop_glass_back": stop_glass_back, "stop_glass_side": stop_glass_side, "pavilions": pavilions, "signs": signs, "bins": bins, "barrier": barrier}

if __name__ == "__main__":
    args = sys.argv[1:]
    draw.OUT = OUT
    if "--out" in args:
        at = args.index("--out")
        draw.OUT = args[at + 1]
        del args[at:at + 2]
    for thing in args or THINGS:
        THINGS[thing]()
