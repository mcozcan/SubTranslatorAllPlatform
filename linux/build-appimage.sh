#!/bin/bash
# Builds SubtitleTranslator-<version>-linux-x86_64.AppImage and SubtitleTranslator-<version>-linux.tar.gz in dist/.
# Best effort, NOT tested on a real machine yet. Needs: python3, pip, curl, and internet access.
#   ./build-appimage.sh
# Uses python-appimage (https://github.com/niess/python-appimage) to get a relocatable Python with Tk,
# puts the program into it and repacks the result with appimagetool.
# The AppImage does NOT contain tesseract, xdotool or grim: install them with your package manager.
set -euo pipefail
cd "$(dirname "$0")"

VERSION=$(python3 -c 'import re;print(re.search(r"__version__ = \"([^\"]+)\"", open("subtitle_translator/__init__.py").read()).group(1))')
PYVER="${PYVER:-3.12}"
OUT="$PWD/dist"
WORK="$PWD/build"
rm -rf "$WORK" && mkdir -p "$WORK" "$OUT"

# Fallback archive: the plain python package.
tar -czf "$OUT/SubtitleTranslator-$VERSION-linux.tar.gz" --transform "s,^,SubtitleTranslator-$VERSION/," \
    subtitle_translator requirements.txt README.md subtitle-translator.desktop
echo "-> $OUT/SubtitleTranslator-$VERSION-linux.tar.gz"

python3 -m pip install --user --quiet python-appimage
cp -r appimage "$WORK/recipe"
chmod +x "$WORK/recipe/entrypoint.sh"
( cd "$WORK" && python3 -m python_appimage build app -p "$PYVER" recipe )
BASE=$(ls "$WORK"/*.AppImage | head -n1)

# Add the program to the AppImage.
chmod +x "$BASE"
( cd "$WORK" && "$BASE" --appimage-extract >/dev/null )
mkdir -p "$WORK/squashfs-root/opt/subtitle-translator"
cp -r subtitle_translator "$WORK/squashfs-root/opt/subtitle-translator/"
find "$WORK/squashfs-root/opt" -name __pycache__ -type d -prune -exec rm -rf {} +

TOOL="$WORK/appimagetool"
curl -fsSL -o "$TOOL" "https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage"
chmod +x "$TOOL"
ARCH=x86_64 "$TOOL" --appimage-extract-and-run "$WORK/squashfs-root" "$OUT/SubtitleTranslator-$VERSION-linux-x86_64.AppImage"
echo "-> $OUT/SubtitleTranslator-$VERSION-linux-x86_64.AppImage"
