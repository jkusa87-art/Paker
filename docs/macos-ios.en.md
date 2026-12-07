# Paker for Mac, iPhone and iPad

🇵🇱 [Wersja polska](macos-ios.md)

> **Test versions.** Paker for macOS and iOS is not signed with an Apple certificate yet
> (that requires a paid Apple Developer account), so installation takes a few extra steps.
> Please report feedback and bugs in [Issues](../../../issues).

## 🍏 macOS (12 Monterey or newer)

1. Download the `.dmg` from the latest release:
   - **Paker-macOS-AppleSilicon.dmg** – Macs with Apple chips (M1, M2, M3, M4…),
   - **Paker-macOS-Intel.dmg** – older Macs with Intel processors.

   Not sure? Apple menu  → **About This Mac** → **Chip** or **Processor**.
2. Open the `.dmg` and drag **Paker** into **Applications**.
3. **First launch:** macOS blocks the app (“cannot verify the developer”). Click **Done**,
   open **System Settings → Privacy & Security**, scroll down and click **Open Anyway** next to Paker.
   (On macOS 14 and older, right-click Paker → **Open** → **Open** is enough.)

   Alternatively run in Terminal:
   ```
   xattr -dr com.apple.quarantine /Applications/Paker.app
   ```
4. Open archives with a double-click or right-click → **Open With → Paker**.
   To make Paker the default: select an archive → **File → Get Info** → “Open with” → Paker → **Change All…**.
   You can also drop files onto the Paker icon in the Dock to pack them.

The Mac version has the same features as the Linux version: browsing, extracting, packing (password-protected ZIP, 7z, TAR…).
**“Send via Paker” (phone transfers) will come to the Mac in the next version.**

## 📱 iPhone and iPad (iOS / iPadOS 15 or newer)

Without an Apple Developer account the app is not in the App Store. You install **Paker-iOS.ipa** yourself with a tool
that signs it with **your own (free) Apple ID**:

### Sideloadly (Windows or Mac)

1. Install [Sideloadly](https://sideloadly.io) and (on Windows) iTunes from Apple's website – not from the Microsoft Store.
2. Connect the iPhone with a cable, unlock it and accept “Trust This Computer”.
3. Drag **Paker-iOS.ipa** into Sideloadly, enter your Apple ID and click **Start**.
4. On the iPhone: **Settings → General → VPN & Device Management** → your Apple ID → **Trust**.
5. iOS 16 and newer: **Settings → Privacy & Security → Developer Mode → On** (the phone restarts).

**Important:** with a free Apple ID the app works for **7 days** – then re-install it with Sideloadly (your data stays).
[AltStore](https://altstore.io) is more convenient: it renews the signature automatically when the phone and computer share a network.

### What Paker does on iPhone

- opens ZIP, RAR (including RAR5 and encrypted), 7z, TAR, GZ, BZ2, XZ, ZST – from Files, Mail, Safari (“Share” → Paker),
- previews files inside archives, extracts to **Files → On My iPhone → Paker**,
- packs to ZIP (also password-protected, AES-256), 7z and TAR.GZ,
- [**“Send via Paker”**](sending.en.md) – files from the computer to the iPhone and from the iPhone to the computer.

**iOS limitation:** without special permission from Apple, apps cannot discover devices by broadcasting on the network,
so the iPhone and the computer may not see each other in the list. Then enter the IP address shown on the other device
(“⌨ Enter computer address…” on the iPhone, or the “or device address” field in “Receive file from phone…” on the computer).
On the first connection iOS asks for **Local Network** access – choose **Allow**.
