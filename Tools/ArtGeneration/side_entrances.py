"""Вход в длинной боковой стене дома, который стоит к нам торцом: крыльцо со ступенью вбок, козырёк над ним, дверь ребром.
Запуск из корня: python Tools/ArtGeneration/side_entrances.py

Стена в начале координат: east — вход смотрит вправо, west — влево. Обе стороны считаются отдельно, свет у них общий."""
import random
import numpy as np
import guard  # не даёт писать поверх нарисованного
from apartments import CONCRETE_TONES, concrete_marks
from PIL import Image, ImageOps
from draw import Canvas, color
from shop import tones
from solids import DEPTH, Scene, box, post
from street import text_mask
from yard import IRON_TONES, finish

SIDES = "east", "west"
FELT_TONES = "3a3839", "4a494b", "555455", "5f5e5e", "5f5e5e", "686766"
# Железная дверь подъезда под молотковой краской и тёмная коробка
DOOR_TONES = "231f1f", "4a3b36", "5e4a42", "70594f", "806a5f", "8f796c"
BOX_TONES = "1d1b1c", "2e2b2c", "3c393a", "4a4748", "585556", "666364"
STEEL_TONES = "2f2f33", "55565c", "6a6c72", "86888d", "9a9ca0", "b4b6b9"


class Side:
    """Сцена, где x отсчитывается от стены наружу."""

    def __init__(self, side, width, height, ground):
        self.side, self.w = side, width
        self.canvas, self.scene = Canvas(width, height), Scene(width, height, ground)

    def x(self, a, b):
        return (a, b) if self.side == "east" else (self.w - b, self.w - a)

    def box(self, x0, x1, h0, h1, d0, d1, tones, tone=0.0, mark=None, **options):
        self.scene.add(box(*self.x(x0, x1), h0, h1, d0, d1), tones, tone, mark, **options)

    def post(self, x, d, r, h0, h1, tones, tone=0.0):
        self.scene.add(post(sum(self.x(x, x)) / 2, d, r, h0, h1), tones, tone)

    def save(self, name, **options):
        finish(self.canvas, self.scene, name, **options)


# Площадка 120 см и ступень 30 см, вдоль стены четыре клетки
PORCH_W, PORCH_D, TREAD = 96, 124, 19


def porch(side):
    ground, rnd = 130, random.Random(11)
    s = Side(side, PORCH_W, 134, ground)
    flat = PORCH_W - 1 - TREAD
    s.box(0, flat, 0, 20, 0, PORCH_D, CONCRETE_TONES, 0, concrete_marks(rnd, *s.x(0, flat), 0, PORCH_D))
    s.box(flat, PORCH_W - 1, 0, 10, 0, PORCH_D, CONCRETE_TONES, -1, concrete_marks(rnd, *s.x(flat, PORCH_W - 1), 0, PORCH_D))
    # Решётка для грязи у порога, утоплена в бетон. Напротив середины проёма, а площадка заходит за него дальше от нас
    low, high = PORCH_D / 2 - 50, PORCH_D / 2 - 6
    s.box(5, 27, 20, 20.4, low, high, ("2b2a2c",) * 6, seam=False)
    for i in range(3):
        s.box(8 + i * 6.5, 11 + i * 6.5, 20.4, 20.8, low + 2, high - 2, IRON_TONES, 0, seam=False)
    s.save(f"porch_side_{side}", back=PORCH_D + 6)
    if side == "west":
        # Тень под площадкой справа от неё видна сама, а слева ступень у подступенка надо притемнить
        path = f"{YARD}porch_side_{side}.png"
        im = Image.open(path).convert("RGBA")
        for y in range(ground - 10 - round(DEPTH * PORCH_D) + 1, ground - 10):
            for x in range(TREAD - 3, TREAD):
                r, g, b, a = im.getpixel((x, y))
                im.putpixel((x, y), (r * 5 // 6, g * 5 // 6, b * 5 // 6, a))
        im.save(path)


# Плита 140 см от стены и 240 см вдоль неё, на двух трубах у дальнего от стены края
CANOPY_W, CANOPY_D, CANOPY_H, SLAB = 96, 152, 118, 9
HOUSE_SHADE = 16
YARD = "Assets/Sprites/Generated/Yard/"


def canopy(side):
    height = CANOPY_H + SLAB + round(DEPTH * CANOPY_D) + 8
    ground, rnd = height - 4, random.Random(12)
    s = Side(side, CANOPY_W, height, ground)
    reach = CANOPY_W - 4
    for d in (9, CANOPY_D - 9):
        s.box(reach - 11, reach - 3, 0, 2, d - 4, d + 4, IRON_TONES)
        s.post(reach - 7, d, 3.2, 0, CANOPY_H, IRON_TONES, 0.4)
    s.box(0, reach, CANOPY_H, CANOPY_H + SLAB, 0, CANOPY_D, CONCRETE_TONES, 0.2, concrete_marks(rnd, *s.x(0, reach), 0, CANOPY_D))
    top = CANOPY_H + SLAB
    s.box(0, reach - 6, top, top + 0.6, 6, CANOPY_D - 6, FELT_TONES, 0, seam=False)
    s.box(0, reach - 7, top + 0.6, top + 1, 84, 86.4, FELT_TONES, -1, seam=False)
    s.save(f"canopy_side_{side}", back=CANOPY_D + 6, skirt=3)
    path = f"{YARD}canopy_side_{side}.png"
    im = Image.open(path).convert("RGBA")
    # Тень плиты на крыльце под ней, в две ступени
    front = ground - CANOPY_H
    for y in range(front, front + 12):
        for x in range(reach - 3):
            at = x if side == "east" else CANOPY_W - 1 - x
            if im.getpixel((at, y))[3] == 0:
                im.putpixel((at, y), (0, 0, 0, 80 if y < front + 7 else 40))
    # Справа от дома его тень ложится и на плиту
    if side == "east":
        for y in range(front):
            for x in range(HOUSE_SHADE + (y // 9 * 7 % 3)):
                r, g, b, a = im.getpixel((x, y))
                im.putpixel((x, y), (r * 4 // 5, g * 4 // 5, b * 4 // 5, a))
    im.save(path)


# Вход в дальней стене: крыльцо сходит от нас, плита над ним опирается на две трубы
BEHIND_W = 124


def porch_behind():
    flat, rnd = 77, random.Random(13)
    s = Side("east", BEHIND_W, 20 + round(DEPTH * 96) + 6, 20 + round(DEPTH * 96) + 2)
    s.box(0, BEHIND_W - 1, 0, 20, 0, flat, CONCRETE_TONES, 0, concrete_marks(rnd, 0, BEHIND_W - 1, 0, flat))
    s.box(0, BEHIND_W - 1, 0, 10, flat, 96, CONCRETE_TONES, -0.2)
    s.save("porch_behind", back=102)
    # Ближний край упирается в порог, торца у площадки нет: она продолжается до самого пола подъезда
    path = YARD + "porch_behind.png"
    im = Image.open(path).convert("RGBA")
    edge = im.height - 4 - 20
    tone = color("8a867e")
    for y in range(edge - 2, im.height):
        for x in range(BEHIND_W):
            im.putpixel((x, y), (0, 0, 0, 0) if y >= im.height - 4 else im.getpixel((x, edge - 5)) if x in (0, BEHIND_W - 1) else tone)
    im.save(path)


def canopy_behind():
    w, d, rnd = CANOPY_D, CANOPY_W - 4, random.Random(14)
    top = CANOPY_H + SLAB
    height = top + round(DEPTH * d) + 8
    s = Side("east", w, height, height - 4)
    for x in (9, w - 10):
        s.post(x, d - 7, 3.2, 0, CANOPY_H, IRON_TONES, 0.4)
    s.box(0, w - 1, CANOPY_H, top, 0, d, CONCRETE_TONES, 0.2, concrete_marks(rnd, 0, w - 1, 0, d))
    s.box(6, w - 7, top, top + 0.6, 0, d - 6, FELT_TONES, 0, seam=False)
    s.box(w // 2 + 12, w // 2 + 13.5, top + 0.6, top + 1, 0, d - 7, FELT_TONES, -1, seam=False)
    s.save("canopy_behind", back=d + 6, skirt=3)


# Проём в две клетки высотой во всю стену: сверху от двери видно только её верхний край, и стоять он должен вровень с верхом стены.
# Дверь у наружного края стены, над полотном глухая фрамуга
DOOR_W, DOOR_D, DOOR_H = 14, 73, 192


# Сколько точек от стены до корпуса фонаря
LAMP_REACH = 4


def lamp():
    """Тот же фонарь, что у дверей анфас, но вынесен от стены на короткой трубке."""
    front = Image.open("Assets/Sprites/Generated/Yard/porch_lamp.png").convert("RGBA")
    out = Image.new("RGBA", (front.width + LAMP_REACH, front.height))
    for x in range(LAMP_REACH + 8):
        for y, tone in enumerate((STEEL_TONES[0], STEEL_TONES[3], STEEL_TONES[2], STEEL_TONES[0]), 3):
            out.putpixel((x, y), color(tone))
    for x in range(front.width):
        for y in range(8, front.height):
            # Тень на стене за ним осталась у того, что висит анфас
            if front.getpixel((x, y))[3] == 255:
                out.putpixel((x + LAMP_REACH, y), front.getpixel((x, y)))
    for x in range(6, 10):
        for y in range(3, 9):
            out.putpixel((x + LAMP_REACH, y), color(STEEL_TONES[0] if x in (6, 9) or y == 3 else STEEL_TONES[2 if x == 7 else 1]))
    out.save("Assets/Sprites/Generated/Yard/porch_lamp_side_east.png")
    ImageOps.mirror(out).save("Assets/Sprites/Generated/Yard/porch_lamp_side_west.png")


# Опущенная стена поднимается над полом на столько
LOW_H = 10


def door(name, tones, frame, is_open=False, top=DOOR_H):
    """Вход справа от дома, слева игра отражает его сама. is_open — от двери остались одни косяки."""
    height = top + round(DEPTH * DOOR_D) + 2
    s = Side("east", DOOR_W, height, height)
    for d in (0, DOOR_D - 7):
        s.box(0, 10, 0, top, d, d + 7, frame)
    if is_open:
        for h in (24, 98) if top == DOOR_H else ():
            s.box(8, 12, h, h + 9, 7, 10, STEEL_TONES)
    else:
        s.box(1, 9, 0, top, 7, DOOR_D - 7, tones)
    if not is_open and top == DOOR_H:
        # Ручка-скоба торчит наружу
        for h in (56, 72):
            s.box(9, 12, h, h + 2, 14, 16, STEEL_TONES)
        s.box(11, 13, 54, 76, 14, 16, STEEL_TONES)
    s.save(name, back=DOOR_D + 4, skirt=0)
    if not is_open or top != DOOR_H:
        return
    im = Image.open(f"{YARD}{name}.png").convert("RGBA")
    # Сколы на верхнем торце коробки, где сорвало петли
    for x, y in ((6, 3), (7, 3), (8, 3), (7, 4), (8, 4), (8, 5), (6, 60), (7, 60), (8, 60), (8, 61)):
        if im.getpixel((x, y))[3]:
            im.putpixel((x, y), color(frame[5]))
    im.save(f"{YARD}{name}.png")


# Слева пол за стеной, посередине сама стена, справа крыльцо. Нижние точки — ближе к нам, чем проём
INSIDE, WALL, OUTSIDE, BELOW = 32, 32, 40, 10


def debris(name, source, pieces):
    """Обломки выломанной двери на полу: те же, что у дверей анфас. pieces — что вырезать и куда положить левый нижний угол."""
    front = Image.open(f"Assets/Sprites/Generated/Loot/Doors/{source}.png").convert("RGBA")
    out = Image.new("RGBA", (INSIDE + WALL + OUTSIDE, 72))
    for box_, x, up in pieces:
        piece = front.crop(box_)
        out.alpha_composite(piece, (x, out.height - BELOW - up - piece.height))
    print(name, [front.crop(b).getbbox() for b, _, _ in pieces])
    out.save(f"{YARD}{name}.png")


def mat():
    """Половик за порогом: короткий бурый ворс, протёртый посередине, длинной стороной вдоль стены."""
    w, h, rnd = 24, 52, random.Random(15)
    pile = "5a4534", "6b523d", "7a5f47", "8a6e54", "9a8066"
    im = Image.new("RGBA", (w, h))
    for y in range(h):
        # Край неровный: ворс торчит где на точку, где на две
        left, right = rnd.choice((0, 0, 1)), w - 1 - rnd.choice((0, 0, 1))
        for x in range(left, right + 1):
            if y in (0, h - 1) and rnd.random() < 0.3:
                continue
            worn = ((x - 11.5) / 7.5) ** 2 + ((y - 25) / 15) ** 2
            tone = 2 if y % 3 else 1
            if x in (left, right) or y in (0, h - 1):
                tone = 0
            elif worn < 0.45:
                tone = 4 if (x // 3 + y) % 5 else 3
            elif worn < 1:
                tone = 3 if (x // 2 + y) % 4 else 2
            im.putpixel((x, y), color(pile[tone]))
    im.save(YARD + "entrance_mat_side.png")


# Те же цвета и слова, что у вывесок анфас в shop.py, и в том же порядке они стоят в конфиге
SHOPS = (("", "ПРОДУКТЫ", "4d6b58"), ("_market", "МИНИМАРКЕТ", "8a4238"), ("_shop", "МАГАЗИН", "3f5f86"),
         ("_bakery", "ПЕКАРНЯ", "8a6238"), ("_household", "ХОЗТОВАРЫ", "4f6672"), ("_grocery", "ПРОДУКТЫ 24", "7d3f4c"))
CREAM_TONES = "5c564a", "857d6b", "a39a84", "b9b099", "c6bea8", "d2cbb6"
SHOP_DOOR_TONES = "272d29", "4b5850", "56655c", "5c6b62", "68796f", "7a8c81"
SHOP_FRAME_TONES = "1f2522", "39443d", "434f48", "4b5850", "56655c", "62736a"
AWNING_W, AWNING_H, STRIPE = 64, 122, 17


def awning(side, name, base):
    """Матерчатая маркиза: скат от стены. Полосы идут по скату, край каждой опускается на точку через каждые четыре."""
    reach, rows, step, lip = AWNING_W - 4, round(DEPTH * STRIPE * 9), 4, 3
    height = AWNING_H + rows + 8
    k, im = tones(base), Image.new("RGBA", (AWNING_W, height))
    for out in range(reach):
        bottom = height - 4 - AWNING_H + out // step
        for up in range(rows):
            stripe = min(8, up * 9 // rows)
            paint = k if stripe % 2 == 0 else CREAM_TONES
            tone = 2 if up < lip else 5 if up == lip else 4
            if up == 0 or up == rows - 1 or out in (0, reach - 1):
                tone = 0
                paint = k
            r, g, b, a = color(paint[tone])
            # Справа от дома на скат ложится его тень
            if side == "east" and out < HOUSE_SHADE:
                r, g, b = r * 4 // 5, g * 4 // 5, b * 4 // 5
            im.putpixel((out if side == "east" else AWNING_W - 1 - out, bottom - up), (r, g, b, a))
    im.save(f"{YARD}shop_awning{name}_{side}.png")


def blade(name, text, base):
    """Вывеска-кронштейн: торчит из стены на двух трубках, лицом к нам."""
    letters, wide = text_mask(text, 1)
    k, arm = tones(base), 7
    w, h = wide + 14 + arm, 26
    for side in SIDES:
        c = Canvas(w, h)
        left = arm if side == "east" else 0
        right = left + w - arm - 1
        for y in (7, 19):
            a, b = (0, arm) if side == "east" else (right, w - 1)
            c.rect(a, y, b, y + 2, STEEL_TONES[0])
            c.rect(a, y, b, y + 1, STEEL_TONES[3])
        c.framed(left, 0, right, h - 1, k[3], k[0])
        c.rect(left + 1, 1, right - 1, 4, k[5])
        c.rect(left + 1, 5, right - 1, 5, k[4])
        c.rect(left + 1, h - 3, right - 1, h - 2, k[2])
        c.has_top = True
        for a, b in letters:
            c.dot(left + (right - left + 1 - wide) // 2 + a, 11 + b, "d8d0b8")
        c.save(f"shop_blade{name}_{side}")


if __name__ == "__main__":
    lamp()
    for side in SIDES:
        porch(side)
        canopy(side)
        for shop, _, paint in SHOPS:
            awning(side, shop, paint)
    for shop, words, paint in SHOPS:
        blade(shop, words, paint)
    porch_behind()
    canopy_behind()
    # Слева от дома игра отражает дверь сама
    for name, tones_, box_ in (("entrance", DOOR_TONES, BOX_TONES), ("shop", SHOP_DOOR_TONES, SHOP_FRAME_TONES)):
        door(f"{name}_door_side_low", tones_, box_, top=LOW_H)
        door(f"{name}_frame_side_low", tones_, box_, True, LOW_H)
    door("entrance_door_side", DOOR_TONES, BOX_TONES)
    door("entrance_frame_side", DOOR_TONES, BOX_TONES, True)
    door("shop_door_side", SHOP_DOOR_TONES, SHOP_FRAME_TONES)
    door("shop_frame_side", SHOP_DOOR_TONES, SHOP_FRAME_TONES, True)
    mat()
    debris("entrance_debris_side", "frame_door", (((43, 123, 57, 131), 8, -8), ((4, 122, 20, 131), 72, 2)))
    debris("shop_debris_side", "frame_shop", (((37, 121, 47, 129), 10, -8), ((8, 122, 18, 129), 72, 3), ((20, 122, 30, 129), 84, 12)))
