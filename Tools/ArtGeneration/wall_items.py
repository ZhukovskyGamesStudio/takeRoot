"""Рисует то, что висит на стенах. Запуск из корня: python Tools/ArtGeneration/wall_items.py

Стену мы видим анфас, но камера смотрит чуть сверху: у всего, что от стены отступает, виден верх, а под ним тень.
Книги, цветок и кружка взяты с готовой мебели."""
import math
from PIL import Image
import draw
from draw import Canvas, color, SHADOW, WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE, WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE
from draw import is_in_ellipse, solid, top_px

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


def shade_of(tone, k=0.88):
    r, g, b, _ = color(tone)
    return "%02x%02x%02x" % (round(r * k), round(g * k), round(b * k))


def stand(c, im, x, bottom):
    c.im.alpha_composite(im, (x, bottom - im.height + 1))
    c.px = c.im.load()


def board(c, x0, x1, y):
    """Полка глубиной 22 см: сверху видна доска, под ней кромка, кронштейны и тень. Возвращает строку, где стоят предметы."""
    front = y + 2 + top_px(22)
    c.rect(x0 + 2, front + 4, x1 - 2, front + 9, SHADOW)
    for x in (x0 + 7, x1 - 10):
        c.framed(x, front + 3, x + 3, front + 8, WOOD_DARK, WOOD_LINE)
    c.box(x0, y, x1, 22, 4, (WOOD_TOP, WOOD_TOP, WOOD), WOOD_LINE)
    return front - 4


def cabinet(name, cells):
    w = cells * CELL
    c = Canvas(w, 70)
    c.rect(2, 64, w - 3, 69, SHADOW)
    front = c.box(0, 0, w - 1, 33, 44, (KITCHEN_TOP, KITCHEN_HI, KITCHEN), KITCHEN_LINE)
    end = front + 42
    for i in range(cells):
        x0, x1 = i * CELL, i * CELL + CELL - 1
        c.framed(x0, front - 1, x1, end, KITCHEN, KITCHEN_LINE)
        c.rect(x0 + 1, front, x1 - 1, front, KITCHEN_HI)
        c.rect(x0 + 1, front, x0 + 1, end - 1, KITCHEN_HI)
        c.rect(x1 - 1, front + 1, x1 - 1, end - 1, KITCHEN_DARK)
        # Филёнка
        c.framed(x0 + 5, front + 5, x1 - 5, end - 6, KITCHEN, KITCHEN_DARK)
        c.rect(x0 + 6, end - 7, x1 - 6, end - 7, KITCHEN_HI)
        # Ручки внизу и у пары створок рядом
        x = x1 - 5 if i % 2 == 0 else x0 + 2
        c.rect(x, end - 12, x + 2, end - 5, KITCHEN_DARK)
        c.rect(x, end - 13, x + 1, end - 6, METAL)
        c.rect(x, end - 13, x, end - 10, METAL_HI)
    c.save(name)


def hood():
    """Купол во всю глубину плиты, на нём у стены стоит короб воздуховода и уходит под потолок."""
    c = Canvas(64, 107)
    c.rect(5, 102, 58, 106, SHADOW)
    top = 62
    front = c.box(1, top, 62, 50, 10, (METAL_HI, "a39c9d", METAL_LOW), METAL_LINE)
    c.rect(2, top + 1, 61, top + 1, METAL)
    c.rect(2, front, 61, front, METAL)
    for x in (42, 47, 52):
        c.rect(x, front + 4, x + 2, front + 6, METAL_LINE)
    c.dot(10, front + 5, "a8462f")
    # Купол сужается к стене
    for i in range(8):
        for x in (1 + i, 62 - i):
            c.rect(x, top, x, top + (8 - i) * 3 - 1, (0, 0, 0, 0))
            c.rect(x, top + (8 - i) * 3 - 3, x, top + (8 - i) * 3 - 1, METAL_LINE)
    # Короб мельче купола: его передняя грань встаёт на купол, не доходя до края
    base = top + top_px(26)
    c.rect(43, top + 3, 47, base, METAL)
    y = c.box(21, 0, 42, 26, base - 1 - top_px(26), (METAL_HI, "a39c9d", METAL), METAL_LINE)
    c.rect(22, y, 23, base - 1, METAL_HI)
    c.rect(39, y, 41, base - 1, METAL_LOW)
    c.save("kitchen_hood")


def jar(c, x, bottom, w, h, fill, light, lid):
    c.cylinder(x + w / 2, bottom, w, h, fill, light, lid, "2f2624")
    c.cylinder(x + w / 2, bottom - h, w, 3, lid, WHITE_LOW, "a08a6a" if lid != WHITE_LOW else WHITE_HI, "2f2624")


def plates(c, x, bottom):
    for i in range(4):
        y = bottom - 3 - i * 2
        solid(c, lambda a, b: is_in_ellipse(a, b, x + 9, y, 9, 4), WHITE_EDGE, lambda a, b: WHITE)
    solid(c, lambda a, b: is_in_ellipse(a, b, x + 9, bottom - 9, 6, 2.5), WHITE_LOW, lambda a, b: WHITE_HI)


def ivy(c, x, bottom):
    """Плющ: горшок стоит на полке, плети свисают."""
    c.cylinder(x + 7, bottom, 12, 7, "9a5a44", "b0705a", "3a2a20", "4a2620")
    c.cylinder(x + 7, bottom - 7, 15, 3, "ab6a50", "c08468", "3a2a20", "4a2620")
    dark, mid, light = "24381f", "3d5a2e", "567a3c"
    # Куст круглый, поэтому сверху видна светлая макушка
    solid(c, lambda a, b: is_in_ellipse(a, b, x + 7, bottom - 17, 10, 7), dark,
          lambda a, b: (light if (a * 5 + b * 3) % 7 < 5 else mid) if is_in_ellipse(a, b, x + 6, bottom - 20, 7, 4) else mid if (a * 5 + b * 3) % 7 < 5 else dark)
    for dx, length in ((-2, 16), (3, 9), (16, 20), (11, 7)):
        for i in range(length):
            wave = (0, 1, 1, 0, -1, -1)[i // 2 % 6]
            y = bottom - 14 + i
            c.dot(x + dx + wave, y, dark)
            if i % 4 < 2:
                c.dot(x + dx + wave - 1, y, mid)
                c.dot(x + dx + wave + 1, y, light if i % 8 < 4 else mid)


def shelves():
    c = Canvas(64, 58)
    y = board(c, 1, 62, 34)
    stand(c, BOOKS, 4, y)
    stand(c, BOOK_STACK, 36, y)
    c.save("shelf_books")

    c = Canvas(64, 58)
    y = board(c, 1, 62, 34)
    stand(c, FLOWER, 6, y)
    stand(c, MUG, 25, y)
    ivy(c, 43, y)
    c.save("shelf_plants")

    c = Canvas(64, 50)
    y = board(c, 1, 62, 26)
    jar(c, 4, y, 10, 11, "8a6a3c", "a8854f", "5b4a3a")
    jar(c, 15, y, 10, 9, "7a3f33", "96574a", "5b4a3a")
    plates(c, 27, y)
    stand(c, MUG, 48, y)
    c.save("shelf_dishes")

    c = Canvas(64, 50)
    y = board(c, 1, 62, 26)
    # Разного роста и ширины, одну уже съели
    for x, w, h, fill, light, lid in ((4, 11, 11, "7a3f33", "96574a", "8e7847"), (16, 13, 8, "5f6b3a", "7d8a4e", WHITE_LOW),
                                      (41, 14, 13, "8a6a3c", "a8854f", "8e7847")):
        jar(c, x, y, w, h, fill, light, lid)
    c.save("shelf_jars")


def frame(c, x, y, w, h, mat="b5aa9b"):
    """Рама с паспарту, внутри остаётся место под рисунок. Возвращает его левый верхний угол и размер."""
    c.rect(x + 2, y + h, x + w, y + h + 2, SHADOW)
    c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
    c.rect(x + 1, y + 1, x + w - 2, y + top_px(4), WOOD_TOP)
    c.has_top = True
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
                ("7d97a3" if (x // 5 + y * 3) % 7 else "a7b6b8") if river else ("4d5d39", "55663f", "5f7045")[int(y + 2 * math.sin(x / 5)) // 4 % 3]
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
    # Готовый цветок со стола: две головки из того же рисунка
    bloom = FLOWER.crop((0, 0, FLOWER.width, FLOWER.height * 3 // 5))
    c.im.alpha_composite(bloom, (x0 + 9 - bloom.width // 2, y0 + 17 - bloom.height))
    c.framed(x0 + 5, y0 + 16, x0 + 12, y0 + 25, "6e85a2", "33414f", 1)
    c.rect(x0 + 7, y0 + 18, x0 + 7, y0 + 23, "97abc3")
    c.save("picture_flowers")

    # Ковёр на стене: кайма, ромбы, снизу короткая бахрома
    red, dark, sand, line = "7c443b", "55302c", "b39a72", "3a2321"
    c = Canvas(64, 48)
    c.rect(6, 40, 61, 45, SHADOW)
    c.framed(3, 1, 59, 40, red, line)
    c.framed(5, 3, 57, 38, dark, dark)
    c.framed(7, 5, 55, 36, red, sand)
    for x in range(8, 55):
        for y in range(6, 36):
            d = abs((x - 7) % 16 - 8) + abs(y - 20.5) * 0.62
            tone = sand if 7 <= d < 8 else dark if 4 <= d < 7 else sand if 2 <= d < 3 else red
            c.dot(x, y, tone if (x + y * 3) % 11 else shade_of(tone))
    for x in range(4, 59, 2):
        c.rect(x, 41, x, 42 + (x * 7 % 3 == 0), sand)
    c.save("wall_rug", flat="ковёр прибит к стене")

    # Семейные фотографии
    c = Canvas(64, 48)
    for x, y, w, h, people in ((2, 8, 20, 25, 1), (24, 1, 22, 22, 2), (25, 25, 17, 20, 0), (48, 10, 14, 18, 1)):
        px, py, pw, ph = x + 2, y + 3, w - 4, h - 5
        c.rect(x + 1, y + h, x + w, y + h, SHADOW)
        c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
        c.rect(x + 1, y + 1, x + w - 2, y + top_px(3), WOOD_TOP)
        c.has_top = True
        c.rect(px, py, px + pw - 1, py + ph - 1, "a89a83")
        c.rect(px, py + ph - 5, px + pw - 1, py + ph - 1, "8c7c66")
        if people == 0:
            # Дача: домик под деревом
            c.rect(px, py, px + pw - 1, py + 6, "9aa39a")
            c.rect(px, py + 10, px + pw - 1, py + ph - 1, "6b7550")
            c.rect(px + 1, py + 7, px + 7, py + 12, "b7a78a")
            for i in range(4):
                c.rect(px + i, py + 6 - i, px + 8 - i, py + 6 - i, "7c443b")
            c.rect(px + 3, py + 9, px + 4, py + 12, "4d4238")
            c.rect(px + 9, py + 3, px + 11, py + 8, "4d5d39", 1)
            c.rect(px + 10, py + 9, px + 10, py + 11, "4d4238")
        for i in range(people):
            cx = px + pw * (2 * i + 1) // (2 * people)
            body = "4d4238" if i % 2 == 0 else "6d4a40"
            c.rect(cx - 3, py + ph - 7, cx + 2, py + ph - 1, body, 1)
            c.rect(cx - 2, py + ph - 12, cx + 1, py + ph - 8, "c9ad8e")
            c.rect(cx - 2, py + ph - 13, cx + 1, py + ph - 12, "3a2c24")
            if i == 1 or w == 14:
                # Длинные светлые волосы
                c.rect(cx - 3, py + ph - 13, cx + 2, py + ph - 12, "8a6a42", 1)
                c.rect(cx - 3, py + ph - 12, cx - 3, py + ph - 7, "8a6a42")
                c.rect(cx + 2, py + ph - 12, cx + 2, py + ph - 7, "8a6a42")
    c.save("photos")

    # Карта города: кварталы, река и кнопки
    c = Canvas(64, 48)
    c.rect(3, 44, 62, 46, SHADOW)
    c.framed(1, 1, 62, 44, "b0a384", "5b4f3a")
    for y in range(3, 43):
        for x in range(3, 61):
            river = abs(y - 28 - 6 * math.sin(x / 9)) < 2.5
            column = sum(x >= s for s in (9, 21, 30, 46, 54))
            row = sum(y >= s for s in ((8, 17, 37) if column < 3 else (13, 21, 38)))
            street = x in (9, 21, 30, 46, 54) or y in ((8, 17, 37) if column < 3 else (13, 21, 38)) or abs(x + y * 1.4 - 78) < 0.8
            block = (column * 7 + row * 5) % 6
            c.dot(x, y, "7d97a3" if river else "cbbf9f" if street else ("a39674", "a89b78", "8b9169", "a39674", "a08a6a", "a89b78")[block])
    c.path([(12, 12), (28, 9), (37, 19), (52, 15)], "a8462f")
    for x, y in ((3, 3), (60, 3), (12, 12), (52, 15)):
        c.rect(x - 1, y - 1, x, y, "8f2f24")
    c.save("map", flat="лист бумаги на стене")


def clock():
    c = Canvas(32, 34)
    solid(c, lambda x, y: is_in_ellipse(x, y, 17, 18, 13, 13), SHADOW, lambda x, y: SHADOW)
    # Часы висят вертикально: циферблат круглый, а сверху виден бок корпуса
    c.has_top = True
    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 16 - top_px(4), 13, 13) or is_in_ellipse(x, y, 16, 16, 13, 13), WOOD_LINE, lambda x, y: WOOD_TOP if y < 9 else WOOD)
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
    c.rect(4, 1, 27, top_px(4), WHITE_HI)
    c.has_top = True
    c.framed(5, 4, 26, 44, "8397a0", WHITE_LINE, 1)
    for y in range(5, 44):
        for x in range(6, 26):
            d = x + y
            c.dot(x, y, "a6b6bc" if 22 <= d <= 27 and y < 19 or 58 <= d <= 59 and 33 < y < 40 else "66787f" if x == 25 or y == 43 or x > 20 and y > 38 and (x + y) % 3 == 0 else "74878f" if y < 7 or x == 6 else "8397a0")
    c.save("mirror")


def bathroom_shelf():
    """Стеклянная полочка глубиной 14 см с флаконами, под ней полотенце на перекладине."""
    c = Canvas(64, 64)
    c.rect(3, 26, 60, 30, SHADOW)
    front = c.box(1, 15, 62, 14, 2, ("b9c8cd", "9fb2bd", "8397a0"), "4f5b61")
    for x, w, h, fill, light in ((5, 9, 9, "5f7767", "86998a"), (17, 8, 6, "a8634b", "c98a68"), (41, 10, 7, WHITE, WHITE_HI), (53, 8, 9, "6e85a2", "97abc3")):
        c.cylinder(x + w / 2, front - 3, w, h, fill, light, light, "2f2b2a")
        c.cylinder(x + w / 2, front - 3 - h, w - 4, 2, WHITE_LOW, WHITE, WHITE_HI, "2f2b2a")
    # Перекладина отступает от стены на держателях
    for x in (7, 54):
        c.framed(x, 29, x + 2, 29 + top_px(7), METAL_HI, METAL_LINE)
    c.framed(5, 32, 58, 34, METAL_HI, METAL_LINE)
    c.rect(18, 61, 46, 63, SHADOW)
    c.framed(16, 31, 45, 61, "8c4d45", "4a2620")
    c.rect(17, 32, 44, 34, "a5675a")
    c.rect(17, 35, 44, 35, "73403a")
    for x in (24, 38):
        c.rect(x, 36, x + 1, 60, "73403a")
        c.rect(x - 2, 36, x - 2, 60, "9c5a50")
    for y in (52, 53, 56):
        c.rect(17, y, 44, y, "cbc1ba")
    c.save("bathroom_shelf")


def tool_board():
    c = Canvas(96, 66)
    c.rect(4, 62, 93, 64, SHADOW)
    c.framed(1, 0, 94, 62, "6b5445", "372220")
    c.rect(2, 1, 93, top_px(4), "836a58")
    c.has_top = True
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
    c = Canvas(64, 34)
    c.rect(4, 30, 61, 33, SHADOW)
    front = c.box(1, 0, 62, 21, 17, (WHITE_HI, WHITE, WHITE_MID), WHITE_EDGE)
    # Решётка, через которую он забирает воздух, сверху
    for y in range(4, front - 4, 2):
        c.rect(6, y, 57, y, WHITE_MID)
    c.rect(2, front, 61, front, WHITE)
    c.rect(2, front + 9, 61, front + 9, WHITE_LINE)
    c.rect(4, front + 11, 59, front + 13, "4a4541")
    c.rect(4, front + 12, 59, front + 12, "6b6560")
    c.rect(52, front + 4, 53, front + 5, "5b6f34")
    c.rect(5, front + 4, 13, front + 4, WHITE_LOW)
    c.save("conditioner")

    # Наружный блок на кронштейнах
    c = Canvas(64, 66)
    c.rect(5, 58, 60, 63, SHADOW)
    for x in (11, 48):
        c.framed(x, 54, x + 4, 64, METAL, METAL_LINE)
    c.path([(61, 40), (62, 42), (62, 65)], "3b3634")
    c.path([(62, 40), (63, 42), (63, 65)], WHITE_LOW)
    front = c.box(2, 0, 60, 32, 38, (WHITE_HI, WHITE, WHITE_MID), WHITE_EDGE)
    c.rect(5, 3, 57, front - 5, WHITE)
    c.rect(6, 4, 57, front - 5, "c4bab3")
    end = front + 36
    c.rect(3, end - 1, 59, end, WHITE_LOW)
    # Решётка вентилятора стоит вертикально, поэтому круг не сплющен
    cx, cy = 22, front + 17

    def tone(x, y):
        dx, dy = x + 0.5 - cx, y + 0.5 - cy
        r = math.hypot(dx, dy)
        if r < 4:
            return WHITE_LINE
        if int(r) % 4 == 1 or abs(dx) < 1 or abs(dy) < 1:
            return WHITE_LOW
        return "4a4541" if (math.atan2(dy, dx) + r / 9) % (2 * math.pi / 3) < 1.2 else "2f2b2a"

    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, 16, 16), WHITE_EDGE, tone)
    c.rect(43, front, 43, end, WHITE_LINE)
    for y in range(front + 4, front + 19, 3):
        c.rect(47, y, 56, y, WHITE_LINE)
    c.framed(47, end - 12, 56, end - 6, WHITE_LINE, WHITE_EDGE)
    # Подтёк ржавчины от крепления
    c.rect(13, end - 6, 13, end - 1, "8a6a55")
    c.rect(30, end - 3, 30, end - 1, "8a6a55")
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
