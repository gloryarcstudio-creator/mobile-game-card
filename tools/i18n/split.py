#!/usr/bin/env python3
"""Помощник переводчика: делит js/lang/en.js на «ключ» и «значение» построчно.

  split.py dump FROM TO        — печатает строки FROM..TO как «номер<TAB>ключ<TAB>значение» (ключ русский, значение английское)
  split.py build LANG PARTS... — собирает js/lang/LANG.js: значения берутся из файлов PARTS («номер<TAB>значение»),
                                 ключи и строение файла — из en.js. Строки без перевода остаются английскими и печатаются списком.
"""
import re, sys, pathlib
ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC = (ROOT / 'js/lang/en.js').read_text(encoding='utf-8').split('\n')
KV = re.compile(r"^(\s*(?:'(?:[^'\\]|\\.)*'|\"(?:[^\"\\]|\\.)*\"|[\w$]+):\s)(.*)$")

def parts(line):
    m = KV.match(line)
    if not m: return None
    v = m.group(2)
    if v.strip() in ('{', '[', '{}', '[]'): return None
    return m.group(1), v

def main():
    if sys.argv[1] == 'dump':
        a, b = int(sys.argv[2]), int(sys.argv[3])
        for i in range(a, min(b, len(SRC)) + 1):
            p = parts(SRC[i - 1])
            print(f'{i}\t{p[0].strip()}\t{p[1]}' if p else f'{i}\t#\t{SRC[i - 1].strip()}')
    elif sys.argv[1] == 'build':
        lang = sys.argv[2]
        tr = {}
        for f in sys.argv[3:]:
            for row in pathlib.Path(f).read_text(encoding='utf-8').split('\n'):
                if not row.strip(): continue
                n, v = row.split('\t', 1)
                tr[int(n)] = v
        out, missing = [], []
        for i, line in enumerate(SRC, 1):
            p = parts(line)
            if i in tr:
                out.append((p[0] if p else re.match(r'\s*', line).group(0)) + tr[i])
            else:
                if p and re.search(r"['`\"]", p[1]): missing.append(i)
                out.append(line)
        text = '\n'.join(out).replace("I18N.add('en'", f"I18N.add('{lang}'")
        (ROOT / f'js/lang/{lang}.js').write_text(text, encoding='utf-8')
        print(f'{lang}: переведено строк {len(tr)}, осталось английскими {len(missing)}')
        if missing: print('нет перевода:', ' '.join(map(str, missing[:60])))

main()
