#!/bin/bash
# Sign an unsigned IPA with a .p12 and a .mobileprovision.
# The password is read from P12_PASSWORD. It is not stored in the repo.
#
#   P12_PASSWORD='…' ./sign-ipa.sh /path/to/cert.p12 /path/to/profile.mobileprovision build/CastDeskRemote-unsigned.ipa
set -euo pipefail

SCRIPT_DIR=$(cd "$(dirname "$0")" && pwd)

if [[ $# -lt 3 ]]; then
  echo "Usage: P12_PASSWORD=… $0 cert.p12 profile.mobileprovision unsigned.ipa [signed.ipa]" >&2
  exit 1
fi

resolve_path() {
  local path=$1
  if [[ "$path" = /* ]]; then
    printf '%s\n' "$path"
  else
    printf '%s\n' "$(cd "$(dirname "$path")" && pwd)/$(basename "$path")"
  fi
}

P12=$(resolve_path "$1")
PROFILE=$(resolve_path "$2")
IPA=$(resolve_path "$3")
if [[ $# -ge 4 ]]; then
  OUT=$(resolve_path "$4")
else
  OUT="${IPA%.ipa}-signed.ipa"
  if [[ "$OUT" == "$IPA" ]]; then
    OUT="${IPA}.signed.ipa"
  fi
fi

if [[ -z "${P12_PASSWORD:-}" ]]; then
  echo "Set P12_PASSWORD to the password for the .p12." >&2
  exit 1
fi
if [[ ! -f "$P12" || ! -f "$PROFILE" || ! -f "$IPA" ]]; then
  echo "The certificate, profile, or IPA path is missing." >&2
  exit 1
fi

EXPECTED="8285PAZVAJ.app.huckleberry924.eggplant2517"
ENTITLEMENTS=$(mktemp)
trap 'rm -f "$ENTITLEMENTS"' EXIT
python3 - "$PROFILE" "$EXPECTED" "$ENTITLEMENTS" << 'PY'
import plistlib, subprocess, sys
profile, expected, dest = sys.argv[1], sys.argv[2], sys.argv[3]
raw = subprocess.check_output(
    ["openssl", "smime", "-inform", "der", "-verify", "-noverify", "-in", profile],
    stderr=subprocess.DEVNULL,
)
plist = plistlib.loads(raw)
source = plist["Entitlements"]
app_id = source["application-identifier"]
if app_id != expected:
    raise SystemExit(f"This profile is for {app_id}. Cast Desk Remote is {expected}.")
ents = {
    "application-identifier": app_id,
    "com.apple.developer.team-identifier": source["com.apple.developer.team-identifier"],
}
if source.get("get-task-allow") is True:
    ents["get-task-allow"] = True
groups = source.get("keychain-access-groups")
if groups:
    ents["keychain-access-groups"] = groups
with open(dest, "wb") as handle:
    plistlib.dump(ents, handle)
kind = "development" if ents.get("get-task-allow") else "distribution"
print(f"Profile matches {app_id} ({kind})")
PY

cd "$SCRIPT_DIR"

if command -v zsign >/dev/null 2>&1; then
  zsign -f -k "$P12" -p "$P12_PASSWORD" -m "$PROFILE" -e "$ENTITLEMENTS" -o "$OUT" "$IPA"
  echo "Wrote $OUT"
  exit 0
fi

if [[ "$(uname -s)" != "Darwin" ]]; then
  echo "Signing on Linux needs zsign (https://github.com/zhlynn/zsign). On a Mac this script uses codesign." >&2
  exit 1
fi

WORKDIR=$(mktemp -d)
KEYCHAIN="$WORKDIR/sign.keychain-db"
cleanup() {
  security delete-keychain "$KEYCHAIN" >/dev/null 2>&1 || true
  rm -rf "$WORKDIR"
  rm -f "$ENTITLEMENTS"
}
trap cleanup EXIT

unzip -q "$IPA" -d "$WORKDIR/unzipped"
APP=$(find "$WORKDIR/unzipped/Payload" -name '*.app' -maxdepth 1 -type d | head -1)
if [[ -z "${APP}" ]]; then
  echo "The IPA has no Payload app." >&2
  exit 1
fi
cp "$PROFILE" "$APP/embedded.mobileprovision"

security create-keychain -p temp "$KEYCHAIN"
security set-keychain-settings -lut 3600 "$KEYCHAIN"
security unlock-keychain -p temp "$KEYCHAIN"
security list-keychains -d user -s "$KEYCHAIN" /Library/Keychains/System.keychain
security default-keychain -s "$KEYCHAIN"
security import "$P12" -k "$KEYCHAIN" -P "$P12_PASSWORD" -A -f pkcs12 -T /usr/bin/codesign -T /usr/bin/security >/dev/null
security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k temp "$KEYCHAIN" >/dev/null
IDENTITY=$(security find-identity -v -p codesigning "$KEYCHAIN" | awk '/[0-9A-F]{40}/ { print $2; exit }')
if [[ -z "$IDENTITY" ]]; then
  echo "The .p12 imported, and no code-signing identity was found in it." >&2
  exit 1
fi

codesign --force --sign "$IDENTITY" --keychain "$KEYCHAIN" --entitlements "$ENTITLEMENTS" --generate-entitlement-der "$APP"
rm -f "$OUT"
(
  cd "$WORKDIR/unzipped"
  zip -r -y -q "$OUT" Payload
)
echo "Wrote $OUT"
