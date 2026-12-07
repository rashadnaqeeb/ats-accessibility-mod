"""Finds string-table keys in C# source. A small tokenizer plus the call shapes the mod uses, not a compiler.

Call shapes:
  Loc.T(key), Loc.T(key, vars), Loc.T(table, key), Loc.T(table, key, vars)
  Message.Localized(table, key), Message.Localized(table, key, vars)
  LocalizationManager.Get(table, key), LocalizationManager.GetOrDefault(table, key, fallback)
A key may be a literal, a const, a ?: or ?? or switch of literals, or text joined or interpolated with
a value, which becomes a pattern: "race." + id matches every key starting with "race.".

Keys also reach those calls through the mod's own methods. Literals are followed into a parameter that
the method hands straight to one of the calls above, and into any parameter, field or property whose
name says it holds a key, such as labelKey, LocalizationKey or _uiKey (KEY_NAME below).
"""
import re
from pathlib import Path

# A pattern is a tuple of text pieces; None stands for a value only known at run time.
STRING_START = re.compile(r'(\$*)(@?)(\$?)("+)')
WORD = re.compile(r"@?[^\W\d]\w*|\d[\w.]*")
OPERATORS = ("??=", "=>", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "??", "?.", "::")
SIMPLE_ESCAPES = {"n": "\n", "t": "\t", "r": "\r", "0": "\0", "a": "\a", "b": "\b", "f": "\f", "v": "\v"}
OPEN, CLOSE = "([{", ")]}"
KEY_NAME = re.compile(r"_?\w*(loc|localization|label|name|title|text|help|desc|description|ui|speak|message|hint)key", re.I)
CALL_CLASSES = {"Loc": ("T",), "Message": ("Localized",), "LocalizationManager": ("Get", "GetOrDefault")}


class Token:
    __slots__ = ("kind", "value", "line")

    def __init__(self, kind, value, line):
        self.kind, self.value, self.line = kind, value, line

    def is_op(self, value):
        return self.kind == "op" and self.value == value


class Call:
    def __init__(self, path, line, table, patterns, names, text, key=()):
        self.path, self.line = path, line
        self.table = table        # None: not given or not known
        self.patterns = patterns  # empty: not known until run time
        self.names = names        # variable names passed; None: not known
        self.text = text
        self.key = key            # the tokens of the key argument


class Source:
    def __init__(self):
        self.calls = []
        self.literals = {}   # text -> first (path, line)
        self.patterns = set()  # joined text anywhere in the code
        self.declared = []   # (pattern, path, line) from "// loc-used:" comments


def unescape(text):
    def one(m):
        if m.group(1):
            return chr(int(m.group(1)[1:], 16))
        return SIMPLE_ESCAPES.get(m.group(2), m.group(2))
    return re.sub(r"\\(?:(u[0-9a-fA-F]{4}|x[0-9a-fA-F]{1,4})|(.))", one, text, flags=re.S)


class Lexer:
    def __init__(self, text):
        self.text = text
        self.comments = []
        self.holes = []  # token lists found inside interpolated strings

    def run(self, pos=0, line=1, in_hole=False):
        """Tokens from pos. In a hole, stops at the } or format colon that ends it; returns (tokens, pos, line)."""
        text, tokens, depth = self.text, [], 0
        fresh = not in_hole  # only white space so far on this line
        while pos < len(text):
            c = text[pos]
            if c == "\n":
                line, pos, fresh = line + 1, pos + 1, not in_hole
                continue
            if c.isspace():
                pos += 1
                continue
            if c == "#" and fresh:  # preprocessor line
                end = text.find("\n", pos)
                pos = len(text) if end < 0 else end
                continue
            fresh = False
            if text.startswith("//", pos):
                end = text.find("\n", pos)
                end = len(text) if end < 0 else end
                self.comments.append((text[pos + 2:end].strip(), line))
                pos = end
                continue
            if text.startswith("/*", pos):
                end = text.find("*/", pos + 2)
                end = len(text) if end < 0 else end + 2
                line += text.count("\n", pos, end)
                pos = end
                continue
            if c == "'":
                end = pos + 1
                while end < len(text) and text[end] not in "'\n":
                    end += 2 if text[end] == "\\" else 1
                tokens.append(Token("other", text[pos:end + 1], line))
                pos = end + 1
                continue
            if c in '"$@':
                m = STRING_START.match(text, pos)
                if m:
                    pieces, pos, end_line = self.string(m, line)
                    tokens.append(Token("str", pieces, line))
                    line = end_line
                    continue
            m = WORD.match(text, pos)
            if m:
                tokens.append(Token("word", m.group(), line))
                pos = m.end()
                continue
            if in_hole and depth == 0 and c in "}:" and not text.startswith("::", pos):
                break
            op = next((o for o in OPERATORS if text.startswith(o, pos)), c)
            if op == "?." and text[pos + 2:pos + 3].isdigit():
                op = "?"
            depth += (op in OPEN) - (op in CLOSE)
            tokens.append(Token("op", op, line))
            pos += len(op)
        return tokens, pos, line

    def string(self, m, line):
        """Reads the string whose opening quotes matched. Returns (pieces, position after it, line)."""
        text = self.text
        dollars = len(m.group(1)) + len(m.group(3))
        verbatim, quotes = bool(m.group(2)), len(m.group(4))
        raw = not verbatim and quotes >= 3
        if not raw:
            quotes = 1
        pos = m.start(4) + quotes
        braces = dollars if raw else 1
        pieces, run = [], []

        def flush():
            part = "".join(run)
            run.clear()
            if part:
                pieces.append(part if raw or verbatim else unescape(part))

        while pos < len(text):
            c = text[pos]
            if c == "\n" and not raw and not verbatim:
                break  # unterminated: give up at the end of the line
            if c == '"':
                count = len(re.compile('"+').match(text, pos).group())
                if verbatim and count >= 2:
                    run.append('"')
                    pos += 2
                    continue
                if count >= quotes:
                    pos += count if raw else 1
                    break
                run.append('"' * count)
                pos += count
                continue
            if c == "\\" and not raw and not verbatim:
                run.append(text[pos:pos + 2])
                pos += 2
                continue
            if dollars and c in "{}":
                count = len(re.compile(re.escape(c) + "+").match(text, pos).group())
                if c == "{" and (count >= braces if raw else count % 2):
                    run.append(c * (count - braces if raw else count // 2))
                    flush()
                    pieces.append(None)
                    hole, pos, line = self.run(pos + count, line, in_hole=True)
                    self.holes.append(hole)
                    end = text.find("}", pos)  # skips a format such as :F2
                    pos = len(text) if end < 0 else end + braces
                    continue
                run.append(c * (count if raw else max(1, count // 2)))
                pos += count
                continue
            line += c == "\n"
            run.append(c)
            pos += 1
        flush()
        return tuple(pieces), pos, line


def split(tokens, separators):
    """Splits at top-level operators."""
    parts, depth = [[]], 0
    for t in tokens:
        if t.kind == "op":
            if t.value in OPEN:
                depth += 1
            elif t.value in CLOSE:
                depth -= 1
            elif depth == 0 and t.value in separators:
                parts.append([])
                continue
        parts[-1].append(t)
    return parts


def closing(tokens, start):
    """Index of the bracket that closes the one at start."""
    depth = 0
    for i in range(start, len(tokens)):
        if tokens[i].kind == "op":
            depth += (tokens[i].value in OPEN) - (tokens[i].value in CLOSE)
            if depth == 0:
                return i
    return len(tokens)


def is_plain(pattern):
    return None not in pattern


def joined(pieces):
    """Merges neighbouring text pieces."""
    result = []
    for p in pieces:
        if p is not None and result and result[-1] is not None:
            result[-1] += p
        elif not (p is None and result and result[-1] is None):
            result.append(p)
    return tuple(result)


def segments(pattern):
    """Settings take a path of label keys joined by slashes, "/element.button/announcements": one pattern per key."""
    parts = [[]]
    for piece in pattern:
        if piece is None:
            parts[-1].append(None)
            continue
        first, *rest = piece.split("/")
        parts[-1].append(first)
        parts += [[r] for r in rest]
    parts = [joined(p for p in part if p != "") for part in parts]
    return [p for p in parts if any(p)]


def patterns_of(tokens, consts):
    """Every pattern the expression can produce, as far as the source shows."""
    if not tokens:
        return []
    if tokens[0].is_op("(") and closing(tokens, 0) == len(tokens) - 1:
        return patterns_of(tokens[1:-1], consts)
    depth = 0
    for i, t in enumerate(tokens):  # condition ? then : else
        if t.kind != "op":
            if depth == 0 and t.kind == "word" and t.value == "switch" and i + 1 < len(tokens):
                found = []
                for arm in split(tokens[i + 2:closing(tokens, i + 1)], ","):
                    sides = split(arm, ("=>",))
                    if len(sides) == 2:
                        found += patterns_of(sides[1], consts)
                return found
            continue
        depth += (t.value in OPEN) - (t.value in CLOSE)
        if depth == 0 and t.value == "?":
            level, inner = 0, 0
            for j in range(i + 1, len(tokens)):
                u = tokens[j]
                if u.kind != "op":
                    continue
                inner += (u.value in OPEN) - (u.value in CLOSE)
                if inner:
                    continue
                if u.value == "?":
                    level += 1
                elif u.value == ":":
                    if level == 0:
                        return patterns_of(tokens[i + 1:j], consts) + patterns_of(tokens[j + 1:], consts)
                    level -= 1
            return []
    choices = split(tokens, ("??",))
    if len(choices) > 1:
        return [p for c in choices for p in patterns_of(c, consts)]
    operands = split(tokens, "+")
    if len(operands) > 1:
        pieces = []
        for operand in operands:
            options = patterns_of(operand, consts)
            pieces += options[0] if len(options) == 1 else (None,)
        return [joined(pieces)] if any(pieces) else []
    if len(tokens) == 1 and tokens[0].kind == "str":
        return [joined(tokens[0].value) or ("",)]
    if tokens[-1].kind == "word" and all(t.kind == "word" or t.is_op(".") for t in tokens):
        name = tokens[-1].value if len(tokens) == 1 else "." + tokens[-1].value
        if name in consts:
            return [(consts[name],)]
    return []


def names_passed(tokens):
    """The variable names in "new { name, count = 3, unit.Title }", or None when it is something else."""
    if len(tokens) < 3 or tokens[0].value != "new" or not tokens[1].is_op("{"):
        return None
    names = set()
    for part in split(tokens[2:closing(tokens, 1)], ","):
        if len(part) > 1 and part[0].kind == "word" and part[1].is_op("="):
            names.add(part[0].value.lstrip("@"))
        elif part and part[-1].kind == "word":
            names.add(part[-1].value.lstrip("@"))
    return names


def strip_label(argument):
    """Drops the "key:" of a named argument."""
    if len(argument) > 2 and argument[0].kind == "word" and argument[1].is_op(":"):
        return argument[2:]
    return argument


def find_calls(tokens, path, consts, table_names):
    for i in range(len(tokens) - 3):
        owner, dot, method, bracket = tokens[i:i + 4]
        if owner.kind != "word" or not dot.is_op(".") or not bracket.is_op("("):
            continue
        if method.value not in CALL_CLASSES.get(owner.value, ()):
            continue
        end = closing(tokens, i + 3)
        arguments = [strip_label(a) for a in split(tokens[i + 4:end], ",") if a]
        if not arguments:
            continue
        first = patterns_of(arguments[0], consts)
        table, key, extra = None, arguments[0], arguments[1:]
        if owner.value != "Loc" or len(arguments) >= 3 or (
                len(arguments) == 2 and arguments[1][0].value != "new" and len(first) == 1
                and first[0][0] in table_names and patterns_of(arguments[1], consts)):
            if len(arguments) < 2:
                continue
            key, extra = arguments[1], arguments[2:]
            if len(first) == 1 and is_plain(first[0]):
                table = first[0][0]
        if owner.value == "LocalizationManager":
            names = None  # returns the raw template, the caller fills it
        else:
            names = names_passed(extra[0]) if extra else set()
        text = f"{owner.value}.{method.value}"
        yield Call(path, owner.line, table, patterns_of(key, consts), names, text, key)


def declarations(tokens):
    """(name, parameters, body tokens) of each method, constructor and local function.
    A parameter is (name, is it a string)."""
    for i in range(1, len(tokens) - 2):
        name = tokens[i]
        if name.kind != "word" or not tokens[i + 1].is_op("("):
            continue
        if tokens[i - 1].is_op(".") or tokens[i - 1].value in ("new", "return", "await"):
            continue
        end = closing(tokens, i + 1)
        parameters = []
        for part in split(tokens[i + 2:end], ","):
            part = split(part, "=")[0]
            if len(part) < 2 or part[-1].kind != "word":
                break
            parameters.append((part[-1].value, part[-2].value == "string"))
        else:
            start = end + 1
            while start < len(tokens) and not (tokens[start].kind == "op" and tokens[start].value in ("{", "=>", ";")):
                # Past ": base(...)" or "where T : X". Anything else is not a declaration.
                if start == end + 1 and not (tokens[start].is_op(":") or tokens[start].value == "where"):
                    start = len(tokens)
                    break
                start = closing(tokens, start) + 1 if tokens[start].is_op("(") else start + 1
            if start >= len(tokens) or not parameters:
                continue
            if tokens[start].is_op("{"):
                body = tokens[start:closing(tokens, start)]
            elif tokens[start].is_op("=>"):
                body = split(tokens[start + 1:start + 400], ";")[0]
            else:
                body = []
            yield name.value, parameters, body


def find_handed_over(parsed, table_names):
    """Keys given to the mod's own methods and key-named members, as Calls."""
    declared = {}  # name -> [(path, {position: table or None}, number of parameters, parameter names)]
    for path, streams, consts in parsed:
        for name, parameters, body in declarations(streams[0]):
            direct = {c.key[0].value: c.table for c in find_calls(body, path, consts, table_names) if len(c.key) == 1}
            takes = {}
            for position, (parameter, is_string) in enumerate(parameters):
                if is_string and parameter in direct:
                    takes[position] = direct[parameter]
                elif is_string and KEY_NAME.fullmatch(parameter):
                    takes[position] = None
            declared.setdefault(name, []).append((path, takes, len(parameters), [p for p, _ in parameters]))
    declared = {n: d for n, d in declared.items() if any(takes for _, takes, _, _ in d)}

    for path, streams, consts in parsed:
        for tokens in streams:
            for i, t in enumerate(tokens[:-1]):
                if t.kind != "word":
                    continue
                after = tokens[i + 1]
                if after.is_op("=") and KEY_NAME.fullmatch(t.value):
                    value = split(tokens[i + 2:i + 60], (",", ";", "}"))[0]
                    end = closing([Token("op", "{", 0)] + value, 0) - 1  # stop where the initializer ends
                    found = [p for whole in patterns_of(value[:end], consts) for p in segments(whole)]
                    if found:
                        yield Call(path, t.line, None, found, None, t.value)
                if not after.is_op("(") or t.value not in declared:
                    continue
                if i and tokens[i - 1].is_op(".") and tokens[i - 2].value in CALL_CLASSES:
                    continue
                # Same-named methods elsewhere only count when this file declares none.
                options = [d for d in declared[t.value] if d[0] == path] or declared[t.value]
                arguments = split(tokens[i + 2:closing(tokens, i + 1)], ",")
                for position, argument in enumerate(arguments):
                    labelled = len(argument) > 2 and argument[0].kind == "word" and argument[1].is_op(":")
                    tables = []
                    for _, takes, count, names in options:
                        if labelled:
                            if argument[0].value in names:
                                tables.append(takes.get(names.index(argument[0].value), False))
                        elif len(arguments) <= count:
                            tables.append(takes.get(position, False))
                    # Overloads that disagree: we cannot tell which one is meant.
                    if not tables or False in tables:
                        continue
                    found = [p for whole in patterns_of(strip_label(argument), consts) for p in segments(whole)]
                    if found:
                        table = tables[0] if len(set(tables)) == 1 else None
                        yield Call(path, argument[0].line, table, found, None, t.value)


def find_joined(tokens, consts):
    """Patterns from text joined with + anywhere, so keys built far from their call still count as used."""
    for i, t in enumerate(tokens):
        if t.kind != "str" or (i and tokens[i - 1].is_op("+")):
            continue
        end, depth = i + 1, 0
        while end < len(tokens):
            u = tokens[end]
            if u.kind == "op":
                if u.value in CLOSE and depth == 0:
                    break
                if depth == 0 and u.value in (",", ";", "?", ":", "??", "==", "!=", "&&", "||", "=>"):
                    break
                depth += (u.value in OPEN) - (u.value in CLOSE)
            end += 1
        for pattern in patterns_of(tokens[i:end], consts):
            if not is_plain(pattern):
                yield pattern


def scan(files, table_names=()):
    """files: (shown path, text) pairs."""
    result, parsed, everywhere = Source(), [], {}
    for path, text in files:
        lexer = Lexer(text)
        tokens, _, _ = lexer.run()
        streams = [tokens] + lexer.holes
        own = {}
        for i in range(len(tokens) - 4):
            # Capitalised only: a local const k in one method says nothing about k in another.
            if ([t.value for t in tokens[i:i + 2]] == ["const", "string"] and tokens[i + 3].is_op("=")
                    and tokens[i + 2].value.lstrip("_")[:1].isupper()):
                found = patterns_of(split(tokens[i + 4:i + 40], (";", ","))[0], own)
                if len(found) == 1 and is_plain(found[0]):
                    own[tokens[i + 2].value] = found[0][0]
        for name, value in own.items():
            everywhere.setdefault(name, set()).add(value)
        parsed.append((path, streams, own))
        for comment, line in lexer.comments:
            directive, colon, rest = comment.partition(":")
            if colon and directive == "loc-used":
                for word in filter(None, re.split(r"\s*,\s*", rest.strip())):
                    pieces = [x for part in word.split("*") for x in (part or "", None)][:-1]
                    result.declared.append((tuple(p for p in pieces if p != ""), path, line))
    # A const of another class is written Class.Name.
    shared = {"." + name: next(iter(values)) for name, values in everywhere.items() if len(values) == 1}
    parsed = [(path, streams, {**shared, **own, **{"." + k: v for k, v in own.items()}})
              for path, streams, own in parsed]
    result.calls += find_handed_over(parsed, table_names)
    for path, streams, consts in parsed:
        for tokens in streams:
            result.calls += find_calls(tokens, path, consts, table_names)
            result.patterns.update(find_joined(tokens, consts))
            for t in tokens:
                if t.kind == "str":
                    if is_plain(t.value):
                        result.literals.setdefault("".join(t.value), (path, t.line))
                    else:
                        result.patterns.add(joined(t.value))
    return result


def read_source(folder, show):
    for path in sorted(Path(folder).rglob("*.cs")):
        if not {"bin", "obj"} & set(path.relative_to(folder).parts):
            yield show(path), path.read_text(encoding="utf-8-sig", errors="replace")


def regex(pattern):
    return re.compile("".join(".+" if p is None else re.escape(p) for p in pattern), re.S)


def spell(pattern):
    return "".join("*" if p is None else p for p in pattern)
