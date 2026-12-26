"""Лист для проверки наклона: новые рисунки в одном масштабе с готовой мебелью.

python Tools/ArtGeneration/check_sheet.py out.png [имена внутри Generated; без имён — все, кроме Styles]"""
import glob
import sys
from PIL import Image

FURNITURE = "Assets/Sprites/Furniture"
REFERENCES = "stove", "drawer", "shelves", "table_2"
SCALE, WIDTH, GAP = 3, 1500, 10

names = sys.argv[2:]
paths = [f"{FURNITURE}/Generated/{n}.png" for n in names] if names else \
    sorted(glob.glob(f"{FURNITURE}/Generated/*.png") + glob.glob(f"{FURNITURE}/Generated/WallItems/*.png"))
placed, x, y, row = [], GAP, GAP, 0
for path in [f"{FURNITURE}/{n}.png" for n in REFERENCES] + paths:
    im = Image.open(path).convert("RGBA")
    im = im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)
    if x + im.width > WIDTH - GAP:
        x, y, row = GAP, y + row + GAP, 0
    placed.append((im, x, y))
    x, row = x + im.width + GAP, max(row, im.height)
sheet = Image.new("RGB", (WIDTH, y + row + GAP), (144, 133, 119))
for im, px, py in placed:
    sheet.paste(im, (px, py), im)
sheet.save(sys.argv[1])
