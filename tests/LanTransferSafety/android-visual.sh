#!/usr/bin/env bash
set -euo pipefail
APK=$(find test-visual -name '*-Signed.apk' -size +0c -print -quit)
test -n "$APK"
adb install -r "$APK"
python3 tests/LanTransferSafety/android-visual.py "$1"
