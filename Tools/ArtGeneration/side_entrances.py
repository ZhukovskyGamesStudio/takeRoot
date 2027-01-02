"""Вход в длинной боковой стене дома, который стоит к нам торцом: крыльцо со ступенью вбок, козырёк над ним, дверь ребром.
Запуск из корня: python Tools/ArtGeneration/side_entrances.py

Стена в начале координат: east — вход смотрит вправо, west — влево. Обе стороны считаются отдельно, свет у них общий."""
import random
import guard  # не даёт писать поверх нарисованного
from apartments import CONCRETE_TONES, concrete_marks
from PIL import Image, ImageOps
from draw import Canvas, color
from solids import DEPTH, Scene, box, post
from yard import CELL, IRON_TONES, finish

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
    s.box(flat, PORCH_W - 1, 0, 10, 0, PORCH_D, CONCRETE_TONES, -0.2, concrete_marks(rnd, *s.x(flat, PORCH_W - 1), 0, PORCH_D))
    # Решётка для грязи у порога, утоплена в бетон
    low, high = PORCH_D / 2 - 22, PORCH_D / 2 + 22
    s.box(5, 27, 20, 20.4, low, high, ("2b2a2c",) * 6, seam=False)
    for i in range(3):
        s.box(8 + i * 6.5, 11 + i * 6.5, 20.4, 20.8, low + 2, high - 2, IRON_TONES, 0, seam=False)
    s.save(f"porch_side_{side}", back=PORCH_D + 6)


# Плита 140 см от стены и 240 см вдоль неё, на двух трубах у дальнего от стены края
CANOPY_W, CANOPY_D, CANOPY_H, SLAB = 96, 152, 118, 9


def canopy(side):
    height = CANOPY_H + SLAB + round(DEPTH * CANOPY_D) + 8
    ground, rnd = height - 4, random.Random(12)
    s = Side(side, CANOPY_W, height, ground)
    reach = CANOPY_W - 4
    for d in (9, CANOPY_D - 9):
        s.post(reach - 7, d, 3.2, 0, CANOPY_H, IRON_TONES, 0.4)
    s.box(0, reach, CANOPY_H, CANOPY_H + SLAB, 0, CANOPY_D, CONCRETE_TONES, 0.2, concrete_marks(rnd, *s.x(0, reach), 0, CANOPY_D))
    top = CANOPY_H + SLAB
    s.box(0, reach - 6, top, top + 0.6, 6, CANOPY_D - 6, FELT_TONES, 0, seam=False)
    s.save(f"canopy_side_{side}", back=CANOPY_D + 6, skirt=3)


# Проём в две клетки. Дверь стоит у наружного края стены
DOOR_W, DOOR_D, DOOR_H = 14, 73, 128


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


def door(side, name, tones, frame, is_open=False):
    height = DOOR_H + round(DEPTH * DOOR_D) + 2
    s = Side(side, DOOR_W, height, height)
    s.box(0, 9, 0, DOOR_H, DOOR_D - 5, DOOR_D, frame)
    if is_open:
        # Петли остались на дальнем косяке
        for h in (24, 98):
            s.box(6, 11, h, h + 9, DOOR_D - 8, DOOR_D - 5, STEEL_TONES)
    else:
        s.box(0, 9, 0, DOOR_H, 0, 5, frame)
        s.box(0, 9, DOOR_H - 4, DOOR_H, 5, DOOR_D - 5, frame)
        s.box(2, 9, 2, DOOR_H - 4, 5, DOOR_D - 5, tones)
        # Ручка-скоба торчит наружу
        for h in (56, 70):
            s.box(9, 12, h, h + 2, 11, 13, STEEL_TONES)
        s.box(11, 13, 54, 74, 11, 13, STEEL_TONES)
        # Доводчик поверх полотна
        s.box(9, 12, DOOR_H - 12, DOOR_H - 7, 34, 54, STEEL_TONES)
    s.save(name, back=DOOR_D + 4, skirt=0)


if __name__ == "__main__":
    lamp()
    for side in SIDES:
        porch(side)
        canopy(side)
    # Слева от дома игра отражает дверь сама
    door("east", "entrance_door_side", DOOR_TONES, BOX_TONES)
    door("east", "entrance_frame_side", DOOR_TONES, BOX_TONES, True)
