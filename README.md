<p align="center">
  <img src="docs/icon.png" width="96" alt="LazyScreen icon">
</p>

<h1 align="center">LazyScreen</h1>

<p align="center">
  <b>Switch your main display, turn screens on and off, and move windows between monitors — in one click, mouse only.</b><br>
  📱 <b>Or from the couch with your phone</b>, no app to install.<br>
  Made for people who watch movies on a TV plugged into their PC.
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/badge/Download-Windows%2010%20%2F%2011-4C8DFF?style=for-the-badge&logo=windows" alt="Download"></a>
  &nbsp;
  <a href="https://paypal.me/ANTHOINEAndy"><img src="https://img.shields.io/badge/Donate-PayPal-FF6E8C?style=for-the-badge&logo=paypal&logoColor=white" alt="Donate with PayPal"></a>
</p>

<p align="center">
  <sub>Free and open source (GPL-3.0) · a small donation of any amount removes the donation banner for good (<a href="#support-the-project-">how</a>)</sub>
</p>

<p align="center">
  <img src="docs/screenshot.png" width="420" alt="LazyScreen main window" valign="middle">
  &nbsp;&nbsp;
  <img src="docs/phone.png" width="230" alt="LazyScreen phone remote" valign="middle">
</p>
<p align="center"><sub>On the PC &nbsp;·&nbsp; and on your phone (<a href="#phone-remote-">phone remote</a>)</sub></p>

---

## Why?

Windows display settings are buried several clicks deep, and they are a pain when you are sitting on the couch with only a wireless mouse, the TV in front of you and your desk monitors behind you.

**LazyScreen** opens right where you click, with big buttons, and does the job in one click.

## Features

- 📱 **Phone remote** — no need to get up: control everything from your phone's browser on the same Wi-Fi, with no app to install. Screens, main display, profiles, sound, power, and if you want, lock, sleep, restart or shut down the PC. Secure pairing with a QR code, off by default ([details](#phone-remote-)).
- 🖥️ **Make this screen the main display** — one big button, for the screen you are looking at.
- ⏻ **Turn any screen off or back on.** Screens come back at their old place, with their old resolution and refresh rate.
- 🎬 **Profiles** — save setups like *"Movie night"* (TV only, sound on the TV) or *"Desk"* and switch in one click. Each profile remembers the screens, their layout, resolution, refresh rate, main display, sound output and (if you want) power settings. You can even put a profile on your desktop as its own shortcut.
- 🪟 **Move a window to another screen** with live previews — even full-screen VLC. Click a preview to bring the window to the screen you are on.
- ↩️ **Bring all here** — gathers every window (minimized ones too) on your current screen.
- 🔊 **Switch the sound output** (TV / speakers / headset) in one click.
- ⚡ **Power options** — power plan, Windows power mode, and when screens turn off or the PC goes to sleep. Profiles can save them too, so *"Movie night"* never falls asleep mid-film.
- 📐 **Change resolution and refresh rate** (720p, 1080p, 1440p, 4K…, 60 / 120 / 144 Hz…).
- 🛟 **Safety first** — risky changes ask *"Keep these settings?"* and go back automatically if you can't see anything (15 seconds by default, adjustable or can be turned off, and optionally asked on the phone too).
- 🔁 **Reliable profiles** — if screens waking up from standby make Windows put back its old layout, LazyScreen notices and fixes it by itself.
- 🖱️ **Mouse only**:
  - **Hot corner:** push the mouse into the top-left corner of any screen to open LazyScreen, even over a full-screen movie (after 0.5 s by default, from 0.3 to 10 s).
  - **Rescue gesture:** keep the mouse in that corner for **3 seconds** (adjustable from 2 to 30 s) and every screen turns back on. Handy if your only active screen is a TV you just switched off.
- ⚙️ **Simple Settings window** — checkboxes with a short explanation for each option.
- 🔽 **Collapsible sections, in your order** — fold away what you don't use, put what you use most at the top (arrows in ⚙ Settings, or right-click a section title), or hide a section completely. The Settings window works the same way.
- ⬆️ **Updates in one click** — LazyScreen tells you when a new version is out and updates itself, keeping your settings.
- 🌙 Dark, modern interface · 8 languages: English, Français, Español, Deutsch, Português (Brasil), 简体中文, Русский, 日本語 (Windows language by default) · Lives in the system tray.

<p align="center">
  <img src="docs/collapsed.png" width="380" alt="Sections folded away" valign="top">
  &nbsp;
  <img src="docs/settings.png" width="340" alt="Settings window" valign="top">
</p>

📜 **What's new?** See the [changelog](CHANGELOG.md).

## Download

Go to the [**latest release**](../../releases/latest) and pick one file:

| File | Size | For |
|---|---|---|
| **`LazyScreen.exe`** | ~70 MB | ✅ **Recommended.** Works on any Windows 10 / 11 PC, nothing to install. |
| `LazyScreen-small.exe` | ~0.5 MB | Needs the free [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (Windows offers to install it on first launch). |

No installer: put the file anywhere (for example `C:\Apps\LazyScreen\`) and double-click it.

**Updating:** quit LazyScreen from its tray icon, replace the old `.exe` with the new one, and start it again. Your profiles and settings are kept.


> **"Windows protected your PC"?** The app is not code-signed (certificates are expensive for a free tool). Click **More info → Run anyway**.

## Getting started

1. **Launch** `LazyScreen.exe`. The window opens where your mouse is, and an icon appears in the system tray (near the clock).
2. Click **⚙** (top right of the window, or right-click the tray icon → *Settings…*) and:
   - click **Create the desktop icon**;
   - tick **Start with Windows** so the tray icon, hot corner and rescue gesture are always available;
   - tick **Hot corner** and **Rescue gesture** if you want them, and pick their delays.
3. Set your screens the way you like, then click **Save current setup** to create a profile. Right-click a profile to rename it, update it, change its sound, or create a desktop shortcut for it.

The window remembers where you left it, separately for each screen.

## Phone remote 📱

Control LazyScreen from the couch with your phone, with no app to install: screens on / off, main display, profiles, sound and power.

<p align="center">
  <img src="docs/phone.png" width="280" alt="LazyScreen on a phone">
</p>

1. On the PC: **⚙ Settings → Phone remote…** and turn it on. Windows may ask to allow LazyScreen through the firewall: say yes.
2. Scan the QR code with your phone's camera and open the link. The phone must be on the same Wi-Fi.
3. Click **Allow** on the PC. Done! Tip: *"Add to Home screen"* in the phone's browser gives you an icon.

Want a safety net on the phone too? Tick **Ask "Keep these settings?" on the phone too** in ⚙ Settings: after a risky change from the phone, it shows *Keep / Go back* with a countdown.

Want to lock, sleep, restart or shut down the PC from the couch? Tick **Lock, sleep, restart or shut down the PC from the phone** in ⚙ Settings: a **PC** section appears on the phone. Every action except Lock needs a second tap, then waits 10 seconds with a **Cancel** button on the phone and on the PC. Once the PC is asleep or off, the phone can't wake it up.

**How is it secured?**
- It is **off by default**, and only answers devices on your local network (never the internet).
- Pairing needs **both** the QR code shown on your screen **and** your OK on the PC.
- Each phone gets its own secret key, sent only through the QR code, never over the network. Every command is signed (HMAC-SHA256), time-stamped and single-use, so it can't be forged or replayed.
- You can remove a phone at any time in the same window.
- The connection isn't encrypted (local HTTPS would show scary browser warnings), so someone on your Wi-Fi could see *which* screen you turned off, but they can't send any command.

It is light: about 3 MB of memory and no measurable CPU while waiting, nothing when it's off. If your PC's local IP address changes, scan a new QR code.

## FAQ

**Will Windows turn a screen back on by itself if my only active screen is a TV I switched off?**
If the TV is unplugged, or cuts its HDMI signal when turned off: yes, Windows switches back to your other screens. If the TV stays "connected" while off (common with LG's *Quick Start+*), Windows keeps it as the only screen: use the **rescue gesture** (mouse in the top-left corner for 3 seconds, if you turned it on in ⚙ Settings), press `Win + P` → *Extend*, or unplug the HDMI cable.

**Does it need administrator rights?** No.

**Does it send any data?** No personal data. The only internet request is the update check: once a day, LazyScreen asks GitHub's public API for the latest version number (GitHub sees your IP address, like any visit to the site). You can turn it off in **⚙ Settings → Support and info**. Everything else works offline, and the optional phone remote only talks to your phone on your local network. Settings are stored in `%APPDATA%\LazyScreen`.

**How do I update it?** When a new version is out, LazyScreen shows a notification and an **Update** button at the top of its window. One click downloads it from this page's releases, checks its SHA-256 fingerprint, replaces the `.exe` and restarts, keeping your settings and profiles. You can also click **⚙ Settings → Check for updates**.

**Something went wrong, is there a log?** Yes: `log.txt` in `%APPDATA%\LazyScreen`. It records errors and crashes, stays on your PC and never grows past about 512 KB. Open it with **⚙ Settings → Show log**. The easiest way to share it: **⚙ Settings → Copy diagnostic info**, then paste it in a [bug report](../../issues/new?template=bug_report.yml). It includes your screens, settings and the end of the log, but no phone key, email or donor code.

**How do I uninstall it?** Untick *Start with Windows*, quit it from the tray menu, then delete the `.exe` and the `%APPDATA%\LazyScreen` folder.

## Feedback, bugs & ideas 💬

I'd love to hear how LazyScreen works on your setup!

- 🐞 **Found a bug?** [Report it here](../../issues/new?template=bug_report.yml). A quick description of your screens helps a lot.
- 💡 **Have an idea?** [Suggest a feature](../../issues/new?template=feature_request.yml).
- 💬 **Questions, help, or just want to share your setup?** Come say hi in [Discussions](../../discussions).

You can also get there from the app: **⚙ Settings → Send feedback / report a bug**. A free GitHub account is needed to post.

## Source code 🛠️

LazyScreen is **open source**, under the [GNU GPL v3](LICENSE) license. The full source code is in the [`src`](src) folder: you can read exactly what the app does, build it yourself, and improve it.

**Build it** (Windows, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)):

```powershell
cd src
dotnet publish LazyScreen.csproj -c Release -o publish
```

This gives you `publish\LazyScreen.exe` (needs the .NET 8 Desktop Runtime). For a standalone exe, add `--self-contained true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`.

- C# / WinForms, no external packages. Displays use the Windows CCD API (`SetDisplayConfig`), sound uses Core Audio, power uses `powrprof`. The phone remote is a tiny built-in HTTP server (`RemoteServer.cs`) with HMAC-signed requests, and the QR code is generated in-house (`QrCode.cs`).
- **About donor codes:** the key that creates donor codes is not published, so codes sent by email only work in the official releases. A build made from this source won't accept them, but you are free to remove the banner from your own build: the GPL allows it.
- Pull requests are welcome! For anything big, open an [issue](../../issues) first so we can talk about it.

## Support the project ♥

LazyScreen is free. If it makes your movie nights easier, you can buy me a coffee:

<p align="center">
  <a href="https://paypal.me/ANTHOINEAndy"><b>👉 paypal.me/ANTHOINEAndy</b></a>
</p>

### Donating removes the banner ✨

LazyScreen shows a small "Support LazyScreen" banner at the bottom of its window. **Any donation, whatever the amount, removes it for good:**

1. **Donate** with PayPal: [paypal.me/ANTHOINEAndy](https://paypal.me/ANTHOINEAndy) (any amount).
2. **You receive a personal code by email**, at the address of your PayPal account.
3. In LazyScreen, open **⚙ Settings → Remove the donation banner…**, enter that email and the code. Done, the banner is gone.

<p align="center">
  <img src="docs/donate.png" width="460" alt="Donating removes the banner">
</p>

> Didn't get your code? Open an [issue](../../issues/new) with the first name and date of your donation and I'll sort it out. Issues are public, so please **don't post your email** there.

---

<details>
<summary>🇫🇷 <b>En français</b></summary>

**LazyScreen** permet, en un clic et uniquement à la souris, **ou depuis votre téléphone sans rien installer**, de :

- mettre l'écran que vous regardez en **écran principal** ;
- **couper ou rallumer** un écran (il revient à sa place, avec sa définition et sa fréquence) ;
- enregistrer des **profils** (« Soirée film » = TV seule + son sur la TV, « Bureau »…) ;
- **déplacer une fenêtre** d'un écran à l'autre avec des aperçus en direct, même VLC en plein écran ;
- changer la **sortie son**, la **définition** et la **fréquence** ;
- régler l'**énergie** (mode de gestion de l'alimentation, extinction des écrans, mise en veille), et l'enregistrer dans un profil ;
- **replier les sections** d'un clic sur leur titre, les **réordonner** (flèches dans **⚙ → Sections**, ou clic droit sur un titre) ou les masquer ;
- **piloter depuis votre téléphone** (même Wi-Fi, sans appli à installer) : **⚙ → Télécommande téléphone…**, scannez le QR code puis cliquez sur « Autoriser » sur le PC. Désactivé par défaut, appairage sécurisé. En option, le téléphone peut aussi verrouiller, mettre en veille, redémarrer ou éteindre le PC ;
- ouvrir l'appli avec le **coin actif** (souris en haut à gauche), et tout rallumer avec le **geste de secours** (3 secondes dans ce coin) : les deux délais se règlent dans **⚙** ;
- tout régler dans une **fenêtre de réglages** simple, avec des cases à cocher (dont « Garder cette configuration ? », aussi possible sur le téléphone) ;
- **se mettre à jour en un clic** : LazyScreen vérifie une fois par jour sur GitHub s'il existe une nouvelle version, vous prévient, et se met à jour tout seul en gardant vos réglages (vérification désactivable dans **⚙ → Soutien et infos** ; rien de personnel n'est envoyé).

**Téléchargement :** dans la [dernière version](../../releases/latest), prenez `LazyScreen.exe` (aucune installation). Si Windows affiche « Windows a protégé votre ordinateur », cliquez sur **Informations complémentaires → Exécuter quand même**.

Disponible en 8 langues (anglais, français, espagnol, allemand, portugais du Brésil, chinois simplifié, russe, japonais) ; la langue se change dans **⚙ → Langue**. Les nouveautés de chaque version sont dans le [journal des modifications](CHANGELOG.md) (en anglais).

**Code source :** LazyScreen est open source (licence GPL v3), le code est dans le dossier [`src`](src).

**Un don retire le bandeau :** l'appli est gratuite et affiche un petit bandeau « Soutenir LazyScreen ». Un don, quel que soit le montant, le retire pour de bon :
1. faites un don via [paypal.me/ANTHOINEAndy](https://paypal.me/ANTHOINEAndy) ;
2. vous recevez un code personnel par e-mail, à l'adresse de votre compte PayPal ;
3. dans LazyScreen, **⚙ → Retirer le bandeau de don…** : saisissez cet e-mail et le code.

</details>

<p align="center"><sub>Windows 10 / 11 · free and open source (GPL-3.0) · © Andy Anthoine</sub></p>
