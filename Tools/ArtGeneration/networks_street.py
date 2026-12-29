"""Уличные коммуникации: люки, решётки ливнёвки, шкафы, столб 10 кВ, опора 110 кВ, табличка гидранта.
Запуск из корня: python Tools/ArtGeneration/networks_street.py [что рисовать] [--out папка]

1 px = 1,56 см. Угловатое собирается из тел (solids.py), люки считаются по кругу на земле, опора — по раскосам."""
import guard  # не даёт писать поверх нарисованного
import math
import sys
import numpy as np
import draw
from courtyard import drum, finish, rod, tones
from draw import SHADOW, Canvas, color
from solids import DEPTH, Scene, box
from street import RUST, hexed, text_mask

OUT = "Assets/Sprites/Generated/Networks/Street"

# ---------- Люки ----------

# Чугун: щель, впадина, поле, ребро, стёртое колёсами ребро
CAST_GAP, CAST_LOW, CAST, CAST_HI, CAST_WORN = "2b2827", "48413e", "57504b", "69615b", "8a8178"
CAST_RUST = "6b4c3c"
COLLAR_LINE, COLLAR_LOW, COLLAR, COLLAR_HI = "4f4b45", "716d65", "8f8a80", "a19c91"
GLYPHS = {"В": "111110 110011 111110 110011 111110", "К": "110011 110110 111100 110110 110011", "Т": "111111 001100 001100 001100 001100",
          "С": "01111 11000 11000 11000 01111", "Г": "1111 1100 1100 1100 1100"}
GRASS_LOW, GRASS, GRASS_HI = "46562e", "526434", "808d50"


def tuft(c, x, y, blades):
    """Пучок травы поверх нижнего края предмета. blades — высоты соседних травинок, y — земля."""
    for i, tall in enumerate(blades):
        c.rect(x + i, y - tall + 1, x + i, y, GRASS)
        c.dot(x + i, y, GRASS_LOW)
        if tall == max(blades):
            c.dot(x + i, y - tall + 1, GRASS_HI)


def glyphs(text):
    """Литые буквы в середине крышки: занятые клетки от левого верхнего угла и ширина."""
    cells, x = set(), 0
    for letter in text:
        rows = GLYPHS[letter].split()
        cells |= {(x + i, j) for j, row in enumerate(rows) for i, k in enumerate(row) if k == "1"}
        x += len(rows[0]) + 1
    return cells, x - 1


def checks(u, v):
    """Клетка из выступов, один стоит точно в середине."""
    return (u + 2) % 6 < 4 and (v + 2) % 8 < 5


def spokes(u, v):
    """Восемь одинаковых рёбер от середины к ободу."""
    return min(abs(u), abs(v), abs(u - v) / 1.41, abs(u + v) / 1.41) < 2.2


def rings(u, v):
    """Одна круглая канавка на полпути к ободу."""
    return not 10.6 < math.hypot(u, v) < 12.9


def bars(u, v):
    """Прямые рёбра, крайние сливаются с ободом."""
    return (u + 2) % 6 < 4 or abs(u) > 13


HATCHES = {"water": ("В", checks), "sewer": ("К", spokes), "heat": ("ТС", rings), "telecom": ("ГТС", bars)}


RUSTED = {"water": (30, 58), "sewer": (122, 146), "heat": (205, 230), "telecom": (304, 326)}


def cover(c, cx, cy, text, pattern, rust, seat=None):
    """Крышка 57 см в раме 66 см, обе вровень с землёй. cx, cy — середина эллипса, rust — углы ржавого места на раме, seat — цвет щели между рамой и кольцом."""
    cells, wide = glyphs(text)
    left, top = round(cx - wide / 2), int(cy) - 2
    for y in range(c.im.height):
        for x in range(c.im.width):
            u, v = x + 0.5 - cx, (y + 0.5 - cy) * 2
            r, turn = math.hypot(u, v), math.degrees(math.atan2(v, u)) % 360
            if r > 21:
                if r < 22.6:
                    c.dot(x, y, seat or (0, 0, 0, 90 if v > -6 else 50))
                continue
            if r > 18.4:
                tone = CAST_RUST if rust[0] < turn < rust[1] else (CAST_HI if seat else CAST_WORN) if v > 8 else CAST_HI if v > -12 else CAST
            elif r > 16.8:
                tone = CAST_GAP
            elif r > 14.8:
                tone = CAST_HI
            elif left - 2 <= x <= left + wide + 1 and top - 2 <= y <= top + 6:
                # Площадка под буквы с ободком
                is_rim = x in (left - 2, left + wide + 1) or y in (top - 2, top + 6)
                tone = CAST_HI if is_rim else CAST_LOW
            else:
                tone = CAST_HI if pattern(u, v) else CAST_LOW
            c.dot(x, y, tone)
    for i, j in cells:
        c.dot(left + i, top + j, CAST_WORN)
    # Два гнезда под крюк друг против друга
    for x in (-15, 13):
        c.rect(int(cx) + x, int(cy), int(cx) + x + 1, int(cy), CAST_GAP)


def hatch(name):
    c = Canvas(46, 23)
    cover(c, 23, 11.5, *HATCHES[name], RUSTED[name])
    c.save(f"hatch_{name}", flat="крышка вровень с асфальтом")


# Скол на передней кромке кольца и трещина от него к раме: где по ширине, куда уходит
CHIPS = {"water": (15, 1), "sewer": (42, -1), "heat": (38, 1), "telecom": (20, -1)}


# Трава у кольца: где растёт, высоты травинок
TUFTS = {"water": ((7, (2, 4, 3)), (27, (2, 3)), (46, (3, 5, 2, 3))), "sewer": ((12, (3, 2, 5, 3)), (20, (2, 3)), (50, (2, 4))),
         "heat": ((5, (3, 5, 2)), (44, (2, 4, 3))), "telecom": ((9, (2, 4)), (34, (2, 4, 3, 2)), (50, (4, 3)))}


def is_round(x, y, cx, cy, rx, ry):
    return ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1


def hatch_lawn(name):
    """Тот же люк на бетонном кольце 88 см, которое выступает из газона на 8 см."""
    c, cx, cy, rx, ry, rise = Canvas(62, 38), 30, 15, 28, 14, 5
    for y in range(38):
        for x in range(62):
            if is_round(x, y, cx + 2, cy + rise + 2, rx + 1, ry + 1):
                c.dot(x, y, SHADOW)
            on_side = is_round(x, y, cx, cy + rise, rx, ry) or abs(x + 0.5 - cx) < rx and cy <= y + 0.5 <= cy + rise
            if on_side:
                is_edge = not is_round(x, y + 1, cx, cy + rise, rx, ry) and y + 0.5 > cy or abs(x + 0.5 - cx) > rx - 1
                c.dot(x, y, COLLAR_LINE if is_edge else COLLAR_LOW)
                if not is_edge and not is_round(x, y + 3, cx, cy + rise, rx, ry):
                    c.dot(x, y, "5f5b54")
            if is_round(x, y, cx, cy, rx, ry):
                is_edge = not is_round(x, y - 1, cx, cy, rx, ry) or not is_round(x - 1, y, cx, cy, rx, ry) or not is_round(x + 1, y, cx, cy, rx, ry)
                is_front = not is_round(x, y + 1, cx, cy, rx, ry)
                c.dot(x, y, COLLAR_HI if is_front and y > cy and abs(x + 0.5 - cx) < rx - 1 else COLLAR_LINE if is_edge else COLLAR)
    c.has_top = True
    cover(c, cx, 15.5, *HATCHES[name], RUSTED[name], COLLAR_LINE)
    chip, lean = CHIPS[name]
    edge = next(y for y in range(37, 0, -1) if is_round(chip, y, cx, cy, rx, ry))
    c.rect(chip - 1, edge, chip + 2, edge, COLLAR_LOW)
    c.rect(chip, edge - 1, chip + 1, edge - 1, COLLAR_LOW)
    c.rect(chip - 1, edge + 1, chip + 2, edge + 1, COLLAR_LINE)
    c.dot(chip + lean, edge - 2, COLLAR_LOW)
    for x, blades in TUFTS[name]:
        y = max(j for j in range(38) if is_round(x + len(blades) // 2, j, cx, cy + rise, rx, ry))
        tuft(c, x, y + 1, blades)
    c.save(f"hatch_{name}_lawn")


def hatches():
    for name in HATCHES:
        hatch(name)
        hatch_lawn(name)


def hatch_gas():
    """Газовый ковер: чугунный стакан вровень с землёй, крышка 20 см, посередине мягкий паз под крюк."""
    # L — дальняя кромка стакана, H — бока, W — стёртая ближняя, o — щель
    rows = ("....LLLLLLLL....", "..LLooooooooLL..", ".HooobbbbbboooH.", "HHoyyyynnyyyyoHH", "HHoyyyyyyyyyyoHH",
            ".WoooyyyyyyoooW.", "..WWooooooooWW..", "....WWWWWWWW....")
    tones = {"L": CAST, "H": CAST_HI, "W": CAST_WORN, "o": CAST_GAP, "b": "b89c58", "y": "a58a48", "n": "907534"}
    c = Canvas(18, 10)
    for y, row in enumerate(rows):
        for x, k in enumerate(row):
            if k != ".":
                c.dot(x + 1, y + 1, tones[k])
    c.save("hatch_gas", flat="крышка вровень с землёй")


# ---------- Решётки ливнёвки ----------

PIT, PIT_WALL = "171718", "393532"


def grate(name, columns, rows, silt, leaf):
    """Рама, в ней через щель лежит решётка. columns и rows — прорези (начало, длина) по ширине и вглубь.
    Сверху в прорези видна дальняя стенка колодца, silt — прорези с наносом."""
    w, h = columns[-1][0] + columns[-1][1] + 4, rows[-1][0] + rows[-1][1] + 4
    c = Canvas(w, h)
    c.rect(0, 0, w - 1, h - 1, (0, 0, 0, 110))
    c.rect(1, 1, w - 2, h - 2, CAST_HI)
    c.rect(1, 1, w - 2, 1, CAST)
    c.rect(1, h - 2, w - 2, h - 2, CAST_WORN)
    c.rect(2, 2, w - 3, h - 3, CAST_GAP)
    c.rect(3, 3, w - 4, h - 4, CAST_HI)
    for i, (x, wide) in enumerate(columns):
        for j, (y, long) in enumerate(rows):
            c.rect(x, y, x + wide - 1, y + long - 1, PIT)
            c.rect(x, y, x + wide - 1, y + (long > 6), PIT_WALL)
            if (i, j) in silt:
                start, size = silt[i, j]
                if long > 6:
                    c.rect(x, y + long - size, x + wide - 1, y + long - 1, "4a3f33")
                else:
                    c.rect(x + start, y + 1, x + start + size, y + long - 1, "4a3f33")
    # Ржавчина в углу рамы
    c.rect(1, h - 2, 4, h - 2, CAST_RUST)
    c.rect(1, h - 5, 1, h - 3, CAST_RUST)
    x, y = leaf
    c.rect(x, y, x + 2, y, "7d6238")
    c.rect(x + 1, y + 1, x + 3, y + 1, "8c7043")
    c.save(name, flat="решётка вровень с асфальтом")


def drains():
    """60 × 37 см: у бордюра поперёк экрана и у бордюра, уходящего вглубь."""
    grate("drain_grate", ((4, 15), (21, 15)), tuple((4 + i * 4, 2) for i in range(4)), {(0, 3): (2, 7), (1, 1): (8, 5)}, (25, 13))
    grate("drain_grate_side", tuple((4 + i * 4, 2) for i in range(4)), ((4, 12), (18, 12)), {(1, 1): (0, 5), (2, 0): (0, 3)}, (12, 8))


# ---------- Шкафы и киоск ----------

SIGN_YELLOW, SIGN_BLACK = "c0a03c", "26241d"
CLAY = "33211d", "4a2c25", "5e382e", "70463a", "855a4b", "9c7463"      # коричневый фарфор
PLINTH = tones("8a867e")


def warning(out, face, a, b, cx, foot, tall):
    """Жёлтый треугольник с молнией."""
    for i in range(tall):
        reach = round((tall - i) * 0.55)
        row = face & (b == foot + i) & (np.abs(a - cx) <= reach)
        out[row] = SIGN_BLACK
        if 0 < i < tall - 2:
            out[row & (np.abs(a - cx) < reach - (tall > 14))] = SIGN_YELLOW
    middle = tall // 2 - 1
    for i in range(-(tall // 4), tall // 4 + 1):
        k = cx + (1 if i > 0 else -1 if i < 0 else 0)
        out[face & (b == foot + middle + i) & ((a == k) | (i == 0) & (np.abs(a - cx) < 2))] = SIGN_BLACK


def door(out, face, a, b, x0, x1, low, high, paint, handle=None, drop=0):
    """Створка: щель по краю, светлая кромка сверху и слева, петли со стороны, где нет ручки."""
    out[face & (a >= x0) & (a <= x1) & (b >= low) & (b <= high)] = hexed(paint[0])
    leaf = face & (a > x0) & (a < x1) & (b > low) & (b < high)
    out[leaf] = hexed(paint[3])
    out[leaf & (a == x0 + 1)] = hexed(paint[4])
    out[leaf & (b == low + 1)] = hexed(paint[2])
    if handle is None:
        return leaf
    grip = x1 - 6 if handle == "right" else x0 + 5
    middle = (low + high) // 2 - drop
    out[leaf & (a >= grip) & (a <= grip + 1) & (b >= middle - 5) & (b <= middle + 5)] = "3b3b3e"
    out[leaf & (a == grip) & (b >= middle - 3) & (b <= middle + 5)] = "a3a5a6"
    hinge = x0 if handle == "right" else x1 - 1
    for k in (low + 12, high - 15):
        out[face & (a >= hinge) & (a <= hinge + 1) & (b >= k) & (b <= k + 4)] = hexed(paint[1])
    return leaf


RAGGED = 1, 1, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0, 1, 1, 1, 1, 2, 3, 3, 2, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 1, 1, 1, 1, 1, 0, 0, 0


def grime(a, up, shift, more=0):
    """Рваная полоса грязи вдоль нижнего края: высота по столбцам, местами разрывы. up — строка от края."""
    tall = np.array(RAGGED)[(np.floor(a).astype(int) + shift) % len(RAGGED)]
    return (up >= 0) & (up < tall + more * (tall > 0))


def eave(out, face, b, top, *paints):
    """Тень свеса: верхние строки створок и стоек фасада на ступень темнее своего цвета."""
    for paint in paints:
        for k in (5, 4, 3, 2):
            out[face & (b >= top - 10) & (out == hexed(paint[k]))] = hexed(paint[k - 1 if k < 5 else 3])
    return out


def louvre(out, leaf, a, b, x0, x1, low, count, paint):
    """Жалюзи: под каждым ребром щель, сверху ребро ловит свет."""
    for i in range(count):
        row = leaf & (a >= x0) & (a <= x1)
        out[row & (b == low + i * 4)] = hexed(paint[0])
        out[row & (b == low + i * 4 + 1)] = hexed(paint[5])


def bushing(s, x, d, low):
    """Проходной изолятор 10 кВ: фланец на крышке, три юбки, сверху шпилька с зажимом для провода."""
    iron = tones("6f7276")
    s.add(drum(x, d, 6, low, low + 2), iron, 0)
    for i in range(3):
        s.add(drum(x, d, 3.4, low + 2 + i * 5, low + 5 + i * 5), CLAY, -0.8, seam=False)
        s.add(drum(x, d, 5.6, low + 4 + i * 5, low + 7 + i * 5, 4.4), CLAY, 0.2, seam=False)
    s.add(drum(x, d, 1.6, low + 17, low + 23), iron, 0.6, seam=False)
    s.add(drum(x, d, 2.6, low + 19, low + 21), iron, 0.2, seam=False)


def transformer_kiosk(is_cable=False):
    """Киоск КТП 10/0,4 кВ: 2,3 × 1,4 м, стены 2 м. На крыше башенка, в неё сверху приходят три провода 10 кВ.
    is_cable — ток приходит кабелем из-под земли: башенки нет, над трансформатором вытяжной короб."""
    w, h, ground = 160, 300, 294
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 5, 152, 88, 130
    wall, trim = tones("949894"), tones("4a627a")
    letters, wide = text_mask("КТП 24", 1)

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        # Синие стойки каркаса между отсеками
        for left in (x0, x0 + 96, x1 - 6):
            out[face & (a >= left) & (a < left + 6)] = hexed(trim[3])
            out[face & (a == left)] = hexed(trim[4])
        for left, right, grip in ((x0 + 8, x0 + 50, "right"), (x0 + 51, x0 + 93, "left"), (x0 + 104, x1 - 9, "right")):
            leaf = door(out, face, a, b, left, right, 19, 123, wall, grip)
            louvre(out, leaf, a, b, left + 8, right - 8, 24, 5 if left < x0 + 100 else 3, wall)
            if left != x0 + 51:
                warning(out, leaf, a, b, (left + right) // 2, 92, 17)
            # Потёки из-под петель и жалюзи, по низу створки пыль
            hinge = left + 2 if grip == "right" else right - 2
            for u, start, size in ((hinge, 30, 9), (hinge, 107, 11), (left + 12, 23, 5), (right - 15, 23, 3)):
                out[leaf & (a == u) & (b <= start) & (b > start - size)] = hexed(wall[2])
            out[leaf & grime(a, b - 20, left // 3, 1)] = "857f74"
        # Отсек трансформатора греется, у него жалюзи и сверху
        for left, right in ((x0 + 59, x0 + 85),):
            louvre(out, face, a, b, left, right, 96, 4, wall)
        # Краска у ручки стёрта ладонью
        out[face & (a >= x0 + 38) & (a <= x0 + 41) & (b >= 66) & (b <= 70) & ((a < x0 + 41) | (b > 67))] = hexed(wall[4])
        # Ржавчина в нижнем углу правой створки
        for k, (size, tone) in enumerate(((6, RUST), (5, RUST), (4, "7d6455"), (2, "7d6455"), (1, "857466"))):
            out[face & (b == 20 + k) & (a > x0 + 104) & (a <= x0 + 104 + size)] = tone
        return np.zeros(x.shape), list(eave(out, face, b, tall, wall, trim))

    def roof(x, y, d, n):
        out, face, top = np.full(x.shape, None, object), n[2] < -0.6, n[1] > 0.6
        a, row = np.floor(x), np.floor(d * DEPTH)
        out[top] = hexed(trim[5])
        # Грязь у швов, у переднего края и вокруг башенки или короба
        out[top & grime(a, row + 5, 4)] = hexed(trim[4])
        streaks = ((vent + 24, 14, 28), (vent + 25, 20, 28), (vent + 7, 23, 28)) if is_cable else ((left + 13, 14, 36), (left + 14, 24, 36), (left + 33, 27, 36))
        for u, start, end in streaks + ((x0 + 99, 20, 38), (x0 + 100, 6, 30)):
            out[top & (a == u) & (row >= start) & (row <= end)] = hexed(trim[4])
        if is_cable:
            out[top & (a >= vent - 1) & (a <= vent + 33) & (row > 25) & (row < 30)] = hexed(trim[3])
            # Тень короба уходит вправо, как у киоска на земле
            out[top & (a > vent + 29) & (a <= vent + 33) & (row > 25 + (a > vent + 32)) & (row < 44 - (a - vent - 30))] = hexed(trim[3])
        else:
            out[top & (a >= left - 1) & (a <= right) & (row > 30) & (row < 38)] = hexed(trim[3])
        # Листы кровли соединены стоячим фальцем
        for k in (x0 + 48, x0 + 98):
            out[top & (a == k)] = hexed(trim[2])
            out[top & (a == k - 1)] = hexed(trim[3])
            out[top & (a == k + 1)] = "8ea3b6"
        for i in np.where(face)[0]:
            if (int(a[i]) - x0 - 108, tall + 9 - int(np.floor(y[i]))) in letters:
                out[i] = "c9c8c2"
        return np.zeros(x.shape), list(out)

    def tower(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        leaf = door(out, face, a, b, left + 5, right - 6, tall + 19, high - 8, wall)
        warning(out, leaf, a, b, (left + right) // 2 - 1, tall + 30, 13)
        return np.zeros(x.shape), list(eave(out, face, b, high, wall))

    def exhaust(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        louvre(out, face, a, b, vent + 4, vent + 25, tall + 14, 3, wall)
        # Ржавчина на нижней кромке, от неё потёк по крыше
        out[face & (b < tall + 13) & (a >= vent + 20) & (a <= vent + 26)] = "7d6455"
        out[face & (b < tall + 12) & (a >= vent + 22) & (a <= vent + 25)] = RUST
        return np.zeros(x.shape), list(eave(out, face, b, tall + 25, wall))

    def lid(x, y, d, n):
        out, top = np.full(x.shape, None, object), n[1] > 0.6
        a, row = np.floor(x) - vent, np.floor(d * DEPTH)
        # Отгиб листа по краям, у переднего края сбоку скопилась пыль
        out[top & (((a == 0) | (a == 29)) & (row < 52) | (row == 51) & (a >= 0) & (a <= 29))] = hexed(trim[3])
        out[top & (a > 2) & (a < 12) & (row == 28)] = hexed(trim[3])
        return np.zeros(x.shape), list(out)

    def slab(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        # Два блока впритык, понизу земляные брызги
        out[face & (np.floor(x) == x0 + 78)] = hexed(PLINTH[1])
        out[face & (y < 3 + (np.sin(x / 7) > 0.3))] = "625e57"
        return np.zeros(x.shape), list(out)

    left, right, high, vent = x0 + 8, x0 + 56, tall + 74, x0 + 56
    s.add(box(x0, x1, 0, 10, -3, deep), PLINTH, 0.2, slab)
    s.add(box(x0 + 3, x1 - 3, 10, 14, 3, deep - 3), tones("4b4844"), -0.6)
    s.add(box(x0, x1, 14, tall, 0, deep), wall, 0, front)
    s.add(box(x0 - 4, x1 + 4, tall, tall + 11, -6, deep + 3), trim, 0.2, roof)
    if is_cable:
        s.add(box(vent, vent + 30, tall + 11, tall + 26, 36, 60), wall, 0, exhaust)
        s.add(box(vent - 3, vent + 33, tall + 26, tall + 29, 32, 63), trim, 0.2, lid)
    else:
        s.add(box(left - 1, right + 1, tall + 11, tall + 14, 42.5, 45), wall, -0.6)
        s.add(box(left, right, tall + 14, high, 44, 80), wall, 0, tower)
        s.add(box(left - 3, right + 3, high, high + 5, 40, 83), trim, 0.2)
        for x in (left + 7, (left + right) / 2, right - 7):
            bushing(s, x, 58, high + 5)
    finish(c, s, None, back=100, skirt=22)
    # Лишняя точка контура у пыли под жалюзи
    c.dot(84, 270, "857f74")
    # Бока башенки на фоне крыши обведены той же линией, что и на фоне земли
    for side, out in () if is_cable else ((13, 12), (60, 61)):
        c.rect(side, 74, side, 110, "3e403e")
        c.rect(out, 75, out, 110, trim[5])
    # Навесной замок под средней ручкой
    y = ground - 63
    c.rect(x0 + 44, y - 2, x0 + 46, y, "3b3b3e")
    c.dot(x0 + 45, y - 1, hexed(wall[3]))
    c.framed(x0 + 43, y + 1, x0 + 47, y + 5, "8f8152", "3f3a2c")
    c.save("transformer_kiosk_cable" if is_cable else "transformer_kiosk")


YELLOW = tones("b08f3f")


def gas_cabinet():
    """Шкаф ГРПШ: 1,35 × 0,6 м на раме с ножками. Газ приходит снизу слева и уходит вниз справа, у каждой трубы кран."""
    w, h, ground = 100, 184, 178
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, low, high = 14, 84, 36, 34, 96
    letters, wide = text_mask("ГАЗ", 2)

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        # Широкая створка к регулятору, узкая к счётчику
        for left, right, grip in ((x0 + 3, x0 + 44, "right"), (x0 + 45, x1 - 4, "left")):
            leaf = door(out, face, a, b, left, right, low + 4, high - 5, YELLOW, grip, 6)
            louvre(out, leaf, a, b, left + 7, right - 6, low + 8, 2, YELLOW)
        return np.zeros(x.shape), list(eave(out, face, b, high, YELLOW))

    def lid(x, y, d, n):
        out, top, face = np.full(x.shape, None, object), n[1] > 0.6, n[2] < -0.6
        a, row = np.floor(x), np.floor(d * DEPTH)
        # Крышка согнута из двух листов, у переднего края грязь и ржавчина на кромке
        out[top & (a == x0 + 44)] = hexed(YELLOW[2])
        out[top & (a == x0 + 45)] = hexed(YELLOW[5])
        out[top & grime(a, row + 4, 18)] = hexed(YELLOW[3])
        for u, start, end in ((x0 + 43, 3, 19), (x0 + 42, 11, 17), (x0 + 63, 16, 27)):
            out[top & (a == u) & (row >= start) & (row <= end)] = hexed(YELLOW[3])
        return np.zeros(x.shape), list(out)

    # Рама: четыре ножки, понизу связь
    for x in (x0 + 2, x1 - 6):
        for d in (deep - 5, 1):
            s.add(box(x, x + 4, 0, low, d, d + 4), YELLOW, -0.6 if d > 5 else 0)
            if d == 1:
                s.add(box(x - 1, x + 5, 0, 2, 0, 6), YELLOW, -0.8)
    s.add(box(x0 + 6, x1 - 6, 10, 13, 2, 4), YELLOW, -0.2)
    s.add(box(x0, x1, low, high, 0, deep), YELLOW, 0, front)
    s.add(box(x0 - 3, x1 + 3, high, high + 5, -4, deep + 2), YELLOW, 0.3, lid)
    # Трубы: колено из боковины и вниз в землю
    iron = tones("77797b")
    for side, x in ((-1, x0 - 6), (1, x1 + 6)):
        wall_at, out_at = (x0 - 0.5, x) if side < 0 else (x1 + 0.5, x)
        s.add(rod((wall_at, 62, 19), (out_at, 62, 19), 2.7), YELLOW, 0, merge="pipe")
        s.add(rod((x, 62, 19), (x, 11, 19), 2.7), YELLOW, 0.2 if side < 0 else 1.1, merge="pipe")
        # Шаровой кран между фланцами, красный рычаг вдоль трубы: открыт
        s.add(drum(x, 19, 4.6, 43, 45), iron, 0.2)
        s.add(drum(x, 19, 4.6, 33, 35), iron, 0.2)
        s.add(drum(x, 19, 3.8, 35, 43), YELLOW, -0.4)
        s.add(box(x - 1, x + 1, 37, 48, 13, 15), tones("9a3f33"), 0.4)
        # Футляр у земли
        s.add(box(x - 4, x + 4, 0, 8, 15, 23), iron, -0.4)
    # Сбросная свеча позади шкафа, сверху зонтик от дождя
    pole = x1 - 12
    s.add(drum(pole, deep + 6, 2, 0, 128), YELLOW, 0, casts=False)
    s.add(drum(pole, deep + 6, 5, 128, 130), iron, 0.4, casts=False)
    # Фланец, через который свеча проходит в задний загиб крышки
    s.add(box(pole - 5, pole + 5, high + 5, high + 8, deep - 2, deep + 3), YELLOW, 0)
    # Тень шкафа на траве: видна между ножками и справа, края ступеньками
    under = Canvas(w, h)
    for y in range(ground - 36, ground + 2):
        k = min(y - ground + 36, ground + 1 - y, 3)
        under.rect(x0 + 5 - k, y, x1 + 3 + k, y, (0, 0, 0, 0x78) if y < ground - 25 else SHADOW)
    for x in (x0 - 5, x1 + 6):
        under.rect(x - 3, ground - 17, x + 7, ground - 12, SHADOW, 2)
    finish(c, s, None, back=50, skirt=0, under=under.im)
    # Надпись красной краской на широкой створке
    left, top = x0 + 7, ground - 84
    for i, j in letters:
        c.dot(left + i, top + j, "7e2f27")
    # Сквозь надпись видна краска двери, на кромке крышки неровная ржавчина с потёком
    for x, y in ((left + 1, top + 9), (left, top + 8), (left + 19, top + 11), (left + 20, top + 10), (left + 32, top + 1)):
        c.dot(x, y, YELLOW[3])
    y = ground - high + 2
    for k, x, size, tone in ((0, x0 + 56, 7, RUST), (-1, x0 + 57, 5, RUST), (-2, x0 + 58, 3, "7d6038")):
        c.rect(x, y + k, x + size - 1, y + k, tone)
    c.rect(x0 + 59, y + 3, x0 + 59, y + 7, "7d5a38")
    # Гильзы труб уходят в траву
    for x in (x0 - 6, x1 + 6):
        foot = ground - 13
        c.rect(x - 4, foot, x + 3, foot + 1, "4a4636")
        for i in range(-4, 4):
            c.dot(x + i, foot + 1, SHADOW)
        tuft(c, x - 5, foot + 1, (2, 4, 3))
        tuft(c, x + 1, foot + 1, (3, 2, 4))
    c.save("gas_cabinet")


def telecom_cabinet():
    """Шкаф связи: 90 × 45 см, высота 1,3 м, на бетонном цоколе."""
    w, h, ground = 64, 116, 110
    c, s = Canvas(w, h), Scene(w, h, ground)
    x0, x1, deep, tall = 3, 58, 27, 80
    paint = tones("9a9a94")

    def front(x, y, d, n):
        out, face = np.full(x.shape, None, object), n[2] < -0.6
        a, b = np.floor(x), np.floor(y)
        leaf = door(out, face, a, b, x0 + 3, x1 - 4, 29, tall - 4, paint, "right")
        louvre(out, leaf, a, b, x0 + 13, x1 - 14, 60, 2, paint)
        # Нижний отсек с кабелями закрыт отдельной крышкой на четырёх винтах
        cover_at = door(out, face, a, b, x0 + 3, x1 - 4, 11, 26, paint)
        for u in (x0 + 6, x1 - 8):
            out[cover_at & (a >= u) & (a <= u + 1) & (b >= 18) & (b <= 19)] = hexed(paint[1])
        out[cover_at & grime(a, b - 12, 9, 1)] = "857f74"
        out[cover_at & (a > x0 + 11) & (a < x0 + 15) & (b > 21) & (b < 24) & ((a < x0 + 14) | (b < 23))] = "6f5a4c"
        out[leaf & grime(a, b - 30, 21)] = "857f74"
        return np.zeros(x.shape), list(eave(out, face, b, tall, paint))

    def lid(x, y, d, n):
        out, top = np.full(x.shape, None, object), n[1] > 0.6
        a, row = np.floor(x), np.floor(d * DEPTH)
        out[top] = "b4b9b4"
        out[top & grime(a, row + 3, 30)] = "a0a5a0"
        out[top & (row >= 23)] = "c3c8c3"
        # Вмятина: сверху тень, снизу свет
        out[top & (a >= x0 + 36) & (a <= x0 + 42) & (row == 13)] = "a0a5a0"
        out[top & (a >= x0 + 37) & (a <= x0 + 41) & (row == 12)] = "a9aea9"
        out[top & (a >= x0 + 37) & (a <= x0 + 42) & (row == 11)] = "c3c8c3"
        # Крышка притянута болтами по углам
        for u in (x0 + 2, x1 - 4):
            for v in (0, 20):
                out[top & (a >= u) & (a <= u + 1) & (row == v)] = "6d726f"
        return np.zeros(x.shape), list(out)
    s.add(box(x0, x1, 0, 8, -3, deep), PLINTH, 0.2)
    s.add(box(x0, x1, 6, tall, 0, deep), paint, 0, front)
    s.add(box(x0 - 2, x1 + 2, tall, tall + 4, -4, deep + 2), tones("7d8481"), 0.3, lid)
    finish(c, s, None, back=40, skirt=18)
    # Объявление с оторванными язычками и след от второго
    left, top = 14, ground - 56
    c.rect(left, top, left + 11, top + 12, "c4c0b4")
    c.rect(left + 2, top + 2, left + 9, top + 3, "6f6c66")
    c.rect(left + 2, top + 6, left + 9, top + 6, "8f8b82")
    c.rect(left + 2, top + 8, left + 6, top + 8, "8f8b82")
    for x, long in ((0, 4), (2, 4), (6, 4), (8, 1), (10, 4)):
        c.rect(left + x, top + 13, left + x + 1, top + 12 + long, "a9a598")
    # След сорванного листка: клей и обрывок в углу
    for y, x, size in ((0, 0, 7), (1, 0, 8), (2, 0, 8), (3, 1, 7), (4, 1, 7), (5, 0, 6), (6, 2, 3)):
        c.rect(left + 17 + x, top + 5 + y, left + 16 + x + size, top + 5 + y, "a5a59f")
    c.rect(left + 17, top + 5, left + 20, top + 5, "c4c0b4")
    c.rect(left + 17, top + 6, left + 18, top + 7, "c4c0b4")
    # Личинка замка под ручкой, потёк от болта крышки
    c.rect(x1 - 10, ground - 41, x1 - 9, ground - 40, "3b3b3e")
    c.rect(x1 - 4, ground - 83, x1 - 4, ground - 79, "8a7465")
    # Скол цоколя и трава у земли
    c.rect(x0 + 12, ground - 6, x0 + 15, ground - 5, "6b6760")
    c.rect(x0 + 13, ground - 4, x0 + 14, ground - 4, "6b6760")
    tuft(c, x0 + 3, ground + 3, (2, 4, 3))
    tuft(c, x0 + 38, ground + 3, (3, 5, 2, 3))
    c.save("telecom_cabinet")


# ---------- Столб 10 кВ ----------

# Цвета сняты со столба художника (Furniture/power_pole.png)
POST_LINE, POST_LOW, POST, POST_TOP, POST_EDGE = "384044", "5f6770", "797d88", "7f858b", "899091"
ARM_LINE, ARM_LOW, ARM, ARM_HI = "232120", "363b47", "464b5e", "6b6c7e"


def porcelain(c, cx, bottom):
    """Штыревой изолятор 10 кВ колоколом: стальной штырь, широкая юбка, сверху узкая головка с желобком под провод."""
    c.rect(cx - 1, bottom - 5, cx, bottom, ARM_LINE)
    c.rect(cx - 1, bottom - 4, cx - 1, bottom, ARM_HI)
    # Строка снизу вверх: половина ширины и тон
    for y, half, tone in ((4, 5, 0), (5, 6, 1), (6, 6, 2), (7, 6, 3), (8, 5, 4), (9, 3, 1), (10, 3, 3), (11, 3, 1), (12, 4, 2), (13, 4, 4), (14, 4, 5), (15, 3, 4)):
        c.rect(cx - half, bottom - y, cx + half - 1, bottom - y, CLAY[tone])
        if tone:
            c.dot(cx - half, bottom - y, CLAY[0])
            c.dot(cx + half - 1, bottom - y, CLAY[0])
            c.dot(cx + half - 2, bottom - y, CLAY[max(1, tone - 1)])
    c.rect(cx - 2, bottom - 16, cx + 1, bottom - 16, CLAY[0])
    # Верх юбки виден по обе стороны шейки
    for x in (cx - 5, cx + 3):
        c.rect(x, bottom - 8, x + 1, bottom - 8, CLAY[4])


def front_arm(c, w, arm):
    """Траверса поперёк экрана: уголок и два изолятора по концам."""
    c.framed(3, arm, w - 4, arm + 9, ARM_LOW, ARM_LINE)
    c.rect(4, arm + 1, w - 5, arm + 4, ARM)
    c.rect(4, arm + 1, w - 5, arm + 1, ARM_HI)
    for x in (10, w - 10):
        porcelain(c, x, arm)


def side_arm(c, cx, arm):
    """Та же траверса, повёрнутая вглубь: прижата к стойке слева, верхняя полка видна по всей длине, внизу торец. Изоляторы через 2 × 56 см."""
    x0, x1, reach, pin = cx - 15, cx - 7, 37, 31
    c.framed(x0, arm - reach, x1, arm + reach + 9, ARM, ARM_LINE)
    c.rect(x0 + 1, arm - reach + 1, x0 + 1, arm + reach, ARM_HI)
    c.rect(x0 + 1, arm + reach + 1, x1 - 1, arm + reach + 8, ARM_LOW)
    c.rect(x0 + 1, arm + reach, x1 - 1, arm + reach, ARM_HI)
    # Хомут вокруг стойки с гайкой
    c.framed(x1, arm + 2, cx + 6, arm + 8, ARM_LOW, ARM_LINE)
    c.rect(x1 + 1, arm + 3, cx + 5, arm + 3, ARM_HI)
    c.rect(cx + 7, arm + 3, cx + 8, arm + 6, ARM_LINE)
    c.rect(cx + 7, arm + 3, cx + 7, arm + 5, "8a8f9c")
    for y in (arm - pin, arm + pin):
        c.rect(cx - 13, y, cx - 9, y, ARM_HI)
        porcelain(c, cx - 11, y)


def jumper(c, way):
    """Шлейф: на углу провод с верхней траверсы переходит на нижнюю. Ровно два пикселя поперёк хода, чуть светлее контура железа."""
    for (x0, y0), (x1, y1) in zip(way, way[1:]):
        size = max(abs(x1 - x0), abs(y1 - y0))
        for k in range(size + 1):
            x, y = round(x0 + (x1 - x0) * k / size), round(y0 + (y1 - y0) * k / size)
            c.rect(x, y, x + (abs(y1 - y0) > abs(x1 - x0)), y + (abs(y1 - y0) <= abs(x1 - x0)), "3d3f46")


def pole_10kv(view="front"):
    """Железобетонная стойка: у земли 28 см, вверху 20 см, над землёй 8 м. Траверса 1,3 м на хомуте, один изолятор на макушке, два по концам.
    front — линия идёт от нас, side — вбок, corner — поворот: две траверсы, вторая на метр ниже."""
    up = 0 if view == "front" else 28
    w, h = 92, 544 + up
    c, cx, foot, top = Canvas(w, h), 46, 539 + up, 14 + up
    for x, y, rx, ry in ((cx + 5, foot - 2, 17, 5),):
        for j in range(h):
            for i in range(w):
                if is_round(i, j, x, y, rx, ry):
                    c.dot(i, j, SHADOW)
    # Траверса — стальной уголок позади стойки
    arm = top + 13 + (60 if view == "corner" else 0)
    if view != "side":
        front_arm(c, w, arm)
    # Стойка сужается кверху; левый и правый край отступают на разной высоте
    def left_at(y):
        return cx - 6 - sum(y >= k for k in (118 + up, 262 + up, 430 + up))

    def right_at(y):
        return cx + 5 + sum(y >= k for k in (74 + up, 206 + up, 368 + up))

    for y in range(top, foot + 1):
        a, b = left_at(y), right_at(y)
        c.rect(a, y, b, y, POST)
        for x, tone in ((a, POST_LINE), (a + 1, POST_LOW), (b - 1, POST_LOW), (b, POST_LINE)):
            c.dot(x, y, tone)
    c.rect(cx - 6, top, cx + 5, top, POST_LINE)
    c.rect(cx - 5, top + 1, cx + 4, top + 9, POST_TOP)
    c.rect(cx - 5, top + 10, cx + 4, top + 10, POST_EDGE)
    # Потёки от траверсы и пара сколов на рёбрах
    for x, start, size in ((cx - 3, arm + 13, 34), (cx - 2, arm + 13, 12), (cx + 1, arm + 13, 20)):
        c.rect(x, start, x, start + size, POST_LOW)
    for x, y, size in ((left_at(318 + up) + 1, 318 + up, 5), (right_at(152 + up) - 1, 152 + up, 4)):
        c.rect(x, y, x, y + size, POST_LINE)
    # Траверса проходит перед стойкой, стянута с ней двумя шпильками
    if view != "side":
        c.rect(cx - 7, arm, cx + 6, arm + 9, ARM_LINE)
        c.rect(cx - 7, arm + 1, cx + 6, arm + 4, ARM)
        c.rect(cx - 7, arm + 1, cx + 6, arm + 1, ARM_HI)
        c.rect(cx - 7, arm + 5, cx + 6, arm + 8, ARM_LOW)
        for x in (cx - 10, cx + 8):
            c.rect(x, arm + 3, x + 2, arm + 6, ARM_LINE)
            c.rect(x, arm + 3, x + 1, arm + 5, "8a8f9c")
        c.rect(cx - 5, arm + 10, cx + 4, arm + 12, POST_LOW)
        # Шайбы под штырями и концы резьбы под полкой
        for x in (10, w - 10):
            c.rect(x - 3, arm, x + 2, arm, ARM_HI)
            c.rect(x - 1, arm + 10, x, arm + 11, ARM_LINE)
    if view != "front":
        side_arm(c, cx, top + 13)
    porcelain(c, cx, top + 6)
    # Ржавый прут заземления: от траверсы в землю, прижат скобами
    for y in [*(range(top + 23, arm) if view == "corner" else ()), *range(arm + 10, foot)]:
        x = right_at(y) - 4
        c.dot(x, y, "6b4c3c")
        c.dot(x + 1, y, POST_LOW)
    for y in (112 + up + (28 if view == "corner" else 0), 236 + up, 330 + up, 474 + up):
        c.rect(right_at(y) - 6, y, right_at(y) - 2, y + 2, ARM_LINE)
        c.rect(right_at(y) - 5, y + 1, right_at(y) - 3, y + 1, "8a8f9c")
    if view == "corner":
        c.rect(cx - 3, top + 23, cx - 3, top + 40, POST_LOW)
        # Шлейфы висят с запасом, привязаны под головками и не касаются ни железа, ни юбок
        jumper(c, [(31, 14), (28, 14), (26, 17), (25, 23), (24, 36), (22, 54), (20, 72), (18, 86), (16, 97), (14, 103), (12, 104)])
        jumper(c, [(38, 75), (41, 75), (43, 78), (47, 84), (52, 90), (58, 96), (64, 100), (70, 103), (75, 104), (79, 104)])
        for x, y in ((cx - 11, top + 34), (cx - 11, top - 28), (10, arm - 10), (w - 10, arm - 10)):
            c.rect(x - 3, y, x + 2, y, ARM_LINE)
    # Низ в земляных брызгах, стойка уходит в грунт
    for x in range(left_at(foot) + 1, right_at(foot)):
        c.rect(x, foot - (7, 7, 8, 8, 8, 10, 10, 9, 9, 7, 7, 7, 6, 6, 8, 8, 8, 8)[(x - cx + 9) % 18], x, foot, "66675f")
    c.rect(left_at(foot), foot, right_at(foot), foot, "4a4636")
    tuft(c, cx - 11, foot + 2, (2, 4, 6, 3))
    tuft(c, cx + 1, foot + 2, (3, 5, 3))
    tuft(c, cx + 8, foot + 1, (4, 2))
    # Знак и номер на высоте двух с половиной метров
    y0 = foot - 172
    for i in range(12):
        reach = min(6, (i + 2) // 2)
        c.rect(cx - reach, y0 + i, cx + reach - 1, y0 + i, SIGN_BLACK)
        if 1 < i < 11:
            c.rect(cx - reach + 1, y0 + i, cx + reach - 2, y0 + i, SIGN_YELLOW)
    for x, y in ((0, 4), (0, 5), (-1, 6), (0, 6), (-1, 7), (-1, 8)):
        c.dot(cx + x, y0 + y, SIGN_BLACK)
    c.framed(cx - 7, y0 + 16, cx + 7, y0 + 26, "b9b8b2", POST_LINE)
    digits, wide = text_mask({"front": "24", "side": "22", "corner": "44"}[view], 1)
    for i, j in digits:
        c.dot(cx - 5 + i, y0 + 18 + j, SIGN_BLACK)
    c.has_top = True
    c.save("pole_10kv" if view == "front" else f"pole_10kv_{view}")


# ---------- Опора 110 кВ ----------

FRONT_STEEL = "2f3438", "6a7074", "8a9093", "a6acae"
BACK_STEEL = "2f3438", "474d51", "5a6064", "687073"
RUSTY_STEEL = "2f3438", "5f4a40", "7a5f50", "8a6f5e"
GLASS_DISC = "26332f", "47605a", "64817a", "8fa8a0"


class Lattice:
    """Ферма из уголков. Точки в пространстве (x, высота, глубина), рисуется от дальних к ближним."""
    def __init__(self, c, cx, ground):
        self.c, self.cx, self.ground = c, cx, ground

    def spot(self, p):
        return self.cx + p[0], self.ground - p[1] - DEPTH * p[2]

    def bar(self, a, b, wide, steel):
        """Уголок: две плоские полки с жёсткой границей. У тонкого раскоса полка и тёмная кромка. Левые ноги светлой полкой наружу, правые внутрь."""
        (x0, y0), (x1, y1) = self.spot(a), self.spot(b)
        steep = abs(y1 - y0) >= abs(x1 - x0)
        if (y1 < y0) if steep else (x1 < x0):
            x0, y0, x1, y1 = x1, y1, x0, y0
        start, end = (y0, y1) if steep else (x0, x1)
        for k in range(math.floor(start), math.floor(end) + 1):
            t = min(1, max(0, (k + 0.5 - start) / max(1e-6, end - start)))
            across = math.floor((x0 + (x1 - x0) * t if steep else y0 + (y1 - y0) * t) - wide / 2 + 0.5)
            for i in range(wide):
                tone = steel[0] if i == wide - 1 or wide > 4 and i == 0 else steel[2] if i < wide * 0.6 else steel[1]
                self.c.dot(*((across + i, k) if steep else (k, across + i)), tone)

    def gusset(self, p, side, size, steel):
        """Косынка: лист от ноги внутрь грани, раскосы держатся на нём болтами. side — с какой стороны нога."""
        x, y = map(round, self.spot(p))
        for j in range(-size, size + 1):
            reach = size - max(0, abs(j) - size // 3)
            for i in range(reach + 1):
                is_edge = i == reach or j == size
                self.c.dot(x - side * i, y + j, steel[1] if is_edge else steel[2])
        for i, j in ((3, -2), (3, 2)) if size > 5 else ((2, 0),):
            self.c.dot(x - side * i, y + j, steel[0])


def insulators(c, x, y, count):
    """Гирлянда стеклянных тарелок по 25 см от траверсы вниз, под ней зажим для провода. Верх тарелки виден эллипсом."""
    end = y + 5 + count * 8
    c.rect(x - 1, y, x, end + 5, FRONT_STEEL[0])
    for i in reversed(range(count)):
        top = y + 4 + i * 8
        for j, (half, tone) in enumerate(((5, 0), (7, 3), (8, 3), (8, 2), (7, 1), (5, 0))):
            c.rect(x - half, top + 2 + j, x + half - 1, top + 2 + j, GLASS_DISC[tone])
            if tone:
                c.dot(x - half, top + 2 + j, GLASS_DISC[0])
                c.dot(x + half - 1, top + 2 + j, GLASS_DISC[0])
                c.rect(x + half - 4, top + 2 + j, x + half - 2, top + 2 + j, GLASS_DISC[max(1, tone - 1)])
        # Чугунная шапка сидит в середине тарелки
        c.rect(x - 2, top, x + 1, top + 4, FRONT_STEEL[0])
        c.rect(x - 1, top, x, top + 3, FRONT_STEEL[1])
    c.rect(x - 6, end + 5, x + 5, end + 9, FRONT_STEEL[0], 1)
    c.rect(x - 5, end + 6, x + 4, end + 6, FRONT_STEEL[2])


def footing(c, x, y, chip, streak, blades):
    """Бетонный подножник 36 × 36 см, выступает из земли на 12 см. x, y — середина верха, chip — какой угол сколот."""
    c.rect(x - 9, y + 4, x + 17, y + 19, SHADOW, 3)
    c.framed(x - 12, y - 10, x + 11, y + 17, PLINTH[2], PLINTH[0])
    c.rect(x - 11, y - 9, x + 10, y + 9, PLINTH[4])
    c.rect(x - 11, y + 9, x + 10, y + 9, PLINTH[5])
    c.rect(x - 11, y + 15, x + 10, y + 17, "5f5b54")
    corner = x - 11 if chip < 0 else x + 7
    c.rect(corner, y + 8, corner + 3, y + 10, PLINTH[2])
    # Потёк от башмака, трава поверх нижнего края
    c.rect(x + streak, y + 5, x + streak + 1, y + 12, "7a6353")
    for at, tall in blades:
        tuft(c, x + at, y + 18, tall)


def shoe(c, x, y, steel):
    """Башмак: стальная плита под ногой, по углам гайки анкеров."""
    c.rect(x - 8, y - 5, x + 7, y + 5, PLINTH[2])
    c.rect(x - 8, y - 6, x + 7, y + 3, steel[1])
    c.rect(x - 8, y + 3, x + 7, y + 4, steel[0])
    for i in (-7, 5):
        for j in (-5, 1):
            c.rect(x + i, y + j, x + i + 1, y + j + 1, steel[0])
            c.dot(x + i, y + j, steel[3])


# Узлы ствола по высоте и половина ширины; траверсы: высота, вылет
SPLAY = (0, 150, 282, 396, 494, 576, 644)
SHAFT = tuple(644 + i * 49 for i in range(1, 7))
ARMS = (644, 132), (791, 214), (938, 132)
PEAK = 1022


def tower_110():
    """Двухцепная решётчатая опора «бочка»: ствол, три пары траверс, средняя самая длинная, на макушке тросостойка."""
    w, h, cx, ground = 460, 1140, 230, 1120
    c = Canvas(w, h)
    t, middle = Lattice(c, cx, ground), 96

    def half(level):
        return 88 - (88 - 25) * level / SPLAY[-1] if level < SPLAY[-1] else 25

    def corner(side, level, face):
        return side * half(level), level, middle + face * half(level)

    levels = SPLAY + SHAFT
    apex = 0, PEAK, middle
    for side in (-1, 1):
        x, y = map(round, t.spot(corner(side, 0, 1)))
        footing(c, x, y, side, -4, ((-10, (3, 5, 2)),) if side < 0 else ((3, (2, 4, 3, 2)),))
        shoe(c, x, y, BACK_STEEL)

    def face(k, steel, leg, brace):
        for a, b in zip(levels, levels[1:]):
            t.bar(corner(-1, a, k), corner(1, b, k), brace, steel)
            # Один раскос меняли, он ржавый
            t.bar(corner(1, a, k), corner(-1, b, k), brace, RUSTY_STEEL if k < 0 and a == 282 else steel)
        for level in levels[1:]:
            if level <= 396 or level in [arm for arm, _ in ARMS]:
                t.bar(corner(-1, level, k), corner(1, level, k), brace, steel)
        for side in (-1, 1):
            t.bar(corner(side, 0, k), corner(side, SPLAY[-1], k), leg, steel)
            t.bar(corner(side, SPLAY[-1], k), corner(side, levels[-1], k), leg - 1, steel)
            t.bar(corner(side, levels[-1], k), apex, brace + 1, steel)
        # На макушке распорка там, где держатся тяги верхней траверсы
        crown = [(side * 11, PEAK - 38, middle + k * 11) for side in (-1, 1)]
        t.bar(corner(-1, levels[-1], k), crown[1], brace - 1, steel)
        t.bar(crown[0], crown[1], brace - 1, steel)

    def arm(level, reach, k, steel):
        for side in (-1, 1):
            tip = side * reach, level, middle
            root, high = corner(side, level, k), corner(side, level + 49, k)
            if level + 49 > levels[-1]:
                high = side * 11, PEAK - 38, middle + k * 11
            count = 3 if reach > 150 else 2
            low_at = [tuple(p + (q - p) * i / count for p, q in zip(root, tip)) for i in range(count + 1)]
            high_at = [tuple(p + (q - p) * i / count for p, q in zip(high, tip)) for i in range(count + 1)]
            for i in range(1, count):
                t.bar(low_at[i], high_at[i], 2, steel)
                t.bar(low_at[i], high_at[i - 1], 2, steel)
            t.bar(high, tip, 3, steel)
            t.bar(root, tip, 4, steel)

    face(1, BACK_STEEL, 5, 3)
    # Боковые грани: связи между дальними и ближними поясами
    for side in (-1, 1):
        for a, b in zip(levels[:6], levels[1:7]):
            t.bar(corner(side, a, -1), corner(side, b, 1), 2, BACK_STEEL)
    for level, reach in ARMS:
        # Низ траверсы: поперечины между дальним и ближним поясом
        for side in (-1, 1):
            count = 3 if reach > 150 else 2
            for i in range(1, count):
                x = side * (25 + (reach - 25) * i / count)
                near = 25 * (1 - i / count)
                t.bar((x, level, middle - near), (x, level, middle + near), 2, BACK_STEEL)
                back = 25 * (1 - (i - 1) / count)
                t.bar((x, level, middle - near), (side * (25 + (reach - 25) * (i - 1) / count), level, middle + back), 2, BACK_STEEL)
        arm(level, reach, 1, BACK_STEEL)
    for side in (-1, 1):
        x, y = map(round, t.spot(corner(side, 0, -1)))
        footing(c, x, y, -side, 3 * side, ((-12, (2, 5, 3)), (4, (4, 3))) if side < 0 else ((-5, (3, 2, 5, 3)), (8, (3, 4))))
        shoe(c, x, y, FRONT_STEEL)
    face(-1, FRONT_STEEL, 7, 4)
    for level, reach in ARMS:
        arm(level, reach, -1, FRONT_STEEL)
    for side in (-1, 1):
        for level in levels[1:]:
            t.gusset(corner(side, level, -1), side, 7 if level <= 396 else 5, RUSTY_STEEL if (side, level) in ((1, 150), (-1, 791)) else FRONT_STEEL)
        for level, reach in ARMS:
            x, y = map(round, t.spot((side * reach, level, middle)))
            c.rect(x - 4, y - 3, x + 3, y + 4, FRONT_STEEL[0], 1)
            c.rect(x - 3, y - 2, x + 2, y + 2, FRONT_STEEL[2])
            insulators(c, x, y + 5, 8)
    x, y = map(round, t.spot(apex))
    c.rect(x - 3, y - 3, x + 2, y + 4, FRONT_STEEL[0], 1)
    c.rect(x - 2, y - 2, x + 1, y + 2, FRONT_STEEL[2])
    # Скобы для подъёма на левой ноге, выше человеческого роста
    for level in range(176, 640, 22):
        x, y = map(round, t.spot(corner(-1, level, -1)))
        c.rect(x - 7, y, x - 4, y + 1, FRONT_STEEL[0])
        c.rect(x - 7, y, x - 5, y, FRONT_STEEL[2])
    # Знак и номер привязаны к распорке
    x, y = map(round, t.spot((0, 150, middle - half(150))))
    for left, wide in ((x - 24, 21), (x + 3, 21)):
        c.rect(left + 2, y - 4, left + 2, y + 3, FRONT_STEEL[0])
        c.rect(left + wide - 3, y - 4, left + wide - 3, y + 3, FRONT_STEEL[0])
    c.framed(x - 24, y + 2, x - 4, y + 21, SIGN_YELLOW, SIGN_BLACK)
    for i, row in enumerate(("....#", "...##", "..##.", ".##..", ".####", "...##", "..##.", ".##..", ".#...")):
        for j, k in enumerate(row):
            if k == "#":
                c.rect(x - 17 + j, y + 5 + i + i // 2, x - 16 + j, y + 6 + i + i // 2, SIGN_BLACK)
    c.framed(x + 3, y + 2, x + 23, y + 16, "b9b8b2", FRONT_STEEL[0])
    digits, wide = text_mask("42", 1)
    for i, j in digits:
        c.dot(x + 8 + i, y + 6 + j, SIGN_BLACK)
    c.has_top = True
    c.save("tower_110")


# ---------- Табличка ----------

def hydrant_sign():
    """Табличка пожарного гидранта 31 × 31 см на фасаде: белые буквы на красном, под ними метры вбок и вперёд."""
    c = Canvas(21, 21)
    c.rect(1, 2, 20, 20, SHADOW)
    c.rect(0, 0, 19, 19, "d0cdc4")
    c.rect(0, 19, 19, 19, "4a2320")
    c.rect(19, 1, 19, 19, "4a2320")
    c.rect(1, 1, 17, 17, "8a3a30")
    c.rect(1, 1, 17, 2, "95473b")
    letters, wide = text_mask("ПГ", 1)
    digits = {"8": "111 101 111 101 111", "1": "010 110 010 010 111", "2": "111 001 111 100 111"}
    for i, j in letters:
        c.dot(3 + i + (i > 5), 3 + j, "dedbd2")
    for x, digit in ((3, "8"), (9, "1"), (13, "2")):
        for j, row in enumerate(digits[digit].split()):
            for i, k in enumerate(row):
                if k == "1":
                    c.dot(x + i, 12 + j, "dedbd2")
    # Дюбели, от верхнего правого ржавый потёк
    for x, y in ((1, 1), (17, 1), (1, 17), (17, 17)):
        c.dot(x, y, "3a2a26")
    c.rect(17, 2, 17, 4, "6b3a28")
    c.save("hydrant_sign", flat="жестяной лист на стене")


THINGS = {"hatch": hatches, "gas": hatch_gas, "drain": drains, "kiosk": transformer_kiosk, "kiosk_cable": lambda: transformer_kiosk(True), "cabinet": gas_cabinet, "telecom": telecom_cabinet,
          "pole": pole_10kv, "pole_side": lambda: pole_10kv("side"), "pole_corner": lambda: pole_10kv("corner"), "tower": tower_110, "sign": hydrant_sign}

if __name__ == "__main__":
    draw.OUT = OUT
    if "--out" in sys.argv:
        at = sys.argv.index("--out")
        draw.OUT = sys.argv[at + 1]
        del sys.argv[at:at + 2]
    for thing in sys.argv[1:] or THINGS:
        THINGS[thing]()
