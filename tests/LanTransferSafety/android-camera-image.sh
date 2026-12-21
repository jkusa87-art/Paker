#!/usr/bin/env bash
set -euo pipefail
trap 'rm -f "${RUNNER_TEMP:?}/paker-ci-camera.png" "${RUNNER_TEMP:?}/paker-ci-camera.png.luma.bin"' EXIT
APK=$(find test-camera -name '*-Signed.apk' -size +0c -print -quit)
test -n "$APK"
adb install -r "$APK"
python3 tests/LanTransferSafety/android-camera-image.py
