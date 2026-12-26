"""Слепой тест: мои рисунки вперемешку с работами художника, без подписей.
Запуск из корня: python Tools/ArtGeneration/blind_test.py папка сид рисунок.png [рисунок.png ...]
Кладёт sheet.png (показать экзаменаторам) и рядом с папкой ключ папка_key.json (им не показывать)."""
import json
import os
import random
import sys
from PIL import Image, ImageDraw, ImageFont

FURNITURE = "Assets/Sprites/Furniture/"
ARTIST = [FURNITURE + name + ".png" for name in (
    "crate", "Buildable/big_box", "Buildable/small_box", "Buildable/craftingTable", "garage_table",
    "table_1", "tv_table", "office_table_1", "garbage_box_1", "garbage_box_2")]
GRASS, WIDTH = (104, 131, 46, 255), 1500

out, seed, mine = sys.argv[1].rstrip("/\\"), int(sys.argv[2]), sys.argv[3:]
items = [(path, "mine") for path in mine] + [(path, "artist") for path in ARTIST]
random.Random(seed).shuffle(items)
placed, x, y, row = [], 10, 10, 0
for path, _ in items:
    im = Image.open(path).convert("RGBA")
    im = im.crop(im.getbbox())
    zoom = 4 if max(im.size) < 100 else 3
    im = im.resize((im.width * zoom, im.height * zoom), Image.NEAREST)
    if x + im.width > WIDTH - 10:
        x, y, row = 10, y + row + 20, 0
    placed.append((im, x, y))
    x, row = x + im.width + 25, max(row, im.height + 30)
sheet = Image.new("RGBA", (WIDTH, y + row + 10), GRASS)
draw, font = ImageDraw.Draw(sheet), ImageFont.truetype("arialbd.ttf", 26)
for number, (im, x, y) in enumerate(placed, 1):
    draw.text((x, y), str(number), fill="white", font=font)
    sheet.alpha_composite(im, (x, y + 30))
os.makedirs(out, exist_ok=True)
sheet.save(out + "/sheet.png")
with open(out + "_key.json", "w", encoding="utf-8") as f:
    json.dump({n: (os.path.basename(p), who) for n, (p, who) in enumerate(items, 1)}, f, ensure_ascii=False, indent=1)
