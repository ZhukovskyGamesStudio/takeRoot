"""Рисует спрайты кровати и окна в палитре готовой мебели. Запуск из корня: python Tools/ArtGeneration/draw.py"""
import os
from PIL import Image

OUT = "Assets/Sprites/Furniture/Generated"
SHADOW = (0, 0, 0, 0x41)

# Дерево — со шкафа, белое — с холодильника
WOOD_TOP, WOOD, WOOD_DARK, WOOD_LINE = "7e6c60", "69514a", "483633", "3b2b29"
WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE = "cbc1ba", "bbb0aa", "ada29d", "998e8a", "817672", "544946"


def color(c):
    return c if isinstance(c, tuple) else tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


class Canvas:
    def __init__(self, w, h):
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

    def save(self, name):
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
    c = Canvas(47, 74)
    c.rect(0, 40, 46, 73, SHADOW)
    c.im.paste(source, (1, 0))

    def body(y):
        return y - 33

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
    c.rect(1, body(102), 45, 73, (0, 0, 0, 0))
    c.rect(0, body(102), 46, 73, SHADOW)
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
            c.dot(x, y, light if start <= d <= start + 7 or start + 11 <= d <= start + 13 else glass)
    c.rect(gx0, gy0, gx1, gy0 + 1, dark)
    c.rect(gx0, gy0, gx0, gy1, dark)


def handle(c, x, y):
    c.rect(x, y, x, y + 6, WHITE_EDGE)


def window(name, glass, light, dark, is_street):
    c = Canvas(92, 96)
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
    top, front, line = ("8f939c", "6f737e", "3e4248") if is_street else (WHITE_HI, WHITE, WHITE_EDGE)
    c.rect(4, 94, 87, 95, SHADOW)
    c.framed(1, 85, 90, 93, front, line)
    c.rect(2, 86, 89, 89, top)
    c.save(name)


CURTAIN = {"line": "46382a", "dark": "705c3a", "low": "7f6a43", "mid": "8b7549", "hi": "968050"}


def cloth(c, x0, x1, y0, y1, folds, cap=None):
    """Полотно со складками; folds — ширины складок слева направо."""
    x = x0
    for n, width in enumerate(folds):
        drop = (0, 1, 0, 2)[n % 4]
        for i in range(width):
            if x > x1:
                return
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
    c = Canvas(120, 150)
    left = [10, 8, 11] if is_open else [11, 9, 12, 10, 12]
    widths = sum(left)
    for x0, folds in ((6, left), (113 - widths + 1, left[::-1])):
        x1 = x0 + widths - 1
        c.rect(x0 - 1, 7, x1 + 1, 145, CURTAIN["line"])
        cloth(c, x0, x1, 7, 143, folds)
    if is_open:
        # Тюль: окно сквозь него видно
        for x in range(6 + widths + 1, 113 - widths):
            shade = 0x78 if (x - 6) % 7 in (0, 1) else 0x50
            for y in range(7, 142):
                c.dot(x, y, (0xCB, 0xC1, 0xBA, shade))
            c.dot(x, 141, (0xCB, 0xC1, 0xBA, 0xA0))
    # Карниз
    c.framed(3, 2, 116, 6, WOOD, WOOD_LINE)
    c.rect(4, 3, 115, 3, WOOD_TOP)
    for x in (0, 114):
        c.framed(x, 1, x + 5, 7, WOOD, WOOD_LINE, 1)
        c.rect(x + 2, 2, x + 3, 3, WOOD_TOP)
    c.save(name)


class Side:
    """Боковая стена в проекции игры: сдвиг вглубь комнаты и высота одинаково поднимают точку на экране.

    x — насколько предмет выступает из стены, y — вдоль стены от нас, z — высота от пола.
    Стена слева, комната справа; для другой стены спрайт отражают. bottom — y + z нижнего края спрайта.
    """
    def __init__(self, width, bottom, top):
        self.c = Canvas(width, top - bottom)
        self.top = top

    def row(self, y, z):
        return self.top - 1 - y - z

    # Обращённая к нам грань
    def front(self, x0, x1, y, z0, z1, c):
        self.c.rect(x0, self.row(y, z1 - 1), x1, self.row(y, z0), c)

    # Верхняя грань
    def lid(self, x0, x1, y0, y1, z, c):
        self.c.rect(x0, self.row(y1 - 1, z), x1, self.row(y0, z), c)

    def box(self, x1, y0, y1, z0, z1, lid, front, line):
        """Брусок от стены до x1: контур, светлый верх, тёмный торец."""
        self.c.rect(0, self.row(y1 - 1, z1), x1, self.row(y0, z0), line)
        self.lid(0, x1 - 1, y0, y1 - 1, z1, lid)
        self.front(0, x1 - 1, y0, z0 + 1, z1 - 1, front)


# Те же высоты, что у окна спереди
SILL, SILL_TOP, WINDOW_TOP, WINDOW_WIDTH = 52, 60, 142, 82


# Высоты низа и верха форточки и створки под ней
VENT, CASEMENT = (112, 137), (62, 114)


def window_side(name, opened=None, is_street=False):
    s = Side(34 if opened else 11, SILL - 2, WINDOW_WIDTH + WINDOW_TOP + 1)
    top, front, line = ("8f939c", "6f737e", "3e4248") if is_street else (WHITE_HI, WHITE_LOW, WHITE_EDGE)
    s.front(0, 8, 0, SILL - 2, SILL, SHADOW)
    s.box(9, 0, WINDOW_WIDTH, SILL, SILL_TOP, top, front, line)
    # Тень рамы на подоконнике
    s.lid(5, 6, 1, WINDOW_WIDTH - 1, SILL_TOP, "7d818c" if is_street else WHITE_MID)
    s.box(4, 3, WINDOW_WIDTH - 3, SILL_TOP, WINDOW_TOP, WHITE_HI, WHITE_MID, WHITE_EDGE)
    s.front(0, 0, 3, SILL_TOP + 1, WINDOW_TOP - 1, WHITE_LOW)
    if opened:
        # Распахнутая в комнату створка повёрнута к нам стеклом
        y, (z0, z1) = 30, opened
        r0, r1 = s.row(y, z1), s.row(y, z0)
        s.c.rect(4, r0 - 2, 31, r0, WHITE_EDGE)
        s.c.rect(5, r0 - 1, 30, r0 - 1, WHITE_HI)
        sash(s.c, 4, r0, 31, r1, "8a979d", "a1abaf", "748187")
        handle(s.c, 29, (r0 + r1) // 2 - 3)
    s.c.save(name)


def curtains_side():
    """Раздвинутые шторы с тюлем на боковом окне. Нижний край на 8 пикселей выше пола."""
    s = Side(17, 0, 246)
    c = s.c
    z0, z1, near, far = 18, 152, -10, 64

    def bundle(y, depth):
        r0, r1 = s.row(y + depth, z1), s.row(y, z0)
        c.rect(0, r0, 13, r1, CURTAIN["line"])
        for x, tone in enumerate(["dark", "low", "mid", "hi", "hi", "low", "dark", "low", "mid", "hi", "hi", "mid", "low"]):
            c.rect(x, s.row(y, z1), x, r1 - (1 if x < 6 else 0), CURTAIN[tone])
            c.dot(x, r1 - 4, CURTAIN["low"])
        # Сверху видны концы складок
        for y_fold in range(depth):
            c.rect(0, r0 + 1 + y_fold, 12, r0 + 1 + y_fold, CURTAIN["dark" if y_fold % 7 == 0 else "low" if y_fold % 7 < 3 else "mid"])

    bundle(far, 24)
    # Тюль между полотнами
    r = s.row(far, z1)
    for y in range(s.row(near + 24, z1), s.row(far, z0) + 1):
        for x in range(0, 9):
            if y <= s.row(near + 24, z1):
                c.dot(x, y, (0xCB, 0xC1, 0xBA, 0x78))
    bundle(near, 24)
    # Карниз вдоль стены
    s.lid(4, 8, near - 4, 88, z1 + 4, WOOD_LINE)
    s.lid(5, 7, near - 3, 87, z1 + 4, WOOD)
    s.lid(5, 5, near - 3, 87, z1 + 4, WOOD_TOP)
    s.front(4, 8, near - 4, z1 - 1, z1 + 5, WOOD_LINE)
    s.front(5, 7, near - 4, z1, z1 + 4, WOOD)
    c.save("curtains_side")


if __name__ == "__main__":
    bed("bed", 66, [9], GREEN_PLAID)
    bed("bed_double", 114, [9, 58], BLUE_PLAID)
    washing_machine()
    window("window_inside", "8a979d", "a1abaf", "748187", False)
    window("window_street", "475157", "5c676d", "353d42", True)
    window_side("window_side")
    window_side("window_side_vent", VENT)
    window_side("window_side_open", CASEMENT)
    window_side("window_side_street", is_street=True)
    curtains_side()
    curtains("curtains_open", True)
    curtains("curtains_closed", False)
