"""Real Android dialog screenshots from confirmed transfers to/from local host.
The debug fixture activity supplies content, not fake transfer status.
"""
import os
import re
import struct
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from pathlib import Path
from android_ui_diag import diagnose, environment

PKG = "io.github.jkusa87art.paker"
HOST = ["dotnet", "run", "--no-build", "-c", "Release", "--project",
        "tests/LanQrCameraFixture/LanQrCameraFixture.csproj", "--"]
ARTIFACTS = Path(sys.argv[1])
ARTIFACTS.mkdir(parents=True, exist_ok=True)


def adb(*args, raw=False):
    # Do not let subprocess's exception echo synthetic tokens/PINs.
    result = subprocess.run(["adb", *args], stdout=subprocess.PIPE,
                            stderr=subprocess.PIPE, timeout=30)
    if result.returncode:
        raise AssertionError(f"adb command failed: {args[0]} (status {result.returncode})")
    return result.stdout if raw else result.stdout.decode()


def shell(*args):
    return adb("shell", *args)


def nodes():
    shell("uiautomator", "dump", "/sdcard/paker-visual.xml")
    ui = ET.fromstring(shell("cat", "/sdcard/paker-visual.xml"))
    return [n.attrib for n in ui.iter("node") if n.get("package") == PKG]


def find(pred, seconds=45):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        try:
            for n in nodes():
                if pred(n):
                    return n
        except (ET.ParseError, subprocess.SubprocessError, AssertionError):
            pass
        time.sleep(0.5)
    raise AssertionError("Expected Paker UI control not visible")


def lookup(text, exact=False):
    return find(lambda n: (n.get("text", "").casefold() == text.casefold() if exact
                          else text.casefold() in n.get("text", "").casefold()))


def bounds(node):
    return tuple(map(int, re.findall(r"\d+", node["bounds"])))


def tap(node):
    x1, y1, x2, y2 = bounds(node)
    shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))


def assert_dialog(id, density, dark, direction, file):
    status = lookup("Transfer successful")
    info = lookup(file)
    percent = lookup("100%")
    close = lookup("Close", exact=True)
    # Relevant mark view is 132 dp on both Android dialogs. Do not select the
    # home logo, which is 170 dp. No screenshot is produced if the check fails.
    expected_size = round(132 * density / 160)
    mark = find(lambda n: n.get("class") == "android.widget.ImageView" and
                abs(bounds(n)[2] - bounds(n)[0] - expected_size) <= 3 and
                abs(bounds(n)[3] - bounds(n)[1] - expected_size) <= 3)
    x0, y0, x1, y1 = bounds(mark)
    assert y1 <= bounds(info)[1] and y1 <= bounds(close)[1], "Success icon overlaps name or button"
    if direction == "sender":
        assert y1 <= bounds(status)[1] and y1 <= bounds(percent)[1], "Sender icon overlaps status"
    else:
        assert bounds(status)[3] <= y0, "Receiver title overlaps icon"
    assert not any(re.fullmatch(r"\d{3}", n.get("text", "")) for n in nodes()), "PIN still visible after success"
    raw = adb("exec-out", "screencap", raw=True)
    width, height, fmt = struct.unpack_from("<III", raw)
    offset = len(raw) - width * height * 4
    assert fmt in (1, 2) and offset in (12, 16), "Unexpected emulator screenshot format"
    assert 0 <= x0 < x1 <= width and 0 <= y0 < y1 <= height, "Clipped icon bounds"
    orange = 0
    for y in range(y0, y1):
        for x in range(x0, x1):
            i = offset + 4*(y*width+x)
            r, g, b = raw[i:i+3]
            orange += r >= 150 and r-g >= 45 and g-b >= 25
    assert .28 < orange / ((x1-x0)*(y1-y0)) < .80, "Missing/incorrect painted orange icon"
    i = offset + 4*(y0*width+x0)
    brightness = sum(raw[i:i+3]) / (3*255)
    assert brightness < .4 if dark else brightness > .65, "Unexpected icon background theme"
    # Capture only the success screen: the image/QR and PIN are not retained.
    (ARTIFACTS / (id + "-" + direction + ".png")).write_bytes(adb("exec-out", "screencap", "-p", raw=True))
    tap(close)
    print(f"PASS Android {id} {direction}: bounds, painted orange pixels, filename, 100%, close")


def reset(dark, density):
    shell("am", "force-stop", PKG)
    shell("cmd", "uimode", "night", "yes" if dark else "no")
    shell("wm", "density", str(density))
    time.sleep(1)


def sender_test(id, dark, density):
    reset(dark, density)
    shell("am", "start", "-W", "-n", PKG + "/" + PKG + ".LanVisualFixtureActivity")
    tap(lookup("Send to another device"))
    pin = find(lambda n: re.fullmatch(r"\d{3}", n.get("text", "")) is not None)["text"]
    # Host receives through adb forwarding, and verifies both bytes and ACK.
    status = subprocess.run(HOST + ["--receive", pin], timeout=70).returncode
    assert status == 0, "Host receiver failed"
    assert_dialog(id, density, dark, "sender", "paker-visual-sender.bin")


def receiver_test(id, dark, density):
    reset(dark, density)
    path = ARTIFACTS.parent / "android-host-invitation.txt"
    path.unlink(missing_ok=True)
    host = subprocess.Popen(HOST + ["--send", str(path)])
    try:
        end = time.monotonic()+30
        while not path.exists():
            assert host.poll() is None and time.monotonic() < end, "Host sender did not become ready"
            time.sleep(.25)
        payload = path.read_text()
        result = shell("am", "start", "-W", "-a", "android.intent.action.VIEW", "-c",
                       "android.intent.category.BROWSABLE", "-d", payload, "-p", PKG)
        assert "Status: ok" in result, "Transfer URI failed to resolve"
        lookup("Connect to device")
        tap(lookup("Receive", exact=True))
        lookup("Receive paker-visual-receiver.bin")
        tap(lookup("Receive", exact=True))
        assert host.wait(timeout=70) == 0, "Host sender failed verified acknowledgment"
        assert_dialog(id, density, dark, "receiver", "paker-visual-receiver.bin")
    finally:
        if host.poll() is None:
            host.kill()
            host.wait()
        path.unlink(missing_ok=True)


try:
    environment()
    adb("forward", "tcp:47324", "tcp:47322")
    shell("wm", "size", "1080x1920")
    for dark in (False, True):
        for density in (160, 240, 320):
            id = ("dark" if dark else "light") + "-density" + str(density)
            sender_test(id, dark, density)
            receiver_test(id, dark, density)
except Exception:
    diagnose("/sdcard/paker-visual.xml")
    raise
finally:
    shell("am", "force-stop", PKG)
    shell("wm", "density", "reset")
    shell("wm", "size", "reset")
    shell("cmd", "uimode", "night", "no")
    shell("rm", "-f", "/sdcard/paker-visual.xml")
    adb("forward", "--remove", "tcp:47324")
