"""Зал супермаркета: касса с лентой, овощной развал, морозильный ларь, корзины у входа.

Запуск из корня: python Tools/ArtGeneration/market.py [имена]"""
import math
import random
import sys
import draw
from draw import Canvas, SHADOW, is_in_ellipse, solid
from shop import OUT

ENAMEL_HI, ENAMEL, ENAMEL_LOW, ENAMEL_LINE = "c0c3bd", "aaaca6", "8b8d88", "33322f"
STEEL_HI, STEEL, STEEL_LOW = "a6a7a2", "7b7d7e", "5d5f61"
BLUE, RUBBER, RUBBER_HI, RUBBER_LINE = "4d6a86", "3a3a3a", "4a4a49", "262625"
CRATE_HI, CRATE, CRATE_LOW, CRATE_LINE = "a08a68", "85704f", "6a583e", "3d3226"
TAG, TAG_LOW = "cfc6a8", "9d9478"


def goods_box(c, x, bottom, w, front, depth, base):
    """Пачка на ленте: светлый верх, перед с этикеткой, под ней тень."""
    hi, tone, low, line = base
    c.rect(x + 1, bottom + 1, x + w, bottom + 1, RUBBER_LINE)
    c.framed(x, bottom - front - depth, x + w - 1, bottom, tone, line)
    c.rect(x + 1, bottom - front - depth + 1, x + w - 2, bottom - front, hi)
    c.rect(x + 1, bottom - 1, x + w - 2, bottom - 1, low)


def shop_checkout():
    """Касса с лентой 2 × 0,6 м, высота 85 см: к нам сторона покупателя, кассир сидит за ней."""
    c = Canvas(130, 112)
    low, top = 106, 17
    edge = top + 35
    c.rect(4, low - 34, 129, low + 3, SHADOW)
    c.framed(3, edge, 124, low, "3d3f40", ENAMEL_LINE)
    c.framed(1, top, 126, low - 5, ENAMEL, ENAMEL_LINE)
    c.rect(2, top + 1, 125, edge - 1, ENAMEL_HI)
    c.rect(2, edge, 125, edge, "d0d3cd")
    c.rect(2, edge + 1, 125, edge + 2, ENAMEL_LOW)
    # Отбойник от тележек, стыки панелей
    c.framed(1, edge + 24, 126, edge + 29, BLUE, "2d3d4d")
    c.rect(2, edge + 25, 125, edge + 25, "6482a0")
    for x in (43, 85):
        c.rect(x, edge + 3, x, edge + 23, ENAMEL_LOW)
        c.rect(x, edge + 30, x, low - 6, ENAMEL_LOW)
    c.rect(2, low - 7, 125, low - 6, ENAMEL_LOW)
    # Лента в стальной рамке, на концах валики
    c.framed(4, top + 4, 76, edge - 4, STEEL, STEEL_LOW)
    c.framed(5, top + 5, 75, edge - 5, RUBBER, RUBBER_LINE)
    for x in range(12, 74, 11):
        c.rect(x, top + 6, x, edge - 6, RUBBER_HI)
    for x in (6, 73):
        c.rect(x, top + 6, x + 1, edge - 6, RUBBER_HI)
    # Покупки и разделитель
    goods_box(c, 17, edge - 12, 10, 11, 5, ("d5d1c6", "b9b4a4", "918d80", "4d4a43"))
    c.rect(18, edge - 19, 25, edge - 16, BLUE)
    goods_box(c, 30, edge - 8, 19, 6, 7, ("c08a48", "a8742e", "805823", "4a3315"))
    for x in (34, 39, 44):
        c.path([(x, edge - 18), (x + 2, edge - 16)], "805823")
    c.cylinder(12, edge - 8, 8, 6, "8f3f35", "a5503f", "aaaca6", "3f1d19")
    c.framed(56, top + 6, 60, edge - 7, "8f3f35", "3f1d19")
    c.rect(57, top + 7, 59, edge - 11, "a5503f")
    # Стекло сканера и лоток для сдвинутых покупок
    c.framed(80, top + 11, 93, edge - 9, "2b3234", STEEL_LOW)
    c.path([(83, edge - 12), (89, top + 14)], "566468")
    c.rect(86, top + 13, 86, edge - 11, "8f3f35")
    c.framed(97, top + 20, 123, edge - 4, STEEL_HI, STEEL_LOW, 1)
    c.rect(98, top + 21, 122, top + 22, STEEL)
    # Касса: монитор кассира спиной к нам, табло для покупателя, терминал
    c.rect(100, top + 13, 121, top + 15, ENAMEL_LOW)
    c.framed(98, top + 2, 120, top + 13, STEEL_LOW, ENAMEL_LINE)
    c.rect(99, top + 3, 119, top + 7, STEEL)
    c.rect(107, top - 3, 110, top + 4, "3d3f40")
    c.framed(97, top - 16, 120, top - 2, "5d5f61", ENAMEL_LINE)
    c.rect(98, top - 15, 119, top - 13, STEEL)
    c.framed(101, top - 10, 116, top - 5, "26302b", "1b211e")
    for x in (104, 108, 112):
        c.rect(x, top - 9, x + 1, top - 6, "7fae7c")
    c.rect(82, top + 9, 90, top + 9, ENAMEL_LOW)
    c.framed(81, top + 1, 88, top + 9, "3d3f40", "262625", 1)
    c.rect(83, top + 2, 86, top + 4, "7f9092")
    for x in (83, 85):
        c.dot(x, top + 6, STEEL_HI)
        c.dot(x, top + 7, STEEL_HI)
    c.has_top = True
    c.save("shop_checkout")


def pile(c, box, r, tones, seed, squash=1.0, leaf=None, is_onion=False):
    """Горка плодов: ряды от дальнего к ближнему внахлёст, у каждого свет сверху и тёмный низ."""
    x0, y0, x1, y1 = box
    rnd = random.Random(seed)
    c.rect(x0, y0, x1, y1, tones[0][3])
    y, shift = y0 + r - 1, 0
    while y <= y1 + 1:
        x = x0 + r + shift
        while x <= x1 + r // 2:
            hi, base, low, line = rnd.choice(tones)
            turn = rnd.choice((1, 1, -0.4))
            cx, cy = x + rnd.choice((0, 0, 1)), y + rnd.choice((-1, 0, 0))
            for j in range(-r - 1, r + 2):
                for i in range(-math.ceil(r * squash) - 1, math.ceil(r * squash) + 2):
                    d = math.hypot(i / squash, j)
                    if d <= r + 0.3 and x0 <= cx + i <= x1 and y0 - 1 <= cy + j <= y1:
                        light = -i / squash * turn - j * 1.4
                        c.dot(cx + i, cy + j, line if d > r - 0.5 else low if light < -r * 0.65 else hi if light > r * 0.7 and i * turn < 1 else base)
            if is_onion:
                # Сухой хвостик и дольки шелухи
                for i, j, tone in ((0, -r, hi), (0, -r + 1, line), (-1, -1, low), (-1, 0, low), (-1, 1, low), (1, -1, low), (2, 0, low), (2, 1, low)):
                    if x0 <= cx + i <= x1 and y0 - 1 <= cy + j <= y1:
                        c.dot(cx + i, cy + j, tone)
            if leaf:
                c.dot(cx, cy - r + 1, leaf)
            x += round(2 * r * squash)
        shift = -r if shift == 0 else 0
        y += round(r * 1.3)


def crate(c, x0, y0, fill, tag_x):
    """Ящик 48 × 45 см наклонён к покупателю: задняя и боковые доски, плоды, перед из двух реек с ценником."""
    x1, front = x0 + 30, y0 + 25
    c.framed(x0, y0, x1, y0 + 35, CRATE_LOW, CRATE_LINE)
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 2, CRATE_HI)
    for x in (x0 + 1, x1 - 2):
        c.rect(x, y0 + 1, x + 1, front, CRATE_HI)
    fill((x0 + 3, y0 + 4, x1 - 3, front))
    c.rect(x0, front, x1, front, CRATE_LINE)
    for y in (front + 1, front + 6):
        c.rect(x0 + 1, y, x1 - 1, y + 3, CRATE)
        c.rect(x0 + 1, y, x1 - 1, y, CRATE_HI)
        c.rect(x0 + 1, y + 4, x1 - 1, y + 4, CRATE_LINE)
    c.framed(x0 + tag_x, front + 2, x0 + tag_x + 11, front + 8, TAG, "6d6550")
    c.rect(x0 + tag_x + 2, front + 4, x0 + tag_x + 6, front + 4, TAG_LOW)
    c.rect(x0 + tag_x + 2, front + 6, x0 + tag_x + 9, front + 6, "8f3f35")


POTATO = [("b89c66", "9c804c", "786038", "33281a"), ("ae9058", "927543", "705832", "33281a")]
TOMATO = [("b3604e", "96443a", "74322c", "3f1d19"), ("aa5747", "8c3e35", "6c2e29", "3f1d19")]
ONION = [("bd8f4e", "9f733a", "7b572b", "432f18"), ("b38447", "946a35", "735128", "432f18")]
APPLE = [("93a45e", "788a4a", "5d6c3a", "323b20"), ("8b9c58", "718345", "576638", "323b20")]
CARROT = [("bf7a45", "a26235", "7c4a29", "45291a")]


def carrots(c, box):
    """Морковь лежит вповалку, хвостиками к задней стенке."""
    x0, y0, x1, y1 = box
    rnd = random.Random(5)
    hi, base, low, line = CARROT[0]
    c.rect(x0, y0, x1, y1, line)
    for y in (y0 + 1, y0 + 6, y0 + 11):
        for x in range(x0 + (y - y0) % 4, x1 - 1, 4):
            y += rnd.choice((-1, 0, 1)) if y > y0 + 2 else rnd.choice((0, 1))
            lean, length = rnd.choice((-2, -1, 1, 2)), rnd.randint(10, 13)
            for j in range(length):
                a = x + round(lean * j / length * 2)
                wide = 2 if j < length - 4 else 1 if j < length - 1 else 0
                for i in range(wide + 1):
                    if x0 <= a + i <= x1 and y + j <= y1:
                        c.dot(a + i, y + j, hi if i == 0 and j < length - 2 else base if i < 2 else low)
                if x0 <= a + wide + 1 <= x1 and y + j <= y1:
                    c.dot(a + wide + 1, y + j, line)
            c.rect(x, y - 1, min(x + 1, x1), y - 1, "657653")


def cabbages(c, box):
    """Кочаны: круглые, от кочерыжки расходятся светлые жилки, край верхнего листа завёрнут."""
    x0, y0, x1, y1 = box
    hi, base, low, line = "aebb8c", "8a9c70", "687a55", "39452f"
    c.rect(x0, y0, x1, y1, line)
    heads = ((5, 5, 1), (19, 4, -1), (12, 11, -1), (25, 12, 1), (-1, 13, 1), (6, 19, 1), (19, 20, -1))
    for dx, dy, side in heads:
        cx, cy, r = x0 + dx, y0 + dy, 7

        def put(i, j, tone):
            if x0 <= cx + i <= x1 and y0 - 1 <= cy + j <= y1:
                c.dot(cx + i, cy + j, tone)

        for j in range(-r, r + 1):
            for i in range(-r, r + 1):
                d = math.hypot(i, j)
                if d <= r + 0.2:
                    put(i, j, line if d > r - 0.7 else low if j + i * 0.3 > 3.4 else base)
        # Завёрнутый край листа: дуга сбоку, рядом тень
        for j in range(-4, 5):
            a = round(4.6 - j * j / 9)
            put(side * a, j, hi)
            put(side * (a - 1), j, low)
        # Средняя жилка и боковые
        for j in range(-4, 4):
            put(-side * (1 + (j < -1)), j, hi)
        for k, j in ((2, 0), (3, -1), (0, -2), (1, -3)):
            put(-side * 1 + (-side) * k if k > 1 else side * k, j, hi)
        for i, j in ((-3, -5), (-2, -6), (-1, -6)):
            put(i, j, hi)


def vegetable_stand():
    """Овощной развал 150 × 90 см: шесть ящиков на наклонной подставке, спереди высота 45 см."""
    c = Canvas(98, 108)
    low, top = 103, 3
    c.rect(4, low - 40, 97, low + 3, SHADOW)
    # Боковины подставки идут до верхнего ряда, под ним тень
    c.framed(1, top + 8, 95, low, CRATE_LOW, CRATE_LINE)
    c.rect(2, top + 30, 94, top + 40, "2a231b")
    # Перед подставки: доски, у пола плинтус в тени
    for y in (low - 26, low - 14):
        c.framed(1, y, 95, y + 12, CRATE, CRATE_LINE)
        c.rect(2, y + 1, 94, y + 1, CRATE_HI)
        c.rect(2, y + 11, 94, y + 11, CRATE_LOW)
    c.rect(2, low - 2, 94, low - 1, "2a231b")
    for x in (6, 90):
        for y in (low - 21, low - 9):
            c.dot(x, y, CRATE_LINE)
    fills = (
        (lambda b: cabbages(c, b), 15), (lambda b: carrots(c, b), 4), (lambda b: pile(c, b, 4, APPLE, 3, 1.0, "4a3524"), 10),
        (lambda b: pile(c, b, 4, POTATO, 4, 1.2), 5), (lambda b: pile(c, b, 4, TOMATO, 5, 1.0, "5d6c3a"), 14), (lambda b: pile(c, b, 4, ONION, 6, 1.0, None, True), 8),
    )
    for n, (fill, tag) in enumerate(fills):
        crate(c, 2 + n % 3 * 31, top + n // 3 * 37, fill, tag)
    c.has_top = True
    c.save("vegetable_stand")


def freezer_chest():
    """Морозильный ларь 2 × 0,9 м, высота 85 см: сверху две стеклянные крышки, под ними пачки."""
    c = Canvas(130, 114)
    low, top = 108, 3
    edge = top + 50
    rnd = random.Random(8)
    c.rect(4, low - 46, 129, low + 3, SHADOW)
    c.framed(3, edge, 124, low, "3d3f40", ENAMEL_LINE)
    c.framed(1, top, 126, low - 5, ENAMEL, ENAMEL_LINE, 1)
    c.rect(2, top + 1, 125, edge - 1, ENAMEL_HI, 1)
    c.rect(2, edge, 125, edge, "d0d3cd")
    c.rect(2, edge + 1, 125, edge + 2, ENAMEL_LOW)
    c.rect(2, edge + 11, 125, edge + 13, BLUE)
    c.rect(2, low - 7, 125, low - 6, ENAMEL_LOW)
    for i in range(4):
        c.rect(88, edge + 22 + i * 5, 116, edge + 23 + i * 5, "3d3f40")
        c.rect(88, edge + 24 + i * 5, 116, edge + 24 + i * 5, "d0d3cd")
    c.framed(10, edge + 24, 24, edge + 31, "26302b", STEEL_LOW)
    c.rect(13, edge + 26, 14, edge + 29, "7f9fb0")
    c.rect(17, edge + 26, 18, edge + 29, "7f9fb0")
    # Проём: стенки в инее, товар лежит ниже края
    c.framed(6, top + 5, 121, edge - 5, "2b3234", STEEL_LOW)
    c.rect(7, top + 6, 120, top + 12, "8fa0a5")
    c.rect(7, top + 12, 120, top + 12, "6d7d82")
    c.rect(7, top + 11, 120, top + 11, "aebabd")
    for x in range(7, 121):
        c.rect(x, top + 12, x, top + 13 + round(math.sin(x / 3.1) + 0.7 * math.sin(x / 1.7)), "aebabd")
    # Пачки навалены плашмя: светлый верх в 5-7 px, узкий тёмный бок, ближние закрывают дальние
    colors = (("7f98b0", BLUE, "374c61"), ("c9c5b6", "9c988a", "77746a"), ("b3604e", "8f3f35", "672d26"), ("8fa07a", "5f7a45", "455a33"), ("cc9c5c", "a8742e", "7d5622"))
    for row, y in enumerate((top + 13, top + 18, top + 24, top + 30)):
        x = 8 + (0, 5, 2, 7)[row]
        while x < 116:
            w, deep = rnd.choice((11, 14, 17, 20)), rnd.choice((6, 7, 8))
            w = min(w, 119 - x)
            y0 = y + rnd.randint(-1, 2)
            hi, base, dark = colors[rnd.randrange(5)]
            if w > 7 and rnd.random() > 0.08:
                c.framed(x, y0, x + w, y0 + deep + 4, dark, "232a2c")
                c.rect(x + 1, y0 + 1, x + w - 1, y0 + deep, hi)
                kind = rnd.randrange(4)
                if kind == 0:
                    c.rect(x + 1, y0 + 3, x + w - 1, y0 + 4, base)
                elif kind == 1:
                    c.rect(x + 3, y0 + 2, x + w // 2, y0 + deep - 1, base)
                elif kind == 2:
                    c.rect(x + w - 5, y0 + 1, x + w - 3, y0 + deep, base)
                else:
                    c.rect(x + 3, y0 + 3, x + w - 4, y0 + 3, dark)
            x += w + rnd.choice((0, 1, 1, 3))
    c.rect(7, edge - 8, 120, edge - 6, "1f2628")
    # Две сдвижные крышки в рамах: ближняя левая заходит на правую
    for x0, x1, starts in ((62, 120, (74, 80, 104)), (7, 66, (18, 24, 48))):
        for y in range(top + 6, edge - 5):
            for x in range(x0 + 2, x1 - 1):
                if any(0 <= x + (y - top) // 2 - s - 16 < wide for s, wide in zip(starts, (4, 2, 3))):
                    old = c.px[x, y]
                    c.dot(x, y, tuple(round(old[i] * 0.72 + v * 0.28) for i, v in enumerate((0xc3, 0xd0, 0xd2))) + (255,))
        c.rect(x0, top + 5, x1, top + 6, STEEL_HI)
        c.rect(x0, edge - 6, x1, edge - 5, STEEL_HI)
        for x in (x0, x1 - 1):
            c.rect(x, top + 5, x + 1, edge - 5, STEEL_HI)
            c.rect(x + 1, top + 7, x + 1, edge - 7, STEEL)
        c.rect(x0, edge - 4, x1, edge - 4, STEEL_LOW)
    c.rect(67, top + 7, 67, edge - 7, "232a2c")
    c.framed(10, top + 21, 13, top + 32, STEEL_LOW, "3d3f40")
    c.framed(112, top + 21, 115, top + 32, STEEL_LOW, "3d3f40")
    for x in (11, 113):
        c.rect(x, top + 22, x, top + 31, STEEL_HI)
    c.has_top = True
    c.save("freezer_chest")


def shopping_baskets():
    """Стопка корзин 45 × 30 см у входа: вложены друг в друга, у верхней видно дно и ручки."""
    c = Canvas(34, 60)
    low = 55
    red, hi, dark, line = "8f3f35", "a5503f", "672d26", "3f1d19"
    c.rect(3, low - 14, 32, low + 2, SHADOW)

    # Нижняя видна целиком: стенка с прорезями сужается книзу
    for y in range(low - 17, low + 1):
        inset = 3 + (y > low - 9)
        c.rect(inset, y, 31 - inset, y, red)
        c.dot(inset, y, line)
        c.dot(31 - inset, y, line)
    c.rect(4, low, 27, low, line)
    c.rect(5, low - 1, 26, low - 1, dark)
    for y in (low - 13, low - 7):
        for x in range(6, 27, 3):
            c.rect(x, y, x, y + 3, line)
    # От вложенных над ней виден обод и полоска стенки с прорезями
    for n in range(4):
        y, shift = low - 21 - n * 6, (0, 1, 0, 0)[n]
        c.rect(3 + shift, y + 3, 28 + shift, y + 5, dark)
        c.dot(2 + shift, y + 3, line)
        c.dot(29 + shift, y + 3, line)
        for x in range(6 + shift, 28 + shift, 3):
            c.rect(x, y + 4, x, y + 5, line)
        for x in (3 + shift, 28 + shift):
            c.rect(x, y + 3, x, y + 5, line)
        c.framed(1 + shift, y - 1, 30 + shift, y + 3, red, line, 1)
        c.rect(2 + shift, y, 29 + shift, y, hi)
        c.rect(3 + shift, y + 3, 28 + shift, y + 3, dark)
    # Верхняя: обод, внутри задняя стенка с прорезями и решётчатое дно
    top = low - 39
    c.framed(1, top - 15, 30, top + 1, hi, line, 1)
    c.rect(2, top, 29, top, red)
    c.framed(4, top - 13, 27, top - 2, dark, "4f231e", 1)
    for x in range(7, 26, 3):
        c.rect(x, top - 11, x, top - 9, line)
    c.rect(6, top - 7, 25, top - 3, "7a352d")
    for y in (top - 6, top - 4):
        for x in range(8, 25, 3):
            c.rect(x, y, x + 1, y, "4f231e")
    # Две ручки откинуты на борта, концы сидят в боковых бортах
    for y in (top - 14, top - 1):
        c.rect(3, y, 28, y + 1, "3d3f40")
        c.rect(5, y, 26, y, STEEL)
        for x in (2, 28):
            c.rect(x, y, x + 1, y + 1, "262625")
    c.has_top = True
    c.save("shopping_baskets")


ALL = shop_checkout, vegetable_stand, freezer_chest, shopping_baskets

if __name__ == "__main__":
    draw.OUT = OUT
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()
