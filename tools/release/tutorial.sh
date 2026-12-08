#!/bin/sh
# Writes tutorial.html, the copy players get, from tutorial.md. Needs pandoc.
#   tools/release/tutorial.sh           write tutorial.html
#   tools/release/tutorial.sh --check   fail when tutorial.html is not what tutorial.md gives
set -eu
repo="$(cd "$(dirname "$0")/../.." && pwd)"
command -v pandoc >/dev/null 2>&1 || { echo "tutorial: pandoc not found (brew install pandoc)" >&2; exit 1; }

page() {
    title="$(sed -n 's/^# //p' "$repo/tutorial.md" | head -1)"
    cat <<HTML
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>$title</title>
</head>
<body>
HTML
    pandoc -f gfm -t html --wrap=none "$repo/tutorial.md"
    printf '</body>\n</html>\n'
}

if [ "${1:-}" = --check ]; then
    page | cmp -s - "$repo/tutorial.html" ||
        { echo "tutorial: tutorial.html is out of date: run tools/release/tutorial.sh and commit it" >&2; exit 1; }
else
    page > "$repo/tutorial.html"
fi
