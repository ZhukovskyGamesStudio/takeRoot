"""Лестница между этажами. Запуск из корня: python Tools/ArtGeneration/stairs.py

Сама лестница нарисована художником: исходник только читается, в Generated кладутся две его половины (верхняя
просвечивает, когда за ней видно соседнюю комнату). Проём второго этажа рисуется здесь: в нём видны проступи
той же лестницы в тех же местах и цветах."""
import os
from PIL import Image
import guard  # не даёт писать поверх нарисованного
from draw import color

SOURCE = "Assets/Sprites/House/stairs_sideways.png"
OUT = "Assets/Sprites/Generated/Stairs"
CELL = 32
# Лестница занимает 7×3 клетки, поднимается на высоту стены в 6 клеток. Перила слева выступают за неё на 4 пикселя
WIDTH, DEPTH, RISE, OVERHANG = 7 * CELL, 3 * CELL, 6 * CELL, 4
# Половины делятся чуть выше низа стены, перед которой стоит лестница
SPLIT = DEPTH + 16

WOOD, WOOD_HI, WOOD_LOW, WOOD_DARK, LINE = "8c7855", "a08a63", "82684b", "745c40", "625342"
SHADOW = "2a2420"
STEP, STEP_RISE, FIRST_JOINT = 18, 16, 1
RAIL_HEIGHT = 56
# Задний торец перекрытия под стеной верхнего этажа
SLAB = 10
# Срезанная стена ниже перил: конец боковых пропадает вместе с ней
CUT_WALL = 42


def split(source):
    w, h = source.size
    source.crop((0, h - SPLIT, w, h)).save(f"{OUT}/stairs_lower.png")
    source.crop((0, 0, w, h - SPLIT)).save(f"{OUT}/stairs_upper.png")


def mix(a, b, k):
    return "%02x%02x%02x" % tuple(round(p + (q - p) * k) for p, q in zip(color(a), color(b)[:3]))


def opening():
    """Проём в полу второго этажа. Поднимаются слева направо, выход справа, поэтому перила слева и спереди.
    Перила самой лестницы кончаются под перекрытием: в проёме от неё видны только проступи."""
    height = DEPTH + RAIL_HEIGHT + 2
    im = Image.new("RGBA", (WIDTH, height))

    def dot(x, h, c):  # h — от нижнего края вверх
        if 0 <= x < WIDTH and 0 <= h < height:
            im.putpixel((x, height - 1 - h), color(c))

    def rect(x0, h0, x1, h1, c):
        for x in range(x0, x1 + 1):
            for h in range(h0, h1 + 1):
                dot(x, h, c)

    # Стена первого этажа в обоях. Чем ниже, тем темнее: свет сверху туда не достаёт
    for x in range(WIDTH):
        for h in range(DEPTH):
            tone = mix("382f2a", "5a4d42", h / DEPTH)
            dot(x, h, mix(tone, "241d1a", 0.22) if x % 9 == 4 else mix(tone, "8c7855", 0.08) if x % 9 < 4 else tone)
    # Проступи: каждая глубиной во всю лестницу, следующая на подступенок выше
    for x in range(WIDTH):
        step = min(11, max(0, x - FIRST_JOINT) // STEP)
        back = 86 - (10 - step) * STEP_RISE
        light = 0.24 * (11 - step) / 6
        for h in range(min(DEPTH, back + 1)):
            dot(x, h, mix(LINE if h == back else WOOD, SHADOW, light))
        if step > 5 and x == FIRST_JOINT + step * STEP:
            rect(x, 0, x, min(DEPTH - 1, back), mix(LINE, SHADOW, light))
            rect(x + 1, 0, x + 1, min(DEPTH - 1, back - 1), mix(WOOD_HI, SHADOW, light))
    # Торец перекрытия с тенью под ним. Верхняя ступень вровень с полом и подходит к самой стене
    end = FIRST_JOINT + 11 * STEP - 1
    rect(0, DEPTH - SLAB, end, DEPTH - 1, WOOD_DARK)
    rect(0, DEPTH - 1, end, DEPTH - 1, WOOD)
    rect(0, DEPTH - SLAB, end, DEPTH - SLAB, LINE)
    for x in range(end + 1):
        for h in range(DEPTH - SLAB - 4, DEPTH - SLAB):
            dot(x, h, mix("%02x%02x%02x" % im.getpixel((x, height - 1 - h))[:3], SHADOW, 0.55))
    # Передняя обвязка, на ней стоят балясины
    rect(0, 0, WIDTH - 1, 3, WOOD_LOW)
    rect(0, 3, WIDTH - 1, 3, WOOD)
    rect(0, 0, WIDTH - 1, 0, LINE)

    # Боковые перила уходят от нас: виден их верх, такой же ширины, как у передних
    top = RAIL_HEIGHT
    rect(1, top, 7, DEPTH + top, LINE)
    rect(2, top, 6, DEPTH + top - 1, WOOD)
    rect(2, top, 6, top + 6, WOOD_LOW)
    for x in range(26, WIDTH - 24, 18):
        tone = WOOD_DARK if x in (62, 170) else WOOD_LOW
        rect(x, 4, x + 4, top - 8, LINE)
        rect(x + 1, 5, x + 3, top - 8, tone)
        rect(x + 1, top - 11, x + 3, top - 9, WOOD_DARK)
    rect(0, top - 8, WIDTH - 1, top + 2, LINE)
    rect(1, top - 7, WIDTH - 2, top - 4, WOOD_LOW)
    rect(1, top - 3, WIDTH - 2, top + 1, WOOD)
    rect(1, top + 1, WIDTH - 2, top + 1, WOOD_HI)
    # У выхода за поручень берутся чаще всего
    rect(WIDTH - 38, top - 1, WIDTH - 24, top - 1, WOOD_HI)
    rect(WIDTH - 31, top - 2, WIDTH - 19, top - 2, WOOD_HI)
    for x in (0, WIDTH - 9):
        rect(x, 0, x + 8, top + 7, LINE)
        rect(x + 1, 1, x + 7, top - 2, WOOD_LOW)
        rect(x + 1, top, x + 7, top + 6, WOOD_HI)
        rect(x + 1, top, x + 7, top, WOOD)
    cut = height - DEPTH - CUT_WALL
    im.crop((0, cut, WIDTH, height)).save(f"{OUT}/stairs_opening.png")
    im.crop((0, 0, WIDTH, cut)).save(f"{OUT}/stairs_opening_rail_end.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    picture = Image.open(SOURCE).convert("RGBA")
    split(picture)
    opening()
