"""Reads the old mod's .properties string files. Parsing follows the old mod's own loader."""
import re
from pathlib import Path

PLACEHOLDER = re.compile(r"\{(\d+)(?:,[^{}:]*)?(?::([^{}]*))?\}")
ESCAPES = {"n": "\n", "t": "\t", "r": "\r", "s": " "}


class Old:
    """One old string: its text, the comment above it, and its line number."""

    def __init__(self, text, comment="", line=0):
        self.text = text
        self.comment = comment
        self.line = line

    @property
    def indexes(self):
        return placeholders(self.text)


def unescape(s):
    def one(m):
        if m.group(1):
            return chr(int(m.group(1), 16))
        return ESCAPES.get(m.group(2), m.group(2))

    text = re.sub(r"\\(?:u([0-9a-fA-F]{4})|(.))", one, s)
    # A character outside the basic plane is written as two \u escapes: join the pair.
    return text.encode("utf-16", "surrogatepass").decode("utf-16", "replace")


def placeholders(text):
    """The set of {N} indexes used in the text."""
    return {int(m.group(1)) for m in PLACEHOLDER.finditer(text)}


def formats(text):
    """Index -> format suffix, such as {1: 'F2'} for "{0}, {1:F2} Amber"."""
    return {int(m.group(1)): m.group(2) for m in PLACEHOLDER.finditer(text) if m.group(2)}


def parse(content):
    strings, comment, after_key = {}, [], False
    for number, line in enumerate(re.split(r"\r\n|\n|\r", content), 1):
        if not line:
            comment = []
        elif line[0] in "#!":
            if after_key:  # a comment below a key belongs to the next one
                comment = []
            after_key = False
            if not re.match(r"\W*[-=]{3}", line):  # section headings
                comment.append(line[1:].strip())
        else:
            eq = line.find("=")
            key = line[:eq].strip() if eq > 0 else ""
            after_key = True
            if key:
                strings[key] = Old(unescape(line[eq + 1:]), " ".join(comment).strip(), number)
    return strings


def load_all(folder):
    """Language code -> {old key: Old}. Empty when the folder is gone."""
    return {p.stem: parse(p.read_text(encoding="utf-8-sig"))
            for p in sorted(Path(folder).glob("*.properties"))}
