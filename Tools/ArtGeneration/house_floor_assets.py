"""Полы и порожки из house_floors.py в игре, без Unity: листы, PatternTile, LevelGenerationConfig и полы построек без жильцов.

Запуск из корня: python Tools/ArtGeneration/house_floor_assets.py. Повторный запуск ничего не портит."""
import os
import re
from house_floors import FLOORS, OUT, THRESHOLDS
from styles import copy_meta
from style_assets import CONFIG, STYLES, guid

SHEET_LIKE, TILE_LIKE = f"{OUT}/concrete_0.png", f"{STYLES}/Floors/concrete.asset"
# Номера FloorType. Шесть прежних полов остаются как были
TYPES = {
    1: "concrete", 10: "stair_concrete", 11: "metlakh", 12: "terrazzo", 13: "gres",
    20: "lino_parquet", 21: "lino_tile", 22: "lino_nineties", 23: "lino_oak", 24: "lino_speck_green", 25: "lino_speck_grey",
    30: "parquet", 31: "herringbone_oak", 32: "herringbone_dark", 33: "planks_oak", 34: "planks_light", 35: "planks_walnut", 36: "planks_grey",
    37: "boards_brown", 38: "boards_ochre", 40: "laminate_oak", 41: "laminate_grey",
    50: "metlakh_brown", 51: "tile_white", 52: "tile_blue", 53: "tile_sand", 54: "tile_terracotta", 55: "tile_graphite", 56: "tile_checker",
}
# Номера RoomType. Без номера — пол всех остальных комнат
PUBLIC = {
    "School": ("terrazzo", {4: "lino_parquet", 9: "stair_concrete", 16: "lino_parquet", 20: "lino_speck_green", 21: "metlakh_brown", 22: "gres", 23: "tile_sand",
                            24: "boards_ochre", 25: "metlakh_brown", 26: "parquet", 31: "tile_white"}),
    "Kindergarten": ("lino_tile", {18: "lino_speck_grey", 19: "lino_speck_grey", 21: "tile_blue", 23: "tile_sand", 28: "lino_parquet", 30: "parquet",
                                   31: "tile_white", 32: "tile_white"}),
    "Shop": ("gres", {15: "concrete", 16: "lino_speck_grey"}),
    "Supermarket": ("gres", {15: "concrete", 16: "lino_speck_grey"}),
}
OLD, NEW = ("LowRiseBrick", "LowRisePink", "LowRiseYellow"), ("NewBrick", "NewGreen")
SOVIET = ("BrickRed", "BrickYellow", "Khrushchevka", "PanelBeige", "PanelBlue", "PanelGrey", "PanelMaroon", "PanelMoss", "PanelOchre", "WarmBlue", "WarmSand")


def tile(name):
    return f"{{fileID: 11400000, guid: {guid(f'{STYLES}/Floors/{name}.asset')}, type: 2}}"


def read(path):
    return open(path, encoding="utf-8").read()


def write(path, text):
    open(path, "w", encoding="utf-8", newline="\n").write(text)


def add_tile(name):
    target = f"{STYLES}/Floors/{name}.asset"
    copy_meta(SHEET_LIKE, f"{OUT}/{name}.png")
    if not os.path.exists(target):
        head = re.search(r".*?m_EditorClassIdentifier: .*?\n", read(TILE_LIKE), flags=re.S).group(0).replace("m_Name: concrete\n", f"m_Name: {name}\n")
        write(target, f"{head}  _sprites: []\n  _width: 1\n  _sheet: {{fileID: 2800000, guid: {guid(f'{OUT}/{name}.png')}, type: 3}}\n")
        copy_meta(TILE_LIKE, target)


def set_floors(style, base, rooms):
    path = f"{STYLES}/{style}.asset"
    lines = "".join(f"    - Key: {k}\n      Value: {tile(v)}\n" for k, v in rooms.items())
    text = re.sub(r"  _floor: .*\n", lambda _: f"  _floor: {tile(base)}\n", read(path), count=1)
    if rooms:
        text = re.sub(r"  _roomFloors:\n.*?(?=  _furniture:)", lambda _: f"  _roomFloors:\n    _serializedList:\n{lines}", text, count=1, flags=re.S)
    write(path, text)


def set_age(style, age):
    path, field = f"{STYLES}/{style}.asset", "  <Age>k__BackingField: "
    write(path, re.sub(rf"{field}.*\n", "", read(path)).rstrip("\n") + f"\n{field}{age}\n")


if __name__ == "__main__":
    for drawn in (*FLOORS, *(f"{t}_{side}" for t in THRESHOLDS for side in ("across", "along"))):
        add_tile(drawn)
    for building, floors in PUBLIC.items():
        set_floors(building, *floors)
    for building in OLD + NEW + SOVIET:
        set_floors(building, "stair_concrete", {})
    for building in OLD + NEW:
        set_age(building, 1 if building in OLD else 2)

    config = re.sub(r"  <Floors>k__BackingField:\n.*?(?=  <InnerWall>)", "", read(CONFIG), flags=re.S)
    block = "  <Floors>k__BackingField:\n    _serializedList:\n" + "".join(f"    - Key: {k}\n      Value: {tile(v)}\n" for k, v in TYPES.items())
    for field, drawn in (("MetalThreshold", "threshold_metal"), ("WoodenThreshold", "threshold_wood")):
        block += f"  <{field}>k__BackingField:\n    Across: {tile(f'{drawn}_across')}\n    Along: {tile(f'{drawn}_along')}\n"
    write(CONFIG, config.replace("  <InnerWall>k__BackingField:", block + "  <InnerWall>k__BackingField:", 1))
