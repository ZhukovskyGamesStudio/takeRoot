"""Подвал: стены, полы, земля вокруг, двери, лестница с люком. Запуск из корня: python Tools/ArtGeneration/basement.py [имя ...]

Оборудование и вещи подвала рисует basement_items.py."""
import math
import os
import random
import sys
import numpy as np
from PIL import Image
import guard  # не даёт писать поверх нарисованного
import draw
from apartments import bricks
from courtyard import finish, tones
from draw import SHADOW, Canvas
from garages import fit_opening, hinge, leaf, rust_along
from networks_indoor import WIDE as LETTERS
from solids import Scene, box
from yard import CELL, WALLPAPERS, shade

OUT = "Assets/Sprites/Generated/Basement"
FLOORS = "Assets/Sprites/Generated/HouseFloors"
# Рисунок стены повторяется через 8 метров, пола — через 4
WALL, TILES, FLOOR_TILES = 192, 16, 8
W = CELL * TILES
LETTERS.update({"Д": "001100010100010100010100111110100010", "А": "011010011001111110011001"})


def cut_wall(c, name):
    """Куски стены и перемычки над дверью."""
    for i in range(TILES):
        part = c.im.crop((i * CELL, 0, (i + 1) * CELL, WALL)).convert("RGB")
        part.save(f"{WALLPAPERS}/{name}_{i}.png")
        part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel_{i}.png")


def wave(rnd, low, high, step, length=W):
    """Неровная граница ступенями в 1 px, концы сходятся."""
    start = level = (low + high) // 2
    out, x = [], 0
    while x < length:
        size = rnd.randint(*step)
        out += [level] * size
        x += size
        level = level + (start > level) - (start < level) if length - x < 60 else min(high, max(low, level + rnd.choice((-1, 0, 1))))
    return out[:length]


def tint(c, x, y, k):
    r, g, b, a = c.im.getpixel((x, y))
    c.im.putpixel((x, y), (round(r * k), round(g * k), round(b * k), a))


def ragged(rnd, low, high):
    """Граница облезшей побелки: крупные языки и мелкие зубцы, концы сходятся."""
    rows = noise(rnd, W, 11)[7] * 0.7 + noise(rnd, W, 60)[9] * 0.3
    rows = (rows - rows.min()) / (rows.max() - rows.min())
    return [round(low + v * (high - low)) for v in rows]


def frayed(rnd, rows):
    """Без иголок уже 5 px и без ровных полок: краска отходит чешуйками, край в мелкой зазубрине."""
    near = lambda values, pick: [pick(values[(x + i) % len(values)] for i in range(-2, 3)) for x in range(len(values))]
    rows, x, last = near(near(rows, min), max), 0, 0
    while x < len(rows):
        size, shift = rnd.randint(3, 6), rnd.choice([s for s in (-2, -1, 0, 1, 2) if s != last])
        for i in range(x, min(len(rows), x + size)):
            rows[i] += shift
        x, last = x + size, shift
    # Отвесных стенок выше 2 px у чешуек нет: край сходит уступами
    for _ in range(20):
        rows = [min(max(v, rows[x - 1] - 2, rows[(x + 1) % len(rows)] - 2), rows[x - 1] + 2, rows[(x + 1) % len(rows)] + 2) for x, v in enumerate(rows)]
    # Одиночный зубец в 1 px убирается
    return [rows[x - 1] if rows[x - 1] == rows[(x + 1) % len(rows)] else v for x, v in enumerate(rows)]


def blots(rnd, count, wide, high):
    """Пятна со рваным краем: списки точек вокруг случайной середины."""
    for _ in range(count):
        x, y, a, b = rnd.randrange(W), rnd.random(), rnd.randint(*wide) / 2, rnd.randint(*high) / 2
        yield x, y, [(i, j) for i in range(-5, 6) for j in range(-3, 4) if math.hypot(i / (a + 0.3), j / (b + 0.3)) < rnd.uniform(0.85, 1.1)]


def damp(c, rnd, low=15, high=23, wet=0.85):
    """Снизу стена сырая: у пола темнее, выше полутон."""
    for x, level in enumerate(wave(rnd, low, high, (5, 14))):
        for y in range(WALL - level, WALL):
            tint(c, x, y, (1 + wet) / 2 if y < WALL - level // 2 - 1 else wet)
    c.px = c.im.load()


# Ряды блоков 60 см сверху вниз и вертикальные швы в каждом: блоки 2,4 м, между ними доборные
COURSES = 38, 38, 39, 38, 39
JOINTS = (40, 194, 348, 450), (96, 250, 404), (14, 168, 322, 424), (70, 224, 378, 480), (120, 274, 428)


def blocks(name, base, mortar, lime=None):
    """Стена из фундаментных блоков ФБС. lime — побелка поверх: у пола она смыта до бетона."""
    rnd = random.Random(name)
    c = Canvas(W, WALL)
    y0 = 0
    # Швы белила держат чуть лучше выступающих блоков, а край то выше, то ниже шва: по шву он ложился ровной полкой
    washed = frayed(random.Random("чешуйки"), ragged(rnd, 18, 66)) if lime else None
    painted = lambda x, y, slack=0: lime and y < WALL - washed[x % W] + slack
    corners = []
    for joints, high in zip(JOINTS, COURSES):
        tone_of = [rnd.choice((0.97, 0.985, 1, 1.015, 1.03)) for _ in joints]
        # Верхнее ребро блока выбито местами: сплошная фаска делает из блоков кнопки
        worn = {(x + i) % W for x in (rnd.randrange(W) for _ in range(14)) for i in range(rnd.randint(4, 14))}
        corners += [(j + 2, y0, 1) for j in joints] + [(j - 1, y0 + high - 3, -1) for j in joints]
        for x in range(W):
            block = max((i for i, j in enumerate(joints) if x >= j), default=len(joints) - 1)
            near, to_right = min((x - j) % W for j in joints), min((j - x) % W for j in joints)
            for up in range(high):
                is_mortar = up >= high - 2 or near < 2
                is_light, is_dark = (up == 0 or near == 2) and x not in worn, up == high - 3 or to_right == 1
                if painted(x, y0 + up, 2 if is_mortar else 0):
                    k = 0.88 if is_mortar else 1.03 if is_light else 0.94 if is_dark else (tone_of[block] - 1) * 0.5 + 1
                    c.dot(x, y0 + up, shade(lime, k))
                elif lime and not is_mortar and x % 23 > 9 and painted(x, y0 + up, 2):
                    c.dot(x, y0 + up, "989589")
                else:
                    c.dot(x, y0 + up, mortar if is_mortar else shade(base, tone_of[block] * (1.07 if is_light else 0.9 if is_dark else 1)))
        y0 += high
    # Сколы на углах блоков
    for x, y, down in rnd.sample(corners, 9):
        wide, high = rnd.randint(3, 6), rnd.randint(2, 3)
        for j in range(high):
            for i in range(wide - j):
                c.dot((x + i * (1 if down > 0 else -1)) % W, y + j * down, "6c6964" if j < high - 1 else "938f89" if down > 0 else "6c6964")
    # Трещины: от шва вниз ступеньками
    for x, y in ((236, 40), (92, 118)):
        for i in range(rnd.randint(16, 24)):
            c.dot(x, y + i, shade(lime, 0.8) if painted(x, y + i) else "5c5955")
            x += rnd.choice((0, 0, 1, -1, 1))
    if lime:
        flakes(c, rnd, washed, shade(base, 1), "a8a49b", (3, 8), (3, 6))
    # Поры и крошка: редкие короткие чёрточки в полтона
    for _ in range(300):
        x, y, k = rnd.randrange(W), rnd.randrange(WALL), rnd.choice((0.955, 0.955, 1.04))
        for i in range(rnd.randint(1, 3)):
            tint(c, (x + i) % W, y, k)
    damp(c, rnd, wet=0.92)
    cut_wall(c, name)


def flakes(c, rnd, washed, bare, lime, wide=(4, 10), high=(2, 5)):
    """Проплешины выше края побелки и островки ниже."""
    for tone, side in ((bare, -1), (lime, 1)):
        for x, share, spots in blots(rnd, 12, wide, high):
            y = WALL - washed[x] + side * round(6 + share * 14)
            for i, j in spots:
                c.dot((x + i) % W, min(WALL - 4, y + j), tone)


def old_bricks(rnd, brick, mortar, spread=True):
    """Кладка, в которой разнятся сами кирпичи, а шов кое-где выкрошился."""
    c = Canvas(W, WALL)
    bricks(c, rnd, 0, WALL, brick, mortar)
    joint, seen, px = draw.color(mortar), set(), c.im.load()
    for y in range(WALL):
        for x in range(W):
            if (x, y) in seen or px[x, y] == joint:
                continue
            stack, whole = [(x, y)], []
            seen.add((x, y))
            while stack:
                a, b = stack.pop()
                whole.append((a, b))
                for n in (((a + 1) % W, b), ((a - 1) % W, b), (a, b + 1), (a, b - 1)):
                    if 0 <= n[1] < WALL and n not in seen and px[n] != joint:
                        seen.add(n)
                        stack.append(n)
            luck = rnd.random()
            tone = shade(brick, 0.86) if luck < 0.05 else "88654f" if luck < 0.12 else None
            if spread and tone:
                for a, b in whole:
                    c.dot(a, b, tone)
    return c


def brick_wall(name, brick, mortar, lime=None):
    """Перегородки кладовых и погреб: старый кирпич. lime — побелён, снизу облез до кирпича."""
    rnd = random.Random(name)
    c = old_bricks(rnd, brick, mortar)
    seam = draw.color(mortar)
    seams = [(x, y) for y in range(WALL) for x in range(W) if c.im.getpixel((x, y)) == seam and c.im.getpixel(((x + 1) % W, y)) == seam]
    for x, y in rnd.sample(seams, 15):
        for i in range(rnd.randint(4, 8)):
            if c.im.getpixel(((x + i) % W, y)) == seam:
                c.dot((x + i) % W, y, shade(mortar, 0.76))
    if lime:
        white = old_bricks(random.Random(name), lime, shade(lime, 0.93), False)
        # Белила местами затянули шов
        for x, y in rnd.sample(seams, 40):
            for i in range(rnd.randint(6, 14)):
                white.dot((x + i) % W, y, lime)
        washed = ragged(rnd, 28, 56)
        for x, level in enumerate(washed):
            c.im.paste(white.im.crop((x, 0, x + 1, WALL - level)), (x, 0))
        c.px = c.im.load()
        flakes(c, rnd, washed, brick, shade(lime, 0.97))
    damp(c, rnd)
    cut_wall(c, name)


def cellar_corner():
    """Торцы стен погреба: они в земле, поэтому темнее и теплее, чем стена внутри. Рисунок тот же, что у cellar_brick."""
    warm = 0.69, 0.63, 0.575
    for i in range(TILES):
        for part in ("", "lintel_"):
            im = Image.open(f"{WALLPAPERS}/cellar_brick_{part}{i}.png").convert("RGB")
            im = Image.merge("RGB", [band.point(lambda v, k=k: round(v * k)) for band, k in zip(im.split(), warm)])
            im.save(f"{WALLPAPERS}/cellar_corner_{part}{i}.png")


def cut_floor(c, name, size=FLOOR_TILES):
    high = size * CELL
    for row in range(size):
        for column in range(size):
            # Слева направо, снизу вверх
            part = c.im.crop((column * CELL, high - (row + 1) * CELL, (column + 1) * CELL, high - row * CELL)).convert("RGB")
            part.save(f"{FLOORS}/{name}_{row * size + column}.png")


def noise(rnd, size, cells):
    """Плавный шум, который сходится сам с собой на краях квадрата."""
    grid = np.array([[rnd.random() for _ in range(cells)] for _ in range(cells)])
    at = np.arange(size) * cells / size
    i, f = np.floor(at).astype(int), at % 1
    f, j = f * f * (3 - 2 * f), (i + 1) % cells
    across = grid[:, i] * (1 - f) + grid[:, j] * f
    return across[i] * (1 - f[:, None]) + across[j] * f[:, None]


def patches(c, rnd, size, steps, cells=(7, 13)):
    """Пятна ступенями: steps — (доля площади, тон) от сырого к сухому."""
    field = noise(rnd, size, cells[0]) * 0.65 + noise(rnd, size, cells[1]) * 0.35
    # Пиксели попарно одинаковы: край пятна крупнее
    field = np.repeat(np.repeat(field[::2, ::2], 2, 0), 2, 1)
    order = np.argsort(np.argsort(field, axis=None)).reshape(field.shape) / field.size
    order = np.repeat(np.repeat(order[::2, ::2], 2, 0), 2, 1)
    for y in range(size):
        for x in range(size):
            c.dot(x, y, next(tone for limit, tone in steps if order[y, x] < limit))


def specks(c, rnd, size, count, choices, long=3):
    for _ in range(count):
        x, y, tone = rnd.randrange(size), rnd.randrange(size), rnd.choice(choices)
        for i in range(rnd.randint(1, long)):
            c.dot((x + i) % size, y, tone)


def screed():
    """Стяжка в подвале: темнее, чем в гараже, с затёртыми сырыми пятнами в полтона."""
    size, rnd, base = FLOOR_TILES * CELL, random.Random("screed"), "6d6a65"
    c = Canvas(size, size)
    patches(c, rnd, size, ((0.12, shade(base, 0.975)), (0.9, base), (2, shade(base, 1.02))))
    specks(c, rnd, size, 130, (shade(base, 0.88), shade(base, 1.12)))
    cut_floor(c, "basement_screed")


def packed_earth():
    """Утрамбованная земля кладовых и погреба: пятна, мелкие камешки."""
    size, rnd, base = FLOOR_TILES * CELL, random.Random("earth"), "5c4f43"
    c = Canvas(size, size)
    patches(c, rnd, size, ((0.16, shade(base, 0.96)), (0.86, base), (2, shade(base, 1.035))), (9, 21))
    specks(c, rnd, size, 150, (shade(base, 0.82), shade(base, 1.17)))
    for wide, high in ((1, 0), (2, 1), (3, 1), (1, 1), (2, 1), (1, 0), (3, 2)):
        x, y = rnd.randrange(4, size - 6), rnd.randrange(4, size - 6)
        c.rect(x, y, x + wide, y + high, "6c645b", 1 if wide > 1 and high else 0)
        if wide > 1:
            c.rect(x + 1, y, x + wide - 1, y, "787066")
        c.rect(x, y + high + 1, x + wide, y + high + 1, shade(base, 0.78))
    cut_floor(c, "packed_earth")


def soil():
    """Земля вокруг подвалов, 8 на 8 метров: почти чёрная, редкие камни. Спорить с комнатами не должна."""
    size, rnd, base = 512, random.Random("soil"), "2f2822"
    c = Canvas(size, size)
    patches(c, rnd, size, ((0.3, shade(base, 0.95)), (0.74, base), (2, shade(base, 1.05))), (12, 29))
    specks(c, rnd, size, 700, (shade(base, 0.76), shade(base, 1.25)))
    stone = tones("4d463f")
    for _ in range(44):
        x, y, w, h = rnd.randrange(6, size - 14), rnd.randrange(6, size - 12), rnd.randint(3, 7), rnd.randint(2, 4)
        c.rect(x, y, x + w, y + h, stone[1], 1)
        c.rect(x, y, x + w - 1, y + h - 2, stone[3 if w > 4 else 2], 1)
    c.im.convert("RGB").save(f"{OUT}/soil.png")


# ---------- Двери ----------

HEIGHT = 4 * CELL


def padlock(c, x, y, reach, body="8f7a45"):
    """Навесной замок, x и y — левый верхний угол корпуса, дужка продета сквозь ушко накладки на reach выше."""
    c.rect(x + 1, y - reach - 1, x + 6, y - 1, "2d2f33", 1)
    c.rect(x + 2, y - reach, x + 5, y - 1, "9a9d9f")
    c.rect(x + 3, y - reach + 1, x + 4, y - 1, "2d2f33")
    c.framed(x, y, x + 7, y + 8, body, "2a2620")
    c.rect(x + 1, y + 1, x + 6, y + 1, shade(body, 1.25))
    c.rect(x + 3, y + 4, x + 4, y + 6, "2a2620")


def basement_door(is_inner=False):
    """Железная дверь подвала 1 на 2 м: рама из уголка, лист на двух уголках, засов с висячим замком, табличка.
    is_inner — дверь внутри подвала: ни таблички, ни засова, обычная ручка с замком."""
    k = tones("6b4d43")
    c = Canvas(64, HEIGHT)
    c.rect(0, 0, 63, HEIGHT - 1, k[0])
    c.rect(1, 1, 62, HEIGHT - 1, k[2])
    c.rect(1, 1, 62, 1, k[4])
    c.rect(1, 1, 1, HEIGHT - 3, k[3])
    leaf(c, 5, 58, 5, HEIGHT - 3, k)
    # Полотно глубже рамы: перекладина бросает на него тень
    c.rect(6, 6, 57, 7, k[1])
    c.rect(6, 8, 57, 8, k[2])
    for y in (48, 96):
        c.rect(7, y, 56, y, k[5])
        c.rect(7, y + 1, 56, y + 4, k[4])
        c.rect(7, y + 5, 56, y + 6, k[1])
    for y in (18, 104):
        hinge(c, 3, y, k)
        c.rect(3, y + 10, 8, y + 10, k[1])
    if is_inner:
        # Накладка с замочной скважиной, рычаг смотрит к петлям
        c.rect(50, 60, 55, 81, k[1])
        c.framed(49, 59, 54, 80, "64686d", "2d2f33")
        c.rect(50, 60, 53, 60, "9a9d9f")
        c.rect(40, 68, 52, 69, k[1])
        c.framed(39, 64, 53, 67, "7f8387", "2d2f33")
        c.rect(40, 65, 52, 65, "a3a5a6")
        c.rect(51, 73, 52, 76, "2d2f33")
    else:
        # Табличка
        c.rect(15, 20, 49, 34, k[1])
        c.framed(14, 19, 48, 33, "cbc6bb", "4a4a49")
        c.rect(15, 32, 47, 32, "a39d92")
        # Буквы 4 на 7, Д шире: у неё ножки
        x = 16
        for letter in ("1111 1001 1001 1001 1001 1001 1001", "0110 1001 1001 1001 1001 1001 0110", "00110 01010 01010 01010 01010 11111 10001",
                       "1110 1001 1001 1110 1001 1001 1110", "0110 1001 1001 1111 1001 1001 1001", "0111 0101 0101 0101 0101 0101 1001"):
            for y, line in enumerate(letter.split()):
                for i, bit in enumerate(line):
                    if bit == "1":
                        c.dot(x + i, 23 + y, "35322f")
            x += len(letter.split()[0]) + 1
        # Засов: полоса в двух скобах уходит в косяк
        c.rect(28, 68, 60, 69, k[1])
        c.rect(28, 62, 61, 67, "2d2f33")
        c.rect(29, 63, 61, 66, "7f8387")
        c.rect(29, 63, 61, 63, "a3a5a6")
        for x in (32, 49, 57):
            c.framed(x, 60, x + 5, 69, "64686d", "2d2f33")
            c.rect(x + 1, 61, x + 4, 61, "9a9d9f")
        padlock(c, 40, 72, 7)
        # Ручка из прутка
        c.rect(52, 76, 54, 89, k[1])
        c.rect(50, 75, 53, 88, "2d2f33")
        c.rect(51, 76, 52, 87, "7f8387")
        c.rect(51, 76, 51, 86, "a3a5a6")
    for x0, x1 in ((7, 18), (46, 56)):
        rust_along(c, random.Random(x0), x0, x1, HEIGHT - 4, 1, "6b4d43")
    c.rect(0, HEIGHT - 2, 63, HEIGHT - 1, k[0])
    fit_opening(c, "basement_door_inner" if is_inner else "basement_door")


DIGITS = {"1": "010110010010111", "2": "111001111100111", "3": "111001011001111", "4": "101101111001001", "7": "111001010010010"}


def storage_door(name, base, number, plate=(0, 0), patch=None, short=None, lock="8f7a45"):
    """Дверь кладовой жильца: планки с просветами на трёх поперечинах, навесной замок, номер на фанерке.

    plate — сдвиг фанерки, None — номер краской по доскам; patch — чужая доска взамен сломанной; short — обломанная снизу."""
    rnd, k, f = random.Random(name), tones(base), tones("5e5348")
    c = Canvas(64, HEIGHT)
    c.rect(0, 0, 63, HEIGHT - 1, f[0])
    for x0, x1 in ((1, 5), (58, 62)):
        c.rect(x0, 1, x1, HEIGHT - 1, f[3])
        c.rect(x0, 1, x0, HEIGHT - 1, f[4])
    c.rect(1, 1, 62, 5, f[3])
    c.rect(1, 1, 62, 1, f[5])
    c.rect(6, 6, 57, HEIGHT - 1, "1f1b19")
    rails = 16, 62, 104
    # Поперечины за планками видны только в просветах
    for y in rails:
        c.rect(6, y, 57, y + 7, k[1])
        c.rect(6, y, 57, y, k[2])
    for i, x in enumerate((7, 16, 25, 33, 42, 51)):
        width = 6 if x in (25, 51) else 7
        end = HEIGHT - 5 - i * 5 % 3
        if i == short:
            end -= 7
        tone = patch[1] if patch and patch[0] == i else shade(base, (1, 0.94, 1.05, 0.98, 1.04, 0.95)[i])
        c.rect(x, 8, x + width - 1, end, tone)
        c.rect(x, 8, x, end, shade(tone, 1.12))
        c.rect(x + width - 1, 8, x + width - 1, end, shade(tone, 0.8))
        c.rect(x, 8, x + width - 1, 9, shade(tone, 0.8))
        c.rect(x, end - 2 - i * 2 % 3 - (i % 4 == 1) * 2, x + width - 1, end, shade(tone, 0.86))
        a, y = x + rnd.randint(2, 4), rnd.choice((30, 44, 76, 84))
        c.rect(a, y, a, y + rnd.randint(9, 15), shade(tone, 0.88))
        for y in rails:
            c.dot(x + 3, y + 2, "2b2622")
            c.dot(x + 3, y + 5, "2b2622")
    # Петли полосой
    for y in (17, 105):
        c.framed(3, y, 24, y + 5, "57534f", "262322")
        c.rect(4, y + 1, 23, y + 1, "76706a")
        c.rect(6, y, 6, y + 5, "262322")
        for bolt in (10, 15, 21):
            c.dot(bolt, y + 3, "262322")
            c.dot(bolt, y + 2, "8f8982")
    # Накладка через косяк и замок
    c.framed(43, 63, 61, 68, "66686b", "2a2a2d")
    c.rect(44, 64, 60, 64, "85878a")
    for y in (65, 67):
        c.dot(59, y, "2a2a2d")
    padlock(c, 49, 73, 8, lock)
    wide = len(number) * 8 + 4
    x0, y0, ink = 31 - wide // 2, 34, "3f4a55"
    if plate:
        x0, y0 = x0 + plate[0], y0 + plate[1]
        gap = draw.color("1f1b19")
        for x in range(x0 + 1, x0 + wide + 2):
            if c.im.getpixel((x, y0 + 16)) != gap:
                c.dot(x, y0 + 16, k[1])
        c.framed(x0, y0, x0 + wide, y0 + 15, "b3a483", "4c3f2e")
        c.rect(x0 + 1, y0 + 1, x0 + wide - 1, y0 + 1, "c6b898")
    else:
        ink = "c9c1ae"
    for i, digit in enumerate(number):
        for j, bit in enumerate(DIGITS[digit]):
            if bit == "1":
                x, y = (x0 + 3 if plate else 25) + i * 8 + j % 3 * 2, y0 + 3 + j // 3 * 2
                for a, b in ((0, 0), (1, 0), (0, 1), (1, 1)):
                    # Краска не держится в щели между досками
                    if plate or c.im.getpixel((x + a, y + b)) != draw.color("1f1b19"):
                        c.dot(x + a, y + b, ink)
    # Порог
    c.rect(0, HEIGHT - 3, 63, HEIGHT - 1, f[1])
    c.rect(0, HEIGHT - 3, 63, HEIGHT - 3, f[2])
    fit_opening(c, name)


# ---------- Лестница и люк ----------

OLD_WOOD = "33271f", "4b3b2e", "5f4b3a", "765e48", "8c725a", "a1876c"
LADDER_CUT = 112


def rails(c, y0, y1, dark=lambda y: 1):
    """Два бруса приставной лестницы шириной 53 см. dark — насколько темно в этой строке."""
    for x in (15, 44):
        for y in range(y0, y1 + 1):
            for i, tone in enumerate((0, 4, 3, 2, 0)):
                c.dot(x + i, y, shade(OLD_WOOD[tone], dark(y)))


def rung(c, y, dark=lambda y: 1, worn=0):
    for j, tone in enumerate((0, 5, 5, 3, 3, 3, 0)):
        c.rect(20, y + j, 43, y + j, shade(OLD_WOOD[tone], dark(y)))
    if worn:
        c.rect(worn, y + 1, worn + 7, y + 2, "b39a7e")


def cellar_ladder():
    """Приставная лестница в погребе, от пола до люка в потолке. Нижняя и верхняя половины отдельно, как у лестниц дома."""
    high = 260
    c = Canvas(2 * CELL, high)
    foot = high - 13
    # Тень: у ног на полу, выше пола на стене за лестницей, она начинается в 2 м от низа
    for x in (15, 44):
        c.rect(x + 5, 0, x + 7, high - 70, SHADOW)
        c.rect(x + 2, foot + 1, x + 9, foot + 2, SHADOW)
    rails(c, 0, foot)
    for x in (15, 44):
        c.rect(x, foot, x + 4, foot, OLD_WOOD[0])
    for i in range(13):
        rung(c, 5 + i * 18, worn={8: 26, 10: 30, 11: 24, 12: 28}.get(i, 0))
    for part, y0, y1 in (("upper", 0, high - LADDER_CUT), ("lower", high - LADDER_CUT, high)):
        half = Canvas(64, y1 - y0)
        half.im = c.im.crop((0, y0, 64, y1))
        half.save(f"cellar_ladder_{part}", flat="половина готового рисунка")


def cellar_hatch():
    """Открытый люк в полу 1 на 1 м: крышка откинута назад и стоит, в проёме темнота и верх лестницы."""
    c = Canvas(64, 112)
    floor, k = 48, OLD_WOOD
    # Проём вровень с полом: брус по краю, внутри дальняя стенка уходит в темноту
    c.rect(0, floor, 63, 111, k[0])
    c.rect(1, floor + 1, 62, 110, k[3])
    c.rect(1, floor + 1, 62, floor + 1, k[5])
    c.rect(1, floor + 2, 1, 110, k[4])
    x0, x1, y0, y1 = 6, 57, floor + 6, 105
    c.rect(x0 - 1, y0 - 1, x1 + 1, y1 + 1, k[0])

    def depth(y):
        """Насколько темно на этой глубине."""
        t = (y - y0) / (y1 - y0)
        return next(tone for limit, tone in ((0.12, 1), (0.28, 0.78), (0.46, 0.56), (0.66, 0.38), (2, 0.25)) if t < limit)

    # Граница темноты рваная: ровные полосы видны как ступени
    uneven = [round(1.5 * math.sin(x / 5) + math.sin(x / 2.3)) for x in range(64)]
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            c.dot(x, y, shade("625d56", depth(y + uneven[x])))
    # Швы кладки на освещённой части стенки
    for y, start in ((y0 + 7, 0), (y0 + 15, 9), (y0 + 23, 0)):
        c.rect(x0, y, x1, y, shade("4d4943", depth(y)))
        for x in range(x0 + 6 + start, x1, 18):
            c.rect(x, y - 7, x, y - 1, shade("4d4943", depth(y - 1)))
    # Бока проёма в тени кромки
    for x in (x0, x1 - 1):
        c.rect(x, y0, x + 1, y1, "211e1c")
    # Верх лестницы: чем ниже, тем темнее; она ближе к свету, чем стенка
    dark = lambda y: max(0.3, depth(y - 4))
    rails(c, y0 + 1, y1, dark)
    for x in (15, 44):
        c.rect(x, y0 + 1, x + 4, y0 + 1, k[0])
        c.rect(x + 1, y0 + 2, x + 3, y0 + 3, k[5])
    for y in (62, 80, 98):
        rung(c, y, dark)
    # Крышка стоит, чуть отклонившись назад: видны её торец и нижняя сторона с двумя поперечинами
    top = 2
    c.rect(4, top, 59, floor + 2, k[0])
    c.rect(5, top + 1, 58, top + 2, k[5])
    c.rect(60, top + 6, 62, floor - 1, SHADOW)
    x = 5
    for width, tone in zip((11, 10, 12, 10, 12), (1, 1.05, 0.96, 1.04, 0.98)):
        tone = shade(k[3], tone)
        c.rect(x, top + 4, x + width - 2, floor + 1, tone)
        c.rect(x, top + 4, x, floor + 1, shade(tone, 1.1))
        x += width
    for y in (top + 9, top + 32):
        c.rect(7, y, 56, y + 6, k[0])
        c.rect(8, y + 1, 55, y + 1, k[5])
        c.rect(8, y + 2, 55, y + 5, k[4])
        for nail in (10, 21, 31, 42, 52):
            c.dot(nail, y + 3, k[0])
    # Петли на кромке
    for x in (13, 45):
        c.framed(x, floor - 5, x + 5, floor + 4, "64686d", "2d2f33")
        c.rect(x + 1, floor - 4, x + 4, floor - 4, "9a9d9f")
        c.rect(x + 1, floor, x + 4, floor, "2d2f33")
    c.has_top = True
    c.save("cellar_hatch")


ITEMS = {
    "blocks": lambda: blocks("basement_blocks", "85827c", "6c6964"),
    "whitewash": lambda: blocks("basement_whitewash", "85827c", "6c6964", "aba79d"),
    "brick": lambda: brick_wall("basement_brick", "7d5a4c", "786a5f"),
    "cellar_brick": lambda: brick_wall("cellar_brick", "7a594b", "695d54", "aca598"),
    "cellar_corner": cellar_corner,
    "screed": screed, "packed_earth": packed_earth, "soil": soil, "basement_door": basement_door,
    "basement_door_inner": lambda: basement_door(True),
    "storage_door_1": lambda: storage_door("storage_door_1", "857261", "12"),
    "storage_door_2": lambda: storage_door("storage_door_2", "6f6a5b", "7", (3, 4), (1, "857261")),
    "storage_door_3": lambda: storage_door("storage_door_3", "7a5f4c", "34", None, None, 3, "7f8387"),
    "cellar_ladder": cellar_ladder, "cellar_hatch": cellar_hatch}

if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()
