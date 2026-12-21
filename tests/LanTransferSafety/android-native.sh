#!/usr/bin/env bash
set -euo pipefail
APK=$(find test-native -name '*-Signed.apk' -size +0c -print -quit)
test -n "$APK"
adb install -r "$APK"
adb logcat -c
# UI probe uses only a generated synthetic, short-lived token; never taps
# the first connection confirmation. The external URI must resolve to Paker.
python3 tests/LanTransferSafety/android-qr-ui.py
adb shell am force-stop io.github.jkusa87art.paker
adb logcat -c
adb forward tcp:47323 tcp:47323
dotnet run -c Release --project tests/LanTransferSafety/LanTransferSafety.csproj -- --android-host >host-probe.log 2>&1 &
host=$!
trap 'kill "$host" 2>/dev/null || true; adb forward --remove tcp:47323 || true; cat host-probe.log; adb logcat -d -v threadtime -s PAKER_LAN_TEST:V AndroidRuntime:E monodroid:V mono-rt:V ActivityManager:W' EXIT
for i in $(seq 1 60); do
  if grep -q READY_HOST host-probe.log; then break; fi
  kill -0 "$host"
  sleep 1
done
grep -q READY_HOST host-probe.log
adb shell am start -W -n io.github.jkusa87art.paker/io.github.jkusa87art.paker.LanProbeActivity
for i in $(seq 1 100); do
  logs=$(adb logcat -d -s PAKER_LAN_TEST:I)
  if grep -q 'FAIL ' <<<"$logs"; then exit 1; fi
  if grep -q 'PASS' <<<"$logs"; then break; fi
  if ! kill -0 "$host" 2>/dev/null && ! grep -q PASS_HOST host-probe.log; then
    echo 'Host probe exited before Android completion'; cat host-probe.log; exit 1
  fi
  sleep 1
done
logs=$(adb logcat -d -s PAKER_LAN_TEST:I)
grep -q 'START activity' <<<"$logs"
grep -q 'QR_OK' <<<"$logs"
grep -q 'LUMA_OK' <<<"$logs"
grep -q 'DOWNLOAD_OK' <<<"$logs"
grep -q 'PASS' <<<"$logs"
wait "$host"
grep -q PASS_HOST host-probe.log
