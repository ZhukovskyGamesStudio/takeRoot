"""Рисует то, что висит на стенах. Запуск из корня: python Tools/ArtGeneration/wall_items.py

Стену мы видим анфас, но камера смотрит чуть сверху: у всего, что от стены отступает, виден верх, а под ним тень.
Книги, цветок и кружка взяты с готовой мебели."""
import math
from PIL import Image
import draw
from draw import Canvas, color, SHADOW, WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE, WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE
from draw import is_in_ellipse, solid, top_px

draw.OUT = "Assets/Sprites/Generated/Furniture/WallItems"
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
    return "%02x%02x%02x" % tuple(min(255, round(v * k)) for v in (r, g, b))


def stand(c, im, x, bottom):
    c.im.alpha_composite(im, (x, bottom - im.height + 1))
    c.px = c.im.load()


def board(c, x0, x1, y):
    """Полка глубиной 22 см: сверху видна доска, под ней кромка, кронштейны и тень. Возвращает строку, где стоят предметы."""
    front = y + 2 + top_px(22)
    c.rect(x0 + 2, front + 4, x1 - 2, front + 8, SHADOW)
    for x in (x0 + 7, x1 - 11):
        # Кронштейн прикручен к стене: с нашей стороны это прямая планка в тени доски
        c.rect(x, front + 3, x + 3, front + 8, WOOD_LINE)
        c.rect(x + 1, front + 3, x + 2, front + 7, WOOD_DARK)
        c.dot(x + 1, front + 6, WOOD_TOP)
    c.box(x0, y, x1, 22, 4, (WOOD_TOP, WOOD_TOP, WOOD), WOOD_LINE)
    return front - 4


def contact(c, x0, x1, y):
    """Тень предмета на доске: по ширине донышка, со сдвигом вправо."""
    c.rect(x0, y, x1 + 2, y, WOOD)
    c.rect(x0 + 1, y + 1, x1 + 1, y + 1, WOOD)


def cabinet(name, cells):
    w = cells * CELL
    c = Canvas(w, 70)
    c.rect(0, 64, w - 1, 69, SHADOW)  # во всю ширину: шкафы висят вплотную, тень ряда не рвётся на стыках
    front = c.box(0, 0, w - 1, 33, 44, (KITCHEN_TOP, KITCHEN_HI, KITCHEN), KITCHEN_LINE)
    for x, y, size in ((4, 4, 13), (12, 9, 9), (36, 6, 17), (44, 13, 11), (6, 14, 12)):
        c.rect(x, y, min(w - 3, x + size), y, "7a6357")
    end = front + 42
    for i in range(cells):
        x0, x1 = i * CELL, i * CELL + CELL - 1
        c.framed(x0, front - 1, x1, end, KITCHEN, KITCHEN_LINE)
        # Крышка чуть нависает: под ней тень, светлое ребро створки ниже
        c.rect(x0 + 1, front, x1 - 1, front, KITCHEN_DARK)
        c.rect(x0 + 1, front + 1, x1 - 1, front + 1, KITCHEN_HI)
        c.rect(x0 + 1, end - 1, x1 - 1, end - 1, KITCHEN_DARK)
        # Филёнка утоплена: сверху тень, снизу светлое ребро
        c.framed(x0 + 6, front + 6, x1 - 6, end - 6, KITCHEN, KITCHEN_DARK)
        c.rect(x0 + 7, front + 7, x1 - 7, front + 7, "523f3b")
        c.rect(x0 + 7, end - 7, x1 - 7, end - 7, KITCHEN_HI)
        for dx, top, size in ((11, 12, 14), (16, 18, 11), (20, 10, 9)):
            c.rect(x0 + dx, front + top, x0 + dx, front + top + size, "54413c")
        # Ручки внизу у стыка пары створок, обе целиком на раме двери
        x = x1 - 4 if i % 2 == 0 else x0 + 3
        c.rect(x, end - 13, x + 1, end - 6, METAL)
        c.rect(x, end - 13, x, end - 8, METAL_HI)
        c.rect(x, end - 5, x + 1, end - 5, KITCHEN_DARK)
    c.save(name)


def polygon(c, points, tone):
    """Выпуклый многоугольник; tone(x, y) — цвет."""
    for y in range(c.im.height):
        cross = []
        for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
            if y0 != y1 and min(y0, y1) <= y <= max(y0, y1):
                cross.append(x0 + (x1 - x0) * (y - y0) / (y1 - y0))
        if cross:
            for x in range(round(min(cross)), round(max(cross)) + 1):
                c.dot(x, y, tone(x, y))


def hood():
    """Купол глубиной 50 см — усечённая пирамида, из неё короб 26 см поднимается под потолок, верх которого не виден."""
    c = Canvas(64, 107)
    c.rect(5, 98, 60, 104, SHADOW)
    lip, wall, rise = 90, 62, 14
    duct = top_px(26)
    left, right = 21, 42
    back, front = wall - rise, wall - rise + duct
    polygon(c, [(1, wall), (left, back), (left, front), (1, lip)], lambda x, y: "716a6b")
    polygon(c, [(62, wall), (right, back), (right, front), (62, lip)], lambda x, y: "6c6465")
    polygon(c, [(1, lip), (62, lip), (right, front), (left, front)], lambda x, y: "8f888a" if y < front + 10 else "857d7f" if y < front + 20 else "7b7374")
    for a, b in (((1, wall), (left, back)), ((62, wall), (right, back)), ((1, wall), (1, lip)), ((62, wall), (62, lip))):
        c.path([a, b], METAL_LINE)
    c.path([(left, front), (2, lip)], "a39c9d")
    c.path([(right, front), (61, lip)], "5a5253")
    # Козырёк с кнопками
    c.framed(1, lip, 62, lip + 7, METAL, METAL_LINE)
    c.rect(2, lip + 1, 61, lip + 1, "a39c9d")
    for x in (44, 48, 52):
        c.rect(x, lip + 4, x + 1, lip + 4, METAL_LINE)
    c.dot(56, lip + 4, "a8462f")
    # Короб идёт вверх до потолка, у потолка фланец
    c.framed(left, 2, right, front, METAL, METAL_LINE)
    c.has_top = True
    y = 4
    c.framed(left - 2, 0, right + 2, 3, METAL, METAL_LINE)
    c.rect(left - 1, 1, right + 1, 1, METAL_HI)
    c.rect(left + 1, 4, right - 1, 5, METAL_LOW)
    c.rect(left + 1, y, left + 2, front - 1, METAL_HI)
    c.rect(right - 2, y, right - 1, front - 1, METAL_LOW)
    seam = 34
    c.rect(left + 1, seam, right - 1, seam, METAL_LOW)
    c.rect(left + 1, seam + 1, right - 1, seam + 1, METAL_HI)
    # Фланец на стыке с куполом и тень под ним
    c.framed(left - 1, front - 3, right + 1, front, METAL_HI, METAL_LINE)
    c.rect(left, front + 1, right, front + 2, METAL_LOW)
    c.save("kitchen_hood")


def jar(c, x, bottom, w, h, fill, light, lid, empty=0):
    """Банка: стекло, сквозь него видно содержимое; empty — сколько строк сверху пусто. Крышка с боком чуть уже банки."""
    line, glass, glass_hi = "2f2624", "8b9590", "b4bdb8"
    contact(c, x, x + w - 1, bottom)
    ry = max(1, round(w / 2) / 2)
    top = round(bottom + 1 - ry - h)
    c.cylinder(x + w / 2, bottom, w, h, fill, fill, glass, line)
    for i in range(1, w - 1):
        curve = round(ry * (1 - ((i + 0.5 - w / 2) / (w / 2)) ** 2) ** 0.5)
        end = round(bottom + 1 - ry) + curve
        for y in range(top - 1, end - 1):
            level = top + curve + empty - 1
            c.dot(x + i, y, glass if y < level else shade_of(fill, 0.72) if y == level else fill)
        if i == 2:
            c.rect(x + i, top + curve - 1, x + i, top + curve + empty - 2, glass_hi)
            c.rect(x + i, top + curve + empty, x + i, end - 3, light)
    # Крышка: верх, бок в две строки, под ним одна тёмная линия
    c.cylinder(x + w / 2, top + round(ry), w - 2, 2, shade_of(lid, 0.78), shade_of(lid, 0.9), lid, line)


def book_pile(c, x, bottom):
    """Две книги лежат: у каждой сверху обложка, спереди корки и обрез между ними."""
    contact(c, x, x + 21, bottom)
    for dx, w, foot, cover, cover_hi in ((0, 22, bottom, "4a5a6a", "61748a"), (2, 18, bottom - 6, "7c443b", "96574a")):
        x0, x1 = x + dx, x + dx + w - 1
        line = shade_of(cover, 0.5)
        c.framed(x0, foot - 15, x1, foot, cover, line)
        c.rect(x0 + 1, foot - 14, x1 - 1, foot - 6, cover_hi)
        c.rect(x0 + 1, foot - 5, x1 - 1, foot - 5, cover)
        c.rect(x0 + 1, foot - 4, x1 - 1, foot - 2, "b5a88e")
        c.rect(x0 + 1, foot - 3, x1 - 1, foot - 3, "978a72")
        c.rect(x0, foot - 5, x0 + 2, foot - 1, cover)
        c.rect(x0, foot - 5, x0, foot, line)
        c.rect(x0 + 4, foot - 13, x0 + 4, foot - 7, cover)


def plates(c, x, bottom):
    """Стопка: у каждой тарелки светлый выгнутый край и сплошная тёмная линия под ним, внизу узкое донце."""
    contact(c, x + 4, x + 14, bottom)
    cx, top = x + 9, bottom - 11

    def curve(k):
        return 2 if abs(k + 0.5) < 5 else 1 if abs(k + 0.5) < 8 else 0

    c.framed(cx - 6, bottom - 2, cx + 5, bottom, WHITE_LOW, "6b5f5b", 1)
    for i in range(3, -1, -1):
        y = top + i * 2
        for k in range(-9, 9):
            c.rect(cx + k, y, cx + k, y + curve(k), WHITE_HI)
            c.dot(cx + k, y + curve(k) + 1, WHITE_LINE if i < 3 else "6b5f5b")
        # Бока ровные: тарелки одинаковые
        for k in (-10, 9):
            c.rect(cx + k, y, cx + k, y + 1, "6b5f5b")
    solid(c, lambda a, b: is_in_ellipse(a, b, cx, top, 10, 4.5) and b <= top, "6b5f5b", lambda a, b: WHITE_HI)
    c.rect(cx - 9, top, cx + 8, top, WHITE_HI)
    solid(c, lambda a, b: is_in_ellipse(a, b, cx, top - 0.4, 6.5, 2.6), WHITE_LOW, lambda a, b: WHITE_MID)


def ivy(c, x, bottom):
    """Плющ: горшок с цельным венчиком, куст из пучков листьев, плети переваливаются через край полки."""
    contact(c, x + 1, x + 12, bottom)
    c.cylinder(x + 7, bottom, 12, 7, "9a5a44", "b0705a", "3a2a20", "4a2620")
    c.cylinder(x + 7, bottom - 7, 14, 2, "ab6a50", "c08468", "3a2a20", "4a2620")
    dark, mid, light = "24381f", "3d5a2e", "567a3c"
    # Плети: по полке, через кромку вниз. Листья через разные промежутки, то с одной стороны, то с обеих
    for points, leaves in ((((x + 1, bottom - 10), (x - 2, bottom - 4), (x - 3, bottom + 3), (x - 3, bottom + 16)), (3, 8, 10, 15, 19, 24)),
                           (((x + 13, bottom - 10), (x + 15, bottom - 2), (x + 15, bottom + 3), (x + 14, bottom + 9)), (2, 7, 12, 16)),
                           (((x + 6, bottom - 9), (x + 5, bottom - 3), (x + 6, bottom + 2)), (4, 9))):
        line = []
        for (xa, ya), (xb, yb) in zip(points, points[1:]):
            n = max(abs(xb - xa), abs(yb - ya))
            line += [(round(xa + (xb - xa) * i / n), round(ya + (yb - ya) * i / n)) for i in range(n)]
        for a, b in line:
            c.dot(a, b, dark)
        for k, i in enumerate(leaves):
            if i < len(line):
                a, b = line[i]
                side = (1, -1, -1, 1, 1, -1)[k]
                c.rect(min(a + side, a + side * 2), b, max(a + side, a + side * 2), b + 1, mid)
                c.dot(a + side * 2, b, light)
                c.dot(a + side, b + 2, dark)
                if k % 3 == 0:
                    c.rect(a - side, b + 1, a - side, b + 2, mid)
    # Пучки: сзади и ниже тёмные, ближе к верху светлые
    for a, b, rx, ry in ((0, -13, 4, 3), (13, -14, 4, 3.4), (4, -18, 5, 3.6), (10, -20, 4.4, 3.4), (7, -12, 5, 3), (3, -14, 3.4, 2.6), (11, -15, 3.4, 2.6)):
        cx, cy = x + a, bottom + b
        solid(c, lambda i, j: is_in_ellipse(i, j, cx, cy, rx, ry), dark, lambda i, j: light if j < cy - 0.6 and (i + j) % 3 else mid)
    for a, b in ((-4, -15), (16, -15), (13, -21), (6, -22)):
        c.rect(x + a, bottom + b, x + a + 1, bottom + b, mid)


def shelves():
    c = Canvas(64, 58)
    y = board(c, 1, 62, 34)
    contact(c, 6, 4 + BOOKS.width - 2, y)
    stand(c, BOOKS, 4, y)
    book_pile(c, 36, y)
    c.save("shelf_books")

    c = Canvas(64, 58)
    y = board(c, 1, 62, 34)
    contact(c, 8, 4 + FLOWER.width - 1, y)
    stand(c, FLOWER, 6, y)
    contact(c, 26, 23 + MUG.width, y)
    stand(c, MUG, 25, y)
    ivy(c, 44, y)
    c.save("shelf_plants")

    c = Canvas(64, 50)
    y = board(c, 1, 62, 26)
    jar(c, 4, y, 10, 11, "8a6a3c", "a8854f", "8e7847", 2)
    jar(c, 15, y, 10, 8, "7a3f33", "96574a", "8e7847")
    plates(c, 27, y)
    contact(c, 47, 45 + MUG.width, y)
    stand(c, MUG, 46, y)
    c.save("shelf_dishes")

    c = Canvas(64, 50)
    y = board(c, 1, 62, 26)
    # Разного роста и ширины, две уже начали
    for x, w, h, fill, light, lid, empty in ((4, 11, 11, "7a3f33", "96574a", "8e7847", 0), (16, 13, 8, "5f6b3a", "7d8a4e", WHITE_LOW, 3),
                                             (31, 10, 9, "8f6d3a", "ad8a50", "8e7847", 0), (44, 14, 13, "8a5a2c", "a8763f", "8e7847", 4)):
        jar(c, x, y, w, h, fill, light, lid, empty)
    c.save("shelf_jars")


def frame(c, x, y, w, h, mat="b5aa9b"):
    """Рама с паспарту, внутри остаётся место под рисунок. Возвращает его левый верхний угол и размер."""
    c.rect(x + 2, y + h, x + w, y + h + 1, SHADOW)
    c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
    c.rect(x + 1, y + 1, x + w - 2, y + top_px(4), WOOD_TOP)
    c.has_top = True
    c.framed(x + 3, y + 4, x + w - 4, y + h - 4, mat, WOOD_LINE)
    # Планка сверху бросает тень на паспарту, ребро нижней смотрит вверх и ловит свет
    c.rect(x + 4, y + 5, x + w - 5, y + 5, shade_of(mat, 0.72))
    c.rect(x + 4, y + h - 4, x + w - 5, y + h - 4, WOOD_TOP)
    return x + 6, y + 7, w - 12, h - 13


def landscape():
    """Река из-за складки холма, солнце садится за гору, три отдельные ели."""
    c = Canvas(64, 48)
    x0, y0, w, h = frame(c, 1, 0, 62, 45)

    def far(x):
        return 11 + 3 * math.sin(x / 7) + 2 * math.sin(x / 3.1)

    def near(x):
        return 17 + 3 * math.sin(x / 11 + 2)

    for y in range(h):
        for x in range(w):
            sky = "8a9fa8" if y < 4 else "a3aaa0" if y < 8 else "b8a888"
            sun = (x + 0.5 - 33) ** 2 + (y + 0.5 - 8) ** 2
            if y < far(x):
                tone = "e6d6a4" if sun < 9 else "cdb88c" if sun < 20 else sky
            elif y < near(x):
                tone = "6c8072" if y < far(x) + 1 else "5c7264"
            else:
                tone = ("5f7045", "55663f", "4d5d39")[min(2, int((y - near(x)) / 5))]
            # Русло выходит из-за холма ниткой и расширяется к нам
            t = (y - 18) / (h - 18)
            if t >= 0:
                bed = 24 + 9 * t + 5 * math.sin(t * 5)
                half = 1.1 + 5.6 * t * t
                if abs(x + 0.5 - bed) < half:
                    tone = "7d97a3" if abs(x + 0.5 - bed) < half - 1 or half < 1.5 else "66808c"
            c.dot(x0 + x, y0 + y, tone)
    for y, shift, size in ((25, 0, 2), (28, -2, 3), (30, 1, 4)):
        t = (y - 18) / (h - 18)
        x = round(24 + 9 * t + 5 * math.sin(t * 5)) + shift - size // 2
        c.rect(x0 + x, y0 + y, x0 + x + size, y0 + y, "a7b6b8")
    for x, foot, tall in ((4, 27, 11), (10, 24, 8), (17, 28, 13)):
        c.rect(x0 + x, y0 + foot - 1, x0 + x, y0 + foot, "2f261f")
        for i in range(tall):
            half = (0, 0, 1, 1, 2, 1, 2, 2, 3, 2, 3, 3, 3)[i]
            c.rect(x0 + x - half, y0 + foot - 1 - tall + i, x0 + x + half, y0 + foot - 1 - tall + i, "2c3a2b")
            if half:
                c.rect(x0 + x - half, y0 + foot - 1 - tall + i, x0 + x - 1, y0 + foot - 1 - tall + i, "3d5035")
    c.save("picture_landscape")


def bouquet():
    """Три цветка на стеблях в вазе с горлом, ваза стоит на столе."""
    c = Canvas(32, 46)
    x0, y0, w, h = frame(c, 1, 0, 30, 43, "7d705c")
    c.rect(x0, y0, x0 + w - 1, y0 + h - 1, "4f5a55")
    c.rect(x0, y0, x0 + w - 1, y0, "414a46")
    c.rect(x0, y0 + 23, x0 + w - 1, y0 + h - 1, "6e4f3b")
    c.rect(x0, y0 + 23, x0 + w - 1, y0 + 23, "80604a")
    c.rect(x0 + 7, y0 + 27, x0 + 15, y0 + 28, "523a2b")
    mouth = (x0 + 9, y0 + 16)
    for bx, by in ((x0 + 4, y0 + 8), (x0 + 10, y0 + 4), (x0 + 14, y0 + 9)):
        c.path([(bx, by), (mouth[0] + (bx - mouth[0]) // 4, mouth[1] + 1)], "3d5a2e")
    for lx, ly in ((x0 + 3, y0 + 13), (x0 + 11, y0 + 13), (x0 + 6, y0 + 12)):
        c.rect(lx, ly, lx + 2, ly + 1, "4d6b38")
    for (bx, by), (dark, mid, light) in zip(((x0 + 4, y0 + 8), (x0 + 14, y0 + 9), (x0 + 10, y0 + 4)),
                                            (("6e2a25", "9c4034", "b9604a"), ("7a5a22", "b08a38", "cfae5c"), ("6e2a25", "a8462f", "c4694c"))):
        solid(c, lambda a, b: is_in_ellipse(a, b, bx + 0.5, by + 0.5, 3.4, 3.2), dark, lambda a, b: light if b < by else mid)
        # Вырезы между лепестками и линии от сердцевины
        for a, b in ((-2, 0), (3, 1), (0, -2), (1, 3)):
            c.dot(bx + a, by + b, dark)
        for a, b in ((-3, -1), (3, -2), (-2, 3)):
            c.dot(bx + a, by + b, "4f5a55")
        c.rect(bx, by, bx + 1, by + 1, "4a2f1c")
    # Ваза: горло эллипсом, плечи, сужение к дну
    for y in range(17, 28):
        half = (3, 3, 2, 3, 4, 4, 4, 4, 3, 3, 2)[y - 17]
        c.rect(x0 + 9 - half, y0 + y, x0 + 9 + half, y0 + y, "33414f")
        c.rect(x0 + 10 - half, y0 + y, x0 + 8 + half, y0 + y, "6e85a2")
        c.dot(x0 + 10 - half, y0 + y, "97abc3")
        c.dot(x0 + 8 + half, y0 + y, "566b85")
    c.rect(x0 + 7, y0 + 17, x0 + 11, y0 + 17, "26313c")
    for x in (x0 + 8, x0 + 9, x0 + 10):
        c.dot(x, y0 + 17, "3d5a2e")
    c.rect(x0 + 7, y0 + 18, x0 + 11, y0 + 18, "a9bbd0")
    c.rect(x0 + 7, y0 + 27, x0 + 11, y0 + 27, "33414f")
    c.save("picture_flowers")


def rug():
    """Ковёр прибит гвоздиками и между ними чуть провисает, снизу кисти."""
    red, dark, sand, line = "7c443b", "55302c", "b39a72", "3a2321"
    c = Canvas(64, 48)
    pins = (4, 17, 31, 45, 58)

    def sag(x):
        a = max(p for p in pins if p <= x) if x >= pins[0] else pins[0]
        b = min((p for p in pins if p > x), default=pins[-1])
        return 1 if b > a and 3 < x - a < b - a - 3 else 0

    def hem(x):
        return 38 + sag(x)

    for x in range(3, 60):
        c.rect(x + 1, hem(x) + 1, x + 1, hem(x) + 2, SHADOW)
    for x in range(3, 60):
        top, end = 1 + sag(x), hem(x)
        fold = 0.9 if x in (17, 18, 45, 46) else 1.06 if x in (20, 21, 48, 49) else 1
        for y in range(top, end + 1):
            v = y - top
            side = min(x - 3, 59 - x)
            if v == 0 or y == end or side == 0:
                tone = line
            elif side < 3 or v < 3 or y > end - 3:
                tone = dark
            elif side == 3 or v == 3 or y == end - 3:
                tone = sand
            else:
                d = abs((x - 7) % 16 - 8) + abs(v - 18.5) * 0.72
                tone = sand if 6 <= d < 7 else dark if 3 <= d < 6 else sand if 1.5 <= d < 3 else red
            c.dot(x, y, shade_of(tone, fold))
    for i, x in enumerate(range(5, 58, 4)):
        lean, y = (0, 1, 0, -1, 0)[i % 5], hem(x) + 1
        for k in range((3, 4, 3, 1, 3, 2, 4)[i % 7]):
            c.rect(x + (lean if k > 1 else 0), y + k, x + 1 + (lean if k > 1 else 0), y + k, sand if k else shade_of(sand, 0.8))
    for x in pins:
        c.rect(x, 1, x + 1, 2, "8c8587")
        c.dot(x, 1, "cbc1ba")
    c.save("wall_rug", flat="ковёр прибит к стене")


def bust(c, px, py, pw, ph, cx, hair, body, is_long):
    """Погрудный портрет: плечи уходят за край снимка, шея, волосы скруглены."""
    top = py + max(2, ph - 15)
    half = 5 if pw > 12 else 4
    for y in range(top + 8, py + ph):
        k = min(half, 2 + (y - top - 8) * 2)
        c.rect(max(px, cx - k), y, min(px + pw - 1, cx + k - 1), y, body)
    c.rect(cx - 1, top + 6, cx, top + 8, "a98a6d")
    c.rect(cx - 3, top + 1, cx + 1, top + 5, "c9ad8e")
    c.rect(cx - 2, top + 6, cx, top + 6, "c9ad8e")
    c.rect(cx - 2, top, cx, top, hair)
    c.rect(cx - 3, top + 1, cx + 1, top + 1, hair)
    c.dot(cx - 3, top + 2, hair)
    c.dot(cx - 2, top + 3, "5a4436")
    c.dot(cx, top + 3, "5a4436")
    if is_long:
        dark = shade_of(hair, 0.75)
        c.rect(cx - 4, top + 2, cx - 4, top + 8, hair)
        c.rect(cx + 2, top + 2, cx + 2, top + 8, hair)
        c.rect(cx - 3, top + 6, cx - 3, top + 8, dark)
        c.rect(cx + 1, top + 6, cx + 1, top + 8, dark)


def photos():
    c = Canvas(64, 48)
    for x, y, w, h, people in ((2, 8, 20, 25, 1), (24, 1, 22, 22, 2), (25, 25, 17, 20, 0), (48, 10, 14, 18, 3)):
        px, py, pw, ph = x + 2, y + 3, w - 4, h - 5
        c.rect(x + 1, y + h, x + w, y + h, SHADOW)
        c.framed(x, y, x + w - 1, y + h - 1, WOOD, WOOD_LINE)
        c.rect(x + 1, y + 1, x + w - 2, y + top_px(3), WOOD_TOP)
        c.has_top = True
        c.rect(px, py, px + pw - 1, py + ph - 1, "a89a83")
        if people == 0:
            # Дача: домик под деревом
            c.rect(px, py, px + pw - 1, py + 8, "9aa39a")
            c.rect(px, py + 8, px + pw - 1, py + 9, "4f5f3f")
            c.rect(px, py + 10, px + pw - 1, py + ph - 1, "6b7550")
            c.rect(px + 1, py + 7, px + 7, py + 12, "b7a78a")
            for i in range(4):
                c.rect(px + i, py + 6 - i, px + 8 - i, py + 6 - i, "7c443b")
            c.rect(px + 3, py + 9, px + 4, py + 12, "4d4238")
            c.rect(px + 9, py + 3, px + 11, py + 8, "4d5d39", 1)
            c.rect(px + 10, py + 9, px + 10, py + 11, "4d4238")
        elif people == 2:
            bust(c, px, py, pw, ph, px + 5, "3a2c24", "4d4238", False)
            bust(c, px, py, pw, ph, px + 13, "8a6a42", "6d4a40", True)
        else:
            bust(c, px, py, pw, ph, px + pw // 2, "3a2c24" if people == 1 else "8a6a42", "4d4238" if people == 1 else "566b5a", people == 3)
        c.rect(px, py, px + pw - 1, py, shade_of("a89a83", 0.7))
        c.rect(px, py + ph, px + pw - 1, py + ph, WOOD_TOP)
    c.save("photos")


def city_map():
    """Лист бумаги: сгибы, отогнутый угол, улицы пересекают реку мостами, маршрут идёт по улицам."""
    c = Canvas(64, 48)
    c.rect(3, 45, 57, 45, SHADOW)
    c.rect(52, 44, 62, 46, SHADOW)
    c.framed(1, 1, 62, 44, "b0a384", "7d6f54")
    streets = (9, 21, 30, 46, 54)
    bridges = (21, 46)

    def bank(x):
        return 28 + 6 * math.sin(x / 9)

    for y in range(3, 43):
        for x in range(3, 61):
            off = abs(y - bank(x))
            lanes = (8, 17, 37) if x < 30 else (13, 21, 38)
            river = off < 2.5 and x not in bridges
            street = x in streets or y in lanes or 2.5 <= off < 3.5
            block = (sum(x >= v for v in streets) * 7 + sum(y >= v for v in lanes) * 5) % 6
            c.dot(x, y, "7d97a3" if river else "cbbf9f" if street else ("a39674", "a89b78", "8b9169", "a39674", "a08a6a", "a89b78")[block])
    for a, b in (((9, 8), (21, 8)), ((21, 8), (30, 8)), ((30, 8), (30, 13)), ((30, 13), (46, 13)), ((46, 13), (46, 21)), ((46, 21), (54, 21))):
        c.path([a, b], "a8462f")
    # Сгибы: по одной стороне свет, по другой тень
    for x in (22, 42):
        for y in range(2, 44):
            c.dot(x, y, shade_of(c.px[x, y], 1.1) if c.px[x, y][3] == 255 else c.px[x, y])
            c.dot(x + 1, y, shade_of(c.px[x + 1, y], 0.88))
    for x in range(2, 62):
        c.dot(x, 23, shade_of(c.px[x, 23], 1.1))
        c.dot(x, 24, shade_of(c.px[x, 24], 0.88))
    # Отогнутый угол
    for i in range(5):
        c.rect(58 + i, 44 - i, 62, 44 - i, (0, 0, 0, 0))
        c.rect(58 + i, 45 - i, 62, 45 - i, SHADOW)
        c.dot(57 + i, 44 - i, "7d6f54")
        c.rect(57, 44 - i, 56 + i, 44 - i, "d8ccac") if i else None
    for x, y in ((3, 3), (60, 3), (3, 42)):
        c.rect(x - 1, y - 1, x, y, "8f2f24")
        c.dot(x - 1, y - 1, "d0705c")
        c.rect(x - 1, y + 1, x, y + 1, "7d6f54")
    for x, y in ((9, 8), (54, 21)):
        c.rect(x - 1, y - 1, x + 1, y + 1, "8f2f24")
        c.dot(x, y, "d8ccac")
    c.save("map", flat="лист бумаги на стене")


def pictures():
    landscape()
    bouquet()
    rug()
    photos()
    city_map()


def clock():
    c = Canvas(32, 34)
    solid(c, lambda x, y: is_in_ellipse(x, y, 17, 18, 13, 13), SHADOW, lambda x, y: SHADOW)
    # Часы висят вертикально: циферблат круглый, а сверху виден бок корпуса
    c.has_top = True

    def rim(x, y):
        # Свет сверху слева сходит по ободу постепенно
        k = (y - 3) + (x - 16) * 0.35
        return WOOD_TOP if k < 5 else "745e54" if k < 12 else WOOD if k < 20 else "5a4540"

    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 16 - top_px(4), 13, 13) or is_in_ellipse(x, y, 16, 16, 13, 13), WOOD_LINE, rim)
    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 16, 10, 10), WOOD_LINE, lambda x, y: WHITE_HI)
    # Циферблат утоплен: обод бросает на него тень
    for y in range(7, 26):
        for x in range(7, 26):
            if is_in_ellipse(x, y, 16, 16, 9, 9) and not is_in_ellipse(x, y, 16.4, 17.4, 9, 9):
                c.dot(x, y, WHITE_MID)
    for i in range(12):
        a = math.pi * i / 6
        c.dot(round(15.5 + 7.5 * math.sin(a)), round(15.5 - 7.5 * math.cos(a)), "2f2b2a" if i % 3 == 0 else WHITE_LOW)
    c.path([(16, 16), (12, 13)], "2f2b2a")
    c.path([(15, 16), (19, 11)], "2f2b2a")
    c.rect(15, 15, 16, 16, "2f2b2a")
    c.dot(15, 15, WHITE_LOW)
    c.save("wall_clock")


def mirror():
    """Стекло утоплено в раму и отражает комнату: стену, тёмный пол, дверной проём."""
    c = Canvas(32, 52)
    c.rect(4, 48, 30, 49, SHADOW)
    c.framed(2, 0, 29, 48, WHITE_MID, WHITE_EDGE, 2)
    c.rect(4, 1, 27, top_px(4), WHITE_HI)
    c.has_top = True
    c.framed(5, 4, 26, 44, "8397a0", WHITE_LINE, 1)
    for y in range(5, 44):
        for x in range(6, 26):
            floor = 34
            tone = "5f7078" if y >= floor else "566870" if y == floor - 1 else ("93a5ac" if x in (17, 23) or y == 17 else "d0d8da" if (x, y) == (21, 27) else "667a83") if 17 <= x <= 23 and y >= 17 else "7f929a"
            d = x + y
            if y > 6 and x > 7 and x < 25 and (24 <= d <= 28 and y < 20 or 31 <= d <= 32 and y < 24):
                tone = "a6b6bc"
            c.dot(x, y, "566870" if y == 5 or x == 6 else tone)
    c.rect(6, 45, 25, 45, WHITE_HI)
    c.save("mirror")


def bottle(c, cx, bottom, w, h, fill, light):
    """Флакон: корпус со скруглёнными плечами и дном, крышка — отдельное тело со своим верхом."""
    line = shade_of(fill, 0.5)
    x0, x1, top = cx - w // 2, cx - w // 2 + w - 1, bottom - h - 2
    c.framed(x0, top, x1, bottom, fill, line, 1)
    c.rect(x0 + 1, top + 1, x1 - 1, top + 1, light, 0)
    c.rect(x0 + 2, top + 2, x0 + 2, bottom - 2, light)
    c.rect(x1 - 1, top + 2, x1 - 1, bottom - 1, shade_of(fill, 0.8))
    c.framed(cx - 2, top - 5, cx + 1, top, WHITE_LOW, "4b403c")
    c.rect(cx - 1, top - 4, cx, top - 3, WHITE_HI)


def bathroom_shelf():
    """Стеклянная полочка глубиной 14 см с флаконами, под ней полотенце переброшено через перекладину."""
    c = Canvas(64, 64)
    c.rect(3, 26, 60, 30, SHADOW)
    front = c.box(1, 15, 62, 14, 2, ("b9c8cd", "9fb2bd", "8397a0"), "4f5b61")
    for cx, w, h, fill, light in ((10, 9, 9, "5f7767", "86998a"), (22, 8, 6, "a8634b", "c98a68"), (45, 10, 7, WHITE, WHITE_HI), (56, 8, 9, "6e85a2", "97abc3")):
        c.rect(cx - w // 2, front - 3, cx + w // 2 + 1, front - 2, "8397a0")
        bottle(c, cx, front - 3, w, h, fill, light)
    # Перекладина на розетках, от неё тень на стене
    c.rect(8, 37, 58, 38, SHADOW)
    for x in (5, 54):
        c.framed(x, 29, x + 4, 35, METAL_HI, METAL_LINE, 1)
        c.rect(x + 1, 30, x + 3, 30, "b9b2b4")
    c.framed(8, 32, 55, 34, METAL_HI, METAL_LINE)
    red, high, low, line = "8c4d45", "a5675a", "73403a", "4a2620"
    # Задний край длиннее и виден из-под переднего
    for x in range(17, 44):
        c.rect(x, 50, x, 61, line if x in (17, 43) else low)
        c.dot(x, 61, line)
        c.dot(x + 1, 62, SHADOW)
    folds = (19, 26, 33, 41)
    for x in range(16, 45):
        end = 57 + round(1.3 * math.sin((x - 14) / 4.7))
        for y in range(30, end + 1):
            t = (y - 34) / 24
            # У каждой складки свой сдвиг на своей высоте, линия не рвётся
            lines = [f + (0, -1, 1, 1)[n] * (t > (1, 0.3, 0.55, 0.75)[n]) for n, f in enumerate(folds)]
            valley = min(abs(x - f) for f in lines)
            is_fold = valley == 0 and y > 35
            tone = high if y < 32 else "985a4f" if y < 35 else low if is_fold else red
            stripe = end - 9 <= y <= end - 8 or y == end - 5
            if stripe:
                tone = "a99e92" if is_fold else "cbc1ba"
            if x in (16, 44) or y == end or y == 30:
                tone = line
            c.dot(x, y, tone)
    c.save("bathroom_shelf")


def tool_board():
    """Инструменты висят на крючках, каждый отстоит от щита и бросает на него тень."""
    c = Canvas(96, 66)
    c.rect(4, 62, 93, 64, SHADOW)
    c.framed(1, 0, 94, 62, "6b5445", "372220")
    c.rect(2, 1, 93, top_px(4), "836a58")
    c.has_top = True
    for y in range(7, 60, 6):
        for x in range(6, 92, 6):
            c.dot(x, y, "513c32")
    wood, wood_hi, line, steel, steel_hi, steel_line = "8a5a34", "a87446", "372220", "7b8086", "a9aeb3", "2b2f35"
    hung = Canvas(96, 66)

    def shape(rows, x, y, palette):
        for j, row in enumerate(rows):
            for i, k in enumerate(row):
                if k != ".":
                    hung.dot(x + i, y + j, palette[k])

    # Молоток: боёк слева, раздвоенный гвоздодёр справа, рукоять пропущена насквозь
    hung.framed(15, 10, 20, 49, wood, line)
    hung.rect(16, 11, 16, 48, wood_hi)
    hung.rect(16, 40, 19, 41, "6e4526")
    shape(("#######..........", "#hhhhh##.######..", "#hssss#s#hhhhhh#.", "#hssssssssssssss#", "#hsssssssssssss#.", "#sssss##s######..", "#######.##......."),
          7, 11, {"#": steel_line, "h": steel_hi, "s": steel})
    # Ножовка: ровные зубья, скоба с заклёпками заходит на полотно
    for i in range(40):
        depth = 5 + i // 6
        hung.rect(30 + i, 12, 30 + i, 12 + depth, "8f969c")
        hung.dot(30 + i, 12, steel_line)
        hung.dot(30 + i, 13, "bfc4c8")
        hung.dot(30 + i, 12 + depth + 1 - i % 2, steel_line)
    hung.rect(29, 12, 29, 18, steel_line)
    solid(hung, lambda x, y: 66 <= x <= 82 and 8 <= y <= 28 and (abs(x - 74) + abs(y - 18) * 0.7 < 14) and not (71 <= x <= 77 and 14 <= y <= 22), line,
          lambda x, y: wood_hi if y < 12 or x == 67 else wood)
    for y in (12, 17):
        hung.rect(68, y, 69, y + 1, "bfc4c8")
    # Отвёртки: ручка с перехватом, тонкий стержень, жало
    for x, tone, light in ((33, "8f2f24", "b5503f"), (44, "42566a", "6e85a2")):
        hung.framed(x, 31, x + 6, 43, tone, line, 1)
        hung.rect(x + 2, 32, x + 2, 41, light)
        hung.rect(x + 1, 41, x + 5, 41, line)
        hung.rect(x + 2, 44, x + 4, 57, steel_line)
        hung.rect(x + 3, 44, x + 3, 57, steel_hi)
        hung.rect(x + 1, 56, x + 5, 58, steel_line)
        hung.rect(x + 2, 57, x + 4, 57, steel_hi)
    # Рожковый ключ
    shape((".###...###.", "#hs#...#ss#", "#hs#...#ss#", "#hs##.##ss#", "#hsss#ssss#", ".#sssssss#.", "..##sss##.."), 54, 29, {"#": steel_line, "h": steel_hi, "s": steel})
    hung.framed(57, 35, 61, 57, steel, steel_line)
    hung.rect(58, 35, 58, 56, steel_hi)
    hung.rect(59, 35, 60, 35, steel)
    # Пассатижи: сомкнутые губки, ось, разведённые ручки в красной оплётке
    for i in range(9):
        half = 1 + i // 3
        hung.rect(77 - half, 33 + i, 78 + half, 33 + i, steel_line)
        hung.rect(78 - half, 33 + i, 77 + half, 33 + i, steel)
        hung.dot(78 - half, 33 + i, steel_hi)
        hung.dot(77, 33 + i, steel_line)
    hung.framed(74, 41, 81, 46, steel, steel_line, 1)
    hung.rect(77, 43, 78, 44, steel_line)
    for i in range(13):
        spread = (3, 4, 5, 5, 6, 6, 6, 6, 6, 6, 5, 5, 4)[i]
        for a in (77 - spread, 76 + spread):
            hung.rect(a - 1, 46 + i, a + 2, 46 + i, line)
            hung.rect(a, 46 + i, a + 1, 46 + i, "8f2f24")
            hung.dot(a, 46 + i, "b5503f")
    # Тень вещей на щите, потом сами вещи и крючки
    for y in range(66):
        for x in range(96):
            if hung.px[x, y][3]:
                for a, b in ((1, 1), (1, 2)):
                    if x + a < 94 and y + b < 62:
                        c.dot(x + a, y + b, "4a3830")
    c.im.alpha_composite(hung.im)
    c.px = c.im.load()
    for x, y in ((13, 18), (22, 18), (74, 13), (32, 19), (32, 44), (40, 44), (43, 44), (51, 44), (55, 36), (63, 36), (77, 47)):
        c.rect(x - 1, y, x + 1, y + 1, steel_line)
        c.rect(x - 1, y, x, y, steel_hi)
    c.save("tool_board")


def conditioners():
    c = Canvas(64, 34)
    c.rect(3, 29, 61, 33, SHADOW)
    front = c.box(1, 0, 62, 21, 17, (WHITE_HI, WHITE, WHITE_MID), WHITE_EDGE)
    end = front + 16
    # Решётка, через которую он забирает воздух, сверху
    for y in range(4, front - 4, 2):
        c.rect(7, y, 56, y, WHITE_MID)
    # Верх скруглённо переходит в перед, книзу перед уходит под блок и темнеет
    c.rect(2, front - 2, 61, front - 2, "dcd4ce")
    c.rect(2, front - 1, 61, front - 1, WHITE)
    for y in range(front, end):
        c.rect(2, y, 61, y, WHITE_MID if y < front + 6 else "a39890")
    # Щель выдува: темнота, перед ней светлая заслонка
    c.rect(5, front + 9, 58, front + 11, "3b3634")
    c.rect(5, front + 11, 58, front + 12, WHITE_HI)
    c.rect(5, front + 13, 58, front + 13, WHITE_LINE)
    c.rect(2, end - 1, 61, end - 1, WHITE_LINE)
    c.dot(53, front + 4, "7d9a4a")
    c.rect(6, front + 3, 13, front + 3, WHITE_LOW)
    # Скруглённые углы
    for x, y in ((1, 0), (62, 0)):
        c.dot(x, y, (0, 0, 0, 0))
    for x, d in ((1, 1), (62, -1)):
        for a, b in ((0, 0), (0, 1), (1, 0), (0, 2), (2, 0)):
            c.dot(x + a * d, end - b, SHADOW)
        for a, b in ((0, 3), (1, 1), (1, 2), (2, 1), (3, 0)):
            c.dot(x + a * d, end - b, WHITE_EDGE)
    c.save("conditioner")

    # Наружный блок на кронштейнах
    c = Canvas(64, 66)
    c.rect(5, 57, 61, 65, SHADOW)
    front = c.box(2, 0, 57, 32, 38, (WHITE_HI, WHITE, WHITE_MID), WHITE_EDGE)
    c.rect(5, 3, 54, front - 5, WHITE)
    c.rect(6, 4, 54, front - 5, "c4bab3")
    end = front + 36
    # Уголок прикручен к стене: пластина с двумя болтами, поверх неё торец полки под блоком
    for x in (8, 43):
        c.rect(x, end + 2, x + 8, end + 9, METAL_LOW)
        c.rect(x, end + 9, x + 8, end + 9, METAL_LINE)
        for bolt in (x + 1, x + 7):
            c.rect(bolt, end + 6, bolt, end + 7, METAL_HI)
        c.rect(x + 3, end + 2, x + 5, end + 6, METAL_LINE)
        c.rect(x + 4, end + 2, x + 4, end + 5, METAL)
    c.rect(3, front, 56, front, WHITE_LOW)
    c.rect(3, end - 1, 56, end, WHITE_LOW)
    # Решётка вентилятора стоит вертикально, поэтому круг не сплющен
    cx, cy = 21.5, front + 17.5

    def tone(x, y):
        dx, dy = x + 0.5 - cx, y + 0.5 - cy
        r, a = math.hypot(dx, dy), math.atan2(dy, dx)
        if r < 2.9:
            return WHITE_LOW if dy < 0 else WHITE_LINE
        if abs(dx) < 0.6 or abs(dy) < 0.6 or int(r) in (6, 10):
            return WHITE_LINE
        blade = (a + r / 10) % (2 * math.pi / 3) < 1.25
        return ("38332f" if blade else "26221f") if dy < -9 else "544d48" if blade else "2f2b2a"

    solid(c, lambda x, y: is_in_ellipse(x, y, cx, cy, 15.5, 15.5), WHITE_EDGE, tone)
    c.rect(41, front, 41, end, WHITE_LINE)
    c.rect(42, front + 1, 42, end, WHITE)
    for y in range(front + 4, front + 16, 3):
        c.rect(45, y, 53, y, WHITE_LINE)
        c.rect(45, y + 1, 53, y + 1, WHITE)
    # Вентили под крышкой, от них трубка в стену
    c.framed(45, end - 13, 54, end - 5, WHITE_LOW, WHITE_LINE)
    c.rect(57, end - 11, 58, end - 6, "544946")
    for pts, k in (((58, end - 10, 62, end - 6), "2b2726"), ((61, end - 9, 63, end + 6), "2b2726")):
        c.rect(*pts, k)
    c.rect(58, end - 6, 60, end - 6, "2b2726")
    c.rect(58, end - 8, 61, end - 8, WHITE_LOW)
    c.rect(62, end - 7, 62, end + 5, WHITE_LOW)
    c.rect(58, end - 9, 60, end - 9, "2b2726")
    c.rect(58, end - 7, 60, end - 7, "2b2726")
    c.rect(58, end - 10, 62, end - 10, (0, 0, 0, 0))
    c.rect(58, end - 6, 60, end - 6, (0, 0, 0, 0))
    # Труба входит в отверстие в стене
    c.framed(60, end + 5, 63, end + 8, "26211f", WHITE_LINE)
    c.rect(62, end + 4, 62, end + 6, WHITE_LOW)
    # Подтёк ржавчины от крепления
    c.rect(13, end - 4, 13, end - 1, "8a6a55")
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
