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

INK, PAPER = "000000", "ffffff"


def outlined(c, cells):
    for p in cells:
        c.dot(*p, PAPER)
    c.edge(cells, INK, INK)


def break_door(c):
    """Дверь треснула пополам: верх сдвинут, от замка летят щепки."""
    for shape in (poly((6, 2), (22, 2), (22, 13), (18, 16), (15, 12), (11, 17), (6, 14)), poly((4, 18), (9, 21), (13, 16.5), (16, 20.5), (20, 17), (20, 31), (4, 31))):
        outlined(c, c.cells(shape))
    c.rect(19, 9, 20, 10, INK)
    # Филёнка: по ней видно, что это дверь
    c.line([(9, 12), (9, 5), (16, 5), (16, 10)], INK)
    c.line([(7, 23), (7, 28), (14, 28), (14, 22)], INK)
    for (xa, ya), (xb, yb) in (((25, 11), (28, 8)), ((25, 16), (29, 16)), ((25, 21), (28, 24))):
        outlined(c, {(round(xa + (xb - xa) * k / 5), round(ya + (yb - ya) * k / 5) + a) for k in range(6) for a in (0, 1)})


def clean_up(c):
    """Метла наискось, рядом пыль."""
    outlined(c, c.cells(poly((27, 1), (30, 4), (17, 17), (14, 14))))
    outlined(c, c.cells(poly((12, 12), (19, 19), (14, 29), (2, 17))))
    c.line([(10, 14), (17, 21)], INK)
    for a, b in (((8, 17), (5, 19)), ((11, 19), (8, 22)), ((13, 22), (11, 25))):
        c.line([a, b], INK)
    for x, y in ((21, 27), (25, 24), (27, 28)):
        outlined(c, {(x + a, y + b) for a in (0, 1) for b in (0, 1)})


def icon(name, draw_it):
    c = Sheet(32, 32)
    draw_it(c)
    pixels.save(c.image(), f"{OUT}/Icons/{name}.png", ppu=48)


if __name__ == "__main__":
    for item in FRAMES:
        frame(item)
    crack("crack_1", FIRST, [(50, 62), (55, 64), (54, 73), (49, 72)])
    crack("crack_2", SECOND, [(46, 58), (54, 60), (57, 66), (55, 77), (48, 75), (49, 68)])
    icon("icon_break_door", break_door)
    icon("icon_clean", clean_up)
