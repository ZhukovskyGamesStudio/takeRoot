"""Мелкие предметы от руки: пятна тона многоугольниками, круглые тела со светом, обводка тоньше сверху и темнее снизу."""
import math
import os
import re
import uuid
import guard  # не даёт писать поверх нарисованного
from PIL import Image

SHADOW = (0, 0, 0, 65)
SIDES = ((1, 0), (-1, 0), (0, 1), (0, -1))


def color(c):
    return c if isinstance(c, tuple) else tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def is_in_poly(points, x, y):
    inside, j = False, len(points) - 1
    for i in range(len(points)):
        (xi, yi), (xj, yj) = points[i], points[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            inside = not inside
        j = i
    return inside


def poly(*points):
    return lambda x, y: is_in_poly(points, x, y)


def oval(cx, cy, rx, ry):
    return lambda x, y: ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1


def any_of(*shapes):
    return lambda x, y: any(s(x, y) for s in shapes)


def minus(a, b):
    return lambda x, y: a(x, y) and not b(x, y)


class Sheet:
    def __init__(self, w=32, h=32):
        self.w, self.h, self.px = w, h, {}

    def dot(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            if c is None:
                self.px.pop((x, y), None)
            else:
                self.px[x, y] = color(c)

    def dots(self, c, *points):
        for x, y in points:
            self.dot(x, y, c)

    def row(self, y, x0, x1, c):
        for x in range(x0, x1 + 1):
            self.dot(x, y, c)

    def col(self, x, y0, y1, c):
        for y in range(y0, y1 + 1):
            self.dot(x, y, c)

    def rect(self, x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            self.row(y, x0, x1, c)

    def line(self, points, c, width=1):
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            n = max(abs(x1 - x0), abs(y1 - y0), 1)
            for i in range(int(n) + 1):
                x, y = round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n)
                for k in range(width):
                    self.dot(x, y + k, c)

    def cells(self, shape):
        return {(x, y) for y in range(self.h) for x in range(self.w) if shape(x + 0.5, y + 0.5)}

    def fill(self, shape, c, inside=None):
        """inside — красить только там, где уже есть такое пятно."""
        cells = self.cells(shape)
        if inside is not None:
            cells &= inside
        for p in cells:
            self.px[p] = color(c)
        return cells

    def edge(self, cells, top, bottom, out=True):
        """Обводка пятна: сверху и слева светлее, снизу темнее, как у вещей художника."""
        for x, y in sorted(cells):
            for a, b in SIDES:
                n = (x + a, y + b)
                if n in cells:
                    continue
                spot = n if out else (x, y)
                self.dot(*spot, bottom if b > 0 or a > 0 and b == 0 and (x, y + 3) not in cells else top)

    def ball(self, cx, cy, rx, ry, ramp, light=(-0.45, -0.75), steps=None):
        """Круглое тело: тон по наклону к свету. ramp — от тёмного к светлому."""
        cells = self.cells(oval(cx, cy, rx, ry))
        for x, y in cells:
            u, v = (x + 0.5 - cx) / rx, (y + 0.5 - cy) / ry
            w = math.sqrt(max(0, 1 - u * u - v * v))
            lit = u * light[0] + v * light[1] + w * 0.55
            k = (lit + 0.75) / 1.75
            self.px[x, y] = color(ramp[max(0, min(len(ramp) - 1, int(k * len(ramp))))])
        return cells

    def image(self):
        im = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        for p, c in self.px.items():
            im.putpixel(p, c)
        return im


def with_shadow(im, solid=None):
    """Тень вещи на земле: тот же силуэт строкой ниже, как в WithShadow. solid — то же без свечения, оно тени не даёт."""
    solid = solid or im
    out = im.copy()
    for y in range(im.height - 1, 0, -1):
        for x in range(im.width):
            if im.getpixel((x, y))[3] == 0 and solid.getpixel((x, y - 1))[3] == 255:
                out.putpixel((x, y), SHADOW)
    return out


SAMPLE = "Assets/Sprites/GameResources/Flat/planks.png.meta"


<<<<<<< HEAD
def save(im, path, pivot=None):
=======
def save(im, path, pivot=None, ppu=32):
>>>>>>> sv-art
    """Картинка и .meta с настройками готового спрайта: 32 px на клетку, Point, без сжатия. pivot — доли, None — центр."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im.save(path)
    folder = os.path.dirname(path)
    while folder.startswith("Assets") and not os.path.exists(folder + ".meta"):
        with open(folder + ".meta", "w", newline="\n") as f:
            f.write(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
                    "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
        folder = os.path.dirname(folder)
    guid = uuid.uuid4().hex
    if os.path.exists(path + ".meta"):
        with open(path + ".meta") as f:
            guid = next(line.split()[1] for line in f if line.startswith("guid:"))
    with open(SAMPLE) as f:
        text = f.read()
    # У образца свой список вырезанных кусков, новой картинке он не нужен
    text = re.sub(r"  internalIDToNameTable:.*?  externalObjects", "  internalIDToNameTable: []\n  externalObjects", text, flags=re.S)
    text = re.sub(r"    sprites:\n.*?\n    outline", "    sprites: []\n    outline", text, flags=re.S)
    text = re.sub(r"guid: \w+", "guid: " + guid, text, count=1)
    text = re.sub(r"spriteID: \w+", "spriteID: " + uuid.uuid5(uuid.NAMESPACE_OID, guid).hex, text)
<<<<<<< HEAD
=======
    text = text.replace("spritePixelsToUnits: 32", f"spritePixelsToUnits: {ppu}")
>>>>>>> sv-art
    if pivot:
        text = text.replace("  alignment: 0", "  alignment: 9", 1)
        text = re.sub(r"  spritePivot: .*", f"  spritePivot: {{x: {pivot[0]}, y: {pivot[1]}}}", text, count=1)
    with open(path + ".meta", "w", newline="\n") as f:
        f.write(text)
