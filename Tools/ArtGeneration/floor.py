"""Ковры на полу и велосипед. Запуск из корня: python Tools/ArtGeneration/floor.py [что рисовать]

Пол не сжат: клетка 50 см — это 32 пикселя и вдоль, и поперёк, поэтому ковёр рисуется строго сверху."""
import math
import random
import sys
import draw
from draw import Canvas, SHADOW, is_in_ellipse, solid
from interior import OUT
from wall_items import METAL, METAL_HI, METAL_LINE, METAL_LOW

FLAT = "лежит на полу, толщины не видно"


def side_fringe(c, y0, y1, line, light, seed):
    """Кисти по коротким бокам: разной длины и с разным шагом."""
    rnd = random.Random(seed)
    w, y = c.im.width, y0
    while y < y1:
        for side in (0, 1):
            n = rnd.choice((3, 4, 4, 5))
            a, b = (5 - n, 5) if side == 0 else (w - 6, w - 6 + n)
            c.rect(a, y, b, y + 2, line)
            c.rect(a + (side == 0), y + 1, b - (side == 1), y + 1, light)
        y += rnd.choice((4, 4, 5))


def carpet_classic():
    """Шерстяной ковёр 200 × 150 см: широкая кайма, поле, медальон."""
    w, h = 128, 96
    red, red_low, line, cream, blue, blue_hi = "6b332e", "5a2a27", "35191a", "a08d72", "35404e", "4a5a6a"
    c = Canvas(w, h)
    c.rect(3, 4, w - 1, h - 1, SHADOW)
    side_fringe(c, 3, h - 6, "5f5344", cream, 7)
    x0, y0, x1, y1 = 5, 1, w - 6, h - 4
    c.framed(x0, y0, x1, y1, red, line)
    c.rect(x0 + 2, y0 + 2, x1 - 2, y1 - 2, cream)
    c.rect(x0 + 3, y0 + 3, x1 - 3, y1 - 3, blue)
    c.rect(x0 + 13, y0 + 13, x1 - 13, y1 - 13, cream)
    c.rect(x0 + 14, y0 + 14, x1 - 14, y1 - 14, red)

    def motif(x, y, a, b):
        """Цветок каймы: ромб с сердцевиной."""
        for j in range(-3, 4):
            for i in range(-3, 4):
                d = abs(i) + abs(j)
                if d <= 3:
                    c.dot(x + i, y + j, a if d > 1 else b)

    mx, my = (x0 + x1) // 2, (y0 + y1) // 2
    for k in range(-4, 5):
        for y in (y0 + 8, y1 - 8):
            motif(mx + k * 12, y, red if k % 2 else blue_hi, cream)
    for k in range(-2, 3):
        for x in (x0 + 8, x1 - 8):
            motif(x, my + k * 14, red if k % 2 else blue_hi, cream)
    # Углы поля и медальон ступенями, как на тканом рисунке
    fx0, fy0, fx1, fy1 = x0 + 14, y0 + 14, x1 - 14, y1 - 14
    for y in range(fy0, fy1 + 1):
        for x in range(fx0, fx1 + 1):
            d = min(x - fx0, fx1 - x) + 1.4 * min(y - fy0, fy1 - y)
            if d < 24:
                c.dot(x, y, blue if d < 22 else cream)
    for a, b, tone in ((42, 29, blue), (28, 19, red_low), (13, 9, blue_hi)):
        solid(c, lambda x, y: abs(x - mx - 0.5) / a + abs(y - my) / b <= 1, cream, lambda x, y: tone)
    c.rect(mx - 2, my - 2, mx + 3, my + 2, cream)
    c.save("carpet_classic", FLAT)


def tufts(c, y0, y1, root, tones, line, seed):
    """Кисти пучками, как у ковра художника: растут прямо из полотна, контур только снаружи, конец скошен. root — где кончается полотно."""
    rnd = random.Random(seed)
    for side in (0, 1):
        y = y0
        while y + 4 <= y1:
            thick, n, lean = rnd.choice((4, 4, 5)), rnd.choice((4, 5, 5)), rnd.choice((-1, 0, 0, 1))
            cells = {}
            for i in range(n):
                shift = lean if i >= n - 2 else 0
                for j in range(1, thick - 1):
                    if i < n - 1 or j > 1:
                        cells[i, y + j + shift] = tones[2] if i == 0 else tones[0] if j == 1 else tones[1]
            for (i, yy) in cells:
                for di, dy in ((1, 0), (0, 1), (0, -1)):
                    if (i + di, yy + dy) not in cells:
                        c.dot(root[side] + (-(i + di) if side == 0 else i + di), yy + dy, line)
            for (i, yy), tone in cells.items():
                c.dot(root[side] + (-i if side == 0 else i), yy, tone)
            y += thick + rnd.choice((0, 0, 1))


def carpet_modern():
    """Серый тканый ковёр 200 × 150 см: ромбы двух тонов, подшитая кайма, короткие кисти."""
    w, h = 128, 95
    c = Canvas(w, h)
    base, second, light, line = "716b66", "615b58", "a39a90", "3f3a37"
    c.rect(4, 4, w - 3, h - 1, SHADOW)
    x0, y0, x1, y1 = 6, 1, w - 7, h - 3
    c.framed(x0, y0, x1, y1, "8b837a", line, 1)
    # Полотно лежит не по линейке: куски краёв сдвинуты на пиксель
    c.rect(x0 + 1, y1 - 1, x1 - 1, y1 - 1, "777069")
    c.rect(38, y0 - 1, 80, y0 - 1, line)
    c.rect(38, y0, 80, y0, "8b837a")
    c.rect(60, y1, 104, y1, "777069")
    c.rect(60, y1 + 1, 104, y1 + 1, line)
    tufts(c, 3, h - 6, (x0, x1), ("b3aa9f", light, "7f776f"), line, 11)
    c.rect(x0 + 5, y0 + 5, x1 - 5, y1 - 5, light)
    ax, ay, bx, by = x0 + 6, y0 + 6, x1 - 6, y1 - 6
    mx, my = (ax + bx) / 2, (ay + by) / 2
    a, b = (bx - ax + 1) / 4, (by - ay + 1) / 2
    for y in range(ay, by + 1):
        for x in range(ax, bx + 1):
            u, v = (x - mx) / a + (y - my) / b, (x - mx) / a - (y - my) / b
            # Линии сетки одного цвета, ромбы через один темнее
            if min(abs(u - 2 * round((u - 1) / 2) - 1), abs(v - 2 * round((v - 1) / 2) - 1)) < 0.05:
                c.dot(x, y, light)
            else:
                k = round(u / 2) + round(v / 2)
                c.dot(x, y, second if k % 2 else base)
    c.save("carpet_modern", FLAT)


def bath_mat():
    """Махровый коврик у ванны 95 × 50 см: плоские полосы разной ширины, по бокам ворс."""
    w, h = 62, 31
    c = Canvas(w, h)
    base, cream, low, line = "5f7478", "a59c90", "4d6064", "36444a"
    c.rect(2, 3, w - 1, h - 1, SHADOW)
    rnd = random.Random(5)
    for y in range(1, h - 3):
        for x, d in ((2, -1), (w - 4, 1)):
            n = rnd.choice((0, 1, 1, 2))
            c.rect(min(x, x + d * n), y, max(x, x + d * n), y, line)
            if n > 1:
                c.dot(x + d, y, base)
    c.framed(2, 0, w - 4, h - 2, base, line, 1)
    for y0, y1, tone in ((4, 4, cream), (6, 9, cream), (11, 11, cream), (13, 16, low), (18, 18, cream), (20, 23, cream), (25, 25, cream)):
        c.rect(3, y0, w - 5, y1, tone)
    c.save("bath_mat", FLAT)


def wheel(c, cx, cy, r, tire="2b2728", rim=METAL_LOW, spokes=12):
    """Колесо сбоку: шина, обод, спицы, втулка."""
    for y in range(int(cy - r) - 1, int(cy + r) + 2):
        for x in range(int(cx - r) - 1, int(cx + r) + 2):
            d = math.hypot(x - cx, y - cy)
            if r - 2.6 < d <= r + 0.3:
                c.dot(x, y, "4a4546" if y < cy - r * 0.55 and d > r - 1 else tire)
            elif r - 3.8 < d <= r - 2.6:
                c.dot(x, y, rim)
    for i in range(spokes):
        a = math.pi * (2 * i + 1) / spokes
        c.path([(round(cx + 2 * math.cos(a)), round(cy + 2 * math.sin(a))), (round(cx + (r - 4) * math.cos(a)), round(cy + (r - 4) * math.sin(a)))], "5b5557")
    c.rect(round(cx) - 1, round(cy) - 1, round(cx) + 1, round(cy) + 1, METAL_LINE)
    c.dot(round(cx), round(cy), METAL)


def tube(c, a, b, tones):
    """Труба: сверху свет, в середине цвет, снизу контур."""
    (x0, y0), (x1, y1) = a, b
    n, steep = max(abs(x1 - x0), abs(y1 - y0)), abs(y1 - y0) > abs(x1 - x0)
    core = [(round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n)) for i in range(n + 1)]
    lit = [(x - 1, y) if steep else (x, y - 1) for x, y in core]
    body = set(core) | set(lit)
    for x, y in body:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + dx, y + dy) not in body:
                c.dot(x + dx, y + dy, tones[3])
    for x, y in core:
        c.dot(x, y, tones[1])
    for x, y in lit:
        c.dot(x, y, tones[0])


def bicycle():
    """Городской велосипед боком у дальней стены, 150 см: руль уходит вглубь, поэтому на экране он почти отвесный."""
    c = Canvas(96, 76)
    green = "5b7466", "465c50", "37493f", "222d29"
    r, low = 17, 72
    back, front = (21, low - r), (75, low - r)
    c.rect(4, low - 1, 93, low + 2, SHADOW)
    for x, y in (back, front):
        wheel(c, x, y, r)
    crank, seat, head = (45, low - 13), (37, low - 41), (66, low - 43)
    # Задний треугольник тоньше основной рамы
    for a, b in ((back, crank), (back, (39, low - 36))):
        c.path([(a[0], a[1] + 1), (b[0], b[1] + 1)], green[3])
        c.path([a, b], green[1])
        c.path([(a[0], a[1] - 1), (b[0], b[1] - 1)], green[3])
    tube(c, crank, seat, green)
    tube(c, (39, low - 35), (66, low - 38), green)
    tube(c, crank, (65, low - 37), green)
    tube(c, head, front, green)
    # Крылья, багажник
    for (cx, cy), a0, a1 in ((back, 190, 335), (front, 222, 318)):
        for t in range(a0, a1):
            a = math.radians(t)
            c.dot(round(cx + (r + 2) * math.cos(a)), round(cy + (r + 2) * math.sin(a)), green[1])
            c.dot(round(cx + (r + 3) * math.cos(a)), round(cy + (r + 3) * math.sin(a)), green[3])
    # Багажник сквозной: три прутка вдоль, две поперечины
    for y in (low - 46, low - 42, low - 38):
        c.rect(8, y, 35, y, METAL)
        c.rect(8, y + 1, 35, y + 1, METAL_LINE)
    for x in (8, 21):
        c.rect(x, low - 46, x + 1, low - 37, METAL_LINE)
    for x in (12, 28):
        c.path([(x, low - 37), (21, low - r)], METAL_LINE)
    # Цепь двумя ветвями от звёздочки к каретке
    c.rect(back[0] - 1, back[1] - 1, back[0] + 2, back[1] + 2, METAL_LINE)
    c.path([(back[0], back[1] - 2), (crank[0], crank[1] - 5)], "2b2728")
    c.path([(back[0], back[1] + 3), (crank[0], crank[1] + 5)], "2b2728")
    # Дальняя педаль видна над звездой, ближняя под ней
    c.path([(crank[0] - 1, crank[1]), (crank[0] - 3, crank[1] - 8)], METAL_LINE)
    c.framed(crank[0] - 5, crank[1] - 11, crank[0] + 1, crank[1] - 9, "8c8587", "2b2728")
    solid(c, lambda x, y: math.hypot(x - crank[0], y - crank[1]) <= 5.3, METAL_LINE, lambda x, y: METAL_LOW)
    for dx, dy in ((-2, -2), (2, -2), (-2, 2), (2, 2)):
        c.dot(crank[0] + dx, crank[1] + dy, "2b2728")
    for d, tone in ((0, METAL_HI), (1, METAL_LINE)):
        c.path([(crank[0] + d, crank[1]), (crank[0] + 5 + d, crank[1] + 8)], tone)
    c.framed(crank[0] + 2, crank[1] + 8, crank[0] + 9, crank[1] + 10, "4a4546", "2b2728")
    # Седло: сверху видно сиденье целиком
    c.rect(36, low - 48, 38, low - 41, METAL_LINE)
    c.rect(37, low - 48, 37, low - 41, METAL)
    solid(c, lambda x, y: is_in_ellipse(x, y, 34, low - 53, 8, 6) or 34 <= x <= 47 and abs(y + 0.5 - low + 53) <= 5.5 - (x - 34) * 0.28, "1f1a1a", lambda x, y: "5a4438" if y < low - 52 else "46342c")
    # Руль: вынос держит дугу посередине, ручки расходятся вглубь и к нам поровну
    c.rect(65, low - 57, 67, low - 43, METAL_LINE)
    c.rect(66, low - 57, 66, low - 43, METAL)
    bend = [(x, low - y) for x, y in ((60, 66), (63, 66), (66, 65), (68, 62), (69, 57), (69, 53), (67, 49), (64, 47), (60, 47))]
    for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        c.path([(x + dx, y + dy) for x, y in bend], METAL_LINE)
    c.path(bend, METAL_HI)
    c.framed(65, low - 59, 71, low - 55, METAL, METAL_LINE, 1)
    for y in (low - 67, low - 48):
        c.framed(52, y, 60, y + 3, "46342c", "1f1a1a", 1)
        c.rect(54, y + 1, 59, y + 1, "5a4438")
    # Фара
    c.rect(67, low - 40, 70, low - 39, METAL_LINE)
    c.framed(69, low - 43, 75, low - 37, METAL_LOW, METAL_LINE, 1)
    c.rect(73, low - 42, 74, low - 38, "cbc1ba")
    c.has_top = True
    c.save("bicycle")


def stroller():
    """Детская коляска-люлька боком, 100 × 55 см: сверху видно одеяло, капюшон поднят слева."""
    c = Canvas(66, 82)
    cloth, hi, low_tone, line = "46566a", "586a80", "38465a", "1f2833"
    low = 77
    # Колея 55 см, поэтому дальние колёса целиком за люлькой, под днищем видны только оси и тень до них
    c.rect(4, low - 28, 60, low + 2, SHADOW)
    c.rect(8, low + 3, 57, low + 3, SHADOW)
    tube(c, (54, low - 54), (58, low - 74), (METAL, METAL_LOW, METAL_LOW, METAL_LINE))
    for x in (15, 47):
        c.framed(x - 1, low - 28, x + 2, low - 8, METAL_LOW, METAL_LINE)
    # Корзина для вещей висит между осями
    c.framed(18, low - 19, 45, low - 9, "3a3436", "221e1f", 1)
    c.rect(19, low - 18, 44, low - 15, "2b2728")
    c.rect(19, low - 14, 44, low - 14, "4d4648")
    for (x0, y0), (x1, y1) in (((15, low - 8), (43, low - 27)), ((47, low - 8), (19, low - 27))):
        tube(c, (x0, y0), (x1, y1), (METAL_HI, METAL, METAL_LOW, METAL_LINE))
    for x in (15, 47):
        wheel(c, x, low - 8, 8, spokes=0)
        # Щиток колеса закрывает концы труб: втулка и четыре ровные спицы
        for j in range(-4, 5):
            for i in range(-4, 5):
                if math.hypot(i, j) <= 4.4:
                    c.dot(x + i, low - 8 + j, "8c8587" if i * j == 0 else "413734")
        c.rect(x - 1, low - 9, x + 1, low - 7, METAL_LOW)
        c.dot(x, low - 9, "a9a39f")
    # Люлька: борт спереди, сверху нутро с одеялом
    c.framed(6, low - 52, 56, low - 26, cloth, line, 3)
    c.rect(7, low - 33, 55, low - 29, low_tone)
    c.rect(9, low - 28, 53, low - 27, low_tone)
    c.rect(8, low - 28, 54, low - 28, low_tone)
    solid(c, lambda x, y: 6 <= x <= 56 and low - 58 <= y <= low - 41 and min(x - 6, 56 - x) + min(y - low + 58, low - 41 - y) >= 4, line, lambda x, y: hi)
    solid(c, lambda x, y: 9 <= x <= 53 and low - 56 <= y <= low - 43 and min(x - 9, 53 - x) + min(y - low + 56, low - 43 - y) >= 3, line, lambda x, y: "857a72" if y < low - 53 else "a1948a")
    # Отворот пододеяльника и складки одеяла
    c.rect(33, low - 55, 36, low - 44, "cbc1ba")
    c.rect(37, low - 55, 37, low - 44, "85796f")
    for x0, y0, x1, y1 in ((41, 54, 43, 47), (47, 53, 48, 48)):
        c.path([(x0, low - y0), (x1, low - y1)], "8d8076")
    c.rect(38, low - 44, 51, low - 44, "8d8076")
    # Капюшон: дуги ткани сходятся к шарниру на борту
    hinge = (18, low - 41)

    def is_hood(x, y):
        return is_in_ellipse(x, y, 18.5, low - 47, 14, 25) and y <= low - 41

    solid(c, is_hood, line, lambda x, y: hi if y < low - 63 + abs(x - 18) // 4 else cloth if y < low - 46 else low_tone)
    for tip in ((9, low - 65), (18, low - 70), (26, low - 66)):
        c.path([hinge, tip], low_tone)
    c.framed(16, low - 43, 20, low - 39, METAL_LOW, METAL_LINE, 1)
    # Ближняя труба ручки, перекладина уходит вглубь и на экране почти отвесна
    tube(c, (54, low - 35), (59, low - 57), (METAL_HI, METAL, METAL_LOW, METAL_LINE))
    c.framed(52, low - 37, 56, low - 33, METAL_LOW, METAL_LINE, 1)
    c.rect(58, low - 59, 60, low - 54, METAL_LINE)
    c.rect(59, low - 58, 59, low - 55, METAL_HI)
    c.framed(57, low - 75, 60, low - 58, "4f3d38", "2a2020", 1)
    c.rect(58, low - 74, 58, low - 60, "7e6c60")
    c.has_top = True
    c.save("stroller")


ALL = carpet_classic, carpet_modern, bath_mat, bicycle, stroller

if __name__ == "__main__":
    draw.OUT = OUT
    for item in ALL:
        if len(sys.argv) < 2 or item.__name__ in sys.argv[1:]:
            item()
