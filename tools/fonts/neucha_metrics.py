#!/usr/bin/env python3
"""Ширины букв и кернинг Neucha для переноса строк как в браузере (Unity: Game/WebWrap.cs).

Unity округляет ширину каждой буквы до целой точки в размере, которым рисует надпись, и строка описания карты
выходит на 1–2 точки шире, чем в веб-версии: «Получить 8 защиты.» в окне улучшения делилась на две строки.
Здесь из шрифта берутся точные ширины (hmtx) и пары кернинга (таблица kern), а WebWrap считает по ним ширину
строки так же, как Chrome: пара кернится, только если обе буквы кириллица или обе не кириллица (Chrome режет
текст на части по письменности, и пара «т.» на стыке частей не кернится). Проверено на 880 описаниях карт
ru, en, de, pl: расхождение с шириной в браузере меньше 0,012 точки на шрифте 100.

  python3 tools/fonts/neucha_metrics.py unity/Assets/Fitil/Resources/Fonts/Neucha.ttf unity/Assets/Fitil/Resources/Data/neucha_metrics.txt

Формат: «upm N», затем строки «a код ширина» и «k код1 код2 поправка» (коды десятичные, ширины в единицах шрифта)."""
import sys
from fontTools.ttLib import TTFont

src, out = sys.argv[1], sys.argv[2]
f = TTFont(src)
cmap = f.getBestCmap()
hmtx = f['hmtx']
by_glyph = {}
for cp, g in cmap.items():
    by_glyph.setdefault(g, []).append(cp)
lines = ['upm %d' % f['head'].unitsPerEm]
for cp in sorted(cmap):
    lines.append('a %d %d' % (cp, hmtx[cmap[cp]][0]))
pairs = {}
if 'kern' in f:
    for t in f['kern'].kernTables:
        for (a, b), v in t.kernTable.items():
            for ca in by_glyph.get(a, []):
                for cb in by_glyph.get(b, []):
                    pairs[(ca, cb)] = v
for (a, b), v in sorted(pairs.items()):
    if v:
        lines.append('k %d %d %d' % (a, b, v))
with open(out, 'w', encoding='utf-8') as fh:
    fh.write('\n'.join(lines) + '\n')
print(out, len(cmap), 'letters', len(pairs), 'pairs')
