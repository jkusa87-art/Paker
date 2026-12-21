"""Real emulator UI: external ACTION_VIEW, permission denial and camera preview lifecycle."""
import re
import secrets
import subprocess
import time
import xml.etree.ElementTree as ET
from android_ui_diag import diagnose, environment

PKG = "io.github.jkusa87art.paker"
TAG = "PAKER_LAN_TEST"

def adb(*args):
    return subprocess.check_output(["adb", *args], text=True, timeout=30)

def shell(*args):
    return adb("shell", *args)

def ui():
    shell("uiautomator", "dump", "/sdcard/paker-qr-test.xml")
    return ET.fromstring(shell("cat", "/sdcard/paker-qr-test.xml"))

def find(predicate, seconds=25):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        try:
            for node in ui().iter("node"):
                if predicate(node.attrib):
                    return node.attrib
        except (ET.ParseError, subprocess.SubprocessError):
            pass
        time.sleep(1)
    diagnose("/sdcard/paker-qr-test.xml")
    raise AssertionError("Required UI control/message not visible")

def lookup(text):
    return find(lambda a: text in a.get("text", ""))

def tap(node):
    x1, y1, x2, y2 = map(int, re.findall(r"\d+", node["bounds"]))
    shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))

def back():
    shell("input", "keyevent", "4")

def launch_uri(expiry):
    # Package restriction still exercises the exported intent filter, not an
    # explicit Activity component. Tokens are local and never printed.
    payload = f"paker-transfer://receive/v1/{expiry}/{secrets.token_hex(16).upper()}/10.0.2.2:47322"
    result = shell("am", "start", "-W", "-a", "android.intent.action.VIEW", "-c",
                   "android.intent.category.BROWSABLE", "-d", payload, "-p", PKG)
    assert "Status: ok" in result and PKG in result, "ACTION_VIEW did not resolve"

def wait_log(marker):
    end = time.monotonic() + 35
    while time.monotonic() < end:
        if marker in adb("logcat", "-d", "-s", TAG + ":I"):
            return
        time.sleep(.5)
    raise AssertionError("Missing scanner lifecycle log: " + marker)

# Clean install in this isolated emulator, default English language.
environment()
shell("am", "force-stop", PKG)
launch_uri(int(time.time()) - 60)
lookup("Invalid or expired Paker QR code.")
back()
launch_uri(int(time.time()) + 240)
lookup("Connect to device")
# Cancel at the first confirmation: never dial any endpoint.
back()
lookup("Paker")
print("Cold/warm ACTION_VIEW and cancel verified")

def open_scanner():
    tap(lookup("Receive from another device"))
    tap(lookup("Scan QR with camera"))

open_scanner()
tap(find(lambda a: a.get("resource-id", "").endswith("permission_deny_button")))
lookup("Camera permission denied.")
back()
# Return from device selection to the home screen.
back()
shell("pm", "grant", PKG, "android.permission.CAMERA")
shell("am", "force-stop", PKG)
shell("monkey", "-p", PKG, "-c", "android.intent.category.LAUNCHER", "1")
open_scanner()
lookup("Point the camera at the QR code.")
wait_log("CAMERA_PREVIEW_STARTED")
wait_log("CAMERA_FRAME_RECEIVED")
back()
wait_log("CAMERA_PREVIEW_STOPPED")
print("Permission refusal, actual emulated camera frames and release verified")
shell("rm", "-f", "/sdcard/paker-qr-test.xml")
