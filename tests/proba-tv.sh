P=io.github.jkusa87art.paker
curl -sSL -o stara.apk https://github.com/jkusa87-art/Paker/releases/download/v1.8.36/Paker-Android.apk
adb root; sleep 4
for w in stara nowa; do
  adb uninstall $P >/dev/null 2>&1; adb install -r $w.apk || { echo "$w: nie da się zainstalować"; continue; }
  A=$(adb shell cmd package resolve-activity --brief $P | tail -1 | tr -d '\r'); [[ "$A" == */* ]] || A=$P/$(adb shell dumpsys package $P | grep -o "$P/[^ ]*MainActivity" | head -1 | cut -d/ -f2)
  for t in auto light dark; do
    adb shell am force-stop $P
    adb shell "mkdir -p /data/data/$P/shared_prefs; echo '<map><string name=\"theme\">$t</string><string name=\"lang\">pl</string></map>' > /data/data/$P/shared_prefs/paker.xml; chown -R \$(stat -c %u:%g /data/data/$P) /data/data/$P/shared_prefs; restorecon -R /data/data/$P/shared_prefs"
    adb shell am start -W -n "$A"; sleep 9; adb exec-out screencap -p > z/$w-$t.png
  done
  # przełączenie w ustawieniach przy otwartym programie i zmiana trybu systemu
  adb shell "echo '<map><string name=\"lang\">pl</string></map>' > /data/data/$P/shared_prefs/paker.xml"; adb shell am force-stop $P; adb shell am start -W -n "$A"; sleep 6
  adb shell cmd uimode night yes; sleep 5; adb exec-out screencap -p > z/$w-system-ciemny.png; adb shell cmd uimode night no; sleep 4; adb exec-out screencap -p > z/$w-system-jasny.png
done
true
