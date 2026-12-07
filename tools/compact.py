#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
语义安全的 C# 行压缩器（只做排版层变换）。

变换清单：
  1. 删空行
  2. 多行 /// 文档注释压成单行 //
  3. 单独成行的 { 并到上一行（行尾有注释时插到注释前）
  4. 单语句 if/for/foreach/while/using/lock 体去大括号成一行
  5. } 与 else / catch / finally 合到一行
  6. { get { return X; } } -> => X
  7. 明显的续行（上一行以 , + = ( [ && || ? : => 结尾）合并成一行

字符串/字符/注释先整文件掩码成 \x01N\x02 全局 token，结构判断不会被内容干扰，
跨行拼接也不会串台。
用法: python compact.py <file> [...]  |  python compact.py --all
"""
import glob
import io
import re
import sys

MAXLEN = 150

ONE_LINE_HEAD = re.compile(r'^(\s*)(if|for|foreach|while|using|lock)\s*\((.*)\)\s*$')
CONT_END = re.compile(r'(,|\+|=(?!=)|\(|\[|&&|\|\||\?|:|\*\*|=>|\*|/|%|-|&|\||<|>)$')
CONT_START = re.compile(r'^(\+|\?|:|&&|\|\||\.)')
GETTER = re.compile(
    r'^(?P<ind>\s*)(?P<mods>(?:(?:public|private|protected|internal|static|override|virtual|new|sealed|readonly|async)\s+)*)'
    r'(?P<type>[\w<>\[\],\.\?]+)\s+(?P<name>\w+)\s*\{\s*get\s*\{\s*return\s+(?P<expr>[^;{}]+);\s*\}\s*\}$')

GLOBAL = []


def mask_line(line):
    """行内字符串/字符/行注释 -> 全局 token。"""
    out = []
    i = 0
    n = len(line)
    while i < n:
        c = line[i]
        if c == '/' and i + 1 < n and line[i + 1] == '/':
            GLOBAL.append(line[i:])
            out.append('\x01%d\x02' % (len(GLOBAL) - 1))
            break
        if c == '/' and i + 1 < n and line[i + 1] == '*':
            j = line.find('*/', i + 2)
            j = n if j < 0 else j + 2
            GLOBAL.append(line[i:j])
            out.append('\x01%d\x02' % (len(GLOBAL) - 1))
            i = j
            continue
        if c in '@$':
            j = i
            while j < n and line[j] in '@$':
                j += 1
            if j < n and line[j] == '"':
                start = i
                j += 1
                while j < n:
                    if line[j] == '"':
                        if j + 1 < n and line[j + 1] == '"':
                            j += 2
                            continue
                        j += 1
                        break
                    j += 1
                GLOBAL.append(line[start:j])
                out.append('\x01%d\x02' % (len(GLOBAL) - 1))
                i = j
                continue
        if c == '"':
            start = i
            j = i + 1
            while j < n:
                if line[j] == '\\':
                    j += 2
                    continue
                if line[j] == '"':
                    j += 1
                    break
                j += 1
            GLOBAL.append(line[start:j])
            out.append('\x01%d\x02' % (len(GLOBAL) - 1))
            i = j
            continue
        if c == "'":
            start = i
            j = i + 1
            while j < n:
                if line[j] == '\\':
                    j += 2
                    continue
                if line[j] == "'":
                    j += 1
                    break
                j += 1
            GLOBAL.append(line[start:j])
            out.append('\x01%d\x02' % (len(GLOBAL) - 1))
            i = j
            continue
        out.append(c)
        i += 1
    return ''.join(out)


def unmask(masked):
    def repl(m):
        idx = int(m.group(1))
        return GLOBAL[idx] if idx < len(GLOBAL) else m.group(0)
    return re.sub(r'\x01(\d+)\x02', repl, masked)


def unlen(masked):
    return len(unmask(masked))


def is_trailing_comment(masked):
    t = re.search(r'\x01(\d+)\x02$', masked)
    if not t:
        return None
    return GLOBAL[int(t.group(1))].startswith('//')


FIELD = re.compile(
    r'^(\s*)((?:public|private|protected|internal)\s+)?((?:(?:static|readonly|const)\s+)*)'
    r'(float|int|bool|double|string|Color|Vector2|Vector3|ItemRarity|ItemType|DamageRider|Lang|GameLanguage)\s+'
    r'(\w+)(\s*=(?![=>])\s*(.+))?;$')


def merge_fields(masked):
    """同修饰符、同类型、连续声明的字段合成一行：float a = 1f, b = 2f;"""
    out = []
    i = 0
    while i < len(masked):
        m = FIELD.match(masked[i])
        if not m:
            out.append(masked[i])
            i += 1
            continue
        indent = m.group(1)
        prefix = (m.group(2) or '') + (m.group(3) or '')
        type_ = m.group(4)
        pieces = [m.group(5) + (m.group(6) or '')]
        j = i + 1
        while j < len(masked):
            n = FIELD.match(masked[j])
            if not n:
                break
            if n.group(1) != indent:
                break
            if ((n.group(2) or '') + (n.group(3) or '')) != prefix or n.group(4) != type_:
                break
            cand = n.group(5) + (n.group(6) or '')
            joined = indent + prefix + type_ + ' ' + ', '.join(pieces + [cand]) + ';'
            if len(unmask(joined)) > MAXLEN:
                break
            pieces.append(cand)
            j += 1
        if len(pieces) > 1:
            out.append(indent + prefix + type_ + ' ' + ', '.join(pieces) + ';')
            i = j
        else:
            out.append(masked[i])
            i += 1
    return out



PACK_LIMIT = 150
NO_PACK_HEAD = re.compile(
    r'^(case\b|default:|else\b|#|\{|\}|using |namespace |class |struct |enum |interface |\[|///'
    r'|public |private |protected |internal |static |readonly |const |extern )')


def pack_statements(masked):
    """同一块内连续的短语句并成一行：a = 1; b = 2;（顺序与作用域完全不变）"""
    out = []
    i = 0
    while i < len(masked):
        cur = masked[i]
        indent = re.match(r'\s*', cur).group(0)
        body = cur.strip()
        plain = body.endswith(';') and not body.startswith('{') and not body.startswith('}')
        if plain and not NO_PACK_HEAD.match(body) and '\x01' not in cur:
            while i + 1 < len(masked):
                nxt = masked[i + 1]
                if re.match(r'\s*', nxt).group(0) != indent:
                    break
                nb = nxt.strip()
                if not nb.endswith(';') or nb.startswith('{') or nb.startswith('}') or NO_PACK_HEAD.match(nb):
                    break
                if '\x01' in nxt:
                    break
                joined = cur.rstrip() + ' ' + nb
                if len(unmask(joined)) > PACK_LIMIT:
                    break
                cur = joined
                i += 1
            out.append(cur)
        else:
            out.append(cur)
        i += 1
    return out


def process(src):
    del GLOBAL[:]
    lines = [l.rstrip() for l in src.split('\n') if l.strip()]

    # 1. 文档注释压缩（在原文上做，稍后统一掩码）
    out = []
    i = 0
    while i < len(lines):
        if lines[i].strip().startswith('///'):
            indent = re.match(r'\s*', lines[i]).group(0)
            parts = []
            while i < len(lines) and lines[i].strip().startswith('///'):
                t = lines[i].strip()[3:].strip()
                t = re.sub(r'</?(summary|returns|param|remarks|value)[^>]*>', '', t).strip()
                if t:
                    parts.append(t)
                i += 1
            text = re.sub(r'\s+', ' ', ' '.join(parts)).strip()
            if text:
                if len(indent) + 3 + len(text) > MAXLEN:
                    cut = text.find('。')
                    if 0 < cut < len(text) - 1:
                        out.append(indent + '// ' + text[:cut + 1])
                        out.append(indent + '// ' + text[cut + 1:].strip())
                    else:
                        out.append(indent + '// ' + text)
                else:
                    out.append(indent + '// ' + text)
            continue
        out.append(lines[i])
        i += 1
    lines = out

    masked = [mask_line(l) for l in lines]

    # 1b. 连续同类型字段合并声明
    masked = merge_fields(masked)

    # 2. 单独的 { 并到上一行
    keep = []
    for idx, m in enumerate(masked):
        if m.strip() == '{' and keep:
            prev_idx = keep[-1]
            prev_m = masked[prev_idx]
            cmt = is_trailing_comment(prev_m)
            if cmt is None:
                joined = prev_m.rstrip() + ' {'
            elif cmt:
                tail = re.search(r'\x01(\d+)\x02$', prev_m)
                joined = prev_m[:tail.start()].rstrip() + ' { ' + tail.group(0)
            else:
                keep.append(idx)
                continue
            if unlen(joined) <= MAXLEN:
                masked[prev_idx] = joined
                continue
        keep.append(idx)
    masked = [masked[k] for k in keep]

    # 3. 单语句体去大括号
    out = []
    i = 0
    while i < len(masked):
        head = ONE_LINE_HEAD.match(masked[i])
        if head and i + 3 < len(masked):
            b1, b2, b3 = masked[i + 1].strip(), masked[i + 2].strip(), masked[i + 3].strip()
            if b1 == '{' and b3 == '}' and b2.endswith(';') and '{' not in b2 and '}' not in b2:
                joined = '%s%s (%s) { %s }' % (head.group(1), head.group(2), head.group(3), b2)
                if unlen(joined) <= MAXLEN:
                    out.append(joined)
                    i += 4
                    continue
        out.append(masked[i])
        i += 1
    masked = out

    # 4. } else / catch / finally
    out = []
    i = 0
    while i < len(masked):
        if i + 1 < len(masked) and re.match(r'^(else|catch|finally)\b', masked[i + 1].strip()):
            joined = masked[i].rstrip() + ' ' + masked[i + 1].strip()
            if unlen(joined) <= MAXLEN:
                out.append(joined)
                i += 2
                continue
        out.append(masked[i])
        i += 1
    masked = out

    # 5. getter -> =>
    out = []
    for m in masked:
        g = GETTER.match(m)
        if g:
            joined = '%s%s%s %s => %s;' % (g.group('ind'), g.group('mods'), g.group('type'), g.group('name'),
                                           g.group('expr').strip())
            if unlen(joined) <= MAXLEN:
                out.append(joined)
                continue
        out.append(m)
    masked = out

    # 6. 续行合并
    out = []
    i = 0
    while i < len(masked):
        cur = masked[i]
        while i + 1 < len(masked):
            cs = cur.rstrip()
            ns = masked[i + 1].strip()
            if not ns or ns.startswith('#'):
                break
            if ns.startswith('\x01'):
                tok = re.match(r'\x01(\d+)\x02', ns)
                if tok and GLOBAL[int(tok.group(1))].startswith('//'):
                    break
            if ns[0] in '{}':
                break
            if re.match(r'^(else|catch|finally|case\b|default:|public|private|protected|internal|static|return|using|namespace|class|struct|enum|interface|\[)', ns):
                break
            if cs.endswith(';') or cs.endswith('{') or cs.endswith('}'):
                break
            if not (CONT_END.search(cs) or CONT_START.search(ns)):
                break
            joined = cs + ' ' + ns
            if unlen(joined) > MAXLEN:
                break
            cur = joined
            i += 1
        out.append(cur)
        i += 1

    masked = pack_statements(out)
    return '\n'.join(unmask(m) for m in masked) + '\n'


def main():
    args = sys.argv[1:]
    files = (sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True) +
                    glob.glob('Assets/Editor/**/*.cs', recursive=True))
             if (not args or args[0] == '--all') else args)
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
        print('%-56s %5d -> %5d  (%+d)' % (f, before, after, after - before))
    print('%-56s %5d -> %5d  (%+d)' % ('TOTAL', tb, ta, ta - tb))


if __name__ == '__main__':
    main()
