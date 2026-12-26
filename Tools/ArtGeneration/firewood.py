"""Открытая поленница. Поленья — объёмные тела: сечение, вылет вперёд, длина. Для каждого пикселя
считается, во что упирается взгляд, поэтому бока в щелях, дальние концы и тени не рисуются от руки."""
import math
import random
import numpy as np
from PIL import Image
from draw import Canvas

K = 0.87          # на сколько пикселей вверх уходит пиксель глубины
LENGTH = 21       # длина полена, 33 см
WIDTH, HEIGHT = 96, 80
LEFT, RIGHT = 10, 86
FINE = 4          # точек сечения на пиксель
BARK = ("241a13", "35271c", "4a3727", "604833", "775b41", "8d6e50")
WOOD = ("5b432b", "775737", "926c42", "a98151", "bd9562")


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def section(kind, d, rnd):
    """Контур сечения: точки и для каждой стороны, кора это или скол."""
    n, a0 = 28, rnd.uniform(0, 6.28)
    squeeze, tilt = rnd.uniform(.88, .97), rnd.uniform(0, 3.14)
    bumps = [(rnd.uniform(.01, .035), m, rnd.uniform(0, 6.28)) for m in (2, 3, 5)]

    def rim(a):
        r = d / 2 * (1 + sum(b * math.cos(m * a + p) for b, m, p in bumps))
        x, y = r * math.cos(a), r * math.sin(a) * squeeze
        return x * math.cos(tilt) - y * math.sin(tilt), x * math.sin(tilt) + y * math.cos(tilt)

    span = {"round": 6.2832, "half": 3.1416, "quarter": rnd.uniform(1.4, 1.75)}[kind]
    pts = [rim(a0 + span * i / n) for i in range(n if kind == "round" else n + 1)]
    bark = [True] * len(pts)
    if kind != "round":
        bark[-1] = False
        if kind == "quarter":
            pts.append((rnd.uniform(-.06, .06) * d, rnd.uniform(-.06, .06) * d))
            bark.append(False)
    return np.array(pts), bark


def raster(pts):
    lo = np.floor(pts.min(0) * FINE).astype(int) - 1
    hi = np.ceil(pts.max(0) * FINE).astype(int) + 2
    xs, ys = np.meshgrid((np.arange(lo[0], hi[0]) + .5) / FINE, (np.arange(lo[1], hi[1]) + .5) / FINE)
    inside = np.zeros(xs.shape, bool)
    for i in range(len(pts)):
        (x1, y1), (x2, y2) = pts[i], pts[(i + 1) % len(pts)]
        if y1 != y2:
            inside ^= ((y1 > ys) != (y2 > ys)) & (xs < (x2 - x1) * (ys - y1) / (y2 - y1) + x1)
    return inside, lo


class Log:
    pass


def stack(seed, top):
    """Роняет поленья по одному: каждое поворачивается и ложится в самую низкую ямку, где устойчиво."""
    rnd = random.Random(seed)
    w = (RIGHT - LEFT) * FINE
    sky = np.zeros(w, int)
    logs = []
    misses = 0
    while misses < 40 and len(logs) < 60:
        low = sky.min() / FINE
        kind = rnd.choices(("round", "half", "quarter"), (4, 3, 3))[0]
        d = {"round": rnd.uniform(11, 15), "half": rnd.uniform(16, 20), "quarter": rnd.uniform(21, 26)}[kind]
        if misses > 6:
            kind, d = "round", rnd.uniform(8, 10)
        best = None
        for _ in range(9):
            pts, bark = section(kind, d, rnd)
            mask, lo = raster(pts)
            cols = np.where(mask.any(0))[0]
            mask, lo = mask[:, cols[0]:cols[-1] + 1], (lo[0] + cols[0], lo[1])
            under = mask.argmax(0)
            over = mask.shape[0] - mask[::-1].argmax(0)
            n = mask.shape[1]
            if n >= w:
                continue
            rest = np.array([(sky[x:x + n] - under).max() for x in range(w - n + 1)])
            for x in range(0, w - n + 1, 2):
                h = rest[x]
                gap = h + under - sky[x:x + n]
                touch = np.where(gap <= 1)[0]
                mid = n / 2
                stable = (touch.min() < mid * .85 or x == 0) and (touch.max() > mid * 1.15 or x == w - n)
                if not stable:
                    continue
                height = (h + over.max()) / FINE
                score = gap.sum() / FINE ** 2 + 1.3 * (h + under.min()) / FINE + 2.5 * max(0, height - top + 3) ** 2
                if kind == "quarter" and pts[-1][1] < pts[:-1, 1].min() + .15 * d:
                    score += 14   # остриём вниз полено не лежит
                if best is None or score < best[0]:
                    best = (score, x, h, pts, bark, mask, lo, over, n, height)
        if best is None or best[-1] > top:
            misses += 1
            continue
        _, x, h, pts, bark, mask, lo, over, n, height = best
        sky[x:x + n] = np.maximum(sky[x:x + n], h + over)
        g = Log()
        g.kind, g.d, g.bark = kind, d, bark
        g.pts = pts + np.array([LEFT + x / FINE - lo[0] / FINE, h / FINE - lo[1] / FINE])
        g.front = rnd.choice((0, 0, 1, 1, 2, -2, -3)) if h / FINE > 3 else rnd.choice((0, 0, 1, -1))
        g.length = LENGTH + rnd.choice((-1, 0, 0, 1))
        g.tone = rnd.choice((2, 3, 3, 3))
        g.core = g.pts.mean(0) + np.array([rnd.uniform(-.8, .8), rnd.uniform(-.8, .8)])
        if kind == "quarter":
            g.core = g.pts[-1]
        if kind == "half":
            g.core = (g.pts[0] + g.pts[-1]) / 2
        g.marks = [(rnd.uniform(-.4, .4) * n / FINE, rnd.uniform(3, LENGTH - 8), rnd.uniform(3, 7)) for _ in range(3)]
        g.crack = rnd.uniform(0, 6.28) if rnd.random() < .4 else None
        if h / FINE > 3:
            g.front = (0, 3, -3, 1, -2, 2, -4)[len(logs) * 3 % 7]   # одни торчат, другие утоплены
            g.length = LENGTH - g.front + len(logs) % 2   # дальние концы почти на одной линии
        if height > top - 5:
            g.tone = 3
        elif g.front >= 2:
            g.tone = 2
        logs.append(g)
    return logs


def grids(logs):
    """Карта сечений: какое полено занимает точку (x, высота)."""
    g = np.full((HEIGHT * FINE, WIDTH * FINE), -1, int)
    for i, l in enumerate(logs):
        mask, lo = raster(l.pts)
        ys, xs = np.where(mask)
        ys, xs = ys + lo[1], xs + lo[0]
        ok = (ys >= 0) & (ys < g.shape[0]) & (xs >= 0) & (xs < g.shape[1])
        g[ys[ok], xs[ok]] = i
    return g


def nearest_edge(l, x, h, bark=None):
    best = (99, None)
    n = len(l.pts)
    for i in range(n):
        if bark is not None and l.bark[i] != bark:
            continue
        a, b = l.pts[i], l.pts[(i + 1) % n]
        v = b - a
        t = max(0, min(1, np.dot((x, h) - a, v) / max(1e-6, np.dot(v, v))))
        dist = math.hypot(*(a + v * t - (x, h)))
        if dist < best[0]:
            best = (dist, i)
    return best


def normal(l, i):
    a, b = l.pts[i], l.pts[(i + 1) % len(l.pts)]
    n = np.array([b[1] - a[1], a[0] - b[0]])
    n = n / max(1e-6, math.hypot(*n))
    if np.dot(n, (a + b) / 2 - l.pts.mean(0)) < 0:
        n = -n
    return n


# Колья: центр x, глубина центра, радиус, высота
POSTS = ((7, -1, 3.05, 50), (89, -1, 3.05, 48), (9, 17, 3.05, 49), (87, 17, 3.05, 50))


def render(logs):
    g = grids(logs)
    ground = HEIGHT - 8           # строка земли у переднего края
    step = .25
    depths = np.arange(-6, 34, step)
    what = {}

    def at(x, h, d):
        if 0 <= h < HEIGHT:
            i = g[int(h * FINE), int(x * FINE)]
            if i >= 0 and logs[i].front <= d <= logs[i].front + logs[i].length:
                return i
        return -1

    def post_at(x, h, d):
        for j, (px, pd, r, ph) in enumerate(POSTS):
            if 0 <= h <= ph and (x - px) ** 2 + ((d - pd) / .6) ** 2 <= r * r:
                return j
        return -1

    for sy in range(HEIGHT):
        for sx in range(WIDTH):
            x = sx + .5
            Y = ground - sy - .5
            for d in depths:
                h = Y - K * d
                if h < 0:
                    what[sx, sy] = ("ground", d)
                    break
                j = post_at(x, h, d)
                if j >= 0:
                    what[sx, sy] = ("post", j, h, d)
                    break
                i = at(x, h, d)
                if i >= 0:
                    face = d <= logs[i].front + step
                    what[sx, sy] = ("face" if face else "side", i, h, d)
                    break
    im = Image.new("RGBA", (WIDTH, HEIGHT))
    px = im.load()

    def lit(x, h, d, lean, reach=16, skip=None):
        """Сколько до преграды, если смотреть вверх и чуть вперёд; None — небо открыто."""
        s = .8
        while s < reach:
            i = at(x, h + s, d - lean * s) if 0 <= x < WIDTH else -1
            if (i >= 0 and i != skip) or post_at(x, h + s, d - lean * s) >= 0:
                return s
            s += .5
        return None

    crests = {}

    def crest(i, x):
        """Сторона сечения, что смотрит вверх в этом столбце: тон не скачет вдоль полена."""
        if (i, x) not in crests:
            at_x = int(min(max(x, logs[i].pts[:, 0].min() + .6), logs[i].pts[:, 0].max() - .6) * FINE)
            ys = np.where(g[:, at_x] == i)[0]
            crests[i, x] = nearest_edge(logs[i], x, (ys.max() + 1) / FINE)[1]
        return crests[i, x]

    for (sx, sy), v in what.items():
        x = sx + .5
        if v[0] == "face":
            _, i, h, d = v
            l = logs[i]
            bd, be = nearest_edge(l, x, h, True)
            tone = l.tone
            shadow = lit(x, h, d - .3, .45, 9, i)
            if shadow is not None:
                tone -= 1 if shadow > 2.5 else 2
            if l.pts[:, 1].mean() < 8:
                tone -= 1
            cx, ch = x - l.core[0], h - l.core[1]
            q = math.hypot(cx, ch)
            sd, se = nearest_edge(l, x, h, False) if l.kind != "round" else (99, None)
            if bd < .95:
                up = normal(l, be)[1]
                k = 4 if up > .5 and shadow is None else 3 if up > .2 else 2 if up > -.5 else 1
                px[sx, sy] = rgb(BARK[max(0, k - (shadow is not None))])
                continue
            if sd < .75 and normal(l, se)[1] > .25:
                px[sx, sy] = rgb(WOOD[1])   # ребро скола
                continue
            if l.kind == "round" and q < .8:
                tone -= 1
            elif i % 3 and l.d > 9.5 and q > 1.5 and abs(bd - l.d * .22) < .42:
                tone -= .5
            if l.crack is not None and q > .5:
                off = abs(cx * math.sin(l.crack) - ch * math.cos(l.crack))
                if cx * math.cos(l.crack) + ch * math.sin(l.crack) > 0 and off < .5:
                    tone -= 1
            tone = max(0, tone)
            if tone != int(tone):
                a, b = rgb(WOOD[int(tone)]), rgb(WOOD[int(tone) + 1])
                px[sx, sy] = tuple((p + r) // 2 for p, r in zip(a, b))
            else:
                px[sx, sy] = rgb(WOOD[int(tone)])
        elif v[0] == "side":
            _, i, h, d = v
            l = logs[i]
            e = crest(i, x + (i * 5 + int((d + i) / 4) * 7) % 3 - 1)
            up = normal(l, e)[1]
            shadow = lit(x, h + .4, d, .0, 40, i)
            covered = (g[int(h * FINE) + 8:, int(x * FINE)] >= 0).any()
            if shadow is None and covered:
                px[sx, sy] = rgb(BARK[3]) if l.bark[e] else rgb(WOOD[2])
            elif shadow is None:
                k = 5 if up > .93 else 4 if up > .75 else 3 if up > .45 else 2
                mid = (l.pts[:, 0].min() + l.pts[:, 0].max()) / 2
                if any(abs(x - mid - a) < .5 and b < d - l.front < b + c for a, b, c in l.marks):
                    k -= 1 if k < 5 else 2
                px[sx, sy] = rgb(BARK[k]) if l.bark[e] else rgb(WOOD[4 if k > 3 else 3 if k > 2 else 2])
            else:
                inside = d - l.front
                k = 3 if inside < 5 else 2 if inside < 13 else 1
                px[sx, sy] = rgb(BARK[k]) if l.bark[e] else rgb(WOOD[max(0, k - 1)])
        elif v[0] == "post":
            _, j, h, d = v
            c, pd, r, ph = POSTS[j]
            if h > ph - step * K - .3:
                px[sx, sy] = rgb(WOOD[2])
            else:
                o = (x - c) / r
                k = 4 if abs(o) < .45 else 3 if abs(o) < .75 else 2
                if j > 1:
                    k -= 1
                if h < 4:
                    k -= 1
                if h < 1.5:
                    k -= 1
                px[sx, sy] = rgb(BARK[max(0, k)])
        else:
            d = v[1]
            if LEFT - 1 <= x <= RIGHT + 1 and 0 <= d <= LENGTH:
                px[sx, sy] = rgb(BARK[0])
    # Обводка: на стыке двух тел темнеет дальнее
    # Узкая щель между верхними поленьями: в глубине темно, а не трава
    logpx = {q for q, v in what.items() if v[0] in ("face", "side")}
    for sy in range(ground - 28):
        for sx in range(LEFT, RIGHT):
            if (sx, sy) not in logpx and px[sx, sy][3] == 0:
                a = any((sx - t, sy - 3) in logpx for t in (1, 2))
                b = any((sx + t, sy - 3) in logpx for t in (1, 2))
                if a and b:
                    px[sx, sy] = rgb(BARK[1])
    out = im.copy()
    rims = [rgb(c) for c in BARK]
    o = out.load()

    def key(v):
        return None if v is None or v[0] == "ground" else (v[0] == "post", v[1])
    for (sx, sy), v in what.items():
        k = key(v)
        if k is None:
            continue
        for nx, ny in ((sx + 1, sy), (sx - 1, sy), (sx, sy - 1), (sx, sy + 1)):
            n = what.get((nx, ny))
            if v[0] == "post" and n and n[0] == "post" and v[1] < 2 <= n[1]:
                o[sx, sy] = rgb(BARK[1])
                break
            if key(n) is None and (px[nx, ny][3] == 0 if n else True):
                o[sx, sy] = rgb(BARK[1])
                break
            if n and v[0] == n[0] == "side" and ny == sy and n[1] < v[1]:
                o[sx, sy] = rgb(BARK[1])
                break
            if n and v[0] == n[0] == "face" and n[1] > v[1] and px[nx, ny] not in rims and px[sx, sy] not in rims:
                o[sx, sy] = rgb(BARK[1])
                break
            if n and v[0] == "side" and n[0] == "face" and key(n) != k and ny < sy:
                o[sx, sy] = rgb(BARK[1])   # тень под лежащим сверху
                break
            if n and key(n) not in (None, k) and v[-1] > n[-1] + .6 and v[0] == "side" and ny == sy:
                o[sx, sy] = rgb(BARK[2 if px[sx, sy] in rims[2:4] else 1])
                break
    # Полоска бока уже трёх пикселей — это тело в глубине щели, а не щепка
    for sy in range(HEIGHT):
        for sx in range(1, WIDTH - 3):
            v = what.get((sx, sy))
            if v and v[0] == "side" and key(what.get((sx - 1, sy))) != key(v):
                n = next(t for t in range(1, WIDTH) if key(what.get((sx + t, sy))) != key(v))
                if n < 3:
                    for t in range(n):
                        if o[sx + t, sy] != rgb(BARK[1]):
                            o[sx + t, sy] = rgb(BARK[2])
    # Тень на земле: повторяет низ предмета, у касания гуще
    solid = {(x, y) for x in range(WIDTH) for y in range(HEIGHT) if o[x, y][3]}
    for sx in range(WIDTH):
        low = [max((y for y in range(HEIGHT) if (x, y) in solid), default=None) for x in range(max(0, sx - 3), min(WIDTH, sx + 4))]
        low = [v for v in low if v is not None]
        side = max(0, 5 - sx, sx - 90)
        for sy in range(HEIGHT):
            if (sx, sy) in solid or not low:
                continue
            if ground - 21 + side * 3 <= sy <= min(max(low) + 7, ground + 7) - side:
                own = max((y for y in range(HEIGHT) if (sx, y) in solid), default=0)
                o[sx, sy] = (0, 0, 0, 120) if 0 < sy - own <= 2 else (0, 0, 0, 65)
    return out


SEED = 4          # укладка выбрана глазами: плотная, с ровным верхом


def woodpile():
    c = Canvas(WIDTH, HEIGHT)
    c.im.paste(render(stack(SEED, 45)))
    c.has_top = True
    c.save("woodpile")
