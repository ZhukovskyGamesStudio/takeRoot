"""Обои из wallcovers.py и то, в каких квартирах они бывают, без Unity. Ссылки у готовых обоев сохраняются, наборы WallFinishes пишутся заново.

Запуск из корня: python Tools/ArtGeneration/wallcover_assets.py"""
import os
import re
import guard  # не даёт писать поверх нарисованного
from aprons import APRONS
from style_assets import STYLES, guid, wallpaper
from styles import WALLPAPERS, copy_meta
from wallcovers import COVERS

FINISHES = f"{STYLES}/WallFinishes"
SCRIPTS = "Assets/Scripts/Infrastructure/LevelGeneration/Styles"
ROOMS = {"hall": 0, "living": 1, "kitchen": 2, "bedroom": 3, "study": 4, "bathroom": 5, "workshop": 7, "stairwell": 9, "porch": 11, "toilet": 250}

PAINTED_BATH = "bath_paint_green", "bath_paint_blue"
# В каждом стиле отделка одной эпохи и одного достатка. Первыми стоят обои, которые были у стиля раньше
STYLE_FINISHES = {
    "Classic": dict(living=("garland_cream", "damask_beige", "damask_green", "stripes_sage"), bedroom=("garland_blue", "damask_rose", "flowers_cream"), kitchen=("garland_cream", "check_yellow", "stripes_sage", "paint_warm"),
                    hall=("paint_warm", "stripes_brown", "border_peach"), bathroom=("tiles_white", "tiles_half_white", "tiles_full_blue"), toilet=PAINTED_BATH, kids=("kids_clouds", "kids_bears"),
                    washable=("vinyl_cream", "kitchen_green"), aprons=("white", "beige", "cherry", "blue")),
    "Granny": dict(living=("flowers_cream", "garland_cream", "leaves_ochre"), bedroom=("flowers_rose", "garland_blue", "daisies_green"), kitchen=("check_yellow", "daisies_yellow", "teapots_yellow", "flowers_cream"),
                   hall=("stripes_brown", "stripes_yellow"), bathroom=("tiles_beige", "tiles_half_green", "bath_paint_green"), toilet=PAINTED_BATH, kids=("daisies_yellow", "kids_bears"), lining=True,
                   washable=("kitchen_green", "vinyl_cream"), aprons=("white", "beige", "green", "blue", "cherry")),
    "Seaside": dict(living=("stripes_blue", "border_blue", "damask_beige"), bedroom=("rhombs_blue", "garland_blue", "linen_blue"), kitchen=("check_blue", "linen_sand", "paint_white", "stripes_blue"),
                    hall=("paint_white", "linen_sand", "linen_grey"), bathroom=("tiles_white", "tiles_full_blue", "mosaic_grey"), toilet=("tiles_blue", "bath_paint_blue"), kids=("kids_clouds", "kids_stars"),
                    washable=("vinyl_blue", "tiles_white"), aprons=("metro", "blue", "stone")),
    "Seventies": dict(living=("rhombs_ochre", "leaves_ochre", "leaves_olive"), bedroom=("paint_warm", "garland_cream", "daisies_green"), kitchen=("check_yellow", "daisies_green", "garland_cream"),
                      hall=("stripes_brown", "stripes_yellow"), bathroom=("tiles_beige", "tiles_half_green"), toilet=PAINTED_BATH, kids=("daisies_yellow", "kids_bears"), lining=True,
                      washable=("vinyl_cream", "kitchen_green"), aprons=("beige", "green", "white", "border")),
    "Country": dict(living=("stripes_sage", "leaves_olive", "garland_cream"), bedroom=("sprigs_green", "daisies_green", "damask_green"), kitchen=("check_green", "sprigs_green", "teapots_yellow", "paint_warm"),
                    hall=("stripes_yellow", "border_peach"), bathroom=("tiles_green", "tiles_half_green"), toilet=PAINTED_BATH, kids=("kids_bears", "kids_clouds"), lining=True,
                    washable=("vinyl_cream", "kitchen_green"), aprons=("green", "cherry", "border", "metro")),
    "Modern": dict(living=("paint_grey", "linen_grey", "linen_sand"), bedroom=("paint_warm", "linen_sage", "linen_blue"), kitchen=("paint_white", "paint_grey", "linen_sand"),
                   hall=("linen_grey", "paint_white", "scandi_white"), bathroom=("tiles_white", "mosaic_grey", "tiles_full_white"), toilet=("paint_white", "linen_blue"), kids=("kids_stars", "scandi_white"),
                   washable=("tiles_white", "vinyl_blue"), aprons=("stone", "metro", "glass")),
    "Fresh": dict(living=("paint_white", "scandi_white", "linen_sand"), bedroom=("twigs_white", "linen_sage", "linen_blue"), kitchen=("paint_white", "twigs_white", "linen_sage", "check_green"),
                  hall=("paint_white", "linen_grey", "linen_sand"), bathroom=("tiles_white", "mosaic_grey", "tiles_full_white"), toilet=("paint_white", "linen_sage"), kids=("kids_clouds", "kids_stars", "scandi_white"), lining=True,
                  washable=("tiles_white", "tiles_full_white"), aprons=("metro", "glass", "stone", "mosaic")),
    "Beige": dict(living=("leaves_beige", "damask_beige", "linen_sand"), bedroom=("paint_warm", "damask_rose", "garland_cream"), kitchen=("linen_sand", "paint_warm", "leaves_beige"),
                  hall=("border_peach", "linen_sand", "leaves_beige"), bathroom=("tiles_sand", "tiles_full_peach", "mosaic_sand"), toilet=("paint_warm", "linen_sand"), kids=("kids_bears", "kids_stars"),
                  washable=("vinyl_cream", "tiles_sand"), aprons=("border", "mosaic", "beige", "metro")),
    "Rental": dict(living=("stripes_yellow", "damask_beige", "garland_cream"), bedroom=("flowers_cream", "garland_blue", "daisies_yellow"), kitchen=("check_blue", "stripes_yellow", "daisies_yellow", "linen_sand"),
                   hall=("stripes_brown", "paint_warm"), bathroom=("tiles_blue", "tiles_half_white", "bath_paint_blue"), toilet=PAINTED_BATH, kids=("kids_clouds", "daisies_yellow"),
                   washable=("vinyl_blue", "kitchen_green"), aprons=("white", "beige", "plastic", "border")),
    "Mint": dict(living=("paint_mint", "damask_green", "linen_sand"), bedroom=("stripes_sage", "linen_sage", "twigs_white"), kitchen=("check_green", "paint_mint", "daisies_green", "linen_sand"),
                 hall=("paint_mint", "paint_white", "linen_sand"), bathroom=("tiles_green", "tiles_half_green", "tiles_full_white"), toilet=("paint_mint", "bath_paint_green"), kids=("kids_clouds", "kids_bears"),
                 washable=("vinyl_cream", "tiles_green"), aprons=("metro", "plastic", "white", "glass")),
    # Ремонт: только то, что ещё не ободрали
    "Bare": dict(living=("damask_green", "stripes_blue", "leaves_ochre"), bedroom=("flowers_rose", "garland_blue", "daisies_green"), hall=("stripes_brown", "paint_mint")),
    "Entrance": dict(stairwell=("stairs_green", "stairs_blue", "stairs_beige")),
    "EntranceNew": dict(stairwell=("stairs_beige", "stairs_warm")),
}
ENTRANCES = {
    "Entrance": ("BrickRed", "BrickYellow", "Khrushchevka", "LowRiseBrick", "LowRisePink", "LowRiseYellow", "PanelBeige", "PanelBlue", "PanelGrey", "PanelMaroon", "PanelMoss", "PanelOchre", "WarmBlue", "WarmSand"),
    "EntranceNew": ("NewBrick", "NewGreen"),
}

# С какими обоями и полами фартук не сочетается: чужой цвет, два мелких узора рядом, плитка на «плитке»
FLORAL = "daisies_yellow", "daisies_green", "teapots_yellow"
TILED = "vinyl_blue", "vinyl_cream"
LINO_NINETIES, METLAKH_BROWN, TERRACOTTA = 22, 50, 54
CLASHES = {
    "white": (FLORAL + TILED, ()), "cherry": (FLORAL + TILED + ("check_blue", "garland_cream"), ()), "beige": (TILED + ("leaves_beige",), ()),
    "blue": (TILED + ("daisies_yellow", "daisies_green", "stripes_yellow", "check_green", "check_yellow", "check_blue", "stripes_blue"), (TERRACOTTA,)), "green": (TILED + ("check_blue", "stripes_blue", "check_green", "sprigs_green", "daisies_green"), (TERRACOTTA,)),
    "metro": (TILED, ()), "mosaic": (TILED + ("leaves_beige", "check_green"), ()), "border": (TILED + ("teapots_yellow",), ()), "plastic": (TILED, ()),
    "glass": (("check_blue", "stripes_blue", "check_green", "paint_mint", "linen_sage", "daisies_green"), (LINO_NINETIES, METLAKH_BROWN, TERRACOTTA)), "stone": (("check_green", "paint_grey", "paint_white"), (LINO_NINETIES, METLAKH_BROWN)),
}
APRON_ASSETS = f"{STYLES}/Aprons"


def write(path, text, like):
    open(path, "w", encoding="utf-8", newline="\n").write(text)
    copy_meta(like, path)


def pattern(name, cells, like="basement_brick", like_image="stripes_blue"):
    """Отделка шире клетки: плитка PatternTile перебирает куски по месту на карте."""
    parts = {}
    for part in ("", "_lintel"):
        for i in range(cells):
            copy_meta(f"{WALLPAPERS}/{like_image}{part}.png", f"{WALLPAPERS}/{name}{part}_{i}.png")
        parts[part] = "".join(f"  - {{fileID: 21300000, guid: {guid(f'{WALLPAPERS}/{name}{part}_{i}.png')}, type: 3}}\n" for i in range(cells))
    source = open(f"{STYLES}/Wallpapers/{like}.asset", encoding="utf-8").read()
    blocks = re.split(r"(?=--- !u!114)", source)
    for i, block in enumerate(blocks):
        if "_sprites:" in block:
            sprites = parts["_lintel" if "m_Name: Lintel" in block else ""]
            blocks[i] = re.sub(r"(?s)  _sprites:\n.*?  _width: \d+", lambda _: f"  _sprites:\n{sprites}  _width: {cells}", block)
    write(f"{STYLES}/Wallpapers/{name}.asset", "".join(blocks).replace(f"m_Name: {like}\n", f"m_Name: {name}\n"), f"{STYLES}/Wallpapers/{like}.asset")


def references(names, indent, folder="Wallpapers"):
    lines = "".join(f"{indent}- {{fileID: 11400000, guid: {guid(f'{STYLES}/{folder}/{n}.asset')}, type: 2}}\n" for n in names)
    return f"\n{lines}" if lines else " []\n"


def apron(kind):
    wallpapers, floors = CLASHES[kind]
    image = f"{APRONS}/apron_{kind}.png"
    copy_meta("Assets/Sprites/Generated/HouseFloors/boards_brown.png", image)
    write(f"{APRON_ASSETS}/{kind}.asset", head(kind, "Apron") + f"""  _sheet: {{fileID: 2800000, guid: {guid(image)}, type: 3}}
  <ClashingWallpapers>k__BackingField:{references(wallpapers, "  ")}  <ClashingFloors>k__BackingField: {"".join(f"{f:02x}000000" for f in floors)}
""", f"{STYLES}/Wallpapers/stripes_blue.asset")


def head(name, script):
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid(f"{SCRIPTS}/{script}.cs")}, type: 3}}
  m_Name: {name}
  m_EditorClassIdentifier: TakeRoot.City::LevelGeneration.{script}
"""


def finishes(name, kids=(), lining=False, washable=(), aprons=(), **rooms):
    if "hall" in rooms:
        rooms.update(study=rooms["living"], workshop=("utility_grey", "plaster"), porch=("lining_pine", "lining_white"))
    text = head(name, "WallFinishes") + "  _rooms:\n"
    for room, names in rooms.items():
        wood = ("lining_pine", "lining_white") if lining and room == "hall" else ("lining_pine",) if lining and room == "living" else ()
        text += f"  - Room: {ROOMS[room]}\n    Wallpapers:{references(names, '    ')}    InPrivateHouses:{references(wood, '    ')}"
    text += f"  <Kids>k__BackingField:{references(kids, '  ')}"
    text += f"  <Aprons>k__BackingField:{references(aprons, '  ', 'Aprons')}"
    text += f"  <Washable>k__BackingField:{references(washable, '  ')}"
    write(f"{FINISHES}/{name}.asset", text, f"{STYLES}/Wallpapers/stripes_blue.asset")


def connect(style, name):
    path, field = f"{STYLES}/{style}.asset", "  <WallFinishes>k__BackingField: "
    text = re.sub(re.escape(field) + r".*\n", "", open(path, encoding="utf-8").read())
    line = f"{field}{{fileID: 11400000, guid: {guid(f'{FINISHES}/{name}.asset')}, type: 2}}\n"
    text, count = re.subn(r"(?m)^  _floor: ", lambda m: line + m.group(0), text, count=1)
    assert count == 1, style
    open(path, "w", encoding="utf-8", newline="\n").write(text)


def paint_utility():
    """Будки и теплопункты внутри побелены, снизу серая краска. Гаражи остаются кирпичными."""
    path = f"{STYLES}/Utility.asset"
    text = open(path, encoding="utf-8").read()
    if guid(f"{STYLES}/Wallpapers/utility_grey.asset") in text:
        return
    value = f"{{fileID: 11400000, guid: {guid(f'{STYLES}/Wallpapers/utility_grey.asset')}, type: 2}}"
    lines = "".join(f"    - Key: {room}\n      Value: {value}\n" for room in (13, 34))
    text, count = re.subn(r"  _roomWallpapers:\n.*?(?=  _floor:)", lambda _: f"  _roomWallpapers:\n    _serializedList:\n{lines}", text, count=1, flags=re.S)
    assert count == 1
    open(path, "w", encoding="utf-8", newline="\n").write(text)


if __name__ == "__main__":
    for name in COVERS:
        cells = len([f for f in os.listdir(WALLPAPERS) if re.fullmatch(rf"{name}_\d+\.png", f)])
        pattern(name, cells) if cells else wallpaper(name)
    for folder, like in ((FINISHES, f"{STYLES}/Wallpapers"), (APRON_ASSETS, f"{STYLES}/Wallpapers"), (APRONS, WALLPAPERS)):
        os.makedirs(folder, exist_ok=True)
        if not os.path.exists(folder + ".meta"):
            copy_meta(like, folder)
    for kind in CLASHES:
        apron(kind)
    for name, rooms in STYLE_FINISHES.items():
        finishes(name, **rooms)
        for style in ENTRANCES.get(name, (name,)):
            connect(style, name)
    paint_utility()
