#!/bin/bash
# Archive an unsigned iOS app. Run this on a Mac with Xcode 26 or newer, then sign with sign-ipa.sh.
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v xcodebuild >/dev/null 2>&1; then
  echo "Xcode is required. This script runs on a Mac." >&2
  exit 1
fi

DERIVED="build/DerivedData"
rm -rf "$DERIVED"
xcodebuild \
  -project CastDeskRemote.xcodeproj \
  -scheme CastDeskRemote \
  -configuration Release \
  -destination 'generic/platform=iOS' \
  -derivedDataPath "$DERIVED" \
  CODE_SIGNING_ALLOWED=NO \
  CODE_SIGNING_REQUIRED=NO \
  CODE_SIGN_IDENTITY="" \
  build

APP="$DERIVED/Build/Products/Release-iphoneos/CastDeskRemote.app"
if [[ ! -d "$APP" ]]; then
  echo "The build finished without $APP" >&2
  exit 1
fi

rm -rf build/Payload
mkdir -p build/Payload
cp -R "$APP" build/Payload/
rm -f build/CastDeskRemote-unsigned.ipa
(
  cd build
  zip -r -y -q CastDeskRemote-unsigned.ipa Payload
)
echo "Wrote ios/build/CastDeskRemote-unsigned.ipa"
