# Sending files between a computer and a phone – “Send via Paker”

🇵🇱 [Wersja polska](wysylanie.md) · *Screenshots show the Polish interface; the app is available in 14 languages.*

Paker transfers files **between a Windows computer and an Android phone on the same Wi-Fi network** –
no cable, no internet, no account and nothing uploaded to the cloud. It works in both directions.

**One rule:** the code is shown by the device **that sends**. You type it on the device **that receives**.

## What you need

- Paker **1.8 or newer** on the computer and on the phone,
- the computer and the phone **on the same network** (connected to the same Wi-Fi router; the computer may use a cable).

---

## 💻 → 📱 From the computer to the phone

**1. On the computer**, right-click a file and choose **“Send via Paker”**.
You can select several files or a folder – Paker packs them into one ZIP file first.
(The same option is in Paker: **File → Send file to another device…**)

<img src="img/win-menu-wyslij.png" width="420" alt="Explorer menu with “Send via Paker”">

**2.** A window with a **3-digit code** appears. Keep it open.

<img src="img/win-wyslij-kod.png" width="440" alt="“Send via Paker” window with code 628">

**3. On the phone**, open Paker and tap **“📥 Receive from another device”**. Pick your computer from the list.

<img src="img/android-wybierz-komputer.png" width="380" alt="List of computers in Paker on the phone">

**4.** Enter the code shown on the computer. The download starts as soon as you type the third digit.

<img src="img/android-wpisz-kod.png" width="380" alt="Entering the code on the phone">

**5. Done.** The file is in **Downloads / Paker** (`Download/Paker`). You can open or share it right away,
or open an archive in Paker. The computer shows “Done! The phone has received the file.”

<img src="img/android-odebrano.png" width="380" alt="Phone: received Umowa.pdf">
<img src="img/win-wyslij-gotowe.png" width="440" alt="Computer: the phone has received the file">

---

## 📱 → 💻 From the phone to the computer

**1. On the phone**, open Paker, tap **“📤 Send to another device”** and pick the files.
You can also use **Share → Paker → 💻 Send to another device** in your gallery or file manager.
Several files are packed into one ZIP.

<img src="img/android-ekran-glowny.png" width="300" alt="Paker home screen on Android">

**2.** The phone shows a **code**. Keep this window open (the screen stays on).

<img src="img/android-wyslij-kod.png" width="380" alt="The phone shows code 514">

**3. On the computer**, open the receive window in one of two ways:

- in Paker: **File → Receive file from another device…** (Ctrl+Shift+R) – the file goes to **Downloads\Paker**,
- or right-click **a folder** (or an empty area of the desktop or of an open folder) and choose
  **“Receive here via Paker”** – the file goes **to that folder**.

<img src="img/win-menu-odbierz.png" width="280" alt="“Receive here via Paker” in the desktop menu">

**4.** The phone appears in the list automatically (if it is the only one, it is already selected). Enter the **code from the phone** –
the download starts after the third digit. Use **Change…** to pick another folder.

<img src="img/win-odbierz-okno.png" width="440" alt="“Receive file via Paker” window with a Pixel 9a in the list">

**5. Done.** **“Show in folder”** opens the folder with the received file.
If a file with the same name already exists, the new one gets a number, e.g. `Contract (2).pdf` – nothing is overwritten.

---

## 🔒 Security

- The file is available only on **your local network** and only while the window with the code is open.
- The code has **3 digits** and there are **3 attempts in total** (no matter who tries). After the third wrong attempt the file is no longer available.
- The code **expires after 5 minutes** or **after the first download**. **“New code”** shares the file again.
- Nothing goes through the internet or any server – the devices connect directly.
- The file travels over the local network **without encryption**. At home this does not matter; on someone else's network
  (hotel, café) pack confidential documents into a **password-protected ZIP** first.

## ❓ The devices cannot see each other

1. Make sure **both devices are on the same network**. A guest network and the router option “client isolation / AP isolation”
   block connections between devices.
2. Turn off any **VPN** on the phone or computer for a moment.
3. Enter the address manually: the sending window shows **“Address to enter manually”** (e.g. `192.168.10.103`).
   On the phone choose **“⌨ Enter computer address…”**, on the computer type it into **“or device address”**.
4. **Windows Firewall:** the Paker installer adds a firewall rule (Windows asks for administrator approval).
   If it was not added, click **“Phone can't see the computer?”** in the sending window – Paker offers to add it.
   If Windows asks about network access for Paker, click **“Allow”**.

## 🛠 Technical details

- Device discovery: **UDP broadcast, port 47321**.
- Transfer: **TCP, port 47322** (if busy, any free port, shown in the address, e.g. `192.168.10.103:50123`).
- A simple custom protocol (no FTP, no web server). The receiver confirms that the whole file was saved;
  if the connection drops, the same code keeps working and no attempt is used.
- Command line (Windows): `Paker.exe /send file…` and `Paker.exe /receive [folder]`.
