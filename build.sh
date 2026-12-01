#!/bin/bash
# Builds "Subtitle Translator.app" (universal: Apple Silicon + Intel).
#   ./build.sh          -> build/Subtitle Translator.app
#   ./build.sh --dmg    -> also build/SubtitleTranslator-<version>.dmg
#   ./build.sh --icon   -> regenerate assets/icon_1024.png from icon.swift first
# Signing: SIGN_IDENTITY (and SIGN_KEYCHAIN) pick a certificate; default is an ad-hoc signature.
# Use the same certificate for every release, or macOS asks for Screen Recording again after updates.
set -euo pipefail
cd "$(dirname "$0")"

NAME="Subtitle Translator"
EXEC="SubtitleTranslator"
BUNDLE_ID="com.mcozcan.subtitletranslator"
VERSION="1.0.0"
BUILD_NUMBER="1"
MIN_MACOS="14.0"

OUT="build"
APP="$OUT/$NAME.app"
TMP="$OUT/tmp"

for arg in "$@"; do
    [ "$arg" = "--icon" ] && swift icon.swift assets
done

rm -rf "$APP" "$TMP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$TMP"

echo "→ Compiling (arm64 + x86_64)…"
for arch in arm64 x86_64; do
    swiftc -O -swift-version 5 -parse-as-library \
        -target "$arch-apple-macos$MIN_MACOS" \
        Sources/*.swift -o "$TMP/$EXEC-$arch"
done
lipo -create "$TMP/$EXEC-arm64" "$TMP/$EXEC-x86_64" -output "$APP/Contents/MacOS/$EXEC"

echo "→ Icon…"
ICONSET="$TMP/AppIcon.iconset"
mkdir -p "$ICONSET"
for s in 16 32 128 256 512; do
    sips -z $s $s             assets/icon_1024.png --out "$ICONSET/icon_${s}x${s}.png"    >/dev/null
    sips -z $((s*2)) $((s*2)) assets/icon_1024.png --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/AppIcon.icns"

echo "→ Localizations…"
LANGS=""
for lproj in Resources/*.lproj; do
    code=$(basename "$lproj" .lproj)
    LANGS="$LANGS<string>$code</string>"
    mkdir -p "$APP/Contents/Resources/$code.lproj"
    plutil -convert binary1 -o "$APP/Contents/Resources/$code.lproj/Localizable.strings" "$lproj/Localizable.strings"
done

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>$NAME</string>
    <key>CFBundleDisplayName</key><string>$NAME</string>
    <key>CFBundleIdentifier</key><string>$BUNDLE_ID</string>
    <key>CFBundleExecutable</key><string>$EXEC</string>
    <key>CFBundleIconFile</key><string>AppIcon</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>$VERSION</string>
    <key>CFBundleVersion</key><string>$BUILD_NUMBER</string>
    <key>CFBundleDevelopmentRegion</key><string>en</string>
    <key>CFBundleLocalizations</key><array>$LANGS</array>
    <key>LSMinimumSystemVersion</key><string>$MIN_MACOS</string>
    <key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
    <key>NSHighResolutionCapable</key><true/>
    <key>NSHumanReadableCopyright</key><string>© $(date +%Y) mcozcan.com</string>
</dict>
</plist>
PLIST

KEYCHAIN_ARGS=()
[ -n "${SIGN_KEYCHAIN:-}" ] && KEYCHAIN_ARGS=(--keychain "$SIGN_KEYCHAIN")
codesign --force --deep --sign "${SIGN_IDENTITY:--}" ${KEYCHAIN_ARGS[@]+"${KEYCHAIN_ARGS[@]}"} "$APP" >/dev/null
rm -rf "$TMP"
echo "✓ $APP"

for arg in "$@"; do
    if [ "$arg" = "--dmg" ]; then
        DMG="$OUT/SubtitleTranslator-$VERSION.dmg"
        STAGE="$OUT/dmg"
        rm -rf "$STAGE" "$DMG"
        mkdir -p "$STAGE"
        cp -R "$APP" "$STAGE/"
        ln -s /Applications "$STAGE/Applications"
        hdiutil create -volname "$NAME" -srcfolder "$STAGE" -ov -format UDZO "$DMG" >/dev/null
        rm -rf "$STAGE"
        echo "✓ $DMG"
    fi
done
