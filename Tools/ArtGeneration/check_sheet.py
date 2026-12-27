"""Лист для проверки: в верхнем ряду готовый арт, ниже новые рисунки в том же масштабе с подписями.

python Tools/ArtGeneration/check_sheet.py out.png папка_или_файл ...   (без путей — все нарисованное, кроме стилей)"""
import glob
import os
import sys
from PIL import Image, ImageDraw

FURNITURE = "Assets/Sprites/Furniture"
REFERENCES = "stove", "drawer", "table_1", "tv_table", "sofa_1", "bath", "garbage_box_1", "crate", "bush"
SCALE, WIDTH, GAP, LABEL = 3, 1560, 12, 14


def find(name):
    return next(p for p in glob.glob("Assets/Sprites/**/*.png", recursive=True) if os.path.basename(p) == name + ".png")


def add_rows(placed, paths, y):
    x, row = GAP, 0
    for path in paths:
        im = Image.open(path).convert("RGBA")
        im = im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)
        if x + im.width > WIDTH - GAP and x > GAP:
            x, y, row = GAP, y + row + GAP + LABEL, 0
        placed.append((im, x, y, os.path.basename(path)[:-4]))
        x, row = x + max(im.width, 90) + GAP, max(row, im.height)
    return y + row + GAP + LABEL


sources = sys.argv[2:] or ["Assets/Sprites/Generated/Furniture", "Assets/Sprites/Generated/Furniture/WallItems", "Assets/Sprites/Generated/Yard"]
paths = [p for s in sources for p in (sorted(glob.glob(f"{s}/*.png")) if os.path.isdir(s) else [s])]
placed = []
line = add_rows(placed, [find(n) for n in REFERENCES if any(glob.glob(f"Assets/Sprites/**/{n}.png", recursive=True))], GAP)
bottom = add_rows(placed, paths, line + GAP)
sheet = Image.new("RGB", (WIDTH, bottom), (122, 122, 104))
draw = ImageDraw.Draw(sheet)
for im, x, y, name in placed:
    sheet.paste(im, (x, y), im)
    draw.text((x, y + im.height + 1), name, fill="white")
draw.line((0, line, WIDTH, line), fill="white", width=3)
sheet.save(sys.argv[1])
