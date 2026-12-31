"""Бурый медведь: тело собрано из округлых объёмов, поза задаётся суставами, рисунок считается.
Пропорции сняты с фото медведя в профиль (U.S. Fish and Wildlife Service, общественное достояние), тона — со стволов и дерева художника.
Координаты в пикселях: x вправо (морда), h вверх от земли, d вглубь. Запуск из корня: python Tools/ArtGeneration/bear.py [папка]"""
import math
import sys
from concurrent.futures import ThreadPoolExecutor
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image
from pixels import color, save

OUT = "Assets/Sprites/Generated/Danger/Bear"
WIDTH, HEIGHT, GROUND = 208, 144, 130
MIDDLE = 100      # столбец, где x = 0
DEPTH = 0.45      # насколько пиксель глубины поднимает точку на экране
STEP = 0.5
FUR = "2a1a16", "3d2720", "533529", "6b4632", "86603f", "a37c52"
DARK = "241613", "32201c", "422b23", "563728", "6d4a33", "84603f"
MUZZLE = "3d2720", "5c4030", "7d5b40", "9b7650", "b8935f", "cdac76"
BLACK = "120d0f", "1a1416", "241c1e", "332a2b", "4c4141", "6f6260"
MOUTH = "2b0f12", "4a171a", "6e2426", "8f3533", "ad4a42", "c05d50"
TOOTH = "8a7d62", "b3a685", "d3c8a8", "e6ddc3", "f0ead8", "f7f3e6"
CLAW = "3a3230", "5b524b", "857a6c", "a89d89", "c4baa4", "d8d0bc"


def ellipsoid(x, h, d, rx, rh, rd, turn=0.0):
    c, s = math.cos(turn), math.sin(turn)

    def f(X, H, D):
        a, b = X - x, H - h
        u, v, w = (a * c + b * s) / rx, (-a * s + b * c) / rh, (D - d) / rd
        k = np.sqrt(u * u + v * v + w * w)
        return (k - 1) * min(rx, rh, rd)
    return f


def limb(a, b, ra, rb):
    """Кость с мясом: от точки a к точке b, толщина меняется."""
    a, b = np.array(a, float), np.array(b, float)
    ab = b - a
    n = max(1e-6, float(ab @ ab))

    def f(X, H, D):
        t = np.clip(((X - a[0]) * ab[0] + (H - a[1]) * ab[1] + (D - a[2]) * ab[2]) / n, 0, 1)
        return np.sqrt((X - a[0] - ab[0] * t) ** 2 + (H - a[1] - ab[1] * t) ** 2 + (D - a[2] - ab[2] * t) ** 2) - (ra + (rb - ra) * t)
    return f


def blend(parts, k):
    """Плавное слияние: у зверя нет швов между лопаткой и боком."""
    def f(X, H, D):
        out = parts[0](X, H, D)
        for p in parts[1:]:
            q = p(X, H, D)
            m = np.clip(0.5 + 0.5 * (q - out) / k, 0, 1)
            out = q * (1 - m) + out * m - k * m * (1 - m)
        return out
    return f


def knee(hip, foot, upper, lower, bend):
    """Где сустав, если бедро и голень такой длины. bend: 1 — сгиб вперёд, -1 — назад."""
    dx, dh = foot[0] - hip[0], foot[1] - hip[1]
    dist = min(math.hypot(dx, dh), upper + lower - 0.01)
    a = (upper ** 2 - lower ** 2 + dist ** 2) / (2 * dist)
    up = math.sqrt(max(0, upper ** 2 - a ** 2))
    ux, uh = dx / math.hypot(dx, dh), dh / math.hypot(dx, dh)
    return hip[0] + ux * a - uh * up * bend, hip[1] + uh * a + ux * up * bend


class Bear:
    def __init__(self):
        self.parts = []      # (тело, тона, поправка тона, имя для слияния контура)
        self.body = []
        self.marks = []
        self.paws = []
        self.legs_dark = True
        self.back = 0        # весь зверь дальше от зрителя на столько
        self.soft = None
        self.fangs = []
        self.lips = []

    def add(self, f, tones=FUR, tone=0.0, name=None):
        self.parts.append((f, tones, tone, name))

    def foreleg(self, shoulder, foot, d, far):
        x, h = foot[:2]
        sx, sh = shoulder
        ex, eh = knee((sx, sh), (x - 2, h + 9), 21, 21, -1)
        parts = [limb((sx, sh, d * 0.75), (ex, eh, d), 13, 10), limb((ex, eh, d), (x - 2, h + 8, d), 10, 7.5),
                 ellipsoid(x + 2, h + 4.5, d, 9, 5, 7)]
        self.add(blend(parts, 5), DARK if far else FUR, -0.7 if far else 0, "far" if far else "body")
        self.claws(x + 10, h, d, far)

    def hindleg(self, hip, foot, d, far):
        x, h, lift = foot
        sx, sh = hip
        # Скакательный сустав сзади и выше стопы, колено впереди. lift — пятка поднята, на земле только носок
        ax, ah = x - 5 + 1 * lift, h + 12 + 9 * lift
        kx, kh = knee((sx, sh), (ax, ah), 22, 20, 1)
        parts = [limb((sx, sh, d * 0.7), (kx, kh, d), 17, 12), limb((kx, kh, d), (ax, ah, d), 11, 6.5), limb((ax, ah, d), (x - 2 + 4 * lift, h + 5 + 3 * lift, d), 6.5, 6 - lift),
                 ellipsoid(x + 1 + 2 * lift, h + 4.5 + 1.5 * lift, d, 11 - 2 * lift, 4.8, 7, -0.55 * lift)]
        self.add(blend(parts, 5), DARK if far else FUR, -0.7 if far else 0, "far" if far else "body")
        self.claws(x + 11, h, d, far)

    def claws(self, x, h, d, far):
        if not far:
            self.paws.append((x, h, d))

    def head(self, x, h, turn=0.0, jaw=0.0, eye=True, z=0.0, ears=0.0):
        """x, h — середина черепа; turn — наклон морды вверх; jaw — раскрытие пасти."""
        c, s = math.cos(turn), math.sin(turn)

        def at(a, b):
            return x + a * c - b * s, h + a * s + b * c
        skull = ellipsoid(*at(0, 0), z, 15, 13.5, 13, turn)
        cheek = ellipsoid(*at(-3, -5), z, 12, 11, 13.5, turn)
        self.body += [skull, cheek]
        a, b = at(9, -2), at(22, -3.5)
        self.add(blend([limb((*a, z), (*b, z), 9, 6.2), ellipsoid(*at(6, 1), z, 9, 9, 8, turn)], 4), MUZZLE, 0, "body")
        self.add(ellipsoid(*at(27.5, -0.5), z, 3.2, 3.0, 4.5, turn), BLACK, 0.4)
        low = turn - jaw

        def under(a, b):
            c2, s2 = math.cos(low), math.sin(low)
            px, ph = at(4, -6)
            return px + a * c2 - b * s2, ph + a * s2 + b * c2
        self.add(limb((*under(0, 0), z), (*under(20, 0), z), 6.2, 4), MUZZLE, -0.9, "body")
        if jaw > 0.15:
            # Нутро пасти натянуто между челюстями, язык лежит на нижней
            self.add(blend([limb((*at(8, -7), z), (*at(18, -6), z), 4.5, 3.5), limb((*under(5, 3), z), (*under(16, 2), z), 4.5, 3)], 6), MOUTH, -1.1)
            self.add(limb((*under(5, 5), z), (*under(14, 4), z), 3.2, 2.2), MOUTH, 1.0)
            self.fangs = [] if jaw < 0.5 else [(*at(18, -8), z, 1), (*under(21, 3), z, -1)]
        else:
            self.lips, self.lips_depth = [at(25, -6), at(18, -7.5), at(11, -8.5)], z - 6
        # Уши: ближнее целиком, дальнее выглядывает за макушкой
        if ears:
            self.soft = len(self.parts) + 1
        for d, b, tone in ((-8, 13, 0.3), (9, 12, -0.5)):
            # Дальнее ухо ближе к морде и ниже, чтобы не стояло башенкой на ближнем
            self.add(ellipsoid(*(at(-7, b + ears) if d < 0 else at(-3.5 + ears, b - 0.5 + ears * 0.4)), z + d, 5.5, 6, 3, turn), FUR, tone, None if d < 0 else "far")
        self.eye = (*at(9.5, 4), z - 11, eye)
        self.ear = (*at(-6.5, 13 + ears), z - 10)

    def render(self, light=(-0.35, 0.85, -0.5)):
        self.parts.insert(0, (blend(self.body, 9), FUR, 0.0, "body"))
        ds = np.arange(-34, 34, STEP)
        xs = np.arange(WIDTH) + 0.5 - MIDDLE
        rows = np.arange(HEIGHT)
        X = np.broadcast_to(xs[None, :, None], (HEIGHT, WIDTH, len(ds)))
        D = np.broadcast_to(ds[None, None, :], X.shape)
        H = (GROUND - rows - 0.5)[:, None, None] - DEPTH * (D + self.back)
        best = np.full((HEIGHT, WIDTH), len(ds))
        ident = np.full((HEIGHT, WIDTH), -1)
        for i, (f, *_) in enumerate(self.parts):
            inside = f(X, H, D) <= 0
            first = np.where(inside.any(2), inside.argmax(2), len(ds))
            closer = first < best
            best[closer], ident[closer] = first[closer], i
        # Одинокий пиксель на краю — мусор счёта
        for _ in range(2):
            solid = np.pad(ident >= 0, 1)
            around = solid[2:, 1:-1].astype(int) + solid[:-2, 1:-1] + solid[1:-1, 2:] + solid[1:-1, :-2]
            ident[(ident >= 0) & (around <= 1)] = -1
        ys, xs_ = np.where(ident >= 0)
        d = ds[best[ys, xs_]]
        x = xs_ + 0.5 - MIDDLE
        h = GROUND - ys - 0.5 - DEPTH * (d + self.back)
        depth = np.full((HEIGHT, WIDTH), 999.0)
        depth[ys, xs_] = d
        value = np.zeros((HEIGHT, WIDTH))
        light = np.array(light) / np.linalg.norm(light)
        for i, (f, tones, tone, name) in enumerate(self.parts):
            m = ident[ys, xs_] == i
            if not m.any():
                continue
            a, b, c = x[m], h[m], d[m]
            e = 0.8
            n = np.array([f(a + e, b, c) - f(a - e, b, c), f(a, b + e, c) - f(a, b - e, c), f(a, b, c + e) - f(a, b, c - e)])
            n /= np.maximum(1e-6, np.sqrt((n ** 2).sum(0)))
            v = 2.35 + 2.0 * (n[0] * light[0] + n[1] * light[1] + n[2] * light[2]) + tone
            # Шерсть лежит назад и вниз: пряди сдвигают границы тонов
            strand = np.sin(a * 0.42 + b * 0.8 + 2.4 * np.sin(b * 0.23 + a * 0.1)) * np.sin(a * 0.13 - b * 0.11 + 1.3)
            if tones in (FUR, DARK):
                v += strand * 0.38
            if name == "body" and tones is FUR and self.legs_dark:
                v -= np.clip((46 - b) / 24, 0, 1) * 0.9
            # Тень тела на том, что под ним
            shade = np.zeros(a.shape, bool)
            for t in (5, 9, 14, 20):
                for g, _, _, other in self.parts:
                    shade |= g(a + light[0] * t + n[0] * 2, b + light[1] * t + n[1] * 2, c + light[2] * t + n[2] * 2) < -1
            v -= shade * 0.8
            v -= np.clip((9 - b) / 9, 0, 1) * 0.5
            value[ys[m], xs_[m]] = v
        im = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
        px = im.load()
        self.shadow(px, ident)
        soft_row = np.where((ident == self.soft).any(1))[0].min() + 5 if self.soft is not None else 0
        for y0, x0 in zip(ys, xs_):
            i = ident[y0, x0]
            tones = self.parts[i][1]
            level = int(np.clip(round(value[y0, x0]), 1, 5))
            for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                yy, xx = y0 + b, x0 + a
                j = ident[yy, xx] if 0 <= yy < HEIGHT and 0 <= xx < WIDTH else -1
                if j < 0:
                    level = 0
                elif j == self.soft and b <= 0 and y0 > soft_row:
                    continue    # низ прижатого уха врастает в шерсть
                elif j != i and depth[y0, x0] - depth[yy, xx] > 4:
                    level = min(level, 1)
            px[x0, y0] = color(tones[level])
        self.finish(im, ident, depth)
        return im

    def shadow(self, px, ident):
        """Тень под зверем: сплюснутый овал под опорами, нижняя дуга замкнута."""
        xs = np.where((ident >= 0).any(0))[0]
        x0, x1 = xs.min() + 8, xs.max() - 6
        x1 = min(x1, MIDDLE + self.reach)
        for y in range(GROUND - 8, GROUND + 10):
            k = abs(y - GROUND - 0.5) / 9
            cut = int((1 - math.sqrt(max(0, 1 - k * k))) * (x1 - x0) / 2)
            for x in range(x0 + cut, x1 - cut + 1):
                px[x, y] = (0, 0, 0, 65)

    def place(self, x, h, d):
        return int(math.floor(x + MIDDLE)), int(math.floor(GROUND - h - DEPTH * (d + self.back)))

    def finish(self, im, ident, depth):
        px = im.load()

        def dot(x, y, c):
            if 0 <= x < WIDTH and 0 <= y < HEIGHT:
                px[x, y] = color(c)
        for x, h, d, c in self.marks:
            dot(*self.place(x, h, d), c)
        # Шерсть заходит на морду клочками, прямой границы нет
        muzzle = {i for i, p in enumerate(self.parts) if p[1] is MUZZLE}
        for y in range(HEIGHT):
            edge = next((k for k in range(WIDTH) if ident[y, k] in muzzle), None)
            if edge and ident[y, edge - 1] >= 0:
                for k in range((2, 3, 1, 0, 1, 2, 0)[y % 7]):
                    if ident[y, edge + k] in muzzle and ident[y, min(WIDTH - 1, edge + k + 2)] in muzzle:
                        dot(edge + k, y, FUR[3 if k == 0 else 2])
        # Сомкнутая пасть: линия губ с опущенным углом
        for (x0, h0), (x1, h1) in zip(self.lips, self.lips[1:]):
            for k in range(13):
                x, y = self.place(x0 + (x1 - x0) * k / 12, h0 + (h1 - h0) * k / 12, self.lips_depth)
                if ident[y, x] in muzzle:
                    dot(x, y, MUZZLE[0])
        # Клыки растут из челюсти: ищем её край под точкой
        for x, h, d, down in self.fangs:
            x, y = self.place(x, h, d)
            jaws = [i for i, p in enumerate(self.parts) if p[1] is MUZZLE]
            edge = next((k for k in range(y - 7 * down, y + 7 * down, down) if ident[k, x] in jaws and ident[k + down, x] not in jaws), None)
            if edge is not None:
                for k, (size, c) in enumerate(((2, TOOTH[4]), (2, TOOTH[4]), (1, TOOTH[3]), (1, TOOTH[2]))):
                    for n in range(size):
                        dot(x - n, edge + down * (k + 1), c)
        # Когти торчат из переднего края лапы у самой земли
        for x, h, d in self.paws:
            cx, cy = self.place(x, h + 2, d)
            for y, size in ((cy - 1, 1), (cy + 1, 2)):
                edge = next((k for k in range(cx + 6, cx - 14, -1) if 0 <= k < WIDTH and ident[y, k] >= 0), None)
                if edge is not None:
                    dot(edge, y, CLAW[3])
                    if size > 1:
                        dot(edge - 1, y, CLAW[4])
        x, h, d, is_open = self.eye
        x, y = self.place(x, h, d)
        if is_open:
            for a, b, c in ((0, 0, "120d0f"), (1, 0, "120d0f"), (0, 1, "120d0f"), (1, 1, "120d0f"), (0, 0, "c9b48a"), (-1, -1, DARK[1]), (0, -1, DARK[1]), (1, -1, DARK[1])):
                dot(x + a, y + b, c)
        else:
            for a, b in ((-1, 0), (0, 1), (1, 1), (2, 0)):
                dot(x + a, y + b, DARK[0])
        # Нутро ближнего уха: тёмная ложбина до самой кромки, без кружка
        x, y = self.place(*self.ear)
        for row, (left, right) in enumerate(((-1, 2), (-2, 3), (-2, 3), (-1, 3), (0, 3), (1, 3))):
            for k in range(left, right + 1):
                dot(x + k, y - 2 + row, DARK[1] if row < 2 else DARK[2])

    reach = 60


def step(phase):
    """Стопа за шаг: две трети цикла едет назад по земле, потом переносится вперёд. Возвращает сдвиг и подъём."""
    phase %= 1
    if phase < 0.64:
        return 15 - 30 * phase / 0.64, 0, max(0, (phase - 0.42) / 0.22)
    t = (phase - 0.64) / 0.36
    return -15 + 30 * (0.5 - 0.5 * math.cos(math.pi * t)), 8 * math.sin(math.pi * t), max(0, 1 - 1.4 * t)


def standing(legs, bob=0.0, head=(63, 62), turn=-0.12, jaw=0.0, breath=0.0):
    """legs — четыре пары (сдвиг, подъём, пятка): ближняя задняя, ближняя передняя, дальняя задняя, дальняя передняя."""
    b = Bear()
    up = bob
    b.body = [ellipsoid(-40, 53 + up, 0, 24, 24, 19 + breath), ellipsoid(-8, 51 + up, 0, 34, 23 + breath, 20 + breath), ellipsoid(24, 54 + up, 0, 24, 26, 19),
              ellipsoid(19, 74 + up, 0, 19, 10, 10), limb((32, 62 + up, 0), (head[0] - 6, head[1] + up, 0), 19, 13.5), ellipsoid(-63, 60 + up, 0, 5, 6, 4)]
    (hx, hh, hl), (fx, fh, _), (hx2, hh2, hl2), (fx2, fh2, _) = legs
    b.hindleg((-44, 47 + up), (-46 + hx, hh, hl), -12, False)
    b.foreleg((26, 46 + up), (24 + fx, fh), -12, False)
    b.hindleg((-36, 47 + up), (-29 + hx2, hh2, hl2), 14, True)
    b.foreleg((25, 46 + up), (23 + fx2, fh2), 14, True)
    b.head(head[0], head[1] + up, turn, jaw)
    return b


def walk(i, count=6):
    t = i / count
    return standing([step(t), step(t - 0.25), step(t + 0.5), step(t + 0.25)], bob=1.2 * math.cos(4 * math.pi * t), head=(63, 60 + 1.2 * math.sin(4 * math.pi * t)))


def gallop(phase, high=13):
    """Стопа на бегу: на земле меньше половины цикла, в воздухе вынос до high."""
    phase %= 1
    if phase < 0.4:
        return 20 - 40 * phase / 0.4, 0, max(0, (phase - 0.22) / 0.18)
    t = (phase - 0.4) / 0.6
    return -20 + 40 * (0.5 - 0.5 * math.cos(math.pi * t)), high * math.sin(math.pi * t), max(0, 1 - 1.3 * t)


def lean(b, rear, front, head, legs, turn, jaw=0.0):
    """Тело, у которого круп и плечи подняты по-разному. legs — как у standing."""
    (hx, hh, hl), (fx, fh, _), (hx2, hh2, hl2), (fx2, fh2, _) = legs
    mid = (rear + front) / 2
    b.body = [ellipsoid(-40, 52 + rear, 0, 24, 24, 19), ellipsoid(-8, 50 + mid, 0, 34, 23, 20), ellipsoid(24, 52 + front, 0, 24, 26, 19),
              ellipsoid(19, 71 + front, 0, 19, 10, 10), limb((32, 59 + front, 0), (head[0] - 6, head[1], 0), 19, 13.5), ellipsoid(-63, 59 + rear, 0, 5, 6, 4)]
    b.hindleg((-44, 46 + rear), (-44 + hx, hh, hl), -12, False)
    b.foreleg((26, 45 + front), (26 + fx, fh), -12, False)
    b.hindleg((-37, 46 + rear), (-32 + hx2, hh2, hl2), 14, True)
    b.foreleg((25, 45 + front), (25 + fx2, fh2), 14, True)
    b.head(*head, turn, jaw)
    return b


def run(i, count=10):
    """Скачками: задние лапы толкают почти вместе, потом тело летит на передние. Голова ниже холки."""
    t = i / count
    wave = 2 * math.pi * t
    rear, front = 2.5 * math.sin(wave + 0.9), 2.5 * math.sin(wave + 0.9 + math.pi)
    return lean(Bear(), rear, front, (67, 53 + front * 0.8), [gallop(t, 7), gallop(t + 0.42), gallop(t - 0.13, 7), gallop(t + 0.55)], -0.22, 0.18)


def swipe(i):
    """Удар лапой: замах, лапа дошла, лапа опустилась. Голова уходит назад и вверх, вперёд идут лапа и плечо."""
    b = Bear()
    if i == 0:
        return lean(b, -2, 4, (56, 73), [(-2, 0, 0), (12, 34, 0), (6, 0, 0), (6, 0, 0)], 0.25, 0.5)
    if i == 1:
        return lean(b, -1, 1, (52, 74), [(-8, 0, 0.4), (41, 27, 0), (2, 0, 0), (12, 0, 0)], 0.35, 0.8)
    return lean(b, 0, -2, (62, 62), [(-8, 0, 0.2), (30, 3, 0), (4, 0, 0), (10, 0, 0)], 0.05, 0.4)


def sitting(head, turn, breath=0.0):
    """Сидит на заду, передние лапы стоят прямо, спина дугой."""
    b = Bear()
    b.body = [ellipsoid(-30, 25, 0, 27, 25, 21 + breath), ellipsoid(-14, 42, 0, 25, 25 + breath, 20 + breath), ellipsoid(6, 58, 0, 21, 23, 18), ellipsoid(-4, 73, 0, 15, 11, 10),
              limb((8, 66, 0), (head[0] - 5, head[1] - 2, 0), 18, 13.5), ellipsoid(-55, 14, 0, 5, 5, 4)]
    thigh = [limb((-28, 20, -12), (-4, 21, -17), 16, 11), limb((-4, 21, -17), (-8, 8, -18), 10, 7), ellipsoid(4, 5, -18, 13, 5, 7)]
    b.add(blend(thigh, 5), FUR, 0, None)
    b.claws(14, 0, -18, False)
    b.foreleg((12, 48), (22, 0), -9, False)
    b.foreleg((14, 48), (32, 0), 11, True)
    b.head(*head, turn)
    b.reach = 40
    return b


def sleeping(breath=0.0):
    """Лежит клубком: спина горой, морда на передней лапе, глаза закрыты."""
    b = Bear()
    b.legs_dark = False
    b.back = 11
    b.body = [ellipsoid(-34, 22, 2, 30, 24 + breath * 0.6, 24), ellipsoid(-4, 25, 4, 36, 25 + breath, 24), ellipsoid(17, 21, 2, 24, 20 + breath * 0.5, 20), limb((22, 18, 0), (42, 14, -8), 15, 12)]
    b.body.append(ellipsoid(2, 9, -10, 40, 12, 16))
    # Задняя лапа подобрана под живот, передняя вытянута под морду
    b.add(blend([limb((-34, 14, -14), (-12, 13, -24), 15, 11), limb((-12, 13, -24), (-20, 6, -28), 8, 6), ellipsoid(-8, 5, -28, 12, 5, 7)], 5), FUR, -0.25, None)
    b.claws(2, 0, -28, False)
    b.add(blend([limb((22, 14, -14), (30, 7, -24), 11, 8), limb((30, 7, -24), (52, 5, -22), 7.5, 6), ellipsoid(60, 4.5, -21, 9, 5, 7)], 4), FUR, -0.35, None)
    b.claws(68, 0, -21, False)
    b.head(48, 17 + breath * 0.3, -0.16, 0, False, z=-14, ears=3.5)
    b.reach = 72
    return b


STAND = (-6, 0, 0), (-2, 0, 0), (8, 0, 0), (13, 0, 0)
FRAMES = {f"bear_walk_{i}": lambda i=i: walk(i) for i in range(6)}
FRAMES["bear_idle_0"] = lambda: standing(STAND)
FRAMES["bear_idle_1"] = lambda: standing(STAND, breath=1.2, head=(63, 61))
FRAMES["bear_sniff_0"] = lambda: standing(STAND, head=(62, 71), turn=0.3)
FRAMES["bear_sniff_1"] = lambda: standing(STAND, head=(62, 73), turn=0.42)
FRAMES["bear_roar_0"] = lambda: standing(STAND, head=(61, 66), turn=0.05, jaw=0.3)
FRAMES["bear_roar_1"] = lambda: standing(STAND, head=(64, 68), turn=0.3, jaw=0.75)
FRAMES["bear_roar_2"] = lambda: standing(STAND, head=(66, 65), turn=0.24, jaw=0.95, breath=1)
FRAMES["bear_sit_0"] = lambda: sitting((29, 82), -0.12)
FRAMES["bear_sit_1"] = lambda: sitting((31, 76), -0.5, 0.8)
FRAMES["bear_sleep_0"] = lambda: sleeping()
FRAMES["bear_sleep_1"] = lambda: sleeping(2)

FRAMES.update({f"bear_run_{i}": lambda i=i: run(i) for i in range(10)})
FRAMES.update({f"bear_swipe_{i}": lambda i=i: swipe(i) for i in range(3)})

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    names = sys.argv[2:] or list(FRAMES)
    with ThreadPoolExecutor(6) as pool:
        for name, im in zip(names, pool.map(lambda n: FRAMES[n]().render(), names)):
            save(im, f"{out}/{name}.png", pivot=(MIDDLE / WIDTH, round((HEIGHT - GROUND) / HEIGHT, 4)))
