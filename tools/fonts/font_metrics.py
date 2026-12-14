#!/usr/bin/env python3
"""Ширины букв, кернинг и лигатуры шрифта для переноса строк как в браузере (Unity: Game/WebWrap.cs).

Unity округляет ширину каждой буквы до целой точки в размере, которым рисует надпись, и строки карт выходили на 1–2
точки шире, чем в веб-версии («Получить 8 защиты.» в окне улучшения делилась на две строки). WebWrap считает ширину
по точным данным шрифта так же, как Chrome:
- веб берёт Kurale и Neucha с Google Fonts частями по алфавитам (latin, latin-ext, cyrillic, cyrillic-ext; польские
  буквы Neucha — из своего neucha-ext.woff), и Chrome шейпит каждую часть отдельно: пара кернится, только если обе
  буквы из одной части (пара «т.» или «ę» с соседями не кернится). Части задаёт Subset() здесь и в WebWrap.cs;
- лигатуры (ff, fi… у Kurale) — одной шириной.
Проверено на названиях (Kurale, 460 на язык) и описаниях карт (Neucha, 226 на язык) ru, en, de, pl: ширина в Chrome
совпадает до 0,012 точки на шрифте 100. Нужны fontTools и uharfbuzz (pip install fonttools uharfbuzz).

  python3 tools/fonts/font_metrics.py unity/Assets/Fitil/Resources/Fonts/Neucha.ttf unity/Assets/Fitil/Resources/Data/neucha_metrics.txt
  python3 tools/fonts/font_metrics.py unity/Assets/Fitil/Resources/Fonts/Kurale.ttf unity/Assets/Fitil/Resources/Data/kurale_metrics.txt

Формат: «upm N»; «a код ширина»; «k код1 код2 поправка»; «l код1 код2 [код3] ширина»; «g код xMin xMax» — края
очертания буквы (по ним Unity ставит каждую букву туда, где её рисует Chrome; коды десятичные, размеры в единицах шрифта)."""
import sys
import itertools
import uharfbuzz as hb
from fontTools.ttLib import TTFont

CYR = set(range(0x400, 0x460)) | {0x490, 0x491, 0x4B0, 0x4B1, 0x301, 0x2116}
LAT = set(range(0, 0x100)) | {0x131, 0x152, 0x153, 0x2BB, 0x2BC, 0x2C6, 0x2DA, 0x2DC, 0x20AC, 0x2122, 0x2191, 0x2193, 0x2212, 0x2215} | set(range(0x2000, 0x2070))


def subset(c):
    """Часть шрифта на Google Fonts (unicode-range), к которой относится буква."""
    if c in CYR:
        return 1
    if 0x460 <= c <= 0x52F:
        return 2
    if c in LAT:
        return 0
    return 3


src, out = sys.argv[1], sys.argv[2]
f = TTFont(src)
cmap = f.getBestCmap()
upm = f['head'].unitsPerEm
face = hb.Face(hb.Blob.from_file_path(src))
font = hb.Font(face)
cps = [c for c in sorted(cmap) if c < 0x530 or 0x2000 <= c <= 0x2122]


def shape(s):
    b = hb.Buffer()
    b.add_str(s)
    b.direction = 'ltr'
    b.script = 'Cyrl' if any(subset(ord(x)) in (1, 2) for x in s) else 'Latn'
    hb.shape(font, b, {})
    return sum(p.x_advance for p in b.glyph_positions), len(b.glyph_infos)


adv = {c: shape(chr(c))[0] for c in cps}
lines = ['upm %d' % upm] + ['a %d %d' % (c, adv[c]) for c in cps]
gs = f.getGlyphSet()
from fontTools.pens.boundsPen import BoundsPen
for c in cps:
    bp = BoundsPen(gs)
    gs[cmap[c]].draw(bp)
    if bp.bounds:
        lines.append('g %d %d %d' % (c, round(bp.bounds[0]), round(bp.bounds[2])))
groups = {}
for c in cps:
    groups.setdefault(subset(c), []).append(c)
pairs = ligs = 0
for g in groups.values():
    for a, b in itertools.product(g, g):
        w, n = shape(chr(a) + chr(b))
        if n == 1:
            lines.append('l %d %d %d' % (a, b, w))
            ligs += 1
        elif w != adv[a] + adv[b]:
            lines.append('k %d %d %d' % (a, b, w - adv[a] - adv[b]))
            pairs += 1
# тройные лигатуры латиницы (ffi, ffl)
letters = [c for c in groups.get(0, []) if chr(c).isalpha()]
for a, b, c in itertools.product(letters, repeat=3):
    if (a, b) == (0x66, 0x66):
        w, n = shape(chr(a) + chr(b) + chr(c))
        if n == 1:
            lines.append('l %d %d %d %d' % (a, b, c, w))
            ligs += 1
with open(out, 'w', encoding='utf-8') as fh:
    fh.write('\n'.join(lines) + '\n')
print(out, len(cps), 'letters', pairs, 'pairs', ligs, 'ligatures')
