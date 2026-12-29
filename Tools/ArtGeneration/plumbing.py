"""Рисует водопровод дома: настенный газовый котёл, а для линзы трубы, кран, водомер и стояк.
Запуск из корня: python Tools/ArtGeneration/plumbing.py

Трубы, кран и стояк белые: цвет холодной и горячей воды даёт игра."""
import math
import os
import guard  # не даёт писать поверх нарисованного
import draw
from draw import Canvas, SHADOW, WHITE_HI, WHITE, WHITE_MID, WHITE_LOW, WHITE_LINE, WHITE_EDGE, top_px, is_in_ellipse

OUT = "Assets/Sprites/Generated/Plumbing"
draw.OUT = OUT

LINE, LOW, BODY, LIGHT = "4a4f56", "a9afb6", "dfe3e7", "ffffff"
METAL_HI, METAL, METAL_LOW, METAL_LINE = "a3a3a6", "8b8b8f", "5f5f63", "3b3b3e"


def boiler():
    """Настенный котёл 42 на 68 см, глубиной 30: белый кожух, внизу панель с двумя ручками и окошком, сверху дымоход в стену."""
    w, top, flue = 27, top_px(30), 11
    front_height, stubs = 43, 5
    c = Canvas(w + 3, flue + top + front_height + stubs + 4)
    cx = w // 2
    y0 = flue
    front_top = y0 + 1 + top
    bottom = front_top + front_height
    c.rect(2, front_top + 3, w + 1, bottom + 3, SHADOW)
    # Выпуски труб под котлом уходят в стену, поэтому они в тени и видны коротко
    # Свет слева, тёмный край только справа, между трубами видно тень. Газовая латунная и толще
    steel, brass = (METAL_HI, METAL, METAL_LOW), ("d3b573", "a08a4e", "a08a4e", "4a3c22")
    for x, tones, end in ((3, steel, 1), (8, steel, 2), (12, brass, 3), (18, steel, 2), (23, steel, 1)):
        for i, tone in enumerate(tones):
            c.rect(x + i, bottom, x + i, bottom + 1 + end, tone)
            c.dot(x + i, bottom + 1, tones[-1])
    front = c.box(0, y0, w - 1, 30, front_height, (WHITE_HI, WHITE_HI, WHITE), WHITE_EDGE)
    c.rect(1, front, 1, bottom - 1, WHITE_HI)
    c.rect(w - 2, front, w - 2, bottom - 1, WHITE_MID)
    # Шов между кожухом и панелью
    c.rect(1, bottom - 13, w - 2, bottom - 13, WHITE_LOW)
    c.rect(1, bottom - 12, w - 2, bottom - 2, WHITE_MID)
    c.rect(1, bottom - 1, w - 2, bottom - 1, WHITE_LOW)
    # Две ручки по краям, между ними окошко с огоньком
    for x in (4, w - 9):
        c.rect(x, bottom - 10, x + 4, bottom - 6, WHITE_LINE, 1)
        c.rect(x + 1, bottom - 9, x + 3, bottom - 7, WHITE_HI)
        c.rect(x + 1, bottom - 7, x + 3, bottom - 7, WHITE)
    # Риски на ручках: одна на минимуме, другая повёрнута
    c.rect(6, bottom - 9, 6, bottom - 8, WHITE_LOW)
    c.rect(w - 7, bottom - 8, w - 6, bottom - 8, WHITE_LOW)
    c.framed(cx - 3, bottom - 10, cx + 3, bottom - 6, "3a4a4c", WHITE_EDGE)
    c.rect(cx - 1, bottom - 8, cx, bottom - 8, "8fbfa8")
    # Шильдик в верхнем углу
    c.rect(w - 9, front + 3, w - 4, front + 4, WHITE_LINE)
    # Дымоход выходит из середины крышки и коленом уходит в стену: сверху видно его плечо, у стены розетка
    c.rect(cx - 6, 0, cx + 6, 11, METAL_LINE, 2)
    c.rect(cx - 5, 1, cx + 5, 10, METAL_HI, 2)
    c.rect(cx - 5, 9, cx + 5, 10, METAL, 1)
    base = y0 + 10
    c.rect(cx - 4, 3, cx + 4, base, METAL_LINE, 1)
    c.rect(cx - 3, 4, cx + 3, base - 1, METAL, 1)
    c.rect(cx - 3, 5, cx - 2, base - 1, METAL_HI)
    c.rect(cx + 2, 5, cx + 3, base - 1, METAL_LOW)
    c.rect(cx - 2, 4, cx + 2, 6, METAL_HI)
    # Кольцо, которым труба стоит на крышке, и её тень
    c.rect(cx - 5, base - 1, cx + 5, base + 1, METAL_LINE, 1)
    c.rect(cx - 4, base, cx + 4, base, METAL_HI)
    c.rect(cx - 4, base + 1, cx + 4, base + 1, METAL_LINE)
    for x in (cx - 4, cx + 4):
        c.dot(x, base + 1, WHITE_HI)
    c.rect(cx - 3, base + 2, cx + 5, base + 2, WHITE_LOW)
    c.rect(cx - 1, base + 3, cx + 4, base + 3, WHITE_LOW)
    c.save("boiler")


def paint(c, x, y, across):
    """Круглая труба поперёк: блик ближе к свету, у дальнего края тень."""
    if abs(across) <= 3:
        c.dot(x, y, LINE if abs(across) > 2 else LIGHT if across > 1 else LOW if across < -1 else BODY)


def pipes():
    """Пластиковая труба на креплениях. Имя — куда уходит: 1 вверх, 2 вправо, 4 вниз, 8 влево."""
    for sides in range(1, 16):
        c = Canvas(32, 32)
        up, right, down, left = (sides & bit for bit in (1, 2, 4, 8))
        count = sum(map(bool, (up, right, down, left)))
        if count == 2 and (up or down) and (left or right):
            bend = 5
            cx, cy = 15.5 + (bend if right else -bend), 15.5 + (bend if down else -bend)
            for y in range(32):
                for x in range(32):
                    in_x, in_y = (x < cx if right else x > cx), (y < cy if down else y > cy)
                    if in_x and in_y:
                        across = bend - math.hypot(x - cx, y - cy)
                        toward = (1 if right else -1) * abs(x - cx) + (1 if down else -1) * abs(y - cy)
                        across *= -1 if toward >= 0 else 1
                    elif in_y:
                        across = 15.5 - y
                    elif in_x:
                        across = 15.5 - x
                    else:
                        continue
                    paint(c, x, y, across)
            # Муфты там, где колено надето на трубы
            if right:
                sleeve(c, 22, False)
            if left:
                sleeve(c, 8, False)
            if up:
                sleeve(c, 8, True)
            if down:
                sleeve(c, 22, True)
        else:
            for y in range(32):
                for x in range(32):
                    if up and y <= 15 or down and y >= 16:
                        paint(c, x, y, 15.5 - x)
            for y in range(32):
                for x in range(32):
                    if left and x <= 15 or right and x >= 16:
                        paint(c, x, y, 15.5 - y)
        if sides in (5, 10):
            c.save(f"pipe_{sides}_plain", flat="план стены в линзе")
            clip(c, sides == 5)
        if count > 2:
            tee(c, up, right, down, left)
        c.save(f"pipe_{sides}", flat="план стены в линзе")


def sleeve(c, at, is_vertical):
    """Муфта: на пиксель толще трубы, края тёмные."""
    for i in range(12, 20):
        for j in range(at, at + 3):
            tone = LINE if i in (12, 19) else LIGHT if i in (13, 14) else LOW if i > 16 else BODY
            c.dot(*((i, j) if is_vertical else (j, i)), tone)


def tee(c, up, right, down, left):
    """Тройник: литой, с муфтами на каждом выходе. Середина без швов."""
    if up:
        sleeve(c, 9, True)
    if down:
        sleeve(c, 20, True)
    if left:
        sleeve(c, 9, False)
    if right:
        sleeve(c, 20, False)
    c.rect(14, 14, 17, 17, BODY)
    c.rect(14, 14, 15, 15, LIGHT)
    for is_open, cells in ((up, [(x, 13) for x in range(14, 18)]), (down, [(x, 18) for x in range(14, 18)]), (left, [(13, y) for y in range(14, 18)]), (right, [(18, y) for y in range(14, 18)])):
        for x, y in cells:
            c.dot(x, y, BODY if is_open else LINE)


def clip(c, is_vertical):
    """Крепление: узкий хомут и дюбель сбоку."""
    for i in range(12, 21):
        for j in (15, 16):
            c.dot(*((i, j) if is_vertical else (j, i)), LINE if i in (12, 20) else LOW if i > 17 or j == 16 else BODY)


def tap():
    """Кран у прибора: вентиль на светлом штоке, корпус уже ручки, внизу гайка."""
    c = Canvas(8, 12)
    c.framed(0, 0, 7, 2, BODY, LINE)
    c.rect(1, 1, 3, 1, LIGHT)
    c.rect(2, 3, 5, 5, LINE)
    c.rect(3, 3, 4, 5, BODY)
    c.rect(1, 6, 6, 9, LINE)
    c.rect(2, 6, 5, 9, BODY)
    c.rect(2, 6, 3, 9, LIGHT)
    c.rect(5, 7, 5, 9, LOW)
    c.rect(0, 10, 7, 11, LINE)
    c.rect(1, 10, 6, 10, BODY)
    c.save("tap", flat="значок в линзе")


def meter(name, is_vertical):
    """Водомер на трубе: латунные муфты вдоль неё, круглый циферблат с барабанчиком всегда прямо."""
    long, wide = 20, 12
    c = Canvas(*((wide, long) if is_vertical else (long, wide)))
    line, brass, light = "4a3c22", "b2924e", "d3b573"
    for i in range(long):
        for j in range(2, 10):
            tone = line if i in (0, long - 1) or j in (2, 9) else light if j < 5 else brass
            c.dot(*((j, i) if is_vertical else (i, j)), tone)
    x0, y0 = (0, 4) if is_vertical else (4, 0)
    for radius, tone in ((6, line), (5, "eef0ec")):
        for y in range(wide):
            for x in range(wide):
                if is_in_ellipse(x, y, 6, 6, radius, radius):
                    c.dot(x0 + x, y0 + y, tone)
    c.rect(x0 + 2, y0 + 3, x0 + 9, y0 + 6, METAL_LINE)
    c.rect(x0 + 3, y0 + 4, x0 + 6, y0 + 5, "c9ccc6")
    c.rect(x0 + 7, y0 + 4, x0 + 8, y0 + 5, "c0453b")
    c.rect(x0 + 3, y0 + 8, x0 + 5, y0 + 8, LOW)
    c.save(name, flat="значок в линзе")


def riser():
    """Стояк на соседний этаж: стрелка вверх. На верхнем этаже игра переворачивает её."""
    c = Canvas(8, 14)
    c.rect(2, 4, 5, 13, LINE)
    for y in range(5):
        c.rect(max(0, 3 - y), y, min(7, 4 + y), y, LINE)
    c.rect(3, 1, 4, 12, LIGHT)
    c.rect(2, 2, 5, 2, LIGHT)
    c.rect(1, 3, 6, 3, LIGHT)
    c.save("riser", flat="значок в линзе")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    boiler()
    pipes()
    tap()
    meter("meter", False)
    meter("meter_vertical", True)
    riser()
