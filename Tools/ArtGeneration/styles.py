"""Обои, полы и перекрашенная мебель для стилей домов. Запуск из корня: python Tools/ArtGeneration/styles.py

Мебель не рисуется заново: у готового рисунка меняется только цвет дерева или ткани, форма и тени остаются.
"""
import colorsys
import os
import random
import re
import uuid
from PIL import Image
import guard  # не даёт писать поверх нарисованного

FURNITURE = "Assets/Sprites/Furniture"
OUT = "Assets/Sprites/Generated/Furniture/Styles"
WALLPAPERS = "Assets/Sprites/Generated/Wallpapers"
FLOORS = "Assets/Sprites/Generated/HouseFloors"

# Обои на готовой стене: 180 строк между карнизом и плинтусом, над дверью остаётся 62
WALLPAPER_HEIGHT, LINTEL_HEIGHT = 180, 62


def rgb(c):
    return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))


def save(im, folder, name):
    os.makedirs(folder, exist_ok=True)
    im.save(f"{folder}/{name}.png")


# ---------- Обои ----------

def wallpaper(name, pixel):
    """pixel(x, y) — цвет; рисунок повторяется через клетку, 32 пикселя."""
    im = Image.new("RGB", (32, WALLPAPER_HEIGHT))
    for y in range(WALLPAPER_HEIGHT):
        for x in range(32):
            im.putpixel((x, y), rgb(pixel(x, y)))
    save(im, WALLPAPERS, name)
    save(im.crop((0, 0, 32, LINTEL_HEIGHT)), WALLPAPERS, f"{name}_lintel")


def stripes(base, band, line):
    return lambda x, y: line if x % 16 in (0, 9) else band if x % 16 < 9 else base


def motif(base, rows, colors, step_y):
    """Мелкий рисунок в шахматном порядке."""
    h, w = len(rows), len(rows[0])

    def pixel(x, y):
        row, dy = divmod(y + 4, step_y)
        dx = (x - 8 + (16 if row % 2 else 0) + w // 2) % 32
        mark = rows[dy][dx] if dy < h and dx < w else "."
        return colors.get(mark, base)

    return pixel


def rhombs(base, line, dot):
    def pixel(x, y):
        dx, dy = abs(x % 16 - 8), abs(y % 24 - 12)
        if dx <= 1 and dy <= 1:
            return dot
        return line if round(dx * 1.5) + dy in (12, 13) else base

    return pixel


def wall_tiles(tile, light, seam, top, border):
    """Кафель на две трети стены, выше крашеная стена."""
    def pixel(x, y):
        if y < 60:
            return top
        if y < 66:
            return border if y != 60 else seam
        dy = (y - 66) % 16
        if dy == 15 or x % 16 == 15:
            return seam
        return light if dy == 0 or x % 16 == 0 else tile

    return pixel


TWIGS = ("....g....", ".g..g..g.", "..g.g.g..", "...gg..g.", "g...g.g..", ".g..gg...", "..g.g....", "...gg....", "....g....", "....g....")
LEAVES = (".....ll.", "....lll.", ".l..ll..", "lll.l...", ".lll.ll.", "...l.lll", "...l..l.", "..l.....")
FLOWER = (".aa.aa..", "aabbaa..", ".abba...", "aabbaa.g", ".aa.aagg", "...g.g..", "..gg....", "...g....")
SPRIG = ("...g...", ".g.g.g.", "..ggg..", ".g.g.g.", "..ggg..", "...g...", "...g...")


def wallpapers():
    wallpaper("flowers_cream", motif("9c8d74", FLOWER, {"a": "99665a", "b": "b59a62", "g": "71765a"}, 28))
    wallpaper("flowers_rose", motif("9a817b", FLOWER, {"a": "b39c95", "b": "8a5f5c", "g": "7b7a63"}, 28))
    wallpaper("sprigs_green", motif("7d8a72", SPRIG, {"g": "95a187"}, 22))
    wallpaper("stripes_sage", stripes("838d76", "8c967f", "77816b"))
    wallpaper("stripes_blue", stripes("7b8a95", "8796a0", "8f9ea7"))
    wallpaper("rhombs_ochre", rhombs("9b8159", "a88f67", "7f6643"))
    wallpaper("rhombs_blue", rhombs("6f7f8c", "7d8d99", "95a3ab"))
    wallpaper("plain_grey", lambda x, y: "8b8a88" if y < 118 else "6d6c6b" if y < 121 else "7b7a79")
    wallpaper("plain_warm", lambda x, y: "9d8a77" if y < 118 else "6f5a4a" if y < 121 else "85705f")
    # На кухне мелкая клетка, в ванной кафель
    wallpaper("check_yellow", lambda x, y: ("a3946f", "ab9d7a", "b3a785")[(x % 16 < 8) + (y % 16 < 8)])
    wallpaper("check_green", lambda x, y: ("85917c", "8e9a86", "98a391")[(x % 16 < 8) + (y % 16 < 8)])
    wallpaper("tiles_white", wall_tiles("a7a5a2", "b5b3b0", "8d8b88", "8d8a83", "6e85a2"))
    wallpaper("tiles_green", wall_tiles("86998a", "95a798", "6f8173", "8f8c80", "5f7767"))
    wallpaper("tiles_beige", wall_tiles("a69781", "b3a591", "8b7d69", "938a7c", "8a6353"))

    # Свежий ремонт, ремонт десятилетней давности, съёмная и просторная с крашеными стенами
    wallpaper("twigs_white", motif("a09d96", TWIGS, {"g": "7f7b75"}, 30))
    wallpaper("plain_white", lambda x, y: "a3a099")
    wallpaper("leaves_beige", motif("a2937b", LEAVES, {"l": "b8aa92"}, 24))
    wallpaper("stripes_yellow", stripes("a59872", "ada17d", "978963"))
    wallpaper("plain_mint", lambda x, y: "8b9b90" if y < 118 else "6b7a70" if y < 121 else "77877c")
    wallpaper("check_blue", lambda x, y: ("8493a0", "8e9ca8", "99a6b1")[(x % 16 < 8) + (y % 16 < 8)])
    wallpaper("tiles_blue", wall_tiles("7f93a3", "8fa2b1", "687b8b", "8e8d86", "55697c"))
    wallpaper("tiles_sand", wall_tiles("a89f90", "b4ab9d", "8f8678", "97928a", "6d5c4f"))
    # Во время ремонта обои содраны, стена ровно загрунтована
    wallpaper("plaster", lambda x, y: "85827d")


# ---------- Полы ----------

def slice_floor(im, name):
    """Нарезает узор на клетки. Номера идут слева направо, снизу вверх, как координаты на карте."""
    columns, rows = im.width // 32, im.height // 32
    for row in range(rows):
        for column in range(columns):
            y = im.height - 32 * (row + 1)
            save(im.crop((column * 32, y, column * 32 + 32, y + 32)), FLOORS, f"{name}_{row * columns + column}")


def shade(c, k):
    return tuple(max(0, min(255, round(v * k))) for v in rgb(c))


def planks(name, base):
    """Те же доски, что и на общем полу, но другой породы."""
    source = Image.open("Assets/Sprites/tiles/Floors/WoodenPlanksTexture.png").convert("RGB")
    im = Image.new("RGB", source.size)
    light = sum(rgb("837260")) / 3
    for y in range(source.height):
        for x in range(source.width):
            im.putpixel((x, y), shade(base, sum(source.getpixel((x, y))) / 3 / light))
    slice_floor(im, name)


def parquet(name, base):
    """Квадраты из четырёх дощечек, направление чередуется."""
    rnd = random.Random(3)
    im = Image.new("RGB", (64, 64))
    for qy in range(2):
        for qx in range(2):
            tones = [rnd.uniform(0.94, 1.07) for _ in range(4)]
            for y in range(32):
                for x in range(32):
                    across, along = (y, x) if (qx + qy) % 2 else (x, y)
                    k = 0.8 if across % 8 == 7 or along == 31 else tones[across // 8] * (1.06 if across % 8 == 0 else 1)
                    im.putpixel((qx * 32 + x, qy * 32 + y), shade(base, k))
    slice_floor(im, name)


def checker(name, first, second, seam):
    im = Image.new("RGB", (64, 64))
    for y in range(64):
        for x in range(64):
            c = first if (x // 32 + y // 32) % 2 else second
            is_seam = x % 32 == 31 or y % 32 == 31
            im.putpixel((x, y), rgb(seam) if is_seam else shade(c, 1.06) if x % 32 == 0 or y % 32 == 0 else rgb(c))
    slice_floor(im, name)


def bathroom_floor(name, hue, saturation, value):
    im = Image.new("RGB", (64, 64))
    # Светлая плитка через одну, без треснувших
    for i, number in enumerate((4, 3, 5, 4)):
        tile = Image.open(f"Assets/Tilemap/BathFloor/blue_tiles_{number}.png").convert("RGB")
        for y in range(32):
            for x in range(32):
                h, s, v = colorsys.rgb_to_hsv(*[c / 255 for c in tile.getpixel((x, y))])
                c = colorsys.hsv_to_rgb(hue / 360, s * saturation, min(1, v * value))
                im.putpixel((i % 2 * 32 + x, 32 - i // 2 * 32 + y), tuple(round(k * 255) for k in c))
    slice_floor(im, name)


def floors():
    planks("planks_oak", "95795a")
    planks("planks_walnut", "644c3e")
    planks("planks_grey", "7d7a76")
    planks("planks_light", "a08f78")
    parquet("parquet", "8b6847")
    checker("lino_brown", "8f7f69", "776653", "5f5142")
    checker("lino_green", "8b927d", "6f7a68", "586253")
    checker("lino_grey", "9a9894", "73757a", "5d5f63")
    bathroom_floor("bath_green", 145, 0.55, 0.92)
    bathroom_floor("bath_beige", 33, 0.75, 0.98)


# ---------- Мебель ----------

def recolor(im, rules):
    """rules: (оттенок от, до, насыщенность от, до, функция hsv -> hsv). Срабатывает первое подходящее."""
    out = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = im.getpixel((x, y))
            if a < 255:
                continue
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            degrees = h * 360 - (360 if h * 360 > 340 else 0)
            for h0, h1, s0, s1, change in rules:
                if h0 <= degrees <= h1 and s0 <= s <= s1:
                    nh, ns, nv = change(degrees, s, v)
                    c = colorsys.hsv_to_rgb(nh % 360 / 360, max(0, min(1, ns)), max(0, min(1, nv)))
                    out.putpixel((x, y), tuple(round(k * 255) for k in c) + (a,))
                    break
    return out


def tint(hue, saturation, value):
    return lambda h, s, v: (hue, s * saturation, v * value)


# Порода дерева: оттенок, насыщенность, яркость
WOODS = {
    "oak": tint(31, 1.25, 1.28),
    "ash": tint(28, 0.5, 1.18),
    "white": lambda h, s, v: (32, s * 0.32, 0.12 + v * 1.18),
    "wenge": tint(20, 0.75, 0.72),
    "cherry": tint(14, 1.35, 1.08),
}
WOODEN = {
    "drawer": "", "shelves": "", "wardrobe": "", "bookshelf": "", "chair_1": "", "chair_2": "", "table_1": "", "table_2": "",
    "tv_table": "", "tv_table_back": "", "kitchen": "", "clothes_hanger": "", "bed": "../Generated/Furniture/", "bed_double": "../Generated/Furniture/",
    **{name: "../Generated/Furniture/" for name in ("commode", "microwave_cabinet", "crib", "hallway", "shoe_bench", "wardrobe_side", "wall_unit", "commode_side", "coffee_table", "bunk_bed")},
}
OFFICE = "office_table_1", "office_table_2", "office_table_3", "office_table_4", "office_table_5", "office_bookshelf_1", "office_bookshelf_2"


def wood_rule(tone, is_office=False):
    return (27, 46, 0.12, 0.45, tint(*{"oak": (33, 1.5, 1.2), "ash": (30, 0.45, 1.1), "white": (34, 0.4, 1.5), "wenge": (24, 0.9, 0.62), "cherry": (18, 1.6, 1.0)}[tone])) if is_office \
        else (0, 27, 0.2, 0.47, WOODS[tone])


# Ткань: оттенок, насыщенность, яркость для дивана, пледа, ковра, скатерти и штор
FABRICS = {
    "red": {"sofa": (355, 1.45, 0.98), "plaid": (4, 2.0, 1.0), "carpet": (-12, 0.95, 0.86), "cloth": (150, 0.33, 0.95), "curtain": (8, 0.75, 0.98)},
    "green": {"sofa": (95, 0.95, 0.95), "plaid": (95, 1.3, 1.05), "carpet": (75, 0.55, 0.9), "cloth": (38, 0.75, 1.1), "curtain": (40, 0.42, 1.2)},
    "blue": {"sofa": (212, 1.0, 1.15), "plaid": (208, 1.5, 1.2), "carpet": (190, 0.5, 0.95), "cloth": (208, 0.62, 1.05), "curtain": (208, 0.38, 1.12)},
    "terracotta": {"sofa": (17, 1.65, 1.2), "plaid": (33, 1.9, 1.25), "carpet": (8, 0.9, 1.0), "cloth": (33, 0.95, 1.12), "curtain": (92, 0.5, 0.92)},
    "mint": {"sofa": (172, 0.6, 1.2), "plaid": (165, 0.9, 1.3), "carpet": (150, 0.35, 1.02), "cloth": (165, 0.3, 1.15), "curtain": (45, 0.12, 1.25)},
    "beige": {"sofa": (30, 0.75, 1.35), "plaid": (24, 1.1, 1.05), "carpet": (12, 0.4, 0.98), "cloth": (32, 0.5, 1.2), "curtain": (22, 0.55, 0.88)},
    "brown": {"sofa": (22, 1.2, 0.85), "plaid": (12, 1.5, 0.95), "carpet": (0, 0.75, 0.78), "cloth": (205, 0.4, 1.0), "curtain": (32, 0.7, 0.98)},
    "wine": {"sofa": (335, 0.8, 0.95), "plaid": (340, 1.2, 1.0), "carpet": (-20, 0.7, 0.85), "cloth": (45, 0.45, 1.15), "curtain": (345, 0.45, 0.95)},
    "grey": {"sofa": (225, 0.3, 1.1), "plaid": (30, 0.45, 1.15), "carpet": (0, 0.22, 0.95), "cloth": (215, 0.25, 0.95), "curtain": (225, 0.14, 1.05)},
}


# Кухня другого цвета, чем остальная мебель: фасады и столешница
KITCHENS = {
    "blue": (tint(208, 1.15, 1.35), tint(30, 0.5, 1.1)),
    "white": (lambda h, s, v: (36, s * 0.3, 0.16 + v * 1.35), tint(30, 1.3, 1.02)),
    "green": (tint(105, 0.75, 1.3), tint(32, 0.9, 1.2)),
    "wine": (tint(352, 1.75, 1.05), lambda h, s, v: (36, s * 0.4, v * 1.12)),
}
# Столешница с торцом, бортиком и контуром из одного материала: прямоугольники x0, y0, x1, y1 на рисунке, всё остальное фасады
COUNTERS = {"kitchen": ((0, 0, 187, 37), (154, 37, 187, 79)), "kitchen_cabinet": ((0, 0, 999, 20),), "kitchen_cabinet_narrow": ((0, 0, 999, 20),)}
# Вещи, которые лежат на мебели или висят на стене и не перекрашиваются вместе с деревом
FOLDER = (13, 1, 35, 27)
PHOTOS = (4, 12, 20, 31), (26, 5, 44, 21), (50, 14, 58, 26), (27, 29, 40, 42)


# Деревянное из того, что висит на стенах
WALL_ITEMS = ("kitchen_cabinet", "kitchen_cabinet_narrow", "shelf_books", "shelf_plants", "shelf_dishes", "shelf_jars", "picture_landscape",
              "picture_flowers", "photos", "wall_clock", "coat_wall")


def copy_meta(source, target):
    """Настройки импорта и точка опоры как у исходного рисунка, идентификатор свой."""
    if os.path.exists(target + ".meta") or not os.path.exists(source + ".meta"):
        return
    text = open(source + ".meta", encoding="utf-8").read()
    open(target + ".meta", "w", encoding="utf-8", newline="\n").write(re.sub(r"guid: \w+", f"guid: {uuid.uuid4().hex}", text, count=1))


def paste_areas(im, other, areas):
    out = im.copy()
    for area in areas:
        x0, y0, x1, y1 = area
        box = x0, y0, min(x1, im.width), min(y1, im.height)
        out.paste(other.crop(box), box[:2])
    return out


def deepen_shadows(im, source):
    """Тени под столешницей и в открытом ящике общие для всех пород, а почти чёрное дерево темнее их. Кромку ящика, наоборот, видно."""
    for y in range(im.height):
        for x in range(im.width):
            color = source.getpixel((x, y))
            if color in (rgb("2b2927") + (255,), rgb("2f2c2a") + (255,)):
                im.putpixel((x, y), rgb("161413") + (255,))
            elif 41 <= y < 50 and 3 <= x < 35 and color == source.getpixel((40, 20)):
                im.putpixel((x, y), rgb("5b504b") + (255,))
    return im


def fix_details(folder, wood):
    """Папка на столе, люди на фотографиях и открытый ящик, задетые покраской дерева. Первые стили уже приняты, их не меняем."""
    source = Image.open(f"{FURNITURE}/office_table_2.png").convert("RGBA")
    table = Image.open(f"{folder}/office_table_2.png")
    save(paste_areas(table, recolor(source, [wood_rule("white", True)]), [FOLDER]), folder, "office_table_2")
    photos = Image.open(f"{FURNITURE}/../Generated/Furniture/WallItems/photos.png").convert("RGBA")
    save(paste_areas(Image.open(f"{folder}/photos.png"), photos, PHOTOS), folder, "photos")
    if wood == "wenge":
        for name in ("office_table_2", "office_table_3"):
            source = Image.open(f"{FURNITURE}/{name}.png").convert("RGBA")
            save(deepen_shadows(Image.open(f"{folder}/{name}.png"), source), folder, name)


def straighten_kitchen(folder, source=None):
    """Гарнитур без углового плеча: рядом стоит холодильник, и плечо торчало из-под него обрубком. На его месте ещё одна дверца."""
    im = Image.open(source or f"{folder}/kitchen.png").convert("RGBA")
    out = im.copy()
    # Дверца уже плеча, поэтому гладкая середина повторяется
    columns = list(range(88, 101)) + [100] * 4 + list(range(101, 117))
    for i, column in enumerate(columns):
        for y in range(34, im.height):
            out.putpixel((154 + i, y), im.getpixel((column, y)))
    # Правый край как левый: у столешницы свой контур, у тумбы свой
    for y in range(34, 86):
        out.putpixel((186, y), im.getpixel((0, y) if y < 37 else (116, 60)))
    # Кромка столешницы раньше обрывалась у плеча
    for x in range(150, 154):
        for y in range(32, 38):
            out.putpixel((x, y), im.getpixel((100, y)))
    # Стык с ящиками как у соседней дверцы, кроме рядов, где в него упираются линии ящиков
    for y in range(38, 86):
        out.putpixel((153, y), im.getpixel((153 if y in (51, 52, 65, 66) else 116, y)))
    # Торец бортика был на конце плеча
    for x in range(183, 187):
        for y in range(29, 34):
            out.putpixel((x, y), im.getpixel((x, y + 41)))
    save(out, folder, "kitchen_straight")
    copy_meta(source or f"{folder}/kitchen.png", f"{folder}/kitchen_straight.png")


def classic():
    """Нарисованная мебель как есть, но боковые диваны и кресло того же цвета, что и передний диван."""
    folder = f"{OUT}/Classic"
    for path in ("sofa_2", "sofa_3", "../Generated/Furniture/armchair_side"):
        name = os.path.basename(path)
        save(recolor(Image.open(f"{FURNITURE}/{path}.png").convert("RGBA"), [(28, 60, 0.6, 1, tint(250, 0.42, 0.87))]), folder, name)
        copy_meta(f"{FURNITURE}/{path}.png", f"{folder}/{name}.png")
    straighten_kitchen(folder, f"{FURNITURE}/kitchen.png")


def furniture(style, wood, fabric, kitchen=None):
    f = FABRICS[fabric]
    folder = f"{OUT}/{style}"

    def paint(path, rules):
        source = f"{FURNITURE}/{path}.png"
        name = os.path.basename(path)
        save(recolor(Image.open(source).convert("RGBA"), rules), folder, name)
        copy_meta(source, f"{folder}/{name}.png")

    cloth = [(-20, 14, 0.505, 0.7, tint(*f["cloth"]))]
    plaid = [(90, 230, 0.1, 0.35, tint(*f["plaid"]))]
    for name, prefix in WOODEN.items():
        rules = [wood_rule(wood)] if wood else []
        if name.startswith("bed") or name == "bunk_bed":
            rules = rules + plaid
        elif name == "table_1":
            rules = cloth + rules
        if rules:
            paint(prefix + name, rules)
    if wood:
        for name in OFFICE:
            paint(name, [wood_rule(wood, True)])
        paint("../Generated/Furniture/computer_desk", [wood_rule(wood, True)])
        for name in WALL_ITEMS:
            paint(f"../Generated/Furniture/WallItems/{name}", [wood_rule(wood)])
        shift, saturation, value = f["carpet"]
        paint("../Generated/Furniture/WallItems/wall_rug", [(-20, 60, 0.3, 1, lambda h, s, v: (h + shift, s * saturation, v * value))])

    if kitchen:
        for path in ("kitchen", "../Generated/Furniture/WallItems/kitchen_cabinet", "../Generated/Furniture/WallItems/kitchen_cabinet_narrow"):
            name = os.path.basename(path)
            source = Image.open(f"{FURNITURE}/{path}.png").convert("RGBA")
            fronts, counter = (recolor(source, [(0, 30, 0.12, 0.5, change)]) for change in KITCHENS[kitchen])
            save(paste_areas(fronts, counter, COUNTERS[name]), folder, name)
            copy_meta(f"{FURNITURE}/{path}.png", f"{folder}/{name}.png")
        fix_details(folder, wood)

    for name in ("sofa_1", "../Generated/Furniture/armchair"):
        paint(name, [(225, 265, 0.2, 0.5, tint(*f["sofa"]))])
    has_kitchen = os.path.exists(f"{folder}/kitchen.png")
    straighten_kitchen(folder, None if has_kitchen else f"{FURNITURE}/kitchen.png")
    # Боковые диваны жёлтые и насыщенные: приводим к тому же цвету, что и передний
    hue, saturation, value = f["sofa"]
    for name in ("sofa_2", "sofa_3", "../Generated/Furniture/armchair_side"):
        paint(name, [(28, 60, 0.6, 1, tint(hue, saturation * 0.42, value * 0.8))])
    shift, saturation, value = f["carpet"]
    paint("carpet", [(-20, 60, 0.3, 1, lambda h, s, v: (h + shift, s * saturation, v * value))])
    hue, saturation, value = f["curtain"]
    for name in ("curtains_open", "curtains_closed"):
        rules = [(28, 60, 0.3, 1, tint(hue, saturation, value))] + ([wood_rule(wood)] if wood else [])
        paint(f"../Generated/Furniture/{name}", rules)


if __name__ == "__main__":
    wallpapers()
    floors()
    classic()
    furniture("Granny", None, "red")
    furniture("Country", "oak", "green")
    furniture("Seaside", "white", "blue")
    furniture("Seventies", "oak", "terracotta")
    furniture("Modern", "ash", "grey")
    furniture("Fresh", "white", "mint", "white")
    furniture("Beige", "wenge", "beige", "wine")
    furniture("Rental", "cherry", "brown", "blue")
    furniture("Mint", "ash", "wine", "green")
