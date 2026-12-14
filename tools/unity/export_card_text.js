#!/usr/bin/env node
/* Описания карт для Unity.
   node tools/unity/export_card_text.js [OUT]   (по умолчанию unity/Assets/Fitil/Resources/Data)

   В веб-версии описание карты — функция desc(g, u, c) на каждом языке. Здесь каждая функция
   вызывается с «меченым» g: вместо чисел урона, защиты, Шипов, Поджога и Уязвимости она получает
   метки вида ⟦dmg:6⟧, и получается шаблон. C# (Fitil.Core.CardText) подставляет в метки числа
   с поправками боя и талисманов, как это делают g.dmgText и другие в game.js.
   Карты, текст которых зависит от хода боя (g.state, g.played, g.blockNow, g.lastCard, экземпляр c),
   получают шаблон вне боя и попадают в список dynamic: их боевой текст пишется на C# вручную.
   Пишет cardtext.<lang>.json: { id: { base, up, price?: [обычная, улучшенная], dynamic? } }. */
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const ROOT = path.resolve(__dirname, '..', '..');
const OUT = path.resolve(process.argv[2] || path.join(ROOT, 'unity', 'Assets', 'Fitil', 'Resources', 'Data'));
const FILES = ['js/i18n.js', 'js/lang/en.js', 'js/lang/uk.js', 'js/lang/es.js', 'js/lang/pt.js', 'js/lang/de.js', 'js/lang/fr.js', 'js/lang/it.js', 'js/lang/pl.js', 'js/lang/tr.js', 'js/lang/ja.js', 'js/lang/ko.js', 'js/lang/zh.js', 'js/data.js'];

function load(lang) {
  const store = { 'lastray.settings': JSON.stringify({ lang }) };
  const win = {
    localStorage: { getItem: (k) => (k in store ? store[k] : null), setItem() {}, removeItem() {} },
    navigator: { languages: [lang], language: lang }, location: { search: '' },
    document: { documentElement: {} }, URLSearchParams, console, Math,
  };
  win.window = win;
  const ctx = vm.createContext(win);
  for (const f of FILES) vm.runInContext(fs.readFileSync(path.join(ROOT, f), 'utf8'), ctx, { filename: f });
  return win;
}

// g вне боя, как apiStatic в game.js, но числа помечены
function marked(touched) {
  const mark = (kind) => (n, spent) => { touched.add(kind); return `⟦${kind}:${n}${spent ? ':spent' : ''}⟧`; };
  const g = {
    dmgText: mark('dmg'), blkText: mark('blk'), thornsText: mark('thorns'), burnText: mark('burn'),
    blkNum: (n) => { touched.add('blkNum'); return n; },
    thornsGain: (n) => { touched.add('thornsGain'); return n; },
    burnNum: (n) => { touched.add('burnNum'); return n; },
    vulnNum: (n) => { touched.add('vulnNum'); return n; },
  };
  for (const k of ['state', 'played', 'blockNow', 'lastCard', 'enemyDead']) {
    Object.defineProperty(g, k, { get() { touched.add(k); return k === 'state' || k === 'lastCard' ? null : 0; } });
  }
  return g;
}

function instProxy(id, up, touched) {
  return new Proxy({ id, up }, { get(t, k) { if (k !== 'id' && k !== 'up' && typeof k === 'string') touched.add(`c.${k}`); return t[k]; } });
}

// Боевой текст карт, зависящих от хода боя. Каждая величина боя (g.blockNow, g.played, g.state.enemy.burn, c.grow, …)
// получает метку-число S = 1 000 000; всё, что из неё посчитано (удвоение, сумма, произведение), остаётся числом не
// меньше 100 000. Такие числа в тексте становятся гнёздами ⟦@0⟧, ⟦dmg:@1⟧, …: C# (CardText.Slots) считает их
// значения теми же формулами, что и desc в data.js, а метки dmg/blk/thorns/burn дальше оформляются как обычно.
// В slots — сами числа-метки: по ним тест сверяет формулы C#.
const S = 1000000;
function combatMarked(opts) {
  const mark = (kind) => (n, spent) => `⟦${kind}:${n}${spent ? ':spent' : ''}⟧`;
  const big = { length: S };
  const state = {
    enemy: { burn: S }, flame: S, thorns: S, ginger: S, dog: S, paid: S, disc: big,
    hand: { filter: () => big },
  };
  return {
    state, played: S, blockNow: S, enemyDead: false, lastCard: opts.last ? '⟦last⟧' : null,
    dmgText: mark('dmg'), blkText: mark('blk'), thornsText: mark('thorns'), burnText: mark('burn'),
    blkNum: (n) => n, thornsGain: (n) => n, burnNum: (n) => n,
    vulnNum: (n) => n + (opts.pad ? 1 : 0),
    upCount: () => S,
  };
}
function combatInst(id, up) { return { id, up, grow: S, mult: S }; }
function slotted(text, slots) {
  return text.replace(/(⟦(?:[a-z]+:)?)(\d+)/g, (m, pre, num) => {
    const v = +num;
    if (v < S / 10) return m;
    slots.push(v);
    return `${pre === '⟦' ? '⟦' : pre}@${slots.length - 1}`;
  }).replace(/(^|[^\d⟦:@])(\d{6,})/g, (m, pre, num) => { slots.push(+num); return `${pre}⟦@${slots.length - 1}⟧`; });
}

const DYNAMIC = new Set(['state', 'played', 'blockNow', 'lastCard', 'enemyDead', 'blkNum', 'thornsGain', 'burnNum', 'vulnNum']);
const summary = {};
for (const lang of ['ru', 'en', 'uk', 'es', 'pt', 'de', 'fr', 'it', 'pl', 'tr', 'ja', 'ko', 'zh']) {
  const { CARDS } = load(lang).Data;
  const out = {};
  const dyn = [];
  for (const id of Object.keys(CARDS)) {
    const c = CARDS[id];
    const touched = new Set();
    const e = {
      base: c.desc(marked(touched), false, instProxy(id, false, touched)),
      up: c.desc(marked(touched), true, instProxy(id, true, touched)),
    };
    if (typeof c.price === 'function') e.price = [c.price(false), c.price(true)];
    const why = [...touched].filter((k) => DYNAMIC.has(k) || k.startsWith('c.'));
    if (why.length) {
      e.dynamic = why.sort(); dyn.push(id);
      const cs = [[], []];
      e.combat = [false, true].map((u, i) => slotted(c.desc(combatMarked({ last: true }), u, combatInst(id, u)), cs[i]));
      e.slots = cs;
      // Копирка без предыдущей карты хода, Штемпельная подушка (+1 Уязвимость): свои варианты текста
      if (e.combat[0].includes('⟦last⟧')) e.none = [false, true].map((u) => slotted(c.desc(combatMarked({}), u, combatInst(id, u)), []));
      if (why.includes('vulnNum')) e.pad = [false, true].map((u) => slotted(c.desc(combatMarked({ pad: true }), u, combatInst(id, u)), []));
    }
    out[id] = e;
  }
  fs.writeFileSync(path.join(OUT, `cardtext.${lang}.json`), JSON.stringify(out, null, 1));
  summary[lang] = { cards: Object.keys(out).length, dynamic: dyn.length };
}
console.log(JSON.stringify(summary));
