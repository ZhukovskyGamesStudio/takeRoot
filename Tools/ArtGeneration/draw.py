"""Рисует спрайты мебели и окон в палитре готовой мебели. Запуск из корня: python Tools/ArtGeneration/draw.py

Камера смотрит спереди и сверху под наклоном: у каждого предмета виден верх, а любая горизонтальная окружность —
эллипс примерно 2:1. Сколько верха видно, считает top_px по глубине предмета. Рисунок без верха save не сохранит.
Правила целиком — в скилле takeroot-pixel-art."""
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


def pillow(c, x, y, w, h, fill, line):
    insets = [5, 3, 2, 1, 1]

    def is_inside(i, r):
        k = min(r, h - 1 - r)
        # Середина чуть уже углов, иначе подушка похожа на кирпич
        inset = -1 if k < 0 else insets[k] if k < len(insets) else 1 if k > 9 else 0
        return k >= 0 and inset <= i < w - inset

    for r in range(h):
        for i in range(w):
            if is_inside(i, r):
                is_edge = not all(is_inside(i + a, r + b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                c.dot(x + i, y + r, line if is_edge else fill)


GREEN_PLAID = "50604f", "49584a", "425043", "3b483d", "2a332c"
BLUE_PLAID = "59626e", "515a66", "49515d", "404752", "2d323b"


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

    # Матрас с простынёй
    c.framed(4, 23, r - 3, 135, WHITE, WHITE_EDGE, 2)
    c.rect(5, 25, r - 4, 26, WHITE_HI)
    c.rect(5, 48, r - 4, 55, WHITE_MID)

    # Подушка: светлый верх, как у подушек дивана, и тень под ней
    for x in pillows:
        pillow(c, x + 1, 28, 47, 24, WHITE_LOW, WHITE_LOW)
        pillow(c, x, 20, 47, 28, WHITE, "6b5f5b")
        pillow(c, x + 2, 22, 43, 17, WHITE_HI, WHITE_HI)
        c.rect(x + 4, 45, x + 42, 46, WHITE_MID)
        c.rect(x + 2, 43, x + 3, 44, WHITE_MID)
        c.rect(x + 43, 43, x + 44, 44, WHITE_MID)
        for crease, d in ((x + 4, 1), (x + 42, -1)):
            c.path([(crease, 41), (crease + 3 * d, 38)], WHITE_LOW)

    # Шерстяной плед в крупную клетку: полосы едва заметны, чтобы не спорить с гладкой мебелью
    base, band, cross, shade, line = plaid
    c.framed(3, 54, r - 2, 138, base, line, 1)
    start = (r - 64) // 2
    for y in range(62, 138):
        for x in range(4, r - 2):
            stripes = ((x - 4 - start) % 29 in range(8, 21)) + ((y - 62) % 29 in range(8, 21))
            c.dot(x, y, (base, band, cross)[stripes])
    # Отвёрнутый край с простынёй
    c.framed(3, 53, r - 2, 63, WHITE_HI, WHITE_EDGE, 1)
    c.rect(4, 60, r - 3, 62, WHITE)
    c.rect(4, 64, r - 3, 65, shade)
    # Плед свисает по бокам и у изножья
    c.rect(4, 66, 5, 137, shade)
    c.rect(r - 4, 66, r - 3, 137, shade)
    c.rect(4, 123, r - 3, 137, shade)
    c.rect(6, 121, 8, 122, shade)
    c.rect(r - 7, 121, r - 5, 122, shade)

    # Изножье
    board(c, 128, 134, 156, r)
    c.framed(10, 139, r - 9, 152, WOOD, WOOD_DARK)
    c.rect(11, 152, r - 9, 152, WOOD_TOP)
    c.rect(1, 157, r, 158, (0, 0, 0, 0))
    c.rect(1, 157, r, 159, SHADOW)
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
    c.rect(2, body(51), 44, body(51), main)
    c.rect(2, body(52), 44, body(52), light)
    c.rect(2, body(53), 44, body(53), main)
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
    c.rect(x, y, x, y + 6, WHITE_EDGE)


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
        c.rect(5, 7, 86, 8, WHITE_LOW)
    else:
        c.framed(5, 3, 86, 88, WHITE_MID, WHITE_EDGE)
        c.rect(6, 4, 85, 5, WHITE)
    x0, y0, y1 = 9, 9, 86
    # Слева форточка над узкой створкой, справа широкая
    sash(c, x0, y0, 36, 32, glass, light, dark)
    sash(c, x0, 33, 36, y1, glass, light, dark)
    sash(c, 37, y0, 82, y1, glass, light, dark)
    if not is_street:
        handle(c, 34, 18)
        handle(c, 34, 56)
        handle(c, 39, 56)
    # Подоконник, снаружи — железный отлив
    top, front, line = ("8f939c", "6f737e", "3e4248") if is_street else (WHITE_HI, WHITE_MID, WHITE_EDGE)
    c.rect(4, height - 2, 87, height - 1, SHADOW)
    c.framed(1, 85, 90, height - 3, front, line)
    c.rect(2, 86, 89, 85 + sill, top)
    c.has_top = True
    c.save(name)


def window_glow():
    """Светящиеся стёкла уличного окна. Белые: цвет даёт лампа, которая горит в комнате."""
    c = Canvas(92, 96)
    for x0, y0, x1, y1 in ((9, 9, 36, 32), (9, 33, 36, 86), (37, 9, 82, 86)):
        for y in range(y0 + 4, min(y1 - 3, 85)):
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


def lampshade(c, tones, line, inner, inner_line, bulb):
    """Усечённый конус, видимый сверху: сквозь верхнее кольцо видна дальняя стенка изнутри."""
    cx, top, bottom, height = 15, (15 / 2, 4), (13.5, 6.5), 21
    rings = []
    for i in range(height + 1):
        t = i / height
        rings.append((5 + i, top[0] + (bottom[0] - top[0]) * t, top[1] + (bottom[1] - top[1]) * t))

    def tone(x, y):
        # Ткань круглая: светлее слева, темнее справа
        front = [rx for cy, rx, ry in rings if is_in_ellipse(x, y, cx, cy, rx, ry)]
        u = (x + 0.5 - cx) / max(front)
        return tones[0] if u < -0.62 else tones[1] if u < 0.2 else tones[2] if u < 0.62 else tones[3]

    solid(c, lambda x, y: any(is_in_ellipse(x, y, cx, cy, rx, ry) for cy, rx, ry in rings), line, tone)
    solid(c, lambda x, y: is_in_ellipse(x, y, cx, rings[0][0], *top), inner_line, lambda x, y: inner)
    c.has_top = True
    c.rect(13, 5, 16, 6, bulb)
    c.rect(14, 4, 15, 4, bulb)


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
    lampshade(c, (WHITE_HI, "b3a595", "a39586", "8f8173"), WHITE_EDGE, "6f6359", WHITE_EDGE, WHITE_HI)
    c.save("floor_lamp")

    glow = Canvas(30, 92)
    lampshade(glow, (BULB[1], BULB[0], BULB[1], BULB[2]), "d9a35c", BULB[1], "f3c877", "ffffff")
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


def cloth(c, x0, x1, y0, y1, folds, cap=None):
    """Полотно со складками; folds — ширины складок слева направо."""
    x = x0
    for n, width in enumerate(folds):
        for i in range(width):
            if x > x1:
                return
            # Сверху видно, что полотно волнистое: складка, которая ближе к нам, на рисунке ниже
            near = (i + 1) * (width - i) * 4 / (width + 1) ** 2
            drop = round(near * (3, 4)[n % 2])
            tone = "dark" if i == 0 else "low" if i < 3 else "hi" if width - 5 <= i < width - 1 else "mid"
            for y in range(y0, y1 + drop + 1):
                c.dot(x, y, CURTAIN[tone])
            # Кромка внизу и сборка у карниза
            c.dot(x, y1 + drop - 3, CURTAIN["low" if tone != "dark" else "dark"])
            c.dot(x, y1 + drop + 1, CURTAIN["line"])
            for y in range(y0, y0 + 3):
                c.dot(x, y, CURTAIN["dark"])
            x += 1


def curtains(name, is_open):
    # Карниз отступает от стены: сверху видны держатели и просвет до стены
    gap = top_px(9)
    c = Canvas(120, 152 + gap)
    top, bottom = 7 + gap, 143 + gap
    left = [10, 8, 11] if is_open else [11, 9, 12, 10, 12]
    widths = sum(left)
    c.rect(6, 5, 113, 2 + gap, SHADOW)
    for x in (16, 101):
        c.framed(x, 0, x + 3, 3 + gap, WOOD_TOP, WOOD_LINE)
    for x0, folds in ((6, left), (113 - widths + 1, left[::-1])):
        x1 = x0 + widths - 1
        c.rect(x0 - 1, top, x0 - 1, bottom + 1, CURTAIN["line"])
        c.rect(x1 + 1, top, x1 + 1, bottom + 1, CURTAIN["line"])
        cloth(c, x0, x1, top, bottom, folds)
    if is_open:
        # Тюль: окно сквозь него видно
        for x in range(6 + widths + 1, 113 - widths):
            shade = 0x78 if (x - 6) % 7 in (0, 1) else 0x50
            for y in range(top, bottom - 1):
                c.dot(x, y, (0xCB, 0xC1, 0xBA, shade))
            c.dot(x, bottom - 2 + (x - 6) % 7 // 4, (0xCB, 0xC1, 0xBA, 0xA0))
    # Карниз — круглая палка: свет сверху, тень снизу
    c.framed(3, 1 + gap, 116, 6 + gap, WOOD, WOOD_LINE)
    c.rect(4, 2 + gap, 115, 3 + gap, WOOD_TOP)
    for x in (0, 114):
        c.framed(x, gap, x + 5, 7 + gap, WOOD, WOOD_LINE, 1)
        c.rect(x + 2, 1 + gap, x + 3, 3 + gap, WOOD_TOP)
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
