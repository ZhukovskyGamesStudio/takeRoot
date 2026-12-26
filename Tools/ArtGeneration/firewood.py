"""Поленница. Случайности нет: толщина, форма, место и отметины каждого полена заданы вручную.
Полено падает на уже уложенные и ложится там, где ниже, поэтому куча держится сама.

Поленья длиной 40 см лежат торцами к нам: спереди спилы, сверху кора. Верх — одна поверхность, как крышка ящика."""
import math
import draw
from draw import SHADOW, Canvas, top_px

LINE, DEEP, LOW, MID, TOP = "362617", "4a331f", "66472b", "7d5836", "90663e"
FACE, FACE_HI = "a37a4a", "b58a57"
GRASS, GRASS_LOW = "68832e", "587326"
LEFT, RIGHT, GROUND = 8, 88, 74
# Древесина и кольцо: старые спилы внизу темнее
TONES = {"light": (FACE, "8a6239"), "mid": ("986e41", MID), "old": (MID, LOW)}


class Log:
    """x — где кладут, полено само скатится в ближайшую ложбину. cuts — плоскости раскола: (направление в градусах, отступ от центра).
    flat — насколько круг сплюснут по высоте. ring — видимая дуга кольца: (радиус, от, до), углы от 0 вправо по часовой стрелке."""

    def __init__(self, x, size, tone="mid", cuts=(), flat=0, ring=None, crack=None):
        self.x, self.size, self.tone, self.cuts, self.flat, self.ring, self.crack = x, size, tone, cuts, flat, ring, crack
        # Нижний пиксель полена: маска отсчитывается от него вверх
        self.y = 0
        self.mask = {(i, j) for i in range(size) for j in range(size) if self.is_inside(*self.local(i, j))}
        low = max(j for _, j in self.mask)
        self.mask = {(i, j - low) for i, j in self.mask}
        self.low = low

    def local(self, i, j):
        return i + 0.5 - self.size / 2, j + 0.5 - self.size / 2

    def is_inside(self, dx, dy):
        r = self.size / 2
        is_round = math.hypot(dx, dy * r / (r - self.flat / 2)) <= r - 0.05
        return is_round and all(dx * math.cos(math.radians(a)) + dy * math.sin(math.radians(a)) <= at for a, at in self.cuts)

    def is_split(self, i, j):
        """Край — раскол, а не кора."""
        dx, dy = self.local(i, j + self.low)
        return any(dx * math.cos(math.radians(a)) + dy * math.sin(math.radians(a)) > at - 1.2 for a, at in self.cuts)


UP, DOWN, WEST, EAST = 270, 90, 180, 0
ROWS = (
    (Log(7, 15, "old", ring=(4, 120, 250)), Log(21, 17, cuts=((UP, 1.5),)), Log(37, 14), Log(50, 16, ring=(5, 200, 320)), Log(65, 11, "old"), Log(75, 14, crack=(-1, -1))),
    (Log(8, 11), Log(17, 13, ring=(3, 100, 260)), Log(29, 14, "old"), Log(42, 13, "light", ring=(3, 200, 330)), Log(54, 13), Log(66, 13, ring=(3, 80, 200)), Log(78, 10, "light")),
    (Log(8, 14, "light"), Log(22, 13, ring=(3, 110, 240)), Log(34, 13, "light"), Log(46, 16, "light", cuts=((UP, 1),)), Log(62, 12, "mid", ring=(3, 200, 320)), Log(74, 14, "light", crack=(1, -1))),
    (Log(8, 13, "light", ring=(3, 190, 310)), Log(20, 14, "light"), Log(33, 12), Log(44, 14, "light", ring=(4, 100, 230)), Log(57, 15, "light"), Log(71, 11), Log(80, 9, "light")),
)
# Верх последнего ряда: насколько дальний конец не достаёт до общего края, штрихи коры (x, y, длина) и сучок
BACKS = ((1, ((4, 5, 9),), None), (0, ((8, 13, 4),), None), (5, (), None), (1, (), (4, 8)), (0, ((9, 5, 6),), None), (6, (), None), (2, (), None))


def lay(log, wall):
    """Опускает полено на землю или на другие. Соседи делят один контур, поэтому заходят друг на друга на пиксель."""
    core = {(i, j) for i, j in log.mask if {(i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)} <= log.mask}
    best = None
    for x in sorted(range(log.x - 4, log.x + 5), key=lambda v: abs(v - log.x)):
        if x < LEFT - 1 or x + log.size > RIGHT + 1:
            continue
        y = 8
        while y < GROUND and not any((x + i, y + 1 + j) in wall for i, j in core):
            y += 1
        if best is None or y > best[1]:
            best = x, y
    log.x, log.y = best
    wall |= {(log.x + i, log.y + j) for i, j in log.mask}


def end(c, log):
    face, ring_tone = TONES[log.tone]
    near = ((1, 0), (-1, 0), (0, 1), (0, -1))
    edge = {p for p in log.mask if any((p[0] + a, p[1] + b) not in log.mask for a, b in near)}
    bark = {p for p in log.mask - edge if any((p[0] + a, p[1] + b) in edge for a, b in near) and not log.is_split(*p)}
    for i, j in log.mask:
        dx, dy = log.local(i, j + log.low)
        if (i, j) in edge:
            tone = LINE if dy > log.size * 0.3 else DEEP
        elif (i, j) in bark:
            tone = MID if dx + 2 * dy < 0 else LOW
        else:
            tone = face
            if log.ring:
                r, a, b = log.ring
                if abs(math.hypot(dx - 1, dy) - r) < 0.5 and a <= math.degrees(math.atan2(dy, dx - 1)) % 360 <= b:
                    tone = ring_tone
        c.dot(log.x + i, log.y + j, tone)
    if log.tone == "light" and not log.cuts:
        top = min(j for i, j in log.mask - edge - bark)
        row = sorted(i for i, j in log.mask - edge - bark if j == top)
        c.rect(log.x + row[0], log.y + top, log.x + row[-1], log.y + top, FACE_HI)
    if log.tone == "old":
        top = min(j for i, j in log.mask - edge - bark)
        row = sorted(i for i, j in log.mask - edge - bark if j == top)
        c.rect(log.x + row[0], log.y + top, log.x + row[-1], log.y + top, TOP)
    if log.crack:
        # Усушка: от коры к середине, у края шире
        a, b = log.crack
        x, y = log.x + log.size // 2, log.y - log.size // 2
        for n in range(1, log.size // 2 - 1):
            c.dot(x + a * n, y + b * ((n + 1) // 2), LOW if n < 3 else DEEP)
        c.dot(x + a * n, y + b * ((n + 1) // 2) - b, DEEP)


def top(c, row, length):
    """Верх кучи — одна светлая поверхность: поленья разделяет тонкий шов, дальний край почти ровный."""
    back = min(g.y - g.size + 1 for g in row) - length
    for n, (log, (short, marks, knot)) in enumerate(zip(row, BACKS)):
        x0 = log.x
        x1 = row[n + 1].x - 1 if n + 1 < len(row) else log.x + log.size - 1
        y0, y1 = back + short, log.y - log.size // 2
        w = x1 - x0 + 1
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                i = x - x0
                if y == y0 and i in (0, w - 1):
                    continue
                if y == y0:
                    tone = LOW
                elif i == w - 1:
                    tone = DEEP
                elif i == 0 or i == w - 2:
                    tone = LOW if n == 0 or i else MID
                else:
                    # Граница тени идёт уступом: у каждого полена на своей высоте
                    tone = MID if i >= w - (5 if (y - y0) // 8 % 2 == n % 2 else 4) or y < y0 + 3 and i < 3 else TOP
                c.dot(x, y, tone)
        for i, j, size in marks:
            c.rect(x0 + i, y0 + j, x0 + i, y0 + j + size - 1, LOW)
            c.rect(x0 + i + 1, y0 + j + size - 1, x0 + i + 1, y0 + j + size, LOW)
        if knot:
            c.rect(x0 + knot[0], y0 + knot[1], x0 + knot[0] + 3, y0 + knot[1] + 2, LOW, 1)
            c.rect(x0 + knot[0] + 1, y0 + knot[1] + 1, x0 + knot[0] + 2, y0 + knot[1] + 1, DEEP)


def post(c, x, w, y0, crack):
    """Кол, вбитый в землю: сверху спил, от него трещина."""
    y1 = GROUND + 1
    for y in range(y0, y1 + 1):
        for i in range(w):
            if y == y0 and i in (0, w - 1):
                continue
            is_cut = y0 < y < y0 + 4 and 0 < i < w - 1 and not (y == y0 + 3 and i in (1, w - 2))
            c.dot(x + i, y, FACE if is_cut else LOW if y == y0 else DEEP if i in (0, w - 1) or y == y1 else LOW if i >= w - 3 or y < y0 + 5 else MID)
    c.rect(x + crack, y0 + 5, x + crack, y0 + 9, DEEP)
    c.rect(x + crack + 1, y0 + 10, x + crack + 1, y0 + 13, LOW)


def tuft(c, x, y, blades):
    for i, height in blades:
        c.rect(x + i, y - height + 1, x + i, y, GRASS if i % 2 else GRASS_LOW)


def stick(c, x, y):
    """Тонкий сук торцом к нам, засунут в дыру у кола."""
    c.rect(x, y, x + 6, y + 6, DEEP, 2)
    c.rect(x + 1, y + 1, x + 5, y + 5, MID, 1)
    c.rect(x + 2, y + 1, x + 4, y + 1, TOP)


def woodpile():
    c = Canvas(96, GROUND + 6)
    for x0, x1, y0, y1 in ((94, 95, GROUND - 22, GROUND - 1), (0, 95, GROUND, GROUND + 1), (2, 93, GROUND + 2, GROUND + 2), (6, 74, GROUND + 3, GROUND + 3), (18, 52, GROUND + 4, GROUND + 4)):
        c.rect(x0, y0, x1, y1, SHADOW)
    wall = set()
    for row in ROWS:
        for log in row:
            lay(log, wall)
    # Между спилами темно, но не ниже самих поленьев
    for x in range(LEFT, RIGHT):
        ys = [y for i, y in wall if i == x]
        if ys:
            c.rect(x, min(ys), x, max(ys), LINE)
    top(c, ROWS[-1], top_px(40))
    for row in ROWS:
        for log in row:
            end(c, log)
    stick(c, 81, 55)
    post(c, 1, 7, 27, 3)
    post(c, 88, 6, 32, 2)
    tuft(c, 0, GROUND + 2, ((0, 3), (1, 5), (3, 3)))
    tuft(c, 33, GROUND + 1, ((0, 3), (1, 6), (2, 4), (4, 3)))
    tuft(c, 72, GROUND + 1, ((0, 4), (2, 5), (3, 2)))
    c.has_top = True
    c.save("woodpile")


if __name__ == "__main__":
    draw.OUT = "Assets/Sprites/Outdoors/Yard"
    woodpile()
