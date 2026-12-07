#!/bin/sh
# Builds the mod and makes the release zip, ATSAccessibility-vX.Y.Z-with-BepInEx.zip, in the repo
# root. Runs on a Mac and needs no Windows. The version is Main.Version in src/Host/Plugin.cs.
# Nothing is uploaded and no game folder is touched.
#
# Usage: ./package-release.sh [--no-tests]
#   --no-tests   Skip the string check and the unit tests. For trying the packaging out.
#
# Needs the .NET SDK, Python 3, pandoc, and the game's assemblies (Paths.props). BepInEx is
# downloaded once from its own GitHub release, checked against the hash below and kept in
# build/bepinex.
set -eu

BEPINEX_VERSION=5.4.23.4
BEPINEX_SHA256=f881201b79da03e513bf97cdf39607ffa7f9e0d31a519b1aeeca8eb60f8309e7

repo="$(cd "$(dirname "$0")" && pwd)"
cd "$repo"
die() { echo "package-release: $*" >&2; exit 1; }

tests=1
case "${1:-}" in
    "") ;;
    --no-tests) tests=0 ;;
    -h|--help) sed -n '2,12p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) die "unknown option: $1" ;;
esac

version="$(sed -n 's/.*const string Version = "\(.*\)".*/\1/p' src/Host/Plugin.cs | head -1)"
echo "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || die "Main.Version in src/Host/Plugin.cs must be X.Y.Z, got: $version"

tools/release/tutorial.sh --check
if [ "$tests" = 1 ]; then
    python3 tools/strings/loc.py check
    dotnet test tests/ATSAccessibility.Tests.csproj -v quiet
fi

# A fresh Release build. The two properties keep this machine's folder names out of the files
# players get; the symbols stay, so that an error in a player's log has line numbers.
rm -rf build/Release
dotnet build module/ATSAccessibility.Module.csproj -c Release -v quiet --no-incremental -p:EnableSourceLink=false "-p:PathMap=$repo=/ats"
for file in ATSAccessibility.dll module/ATSAccessibility.Module.dll module/ATSAccessibility.Module.pdb; do
    [ -f "build/Release/$file" ] || die "the build made no $file"
done

# BepInEx, as its project publishes it.
bepinex="build/bepinex/BepInEx_win_x64_$BEPINEX_VERSION.zip"
if [ ! -f "$bepinex" ]; then
    mkdir -p build/bepinex
    curl -fsSL -o "$bepinex.part" \
        "https://github.com/BepInEx/BepInEx/releases/download/v$BEPINEX_VERSION/BepInEx_win_x64_$BEPINEX_VERSION.zip"
    mv "$bepinex.part" "$bepinex"
fi
echo "$BEPINEX_SHA256  $bepinex" | shasum -a 256 -c - >/dev/null || die "$bepinex is not the expected file: delete it and run again"

# Stage from nothing, so no file of an earlier release can slip in.
stage="$repo/release-package"
plugin="$stage/BepInEx/plugins/ATSAccessibility"
rm -rf "$stage"
mkdir -p "$plugin/module" "$plugin/licenses/prism"
unzip -q "$bepinex" -d "$stage"
rm -f "$stage/changelog.txt"
cp build/Release/ATSAccessibility.dll prism/native/win-x64/prism.dll vendor/loadstar.dll "$plugin/"
cp build/Release/module/ATSAccessibility.Module.dll build/Release/module/ATSAccessibility.Module.pdb "$plugin/module/"
rsync -a --exclude '*.map' --exclude .DS_Store assets/ "$plugin/assets/"
cp README.md tutorial.html "$stage/"
cp LICENSE "$plugin/licenses/LICENSE.txt"
cp licenses/*.txt "$plugin/licenses/"
cp prism/NOTICE "$plugin/licenses/prism/"
cp -R prism/LICENSES/. "$plugin/licenses/prism/"
find "$stage" -name .DS_Store -delete

# What must not be in a release: a debug build, or this machine's user name.
if grep -aqr -e DevServer -e "$HOME" "$plugin/ATSAccessibility.dll" "$plugin/module"; then
    die "the built files contain the dev server or a path under $HOME"
fi
# Every language of the game is there.
for language in en cs de es es-LATAM fr hu it ja ko pl pt ru th tr ua zh-CN zh-CT; do
    [ -f "$plugin/assets/locale/$language/common.json" ] || die "no strings for $language"
done

zip="$repo/ATSAccessibility-v$version-with-BepInEx.zip"
rm -f "$zip"
(cd "$stage" && zip -r -X -q "$zip" .)
echo "Wrote $zip"
