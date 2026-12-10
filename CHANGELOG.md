# Changelog

Every LazyScreen update, newest first. Download the latest version from the [releases page](../../releases/latest).

## 1.4.1 — December 2026

### Fixed
- 🛟 **No more "Could not turn the screen on (error 5)" when you come back to your PC.** While the PC was locked or waking up from sleep, LazyScreen could believe the mouse was resting in the top-left corner and start the rescue gesture by itself. The hot corner and the rescue gesture now wait until you are back on your desktop.
- 🔌 **Shut down and Restart from the phone now work when the PC is locked.** Windows refuses a normal shutdown on a locked PC, and LazyScreen said nothing. The phone now warns you that unsaved work will be lost, and shuts down only if you tap again. If Windows refuses for another reason, the phone shows it.

## 1.4.0 — December 2026

### New
- 🌍 **LazyScreen speaks 8 languages**: English, Français, Español, Deutsch, Português (Brasil), 简体中文, Русский and 日本語. On first start it uses your Windows language, and you can change it in ⚙ Settings → Language. The phone remote follows the same language.
- ↕️ **Put the sections in the order you like.** In ⚙ Settings → *Sections (shown and order)*, use the ▲ ▼ arrows, or right-click a section title in the main window: *Move up*, *Move down*, *Move to the top*, *Move to the bottom* or *Hide this section*. The same order is used on the phone.
- ⬆️ **Updates in one click.** Once a day, LazyScreen asks GitHub for the latest version. When there is a new one, you get a notification and an *Update* button at the top of the window: LazyScreen downloads the new version, checks its SHA-256 fingerprint against the one published on GitHub, replaces itself and restarts, keeping your settings and profiles. You can also check by hand, or turn the daily check off, in ⚙ Settings → *Support and info*. Only your IP address is seen by GitHub, nothing personal is sent. If LazyScreen is in a protected folder (like Program Files), the button opens the download page instead.
- 🗂️ **The Settings window works like the main window.** Click a title (General, Safety, Phone remote…) to collapse it, right-click it to move it up or down, and the window grows or shrinks to fit, like the main window. A collapsed section shows a short summary next to its title.

### Improved
- 🔘 Buttons now make room for longer words, so labels are no longer cut in languages with long words.

## 1.3.3 — December 2026

### Improved
- 🪶 **Even lighter in the background.** LazyScreen gives its memory back to Windows a few seconds after you close its window (about 12 MB instead of about 60 MB in Task Manager), and the hot corner no longer does any work while the mouse isn't moving, or at all when the hot corner and the rescue gesture are both turned off.

## 1.3.2 — December 2026

### Fixed
- 🔊 **A profile's sound output is found again when Windows renames it internally.** Windows or the graphics driver sometimes recreates a sound output (for example a TV's HDMI sound) with a new internal id, and the profile then no longer switched the sound. LazyScreen now finds the output by its name, switches to it, and updates the profile by itself.

## 1.3.1 — December 2026

### New
- 🔌 **Lock, sleep, restart or shut down the PC from the phone.** A new **PC** section on the phone remote: Lock, Sleep, Hibernate (when Windows allows it), Restart, Shut down and Sign out.
  - **Off by default**: tick *Lock, sleep, restart or shut down the PC from the phone* in ⚙ Settings.
  - To avoid accidents, every action except Lock needs a **second tap**, then waits **10 seconds** with a **Cancel** button on the phone *and* on the PC.
  - Programs are asked to close normally, so Windows can still warn you about unsaved work.
  - Note: once the PC is asleep or off, the phone can't wake it up.
- 👁️ **Choose which sections you see.** In ⚙ Settings → *Sections shown*, click Profiles, Screens, Sound, Power or Windows to show or hide it, in the main window and on the phone.
- 📄 **"Show log" button** in ⚙ Settings, next to *Copy diagnostic info*: opens `log.txt` in one click.

### Improved
- 📱 **The phone remote is more reliable.** If it stops answering (for example after a network change or when the PC wakes up), LazyScreen now notices it within 15 seconds and starts it again by itself.
- 🛡️ **Safer start with Windows.** If the settings file can't be read for a moment when Windows starts, LazyScreen waits for it instead of starting with empty settings, never overwrites your settings, and reloads them as soon as they are readable.
- 🩺 The log now notes each start (where the settings came from, number of profiles, phone remote on or off) and when the phone remote starts or stops, to make problems easier to understand.

## 1.3.0 — December 2026

### New
- 🛋️ **LazyScreen gets its name and a new icon**: a comfy sofa, because that's where you use it from.
- 📱 The phone remote shows the app icon when you add it to your phone's home screen.

## 1.2.4 — December 2026

### Fixed
- 🔊 **A profile's sound output now sticks.** When a profile turns on a TV, its HDMI sound output only appears (or resets) a second after the screen comes back, and Windows could fall back to another output, for example the PC speakers in "TV mode". For a few seconds after applying a profile, LazyScreen now checks the sound output and puts the profile's one back if Windows changed it. This works from the PC, the phone remote and desktop shortcuts, and the phone shows the right output.

## 1.2.3 — December 2026

### Changed
- ♥ **Simpler support banner.** The banner at the bottom of the window now just says **"Support LazyScreen"**, on one shorter line. Click it if you'd like to know how to support the project; everything works the same either way.

## 1.2.2 — December 2026

### New
- 📋 **"Copy diagnostic info"** button in ⚙ Settings (and in error windows): copies in one click what helps to fix a bug — LazyScreen and Windows versions, your screens, sound outputs, power and settings, and the end of the log. Paste it in your [bug report](../../issues/new?template=bug_report.yml). It never includes a phone key, an email or a donor code.
- 🩺 **Every error window** now offers **Report the bug** and **Copy diagnostic**, and the full technical details of every error are saved in `log.txt`.

### Fixed
- 🪟 **"Cannot call Close() while doing CreateHandle()" error.** It could appear when the main window was reopened while screens were waking up from standby. The window is no longer closed while it is still being created, and if opening it fails, LazyScreen quietly tries again.

## 1.2.1 — December 2026

### New
- 🩺 **Error log.** If something goes wrong, LazyScreen now writes the details in `log.txt` (in `%APPDATA%\LazyScreen`), together with any error message it showed:
  - after an unexpected error, a window explains what happened, the app **keeps running**, and two buttons let you **report the bug** or **open the log folder**;
  - even if the app has to close, the reason is saved first;
  - the log stays small (at most about 512 KB) and **never leaves your PC**: nothing is sent anywhere.
- 🐞 The bug report form on GitHub has a new optional field to paste the last lines of the log.

## 1.2.0 — December 2026

### New
- ⚙️ **A real Settings window.** The ⚙ button now opens a clear window with checkboxes and short explanations, instead of a drop-down menu: language, start with Windows, hot corner, rescue gesture, desktop icon, "Keep these settings?", phone remote, feedback and about.
- ⏱️ **Choose your own delays:**
  - **Hot corner:** open LazyScreen after 0.3, 0.5, 1, 2, 3, 5 or 10 seconds in the top-left corner, so it never pops up by accident.
  - **Rescue gesture:** turn every screen back on after 2, 3, 5, 10, 15, 20 or 30 seconds in that corner. It always waits at least 1 second longer than the hot corner, so the two never get mixed up.
- 📱 **"Keep these settings?" on the phone too (optional).** Tick *Ask "Keep these settings?" on the phone too* in Settings: after you turn a screen off or apply a profile from the phone, it shows **Keep / Go back** with the same countdown as on the PC. Without an answer, the previous setup comes back.

### Fixed
- 🖥️ **Screens waking up from standby no longer undo a profile.** When monitors were asleep, Windows sometimes put back its old layout a second after LazyScreen applied a profile (wrong main display on the first try). LazyScreen now checks the result for a few seconds and fixes it automatically. This also works for desktop profile shortcuts and the phone remote.

### Changed
- ♥ Once you have entered your donor code, the Settings window no longer shows anything about donations.

## 1.1.0 — December 2026

### New
- 📱 **Phone remote.** Control LazyScreen from your phone's browser, on the same Wi-Fi, with no app to install:
  - turn screens on and off, choose the main display, and *"Turn all screens on"* in one tap;
  - apply profiles, switch the sound output, change the power plan, power mode and sleep delays.
  
  Turn it on in ⚙ Settings → **Phone remote…**, scan the QR code with your phone, then click *Allow* on the PC. Tip: use *"Add to Home screen"* in the phone's browser to get an icon.
- 🔒 **Secure by design:**
  - it is **off by default**, and only answers devices on your local network;
  - pairing needs **both** the QR code shown on your screen **and** your OK on the PC;
  - each phone gets its own secret key, which never travels over the network: every command is signed, time-stamped and can't be replayed;
  - you can remove a phone at any time from the same window.
- ⏱️ **"Keep these settings?" question:** in ⚙ Settings you can now pick how long it waits before going back (5 to 60 seconds), or turn it off to keep changes right away.

### Notes
- The remote is very light: about 3 MB of memory and no measurable CPU while it waits, and nothing at all when it is off.
- Windows may ask you to allow LazyScreen through the firewall the first time you turn the remote on: say yes.

## 1.0.3 — December 2026

### New
- 🔽 **Collapsible sections.** Click a section title (Profiles, Screens, Sound output, Power, Windows) to fold it away with the little arrow. A folded section still shows a short summary (for example *"2 on of 3"* screens or the current sound output). LazyScreen remembers which sections you folded.
- ⚡ **New "Power" section**, with the usual Windows power options in one click:
  - **Power plan:** Power saver, Balanced, High performance (and any custom plan you have).
  - **Power mode** (Windows 10 / 11): Best power efficiency, Balanced, Best performance. Shown when the *Balanced* plan is active, because Windows only uses it there.
  - **Turn off screens after** and **Put the PC to sleep after:** pick a delay from 1 minute to 5 hours, or *Never*.
  - No administrator rights needed. On a laptop running on battery, the battery settings are changed, like in Windows.
- 🎬 **Profiles can save your power settings**, just like the sound output:
  - when you create a profile, tick *Include power settings*;
  - or right-click a profile → **Profile power settings**.
  
  Perfect for a *"Movie night"* profile that turns off sleep, or a *"Desk"* profile that goes back to normal. It also works from profile desktop shortcuts.

### Improved
- *Replace with current setup* keeps the profile's sound and power settings as they were.

## 1.0.2 — December 2026

### New
- 💬 **Send feedback from the app:** ⚙ Settings → *Send feedback / report a bug* opens a short form on GitHub (bug report or feature idea).
- 🗨️ **[Discussions](../../discussions) are open** for questions, help, or sharing your setup.

## 1.0.1 — December 2026

### Improved
- 💗 The donation banner now says it plainly: any donation removes it for good (donate → receive your code by email → enter it in ⚙ Settings).
- 🛡️ Safer settings: LazyScreen never overwrites your profiles if the settings file can't be read for a moment.
- ℹ️ New About window with a link to the GitHub page.

## 1.0.0 — December 2026

First public release 🎉
- Make the screen you are looking at the main display, in one click.
- Turn screens off and back on (they come back at their old place, resolution and refresh rate).
- Profiles with screens, layout, resolution, refresh rate, main display and sound output, plus desktop shortcuts.
- Move any window to another screen with live previews (even full-screen VLC), or bring them all here.
- Switch the sound output, the resolution and the refresh rate.
- Hot corner and rescue gesture, mouse only. English / French, dark interface, system tray icon.
