"""Sanitized diagnostic for disposable Android emulators; no UI images/token dumps."""
import re
import subprocess
import time
import xml.etree.ElementTree as ET

PKG = "io.github.jkusa87art.paker"


def adb(*args):
    p = subprocess.run(["adb", *args], stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                       text=True, timeout=30)
    if p.returncode:
        raise RuntimeError(f"adb {args[0]} status {p.returncode}")
    return p.stdout


def safe(s):
    s = re.sub(r"(?i)paker-transfer://[^\s\"']+", "[synthetic URI omitted]", s)
    s = re.sub(r"PAKER2\|[^\s\"']+", "[synthetic QR omitted]", s)
    s = re.sub(r"(?i)\b[0-9a-f]{32,}\b", "[token omitted]", s)
    return re.sub(r"(?<!\d)\d{3}(?!\d)", "[digits]", s)


def environment():
    guest = int(adb("shell", "date", "+%s").strip())
    skew = abs(time.time() - guest)
    print(f"Host/guest UTC clock difference: {skew:.1f} seconds")
    print("Android locale:", adb("shell", "getprop", "persist.sys.locale").strip() or
          adb("shell", "getprop", "ro.product.locale").strip())
    print("Android display:", adb("shell", "wm", "size").strip(), adb("shell", "wm", "density").strip())
    assert skew < 60, "Emulator clock mismatch; cannot safely test expiring invitations"


def diagnose(path):
    try:
        print("Paker pid:", adb("shell", "pidof", PKG).strip())
    except Exception:
        print("Paker process not running")
    try:
        for line in adb("shell", "dumpsys", "activity", "activities").splitlines():
            if "ResumedActivity" in line or "topResumedActivity" in line:
                print("Foreground:", safe(line.strip()))
    except Exception:
        print("Foreground query unavailable")
    try:
        adb("shell", "uiautomator", "dump", path)
        tree = ET.fromstring(adb("shell", "cat", path))
        print("UI packages:", sorted(set(n.get("package", "") for n in tree.iter("node"))))
        for n in list(tree.iter("node"))[:45]:
            if n.get("text") or n.get("content-desc"):
                print("UI:", n.get("class"), safe((n.get("text") or n.get("content-desc"))[:160]))
    except Exception:
        print("UI diagnostic unavailable (no root node)")
    try:
        logs = adb("logcat", "-d", "-s", "AndroidRuntime:E", "monodroid:E", "mono-rt:E", "ActivityTaskManager:E")
        print("Runtime error tail:", safe(logs[-7000:]))
    except Exception:
        print("Runtime logs unavailable")
