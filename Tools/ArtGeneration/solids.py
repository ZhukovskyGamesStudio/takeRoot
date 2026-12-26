"""Предмет собирается из объёмных тел, а рисунок считается: для каждого пикселя ищется, во что упёрся взгляд.
Верх, бока, стыки, перекрытия, падающие тени и тень на земле выходят сами, рукой задаются тела, цвета и мелкие отметины.

Координаты в пикселях: x вправо, h вверх от земли, d вглубь от переднего края. 1 px = 1.56 см.
Точка (x, h, d) видна на строке ground - h - DEPTH * d."""
import math
import numpy as np
from PIL import Image

DEPTH = 0.87      # пиксель глубины поднимает точку на столько строк
STEP = 0.25
SKIRT = 65        # прозрачность тени на земле, как у готовой мебели
CONTACT = 120


# ---------- Тела: функция меньше нуля внутри ----------

def box(x0, x1, h0, h1, d0, d1):
    return lambda x, h, d: np.maximum(np.maximum(np.maximum(x0 - x, x - x1), np.maximum(h0 - h, h - h1)), np.maximum(d0 - d, d - d1))


def post(cx, cd, r, h0, h1, r_top=None):
    """Стоячий круглый: столб, бочонок, абажур."""
    r_top = r if r_top is None else r_top

    def f(x, h, d):
        k = np.clip((h - h0) / max(1e-6, h1 - h0), 0, 1)
        return np.maximum(np.hypot(x - cx, d - cd) - (r + (r_top - r) * k), np.maximum(h0 - h, h - h1))
    return f


def rod_d(cx, ch, r, d0, d1):
    """Круглая палка вглубь."""
    return lambda x, h, d: np.maximum(np.hypot(x - cx, h - ch) - r, np.maximum(d0 - d, d - d1))


def both(a, b):
    return lambda x, h, d: np.maximum(a(x, h, d), b(x, h, d))


def minus(a, b):
    return lambda x, h, d: np.maximum(a(x, h, d), -b(x, h, d))


def union(*parts):
    return lambda x, h, d: np.minimum.reduce([p(x, h, d) for p in parts])


def below(h_at):
    """Полупространство под поверхностью h_at(x, d)."""
    return lambda x, h, d: h - h_at(x, d)


class Scene:
    def __init__(self, width, height, ground):
        self.w, self.h, self.ground, self.parts = width, height, ground, []

    def add(self, f, tones, tone=0.0, mark=None, seam=True, casts=True, line=None, merge=None):
        """tones — от тёмного к светлому, первый — обводка. mark(x, h, d, n) — поправка тона или цвет.
        seam=False — тело сливается с соседом того же цвета без линии.
        merge — между телами с одним именем линии нет, даже если одно дальше другого."""
        self.parts.append(dict(f=f, tones=tones, tone=tone, mark=mark, seam=seam, casts=casts, line=line, merge=merge))
        return self

    def board(self, x0, x1, h0, h1, d0, d1, tones, rnd, along="x", marks=1, wear=1.0, tone=None, **options):
        """Доска: своя длина, свой тон, один-два штриха, иногда скол угла."""
        tone = rnd.choice((-0.35, 0, 0, 0.3)) if tone is None else tone
        cut = lambda: rnd.choice((0, 0, 0.6, 1.2)) * wear
        if along == "x":
            x0, x1 = x0 + cut(), x1 - cut()
        elif along == "h":
            h1 -= cut()
        else:
            d0, d1 = d0 + cut(), d1 - cut()
        spots = []
        for _ in range(marks):
            if along == "x":
                spots.append((rnd.uniform(x0 + 2, max(x0 + 3, x1 - 12)), rnd.uniform(6, 14), rnd.uniform(0.25, 0.75)))
            elif along == "h":
                spots.append((rnd.uniform(h0 + 2, max(h0 + 3, h1 - 10)), rnd.uniform(5, 12), rnd.uniform(0.25, 0.75)))
            else:
                spots.append((rnd.uniform(d0 + 1, max(d0 + 2, d1 - 8)), rnd.uniform(4, 9), rnd.uniform(0.25, 0.75)))

        def mark(x, h, d, n):
            out = np.zeros(x.shape)
            for start, size, across in spots:
                if along == "x":
                    on_top = np.abs(np.floor(d * DEPTH) - math.floor((d0 + (d1 - d0) * across) * DEPTH)) < 0.5
                    on_front = np.abs(np.floor(h) - math.floor(h0 + (h1 - h0) * across)) < 0.5
                    hit = np.where(n[1] > 0.7, on_top, on_front) & (x > start) & (x < start + size)
                elif along == "h":
                    hit = (np.floor(x) == math.floor(x0 + (x1 - x0) * across)) & (h > start) & (h < start + size)
                else:
                    hit = (np.floor(x) == math.floor(x0 + (x1 - x0) * across)) & (d > start) & (d < start + size)
                out[hit] -= 1
            return out
        return self.add(box(x0, x1, h0, h1, d0, d1), tones, tone, mark, **options)

    def render(self, light=(-0.35, 1.0, -0.55), skirt=11, back=110):
        """back — до какой глубины искать тела; skirt — с какой высоты тела бросают тень на землю."""
        w, hh = self.w, self.h
        ds = np.arange(-12, back, STEP)
        xs = (np.arange(w) + 0.5)[None, :, None]
        rows = np.arange(hh)
        up = (self.ground - rows - 0.5)[:, None, None]
        X = np.broadcast_to(xs, (hh, w, len(ds)))
        D = np.broadcast_to(ds[None, None, :], X.shape)
        H = np.broadcast_to(up, X.shape) - DEPTH * D
        best = np.full((hh, w), len(ds))
        ident = np.full((hh, w), -1)
        above = H >= 0
        for i, p in enumerate(self.parts):
            inside = (p["f"](X, H, D) <= 0) & above
            first = np.where(inside.any(2), inside.argmax(2), len(ds))
            closer = first < best
            best[closer], ident[closer] = first[closer], i
        self.ident = ident
        hit = ident >= 0
        sy, sx = np.where(hit)
        d = ds[best[sy, sx]]
        x = sx + 0.5
        h = self.ground - sy - 0.5 - DEPTH * d
        depth = np.full((hh, w), 999.0)
        depth[sy, sx] = d
        level = np.zeros((hh, w))
        paint = {}
        solid = [p for p in self.parts if p["casts"]]
        normals = np.zeros((3, hh, w))
        for i, p in enumerate(self.parts):
            m = ident[sy, sx] == i
            if not m.any():
                continue
            a, b, c = x[m], h[m], d[m]
            e = 0.35
            n = np.array([p["f"](a + e, b, c) - p["f"](a - e, b, c), p["f"](a, b + e, c) - p["f"](a, b - e, c), p["f"](a, b, c + e) - p["f"](a, b, c - e)])
            n /= np.maximum(1e-6, np.sqrt((n ** 2).sum(0)))
            normals[:, sy[m], sx[m]] = n
            # Верх светлый, перед средний, бок слева чуть светлее правого, низ тёмный
            value = 2.7 + 1.5 * np.clip(n[1], 0, 1) - 1.3 * np.clip(-n[1], 0, 1) - 0.9 * n[0] * (n[0] > 0) - 0.25 * np.abs(n[0]) + p["tone"]
            dark = np.zeros(a.shape, bool)
            near = np.zeros(a.shape, bool)
            for t in np.arange(1.2, 26, 0.8):
                qa, qb, qc = a + light[0] * t + n[0] * 0.6, b + light[1] * t + n[1] * 0.6, c + light[2] * t + n[2] * 0.6
                covered = np.zeros(a.shape, bool)
                for q in solid:
                    covered |= q["f"](qa, qb, qc) < 0
                dark |= covered
                if t < 4:
                    near |= covered
            value -= dark * 1.0 + near * 0.5
            # У самой земли темнее
            value -= (b < 2.5) * 0.7
            if p["mark"]:
                extra = p["mark"](a, b, c, n)
                if isinstance(extra, tuple):
                    extra, colors = extra
                    for yy, xx, k in zip(sy[m], sx[m], colors):
                        if k is not None:
                            paint[yy, xx] = k
                value += extra
            level[sy[m], sx[m]] = value
        out = Image.new("RGBA", (w, hh))
        px = out.load()

        def tone(i, v):
            t = self.parts[i]["tones"]
            return color(t[int(min(len(t) - 1, max(1, round(v))))])

        def line(i):
            p = self.parts[i]
            return color(p["line"] or p["tones"][0])
        for y0, x0 in zip(sy, sx):
            i = ident[y0, x0]
            v = level[y0, x0]
            around = [(y0 + b, x0 + a) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            edge = False
            for k, (yy, xx) in enumerate(around):
                j = ident[yy, xx] if 0 <= yy < hh and 0 <= xx < w else -1
                if j < 0:
                    edge = True
                elif j != i and not (self.parts[i]["merge"] and self.parts[i]["merge"] == self.parts[j]["merge"]):
                    gap = depth[y0, x0] - depth[yy, xx]
                    if gap > 1.2 or abs(gap) <= 1.2 and i < j and self.parts[i]["seam"] and self.parts[j]["seam"]:
                        edge = True
            # Ребро: верх переходит в перед
            if not edge and y0 + 1 < hh and ident[y0 + 1, x0] == i and normals[1, y0, x0] > 0.8 and normals[1, y0 + 1, x0] < 0.3:
                v += 0.6
            k = paint.get((y0, x0))
            px[x0, y0] = line(i) if edge else color(k) if k is not None else tone(i, v)
        if skirt:
            gx, gy = np.meshgrid(np.arange(w) + 0.5, rows)
            gd = (self.ground - gy - 0.5) / DEPTH
            shade = np.zeros((hh, w))
            for t in np.arange(0.5, skirt, 0.5):
                c = np.zeros((hh, w), bool)
                for q in solid:
                    c |= q["f"](gx + light[0] * t * 0.8, np.full((hh, w), t), gd - light[2] * t * 0.35) < 0
                shade = np.where(c & (shade == 0), CONTACT if t < 2.2 else SKIRT, shade)
            for y0 in range(hh):
                for x0 in range(w):
                    if ident[y0, x0] < 0 and shade[y0, x0]:
                        px[x0, y0] = (0, 0, 0, int(shade[y0, x0]))
        return out


def color(c):
    return c if isinstance(c, tuple) else tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
