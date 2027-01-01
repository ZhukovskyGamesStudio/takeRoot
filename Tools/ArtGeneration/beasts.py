"""Общее для зверей города: тело из округлых объёмов (те же, что у медведя), масть пятнами, контур снаружи силуэта.
Координаты в пикселях: x вправо (морда), h вверх от земли, d вглубь. Сами звери — dog.py и moose.py."""
import math
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image
from bear import DEPTH, blend, ellipsoid, knee, limb
from pixels import color

STEP = 0.5
LIGHT = np.array((-0.35, 0.85, -0.5)) / np.linalg.norm((-0.35, 0.85, -0.5))


def chain(points, radii, d=None, soft=2.0):
    """Конечность или хвост через суставы. d — глубина, если у точек только x и h."""
    pts = [(*p, d) if len(p) == 2 else p for p in points]
    return blend([limb(a, b, ra, rb) for a, b, ra, rb in zip(pts, pts[1:], radii, radii[1:])], soft)


def plate(points, d, half=0.7, grow=0.0):
    """Плоская пластина контуром points (x, h) на глубине d: ухо, лопата рога."""
    pts = np.array(points, float)

    def f(X, H, D):
        dist, inside = np.full(np.shape(X), 1e9), np.zeros(np.shape(X), bool)
        for (ax, ah), (bx, bh) in zip(pts, np.roll(pts, -1, 0)):
            ex, eh = bx - ax, bh - ah
            t = np.clip(((X - ax) * ex + (H - ah) * eh) / max(1e-6, ex * ex + eh * eh), 0, 1)
            dist = np.minimum(dist, np.hypot(X - ax - ex * t, H - ah - eh * t))
            if eh:
                inside ^= ((ah > H) != (bh > H)) & (X < ex * (H - ah) / eh + ax)
        return np.maximum(np.where(inside, -dist, dist) - grow, np.abs(D - d) - half)
    return f


class Beast:
    def __init__(self, width, height, ground, middle, spread=22):
        self.width, self.height, self.ground, self.middle, self.spread = width, height, ground, middle, spread
        self.parts, self.dots, self.late = [], [], []
        self.reach = None      # докуда идёт тень: (слева, справа), None — по силуэту
        self.dark_below = None  # ниже этой высоты тело в собственной тени

    def add(self, f, ramps, coat=None, tone=0.0, name=None, smooth=False):
        """ramps — ряды тонов от контура к свету, coat(x, h, d) выбирает ряд. Одинаковый name — без линии между телами."""
        self.parts.append((f, ramps, coat, tone, name, smooth))

    def place(self, x, h, d):
        return int(math.floor(x + self.middle)), int(math.floor(self.ground - h - DEPTH * d))

    def trace(self):
        ds = np.arange(-self.spread, self.spread, STEP)
        cols, rows = np.arange(self.width), np.arange(self.height)

        def grid(ys, xs, zs):
            X, D = np.broadcast_to((xs + 0.5 - self.middle)[None, :, None], (len(ys), len(xs), len(zs))), np.broadcast_to(zs[None, None, :], (len(ys), len(xs), len(zs)))
            return X, (self.ground - ys - 0.5)[:, None, None] - DEPTH * D, D
        best = np.full((self.height, self.width), len(ds))
        ident = np.full((self.height, self.width), -1)
        for i, part in enumerate(self.parts):
            # Сначала грубо ищем, где тело вообще есть, потом считаем только этот кусок
            near = part[0](*grid(rows[::4], cols[::4], ds[::8])) <= 6
            if not near.any():
                continue
            (y0, y1), (x0, x1) = ((max(0, int(k.min()) * 4 - 4), int(k.max()) * 4 + 8) for k in np.where(near.any(2)))
            k = np.where(near.any((0, 1)))[0]
            z0, z1 = max(0, int(k.min()) * 8 - 8), int(k.max()) * 8 + 16
            inside = part[0](*grid(rows[y0:y1], cols[x0:x1], ds[z0:z1])) <= 0
            first = np.where(inside.any(2), inside.argmax(2) + z0, len(ds))
            b, n = best[y0:y1, x0:x1], ident[y0:y1, x0:x1]
            closer = first < b
            b[closer], n[closer] = first[closer], i
        for _ in range(2):   # одинокий пиксель на краю — мусор счёта
            solid = np.pad(ident >= 0, 1).astype(int)
            around = solid[2:, 1:-1] + solid[:-2, 1:-1] + solid[1:-1, 2:] + solid[1:-1, :-2]
            ident[(ident >= 0) & (around <= 1)] = -1
        # Бугорок в один пиксель на ровной спине читается помехой
        torso = [i for i, p in enumerate(self.parts) if p[4] == "body" and p[2]]
        for y in range(1, self.height):
            x = 1
            while x < self.width - 1:
                n = x
                while n < self.width - 1 and ident[y, n] in torso and ident[y - 1, n] < 0:
                    n += 1
                if 0 < n - x <= 4 and ident[y, x - 1] < 0 and ident[y, n] < 0 and (ident[y + 1, x - 2:n + 2] >= 0).all():
                    ident[y, x:n] = -1
                x = max(n, x + 1)
        return ident, ds[np.minimum(best, len(ds) - 1)]

    def render(self):
        ident, depth = self.trace()
        ys, xs = np.where(ident >= 0)
        d = depth[ys, xs]
        x = xs + 0.5 - self.middle
        h = self.ground - ys - 0.5 - DEPTH * d
        value = np.zeros(ident.shape)
        row = np.zeros(ident.shape, int)
        for i, (f, ramps, coat, tone, name, smooth) in enumerate(self.parts):
            m = ident[ys, xs] == i
            if not m.any():
                continue
            a, b, c, e = x[m], h[m], d[m], 0.6
            n = np.array([f(a + e, b, c) - f(a - e, b, c), f(a, b + e, c) - f(a, b - e, c), f(a, b, c + e) - f(a, b, c - e)])
            n /= np.maximum(1e-6, np.sqrt((n ** 2).sum(0)))
            v = 2.3 + 1.9 * (n * LIGHT[:, None]).sum(0) + tone
            if not smooth:
                v += self.strands(a, b)
            if self.dark_below:
                top, size = self.dark_below
                v -= np.clip((top - b) / size, 0, 1) * 0.8 if name == "body" else 0
            shade = np.zeros(a.shape, bool)
            for t in self.shade_steps:
                for g, _, _, _, other, _ in self.parts:
                    shade |= g(a + LIGHT[0] * t + n[0] * 1.5, b + LIGHT[1] * t + n[1] * 1.5, c + LIGHT[2] * t + n[2] * 1.5) < -0.7
            v -= shade * 0.8
            value[ys[m], xs[m]] = v
            if coat:
                row[ys[m], xs[m]] = coat(a, b, c)
        # Одинокое пятнышко чужой масти — мусор счёта
        two = np.pad(np.isin(ident, [i for i, p in enumerate(self.parts) if p[2]]), 1)
        rows = np.pad(row, 1)
        for y0, x0 in zip(ys, xs):
            near = [rows[y0 + 1 + b, x0 + 1 + a] for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)) if two[y0 + 1 + b, x0 + 1 + a]]
            if two[y0 + 1, x0 + 1] and len(near) > 2 and sum(r != row[y0, x0] for r in near) >= 3:
                row[y0, x0] = near[0] if near[0] != row[y0, x0] else near[1]
        im = Image.new("RGBA", (self.width, self.height), (0, 0, 0, 0))
        px = im.load()
        self.shadow(px, ident)
        for y0, x0 in zip(ys, xs):
            i = ident[y0, x0]
            tones = self.parts[i][1][row[y0, x0]]
            level = int(np.clip(round(value[y0, x0]), 1, len(tones) - 1))
            for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                yy, xx = y0 + b, x0 + a
                j = ident[yy, xx] if 0 <= yy < self.height and 0 <= xx < self.width else -1
                if j < 0 or j == i:
                    continue
                pair = {self.parts[i][4], self.parts[j][4]}
                same = None not in pair and (len(pair) == 1 or pair in self.joined)
                if not same and depth[y0, x0] - depth[yy, xx] > self.line_gap:
                    level = 0
            px[x0, y0] = color(tones[level])
            # Контур снаружи силуэта, чтобы не съедать тонкие ноги
            for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                yy, xx = y0 + b, x0 + a
                if 0 <= yy < self.height and 0 <= xx < self.width and ident[yy, xx] < 0:
                    px[xx, yy] = color(tones[0])
        self.ident, self.depth = ident, depth
        for x, h, d, c in self.dots:
            cx, cy = self.place(x, h, d)
            px[cx, cy] = color(c)
        for f in self.late:
            f(self, px)
        return im

    shade_steps = 3, 6, 10
    line_gap = 2.5

    def strands(self, a, b):
        """Шерсть сдвигает границы тонов прядями."""
        return 0.3 * np.sin(a * 0.7 + b * 1.1 + 2 * np.sin(b * 0.35 + a * 0.15)) * np.sin(a * 0.2 - b * 0.17 + 1.3)

    def shadow(self, px, ident):
        cols = np.where((ident >= 0).any(0))[0]
        x0, x1 = (cols.min() + 4, cols.max() - 4) if self.reach is None else (self.middle + self.reach[0], self.middle + self.reach[1])
        r = self.shadow_rows
        base = self.ground + self.shadow_drop
        for y in range(base - r + 1, min(self.height, base + r + 1)):
            k = abs(y - base - 0.5) / (r + 0.5)
            cut = int((1 - math.sqrt(max(0, 1 - k * k))) * (x1 - x0) / 2)
            for x in range(x0 + cut, x1 - cut + 1):
                if 0 <= x < self.width:
                    px[x, y] = (0, 0, 0, 65)

    shadow_rows = 4
    shadow_drop = 0     # лежачий зверь ближе к зрителю, тень уходит ниже
    joined = {"body", "fore"}, {"body", "hind"}   # ноги врастают в тело, но не друг в друга
