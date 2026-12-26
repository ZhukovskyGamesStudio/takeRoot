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
from draw import SHADOW, WOOD, WOOD_DARK, WOOD_LINE, WOOD_TOP, Canvas, is_in_ellipse, solid, top_px

draw.OUT = "Assets/Sprites/Outdoors/Yard"
ROOFS = "Assets/Sprites/tiles/Roof"
WALLPAPERS = "Assets/Sprites/tiles/Wallpapers"
CELL = 32
METAL_HI, METAL, METAL_LOW, METAL_LINE = "8a8588", "6b6669", "4f4b4e", "2f2b2d"
SOIL, SOIL_HI, SOIL_LINE = "4a342b", "5d4336", "2f211b"
BRICK_TOP, BRICK_HI, BRICK, BRICK_LINE = "a07c6c", "8f6557", "7d5449", "4a302b"


def find(name):
    return Image.open(next(p for p in sorted(glob.glob("Assets/Sprites/**/*.png", recursive=True)) if os.path.basename(p) == name + ".png")).convert("RGBA")


def put(c, im, x, bottom):
    im = im.crop(im.getbbox())
    c.im.alpha_composite(im, (x, bottom + 1 - im.height))


# ---------- Крыши ----------

# Мох остаётся зелёным, меняется только цвет самой черепицы: оттенок, насыщенность, яркость
ROOF_COLORS = {"red": None, "brown": (20, 0.62, 0.78), "graphite": (215, 0.2, 0.72), "green": (128, 0.36, 0.72), "blue": (208, 0.5, 0.82)}


def paint_roof(im, change):
    if change is None:
        return im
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


def roofs():
    for name, change in ROOF_COLORS.items():
        tiles = [paint_roof(Image.open(f"{ROOFS}/red_roof_{i}.png").convert("RGBA"), change) for i in range(1, 21)]
        if change:
            os.makedirs(f"{ROOFS}/{name}", exist_ok=True)
            for i, tile in enumerate(tiles, 1):
                tile.save(f"{ROOFS}/{name}/{name}_roof_{i}.png")
        canopy(f"canopy_{name}", tiles)


def canopy(name, tiles):
    """Козырёк на двух столбах. Вынос 70 см: столбы стоят на столько же ближе к нам, чем стена."""
    reach = top_px(70)
    w = 5 * CELL
    # Стена касается земли на строке ground, столбы — на reach ниже
    c = Canvas(w, 176 + reach + 4)
    ground = 176
    for x in (18, w - 25):
        c.rect(x - 2, ground + reach - 2, x + 10, ground + reach + 2, SHADOW)
        c.framed(x, 46, x + 6, ground + reach, WOOD, WOOD_LINE)
        c.rect(x + 1, 47, x + 2, ground + reach - 1, WOOD_TOP)
        c.framed(x - 1, ground + reach - 7, x + 7, ground + reach, WOOD, WOOD_LINE)
        c.rect(x, ground + reach - 6, x + 6, ground + reach - 5, WOOD_TOP)
    c.framed(16, 43, w - 17, 51, WOOD, WOOD_LINE)
    c.rect(17, 44, w - 18, 45, WOOD_DARK)
    for i, (upper, lower) in enumerate(((13, 17), (14, 18), (14, 18), (14, 18), (16, 20))):
        c.im.alpha_composite(tiles[upper - 1], (i * CELL, 0))
        c.im.alpha_composite(tiles[lower - 1], (i * CELL, CELL))
    # Планка, которой козырёк примыкает к стене
    c.framed(12, 0, w - 13, 3, METAL, METAL_LINE)
    c.has_top = True
    c.save(name)


# ---------- Фасады ----------

def facade(name, pixel):
    """Как обои: 180 строк между верхом стены и землёй. Внизу цоколь, наверху тень от свеса крыши."""
    im = Image.new("RGB", (CELL, 180))
    for y in range(180):
        for x in range(CELL):
            if y >= 158:
                block = (x + (16 if (y - 158) // 11 % 2 else 0)) % 32
                k = "4f4a47" if (y - 158) % 11 == 0 or block == 0 else "7d7671" if (y - 158) % 11 == 1 else "6e6762"
            else:
                k = pixel(x, y)
            im.putpixel((x, y), tuple(int(k[i:i + 2], 16) for i in (0, 2, 4)))
    os.makedirs(WALLPAPERS, exist_ok=True)
    im.save(f"{WALLPAPERS}/{name}.png")
    im.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel.png")


def siding(base, light, line):
    return lambda x, y: line if y % 10 == 9 else light if y % 10 == 0 else base


def plaster(base, light, dark):
    speck = random.Random(5)
    spots = {(speck.randrange(32), speck.randrange(158)): speck.choice((light, light, dark)) for _ in range(150)}
    return lambda x, y: spots.get((x, y)) or spots.get((x - 1, y)) or base


def vertical_boards(base, light, line):
    return lambda x, y: line if x % 16 == 15 or y == 78 and x % 32 < 16 else light if x % 16 == 0 else base


def facades():
    facade("facade_cream", plaster("ab9a7f", "b5a58b", "a08f75"))
    facade("facade_white", siding("b0aca5", "bdb9b2", "8b8781"))
    facade("facade_ochre", plaster("a5844f", "b08f5a", "987846"))
    facade("facade_wood", vertical_boards("7c5f49", "8a6c54", "5c4536"))
    facade("facade_grey", plaster("85878a", "8f9194", "7a7c7f"))


# ---------- Крыльцо ----------

def porch():
    """Дощатая площадка глубиной 100 см и ступенька глубиной 28 см, высота каждой 14 см."""
    deep, step, riser = top_px(100), top_px(28), 9
    c = Canvas(4 * CELL, deep + step + riser * 2 + 4)
    front = deep + riser
    c.rect(18, front, 109, front + step + riser + 3, SHADOW)
    c.framed(16, front - 2, 111, front + step + riser, WOOD, WOOD_LINE)
    c.rect(17, front + 1, 110, front + step - 1, WOOD_TOP)
    c.rect(17, front + step, 110, front + step, WOOD_LINE)
    c.framed(0, 0, 127, front, WOOD, WOOD_LINE)
    c.rect(1, 1, 126, deep - 1, WOOD_TOP)
    for x in range(12, 127, 13):
        c.rect(x, 1, x, deep - 1, WOOD)
    c.rect(1, 1, 126, 5, WOOD)
    c.rect(1, deep, 126, deep, WOOD_LINE)
    c.has_top = True
    c.save("porch")

    # То же крыльцо со двора: ступенька за площадкой, её перед не виден
    c = Canvas(4 * CELL, deep + step)
    c.framed(16, 0, 111, step + 2, WOOD, WOOD_LINE)
    c.rect(17, 1, 110, step - 2, "746256")
    c.framed(0, step, 127, deep + step - 1, WOOD_TOP, WOOD_LINE)
    for x in range(12, 127, 13):
        c.rect(x, step + 1, x, deep + step - 2, WOOD)
    c.has_top = True
    c.save("porch_back")


def lantern():
    c = Canvas(16, 30)
    top = top_px(14)
    c.framed(6, 3, 9, 8, METAL_LOW, METAL_LINE)
    c.framed(2, 6, 13, 6 + top, METAL, METAL_LINE)
    c.rect(3, 7, 12, 8, METAL_HI)
    c.framed(3, 6 + top, 12, 24, "8d7f5c", METAL_LINE)
    c.rect(7, 7 + top, 8, 23, METAL_LOW)
    c.framed(4, 24, 11, 26, METAL_LOW, METAL_LINE)
    c.has_top = True
    c.save("porch_lamp")
    c = Canvas(16, 30)
    c.rect(4, 7 + top, 6, 23, "fff2c4")
    c.rect(9, 7 + top, 11, 23, "fff2c4")
    c.save("porch_lamp_glow", flat="свечение")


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

FENCES = {"white": ("bdb5ad", "a39b94", "837b76", "55504d"), "wood": ("8d6f55", "74583f", "5a4431", "38291e"), "green": ("66785c", "526349", "3f4d38", "27301f")}


def fences():
    """Штакетник высотой 90 см. Вдоль улицы виден анфас, вглубь — с торца: за ближней доской видны верхушки дальних."""
    height = 52
    for name, (light, base, dark, line) in FENCES.items():
        def picket(c, x, y, w, h):
            c.framed(x, y + 2, x + w - 1, y + h - 1, base, line)
            c.rect(x + 2, y, x + w - 3, y, line)
            c.rect(x + 1, y + 1, x + w - 2, y + 1, line)
            c.rect(x + 2, y + 1, x + w - 3, y + 2, light)
            c.rect(x + 1, y + 3, x + 1, y + h - 2, light)

        c = Canvas(CELL, height + 3)
        c.rect(0, height - 2, CELL - 1, height + 2, SHADOW)
        for y in (14, 36):
            c.rect(0, y, CELL - 1, y + 6, line)
            c.rect(0, y + 1, CELL - 1, y + 2, light)
            c.rect(0, y + 3, CELL - 1, y + 5, dark)
        for x in (2, 18):
            picket(c, x, 0, 12, height)
        c.has_top = True
        c.save(f"fence_{name}")

        c = Canvas(8, height + 16)
        for y in (0, 16):
            picket(c, 1, y, 6, height)
        c.has_top = True
        c.save(f"fence_{name}_side")

        # Столб с шапкой 12 на 12 см
        cap = top_px(12)
        c = Canvas(14, height + cap + 5)
        c.rect(1, height + cap, 13, height + cap + 4, SHADOW)
        c.framed(2, cap, 11, height + cap + 2, base, line)
        c.rect(3, cap, 4, height + cap + 1, light)
        c.framed(1, 0, 12, cap + 2, light, line)
        c.rect(2, cap, 11, cap + 1, base)
        c.has_top = True
        c.save(f"fence_{name}_post")


# ---------- Двор ----------

def mailbox():
    c = Canvas(CELL, 70)
    c.rect(11, 64, 24, 68, SHADOW)
    c.framed(13, 34, 18, 66, WOOD, WOOD_LINE)
    c.rect(14, 35, 15, 65, WOOD_TOP)
    front = c.box(5, 4, 26, 38, 17, ("6f8a9c", "5a7486", "4b6374"), "26343f")
    c.rect(7, 6, 24, 9, "8ba3b2")
    c.framed(9, front + 3, 22, front + 6, "26343f", "26343f")
    c.rect(19, front + 9, 21, front + 11, METAL_HI)
    # Красный флажок сбоку
    c.rect(27, 14, 27, 27, METAL_LINE)
    c.rect(27, 14, 30, 19, "a03a32")
    c.save("mailbox")


def bench():
    """Скамейка со спинкой, сиденье глубиной 45 см."""
    c = Canvas(3 * CELL, 74)
    seat = top_px(45)
    c.rect(5, 52, 91, 72, SHADOW)
    for x in (9, 81):
        c.framed(x, 4, x + 5, 30 + seat, METAL_LOW, METAL_LINE)
        c.framed(x, 30 + seat, x + 5, 70, METAL_LOW, METAL_LINE)
    for y in (2, 14):
        c.framed(3, y, 92, y + 9, WOOD, WOOD_LINE)
        c.rect(4, y + 1, 91, y + 2, WOOD_TOP)
    y = 27
    for i in range(3):
        c.framed(3, y + i * 8, 92, y + i * 8 + 8, WOOD_TOP, WOOD_LINE)
    c.framed(3, y + 24, 92, y + 29, WOOD, WOOD_LINE)
    c.has_top = True
    c.save("bench")


def barrel():
    c = Canvas(2 * CELL, 74)
    solid(c, lambda x, y: is_in_ellipse(x, y, 34, 62, 23, 11), SHADOW, lambda x, y: SHADOW)
    c.cylinder(31, 70, 42, 46, "5c6f80", "71869a", "7e93a6", "26323d")
    # Обручи повторяют круглый низ
    for y in (26, 40, 54):
        for x in range(11, 51):
            dy = round(10 * math.sqrt(max(0, 1 - ((x + 0.5 - 31) / 21) ** 2)))
            if y + dy > 24:
                c.dot(x, y + dy, "465768")
                c.dot(x, y + dy - 1, "8296a8")
    rim = 71 - 10.5 - 46
    solid(c, lambda x, y: is_in_ellipse(x, y, 31, rim, 21, 10.5), "26323d", lambda x, y: "7e93a6")
    solid(c, lambda x, y: is_in_ellipse(x, y, 31, rim + 1, 17, 8), "26323d", lambda x, y: "5f93b8" if (x + y * 3) % 11 else "9cc3dc")
    c.save("barrel")


def woodpile():
    """Поленница: торцы поленьев смотрят на нас, сверху видны сами поленья длиной 40 см."""
    c = Canvas(3 * CELL, 74)
    c.rect(3, 40, 94, 72, SHADOW)
    deep = top_px(40)
    bark, light, line = "5b4636", "a98a63", "33251c"
    for i in range(8):
        x = 3 + i * 11
        c.framed(x, 1, x + 11, 6 + deep, bark, line)
        c.rect(x + 3, 2, x + 5, 5 + deep, "76604c")
    for row in range(4):
        for i in range(8 - row % 2):
            cx, cy = 9 + i * 11 + (5 if row % 2 else 0), 6 + deep + 3 + row * 10
            solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, 6, 6), line,
                  lambda x, y: "c4a67c" if is_in_ellipse(x, y, cx - 1, cy - 1, 2, 2) else light if is_in_ellipse(x, y, cx, cy, 4, 4) else "8c6f4e")
    c.has_top = True
    c.save("woodpile")


def dog_house():
    """Конура глубиной 75 см: плоская крыша с наклоном к нам, под ней перед с лазом."""
    c = Canvas(2 * CELL + 32, 92)
    c.rect(10, 50, 86, 90, SHADOW)
    c.framed(13, 40, 82, 88, "8d6f55", "38291e")
    for x in range(24, 82, 12):
        c.rect(x, 41, x, 87, "74583f")
    solid(c, lambda x, y: is_in_ellipse(x, y, 48, 66, 15, 15) or 33 <= x < 63 and 66 <= y < 88, "38291e", lambda x, y: "211814")
    front = c.box(6, 0, 89, 75, 6, ("8a4a40", "a35c50", "6d372f"), "35191a")
    for y in range(9, front - 4, 9):
        c.rect(7, y, 88, y, "6d372f")
    c.rect(14, front + 5, 81, front + 8, "5a4431")
    # Миска
    c.cylinder(80, 91, 14, 2, METAL, METAL_HI, "5f93b8", METAL_LINE)
    c.save("dog_house")


def sandbox():
    c = Canvas(4 * CELL, 3 * CELL + 8)
    c.rect(3, 12, 126, 103, SHADOW)
    front = c.box(1, 0, 124, 150, 12, ("b39a66", "b39a66", WOOD), WOOD_LINE)
    end = front - 2
    rnd = random.Random(2)
    for _ in range(260):
        c.dot(rnd.randrange(8, 118), rnd.randrange(8, end - 6), rnd.choice(("c2aa76", "a28a58")))
    c.framed(1, 0, 124, 7, WOOD_TOP, WOOD_LINE)
    c.framed(1, end - 7, 124, end, WOOD_TOP, WOOD_LINE)
    for x in (1, 117):
        c.framed(x, 0, x + 7, end, WOOD_TOP, WOOD_LINE)
    c.rect(9, 8, 116, 11, "8f7849")
    # Куличи: горка песка с круглым низом
    for cx, cy, r in ((38, 44, 15), (58, 52, 9)):
        solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, r, r / 2) or is_in_ellipse(x, y, cx, cy - r * 0.4, r * 0.7, r * 0.6), "8f7849",
              lambda x, y: "cbb482" if x < cx else "b39a66")
    c.cylinder(88, 56, 16, 11, "a03a32", "c0564a", "6e2822", "4a1b18")
    c.path([(80, 45), (82, 38), (88, 36), (94, 38), (96, 45)], METAL_HI)
    c.path([(96, 66), (104, 60)], "c9a23c")
    c.rect(91, 65, 96, 69, "5f93b8")
    c.save("sandbox")


def clothesline():
    """Верёвка между столбами, бельё висит вертикально, сверху видны перекладины столбов глубиной 25 см."""
    c = Canvas(5 * CELL, 122)
    deep = top_px(25)
    for x in (4, 148):
        c.rect(x - 2, 114, x + 12, 120, SHADOW)
        c.framed(x, 4, x + 7, 118, WOOD, WOOD_LINE)
        c.rect(x + 1, 5, x + 2, 117, WOOD_TOP)
        c.framed(x - 2, 0, x + 9, deep, WOOD_TOP, WOOD_LINE)

    def rope(x):
        return round(9 + 6 * (1 - ((x - 79.5) / 69) ** 2))

    c.rect(24, 112, 134, 116, SHADOW)
    for x in range(12, 148):
        c.dot(x, rope(x) - 6, "8a8178")
        c.dot(x, rope(x), "b8aea2")
    for x0, w, h, fill, light, dark in ((20, 40, 66, "b9b1a9", "cbc1ba", "998e8a"), (66, 20, 38, "8a5a52", "a06e64", "6e4640"),
                                        (92, 14, 24, "5f7f95", "7896ab", "4a6679"), (110, 32, 58, "9aa38a", "aab39b", "7c866d")):
        for x in range(x0, x0 + w):
            y0, fold = rope(x), (x - x0) % 10
            end = y0 + h + (1 if fold in (3, 4, 5) else 0)
            for y in range(y0, end + 1):
                edge = x in (x0, x0 + w - 1) or y == end
                c.dot(x, y, "4b4541" if edge else light if fold < 3 or y < y0 + 3 else dark if fold > 7 else fill)
        for x in (x0 + 3, x0 + w - 5):
            c.rect(x, rope(x) - 2, x + 1, rope(x) + 3, "a98a63")
    c.has_top = True
    c.save("clothesline")


def beds():
    """Грядка с капустой в коробе глубиной 90 см и клумба с готовыми цветами."""
    c = Canvas(3 * CELL, 78)
    c.rect(3, 24, 95, 77, SHADOW)
    front = c.box(1, 14, 93, 90, 10, (SOIL, SOIL, WOOD), WOOD_LINE)
    end = front - 2
    c.framed(1, 14, 93, 18, WOOD_TOP, WOOD_LINE)
    c.framed(1, end - 4, 93, end, WOOD_TOP, WOOD_LINE)
    for x in (1, 89):
        c.framed(x, 14, x + 4, end, WOOD_TOP, WOOD_LINE)
    for y in (30, 48):
        for x in range(6, 89):
            c.dot(x, y + (x // 5 % 2), SOIL_HI)
            c.dot(x, y + 2 + (x // 5 % 2), SOIL_LINE)
    for y in (33, 52):
        for x in (10, 30, 50, 70):
            cabbage(c, x + 7, y)
    c.save("vegetable_bed")

    c = Canvas(3 * CELL, 44)
    solid(c, lambda x, y: is_in_ellipse(x, y, 48, 32, 46, 11), "6e6762", lambda x, y: SOIL)
    for i in range(24):
        a = i / 24 * 2 * math.pi
        x, y = 48 + 44 * math.cos(a), 32 + 9.5 * math.sin(a)
        solid(c, lambda px, py: is_in_ellipse(px, py, x, y, 4, 2.6), "544f4b", lambda px, py: "8f8781")
    pinks, others = flowers()
    for i, (x, y) in enumerate(((14, 31), (30, 28), (46, 29), (62, 27), (76, 30), (22, 38), (38, 39), (54, 38), (68, 38))):
        put(c, (pinks, others)[i % 2], x - 5, y)
    c.has_top = True
    c.save("flower_bed")


def cabbage(c, cx, cy):
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, 9, 6), "24381f", lambda x, y: "3d5a2e")
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy - 2, 6, 4.5), "3d5a2e", lambda x, y: "7f9c5c" if x < cx else "688a49")


def flowers():
    names = [os.path.basename(p)[:-4] for p in glob.glob("Assets/Sprites/**/flower*.png", recursive=True)]
    return find(next(n for n in names if n.startswith("flower_pink_"))), find(next(n for n in names if n.startswith("flowers 2")))


def chimney():
    """Кирпичная труба 60 на 50 см, сверху видно отверстие."""
    c = Canvas(44, 80)
    front = c.box(4, 2, 39, 50, 46, (BRICK_TOP, BRICK_HI, BRICK), BRICK_LINE)
    for row, y in enumerate(range(front + 9, front + 45, 6)):
        c.rect(5, y, 38, y, "644038")
        for x in range(8 + (6 if row % 2 else 0), 39, 12):
            c.rect(x, y, x, min(y + 5, front + 43), "644038")
    c.framed(1, 0, 42, front + 6, BRICK_TOP, BRICK_LINE)
    c.rect(2, front - 1, 41, front + 5, BRICK_HI)
    c.rect(1, front - 2, 42, front - 2, BRICK_LINE)
    c.framed(9, 6, 34, front - 8, "241a18", BRICK_LINE)
    c.rect(10, 7, 33, 10, "4a302b")
    c.save("chimney")


def roof_details():
    """Мансардное окно лежит на скате вровень с черепицей, рама выступает на 10 см. Антенна — трубка с прутьями поперёк."""
    c = Canvas(48, 60)
    c.rect(3, 6, 47, 59, SHADOW)
    front = c.box(1, 0, 44, 96, 4, ("5b6f7d", "5b6f7d", METAL_LOW), METAL_LINE)
    end = front - 2
    c.framed(1, 0, 44, end, METAL, METAL_LINE)
    c.rect(2, 1, 43, 2, METAL_HI)
    c.framed(6, 6, 39, end - 5, "5b6f7d", METAL_LINE)
    for x in range(7, 39):
        for y in range(7, end - 5):
            if (x + y) % 44 in (4, 5, 6, 7, 8, 11, 12):
                c.dot(x, y, "8ba0ad")
    c.save("skylight")

    c = Canvas(48, 66)
    c.framed(22, 6, 25, 65, METAL_HI, METAL_LINE)
    c.framed(3, 14, 44, 16, METAL_HI, METAL_LINE)
    # Прутья уходят вглубь: сверху видна их длина
    for i, x in enumerate(range(5, 44, 6)):
        reach = top_px(26 - i * 2)
        c.rect(x, 15 - reach // 2, x + 1, 15 + reach // 2, METAL_HI)
        c.rect(x + 1, 15 - reach // 2, x + 1, 15 + reach // 2, METAL_LINE)
    c.has_top = True
    c.save("antenna")


def driveway():
    """Бетонные плиты метр на метр, рисунок на две клетки."""
    rnd = random.Random(4)
    im = Image.new("RGB", (64, 64))
    for y in range(64):
        for x in range(64):
            k = 0.78 if x % 64 == 63 or y % 64 == 63 else 1.08 if x % 64 == 0 or y % 64 == 0 else rnd.choice((1, 1, 1, 1, 0.97, 1.03))
            im.putpixel((x, y), tuple(round(v * k) for v in (0x8c, 0x88, 0x82)))
    crack = [(12, 0), (15, 9), (11, 17), (18, 26), (17, 33)]
    for (x0, y0), (x1, y1) in zip(crack, crack[1:]):
        for i in range(y1 - y0):
            im.putpixel((round(x0 + (x1 - x0) * i / (y1 - y0)), y0 + i), (0x6b, 0x67, 0x62))
    for i in range(4):
        im.crop((i % 2 * 32, 32 - i // 2 * 32, i % 2 * 32 + 32, 64 - i // 2 * 32)).save(f"{draw.OUT}/driveway_{i}.png")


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
    sandbox()
    clothesline()
    beds()
    chimney()
    roof_details()
    driveway()
    eaves_shadow()
