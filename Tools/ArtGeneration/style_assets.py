"""Стили домов из готовых рисунков styles.py, без Unity: обои, полы и HouseStyle копируются с образца, меняются только ссылки.

Запуск из корня: python Tools/ArtGeneration/style_assets.py. Готовый стиль не переписывается: его могли поправить в редакторе.
"""
import os
import re
import uuid
from styles import FLOORS, OUT, WALLPAPERS, copy_meta

STYLES = "Assets/Configs/HouseStyles"
CONFIG = "Assets/Resources/Configs/LevelGenerationConfig.asset"
KITCHEN, BATHROOM, BEDROOM = 2, 5, 3


def guid(path):
    return re.search(r"guid: (\w+)", open(path + ".meta", encoding="utf-8").read()).group(1)


def copy_asset(source, target, changes, name=None):
    """changes: старый идентификатор -> новый."""
    if os.path.exists(target):
        return
    text = open(source, encoding="utf-8").read()
    for old, new in changes.items():
        assert old in text, (source, old)
        text = text.replace(old, new)
    old_name, new_name = (os.path.basename(p)[:-len(".asset")] for p in (source, target))
    text = text.replace(f"m_Name: {old_name}\n", f"m_Name: {name or new_name}\n")
    open(target, "w", encoding="utf-8", newline="\n").write(text)
    copy_meta(source, target)


def wallpaper(name, like="stripes_blue"):
    changes = {}
    for part in ("", "_lintel"):
        copy_meta(f"{WALLPAPERS}/{like}{part}.png", f"{WALLPAPERS}/{name}{part}.png")
        changes[guid(f"{WALLPAPERS}/{like}{part}.png")] = guid(f"{WALLPAPERS}/{name}{part}.png")
    copy_asset(f"{STYLES}/Wallpapers/{like}.asset", f"{STYLES}/Wallpapers/{name}.asset", changes)


def floor(name, like, count):
    changes = {}
    for i in range(count):
        copy_meta(f"{FLOORS}/{like}_{i}.png", f"{FLOORS}/{name}_{i}.png")
        changes[guid(f"{FLOORS}/{like}_{i}.png")] = guid(f"{FLOORS}/{name}_{i}.png")
    copy_asset(f"{STYLES}/Floors/{like}.asset", f"{STYLES}/Floors/{name}.asset", changes)


def style(name, wall, walls, base_floor, floors, furniture=True, like="Seaside"):
    """walls и floors: свои обои и пол у кухни, ванной и спальни."""
    changes = {}
    for file in os.listdir(f"{OUT}/{like}") if furniture else ():
        if file.endswith(".png"):
            changes[guid(f"{OUT}/{like}/{file}")] = guid(f"{OUT}/{name}/{file}")
    target = f"{STYLES}/{name}.asset"
    if os.path.exists(target):
        return
    copy_asset(f"{STYLES}/{like}.asset", target, changes)
    text = open(target, encoding="utf-8").read()

    def reference(folder, asset):
        return f"{{fileID: 11400000, guid: {guid(f'{STYLES}/{folder}/{asset}.asset')}, type: 2}}"

    def dictionary(field, folder, values):
        lines = "".join(f"    - Key: {k}\n      Value: {reference(folder, v)}\n" for k, v in values.items())
        return f"  {field}:\n    _serializedList:\n{lines}"

    text = re.sub(r"  _wallpaper: .*\n", lambda _: f"  _wallpaper: {reference('Wallpapers', wall)}\n", text, count=1)
    text = re.sub(r"  _roomWallpapers:\n.*?(?=  _floor:)", lambda _: dictionary("_roomWallpapers", "Wallpapers", walls), text, count=1, flags=re.S)
    text = re.sub(r"  _floor: .*\n", lambda _: f"  _floor: {reference('Floors', base_floor)}\n", text, count=1)
    text = re.sub(r"  _roomFloors:\n.*?(?=  _furniture:)", lambda _: dictionary("_roomFloors", "Floors", floors), text, count=1, flags=re.S)
    open(target, "w", encoding="utf-8", newline="\n").write(text)

    config = open(CONFIG, encoding="utf-8").read()
    line = f"  - {{fileID: 11400000, guid: {guid(target)}, type: 2}}\n"
    config = re.sub(r"(  <Styles>k__BackingField:\n(?:  - .*\n)+)", lambda m: m.group(1) + line, config, count=1)
    open(CONFIG, "w", encoding="utf-8", newline="\n").write(config)


def add_missing(name, like="Seaside"):
    """Мебель, которую нарисовали позже: у образца она уже перекрашена и записана, у этого стиля ещё нет."""
    files = {guid(f"{OUT}/{like}/{f}"): f for f in os.listdir(f"{OUT}/{like}") if f.endswith(".png")}
    sample, target = (open(f"{STYLES}/{s}.asset", encoding="utf-8").read() for s in (like, name))
    for field in ("_furniture", "_wallItems"):
        def entries(text):
            block = re.search(rf"  {field}:\n    _serializedList:.*?\n(?=  \S)", text, flags=re.S).group(0)
            return block, dict(re.findall(r"    - Key: (\d+)\n      Value: {fileID: \d+, guid: (\w+)", block))
        block, own = entries(target)
        extra = "".join(f"    - Key: {key}\n      Value: {{fileID: 21300000, guid: {guid(f'{OUT}/{name}/{files[g]}')}, type: 3}}\n" for key, g in entries(sample)[1].items() if key not in own and g in files)
        target = target.replace(block, block.replace("_serializedList: []\n", "_serializedList:\n") + extra if extra else block)
    open(f"{STYLES}/{name}.asset", "w", encoding="utf-8", newline="\n").write(target)


def set_furniture(asset, folder, entries):
    """entries: номер FurnitureType -> файл из папки стиля."""
    path = f"{STYLES}/{asset}.asset"
    text = open(path, encoding="utf-8").read()
    for key, file in entries.items():
        value = f"    - Key: {key}\n      Value: {{fileID: 21300000, guid: {guid(f'{OUT}/{folder}/{file}.png')}, type: 3}}\n"
        block = re.search(r"  _furniture:\n    _serializedList:.*?\n(?=  \S)", text, flags=re.S).group(0)
        old = re.search(rf"    - Key: {key}\n      Value: .*\n", block)
        text = text.replace(block, block.replace(old.group(0), value) if old else block.replace("_serializedList: []\n", "_serializedList:\n") + value)
    open(path, "w", encoding="utf-8", newline="\n").write(text)


if __name__ == "__main__":
    for new in ("twigs_white", "plain_white", "leaves_beige", "stripes_yellow", "plain_mint", "check_blue", "tiles_blue", "tiles_sand", "plaster"):
        wallpaper(new)
    floor("planks_light", "planks_oak", 4)
    # Порядок важен: номера стилей записаны в Households.cs
    style("Fresh", "plain_white", {KITCHEN: "plain_white", BATHROOM: "tiles_white", BEDROOM: "twigs_white"}, "planks_light", {KITCHEN: "lino_grey", BATHROOM: "lino_grey"})
    style("Beige", "leaves_beige", {KITCHEN: "plain_warm", BATHROOM: "tiles_sand", BEDROOM: "plain_warm"}, "planks_oak", {KITCHEN: "bath_beige", BATHROOM: "bath_beige"})
    style("Rental", "stripes_yellow", {KITCHEN: "check_blue", BATHROOM: "tiles_blue", BEDROOM: "flowers_cream"}, "planks_walnut", {KITCHEN: "lino_green", BATHROOM: "lino_brown"})
    style("Mint", "plain_mint", {KITCHEN: "check_green", BATHROOM: "tiles_green", BEDROOM: "stripes_sage"}, "parquet", {KITCHEN: "lino_brown", BATHROOM: "bath_green"})
    style("Bare", "plaster", {KITCHEN: "plaster", BATHROOM: "plaster"}, "concrete", {KITCHEN: "concrete", BATHROOM: "concrete"}, furniture=False)
    for painted in ("Fresh", "Beige", "Rental", "Mint"):
        add_missing(painted)
    # Кухня с холодильником рядом, диваны и кресло одного цвета
    for home in ("Classic", "Granny", "Seaside", "Seventies", "Country", "Modern", "Fresh", "Beige", "Rental", "Mint"):
        set_furniture(home, home, {15: "kitchen_straight"})
    set_furniture("Bare", "Classic", {15: "kitchen_straight"})
    for plain in ("Classic", "Bare", "Shop", "Supermarket", "Utility"):
        set_furniture(plain, "Classic", {31: "sofa_2", 32: "sofa_3", 201: "armchair_side"})
