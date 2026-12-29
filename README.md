<p align="center">
  <img alt="FretShift - A YARG Fork" src="./Images/FretShift/README-header.webp" width="100%">
</p>

<p align="center">
  <strong>FretShift</strong>: <em>An independent open-source fork of YARG (Yet Another Rhythm Game), licensed under LGPL-3.0.</em>
</p>

<p align="center">
  <a href="https://fretshift.com">
    <img src="https://img.shields.io/badge/Website-fretshift.com-F5BC4E?style=for-the-badge&labelColor=151417" alt="fretshift.com">
  </a>
  <a href="https://github.com/YARC-Official/YARG">
    <img src="https://img.shields.io/badge/Fork_of-YARG-7FD6A0?style=for-the-badge&labelColor=151417" alt="A YARG Fork">
  </a>
  <a href="REAL-GUITAR.md">
    <img src="https://img.shields.io/badge/Real_Guitar-ASIO_%2B_Smart_Capo_%2B_Transpose-E5B567?style=for-the-badge&labelColor=151417" alt="Real Guitar, ASIO Monitor and Runtime Transpose">
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-LGPL--3.0-B8B2A8?style=for-the-badge&labelColor=151417" alt="LGPL-3.0 License">
  </a>
</p>

---

**FretShift** is a standalone open-source full-band rhythm game fork built on **[YARG (Yet Another Rhythm Game)](https://github.com/YARC-Official/YARG)** and the Real Guitar work from **[extralifemike/YARG](https://github.com/extralifemike/YARG)**. It unites 5-fret plastic instruments, drums, vocals, and **Real Guitar / Bass** inside a cohesive living-room 10-foot experience featuring **AAA UI v3**, **6 Playable 3D Tour Venues**, **Live ASIO Guitar Monitoring + Native Runtime Transpose**, **Searchable Band Tours**, **3D Gear Shop**, and **Direct-IP / Tailscale Online Co-Op**.

> [!NOTE]
> Looking for detailed Real Guitar audio/interface setup and arrangement specs? See **[REAL-GUITAR.md](REAL-GUITAR.md)**.

## What Makes FretShift Distinct

- **AAA UI v3 (Material 3 Expressive 10-Foot UI):** Built natively in Unity around a Warm Studio Obsidian (`#151417`) and Studio Gold (`#F5BC4E`) design language with GPU-SDF rounded surfaces, `Outfit` and `Plus Jakarta Sans` typography, 4-seat couch lineup dock, 206 searchable settings, and full 5-fret controller + mouse/keyboard navigation.
- **6 Playable 3D Band Tour Venues:** Bundled URP `.yarground` stages spanning your band's rise from *The Brick & Edison Coffeehouse* and *The Underground Brick Club* to *The Grand Velvet Proscenium*, *The Obsidian Truss Arena*, *Sunset Mainstage Open-Air*, and *World Legends Night Stadium*.
- **Real Guitar + Live ASIO Monitor + Native Runtime Transpose (`-6 .. +6` st):** Play 22-fret real guitar or bass with a 5-stage progressive learning ladder (`Beginner -> Expert`), direct ASIO live monitoring (0ms tone path + low-latency pitch shifter), automatic **Smart Capo Subtraction** (`effectiveCapo = max(0, origCapo + shift)`), and per-song **Runtime Transpose** across pitched stems and vocal MIDI targets while drums stay unshifted and sample-locked.
- **Modular & Auto-Generated Searchable Band Tours:** Play curated classic full-band and guitar campaigns or instantly search and generate custom tours from your local library, with persistent Player Accounts (`accounts.db`), Split Career tracks (*Arena Tour* vs *Session Pro*), Achievements, and Promoter Wager Circuits.
- **Contextual Tour-Gated Gear Shop & AI Forge:** Inspect and unlock live 3D `.yarginst` guitars, basses, and stage mics on an interactive studio turntable alongside unlockable venues, highway themes, fret gems, flex badges, and AI Forge rewards.
- **Direct-IP, LAN & Tailscale Online Co-Op:** Host or join friends' Band Rooms with `fretshift://join/...` invite links, automatic shared song-list sync, LAN discovery, and host-replicated Band Tour progression.

## In-Game Screenshots

*Captured live from FretShift's AAA UI v3 (Material 3 Expressive) Unity build.*

<p align="center">
  <img alt="FretShift Main Menu Hub with Active Career Card and 4-Seat Lineup Dock" src="./Images/FretShift/Screen_MainMenuHub.webp" width="100%">
  <br>
  <em>Main Menu Hub: Warm Studio Obsidian stage backdrop, Active Career progress card, and 4-seat local or online lineup dock.</em>
</p>

| Band Tour Hub | Gear Shop Studio (Live 3D Instruments) |
| :---: | :---: |
| <img alt="FretShift Active Band Tour Hub" src="./Images/FretShift/Screen_BandTourHub.webp" width="100%"> | <img alt="FretShift Gear Shop Studio with live 3D guitar showcase" src="./Images/FretShift/Screen_GearShopStudio.webp" width="100%"> |
| *Track multi-era tour progress, preview venue cards, swap songs inline, and launch multi-song gigs.* | *Browse tour-gated 3D `.yarginst` guitars, basses, mics, venues, highways, gems, badges, and AI Forge.* |

| Online Band Room | Unified 10-Foot Settings |
| :---: | :---: |
| <img alt="FretShift Online Band Room for Tailscale, LAN and Direct-IP co-op" src="./Images/FretShift/Screen_OnlineBandRoom.webp" width="100%"> | <img alt="FretShift Unified 10-Foot Settings with 206 searchable options" src="./Images/FretShift/Screen_Settings10Ft.webp" width="100%"> |
| *Share `fretshift://join/...` links over Tailscale, LAN, or Direct IP with automatic shared song-list sync.* | *Configure audio, Real Guitar ASIO monitoring, song folders, display, presets, and DMX across 206 searchable settings.* |

## Table of Contents

- [What Makes FretShift Distinct](#what-makes-fretshift-distinct)
- [In-Game Screenshots](#in-game-screenshots)
- [Anti-Piracy Disclaimer](#anti-piracy-disclaimer)
- [Building from Source](#building-from-source)
  - [Setup Instructions](#setup-instructions)
  - [Linux Controller Setup](#linux-controller-setup)
  - [Unity YAML Merge Tool](#unity-yaml-merge-tool)
- [Lineage, Upstream YARG & Credits](#lineage-upstream-yarg--credits)
- [License](#license)
- [External Licenses](#external-licenses)
- [External Assets and Libraries](#external-assets-and-libraries)

## Anti-Piracy Disclaimer

> [!IMPORTANT]
> **FretShift and upstream YARG stand firmly against all forms of piracy.** We neither support nor endorse piracy, as it is a violation of copyright law with serious legal consequences. Importable chart support, designed for community creators to share original work and for educational practice, does not justify or excuse piracy.
>
> FretShift **does not** distribute any ripped or pirated assets or music and never will.

## Building from Source

### Branches
- **`daily-build`** *(default)*: Primary playable integration branch combining upstream `YARC-Official/YARG:dev`, Real Guitar + Live ASIO Monitor + Native Runtime Transpose, AAA UI v3, 6 3D Tour Venues, Online Co-Op, and Accounts / Bands / Tour / Gear Shop.
- **`runtime-transpose`**: Clean feature branch rebased on `extralifemike/YARG:realguitar` for Real Guitar + Runtime Transpose upstreaming.

### Setup Instructions

> [!WARNING]
> Follow every step below: missing Git LFS assets, submodules, or NuGet package restoration will prevent the Unity project from compiling or launching cleanly.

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

7. Select **NuGet -> Restore Packages** from the Unity top menu bar if packages do not restore automatically on startup.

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

## Lineage, Upstream YARG & Credits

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

## License

FretShift (like upstream YARG) is licensed under the [GNU Lesser General Public License v3.0](https://www.gnu.org/licenses/lgpl-3.0.en.html) (or later). See [`LICENSE`](LICENSE) for full details.

## External Licenses

Libraries and assets packaged within the source tree retain their original licenses:

| Library / Asset | License |
| :--- | :--- |
| [NuGet for Unity](https://github.com/GlitchEnzo/NuGetForUnity) | [MIT](https://github.com/GlitchEnzo/NuGetForUnity/blob/master/LICENSE) |
| [Unity Standalone File Browser](https://github.com/gkngkc/UnityStandaloneFileBrowser) | [MIT](https://github.com/gkngkc/UnityStandaloneFileBrowser/blob/master/LICENSE.txt) |
| [Discord GameSDK](https://discord.com/developers/docs/game-sdk/sdk-starter-guide) | Licenseless |
| [Lucide](https://lucide.dev/) | [ISC](https://lucide.dev/license) |
| [Outfit](https://fonts.google.com/specimen/Outfit), [Plus Jakarta Sans](https://fonts.google.com/specimen/Plus+Jakarta+Sans), [Inter](https://fonts.google.com/specimen/Inter), [JetBrains Mono](https://fonts.google.com/specimen/JetBrains+Mono), [Unbounded](https://fonts.google.com/specimen/Unbounded), [Barlow](https://fonts.google.com/specimen/Barlow), [Noto Sans Japanese](https://fonts.google.com/noto/specimen/Noto+Sans+JP), [Red Hat Display](https://fonts.google.com/specimen/Red+Hat+Display), and [Noto Sans Symbols 2](https://fonts.google.com/noto/specimen/Noto+Sans+Symbols+2) | [Open Font License](https://scripts.sil.org/cms/scripts/page.php?site_id=nrsi&id=OFL) |
| [PolyHaven](https://polyhaven.com/) | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| [BASS](https://www.un4seen.com/) | [Proprietary](https://www.un4seen.com/) (free for non-commercial use) |
| [Haukcode.sACN](https://github.com/HakanL/Haukcode.sACN) | [MIT](https://github.com/HakanL/Haukcode.sACN/blob/master/LICENSE) |
| [aperitif chatter.wav by soundslikewillem](https://freesound.org/s/449550/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |
| [Crowd after Encore.wav by soundslikewillem](https://freesound.org/s/193064/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |

## External Assets and Libraries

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
