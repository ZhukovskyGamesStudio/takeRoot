"""Дворовая кошка в профиль: скелет из суставов, голова нарисована руками, остальное красится по форме.
Пропорции и шаг сняты с фото идущей полосатой кошки (Wikimedia Commons). Нос — круп 32 px (64 px на метр).
x вправо (нос), h вверх от земли. Запуск из корня: python Tools/ArtGeneration/cat.py [папка] [кадры]"""
import math
import sys
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image
from pixels import SHADOW, color, save

OUT = "Assets/Sprites/Generated/Animals/Cat"
WIDTH, HEIGHT, GROUND, MIDDLE = 72, 44, 37, 38
FINE = 4          # точек на сторону пикселя
GREY = {"k": "2a2528", "d": "463f3f", "s": "5d5550", "b": "7b7267", "l": "978d7c", "h": "b0a590",
        "w": "cdc4b0", "v": "9c9282", "i": "8f6a62", "n": "a5675f", "e": "c6b04c", "K": "17141a", "f": "4b4443", "F": "37302f"}
GINGER = {"k": "3a211b", "d": "7f4729", "s": "8a5332", "b": "a86d40", "l": "bf8850", "h": "dfab68",
          "w": "dccfb6", "v": "b39878", "i": "a5695c", "n": "b0675c", "e": "d2c95a", "K": "1b1416", "f": "70402a", "F": "522d22"}
# Голова смотрит вправо: ближнее ухо сзади, дальнее выглядывает перед ним. Точка крепления — левый нижний угол
HEAD = ("..k...k...",
        ".klk.ksk..",
        ".klikksk..",
        "kllldllkk.",
        "kldlldllk.",
        "klllllKelk",
        "ksblllllwn",
        ".ksbblwwwk",
        "..kssvvkk.",
        "...kkkk...")

# Морда опущена к земле
EATING = ("..k..kk....",
          ".klkksk....",
          ".klikssk...",
          "klllllllk..",
          "kldldlldlk.",
          "kblllllllk.",
          ".kbbllKellk",
          "..ksblllwwk",
          "...kksvwwn.",
          ".....kkkk..")
# Спит: уши прижаты, глаз закрыт
SLEEPING = ("...k...k...",
            "..klk.ksk..",
            "..klk.ksk..",
            "..klikksk..",
            ".kllllllsk.",
            "klllldlldlk",
            "klllllllllk",
            "kllllllllll",
            "kbllKKlllln",
            "ksbblllwwwk",
            ".ksbbvwwwk.",
            "..kkkkkkk..")


def blob(points):
    """Цепочка кругов разного радиуса: тело, нога, хвост."""
    def inside(x, h):
        out = np.zeros(x.shape, bool)
        for (x0, h0, r0), (x1, h1, r1) in zip(points, points[1:]):
            dx, dh = x1 - x0, h1 - h0
            t = np.clip(((x - x0) * dx + (h - h0) * dh) / max(1e-6, dx * dx + dh * dh), 0, 1)
            out |= np.hypot(x - x0 - dx * t, h - h0 - dh * t) <= r0 + (r1 - r0) * t
        return out
    return inside


def curve(points, n=6):
    """Плавная линия через точки (x, h, радиус)."""
    p = [points[0], *points, points[-1]]
    out = []
    for i in range(1, len(p) - 2):
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
                             for a, b, c, d in zip(*p[i - 1:i + 3])))
    return out + [points[-1]]


def joint(a, b, upper, lower, bend):
    """Сустав между точками a и b. bend: 1 — сгиб вперёд, -1 — назад."""
    dx, dh = b[0] - a[0], b[1] - a[1]
    full = max(0.01, math.hypot(dx, dh))
    dist = min(full, upper + lower - 0.01)
    k = (upper ** 2 - lower ** 2 + dist ** 2) / (2 * dist)
    side = math.sqrt(max(0, upper ** 2 - k ** 2))
    ux, uh = dx / full, dh / full
    return a[0] + ux * k - uh * side * bend, a[1] + uh * k + ux * side * bend


class Cat:
    def __init__(self, tones=GREY):
        self.tones, self.px, self.layer, self.far_paws = tones, {}, {}, []

    def fill(self, shape, name, drop=0.0):
        """Пиксели, закрытые фигурой хотя бы наполовину. drop — насколько слой ниже на экране (ближе к зрителю)."""
        y, x = np.mgrid[0:HEIGHT * FINE, 0:WIDTH * FINE]
        hit = shape((x + 0.5) / FINE - MIDDLE, GROUND - (y + 0.5) / FINE + drop)
        part = hit.reshape(HEIGHT, FINE, WIDTH, FINE).mean((1, 3))
        out = {(int(x), int(y)) for y, x in zip(*np.where(part >= 0.5))}
        for p in out:
            self.layer[p] = name
        return out

    def far_leg(self, points, paw):
        for x, y in self.fill(blob(points), "far", -1):
            self.px[x, y] = "f"
        self.paw(paw, -1, "v", "far")

    def paw(self, at, drop, tone, name):
        """Носочек: белый до самого переднего края, тёмная только подошва."""
        x, h = at
        cells = self.fill(blob([(x - 0.7, h + 1.5, 1.5), (x + 1.4, h + 1.3, 1.3)]), name, drop)
        for p in cells:
            self.px[p] = tone
        if name == "far":
            self.far_paws.append(cells)

    def near_leg(self, points, paw, thigh, rings):
        cells = self.fill(blob(points), "leg", 1)
        right = {}
        for x, y in cells:
            right[y] = max(right.get(y, 0), x)
        for x, y in cells:
            edge = right[y] - x
            self.px[x, y] = "d" if y in rings else "s" if edge <= (1 if y > thigh else 2) and y > thigh - 4 else "b"
        self.paw(paw, 1, "w", "leg")
        return cells

    def body(self, line, stripes):
        cells = self.fill(blob(line), "body")
        cols = {}
        for x, y in cells:
            cols.setdefault(x, []).append(y)
        # Бугорок в пару столбцов на ровной спине дрожит от кадра к кадру
        xs = sorted(cols)
        for i in range(1, len(xs) - 1):
            n = next((n for n in range(i, min(i + 4, len(xs) - 1)) if min(cols[xs[n + 1]]) > min(cols[xs[i]])), None)
            if n is not None and min(cols[xs[i - 1]]) > min(cols[xs[i]]) and all(min(cols[xs[k]]) == min(cols[xs[i]]) for k in range(i, n + 1)):
                for k in range(i, n + 1):
                    p = (xs[k], min(cols[xs[k]]))
                    cols[xs[k]].remove(p[1])
                    cells.discard(p)
                    del self.layer[p]
                    self.px.pop(p, None)
        for x, ys in cols.items():
            top, size = min(ys), max(ys) - min(ys) + 1
            for y in ys:
                k = (y - top) / size
                self.px[x, y] = "l" if k < 0.36 else "b" if k < 0.72 else "s"
        for x, start, end, lean in stripes:
            px = round(x + MIDDLE)
            if px not in cols:
                continue
            top = min(cols[px])
            for k in range(start, end):
                p = (px + round(lean * k), top + k)
                if p in cells and self.px.get(p) in "lbs":
                    self.px[p] = "d"
        return cells

    def tail(self, points, rings):
        line = curve(points)
        cells = self.fill(blob(line), "tail")
        for x, y in cells:
            at = min(range(len(line)), key=lambda i: math.hypot(line[i][0] + MIDDLE - x - 0.5, GROUND - line[i][1] - y - 0.5)) / len(line)
            self.px[x, y] = "d" if at > 0.9 or any(abs(at - r) < 0.05 for r in rings) else "l" if (x, y - 1) not in cells else "b"

    def head(self, x, h, rows=HEAD):
        x0, y0 = round(x + MIDDLE), round(GROUND - h) - len(rows)
        for j, row in enumerate(rows):
            for i, c in enumerate(row):
                if c != ".":
                    self.px[x0 + i, y0 + j], self.layer[x0 + i, y0 + j] = c, "head"

    def image(self, shadow):
        im = Image.new("RGBA", (WIDTH, HEIGHT), (0, 0, 0, 0))
        px = im.load()
        # Огрызок дальнего носка, выглянувший из-за ближней ноги, вспыхивал бы светлой точкой
        for cells in self.far_paws:
            seen = [p for p in cells if self.layer.get(p) == "far" and self.layer.get((p[0], p[1] + 1)) == "far"]
            if len(seen) < 5:
                self.px.update({p: "f" for p in cells if self.layer.get(p) == "far"})
        # Одинокий пиксель на краю — мусор счёта
        for (x, y) in [p for p in self.px if self.layer[p] != "head"]:
            if sum((x + a, y + b) in self.px for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))) < 2:
                del self.px[x, y], self.layer[x, y]
        x0, x1, y0 = shadow
        for y in range(HEIGHT):
            for x in range(WIDTH):
                a, b = (x0 + x1) / 2 + MIDDLE, (x1 - x0) / 2
                if ((x + 0.5 - a) / b) ** 2 + ((y + 0.5 - GROUND - y0) / 2.6) ** 2 <= 1:
                    px[x, y] = SHADOW
        for (x, y), c in self.px.items():
            name = self.layer[x, y]
            near = [self.layer.get((x + a, y + b)) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))]
            if None in near and name != "head":
                c = "k" if c not in "wv" or near[2] is None or near[1] is None else c
                if name == "far":
                    c = "F" if c == "k" else c
            elif name == "leg" and near[0] == "far" or name == "leg" and near[1] == "far":
                c = "d" if c not in "wv" else c
            px[x, y] = color(self.tones[c])
        return im


# Полоса на боку: столбец, начало и конец от спины, наклон
STRIPES = ((-14, 2, 5, 0), (-11, 1, 7, -0.3), (-8, 1, 4, 0), (-6, 2, 8, -0.15), (-3, 1, 6, 0), (0, 1, 3, 0), (1, 4, 8, 0.2), (4, 1, 5, 0), (7, 2, 7, 0.2))


def tail_at(x=0.0, h=0.0, tip=0.0):
    return [(-14 + x, 16.5 + h, 1.9), (-18 + x, 15 + h, 1.7), (-22 + x, 11 + h / 2, 1.6), (-26 + x, 10.5 + tip / 2, 1.5), (-28.5 + x, 12.5 + tip, 1.3)]


def standing(feet, bob=0.0, head=(7, 15), tail=None, breath=0.0, rear=0.0, front=0.0, push=0.0, pull=0.0, arch=0.0, neck=(3.5, 3.5, 3.6), tones=GREY, rows=HEAD, shadow=(-15, 13, 0.5)):
    """feet: (x, подъём, пятка вверх 0…1) — ближняя задняя, ближняя передняя, дальняя задняя, дальняя передняя.
    rear, front — насколько выше круп и плечи; push, pull — сдвиг крупа и плеч вперёд; arch — горб спины."""
    c = Cat(tones)
    hip, shoulder = (-10.5 + push, 13.5 + bob + rear), (6 + pull, 12.5 + bob + front)

    def hind(f, dx):
        x, h, lift = f
        turn = math.radians(122 - 46 * lift)      # плюсна: стоит почти отвесно, на толчке валится вперёд
        ankle = (x - 0.4 + 4.6 * math.cos(turn), h + 1.2 + 4 * math.sin(turn))
        # Колено выступает ненамного: сильный сгиб на такой мелкой ноге слипается в плиту
        part = 0.57 * math.hypot(hip[0] + dx - ankle[0], hip[1] - 1 - ankle[1])
        k = joint((hip[0] + dx, hip[1] - 1), ankle, part, part, 1)
        return [(hip[0] + dx, hip[1], 4.3), (*k, 2.7), (*ankle, 1.5), (x - 0.4, h + 1.4, 1.5)]

    def fore(f, dx):
        x, h, _ = f
        wrist = (x - 0.5 - 0.25 * h, h + 2.2)
        e = joint((shoulder[0] + dx, shoulder[1]), wrist, 5.3, 5.4, -1)
        return [(shoulder[0] + dx, shoulder[1], 3.0), (*e, 1.9), (*wrist, 1.5), (x - 0.2, h + 1.3, 1.5)]
    c.far_leg(hind(feet[2], 1), feet[2][:2])
    c.far_leg(fore(feet[3], 0.5), feet[3][:2])
    c.tail(tail or tail_at(push, bob + rear), (0.5, 0.68, 0.84))
    line = curve([(-11.8 + push, 14.8 + bob + rear, 4.3), (-8.5 + push, 15.4 + bob + rear, 4.5), (-3 + (push + pull) / 2, 14.7 + arch + bob + (rear + front) / 2, 4.5 + breath), (3.5 + pull, 14.8 + bob + front, 4.9 + breath),
                  (8 + pull, 15.8 + bob + front, 4.1), (head[0] + neck[0], head[1] + neck[1] + bob, neck[2])])
    c.body(line, [(x + (push if x < -8 else pull if x > 2 else (push + pull) / 2), *rest) for x, *rest in STRIPES])
    belly = round(GROUND - 9 - bob)
    c.near_leg(hind(feet[0], 0), feet[0][:2], belly, ())
    c.near_leg(fore(feet[1], 0), feet[1][:2], belly, (belly, belly + 3) if rows is HEAD else ())
    c.head(head[0], head[1] + bob, rows)
    return c.image(shadow)


STAND = (-12, 0, 0), (5.5, 0, 0), (-7.5, 0, 0), (9.5, 0, 0)


def step(phase, reach=4.6, high=2.6):
    """Стопа за шаг: две трети цикла едет назад по земле, потом переносится вперёд."""
    phase %= 1
    if phase < 0.64:
        return reach - 2 * reach * phase / 0.64, 0, max(0, (phase - 0.42) / 0.37)
    t = (phase - 0.64) / 0.36
    return -reach + 2 * reach * (0.5 - 0.5 * math.cos(math.pi * t)), high * math.sin(math.pi * t), max(0, 0.6 - t)


def walk(i, tones, count=8):
    t = i / count

    def foot(x, phase):
        dx, h, lift = step(phase)
        return x + dx, h, lift
    wave = math.sin(2 * math.pi * t)
    return standing([foot(-11, t), foot(6.5, t - 0.25), foot(-10, t + 0.5), foot(7.5, t + 0.25)], bob=0.35 * math.cos(4 * math.pi * t),
                    head=(7, 14.6 + 0.5 * math.sin(4 * math.pi * t)), tail=tail_at(0, 0, 1.2 * wave), tones=tones)


# Бег: (ближняя задняя, ближняя передняя, дальняя задняя, дальняя передняя), круп и плечи, горб, голова
RUN = ((((-24, 6, 2), (15, 5, 0), (-26.5, 8.5, 2), (17, 7, 0)), dict(push=-1.5, pull=1.5, arch=-0.6, bob=0.5, head=(9, 15))),
       (((-20.5, 7, 2), (12, 0, 0), (-22.5, 9.5, 2), (8.5, 0, 0)), dict(push=-0.5, pull=1, rear=1, front=-1, bob=0, head=(8.5, 13.5))),
       (((-6, 4, 1), (4, 0, 0), (-12.5, 6, 1.4), (1, 1, 0)), dict(push=1, pull=0.5, arch=1, rear=0.8, front=-0.6, head=(8, 13.5))),
       (((4, 2, 0), (-5, 4, 0), (7, 3.5, 0), (-2, 5.5, 0)), dict(push=2.5, pull=-0.5, arch=1.8, rear=-0.2, bob=1, head=(7, 15))),
       (((-3, 0, 0), (5, 6, 0), (0, 0, 0), (8, 7, 0)), dict(push=2, pull=0, arch=1.2, rear=-1, front=0.5, head=(7.5, 15.5))),
       (((-14, 0, 1.4), (12, 6, 0), (-11, 0, 1), (14.5, 7.5, 0)), dict(push=0, pull=1, rear=-0.5, front=1, head=(8.5, 16))))


def run(i, tones):
    feet, pose = RUN[i]
    x, h = pose["push"], pose.get("bob", 0) + pose.get("rear", 0)
    k = (0, 0.6, 1, 0.5, -0.5, -0.8)[i]
    up = (5, 4, 2, 0, 1, 3)[i]       # хвост не идёт вдоль вытянутой задней ноги, иначе хвостов два
    tail = [(-13.5 + x, 15.6 + h, 1.9), (-18 + x, 16.5 + h + k + up / 2, 1.7), (-22 + x, 16.5 + k + up, 1.6), (-26 + x, 15.5 - k + up, 1.5), (-29 + x, 16 - 2 * k + up, 1.3)]
    return standing(feet, tail=tail, tones=tones, **pose)


def eating(i, tones):
    return standing(((-11.5, 0, 0), (7, 0, 0), (-7.5, 0, 0), (10, 0, 0)), head=(9.5, 1.6 - i), rear=-1, front=-3.2, pull=0.5, arch=0.4, neck=(3, 6, 2.9),
                    tail=tail_at(0, -1, -2 + 2 * i), tones=tones, rows=EATING)


def sleeping(breath, tones):
    """Клубком: спина дугой, хвост обёрнут вперёд, морда лежит на нём."""
    c = Cat(tones)
    c.body(curve([(-8.5, 5.8, 5.6), (-3, 6.2 + breath, 5.9 + breath * 0.5), (5.5, 4.6, 4.6)]), ((-11, 1, 4, -0.3), (-7, 1, 5, -0.2), (-4, 1, 3, 0), (-1, 1, 7, 0), (3, 1, 3, 0.2)))
    thigh = c.fill(blob([(-8, 4.5, 4.6), (-5, 3.4, 3.4)]), "body")
    for x, y in thigh:
        c.px[x, y] = "s" if (x, y - 1) not in thigh or (x + 1, y) not in thigh else "b"
    c.tail([(-14, 5, 1.6), (-12.5, 2, 1.8), (-6, 0.9, 1.8), (1, 0.7, 1.7), (7, 1, 1.5)], (0.3, 0.5, 0.7))
    for y in range(GROUND - 12, GROUND - 2):     # тень головы на боку
        for x in range(MIDDLE, MIDDLE + 5 + (y - GROUND + 12) // 3):
            if c.layer.get((x, y)) == "body" and (x - MIDDLE - 9) ** 2 + (y - GROUND + 4) ** 2 < 78:
                c.px[x, y] = "s"
    c.head(3, 1, SLEEPING)
    return c.image((-17, 15, 0))


FRAMES = {"cat_idle_0": lambda t: standing(STAND, tones=t),
          "cat_idle_1": lambda t: standing(STAND, breath=0.35, tail=tail_at(0, 0, 2), tones=t)}
FRAMES.update({f"cat_walk_{i}": lambda t, i=i: walk(i, t) for i in range(8)})
FRAMES.update({f"cat_eat_{i}": lambda t, i=i: eating(i, t) for i in range(2)})
FRAMES.update({f"cat_sleep_{i}": lambda t, i=i: sleeping(0.5 * i, t) for i in range(2)})
FRAMES.update({f"cat_run_{i}": lambda t, i=i: run(i, t) for i in range(6)})

if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    for folder, prefix, tones in ((out, "cat", GREY), (out + "Ginger", "cat_ginger", GINGER)):
        for name in sys.argv[2:] or FRAMES:
            save(FRAMES[name](tones), f"{folder}/{name.replace('cat', prefix, 1)}.png", pivot=(MIDDLE / WIDTH, round((HEIGHT - GROUND) / HEIGHT, 4)))
