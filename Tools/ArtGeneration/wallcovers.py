"""Отделка внутренних стен: обои разных лет, кафель, крашеные стены подъездов, вагонка.

Размер тот же, что у обоев из styles.py: клетка 32 пикселя — полметра, рулон обоев как раз такой ширины.
Запуск из корня: python Tools/ArtGeneration/wallcovers.py [имя ...]"""
import random
import sys
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from styles import LINTEL_HEIGHT, WALLPAPER_HEIGHT, WALLPAPERS, rgb

CELL = 32


class Cover:
    """Полоса стены, которая по ширине замыкается сама на себя."""

    def __init__(self, cells=1, base="000000"):
        self.w = cells * CELL
        self.im = Image.new("RGB", (self.w, WALLPAPER_HEIGHT), rgb(base))

    def dot(self, x, y, color):
        if 0 <= y < WALLPAPER_HEIGHT:
            self.im.putpixel((x % self.w, y), rgb(color))

    def box(self, x, y, w, h, color):
        for j in range(h):
            for i in range(w):
                self.dot(x + i, y + j, color)

    def stamp(self, x, y, rows, colors, mirror=False):
        """Мелкий рисунок серединой в точке x, y."""
        for j, row in enumerate(rows):
            for i, mark in enumerate(row[::-1] if mirror else row):
                if mark in colors:
                    self.dot(x - len(row) // 2 + i, y - len(rows) // 2 + j, colors[mark])

    def save(self, name):
        for i in range(self.w // CELL):
            part = self.im.crop((i * CELL, 0, i * CELL + CELL, WALLPAPER_HEIGHT))
            number = f"_{i}" if self.w > CELL else ""
            part.save(f"{WALLPAPERS}/{name}{number}.png")
            part.crop((0, 0, CELL, LINTEL_HEIGHT)).save(f"{WALLPAPERS}/{name}_lintel{number}.png")


def shade(color, k):
    return "".join(f"{max(0, min(255, round(v * k))):02x}" for v in rgb(color))


def mix(a, b, k):
    return "".join(f"{round(p + (q - p) * k):02x}" for p, q in zip(rgb(a), rgb(b)))


# ---------- Советские ----------

ROSE = ("..ppp...",
        ".pddp...",
        ".dpdpp..",
        ".ppdpp..",
        "..ppp.l.",
        ".ll..ll.",
        "lll.....",
        "l.......")
BUD = (".p..",
       "pp..",
       "pd..",
       ".s.l",
       ".sll",
       "....")
LEAF = (".ll",
        "lll",
        "ll.",
        "s..")


def garland(name, base, band, edge, colors):
    """Полоса с вьющейся веткой и гладкая полоса: самые обычные обои в зал. Шаг 45 укладывается в стену целиком, цветок не режется."""
    c = Cover(1, base)
    c.box(1, 0, 14, WALLPAPER_HEIGHT, band)
    for x in (0, 15):
        c.box(x, 0, 1, WALLPAPER_HEIGHT, edge)
    way = (0, 0, 1, 1, 2, 2, 2, 2, 2, 1, 1, 0, 0, -1, -1, -2, -2, -2, -2, -2, -1, -1, -1)
    for y in range(WALLPAPER_HEIGHT):
        c.dot(8 + way[y % 45 // 2], y, colors["s"])
    for y in range(0, WALLPAPER_HEIGHT, 45):
        c.stamp(7, y + 7, ROSE, colors)
        c.stamp(11, y + 17, LEAF, colors)
        c.stamp(9, y + 29, BUD, colors, True)
        c.stamp(4, y + 38, LEAF, colors, True)
    c.save(name)


DAISY = (".w.ww.",
         "wwwwww",
         ".wyyww",
         "wwyyw.",
         "wwwwww",
         ".ww.w.",
         "..g...",
         "..gg..",
         "..g...")
SMALL_DAISY = (".w.",
               "wyw",
               ".w.",
               ".g.")
GRASS = ("g..g",
         ".g.g",
         ".gg.",
         "..g.")


def daisies(name, base, colors):
    """Полевые цветы вразброс: соседние не стоят на одной линии."""
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        for x, dy, mark, mirror in ((7, 9, DAISY, False), (22, 16, SMALL_DAISY, False), (12, 27, GRASS, False), (25, 38, DAISY, True), (6, 46, SMALL_DAISY, True), (19, 54, GRASS, True)):
            c.stamp(x, y + dy, mark, colors, mirror)
    c.save(name)


def fine_stripes(name, tones):
    """Узкая полоска разной ширины. tones: ширина и цвет по порядку, вместе 32 пикселя."""
    c, x = Cover(), 0
    for wide, tone in tones:
        c.box(x, 0, wide, WALLPAPER_HEIGHT, tone)
        x += wide
    assert x == CELL, (name, x)
    c.save(name)


# Половина крупного листа: вторая отражается. Семидесятые
BIG_LEAF = (".......o",
            "......oo",
            ".....oll",
            "....olll",
            "...ollld",
            "..olllld",
            "..ollldd",
            ".olllldd",
            ".ollldld",
            ".ollldld",
            ".olldlld",
            ".olldlld",
            "..oldlld",
            "..olldld",
            "...olldd",
            "....olld",
            ".....old",
            "......od",
            ".......d",
            ".......d")


def mirrored(rows):
    return tuple(r + r[-2::-1] for r in rows)


def big_leaves(name, base, colors):
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 45):
        c.stamp(8, y + 11, mirrored(BIG_LEAF), colors)
        c.stamp(24, y + 33, mirrored(BIG_LEAF), colors)
    c.save(name)


# ---------- Девяностые ----------

# Половина медальона: шёлкография тоном по тону
MEDALLION = ("......l",
             ".....ll",
             "......l",
             "...l..l",
             "..ll.ll",
             ".ll..ll",
             ".l..l.l",
             ".ll.lll",
             "..lll.l",
             "l..l..l",
             "ll..lll",
             ".lll.ll",
             "..l..ll",
             "...ll.l",
             "....lll",
             "..l..ll",
             "..ll..l",
             "...llll",
             ".....ll",
             "......l",
             "......l")


def damask(name, base, light):
    """Виниловые обои с медальонами. Рисунок светлее фона на одну ступень, как блеск шёлкографии."""
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        c.stamp(8, y + 15, mirrored(MEDALLION), {"l": light})
        c.stamp(24, y + 45, mirrored(MEDALLION), {"l": light})
    c.save(name)


CURL = ("................",
        "..ll.......ll...",
        ".l..l.aa..l..l..",
        ".l.ll.aba.ll.l..",
        "..l..llall..l...",
        "l..lll.l..ll..ll",
        "................")


def with_border(name, top, speck, band, line, stripe, edge, accent, heart):
    """Девяностые: сверху гладкие, снизу в полоску, между ними бордюр."""
    c = Cover(1, top)
    for x, y in ((3, 7), (14, 2), (22, 11), (9, 17), (28, 20), (18, 24)):
        for dy in range(0, 108, 27):
            c.box(x, y + dy, 2, 1, speck)
    for x in range(0, CELL, 8):
        c.box(x, 108, 4, 72, band)
        c.box(x + 4, 108, 4, 72, stripe)
    c.box(0, 102, CELL, 12, edge)
    c.box(0, 101, CELL, 1, line)
    c.box(0, 114, CELL, 1, line)
    for x in (8, 24):
        c.stamp(x, 108, CURL, {"l": line, "a": accent, "b": heart})
    c.save(name)


# ---------- Современные ----------

def linen(name, base, depth=0.022):
    """Однотонные под рогожку: нити разной толщины, издали ровный цвет."""
    c, rnd = Cover(2, base), random.Random(name)
    columns = [rnd.choice((-1, -0.4, 0, 0, 0.4, 1)) for _ in range(c.w)]
    for y in range(WALLPAPER_HEIGHT):
        row, x = rnd.choice((-0.6, -0.3, 0, 0, 0.3, 0.6)), 0
        while x < c.w:
            size, knot = rnd.randint(5, 14), rnd.choice((-0.5, 0, 0, 0, 0.5))
            for i in range(x, min(c.w, x + size)):
                c.dot(i, y, shade(base, 1 + depth * (columns[i] + row + knot)))
            x += size
    c.save(name)


def rolled(name, base):
    """Крашеная стена: широкие следы валика с мягким краем и мелкая шагрень, у плинтуса тень."""
    c, rnd = Cover(4, base), random.Random(name)
    tones, x = [], 0
    while x < c.w:
        wide = min(rnd.randint(12, 20), c.w - x)
        tones += [rnd.choice((-1, 0, 0, 1))] * wide
        x += wide
    for y in range(WALLPAPER_HEIGHT):
        for x in range(0, c.w, 2):
            grain = rnd.choice((-0.5, 0, 0, 0, 0.5))
            low = 0.95 if y >= WALLPAPER_HEIGHT - 4 else 1
            c.box(x, y, 2, 1, shade(base, low * (1 + 0.012 * (tones[x] + grain))))
    c.save(name)


PINE = ("...d...",
        "..ddd..",
        "...d...",
        "..ddd..",
        ".ddddd.",
        "...d...",
        "...d...")
CROSS = (".d.",
         "ddd",
         ".d.")


def scandi(name, base, tone, light):
    """Мелкие ёлочки и крестики: молодая семья, недавний ремонт."""
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 36):
        c.stamp(8, y + 9, PINE, {"d": tone})
        c.stamp(24, y + 27, PINE, {"d": tone})
        c.stamp(24, y + 9, CROSS, {"d": light})
        c.stamp(8, y + 27, CROSS, {"d": light})
    c.save(name)


# ---------- Детские ----------

STAR = ("...s...",
        "...s...",
        "sssssss",
        ".sssss.",
        "..sss..",
        ".ss.ss.",
        ".s...s.")
LITTLE_STAR = (".s.",
               "sss",
               ".s.")
MOON = (".mmm.",
        "mmm..",
        "mm...",
        "mm...",
        "mmm..",
        ".mmm.")


def stars(name, base, star, moon):
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        for x, dy, mark in ((7, 9, STAR), (23, 20, LITTLE_STAR), (10, 31, LITTLE_STAR), (24, 41, STAR), (8, 51, MOON), (21, 3, LITTLE_STAR)):
            c.stamp(x, y + dy, mark, {"s": star, "m": moon})
    c.save(name)


CLOUD = ("....www......",
         "..wwwwwww....",
         ".wwwwwwwwww..",
         "wwwwwwwwwwwww",
         "wwwwwwwwwwwww",
         ".ccccccccccc.")


def clouds(name, base, cloud, belly):
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        c.stamp(9, y + 12, CLOUD, {"w": cloud, "c": belly})
        c.stamp(23, y + 42, CLOUD, {"w": cloud, "c": belly}, True)
    c.save(name)


BEAR = (".bb...bb.",
        ".bbbbbbb.",
        ".bbbbbbb.",
        ".bdbbbdb.",
        ".bbmmmbb.",
        "..bmdmb..",
        ".bbbbbbb.",
        "bbbmmmbbb",
        "b.bmmmb.b",
        "..bbbbb..",
        "..bb.bb..",
        ".bbb.bbb.")
BALL = (".rrr.",
        "rrrrr",
        "wwwww",
        "rrrrr",
        ".rrr.")


def bears(name, base, colors):
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        c.stamp(8, y + 14, BEAR, colors)
        c.stamp(24, y + 16, BALL, colors)
        c.stamp(24, y + 44, BEAR, colors, True)
        c.stamp(8, y + 46, BALL, colors)
    c.save(name)


# ---------- Кухня ----------

APPLE = ("...k..",
         "..kg..",
         ".aaaa.",
         "ahaaaa",
         "aaaaad",
         ".aaad.")
PEAR = ("..k...",
        "..pp..",
        ".ppp..",
        ".pipp.",
        "pppppq",
        "pppppq",
        ".pppq.")


def vinyl_tiles(name, tone, light, seam, colors):
    """Моющиеся обои под плитку 25 см, на одной из шестнадцати бледный фрукт."""
    colors = {mark: mix(color, tone, 0.38) for mark, color in colors.items()}
    c = Cover(1, tone)
    for y in range(0, WALLPAPER_HEIGHT, 15):
        for x in (0, 16):
            c.box(x, y, 15, 1, light)
            c.box(x + 15, y, 1, 15, seam)
        c.box(0, y + 14, CELL, 1, seam)
    for i, y in enumerate(range(22, WALLPAPER_HEIGHT, 60)):
        c.stamp(7 if i % 2 else 23, y, PEAR if i % 2 else APPLE, colors)
    c.save(name)


TEAPOT = ("....c....",
          "..ccccc..",
          "c.ccccccc",
          "ccchccc.c",
          ".cccccccc",
          "..ccccd..",
          "..ddddd..")
CUP = ("ccccc..",
       "chccccc",
       "ccccc.c",
       "ccccdcc",
       ".cdd...",
       "ddddd..")


def teapots(name, base, blue, red):
    c = Cover(1, base)
    for y in range(0, WALLPAPER_HEIGHT, 60):
        c.stamp(8, y + 12, TEAPOT, blue)
        c.stamp(24, y + 27, CUP, red)
        c.stamp(24, y + 42, TEAPOT, blue, True)
        c.stamp(8, y + 56, CUP, red, True)
    c.save(name)


# ---------- Ванная и туалет ----------

def tiles(name, tile, light, seam, size=(10, 10), top=0, paint=None, trim=None, decor=(), tones=(1,)):
    """Кафель от пола до top, выше крашеная стена. decor: ряды пояса считая от потолка и цвет. Ряды считаются от пола: режут верхний."""
    wide, high = size
    c, rnd = Cover(1 if CELL % wide == 0 and len(tones) == 1 else 5 if wide == 10 else 4, paint or tile), random.Random(name)
    for row, bottom in enumerate(range(WALLPAPER_HEIGHT, top, -high)):
        fill = dict(decor).get(row)
        for x in range(0, c.w, wide):
            tone = shade(fill or tile, rnd.choice(tones))
            for y in range(max(top, bottom - high), bottom):
                is_seam = y == bottom - 1
                for i in range(wide):
                    c.dot(x + i, y, seam if is_seam or i == wide - 1 else mix(light, fill, 0.4) if fill and y == bottom - high else light if y == bottom - high else tone)
    if trim:
        c.box(0, top, c.w, 3, trim)
        c.box(0, top, c.w, 1, shade(trim, 1.15))
        c.box(0, top + 3, c.w, 1, shade(tile, 0.8))
    c.save(name)


def mosaic(name, tile, light, seam, colors):
    """Крупная плитка 30 на 60 и пояс мозаики на уровне глаз."""
    c, rnd = Cover(5, tile), random.Random(name)
    for row, bottom in enumerate((180, 160, 140, 120, 88, 68, 48, 28, 8)):
        for x in range(0, c.w, 40):
            shift = row % 2 * 20
            tone = shade(tile, rnd.choice((0.985, 1, 1, 1.015)))
            for y in range(max(0, bottom - 20), bottom):
                for i in range(40):
                    c.dot(x + shift + i, y, seam if y == bottom - 1 or i == 39 else light if y == bottom - 20 else tone)
    for y in range(88, 100, 4):
        for x in range(0, c.w, 4):
            c.box(x, y, 3, 3, rnd.choice(colors))
            c.box(x + 3, y, 1, 4, seam)
            c.box(x, y + 3, 4, 1, seam)
    c.save(name)


# ---------- Крашеное ----------

def ledge(rnd, length, low, high):
    """Край грязи у пола: длинные полки с уступом в пиксель. Круче и чаще читается силуэтом гор."""
    line, level = [], low
    while len(line) < length:
        line += [level] * min(rnd.randint(7, 16), length - len(line))
        level += rnd.choice([s for s in (-1, 1) if low <= level + s <= high])
    return line


def oil_paint(name, lime, paint, line, level, cells=8, worn=True):
    """Снизу масляная краска, сверху побелка, по границе отбита филёнка. Потёртости редкие и крупные, чтобы не было видно повтора."""
    c, rnd = Cover(cells, lime), random.Random(name)
    c.box(0, level, c.w, WALLPAPER_HEIGHT - level, paint)
    # Краску катали валиком: широкие полосы почти одного тона
    x = 0
    while x < c.w:
        wide = min(rnd.randint(18, 34), c.w - x)
        tone = rnd.choice((0.985, 1, 1, 1.015))
        c.box(x, level, wide, WALLPAPER_HEIGHT - level, shade(paint, tone))
        x += wide
    c.box(0, level, c.w, 2, line)
    c.box(0, level + 2, c.w, 1, shade(paint, 1.08))
    if worn:
        # У пола краску затёрли швабрами и ногами
        for x, low in enumerate(ledge(rnd, c.w, 3, 5)):
            c.box(x, WALLPAPER_HEIGHT - low, 1, low, shade(paint, 0.93))
    c.save(name)


# ---------- Дерево ----------

def lining(name, base, groove, light, tones, knots):
    """Вагонка: доска 12 см, фаска и тёмный паз. Сучок не на каждой доске."""
    c, rnd = Cover(4, base), random.Random(name)
    for n, x in enumerate(range(0, c.w, 8)):
        tone = tones[n % len(tones)]
        c.box(x, 0, 7, WALLPAPER_HEIGHT, shade(base, tone))
        c.box(x, 0, 1, WALLPAPER_HEIGHT, shade(light, tone))
        c.box(x + 7, 0, 1, WALLPAPER_HEIGHT, groove)
        if knots:
            # Волокно: одна-две длинные жилки на доску
            for i in rnd.sample((2, 3, 4, 5), rnd.choice((1, 1, 2))):
                start, size = rnd.randint(0, 110), rnd.randint(40, 90)
                c.box(x + i, start, 1, size, shade(base, tone * 0.95))
            if n % 3 == 1:
                y = rnd.randint(20, 160)
                c.stamp(x + 3, y, (".k.", "kdk", "kdk", ".k."), {"k": shade(base, tone * 0.86), "d": shade(base, tone * 0.72)})
    c.save(name)


PINK = {"p": "a87a6c", "d": "8b5c52", "l": "7f8563", "s": "8a8a6b"}
BLUE = {"p": "76859c", "d": "58677f", "l": "76866f", "s": "84917f"}
FRUIT = {"k": "6f5f45", "g": "73815a", "a": "a46656", "h": "c09383", "i": "c4ae6e", "d": "84503f", "p": "a9924f", "q": "8c763e"}
COVERS = {
    # Советские
    "garland_cream": lambda n: garland(n, "a2957c", "ab9f87", "938669", PINK),
    "garland_blue": lambda n: garland(n, "8a95a0", "96a1aa", "7b8792", BLUE),
    "daisies_yellow": lambda n: daisies(n, "a59669", {"w": "beb59a", "y": "96703a", "g": "7c7d52"}),
    "daisies_green": lambda n: daisies(n, "86917a", {"w": "b2b5a0", "y": "a38c4f", "g": "67755b"}),
    "stripes_brown": lambda n: fine_stripes(n, ((5, "a18c74"), (1, "8f7961"), (3, "ad9981"), (1, "8f7961"), (6, "a18c74"), (1, "b6a28a"), (4, "9a846b"), (1, "b6a28a"), (6, "a18c74"), (1, "8f7961"), (3, "ad9981"))),
    "leaves_ochre": lambda n: big_leaves(n, "988a6b", {"o": "a89a7c", "l": "8d7f60", "d": "776b50"}),
    "leaves_olive": lambda n: big_leaves(n, "85855f", {"o": "979770", "l": "7b7b55", "d": "696a46"}),
    # Девяностые
    "damask_beige": lambda n: damask(n, "a3917b", "ae9d88"),
    "damask_rose": lambda n: damask(n, "9c8480", "a8918c"),
    "damask_green": lambda n: damask(n, "828f7e", "8f9b8a"),
    "border_peach": lambda n: with_border(n, "ab9682", "b4a08d", "a08a76", "86654f", "a9947f", "b3a18b", "9c6a58", "b98d72"),
    "border_blue": lambda n: with_border(n, "96a0a6", "a0aab0", "86929b", "66788a", "909ba3", "a5aeb1", "7d6f86", "a293a6"),
    # Современные
    "linen_grey": lambda n: linen(n, "949290"),
    "linen_sand": lambda n: linen(n, "a59a8a"),
    "linen_sage": lambda n: linen(n, "8c9686"),
    "linen_blue": lambda n: linen(n, "7e8b96"),
    "paint_white": lambda n: rolled(n, "a5a19a"),
    "paint_grey": lambda n: rolled(n, "93918e"),
    "paint_warm": lambda n: rolled(n, "a39280"),
    "paint_mint": lambda n: rolled(n, "8f9d92"),
    "scandi_white": lambda n: scandi(n, "a6a29b", "7f8785", "979189"),
    # Детские
    "kids_stars": lambda n: stars(n, "7c8b9c", "a0a38f", "aaa996"),
    "kids_clouds": lambda n: clouds(n, "8c9da6", "b0b7b8", "a0acb1"),
    "kids_bears": lambda n: bears(n, "aa9c84", {"b": "917661", "m": "b39f83", "d": "66523f", "r": "9d7566", "w": "b9ad96"}),
    # Кухня
    "vinyl_cream": lambda n: vinyl_tiles(n, "aba089", "b7ad97", "978b74", FRUIT),
    "vinyl_blue": lambda n: vinyl_tiles(n, "98a3a6", "a5b0b3", "838f94", FRUIT),
    "teapots_yellow": lambda n: teapots(n, "ada07c", {"c": "7f8c97", "h": "a3abab", "d": "6d7a86"}, {"c": "a47d64", "h": "bd9d83", "d": "8f6850"}),
    "kitchen_green": lambda n: oil_paint(n, "a09d93", "84917f", "66745f", 84, 4, False),
    # Ванная и туалет
    "tiles_full_white": lambda n: tiles(n, "a9a7a3", "b6b4b1", "8f8d8a", tones=(0.985, 1, 1, 1.01)),
    "tiles_full_blue": lambda n: tiles(n, "8b9da9", "9aabb6", "748691", tones=(0.975, 1, 1, 1.015)),
    "tiles_full_peach": lambda n: tiles(n, "ae9a86", "b9a795", "95816d", (16, 20), decor=((4, "9a7b66"),)),
    "tiles_half_green": lambda n: tiles(n, "86998a", "95a798", "6f8173", top=96, paint="a09e95", trim="5f7767", tones=(0.98, 1, 1, 1.015)),
    "tiles_half_white": lambda n: tiles(n, "a9a7a3", "b6b4b1", "8f8d8a", top=96, paint="8d9a9e", trim="6e85a2", tones=(0.985, 1, 1, 1.01)),
    "mosaic_grey": lambda n: mosaic(n, "969491", "a19f9c", "838180", ("6f7f86", "8b989c", "a8a69f", "5f6b72")),
    "mosaic_sand": lambda n: mosaic(n, "a99d8c", "b4a998", "948877", ("8a6f57", "a88d70", "bbab92", "735a46")),
    "bath_paint_blue": lambda n: oil_paint(n, "a19f99", "7f939f", "627682", 76),
    "bath_paint_green": lambda n: oil_paint(n, "a09e95", "83967f", "667a63", 76),
    # Подъезд и служебные помещения
    "stairs_green": lambda n: oil_paint(n, "a19e96", "73877a", "56685d", 84),
    "stairs_blue": lambda n: oil_paint(n, "a19f99", "71869a", "54677a", 84),
    "stairs_beige": lambda n: oil_paint(n, "a29f97", "98866c", "776650", 84),
    "stairs_warm": lambda n: oil_paint(n, "a39e95", "9d8a77", "6f5a4a", 84),
    "utility_grey": lambda n: oil_paint(n, "989690", "7e7f7d", "626462", 100),
    # Частный дом
    "lining_pine": lambda n: lining(n, "a07f57", "6d5236", "ad8d64", (1, 0.97, 1.03, 0.99, 1.02, 0.96, 1, 1.03, 0.98, 1.01, 0.97, 1.02, 1, 0.98, 1.03, 0.96), True),
    "lining_white": lambda n: lining(n, "a8a39a", "85807a", "b3aea6", (1, 0.985, 1.01, 1), False),
}

if __name__ == "__main__":
    for cover in sys.argv[1:] or COVERS:
        COVERS[cover](cover)
