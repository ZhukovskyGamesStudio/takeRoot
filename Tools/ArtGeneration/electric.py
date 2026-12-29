"""Рисует электрику дома: щиток в прихожей, счётчик на фасаде с вводом от столба, кабель в стенах для линзы.
Запуск из корня: python Tools/ArtGeneration/electric.py

Розетки нарисовал художник, здесь их копии: розетке нужна своя опорная точка."""
import math
import os
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
from draw import Canvas, SHADOW, WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE, top_px

SOCKETS = "Assets/Sprites/NEW ART TO BE ORGANIZED/MechanicsAndDevices"
OUT = "Assets/Sprites/Generated/Electric"
draw.OUT = OUT

# Крашеный металл — с розеток художника
METAL_TOP, METAL_HI, METAL, METAL_LOW, METAL_LINE = "a3a3a6", "8b8b8f", "77777b", "5f5f63", "3b3b3e"
CABLE, CABLE_HI = "26262a", "45454b"
GLASS, GLASS_HI, BREAKER, BREAKER_LOW, LEVER = "4d5358", "69717a", "c9c4bf", "9d9894", "33363c"


def panel():
    """Накладной щиток 36 на 42 см, глубиной 10: белый пластик, за дымчатой дверцей два ряда автоматов."""
    w, top = 25, top_px(10)
    c = Canvas(w + 3, top + 34)
    c.rect(2, top + 5, w + 1, top + 31, SHADOW)
    front = c.box(0, 0, w - 1, 10, 27, (WHITE_HI, WHITE_HI, WHITE), WHITE_EDGE)
    c.rect(1, front + 25, w - 2, front + 25, WHITE_LOW)
    # Дверца утоплена в раму: под верхней планкой тень, на нижней свет
    c.framed(3, front + 2, w - 4, front + 21, GLASS, WHITE_LINE)
    c.rect(4, front + 3, w - 5, front + 3, "3a3f44")
    c.rect(3, front + 22, w - 4, front + 22, WHITE_HI)
    for row, count in ((front + 6, 5), (front + 14, 3)):
        for i in range(count):
            x = 5 + i * 3
            c.rect(x, row, x + 1, row + 4, BREAKER)
            c.rect(x, row + 4, x + 1, row + 4, BREAKER_LOW)
            # Один автомат выключен, рычажок у него ниже
            lever = row + (3 if count == 5 and i == 2 else 2)
            c.rect(x, lever, x + 1, lever, LEVER)
    # Вводной автомат крупнее, у него красный рычажок
    c.rect(15, front + 14, 19, front + 18, BREAKER)
    c.rect(15, front + 18, 19, front + 18, BREAKER_LOW)
    c.rect(16, front + 16, 18, front + 16, "93403a")
    # Общая рейка под верхним рядом, один короткий блик на стекле
    c.rect(4, front + 11, w - 5, front + 11, "3a3f44")
    for i in range(4):
        c.rect(7 + i, front + 13 - i, 7 + i, front + 13 - i, GLASS_HI) if i != 2 else None
    # Дверца: петли на левой раме, защёлка на правой
    for y in (front + 5, front + 17):
        c.rect(1, y, 1, y + 1, WHITE_LINE)
    c.rect(w - 3, front + 11, w - 3, front + 13, WHITE_EDGE)
    c.save("panel")


def meter_box(c, w, y0):
    """Сам ящик: 34 на 44 см, глубиной 16."""
    top, cx = top_px(16), w // 2
    c.rect(2, y0 + top + 5, w + 1, y0 + top + 33, SHADOW)
    front = c.box(0, y0, w - 1, 16, 29, (METAL_TOP, METAL_TOP, METAL_HI), METAL_LINE)
    # Дверца: щель по краю, петли слева, замок справа
    c.framed(2, front + 2, w - 3, front + 25, METAL_HI, METAL_LOW)
    c.rect(1, front + 27, w - 2, front + 27, METAL_LOW)
    for y in (front + 5, front + 19):
        c.rect(0, y, 2, y + 3, METAL_LINE)
        c.rect(1, y + 1, 2, y + 2, METAL_LOW)
        c.rect(1, y + 1, 1, y + 1, METAL_TOP)
    # Потёк ржавчины от нижней петли
    c.rect(2, front + 23, 2, front + 26, "7a5f50")
    c.rect(w - 6, front + 13, w - 5, front + 15, METAL_LINE)
    c.rect(w - 6, front + 13, w - 6, front + 13, METAL_TOP)
    # Окошко, за ним счётчик
    c.framed(6, front + 5, w - 7, front + 11, "c2c5bd", METAL_LINE)
    c.rect(7, front + 6, w - 8, front + 6, "8d908a")
    c.rect(9, front + 8, w - 10, front + 9, LEVER)
    # Знак «под напряжением»
    for i in range(8):
        half = (i + 1) // 2
        c.rect(cx - 1 - half, front + 14 + i, cx - 1 + half, front + 14 + i, "b79a3e")
    for x, y in ((1, 2), (0, 3), (-1, 4), (0, 4), (1, 4), (0, 5), (-1, 6)):
        c.rect(cx - 1 + x, front + 14 + y, cx - 1 + x, front + 14 + y, METAL_LINE)


def meter():
    """Ящик учёта 34 на 44 см, глубиной 16. От крюка под карнизом к нему спускается кабель в трубе."""
    w, pipe, top = 24, 72, top_px(16)
    cx = w // 2
    c = Canvas(w + 3, pipe + top + 36)
    # Пластина на стене, из неё крюк вправо и вверх, на нём стоит изолятор: к его шейке привязан провод со столба
    mouth = 23
    # Тени на стене: от пластины, крюка, изолятора и петли кабеля
    for x0, y0, x1, y1 in ((7, 18, 10, 18), (10, 15, 10, 17), (11, 15, 14, 15), (15, 11, 16, 13), (17, 12, 17, 12), (20, 11, 20, 18), (18, 18, 19, 20), (17, 20, 17, 21), (16, 21, 16, 22), (15, 22, 15, 25)):
        c.rect(x0, y0, x1, y1, SHADOW)
    c.rect(cx - 6, 11, cx - 3, 17, METAL_LINE)
    c.rect(cx - 5, 12, cx - 4, 16, METAL)
    c.rect(cx - 5, 12, cx - 5, 16, METAL_HI)
    c.rect(cx - 2, 13, cx + 1, 14, METAL_LINE)
    c.rect(cx, 12, cx + 2, 13, METAL_LINE)
    c.rect(cx + 1, 11, cx + 2, 12, METAL_LINE)
    c.rect(cx - 2, 13, cx, 13, METAL_LOW)
    glass, glass_low, glass_line = "c2c5bd", "8d908a", "5f5f63"
    c.rect(cx, 3, cx + 2, 3, glass_line)
    c.rect(cx - 1, 4, cx + 3, 10, glass_line)
    c.rect(cx, 4, cx + 2, 10, glass)
    c.rect(cx - 2, 7, cx + 4, 9, glass_line)
    c.rect(cx - 1, 7, cx + 3, 8, glass)
    c.rect(cx + 2, 7, cx + 3, 8, glass_low)
    c.rect(cx + 2, 10, cx + 2, 10, glass_low)
    c.rect(cx + 2, mouth + 3, cx + 2, pipe - 1, SHADOW)
    c.rect(cx - 2, mouth, cx + 1, pipe + 3, METAL_LINE)
    c.rect(cx - 1, mouth + 1, cx, pipe + 3, METAL)
    c.rect(cx - 1, mouth + 1, cx - 1, pipe + 3, METAL_HI)
    # Кабель от провода висит петлёй справа и входит в устье трубы
    for x, y0, y1 in ((cx + 4, 5, 6), (cx + 5, 5, 8), (cx + 6, 7, 17), (cx + 7, 9, 16), (cx + 5, 16, 19), (cx + 4, 18, 20), (cx + 3, 19, 21), (cx + 2, 20, 22), (cx + 1, 21, 22), (cx, 21, 23), (cx - 1, 22, 23)):
        c.rect(x, y0, x, y1, CABLE)
    # Втулка на устье, кабель выходит из её середины
    c.rect(cx - 3, mouth, cx - 2, mouth + 2, METAL_LINE)
    c.rect(cx + 1, mouth, cx + 2, mouth + 2, METAL_LINE)
    c.rect(cx - 2, mouth + 1, cx + 1, mouth + 1, METAL_HI)
    c.rect(cx - 1, mouth + 1, cx, mouth + 1, CABLE)
    c.rect(cx - 2, mouth + 2, cx + 1, mouth + 2, METAL_LINE)
    for y in (mouth + 7, pipe - 6):
        c.rect(cx - 4, y, cx + 3, y + 2, METAL_LINE)
        c.rect(cx - 3, y + 1, cx + 2, y + 1, METAL_HI)
        c.rect(cx - 1, y + 3, cx, y + 3, METAL_LOW)
    meter_box(c, w, pipe)
    y0 = pipe
    # Втулка, через которую труба входит в крышку
    c.rect(cx - 2, y0, cx + 1, y0 + 2, METAL_LINE)
    c.rect(cx - 1, y0, cx, y0 + 1, METAL)
    c.rect(cx - 1, y0, cx - 1, y0 + 1, METAL_HI)
    c.rect(cx - 3, y0 + 2, cx + 2, y0 + 3, METAL_LINE)
    c.rect(cx - 2, y0 + 4, cx + 1, y0 + 4, METAL_LINE)
    c.rect(cx - 2, y0 + 3, cx + 1, y0 + 3, METAL)
    c.rect(cx + 2, y0 + 1, cx + 2, y0 + 1, METAL_HI)
    c.rect(cx + 3, y0 + 2, cx + 3, y0 + 4, METAL_HI)
    c.save("meter")


def meter_in_ground():
    """Тот же ящик, но кабель приходит из-под земли: труба спускается от него к отмостке."""
    w, down, top = 24, 64, top_px(16)
    cx = w // 2
    c = Canvas(w + 3, top + 36 + down)
    end = c.im.height - 1
    start = top + 30
    c.rect(cx + 2, start + 4, cx + 2, end - 2, SHADOW)
    c.rect(cx - 2, start, cx + 1, end - 2, METAL_LINE)
    c.rect(cx - 1, start, cx, end - 3, METAL)
    c.rect(cx - 1, start, cx - 1, end - 3, METAL_HI)
    for y in (start + 12, end - 18):
        c.rect(cx - 4, y, cx + 3, y + 2, METAL_LINE)
        c.rect(cx - 3, y + 1, cx + 2, y + 1, METAL_HI)
        c.rect(cx - 1, y + 3, cx, y + 3, METAL_LOW)
    # Торец у земли закрыт, тень от него уходит вправо
    c.rect(cx - 1, end - 3, cx, end - 3, METAL_LOW)
    c.rect(cx - 2, end - 2, cx + 1, end - 2, METAL_LINE)
    c.rect(cx - 2, end - 1, cx + 3, end - 1, SHADOW)
    c.rect(cx - 1, end, cx + 2, end, SHADOW)
    meter_box(c, w, 0)
    # Втулка в дне ящика, под ней труба в его тени
    c.rect(cx - 2, start, cx + 1, start + 4, METAL_LINE)
    c.rect(cx - 1, start + 1, cx, start + 4, METAL_LOW)
    c.rect(cx - 3, start + 1, cx + 2, start + 3, METAL_LINE)
    c.rect(cx - 2, start + 2, cx + 1, start + 2, METAL)
    c.save("meter_in_ground")


def meter_icon():
    """Ящик без труб: значок в линзе."""
    c = Canvas(27, top_px(16) + 36)
    meter_box(c, 24, 0)
    c.save("meter_icon")


def bulb():
    """Значок лампы под потолком: в комнате её не видно, только в линзе."""
    c = Canvas(12, 15)
    c.rect(1, 5, 10, 13, "6b5a2a", 3)
    c.rect(2, 6, 9, 12, "e6cf7d", 2)
    c.rect(3, 7, 5, 9, "f6ebb6")
    c.rect(4, 0, 7, 5, METAL_LINE)
    c.rect(5, 1, 6, 4, METAL_HI)
    c.rect(5, 3, 6, 3, METAL_LINE)
    c.save("bulb", flat="значок в линзе")


def joint():
    """Клемма: прибор подключён к проводу без розетки."""
    c = Canvas(8, 8)
    c.rect(0, 0, 7, 7, METAL_LINE, 1)
    c.rect(1, 1, 6, 6, METAL_HI)
    c.rect(3, 3, 4, 4, METAL_LINE)
    c.save("joint", flat="значок в линзе")


def riser():
    """Стояк на соседний этаж: стрелка вверх и вниз."""
    c = Canvas(11, 17)
    for color, shift, rows in ((METAL_LINE, 0, 6), ("e6cf7d", 1, 4)):
        # Наконечник расширяется книзу, обводка на пиксель шире
        for i in range(rows):
            half = min(i, 5)
            for y in (i + shift, 16 - i - shift):
                c.rect(5 - half, y, 5 + half, y, color)
        c.rect(3 + shift, 5, 7 - shift, 11, color)
    c.save("riser", flat="значок в линзе")


def cables():
    """Домашняя проводка: ровный белый кабель на скобах, на развилках распаечные коробки.

    Скрученные цветные провода художника строят поселенцы, а этот проложил электрик. Имя — куда уходит кабель: 1 вверх, 2 вправо, 4 вниз, 8 влево.
    """
    line, low, body, light = "3f4246", "8f9290", "c9cbc4", "e6e7e0"
    for sides in range(1, 16):
        c = Canvas(32, 32)
        up, right, down, left = (sides & bit for bit in (1, 2, 4, 8))
        count = sum(map(bool, (up, right, down, left)))
        if count == 2 and (up or down) and (left or right):
            # Кабель не ломают под прямым углом: он идёт дугой вокруг угла клетки
            bend = 9
            cx, cy = 15.5 + (bend if right else -bend), 15.5 + (bend if down else -bend)
            for y in range(32):
                for x in range(32):
                    in_x, in_y = (x < cx if right else x > cx), (y < cy if down else y > cy)
                    if in_x and in_y:
                        across = bend - math.hypot(x - cx, y - cy)
                        # Свет сверху и слева, на какой бы стороне дуги ни был край
                        toward = (1 if right else -1) * abs(x - cx) + (1 if down else -1) * abs(y - cy)
                        across *= -1 if toward >= 0 else 1
                    elif in_y:
                        across = 15.5 - y
                    elif in_x:
                        across = 15.5 - x
                    else:
                        continue
                    paint(c, x, y, across, line, low, body, light)
        else:
            for y in range(32):
                for x in range(32):
                    if up and y <= 15 or down and y >= 16:
                        paint(c, x, y, 15.5 - x, line, low, body, light)
            for y in range(32):
                for x in range(32):
                    if left and x <= 15 or right and x >= 16:
                        paint(c, x, y, 15.5 - y, line, low, body, light)
        if sides in (3, 12):
            # Свет здесь переходит с одной кромки на другую, а ложбинка идёт без разрыва
            tones = {"W": light, "l": body, "m": low}
            for x, y, row in ((15, 11, "WWmll"), (15, 12, "WWWmll"), (16, 13, "WWWmWW"), (17, 14, "lllmWW"), (18, 15, "lllmWW"), (19, 16, "lllm")):
                for i, tone in enumerate(row):
                    c.dot(*((x + i, y) if sides == 3 else (y, x + i)), tones[tone])
        if sides in (5, 10):
            # Без скобы: над дверью, по потолку и через клетку на длинной стене
            c.save(f"cable_{sides}_plain", flat="план стены в линзе")
            # Скоба с гвоздиком сбоку, одна на клетку. Обхват с двух сторон превращал кабель в трубу с муфтой
            clip = [(i, 15, body) for i in range(14, 18)] + [(i, 16, low) for i in range(14, 18)]
            clip += [(i, j, line if j in (13, 17) else body) for i in range(18, 21) for j in range(13, 18)] + [(21, j, line) for j in (14, 15, 16)] + [(19, 15, line)]
            for across, at, color in clip:
                c.dot(*((across, at) if sides == 5 else (at, across)), color)
        if count > 2:
            junction_box(c, line, low, body, light)
        c.save(f"cable_{sides}", flat="план стены в линзе")


def cable_plug():
    """Спуск, который кончается за розеткой: она висит ниже середины клетки."""
    cable = Image.open(f"{OUT}/cable_5_plain.png").convert("RGBA")
    plug = Image.new("RGBA", cable.size, (0, 0, 0, 0))
    plug.paste(cable.crop((0, 0, 32, 22)), (0, 0))
    plug.save(f"{OUT}/cable_plug.png")


def cable_box():
    """Распаечная коробка без кабеля: на боковой стене спуск сливается с магистралью, и развилку видно только по ней."""
    Image.open(f"{OUT}/cable_15.png").convert("RGBA").crop((8, 8, 24, 24)).save(f"{OUT}/cable_box.png")


def small_cable_box():
    """Коробка 5 на 5 см для пучка: вдвое меньше обычной и не накрывает соседние кабели, до которых 8 точек."""
    line, low, body, light, bolt = "3f4246", "8f9290", "c9cbc4", "e6e7e0", "b07f1e"
    c = Canvas(9, 9)
    c.rect(0, 0, 8, 8, line, 1)
    c.rect(1, 1, 7, 7, low)
    c.rect(1, 1, 6, 6, light)
    c.rect(2, 2, 6, 6, body)
    for x, y in ((4, 2), (5, 2), (3, 3), (4, 3), (3, 4), (4, 4), (5, 4), (4, 5), (3, 6)):
        c.dot(x, y, bolt)
    c.save("cable_box_small", flat="значок коробки на схеме, как у обычной")


def paint(c, x, y, across, line, low, body, light):
    """Плоский кабель поперёк: две жилы, между ними ложбинка. Без неё он похож на водопроводную трубу. across — расстояние от середины к свету."""
    if abs(across) <= 3:
        c.dot(x, y, line if abs(across) > 2 else light if across > 0 else low if across > -1 else body)


def junction_box(c, line, low, body, light):
    """Распаечная коробка 9 на 9 см: крышка с ободком и наклейка с молнией."""
    c.rect(8, 8, 23, 23, line, 2)
    c.rect(9, 9, 22, 22, low, 1)
    c.rect(9, 9, 21, 21, light, 1)
    c.rect(10, 10, 21, 21, body)
    c.framed(11, 11, 20, 20, body, low)
    for y, (x0, x1) in enumerate(((16, 17), (15, 16), (14, 17), (15, 16), (14, 15), (14, 14))):
        c.rect(x0, 13 + y, x1, 13 + y, "b07f1e")


def copies():
    """Розетки — вырезано у художника."""
    for source, name in (("socket_small_0", "socket"), ("socket_Big_0", "socket_big")):
        Image.open(f"{SOCKETS}/{source}.png").convert("RGBA").save(f"{OUT}/{name}.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    panel()
    meter()
    meter_in_ground()
    meter_icon()
    riser()
    cables()
    cable_plug()
    cable_box()
    small_cable_box()
    bulb()
    joint()
    copies()
