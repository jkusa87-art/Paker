"""The emulator's rear camera presents a generated synthetic scene/image. Test the actual
scanner Activity callback and confirmation path, with no external ACTION_VIEW,
no file picker, and no use of application-injected data. Never tap connect.
"""
import re
import os
import subprocess
import tempfile
from pathlib import Path
import time
import xml.etree.ElementTree as ET
from android_ui_diag import diagnose, environment

PKG = "io.github.jkusa87art.paker"
TAG = "PAKER_LAN_TEST"


def adb(*args):
    return subprocess.check_output(["adb", *args], text=True, timeout=30)


def shell(*args):
    return adb("shell", *args)


def lookup(text, seconds=45):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        try:
            shell("uiautomator", "dump", "/sdcard/paker-camera-fixture.xml")
            ui = ET.fromstring(shell("cat", "/sdcard/paker-camera-fixture.xml"))
            for node in ui.iter("node"):
                if text in node.get("text", ""):
                    return node.attrib
        except (ET.ParseError, subprocess.SubprocessError):
            pass
        time.sleep(0.5)
    raise AssertionError(f"Expected control not visible: {text}")


def tap(node):
    x1, y1, x2, y2 = map(int, re.findall(r"\d+", node["bounds"]))
    shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))


try:
    environment()
    shell("pm", "grant", PKG, "android.permission.CAMERA")
    shell("am", "force-stop", PKG)
    # Private, explicit opt-in on this isolated debug emulator only. It never
    # accepts an application result from this file; it is failure diagnostics.
    shell("run-as", PKG, "mkdir", "-p", "files")
    shell("run-as", PKG, "rm", "-f", "files/ci-camera-frame.bin")
    shell("run-as", PKG, "touch", "files/ci-camera-probe.enabled")
    adb("logcat", "-c")
    shell("monkey", "-p", PKG, "-c", "android.intent.category.LAUNCHER", "1")
    tap(lookup("Receive from another device"))
    tap(lookup("Scan QR with camera"))
    # The scanner may detect the image before the first UI dump. The connection
    # confirmation must come from the image streamed via the camera callback.
    lookup("Connect to device", seconds=90)
    lookup("10.0.2.2")
    logs = adb("logcat", "-d", "-s", TAG + ":I")
    for marker in ("CAMERA_PREVIEW_STARTED", "CAMERA_FRAME_RECEIVED", "CAMERA_PREVIEW_STOPPED"):
        assert marker in logs, "Missing camera callback marker: " + marker
    # The generated invitation is not associated with a real transfer. Cancel
    # before dialing; no session token, QR screenshot or UI dump is uploaded.
    shell("input", "keyevent", "4")
    lookup("Receive from another device")
    print("PASS synthetic QR decoded through actual emulator camera preview; expected endpoint shown; cancelled")
except Exception:
    diagnose("/sdcard/paker-camera-fixture.xml")
    for marker in ("CAMERA_PREVIEW_STARTED", "CAMERA_FRAME_RECEIVED", "CAMERA_PREVIEW_STOPPED"):
        print(marker, marker in adb("logcat", "-d", "-s", TAG + ":I"))
    try:
        # Keep the actual frame entirely within the disposable runner, and
        # print only aggregate luminance/format diagnostics. No image upload,
        # no token or raw QR logged. This never replaces the UI assertions.
        sample = subprocess.check_output(
            ["adb", "exec-out", "run-as", PKG, "cat", "files/ci-camera-frame.bin"],
            timeout=30, stderr=subprocess.DEVNULL)
        if not 8 < len(sample) <= 4_000_008:
            raise ValueError("Unexpected private camera sample length")
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "frame.bin"
            path.write_bytes(sample)
            subprocess.run(
                ["dotnet", "run", "--no-build", "-c", "Release", "--project",
                 "tests/LanQrCameraFixture/LanQrCameraFixture.csproj", "--",
                 "--inspect-frame", str(path),
                 str(Path(os.environ["RUNNER_TEMP"]) / "paker-ci-camera.png.luma.bin")],
                 timeout=60, check=True)
    except Exception as diagnostic_error:
        print("Private frame diagnostic unavailable:", type(diagnostic_error).__name__)
    raise
finally:
    shell("rm", "-f", "/sdcard/paker-camera-fixture.xml")
    shell("am", "force-stop", PKG)
    shell("run-as", PKG, "rm", "-f", "files/ci-camera-probe.enabled", "files/ci-camera-frame.bin")
