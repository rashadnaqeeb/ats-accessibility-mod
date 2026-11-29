#!/bin/sh
# Writes loadstone-release.json, the release manifest the Loadstone mod manager reads from each
# GitHub release. Loadstone's `package` command freezes loadstone-packages/ats-accessibility.json
# (install, launch and uninstall steps) for this version, records the release zip's sha256, and
# uses the version's changes.md section ("## vX.Y.Z") as the release notes. The result is then
# checked with `loadstone validate`. Run on a Mac (or any machine with sh and cargo) after the
# release zip is built. Loadstone is a checkout beside this repo (../loadstone, from
# github.com/bradjrenshaw/loadstone), or wherever LOADSTONE_DIR points.
#
# Usage: ./package-loadstone.sh [options] [VERSION]
#   VERSION                 X.Y.Z (a leading v is fine). Default: ModVersion in Plugin.cs.
#   --zip FILE              The release zip. Default: ATSAccessibility-vX.Y.Z-with-BepInEx.zip
#                           in the repo root.
#   --out FILE              Where to write the manifest. Default: loadstone-release.json in the
#                           repo root.
#   --notes-file LANG=FILE  A translation of the release notes (repeatable), passed through to
#                           `loadstone package`. The English notes always come from changes.md.
set -eu

repo="$(cd "$(dirname "$0")" && pwd)"
loadstone="${LOADSTONE_DIR:-$(dirname "$repo")/loadstone}"

die() { echo "package-loadstone: $*" >&2; exit 1; }

version=""
zip=""
out=""
notes_count=0
while [ $# -gt 0 ]; do
    case "$1" in
        --zip) [ $# -ge 2 ] || die "--zip needs a file"; zip="$2"; shift 2 ;;
        --out) [ $# -ge 2 ] || die "--out needs a file"; out="$2"; shift 2 ;;
        --notes-file)
            [ $# -ge 2 ] || die "--notes-file needs LANG=FILE"
            case "$2" in
                en=*) die "the English notes come from changes.md; pass translations only" ;;
                ?*=?*) ;;
                *) die "--notes-file takes LANG=FILE, got: $2" ;;
            esac
            [ -f "${2#*=}" ] || die "notes file not found: ${2#*=}"
            notes_count=$((notes_count + 1))
            eval "notes_$notes_count=\$2"
            shift 2 ;;
        -h|--help) sed -n '2,17p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        -*) die "unknown option: $1" ;;
        *) [ -z "$version" ] || die "more than one version given"; version="$1"; shift ;;
    esac
done

mod_version="$(sed -n 's/.*const string ModVersion = "\(.*\)".*/\1/p' "$repo/ATSAccessibility/Core/Plugin.cs" | head -1)"
[ -n "$mod_version" ] || die "could not read ModVersion from ATSAccessibility/Core/Plugin.cs"
version="${version:-$mod_version}"
version="${version#v}"
echo "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || die "version must be three-part X.Y.Z, got: $version"
if [ "$version" != "$mod_version" ]; then
    echo "package-loadstone: warning: packaging v$version but Plugin.cs says ModVersion $mod_version" >&2
fi

zip="${zip:-$repo/ATSAccessibility-v$version-with-BepInEx.zip}"
out="${out:-$repo/loadstone-release.json}"
[ -f "$zip" ] || die "release zip not found: $zip"
case "$(basename "$zip")" in
    "ATSAccessibility-v$version-with-BepInEx.zip") ;;
    *) die "zip must be named ATSAccessibility-v$version-with-BepInEx.zip (Loadstone downloads the asset by this name), got: $(basename "$zip")" ;;
esac
# The install's own expect step checks this too, but only on a player's machine.
unzip -Z1 "$zip" | grep -qx 'BepInEx/plugins/ATSAccessibility/ATSAccessibility.dll' ||
    die "$zip has no BepInEx/plugins/ATSAccessibility/ATSAccessibility.dll"

[ -f "$loadstone/Cargo.toml" ] ||
    die "Loadstone checkout not found: $loadstone (clone github.com/bradjrenshaw/loadstone beside this repo or set LOADSTONE_DIR)"
cli="$loadstone/target/release/loadstone"
if command -v cargo >/dev/null 2>&1; then
    (cd "$loadstone" && cargo build -q --release -p loadstone-cli)
else
    echo "package-loadstone: warning: cargo not found, using the existing $cli" >&2
fi
[ -x "$cli" ] || die "Loadstone CLI not found: $cli"

work="$(mktemp -d "${TMPDIR:-/tmp}/ats-loadstone.XXXXXX")"
trap 'rm -rf "$work"' EXIT

# The lines between "## v<version>" and the next "## " heading, without leading or trailing
# blank lines. The "### " subsections stay.
awk -v heading="## v$version" '
    { sub(/\r$/, "") }
    $0 == heading { found = 1; next }
    found && /^##[ \t]/ { exit }
    !found { next }
    /^[[:space:]]*$/ { if (started) blanks++; next }
    { while (blanks > 0) { print ""; blanks-- } started = 1; print }
' "$repo/changes.md" > "$work/notes.md"
grep -q '^[[:space:]]*[-*][[:space:]]*[^[:space:]]' "$work/notes.md" ||
    die "changes.md has no '## v$version' section with entries (roll the 'Changes since' section first)"

set -- --notes-file "$work/notes.md"
i=1
while [ "$i" -le "$notes_count" ]; do
    eval "set -- \"\$@\" --notes-file \"\$notes_$i\""
    i=$((i + 1))
done

"$cli" package --manifest "$repo/loadstone-packages/ats-accessibility.json" \
    --scope "$repo/loadstone-packages" --version "v$version" --artifact "$zip" \
    "$@" --out "$out"
"$cli" validate --scope "$repo/loadstone-packages" "$out"
echo "Wrote $out"
