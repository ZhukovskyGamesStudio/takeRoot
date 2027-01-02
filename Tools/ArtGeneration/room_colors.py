"""Средние цвета полов, обоев и мебели для FloorMatcher, без Unity. Там же грань между обоями двух комнат.

Запускать после любой правки полов, обоев или перекрашенной мебели. Запуск из корня: python Tools/ArtGeneration/room_colors.py"""
import os
import re
import guard  # не даёт писать поверх нарисованного
from PIL import Image
from style_assets import CONFIG, STYLES, guid, wallpaper
from styles import LINTEL_HEIGHT, WALLPAPER_HEIGHT, WALLPAPERS, copy_meta, rgb

TARGET = f"{STYLES}/RoomColors.asset"
SCRIPT = "Assets/Scripts/Infrastructure/LevelGeneration/Styles/RoomColors.cs"
# Светлая кромка в два пикселя и тёмный контур в два, как у срезов стен
EDGE = "897b60", "897b60", "524739", "524739"

EDGES = "left", "right", "both"


def read(path):
    return open(path, encoding="utf-8").read()


def find_assets(folders):
    """guid -> путь."""
    found = {}
    for folder in folders:
        for root, _, files in os.walk(folder):
            for file in files:
                if file.endswith((".png.meta", ".asset.meta", ".prefab.meta")):
                    path = f"{root}/{file}".replace("\\", "/")
                    with open(path, encoding="utf-8", errors="ignore") as meta:
                        found[re.search(r"guid: (\w+)", meta.read(200)).group(1)] = path[:-5]
    return found


def mean(images):
    total = [0, 0, 0, 0]
    for image in images:
        for count, (r, g, b, a) in image.convert("RGBA").getcolors(1 << 24):
            if a > 200:
                total = [t + v * count for t, v in zip(total, (r, g, b, 1))]
    return None if total[3] == 0 else tuple(t / total[3] / 255 for t in total[:3])


def parts(images):
    """Главные цвета рисунка: близкие собираются вместе, контур, тени и мелочь отбрасываются."""
    found = []
    for image in images:
        for count, color in sorted(image.convert("RGBA").getcolors(1 << 24), reverse=True):
            if color[3] <= 200 or sum(color[:3]) < 130:
                continue
            near = next((f for f in found if sum((a - b) ** 2 for a, b in zip(f[1], color)) < 22 ** 2), None)
            if near:
                near[0] += count
            else:
                found.append([count, color[:3]])
    total = sum(f[0] for f in found)
    return [tuple(v / 255 for v in color) for count, color in sorted(found, reverse=True)[:4] if count > total * 0.15]


def opened(reference):
    """Рисунок по ссылке: весь файл или один кусок листа."""
    file, key = reference
    path = ASSETS.get(key, "")
    if not path.endswith(".png"):
        return None
    image, meta = Image.open(path), read(path + ".meta")
    if "spriteMode: 2" in meta:
        for block in re.split(r"(?m)^    - serializedVersion", meta)[1:]:
            if re.search(rf"internalID: {file}\b", block):
                x, y, w, h = (int(float(re.search(rf"\n +{k}: ([\d.]+)", block).group(1))) for k in ("x", "y", "width", "height"))
                return image.crop((x, image.height - y - h, x + w, image.height - y))
    return image


def references(text):
    return [(f, g) for f, g in re.findall(r"fileID: (-?\d+), guid: (\w+), type: 3", text)]


def get_floor(path):
    text = read(path)
    block = text[text.index("  _sprites:"):]
    return mean([i for i in map(opened, references(block)) if i])


def get_wallpaper(path):
    """Рисунок стены, без куска над дверью."""
    blocks = [b for b in re.split(r"(?=--- !u!114)", read(path)) if "m_Name: Lintel" not in b]
    return mean([i for b in blocks for i in map(opened, references(b)) if i])


def get_prefab(key):
    """Самый большой рисунок на префабе: остальное лампочки и тени."""
    images = [i for i in map(opened, references(read(ASSETS[key]))) if i]
    return parts([max(images, key=lambda i: i.width * i.height)]) if images else None


def entries(field, values):
    lines = "".join(f"    - Key: {k}\n      Value: {{r: {c[0]:.3f}, g: {c[1]:.3f}, b: {c[2]:.3f}, a: 1}}\n" for k, c in values.items() if c)
    return f"  <{field}>k__BackingField:\n    _serializedList:\n{lines}"


def part_entries(field, values):
    lines = "".join(f"    - Key: {k}\n      Value:\n        Parts:\n" + "".join(f"        - {{r: {c[0]:.3f}, g: {c[1]:.3f}, b: {c[2]:.3f}, a: 1}}\n" for c in colors) for k, colors in values.items() if colors)
    return f"  <{field}>k__BackingField:\n    _serializedList:\n{lines}"


def pairs(text, start, end):
    block = text[text.index(f"  {start}"):text.index(f"  {end}")]
    return re.findall(r"- Key: (\d+)\n\s+Value: \{fileID: (-?\d+), guid: (\w+)", block)


def draw_edge():
    for name in EDGES:
        image = Image.new("RGBA", (32, WALLPAPER_HEIGHT))
        for i, color in enumerate(EDGE):
            for x in (28 + i,) * (name != "left") + (3 - i,) * (name != "right"):
                image.paste(rgb(color) + (255,), (x, 0, x + 1, WALLPAPER_HEIGHT))
        image.save(f"{WALLPAPERS}/wall_edge_{name}.png")
        image.crop((0, 0, 32, LINTEL_HEIGHT)).save(f"{WALLPAPERS}/wall_edge_{name}_lintel.png")
        wallpaper(f"wall_edge_{name}")


def reference(path):
    return f"{{fileID: 11400000, guid: {guid(path)}, type: 2}}"


def connect(field, value):
    line = f"  <{field}>k__BackingField:{value}\n"
    text = re.sub(rf"  <{field}>k__BackingField:.*\n(?:    .*\n)*", "", read(CONFIG))
    assert "  <MetalThreshold>k__BackingField:" in text
    open(CONFIG, "w", encoding="utf-8", newline="\n").write(text.replace("  <MetalThreshold>k__BackingField:", line + "  <MetalThreshold>k__BackingField:", 1))


if __name__ == "__main__":
    draw_edge()
    ASSETS = find_assets(("Assets/Sprites", "Assets/Prefabs", "Assets/Resources", "Assets/Configs"))
    config = read(CONFIG)
    floors = {k: get_floor(ASSETS[g]) for k, _, g in pairs(config, "<Floors>", "<InnerWall>") if g in ASSETS}
    walls = {}
    for name in sorted(os.listdir(f"{STYLES}/Wallpapers")):
        if name.endswith(".asset") and not name.startswith(("facade", "wall_edge")):
            path = f"{STYLES}/Wallpapers/{name}"
            walls[f"{{fileID: 11400000, guid: {guid(path)}, type: 2}}"] = get_wallpaper(path)
    furniture = {}
    for name in sorted(os.listdir(STYLES)):
        if name.endswith(".asset") and name != os.path.basename(TARGET):
            for _, file, key in pairs(read(f"{STYLES}/{name}"), "_furniture:", "_wallItems:"):
                image = opened((file, key))
                if image:
                    # Сверху на вешалке висят куртки, а с полом сливается стойка
                    if "clothes_hanger" in ASSETS[key]:
                        image = image.crop((0, image.height // 2, image.width, image.height))
                    furniture[f"{{fileID: {file}, guid: {key}, type: 3}}"] = parts([image])
    used = config[config.index("  <Prefabs>"):]
    plain = {k: get_prefab(g) for k, _, g in re.findall(r"    - Key: (\d+)\n      Value: \{fileID: (-?\d+), guid: (\w+)", used[:used.index("\n  <", 5)]) if g in ASSETS}
    head = re.search(r".*?m_EditorHideFlags: 0\n", read(f"{STYLES}/Floors/concrete.asset"), flags=re.S).group(0)
    text = f"{head}  m_Script: {{fileID: 11500000, guid: {guid(SCRIPT)}, type: 3}}\n  m_Name: RoomColors\n  m_EditorClassIdentifier: TakeRoot.City::LevelGeneration.RoomColors\n"
    text += entries("Floors", floors) + entries("Wallpapers", walls) + part_entries("Furniture", furniture) + part_entries("PlainFurniture", plain)
    open(TARGET, "w", encoding="utf-8", newline="\n").write(text)
    copy_meta(f"{STYLES}/Floors/concrete.asset", TARGET)
    connect("Colors", " " + reference(TARGET))
    connect("WallpaperEdges", "".join(f"\n    {n.capitalize()}: {reference(f'{STYLES}/Wallpapers/wall_edge_{n}.asset')}" for n in EDGES))
    print(len(floors), "полов,", len(walls), "обоев,", len(furniture), "и", len(plain), "рисунков мебели")
