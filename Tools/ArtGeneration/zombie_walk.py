"""Ходьба людей города: шесть кадров из рисунков художника, сами рисунки только читаются.

Нога — стопка строк: бедро стоит на месте, колено и щиколотка уезжают вбок, строки между ними сдвигаются
на целые пиксели. Так каждый пиксель остаётся пикселем художника: без поворотов, растяжений и дыр.
Ноги у всех трёх рисунков одинаковые, берутся с того, где их ничего не закрывает.

python Tools/ArtGeneration/zombie_walk.py [лист.png] — кадры в Generated/Creatures и лист для осмотра."""
import guard
import os
import re
import sys
import uuid
from PIL import Image

SOURCE = os.path.join(guard.ROOT, "Assets/Sprites/Creatures/Zombie")
OUT = os.path.join(guard.ROOT, guard.GENERATED, "Creatures")
# Имя кадров, рисунок, сдвиг его ног относительно LEGS
KINDS = [("zombie_arms_walk", "zombie2 1", 0, 0), ("zombie_slouch_walk", "zombie3 1", 3, 0), ("zombie_broom_walk", "zombie1 1", 3, 3)]
LEGS = "zombie2 1"
PAD = 12
FRAMES = 6
OUTLINE = (0x1f, 0x1a, 0x23, 255)
TROUSERS = {(0x33, 0x38, 0x47), (0x2d, 0x2d, 0x3b), (0x2b, 0x2a, 0x3c), (0x5b, 0x73, 0x84), (0x55, 0x5c, 0x87)}

# Строки на рисунке LEGS: откуда нога едет, колено, щиколотка
HIP, KNEE, ANKLE = 56, 72, 84
# По кадрам: сдвиг колена, сдвиг щиколотки, подъём стопы, подъём пятки. Опорная стопа едет назад на 7 за кадр
NEAR = [(-10, -20, 0, 0), (-7, -13, 0, 0), (-3, -6, 0, 0), (0, 1, 0, 2), (-6, -8, 5, 2), (-11, -15, 3, 0)]
FAR = [(11, 17, 0, 2), (2, 5, 4, 2), (-3, 1, 3, 0), (-2, -4, 0, 0), (1, 3, 0, 0), (6, 10, 0, 0)]
# Какие строки пропадают, когда нога согнута или тело ниже
NEAR_BENDS, FAR_BENDS = [66, 81, 69, 64, 79], [66, 78, 69, 64, 71]
BODY_DROP = [1, 0, 0, 1, 0, 0]
ARM_SWING = [-2, -1, 1, 2, 1, -1]
HAND_SWING = [1, 1, 0, -1, -1, 0]
# Палку несут на весу: если качать низ, она гнётся в руке
STICK_LIFT = 2


def read(name):
    image = Image.open(os.path.join(SOURCE, name + ".png")).convert("RGBA")
    return {(x, y): image.getpixel((x, y)) for x in range(image.width) for y in range(image.height) if image.getpixel((x, y))[3]}, image.size


def split_legs(pixels):
    near, far = {}, {}
    for (x, y), c in pixels.items():
        if y < HIP or x <= 17 and y <= 65:
            continue
        is_far = x <= (35 if y == HIP else 34 if y < 76 else 36)
        (far if is_far else near)[x, y] = c
    return near, far


def pose(leg, bends, knee, ankle, lift, heel, drop):
    """Нога в кадре: строки едут вбок, лишние строки выпадают, стопа целая."""
    gone = set(bends[:lift + drop])
    last = max(y for _, y in leg)
    place, y_new = {}, last - lift
    for y in range(last, HIP - 1, -1):
        if y in gone:
            continue
        place[y] = y_new
        y_new -= 1
    foot = [x for x, y in leg if y > ANKLE]
    left, width = min(foot), max(foot) - min(foot)
    result = {}
    for (x, y), c in sorted(leg.items(), key=lambda p: p[0][1]):
        if y not in place:
            continue
        if y <= KNEE:
            dx = knee * (y - HIP) / (KNEE - HIP)
        else:
            dx = knee + (ankle - knee) * min(1, (y - KNEE) / (ANKLE - KNEE))
        up = round(heel * (x - left) / width) if y > ANKLE else 0
        result[x + round(dx), place[y] - up] = c
    # Сдвиг мог разорвать контур штанины
    for (x, y), c in list(result.items()):
        if c[:3] in TROUSERS and y > HIP + drop and any((x + i, y + j) not in result for i, j in ((1, 0), (-1, 0), (0, 1))):
            result[x, y] = OUTLINE
    return result


def lean(part, top, bottom, dx, lift=0):
    """Рука или палка: верх на месте, низ уехал."""
    gone = set(range(bottom - 4, bottom - 4 - lift * 5, -5))
    result = {}
    for (x, y), c in part.items():
        if y not in gone:
            up = sum(1 for g in gone if g < y)
            result[x + round(dx * (y - top) / (bottom - top)), y - up] = c
    return result


def split_body(pixels, legs, ox, oy, has_stick):
    """Всё, что не ноги: тело, висящая рука, ладонь или палка поверх ног."""
    body, arm, hand = {}, {}, {}
    for (x, y), c in pixels.items():
        lx, ly = x - ox, y - oy
        if ly < HIP:
            (arm if not has_stick and ly >= 46 and lx <= 20 else body)[x, y] = c
        elif lx <= 17 and ly <= (88 if has_stick else 65) and (lx, ly) not in legs:
            arm[x, y] = c
    for y in range(HIP, 66):
        row = [x for (x, yy), c in pixels.items() if yy == y + oy and x - ox > 17 and legs.get((x - ox, y)) != c]
        for x in range(min(row), max(row) + 1) if row else ():
            if (x, y + oy) in pixels:
                hand[x, y + oy] = pixels[x, y + oy]
    return body, arm, hand


def build(kind, source, ox, oy, near, far):
    pixels, (width, height) = read(source)
    has_stick = "broom" in kind
    body, arm, hand = split_body(pixels, {**far, **near}, ox, oy, has_stick)
    frames = []
    for i in range(FRAMES):
        drop = BODY_DROP[i]
        image = Image.new("RGBA", (width + PAD * 2, height))

        def put(part, dx, dy):
            for (x, y), c in part.items():
                if 0 <= y + dy < height:
                    image.putpixel((x + dx + PAD, y + dy), c)

        put(pose(far, FAR_BENDS, *FAR[i], drop), ox, oy)
        put(pose(near, NEAR_BENDS, *NEAR[i], drop), ox, oy)
        put(body, 0, drop)
        if has_stick:
            put(lean(arm, HIP + oy, max(y for _, y in arm), 0, STICK_LIFT), 0, drop)
        else:
            put(lean(arm, 46 + oy, 65 + oy, ARM_SWING[i]), 0, drop)
        if hand:
            put(lean(hand, HIP - 1 + oy, 64 + oy, HAND_SWING[i]), 0, drop)
        frames.append(image)
    return frames


def save(image, name, source):
    path = os.path.join(OUT, name + ".png")
    image.save(path)
    with open(os.path.join(SOURCE, source + ".png.meta"), encoding="utf-8") as f:
        meta = f.read()
    guid = uuid.uuid5(uuid.NAMESPACE_URL, "takeroot/" + name).hex
    meta = re.sub(r"(?m)^guid: .*", "guid: " + guid, meta)
    meta = re.sub(r"(?m)^(\s+width:) \d+", rf"\1 {image.width}", meta)
    meta = re.sub(r"(?m)^(\s+height:) \d+", rf"\1 {image.height}", meta)
    with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(meta)
    return guid


def main():
    os.makedirs(OUT, exist_ok=True)
    near, far = split_legs(read(LEGS)[0])
    sheet = []
    for kind, source, ox, oy in KINDS:
        frames = build(kind, source, ox, oy, near, far)
        for i, frame in enumerate(frames):
            print(kind, i, save(frame, f"{kind}_{i}", source))
        sheet.append(frames)
    if len(sys.argv) > 1:
        zoom = int(sys.argv[2]) if len(sys.argv) > 2 else 6
        w, h = max(f.width for r in sheet for f in r) + 2, max(f.height for r in sheet for f in r) + 4
        image = Image.new("RGBA", (w * FRAMES, h * len(sheet)), (120, 130, 120, 255))
        for j, row in enumerate(sheet):
            for i, frame in enumerate(row):
                image.paste(frame, (i * w, (j + 1) * h - 3 - frame.height), frame)
        image.resize((image.width * zoom, image.height * zoom), 0).save(sys.argv[1])


if __name__ == "__main__":
    main()
