"""Рисует домашний интернет: шкаф провайдера в подвал, коробку этажа, роутер, их огоньки и линию витой пары для линзы.
Запуск из корня: python Tools/ArtGeneration/telecom.py [имя ...], без имён рисует всё.

Огоньки лежат отдельными рисунками того же размера: их включает игра, когда есть связь и ток."""
import os
import sys
import guard  # не даёт писать поверх нарисованного
import draw
import networks_icons
from draw import Canvas, SHADOW, top_px
from networks_indoor import STEEL, door, hinges, lock, louvre

INDOOR, ICONS = "Assets/Sprites/Generated/Networks/Indoor", "Assets/Sprites/Generated/Networks/Icons"
DARK = "1f2124", "2b2e32", "383c41", "4a4f55"
LED_DIM, LED, LED_HI = "3d5a45", "5fc07a", "b6f0bf"
AMBER_DIM, AMBER = "5c5038", "d9ab4a"
PLASTIC = "57534d", "9a958d", "b3aea5", "c9c4bb", "d8d3ca", "e2ded6"

# Огоньки приборов за стеклом шкафа: строка прибора и столбцы
RACK_LEDS = ((10, (20, 23, 26, 35)), (18, (20, 23, 29, 32)), (26, (20, 26, 29, 35)), (43, (20, 23)))


def rack_size():
    w, depth, front_height = 56, 60, 122
    return w, depth, front_height, top_px(depth)


def telecom_rack():
    """Напольный шкаф провайдера: 87 на 190 см, глубиной 60. За узким стеклом приборы, ниже прорези для воздуха."""
    w, depth, front_height, top = rack_size()
    c = Canvas(w + 3, top + front_height + 5)
    end = c.im.height - 1
    c.rect(3, end - 16, w + 2, end, SHADOW)
    front = c.box(0, 0, w - 1, depth, front_height, (STEEL[5], STEEL[5], STEEL[3]), STEEL[0])
    bottom = front + front_height - 2
    # Крышка: щёточный ввод для кабелей у стены и решётка вентилятора
    c.framed(12, 4, w - 13, 9, DARK[1], STEEL[1])
    c.rect(13, 8, w - 14, 8, DARK[3])
    for x in (17, 20, 25):
        c.rect(x, 1, x, 6, DARK[3])
        c.rect(x + 1, 1, x + 1, 6, DARK[1])
    louvre(c, 20, w - 21, 17, 3)
    # Цоколь утоплен под корпус
    c.rect(0, bottom - 5, w - 1, bottom + 1, (0, 0, 0, 0))
    c.rect(0, bottom - 5, w - 1, bottom - 5, STEEL[0])
    c.rect(2, bottom - 4, w - 3, bottom + 1, STEEL[0])
    c.rect(3, bottom - 2, w - 4, bottom, "4a4c50")
    c.rect(1, bottom - 6, w - 2, bottom - 6, STEEL[2])
    for y in range(bottom - 4, end + 1):
        for x in range(w - 2, w):
            if c.im.getpixel((x, y))[3] == 0:
                c.dot(x, y, SHADOW)
    door(c, 3, front + 2, w - 4, bottom - 8)
    hinges(c, 2, front + 10, front + 86)
    # Стекло в резиновом канте, за ним стойка с приборами
    left, right, up, low = 14, 41, front + 9, front + 62
    c.rect(left - 1, up - 1, right + 1, low + 1, STEEL[1])
    c.rect(left, low + 1, right + 1, low + 1, STEEL[4])
    c.rect(left, up, right, low, DARK[1])
    c.rect(left, up, right, up + 2, DARK[0])
    for y, tall in ((8, 6), (16, 6), (24, 6), (33, 5), (41, 9)):
        c.rect(left + 2, up + y - 3, right - 2, up + y - 3 + tall - 1, DARK[3])
        c.rect(left + 2, up + y - 3, right - 2, up + y - 3, "5d636a")
        c.rect(left + 2, up + y - 3 + tall, right - 2, up + y - 3 + tall, DARK[0])
    # Панель с портами: сюда приходят кабели подъездов
    c.rect(left + 4, up + 32, right - 4, up + 33, DARK[0])
    leds(c, front, LED_DIM, None, AMBER_DIM)
    # Косой блик: без него приборы стоят в открытой нише
    lighter = {draw.color(a): b for a, b in ((DARK[3], "5d636a"), (DARK[1], DARK[2]), (DARK[0], DARK[1]))}
    for y in range(up + 38, up + 53):
        for x in range(left + 25 - (y - up - 38), left + 28 - (y - up - 38)):
            tone = lighter.get(c.im.getpixel((x, y)))
            if tone:
                c.dot(x, y, tone)
    # Наклейка с именем шкафа и ручка с замком
    c.framed(16, front + 69, 31, front + 76, "d0cbc0", STEEL[1])
    c.rect(17, front + 70, 30, front + 71, "4d6b86")
    c.rect(19, front + 74, 27, front + 74, "6f6c66")
    c.rect(w - 11, front + 46, w - 9, front + 58, STEEL[0])
    c.rect(w - 11, front + 47, w - 10, front + 57, STEEL[2])
    c.rect(w - 11, front + 47, w - 11, front + 57, STEEL[5])
    lock(c, w - 11, front + 62)
    louvre(c, 14, 41, front + 84, 5)
    c.save("telecom_rack")


def leds(c, front, tone, light, amber):
    for i, (row, columns) in enumerate(RACK_LEDS):
        for k, x in enumerate(columns):
            y = front + row + 6
            c.rect(x, y, x + 1, y, amber if i == 1 and k == 3 else tone)
            if light and k == 0:
                c.dot(x, y, light)


def telecom_rack_on():
    w, _, front_height, top = rack_size()
    c = Canvas(w + 3, top + front_height + 5)
    leds(c, top + 2, LED, LED_HI, AMBER)
    c.save("telecom_rack_on", flat="свечение поверх готового шкафа")


def floor_telecom_box():
    """Коробка связи у стояка: 28 на 20 см, глубиной 9. Сверху входит кабель стояка, снизу выходят кабели квартир."""
    w, depth, front_height, up = 18, 9, 14, 4
    top = top_px(depth)
    c = Canvas(w + 2, up + top + front_height + 9)
    c.rect(2, up + 4, w + 1, up + top + front_height + 3, SHADOW)
    # Кабель стояка в трубке уходит в стену над коробкой
    c.rect(12, 2, 13, 3, SHADOW)
    c.rect(6, 0, 11, up, PLASTIC[0], 1)
    c.rect(7, 1, 10, 2, PLASTIC[2])
    front = c.box(0, up, w - 1, depth, front_height, (PLASTIC[5], PLASTIC[5], PLASTIC[3]), PLASTIC[0])
    bottom = front + front_height - 2
    c.rect(6, up - 1, 11, up + 1, PLASTIC[0])
    c.rect(7, up - 1, 10, up + 1, PLASTIC[1])
    c.rect(7, up - 1, 8, up + 1, PLASTIC[4])
    c.rect(6, up + 2, 11, up + 4, PLASTIC[0], 1)
    c.rect(7, up + 3, 10, up + 3, PLASTIC[2])
    c.rect(12, up + 3, 12, up + 4, PLASTIC[3])
    c.rect(1, bottom, w - 2, bottom, PLASTIC[1])
    c.rect(w - 2, front, w - 2, bottom, PLASTIC[2])
    # Крышка на защёлке, на ней ярлык оператора
    c.rect(3, front + 2, 9, front + 5, "4d6b86")
    c.rect(4, front + 4, 7, front + 4, "c3cdd6")
    c.rect(w - 6, front + 8, w - 4, front + 9, PLASTIC[1])
    # Кабели квартир одним пучком уходят в стену через чашку
    c.rect(6, bottom + 2, 11, bottom + 4, PLASTIC[0])
    c.rect(7, bottom + 2, 10, bottom + 4, PLASTIC[1])
    c.rect(7, bottom + 3, 8, bottom + 4, PLASTIC[3])
    cup(c, 6, bottom + 5)
    c.save("floor_telecom_box")


def cup(c, x, y):
    """Чашка на стене, под ней тень: кабель выходит из стены или уходит в неё, а не обрывается."""
    c.rect(x + 1, y + 1, x + 7, y + 3, SHADOW)
    c.rect(x, y, x + 5, y + 3, PLASTIC[0], 1)
    c.rect(x + 1, y + 1, x + 4, y + 2, PLASTIC[2])
    c.rect(x + 1, y + 1, x + 3, y + 1, PLASTIC[4])


ROUTER_W, ROUTER_TOP, ROUTER_UP = 18, 2, 9


def wall_router():
    """Домашний роутер на стене: 28 на 14 см, толщиной 4, две антенны вверх."""
    w, front_height, up = ROUTER_W, 9, ROUTER_UP
    c = Canvas(w + 2, up + ROUTER_TOP + front_height + 8)
    c.rect(2, up + 3, w + 1, up + ROUTER_TOP + front_height + 3, SHADOW)
    # Антенны на шарнирах стоят за корпусом
    for x in (2, w - 5):
        c.rect(x + 3, 3, x + 4, up - 1, SHADOW)
        c.rect(x, 0, x + 2, up, DARK[0], 0)
        c.rect(x, 1, x + 1, up, DARK[2])
        c.rect(x, 1, x, up, DARK[3])
        c.dot(x + 2, 0, (0, 0, 0, 0))
    front = c.box(0, up, w - 1, 4, front_height, (PLASTIC[5], PLASTIC[5], PLASTIC[4]), PLASTIC[0])
    bottom = front + front_height - 2
    c.rect(1, bottom, w - 2, bottom, PLASTIC[2])
    # Тёмная полоса с огоньками
    c.rect(1, front + 3, w - 2, front + 5, DARK[1])
    router_leds(c, front, LED_DIM, None)
    # Кабель квартиры и шнур питания уходят в стену через одну чашку
    c.rect(8, bottom + 2, 8, bottom + 3, "e2ded6")
    c.rect(10, bottom + 2, 10, bottom + 3, DARK[1])
    cup(c, 6, bottom + 4)
    c.save("wall_router")


def router_leds(c, front, tone, light):
    for x in (4, 7, 10):
        c.rect(x, front + 4, x + 1, front + 4, tone)
    if light:
        c.dot(4, front + 4, light)


def wall_router_on():
    c = Canvas(ROUTER_W + 2, ROUTER_UP + ROUTER_TOP + 17)
    router_leds(c, ROUTER_UP + top_px(4) + 2, LED, LED_HI)
    c.save("wall_router_on", flat="свечение поверх готового роутера")


# ---------- Линза ----------

# Белые: цвет даёт игра. Рядом с трубой оптики в 6 px витая пара тонкая, 3 px
PAIR_DARK, PAIR_LIGHT = "6b6e78", "ffffff"


def pair():
    """Линия витой пары: 2 px света и 1 px тени справа и снизу. Имя — куда идёт: 1 вверх, 2 вправо, 4 вниз, 8 влево."""
    for sides in range(1, 16):
        c = Canvas(32, 32)
        axis = {(15, 15)}
        for bit, dx, dy in ((1, 0, -1), (2, 1, 0), (4, 0, 1), (8, -1, 0)):
            if sides & bit:
                axis |= {(15 + dx * i, 15 + dy * i) for i in range(18)}
        light = {(x - a, y - b) for x, y in axis for a in (0, 1) for b in (0, 1)}
        for x, y in light:
            for a, b in ((1, 0), (0, 1), (1, 1)):
                c.dot(x + a, y + b, PAIR_DARK)
        for x, y in light:
            c.dot(x, y, PAIR_LIGHT)
        # Кабель гнётся, а не ломается: наружный угол срезан
        for x, y, tone in {3: ((14, 15, PAIR_DARK), (14, 16, None)), 6: ((14, 14, None),), 9: ((15, 15, PAIR_DARK), (16, 16, None)), 12: ((15, 14, PAIR_DARK), (16, 14, None))}.get(sides, ()):
            c.dot(x, y, tone or (0, 0, 0, 0))
        c.save(f"pair_{sides}", flat="линия линзы")


SIGNS = {
    # Роутер: корпус с огоньками, две антенны
    "icon_router": """
..WWb..........WWb..
..WWb..........WWb..
..WWb..........WWb..
..WWb..........WWb..
..WWb..........WWb..
..WWb..........WWb..
WWWWWWWWWWWWWWWWWWWb
WWWWWWWWWWWWWWWWWWWb
W##################b
W#WW#WW#WW#########b
W#WW#WW#WW#########b
W##################b
WWWWWWWWWWWWWWWWWWbb
.bbbbbbbbbbbbbbbbbb.
""",
    # Шкаф провайдера: стойка с приборами
    "icon_telecom_rack": """
WWWWWWWWWWWWWWWb
WWWWWWWWWWWWWWWb
W#############Wb
W#WWWWWWWWWWb#Wb
W#W#W#WWWWWWb#Wb
W#############Wb
W#WWWWWWWWWWb#Wb
W#W#W#WWWWWWb#Wb
W#############Wb
W#WWWWWWWWWWb#Wb
W#W#W#WWWWWWb#Wb
W#############Wb
WWWWWWWWWWWWWWWb
WWW#########WWWb
WWWWWWWWWWWWWWWb
WWW#########WWWb
WWWWWWWWWWWWWWWb
bbbbbbbbbbbbbbbb
.WWb........WWb.
""",
}


def signs():
    for name, rows in SIGNS.items():
        networks_icons.stamp(rows, networks_icons.TONES, networks_icons.LINE).save(name, flat="значок линзы")


ITEMS = {telecom_rack: INDOOR, telecom_rack_on: INDOOR, floor_telecom_box: INDOOR, wall_router: INDOOR, wall_router_on: INDOOR, pair: ICONS, signs: ICONS}

if __name__ == "__main__":
    for item, folder in ITEMS.items():
        if len(sys.argv) == 1 or item.__name__ in sys.argv[1:]:
            draw.OUT = folder
            os.makedirs(folder, exist_ok=True)
            item()
