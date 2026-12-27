"""Земля под деревом: узкая тень у самых корней и редкая пятнистая тень кроны. Запускать последним, после trees.py, pines.py,
old_trees.py и greens.py: python Tools/ArtGeneration/tree_ground.py [папка]

Сплошной тёмный овал под каждым стволом выглядел подставкой, в рядах и рощах овалы читались монетами."""
import glob
import os
import random
import sys
import numpy as np
from PIL import Image
from scipy import ndimage
import guard  # не даёт писать поверх нарисованного
from greens import CHALK, rgb

OUT = "Assets/Sprites/Generated/Yard"
CONTACT, SHADE = (0, 0, 0, 80), (0, 0, 0, 34)
WHITE = [f"tree_big_{i}" for i in (1, 3, 5, 7, 9, 11, 13, 15, 17)]
SMALL = WHITE[3:6]


def noise(rnd, width, height, wide, high):
    """Плавный шум: узлы через wide и high точек."""
    grid = np.array([[rnd.random() for _ in range(width // wide + 3)] for _ in range(height // high + 3)])
    x, y = np.arange(width) / wide, np.arange(height) / high
    i, j = x.astype(int), y.astype(int)
    a, b = (x - i)[None, :], (y - j)[:, None]
    return (grid[j][:, i] * (1 - a) + grid[j][:, i + 1] * a) * (1 - b) + (grid[j + 1][:, i] * (1 - a) + grid[j + 1][:, i + 1] * a) * b


def bare_root_tips(im, big):
    """Кистью белят ствол и верх корней, а сами корни у земли остаются в коре. Белые корни с тёмными кончиками похожи на лапу."""
    back = {rgb(white): rgb(wood) for wood, white in CHALK.items()}
    px, line = im.load(), rgb(CHALK["32261e"])
    white = [(x, y) for y in range(im.height) for x in range(im.width) if px[x, y][3] == 255 and px[x, y][:3] in back]
    top, low = min(y for _, y in white), max(y for _, y in white)
    row = [x for x, y in white if y == top + 10]
    middle = (min(row) + max(row)) / 2
    # Кисть неровная: редкие широкие уступы
    uneven = (0, 0, 0, 1, 1, 1, 1, 1, 1, 1, -1, -1, -1, -1, -1)
    if not big:
        tips = [(x, y) for x, y in white if y > low - 4 - 2 * ((x - middle) / 12) ** 2 + uneven[x % len(uneven)]]
    else:
        far, tips = low - 36, []
        near = [x for x, y in white if y >= far]
        for x, y in white:
            # Сверху по корню мазок заходит дальше, чем снизу
            slant = (y - far - 12) * 0.6 + 2 * uneven[y // 2 % len(uneven)]
            is_side = y >= far and (x < min(near) + 24 + slant or x > max(near) - 29 - slant)
            if is_side or abs(x - middle) < 16 and y > low - 21 + abs(x - middle) * 0.5 + 2 * uneven[x // 2 % len(uneven)]:
                tips.append((x, y))
        # Задние корешки видны за стволом до его контура
        for y in range(low - 60, low - 39):
            across = [x for x, b in white if b == y]
            for side in (1, -1):
                run = sorted(across, reverse=side < 0)
                inner = next((i for i in range(3, min(len(run), 26)) if abs(run[i] - run[i - 1]) > 1 or px[run[i], y][:3] == line and any(px[x, y][:3] != line for x in run[:i])), None)
                if inner is not None:
                    tips += [(x, y) for x in run[:inner]]
    for x, y in set(tips):
        px[x, y] = back[px[x, y][:3]] + (255,)


def clean(mask, crumb, hole):
    """Без крошек и дырок мельче заданного числа точек."""
    for wanted, least in ((True, crumb), (False, hole)):
        parts, count = ndimage.label(mask == wanted)
        sizes = np.bincount(parts.ravel())
        small = sizes < least
        small[0] = False
        mask = np.where(small[parts], not wanted, mask)
    return mask


def settle(im, seed):
    rnd, a = random.Random(seed), np.array(im)
    # Прежняя тень: полупрозрачный чёрный
    a[(a[:, :, 3] < 255) & (a[:, :, :3].sum(axis=2) == 0)] = 0
    solid = a[:, :, 3] == 255
    height, width = solid.shape
    low = max(np.nonzero(solid.any(axis=1))[0])
    root = solid.copy()
    root[:low - 26] = False
    foot = np.nonzero(root)[1]
    middle, reach = (foot.min() + foot.max()) / 2, (foot.max() - foot.min()) / 2
    crown = np.nonzero(solid.any(axis=0))[0]
    half = min((crown[-1] - crown[0]) * 0.4, middle - 3, width - middle - 3)
    ys, xs = np.mgrid[0:height, 0:width]
    base, rise = low - 8, half * 0.42
    down = min(rise, height - 3 - base)
    # Снизу тень короче: холст под деревом кончается
    ring = np.hypot((xs - middle) / half, np.where(ys > base, (ys - base) / down, (base - ys) / rise))
    crumbs = noise(rnd, width, height, 13, 6)
    shade = ring + (crumbs - 0.5) * 0.9 + (noise(rnd, width, height, 34, 16) - 0.5) * 0.7 < 0.8
    shade = clean(ndimage.binary_opening(shade & (ring < 1), np.ones((4, 7))) | solid, 900, 140) & (ring < 1)
    # У подошвы лежачий эллипс, у широких корней он держится ближе к ним
    wide = reach + 7
    contact = np.hypot((xs - middle - 1) / wide, (ys - (low + 5 - wide / 2)) / (wide / 2)) + (crumbs - 0.5) * 0.45 < 1
    if reach > 30:
        close = np.zeros_like(solid)
        for dy in range(-2, 6):
            for dx in range(-9, 12):
                far = np.hypot(dx / 10, dy / 5)
                if far <= 1:
                    close |= np.roll(root, (dy, dx), (0, 1)) & (crumbs > far - 0.35)
        contact &= close
    # Вплотную к подошве тень без просветов
    for dy in range(1, 4):
        contact |= np.roll(root, dy, 0)
    contact = clean(contact | solid, 20, 20) & (ys > low - wide)
    a[shade & ~solid] = SHADE
    a[contact & ~solid] = CONTACT
    return Image.fromarray(a)


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    names = [f for kind in ("tree_big_*", "tree_young", "birch_*", "pine_*") for f in glob.glob(os.path.join(out, kind + ".png"))]
    for path in names:
        name, im = os.path.splitext(os.path.basename(path))[0], Image.open(path).convert("RGBA")
        if name in WHITE:
            bare_root_tips(im, name not in SMALL)
        # У побелённого и простого тень одна
        seed = name if not name.startswith("tree_big_") else str(int(name[9:]) // 2)
        settle(im, seed).save(path)
