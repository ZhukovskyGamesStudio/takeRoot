"""Раскладывает кадры существ по настройкам Assets/Resources/Configs/Creatures/<Вид>.asset.

Кадр ищется по имени: <окрас>_<занятие>_<номер>.png. Дорисовали кадры или окрас — запусти ещё раз.
python Tools/ArtGeneration/creature_frames.py"""
import glob
import os
import re

ROOT = os.path.realpath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = f"{ROOT}/Assets/Sprites/Generated"
CONFIGS = f"{ROOT}/Assets/Resources/Configs/Creatures"

# Порядок как в перечислении CreatureAnim. Второе имя — так кадры названы у медведя
ANIMS = [("idle",), ("walk",), ("run",), ("eat", "sit"), ("sleep",), ("fly",), ("sniff",), ("roar",), ("strike", "swipe", "attack")]
WALK, RUN, IDLE, EAT, SLEEP, FLY, STRIKE = 1, 2, 0, 3, 4, 5, 8

# Окрасы: папка и начало имени. Шаг кадра: у ходьбы и бега в клетках пути, у остального в секундах
KINDS = {
    "Bear": ([("Danger/Bear", "bear")], {WALK: 0.25, RUN: 0.3125, SLEEP: 0.9}),
    "Pigeon": ([("Animals/Pigeon", "pigeon"), ("Animals/PigeonBrown", "pigeon_brown")], {WALK: 0.078, IDLE: 0.45, EAT: 0.26, FLY: 0.07}),
    "Cat": ([("Animals/Cat", "cat"), ("Animals/CatGinger", "cat_ginger")], {WALK: 0.05625, RUN: 0.28, IDLE: 0.45, EAT: 0.26, SLEEP: 0.8}),
    "Dog": ([("Animals/Dog", "dog")], {WALK: 0.0915, RUN: 0.5, IDLE: 0.6, SLEEP: 0.9}),
    "Moose": ([("Animals/Moose", "moose")], {WALK: 0.2075, RUN: 0.4875, IDLE: 0.6, SLEEP: 0.9, STRIKE: 0.25}),
}


def sprite(path):
    guid = re.search(r"guid: (\w+)", open(path + ".meta", encoding="utf-8").read())[1]
    return f"{{fileID: 21300000, guid: {guid}, type: 3}}"


def frames(folder, prefix, names):
    for name in names:
        files = glob.glob(f"{ART}/{folder}/{prefix}_{name}_*.png")
        if files:
            return sorted(files, key=lambda f: int(re.search(r"_(\d+)\.png$", f)[1]))
    return []


def coats(kind):
    folders, steps = KINDS[kind]
    lines = []
    for folder, prefix in folders:
        found = [(anim, frames(folder, prefix, names)) for anim, names in enumerate(ANIMS)]
        found = [(anim, files) for anim, files in found if files]
        if not found:
            continue
        lines.append("  - Animations:")
        for anim, files in found:
            lines += [f"    - Anim: {anim}", "      Frames:"] + [f"      - {sprite(f)}" for f in files] + [f"      FrameStep: {steps.get(anim, 0.35)}"]
    return ["  Coats:"] + lines if lines else ["  Coats: []"]


for kind in KINDS:
    path = f"{CONFIGS}/{kind}.asset"
    text = open(path, encoding="utf-8").read()
    block = "\n".join(coats(kind)) + "\n"
    text = re.sub(r"  Coats:.*", lambda _: block, text, flags=re.S) if "  Coats:" in text else text + block
    open(path, "w", encoding="utf-8", newline="\n").write(text)
    print(kind, block.count("Animations:"), "окр.,", block.count("guid:"), "кадров")
