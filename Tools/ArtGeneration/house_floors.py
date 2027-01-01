"""Полы домов: бетон и плитка подъездов, линолеум, паркет, крашеные доски, ламинат, плитка квартир. И порожки на стыке двух полов.
Запуск из корня: python Tools/ArtGeneration/house_floors.py [имя...]

Каждый пол — один лист, который сходится сам с собой на краях. На клетки его режет PatternTile. Масштаб честный: 64 пикселя на метр.
Пол спокойнее мебели: швы темнее поля не больше чем на 15–20%, соседние доски различаются на 2–4%. Пятен и трещин нет, они выдали бы повтор."""
import os
import random
import sys
import guard  # не даёт писать поверх нарисованного
import numpy as np
from PIL import Image

OUT = "Assets/Sprites/Generated/HouseFloors"
CELL = 32


def rgb(c):
    return np.array([int(c[i:i + 2], 16) for i in (0, 2, 4)], dtype=float)


class Floor:
    """Поле яркостей поверх основных цветов. Всё, что рисуется, заворачивается через край листа."""

    def __init__(self, columns, rows, base):
        self.width, self.height = columns * CELL, rows * CELL
        self.px = np.tile(rgb(base), (self.height, self.width, 1))

    def dot(self, x, y, k=None, color=None):
        x, y = x % self.width, y % self.height
        if color is not None:
            self.px[y, x] = rgb(color)
        if k is not None:
            self.px[y, x] *= k

    def rect(self, x0, y0, x1, y1, k=None, color=None):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.dot(x, y, k, color)

    def save(self, name):
        os.makedirs(OUT, exist_ok=True)
        Image.fromarray(np.clip(np.round(self.px), 0, 255).astype(np.uint8)).save(f"{OUT}/{name}.png")


def noise(seed, width, height, cells):
    """Плавный шум 0..1, который сходится на краях. cells — пятен по ширине листа."""
    rnd = np.random.RandomState(seed)
    down = max(1, round(cells * height / width))
    grid = rnd.rand(down, cells)
    y, x = np.arange(height) * down / height, np.arange(width) * cells / width
    i, j = y.astype(int), x.astype(int)
    fy, fx = ((v % 1) ** 2 * (3 - 2 * (v % 1)) for v in (y, x))
    near = grid[i][:, j] * (1 - fx) + grid[i][:, (j + 1) % cells] * fx
    far = grid[(i + 1) % down][:, j] * (1 - fx) + grid[(i + 1) % down][:, (j + 1) % cells] * fx
    return near * (1 - fy[:, None]) + far * fy[:, None]


def chips(f, rnd, count, tones, long=2):
    """Крошка: по одному-два пикселя, не ближе трёх друг к другу."""
    taken = set()
    while count > 0:
        x, y = rnd.randrange(f.width), rnd.randrange(f.height)
        if any(((x + dx) % f.width, (y + dy) % f.height) in taken for dx in (-2, -1, 0, 1, 2) for dy in (-1, 0, 1)):
            continue
        taken.add((x, y))
        k, count = rnd.choice(tones), count - 1
        for i in range(rnd.randint(1, long)):
            f.dot(x + i, y, k)


# ---------- Подъезд ----------

def stair_concrete():
    """Площадка и тамбур: затёртый до гладкости светлый бетон с мелким щебнем. Светлее и ровнее подвальной стяжки."""
    f, rnd = Floor(8, 8, "86857f"), random.Random("stairs")
    field = noise(5, f.width, f.height, 6) * 0.7 + noise(6, f.width, f.height, 14) * 0.3
    # Ступени тона крупные, край пятна в два пикселя и нигде не прямой
    shift = 0
    for y in range(0, f.height - 8, 4):
        shift = max(-4, min(4, shift + rnd.choice((-2, 2))))
        field[y:y + 4] = np.roll(field[y:y + 4], shift, 1)
    field = np.repeat(np.repeat(field[::2, ::2], 2, 0), 2, 1)
    low, high = np.quantile(field, (0.22, 0.8))
    f.px *= np.where(field < low, 0.985, np.where(field > high, 1.013, 1))[..., None]
    chips(f, rnd, 520, (0.91, 0.94, 1.06, 1.09))
    # Прямой стык плит раз в четыре метра, затёртый раствором. Вперевязку плиты читаются кладкой
    f.rect(0, 198, f.width - 1, 198, 0.91)
    for x in (12, 121, 204):
        f.rect(x, 199, x + rnd.randint(18, 30), 199, 1.04)
    f.save("stair_concrete")


def octagons(name, field, insert, tones):
    """Метлахская плитка: восьмиугольники по 12 см и тёмные квадратики между ними."""
    step = 8
    f, rnd = Floor(4, 4, field), random.Random(name)
    for y in range(0, f.height, step):
        for x in range(0, f.width, step):
            f.rect(x, y, x + step - 1, y + step - 1, rnd.choice(tones))
    for y in range(0, f.height, step):
        for x in range(0, f.width, step):
            # Шов между плитками, в углах вместо него квадратик на ребре
            f.rect(x, y + 3, x, y + 5, 0.9)
            f.rect(x + 3, y, x + 5, y, 0.9)
            for dy in range(-2, 3):
                for dx in range(abs(dy) - 2, 3 - abs(dy)):
                    f.dot(x + dx, y + dy, color=insert)
    f.save(name)


def terrazzo():
    """Мозаичный пол: мраморная крошка в сером цементе, поле разделено латунными жилками на квадраты по два метра."""
    f, rnd = Floor(8, 8, "8b867c"), random.Random("terrazzo")
    chips(f, rnd, 2500, (0.86, 0.91, 1.07, 1.11, 1.15), 2)
    for at in (60, 188):
        f.rect(0, at, f.width - 1, at, color="9b8a63")
        f.rect(0, at + 1, f.width - 1, at + 1, color="76726a")
        f.rect(at, 0, at, f.height - 1, color="9b8a63")
        f.rect(at + 1, 0, at + 1, f.height - 1, color="76726a")
    f.save("terrazzo")


# ---------- Плитка ----------

def squares(name, step, field, tones, joint, light, cells=6, second=None):
    """Квадратная плитка: шов справа и снизу, свет по верхнему и левому краю. second — второй цвет в шахматном порядке."""
    f, rnd = Floor(cells, cells, field), random.Random(name)
    for ty in range(f.height // step):
        for tx in range(f.width // step):
            x, y = tx * step, ty * step
            f.rect(x, y, x + step - 1, y + step - 1, rnd.choice(tones), second if second and (tx + ty) % 2 else None)
            f.rect(x, y, x + step - 2, y, light)
            f.rect(x, y + 1, x, y + step - 2, light)
    f.px[step - 1::step] = f.px[:, step - 1::step] = rgb(field) * joint
    f.save(name)


def gres():
    """Керамогранит 50 на 50 в новых подъездах, магазинах и садах: мелкая крапина «соль с перцем»."""
    f, rnd = Floor(6, 6, "8f8d88"), random.Random("gres")
    for y in range(0, f.height, CELL):
        for x in range(0, f.width, CELL):
            f.rect(x, y, x + CELL - 1, y + CELL - 1, rnd.choice((0.985, 1, 1, 1.015)))
    chips(f, rnd, 1100, (0.93, 0.95, 1.05, 1.07), 1)
    f.px[CELL - 1::CELL] = f.px[:, CELL - 1::CELL] = rgb("777571")
    f.save("gres")


# ---------- Линолеум ----------

def lino_parquet():
    """Печать под щитовой паркет: квадраты по 25 см из четырёх дощечек, бледнее и мельче настоящего."""
    f, step = Floor(4, 4, "97795a"), 16
    for qy in range(f.height // step):
        for qx in range(f.width // step):
            for across in range(step):
                k = (0.97, 1.02, 0.985, 1.01)[(across // 4 + qx * 3 + qy) % 4]
                for along in range(step):
                    x, y = (along, across) if (qx + qy) % 2 else (across, along)
                    f.dot(qx * step + x, qy * step + y, k * (0.91 if across % 4 == 3 or along == step - 1 else 1))
    f.save("lino_parquet")


def lino_tile():
    """Печать под плитку: бежевые квадраты по 25 см с ромбиком на углах."""
    f, step = Floor(2, 2, "a3957d"), 16
    for y in range(0, f.height, step):
        for x in range(0, f.width, step):
            f.rect(x, y, x + step - 1, y, 0.91)
            f.rect(x, y + 1, x, y + step - 1, 0.91)
            f.rect(x + 4, y + 4, x + 12, y + 12, 1.02)
            for dy in range(-3, 4):
                for dx in range(abs(dy) - 3, 4 - abs(dy)):
                    f.dot(x + dx, y + dy, color="8b7860" if abs(dx) + abs(dy) == 3 else "b0a38b")
    f.save("lino_tile")


def lino_nineties():
    """Девяностые: коричневая сетка из звёздочек по 25 см на песочном поле."""
    f, step = Floor(2, 2, "98846a"), 16
    for cy in range(8, f.height, step):
        for cx in range(8, f.width, step):
            for dy in range(-8, 8):
                for dx in range(-8, 8):
                    far, near = max(abs(dx), abs(dy)), min(abs(dx), abs(dy))
                    f.dot(cx + dx, cy + dy, 0.88 if near == far and far < 6 else 0.92 if far + near == 8 else 1.04 if far + near < 4 else 1)
            f.rect(cx - 1, cy - 1, cx + 1, cy + 1, color="806a53")
    f.save("lino_nineties")


def lino_speck(name, base):
    """Конторский линолеум: мелкая крапина вдоль рулона, стык рулонов через два метра."""
    f, rnd = Floor(8, 8, base), random.Random(name)
    chips(f, rnd, 1900, (0.93, 0.955, 1.045, 1.07), 3)
    for x in (40, 168):
        f.rect(x, 0, x, f.height - 1, 0.9)
    f.save(name)


# ---------- Дерево ----------

def boards(name, base, wide, long, tones, joint, end, columns, rows, grain=3, is_deep=False, light=1.0):
    """Ряды досок: joint — шов вдоль доски, end — торец. Стыки соседних рядов не ближе пятой части доски. is_deep — доски уходят вглубь."""
    f, rnd = Floor(columns, rows, base), random.Random(name)
    length, depth = (f.height, f.width) if is_deep else (f.width, f.height)
    assert depth % wide == 0 and length % long == 0, name

    def put(a, b, k):
        f.dot(*((b, a) if is_deep else (a, b)), k)

    starts, before = [], None
    while len(starts) < depth // wide:
        start = rnd.randrange(long)
        near = starts[-1:] + (starts[:1] if len(starts) == depth // wide - 1 else [])
        if all(min((start - s) % long, (s - start) % long) > long // 5 for s in near):
            starts.append(start)
    for row, start in enumerate(starts):
        for n in range(length // long):
            before = k = rnd.choice([t for t in tones if t != before])
            for a in range(long):
                for b in range(wide):
                    put(start + n * long + a, row * wide + b, k * (joint if b == wide - 1 else end if a == long - 1 else light if b == 0 else 1))
            # Волокно: редкие длинные чёрточки вдоль доски
            for _ in range(grain):
                a, b, size = rnd.randrange(3, long - 16), rnd.randrange(2, wide - 2), rnd.randint(6, 12)
                for i in range(size):
                    put(start + n * long + a + i, row * wide + b, 0.965)
    f.save(name)


def herringbone(name, base, tones, joint=0.84):
    """Ёлочка: планка 7 на 40 см под углом 45 градусов."""
    wide, ratio = 6, 6
    f, rnd, shades = Floor(6, 9, base), random.Random(name), {}

    def key(x, y):
        """Какой это брусок. Один и тот же узнаётся и через край листа."""
        i, j = (x + y) // wide, (x - y) // wide
        k = (i - j) % (2 * ratio)
        i, j = (i - k, j) if k < ratio else (i, j + k - 2 * ratio + 1)
        cx, cy = (i + j) * wide, (i - j) * wide
        return k < ratio, cx // 2 % f.width, cy // 2 % f.height

    for y in range(f.height):
        for x in range(f.width):
            me = key(x, y)
            if me not in shades:
                shades[me] = rnd.choice(tones) * (1.02 if me[0] else 0.985)
            # Шов рисует верхний из соседей
            f.dot(x, y, shades[me] * (joint if key(x, y + 1) != me else 1.04 if key(x, y - 1) != me else 1))
    f.save(name)


WOOD = 0.94, 0.97, 1, 1.02, 1.05
PAINTED = 0.975, 1, 1.015, 1.03
LAMINATE = 0.96, 0.985, 1, 1.025
FLOORS = {
    "stair_concrete": stair_concrete, "terrazzo": terrazzo, "gres": gres,
    "metlakh": lambda: octagons("metlakh", "9c907b", "857160", (0.98, 1, 1, 1.02)),
    "metlakh_brown": lambda: squares("metlakh_brown", 8, "8a6450", (0.95, 0.98, 1, 1.03), 0.82, 1.04, 4),
    "lino_parquet": lino_parquet, "lino_tile": lino_tile, "lino_nineties": lino_nineties,
    "lino_oak": lambda: boards("lino_oak", "a49681", 8, 64, (0.985, 1, 1.01, 1.02), 0.93, 0.95, 4, 4, 1),
    "lino_speck_green": lambda: lino_speck("lino_speck_green", "78826f"),
    "lino_speck_grey": lambda: lino_speck("lino_speck_grey", "85878a"),
    "herringbone_oak": lambda: herringbone("herringbone_oak", "94734f", WOOD),
    "herringbone_dark": lambda: herringbone("herringbone_dark", "6f5340", WOOD),
    "boards_brown": lambda: boards("boards_brown", "74503f", 8, 256, PAINTED, 0.76, 0.82, 8, 8, 0, True, 1.06),
    "boards_ochre": lambda: boards("boards_ochre", "957750", 8, 256, PAINTED, 0.78, 0.82, 8, 8, 0, True, 1.05),
    "laminate_oak": lambda: boards("laminate_oak", "a08c70", 12, 80, LAMINATE, 0.87, 0.85, 5, 6, 4),
    "laminate_grey": lambda: boards("laminate_grey", "8b8780", 12, 80, LAMINATE, 0.87, 0.85, 5, 6, 4),
    "tile_white": lambda: squares("tile_white", 16, "9fa19f", (0.985, 1, 1.01), 0.85, 1.03),
    "tile_blue": lambda: squares("tile_blue", 16, "82909c", (0.97, 1, 1.02), 0.83, 1.05),
    "tile_sand": lambda: squares("tile_sand", 16, "ab9c86", (0.97, 1, 1.02), 0.84, 1.05),
    "tile_terracotta": lambda: squares("tile_terracotta", 16, "94664f", (0.96, 0.98, 1, 1.03), 0.8, 1.05),
    "tile_graphite": lambda: squares("tile_graphite", CELL, "65676a", (0.97, 1, 1.025), 0.84, 1.05),
    "tile_checker": lambda: squares("tile_checker", 16, "a09e97", (0.985, 1, 1.015), 0.82, 1.03, 6, "74756f"),
}


# ---------- Порожки ----------

def threshold(name, tones, screw=None, is_wood=False):
    """Планка вдоль нижнего (_across) или правого (_along) края клетки проёма: под дверью стык двух полов. Свет сверху и слева."""
    strip = np.zeros((len(tones), CELL, 4), dtype=np.uint8)
    for i, tone in enumerate(tones):
        strip[i] = [*rgb(tone), 255]
    if is_wood:
        for i, a, b in ((2, 3, 13), (3, 18, 29)):
            strip[i, a:b, :3] = strip[i, a:b, :3] * 0.93
    if screw:
        # Шляпка в один пиксель и блик над ней: крупнее она читалась бы заклёпкой
        for x in (7, 23):
            strip[2, x:x + 2, :3] = rgb(screw)
    for suffix, rotated in (("across", False), ("along", True)):
        tile = np.zeros((CELL, CELL, 4), dtype=np.uint8)
        if rotated:
            tile[:, CELL - len(tones):] = strip.transpose(1, 0, 2)
        else:
            tile[CELL - len(tones):] = strip
        Image.fromarray(tile).save(f"{OUT}/{name}_{suffix}.png")


THRESHOLDS = {
    "threshold_metal": lambda: threshold("threshold_metal", ("5b5548", "a89d84", "8f856f", "8f856f", "55503f"), "5f5848"),
    "threshold_wood": lambda: threshold("threshold_wood", ("4a382b", "8a6a50", "775a44", "775a44", "6d523e", "41311f"), is_wood=True),
}


if __name__ == "__main__":
    drawings = FLOORS | THRESHOLDS
    for name in sys.argv[1:] or drawings:
        drawings[name]()
