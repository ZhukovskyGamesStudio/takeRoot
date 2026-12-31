"""Выбитые двери: косяки без полотна, трещины поверх полотна, значки «выломать» и «убрать».

Запуск из корня: python Tools/ArtGeneration/broken_doors.py. Косяк берётся из готовой двери, исходник только читается."""
import os
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import pixels
from pixels import Sheet, poly
from yard import shade

OUT = os.environ.get("LOOT_OUT", "Assets/Sprites/Generated/Loot")
SRC = "Assets/Sprites/Generated"

# Дверь, проём в ней (x0, y0, x1), тон дерева или краски, петли на косяке, из чего полотно
FRAMES = {"frame_shop": ("Street/shop_door", (4, 5, 59), "5b6f66", (), "glass"),
          "frame_shed": ("Street/shed_door_grey", (6, 7, 57), "8d8071", (26, 96), "wood"),
          "frame_storage": ("Basement/storage_door_1", (6, 7, 57), "7d6450", (18, 106), "wood"),
          "frame_metal": ("Basement/basement_door_inner", (5, 6, 58), "744c42", (19, 105), "metal"),
          "frame_gate": ("Street/gate_green", (5, 6, 154), "55694f", (25, 99), "metal")}
STEEL = "2f2f33", "55565c", "74767b", "9a9ca0"


def shard(c, points, tone):
    """Обломок на полу: плоский, верх светлый, снизу тёмная кромка."""
    cells = c.fill(poly(*points), tone)
    for x, y in cells:
        if (x, y - 1) not in cells:
            c.dot(x, y, shade(tone, 1.22))
    c.edge(cells, shade(tone, 0.5), shade(tone, 0.38))


def torn(c, x, y, way, tone, tall=13):
    """Косяк расщеплён там, где вырвало замок: свежие светлые щепки торчат в проём."""
    for k in range(tall):
        long = (1, 2, 4, 3, 5, 2, 3, 6, 4, 2, 3, 1, 1)[k]
        for i in range(long):
            c.dot(x + way * i, y + k, shade(tone, 0.45) if i == long - 1 else shade(tone, 1.45 if k % 2 else 1.25))


def hinge(c, x, y, way):
    """Петля осталась на косяке, свободная половина отогнута вниз."""
    c.rect(min(x, x + way * 3), y, max(x, x + way * 3), y + 8, STEEL[0])
    c.rect(min(x + way, x + way * 2), y + 1, max(x + way, x + way * 2), y + 7, STEEL[2])
    for k in range(6):
        c.col(x + way * (3 + k), y + 2 + k, y + 6 + k, STEEL[0])
        c.col(x + way * (3 + k), y + 3 + k, y + 5 + k, STEEL[3] if k < 3 else STEEL[2])


def meta_like(source):
    """Опора та же, что у двери: косяк встаёт на её место без сдвига."""
    text = open(f"{SRC}/{source}.png.meta", encoding="utf-8").read()
    if "\n  alignment: 0" in text:
        return None
    line = next(k for k in text.splitlines() if k.strip().startswith("spritePivot:"))
    x, y = line.split("{x:")[1].rstrip("}").split(", y:")
    return float(x), float(y)


def frame(name):
    source, (x0, y0, x1), tone, hinges, kind = FRAMES[name]
    im = Image.open(f"{SRC}/{source}.png").convert("RGBA")
    w, h = im.size
    px = im.load()
    for y in range(y0, h):
        for x in range(x0, x1 + 1):
            px[x, y] = (0, 0, 0, 0)
    c = Sheet(w, h)
    for x in (x0, x1):
        c.col(x, y0, h - 1, shade(tone, 0.4))
    c.row(y0, x0, x1, shade(tone, 0.4))
    for y in hinges:
        hinge(c, x0, y, 1)
        if name == "frame_gate":
            hinge(c, x1, y, -1)
    if kind == "wood":
        torn(c, x1, 58, -1, tone)
        shard(c, [(9, 122), (22, 119), (23, 121), (11, 126)], shade(tone, 1.1))
        shard(c, [(44, 124), (50, 120), (56, 122), (53, 126)], shade(tone, 0.95))
        shard(c, [(29, 125), (37, 123), (38, 125), (31, 127)], tone)
    elif kind == "metal":
        if name == "frame_metal":
            # Ответная планка замка вырвана и держится одним краем
            c.rect(x1 - 3, 60, x1, 70, STEEL[0])
            c.rect(x1 - 2, 61, x1 - 1, 69, STEEL[2])
            c.line([(x1 - 4, 70), (x1 - 8, 75)], STEEL[0], 3)
            c.line([(x1 - 4, 71), (x1 - 7, 75)], STEEL[3])
        else:
            shard(c, [(72, 121), (88, 119), (91, 122), (76, 125)], STEEL[2])
        shard(c, [(10, 123), (21, 121), (24, 124), (13, 126)], tone)
    else:
        for points in ([(8, 126), (15, 123), (17, 128)], [(20, 127), (27, 123), (29, 128)], [(38, 124), (43, 122), (46, 127), (40, 128)], [(50, 127), (55, 123), (56, 128)]):
            shard(c, points, "7f9896")
    im.alpha_composite(c.image())
    pixels.save(im, f"{OUT}/Doors/{name}.png", meta_like(source))


def frame_door():
    """Обычная дверь: наличник стоит сам по себе, поэтому здесь только петли, щепки и обломки."""
    tone = "7b6348"
    c = Sheet(64, 133)
    for y in (24, 108):
        hinge(c, 0, y, 1)
    torn(c, 63, 62, -1, tone)
    shard(c, [(5, 126), (18, 123), (19, 125), (7, 130)], shade(tone, 1.1))
    shard(c, [(43, 128), (50, 124), (57, 126), (53, 130)], shade(tone, 0.95))
    pixels.save(c.image(), f"{OUT}/Doors/frame_door.png", (0.25, 16 / 133))


def doorway_shade(name, wide):
    """Темнота за открытым проёмом: у порога на полу лежит дневной свет, дальше комната тонет."""
    tall = 133
    im = Image.new("RGBA", (wide, tall), (0, 0, 0, 0))
    px = im.load()
    for y in range(tall):
        up = tall - 1 - y
        for x in range(wide):
            aside = min(x, wide - 1 - x)
            # Свет падает на пол трапецией: чем дальше от порога, тем она уже
            reach = 34 if aside > 6 + min(up, 40) // 3 else 12
            far = up - reach
            alpha = 60 if far < 0 else 135 if far < 14 else 185 if far < 34 else 215
            px[x, y] = (0x12, 0x10, 0x16, alpha)
    pixels.save(im, f"{OUT}/Doors/{name}.png", (16 / wide, 16 / tall))


# ---------- Трещины ----------

DEEP, RIM = (0x14, 0x0E, 0x0C, 255), (0xFF, 0xF0, 0xDC, 70)
FIRST = [[(51, 66), (45, 60), (42, 50), (36, 44), (35, 37)], [(45, 60), (38, 62), (33, 58)], [(51, 71), (46, 78), (47, 88), (43, 95)], [(46, 78), (39, 82)]]
SECOND = FIRST + [[(35, 37), (29, 31), (30, 22), (25, 14)], [(33, 58), (24, 60), (18, 54), (15, 54)], [(39, 82), (31, 85), (26, 94), (18, 97)],
                  [(43, 95), (44, 100)], [(24, 60), (21, 69), (16, 73)], [(29, 31), (20, 33)]]


def crack(name, lines, hole):
    """Левее и ниже ручки и замка: они перед полотном, трещина их не закрывает."""
    c = Sheet(64, 128)
    lines, hole = [[(x - 7, y + 15) for x, y in line] for line in lines], [(x - 7, y + 15) for x, y in hole]
    dark = c.cells(poly(*hole))
    for i, line in enumerate(lines):
        for n, ((xa, ya), (xb, yb)) in enumerate(zip(line, line[1:])):
            steps = max(abs(xb - xa), abs(yb - ya))
            for k in range(steps + 1):
                x, y = round(xa + (xb - xa) * k / steps), round(ya + (yb - ya) * k / steps)
                dark.add((x, y))
                # У замка трещина шире, к концу тоньше
                if n == 0 and i < 4:
                    dark.add((x + 1, y))
    for x, y in dark:
        c.dots(RIM, (x + 1, y), (x, y + 1))
    for p in dark:
        c.dot(*p, DEEP)
    pixels.save(c.image(), f"{OUT}/Doors/{name}.png")


# ---------- Значки ----------

# Как у невыбранных приказов художника (UI/Commands/*_plant): один цвет, клетка рисунка 2 × 2 пикселя
OLIVE = "55573d"
BREAK_DOOR = """
.###.######.....
.#..#.....#.....
.#..#.....#..##.
.#...#....#.##..
.#...##...#.....
.#....#...#.....
.#...#....#.....
.#..#..##.#.####
.#..#..##.#.####
.#.#......#.....
.##.......#.....
.#........#.##..
.#........#..##.
.#........#.....
.#........#.....
.##########.....
"""
CLEAN = """
..............##
.............###
............###.
...........###..
..........###...
.....#...###....
....###.###.....
...#####.#......
..#######.......
.#..######......
#..#..####......
.##..#..#.......
...##..#...##...
.....##....##...
..............##
..............##
"""


def icon(name, drawing):
    c = Sheet(32, 32)
    for y, line in enumerate(drawing.split()):
        for x, k in enumerate(line):
            if k == "#":
                c.rect(x * 2, y * 2, x * 2 + 1, y * 2 + 1, OLIVE)
    pixels.save(c.image(), f"{OUT}/Icons/{name}.png", ppu=48)


if __name__ == "__main__":
    for item in FRAMES:
        frame(item)
    frame_door()
    doorway_shade("doorway_shade", 64)
    crack("crack_1", FIRST, [(50, 62), (55, 64), (54, 73), (49, 72)])
    crack("crack_2", SECOND, [(46, 58), (54, 60), (57, 66), (55, 77), (48, 75), (49, 68)])
    icon("icon_break_door", BREAK_DOOR)
    icon("icon_clean", CLEAN)
