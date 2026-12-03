#!/usr/bin/env python3
"""Собирает js/lang/<язык>.js из tools/i18n/parts*/*.txt (группы языков см. GROUPS).

Строка части: «номер строки en.js ¦ es ¦ pt ¦ de ¦ fr» (разделитель « ¦ »): значение на четырёх языках.
Ключи и строение файла берутся из js/lang/en.js (см. split.py)."""
import pathlib, subprocess, sys, tempfile
HERE = pathlib.Path(__file__).resolve().parent
# группы языков: папка с частями и столбцы в ней
GROUPS = [('parts', ['es', 'pt', 'de', 'fr']), ('parts_lat', ['it', 'pl', 'tr']), ('parts_cjk', ['ja', 'ko', 'zh'])]
tmp = pathlib.Path(tempfile.mkdtemp())
for folder, LANGS in GROUPS:
    files = sorted((HERE / folder).glob('*.txt'))
    if not files: continue
    cols = {l: [] for l in LANGS}
    seen = set()
    for f in files:
        for k, row in enumerate(f.read_text(encoding='utf-8').split('\n'), 1):
            if not row.strip(): continue
            p = row.split(' ¦ ')
            if len(p) != len(LANGS) + 1: sys.exit(f'{folder}/{f.name}:{k}: столбцов {len(p)}, нужно {len(LANGS) + 1}')
            if p[0] in seen: sys.exit(f'{folder}/{f.name}:{k}: строка {p[0]} уже была')
            seen.add(p[0])
            for l, v in zip(LANGS, p[1:]): cols[l].append(f'{int(p[0])}\t{v}')
    for l in LANGS:
        (tmp / f'{l}.tsv').write_text('\n'.join(cols[l]), encoding='utf-8')
        subprocess.run([sys.executable, str(HERE / 'split.py'), 'build', l, str(tmp / f'{l}.tsv')], check=True)
