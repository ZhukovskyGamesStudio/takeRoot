"""Рубероид на гаражах, сараях, будках и магазине: полотнища внахлёст, швы местами промазаны битумом, край загнут на торец плиты.
Запуск из корня: python Tools/ArtGeneration/felt.py

Листы режет FeltRoofs, раскладка та же. Слева полотнища: шесть по две клетки высотой и 32 длиной, внизу второй клетки шов. Ниже запасная строка, под ней пустая,
передний край (перегиб, рейка, торец плиты) и дальняя кромка. Справа через запасной столбец стоячие полоски: левая кромка, правая и бортик между соседними гаражами.
Запасные продолжают рисунок: по пустому соседу снег решил бы, что здесь край крыши.
Края лежат поверх полотнищ отдельно, поэтому пятно или шов у края не обрываются.
Полотнище на крыше начинается с любого столбца: одно и то же место встречается через шестнадцать метров.
Масштаб крыши — клетки, 64 пикселя на метр, рулон шириной метр."""
import math
import os
import random
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image
import snow_marks as snow
from yard import CELL, ROOFS, shade
from draw import color

LENGTH, STRIPS = 32, 6
# Клетки листа: строки краёв, столбец полосок и место каждой полоски в пикселях
FRONT_ROW, BACK_ROW, ROWS = 2 * STRIPS + 2, 2 * STRIPS + 3, 2 * STRIPS + 4
BARS, COLUMNS = LENGTH + 1, LENGTH + 2
LEFT_BAR, RIGHT_BAR, JOINT_BAR, EDGE, JOINT = 0, 4, 8, 3, 16
FASCIA = 13
ROLL = 2 * CELL
W = LENGTH * CELL
LINE = "2b2a2b"


def wave(rnd, length, low, high, step=(5, 19)):
    """Кривизна края отрезками. Конец сходится с началом: полотнище идёт по кругу."""
    out, at = [], rnd.randint(low, high)
    first = at
    while len(out) < length:
        out += [at] * rnd.randint(*step)
        at = max(low, min(high, at + rnd.choice((-1, 1))))
    out = out[:length]
    for i in range(abs(out[-1] - first)):
        for j in range(4):
            out[-1 - i * 4 - j] = first + int(math.copysign(i, out[-1] - first))
    return out


def mix(a, b, share):
    return tuple(round(p * share + q * (1 - share)) for p, q in zip(color(a), color(b)))


class Sheet:
    def __init__(self, name, base, tar, tones, grit=0, gravel=None, moss=None, dust=None, fade=(0.955, 1.045)):
        self.name, self.base, self.tar, self.tones = name, base, tar, tones
        self.grit, self.gravel, self.moss, self.dust = grit, gravel, moss, dust
        self.fade = fade
        self.rnd = random.Random("felt " + name)
        self.px = np.zeros((ROWS * CELL, COLUMNS * CELL, 4), np.uint8)

    def dot(self, im, x, y, tone, k=1.0):
        if y < len(im):
            im[y, x % im.shape[1]] = color(shade(tone, k))

    def blot(self, im, tone, size, count, rag=0.35):
        """Пятно: пыль, сырость, выгоревшее. Кончается либо внутри полотна, либо у самого шва."""
        rnd = self.rnd
        for _ in range(count):
            cx, cy = rnd.randrange(W), rnd.randrange(ROLL)
            a, b = rnd.randint(*size), rnd.randint(size[0] // 3, size[1] // 3)
            phase = [rnd.uniform(0, 6.28) for _ in range(3)]
            for y in range(max(0, cy - b * 2), min(ROLL, cy + b * 2)):
                for x in range(cx - a * 2, cx + a * 2):
                    t = math.atan2((y - cy) / b, (x - cx) / a)
                    edge = 1 + rag * (0.6 * math.sin(2 * t + phase[0]) + 0.35 * math.sin(5 * t + phase[1]) + 0.12 * math.sin(11 * t + phase[2]))
                    if math.hypot((x - cx) / a, (y - cy) / b) < edge:
                        self.dot(im, x, y, tone)

    def strip(self, number):
        """Полотнище метр на шестнадцать. Сверху на него заходит шов соседа, снизу свой."""
        rnd = self.rnd
        tone = shade(self.base, self.tones[number % len(self.tones)])
        im = np.zeros((ROLL, W, 4), np.uint8)
        im[:] = color(tone)
        # Вода стоит у шва: там темнее, а посередине выгорело
        self.blot(im, shade(tone, self.fade[0]), (40, 90), 2)
        self.blot(im, shade(tone, self.fade[1]), (50, 120), 2 if self.fade[1] < 1.05 else number % 3)
        if self.dust:
            self.blot(im, self.dust, (26, 64), 2)
        for _ in range(self.grit):
            self.dot(im, rnd.randrange(W), rnd.randrange(ROLL), tone, rnd.choice((0.9, 1.1)))
        joints = [rnd.randrange(W)]
        joints.append(joints[0] + W // 2 + rnd.randint(-120, 120))
        for x in joints:
            self.end_joint(im, x, tone)
        self.seam(im, tone)
        if self.gravel:
            self.scatter(im)
        if self.moss:
            self.grow(im)
        return im

    def stone(self, im, x, y):
        tone = self.gravel[self.rnd.choice((1, 2, 2))]
        for dx in range(2):
            self.dot(im, x + dx, y, tone)
            self.dot(im, x + dx, y + 1, self.gravel[0], 0.8)

    def scatter(self, im):
        """Посыпка: у шва рваными кусками разной длины, на самом полотне редкими россыпями. Горкой она на крыше не лежит."""
        rnd = self.rnd
        for _ in range(rnd.randint(1, 2)):
            x0 = rnd.randrange(W)
            for _ in range(rnd.randint(2, 5)):
                a = rnd.randint(14, 48)
                x0 += a + rnd.randint(5, 22)
                # Под отставшим краем крошке не удержаться
                if any(self.high[x % W] > 2 for x in range(x0 - 2, x0 + a + 2)):
                    continue
                top = wave(rnd, a, 2, 8, (1, 4))
                low = wave(rnd, a, 0, 2, (3, 8))
                for x in range(a):
                    layer = min(top[x], 1 + x, a - x)
                    for y in range(low[x] - 2, layer if layer > 2 else 0):
                        self.dot(im, x0 + x, ROLL - 3 - y, self.gravel[0])
                for _ in range(a // 3):
                    x = rnd.randrange(a)
                    self.stone(im, x0 + x, ROLL - 5 - rnd.randrange(top[x] + 3))
        for _ in range(rnd.randint(1, 2)):
            cx, cy, a, b = rnd.randrange(W), rnd.randint(14, 42), rnd.randint(20, 46), rnd.randint(5, 9)
            for _ in range(rnd.randint(9, 18)):
                self.stone(im, cx + round(rnd.gauss(0, 0.5) * a), max(2, min(ROLL - 9, cy + round(rnd.gauss(0, 0.5) * b))))

    def end_joint(self, im, x0, tone):
        """Конец рулона: шов поперёк, слабее длинного. У каждого третьего уголок отстал и промазан клином."""
        bend = wave(self.rnd, ROLL, -1, 1, (12, 30))
        wedge = self.rnd.randint(9, 15) if self.rnd.random() < 0.34 else 0
        for y in range(ROLL):
            self.dot(im, x0 + bend[y] - 1, y, tone, 1.08)
            for x in range(1 + max(0, math.ceil(2 * (1 - (ROLL - 4 - y) / wedge))) if wedge else 1):
                self.dot(im, x0 + bend[y] + x, y, mix(self.tar, tone, 0.7))

    def seam(self, im, tone):
        """Длинный шов: край верхнего полотна и тень под ним. Где текло, промазано битумом шире."""
        rnd = self.rnd
        high = wave(rnd, W, 1, 2, (20, 70))
        for _ in range(3):
            # Край отстал длинной пологой волной
            a, b, most = rnd.choice(((14, 38, 5), (26, 34, 4), (30, 80, 5), (20, 62, 6), (18, 24, 3)))
            x0 = rnd.randrange(W)
            if rnd.random() < 0.5:
                a, b = b, a
            for i in range(-a, b + 1):
                x = (x0 + i) % W
                high[x] = max(high[x], round(1 + (most - 1) * (1 - abs(i) / (a if i < 0 else b)) ** 0.6))
        self.high = high
        for x in range(W):
            line = ROLL - 3
            self.dot(im, x, line - high[x], tone, 1.14)
            if high[x] > 2:
                self.dot(im, x, line - high[x] - 1, tone, 1.14)
            for y in range(line - high[x] + 1, line + 1):
                self.dot(im, x, y, self.tar, 1.22 if high[x] > 4 and y == line - high[x] + 2 else 1)
            self.dot(im, x, line + 1, tone, 0.8)
            self.dot(im, x, line + 2, tone, 0.9)

    def grow(self, im):
        """Мох плоскими подушками лежит на шве и чуть заходит за него. Свет крапом сверху, снизу узкая тень."""
        rnd = self.rnd
        for _ in range(rnd.randint(3, 6)):
            x0 = rnd.randrange(W)
            for _ in range(rnd.randint(1, 4)):
                a = rnd.randint(6, 14)
                b = rnd.randint(2, max(2, a // 3))
                x0 += a + rnd.randint(-2, 5)
                cy = ROLL - 1 - b + rnd.randint(-2, 1)
                phase = [rnd.uniform(0, 6.28) for _ in range(3)]
                inside = set()
                for y in range(-b - 2, b + 3):
                    for x in range(-a - 3, a + 4):
                        turn = math.atan2(y / b, x / a)
                        edge = 1 + 0.16 * math.sin(3 * turn + phase[0]) + 0.13 * math.sin(5 * turn + phase[1]) + 0.1 * math.sin(8 * turn + phase[2])
                        if math.hypot(x / a, y / b) < edge and cy + y < ROLL:
                            inside.add((x, y))
                for x, y in inside:
                    self.dot(im, x0 + x, cy + y, self.moss, 0.72 if (x, y + 1) not in inside else 1.22 if y < 0 and rnd.random() < 0.3 else 1)
                x0 += a
                if rnd.random() < 0.5:
                    self.dot(im, x0 + rnd.randint(-a, 6), cy - b - rnd.randint(2, 5), self.moss)

    def paste(self, im, column, row):
        h, w = im.shape[:2]
        self.px[row * CELL:row * CELL + h, column * CELL:column * CELL + w] = im

    def back(self):
        """Дальняя кромка: полотно загнуто назад."""
        im = np.zeros((CELL, W, 4), np.uint8)
        im[0], im[1], im[2] = color(LINE), color(shade(self.base, 1.22)), color(shade(self.base, 1.12))
        return im

    def front(self):
        """Передний край: полотно перегнуто через торец плиты, прижато рейкой, по бокам надорвано, ниже голый бетон."""
        rnd = self.rnd
        im = np.zeros((CELL, W, 4), np.uint8)
        flap = wave(rnd, W, 6, 7, (40, 90))
        for _ in range(4):
            # Надорвано до самой рейки
            x0, a = rnd.randrange(W), rnd.randint(4, 8)
            for i in range(a):
                flap[(x0 + i) % W] = 4 + (i in (0, a - 1))
        boards, k = [], 1
        while len(boards) < W:
            k = rnd.choice([v for v in (0.9, 1, 1.08) if v != k])
            boards += [k] * (rnd.randint(120, 190) - 1) + [0.55]
        nails = {(i * CELL + rnd.randint(6, 26)) for i in range(LENGTH)}
        for x in range(W):
            self.dot(im, x, 0, self.base, 1.12)
            self.dot(im, x, 1, self.base, 1.24)
            for y in range(FASCIA):
                self.dot(im, x, 2 + y, "77736c", 0.72 if y < flap[x] + 2 else 1)
            for y in range(flap[x]):
                self.dot(im, x, 2 + y, self.tar, 1.3 if y == 0 else 1.12)
            self.dot(im, x, 4, "9a958b" if x in nails else "6d5c47", 1 if x in nails else boards[x])
            self.dot(im, x, 5, "55483a", boards[x])
            self.dot(im, x, 1 + FASCIA, "35322f")
        return im

    def bars(self):
        """Стоячие полоски: боковые кромки и бортик. Левая кромка на свету, правая в тени."""
        im = np.zeros((2 * STRIPS * CELL, CELL, 4), np.uint8)
        im[:, LEFT_BAR], im[:, LEFT_BAR + 1], im[:, LEFT_BAR + 2] = color(LINE), color(shade(self.base, 1.24)), color(shade(self.base, 1.12))
        im[:, RIGHT_BAR], im[:, RIGHT_BAR + 1], im[:, RIGHT_BAR + 2] = color(shade(self.base, 0.9)), color(shade(self.base, 0.78)), color(LINE)
        # Стена между соседями чуть выше крыши: бортик обёрнут тем же полотном, свет слева, тень вправо
        for x, k in enumerate((0.7, 1.3, 1.16, 1.12, 1.12, 1.12, 1.06, 0.84, 0.5)):
            im[:, JOINT_BAR + 3 + x] = color(shade(self.base, k))[:3] + (snow.CREST if x < 8 else snow.UNDER,)
        for _ in range(2):
            # Полотно на бортике кончилось, край отстал
            y = self.rnd.randrange(40, len(im) - 40)
            im[y, JOINT_BAR + 4:JOINT_BAR + 11] = color(shade(self.base, 0.66))[:3] + (snow.CREST,)
            im[y + 1:y + 3, JOINT_BAR + 8:JOINT_BAR + 10] = color(shade(self.base, 0.8))[:3] + (snow.CREST,)
        shadow = wave(self.rnd, len(im), 2, 3, (20, 50))
        for y in range(len(im)):
            im[y, JOINT_BAR + 12:JOINT_BAR + 12 + shadow[y]] = (0, 0, 0, 0x50)
        return im

    def draw(self):
        for i in range(STRIPS):
            strip = self.strip(i)
            self.paste(strip, 0, 2 * i)
            self.paste(strip[:, :CELL], LENGTH, 2 * i)
        self.paste(strip[:CELL], 0, 2 * STRIPS)
        self.paste(self.front(), 0, FRONT_ROW)
        self.paste(self.back(), 0, BACK_ROW)
        self.paste(self.bars(), BARS, 0)
        os.makedirs(f"{ROOFS}/felt", exist_ok=True)
        Image.fromarray(self.px).save(f"{ROOFS}/felt/felt_sheet_{self.name}.png")


def sheets():
    # Старый выгоревший, свежий чёрный, с посыпкой, замшелый
    Sheet("old", "66625e", "333132", (1, 0.96, 1.04, 0.98, 1.06, 0.93), grit=160, dust="716c64").draw()
    Sheet("black", "474747", "272728", (1, 1.06, 0.95, 1.1, 0.97, 1.03), grit=60, fade=(0.94, 1.065)).draw()
    Sheet("gravel", "6a6864", "353334", (1, 0.97, 1.03, 1, 0.95, 1.02), grit=80, gravel=("76726b", "948e83", "827e76")).draw()
    Sheet("mossy", "5c5c55", "31312f", (1, 1.05, 0.95, 1.02, 0.97, 1.04), grit=110, moss="46503c", dust="66645a").draw()


if __name__ == "__main__":
    sheets()
