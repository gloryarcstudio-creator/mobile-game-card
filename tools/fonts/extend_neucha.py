#!/usr/bin/env python3
"""Дорисовывает в Neucha буквы, которых нет в исходном шрифте: португальские ã õ, итальянские ì ò,
польские ą ć ę ł ń ś ź ż, турецкие ğ İ ş (строчные и прописные).

Шрифт Neucha (Jovanny Lemonad) распространяется по SIL OFL 1.1, лицензия разрешает изменения.
Буквы собираются из готовых частей шрифта: основа + знак. Новые знаки (дужка, хвостик, черта, точка)
рисуются здесь же в том же весе.

  python3 tools/fonts/extend_neucha.py SRC.ttf OUT.ttf [OUT.woff]

SRC — исходный Neucha.ttf из Google Fonts. Повторный запуск на уже дополненном файле ничего не меняет."""
import sys
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._g_l_y_f import Glyph, GlyphComponent
from fontTools.pens.ttGlyphPen import TTGlyphPen

src, out = sys.argv[1], sys.argv[2]
f = TTFont(src)
glyf, hmtx, cmap = f['glyf'], f['hmtx'], f.getBestCmap()
order = f.getGlyphOrder()


def box(name):
    g = glyf[name]
    g.recalcBounds(glyf)
    return g.xMin, g.yMin, g.xMax, g.yMax


def add(name, glyph, width, code=None):
    if name not in order: order.append(name)
    glyf[name] = glyph
    glyph.recalcBounds(glyf)
    hmtx[name] = (width, max(0, getattr(glyph, 'xMin', 0)))
    if code:
        for t in f['cmap'].tables:
            if t.isUnicode(): t.cmap[code] = name


def draw(name, contours):
    """contours: списки точек (x, y, на_кривой)."""
    pen = TTGlyphPen(None)
    for pts in contours:
        pen.moveTo(pts[0][:2])
        i = 1
        while i < len(pts):
            if pts[i][2]: pen.lineTo(pts[i][:2]); i += 1
            else: pen.qCurveTo(pts[i][:2], pts[(i + 1) % len(pts)][:2]); i += 2
        pen.closePath()
    add(name, pen.glyph(), 500)


def comp(name, code, base, parts):
    """parts: (знак, dx, dy) или (знак, dx, dy, (xx, xy, yx, yy))."""
    if code in cmap: return
    g = Glyph()
    g.numberOfContours = -1
    g.components = []
    for p in [(base, 0, 0)] + parts:
        c = GlyphComponent()
        c.glyphName, c.x, c.y = p[0], int(round(p[1])), int(round(p[2]))
        c.flags = 0x4 | 0x2  # ROUND_XY_TO_GRID | ARGS_ARE_XY_VALUES
        if len(p) > 3: c.transform = [[p[3][0], p[3][1]], [p[3][2], p[3][3]]]
        g.components.append(c)
    g.components[0].flags |= 0x200  # USE_MY_METRICS
    add(name, g, hmtx[base][0], code)


def above(base, mark, cap, dx=0):
    """Знак над буквой: по середине основы, у прописных выше."""
    bx0, _, bx1, by1 = box(base)
    mx0, my0, mx1, _ = box(mark)
    x = (bx0 + bx1) / 2 - (mx0 + mx1) / 2 + dx
    y = (by1 + 45 - my0) if cap else 0
    return (mark, x, y)


def stroke(p0, p1, p2, w, steps=10):
    """Штрих по дуге (квадратичная кривая p0-p1-p2) толщиной w: контур из отрезков."""
    pts = []
    for i in range(steps + 1):
        t = i / steps
        x = (1 - t) ** 2 * p0[0] + 2 * t * (1 - t) * p1[0] + t * t * p2[0]
        y = (1 - t) ** 2 * p0[1] + 2 * t * (1 - t) * p1[1] + t * t * p2[1]
        dx = 2 * (1 - t) * (p1[0] - p0[0]) + 2 * t * (p2[0] - p1[0])
        dy = 2 * (1 - t) * (p1[1] - p0[1]) + 2 * t * (p2[1] - p1[1])
        n = (dx * dx + dy * dy) ** 0.5 or 1
        pts.append((x, y, -dy / n * w / 2, dx / n * w / 2))
    side = [(round(x + ox), round(y + oy), 1) for x, y, ox, oy in pts] + [(round(x - ox), round(y - oy), 1) for x, y, ox, oy in reversed(pts)]
    area = sum(side[i][0] * side[(i + 1) % len(side)][1] - side[(i + 1) % len(side)][0] * side[i][1] for i in range(len(side)))
    return side if area < 0 else side[::-1]   # внешний контур TrueType идёт по часовой стрелке


# новые знаки в весе шрифта (штрих около 55 единиц)
if 'breve' not in order: draw('breve', [stroke((150, 735), (250, 545), (350, 735), 52)])
if 'dotaccent' not in order: draw('dotaccent', [stroke((250, 600), (251, 650), (250, 700), 96, 2)])
if 'ogonek' not in order: draw('ogonek', [stroke((300, 30), (170, -100), (340, -150), 52)])
if 'cedilla' not in order: draw('cedilla', [stroke((240, 20), (360, -90), (180, -175), 52)])
if 'strokebar' not in order: draw('strokebar', [stroke((0, 30), (106, 85), (212, 140), 56, 2)])

LOW = [('atilde', 0xE3, 'a', 'tilde'), ('otilde', 0xF5, 'o', 'tilde'), ('igrave', 0xEC, 'dotlessi', 'grave'), ('ograve', 0xF2, 'o', 'grave'),
       ('cacute', 0x107, 'c', 'acute'), ('nacute', 0x144, 'n', 'acute'), ('sacute', 0x15B, 's', 'acute'), ('zacute', 0x17A, 'z', 'acute'),
       ('zdotaccent', 0x17C, 'z', 'dotaccent'), ('gbreve', 0x11F, 'g', 'breve')]
CAP = [('Atilde', 0xC3, 'A', 'tilde'), ('Otilde', 0xD5, 'O', 'tilde'), ('Igrave', 0xCC, 'I', 'grave'), ('Ograve', 0xD2, 'O', 'grave'),
       ('Cacute', 0x106, 'C', 'acute'), ('Nacute', 0x143, 'N', 'acute'), ('Sacute', 0x15A, 'S', 'acute'), ('Zacute', 0x179, 'Z', 'acute'),
       ('Zdotaccent', 0x17B, 'Z', 'dotaccent'), ('Gbreve', 0x11E, 'G', 'breve'), ('Idotaccent', 0x130, 'I', 'dotaccent')]
for name, code, base, mark in LOW: comp(name, code, base, [above(base, mark, False)])
for name, code, base, mark in CAP: comp(name, code, base, [above(base, mark, True)])


def below(base, mark, at_right):
    bx0, _, bx1, _ = box(base)
    mx0, _, mx1, _ = box(mark)
    x = (bx1 - 70 - mx1) if at_right else (bx0 + bx1) / 2 - (mx0 + mx1) / 2
    return (mark, x, 0)


for name, code, base in [('aogonek', 0x105, 'a'), ('eogonek', 0x119, 'e'), ('Aogonek', 0x104, 'A'), ('Eogonek', 0x118, 'E')]:
    comp(name, code, base, [below(base, 'ogonek', True)])
for name, code, base in [('scedilla', 0x15F, 's'), ('Scedilla', 0x15E, 'S')]:
    comp(name, code, base, [below(base, 'cedilla', False)])
# ł Ł: косая черта через стойку
lx0, _, lx1, _ = box('l')
comp('lslash', 0x142, 'l', [('strokebar', (lx0 + lx1) / 2 - 106, 270)])
Lx0, _, _, _ = box('L')
comp('Lslash', 0x141, 'L', [('strokebar', Lx0 + 30 - 106, 300)])
# у ł черта шире стойки: буква получает поля, чтобы соседние не слипались
w, _ = hmtx['l']
c = glyf['lslash'].components
c[0].flags &= ~0x200
c[0].x, c[1].x = 55, c[1].x + 55
hmtx['lslash'] = (w + 110, 41)

f.setGlyphOrder(order)
f['maxp'].numGlyphs = len(order)
for t in ('hdmx', 'LTSH', 'VDMX'):   # таблицы с размерами под старый набор букв
    if t in f: del f[t]
f.save(out)
if len(sys.argv) > 3:
    f.flavor = 'woff'
    f.save(sys.argv[3])
print('букв в шрифте:', len(f.getBestCmap()))
