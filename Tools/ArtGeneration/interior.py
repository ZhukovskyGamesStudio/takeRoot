"""Обстановка городских квартир и подъездов: кресло, комод, компьютерный стол, тумба с микроволновкой, детская кроватка,
прихожая, батарея, почтовые ящики, скамья для обуви, вешалка на стену, шкаф боком.

Запуск из корня: python Tools/ArtGeneration/interior.py [что рисовать]. 1 px = 1,56 см.
Где можно, взят остов готовой мебели художника, добавлено только то, чего у него нет."""
import sys
from PIL import Image
import draw
from draw import Canvas, SHADOW, color, WHITE, WHITE_EDGE, WHITE_HI, WHITE_LINE, WHITE_LOW, WHITE_MID, WOOD, WOOD_DARK, WOOD_LINE, WOOD_TOP
from wall_items import (DESK, FLOWER, FURNITURE, KITCHEN, KITCHEN_DARK, KITCHEN_HI, KITCHEN_LINE, KITCHEN_TOP, METAL, METAL_HI, METAL_LOW,
                        cut, stand)
from yard import FONT

OUT = "Assets/Sprites/Generated/Furniture"
WOOD_LOW = "4f3d38"
OFFICE_TOP, OFFICE, OFFICE_APRON, OFFICE_LINE = "7c7360", "5a5244", "443f37", "36332f"
SCREEN, BEZEL, BEZEL_HI, BEZEL_LOW, BEZEL_LINE = "212228", "343741", "42454d", "292a31", "1a1b22"


# Книги, нарисованные для открытого стола: на них нет тени полки
OPEN_BOOKS = cut("office_table_3", (65, 0, 91, 30), DESK)


def drawn(name):
    return Image.open(f"{FURNITURE}/{name}.png").convert("RGBA")


def armchair():
    """Кресло из того же гарнитура, что и диван: одно сиденье между теми же подлокотниками, 95 см."""
    sofa = drawn("sofa_1")
    seat, w = 34, 64
    c = Canvas(w, sofa.height)
    # Ровные столбцы из середины сиденья убраны, скруглённый край остался и отражён направо
    half = sofa.crop((0, 0, 15 + seat // 2, sofa.height))
    c.im.paste(half, (0, 0))
    c.im.paste(half.transpose(Image.FLIP_LEFT_RIGHT), (w // 2, 0))
    c.im.paste(sofa.crop((110, 0, 125, sofa.height)), (w - 15, 0))
    c.px = c.im.load()
    dark, middle = "363549", "4a4665"
    # Под спинкой сиденье в тени, у нижних углов спинки ткань собрана
    c.rect(16, 40, w - 17, 40, "403d58")
    c.rect(17, 41, w - 18, 41, middle)
    c.path([(17, 34), (22, 32)], dark)
    c.path([(w - 18, 35), (w - 21, 34)], dark)
    c.has_top = True
    c.save("armchair")


def armchair_side():
    """То же кресло боком, спинкой к правой стене: у бокового дивана убрана вторая подушка."""
    sofa, cut = drawn("sofa_2"), 48
    c = Canvas(sofa.width, sofa.height - cut)
    # У сиденья и у спинки лишнее вынимается на своей высоте, там, где края совпадают
    for x0, x1, start in ((0, 34, 48), (34, sofa.width, 44)):
        c.im.paste(sofa.crop((x0, 0, x1, start)), (x0, 0))
        c.im.paste(sofa.crop((x0, start + cut, x1, sofa.height)), (x0, start))
    c.px = c.im.load()
    # Шов на спинке: край сужается без зазубрины
    for x, y in ((49, 43), (51, 43), (52, 44)):
        c.px[x, y] = c.px[x, y - 1]
    # От длинной подушки остался острый выступ, край идёт ровно
    for y in range(48, 52):
        c.px[0, y] = c.px[0, 47 if y < 50 else 52]
        c.px[1, y], c.px[2, y] = c.px[1, 52], c.px[2, 52]
    c.has_top = True
    c.save("armchair_side")


def drawer_front(c, x0, y0, x1, y1, handles):
    """Ящик, как у шкафа художника: светлая верхняя кромка и скоба."""
    c.framed(x0, y0, x1, y1, WOOD, WOOD_LINE)
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, WOOD_TOP)
    y = (y0 + y1) // 2
    for x in handles:
        c.rect(x - 5, y, x + 5, y, WOOD_LINE)
        for end in (x - 5, x + 5):
            c.rect(end, y - 1, end, y + 1, WOOD_LINE)


def commode():
    """Комод 100 × 45 см, высота 85, три ящика. На нём цветок и книги со стола художника."""
    w, up = 64, 9
    front, floor = up + 31, up + 84
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 28, w - 1, floor + 2, SHADOW)
    c.framed(0, up, w - 1, front - 1, WOOD_TOP, WOOD)
    c.rect(1, front - 5, w - 2, front - 2, WOOD)
    c.rect(0, front - 5, 0, front - 1, WOOD_LINE)
    c.rect(w - 1, front - 5, w - 1, front - 1, WOOD_LINE)
    c.rect(0, front - 1, w - 1, front - 1, WOOD_LINE)
    # Под днищем темнее, чем на открытом полу; боковины доходят до пола ножками
    c.rect(9, floor - 6, w - 10, floor - 1, (0, 0, 0, 0x78))
    for x in (3, w - 9):
        c.framed(x, front - 1, x + 5, floor - 1, WOOD, WOOD_LINE)
        c.rect(x + 1, front, x + 4, front + 1, WOOD_LOW)
    x0, x1 = 8, w - 9
    c.framed(x0, front - 1, x1, floor - 6, WOOD, WOOD_LINE)
    c.rect(x0 + 1, front, x1 - 1, front + 1, WOOD_LOW)
    for y0, y1 in ((2, 14), (14, 28), (28, 42)):
        drawer_front(c, x0, front + y0, x1, front + y1, [w // 2 - 1])
    c.rect(x0 + 1, front + 43, x1 - 1, front + 43, WOOD_LOW)
    c.has_top = True
    for im, x, width in ((FLOWER, 8, 9), (OPEN_BOOKS, 32, 20)):
        c.rect(x + 4, up + 22, x + 4 + width, up + 22, "675850")
        stand(c, im, x, up + 21)
    c.save("commode")


def monitor(c, x0, x1, top, bottom, foot):
    """Монитор 24 дюйма: корпус и рамка как у телевизора художника, стойка на прямоугольной подставке."""
    middle = (x0 + x1) // 2
    c.framed(middle - 9, foot - 5, middle + 9, foot, BEZEL, BEZEL_LINE, 1)
    c.rect(middle - 8, foot - 1, middle + 8, foot - 1, BEZEL_LOW)
    c.framed(middle - 3, bottom, middle + 3, foot - 3, BEZEL, BEZEL_LINE)
    c.framed(x0, top, x1, bottom, BEZEL, SCREEN)
    c.rect(x0 + 1, top + 1, x1 - 1, top + 1, BEZEL_HI)
    c.rect(x0 + 2, top + 3, x1 - 2, bottom - 3, SCREEN)
    c.rect(x0 + 2, bottom - 2, x1 - 2, bottom - 2, BEZEL_HI)


def mug(c, x, bottom):
    """Кружка 9 см: устье эллипсом, прямые стенки, ручка слева. Цвета кружки художника."""
    rows = "..####.", ".#xxxx#", ".#kxxk#", "##kkkk#", "#.klldd", "##klld#", ".#klld#", "..####."
    keys = {"#": "42221d", "x": "2b1613", "k": "8a4538", "l": "75392f", "d": "593029"}
    c.rect(x + 3, bottom + 1, x + 7, bottom + 1, "6b6351")
    c.rect(x + 7, bottom - 1, x + 8, bottom, "6b6351")
    for a, row in enumerate(rows):
        for b, key in enumerate(row):
            if key != ".":
                c.dot(x + b, bottom - len(rows) + 1 + a, keys[key])


def computer_desk():
    """Письменный стол художника 150 × 55 см, на нём монитор, клавиатура и мышь, под ним системный блок."""
    up = 14
    table = drawn("office_table_2")
    c = Canvas(table.width, table.height + up)
    c.im.paste(table, (0, up))
    c.rect(1, up + 1, 94, up + 33, OFFICE_TOP)
    # Системный блок стоит на полу под столешницей
    x, floor = 72, up + 66
    c.framed(x, up + 43, x + 13, floor, BEZEL, BEZEL_LINE)
    c.rect(x + 1, up + 43, x + 12, up + 45, BEZEL_LOW)
    c.rect(x + 3, up + 48, x + 10, up + 48, BEZEL_LINE)
    c.rect(x + 3, up + 51, x + 10, up + 51, BEZEL_LINE)
    c.rect(x + 9, up + 54, x + 10, up + 55, "7b7b7b")
    # Тень монитора на столе
    c.rect(33, up + 13, 65, up + 14, "6b6351")
    c.rect(36, up + 15, 62, up + 15, "6b6351")
    monitor(c, 29, 66, up - 14, up + 9, up + 15)
    # Клавиатура 44 × 14 см и мышь
    c.rect(33, up + 28, 62, up + 28, "5c5648")
    c.framed(33, up + 19, 61, up + 27, BEZEL, BEZEL_LINE)
    for row, y in enumerate((up + 21, up + 23, up + 25)):
        c.rect(35, y, 59, y, BEZEL_HI)
        for gap in range(37 + row, 59, 3):
            c.dot(gap, y, BEZEL)
    c.rect(41, up + 25, 52, up + 25, "54595c")
    c.rect(68, up + 28, 73, up + 28, "5c5648")
    c.framed(68, up + 21, 72, up + 27, BEZEL_HI, BEZEL_LINE, 1)
    c.rect(70, up + 22, 70, up + 23, BEZEL_LINE)
    mug(c, 14, up + 25)
    c.has_top = True
    c.save("computer_desk")


def microwave_cabinet():
    """Кухонная тумба 100 × 60 см из того же гарнитура, на ней микроволновка и электрический чайник."""
    w, up = 64, 8
    edge, floor = up + 34, up + 85
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 26, w - 1, floor + 2, SHADOW)
    c.framed(0, up, w - 1, floor - 1, KITCHEN_DARK, KITCHEN_LINE)
    c.rect(1, up + 1, w - 2, edge - 1, KITCHEN_TOP)
    c.rect(1, edge, w - 2, edge, KITCHEN_HI)
    c.rect(1, edge + 1, w - 2, edge + 2, KITCHEN)
    c.rect(1, edge + 3, w - 2, edge + 3, KITCHEN_LINE)
    c.rect(0, edge + 4, w - 1, edge + 4, "281a1a")
    for x0, x1, handle in ((1, 31, 27), (32, 62, 35)):
        c.framed(x0, edge + 6, x1, floor - 9, KITCHEN, KITCHEN_LINE)
        c.rect(x0 + 1, edge + 7, x1 - 1, edge + 7, KITCHEN_HI)
        c.rect(x0 + 1, edge + 7, x0 + 1, floor - 10, KITCHEN_HI)
        c.rect(handle, edge + 10, handle + 1, edge + 17, METAL_LOW)
        c.rect(handle, edge + 10, handle, edge + 16, METAL_HI)
    # Цоколь утоплен
    c.rect(0, floor - 7, w - 1, floor - 7, "281a1a")
    c.rect(0, floor - 6, w - 1, floor - 1, "362625")
    c.rect(0, floor - 6, 0, floor - 1, (0, 0, 0, 0x41))
    c.rect(w - 1, floor - 6, w - 1, floor - 1, (0, 0, 0, 0x41))
    # Микроволновка 48 × 36 см, высота 28: стоит у стены, перед ней пустая столешница
    x0, x1, bottom = 3, 38, up + 28
    c.rect(x0 + 1, bottom + 1, x1 + 3, bottom + 2, KITCHEN_HI)
    c.framed(x0, bottom - 36, x1, bottom, WHITE_LOW, WHITE_EDGE)
    c.rect(x0 + 1, bottom - 35, x1 - 1, bottom - 18, WHITE)
    c.rect(x0 + 1, bottom - 35, x1 - 1, bottom - 35, WHITE_HI)
    c.rect(x0 + 1, bottom - 17, x1 - 1, bottom - 17, WHITE_LINE)
    c.rect(x1 - 9, bottom - 16, x1 - 9, bottom - 1, WHITE_LINE)
    c.framed(x0 + 2, bottom - 15, x1 - 10, bottom - 2, "2b3235", "413734")
    for i in range(7):
        c.rect(x0 + 9 + i, bottom - 5 - i, x0 + 11 + i, bottom - 5 - i, "4f524d")
    c.rect(x1 - 7, bottom - 14, x1 - 3, bottom - 12, "2b3235")
    for y in (bottom - 9, bottom - 7):
        c.rect(x1 - 7, y, x1 - 3, y, WHITE_LINE)
    c.rect(x1 - 7, bottom - 4, x1 - 3, bottom - 3, WHITE_EDGE)
    kettle(c, 42, up + 28)
    c.has_top = True
    c.save("microwave_cabinet")


KETTLE = (
    "......####........",
    "....##hwwh##......",
    "...#hhhhhhww#.....",
    "##.#wwhhwwww####..",
    "#h##m######m#kkkk.",
    ".#hw#hwwwml##k.kk.",
    "..#whwwwwmml#...k.",
    "..#hhwwwwmml#...k.",
    "..#hhwwwwmmll#..k.",
    "..#hhwwwwmmll#.kk.",
    "..#hhwwwwmmll#kk..",
    "..#hhwwwwmmll##...",
    "..#hhwwwwmmll#....",
    "..#whwwwwmmll#....",
    "...##wwwmml##.....",
    "...kk######kk.....",
    "....KkkkkkkK......",
    "......KKKK........")


def kettle(c, x, bottom):
    """Электрический чайник на подставке: крышка эллипсом с ручкой-пуговкой, носик слева, ручка справа."""
    keys = {"#": WHITE_EDGE, "h": WHITE_HI, "w": WHITE, "m": WHITE_MID, "l": WHITE_LOW, "k": "4f524d", "K": "31322d"}
    c.rect(x + 5, bottom + 1, x + 15, bottom + 1, KITCHEN_HI)
    for a, row in enumerate(KETTLE):
        for b, key in enumerate(row):
            if key != ".":
                c.dot(x + b, bottom - len(KETTLE) + 1 + a, keys[key])


def crib():
    """Детская кроватка 125 × 65 см с решётками, высота 90. Матрас на середине высоты, виден поверх борта и между рейками."""
    w, left, right = 96, 7, 88
    rail, floor = 37, 94
    c = Canvas(w, floor + 3)
    c.rect(left - 2, 60, right + 2, floor + 2, SHADOW)
    light, wood, low, line = WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE

    def bars(y0, y1, tone):
        # Рейки стоят ровно от стойки до стойки
        first, count = left + 5, 11
        gap = (right - 4 - first - count * 3) / (count + 1)
        for x in (first + round(gap * (i + 1)) + i * 3 for i in range(count)):
            c.rect(x, y0, x + 2, y1, line)
            c.rect(x + 1, y0, x + 1, y1, tone)
    # Дальний борт, за ним стена
    bars(4, 28, wood)
    bars(4, 6, low)
    # Матрас: верх на глубину кроватки, под ним передняя кромка
    c.framed(left + 3, 72, right - 3, 78, low, line)
    c.framed(left + 3, 27, right - 3, 74, WHITE_LOW, WHITE_EDGE)
    c.rect(left + 4, 28, right - 4, 65, WHITE)
    c.rect(left + 4, 28, right - 4, 29, WHITE_LOW)
    c.rect(left + 4, 66, right - 4, 66, WHITE_LINE)
    c.framed(left + 6, 32, left + 24, 59, WHITE_HI, WHITE_LINE, 2)
    c.rect(left + 8, 57, left + 22, 58, WHITE_MID)
    base, dark, hem = "7f94a3", "66798a", "4a5866"
    c.framed(left + 32, 28, right - 4, 70, base, hem)
    c.rect(left + 33, 66, right - 5, 69, dark)
    c.rect(left + 33, 29, left + 37, 69, WHITE_HI)
    c.rect(left + 33, 66, left + 37, 69, WHITE_MID)
    c.rect(left + 38, 29, left + 38, 69, hem)
    c.rect(left + 32, 29, left + 32, 69, WHITE_LINE)
    c.rect(left + 38, 29, left + 38, 69, "8fa3b1")
    for y0, y1 in ((33, 41), (55, 62)):
        c.rect(left + 38, y0, left + 38, y1, WHITE_MID)
    # Пологий залом наискось через одеяло
    for y in range(31, 64):
        x = left + 50 + (y - 31) * 5 // 12
        c.dot(x, y, "72879a")
        if 36 < y < 58:
            c.dot(x + 1, y, "72879a")
            c.dot(x + 2, y, "8fa3b1")
    # Боковые спинки сверху видны торцом
    for x in (left, right - 4):
        c.framed(x, 0, x + 4, floor - 1, wood, line)
        c.rect(x + 1, 1, x + 3, rail, light)
        c.rect(x + 1, rail + 1, x + 3, rail + 1, line)
        c.rect(x + 1, 5, x + 3, 5, wood)
    c.framed(left + 4, 0, right - 4, 4, wood, line)
    c.rect(left + 5, 1, right - 5, 2, light)
    # Ближний борт, под верхним брусом рейки в его тени
    bars(rail + 5, floor - 14, wood)
    bars(rail + 5, rail + 7, low)
    for y, h in ((rail, 5), (floor - 16, 5)):
        c.framed(left + 4, y, right - 4, y + h, wood, line)
        c.rect(left + 5, y + 1, right - 5, y + 2, light)
    c.has_top = True
    c.save("crib")


JACKETS = "Assets/Sprites/Generated/School/coat_rack.png"


# Ботинок носком к нам: сверху тёмное нутро, язычок со шнурками, снизу круглый носок и подошва
SHOE = "..###..", ".#xxx#.", "#xxxxx#", "#xxxxx#", "#oxxxo#", "#omlmo#", "#ooooo#", "#omlmo#", "#ooooo#", "#ooooo#", "#ohhoo#", "#ohhom#", ".#oom#.", "..###.."


def shoes(c, x, bottom, tone, light, low, line):
    keys = {"#": line, "x": "262322", "o": tone, "h": light, "m": low, "l": WHITE_LOW}
    for i, is_left in ((x, True), (x + 8, False)):
        c.rect(i + 1, bottom + 1, i + 6, bottom + 1, WOOD_LOW)
        for a, row in enumerate(SHOE):
            for b, key in enumerate(row):
                if key != ".":
                    c.dot(i + (6 - b if is_left else b), bottom - len(SHOE) + 1 + a, keys[key])


def jacket(box, is_red):
    """Куртка со школьной вешалки без соседних рукавов и самой вешалки."""
    im = Image.open(JACKETS).convert("RGBA").crop(box)
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            if a < 255 or (r - b > 8) != is_red or not is_red and b - g < 4:
                im.putpixel((x, y), (0, 0, 0, 0))
    im = im.crop(im.getbbox())
    # Между куртками нужен просвет: по столбцу с каждой стороны от молнии лишние
    slim = Image.new("RGBA", (im.width - 2, im.height))
    middle, at = im.width // 2, 0
    for x in range(im.width):
        if x not in (middle - 5, middle + 5):
            slim.paste(im.crop((x, 0, x + 1, im.height)), (at, 0))
            at += 1
    im = slim
    # Рукава соседей перекрывались: край, оставшийся без обводки, обводится, кривой манжет берётся с левого рукава
    if not is_red:
        sleeve = im.getpixel((im.width - 4, 40))
        for y in range(36, im.height):
            for x in range(9):
                p = im.getpixel((x, y))
                im.putpixel((im.width - 1 - x, y), p if p[3] == 0 or sum(p[:3]) < 150 else sleeve)
    bounds, source = im.getbbox(), im.copy()
    line = "3a1d1a" if is_red else "232f3d"
    for y in range(im.height):
        for x in range(im.width):
            around = [(x + a, y + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            if source.getpixel((x, y))[3] and any(not (0 <= a < im.width and 0 <= b < im.height) or not source.getpixel((a, b))[3] for a, b in around):
                im.putpixel((x, y), color(line))
    return im.crop(bounds)


def hallway():
    """Прихожая 150 × 35 см, высота 200: справа шкаф с зеркалом, слева крючки, под ними скамья с обувью."""
    w, depth = 96, 20
    front, floor, split = depth + 6, depth + 6 + 122, 58
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 28, w - 1, floor + 2, SHADOW)
    # Крышка
    c.framed(0, 0, w - 1, front - 1, WOOD_TOP, WOOD)
    c.rect(1, front - 5, w - 2, front - 2, WOOD)
    for x in (0, w - 1):
        c.rect(x, front - 5, x, front - 1, WOOD_LINE)
    c.framed(3, front - 1, w - 4, floor - 1, WOOD, WOOD_LINE)
    # Ниша: задняя стенка в тени крышки, планка с крючками
    bench = floor - 30
    back, dim = "58443d", "4c3a34"
    c.rect(8, front, split - 1, bench - depth, back)
    c.rect(8, front, split - 1, front + 7, WOOD_DARK)
    for x in (4, w - 8):
        c.rect(x, front, x + 3, front + 1, WOOD_LOW)
    c.framed(7, front + 8, split, front + 13, WOOD, WOOD_LINE)
    c.rect(8, front + 9, split - 1, front + 9, WOOD_TOP)
    c.rect(8, front + 14, split - 1, front + 15, dim)
    c.rect(8, front + 14, 9, bench - depth - 1, dim)
    c.rect(split - 2, front + 14, split - 1, bench - depth - 1, dim)
    c.rect(7, front - 1, 7, floor - 1, WOOD_LINE)
    # Скамья: верх на всю глубину, под ней полка для обуви
    c.rect(8, bench - depth, split - 1, bench - 1, WOOD_TOP)
    c.rect(8, bench - depth, split - 1, bench - depth, WOOD_LINE)
    c.rect(8, bench - depth + 1, split - 1, bench - depth + 2, WOOD)
    c.framed(7, bench, split, bench + 4, WOOD, WOOD_LINE)
    c.rect(8, bench + 5, split - 1, floor - 6, WOOD_DARK)
    c.rect(8, bench + 9, split - 1, floor - 7, WOOD_LOW)
    c.rect(8, floor - 18, split - 1, floor - 7, WOOD)
    c.rect(8, floor - 6, split - 1, floor - 6, WOOD_LINE)
    shoes(c, 12, floor - 9, "57534f", "77726c", "45413e", "262322")
    shoes(c, 36, floor - 9, "7a4f3a", "96694f", "643f2e", "3b2117")
    # Крючки и куртки на них
    for x, box, is_red in ((20, (10, 24, 44, 88), False), (45, (38, 26, 68, 86), True)):
        c.rect(x, front + 9, x + 1, front + 15, METAL_LOW)
        c.dot(x, front + 9, METAL_HI)
        im = jacket(box, is_red)
        left, low = x + 1 - im.width // 2, front + 13 + im.height
        # Тень на стенке справа от куртки и на скамье под подолом
        for y in range(im.height):
            for a in range(im.width):
                for shift in (1, 2):
                    if im.getpixel((a, y))[3] and left + a + shift < split:
                        c.dot(left + a + shift, front + 15 + y, dim if front + 15 + y < bench - depth else WOOD)
        stand(c, im, left, low)
    # Шкаф с зеркалом во всю дверцу
    c.framed(split, front - 1, w - 9, floor - 6, WOOD, WOOD_LINE)
    c.rect(split + 1, front, w - 10, front + 1, WOOD_LOW)
    x0, x1, y0, y1 = split + 5, w - 14, front + 8, floor - 16
    c.framed(x0, y0, x1, y1, "7f929a", WOOD_LINE)
    for y in range(y0 + 1, y1):
        for x in range(x0 + 1, x1):
            d = (x - x0) + (y - y0)
            if 24 <= d <= 31 or 35 <= d <= 37:
                c.dot(x, y, "a6b6bc")
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, "566870")
    c.rect(x0 + 1, y0 + 1, x0 + 1, y1 - 1, "566870")
    c.rect(x0, y1 + 1, x1, y1 + 1, WOOD_TOP)
    c.rect(split + 2, front + 58, split + 3, front + 68, METAL_LOW)
    c.rect(split + 2, front + 58, split + 2, front + 67, METAL_HI)
    c.has_top = True
    c.save("hallway")


def radiator():
    """Биметаллическая батарея на 11 секций, 88 × 57 см, вынос от стены 10 см. Висит под окном."""
    w, h, step, top = 64, 54, 5, 5
    c = Canvas(w, h)
    left, count, low = 2, 11, 41
    right = left + count * step
    c.rect(left + 2, 3, right + 2, low + 4, SHADOW)
    # Труба из пола: к верхней пробке и по пути к нижней, между ними кран
    pipe = right + 3
    c.rect(pipe + 3, 12, pipe + 3, h - 1, SHADOW)
    c.rect(pipe - 1, 9, pipe + 2, h - 1, WHITE_EDGE)
    c.rect(pipe, 10, pipe, h - 1, WHITE_HI)
    c.rect(pipe + 1, 10, pipe + 1, h - 1, WHITE_LOW)
    for y in (9, 34):
        c.rect(right + 1, y, pipe - 1, y + 3, WHITE_EDGE)
        c.rect(right + 1, y + 1, pipe - 1, y + 1, WHITE_HI)
        c.rect(right + 1, y + 2, pipe - 1, y + 2, WHITE_LOW)
    c.framed(pipe - 2, h - 3, pipe + 3, h - 1, WHITE_LOW, WHITE_EDGE)
    c.framed(pipe - 2, 20, pipe + 3, 25, "8c8587", "413734", 1)
    c.rect(pipe - 1, 21, pipe + 2, 21, "b9b2b4")
    for i in range(count):
        x = left + i * step
        c.rect(x, 1, x + step - 1, low, WHITE_EDGE)
        # Верх секции: глубина 10 см, прорезь для тёплого воздуха
        c.rect(x + 1, 1, x + step - 1, top, WHITE_HI)
        c.rect(x + 2, 2, x + 3, 3, WHITE_LINE)
        c.rect(x + 1, top + 1, x + step - 1, low - 1, WHITE)
        c.rect(x + 1, top + 1, x + 1, low - 2, WHITE_HI)
        c.rect(x + step - 1, top + 2, x + step - 1, low - 1, WHITE_LOW)
        c.rect(x + 1, low - 2, x + step - 1, low - 1, WHITE_LOW)
        # У коллекторов соседние секции сомкнуты
        if i:
            c.rect(x, 1, x, top, WHITE_LINE)
            c.rect(x, low - 2, x, low - 1, WHITE_LINE)
    c.rect(right, 1, right, low, WHITE_EDGE)
    c.rect(left, 0, right, 0, WHITE_EDGE)
    # Верх батареи ниже подоконника: шесть ровных строк под краном лишние
    cut_from, extra = 28, 6
    short = Image.new("RGBA", (c.im.width, c.im.height - extra))
    short.paste(c.im.crop((0, 0, c.im.width, cut_from)), (0, 0))
    short.paste(c.im.crop((0, cut_from + extra, c.im.width, c.im.height)), (0, cut_from))
    c.im = short
    c.has_top = True
    save_wall(c, "radiator")


BOX_TOP, BOX_HI, BOX, BOX_LOW, BOX_LINE = "8d9aa0", "77868e", "66757d", "55636b", "343f46"


def mailboxes():
    """Почтовые ящики подъезда, 20 квартир: четыре секции по 36 см в пять ярусов, глубина 18 см."""
    cell_w, cell_h, top = 23, 9, 10
    w, h = 4 * cell_w + 1, top + 5 * cell_h + 2
    c = Canvas(w + 3, h + 4)
    c.rect(2, 4, w + 2, h + 3, SHADOW)
    c.framed(0, 0, w - 1, h - 1, BOX, BOX_LINE)
    c.rect(1, 1, w - 2, top - 2, BOX_TOP)
    c.rect(1, top - 1, w - 2, top - 1, BOX_LINE)
    for number in range(1, 21):
        x, y = (number - 1) % 4 * cell_w, top - 1 + (number - 1) // 4 * cell_h
        c.framed(x, y, x + cell_w, y + cell_h, BOX, BOX_LINE)
        c.rect(x + 1, y + 1, x + cell_w - 1, y + 1, BOX_HI)
        # Щель для писем, под ней замок
        c.rect(x + 11, y + 3, x + cell_w - 3, y + 3, "20282d")
        c.rect(x + 11, y + 4, x + cell_w - 3, y + 4, BOX_LINE)
        c.rect(x + 18, y + 6, x + 19, y + 7, "a9adb5")
        for i, digit in enumerate(str(number)):
            for b, line in enumerate(FONT[digit]):
                for a, on in enumerate(line):
                    if on == "1":
                        c.dot(x + 2 + i * 4 + a, y + 3 + b - 1, "a9b2b5")
    # Из щелей свешиваются письмо и рекламный листок: тонкая бумага, нижний край косой, под ним тень
    for number, dx, size, tone, fold in ((7, 12, 8, "c3beb2", "a39e93"), (18, 11, 6, "b09a5c", "927d45")):
        x, y = (number - 1) % 4 * cell_w + dx, top - 1 + (number - 1) // 4 * cell_h + 4
        for i in range(size):
            tall = 2 + (i * 2 // size if number == 7 else (size - 1 - i) * 2 // size)
            c.rect(x + i, y, x + i, y + tall - 1, tone)
            c.dot(x + i, y, fold)
            c.dot(x + i, y + tall, BOX_LOW)
    # Замок вырван, краска у щели и угла сбита
    x, y = 11 % 4 * cell_w, top - 1 + 11 // 4 * cell_h
    c.rect(x + 18, y + 6, x + 19, y + 7, "20282d")
    for number, dx, dy, size in ((2, 13, 6, 3), (13, 17, 5, 2), (20, 2, 1, 3)):
        x, y = (number - 1) % 4 * cell_w + dx, top - 1 + (number - 1) // 4 * cell_h + dy
        c.rect(x, y, x + size - 1, y, BOX_TOP)
    c.has_top = True
    save_wall(c, "mailboxes")


CAP = (
    "......####......",
    "....##hhoo##....",
    "...#hhhoooom#...",
    "..#hhhooooomm#..",
    "..#hhooooooom#..",
    ".#hhoooooooomm#.",
    ".##############.",
    ".#ccwccwccwccm#.",
    ".#ccwccwccwccm#.",
    "..############..",
)


def shoe_bench():
    """Скамья в прихожую 100 × 32 см, высота 45, под ней полка с обувью. Ниже подоконника и чужих комнат не закрывает."""
    w, depth = 64, 18
    floor = depth + 6 + 29
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 12, w - 1, floor + 2, SHADOW)
    c.framed(0, 0, w - 1, depth + 5, WOOD_TOP, WOOD)
    c.rect(1, depth + 1, w - 2, depth + 4, WOOD)
    c.rect(0, depth + 1, 0, depth + 5, WOOD_LINE)
    c.rect(w - 1, depth + 1, w - 1, depth + 5, WOOD_LINE)
    c.rect(0, depth + 5, w - 1, depth + 5, WOOD_LINE)
    # Под сиденьем сквозной проём: в глубине темно, ближе к нам видна полка
    top = depth + 6
    c.framed(3, top - 1, w - 4, floor - 1, WOOD, WOOD_LINE)
    c.rect(8, top, w - 9, floor - 6, "58443d")
    c.rect(8, top, w - 9, top + 5, WOOD_DARK)
    c.rect(8, floor - 17, w - 9, floor - 7, "746257")
    c.rect(8, floor - 6, w - 9, floor - 6, WOOD_LINE)
    for x in (7, w - 8):
        c.rect(x, top, x, floor - 1, WOOD_LINE)
    for x in (4, w - 7):
        c.rect(x, top, x + 2, top + 1, WOOD_LOW)
    shoes(c, 11, floor - 9, "57534f", "77726c", "45413e", "262322")
    shoes(c, 34, floor - 9, "7a4f3a", "96694f", "643f2e", "3b2117")
    c.has_top = True
    c.save("shoe_bench")


def coat_wall():
    """Вешалка на стену 100 см: полка для шапок глубиной 22 см, под ней доска с крючками и две куртки."""
    w, up, depth = 64, 2, 13
    board = up + depth + 4
    c = Canvas(w, board + 72)
    # Доска с крючками, сверху на неё падает тень полки
    c.framed(3, board, w - 4, board + 15, WOOD, WOOD_LINE)
    c.rect(4, board, w - 5, board + 3, WOOD_LOW)
    c.rect(4, board + 14, w - 5, board + 14, WOOD_LOW)
    c.rect(4, board + 16, w - 3, board + 17, SHADOW)
    c.framed(0, up, w - 1, board, WOOD_TOP, WOOD)
    c.rect(1, board - 4, w - 2, board - 1, WOOD)
    c.rect(0, board - 4, 0, board, WOOD_LINE)
    c.rect(w - 1, board - 4, w - 1, board, WOOD_LINE)
    c.rect(0, board, w - 1, board, WOOD_LINE)
    c.rect(43, up + 11, 55, up + 11, "675850")
    for a, row in enumerate(CAP):
        for b, key in enumerate(row):
            if key != ".":
                c.dot(40 + b, a + 3, {"#": "26303a", "h": "667684", "o": "53626f", "m": "444f5a", "c": "667684", "w": "4b5863"}[key])
    for x in (15, 32, 49):
        c.rect(x, board + 5, x + 1, board + 10, METAL_LOW)
        c.dot(x, board + 5, METAL_HI)
        c.dot(x + 1, board + 11, METAL_LOW)
    for x, box, is_red in ((15, (10, 24, 44, 88), False), (49, (38, 26, 68, 86), True)):
        im = jacket(box, is_red)
        left, top = x + 1 - im.width // 2, board + 9
        # Тень от куртки справа: на доске тоном темнее, на стене полупрозрачная
        for y in range(im.height):
            for a in range(im.width):
                for shift in (1, 2):
                    px = left + a + shift
                    if im.getpixel((a, y))[3] and px < w:
                        if top + y + 2 < board + 15:
                            if 3 < px < w - 4:
                                c.dot(px, top + y + 2, WOOD_LOW)
                        elif (a + shift >= im.width or not im.getpixel((a + shift, y))[3]) and top + y + 2 < c.im.height and c.px[px, top + y + 2][3] == 0:
                            c.dot(px, top + y + 2, SHADOW)
        stand(c, im, left, top + im.height - 1)
    c.has_top = True
    save_wall(c, "coat_wall")


def wardrobe_side():
    """Платяной шкаф вдоль правой стены, дверцами влево, как боковые диваны: виден верх 150 см вглубь и глухой бок высотой 200 см."""
    w, depth = 32, 84
    front, floor = depth + 5, depth + 5 + 122
    c = Canvas(w, floor + 3)
    c.rect(0, floor - 70, w - 1, floor + 2, SHADOW)
    c.framed(0, 0, w - 1, front - 1, WOOD_TOP, WOOD)
    c.rect(1, front - 5, w - 2, front - 2, WOOD)
    for x in (0, w - 1):
        c.rect(x, front - 5, x, front - 1, WOOD_LINE)
    c.rect(0, front - 1, w - 1, front - 1, WOOD_LINE)
    # Бок гладкий, как дверца шкафа анфас, стоит на двух ножках. Дверца видна торцом у края, ручка выступает из неё вбок
    side, door = w - 7, w - 4
    c.rect(2, floor - 6, side - 1, floor - 1, (0, 0, 0, 0x78))
    for x in (1, side - 5):
        c.framed(x, floor - 12, x + 5, floor - 1, WOOD, WOOD_LINE)
    c.framed(1, front - 1, side, floor - 6, WOOD, WOOD_LINE)
    c.rect(2, floor - 12, side - 1, floor - 12, WOOD_LINE)
    c.rect(2, front, side - 1, front + 1, WOOD_LOW)
    c.framed(side, front - 1, door, floor - 12, WOOD_TOP, WOOD_LINE)
    c.rect(side + 1, front, door - 1, front + 1, WOOD_LOW)
    # Ручки двух створок: дальняя выше на глубину створки
    for y in (front + 18, front + 58):
        c.rect(door + 2, y, door + 2, y + 13, WOOD_LINE)
        for end in (y, y + 13):
            c.dot(door + 1, end, WOOD_LINE)
    # Стык щитов на крышке, пол у ножек затенён
    c.rect(1, 58, w - 2, 58, "74635a")
    c.rect(2, floor - 11, side - 1, floor - 8, WOOD_LOW)
    # Коробка на шкафу, ближе к стене и дальнему краю
    c.rect(4, 42, 24, 44, "675850")
    c.framed(3, 10, 24, 42, "9a7f5f", "4a3828")
    c.rect(4, 27, 23, 41, "7d654a")
    c.rect(4, 27, 23, 27, "ab9170")
    c.rect(12, 11, 15, 26, "ab9170")
    c.rect(12, 28, 15, 32, "8d7455")
    c.im = c.im.transpose(Image.FLIP_LEFT_RIGHT)
    c.has_top = True
    c.save("wardrobe_side")


def save_wall(c, name):
    draw.OUT = OUT + "/WallItems"
    c.save(name)
    draw.OUT = OUT


ALL = armchair, armchair_side, commode, computer_desk, microwave_cabinet, crib, hallway, radiator, mailboxes, shoe_bench, coat_wall, wardrobe_side

if __name__ == "__main__":
    draw.OUT = OUT  # соседние модули при загрузке ставят свою папку
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()
