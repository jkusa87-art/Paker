#!/usr/bin/env bash
set -euo pipefail
APK=$(find test-native -name '*-Signed.apk' -size +0c -print -quit)
test -n "$APK"
adb install -r "$APK"
adb logcat -c
adb forward tcp:47323 tcp:47323
dotnet run -c Release --project tests/LanTransferSafety/LanTransferSafety.csproj -- --android-host >host-probe.log 2>&1 &
host=$!
trap 'kill "$host" 2>/dev/null || true; adb forward --remove tcp:47323 || true; cat host-probe.log; adb logcat -d -s PAKER_LAN_TEST:I' EXIT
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
  sleep 1
done
adb logcat -d -s PAKER_LAN_TEST:I | grep -q 'PASS'
wait "$host"
grep -q PASS_HOST host-probe.log
