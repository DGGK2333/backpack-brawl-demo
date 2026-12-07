#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
把 uGUI 的锚点样板代码换成 UIFactory 的扩展式摆位调用。

输入形如：
    rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
    rt.offsetMin = new Vector2(8f, 8f); rt.offsetMax = new Vector2(-8f, -8f);
输出：
    rt.FillIn(8f, 8f, 8f, 8f);

只在这类样板**完整命中**时才替换，命中不了就原样保留（因此可以放心全项目跑）。
支持：FillIn、TopStretch/BottomStretch（仅数值字面量）、At、RightAt、Mid。
"""
import io
import re
import sys
import os

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from compact import mask_line, unmask, GLOBAL  # noqa: E402

KEYS = ('anchorMin', 'anchorMax', 'pivot', 'anchoredPosition', 'offsetMin', 'offsetMax', 'sizeDelta')
ASSIGN = re.compile(r'^([\w\.]+)\.(' + '|'.join(KEYS) + r')\s*=\s*(.+)$')
BOTH = re.compile(r'^([\w\.]+)\.anchorMin\s*=\s*(?:[\w\.]+)\.anchorMax\s*=\s*(new Vector2\([^)]*\))$')
VEC_RE = re.compile(r'^new Vector2\(([^,]+),\s*(.+)\)$')
NUM = re.compile(r'^-?\d+(?:\.\d+)?f$')


def vec(v):
    m = VEC_RE.match(v.strip())
    return (m.group(1).strip(), m.group(2).strip()) if m else None


def neg(v):
    v = v.strip()
    if v.startswith('-'):
        return v[1:].strip()
    if NUM.match(v):
        return v.lstrip('-') if v.startswith('-') else '0f'
    return None


def fnum(v):
    return float(v.rstrip('f'))


def flush(buf):
    amin, amax = vec(buf.get('anchorMin', '')), vec(buf.get('anchorMax', ''))
    if amin is None or amax is None:
        return None
    piv = vec(buf.get('pivot', '')) or ('0f', '1f')

    if amin == ('0f', '0f') and amax == ('1f', '1f') and 'offsetMin' in buf and 'offsetMax' in buf:
        lo, hi = vec(buf['offsetMin']), vec(buf['offsetMax'])
        if lo and hi:
            t, r = neg(hi[1]), neg(hi[0])
            if t is not None and r is not None:
                return 'FillIn(%s, %s, %s, %s)' % (lo[0], t, r, lo[1])

    if amin == ('0f', '1f') and amax == ('1f', '1f') and 'offsetMin' in buf and 'offsetMax' in buf:
        lo, hi = vec(buf['offsetMin']), vec(buf['offsetMax'])
        if lo and hi:
            top, r = neg(hi[1]), neg(hi[0])
            if top is not None and r is not None and NUM.match(top) and NUM.match(lo[1]):
                h = fnum(top) - fnum(lo[1])
                if h > 0:
                    return 'TopStretch(%s, %s, %s, %sf)' % (lo[0], r, top, ('%g' % h))

    if amin == ('0f', '0f') and amax == ('1f', '0f') and 'offsetMin' in buf and 'offsetMax' in buf:
        lo, hi = vec(buf['offsetMin']), vec(buf['offsetMax'])
        if lo and hi:
            right, top2 = neg(hi[0]), neg(hi[1])
            if right is not None and top2 is not None and NUM.match(top2) and NUM.match(lo[1]):
                h = fnum(top2) - fnum(lo[1])
                if h > 0:
                    return 'BottomStretch(%s, %s, %s, %sf)' % (lo[0], right, lo[1], ('%g' % h))

    if amin == amax and 'sizeDelta' in buf and 'anchoredPosition' in buf:
        size, pos = vec(buf['sizeDelta']), vec(buf['anchoredPosition'])
        if size and pos:
            if amin == ('0f', '1f') and piv == ('0f', '1f'):
                y = neg(pos[1])
                if y is not None:
                    return 'At(%s, %s, %s, %s)' % (pos[0], y, size[0], size[1])
            if amin == ('1f', '1f') and piv == ('1f', '1f'):
                x, y = neg(pos[0]), neg(pos[1])
                if x is not None and y is not None:
                    return 'RightAt(%s, %s, %s, %s)' % (x, y, size[0], size[1])
            if amin == ('0.5f', '0.5f') and piv == ('0.5f', '0.5f'):
                return 'Mid(%s, %s, %s, %s)' % (size[0], size[1], pos[0], pos[1])
    return None


def process(src):
    del GLOBAL[:]
    lines = src.split('\n')
    masked = [mask_line(l) for l in lines]
    split, trailing = [], []
    for m in masked:
        indent = re.match(r'\s*', m).group(0)
        body = m[len(indent):]
        trailing.append(body.rstrip().endswith(';'))
        parts = [p for p in body.split(';') if p.strip()]
        split.append([indent, parts])

    repl = {}
    buf, refs, var = {}, [], None

    def commit():
        nonlocal buf, refs, var
        if var is not None and buf:
            expr = flush(buf)
            if expr:
                repl[refs[0]] = var + '.' + expr
                for k in refs[1:]:
                    repl[k] = None
        buf, refs, var = {}, [], None

    for li, (indent, parts) in enumerate(split):
        for si in range(len(parts)):
            st = parts[si].strip()
            both = BOTH.match(st)
            if both:
                if var is not None and both.group(1) != var:
                    commit()
                var = both.group(1)
                buf['anchorMin'] = buf['anchorMax'] = both.group(2)
                refs.append((li, si))
                continue
            m = ASSIGN.match(st)
            if not m:
                commit()
                continue
            v, key, val = m.group(1), m.group(2), m.group(3).strip()
            if var is not None and v != var:
                commit()
            var = v
            buf[key] = val
            refs.append((li, si))
    commit()

    out = []
    for li, (indent, parts) in enumerate(split):
        kept = []
        for si in range(len(parts)):
            if (li, si) in repl:
                e = repl[(li, si)]
                if e:
                    kept.append(e)
                continue
            kept.append(parts[si].strip())
        if not kept:
            continue
        tail = ';' if trailing[li] else ''
        out.append(indent + '; '.join(kept) + tail)
    return unmask('\n'.join(out))


def main():
    files = sys.argv[1:]
    tb = ta = 0
    for f in files:
        with io.open(f, encoding='utf-8') as fh:
            src = fh.read()
        before = len(src.split('\n'))
        new = process(src)
        after = len(new.split('\n'))
        with io.open(f, 'w', encoding='utf-8', newline='\n') as fh:
            fh.write(new)
        tb += before
        ta += after
        print('%-56s %5d -> %5d (%+d)' % (f, before, after, after - before))
    print('TOTAL %d -> %d (%+d)' % (tb, ta, ta - tb))


if __name__ == '__main__':
    main()
