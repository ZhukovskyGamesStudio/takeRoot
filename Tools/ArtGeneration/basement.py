"""Подвал: стены, полы, земля вокруг, двери, лестница с люком. Запуск из корня: python Tools/ArtGeneration/basement.py [имя ...]

Оборудование и вещи подвала рисует basement_items.py."""
import os
import random
import sys
import numpy as np
import guard  # не даёт писать поверх нарисованного
import draw
from apartments import bricks
from courtyard import finish, tones
from draw import Canvas
from garages import fit_opening, hinge, leaf, rust_along
from networks_indoor import WIDE as LETTERS, write_wide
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


def damp(c, rnd, low=15, high=23):
    """Снизу бетон сырой: у пола темнее, выше полутон."""
    for x, level in enumerate(wave(rnd, low, high, (5, 14))):
        for y in range(WALL - level, WALL):
            tint(c, x, y, 0.93 if y < WALL - level // 2 - 1 else 0.85)
    c.px = c.im.load()


# Ряды блоков 60 см сверху вниз и вертикальные швы в каждом: блоки 2,4 м, между ними доборные
COURSES = 38, 38, 39, 38, 39
JOINTS = (40, 194, 348, 450), (96, 250, 404), (14, 168, 322, 424), (70, 224, 378, 480), (120, 274, 428)


def blocks(name, base, mortar, lime=None):
    """Стена из фундаментных блоков ФБС. lime — побелка поверх: у пола она смыта до бетона."""
    rnd = random.Random(name)
    c = Canvas(W, WALL)
    y0 = 0
    washed = wave(rnd, 44, 54, (3, 9))
    for joints, high in zip(JOINTS, COURSES):
        tone_of = [rnd.choice((0.97, 0.985, 1, 1.015, 1.03)) for _ in joints]
        for x in range(W):
            block = max((i for i, j in enumerate(joints) if x >= j), default=len(joints) - 1)
            near, to_right = min((x - j) % W for j in joints), min((j - x) % W for j in joints)
            for up in range(high):
                is_mortar = up >= high - 2 or near < 2
                is_light, is_dark = up == 0 or near == 2, up == high - 3 or to_right == 1
                if lime and y0 + up < WALL - washed[x]:
                    k = 0.86 if is_mortar else 1.03 if is_light else 0.94 if is_dark else (tone_of[block] - 1) * 0.5 + 1
                    c.dot(x, y0 + up, shade(lime, k))
                else:
                    c.dot(x, y0 + up, mortar if is_mortar else shade(base, tone_of[block] * (1.07 if is_light else 0.9 if is_dark else 1)))
        y0 += high
    # Поры и крошка: редкие короткие чёрточки в полтона
    for _ in range(300):
        x, y, k = rnd.randrange(W), rnd.randrange(WALL), rnd.choice((0.955, 0.955, 1.04))
        for i in range(rnd.randint(1, 3)):
            tint(c, (x + i) % W, y, k)
    damp(c, rnd)
    cut_wall(c, name)


def brick_wall(name, brick, mortar, lime=None):
    """Перегородки кладовых и погреб: старый кирпич. lime — побелён, снизу облез до кирпича."""
    rnd = random.Random(name)
    c = Canvas(W, WALL)
    bricks(c, rnd, 0, WALL, brick, mortar)
    if lime:
        white = Canvas(W, WALL)
        bricks(white, random.Random(name), 0, WALL, lime, shade(lime, 0.88))
        for x, level in enumerate(wave(rnd, 34, 46, (3, 8))):
            c.im.paste(white.im.crop((x, 0, x + 1, WALL - level)), (x, 0))
    damp(c, rnd)
    cut_wall(c, name)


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
    for _ in range(16):
        x, y = rnd.randrange(4, size - 6), rnd.randrange(4, size - 6)
        c.rect(x, y, x + 2, y + 1, "7b736a")
        c.rect(x, y + 2, x + 2, y + 2, shade(base, 0.7))
    cut_floor(c, "packed_earth")


def soil():
    """Земля вокруг подвалов, 8 на 8 метров: почти чёрная, редкие камни. Спорить с комнатами не должна."""
    size, rnd, base = 512, random.Random("soil"), "2f2822"
    c = Canvas(size, size)
    patches(c, rnd, size, ((0.25, shade(base, 0.88)), (0.78, base), (2, shade(base, 1.11))), (9, 23))
    specks(c, rnd, size, 700, (shade(base, 0.76), shade(base, 1.25)))
    stone = tones("4d463f")
    for _ in range(44):
        x, y, w, h = rnd.randrange(6, size - 14), rnd.randrange(6, size - 12), rnd.randint(3, 7), rnd.randint(2, 4)
        c.rect(x, y, x + w, y + h, stone[1], 1)
        c.rect(x, y, x + w - 1, y + h - 2, stone[3 if w > 4 else 2], 1)
    c.im.convert("RGB").save(f"{OUT}/soil.png")


# ---------- Двери ----------

HEIGHT = 4 * CELL


def padlock(c, x, y):
    """Навесной замок, x и y — левый верхний угол корпуса, дужка уходит под накладку."""
    c.rect(x + 1, y - 4, x + 6, y - 1, "2d2f33")
    c.rect(x + 2, y - 4, x + 5, y - 1, "9a9d9f")
    c.rect(x + 3, y - 4, x + 4, y - 1, "2d2f33")
    c.framed(x, y, x + 7, y + 8, "8f7a45", "2f2718")
    c.rect(x + 1, y + 1, x + 6, y + 1, "b39c62")
    c.rect(x + 3, y + 4, x + 4, y + 6, "2f2718")


def basement_door():
    """Железная дверь подвала 1 на 2 м: рама из уголка, лист на двух уголках, засов с висячим замком, табличка."""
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
    # Табличка
    c.rect(15, 20, 49, 34, k[1])
    c.framed(14, 19, 48, 33, "cbc6bb", "4a4a49")
    c.rect(15, 32, 47, 32, "a39d92")
    write_wide(c, 16, 23, "ПОДВАЛ", "35322f")
    # Засов: полоса в двух скобах уходит в косяк
    c.rect(28, 68, 60, 69, k[1])
    c.rect(28, 62, 61, 67, "2d2f33")
    c.rect(29, 63, 61, 66, "7f8387")
    c.rect(29, 63, 61, 63, "a3a5a6")
    for x in (32, 49):
        c.framed(x, 60, x + 5, 69, "64686d", "2d2f33")
        c.rect(x + 1, 61, x + 4, 61, "9a9d9f")
    padlock(c, 39, 71)
    # Ручка из прутка
    c.rect(52, 76, 54, 89, k[1])
    c.rect(50, 75, 53, 88, "2d2f33")
    c.rect(51, 76, 52, 87, "7f8387")
    c.rect(51, 76, 51, 86, "a3a5a6")
    rust_along(c, random.Random("basement door"), 6, 57, HEIGHT - 4, 2, "6b4d43")
    c.rect(0, HEIGHT - 2, 63, HEIGHT - 1, k[0])
    fit_opening(c, "basement_door")


DIGITS = {"1": "010110010010111", "2": "111001111100111", "3": "111001011001111", "4": "101101111001001", "7": "111001010010010"}


def storage_door(name, base, number):
    """Дверь кладовой жильца: планки с просветами на трёх поперечинах, навесной замок, номер на фанерке."""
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
        tone = shade(base, (1, 0.94, 1.05, 0.98, 1.04, 0.95)[i])
        c.rect(x, 8, x + width - 1, end, tone)
        c.rect(x, 8, x, end, shade(tone, 1.12))
        c.rect(x + width - 1, 8, x + width - 1, end, shade(tone, 0.8))
        c.rect(x, 8, x + width - 1, 9, shade(tone, 0.8))
        c.rect(x, end - 6, x + width - 1, end, shade(tone, 0.86))
        a, y = x + rnd.randint(2, 4), rnd.choice((30, 44, 76, 84))
        c.rect(a, y, a, y + rnd.randint(9, 15), shade(tone, 0.88))
        for y in rails:
            c.dot(x + 3, y + 2, "2b2622")
            c.dot(x + 3, y + 5, "2b2622")
    # Петли полосой
    for y in (17, 105):
        c.framed(3, y, 24, y + 5, "57534f", "262322")
        c.rect(4, y + 1, 23, y + 1, "76706a")
    # Накладка через косяк и замок
    c.framed(43, 63, 61, 68, "66686b", "2a2a2d")
    c.rect(44, 64, 60, 64, "85878a")
    padlock(c, 49, 72)
    wide = len(number) * 8 + 4
    x0 = 31 - wide // 2
    c.rect(x0 + 1, 35, x0 + wide + 1, 50, k[1])
    c.framed(x0, 34, x0 + wide, 49, "b3a483", "4c3f2e")
    c.rect(x0 + 1, 35, x0 + wide - 1, 35, "c6b898")
    for i, digit in enumerate(number):
        for j, bit in enumerate(DIGITS[digit]):
            if bit == "1":
                x, y = x0 + 3 + i * 8 + j % 3 * 2, 37 + j // 3 * 2
                c.rect(x, y, x + 1, y + 1, "3f4a55")
    # Порог
    c.rect(0, HEIGHT - 3, 63, HEIGHT - 1, f[1])
    c.rect(0, HEIGHT - 3, 63, HEIGHT - 3, f[2])
    fit_opening(c, name)


# ---------- Лестница и люк ----------

OLD_WOOD = "33271f", "4b3b2e", "5f4b3a", "765e48", "8c725a", "a1876c"
LADDER_CUT = 112


def leaning(x0, x1, high, d0, thick, slope):
    """Брус, наклонённый от нас: чем выше, тем дальше."""
    return lambda x, h, d: np.maximum(np.maximum(np.maximum(x0 - x, x - x1), np.maximum(-h, h - high)), np.maximum(d0 - (d - slope * h), d - slope * h - d0 - thick))


def cellar_ladder():
    """Приставная лестница в погребе: два бруса и перекладины. Нижняя и верхняя половины отдельно, как у лестниц дома."""
    ground, slope, near = 252, 0.2, 10
    c, s, rnd = Canvas(2 * CELL, 256), Scene(2 * CELL, 256, ground), random.Random(3)
    for x in (15, 44):
        s.add(leaning(x, x + 5, 192, near, 7, slope), OLD_WOOD, 0.1)
    for i in range(8):
        h = 16 + i * 22
        d = near + slope * h
        s.add(box(19, 45, h, h + 4, d + 1, d + 5), OLD_WOOD, rnd.choice((0, 0.3, 0.5)))
    finish(c, s, None, back=80, skirt=9)
    for part, y0, y1 in (("upper", 0, 256 - LADDER_CUT), ("lower", 256 - LADDER_CUT, 256)):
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

    for y in range(y0, y1 + 1):
        c.rect(x0, y, x1, y, shade("625d56", depth(y)))
    # Швы кладки на освещённой части стенки
    for y, start in ((y0 + 7, 0), (y0 + 15, 9), (y0 + 23, 0)):
        c.rect(x0, y, x1, y, shade("4d4943", depth(y)))
        for x in range(x0 + 6 + start, x1, 18):
            c.rect(x, y - 7, x, y - 1, shade("4d4943", depth(y - 1)))
    # Бока проёма в тени кромки
    for x in (x0, x1 - 1):
        c.rect(x, y0, x + 1, y1, "211e1c")
    # Верх лестницы: чем ниже, тем темнее
    for y in range(y0 + 3, y1 + 1):
        dark = max(0.3, depth(y))
        for x in (18, 41):
            c.rect(x - 1, y, x + 4, y, shade(k[0], dark))
            c.rect(x, y, x + 3, y, shade(k[4], dark))
            c.dot(x + 3, y, shade(k[2], dark))
    for y in (y0 + 9, y0 + 27, y0 + 43):
        dark = max(0.3, depth(y))
        c.rect(22, y - 1, 41, y + 4, shade(k[0], dark))
        c.rect(22, y, 41, y + 1, shade(k[5], dark))
        c.rect(22, y + 2, 41, y + 3, shade(k[3], dark))
    for x in (18, 41):
        c.rect(x - 1, y0 + 1, x + 4, y0 + 3, k[0])
        c.rect(x, y0 + 2, x + 3, y0 + 3, k[5])
    # Крышка стоит, чуть отклонившись назад: видны её торец и нижняя сторона с двумя поперечинами
    top = 2
    c.rect(4, top, 59, floor + 2, k[0])
    c.rect(5, top + 1, 58, top + 2, k[5])
    x = 5
    for width, tone in zip((11, 10, 12, 10, 11), (1, 1.05, 0.96, 1.04, 0.98)):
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
    "brick": lambda: brick_wall("basement_brick", "7d5a4c", "8a7b70"),
    "cellar_brick": lambda: brick_wall("cellar_brick", "7a594b", "695d54", "aca598"),
    "screed": screed, "packed_earth": packed_earth, "soil": soil, "basement_door": basement_door,
    "storage_door_1": lambda: storage_door("storage_door_1", "857261", "12"),
    "storage_door_2": lambda: storage_door("storage_door_2", "6f6a5b", "7"),
    "storage_door_3": lambda: storage_door("storage_door_3", "7a5f4c", "34"),
    "cellar_ladder": cellar_ladder, "cellar_hatch": cellar_hatch}

if __name__ == "__main__":
    draw.OUT = OUT
    os.makedirs(OUT, exist_ok=True)
    for item in sys.argv[1:] or ITEMS:
        ITEMS[item]()
