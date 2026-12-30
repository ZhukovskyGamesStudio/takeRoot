"""Ресурсы выживания: ткань, провод, плата, семена, уголь и артефакты. Размер и тона — с вещей художника из GameResources.
Запуск из корня: python Tools/ArtGeneration/resources.py [папка]"""
import sys
import guard  # не даёт писать поверх нарисованного
from pixels import Sheet, minus, oval, poly, save, with_shadow

OUT = "Assets/Sprites/Generated"


def cloth():
    """Отрез ткани, сложенный втрое: сверху лист, спереди круглые сгибы слоёв, угол верхнего слоя свесился."""
    s = Sheet()
    line, line_low = "5d4a42", "3b2b29"
    light, main, mid, low, deep = "d8ccba", "c4b5a2", "a89886", "8b7b6c", "6d5d53"
    red, red_low = "9c4a42", "74352f"
    top = s.fill(poly((5, 9), (7, 8), (15, 8), (22, 7), (27, 7), (28, 9), (29, 17), (4, 17), (4, 11)), main)
    s.fill(poly((5, 9), (15, 8), (12, 12), (9, 17), (4, 17)), light, top)
    s.fill(poly((25, 7), (28, 7), (30, 17), (26, 17)), mid, top)
    body = set(top)
    # Слои: у каждого свой край справа, слева сгиб круглый
    for y, right, tone in ((17, 29, main), (20, 27, mid), (23, 28, mid)):
        layer = {(x, y + k) for k in range(3) for x in range(3 if k == 1 else 4, right + 1)}
        for x, yy in layer:
            s.dot(x, yy, tone if yy == y + 1 else (light if tone == main else main) if yy == y else low)
        body |= layer
        s.row(y + 2, 5, right, deep if y < 23 else low)
    # Угол верхнего слоя свисает на торец
    corner = s.fill(poly((9, 15), (18, 15), (17, 19), (14, 22), (11, 19)), main)
    s.fill(poly((9, 15), (13, 15), (13, 20), (11, 19)), light, corner)
    s.fill(poly((15, 15), (18, 15), (17, 19), (14, 22), (14, 19)), mid, corner)
    s.dots(deep, (11, 20), (12, 21), (13, 22), (14, 22), (15, 21), (16, 20), (17, 19), (18, 18))
    # Тканая полоса ломается на каждом сгибе
    for y in range(7, 26):
        x = 22 + (y > 12) - (17 <= y < 20) + (y >= 23)
        for k in range(2):
            if (x + k, y) in body and y not in (19, 22, 25):
                s.dot(x + k, y, red if y < 18 or y in (20, 23) else red_low)
    s.edge(body, line, line_low)
    return s.image()


def wire():
    """Моток медного провода: лежит кольцом, перехвачен изолентой, конец отходит от наружного витка."""
    s = Sheet()
    line, low, mid, main, light, glint = "4a2014", "6e341d", "9a4d28", "c06c35", "dd9450", "f4c98a"
    ring = s.fill(minus(oval(15, 17, 12, 8), oval(15, 15.6, 6, 2.8)), main)
    # Витки идут по кольцу дугами, на ближней стенке темнее
    for x, y in ring:
        u, v = x + 0.5 - 15, y + 0.5 - 16.4
        inner = ((u / 6) ** 2 + ((v + 0.8) / 2.8) ** 2) ** 0.5
        outer = ((u / 12) ** 2 + ((v - 0.6) / 8) ** 2) ** 0.5
        k = (inner - 1) / max(0.01, (inner - 1) + (1 - outer) * 2.2)
        turn = int(max(0, min(0.99, k)) * 5)
        tones = (mid, light, mid, main, low) if v < 1 else (light, mid, main, low, mid)
        s.dot(x, y, tones[turn])
    ring |= s.fill(poly((8, 24), (14, 24), (14, 26), (8, 25)), low)
    s.edge(ring, line, line)
    s.dots(glint, (8, 11), (9, 11), (10, 10), (14, 21), (13, 21))
    # Изолента обхватывает жгут поперёк, от отверстия к наружному краю
    for path in ([(9, 16), (8, 17), (7, 18), (6, 20)], [(21, 17), (22, 18), (23, 20), (23, 21)]):
        for i in range(2):
            s.line([(x - i, y) for x, y in path], "33457e")
        s.line(path[:2], "5b7ac4")
    # Конец провода продолжает наружный виток
    tail = [(22, 11), (25, 12), (28, 11), (30, 8)]
    for dy in (-1, 1):
        s.line([(x, y + dy) for x, y in tail], line)
    s.line([(18, 10), *tail], light)
    s.dots(glint, (29, 9), (30, 8))
    s.dots(line, (31, 8), (30, 7), (31, 7))
    return s.image()


def microchip():
    """Плата с чёрной микросхемой: зелёный текстолит, ножки, золотые контакты по краю."""
    s = Sheet()
    line, low, main, light = "16302a", "245245", "33705a", "4d9272"
    board = s.fill(poly((5, 7), (27, 7), (27, 22), (5, 22)), main)
    s.row(7, 5, 26, light)
    s.col(5, 7, 21, light)
    side = s.fill(poly((5, 22), (27, 22), (27, 25), (5, 25)), low)
    s.edge(board | side, "1f4438", line)
    s.row(22, 5, 26, "1b3f35")
    # Контакты на торце платы
    for x in range(8, 24, 3):
        s.rect(x, 20, x + 1, 24, "c99a3c")
        s.rect(x, 20, x + 1, 20, "efd07a")
        s.rect(x, 24, x + 1, 24, "8a6426")
    # Микросхема с ножками
    for x in range(10, 21, 3):
        s.dots("b6bcc0", (x, 9), (x + 1, 9), (x, 17), (x + 1, 17))
        s.dots("7f878c", (x, 18), (x + 1, 18))
    s.rect(9, 10, 21, 16, "2b2a33")
    s.rect(9, 10, 21, 13, "474753")
    s.row(10, 9, 21, "63636f")
    s.row(16, 9, 21, "1b1a21")
    s.dots("1b1a21", (11, 12), (12, 12))
    # Дорожка доходит до контакта; конденсатор и сопротивление
    s.line([(22, 13), (24, 13), (24, 18), (24, 19)], light)
    s.rect(23, 10, 25, 12, "a9723b")
    s.row(10, 23, 25, "d9a45f")
    s.dots("b6bcc0", (7, 11), (7, 15))
    s.dots("a4413c", (7, 12), (7, 13), (7, 14))
    # Плату выломали: угол отколот, один контакт содран, ножка погнута
    s.dots(None, *[(x, y) for x, y in list(s.px) if x - y > 18])
    s.dots(light, *[(x, y) for x, y in list(s.px) if x - y == 17])
    s.dots(line, *[(x, y) for x, y in list(s.px) if x - y == 18])
    s.rect(14, 20, 15, 22, "8a6426")
    s.rect(14, 23, 15, 24, low)
    s.row(20, 20, 21, "c99a3c")
    s.dots(main, (16, 18), (17, 18), (5, 13), (5, 14), (5, 19))
    s.dots("7f878c", (17, 18))
    return s.image()


def seeds():
    """Бумажный пакетик с нарисованным подсолнухом, угол надорван, рядом выпавшие семечки."""
    s = Sheet()
    line, line_low = "6b5330", "46341d"
    light, main, mid, low = "eadcb4", "d6c394", "b8a273", "927c52"
    paper = s.fill(poly((9, 5), (24, 4), (25, 23), (24, 26), (9, 26), (8, 23)), main)
    s.fill(poly((9, 5), (13, 5), (11, 25), (8, 25)), light, paper)
    s.fill(poly((23, 5), (25, 5), (25, 26), (22, 26)), mid, paper)
    # Верхний клапан загнут, под ним тень
    s.fill(poly((9, 5), (24, 4), (24, 8), (9, 9)), light, paper)
    s.line([(9, 9), (16, 8), (24, 8)], low)
    s.row(25, 9, 24, low)
    # Угол оторван, видно тёмное нутро
    torn = {(x, y) for x, y in paper if x - y > 16}
    s.dots(None, *torn)
    paper -= torn
    s.dots(line_low, *[(x, y) for x, y in paper if x - y in (15, 16)])
    s.line([(24, 24), (21, 22), (20, 20)], mid)
    s.edge(paper, line, line_low)
    # Картинка: подсолнух с листом
    s.fill(oval(16.5, 14.5, 4.6, 4.4), "d9a12e")
    s.dots("f1c653", (14, 11), (15, 11), (13, 12), (14, 12), (13, 13), (16, 10), (17, 10))
    s.dots("a8741c", (19, 17), (18, 18), (17, 18), (20, 15), (20, 16))
    s.dots(main, (13, 10), (20, 11), (13, 17), (18, 10))
    s.fill(oval(16.5, 14.5, 2.2, 2.1), "4b2f1c")
    s.dots("75502f", (15, 13), (16, 13))
    s.col(16, 19, 23, "4f7a35")
    s.dots("4f7a35", (17, 21), (18, 20), (19, 20), (18, 21))
    s.dots("6f9c49", (15, 22), (14, 21), (13, 21))
    # Две семечки высыпались рядом, полоска вдоль каждой
    s.dots("2c2621", (27, 24), (28, 24), (28, 25), (27, 25), (28, 26), (29, 25), (29, 26))
    s.dots("d8cfbd", (28, 25))
    s.dots("2c2621", (26, 28), (27, 27), (27, 28), (25, 28), (25, 29), (26, 29), (28, 28))
    s.dots("d8cfbd", (26, 28))
    return s.image()


def coal():
    """Кучка угля: три угловатых куска, на сколах холодный блеск."""
    s = Sheet()
    line = "15141b"
    dark, mid, main, light, glint = "211f29", "2f2d3a", "423f4e", "605f70", "9395a6"

    def lump(shape, faces, spots):
        cells = s.fill(shape, main)
        for face, tone in faces:
            s.fill(face, tone, cells)
        s.edge(cells, line, line)
        s.dots(glint, *spots)

    lump(poly((10, 8), (16, 5), (22, 7), (23, 12), (20, 17), (11, 17), (8, 13)),
         [(poly((10, 8), (16, 5), (22, 7), (16, 10)), light), (poly((16, 10), (22, 7), (24, 13), (20, 17), (15, 17)), mid)],
         [(13, 7), (14, 7), (12, 8)])
    lump(poly((4, 19), (7, 15), (13, 15), (15, 20), (12, 25), (6, 25), (3, 22)),
         [(poly((4, 19), (7, 15), (13, 15), (9, 19)), light), (poly((9, 19), (13, 15), (16, 20), (12, 25), (8, 25)), mid),
          (poly((3, 22), (16, 22), (16, 26), (3, 26)), dark)],
         [(7, 17), (8, 16), (9, 16)])
    lump(poly((14, 18), (20, 12), (27, 15), (30, 21), (26, 26), (16, 26), (13, 22)),
         [(poly((15, 18), (20, 13), (27, 15), (21, 19)), light), (poly((21, 19), (27, 15), (29, 21), (26, 26), (20, 26)), mid),
          (poly((16, 24), (28, 23), (28, 27), (16, 27)), dark)],
         [(19, 15), (20, 15), (18, 16)])
    return s.image()


def ember():
    """Жар: обгорелый камень, в разломах светится нутро."""
    s = Sheet()
    line, low, mid, light, warm = "1f1416", "3a2527", "523436", "6f4a46", "7a3630"
    red, fire, hot = "b8371f", "f07a24", "ffd873"
    rock = s.fill(poly((9, 8), (15, 4), (22, 6), (27, 12), (28, 19), (24, 25), (16, 27), (8, 25), (4, 19), (5, 12)), mid)
    s.fill(poly((9, 8), (15, 4), (18, 6), (14, 11), (8, 12)), light, rock)
    s.fill(poly((20, 6), (24, 7), (25, 11), (21, 11)), light, rock)
    s.fill(poly((5, 16), (10, 18), (9, 22), (6, 22)), light, rock)
    s.fill(poly((24, 13), (28, 14), (28, 20), (24, 26), (20, 26), (22, 20)), low, rock)
    s.fill(poly((8, 23), (13, 24), (16, 28), (7, 27)), low, rock)
    s.edge(rock, line, line)
    # Разломы: один от края до края с изломом, от него короткие отростки; тёплый отсвет вокруг
    cracks = [poly((4, 13), (8, 13), (13, 16), (18, 13), (20, 14), (19, 18), (20, 22), (18, 27), (16, 27), (17, 22), (15, 19), (10, 17), (4, 15)),
              poly((18, 13), (21, 8), (22, 8), (21, 13), (20, 15)), poly((23, 17), (26, 15), (27, 16), (24, 19)),
              poly((8, 20), (11, 21), (12, 23), (9, 22)), poly((12, 7), (15, 7), (14, 9), (12, 9))]
    glow = set()
    for shape in cracks:
        glow |= s.cells(shape) & rock
    for x, y in glow:
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + a, y + b) in rock - glow:
                s.dot(x + a, y + b, warm)
    for p in glow:
        s.dot(*p, red)
    s.fill(poly((7, 13), (13, 17), (18, 14), (19, 14), (18, 18), (19, 22), (18, 24), (17, 21), (15, 18), (9, 16)), fire, glow)
    s.fill(poly((13, 16), (18, 14), (18, 17), (17.5, 19), (15, 18)), hot, glow)
    s.dots(fire, (20, 11), (20, 12), (24, 17), (25, 17), (10, 21), (13, 8))
    s.dots(hot, (24, 17))
    return s.image()


def jelly():
    """Стужа: студенистый ком, внутри расходятся ледяные трещины, макушка в инее."""
    s = Sheet()
    line, low, mid, main, light, frost = "123f4a", "1c5a68", "2b7a84", "439a9b", "7fcac2", "e6fff8"
    drop = s.fill(poly((9, 8), (13, 5), (18, 6), (21, 9), (24, 11), (25, 15), (28, 19), (28, 24), (22, 27), (9, 27), (4, 25), (3, 20), (6, 15), (7, 11)), main)
    s.fill(poly((22, 10), (25, 15), (29, 19), (28, 25), (22, 28), (17, 28), (22, 23), (21, 16)), mid, drop)
    s.fill(poly((3, 21), (8, 24), (18, 25), (28, 22), (28, 28), (4, 28)), mid, drop)
    s.fill(poly((3, 24), (10, 26), (20, 26), (28, 23), (28, 28), (4, 28)), low, drop)
    s.fill(poly((9, 17), (13, 16), (13, 20), (9, 21)), mid, drop)
    s.fill(poly((8, 10), (12, 7), (13, 9), (9, 15), (6, 19), (5, 17)), light, drop)
    s.edge(drop, line, line)
    # Ледяные трещины из одной точки, все разной длины
    for path in ([(18, 19), (16, 15), (17, 11)], [(18, 19), (22, 17), (24, 18)], [(18, 19), (13, 22)], [(16, 15), (13, 13)]):
        s.line(path, light)
    s.dots(frost, (18, 19), (17, 18), (17, 17), (19, 19))
    # Иней на макушке рваной кромкой
    s.dots(frost, (10, 7), (11, 7), (12, 6), (13, 5), (14, 5), (15, 6), (16, 6), (17, 6), (12, 7), (16, 7), (9, 9), (9, 8), (19, 8))
    return s.image()


def spark():
    """Сияние: обрывок обмотки, сросшийся в клубок, между витками бьёт разряд."""
    s = Sheet()
    line, low, mid, main, light = "4a3312", "77551c", "a97a24", "d5a637", "f3d873"
    blue, white = "7fc4ff", "eefaff"
    ball = s.fill(oval(16, 17, 10, 9), mid)
    for x, y in ball:
        u, v = x + 0.5 - 16, y + 0.5 - 17
        turn = int((u * 0.8 + v * 0.75 + 20) / 1.6 - (u * u) * 0.02) % 3
        tone = (low, main, mid)[turn]
        if u + v * 1.4 < -5 and turn == 1:
            tone = light
        if u + v * 1.4 > 7:
            tone = (line, mid, low)[turn]
        s.dot(x, y, tone)
    s.edge(ball, line, line)
    # Поперечный виток держит клубок, его конец торчит снизу
    for i in range(-9, 10):
        y = 17 + round(i * -0.35 + (i / 9) ** 2 * 1.5)
        for k, c in ((-1, line), (0, light if i < 2 else main), (1, mid), (2, line)):
            if (16 + i, y + k) in ball:
                s.dot(16 + i, y + k, c)
    s.line([(9, 24), (6, 26), (4, 26), (3, 25)], line)
    s.line([(9, 23), (6, 25), (4, 25)], main)
    solid = s.image()
    # Разряды разные: длинный с ветвью, короткий и дуга между витками
    s.dots(light, (21, 10), (20, 11), (22, 12), (8, 12), (9, 13), (22, 21), (15, 23))
    s.line([(21, 11), (24, 9), (23, 6), (27, 4)], white)
    s.line([(24, 9), (26, 9), (28, 10), (29, 10)], blue)
    s.dots(blue, (22, 11), (24, 6), (26, 4), (27, 4), (28, 3))
    s.line([(8, 12), (6, 9), (7, 7)], white)
    s.dots(blue, (7, 7), (7, 6), (7, 10))
    s.line([(14, 23), (17, 20), (19, 22), (22, 20)], white)
    s.dots(blue, (14, 24), (18, 20), (22, 21), (23, 20))
    return s.image(), solid


def ripple():
    """Покой: стеклянный шарик, внутри застыла закрученная лента."""
    s = Sheet()
    line, deep, low, mid, main, pale = "35234f", "4d3570", "6a4a95", "8061ae", "9d80c6", "cdb6ea"
    bead = s.fill(oval(16, 16.5, 10.2, 10.2), mid)
    s.fill(poly((5, 5), (22, 5), (18, 11), (11, 16), (5, 19)), main, bead)
    s.fill(poly((5, 22), (12, 23), (20, 20), (27, 13), (28, 28), (5, 28)), low, bead)
    s.fill(poly((10, 26), (20, 24), (26, 19), (24, 28), (10, 28)), deep, bead)
    s.edge(bead, line, line)
    # Лента изогнута буквой S и сходит на нет с обоих концов
    ribbon = [(8, 15, 1), (9, 14, 1), (10, 13, 2), (11, 13, 2), (12, 13, 3), (13, 14, 3), (14, 15, 3), (15, 16, 3), (16, 17, 3), (17, 18, 3), (18, 19, 2),
              (19, 19, 2), (20, 19, 2), (21, 19, 1), (22, 18, 1), (23, 17, 1)]
    for x, y, size in ribbon:
        s.col(x, y, y + size - 1, "b79bdc" if size > 1 else main)
        if size == 3:
            s.dot(x, y + 2, main)
    # Блик окна сверху и узкий отсвет снизу
    s.rect(15, 8, 17, 9, "f4ecff")
    s.dots(pale, (18, 8), (15, 10), (23, 23), (22, 24), (21, 25), (20, 25), (24, 22))
    # Скол на краю
    s.dots(None, (25, 10), (26, 11), (26, 10), (27, 11))
    s.dots(line, (25, 11), (24, 10), (25, 12))
    s.dots(pale, (24, 11), (24, 12))
    return s.image()


RESOURCES = dict(cloth=cloth, wire=wire, microchip=microchip, seeds=seeds, coal=coal)
ARTIFACTS = dict(artifact_ember=ember, artifact_jelly=jelly, artifact_spark=spark, artifact_ripple=ripple)

if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else OUT
    for folder, items in (("Loot/Resources", RESOURCES), ("Danger/Artifacts", ARTIFACTS)):
        for name, paint in items.items():
            im = paint()
            im, solid = im if isinstance(im, tuple) else (im, im)
            save(im, f"{root}/{folder}/{name}.png")
            save(with_shadow(im, solid), f"{root}/{folder}/{name}_shadow.png")
