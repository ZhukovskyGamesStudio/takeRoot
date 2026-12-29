"""Рисует для линз отопления, канализации, газа и связи: трубу канализации, значки узлов, кнопки линз и метки станций на карту города.
Запуск из корня: python Tools/ArtGeneration/networks_icons.py

Труба и значки белые: цвет сети даёт игра. Рамка кнопок снята с готовой кнопки, сама кнопка только читается."""
import math
import os
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
from draw import Canvas, color, is_in_ellipse
from plumbing import LINE, LOW, BODY, LIGHT

OUT = "Assets/Sprites/Generated/Networks/Icons"
draw.OUT = OUT
READY_BUTTON = "Assets/Sprites/UI/overlay_electricity.png"

TONES = {"#": LINE, "l": LOW, "b": BODY, "W": LIGHT}

# Поперёк трубы от света к тени. Водопровод 6 px, эта 10, раструб 14
PIPE = [LINE, BODY, LIGHT, LIGHT, BODY, BODY, BODY, LOW, LOW, LINE]
SOCKET = [LINE, BODY, LIGHT, LIGHT, LIGHT, BODY, BODY, BODY, BODY, BODY, LOW, LOW, LOW, LINE]
RIM = [LINE, LIGHT, LIGHT, LIGHT, LIGHT, LIGHT, BODY, BODY, BODY, BODY, BODY, LOW, LOW, LINE]
BEND = 8


def across_pipe(offset):
    """Тон на расстоянии offset от оси, минус — к свету."""
    i = math.floor(offset + 5)
    return PIPE[i] if 0 <= i < 10 else None


def straight(c, start, end, is_vertical):
    for along in range(start, end + 1):
        for i, tone in enumerate(PIPE):
            c.dot(*((11 + i, along) if is_vertical else (along, 11 + i)), tone)


def socket(c, at, is_vertical, is_rim_first):
    """Раструб: у открытого конца валик, дальше ступенька до трубы. at — первая строка из шести."""
    for k in range(6):
        from_rim = k if is_rim_first else 5 - k
        for i in range(14):
            if from_rim == 5 and i in (0, 13):
                continue
            tone = LINE if from_rim in (0, 5) and (from_rim == 0 or i in (1, 12)) else (RIM if from_rim == 1 else SOCKET)[i]
            if from_rim == 5 and 1 < i < 12:
                tone = PIPE[i - 2]
            if from_rim == 0 and i in (0, 13):
                continue
            c.dot(*((9 + i, at + k) if is_vertical else (at + k, 9 + i)), tone)


def elbow(c, up, right):
    cx, cy = 15.5 + (BEND if right else -BEND), 15.5 + (-BEND if up else BEND)
    for y in range(32):
        for x in range(32):
            in_x, in_y = (x < cx if right else x > cx), (y > cy if up else y < cy)
            if in_x and in_y:
                far = math.hypot(x - cx, y - cy)
                off = far - BEND
                if abs(off) >= 5:
                    continue
                # Свет слева сверху: там, где бок трубы к нему стоит ребром, блик гаснет и не перескакивает
                slope = ((x - cx) + (y - cy)) / max(far, 0.01)
                lit = off * math.copysign(abs(slope) ** 0.5, slope)
                tone = LINE if abs(off) >= 4 else LIGHT if -3 < lit < -1 else LOW if lit > 2 else BODY
            elif in_y:
                tone = across_pipe(y - 15.5)
            elif in_x:
                tone = across_pipe(x - 15.5)
            else:
                continue
            if tone:
                c.dot(x, y, tone)


def sewer():
    """Труба 110 мм. Имя — куда уходит, как у водопровода: 1 вверх, 2 вправо, 4 вниз, 8 влево."""
    for sides in range(1, 16):
        c = Canvas(32, 32)
        up, right, down, left = (bool(sides & bit) for bit in (1, 2, 4, 8))
        count = up + right + down + left
        if sides in (5, 10):
            straight(c, 0, 31, sides == 5)
            c.save(f"sewer_{sides}_plain", flat="план стены в линзе")
            socket(c, 13, sides == 5, True)
        elif count == 1:
            straight(c, *((0, 15) if up or left else (16, 31)), up or down)
            socket(c, 10 if up or left else 16, up or down, down or right)
        elif count == 2:
            elbow(c, up, right)
            socket(c, 2 if up else 24, True, up)
            socket(c, 24 if right else 2, False, left)
        else:
            tee(c, up, right, down, left)
        c.save(f"sewer_{sides}", flat="план стены в линзе")


def tee(c, up, right, down, left):
    """Ход насквозь цельный, отвод врезан в его бок. Раструб на каждом выходе."""
    is_vertical = up and down
    straight(c, 0, 31, is_vertical)
    for is_open, start, end, inner in ((up if not is_vertical else left, 0, 11, 11), (down if not is_vertical else right, 20, 31, 20)):
        if is_open:
            straight(c, start, end, not is_vertical)
            # Стык литой: вместо контура хода мягкая складка
            for i in range(1, 9):
                c.dot(*((11 + i, inner) if not is_vertical else (inner, 11 + i)), LOW if inner == 20 else BODY)
    if up:
        socket(c, 1, True, True)
    if down:
        socket(c, 25, True, False)
    if left:
        socket(c, 1, False, True)
    if right:
        socket(c, 25, False, False)


def outline(c, line):
    """Контур снаружи по сторонам, без углов. Тёмная строка, дошедшая до края, сама себе контур."""
    old = c.im.copy().load()
    w, h = c.im.size
    for y in range(h):
        for x in range(w):
            if not old[x, y][3] and any(0 <= x + a < w and 0 <= y + b < h and old[x + a, y + b][3] and old[x + a, y + b] != color(line) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                c.dot(x, y, line)


def stamp(rows, tones, line):
    """Рисунок по буквам, вокруг контур."""
    rows = rows.strip("\n").split("\n")
    c = Canvas(max(map(len, rows)) + 2, len(rows) + 2)
    for y, row in enumerate(rows):
        for x, letter in enumerate(row):
            if letter not in ". ":
                c.dot(x + 1, y + 1, tones[letter])
    outline(c, line)
    return c


def manhole():
    """Чугунный люк сверху: обод и шашки."""
    c = Canvas(20, 20)
    for y in range(20):
        for x in range(20):
            if is_in_ellipse(x, y, 10, 10, 9, 9):
                is_rim, is_groove = not is_in_ellipse(x, y, 10, 10, 7.2, 7.2), not is_in_ellipse(x, y, 10, 10, 6.2, 6.2)
                c.dot(x, y, (LIGHT if x + y < 20 else LOW) if is_rim else LINE if is_groove else BODY)
    # Ряды со сдвигом
    for y, places in ((5, (7, 11)), (9, (5, 9, 13)), (13, (7, 11))):
        for x in places:
            c.rect(x, y, x + 1, y + 1, LINE)
    outline(c, LINE)
    c.save("icon_manhole", flat="значок в линзе")


ICONS = {
    # Тепловая камера: бетонный короб, сквозь него подача и обратка
    "icon_heat_chamber": """
.......WWWWWWWb.......
.......bbbbbbbl.......
........######........
.....WWWWWWWWWWWb.....
.....WWWWWWWWWWWb.....
WWWW#WWW##WWW##Wb#WWWW
WWWW#WW##WWW##WWb#WWWW
bbbb#WW##WWW##WWb#bbbb
.....WW##WWW##WWb.....
.....WWW##WWW##Wb.....
.....WWW##WWW##Wb.....
WWWW#WWW##WWW##Wb#WWWW
WWWW#WW##WWW##WWb#WWWW
bbbb#WWWWWWWWWWWb#bbbb
.....WWWWWWWWWWWb.....
.....bbbbbbbbbbbl.....
""",
    "icon_hydrant": """
.....WW.....
.....Wb.....
...WWWbbb...
..WWWbbbbl..
..WWbbbbll..
.##########.
..WWWbbbll..
WW#W####l#ll
WW#W#WW#l#ll
WW#W#WW#l#ll
WW#W####l#ll
..WWWbbbll..
..WWWbbbll..
..WWWbbbll..
.##########.
.WWWWbbbbll.
.WWWWbbbbll.
""",
    # Решётка ливнёвки, в неё капает
    "icon_drain_grate": """
........WW........
........WW........
.......WWWb.......
......WWWWWb......
......WWWWWb......
......WWWWbb......
.......bbbb.......
..................
..................
..................
WWWWWWWWWWWWWWWWWWWW
WWWWWWWWWWWWWWWWWWWb
W##W##W##W##W##W##Wb
W##W##W##W##W##W##Wb
W##W##W##W##W##W##Wb
W##W##W##W##W##W##Wb
W##W##W##W##W##W##Wb
WWWWWWWWWWWWWWWWWWWb
bbbbbbbbbbbbbbbbbbbl
""",
    # Бак с рёбрами охлаждения и тремя изоляторами
    "icon_transformer": """
....W....W....W...
...WWb..WWb..WWb..
....#....#....#...
...WWb..WWb..WWb..
....#....#....#...
...WWb..WWb..WWb..
.WWWWWWWWWWWWWWWW.
.WWWWWWWWWWWWWWbb.
##################
WW#WWWWWWWWWWWb#ll
WW#WWWWWWW##WWb#ll
WW#WWWWWW##WWWb#ll
WW#WWWWW##WWWWb#ll
WW#WWWW######Wb#ll
WW#WWWWWWW##WWb#ll
WW#WWWWWW##WWWb#ll
WW#WWWWW##WWWWb#ll
WW#WWWWWWWWWWWb#ll
WW#bbbbbbbbbbbb#ll
##################
..WWW........bbb..
""",
    # Тепловой пункт: домик с теплом
    "icon_heat_point": """
.........WW.........
.......WWWWWW.......
.....WWWWWWWWWW.....
...WWWWWWWWWWWWWW...
.WWWWWWWWWWWWWWWWWW.
WWWWWWWWWWWWWWWWWWWW
####################
..WWWWWWWWWWWWWWWb..
..WWW##WW##WW##WWb..
..WW##WW##WW##WWWb..
..WW##WW##WW##WWWb..
..WWW##WW##WW##WWb..
..WWW##WW##WW##WWb..
..WW##WW##WW##WWWb..
..WWWWWWWWWWWWWWWb..
..bbbbbbbbbbbbbbbb..
""",
    # Газовый шкаф: огонёк на дверце, снизу трубы
    "icon_gas_cabinet": """
......WWWWWW......
...WWWWWWWWWWbb...
WWWWWWWWWWWWWWWbbb
##################
.WWWWWWWWWWWWWWbb.
.WWWWWWW#WWWWWWbb.
.WWWWWWW##WWWWWbb.
.WWWWW#W###WWWWbb.
.WWWWW#####WWWWbb.
.WWWW#######WWWbb.
.WWWW###W####WWbb.
.WWWW##WWW###WWbb.
.WWWW##WWW##WWWbb.
.WWWWW#####WWWWbb.
.WWWWWWWWWWWWWWbb.
.bbbbbbbbbbbbbbll.
##################
..WW..........Wb..
..WW..........Wb..
.WWWW........WWbb.
""",
    # Шкаф связи: широкий, две дверцы, трубка телефона
    "icon_telecom_cabinet": """
WWWWWWWWWWWWWWWWWWbb
WWWWWWWWWWWWWWWWWWbb
####################
.WWWWWWWWWWWWWWWWbb.
.WWWW###WWWWWWWWWbb.
.WWW####WWWWWWWWWbb.
.WWW####WWWWWWWWWbb.
.WWW##WWWWWWWWWWWbb.
.WWWW##WWWWWWWWWWbb.
.WWWWW##WWW##WWWWbb.
.WWWWWW##W####WWWbb.
.WWWWWWW#####WWWWbb.
.WWWWWWWWW##WWWWWbb.
.WWWWWWWWWWWWWWWWbb.
.bbbbbbbbbbbbbbbbll.
####################
.WWWb..........WWWb.
""",
    "icon_radiator": """
...WW.WW.WW.WW.WW.WW..
WW#WW#WW#WW#WW#WW#WW..
WWWWWWWWWWWWWWWWWWWW..
WW#Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb..
...Wb#Wb#Wb#Wb#Wb#Wb#l
...bbbbbbbbbbbbbbbbbbl
...bl#bl#bl#bl#bl#bl#l
...ll.ll.ll.ll.ll.ll..
""",
    # Полотенцесушитель-змеевик
    "icon_towel_rail": """
WW................
WWWWWWWWWWWWWWWW..
WWWWWWWWWWWWWWWWW.
bb............bWWb
...............WWb
..WWWWWWWWWWWWWWWb
.WWWWWWWWWWWWWWWb.
WWWb..............
WWb...............
WWWWWWWWWWWWWWWW..
.WWWWWWWWWWWWWWWW.
..............bWWb
WW.............WWb
WWWWWWWWWWWWWWWWb.
WWWWWWWWWWWWWWWb..
bb................
""",
    # Слив: раковина и сифон коленом
    "icon_drain": """
WWWWWWWWWWWWWWW......
WWWWWWWWWWWWWbb......
.WWWWWWWWWWWbb.......
..WWWWWWWWWbb........
....WWWWWbb..........
.....######..........
....WWWWWbb..........
.....WWWb............
.....WWWb............
.....WWWb....WWWWWWWW
.....WWWb...WWWWWWWWW
.....WWWb...WWWbbbbbb
.....WWWb...WWWb.....
.....WWWWWWWWWWb.....
......WWWWWWWWb......
.......bbbbbb........
""",
    # Газовый счётчик: две трубы сверху, окошко с цифрами
    "icon_gas_meter": """
..WWb......WWb..
..WWb......WWb..
.WWWbb....WWWbb.
.######..######.
.WWWWWWWWWWWWWb.
WWWWWWWWWWWWWWbb
WW###########Wbb
WW#W#W#W#l#l#Wbb
WW#W#W#W#l#l#Wbb
WW###########Wbb
WWWWWWWWWWWWWWbb
WWWWWWW#WWWWWWbb
WWWWWW##WWWWWWbb
WWWWW####WWWWWbb
WWWW######WWWWbb
WWWW##WW##WWWWbb
WWWWW####WWWWWbb
WWWWWWWWWWWWWWbb
WWbbbbbbbbbbbbll
.bbbbbbbbbbbll.
""",
    "icon_stove": """
.WWWW......WWWW.
################
WWWWWWWWWWWWWWWW
WWWWWWWWWWWWWWbb
WW##W##WW##W##bb
WW##W##WW##W##bb
WWWWWWWWWWWWWWbb
################
WWWWWWWWWWWWWWbb
WW##########WWbb
WWWWWWWWWWWWWWbb
WW##########WWbb
WW##########WWbb
WW##########WWbb
WWWWWWWWWWWWWWbb
bbbbbbbbbbbbbbll
.##..........##.
""",
    # Розетка телевизора и интернета: гнездо с контактами и выемкой под защёлку
    "icon_outlet": """
.WWWWWWWWWWWWW.
WWWWWWWWWWWWWWb
WWWWWWWWWWWWWWb
WW###########Wb
WW##W#W#W#W##Wb
WW##W#W#W#W##Wb
WW###########Wb
WW###########Wb
WWWWW#####WWWWb
WWWWW#####WWWWb
WWWWWWWWWWWWWWb
WWWWWWWWWWWWWbb
.bbbbbbbbbbbbb.
""",
    # Вводной щит: высокий шкаф с молнией, снизу толстые кабели
    "icon_main_board": """
WWWWWWWWWWWWWb
WWWWWWWWWWWWWb
##############
WWWWWWWWWWWWWb
WWWWWWWWW##WWb
WWWWWWWW##WWWb
WWWWWWW##WWWWb
WWWWWW##WWWWWb
WWWW########Wb
WWWWWWWWW##WWb
WWWWWWWW##WWWb
WWWWWWW##WWWWb
WWWWWW##WWWWWb
WWWWWWWWWWWWWb
bbbbbbbbbbbbbl
##############
.WWb.WWb.WWb..
.WWb.WWb.WWb..
.WWb.WWb.WWb..
""",
    # Этажный щит: два ряда автоматов
    "icon_floor_board": """
WWWWWWWWWWWWWWWWWWb
W#################b
W#WWW#WWW#WWW#WWW#b
W#W#W#W#W#WbW#W#W#b
W#W#W#W#W#WbW#W#W#b
W#WbW#WbW#W#W#WbW#b
W#lll#lll#lll#lll#b
W#################b
WWWWWWWWWWWWWWWWWWb
W#################b
W#WWW#WWW#WWW#WWW#b
W#W#W#WbW#W#W#W#W#b
W#W#W#WbW#W#W#W#W#b
W#WbW#W#W#WbW#WbW#b
W#lll#lll#lll#lll#b
W#################b
bbbbbbbbbbbbbbbbbbl
""",
    # Узел ввода тепла: манометр на трубе
    "icon_heat_node": """
.......WWWWWW.......
.....WWWWWWWWWW.....
....WWWW#WW#WWWb....
...WWWWWWWWWW#WWb...
...WW#WWWWWW##WWb...
...WWWWWWWW##WWWb...
...WWWWWWW##WWWWb...
...W#WWWW##WWWW#b...
...WWWWWW##WWWWWb...
....WWWWWWWWWWWb....
.....WWWWWWWWbb.....
.......bbbbbb.......
.........Wb.........
WW#......Wb......#WW
WW#.....WWWb.....#WW
WWWWWWWWWWWWWWWWWWWW
WWWWWWWWWWWWWWWWWWWW
bbbbbbbbbbbbbbbbbbbb
bb#..............#bb
ll#..............#ll
""",
    # Перекрытый кран: на корпусе крест
    "icon_valve_closed": """
....WWWWWWWWWW....
....bbbbbbbbbb....
........WW........
........Wb........
.....WWWWWWWW.....
...WWWWWWWWWWWb...
WW#WW##WWWW##Wb#WW
WWWWWW##WW##WWbbWW
WWWWWWW####WWWbbWW
WWWWWWWW##WWWWbbWW
WWWWWWW####WWWbbWW
bbWWWW##WW##WWbbbb
bb#WW##WWWW##Wb#bb
...WWWWWWWWWWWb...
.....bbbbbbbb.....
"""
}


def icons():
    manhole()
    for name, rows in ICONS.items():
        stamp(rows, TONES, LINE).save(name, flat="значок в линзе")


# Точка рисунка — квадрат 2×2, как у готовых кнопок. Поле 8×10
BUTTONS = {
    "overlay_heating": """
.#..#..#
#..#..#.
#..#..#.
.#..#..#
........
#######.
#.#.#.#.
#.#.#.##
########
#.....#.
""",
    "overlay_sewer": """
####....
#..#....
#..#....
#..#####
#.#....#
##.....#
.#....#.
..#..#..
..#..#..
.######.
""",
    "overlay_gas": """
....#...
...##...
..#.#...
..#..##.
.#....#.
#...#..#
#..##..#
#.#..#.#
.##..##.
..####..
""",
    "overlay_telecom": """
.######.
########
##....##
...##...
..####..
.##..##.
##.##.##
##.##.##
###..###
########
"""
}


def buttons():
    ready = Image.open(READY_BUTTON).convert("RGBA")
    dark, light = ready.getpixel((0, 10)), ready.getpixel((4, 4))
    for name, rows in BUTTONS.items():
        c = Canvas(*ready.size)
        c.im.paste(ready)
        c.rect(2, 2, 25, 25, light)
        for y, row in enumerate(rows.strip("\n").split("\n")):
            for x, letter in enumerate(row):
                if letter == "#":
                    c.rect(6 + x * 2, 4 + y * 2, 7 + x * 2, 5 + y * 2, dark)
        c.save(name, flat="кнопка интерфейса")


MAP_LINE = "26232b"
MAP_TONES = {
    "#": MAP_LINE, "W": "f4efe2", "w": "cfc8ba", "g": "9a9aa2", "G": "6c6c76", "r": "d2553f", "R": "9c3a30", "y": "f6c944", "Y": "c8912c",
    "c": "6fc0ee", "B": "3a84c4", "D": "285d94", "m": "8f9a3c", "M": "66702a", "o": "ef8a3a", "s": "dcdce0", "e": "b8b8c0"
}
MARKS = {
    # ТЭЦ: полосатая труба с дымом, градирня, корпус
    "map_heat_plant": """
.....sss..............
...sssssss............
..sssssseee...........
.ssseee...............
.see..................
.rrR..................
.rrR..................
.WWw......WWWWWww.....
.WWw......#######.....
.rrR......WWWWwwg.....
.rrR......WWWWwwg.....
.WWw.......WWWwg......
.WWw.......WWWwg......
.rrR......WWWWwwg.....
.rrR......WWWWwwg.....
rrrrrrrrrrrrrrrrrrrR..
rrrrrrrrrrrrrrrrrrrR..
r##r##r##r##r##r##rR..
ryyryyryyryyryyryyrR..
RRRRRRRRRRRRRRRRRRRR..
""",
    # Подстанция: опора линии и молния
    "map_substation": """
......s...............
......s...............
.....sss..............
.sssssssssss..........
.g..s###s..g..yyyy....
.y..ss#ss..y.yyyyY....
....s#s#s....yyyY.....
sssssssssssssyyyY.....
g...s###s..#yyyY......
y...ss#ss..#yyyyyyyy..
....s#s#s..yyyyyyyyY..
...ss###ss.YYYyyyyY...
...s##s##s....yyyY....
...s#s#s#s....yyY.....
...ss###ss...yyyY.....
..ss##s##ss..yyY......
..s##sss##s..yY.......
..s#s###s#s..Y........
..ss#####ss...........
.sss.....sss..........
""",
    # Водозабор: водонапорная башня и капля
    "map_water_intake": """
.......BBB.......
.....BBBBBDD.....
...BBBBBBBBDDD...
.BBBBBBBBBBBDDDD.
#################
.WWWWWWcWWWWWwww.
.WWWWWccBWWWWwww.
.WWWWccccBWWWwww.
.WWWWcWccBWWWwww.
.WWWWcccBBWWWwww.
.WWWWWcBBWWWWwww.
.WWWWWWWWWWWWwww.
#################
..gg....ggG...GG.
..gg....ggG...GG.
..gg....ggG...GG.
..gggggggggggggG.
..gg....ggG...GG.
..gg....ggG...GG.
..gg....ggG...GG.
.ggg...gggGG..GGG
""",
    # Очистные: стоки льются из трубы в круглый отстойник
    "map_sewage_works": """
Ww#WWWWWWWWW..........
ww#ggggggggggW........
ww#gggggggggggg.......
wg#GGGGGGggggGG.......
.........ggggGG.......
........#######.......
........WWWwwwg.......
.........mmmM.........
.........mWmM.........
WWWWWWWWWmmmMWWWWWWWWW
WW#######mWmM#######ww
W########mmmM########w
W#mmmmmmWWmmWWmmmmmm#w
W#mWWWmmmmmmmmmmWWmm#w
W#mmmmmmmWWWmmmmmmmm#w
W#MMMMMMMMMMMMMMMMMM#w
WWWWWWWWWWWWWWWWWWWWWw
wwwwwwwwwwwwwwwwwwwwwg
wwwwwwwwwwwwwwwwwwwwwg
gggggggggggggggggggggG
""",
    # ГРС: жёлтая труба с задвижкой и огонёк
    "map_gas_gate": """
.........o...........
.........oo..........
......o..ooo.........
......oo.oooo........
.....oooooooo.o......
.....ooooyoooooo.....
.....oooyyyooooo.....
.....ooyyyyyyooo.....
.....ooyyWWyyoo......
......oyyWWyyoo......
.......yyWyyo........
........#####........
......rrrrrrrR.......
.........rR..........
..yyyyy#yyyY#yyyyy...
.yyyyyy#yyyY#yyyyyY..
.yyYYYY#yyYY#YYYyyY..
.yyY...#####...yyYY..
.yyY...........yyYY..
#yyY#.........#yyYY#.
gggGG.........gggGG..
"""
}


def marks():
    for name, rows in MARKS.items():
        stamp(rows, MAP_TONES, MAP_LINE).save(name, flat="метка на карте")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    sewer()
    icons()
    buttons()
    marks()
