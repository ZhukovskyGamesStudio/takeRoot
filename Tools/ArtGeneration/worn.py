"""Поношенные материалы: доски, кирпич, земля. Образцы — ящики big_box и грядка flower_bed_lv1.

Ровных прямоугольников здесь нет: у доски рваные торцы, неровный край, свой тон, трещины и гвозди."""
import random
from PIL import Image
from draw import Canvas, color

OAK_HI, OAK, OAK_MID, OAK_LOW, OAK_LINE = "90663e", "66472b", "563e24", "44301d", "362617"
NAIL = "54595c"


class Paint:
    """Доска сверху (top) светлая, спереди (front) тёмная со светлой кромкой."""

    def __init__(self, light, base, grain, line):
        self.light, self.base, self.grain, self.line = light, base, grain, line


OAK_PAINT = Paint(OAK_HI, OAK, OAK_MID, OAK_LINE)


def shade(c, k):
    return tuple(min(255, round(v * k)) for v in color(c)[:3]) + (color(c)[3],)


def edge(rnd, length, chance=0.6):
    """Край, который местами на пиксель отступает."""
    out, value = [], 0
    while len(out) < length:
        run = rnd.randint(5, 18)
        value = 1 if value == 0 and rnd.random() < chance else 0
        out += [value] * run
    return out[:length]


def plank(c, x, y, w, h, rnd, paint=OAK_PAINT, is_front=False, nails=True, tone=None, crack=0.6):
    tone = rnd.choice((1, 0.94, 0.97, 1.05)) if tone is None else tone
    fill, low = (paint.base, paint.grain) if is_front else (paint.light, paint.base)
    fill, low, high = shade(fill, tone), shade(low, tone), shade(paint.light, tone)
    top, bottom = edge(rnd, w, 0.35), edge(rnd, w, 0.45)
    ends = [(rnd.choice((0, 0, 1, 2)), rnd.choice((0, 0, 1, 2))) for _ in range(h)]
    # Соседние строки торца связаны, иначе он похож на расчёску
    for i in range(1, h, 2):
        ends[i] = ends[i - 1]
    for j in range(h):
        for i in range(w):
            if j < top[i] or j >= h - bottom[i] or i < ends[j][0] or i >= w - ends[j][1]:
                continue
            is_low = j == h - bottom[i] - 1 or i == ends[j][0] or i == w - ends[j][1] - 1
            is_high = is_front and j <= top[i]
            c.dot(x + i, y + j, paint.line if is_front and is_low else low if is_low else high if is_high else fill)
    # Волокна: длинный штрих и сучок
    if h >= 7 and rnd.random() < crack:
        length = rnd.randint(7, max(8, min(18, w // 3)))
        sx, sy = x + rnd.randint(6, max(7, w - length - 6)), y + rnd.randint(3, h - 4)
        for i in range(length):
            c.dot(sx + i, sy + (i > length * 0.6), low)
    if h >= 8 and w > 30 and rnd.random() < 0.3:
        sx, sy = x + rnd.randint(12, w - 14), y + h // 2 - 1
        c.rect(sx + 1, sy, sx + 3, sy + 2, low)
        c.rect(sx - 3, sy + 1, sx + 7, sy + 1, low)
    if rnd.random() < 0.35 and w > 24:
        # Щель от торца
        sx = x + 2 if rnd.random() < 0.5 else x + w - 9
        c.rect(sx, y + h // 2, sx + 6, y + h // 2, paint.line if is_front else low)
    if nails and h >= 6:
        for nx in (x + 4, x + w - 6):
            c.rect(nx, y + h // 2 - 1, nx + 1, y + h // 2, NAIL)


def plank_down(c, x, y, w, h, rnd, **options):
    """Стоячая доска: та же, положенная на бок."""
    t = Canvas(h, w)
    plank(t, 0, 0, h, w, rnd, **options)
    c.im.alpha_composite(t.im.transpose(Image.Transpose.TRANSPOSE), (x, y))


def boards(c, x, y, w, heights, rnd, joints=True, **options):
    """Настил: доски поперёк, стыки вразбежку, под ними темно."""
    c.rect(x + 1, y + 1, x + w - 2, y + sum(heights) - 1, OAK_LOW)
    previous = 0
    for h in heights:
        joint = 0
        if joints and rnd.random() < 0.75:
            joint = rnd.randint(w // 4, w * 3 // 4)
            while abs(joint - previous) < 14:
                joint = rnd.randint(w // 4, w * 3 // 4)
        if joint:
            plank(c, x, y, joint, h, rnd, **options)
            plank(c, x + joint, y, w - joint, h, rnd, **options)
        else:
            plank(c, x, y, w, h, rnd, **options)
        previous, y = joint, y + h
    return y
