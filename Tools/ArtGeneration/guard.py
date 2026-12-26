"""Нарисованный арт неприкосновенен: скрипты пишут картинки только в Assets/Sprites/Generated.

Импорт этого модуля запрещает PIL сохранять поверх остальных файлов в Assets.
Проверка перед коммитом: python Tools/ArtGeneration/guard.py — падает, если тронут рисунок художника."""
import os
import subprocess
import sys
from PIL import Image

GENERATED = "Assets/Sprites/Generated"
ART = (".png", ".psd", ".psb", ".aseprite", ".ase", ".jpg", ".jpeg", ".tga", ".gif", ".bmp")
ROOT = os.path.realpath(os.path.join(os.path.dirname(__file__), "..", ".."))


def is_inside(path, folder):
    path, folder = (os.path.normcase(os.path.realpath(p)) for p in (path, folder))
    return path == folder or path.startswith(folder + os.sep)


def check_path(path):
    if is_inside(path, os.path.join(ROOT, "Assets")) and not is_inside(path, os.path.join(ROOT, GENERATED)):
        raise PermissionError(f"{path}: это место нарисованного арта, сгенерированное кладётся в {GENERATED}")


original_save = Image.Image.save


def guarded_save(self, fp, *args, **kwargs):
    if isinstance(fp, (str, os.PathLike)):
        check_path(fp)
    return original_save(self, fp, *args, **kwargs)


Image.Image.save = guarded_save


def touched():
    """Картинки вне Generated, которые отличаются от последнего коммита. Новые файлы тоже считаются."""
    out = subprocess.run(["git", "-c", "core.quotepath=off", "status", "--porcelain", "-uall", "--no-renames", "--", "Assets"],
                         cwd=ROOT, capture_output=True, text=True, encoding="utf-8", check=True).stdout
    paths = [line[3:].strip('"') for line in out.splitlines()]
    return [p for p in paths if p.removesuffix(".meta").lower().endswith(ART) and not p.startswith(GENERATED + "/")]


if __name__ == "__main__":
    found = touched()
    for p in found:
        print("нарисованный арт:", p)
    sys.exit(1 if found else 0)
