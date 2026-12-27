"""Обстановка гостиной: стенка и комод вдоль боковой стены.

Запуск из корня: python Tools/ArtGeneration/living.py [что рисовать]. 1 px = 1,56 см.
Полки с книгами вырезаны из книжного шкафа художника, комод боком собран из его тумбы."""
import sys
from PIL import Image
import draw
from draw import Canvas, SHADOW, WOOD, WOOD_DARK, WOOD_LINE, WOOD_TOP
from interior import OUT, WOOD_LOW, drawer_front, drawn
from wall_items import FLOWER, METAL_HI, METAL_LOW, MUG, contact, ivy, jar, plates, stand


def stretched(im, rows):
    """Повторяет ровные строки: rows — пары (строка, сколько раз добавить) сверху вниз."""
    out = Image.new("RGBA", (im.width, im.height + sum(n for _, n in rows)))
    at, start = 0, 0
    for row, extra in rows:
        out.paste(im.crop((0, start, im.width, row)), (0, at))
        at += row - start
        for _ in range(extra):
            out.paste(im.crop((0, row, im.width, row + 1)), (0, at))
            at += 1
        start = row
    out.paste(im.crop((0, start, im.width, im.height)), (0, at))
    return out


def wall_unit():
    """Стенка 250 × 45 см, высота 125: посуда за стеклом, книги, закрытый шкаф, внизу ящики."""
    w, up, depth = 160, 3, 23
    front, floor = up + depth + 5, up + depth + 5 + 79
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 28, w - 1, floor + 2, SHADOW)
    c.framed(0, up, w - 1, front - 1, WOOD_TOP, WOOD)
    c.rect(1, front - 5, w - 2, front - 2, WOOD)
    for x in (0, w - 1):
        c.rect(x, front - 5, x, front - 1, WOOD_LINE)
    c.rect(0, front - 1, w - 1, front - 1, WOOD_LINE)
    c.framed(2, front - 1, w - 3, floor - 1, WOOD, WOOD_LINE)
    low = front + 55
    # Три секции между стойками
    left, middle, right = (6, 49), (51, 108), (110, 153)
    # Посуда: задняя стенка в тени, две полки, на них стопки и банки
    x0, x1 = left
    c.rect(x0, front, x1, low - 1, WOOD_DARK)
    for y in (front + 26, low - 2):
        c.rect(x0, y - 8, x1, y, WOOD_TOP)
        c.rect(x0, y - 15, x1, y - 9, WOOD_LOW)
    c.rect(x0, front + 27, x1, front + 28, WOOD)
    c.rect(x0, front + 29, x1, front + 29, WOOD_LINE)
    plates(c, x0 + 4, front + 23)
    contact(c, x0 + 28, x0 + 36, front + 23)
    stand(c, MUG, x0 + 26, front + 23)
    jar(c, x0 + 5, low - 5, 10, 10, "7a3f33", "96574a", "8e7847", 2)
    jar(c, x0 + 17, low - 5, 9, 7, "8a6a3c", "a8854f", "8e7847", 1)
    contact(c, x0 + 29, x0 + 37, low - 5)
    stand(c, blue(MUG), x0 + 26, low - 5)
    # Раздвижные стёкла в одной раме: шов посередине и косой блик
    for i in range(3):
        outline(c, x0 + i, front + i, x1 - i, low - 1 - i, (WOOD_LINE, WOOD, WOOD_LINE)[i])
    c.rect(x0 + 1, front + 1, x1 - 1, front + 1, WOOD_LOW)
    for y in range(front + 3, low - 3):
        for x in range(x0 + 3, x1 - 2):
            d = x - x0 + y - front
            if x == x0 + 22:
                c.dot(x, y, blend(c.px[x, y], (166, 182, 188), 0.55))
            elif 30 <= d <= 34 or d == 37:
                c.dot(x, y, blend(c.px[x, y], (166, 182, 188), 0.28))
    for x in (x0 + 20, x0 + 24):
        c.rect(x, front + 32, x, front + 36, METAL_LOW)
        c.dot(x, front + 32, METAL_HI)
    # Книги: ряд целиком из шкафа художника, под ним ниша
    x0, x1 = middle
    shelf = drawn("bookshelf").crop((9, 34, 67, 72))
    c.im.paste(shelf, (x0, front))
    c.px = c.im.load()
    c.rect(x0, front + 38, x1, front + 40, WOOD_DARK)
    c.rect(x0, front + 41, x1, front + 44, WOOD)
    c.rect(x0, front + 45, x1, low - 1, WOOD_TOP)
    # В нише журнал и пульт
    c.rect(x0 + 9, low - 3, x0 + 30, low - 3, WOOD)
    c.framed(x0 + 8, low - 13, x0 + 28, low - 4, "61748a", "2a3440")
    c.rect(x0 + 9, low - 5, x0 + 27, low - 5, "b5a88e")
    c.rect(x0 + 10, low - 12, x0 + 10, low - 6, "4a5a6a")
    c.rect(x0 + 15, low - 11, x0 + 22, low - 11, "8fa0ae")
    c.rect(x0 + 41, low - 3, x0 + 46, low - 3, WOOD)
    c.framed(x0 + 40, low - 12, x0 + 44, low - 4, "343741", "1a1b22")
    for y in (low - 10, low - 8):
        c.rect(x0 + 41, y, x0 + 43, y, "706e70")
    # Глухой шкаф
    x0, x1 = right
    for a, b, handle in ((x0, x0 + 21, x0 + 18), (x0 + 22, x1, x0 + 25)):
        c.framed(a, front - 1, b, low - 1, WOOD, WOOD_LINE)
        c.rect(a + 1, front, b - 1, front + 1, WOOD_LOW)
        c.rect(handle, front + 24, handle, front + 36, WOOD_LINE)
        for y in (front + 24, front + 36):
            c.rect(handle - 1, y, handle + 1, y, WOOD_LINE)
    for x in (left[1] + 1, middle[1] + 1):
        c.rect(x, front, x, floor - 5, WOOD_LINE)
    for x in (5, w - 6):
        c.rect(x, front, x, floor - 5, WOOD_LINE)
    # Ящики и цоколь
    for x0, x1 in (left, middle, right):
        drawer_front(c, x0 - 1, low, x1 + 1, floor - 5, [(x0 + x1) // 2])
    c.rect(3, floor - 4, w - 4, floor - 2, WOOD_LOW)
    c.has_top = True
    ivy(c, 129, up + 20)
    c.save("wall_unit")


def outline(c, x0, y0, x1, y1, tone):
    c.rect(x0, y0, x1, y0, tone)
    c.rect(x0, y1, x1, y1, tone)
    c.rect(x0, y0, x0, y1, tone)
    c.rect(x1, y0, x1, y1, tone)


def blend(a, b, k):
    return "%02x%02x%02x" % tuple(round(a[i] + (b[i] - a[i]) * k) for i in range(3))


def blue(im):
    """Та же кружка другого цвета."""
    out = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            out.putpixel((x, y), (round(r * 0.55), round(r * 0.72), round(r * 0.9), a))
    return out


def commode_side():
    """Комод вдоль правой стены, ящиками влево: тумба художника, вытянутая до 100 см и поднятая до 80."""
    im = stretched(drawn("drawer"), ((20, 24), (56, 20)))
    c = Canvas(im.width, im.height)
    c.im.paste(im, (0, 0))
    c.px = c.im.load()
    # В приоткрытом верхнем ящике сложенная одежда, под крышкой на неё падает тень
    for y0, y1, tone in ((17, 28, "5d6b76"), (30, 39, "8a8178"), (41, 48, "7a4a42")):
        c.rect(2, y0, 3, y1, tone)
        c.rect(2, y1 + 1, 3, y1 + 1, "23292f")
    for y in range(14, 60):
        c.dot(3, y, blend(c.px[3, y], (0, 0, 0), 0.3))
    c.has_top = True
    contact(c, 13, 20, 33)
    stand(c, FLOWER, 10, 33)
    c.save("commode_side")


ALL = wall_unit, commode_side

if __name__ == "__main__":
    draw.OUT = OUT
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()
