"""Увеличитель для осмотра спрайта: мелкие детали на целой картинке модель не различает.
Запуск из корня: python Tools/ArtGeneration/look.py рисунок.png папка
whole.png — спрайт целиком и в размере игры; part_*.png — куски по 32 px крупно, с координатами;
fills.png — одноцветные заливки, пронумерованы от крупной к мелкой; fills.txt — их цвет и площадь;
colors.png — где лежит каждый из восьми главных цветов."""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

GRASS = (104, 131, 46, 255)
PART, OVERLAP, ZOOM = 32, 6, 28
MARKS = ("ff3b30", "0a84ff", "ffd60a", "bf5af2", "64d2ff", "ff9f0a", "ff2d92", "30d158")


def load(path):
    im = Image.open(path).convert("RGBA")
    return im.crop(im.getbbox())


def on_grass(im):
    out = Image.new("RGBA", im.size, GRASS)
    out.alpha_composite(im)
    return out


def fills(im):
    px, seen, found = im.load(), set(), []
    for start in ((x, y) for y in range(im.height) for x in range(im.width)):
        if start in seen or px[start][3] == 0:
            continue
        stack, area = [start], []
        seen.add(start)
        while stack:
            x, y = stack.pop()
            area.append((x, y))
            for n in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= n[0] < im.width and 0 <= n[1] < im.height and n not in seen and px[n] == px[start]:
                    seen.add(n)
                    stack.append(n)
        found.append((px[start], area))
    return sorted(found, key=lambda f: -len(f[1]))


def layer(im, value):
    """Где лежит один цвет: белое — он, серое — остальной рисунок."""
    out = Image.new("RGB", im.size, (40, 40, 40))
    px, src = out.load(), im.load()
    for y in range(im.height):
        for x in range(im.width):
            px[x, y] = (255, 255, 255) if src[x, y] == value else (90, 90, 90) if src[x, y][3] else (40, 40, 40)
    return out


def main(path, out):
    os.makedirs(out, exist_ok=True)
    im = load(path)
    big, small = on_grass(im), ImageFont.truetype("arial.ttf", 15)
    zoom = max(1, 1100 // max(im.size))
    whole = Image.new("RGBA", (im.width * (zoom + 1) + 40, im.height * zoom + 20), GRASS)
    whole.paste(big.resize((im.width * zoom, im.height * zoom), Image.NEAREST), (10, 10))
    whole.paste(big, (im.width * zoom + 30, 10))
    whole.save(out + "/whole.png")
    step = PART - OVERLAP
    for top in range(0, max(1, im.height - OVERLAP), step):
        for left in range(0, max(1, im.width - OVERLAP), step):
            box = (left, top, min(left + PART, im.width), min(top + PART, im.height))
            part = big.crop(box)
            sheet = Image.new("RGBA", (part.width * ZOOM + 34, part.height * ZOOM + 24), (25, 25, 25, 255))
            sheet.paste(part.resize((part.width * ZOOM, part.height * ZOOM), Image.NEAREST), (34, 24))
            draw = ImageDraw.Draw(sheet)
            for i in range(0, part.width, 4):
                draw.text((36 + i * ZOOM, 3), str(left + i), fill="white", font=small)
            for i in range(0, part.height, 4):
                draw.text((3, 26 + i * ZOOM), str(top + i), fill="white", font=small)
            sheet.save(out + "/part_y%02d_x%02d.png" % (top, left))
    zoom = max(1, 1100 // max(im.size))
    grey = on_grass(im).convert("L").convert("RGBA").resize((im.width * zoom, im.height * zoom), Image.NEAREST)
    draw, total = ImageDraw.Draw(grey), sum(len(a) for _, a in fills(im))
    lines = ["размер %d x %d, непрозрачных пикселей %d" % (im.width, im.height, total),
             "номер | цвет, прозрачность | пикселей | % рисунка | x от-до, y от-до"]
    for number, (value, area) in enumerate(fills(im)[:16], 1):
        mark = "#" + MARKS[(number - 1) % len(MARKS)]
        for x, y in area:
            draw.rectangle((x * zoom, y * zoom, (x + 1) * zoom - 1, (y + 1) * zoom - 1), fill=mark)
        xs, ys = [p[0] for p in area], [p[1] for p in area]
        lines.append("%d | %02x%02x%02x, %d | %d | %.1f | %d-%d, %d-%d" % (
            (number,) + value + (len(area), 100 * len(area) / total, min(xs), max(xs), min(ys), max(ys))))
    for number, (_, area) in enumerate(fills(im)[:16], 1):
        x, y = area[len(area) // 2]
        draw.text((x * zoom, y * zoom - 4), str(number), fill="white", font=ImageFont.truetype("arialbd.ttf", 22),
                  stroke_width=2, stroke_fill="black")
    totals = {}
    for value, area in fills(im):
        totals[value] = totals.get(value, 0) + len(area)
    top = sorted(totals.items(), key=lambda t: -t[1])[:8]
    zoom, gap = max(1, 480 // max(im.size)), 30
    cell = (im.width * zoom + 10, im.height * zoom + gap)
    colors = Image.new("RGB", (cell[0] * 3, cell[1] * 3), (0, 0, 0))
    draw = ImageDraw.Draw(colors)
    lines += ["", "цвет | пикселей всего | % рисунка"]
    for i, (value, count) in enumerate(top):
        name = "%02x%02x%02x" % value[:3] + ("" if value[3] == 255 else " прозр. %d" % value[3])
        x, y = i % 3 * cell[0], i // 3 * cell[1]
        draw.text((x + 4, y + 6), "%s  %.0f%%" % (name, 100 * count / total), fill="white", font=small)
        colors.paste(layer(im, value).resize((im.width * zoom, im.height * zoom), Image.NEAREST), (x, y + gap))
        lines.append("%s | %d | %.1f" % (name, count, 100 * count / total))
    colors.save(out + "/colors.png")
    grey.save(out + "/fills.png")
    with open(out + "/fills.txt", "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2].rstrip("/\\"))
