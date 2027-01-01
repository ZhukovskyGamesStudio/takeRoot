"""Светофоры города: лицо — копия рисунка художника, изнанка и вид сбоку собраны из его же цветов и стойки."""
import guard
import os
from PIL import Image, ImageDraw

ROOT = guard.ROOT
SOURCE = os.path.join(ROOT, "Assets/Sprites/Furniture")
OUT = os.path.join(ROOT, "Assets/Sprites/Generated/Street")
WIDE, TALL, SKIRT = 64, 214, 6
# Левый край светофора шириной 27: стойка встаёт ровно на середину двух клеток
LEFT, POLE = 18, (27, 36)
EDGE, TOP, FACE, SEAM, LIGHT, HOOD = (35, 33, 32, 255), (45, 50, 58, 255), (54, 59, 71, 255), (70, 75, 94, 255), (116, 117, 134, 255), (62, 67, 83, 255)
CLAMP, CLAMP_DARK = (95, 103, 112, 255), (69, 77, 82, 255)
SECTIONS = (18, 42, 66)


def source(name):
    return Image.open(os.path.join(SOURCE, name)).convert("RGBA")


def blank():
    im = Image.new("RGBA", (WIDE, TALL))
    # Тень на земле под стойкой
    ImageDraw.Draw(im).ellipse((22, TALL - 12, 42, TALL - 3), fill=(0, 0, 0, 60))
    return im


def front(name):
    im, art = blank(), source(name)
    im.alpha_composite(art, (LEFT - (art.width - 27) // 2, TALL - SKIRT - art.height))
    return im


def pole(im, top=0):
    """Стойка художника без головы: ровный кусок повторён доверху."""
    art = source("traffic_light.png")
    post, cap, foot = art.crop((9, 92, 18, 93)), art.crop((9, 0, 18, 8)), art.crop((9, 200, 18, 208))
    for y in range(top, 200):
        im.alpha_composite(post, (POLE[0], y))
    im.paste(Image.new("RGBA", (9, 8)), (POLE[0], top))
    im.alpha_composite(cap, (POLE[0], top))
    im.alpha_composite(foot, (POLE[0], 200))


def head(d, x0, x1, top):
    """Корпус: крышка сверху со скруглёнными углами, три секции с рёбрами между ними."""
    d.rectangle((x0, top, x1, top + 80), fill=EDGE)
    d.rectangle((x0, top + 1, x1, top + 9), fill=TOP)
    d.rectangle((x0 + 1, top, x1 - 1, top), fill=TOP)
    for x in (x0, x1):
        d.point((x, top), fill=(0, 0, 0, 0))
    d.rectangle((x0 + 1, top + 1, x1 - 1, top + 8), fill=SEAM)
    d.rectangle((x0 + 1, top + 9, x1 - 1, top + 9), fill=LIGHT)
    d.rectangle((x0 + 1, top + 10, x1 - 1, top + 79), fill=FACE)
    for y in SECTIONS[1:]:
        d.rectangle((x0 + 1, top + y - 10, x1 - 1, top + y - 10), fill=SEAM)


def back():
    """Сзади стойка перед корпусом, держат её два хомута."""
    im = blank()
    d = ImageDraw.Draw(im)
    head(d, LEFT, LEFT + 26, 8)
    # Крышки секций: плоские, с одной защёлкой
    for y in SECTIONS:
        d.rectangle((LEFT + 3, y + 4, LEFT + 23, y + 17), outline=EDGE)
        d.line((LEFT + 3, y + 4, LEFT + 23, y + 4), fill=SEAM)
        d.line((LEFT + 3, y + 4, LEFT + 3, y + 16), fill=SEAM)
        d.rectangle((LEFT + 20, y + 9, LEFT + 21, y + 11), fill=CLAMP)
    pole(im)
    for y in (24, 74):
        d.rectangle((POLE[0] - 3, y, POLE[1] + 2, y + 5), fill=CLAMP_DARK)
        d.rectangle((POLE[0] - 1, y + 1, POLE[1], y + 2), fill=CLAMP)
        d.line((POLE[0] + 1, y + 6, POLE[1] - 2, y + 6), fill=CLAMP)
    return im


def side():
    """Сбоку: корпус слева от стойки, козырьки торчат влево."""
    im = blank()
    pole(im)
    d = ImageDraw.Draw(im)
    right = POLE[0] - 3
    left = right - 11
    for y in (24, 74):
        d.rectangle((right, y, POLE[1] + 1, y + 5), fill=CLAMP_DARK)
        d.rectangle((right, y + 1, POLE[1] - 1, y + 2), fill=CLAMP)
        d.line((POLE[0] + 1, y + 6, POLE[1] - 2, y + 6), fill=CLAMP)
    head(d, left, right, 8)
    for y in SECTIONS:
        # Козырёк — половина трубы: сверху длинный, книзу срезан наискось
        for i in range(13):
            reach = 9 - max(0, i - 4)
            if reach <= 0:
                break
            tone = LIGHT if i == 1 else SEAM if i < 4 else HOOD if i < 7 else FACE
            d.line((left - reach, y + i, left, y + i), fill=EDGE if i == 0 else tone)
            d.point((left - reach, y + i), fill=EDGE)
    return im


if __name__ == "__main__":
    for name, im in (("front", front("traffic_light.png")), ("back", back()), ("side", side())):
        im.save(os.path.join(OUT, f"traffic_light_{name}.png"))
