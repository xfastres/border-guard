"""Catch orphaned \n/\r tokens before build. Not a C# compiler."""
import argparse
import os
from pathlib import Path

BAD = chr(92)
OUT = {'.git', '.melavonmen', '.godot', 'bin', 'obj', '__pycache__'}

def orphaned(text):
    found = []
    n = len(text)

    def prefix(i):
        # C# allows $"...", $@"...", @$"...", and $$"""...""" forms.
        j = i
        while j < n and text[j] in '$@':
            j += 1
        if j == n or text[j] not in "\"'":
            return None
        tag = text[i:j]
        quote = text[j]
        m = j + 1
        if quote == '"' and '@' not in tag:
            while m < n and text[m] == quote:
                m += 1
        width = m - j
        return j, quote, (width if width >= 3 else 1), '@' in tag, tag.count('$')

    def literal(i, quote, width, verbatim, dollars):
        j = i + width
        while j < n:
            ch = text[j]
            if width >= 3:
                if text.startswith(quote * width, j):
                    return j + width
                if dollars and text.startswith('{' * dollars, j):
                    j = code(j + dollars, dollars)
                    continue
            else:
                if ch == quote:
                    if verbatim and text.startswith(quote * 2, j):
                        j += 2
                        continue
                    return j + 1
                if ch == BAD and not verbatim:
                    j += 2
                    continue
                if dollars and ch == '{':
                    if text.startswith('{{', j):
                        j += 2
                    else:
                        j = code(j + 1, 1)
                    continue
                if ch in '\r\n' and not verbatim:
                    return j
            j += 1
        return n

    def code(i, closing=0):
        depths = {'{': 0, '(': 0, '[': 0}
        while i < n:
            ch = text[i]
            if text.startswith('//', i):
                p = text.find('\n', i + 2)
                i = n if p < 0 else p + 1
                continue
            if text.startswith('/*', i):
                p = text.find('*/', i + 2)
                i = n if p < 0 else p + 2
                continue
            if ch in "\"'$@":
                form = prefix(i)
                if form:
                    i = literal(*form)
                    continue
            if closing:
                if not any(depths.values()):
                    if text.startswith('}' * closing, i):
                        return i + closing
                    if ch == ':' and not text.startswith('::', i) and (i == 0 or text[i-1] != ':'):
                        # Format specifier of an interpolation is text.
                        j = text.find('}' * closing, i + 1)
                        return n if j < 0 else j + closing
                if ch in depths:
                    depths[ch] += 1
                elif ch in '})]':
                    key = {'}':'{', ')':'(', ']':'['}[ch]
                    depths[key] = max(0, depths[key] - 1)
            if ch == BAD and i+1 < n and text[i+1] in 'nr':
                offset = text.rfind('\n', 0, i)
                found.append((text.count('\n', 0, i)+1, i-offset, text[i:i+2]))
                i += 2
                continue
            i += 1
        return i
    code(0)
    return found

def files(root):
    for source, dirs, entries in os.walk(root):
        dirs[:] = sorted(d for d in dirs if d not in OUT)
        for name in sorted(entries):
            if name.endswith('.cs'):
                yield Path(source) / name

def verify(root, syntax_tree=False):
    sources = list(files(root))
    if not sources:
        raise ValueError(f'No C# source files in {root}')
    errors = []
    parser = None
    if syntax_tree:
        try:
            import tree_sitter
            import tree_sitter_c_sharp
        except ImportError as e:
            raise ValueError('Optional C# Tree-sitter grammar/runtime are not available') from e
        parser = tree_sitter.Parser(tree_sitter.Language(tree_sitter_c_sharp.language()))
    for f in sources:
        raw = f.read_bytes()
        for line, col, token in orphaned(raw.decode('utf-8-sig')):
            errors.append(f'{f.relative_to(root)}:{line}:{col}: literal {token} in C# code, replace it with the intended line break')
        if parser:
            tree = parser.parse(raw)
            todo = [tree.root_node]
            while todo:
                node = todo.pop()
                if node.is_error or node.is_missing:
                    line, col = node.start_point
                    errors.append(f'{f.relative_to(root)}:{line+1}:{col+1}: C# syntax tree {node.type}')
                elif node.has_error:
                    todo.extend(reversed(node.children))
    if errors:
        raise ValueError('\n'.join(errors))
    print(f'CSHARP SOURCE: {len(sources)} files, no orphaned newline escapes' +
          ('; C# syntax tree accepted' if parser else '') + ' (not a build)')
    return len(sources)

if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('root', type=Path, nargs='?', default=Path(__file__).resolve().parent)
    p.add_argument('--syntax-tree', action='store_true')
    a = p.parse_args()
    try:
        verify(a.root.resolve(), a.syntax_tree)
    except ValueError as e:
        p.exit(1, f'{e}\n')
