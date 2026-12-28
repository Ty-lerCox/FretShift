<p align="center">
  <img alt="FretShift — A YARG Fork" src="./Images/FretShift/README-header.webp" width="100%">
</p>

<p align="center">
  <strong>FretShift</strong> — <em>A YARG Fork</em>
</p>

<p align="center">
  <a href="https://fretshift.com">
    <img src="https://img.shields.io/badge/Website-fretshift.com-00D3FF?style=for-the-badge&labelColor=101726" alt="fretshift.com">
  </a>
  <a href="https://github.com/YARC-Official/YARG">
    <img src="https://img.shields.io/badge/Fork_of-YARG-22C55E?style=for-the-badge&labelColor=101726" alt="A YARG Fork">
  </a>
  <a href="REAL-GUITAR.md">
    <img src="https://img.shields.io/badge/Real_Guitar-Smart_Capo_%2B_Transpose-FACC15?style=for-the-badge&labelColor=101726" alt="Real Guitar & Runtime Transpose">
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-LGPL--3.0-94A3B8?style=for-the-badge&labelColor=101726" alt="LGPL-3.0 License">
  </a>
</p>

---

**FretShift** is a standalone open-source full-band rhythm game fork proudly built on **[YARG (Yet Another Rhythm Game)](https://github.com/YARC-Official/YARG)** and the Real Guitar work from **[extralifemike/YARG](https://github.com/extralifemike/YARG)**. It unifies classic 5-fret plastic instruments, drums, vocals, and **Real Guitar / Bass** under one roof—adding native per-song **Runtime Transpose**, **Smart Capo Subtraction**, persistent **Player Accounts & Co-op Bands**, **Classic Band Tour**, and a **Gear Shop**.

> [!NOTE]
> Looking for detailed Real Guitar audio/interface setup and arrangement specs? See **[REAL-GUITAR.md](REAL-GUITAR.md)**.

## ✨ What Makes FretShift Distinct

- **Native Per-Song Runtime Transpose (`-6 .. +6` semitones):** Shift any song in your library at runtime using `BassPitchShiftDsp` to fit your singer's vocal range. Pitched audio stems and vocal/harmony MIDI pitch targets shift cleanly while drum and crowd stems remain 100% unshifted and latency-synced—with zero duplicate song folders.
- **Real Guitar + Smart Capo Subtraction:** Play an authentic electric or acoustic guitar alongside plastic bandmates with a 5-stage progressive learning ladder (`Beginner → Expert`). Downward key shifts automatically absorb capo positions first (`effectiveCapo = max(0, origCapo + shift)`), scoring raw zero-latency guitar input while monitoring pitch-shifted audio in real time.
- **Persistent Player Accounts & Couch Co-op Bands:** Human player accounts (`accounts.db`) sit cleanly above hardware profiles (`profiles.json`) for 1-click couch co-op switching, dual-wielding (e.g., Real Guitar + Vocals on one account), personal Cash & Wallet Ledger, 41 Achievements, and equipable Flex Badges.
- **Classic Band Tour, Split Career & Gear Shop:** Progress through 4 eras (**Garage → Club Van → Arena Bus → Stadium Jet**) across classic full-band and guitar tour campaigns, earning separate **Arena Tour** (plastic showmanship) and **Session Pro** (real-instrument virtuoso) career ranks under one Band roof—plus Promoter Wager Gigs and unlockable highway/gem/badge cosmetics.

## 📸 In-Game Screenshots

*Built natively in Unity with FretShift's 10-foot Material You dark-obsidian UI—designed for couch co-op, 5-fret controller navigation, and mouse/keyboard alike.*

<p align="center">
  <img alt="FretShift Main Menu Hub with Active Band Preview and Seated Couch Lineup" src="./Images/FretShift/Screen_MainMenuHub.webp" width="100%">
  <br>
  <em>Main Menu Hub — Active Band Era progress, quick jump into Band Tour or Quickplay, and 4-seat couch co-op lineup dock.</em>
</p>

| Band Tour Hub — 5 Classic Campaigns & 33 Gigs | Promoter Wager Circuit — High-Stakes Showcases |
| :---: | :---: |
| <img alt="FretShift Band Tour Hub showing classic RB and GH campaign gigs" src="./Images/FretShift/Screen_BandTourHub.webp" width="100%"> | <img alt="FretShift Promoter Wager Circuit with cash buy-in and gig modifiers" src="./Images/FretShift/Screen_WagerCircuit.webp" width="100%"> |
| *Browse Rock Band & Guitar Hero tour campaigns, verify library readiness, swap setlists, and launch multi-song gigs.* | *Risk cash buy-ins against Rowdy Crowd, Label Scout & Fail-ON modifiers for huge Fan bursts and Forge Tokens.* |

## 🎨 Stage Noir Visual Identity

FretShift pairs a minimalist geometric **Highway-`F`** vector identity with our unified **Stage Noir & Anodized Precision** art direction—built around deep stage obsidian (`#070B14`–`#161E2E`), electric cyan (`#00D3FF`), spotlight gold (`#FACC15`), and virtuoso emerald (`#22C55E`).

<p align="center">
  <img alt="FretShift Stage Noir Splash Artwork" src="./Images/FretShift/Splash_Logo.webp" width="100%">
</p>

<p align="center">
  <img alt="FretShift Stage Noir Art Direction — Venue, Custom Guitar, Tour Van & Enamel Badge" src="./Images/FretShift/ArtDirection_Triptych.webp" width="100%">
</p>

## 📑 Table of Contents

- [✨ What Makes FretShift Distinct](#-what-makes-fretshift-distinct)
- [📸 In-Game Screenshots](#-in-game-screenshots)
- [🎨 Stage Noir Visual Identity](#-stage-noir-visual-identity)
- [👉 Anti-Piracy Disclaimer](#-anti-piracy-disclaimer)
- [🔨 Building from Source](#-building-from-source)
  - [Setup Instructions](#setup-instructions)
  - [Linux Controller Setup](#linux-controller-setup)
  - [Unity YAML Merge Tool](#unity-yaml-merge-tool)
- [🤝 Lineage, Upstream YARG & Credits](#-lineage-upstream-yarg--credits)
- [🛡️ License](#-license)
- [🧰 External Licenses](#-external-licenses)
- [📦 External Assets and Libraries](#-external-assets-and-libraries)

## 👉 Anti-Piracy Disclaimer

> [!IMPORTANT]
> **FretShift and upstream YARG stand firmly against all forms of piracy.** We neither support nor endorse piracy, as it is a violation of copyright law with serious legal consequences. Importable chart support—designed for community creators to share original work and for educational practice—does not justify or excuse piracy.
>
> FretShift **does not** distribute any ripped or pirated assets or music and never will.

## 🔨 Building from Source

### Branches
- **`daily-build`** *(default)* — Primary playable integration branch combining upstream `YARC-Official/YARG:dev`, Real Guitar + Native Runtime Transpose, and Accounts / Bands / Tour / Gear Shop.
- **`runtime-transpose`** — Clean feature branch rebased on `extralifemike/YARG:realguitar` for Real Guitar + Runtime Transpose upstreaming.

### Setup Instructions

> [!WARNING]
> Follow every step below—missing Git LFS assets, submodules, or NuGet package restoration will prevent the Unity project from compiling or launching cleanly.

1. Make sure you have [Blender](https://www.blender.org/) installed (required by Unity for importing `.blend` models even if you do not edit them).
2. Install [Git](https://git-scm.com/downloads) and [Git LFS](https://git-lfs.com) (`git lfs install`).
3. Clone FretShift recursively on the `daily-build` branch:
   ```bash
   git clone -b daily-build --recursive https://github.com/Ty-lerCox/FretShift.git
   ```
   - If LFS assets are missing after cloning, run `git lfs fetch && git lfs checkout`.
   - When pulling updates that change submodule pointers, run `git submodule update --init --recursive`.
4. Install **Unity `6000.3.5f2`** via [Unity Hub](https://unity.com/download) (free Personal license) and add the cloned folder via **Add project from disk**.
5. Install the [.NET SDK](https://dotnet.microsoft.com/en-us/download/visual-studio-sdks) (SDK, not just the runtime) to build `YARG.Core` and supporting native/managed projects.
6. Open the project in Unity. If prompted about Safe Mode on first launch, click **Ignore** so package restoration scripts can run.

   ![](Images/Contributing/unityignore.png)

7. Select **NuGet → Restore Packages** from the Unity top menu bar if packages do not restore automatically on startup.

### Linux Controller Setup

Linux builds require `hidapi` and `libudev` for HID instruments (such as PS3 and Wii controllers):

1. Install dependencies:
   - Debian / Ubuntu (`apt`): `sudo apt install libhidapi-hidraw0 libudev1`
   - Arch (`pacman`): `pacman -S hidapi systemd-libs`
   - Fedora (`dnf`): `dnf install hidapi systemd-libs`
2. Create `/etc/udev/rules.d/69-hid.rules` (must sort before `73-seat-late.rules`) containing:
   ```udev
   KERNEL=="hidraw*", TAG+="uaccess"
   ```
3. For Xbox 360 Wireless Adapters, optionally create `/etc/udev/rules.d/99-yarg-libusb.rules`:
   ```udev
   SUBSYSTEM=="usb", ATTR{idVendor}=="045e", ATTR{idProduct}=="0291", MODE="0666"
   SUBSYSTEM=="usb", ATTR{idVendor}=="045e", ATTR{idProduct}=="02a9", MODE="0666"
   SUBSYSTEM=="usb", ATTR{idVendor}=="045e", ATTR{idProduct}=="0719", MODE="0666"
   ```
   Xbox One instruments (such as Rock Band 4 guitars/drums or the PDP Riffmaster) use the [xone](https://github.com/dlundqvist/xone) kernel driver.
4. Reboot to apply udev rules.

### Unity YAML Merge Tool

For resolving Unity scene/prefab merge conflicts cleanly, configure `unityyamlmerge` in `.git/config`:

```ini
[merge]
    tool = unityyamlmerge
[mergetool "unityyamlmerge"]
    trustExitCode = false
    cmd = 'C:\\Program Files\\Unity\\Hub\\Editor\\6000.3.5f2\\Editor\\Data\\Tools\\UnityYAMLMerge.exe' merge -p "$BASE" "$REMOTE" "$LOCAL" "$MERGED"
```

## 🤝 Lineage, Upstream YARG & Credits

FretShift is built directly on the open-source foundation created by the **YARC / YARG** team and contributors, plus the Real Guitar engine work in **extralifemike/YARG**.

- **Official YARG Repository:** [YARC-Official/YARG](https://github.com/YARC-Official/YARG)
- **Official YARC Launcher & Free Official Setlist:** [YARC-Launcher Releases](https://github.com/YARC-Official/YARC-Launcher/releases/)
- **Real Guitar Fork Lineage:** [extralifemike/YARG](https://github.com/extralifemike/YARG)
- **Upstream YARG Community:**
  [Discord](https://discord.gg/sqpu4R552r) ·
  [YouTube](https://youtube.com/@yarggame) ·
  [Bluesky](https://bsky.app/profile/yarg.in) ·
  [Reddit](https://reddit.com/r/yarg) ·
  [Crowdin Localization](https://crowdin.com/project/yarglocalization)

## 🛡️ License

FretShift (like upstream YARG) is licensed under the [GNU Lesser General Public License v3.0](https://www.gnu.org/licenses/lgpl-3.0.en.html) (or later) — see [`LICENSE`](LICENSE) for details.

## 🧰 External Licenses

Libraries and assets packaged within the source tree retain their original licenses:

| Library / Asset | License |
| :--- | :--- |
| [NuGet for Unity](https://github.com/GlitchEnzo/NuGetForUnity) | [MIT](https://github.com/GlitchEnzo/NuGetForUnity/blob/master/LICENSE) |
| [Unity Standalone File Browser](https://github.com/gkngkc/UnityStandaloneFileBrowser) | [MIT](https://github.com/gkngkc/UnityStandaloneFileBrowser/blob/master/LICENSE.txt) |
| [Discord GameSDK](https://discord.com/developers/docs/game-sdk/sdk-starter-guide) | Licenseless |
| [Lucide](https://lucide.dev/) | [ISC](https://lucide.dev/license) |
| [Unbounded](https://fonts.google.com/specimen/Unbounded), [Barlow](https://fonts.google.com/specimen/Barlow), [Noto Sans Japanese](https://fonts.google.com/noto/specimen/Noto+Sans+JP), [Red Hat Display](https://fonts.google.com/specimen/Red+Hat+Display), and [Noto Sans Symbols 2](https://fonts.google.com/noto/specimen/Noto+Sans+Symbols+2) | [Open Font License](https://scripts.sil.org/cms/scripts/page.php?site_id=nrsi&id=OFL) |
| [PolyHaven](https://polyhaven.com/) | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| [BASS](https://www.un4seen.com/) | [Proprietary](https://www.un4seen.com/) (free for non-commercial use) |
| [Haukcode.sACN](https://github.com/HakanL/Haukcode.sACN) | [MIT](https://github.com/HakanL/Haukcode.sACN/blob/master/LICENSE) |
| [aperitif chatter.wav by soundslikewillem](https://freesound.org/s/449550/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |
| [Crowd after Encore.wav by soundslikewillem](https://freesound.org/s/193064/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |

## 📦 External Assets and Libraries

Additional libraries installed via NuGet, Unity Package Manager, or Git submodules:

| Link | Type | Use |
| :--- | :--- | :--- |
| [YARG.Core](https://github.com/Ty-lerCox/YARG.Core) *(fork of [YARC-Official/YARG.Core](https://github.com/YARC-Official/YARG.Core))* | Submodule | Core rhythm engine, Real Guitar, Runtime Transpose & replay backend |
| [PlasticBand](https://github.com/TheNathannator/PlasticBand) | Reference | Controller Support Info |
| [GuitarGame_ChartFormats](https://github.com/TheNathannator/GuitarGame_ChartFormats) | Reference | File Format Documentation |
| [PlasticBand-Unity](https://github.com/TheNathannator/PlasticBand-Unity) | Library | GH/RB Controller Support |
| [HIDrogen](https://github.com/TheNathannator/HIDrogen) | Library | Linux HID Controller Support |
| [EasySharpIni](https://www.nuget.org/packages/EasySharpIni/) | Library | Parsing `song.ini` Files |
| [DryWetMidi](https://github.com/melanchall/drywetmidi) | Library | Parsing `.mid` Files |
| [Minis](https://github.com/keijiro/Minis/tree/master) | Library | MIDI Input for Unity |
| [DOTween](https://github.com/Demigiant/dotween) | Library | Animation Utility |
| [UniTask](https://github.com/Cysharp/UniTask) | Library | Async Library |
| [unity-toolbar-extender](https://github.com/marijnz/unity-toolbar-extender/) | Library | Unity Editor Utility |
| [SoftMaskForUGUI](https://github.com/mob-sakai/SoftMaskForUGUI) | Library | UI Utility |
| [Unity-Dependencies-Hunter](https://github.com/AlexeyPerov/Unity-Dependencies-Hunter) | Library | Unity Editor Utility |
| [tmpro-dynamic-data-cleaner](https://github.com/STARasGAMES/tmpro-dynamic-data-cleaner) | Library | Prevent Git Change Spam |
| [openvat-unity](https://github.com/sharpen3d/openvat-unity.git) | Library | OpenVAT (Vertex Animated Textures) Support |
