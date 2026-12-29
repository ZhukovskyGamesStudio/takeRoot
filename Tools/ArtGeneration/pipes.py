"""Рисует открытые трубы подвала и стояки канализации в квартирах одним листом. Запуск из корня: python Tools/ArtGeneration/pipes.py

На листе у каждого вида трубы свой блок: полосы вдоль стены, вглубь и вверх, колена, муфты, хомуты, проходы сквозь стены.
Раскладывает их Networks/Basements/PipeTiler.cs, места кусков на листе заданы в PipeSheet.cs: менять вместе.
Свет считается по нормали трубы, поэтому три направления различаются сами: вглубь видна светлая спина, вверх — тёмный бок."""
import math
import os
import guard  # не даёт писать поверх нарисованного
import numpy as np
from draw import Canvas
from courtyard import tones
from networks_indoor import IRON, gate_valve

OUT = "Assets/Sprites/Generated/Pipes"

# Блок одного вида: слева полосы вглубь и вверх, правее полоса вдоль стены, под ней клетки 24 на 24
BLOCK_W, BLOCK_H, COLUMNS = 256, 168, 4
STRIP, LONG, CELL = 24, 192, 24
CAMERA = np.array([0, -1, 1]) / math.sqrt(2)
LIGHT = np.array([-0.45, -0.38, 0.81])
X, Y, Z = np.eye(3)


class Kind:
    def __init__(self, name, d, base, bend, joint, ring=None, ribs=False):
        self.name, self.r, self.k, self.bend, self.joint, self.ring, self.ribs = name, d // 2, tones(base), bend, joint, ring, ribs


RED, BLUE = "9c4a40", "4a6f8c"
FOIL, STEEL, COLD, HOT = "8d9191", "83878a", "5c7688", "85776f"
BROWN, GREY, RUST, CREAM = "8f5a42", "868c91", "57504d", "a59c8d"
KINDS = [
    Kind("heat_supply", 12, FOIL, 11, "band", RED),
    Kind("heat_return", 12, FOIL, 11, "band", BLUE),
    Kind("supply_middle", 8, FOIL, 9, "band", RED),
    Kind("return_middle", 8, FOIL, 9, "band", BLUE),
    Kind("supply_thin", 6, STEEL, 7, "weld", RED),
    Kind("return_thin", 6, STEEL, 7, "weld", BLUE),
    Kind("cold", 8, COLD, 9, "weld"),
    Kind("cold_thin", 6, COLD, 7, "weld"),
    Kind("hot", 8, HOT, 9, "weld"),
    Kind("hot_thin", 6, HOT, 7, "weld"),
    Kind("sewer_big", 10, BROWN, 8, "socket"),
    Kind("sewer", 8, GREY, 7, "socket"),
    Kind("sewer_thin", 6, GREY, 6, "socket"),
    Kind("iron_big", 10, RUST, 8, "socket"),
    Kind("iron", 8, RUST, 7, "socket"),
    Kind("painted_iron", 8, CREAM, 7, "socket"),
    Kind("painted_thin", 6, CREAM, 6, "socket"),
    Kind("tray", 12, "8b8f90", 0, "tray"),
    Kind("cable", 4, "3a3b3f", 6, "none"),
    Kind("cable_grey", 4, "7b7e80", 6, "none", ribs=True),
]


class Part:
    """Холст со сдвинутым началом: каждая деталь рисуется от своей оси."""

    def __init__(self, c, ox, oy):
        self.c, self.ox, self.oy = c, ox, oy

    def dot(self, x, y, k):
        self.c.dot(x + self.ox, y + self.oy, k)

    def rect(self, x0, y0, x1, y1, k, cut=0):
        self.c.rect(x0 + self.ox, y0 + self.oy, x1 + self.ox, y1 + self.oy, k, cut)

    def clear(self, x, y):
        self.c.im.putpixel((x + self.ox, y + self.oy), (0, 0, 0, 0))

    def framed(self, x0, y0, x1, y1, fill, line, cut=0):
        self.c.framed(x0 + self.ox, y0 + self.oy, x1 + self.ox, y1 + self.oy, fill, line, cut)


def shade(p, x, y, k, across, out, along, r, shift=0):
    """Точка круглой трубы: across — отступ от оси в сторону out на экране, along — куда труба идёт в мире."""
    if abs(across) > r - 1:
        p.dot(x, y, k[0])
        return
    side = np.cross(CAMERA, along)
    side /= np.linalg.norm(side)
    if side[0] * out[0] + (side[1] + side[2]) * out[1] < 0:
        side = -side
    front = np.cross(side, along)
    front = front if front @ CAMERA > 0 else -front
    s = max(-1, min(1, across / r))
    lit = (side * s + front * math.sqrt(1 - s * s)) @ LIGHT + shift
    p.dot(x, y, k[5] if lit > 0.93 else k[4] if lit > 0.78 else k[3] if lit > 0.48 else k[2] if lit > 0.12 else k[1])


def run(p, k, r, axis, at, length, shift=0):
    """Прямой отрезок трубы или муфты: at — откуда вдоль оси, r — радиус."""
    for i in range(at, at + length):
        for j in range(-r, r):
            if axis is X:
                shade(p, i, j, k, -(j + 0.5), (0, 1), X, r, shift)
            else:
                shade(p, j, i, k, j + 0.5, (1, 0), axis, r, shift)


def edge(p, r, axis, at, tone):
    """Поперечная черта: стык, край муфты."""
    p.rect(*((at, -r, at, r - 1) if axis is X else (-r, at, r - 1, at)), tone)


def sleeve(p, k, r, axis, at, length, shift=0):
    """Надетое на трубу кольцо с обводкой по краям."""
    run(p, k, r, axis, at, length, shift)
    edge(p, r, axis, at, k[0])
    edge(p, r, axis, at + length - 1, k[0])


def straight(p, kind, axis, length):
    k, r = kind.k, kind.r
    if kind.joint == "tray":
        tray(p, axis, length)
        return
    run(p, k, r, axis, 0, length)
    if kind.joint == "band":
        # Утеплитель из рулонов в фольге: нахлёсты прижаты лентой, стыки не через равные промежутки
        for at in (37, 91, 139) if length > BLOCK_H else (30, 82, 133):
            edge(p, r, axis, at, k[1])
            run(p, k, r, axis, at + 1, 1, 0.3)
    if kind.ribs:
        for i in range(1, length, 3):
            run(p, k, r, axis, i, 1, -0.45)


def direction(sx, sy, axis):
    """Шаг в мире, который на экране идёт в (sx, sy), y вниз."""
    return np.array((sx, 0, 0) if axis is X else (0, -sy, 0) if axis is Y else (0, 0, -sy), float)


def curve(p, kind, right, down, axis):
    """Колено от лежащей ноги вправо или влево к отвесной вверх или вниз."""
    k, r, bend = kind.k, kind.r, kind.bend
    cx, cy = right * bend, down * bend
    level, upright = direction(right, 0, X), direction(0, down, axis)
    for y in range(-12, 12):
        for x in range(-12, 12):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            far = math.hypot(dx, dy)
            if dx * right > 0 or dy * down > 0 or far < 0.1 or abs(far - bend) > r + 0.05:
                continue
            # Ноль там, где дуга встречает лежащую ногу
            t = math.atan2(-dx * right, -dy * down)
            along = -level * math.cos(t) + upright * math.sin(t)
            # Один мягкий шов утеплителя: от двух тёмных колено читалось каменной аркой
            shift = -0.18 if kind.joint == "band" and abs(t - math.pi / 4) * far < 0.55 else 0
            shift = -0.45 if kind.ribs and int(t * bend + 9) % 3 == 1 else shift
            shade(p, x, y, k, far - bend, (dx / far, -dy / far), along / np.linalg.norm(along), r, shift)


def upright_turn(p, kind, is_deep_below):
    """Поворот из глубины вверх: на экране труба идёт прямо, меняется только свет."""
    bend = max(kind.bend, 6)
    top, low = (Z, Y) if is_deep_below else (Y, Z)
    for i in range(-bend, bend):
        t = (i + 0.5 + bend) / (2 * bend) * math.pi / 2
        shift = -0.45 if kind.ribs and i % 3 == 1 else 0
        for j in range(-kind.r, kind.r):
            shade(p, j, i, kind.k, j + 0.5, (1, 0), top * math.cos(t) + low * math.sin(t), kind.r, shift)


def cap(p, kind, is_top):
    """Обе ноги уходят в одну сторону: видна только круглая спина колена."""
    r, k = kind.r, kind.k
    for i in range(-r, r):
        for j in range(-r, r):
            x, y = j + 0.5, min(0, i + 0.5) if is_top else max(0, i + 0.5)
            far = math.hypot(x, y)
            if far <= r + 0.05:
                lit = 0.95 - abs(x + 1) / r * 0.6 - (0 if is_top else 0.3)
                p.dot(j, i, k[0] if far > r - 1 else k[5] if lit > 0.85 else k[4] if lit > 0.65 else k[3] if lit > 0.4 else k[2])


def joint(p, kind, axis):
    """Стык: раструб, сварной шов или лента утеплителя."""
    k, r = kind.k, kind.r
    if kind.joint == "socket":
        sleeve(p, k, r + 1, axis, -4, 8)
        edge(p, r, axis, 1, k[1])
    elif kind.joint == "band":
        sleeve(p, k, r + 1, axis, -2, 4, 0.15)
    elif kind.joint == "weld":
        run(p, k, r + 1, axis, -1, 2, -0.1)


CLAMP = tones("5d6165")


def clamp(p, kind, axis):
    """Стальной хомут, у трубы на стене сверху и снизу или с боков ушки с болтами."""
    r = kind.r
    if kind.joint == "tray":
        return
    is_wide = r > 2
    run(p, CLAMP, r + is_wide, axis, -1, 3 if is_wide else 2, 0.15)
    # Без тёмной кромки на серой трубе хомут читается тенью
    edge(p, r + is_wide, axis, 1 if is_wide else 0, CLAMP[0])
    if axis is not Y and is_wide:
        for a in (-r - 3, r + 1):
            p.rect(*((-1, a, 1, a + 2) if axis is X else (a, -1, a + 2, 1)), CLAMP[0])
            p.dot(*((0, a + 1) if axis is X else (a + 1, 0)), CLAMP[5])


def tee(p, kind, axis):
    """Тройник: литой кусок чуть толще трубы. Контур только вдоль трубы, торцы темнее тела, иначе выходит коробка в рамке."""
    k, r = kind.k, kind.r + 1
    if kind.joint not in ("socket", "weld", "band"):
        return
    half = 9 if kind.joint == "socket" else 8
    run(p, k, r, axis, -half, half * 2)
    for at in (-half, half - 1):
        edge(p, r - 1, axis, at, k[1])
        for side in (-r, r - 1):
            p.clear(*((at, side) if axis is X else (side, at)))
    if kind.joint == "socket":
        edge(p, r - 1, axis, 3 - half, k[2])
        edge(p, r - 1, axis, half - 4, k[2])


def ring(p, kind, axis):
    """Цветная метка: подача красная, обратка синяя."""
    if kind.ring:
        run(p, tones(kind.ring), kind.r, axis, -2, 5)


def plug(p, kind, side):
    """Прочистка: на конце лежака заглушка с гранями под ключ."""
    sleeve(p, kind.k, kind.r + 1, X, -4, 8)
    x, r = 3 if side > 0 else -6, kind.r
    p.framed(x, -r + 1, x + 2, r - 2, IRON[3], IRON[0])
    p.rect(x + 1, 0, x + 1, r - 3, IRON[2])


def cleanout(p, kind):
    """Ревизия на стояке: выпуклая крышка со срезанными углами, прижатая двумя болтами."""
    k, r = kind.k, kind.r
    sleeve(p, k, r + 1, Z, -11, 22)
    p.framed(-r + 1, -5, r - 2, 5, k[4], k[1], 1)
    p.rect(-r + 2, 5, r - 3, 5, k[0])
    p.rect(r - 2, -4, r - 2, 4, k[0])
    p.rect(-r + 2, -4, r - 3, -4, k[5])
    p.rect(r - 3, -3, r - 3, 4, k[2])
    for y in (-7, 6):
        p.rect(-1, y, 0, y, k[5])
        p.rect(-1, y + 1, 0, y + 1, k[0])


def wall_hole(p, kind):
    """Труба уходит вглубь сквозь стену: стальная гильза ровным кольцом, внутри темно."""
    r = kind.r
    for y in range(-r - 3, r + 3):
        for x in range(-r - 3, r + 3):
            far = math.hypot(x + 0.5, y + 0.5)
            if far <= r + 0.05:
                # Круглая спина трубы: ровный срез посреди дыры читался обрезком
                lit = 0.95 - abs(x + 1.5) / r * 0.6
                tone = kind.k[0] if far > r - 1 else kind.k[5] if lit > 0.85 else kind.k[4] if lit > 0.65 else kind.k[3]
                p.dot(x, y, tone if y < 0 else "242325")
            elif far <= r + 3.05:
                p.dot(x, y, CLAMP[0] if far > r + 2.05 else CLAMP[5 if x + y < -r else 3 if x + y < r else 2])


def side_hole(p, kind, side):
    """То же в боковой стене: гильза торчит из неё ребром."""
    sleeve(p, CLAMP, kind.r + 2, X, -1 if side > 0 else -3, 4)


def ceiling_hole(p, kind):
    """Гильза под плитой: видно её ребро и пластину, прижатую к потолку. Без пластины конец читался обрубком."""
    p.framed(-kind.r - 5, -4, kind.r + 4, 0, CLAMP[3], CLAMP[0])
    p.rect(-kind.r - 4, -3, kind.r + 3, -3, CLAMP[5])
    sleeve(p, CLAMP, kind.r + 2, Z, 0, 6)


def front_hole(p, kind):
    """Труба уходит в ближнюю стену: видно только гильзу и край фланца."""
    sleeve(p, CLAMP, kind.r + 2, Y, -6, 6)
    p.framed(-kind.r - 4, 0, kind.r + 3, 3, CLAMP[2], CLAMP[0])


def cut_top(p, kind):
    """Срез стояка на высоте срезанной стены: лежащее кольцо с целым контуром, внутри темно."""
    r, k = kind.r, kind.k
    # У пяти пикселей овал с обычной высотой давал бугорок сверху и снизу
    b = 4.2 if r == 5 else r / 2 + 1

    def is_in(x, y):
        return math.hypot((x + 0.5) / r, (y + 0.5) / b) <= 1.02

    for y in range(-r, r):
        for x in range(-r, r):
            if is_in(x, y):
                is_edge = not all(is_in(x + a, y + d) for a, d in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                is_deep = math.hypot((x + 0.5) / max(r - 2, 1), (y + 0.5) / max(b - 2, 0.6)) <= 1 if r > 2 else True
                p.dot(x, y, k[0] if is_edge else "242325" if is_deep else k[4])


def floor_hole(p, kind):
    """Кольцо на полу, в которое уходит труба: видна передняя дуга, у самой трубы тёмная щель."""
    a, b = kind.r + 4, (kind.r + 4) / 2 + 0.5
    for y in range(-7, 9):
        for x in range(-12, 12):
            far = math.hypot((x + 0.5) / a, (y + 0.5) / b)
            if far > 1 or y < 0 and abs(x + 0.5) < kind.r:
                continue
            is_edge = math.hypot((abs(x + 0.5) + 1) / a, (y + 0.5) / b) > 1 or math.hypot((x + 0.5) / a, (abs(y + 0.5) + 1) / b) > 1
            is_gap = abs(x + 0.5) < kind.r + 1 and y < 1
            p.dot(x, y, CLAMP[0] if is_edge or is_gap else CLAMP[3] if x < 1 else CLAMP[2])


CABLES = "2b2c30", "3a3b3f", "24262b", "4a4d52"


def box(p):
    """Распаечная коробка на развилке кабеля: крышка на четырёх винтах."""
    k = tones("8b8f90")
    p.framed(-7, -7, 6, 6, k[3], k[0], 1)
    p.rect(-6, -6, 5, -6, k[5])
    p.rect(-6, 5, 5, 5, k[1])
    for x in (-5, 4):
        for y in (-4, 3):
            p.dot(x, y, k[1])


def floor_hole_far(p, kind):
    """Кольцо на полу за концом трубы, которая пришла от зрителя: видна дальняя дуга и тёмная щель."""
    # Дуга шире, чем у кольца спереди: её половину закрывает сама труба, и светлый верх должен остаться
    a, b = kind.r + 4, (kind.r + 4) / 2 + 2
    for y in range(-9, 8):
        for x in range(-12, 12):
            far = math.hypot((x + 0.5) / a, (y + 0.5) / b)
            if far > 1 or y >= 0 and abs(x + 0.5) < kind.r:
                continue
            is_edge = math.hypot((abs(x + 0.5) + 1) / a, (y + 0.5) / b) > 1 or math.hypot((x + 0.5) / a, (abs(y + 0.5) + 1) / b) > 1
            is_gap = abs(x + 0.5) < kind.r + 1 and y >= -2
            p.dot(x, y, CLAMP[0] if is_edge or is_gap else CLAMP[4] if x < 1 else CLAMP[3])


def tray(p, axis, length):
    """Лоток: жесть с прорезями, над бортом видны кабели. Вглубь видно его сверху, вверх — кабели на перекладинах."""
    k = tones("8b8f90")
    level = CABLES[0], CABLES[3], CABLES[1], CABLES[2], k[0], k[5], k[3], k[3], k[3], k[3], k[2], k[0]
    deep = k[0], k[4], k[0], CABLES[1], CABLES[0], CABLES[3], CABLES[1], CABLES[0], CABLES[1], k[0], k[4], k[0]
    for i in range(length):
        for j in range(12):
            if axis is X:
                tone = k[1] if i % 16 in range(4, 12) and j in (7, 8) else level[j]
            elif axis is Y:
                tone = deep[j]
            else:
                is_rung = i % 24 in (10, 11, 12) and 2 < j < 9
                tone = (k[4], k[3], k[1])[i % 24 - 10] if is_rung else deep[j] if j != 10 else k[2]
            p.dot(i if axis is X else j - 6, j - 6 if axis is X else i, tone)


def tray_end(p, side):
    """Торец лотка: борт загнут, кабели уходят в отвод. side — где кончается лоток."""
    k = tones("8b8f90")
    x = 0 if side < 0 else -1
    p.rect(x, -1, x, 5, k[0])
    p.rect(x - side, -1, x - side, 4, k[4])


def block(c, index, kind):
    x0, y0 = index % COLUMNS * BLOCK_W, index // COLUMNS * BLOCK_H
    straight(Part(c, x0 + STRIP // 2, y0), kind, Y, BLOCK_H)
    straight(Part(c, x0 + STRIP + STRIP // 2, y0), kind, Z, BLOCK_H)
    straight(Part(c, x0 + 2 * STRIP, y0 + STRIP // 2), kind, X, LONG)

    def cell(i):
        return Part(c, x0 + 2 * STRIP + i % 8 * CELL + CELL // 2, y0 + STRIP + i // 8 * CELL + CELL // 2)

    # Колена: вправо-вверх, влево-вверх, вправо-вниз, влево-вниз, сначала к стояку, потом вглубь
    if kind.joint == "tray":
        tray_end(cell(21), -1)
        tray_end(cell(22), 1)
    else:
        for i in range(8):
            curve(cell(i), kind, 1 if i % 2 == 0 else -1, -1 if i % 4 < 2 else 1, Z if i < 4 else Y)
        upright_turn(cell(8), kind, True)
        upright_turn(cell(9), kind, False)
        cap(cell(10), kind, True)
        cap(cell(11), kind, False)
    for i, axis in enumerate((X, Y, Z)):
        joint(cell(12 + i), kind, axis)
        clamp(cell(15 + i), kind, axis)
        tee(cell(18 + i), kind, axis)
        ring(cell(29 + i), kind, axis)
    if kind.joint == "socket":
        plug(cell(21), kind, -1)
        plug(cell(22), kind, 1)
        cleanout(cell(23), kind)
    wall_hole(cell(24), kind)
    ceiling_hole(cell(25), kind)
    floor_hole(cell(26), kind)
    side_hole(cell(27), kind, -1)
    side_hole(cell(28), kind, 1)
    cut_top(cell(32), kind)
    front_hole(cell(33), kind)
    if kind.joint not in ("socket", "tray"):
        box(cell(34))
    floor_hole_far(cell(35), kind)


def lever(p, axis):
    """Шаровой кран на тонкой трубе: латунный корпус с гайками, красная ручка вдоль трубы, то есть открыт."""
    brass, red = tones("a08a4e"), tones("a8473d")
    sleeve(p, brass, 5, axis, -5, 10)
    for at in (-7, 4):
        sleeve(p, brass, 4, axis, at, 3)
    if axis is X:
        p.rect(-1, -7, 0, -5, brass[0])
        p.framed(-2, -10, 8, -7, red[4], red[0])
        p.rect(-1, -9, 7, -9, red[5])
    else:
        p.framed(-2, -1, 0, 9, red[4], red[0])
        # Ручка сидит на оси под гайкой и бросает тень на корпус
        p.rect(1, 1, 1, 4, brass[1])
        p.rect(-3, -3, 1, -1, brass[0])
        p.rect(-1, -2, 0, -2, brass[5])


def common(c, y0):
    """Общее для всех труб: задвижка, краны, тень, стойка для хомутов, подвесы."""
    gate_valve(Part(c, 0, y0), 16, 32)
    # Фланец сплошной полосой: его светлый верх, отрезанный чертой, читался глазом
    for x in (9, 21):
        for top, low, tone in ((26, 27, 4), (28, 32, 3), (33, 35, 2), (36, 37, 1)):
            c.rect(x, y0 + top, x + 1, y0 + low, IRON[tone])
    lever(Part(c, 32 + 16, y0 + 32), X)
    lever(Part(c, 64 + 16, y0 + 24), Z)
    # Перфорированная стойка на стене
    k = tones("777b7d")
    c.rect(96, y0, 101, y0 + 167, k[0])
    c.rect(97, y0, 97, y0 + 167, k[4])
    c.rect(98, y0, 100, y0 + 167, k[3])
    for y in range(3, 168, 8):
        c.rect(98, y0 + y, 99, y0 + y + 3, k[1])
    # Резьбовая тяга подвеса
    c.rect(104, y0, 104, y0 + 167, CLAMP[4])
    c.rect(105, y0, 105, y0 + 167, CLAMP[1])
    # Полка подвеса под трубой, идущей вглубь
    c.framed(110, y0, 135, y0 + 4, CLAMP[3], CLAMP[0])
    c.rect(111, y0 + 1, 134, y0 + 1, CLAMP[5])
    # Пластина, которой тяга прикручена к потолку, и гайка под ней
    c.framed(110, y0 + 8, 117, y0 + 11, CLAMP[3], CLAMP[0])
    c.rect(112, y0 + 12, 115, y0 + 13, CLAMP[1])
    # Общая полка под пучком труб, от неё отрезают сколько нужно
    c.rect(144, y0 + 112, 144 + 191, y0 + 116, CLAMP[0])
    c.rect(144, y0 + 113, 144 + 191, y0 + 113, CLAMP[5])
    c.rect(144, y0 + 114, 144 + 191, y0 + 115, CLAMP[3])
    # Тень сплошным куском, от него отрезают сколько нужно
    c.rect(144, y0, 144 + 191, y0 + 47, (0, 0, 0, 0x41))


def main():
    rows = (len(KINDS) + COLUMNS - 1) // COLUMNS
    c = Canvas(BLOCK_W * COLUMNS, BLOCK_H * (rows + 1))
    for i, kind in enumerate(KINDS):
        block(c, i, kind)
    common(c, BLOCK_H * rows)
    os.makedirs(OUT, exist_ok=True)
    c.im.save(f"{OUT}/pipes.png")


if __name__ == "__main__":
    main()
