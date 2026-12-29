# Paker for Mac, iPhone and iPad – step-by-step installation

🇵🇱 [Wersja polska](macos-ios.md)

> **Since 30 December 2026 we no longer make new versions for Mac, iPhone and iPad.** The last one is 1.8.36. The easiest way is [Paker in your browser](https://pakersoft.com/Paker/), with nothing to install.

> **Why the extra steps?** Paker is free and has no (paid) Apple Developer account, so Apple does not
> “sign” these versions. It is the same program as on Windows and Android – the system just doesn't know the publisher
> and you have to confirm once that you want to run it. Report problems to pakersoft@gmail.com.

---

## 🍏 Mac (macOS 12 Monterey or newer)

### 1. Check your processor

Click  in the top-left corner → **About This Mac**.

| You see… | Download |
|---|---|
| **Chip:** Apple M1 / M2 / M3 / M4 … | **[Paker-macOS-AppleSilicon.dmg](../../../releases/download/v1.8.36/Paker-macOS-AppleSilicon.dmg)** |
| **Processor:** … Intel … | **[Paker-macOS-Intel.dmg](../../../releases/download/v1.8.36/Paker-macOS-Intel.dmg)** |

### 2. Install

1. Open the downloaded `.dmg` file (in **Downloads**).
2. In the window that appears, **drag the Paker icon onto the Applications folder**.
3. Close the window and eject the “Paker” disk (eject icon in Finder).

### 3. First launch (only once)

1. Open **Launchpad** or the **Applications** folder and click **Paker**.
   A message says *“Paker cannot be verified”* or *“Apple could not verify Paker is free of malware”*.
   Click **Done** (or **OK**) – **not** “Move to Trash”.
2. Open **System Settings → Privacy & Security**.
3. Scroll down to the **Security** section. It says *“Paker was blocked…”* – click **Open Anyway**.
4. Confirm with your Mac password (or Touch ID) and click **Open** once more.

From now on Paker starts normally.

> **macOS 14 Sonoma and older:** in Applications, **right-click** Paker (or Control-click) → **Open** → **Open** is enough.

#### If macOS says Paker is “damaged” or there is no “Open Anyway” button

Open **Terminal** (Launchpad → Other → Terminal), paste this line and press Enter:

```
xattr -dr com.apple.quarantine /Applications/Paker.app
```

Then start Paker as usual. (The command only removes the “downloaded from the internet” flag from this one app.)

### 4. How to use

- **Open an archive:** double-click a ZIP/RAR/7z… file or right-click → **Open With → Paker**.
- **Make Paker the default:** select any archive → **File → Get Info** → **Open with** → choose **Paker** →
  **Change All…** → **Continue**. Repeat for each type (ZIP, RAR, 7z) if you like.
- **Packing:** drag files or folders onto the Paker window or onto its Dock icon.
- **Updating:** download the new `.dmg` and drag Paker into Applications again (**Replace**). Step 3 may be needed again.
- **Uninstalling:** drag Paker from Applications to the Trash.

On the Mac you can browse, extract, test and pack (ZIP also with a password, 7z, TAR…).
**“Send via Paker” (phone transfers) will come to the Mac in the next version.**

---

## 📱 iPhone and iPad (iOS / iPadOS 15 or newer)

Paker for iPhone is not in the App Store. You install **[Paker-iOS.ipa](../../../releases/download/v1.8.36/Paker-iOS.ipa)**
yourself with **Sideloadly**, which signs it with **your Apple ID** (a normal, free Apple account is enough).

**You need:** a Windows PC or a Mac, a USB cable for the iPhone and your Apple ID (e-mail and password).

### 1. Prepare the computer (once)

**Windows:**
1. Install **iTunes** and **iCloud** from Apple's website – the versions **from Apple's website, not from the Microsoft Store**
   (Sideloadly links them on its download page).
2. Download and install **Sideloadly** from **[sideloadly.io](https://sideloadly.io)**.

**Mac:** download and install **Sideloadly** from **[sideloadly.io](https://sideloadly.io)** (no iTunes needed).

### 2. Install Paker

1. Download **[Paker-iOS.ipa](../../../releases/download/v1.8.36/Paker-iOS.ipa)** to the computer.
2. Connect the iPhone with a cable, **unlock it** and when asked *“Trust This Computer?”* tap **Trust** and enter your passcode.
3. Start **Sideloadly**. Your iPhone should appear in the **iDevice** field.
4. **Drag `Paker-iOS.ipa`** onto the large IPA area (or click it and pick the file).
5. Enter your Apple ID (e-mail) in **Apple account** and click **Start**.
6. Enter your Apple ID password, and if a verification code arrives on your phone, type it in.
7. Wait for **Done** at the bottom of the window.

### 3. Allow it on the iPhone (once)

1. **Developer Mode** (iOS 16 and newer): **Settings → Privacy & Security → Developer Mode** → turn on →
   **Restart**. After the restart unlock the phone and confirm **Turn On**.
   *(The option only appears after the first app has been installed, i.e. after step 2.)*
2. **Trust yourself as the developer:** **Settings → General → VPN & Device Management** → under **Developer App**
   tap your Apple ID → **Trust “…”** → **Trust**.
3. Done – start **Paker** from the home screen.

### 4. Important: renewal every 7 days

With a free Apple ID, Apple allows the app for **7 days** only. After that Paker no longer starts –
**repeat step 2** (connect the phone, drag the same file, Start). **Your files in Paker stay.**

Sideloadly can do this for you: enable **Automatically refresh** (the computer must be on and the phone on the same Wi-Fi).
A free account can have at most 3 apps installed this way at the same time.

Updating to a new Paker version works the same way – install the newer `.ipa`.

### 5. How to use

- **Open an archive:** in **Files**, Mail or Safari tap the archive → **Share** → **Paker**
  (or in Paker: **📂 Open archive**).
- **Extracted and received files** are in **Files → On My iPhone → Paker** (button **📁 Show Paker files**).
- **Packing:** **🗜️ Pack files** – ZIP (also password-protected, AES-256), 7z or TAR.GZ.
- **Transfers with a computer:** **📥 Receive from another device** and **📤 Send to another device** –
  see the [“Send via Paker” guide](sending.en.md).

> **Important for transfers:** on the first connection iOS asks whether Paker may use the **local network** – tap **Allow**.
> Apple does not let ordinary apps discover devices on the network, so the iPhone and the computer **may not see each other in the list**.
> Then type the IP address shown on the other device:
> on the iPhone **⌨ Enter computer address…**, on the computer the **“or device address”** field in **Receive file from another device…**.

---

## ❓ Common problems

| Problem | Solution |
|---|---|
| Mac: “Paker is damaged and can't be opened” | The `xattr` command from the Mac section → step 3. |
| Mac: no “Open Anyway” button | Try to start Paker first (the button only appears after an attempt, for about an hour) or use the `xattr` command. |
| Mac: I downloaded the wrong version (Intel/Apple) | The app won't start or will be very slow – download the other `.dmg` (step 1). |
| Sideloadly doesn't see the iPhone | Unlock the phone, tap **Trust**, try another cable/port. On Windows install iTunes **from Apple's website**. |
| Sideloadly: login error / “Your session has expired” | Check your Apple ID and password; with two-factor authentication enter the code from your phone. |
| iPhone: “Untrusted Developer” | Step 3 → point 2 (VPN & Device Management → Trust). |
| iPhone: Paker stopped starting after a week | 7 days have passed – install it again (step 2). Your data stays. |
| iPhone: no “Developer Mode” option | Install Paker with Sideloadly first (step 2), then the option appears. |
