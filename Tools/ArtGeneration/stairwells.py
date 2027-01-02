"""Лестницы подъездов, школ и подвалов: два марша с площадкой между этажами. Запуск из корня:
python Tools/ArtGeneration/stairwells.py [папка]

Марши уходят от нас вглубь, рядом друг с другом, площадка у дальней стены. Глубина и высота, как у стен, 1:1 к клетке:
точка на глубине d и высоте h видна на строке d + h. Первый марш поднимается от нас: видны и проступи, и подступенки.
Второй поднимается к нам, поэтому сжат: от каждой проступи остаётся полоска. Бока маршей и плоскость перил вдоль взгляда
не видны вовсе, от перил виден поручень сверху и стойка у начала.

Каждая часть лежит в нескольких рисунках одного размера: сама лестница, крашеные края ступеней и перила. Края и перила
серые, цвет им даёт игра, один на весь подъезд. Тень на полу под лестницей отдельно: над проёмом она не нужна."""
import glob
import hashlib
import os
import re
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного

OUT = "Assets/Sprites/Generated/Stairs"
CELL = 32
RUN, LANDING = 5 * CELL, 2 * CELL
DEPTH = RUN + LANDING
HALF = 3 * CELL
STEPS = 9
TREAD = RUN // (STEPS - 1)
RAIL = 50
# Толщина плиты марша и площадки, видна только с торца
SLAB = 15
# Стена над площадкой срезана на этой высоте, сам срез глубиной в CUT_DEPTH
WALL, CUT_DEPTH = 20, 23
# Толщина перекрытия и верх крашеной панели на стене, считая от площадки
FLOOR, PANEL = 21, 14
BASE, SIDE, RAILS, TURN, SHADE = "", "_side", "_rail", "_turn", "_shade"


def rgb(c):
    return np.array([int(c[i:i + 2], 16) for i in (0, 2, 4)], float)


def noise(*key):
    return hashlib.md5(repr(key).encode()).digest()[0] / 255


def level(step):
    """Высота верха ступени с номером step, считая с нуля; последняя вровень с площадкой."""
    return round(HALF * (step + 1) / STEPS)


class Kind:
    """Чем один вид отличается от другого. tread и riser — бетон ступеней, side — ширина краски у краёв, 0 — не крашено."""
    def __init__(self, name, width, tread, riser, side=7, speck=0.0, tile=0, strip=None, grille="bars", rail=6, wall="6f6a63", worn=0.05, chips=False, curb=None):
        self.name, self.width = name, width * CELL
        self.tread, self.riser, self.side = rgb(tread), rgb(riser), side
        self.speck, self.tile, self.strip, self.grille, self.rail = speck, tile, rgb(strip) if strip else None, grille, rail
        self.curb = rgb(curb) if curb else None
        self.wall, self.worn, self.chips = rgb(wall), worn, chips
        self.gap = 20 if width == 5 else 24
        self.lane = (self.width - self.gap) // 2


class View:
    """Собирает тела и для каждого пикселя находит, во что упёрся взгляд: ближе то, что выше."""
    def __init__(self, kind, height):
        self.k, self.w, self.h = kind, kind.width, height
        self.top = np.full((height, self.w), -1e9)
        self.images = {layer: np.zeros((height, self.w, 4)) for layer in (BASE, SIDE, RAILS)}

    def put(self, x, sy, h, c, layer=BASE, alpha=255):
        if not (0 <= x < self.w and 0 <= sy < self.h) or h < self.top[sy, x]:
            return
        self.top[sy, x] = h
        for image in self.images.values():
            image[sy, x] = 0
        # Глубже в пролёте темнее
        deep = 1 - 0.42 * min(1, max(0, -h) / HALF)
        self.images[layer][sy, x] = [*np.clip(np.asarray(c) * deep, 0, 255), alpha]

    def box(self, x0, x1, h0, h1, d0, d1, top, front):
        """top(x, d) и front(x, h) возвращают цвет или пару «цвет, слой»."""
        for x in range(x0, x1):
            for d in range(d0, d1):
                self.paint(x, d + h1, h1 + 0.001, top(x, d))
            for h in range(h0, h1):
                self.paint(x, d0 + h, h, front(x, h))

    def paint(self, x, sy, h, c):
        if c is not None:
            color, layer = c if isinstance(c, tuple) else (c, BASE)
            self.put(x, sy, h, color, layer)

    def save(self, name, folder, turn=None):
        """turn — с какой строки перила рисуются поверх идущего: там они ближе к нам, чем площадка."""
        if turn:
            self.images[TURN] = np.zeros_like(self.images[RAILS])
            self.images[TURN][turn:] = self.images[RAILS][turn:]
            self.images[RAILS][turn:] = 0
        for layer, image in self.images.items():
            if image[..., 3].any():
                Image.fromarray(image[::-1].round().astype("uint8"), "RGBA").save(f"{folder}/{name}{layer}.png")


PAINT = 176.0
CUT, CUT_EDGE, CUT_MIDDLE = rgb("463e34"), rgb("8b8175"), rgb("5d5040")
# Высота торца верхнего марша
END = 13


def is_side(k, x, x0, x1):
    return k.side and (x < x0 + k.side or x >= x1 - k.side)


def concrete(k, base, x, y, seed, is_tiled=True):
    """Мозаичный бетон: мягкие пятна и редкая крошка."""
    c = base * (1 + 0.035 * (noise(seed, x // 9, y // 5) - 0.5))
    if k.speck and noise("s", seed, x, y) < k.speck:
        c = c * (1.12 if noise("t", seed, x, y) > 0.5 else 0.87)
    if k.tile and is_tiled and x % k.tile == 0:
        c = c * 0.86
    return c


def add_flight(v, x0, x1, base, goes_away, first=0):
    """Марш от высоты base. goes_away — поднимается от нас."""
    k = v.k
    for step in range(first, STEPS - 1):
        h1, h0 = base + level(step), base + (level(step - 1) if step else 0)
        d0 = step * TREAD if goes_away else RUN - (step + 1) * TREAD
        d1 = d0 + TREAD
        # Нос ступени смотрит туда, откуда поднимаются
        nose, back = (lambda d: d - d0, lambda d: d1 - 1 - d) if goes_away else (lambda d: d1 - 1 - d, lambda d: d - d0)
        seed = (k.name, step, goes_away)

        def top(x, d):
            n, b = nose(d), back(d)
            light = 1.12 if n == 0 else 1.08 if n < 3 else 1.0
            if not goes_away:
                # Видна полоска у дальнего носа: она на свету, ближе к нам её накрывает тень следующей ступени
                light = 1.13 if n < 1 else 0.74 if n == TREAD - level(0) - 1 and step < STEPS - 2 else 1.0
                light *= 0.84 + 0.035 * step
            # В углу под следующей ступенью тень
            light *= 0.8 if b == 0 and goes_away else 0.91 if b in (1, 2) and goes_away else 1
            if is_side(k, x, x0, x1):
                edge = x in (x0 + k.side - 1, x1 - k.side)
                return np.full(3, PAINT * light * (0.86 if edge else 1)), SIDE
            if k.strip is not None and goes_away and 2 <= n < 4:
                return k.strip * light
            c = concrete(k, k.tread, x, d, seed) * light
            half, shift = 13 + 8 * noise(seed, "w"), 10 * noise(seed, "c") - 5
            away = ((x - (x0 + x1) / 2 - shift) / half) ** 2 + ((n - 6) / 5) ** 2
            worn = k.worn if goes_away and step % 4 != 1 and away < 1 else 0
            chip = k.chips and goes_away and step in (1, 4, 6) and n < 2 and 0 <= x - x0 - (14, 0, 0, 0, 41, 0, 27)[step] < 5 - n
            return c * (0.62 if chip else 1 + (worn if away < 0.5 else worn / 2))

        def front(x, h):
            under = h1 - 1 - h
            light = 0.62 if under == 0 else 0.84 if under in (1, 2) else 0.9 if h == h0 else 1
            if is_side(k, x, x0, x1):
                return np.full(3, PAINT * 0.74 * light), SIDE
            # Швы только на проступях: сплошной линией через весь марш они делают из него дорожку
            light *= 0.72 if k.tile and goes_away and step == 0 and h == h0 else 1
            return concrete(k, k.riser, x, h, seed, False) * light

        low = h0 if goes_away else (h1 - END if step == STEPS - 2 else h0)
        v.box(x0, x1, low, h1, d0, d1, top, front if goes_away or step < STEPS - 2 else end_face(k, x0, x1, h1))
    # Тень от боковых краёв: между маршем и стеной или щелью
    return v


def end_face(k, x0, x1, h1):
    """Торец верхнего марша у пола следующего этажа: светлое ребро плиты, под ним тень и бетон темнее ступеней."""
    def front(x, h):
        y = h1 - 1 - h
        edge = 0.8 if x in (x0, x1 - 1) else 1
        # Сколы: ребро выкрошилось, под ним виден тёмный бетон. У каждого вида на своём месте, в новостройке их ещё нет
        x = x + round(20 * noise(k.name, "chip")) - 10
        chip = 0 if k.name == "modern" else sum(size for place, width, size in ((13, 3, 1), (15, 5, 1), (k.lane - 22, 4, 2), (k.lane - 19, 7, 1)) if 0 <= x - x0 - place < width)
        if 6 - chip <= y < 6:
            return k.riser * 0.66 * edge
        if y < 6:
            return concrete(k, k.tread, x, h, "end", False) * (1.1 if y == 0 else 0.9) * edge
        return concrete(k, k.riser, x, h, "under", False) * (0.5 if y < 8 else 0.68 if y < END - 1 else 0.5) * edge
    return front


def add_landing(v, base):
    k = v.k

    def top(x, d):
        n = d - RUN
        light = 1.1 if n == 0 else 1.04 if n == 1 else 0.82 if d == DEPTH - 1 else 0.92 if d > DEPTH - 5 else 1
        if k.side and (d >= DEPTH - k.side or x < k.side or x >= v.w - k.side):
            inner = d == DEPTH - k.side or x in (k.side - 1, v.w - k.side)
            return np.full(3, PAINT * light * (0.86 if inner else 1)), SIDE
        if k.curb is not None and d >= DEPTH - 6:
            # Плинтус отделяет площадку от пола за ней
            return k.curb * (0.8 if d == DEPTH - 6 else 1.1 if d == DEPTH - 1 else 1)
        c = concrete(k, k.tread, x, d, (k.name, "landing")) * light
        return c * 0.86 if k.tile and d % k.tile == 0 else c

    def front(x, h):
        # Над первым маршем это его последний подступенок, дальше торец плиты
        if x >= k.lane:
            return k.riser * (0.62 if h == base - 1 else 0.8)
        light = 0.62 if h == base - 1 else 0.84 if h >= base - 3 else 1
        return (np.full(3, PAINT * 0.74 * light), SIDE) if is_side(k, x, 0, k.lane) else k.riser * light

    v.box(0, v.w, base - SLAB, base, RUN, DEPTH, top, front)


def rail_tone(i, width):
    return 70 if i in (0, width - 1) else 205 if i == width // 2 - 1 else 172 if i < width // 2 else 138


def add_rail(v, x0, base, goes_away, d0=0, d1=RUN, flat=False, has_post=True, thin=0, dim=1.0):
    """Поручень над маршем: виден сверху полосой, у начала под ним стойка."""
    k = v.k
    width = k.rail - thin

    def height(d):
        if flat:
            return base
        way = d / RUN if goes_away else 1 - d / RUN
        return base + HALF * way

    last = None
    for d in range(d0, d1):
        h = int(height(d) + RAIL)
        # На крутом месте между соседними точками видна и лицевая сторона поручня
        for sy in range(min(d + h, last + 1 if last is not None else d + h), d + h + 1):
            for i in range(width):
                v.put(x0 + i, sy, h + 0.5, np.full(3, rail_tone(i, width) * dim), RAILS)
        last = d + h
    if not has_post:
        return
    # Передний торец и стойка под ним
    h = int(height(d0))
    for x in range(width):
        for y in range(4):
            v.put(x0 + x, d0 + h + RAIL - 1 - y, h + RAIL - y, np.full(3, 96.0 if x in (0, width - 1) or y == 3 else 150.0), RAILS)
    for x in range(1, width - 1):
        for y in range(0, RAIL - 4):
            v.put(x0 + x, d0 + h + y, h + y + 0.5, np.full(3, 62.0 if x in (1, width - 2) else 112.0), RAILS)
    # Пятка стойки
    for x in range(width):
        v.put(x0 + x, d0 + h, h + 1, np.full(3, 58.0), RAILS)


def add_back_wall(v, base, is_open):
    """Стена, у которой стоит площадка: плинтус, полоса краски и срез, как у остальных срезанных стен дома."""
    k = v.k
    start = DEPTH + base
    for x in range(v.w):
        for y in range(WALL + CUT_DEPTH):
            if y < 10:
                c = rgb("3b342c") if y in (0, 9) else rgb("74695a") if y in (7, 8) else rgb("51473c")
            elif y < WALL:
                c = k.wall * (0.86 if y >= WALL - 2 else 1) * (1 + 0.03 * (noise("wall", x // 7, y // 3) - 0.5))
            else:
                n = y - WALL
                c = CUT_EDGE if n in (0, CUT_DEPTH - 1) else CUT_MIDDLE if 9 <= n < 13 else CUT
            # У свободного бока срез обведён кромкой, и полоса до неё не доходит, как на концах стен дома
            side = min(x if is_open else v.w, v.w - 1 - x)
            if y >= WALL and side < 8:
                c = CUT_EDGE if side < 2 else c if n in (0, CUT_DEPTH - 1) else CUT
            elif side == 0:
                c = c * 0.72
            v.put(x, start + y, base + 1 + y / 100, c)


def add_bracket(v, x0, base, wall=WALL):
    """Поручень площадки уходит в стену, у стены розетка."""
    for x in range(x0 - 1, x0 + v.k.rail + 1):
        for y in range(3):
            v.put(x, DEPTH + base + wall - 4 + y, base + 2 * RAIL, np.full(3, 62.0 if y != 1 else 96.0), RAILS)


def add_rail_turn(v, x0, x1, base):
    """Поручень на площадке: от одного марша к другому."""
    for x in range(x0, x1):
        for d in range(6):
            c = 70 if d in (0, 5) or x in (x0, x1 - 1) else 205 if d == 3 else 165
            v.put(x, RUN + 2 + d + base + RAIL, base + RAIL + 1, np.full(3, float(c)), RAILS)
        for y in range(3):
            v.put(x, RUN + 2 + base + RAIL - 1 - y, base + RAIL - 1, np.full(3, 120.0 if y < 2 else 70.0), RAILS)
    # Под поручнем два тонких прута и нижняя планка: это перила, а не проём двери
    k = v.k
    start, inner = RUN + 2 + base, (x0 + k.rail, x1 - k.rail + 1)
    for i in (1, 2):
        x = inner[0] + round((inner[1] - inner[0]) * i / 3) - 1
        for y in range(6, RAIL - 3):
            for n, c in enumerate((122.0, 66.0)):
                v.put(x + n, start + y, base + y + 2, np.full(3, c), RAILS)
    for x in range(*inner):
        for y, c in ((6, 66.0), (7, 120.0), (8, 148.0)):
            v.put(x, start + y, base + y + 3, np.full(3, c), RAILS)


def lanes(k):
    return (0, k.lane), (k.width - k.lane, k.width)


def rails(k):
    return k.lane - k.rail + 2, k.width - k.lane - 2


def up(k, is_open, is_corner=False):
    """Лестница наверх, как её видно на своём этаже. is_open — слева не стена, а проход,
    is_corner — стена слева кончается у площадки."""
    v = View(k, RUN + HALF + LANDING + RAIL)
    (a0, a1), (b0, b1) = lanes(k)
    add_wall_shade(v)
    add_flight(v, a0, a1, 0, True)
    add_landing(v, HALF)
    has_wall = k.width == 5 * CELL
    if has_wall:
        add_back_wall(v, HALF, is_open or is_corner)
    add_flight(v, b0, b1, HALF, False)
    left, right = rails(k)
    add_rail(v, left, 0, True)
    add_rail(v, right + 1, HALF, False, thin=1, dim=0.8)
    add_rail_turn(v, left, right + k.rail, HALF)
    for x, base, goes_away in [(k.width - k.rail, HALF, False)] + [(0, 0, True)] * is_open:
        add_rail(v, x, base, goes_away)
        # До стены над площадкой, а где она настоящая, до неё
        high = WALL if has_wall else RAIL - 6
        add_rail(v, x, HALF, True, RUN - 1, DEPTH - (RAIL - high + 2), True, False)
        add_bracket(v, x, HALF, high)
    if is_corner:
        add_rail(v, 0, HALF, True, RUN, DEPTH - (RAIL - WALL + 2), True)
        add_bracket(v, 0, HALF)
    return v


SHADOW = [22, 18, 18]


def add_wall_shade(v):
    """Под площадкой виден кусок стены, там темно."""
    under = RUN + HALF - SLAB
    for x in range(v.k.lane, v.w):
        for sy in range(DEPTH, under):
            v.images[BASE][sy, x] = [*SHADOW, 150 if sy >= under - 4 else 122]


def shade(k):
    """Тень на полу под вторым маршем и площадкой: к нам сужается справа и сходит на нет, край в два тона."""
    image = np.zeros((DEPTH, k.width, 4))
    for x in range(k.lane, k.width):
        for d in range(DEPTH):
            # Слева свет закрывает первый марш. Справа край косой, ступеньками по четыре пикселя
            far = max(0, DEPTH - 64 - d) // 4 * 4
            inside = k.width - 1 - x - far * 0.3
            way = min(1, max(0, d - 6) / 130)
            image[d, x] = [*SHADOW, round(way * 8) / 8 * 112 * (0 if inside < 0 else 0.5 if inside < min(4, far / 4) else 1)]
    return Image.fromarray(image[::-1].round().astype("uint8"), "RGBA")


def add_slit(v, base):
    """Щель между маршами: торец площадки, под ним полоска стены, дальше пол в темноте."""
    k = v.k
    wall = DEPTH - 2 * HALF
    for x in range(k.lane, k.width - k.lane):
        for sy in range(0, RUN + base - SLAB):
            edge = 0.8 if x in (k.lane, k.width - k.lane - 1) else 1
            c = k.wall * (0.5 if sy >= RUN + base - SLAB - 3 else 0.68) if sy >= wall else rgb("3c3836") * (0.75 + 0.25 * sy / wall)
            v.put(x, sy, base - SLAB - 1, c * edge)


def down(k, is_open, is_last, is_free=False):
    """Проём в полу: лестница снизу, как её видно с верхнего этажа. is_last — дальше наверх марша нет,
    is_free — и за проёмом не стена, а проход."""
    v = View(k, DEPTH + RAIL)
    (a0, a1), (b0, b1) = lanes(k)

    def wall(x, h):
        # Сверху торец перекрытия, под ним побелка нижнего этажа, у площадки начинается краска
        if h >= -FLOOR:
            return k.riser * (0.5 if h == -FLOOR else 0.72 if h > -3 else 0.82)
        # Чем выше к перекрытию, тем темнее, ровными ступенями
        light = 0.5 if h > -FLOOR - 5 else 0.6 if h > -FLOOR - 14 else 0.69 if h > -FLOOR - 28 else 0.78
        line = PANEL - HALF
        if line - 2 < h <= line:
            return k.wall * 0.62
        for place, up_to, length in ((0.2, 9, 11), (0.55, 24, 7), (0.83, 15, 13))[:1 if k.name == "modern" else 3]:
            # Потёртости: короткие светлые черты, нижняя короче
            y = h - line - up_to
            if y in (0, 1) and 0 <= x - int((place + 0.14 * noise(k.name, up_to) - 0.1) * v.w) - y * 2 < length - y * 4:
                light *= 1.14
        return (k.wall * 1.1 if h <= line else rgb("a39d92")) * light

    v.box(0, v.w, -HALF, 0, DEPTH, DEPTH + 1, lambda x, d: None, wall)
    add_slit(v, -HALF)
    add_landing(v, -HALF)
    add_flight(v, a0, a1, -2 * HALF, True)
    add_flight(v, b0, b1, -HALF, False)
    left, right = rails(k)
    add_rail(v, left, -2 * HALF, True)
    add_rail(v, right + 1, -HALF, False, thin=1, dim=0.8)
    add_rail_turn(v, left, right + k.rail, -HALF)
    # Край перекрытия вокруг проёма
    for d in range(DEPTH):
        for x in range(v.w):
            if x < 2 or x >= v.w - 2 or d >= DEPTH - 3:
                v.put(x, d, 0.2, k.riser * (0.6 if x in (1, v.w - 2) or d == DEPTH - 3 else 0.95))
    for x in range(0, k.width - k.lane):
        for y in range(3):
            v.put(x, y, 0.3, k.riser * (0.6 if y == 2 else 1.0))
    for x in [k.width - k.rail] + [0] * is_open:
        if is_last and not is_free:
            # До стены за проёмом: в подъезде она срезана низко, в школе целая
            high = WALL if k.width == 5 * CELL else RAIL
            add_rail(v, x, 0, True, 0, DEPTH - (RAIL - high + 2), True)
            add_bracket(v, x, 0, high)
        else:
            add_rail(v, x, 0, True, 0, DEPTH - (4 if is_free else 12), True)
    if is_last:
        add_guard(v, 0, right + 1)
        if is_free:
            add_far_guard(v, is_open)
        return v
    # Сверху нависает второй марш этого этажа
    for image in v.images.values():
        image[..., :3] *= 0.88 if k.name.startswith("basement") else 0.76
    return v


def add_guard(v, x0, x1):
    """Ограждение от стены до второго марша: первого на верхнем этаже уже нет. Единственное место, где решётка видна анфас."""
    k = v.k
    dot = lambda x, y, c: v.put(x, y, RAIL + 30 + y / 100 - 200 * (x > k.width - k.lane - 2), np.full(3, float(c)), RAILS)

    def bar(x, y0, y1):
        for y in range(y0, y1):
            dot(x, y, 128)
            dot(x + 1, y, 70)

    def across(y, tones):
        for x in range(x0, k.width - k.lane - 1):
            for i, c in enumerate(tones):
                dot(x, y + i, 70 if x == x0 else c)

    low, high = 7, RAIL - 5
    count = round((x1 - x0 - 8) / (11 if k.grille == "bars" else 15 if k.grille == "rhombs" else 9))
    places = [x0 + 3 + round((x1 - x0 - 8) * i / count) for i in range(count + 1)]
    if k.grille == "rhombs":
        # Узор посередине, а прутки не совпадают со стойкой нижнего марша
        places = [(x0 + x1) // 2 - 32 + 16 * i for i in range(5)]
    for i, x in enumerate(places):
        bar(x, 0 if i % 4 == 0 or i == len(places) - 1 else low, high)
    if k.grille == "rhombs":
        # В двух средних просветах ромб, приваренный к соседним пруткам
        for a, b in list(zip(places, places[1:]))[1:3]:
            left, right, middle = a + 1, b, (low + high - 5) // 2
            for x in range(left, right + 1):
                rise = 2 * min(x - left, right - x)
                # Боковые углы касаются прутков, вершины — перекладин
                is_corner, tip = min(x - left, right - x) == 1, int(abs(x - (left + right) / 2) < 1)
                for y in range(middle - rise - 1 - tip, middle + rise + 2 + tip):
                    if left < x < right and (is_corner or abs(y - middle - 0.5) > rise - 1):
                        dot(x, y, 138)
                if left < x < right and not is_corner and not tip:
                    dot(x, middle - rise - 2, 70)
    across(low - 2, (70, 120))
    if k.grille != "bars":
        across(high - 5, (70, 120))
    across(high, (70, 120, 150, 175, 205, 110))


def add_far_guard(v, is_open):
    """Ограждение по дальнему краю проёма, сходится с боковыми перилами в угловой стойке."""
    k = v.k
    start, high = DEPTH - 3, RAIL - 5
    dot = lambda x, y, c: v.put(x, start + y, 2 * RAIL + y / 100, np.full(3, float(c)), RAILS)
    last = k.width - k.rail
    corners = (0, last) if is_open else (last,)
    count = round((last - 4) / 9)
    for i in range(count):
        x = 3 + round((last - 6) * i / count)
        for y in range(0 if i % 4 == 0 else 7, high):
            dot(x, y, 112)
            dot(x + 1, y, 62)
    for low, tones in ((5, (66, 108)), (high - 5, (66, 108)), (high, (70, 110, 138, 160, 185, 104))):
        for x in range(last):
            for i, c in enumerate(tones):
                dot(x, low + i, 70 if x == 0 else c)
    # Угловая стойка закрывает стык
    for x, corner in ((x, c) for c in corners for x in range(k.rail)):
        # Боковой поручень приходит сюда на той же высоте, стойка под ним не видна
        for y in range(RAIL - 6, RAIL + 2):
            dot(corner + x, y, 66 if x in (0, k.rail - 1) or y in (RAIL - 6, RAIL + 1) else 190 if y > RAIL - 4 else 128)


KINDS = [
    # Пятиэтажки и девятиэтажки шестидесятых — восьмидесятых: мозаичный бетон, прутки, узкий поручень
    Kind("panel", 5, "92908a", "6a6762", speck=0.05, wall="7d8478"),
    # Дома 1950-х: светлая мраморная крошка, решётка с ромбами, толстый деревянный поручень
    Kind("stalin", 5, "a39a8b", "766d60", side=9, speck=0.04, grille="rhombs", rail=8, wall="9a8b6c"),
    # Новостройки: плитка с тёмной полосой от скольжения, краёв не красят, поручень из нержавейки
    Kind("modern", 5, "a5a29c", "6e6b67", side=0, tile=23, strip="77736d", wall="a9a59c", curb="555452"),
    # Школа и детский сад: широкие марши, частые прутки с двумя перекладинами
    Kind("school", 7, "96948d", "6c6a65", side=8, speck=0.07, grille="dense", rail=7, wall="8a9a92"),
    # Спуск в подвал: голый бетон
    Kind("basement", 5, "77746f", "504d49", side=0, speck=0.03, chips=True, worn=0.07, wall="5e5954", curb="3c3834"),
    Kind("basement_wide", 7, "77746f", "504d49", side=0, speck=0.03, chips=True, worn=0.07, wall="5e5954", curb="3c3834"),
]
# Слева от марша бывает проход, а не стена
OPEN = ("stalin", "basement", "basement_wide", "school")


def draw(kind, folder, suffix, is_open):
    up(kind, is_open).save(f"{kind.name}_up{suffix}", folder, RUN + HALF - 20)
    if not is_open:
        if kind.width == 5 * CELL:
            up(kind, False, True).save(f"{kind.name}_up_corner", folder, RUN + HALF - 20)
        shade(kind).save(f"{folder}/{kind.name}_up{SHADE}.png")
    for last in (False, True):
        down(kind, is_open, last).save(f"{kind.name}_down{'_last' if last else ''}{suffix}", folder)
    if kind.name == "school":
        down(kind, is_open, True, True).save(f"{kind.name}_down_free{suffix}", folder)


# Поручень и края ступеней: сочетания, какими красят подъезды
PAINTS = {
    "panel": (("5c4238", "70463a"), ("80503c", "4a6258"), ("424e68", "62605e"), ("967046", "48686e"), ("4a4c4a", "605446")),
    "stalin": (("966242", "704236"), ("764c36", "5a5042"), ("684034", "545c50")),
    "modern": (("969aa0", "808080"), ("54565a", "808080"), ("807a6e", "808080")),
    "school": (("b2956a", "46685c"), ("8e634c", "546476"), ("a5855d", "704a3e")),
}
NAMES = ("panel", "stalin", "modern", "school", "basement")
CONFIG = "Assets/Resources/Configs/LevelGenerationConfig.asset"
META = f"{OUT}/stairs_lower.png.meta"


def add_metas(folder):
    """Опорная точка посередине снизу: рисунок отражается на месте."""
    sample = open(META, encoding="utf8").read()
    for path in glob.glob(f"{folder}/*.png"):
        name = os.path.basename(path)[:-4]
        if name.startswith("stairs_") or os.path.exists(path + ".meta"):
            continue
        text = re.sub(r"(?m)^guid: .*", "guid: " + hashlib.md5(f"stairwell {name}".encode()).hexdigest(), sample)
        text = re.sub(r"  internalIDToNameTable:\n(?:  - .*\n(?:    .*\n)*)", "  internalIDToNameTable: []\n", text)
        text = re.sub(r"(?m)^  alignment: .*", "  alignment: 7", text)
        text = re.sub(r"    sprites:\n(?:    - .*\n(?:      .*\n)*)", "    sprites: []\n", text)
        open(path + ".meta", "w", encoding="utf8", newline="\n").write(text)


def write_config():
    def sprite(name):
        path = f"{OUT}/{name}.png.meta"
        if not os.path.exists(path):
            return "{fileID: 0}"
        return "{fileID: 21300000, guid: %s, type: 3}" % re.search(r"guid: (\w+)", open(path).read())[1]

    lines = ["  <Stairwells>k__BackingField:"]
    for kind in KINDS:
        for suffix in ("", "_open") if kind.name in OPEN else ("",):
            number = NAMES.index(kind.name.split("_")[0])
            lines += [f"  - <Kind>k__BackingField: {number}", f"    <IsOpen>k__BackingField: {int(bool(suffix))}"]
            lines.append(f"    <Shade>k__BackingField: {sprite(f'{kind.name}_up{SHADE}')}")
            for field, part in (("Up", "up"), ("UpCorner", "up_corner"), ("Down", "down"), ("DownLast", "down_last"), ("DownFree", "down_free")):
                lines.append(f"    <{field}>k__BackingField:")
                layers = (BASE, SIDE, RAILS, TURN) if part.startswith("up") else (BASE, SIDE, RAILS)
                lines += [f"    - {sprite(f'{kind.name}_{part}{suffix}{layer}')}" for layer in layers]
    lines.append("  <StairwellPaints>k__BackingField:")
    # Серый слой нарисован со средним тоном 128, на экране он на треть темнее названного цвета
    tone = lambda c: "{r: %.3f, g: %.3f, b: %.3f, a: 1}" % tuple(v * 1.44 / 255 for v in rgb(c))
    for name, paints in PAINTS.items():
        for rail, side in paints:
            lines += [f"  - <Kind>k__BackingField: {NAMES.index(name)}", f"    <Rail>k__BackingField: {tone(rail)}", f"    <Side>k__BackingField: {tone(side)}"]
    text = open(CONFIG, encoding="utf8").read()
    old = r"  <ApartmentStairs>.*\n  <ApartmentStairsOpening>.*\n|  <Stairwells>k__BackingField:\n(?:  - .*\n|    .*\n)*  <StairwellPaints>k__BackingField:\n(?:  - .*\n|    .*\n)*"
    text, count = re.subn(old, lambda m: "\n".join(lines) + "\n", text, count=1)
    assert count == 1
    text = re.sub(r"  <BasementStairs>.*\n", "", text)
    open(CONFIG, "w", encoding="utf8", newline="\n").write(text)


if __name__ == "__main__":
    folder = sys.argv[1] if len(sys.argv) > 1 else OUT
    for kind in KINDS:
        draw(kind, folder, "", False)
        if kind.name in OPEN:
            draw(kind, folder, "_open", True)
    if folder == OUT:
        add_metas(folder)
        write_config()
