"""Рубероид на гаражах, сараях, будках и магазине: полотнища внахлёст, швы промазаны битумом, край загнут на торец плиты.
Запуск из корня: python Tools/ArtGeneration/felt.py

Листы режет FeltRoofs, раскладка та же. Слева полотнища: шесть по две клетки высотой и 32 длиной, внизу второй клетки шов. Ниже запасная строка, под ней пустая,
передний край (перегиб, рейка, торец плиты) и дальняя кромка. Справа через запасной столбец стоячие полоски: левая кромка, правая и стык с соседним куском крыши.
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


class Sheet:
    def __init__(self, name, base, tar, tones, grit=0, gravel=None, moss=None, dust=None):
        self.name, self.base, self.tar, self.tones = name, base, tar, tones
        self.grit, self.gravel, self.moss, self.dust = grit, gravel, moss, dust
        self.rnd = random.Random("felt " + name)
        self.px = np.zeros((ROWS * CELL, COLUMNS * CELL, 4), np.uint8)

    def dot(self, im, x, y, tone, k=1.0):
        im[y, x % im.shape[1]] = color(shade(tone, k))

    def blot(self, im, tone, size, count, top=0, bottom=ROLL, rag=0.35):
        """Пятно с изрезанным краем: пыль, сырость, мох. Края круга сходятся."""
        rnd = self.rnd
        for _ in range(count):
            cx, cy = rnd.randrange(W), rnd.randint(top, bottom - 1)
            a, b = rnd.randint(*size), rnd.randint(size[0] // 3, size[1] // 3)
            phase = [rnd.uniform(0, 6.28) for _ in range(3)]
            for y in range(max(top, cy - b * 2), min(bottom, cy + b * 2)):
                for x in range(cx - a * 2, cx + a * 2):
                    t = math.atan2((y - cy) / b, (x - cx) / a)
                    edge = 1 + rag * (0.5 * math.sin(3 * t + phase[0]) + 0.3 * math.sin(7 * t + phase[1]) + 0.25 * math.sin(13 * t + phase[2]))
                    if math.hypot((x - cx) / a, (y - cy) / b) < edge:
                        self.dot(im, x, y, tone)

    def strip(self, number):
        """Полотнище метр на шестнадцать. Сверху на него заходит шов соседа, снизу свой."""
        rnd = self.rnd
        tone = shade(self.base, self.tones[number % len(self.tones)])
        im = np.zeros((ROLL, W, 4), np.uint8)
        im[:] = color(tone)
        # Вода стоит у шва: там темнее, а посередине выгорело
        self.blot(im, shade(tone, 0.955), (40, 90), 3, ROLL // 3)
        self.blot(im, shade(tone, 1.045), (50, 120), 2, 4, ROLL - 16)
        if self.dust:
            self.blot(im, self.dust, (26, 64), 2, ROLL // 2)
        for _ in range(self.grit):
            self.dot(im, rnd.randrange(W), rnd.randrange(ROLL), tone, rnd.choice((0.9, 1.1)))
        if self.gravel:
            self.scatter(im, tone)
        joints = [rnd.randrange(W)]
        joints.append(joints[0] + W // 2 + rnd.randint(-120, 120))
        for x in joints:
            self.end_joint(im, x, tone)
        self.seam(im, tone)
        if self.moss:
            self.grow(im)
        return im

    def scatter(self, im, tone):
        """Посыпка: галька втоплена в битум островами, по краям острова реже."""
        rnd = self.rnd
        for _ in range(7):
            cx, cy, a, b = rnd.randrange(W), rnd.randrange(8, ROLL - 12), rnd.randint(50, 110), rnd.randint(14, 30)
            for _ in range(a * b // 11):
                r, t = rnd.random() ** 0.6, rnd.uniform(0, 6.28)
                x, y = int(cx + a * r * math.cos(t)), int(cy + b * r * math.sin(t))
                if not 2 <= y < ROLL - 9:
                    continue
                k = rnd.choice(self.gravel)
                for dx in range(rnd.choice((2, 2, 3))):
                    self.dot(im, x + dx, y, k, 1.08)
                    self.dot(im, x + dx, y + 1, k, 0.78)

    def end_joint(self, im, x0, tone):
        """Конец рулона: шов поперёк, промазанный так же, как длинный."""
        left, right = wave(self.rnd, ROLL, -1, 1), wave(self.rnd, ROLL, 4, 7)
        for y in range(ROLL):
            self.dot(im, x0 + left[y] - 1, y, tone, 1.1)
            for x in range(left[y], right[y]):
                self.dot(im, x0 + x, y, self.tar, 1.22 if x == left[y] + 1 else 1)

    def seam(self, im, tone):
        """Длинный шов: край верхнего полотнища, под ним битум наплывами на нижнее."""
        rnd = self.rnd
        top, bottom = wave(rnd, W, 7, 9), wave(rnd, W, 1, 4, (4, 13))
        for _ in range(6):
            # Мазнули шире: один конец сходит на нет быстро, другой тянется
            x0, a, b, high = rnd.randrange(W), rnd.randint(6, 12), rnd.randint(18, 46), rnd.randint(10, 13)
            if rnd.random() < 0.5:
                a, b = b, a
            for i in range(-a, b + 1):
                x = (x0 + i) % W
                top[x] = max(top[x], round(8 + (high - 8) * (1 - abs(i) / (a if i < 0 else b)) ** 0.6))
        for x in range(W):
            a = ROLL - top[x]
            self.dot(im, x, a - 1, tone, 1.12)
            for y in range(a, ROLL - bottom[x] + 1):
                self.dot(im, x, y, self.tar, 1.25 if y == a + 1 else 1)
            for y in range(ROLL - bottom[x] + 1, ROLL):
                self.dot(im, x, y, tone, 0.86)

    def grow(self, im):
        """Мох сидит в швах подушками."""
        rnd = self.rnd
        for _ in range(8):
            x0 = rnd.randrange(W)
            for _ in range(rnd.randint(3, 7)):
                cx, r = x0 + rnd.randint(-26, 26), rnd.randint(3, 7)
                cy = ROLL - rnd.randint(4, 9)
                for y in range(max(0, cy - r), min(ROLL, cy + r)):
                    for x in range(cx - 2 * r, cx + 2 * r):
                        d = math.hypot((x - cx) / 1.7, y - cy)
                        if d < r - 0.3:
                            self.dot(im, x, y, self.moss, 1.16 if y < cy - r * 0.3 else 0.8 if y > cy + r * 0.5 else 1)

    def paste(self, im, column, row):
        h, w = im.shape[:2]
        self.px[row * CELL:row * CELL + h, column * CELL:column * CELL + w] = im

    def back(self):
        """Дальняя кромка: полотно загнуто назад."""
        im = np.zeros((CELL, W, 4), np.uint8)
        im[0], im[1], im[2] = color(LINE), color(shade(self.base, 1.22)), color(shade(self.base, 1.12))
        return im

    def front(self):
        """Передний край: полотно перегнуто через торец плиты, прижато рейкой, ниже рваный край и голый бетон."""
        rnd = self.rnd
        im = np.zeros((CELL, W, 4), np.uint8)
        flap = wave(rnd, W, 7, 9, (9, 30))
        for _ in range(5):
            # Край надорван
            x0, a = rnd.randrange(W), rnd.randint(5, 12)
            for i in range(a):
                flap[(x0 + i) % W] = 5
        nails = {(i * CELL + rnd.randint(6, 26)) for i in range(LENGTH)}
        for x in range(W):
            self.dot(im, x, 0, self.base, 1.12)
            self.dot(im, x, 1, self.base, 1.24)
            for y in range(FASCIA):
                self.dot(im, x, 2 + y, "77736c", 0.72 if y < flap[x] + 2 else 1)
            for y in range(flap[x]):
                self.dot(im, x, 2 + y, self.tar, 1.3 if y == 0 else 1.12)
            self.dot(im, x, 4, "9a958b" if x in nails else "6d5c47")
            self.dot(im, x, 5, "55483a")
            self.dot(im, x, 1 + FASCIA, "35322f")
        return im

    def bars(self):
        """Стоячие полоски: боковые кромки и стык. Левая кромка на свету, правая в тени."""
        im = np.zeros((2 * STRIPS * CELL, CELL, 4), np.uint8)
        im[:, LEFT_BAR], im[:, LEFT_BAR + 1], im[:, LEFT_BAR + 2] = color(LINE), color(shade(self.base, 1.24)), color(shade(self.base, 1.12))
        im[:, RIGHT_BAR], im[:, RIGHT_BAR + 1], im[:, RIGHT_BAR + 2] = color(shade(self.base, 0.9)), color(shade(self.base, 0.78)), color(LINE)
        left, right = wave(self.rnd, len(im), 0, 3), wave(self.rnd, len(im), 10, 14)
        for y in range(len(im)):
            for x in range(left[y], right[y]):
                im[y, JOINT_BAR + x] = color(shade(self.tar, 1.25 if x == left[y] + 1 else 1))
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
    Sheet("black", "474647", "272627", (1, 1.06, 0.95, 1.1, 0.97, 1.03), grit=60).draw()
    Sheet("gravel", "6a6864", "353334", (1, 0.97, 1.03, 1, 0.95, 1.02), grit=80, gravel=("8b867c", "7d7970", "979184", "74706b")).draw()
    Sheet("mossy", "5c5c55", "31312f", (1, 1.05, 0.95, 1.02, 0.97, 1.04), grit=110, moss="565b43", dust="66645a").draw()


if __name__ == "__main__":
    sheets()
