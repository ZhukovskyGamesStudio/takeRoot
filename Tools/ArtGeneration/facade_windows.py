"""Окна верхних этажей, какими их видно с улицы: за стеклом темнота, тюль, шторы или жалюзи. Рамы старых окон — деревянные.
Запуск из корня: python Tools/ArtGeneration/facade_windows.py

Рисунок занимает ровно стёкла (форма взята у window_glow.png) и лежит под рамой, её стекло ещё и затемняет его."""
import colorsys
import random
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from solids import color
from yard import shade

SOURCE, OUT = "Assets/Sprites/Generated/Furniture", "Assets/Sprites/Generated/Yard"
DARK = "262d31"
# Стёкла вместе: от левого края форточки до правого края большой створки
LEFT, TOP, RIGHT, BOTTOM = 13, 13, 78, 77


def behind_glass(name, paint):
    shape = Image.open(f"{SOURCE}/window_glow.png").convert("RGBA")
    out = Image.new("RGBA", shape.size)
    for y in range(shape.height):
        for x in range(shape.width):
            if shape.getpixel((x, y))[3]:
                out.putpixel((x, y), color(paint(x, y)))
    out.save(f"{OUT}/{name}.png")


def folds(x, tone, step=7):
    """Складки: светлый гребень и тёмная впадина, шаг чуть гуляет."""
    k = (x + x // 23) % step
    return shade(tone, 0.82 if k == 0 else 1.08 if k in (3, 4) else 1)


def drapes(tone, wide):
    """Шторы раздвинуты к краям, посередине темно."""
    def paint(x, y):
        # Книзу штора чуть уже: её подхватили
        width = wide - (y - TOP) // 14
        if x < LEFT + width or x > RIGHT - width:
            return folds(x, tone)
        return DARK
    return paint


def tulle(x, y):
    return folds(x, "8b9090", 9)


def tulle_and_drape(x, y):
    return folds(x, "77604a") if x > RIGHT - 20 else folds(x, "858a8a", 9)


def blinds(x, y):
    k = (y - TOP) % 5
    return "6d7173" if k == 4 else "a3a5a2" if k == 0 else "969996"


def half_drawn(x, y):
    """Рулонная штора опущена до половины."""
    if y < TOP + 33:
        return "8d8371"
    return "5d5548" if y < TOP + 36 else DARK


def plants(x, y):
    """Два горшка на подоконнике: у низа большой створки и в узкой."""
    pots = (47, "7d4c3a"), (64, "8a8578")
    for cx, tone in pots:
        if y > BOTTOM - 9 and abs(x - cx) < 5:
            return shade(tone, 1.12) if y == BOTTOM - 8 else tone
        # Слева куст, справа высокая сансевиерия
        if cx == 64:
            for leaf, tall, lean in ((-3, 20, -0.12), (0, 29, 0.05), (3, 24, 0.16)):
                up = BOTTOM - 9 - y
                if 0 <= up < tall and abs(x - cx - leaf - round(up * lean)) <= (1 if up < tall - 4 else 0):
                    return "4f6a45" if leaf != 0 else "5c7850"
            continue
        for lx, ly, rx, ry in ((0, 15, 7, 7), (-4, 21, 4, 5), (4, 23, 4, 5)):
            if ((x - cx - lx) / rx) ** 2 + ((y - BOTTOM + ly) / ry) ** 2 < 1:
                return "4f6a45" if y < BOTTOM - ly else "3d5538"
    return DARK


def wooden():
    """То же окно со старой крашеной рамой: меняется только цвет рамы, отливы остаются жестяными."""
    im = Image.open(f"{SOURCE}/window_street.png").convert("RGBA")
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            # Рама розоватая, стекло и отлив холодные
            if a == 255 and (h < 0.1 or h > 0.9) and 6 < y < 85:
                im.putpixel((x, y), tuple(round(k * 255) for k in colorsys.hsv_to_rgb(0.065, 0.42, v * 0.66)) + (255,))
                if y < 9:
                    im.putpixel((x, y), color("3f2f24"))
    im.save(f"{OUT}/window_street_wood.png")


def drips():
    """Потёки на старой стене: от концов отлива вниз и длинные из-под парапета. Книзу бледнеют."""
    shapes = {
        "window_0": (92, ((3, 34, 3), (7, 58, 2), (84, 26, 4))),
        "window_1": (92, ((5, 22, 3), (82, 62, 3), (87, 40, 2))),
        "window_2": (92, ((4, 48, 4), (86, 18, 2))),
        "roof_0": (40, ((4, 70, 4), (11, 44, 3), (17, 96, 3), (27, 38, 4))),
        "roof_1": (40, ((6, 52, 3), (15, 84, 5), (30, 60, 3))),
    }
    for name, (w, streaks) in shapes.items():
        out = Image.new("RGBA", (w, max(s[1] for s in streaks)))
        rnd = random.Random(name)
        put = lambda x, y, a: 0 <= x < w and out.putpixel((x, y), (46, 40, 32, max(a, out.getpixel((x, y))[3])))
        # Сверху сплошная грязь с неровным низом, из неё идут полосы
        for x0, x1 in ((min(s[0] for s in streaks) - 2, max(s[0] + s[2] for s in streaks) + 2),) if w < 60 else ((0, 13), (w - 13, w)):
            drop = 3
            for x in range(x0, x1):
                drop = max(1, min(6, drop + rnd.choice((-1, 0, 0, 1))))
                for y in range(drop):
                    put(x, y, 0x34 if y < drop - 1 else 0x1C)
        for x, length, wide in streaks:
            left, right, turn = x, x + wide - 1, rnd.randint(4, 8)
            for y in range(length):
                turn -= 1
                if turn == 0:
                    turn = rnd.randint(4, 9)
                    # Край гуляет на пиксель, к концу полоса сходит в одну точку
                    if y > length * 0.45 and right > left:
                        left, right = (left + 1, right) if rnd.random() < 0.5 else (left, right - 1)
                    else:
                        step = rnd.choice((-1, 0, 1))
                        left, right = left + step, right + step
                part = y / length
                for i in range(left, right + 1):
                    is_core = left < i < right or left == right
                    if part > 0.7 and (i + y) % 2 and rnd.random() < part:
                        continue
                    put(i, y, round((0x40 if is_core else 0x26) * (1 - part) ** 0.7 / 6) * 6 + 6)
        out.save(f"{OUT}/facade_drip_{name}.png")


def gas_pipe():
    """Газовая труба 7 см по фасаду над первым этажом: жёлтая краска, хомуты через метр. Стояк с краном идёт от земли."""
    base, line = "a98f45", "4a3e20"
    tones = shade(base, 1.22), base, base, shade(base, 0.76)
    run = Image.new("RGBA", (256, 12))
    for x in range(256):
        run.putpixel((x, 0), color(line))
        for y, tone in enumerate(tones, 1):
            run.putpixel((x, y), color(tone))
        run.putpixel((x, 5), color(line))
        for y in (6, 7):
            run.putpixel((x, y), (0, 0, 0, 0x40))
    for start in range(28, 256, 64):
        for x in range(start, start + 4):
            for y in range(0, 7):
                run.putpixel((x, y), color("3b3a38" if y in (0, 6) or x in (start, start + 3) else "6b6966"))
    run.save(f"{OUT}/gas_pipe.png")
    tall = 217
    riser = Image.new("RGBA", (16, tall))
    for y in range(tall):
        # Верхний конец закруглён в горизонтальную трубу
        riser.putpixel((2, y), color(line)) if y > 1 else None
        for i, tone in enumerate(tones, 3):
            if y > 0:
                riser.putpixel((i, y), color(line if y == 1 else tone))
        riser.putpixel((7, y), color(line)) if y > 5 else None
        if y > 7:
            riser.putpixel((8, y), (0, 0, 0, 0x40))
            riser.putpixel((9, y), (0, 0, 0, 0x40))
    for x in range(7, 16):
        for y in range(6):
            riser.putpixel((x, y), run.getpixel((0, y)))
    # Отвод гнутый: внешний угол скруглён, блик идёт дугой, под горизонтальным концом тень
    for x, y in ((2, 0), (2, 1), (2, 2), (3, 0), (3, 1), (4, 0), (5, 0), (6, 0)):
        riser.putpixel((x, y), (0, 0, 0, 0))
    for x, y in ((6, 0), (5, 0), (4, 1), (3, 2), (2, 3), (2, 4)):
        riser.putpixel((x, y), color(line))
    for x, y in ((6, 1), (5, 1), (4, 2), (3, 3), (3, 4)):
        riser.putpixel((x, y), color(tones[0]))
    for x, y in ((5, 2), (6, 2), (4, 3), (5, 3), (4, 4), (5, 4), (4, 5), (5, 5), (6, 3)):
        riser.putpixel((x, y), color(base))
    for x in range(8, 16):
        for y in (6, 7):
            riser.putpixel((x, y), (0, 0, 0, 0x40))
    for top in (44, 150):
        for y in range(top, top + 4):
            for x in range(1, 9):
                riser.putpixel((x, y), color("3b3a38" if y in (top, top + 3) or x in (1, 8) else "6b6966"))
    # Кран с красной ручкой на высоте полутора метров
    for y in range(106, 116):
        for x in range(1, 9):
            riser.putpixel((x, y), color(line if y in (106, 115) or x in (1, 8) else base))
    for y in range(107, 115):
        riser.putpixel((2, y), color(tones[0]))
        riser.putpixel((7, y), color(tones[3]))
    for y in range(109, 112):
        for x in range(9, 15):
            riser.putpixel((x, y), color("4a201c" if y == 111 or x == 14 else "8f3f35"))
    riser.save(f"{OUT}/gas_riser.png")


if __name__ == "__main__":
    for i, paint in enumerate((tulle, drapes("7c6b52", 17), tulle_and_drape, blinds, drapes("64747c", 13), half_drawn, plants, drapes("7a4b46", 20))):
        behind_glass(f"window_behind_{i}", paint)
    wooden()
    drips()
    gas_pipe()
