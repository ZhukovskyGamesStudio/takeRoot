"""Рисует то, что висит на стенах. Запуск из корня: python Tools/ArtGeneration/wall_items.py

Стену мы видим анфас, но камера смотрит чуть сверху: у всего, что от стены отступает, виден верх, а под ним тень.
Книги, цветок и кружка взяты с готовой мебели."""
import math
from PIL import Image
import draw
from draw import Canvas, color, SHADOW, WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE, WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE
from draw import is_in_ellipse, solid

draw.OUT = "Assets/Sprites/Furniture/Generated/WallItems"
FURNITURE = "Assets/Sprites/Furniture"
CELL = 32

# Кухонный гарнитур
KITCHEN_TOP, KITCHEN_HI, KITCHEN, KITCHEN_DARK, KITCHEN_LINE = "856d60", "67524b", "5d4843", "453431", "3b2b29"
METAL_HI, METAL, METAL_LOW, METAL_LINE = "8c8587", "746c6d", "605859", "413734"


def cut(name, box, background):
    """Вырезает предмет с готового рисунка, убирая цвета того, на чём он стоял."""
    im = Image.open(f"{FURNITURE}/{name}.png").convert("RGBA").crop(box)
    removed = {color(b) for b in background}
    im.putdata([(0, 0, 0, 0) if p in removed or p[3] < 255 else p for p in (im.getpixel((x, y)) for y in range(im.height) for x in range(im.width))])
    return im.crop(im.getbbox())


SHELF_BACK = "483633", "69514a", "7e6c60", "3b2b29", "5e5048", "4e3c37"
DESK = "7c7360", "5a5244", "443f37", "5c5648", "36332f", "5b5449", "696253", "6a6252"
BOOKS = cut("bookshelf", (12, 36, 41, 68), SHELF_BACK)
BOOK_STACK = cut("bookshelf", (41, 41, 64, 66), SHELF_BACK)
MORE_BOOKS = cut("bookshelf", (11, 73, 47, 105), SHELF_BACK)
FLOWER = cut("office_table_1", (13, 1, 29, 28), DESK)
MUG = cut("office_table_3", (14, 12, 28, 27), DESK)
PLIERS = cut("garage_table", (24, 87, 38, 114), ("6b5445", "665041", "564137", "513c32", "6a5344", "5f4a3c"))


def stand(c, im, x, bottom):
    c.im.alpha_composite(im, (x, bottom - im.height + 1))
    c.px = c.im.load()


def board(c, x0, x1, y):
    """Полка: сверху видна доска, под ней кромка, кронштейны и тень на стене."""
    c.rect(x0 + 2, y + 13, x1 - 2, y + 17, SHADOW)
    for x in (x0 + 7, x1 - 10):
        c.framed(x, y + 11, x + 3, y + 17, WOOD_DARK, WOOD_LINE)
    c.framed(x0, y, x1, y + 12, WOOD, WOOD_LINE)
    c.rect(x0 + 1, y + 1, x1 - 1, y + 8, WOOD_TOP)
    c.rect(x0 + 1, y + 9, x1 - 1, y + 9, WOOD_LINE)


def cabinet(name, cells):
    w = cells * CELL
    c = Canvas(w, 66)
    c.rect(2, 60, w - 3, 65, SHADOW)
    c.framed(0, 0, w - 1, 60, KITCHEN, KITCHEN_LINE)
    c.rect(1, 1, w - 2, 13, KITCHEN_TOP)
    c.rect(1, 12, w - 2, 13, KITCHEN_HI)
    c.rect(1, 14, w - 2, 14, KITCHEN_LINE)
    c.rect(1, 58, w - 2, 59, KITCHEN_DARK)
    for i in range(cells):
        x0, x1 = i * CELL, i * CELL + CELL - 1
        c.framed(x0, 14, x1, 58, KITCHEN, KITCHEN_LINE)
        c.rect(x0 + 1, 15, x1 - 1, 15, KITCHEN_HI)
        c.rect(x0 + 1, 15, x0 + 1, 57, KITCHEN_HI)
        c.rect(x1 - 1, 16, x1 - 1, 57, KITCHEN_DARK)
        # Ручки внизу и у пары створок рядом
        x = x1 - 6 if i % 2 == 0 else x0 + 4
        c.rect(x, 46, x + 2, 53, KITCHEN_DARK)
        c.rect(x, 45, x + 1, 52, METAL)
        c.rect(x, 45, x, 48, METAL_HI)
    c.save(name)


def hood():
    c = Canvas(64, 78)
    c.rect(5, 74, 58, 77, SHADOW)
    # Короб уходит в стену под потолком
    c.framed(22, 0, 41, 50, METAL, METAL_LINE)
    c.rect(23, 1, 25, 48, METAL_HI)
    c.rect(38, 1, 40, 48, METAL_LOW)
    # Скат купола виден сверху
    for y in range(44, 66):
        half = 10 + round((y - 44) * 20 / 21)
        for x in range(32 - half, 32 + half):
            edge = x in (32 - half, 32 + half - 1) or y == 44
            c.dot(x, y, METAL_LINE if edge else METAL_HI if x - 32 + half < 4 else METAL)
    c.rect(24, 52, 39, 53, METAL_LOW)
    c.framed(1, 65, 62, 74, METAL_LOW, METAL_LINE)
    c.rect(2, 66, 61, 66, METAL_HI)
    for x in (42, 47, 52):
        c.rect(x, 69, x + 2, 71, METAL_LINE)
    c.dot(10, 70, "a8462f")
    c.save("kitchen_hood")


def jar(c, x, bottom, w, h, fill, light, lid):
    line = "2f2624"
    c.framed(x, bottom - h + 1, x + w - 1, bottom, fill, line, 1)
    c.rect(x + 2, bottom - h + 4, x + 2, bottom - 3, light)
    c.framed(x, bottom - h - 2, x + w - 1, bottom - h + 3, lid, line, 1)


def plates(c, x, bottom):
    for i in range(4):
        y = bottom - 3 - i * 2
        solid(c, lambda a, b: is_in_ellipse(a, b, x + 9, y, 9, 4), WHITE_EDGE, lambda a, b: WHITE)
    solid(c, lambda a, b: is_in_ellipse(a, b, x + 9, bottom - 9, 6, 2.5), WHITE_LOW, lambda a, b: WHITE_HI)


def ivy(c, x, bottom):
    """Плющ: горшок стоит на полке, плети свисают."""
    c.framed(x, bottom - 11, x + 13, bottom, "9a5a44", "4a2620", 1)
    c.framed(x - 1, bottom - 13, x + 14, bottom - 8, "ab6a50", "4a2620", 1)
    dark, mid, light = "24381f", "3d5a2e", "567a3c"
    solid(c, lambda a, b: is_in_ellipse(a, b, x + 7, bottom - 16, 9, 6), dark, lambda a, b: light if (a * 5 + b * 3) % 7 < 2 else mid)
    for dx, length in ((-2, 14), (3, 9), (15, 19), (11, 7)):
        for i in range(length):
            wave = (0, 1, 1, 0, -1, -1)[i // 2 % 6]
            y = bottom - 14 + i
            c.dot(x + dx + wave, y, dark)
            if i % 4 < 2:
                c.dot(x + dx + wave - 1, y, mid)
                c.dot(x + dx + wave + 1, y, light if i % 8 < 4 else mid)


def shelves():
    c = Canvas(64, 56)
    board(c, 1, 62, 34)
    stand(c, BOOKS, 4, 41)
    stand(c, BOOK_STACK, 36, 41)
    c.save("shelf_books")

    c = Canvas(64, 56)
    board(c, 1, 62, 34)
    stand(c, FLOWER, 6, 41)
    stand(c, MUG, 25, 41)
    ivy(c, 43, 41)
    c.save("shelf_plants")

    c = Canvas(64, 48)
    board(c, 1, 62, 26)
    jar(c, 4, 33, 9, 14, "8a6a3c", "a8854f", "5b4a3a")
    jar(c, 14, 33, 9, 12, "7a3f33", "96574a", "5b4a3a")
    plates(c, 25, 33)
    stand(c, MUG, 46, 33)
    c.save("shelf_dishes")

    c = Canvas(64, 48)
    board(c, 1, 62, 26)
    for i, (fill, light) in enumerate((("7a3f33", "96574a"), ("5f6b3a", "7d8a4e"), ("8a6a3c", "a8854f"), ("7a3f33", "96574a"), ("5f6b3a", "7d8a4e"))):
        jar(c, 5 + i * 11, 33, 10, 15, fill, light, WHITE_LOW if i % 2 else "8e7847")
    c.save("shelf_jars")


def frame(c, x, y, w, h, mat="b5aa9b"):
    """Рама с паспарту, внутри остаётся место под рисунок. Возвращает его левый верхний угол и размер."""
    c.rect(x + 2, y + h, x + w, y + h + 2, SHADOW)
    c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
    c.rect(x + 1, y + 1, x + w - 2, y + 2, WOOD_TOP)
    c.framed(x + 3, y + 4, x + w - 4, y + h - 4, mat, WOOD_LINE)
    return x + 6, y + 7, w - 12, h - 13


def pictures():
    # Река между холмами
    c = Canvas(64, 48)
    x0, y0, w, h = frame(c, 1, 0, 62, 45)
    for y in range(h):
        for x in range(w):
            far = 10 + 3 * math.sin(x / 7) + 2 * math.sin(x / 3.1)
            near = 17 + 3 * math.sin(x / 11 + 2)
            river = abs(x - 25 - (y - 17) * 0.9 + 3 * math.sin(y / 3)) < 1.5 + (y - 15) * 0.45
            tone = ("8a9fa8" if y < 5 else "a3aaa0" if y < 9 else "b8a888") if y < far else "5c7264" if y < near else \
                ("7d97a3" if (x + y * 3) % 9 else "a7b6b8") if river else "55663f" if (x * 3 + y * 5) % 11 else "6b7b4b"
            c.dot(x0 + x, y0 + y, tone)
    solid(c, lambda a, b: is_in_ellipse(a, b, x0 + 37, y0 + 5, 3, 3), "d3bd84", lambda a, b: "dccb9a")
    for x, height in ((5, 9), (9, 12), (13, 8)):
        c.rect(x0 + x, y0 + 21 - height, x0 + x, y0 + 23, "2c3a2b")
        for i in range(height):
            c.rect(x0 + x - i // 4, y0 + 21 - height + i, x0 + x + i // 4, y0 + 21 - height + i, "35482f")
    c.save("picture_landscape")

    # Букет в вазе
    c = Canvas(32, 46)
    x0, y0, w, h = frame(c, 1, 0, 30, 43, "7d705c")
    c.rect(x0, y0, x0 + w - 1, y0 + h - 1, "4f5a55")
    c.rect(x0, y0 + 22, x0 + w - 1, y0 + h - 1, "6e4f3b")
    for x, y in ((8, 14), (5, 12), (12, 11), (10, 8)):
        c.path([(x0 + 9, y0 + 18), (x0 + x, y0 + y)], "3d5a2e")
    for x, y, fill, light in ((4, 9, "a8634b", "c98a68"), (9, 5, "b9973f", "d8bc6c"), (13, 10, "8f4a57", "b27280"), (8, 12, "b0a595", "cbc1ba")):
        solid(c, lambda a, b: is_in_ellipse(a, b, x0 + x, y0 + y, 3, 3), fill, lambda a, b: light)
    c.framed(x0 + 5, y0 + 16, x0 + 12, y0 + 25, "6e85a2", "33414f", 1)
    c.rect(x0 + 7, y0 + 18, x0 + 7, y0 + 23, "97abc3")
    c.save("picture_flowers")

    # Абстракция
    c = Canvas(64, 48)
    x0, y0, w, h = frame(c, 1, 0, 62, 45, "a79c8c")
    c.rect(x0, y0, x0 + w - 1, y0 + h - 1, "a3977f")
    c.rect(x0, y0, x0 + 17, y0 + 19, "42566a")
    c.rect(x0 + 18, y0 + 20, x0 + w - 1, y0 + h - 1, "7a3f33")
    c.rect(x0 + 34, y0, x0 + w - 1, y0 + 11, "b9973f")
    solid(c, lambda a, b: is_in_ellipse(a, b, x0 + 25, y0 + 15, 9, 9), "2f2b2a", lambda a, b: "c0b5a4" if a - x0 < 25 else "544946")
    c.path([(x0, y0 + 27), (x0 + 49, y0 + 5)], "2f2b2a")
    c.save("picture_abstract")

    # Семейные фотографии
    c = Canvas(64, 48)
    for x, y, w, h, people in ((2, 8, 20, 25, 1), (24, 1, 22, 22, 2), (25, 25, 17, 20, 1), (48, 10, 14, 18, 1)):
        px, py, pw, ph = x + 2, y + 3, w - 4, h - 5
        c.rect(x + 1, y + h, x + w, y + h, SHADOW)
        c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
        c.rect(x + 1, y + 1, x + w - 2, y + 1, WOOD_TOP)
        c.rect(px, py, px + pw - 1, py + ph - 1, "a89a83")
        c.rect(px, py + ph - 5, px + pw - 1, py + ph - 1, "8c7c66")
        for i in range(people):
            cx = px + pw * (2 * i + 1) // (2 * people)
            body = "4d4238" if i % 2 == 0 else "6d4a40"
            c.rect(cx - 3, py + ph - 7, cx + 2, py + ph - 1, body, 1)
            c.rect(cx - 2, py + ph - 12, cx + 1, py + ph - 8, "c9ad8e")
            c.rect(cx - 2, py + ph - 13, cx + 1, py + ph - 12, "3a2c24")
    c.save("photos")

    # Карта города: кварталы, река и кнопки
    c = Canvas(64, 48)
    c.rect(3, 44, 62, 46, SHADOW)
    c.framed(1, 1, 62, 44, "b0a384", "5b4f3a")
    for y in range(3, 43):
        for x in range(3, 61):
            river = abs(y - 28 - 6 * math.sin(x / 9)) < 2.5
            street = x % 13 == 4 or y % 10 == 6
            block = (x // 13 * 7 + (y + 4) // 10 * 5) % 6
            c.dot(x, y, "7d97a3" if river else "cbbf9f" if street else ("a39674", "a89b78", "8b9169", "a39674", "a08a6a", "a89b78")[block])
    c.path([(12, 12), (28, 9), (37, 19), (52, 15)], "a8462f")
    for x, y in ((3, 3), (60, 3), (12, 12), (52, 15)):
        c.rect(x - 1, y - 1, x, y, "8f2f24")
    c.save("map")


def clock():
    c = Canvas(32, 34)
    solid(c, lambda x, y: is_in_ellipse(x, y, 17, 18, 13, 13), SHADOW, lambda x, y: SHADOW)
    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 14, 13, 13) or is_in_ellipse(x, y, 16, 16, 13, 13), WOOD_LINE, lambda x, y: WOOD_TOP if y < 9 else WOOD)
    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 16, 10, 10), WOOD_LINE, lambda x, y: WHITE_HI)
    for i in range(12):
        a = math.pi * i / 6
        c.dot(round(15.5 + 7.5 * math.sin(a)), round(15.5 - 7.5 * math.cos(a)), "2f2b2a" if i % 3 == 0 else WHITE_LOW)
    c.path([(16, 16), (12, 13)], "2f2b2a")
    c.path([(15, 16), (19, 11)], "2f2b2a")
    c.rect(15, 15, 16, 16, "8f2f24")
    c.save("wall_clock")


def mirror():
    c = Canvas(32, 52)
    c.rect(4, 48, 30, 50, SHADOW)
    c.framed(2, 0, 29, 48, WHITE_MID, WHITE_EDGE, 2)
    c.rect(4, 1, 27, 2, WHITE_HI)
    c.framed(5, 4, 26, 44, "8397a0", WHITE_LINE, 1)
    for y in range(5, 44):
        for x in range(6, 26):
            d = x + y
            c.dot(x, y, "b9c8cd" if 26 <= d <= 31 or 34 <= d <= 35 else "74878f" if y < 7 or x == 6 else "8397a0")
    c.save("mirror")


def bathroom_shelf():
    """Стеклянная полочка с флаконами, под ней полотенце на перекладине."""
    c = Canvas(64, 62)
    c.rect(3, 26, 60, 29, SHADOW)
    c.framed(1, 15, 62, 24, "9fb2bd", "4f5b61")
    c.rect(2, 16, 61, 20, "b9c8cd")
    for x, w, h, fill, light in ((6, 7, 13, "5f7767", "86998a"), (15, 6, 10, "a8634b", "c98a68"), (42, 8, 11, WHITE, WHITE_HI), (52, 6, 14, "6e85a2", "97abc3")):
        c.framed(x, 20 - h, x + w - 1, 20, fill, "2f2b2a", 1)
        c.rect(x + 2, 22 - h, x + 2, 18, light)
        c.framed(x + 1, 17 - h, x + w - 2, 20 - h, WHITE_LOW, "2f2b2a")
    c.framed(5, 32, 58, 34, METAL_HI, METAL_LINE)
    c.rect(18, 60, 46, 61, SHADOW)
    c.framed(16, 30, 45, 59, "a8634b", "4a2620")
    c.rect(17, 31, 44, 33, "c98a68")
    c.rect(17, 34, 44, 34, "9c5f48")
    c.rect(17, 34, 18, 58, "b47040")
    for y in (50, 51, 54):
        c.rect(17, y, 44, y, "cbc1ba")
    c.save("bathroom_shelf")


def tool_board():
    c = Canvas(96, 66)
    c.rect(4, 62, 93, 64, SHADOW)
    c.framed(1, 0, 94, 62, "6b5445", "372220")
    c.rect(2, 1, 93, 2, "836a58")
    for y in range(7, 60, 6):
        for x in range(6, 92, 6):
            c.dot(x, y, "513c32")
    handle, handle_hi, line = "8a5a34", "a87446", "372220"
    # Молоток
    c.framed(13, 14, 17, 48, handle, line)
    c.rect(14, 15, 14, 47, handle_hi)
    c.framed(7, 8, 23, 16, "7b8086", "2b2f35")
    c.rect(8, 9, 22, 10, "a3a8ad")
    # Ножовка: полотно с зубьями и ручка
    for i in range(38):
        depth = 6 + i // 6
        c.rect(30 + i, 12, 30 + i, 12 + depth, "8f969c")
        c.dot(30 + i, 12, "2b2f35")
        c.dot(30 + i, 13, "b9bfc4")
        c.dot(30 + i, 12 + depth + (i % 2), "2b2f35")
    c.framed(67, 9, 80, 28, "8f2f24", line, 3)
    c.framed(71, 14, 76, 23, "6b5445", line, 1)
    # Отвёртки и ключ
    for x, tone, light in ((32, "8f2f24", "b5503f"), (42, "42566a", "6e85a2")):
        c.framed(x, 28, x + 5, 41, tone, line, 1)
        c.rect(x + 2, 30, x + 2, 39, light)
        c.framed(x + 1, 41, x + 4, 55, "8f969c", "2b2f35")
    c.framed(54, 34, 58, 54, "7b8086", "2b2f35")
    c.framed(51, 27, 61, 37, "7b8086", "2b2f35", 2)
    c.rect(55, 27, 57, 32, "6b5445")
    c.rect(55, 38, 55, 53, "a3a8ad")
    stand(c, PLIERS, 72, 58)
    c.save("tool_board")


def conditioners():
    c = Canvas(64, 32)
    c.rect(4, 26, 61, 31, SHADOW)
    c.framed(1, 0, 62, 26, WHITE, WHITE_EDGE, 1)
    c.rect(3, 1, 60, 6, WHITE_HI)
    c.rect(2, 7, 61, 7, WHITE_MID)
    c.rect(2, 19, 61, 19, WHITE_LINE)
    c.rect(2, 20, 61, 24, WHITE_LOW)
    c.rect(5, 21, 58, 23, "4a4541")
    c.rect(5, 22, 58, 22, "6b6560")
    c.rect(52, 14, 53, 15, "6fae6a")
    c.rect(5, 14, 13, 14, WHITE_LOW)
    c.save("conditioner")

    # Наружный блок на кронштейнах
    c = Canvas(64, 62)
    c.rect(5, 55, 60, 59, SHADOW)
    for x in (11, 48):
        c.framed(x, 48, x + 4, 60, METAL, METAL_LINE)
    c.path([(60, 42), (62, 44), (62, 61)], "3b3634")
    c.path([(61, 42), (63, 44), (63, 61)], WHITE_LOW)
    c.framed(2, 0, 60, 54, WHITE_MID, WHITE_EDGE, 1)
    c.rect(3, 1, 59, 12, WHITE_HI)
    c.rect(4, 3, 58, 10, WHITE)
    c.rect(3, 13, 59, 13, WHITE_LINE)
    c.rect(3, 52, 59, 53, WHITE_LOW)
    # Решётка вентилятора
    cx, cy = 23, 33

    def tone(x, y):
        dx, dy = x + 0.5 - cx, y + 0.5 - cy
        r = math.hypot(dx, dy)
        if r < 4:
            return WHITE_LINE
        if int(r) % 4 == 1 or abs(dx) < 1 or abs(dy) < 1:
            return WHITE_LOW
        return "4a4541" if (math.atan2(dy, dx) + r / 9) % (2 * math.pi / 3) < 1.2 else "2f2b2a"

    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, 18, 18), WHITE_EDGE, tone)
    c.rect(45, 14, 45, 53, WHITE_LINE)
    for y in range(18, 34, 3):
        c.rect(48, y, 56, y, WHITE_LINE)
    c.framed(48, 40, 56, 46, "42566a", WHITE_EDGE)
    c.save("conditioner_outdoor")


if __name__ == "__main__":
    cabinet("kitchen_cabinet", 2)
    cabinet("kitchen_cabinet_narrow", 1)
    hood()
    shelves()
    pictures()
    clock()
    mirror()
    bathroom_shelf()
    tool_board()
    conditioners()
