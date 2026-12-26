"""Рисует спрайты мебели и окон в палитре готовой мебели. Запуск из корня: python Tools/ArtGeneration/draw.py

Камера смотрит спереди и сверху под наклоном: у каждого предмета виден верх, а любая горизонтальная окружность —
эллипс примерно 2:1. Сколько верха видно, считает top_px по глубине предмета. Рисунок без верха save не сохранит.
Правила целиком — в скилле takeroot-pixel-art."""
import math
import os
import random
from PIL import Image
import guard  # не даёт писать поверх нарисованного

OUT = "Assets/Sprites/Generated/Furniture"
SHADOW = (0, 0, 0, 0x41)

# Дерево — со шкафа, белое — с холодильника
WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE = "7e6c60", "69514a", "483633", "3b2b29"
WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE = "cbc1ba", "bbb0aa", "ada29d", "998e8a", "817672", "544946"


def color(c):
    return c if isinstance(c, tuple) else tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


# Снято с готовой мебели: у шкафов, столов и тумб глубиной 45-60 см виден верх в 24-34 пикселя
TOP_PX_PER_CM = 0.56


def top_px(depth_cm):
    """Высота видимой верхней грани у предмета такой глубины."""
    return max(1, round(depth_cm * TOP_PX_PER_CM))


class Canvas:
    def __init__(self, w, h):
        self.has_top = False
        self.im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        self.px = self.im.load()

    def dot(self, x, y, c):
        if 0 <= x < self.im.width and 0 <= y < self.im.height:
            self.px[x, y] = color(c)

    # Прямоугольник, концы включительно; cut — срез углов
    def rect(self, x0, y0, x1, y1, c, cut=0):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                if min(x - x0, x1 - x) + min(y - y0, y1 - y) >= cut:
                    self.dot(x, y, c)

    def framed(self, x0, y0, x1, y1, fill, line, cut=0):
        self.rect(x0, y0, x1, y1, line, cut)
        self.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, fill, cut)

    def path(self, points, c):
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            n = max(abs(x1 - x0), abs(y1 - y0), 1)
            for i in range(n + 1):
                self.dot(round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n), c)

    def box(self, x0, y0, x1, depth_cm, front, colors, line):
        """Коробка: светлый верх по глубине, под ним перед высотой front. colors — верх, кромка, перед. Возвращает верх переда."""
        top = y0 + 1 + top_px(depth_cm)
        self.framed(x0, y0, x1, top + front, colors[2], line)
        self.rect(x0 + 1, y0 + 1, x1 - 1, top - 1, colors[0])
        self.rect(x0 + 1, top - 1, x1 - 1, top - 1, colors[1])
        self.rect(x0, top, x1, top, line)
        self.has_top = True
        return top + 1

    def cylinder(self, cx, bottom, width, height, fill, light, top, line):
        """Стоячий круглый предмет: низ скруглён, сверху виден эллипс 2:1. bottom — нижняя строка рисунка."""
        rx, ry = width / 2, max(1, round(width / 2) / 2)
        low, high = bottom + 1 - ry, bottom + 1 - ry - height

        def is_side(x, y):
            return abs(x + 0.5 - cx) <= rx and high <= y + 0.5 <= low or is_in_ellipse(x, y, cx, low, rx, ry) or is_in_ellipse(x, y, cx, high, rx, ry)

        solid(self, is_side, line, lambda x, y: light if x + 0.5 - cx < -rx * 0.35 else fill)
        solid(self, lambda x, y: is_in_ellipse(x, y, cx, high, rx, ry), line, lambda x, y: top)
        self.has_top = True

    def save(self, name, flat=None):
        """flat — почему у рисунка нет верха: лист бумаги на стене, свечение. Иначе верх обязателен."""
        if not self.has_top and not flat:
            raise ValueError(f"{name}: не виден верх предмета, нарисовано строго спереди. См. скилл takeroot-pixel-art")
        os.makedirs(OUT, exist_ok=True)
        self.im.save(f"{OUT}/{name}.png")


def board(c, y0, y_front, y1, right):
    """Спинка кровати: светлая верхняя грань и передняя с филёнкой."""
    c.framed(1, y0, right, y1, WOOD, WOOD_LINE)
    c.rect(2, y0 + 1, right - 1, y_front - 2, WOOD_TOP)
    c.rect(1, y_front, right, y_front, WOOD_LINE)
    for x in (6, right - 5):
        c.rect(x, y_front + 1, x, y1 - 1, WOOD_LINE)


GREEN_PLAID = "50604f", "49584a", "425043", "3b483d", "2a332c"
BLUE_PLAID = "59626e", "515a66", "49515d", "404752", "2d323b"


def cushion(c, x, y, w, n):
    """Набитая подушка: середина самая широкая, у каждой свой залом и вмятина."""
    h = 28

    def is_in(i, j):
        k = min(j, h - 1 - j)
        inset = (5, 3, 2, 1, 1, 1, 1, 1)[k] if 0 <= k < 8 else 0
        return k >= 0 and inset <= i < w - inset

    for j in range(h):
        for i in range(w):
            if not is_in(i, j):
                continue
            c.dot(x + i + 1, y + j + 4, WHITE_LOW)
    for j in range(h):
        for i in range(w):
            if not is_in(i, j):
                continue
            is_edge = not all(is_in(i + a, j + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            low = j > h * 0.72 + 2 * abs((i + 0.5) / w * 2 - 1)
            c.dot(x + i, y + j, "6b5f5b" if is_edge else WHITE_MID if low else WHITE_HI)
    for side, start, length in ((0, h - 8, 5 + n), (1, h - 9 + n, 4)) if n else ((0, h - 9, 4), (1, h - 7, 6)):
        a, d = (x + 4, 1) if side == 0 else (x + w - 5, -1)
        c.path([(a, y + start), (a + length * d, y + start - 3)], WHITE_LOW)
    # Мягкий залом от головы: дуга с тенью, у второй подушки короче и сдвинут
    middle, reach = (w * 0.45, 6) if n else (w * 0.56, 10)
    for i in range(-reach, reach + 1):
        c.dot(x + round(middle) + i, y + 12 + n * 2 - round((i / reach) ** 2 * 3), WHITE_MID)
        if abs(i) < reach - 2:
            c.dot(x + round(middle) + i, y + 11 + n * 2 - round((i / reach) ** 2 * 3), WHITE)


def blanket(c, r, plaid, folds):
    """Шерстяной плед: клетка идёт через край и темнеет на свесе, складки расходятся от отворота."""
    base, band, cross, shade, line = plaid
    left, right, top, foot = 4, r - 3, 54, 138
    rnd = random.Random(r)
    creases = [(left + (right - left) * (k + 0.5 + rnd.uniform(-0.2, 0.2)) / folds, rnd.uniform(-0.16, 0.16), rnd.randint(30, 52)) for k in range(folds)]
    start = (r - 64) // 2

    def dim(tone, k):
        return tuple(min(255, round(v * k)) for v in color(tone)[:3]) + (255,)

    for y in range(top, foot + 1):
        for x in range(left, right + 1):
            if x in (left, right) or y == foot:
                c.dot(x, y, line)
                continue
            # Полосы чуть гнутся: плед лежит на теле матраса, а не на листе
            wx = x + round(1.2 * math.sin(y / 17 + x / 40))
            wy = y + round(1.4 * math.sin(x / 13))
            stripes = ((wx - 4 - start) % 29 in range(8, 21)) + ((wy - 62) % 29 in range(8, 21))
            k = 1
            if x < left + 3 or x > right - 3 or y > 122:
                k = 0.8
            for cx, slope, length in creases:
                t = y - 64
                if 0 <= t < length:
                    off = x - round(cx + slope * t)
                    k *= 0.86 if off == 0 or off == -1 and t < length * 0.5 else 1.09 if off == 1 else 1
            c.dot(x, y, dim((base, band, cross)[stripes], k))
    # Отворот с простынёй: край неровный, под ним тень
    for x in range(left - 1, right + 2):
        end = 61 + round(1.3 * math.sin(x / 8.0 + 1))
        c.rect(x, 53, x, end, WHITE_HI)
        c.rect(x, end - 2, x, end - 1, WHITE)
        c.dot(x, 53, WHITE_EDGE)
        c.dot(x, end, WHITE_EDGE)
        if left < x < right:
            c.rect(x, end + 1, x, end + 2, shade)
        if x in (left - 1, right + 1):
            c.rect(x, 53, x, end, WHITE_EDGE)


def bed(name, width, pillows, plaid):
    """width — ширина с тенью, pillows — левые края подушек."""
    c = Canvas(width, 162)
    r = width - 2
    c.rect(0, 60, width - 1, 161, SHADOW)
    # Царги видны узкой полосой по бокам матраса
    c.framed(1, 20, r, 140, WOOD, WOOD_LINE)
    board(c, 0, 8, 44, r)
    c.rect(7, 9, r - 6, 10, WOOD_DARK)
    c.has_top = True

    # Верх царги: узкая светлая полоса и тень одеяла на ней
    for x, dx in ((2, 1), (r - 1, -1)):
        c.rect(x, 26, x, 139, WOOD_TOP)
        c.rect(x + dx, 26, x + dx, 139, WOOD_DARK)

    # Матрас с простынёй; под высокой спинкой простыня в тени
    c.framed(4, 23, r - 3, 135, WHITE, WHITE_EDGE, 2)
    c.rect(5, 24, r - 4, 26, WHITE_LOW)
    c.rect(5, 48, r - 4, 55, WHITE_MID)

    for n, x in enumerate(pillows):
        cushion(c, x, 20 + n % 2, 47 - 2 * (n % 2), n)

    blanket(c, r, plaid, 3 if width > 90 else 2)

    # Изножье
    board(c, 128, 134, 156, r)
    c.framed(10, 139, r - 9, 152, WOOD, WOOD_DARK)
    c.rect(11, 152, r - 9, 152, WOOD_TOP)
    c.rect(1, 157, r, 158, (0, 0, 0, 0))
    c.rect(1, 157, r, 159, SHADOW)
    # Под кроватью темно
    c.rect(7, 157, r - 6, 158, (0, 0, 0, 0x90))
    for x in (1, r - 5):
        c.framed(x, 155, x + 5, 159, WOOD, WOOD_LINE)
        c.rect(x + 1, 154, x + 4, 157, WOOD)
    c.save(name)


DINAMO = "Assets/Sprites/NEW ART TO BE ORGANIZED/MechanicsAndDevices/Dinamomachine/dinamo_mashine 1.png"


def washing_machine():
    """Та самая стиралка, из которой собрана динамо-машина, но целая: без таза, проводов и ручки."""
    source = Image.open(DINAMO).convert("RGBA").crop((25, 33, 70, 104))
    # У динамо-машины верх почти весь под тазом, поэтому крышка дорисована до полной глубины
    lid = top_px(55) - 19
    height = 74 + lid
    c = Canvas(47, height)
    c.rect(0, 40, 46, height - 1, SHADOW)
    c.im.paste(source, (1, lid))
    c.has_top = True

    def body(y):
        return y - 33 + lid

    line, light, main, dark, seam = "544946", "bbb0aa", "998e8a", "817672", "8c847f"
    # Крышка, которую у динамо-машины закрывают таз и провода
    c.framed(1, 0, 45, body(52), light, line)
    c.rect(2, 1, 44, body(50), main)
    c.rect(3, 2, 43, body(50), light)
    c.rect(4, 3, 42, 3, "ccc3bf")
    c.rect(3, body(49), 43, body(49), seam)
    # Ребро крышки, её торец и тень под ней
    c.rect(2, body(51), 44, body(51), "ccc3bf")
    c.rect(2, body(52), 44, body(53), main)
    c.rect(2, body(54), 44, body(54), dark)
    c.rect(3, body(55), 43, body(55), main)
    c.rect(1, body(52), 1, body(100), line)
    c.rect(45, body(52), 45, body(100), line)
    c.dot(17, body(55), dark)
    c.rect(22, body(55), 24, body(55), "4d4d55")
    # Под машиной коврик динамо-машины заменяет тень
    c.rect(1, body(101), 45, body(101), "413734")
    c.rect(1, body(102), 45, height - 1, (0, 0, 0, 0))
    c.rect(0, body(102), 46, height - 1, SHADOW)
    for x in (4, 37):
        c.rect(x, body(102), x + 5, body(103), "413734")
        c.rect(x + 1, body(102), x + 4, body(102), "625753")
    # На стекле у динамо-машины россыпь точек: стекло ровное, на ободе справа углубление под пальцы
    for y in range(body(72), body(82)):
        for x in range(27, 33):
            if is_in_ellipse(x, y, 23, body(77), 9.4, 9.4):
                c.dot(x, y, "3f454d")
    c.rect(33, body(74), 34, body(79), line)
    c.rect(35, body(74), 35, body(79), "ccc3bf")
    # Под корпусом между ножками самое тёмное место
    c.rect(10, body(102), 36, body(102), (0, 0, 0, 0xB0))
    c.save("washing_machine")


def sash(c, x0, y0, x1, y1, glass, light, dark):
    """Створка: рама со скосом внутрь и стекло с двумя бликами."""
    c.framed(x0, y0, x1, y1, WHITE, WHITE_EDGE)
    c.rect(x0 + 1, y0 + 1, x1 - 1, y0 + 1, WHITE_HI)
    c.rect(x0 + 1, y0 + 1, x0 + 1, y1 - 1, WHITE_HI)
    gx0, gy0, gx1, gy1 = x0 + 4, y0 + 4, x1 - 4, y1 - 4
    c.rect(gx0 - 1, gy0 - 1, gx1 + 1, gy1 + 1, WHITE_LINE)
    c.rect(gx0, gy1 + 1, gx1 + 1, gy1 + 1, WHITE_HI)
    c.rect(gx1 + 1, gy0, gx1 + 1, gy1 + 1, WHITE_MID)
    w, h = gx1 - gx0, gy1 - gy0
    start = w * 0.75 + h * 0.1
    for y in range(gy0, gy1 + 1):
        for x in range(gx0, gx1 + 1):
            d = x - gx0 + (y - gy0)
            c.dot(x, y, light if start <= d <= start + 6 and y < gy0 + max(6, h // 3) or w > 30 and start + 24 <= d <= start + 26 and gy0 + h // 2 < y < gy0 + h * 2 // 3 else glass)
    c.rect(gx0, gy0, gx1, gy0 + 1, dark)
    c.rect(gx0, gy0, gx0, gy1, dark)


def glass(c, alpha):
    return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (alpha,)


def handle(c, x, y):
    """Ручка выступает из рамы: розетка, светлый рычаг, тень."""
    c.rect(x, y, x + 2, y + 7, WHITE_EDGE)
    c.rect(x, y, x + 1, y + 6, "8c8587")
    c.rect(x, y, x, y + 5, WHITE_HI)
    c.rect(x - 1, y, x + 2, y + 1, WHITE_LINE)
    c.rect(x, y, x + 1, y, WHITE_HI)


# Створки: слева форточка над узкой, справа широкая. Между ними бруски рамы, под ними нижний брус
SASHES = (9, 9, 34, 31), (9, 35, 34, 81), (38, 9, 82, 81)


def window(name, glass, light, dark, is_street):
    sill = top_px(9 if is_street else 17)
    height = 85 + sill + 7
    c = Canvas(92, height)
    if is_street:
        # Наличник
        c.framed(4, 5, 87, 88, WHITE_MID, WHITE_EDGE)
        c.rect(5, 6, 86, 6, WHITE)
        c.framed(1, 0, 90, 6, WHITE, WHITE_EDGE)
        c.rect(2, 1, 89, 2, WHITE_HI)
        c.rect(5, 7, 86, 7, WHITE_LINE)
        c.rect(5, 8, 86, 8, WHITE_LOW)
    else:
        c.framed(5, 3, 86, 88, WHITE_MID, WHITE_EDGE)
        c.rect(6, 4, 85, 5, WHITE)
    x0, y0, y1 = 9, 9, 84
    c.rect(x0, y0, 82, y1, WHITE_MID)
    c.rect(x0, 32, 34, 32, WHITE_HI)
    c.rect(36, y0, 36, y1 - 4, WHITE_HI)
    c.rect(x0, 82, 82, 82, WHITE_HI)
    for left, top, right, bottom in SASHES:
        sash(c, left, top, right, bottom, glass, light, dark)
    if not is_street:
        handle(c, 32, 17)
        handle(c, 32, 54)
        handle(c, 39, 54)
    # Подоконник, снаружи — железный отлив
    top, front, line = ("8f939c", "6f737e", "3e4248") if is_street else (WHITE_HI, WHITE_MID, WHITE_EDGE)
    c.rect(4, height - 2, 87, height - 1, SHADOW)
    c.framed(1, 85, 90, height - 3, front, line)
    if is_street:
        # Жесть: скат до самого низа, тонкая загнутая кромка, бортики по концам
        c.rect(2, 86, 89, height - 5, top)
        c.rect(2, 86, 89, 86, front)
        c.rect(2, height - 5, 89, height - 5, "a9adb5")
        c.rect(2, height - 4, 89, height - 4, "5b5f69")
        for x in (2, 88):
            c.rect(x, 86, x + 1, height - 4, front)
            c.rect(x, 86, x, height - 4, "a9adb5")
    else:
        c.rect(2, 86, 89, 85 + sill, top)
        c.rect(6, 86, 85, 87, WHITE_MID)
    c.has_top = True
    c.save(name)


def window_glow():
    """Светящиеся стёкла уличного окна. Белые: цвет даёт лампа, которая горит в комнате."""
    c = Canvas(92, 96)
    for x0, y0, x1, y1 in SASHES:
        for y in range(y0 + 4, y1 - 3):
            # Свет идёт из глубины комнаты: к краям створки темнее, под потолком чуть слабее
            for x in range(x0 + 4, x1 - 3):
                edge = min(x - x0 - 4, x1 - 4 - x, y - y0 - 4)
                c.dot(x, y, "d8d8d8" if edge < 1 else "ebebeb" if edge < 3 or y < 20 else "ffffff")
    c.save("window_glow", flat="свечение")


CURTAIN = {"line": "46382a", "dark": "705c3a", "low": "7f6a43", "mid": "8b7549", "hi": "968050"}


# Ширина двери и высота проёма: над ними стена продолжается до верха
DOOR_WIDTH, DOOR_HEIGHT, WALL_HEIGHT = 64, 128, 224
TRIM_HI, TRIM, TRIM_LINE = "897b60", "615342", "3b3227"
TRIM_WIDTH = 5


def lintel(name, wall):
    """Стена над проёмом: верх готового тайла, снизу обрезанный по высоте двери."""
    c = Canvas(32, WALL_HEIGHT)
    bottom = WALL_HEIGHT - DOOR_HEIGHT
    source = Image.open(f"Assets/Sprites/tiles/NewWalls/{wall}.png").convert("RGBA")
    c.im.paste(source.crop((0, 0, 32, bottom)), (0, 0))
    c.rect(0, bottom - 2, 31, bottom - 1, TRIM_LINE)
    c.save(name, flat="кусок готовой стены")


def door_frame():
    """Наличник вокруг двери, сам проём пустой."""
    w, h, t = DOOR_WIDTH + 2 * TRIM_WIDTH, DOOR_HEIGHT + TRIM_WIDTH, TRIM_WIDTH
    c = Canvas(w, h)
    c.framed(0, 0, w - 1, h - 1, TRIM, TRIM_LINE)
    c.rect(1, 1, w - 2, 1, TRIM_HI)
    for x in (1, w - t + 1):
        c.rect(x, 1, x, h - 2, TRIM_HI)
    c.rect(t - 1, t - 1, w - t, h - 1, TRIM_LINE)
    c.rect(t, t, w - t - 1, h - 1, (0, 0, 0, 0))
    c.save("door_frame", flat="наличник почти вровень со стеной")


LANTERN = "Assets/Sprites/Outdoors/Lamppost/lantern_{}.png"
BULB = "fff3cf", "ffe2a0", "f3c877"


# Свечение рисуется поверх предмета на холсте того же размера
def lamppost():
    base, lit = (Image.open(LANTERN.format(i)).convert("RGBA") for i in (1, 2))
    base.save(f"{OUT}/lamppost.png")
    c = Canvas(*base.size)
    for y in range(12, 28):
        for x in range(base.width):
            # У включённого фонаря по пикселю обводки с каждой стороны
            r, g, b, a = lit.getpixel((x + 1, y))
            if a and r + g + b > 600 and 3 < x < 14:
                c.dot(x, y, BULB[0] if y < 22 else BULB[1])
    c.save("lamppost_glow", flat="свечение")


def is_in_ellipse(x, y, cx, cy, rx, ry):
    return ((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1


def solid(c, inside, line, tone):
    """Заливает фигуру и обводит её по внутреннему краю."""
    for y in range(c.im.height):
        for x in range(c.im.width):
            if inside(x, y):
                is_edge = not all(inside(x + a, y + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                c.dot(x, y, line if is_edge else tone(x, y))


def lampshade(c, tones, line, inner, inner_line, bulb, is_lit=False):
    """Усечённый конус, видимый сверху: сквозь верхнее кольцо видна освещённая дальняя стенка и патрон на перекладине."""
    cx, top, bottom, height = 15, (15 / 2, 4), (13.5, 6.5), 19
    rings = []
    for i in range(height + 1):
        t = i / height
        rings.append((5 + i, top[0] + (bottom[0] - top[0]) * t, top[1] + (bottom[1] - top[1]) * t))

    def half(y):
        t = min(1, max(0, (y + 0.5 - 5) / height))
        return top[0] + (bottom[0] - top[0]) * t

    def is_in(x, y):
        if y + 0.5 < 5:
            return is_in_ellipse(x, y, cx, 5, *top)
        if y + 0.5 <= 5 + height:
            return abs(x + 0.5 - cx) <= half(y)
        return is_in_ellipse(x, y, cx, 5 + height, *bottom)

    def tone(x, y):
        # Свет сверху: у обода светлее, книзу темнее, бока уходят от нас
        u = (x + 0.5 - cx) / half(min(y, 5 + height))
        low = y - 5 - height > bottom[1] * (1 - min(1, u * u)) ** 0.5 - 3.5
        k = (0 if -0.72 < u < -0.5 else 2 if u > 0.55 or u < -0.86 else 3 if u > 0.8 else 1) + (1 if low else 0)
        return tones[min(3, k)]

    solid(c, is_in, line, tone)
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, 5, *top), inner_line, lambda x, y: inner if y < 5 else inner_line if not is_lit else inner)
    c.has_top = True
    c.rect(9, 5, 20, 5, line if not is_lit else inner)
    c.rect(14, 4, 15, 6, bulb)
    # Ближняя кромка отверстия светлая
    for x in range(8, 22):
        c.dot(x, 5 + round(4 * max(0, 1 - ((x + 0.5 - cx) / top[0]) ** 2) ** 0.5), tones[0])
    c.rect(13, 5, 16, 5, bulb)


def floor_lamp():
    c = Canvas(30, 92)
    solid(c, lambda x, y: is_in_ellipse(x, y, 16, 84, 13, 7), SHADOW, lambda x, y: SHADOW)
    # Круглая подставка: верх эллипсом и тонкий бок под ним
    line, side, top, light = "2f2b2a", "4a4541", "5b5652", "77706a"
    solid(c, lambda x, y: is_in_ellipse(x, y, 15, 81, 11, 6) or is_in_ellipse(x, y, 15, 84, 11, 6), line, lambda x, y: side)
    solid(c, lambda x, y: is_in_ellipse(x, y, 15, 81, 10, 5), top, lambda x, y: top)
    solid(c, lambda x, y: is_in_ellipse(x, y, 14, 80, 7, 3), light, lambda x, y: light)
    c.rect(13, 28, 16, 81, line)
    c.rect(14, 28, 14, 81, light)
    c.rect(15, 28, 15, 81, top)
    c.rect(14, 82, 15, 82, line)
    # Под абажуром стойка в тени
    c.rect(14, 28, 15, 36, side)
    lampshade(c, (WHITE_HI, "b3a595", "a39586", "8f8173"), WHITE_EDGE, "8f8173", "6f6359", WHITE_HI)
    c.save("floor_lamp")

    glow = Canvas(30, 92)
    lampshade(glow, (BULB[1], BULB[0], BULB[1], BULB[2]), "d9a35c", BULB[1], "f3c877", "ffffff", True)
    glow.save("floor_lamp_glow")


def tv_screen():
    """Телевизор без сигнала: полосы помех на голубом экране."""
    rnd = [random.Random(i * 7919).random() for i in range(997)]
    source = Image.open("Assets/Sprites/Furniture/tv_table.png").convert("RGBA")
    c = Canvas(*source.size)
    # Почти серые помехи: экран не должен быть самым ярким пятном комнаты
    rows = "565b68", "4d5260", "434752", "4d5260"
    for y in range(4, 49):
        for x in range(21, 110):
            if source.getpixel((x, y)) == color("212228"):
                streak = rnd[(x + y * 53) // (2 + y * 7 % 3) % len(rnd)]
                c.dot(x, y, "8e93a4" if streak > 0.93 else "303948" if streak > 0.84 else "6b7080" if 27 <= y <= 31 else rows[y // 3 % 4])
    c.save("tv_screen", flat="экран готового телевизора")


def drape(c, x0, y0, y1, top_edges, low_edges, hem=4):
    """Полотно со складками. top_edges и low_edges — границы складок у карниза и внизу: складки расходятся и сливаются."""
    names = "line", "dark", "low", "mid", "hi"
    left, right = min(top_edges[0], low_edges[0]), max(top_edges[-1], low_edges[-1])
    for x in range(left, right + 1):
        for y in range(y0, y1 + hem + 2):
            t = min(1, (y - y0) / (y1 - y0))
            # У каждой складки свой изгиб, иначе все они ломаются на одной строке
            edges = [a + (b - a) * t ** (0.7 + i * 5 % 7 * 0.3) for i, (a, b) in enumerate(zip(top_edges, low_edges))]
            p = x + 0.5
            if not edges[0] <= p <= edges[-1]:
                continue
            n = max(i for i, e in enumerate(edges) if e <= p) if p < edges[-1] else len(edges) - 2
            n = min(n, len(edges) - 2)
            a, b = edges[n], edges[n + 1]
            u = (p - a) / max(1, b - a)
            near = math.sin(math.pi * u)
            # Сверху видно, что полотно волнистое: ближняя к нам часть складки кончается ниже
            end = y1 + round(near * min(hem, (b - a) / 2.4))
            # Верхний край держится на кольцах, между ними провисает
            rise = round((1 - near) * 2)
            if y > end + 1 or y < y0 + rise:
                continue
            k = 1 if p - a < 1 else 2 if u < 0.3 else 4 if 0.55 < u < 0.8 else 3
            # Тень карниза ложится по рельефу, у кромки подгибка идёт вдоль края
            if y - y0 < 2 + round((1 - near) * 4) or y == end - 3:
                k -= 1
            is_side = p - edges[0] < 1 or edges[-1] - p < 1
            c.dot(x, y, CURTAIN["line" if y == end + 1 or y == y0 + rise or is_side else names[max(1, k)]])


def curtains(name, is_open):
    # Карниз отступает от стены: сверху видны держатели и просвет до стены
    gap = top_px(9)
    c = Canvas(120, 152 + gap)
    top, bottom = 9 + gap, 143 + gap
    # Карниз — круглая палка: свет сверху, тень снизу. Полотно висит под ним на кольцах
    rod = 1 + gap
    for x in (0, 116):
        c.framed(x, 0, x + 3, 3 + gap, WOOD_TOP, WOOD_LINE)
    if is_open:
        halves = ((5, 11, 15, 21, 25, 31, 36), (5, 10, 16, 20, 26, 31, 37)), ((87, 91, 97, 101, 106, 110, 114), (85, 92, 96, 102, 105, 111, 114))
        # Тюль собран на той же палке: складки разной ширины идут от карниза до подола, подол волнится вместе с ними
        rnd = random.Random(4)
        edges = [36]
        while edges[-1] < 88:
            edges.append(edges[-1] + rnd.choice((4, 5, 7, 8, 10)))
        for x in range(36, 88):
            for y in range(rod + 3, bottom + 2):
                t = (y - rod) / (bottom - rod)
                p = x + 0.5 - 1.6 * t * math.sin(x / 9)
                n = max(i for i, e in enumerate(edges) if e <= max(36, p))
                u = (p - edges[n]) / (edges[n + 1] - edges[n])
                end = bottom - 2 + round(2.2 * math.sin(math.pi * min(1, max(0, u))))
                if y > end:
                    continue
                tone, alpha = ((0x9C, 0x92, 0x8A), 0x8C) if u < 0.2 else ((0xD8, 0xCF, 0xC8), 0x84) if 0.45 < u < 0.75 else ((0xCB, 0xC1, 0xBA), 0x5A)
                if y < top + 3:
                    tone, alpha = (0x8E, 0x84, 0x7D), 0xA0
                c.dot(x, y, tone + (0xB4 if y == end else alpha,))
    else:
        halves = ((5, 14, 23, 34, 43, 52, 60), (5, 16, 22, 36, 41, 53, 60)), ((60, 68, 79, 87, 98, 106, 114), (60, 70, 77, 90, 96, 108, 114))
    for top_edges, low_edges in halves:
        drape(c, 0, top, bottom, top_edges, low_edges)
    c.framed(3, rod, 116, rod + 5, WOOD, WOOD_LINE)
    c.rect(4, rod + 1, 115, rod + 2, WOOD_TOP)
    c.rect(4, rod + 4, 115, rod + 4, WOOD_DARK)
    for x in (0, 114):
        c.framed(x, gap, x + 5, 7 + gap, WOOD, WOOD_LINE, 1)
        c.rect(x + 2, 1 + gap, x + 3, 3 + gap, WOOD_TOP)
    if is_open:
        # Тюль на мелких крючках
        for x in range(40, 86, 6):
            c.rect(x, rod + 5, x, rod + 8, "3a3330")
            c.dot(x, rod + 6, "cbb48e")
    # Кольца над гребнями складок
    for top_edges, _ in halves:
        for a, b in zip(top_edges, top_edges[1:]):
            x = (a + b) // 2 - 1
            c.rect(x, rod - 1, x + 2, top, "3a3330")
            c.rect(x + 1, rod, x + 1, top - 1, "a08a6a")
            c.dot(x + 1, rod, "cbb48e")
    c.has_top = True
    c.save(name)


if __name__ == "__main__":
    bed("bed", 66, [9], GREEN_PLAID)
    bed("bed_double", 114, [9, 58], BLUE_PLAID)
    washing_machine()
    window("window_inside", glass("9fb2bd", 0x38), glass("d5dee2", 0x60), glass("4f5b61", 0x70), False)
    window("window_street", glass("2c363c", 0x78), glass("8b999f", 0x80), glass("1f272b", 0xA8), True)
    curtains("curtains_open", True)
    curtains("curtains_closed", False)
    lintel("lintel_inside", "105")
    lintel("lintel_street", "NewWallsStreet/105")
    door_frame()
    lamppost()
    floor_lamp()
    tv_screen()
    window_glow()
