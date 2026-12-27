"""Двери лифта в подъезде и машинное помещение на крыше девятиэтажки. Запуск из корня: python Tools/ArtGeneration/lift.py"""
import draw
import guard  # не даёт писать поверх нарисованного
from draw import Canvas, top_px
from yard import shade

STEEL, FRAME, DARK = "8b9092", "6c7173", "3c4042"


def doors():
    """Проём 0,9 на 2,1 м, створки утоплены в стену. Рядом кнопка вызова."""
    c = Canvas(96, 148)
    # Обрамление из гнутой стали выступает на пару сантиметров
    c.framed(8, 4, 79, 147, FRAME, DARK)
    c.rect(9, 5, 78, 6, shade(FRAME, 1.35))
    c.rect(9, 7, 9, 146, shade(FRAME, 1.15))
    c.framed(14, 13, 73, 147, STEEL, DARK)
    # Тень проёма на створках
    c.rect(15, 14, 72, 17, shade(STEEL, 0.62))
    c.rect(15, 18, 16, 146, shade(STEEL, 0.75))
    c.rect(43, 14, 44, 146, DARK)
    for left in (17, 45):
        c.rect(left, 18, left, 146, shade(STEEL, 1.12))
        for x in (left + 7, left + 16, left + 22):
            c.rect(x, 18, x, 146, shade(STEEL, 0.95))
    # Потёртости внизу и царапины у стыка
    for x, y, w in ((19, 128, 9), (48, 133, 14), (30, 139, 11), (60, 125, 7), (34, 84, 6), (47, 92, 5)):
        c.rect(x, y, x + w, y, shade(STEEL, 0.86))
    c.rect(15, 145, 72, 146, "55595b")
    c.framed(84, 70, 93, 88, "a4a8a8", DARK)
    c.framed(87, 74, 90, 77, "b5603f", "5e3528")
    c.framed(87, 81, 90, 84, "77797a", DARK)
    c.save("lift_doors", flat="створки вровень со стеной")


def machine_room():
    """Будка над шахтой: 3 на 2,5 м, высота 2,2 м. Плиты со швом, железная дверь, крыша из рубероида со свесом."""
    w, wall = 192, 141
    top = 140
    c, base = Canvas(w + 40, top + wall + 8), "a09f99"
    left, right = 4, w - 5
    # Тень вправо и вниз на крыше дома
    for y in range(40, top + wall + 6):
        c.rect(right - 2, y, min(w + 34, right + 4 + (y - 40) // 3), y, (0, 0, 0, 0x48))
    c.framed(left, top - 3, right, top + wall, base, "4b4a47")
    for x in range(left + 2, right - 1, 7):
        for y in range(top + 6 + x % 5, top + wall - 5, 13):
            c.rect(x, y, x + 2 + (x + y) % 3, y, shade(base, 0.965 if (x + y) % 2 else 1.035))
    c.rect(94, top + 3, 96, top + wall - 1, "6f6e6a")
    c.rect(97, top + 3, 97, top + wall - 1, shade(base, 1.08))
    # Крыша со свесом: верх виден целиком
    c.framed(0, 0, w - 1, top, "5d5c5b", "343332")
    for x in (48, 97, 145):
        c.rect(x, 5, x, top - 6, "4f4e4d")
        c.rect(x + 1, 5, x + 1, top - 6, "686766")
    c.rect(1, 1, w - 2, 4, "7b7b79")
    c.rect(1, 1, 4, top - 5, "747472")
    c.rect(w - 5, 1, w - 2, top - 5, "6a6a68")
    c.rect(1, top - 5, w - 2, top - 5, "343332")
    c.rect(1, top - 4, w - 2, top - 1, "8d8d89")
    c.rect(left + 1, top + 1, right - 1, top + 5, shade(base, 0.72))
    c.rect(left + 1, top + wall - 4, right - 1, top + wall - 1, shade(base, 0.74))
    # Дверь 0,9 на 1,9 м
    d = "5f6b70"
    c.framed(24, top + 17, 82, top + wall - 3, d, "2f3537")
    c.rect(25, top + 18, 81, top + 18, shade(d, 1.25))
    c.rect(25, top + 19, 25, top + wall - 4, shade(d, 1.12))
    c.framed(31, top + 27, 75, top + wall - 12, shade(d, 1.04), shade(d, 0.78))
    c.framed(70, top + 77, 78, top + 83, "8f9698", "2f3537")
    c.framed(44, top + 40, 62, top + 56, "b39a4b", "4c4224")
    c.path([(54, top + 43), (50, top + 49), (55, top + 49), (51, top + 54)], "4c4224")
    # Вентиляционная решётка
    c.framed(122, top + 42, 162, top + 70, "50524f", "363735")
    for y in range(top + 46, top + 68, 5):
        c.rect(124, y, 160, y + 1, "898b87")
    c.has_top = True
    c.save("machine_room")


if __name__ == "__main__":
    draw.OUT = "Assets/Sprites/Generated/Yard"
    doors()
    machine_room()
