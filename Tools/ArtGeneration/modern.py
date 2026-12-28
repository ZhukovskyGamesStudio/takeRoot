"""Фасады панельных девятиэтажек, новостроек и утеплённых пятиэтажек. Запуск из корня: python Tools/ArtGeneration/modern.py

Стык плит приходится на поперечную стену дома, полоса другого цвета — на комнаты с лоджией, поэтому у каждого фасада
три набора кусков: обычный, со швом (_seam) и цветной (_accent). У панелей цвет
доходит до самого шва: слева (_seam_l), справа (_seam_r) или с обеих сторон (_seam_b). Какой куда, решает DistrictBuilder."""
import random
import guard  # не даёт писать поверх нарисованного
from apartments import bricks
from draw import Canvas
from styles import WALLPAPERS
from yard import CELL, WIDE, shade

HEIGHT, PLINTH = 192, 46
W = CELL * WIDE


def plaster(c, rnd, base, top, bottom):
    """Мелкие мазки в полтона, без пятен и трещин: они выдают повтор."""
    c.rect(0, top, W - 1, bottom - 1, base)
    for _ in range(16):
        cx, cy, tone = rnd.randrange(W), rnd.randrange(top + 12, bottom - 12), shade(base, rnd.choice((0.965, 1.035)))
        for _ in range(rnd.randint(4, 9)):
            x, y = cx + rnd.randint(-14, 14), cy + rnd.randint(-6, 6)
            for i in range(rnd.randint(2, 6)):
                c.dot((x + i) % W, min(bottom - 1, max(top, y)), tone)


def stone(c, base, top, bottom, wide=32, tall=16):
    """Облицовка первого этажа плиткой 50×25 см."""
    for y in range(top, bottom):
        # Ряды считают снизу, от цоколя
        from_top = y - top + (top - bottom) % tall
        row = from_top // tall
        for x in range(W):
            column = (x + row % 2 * wide // 2) % W // wide
            tone = shade(base, (0.95, 1, 1.04, 0.98, 1.02)[(column * 3 + row * 2 + column * row) % 5])
            is_seam = from_top % tall == tall - 1 or (x + row % 2 * wide // 2) % wide == wide - 1
            c.dot(x, y, shade(base, 0.78) if is_seam else shade(tone, 1.08) if from_top % tall == 0 else tone)


def plinth(c, rnd, paint=None):
    """paint — цвет краски, если цоколь крашеный. Брызги от земли на нём те же."""
    top, base = HEIGHT - PLINTH, paint or "6f6c67"
    c.rect(0, top, W - 1, HEIGHT - 1, base)
    c.rect(0, top, W - 1, top + 2, shade(base, 1.22) if paint else "8b8780")
    c.rect(0, top + 3, W - 1, top + 3, shade(base, 0.68) if paint else "4f4c48")
    level = 9
    for x in range(W):
        level += rnd.choice((-1, 0, 0, 0, 1)) if x < W - 6 else (9 > level) - (9 < level)
        level = min(10, max(6, level))
        c.rect(x, HEIGHT - level, x, HEIGHT - 1, shade(base, 0.86) if paint else "615e59")


def save(canvas, name, has_lintel=True):
    for i in range(WIDE):
        part = canvas.im.crop((i * CELL, 0, (i + 1) * CELL, HEIGHT)).convert("RGB")
        part.save(f"{WALLPAPERS}/{name}_{i}.png")
        if has_lintel:
            part.crop((0, 0, CELL, 62)).save(f"{WALLPAPERS}/{name}_lintel_{i}.png")


def floor_joint(c, base, y):
    """Стык плит между этажами, промазан серой мастикой."""
    c.rect(0, y - 1, W - 1, y - 1, shade(base, 1.08))
    c.rect(0, y, W - 1, y + 2, "6b6a67")
    c.rect(0, y + 3, W - 1, y + 3, shade(base, 0.86))


def wall_joint(c, base, top, bottom):
    for i in range(WIDE):
        x = i * CELL + CELL // 2 - 2
        c.rect(x - 1, top, x - 1, bottom - 1, shade(base, 0.86))
        c.rect(x, top, x + 2, bottom - 1, "6b6a67")
        c.rect(x + 3, top, x + 3, bottom - 1, shade(base, 1.08))


def panels(name, base, accent):
    """Девятиэтажка: крашеные плиты со швами."""
    for kind, tone, sides in (("", base, None), ("_seam", base, ""), ("_accent", accent, None), ("_seam_l", base, "l"), ("_seam_r", base, "r"), ("_seam_b", accent, "")):
        rnd = random.Random(name + kind)
        lower, upper = Canvas(W, HEIGHT), Canvas(W, HEIGHT)
        for c, end in ((lower, HEIGHT - PLINTH), (upper, HEIGHT)):
            plaster(c, rnd, tone, 0, end)
            other = Canvas(W, HEIGHT)
            if sides:
                plaster(other, rnd, accent, 0, end)
            # Кромки швов каждая в тон своей плиты
            for part, color in ((c, tone), (other, accent)):
                if sides is not None:
                    wall_joint(part, color, 0, end)
                if c is upper:
                    floor_joint(part, color, HEIGHT - 5)
            if sides:
                for left in range(0 if sides == "l" else CELL // 2, W, CELL):
                    c.im.paste(other.im.crop((left, 0, left + CELL // 2, end)), (left, 0))
        plinth(lower, rnd)
        save(lower, f"{name}{kind}")
        save(upper, f"{name}{kind}_upper")


def plastered(name, base, accent, ground=None):
    """Новый или утеплённый дом: штукатурка в два тона, низ новостройки в плитке. Швов нет, на границе цвета руст."""
    for kind, tone in (("", base), ("_seam", base), ("_accent", accent)):
        rnd = random.Random(name + kind)
        lower, upper = Canvas(W, HEIGHT), Canvas(W, HEIGHT)
        end = HEIGHT - PLINTH
        plaster(upper, rnd, tone, 0, HEIGHT)
        # Тонкий руст по перекрытию
        upper.rect(0, HEIGHT - 4, W - 1, HEIGHT - 3, shade(tone, 0.84))
        upper.rect(0, HEIGHT - 2, W - 1, HEIGHT - 2, shade(tone, 1.06))
        if ground:
            stone(lower, ground, 0, end)
        else:
            plaster(lower, rnd, tone, 0, end)
        plinth(lower, rnd)
        save(lower, f"{name}{kind}")
        save(upper, f"{name}{kind}_upper")


def raw_panels(name, base, mastic="5b5a57", paint=None):
    """Некрашеная серая девятиэтажка: плита с каменной крошкой, швы промазаны широко и вручную, край мазка ступенями."""
    gravel = shade(base, 0.93), shade(base, 0.96), shade(base, 1.04), shade(base, 1.08)

    def smear(rnd, length, turns=6):
        """Ширина мазка по обе стороны от шва, на концах куска одинаковая."""
        out, side = [], (3, 3)
        for i in range(turns):
            part = length // turns + (i < length % turns)
            side = (3, 3) if i in (0, turns - 1) else (rnd.choice((2, 3, 3, 4)), rnd.choice((2, 3, 3, 4)))
            out += [side] * part
        return out

    for kind in ("", "_seam"):
        rnd = random.Random(name + kind)
        lower, upper = Canvas(W, HEIGHT), Canvas(W, HEIGHT)
        for c, end in ((lower, HEIGHT - PLINTH), (upper, HEIGHT)):
            c.rect(0, 0, W - 1, end - 1, base)
            for _ in range(W * end // 22):
                x, y = rnd.randrange(W), rnd.randrange(end)
                tone = rnd.choice(gravel)
                for i in range(rnd.choice((1, 2, 2, 3))):
                    c.dot((x + i) % W, y, tone)
            if kind:
                for i in range(WIDE):
                    x = i * CELL + CELL // 2
                    for y, (a, b) in enumerate(smear(rnd, end)):
                        c.rect(x - a, y, x + b - 1, y, mastic)
                        c.dot(x + b, y, shade(base, 1.08))
            if c is upper:
                for x, (a, b) in enumerate(smear(rnd, W, 10)):
                    c.rect(x, HEIGHT - 4 - a, x, HEIGHT - 5 + b, mastic)
                    if not (kind and abs(x % CELL - CELL // 2) < 5):
                        c.dot(x, HEIGHT - 4 + b, shade(base, 0.86))
        plinth(lower, rnd, paint)
        save(lower, name + kind)
        save(upper, f"{name}{kind}_upper")


def brickwork(name, brick, mortar, band):
    """Кирпичный дом: по каждому перекрытию полоса светлого бетона высотой 19 см."""
    rnd = random.Random(name)
    lower, upper = Canvas(W, HEIGHT), Canvas(W, HEIGHT)
    top = HEIGHT - 12
    bricks(upper, rnd, 0, top, brick, mortar)
    upper.rect(0, top, W - 1, HEIGHT - 1, band)
    upper.rect(0, top, W - 1, top, shade(band, 1.12))
    upper.rect(0, HEIGHT - 2, W - 1, HEIGHT - 2, shade(band, 0.84))
    upper.rect(0, HEIGHT - 1, W - 1, HEIGHT - 1, shade(brick, 0.6))
    bricks(lower, rnd, 0, HEIGHT - PLINTH, brick, mortar)
    plinth(lower, rnd)
    save(lower, name)
    save(upper, name + "_upper")


def cassettes(name, base):
    """Супермаркет: металлические кассеты 100×75 см, между ними тёмный зазор."""
    for kind in ("", "_upper"):
        c, tall = Canvas(W, HEIGHT), 48
        end = HEIGHT if kind else HEIGHT - PLINTH
        for y in range(end):
            for x in range(W):
                i, j = x % (CELL * 2), (y + tall - end % tall) % tall
                tone = shade(base, (1, 0.975, 1.015, 0.99)[(x // (CELL * 2) + y // tall * 3) % 4])
                c.dot(x, y, shade(base, 0.62) if i == 0 or j == 0 else shade(base, 1.1) if j == 1 or i == 1 else shade(base, 0.88) if j == tall - 1 or i == CELL * 2 - 1 else tone)
        if not kind:
            plinth(c, random.Random(name))
        save(c, name + kind)


if __name__ == "__main__":
    panels("facade_panel_blue", "a5a7a5", "6f8596")
    panels("facade_panel_ochre", "aeaba1", "9c8159")
    plastered("facade_new_brick", "b3a88f", "8d5f4d", "857565")
    plastered("facade_new_green", "a9aaa4", "72876f", "7b7c79")
    plastered("facade_warm_sand", "ab9d7c", "b4afa3")
    plastered("facade_warm_blue", "a7aaab", "7d8f9c")
    raw_panels("facade_panel_grey", "93918b")
    raw_panels("facade_panel_beige", "a0948a", "605852")
    # Пятиэтажки после ремонта: крашеный цоколь, торец другого цвета
    raw_panels("facade_panel_maroon", "999791", "62605c", "6b3f38")
    raw_panels("facade_panel_terracotta", "99634c", "6d4a3c", "6b3f38")
    raw_panels("facade_panel_moss", "9d988c", "65615a", "52644f")
    raw_panels("facade_panel_yellow", "b0955a", "7d6b45", "52644f")
    brickwork("facade_brick_red", "84503f", "6f463a", "a5a197")
    brickwork("facade_brick_yellow", "ab9668", "94835f", "a39d90")
    cassettes("facade_market", "a8a7a1")
