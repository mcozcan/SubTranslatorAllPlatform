#!/bin/bash
# Puts the signing certificate in a throwaway keychain and prints its path.
#   scripts/signing-keychain.sh <cert.p12> <password>
# Then: SIGN_IDENTITY="Subtitle Translator Signing" SIGN_KEYCHAIN=<path> ./build.sh --dmg
# The same certificate must sign every release: macOS keeps the Screen Recording permission only
# while the signature stays the same.
set -euo pipefail
P12="$1"; PASS="$2"
KC="${TMPDIR:-/tmp}/subtitle-translator-signing.keychain-db"
KCPASS="$(openssl rand -hex 12)"
rm -f "$KC"
security create-keychain -p "$KCPASS" "$KC" >/dev/null
security set-keychain-settings -lut 3600 "$KC"
security unlock-keychain -p "$KCPASS" "$KC"
security import "$P12" -k "$KC" -P "$PASS" -T /usr/bin/codesign >/dev/null
security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$KCPASS" "$KC" >/dev/null
echo "$KC"
