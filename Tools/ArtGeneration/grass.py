"""Травинки поверх земли: стриженый газон, луг, сухая трава, клевер. Оттенок самой земли считает GrassPainter.

Рисунок полупрозрачный: тёмное у корня, светлое на кончиках, поэтому ложится на любой оттенок.
Высокая трава и цветы: копии нарисованных художником, приглушённые под цвет новой земли. Оригиналы только читаются."""
import math
import os
import random
from PIL import Image
import guard

FOLDER = os.path.join(guard.ROOT, guard.GENERATED, "Ground")
SIZE = 32
BASE, STEM, TIP = (70, 86, 46, 230), (82, 100, 52, 225), (128, 141, 80, 225)
STRAW_BASE, STRAW, STRAW_TIP = (88, 86, 54, 225), (138, 132, 88, 225), (164, 156, 108, 230)
LEAF, LEAF_HIGH = (92, 118, 66, 235), (120, 143, 84, 235)
FLOWER, FLOWER_LOW = (206, 202, 186, 240), (150, 146, 132, 235)

# Кустик: травинки вплотную у корня и веером кверху, все разной высоты. Сдвиг корня, наклон, высота
SHORT = [((-2, -1, 3), (-1, 0, 5), (0, 0, 3), (1, 1, 4)), ((-1, -1, 3), (0, 0, 5), (1, 1, 2)), ((-1, -1, 2), (0, 0, 3), (1, 0, 5), (2, 1, 3)), ((-2, -1, 2), (-1, -1, 4), (0, 0, 5), (1, 0, 3), (2, 1, 4)), ((-1, -1, 4), (0, 0, 2), (1, 1, 3))]
LONG = [((-3, -2, 5), (-2, -1, 8), (-1, 0, 6), (0, 0, 10), (1, 0, 7), (2, 1, 9), (3, 2, 5)), ((-2, -2, 7), (-1, -1, 5), (0, 0, 9), (1, 1, 6), (2, 2, 8)), ((-3, -2, 4), (-2, -1, 6), (-1, 0, 9), (0, 0, 7), (1, 1, 10), (2, 2, 5)), ((-2, -1, 6), (-1, 0, 9), (0, 0, 5), (1, 1, 8), (2, 2, 6), (3, 2, 3))]
STRAWS = [((-2, -2, 4), (-1, 0, 6), (0, 0, 3), (1, 1, 5), (2, 2, 4)), ((-1, -1, 5), (0, 0, 3), (1, 1, 6), (2, 1, 3)), ((-2, -1, 3), (-1, -1, 5), (0, 0, 6), (1, 0, 4), (2, 2, 5), (3, 2, 3)), ((-1, -2, 5), (0, 0, 4), (1, 1, 6), (2, 2, 4))]


def put(im, x, y, c):
    if 0 <= x < SIZE and 0 <= y < SIZE:
        im.putpixel((x, y), c)


def bush(im, x, y, shape, colors, wide=0):
    """Снизу у травинок общая тёмная подложка: просветов у земли нет, иначе выходит расчёска."""
    base, stem, tip = colors
    first, last = min(b[0] for b in shape), max(b[0] for b in shape)
    for dx in range(first - wide, last + wide + 1):
        if first - wide + dx % 2 <= dx <= last + wide - 1:
            put(im, x + dx, y, base)
        if wide and first < dx < last:
            put(im, x + dx, y + 1, base)
    for dx, lean, height in shape:
        for i in range(1, height):
            bend = round(lean * max(0, i - height // 2 + 1) / max(1, height - height // 2))
            put(im, x + dx + bend, y - i, base if i == 1 and height > 5 else tip if i >= height - max(1, height // 3) else stem)


def lawn(i, im):
    """Стриженый газон: два-три кустика наискось друг от друга."""
    spots = (((9, 22, 0), (17, 18, 3), (24, 24, 1)), ((11, 17, 3), (20, 21, 2)), ((8, 19, 4), (15, 23, 0), (23, 19, 2)), ((12, 23, 3), (21, 18, 0)),
             ((10, 17, 1), (18, 21, 3), (25, 17, 4)), ((14, 20, 3),), ((8, 24, 2), (16, 20, 3), (23, 23, 4)), ((13, 18, 0), (20, 22, 3)))[i]
    for x, y, shape in spots:
        bush(im, x, y, SHORT[shape], (BASE, STEM, TIP))


def meadow(i, im):
    spots = (((10, 23, 0), (20, 19, 1)), ((16, 21, 2),), ((11, 19, 3), (21, 23, 0)), ((13, 22, 1), (23, 19, 3)), ((17, 22, 0),), ((9, 20, 2), (18, 24, 3)), ((12, 24, 3), (21, 20, 2)), ((15, 20, 1),))[i]
    for x, y, shape in spots:
        bush(im, x, y, LONG[shape], (BASE, STEM, TIP), 1)


def dry(i, im):
    """Один выгоревший кустик и пара полёгших стеблей, они начинаются у него же."""
    x, y = ((13, 20), (17, 22), (15, 19), (18, 21))[i]
    for side, down, length in ((((1, 1, 7), (-1, 2, 5)), ((-1, 1, 6),), ((1, 2, 6), (-1, 1, 7)), ((1, 1, 5),))[i]):
        for k in range(length):
            put(im, x + side * (k + 1), y + down - (1 if k > length // 2 else 0), STRAW if k < length - 2 else STRAW_TIP)
    bush(im, x, y, STRAWS[i], (STRAW_BASE, STRAW, STRAW_TIP))


def clover(i, im):
    """Низкая сплошная куртинка: тёмная масса с неровным краем, сверху листья внахлёст."""
    rnd = random.Random(300 + i)
    half, high = rnd.uniform(7, 10), rnd.uniform(3.5, 5)
    phase = rnd.uniform(0, 6)

    def inside(x, y, k=1.0):
        u, v = (x + 0.5 - 16) / half, (y + 0.5 - 19) / high
        return u * u + v * v < k * (1 + 0.22 * math.sin(4 * math.atan2(v, u) + phase) + 0.12 * math.sin(9 * math.atan2(v, u)))
    for y in range(SIZE):
        for x in range(SIZE):
            if inside(x, y):
                put(im, x, y, BASE)
    leaves = []
    for _ in range(400):
        x, y = round(16 + rnd.uniform(-half, half)), round(19 + rnd.uniform(-high, high * 0.6))
        if len(leaves) < 6 + i % 4 and inside(x, y, 0.8) and all(abs(x - a) >= 3 or abs(y - b) >= 2 for a, b in leaves):
            leaves.append((x, y))
    for n, (x, y) in enumerate(sorted(leaves, key=lambda p: p[1])):
        for dy, row in enumerate(((".#.", "###", ".#."), ("##.", "###", ".##"), ("##", "##"), (".##", "###", "##."))[(n + i) % 4]):
            for dx, c in enumerate(row):
                if c == "#":
                    put(im, x + dx - 1, y + dy - 1, STEM if dy == len(row) - 1 else LEAF)
    for x, y in sorted(leaves, key=lambda p: p[1])[:3]:
        put(im, x, y - 1, LEAF_HIGH)
    if i % 2 == 0:
        heads = []
        for x, y in rnd.sample(leaves, len(leaves)):
            if len(heads) <= i // 2 % 3 and all(abs(x - a) >= 4 for a, _ in heads):
                heads.append((x, y))
        for x, y in heads:
            for dy, row in enumerate((".#.", "###", "===")):
                for dx, c in enumerate(row):
                    if c != ".":
                        put(im, x + dx - 1, y + dy - 5, FLOWER if c == "#" else FLOWER_LOW)
            put(im, x, y - 2, BASE)


KINDS = {"lawn": (lawn, 8), "meadow": (meadow, 8), "dry": (dry, 4), "clover": (clover, 8)}


DRAWN = os.path.join(guard.ROOT, "Assets/Sprites/NEW ART TO BE ORGANIZED/DecorObjects/Grass")
COPIES = {"tall": [f"grass_big_{i}" for i in range(1, 7)], "flower": ["flower_blue_1", "flower_pink_1"]}
# Цвета художника и чем они становятся на приглушённой земле
MUTED = {(118, 143, 58): (124, 132, 78), (96, 118, 42): (92, 104, 58), (88, 109, 36): (74, 86, 50), (221, 209, 189): (206, 202, 186),
         (190, 143, 55): (176, 140, 74), (215, 158, 197): (176, 142, 164), (227, 181, 213): (192, 164, 182)}


def mute(name):
    im = Image.open(os.path.join(DRAWN, name + ".png")).convert("RGBA")
    im.putdata([MUTED.get(p[:3], p[:3]) + p[3:] for p in im.getdata()])
    return im


def main():
    os.makedirs(FOLDER, exist_ok=True)
    for name, (paint, count) in KINDS.items():
        for i in range(count):
            im = Image.new("RGBA", (SIZE, SIZE))
            paint(i, im)
            im.save(os.path.join(FOLDER, f"grass_{name}_{i}.png"))
    for name, sources in COPIES.items():
        for i, source in enumerate(sources):
            mute(source).save(os.path.join(FOLDER, f"grass_{name}_{i}.png"))


if __name__ == "__main__":
    main()
