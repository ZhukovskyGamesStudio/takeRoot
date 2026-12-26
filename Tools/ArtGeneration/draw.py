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


def board(c, y0, y_front, y1):
    """Спинка кровати: светлая верхняя грань и передняя с филёнкой."""
    c.framed(1, y0, 64, y1, WOOD, WOOD_LINE)
    c.rect(2, y0 + 1, 63, y_front - 2, WOOD_TOP)
    c.rect(2, y_front - 1, 63, y_front - 1, WOOD)
    c.rect(1, y_front, 64, y_front, WOOD_LINE)
    for x in (6, 59):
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


def bed():
    c = Canvas(66, 162)
    c.rect(0, 60, 65, 161, SHADOW)
    # Царги видны узкой полосой по бокам матраса
    c.framed(1, 20, 64, 140, WOOD, WOOD_LINE)
    board(c, 0, 8, 44)
    c.rect(7, 9, 58, 10, WOOD_DARK)

    # Матрас с простынёй
    c.framed(4, 23, 61, 135, WHITE, WHITE_EDGE, 2)
    c.rect(5, 25, 60, 26, WHITE_HI)
    c.rect(5, 48, 60, 55, WHITE_MID)

    # Подушка: светлый верх, как у подушек дивана, и тень под ней
    pillow(c, 10, 28, 47, 24, WHITE_LOW, WHITE_LOW)
    pillow(c, 9, 20, 47, 28, WHITE, "6b5f5b")
    pillow(c, 11, 22, 43, 17, WHITE_HI, WHITE_HI)
    c.rect(13, 45, 51, 46, WHITE_MID)
    c.rect(11, 43, 12, 44, WHITE_MID)
    c.rect(52, 43, 53, 44, WHITE_MID)
    for x, d in ((13, 1), (51, -1)):
        c.path([(x, 41), (x + 3 * d, 38)], WHITE_LOW)

    # Шерстяной плед в крупную клетку: полосы едва заметны, чтобы не спорить с гладкой мебелью
    base, band, cross, shade, line = "50604f", "49584a", "425043", "3b483d", "2a332c"
    c.framed(3, 54, 62, 138, base, line, 1)
    for y in range(62, 138):
        for x in range(4, 62):
            stripes = ((x - 4) % 29 in range(8, 21)) + ((y - 62) % 29 in range(8, 21))
            c.dot(x, y, (base, band, cross)[stripes])
    # Отвёрнутый край с простынёй
    c.framed(3, 53, 62, 63, WHITE_HI, WHITE_EDGE, 1)
    c.rect(4, 60, 61, 62, WHITE)
    c.rect(4, 64, 61, 65, shade)
    # Плед свисает по бокам и у изножья
    c.rect(4, 66, 5, 137, shade)
    c.rect(60, 66, 61, 137, shade)
    c.rect(4, 123, 61, 137, shade)
    c.rect(6, 121, 8, 122, shade)
    c.rect(57, 121, 59, 122, shade)

    # Изножье
    board(c, 128, 134, 156)
    c.framed(10, 139, 55, 152, WOOD, WOOD_DARK)
    c.rect(11, 152, 55, 152, WOOD_TOP)
    c.rect(1, 157, 64, 158, (0, 0, 0, 0))
    c.rect(1, 157, 64, 159, SHADOW)
    for x in (1, 59):
        c.framed(x, 155, x + 5, 159, WOOD, WOOD_LINE)
        c.rect(x + 1, 154, x + 4, 157, WOOD)
    c.save("bed")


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


if __name__ == "__main__":
    bed()
    window("window_inside", "8a979d", "a1abaf", "748187", False)
    window("window_street", "475157", "5c676d", "353d42", True)
