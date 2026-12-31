<p align="center">
  <img alt="FretShift - Open-source fork of YARG" src="./Images/FretShift/README-header.webp" width="100%">
</p>

<p align="center">
  <strong>FretShift</strong>: Open-source fork of <a href="https://github.com/YARC-Official/YARG">YARG</a>, licensed under <a href="LICENSE">LGPL-3.0</a>.
</p>

<p align="center">
  <a href="https://fretshift.web.app">
    <img src="https://img.shields.io/badge/Website_%26_Download-fretshift.web.app-F5BC4E?style=for-the-badge&labelColor=1c1b1f" alt="Website and Download">
  </a>
  <a href="https://github.com/Ty-lerCox/FretShift/releases/latest">
    <img src="https://img.shields.io/badge/Latest_Release-0.7.0-7FD6A0?style=for-the-badge&labelColor=1c1b1f" alt="Latest Release 0.7.0">
  </a>
  <a href="https://ty-lercox.github.io/FretShift/">
    <img src="https://img.shields.io/badge/Player_Manual-Guide-E5B567?style=for-the-badge&labelColor=1c1b1f" alt="Player Manual">
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-LGPL--3.0-B8B2A8?style=for-the-badge&labelColor=1c1b1f" alt="LGPL-3.0 License">
  </a>
</p>

---

**FretShift** is a free, open-source full-band rhythm game built on **[YARG (Yet Another Rhythm Game)](https://github.com/YARC-Official/YARG)** and the Real Guitar foundation from **[extralifemike/YARG](https://github.com/extralifemike/YARG)**. Plug in a real electric guitar or bass alongside 5-fret instruments, drums, keys, and dual vocal microphones, shift songs in real time to fit your voice, and take your band on tour locally or online.

## What FretShift Adds

- **Real Guitar & Plastic Instruments Together:** Play 22-fret real guitar or bass right alongside 5-fret guitars, drums, keys, and vocals, with live guitar monitoring and built-in amp tones.
- **Shift Any Song to Your Voice:** Move any song up or down in real time (`-6` to `+6` semitones) so singers stay in a comfortable range while guitarists keep playing in the right key, with drums unshifted.
- **Dual Vocals (2 Simultaneous Mics):** Sing together on two independent microphones with staggered pitch needles, per-mic Bleed Guard noise gates, and a pre-song Duet Range Fit helper.
- **Band Tours & Gear Shop:** Play curated campaigns or auto-generate band tours directly from the songs and artists in your library, unlocking 3D instruments, venues, highways, and badges as you play.
- **Online & Couch Co-Op:** Drop in locally with unlimited configured rigs or host and join friends over LAN, Direct IP, or Tailscale with `fretshift://` invite links and a classic over-the-track multiplayer menu.
- **Living-Room 10-Foot UI:** Clean dark interface designed for 5-fret guitars, controllers, and mouse or keyboard.

## Screenshots

| Dual Vocals & Full-Band Stage | Living-Room Main Menu |
| :---: | :---: |
| <img alt="FretShift live Dual Vocals and full-band stage" src="./Images/FretShift/Screen_DualVocals.webp" width="100%"> | <img alt="FretShift living-room main menu" src="./Images/FretShift/Screen_MainMenuHub.webp" width="100%"> |

| Band Tour Hub | 3D Gear Shop |
| :---: | :---: |
| <img alt="FretShift Band Tour Hub" src="./Images/FretShift/Screen_BandTourHub.webp" width="100%"> | <img alt="FretShift 3D Gear Shop" src="./Images/FretShift/Screen_GearShopStudio.webp" width="100%"> |

## Building from Source

1. Install [Git](https://git-scm.com/downloads), [Git LFS](https://git-lfs.com) (`git lfs install`), [Blender](https://www.blender.org/) (required by Unity for `.blend` model imports), and the [.NET SDK](https://dotnet.microsoft.com/en-us/download).
2. Clone the repository recursively on `daily-build`:
   ```bash
   git clone -b daily-build --recursive https://github.com/Ty-lerCox/FretShift.git
   ```
3. Install **Unity `6000.3.5f2`** via [Unity Hub](https://unity.com/download) and add the cloned folder from disk.
4. Open the project in Unity (if prompted about Safe Mode on first launch, choose **Ignore** so package restore scripts can run).
5. If NuGet packages do not restore automatically on startup, run **NuGet -> Restore Packages** from the Unity menu bar.

*Using HID guitar or drum controllers on Linux? Follow upstream YARG's [`hidapi` / `udev` setup steps](https://github.com/YARC-Official/YARG#linux-controller-setup).*

## Anti-Piracy Disclaimer

> [!IMPORTANT]
> **FretShift and upstream YARG stand firmly against all forms of piracy.** We neither support nor endorse piracy, which violates copyright law. Support for user-supplied chart formats exists for original community creations and personal music practice, and does not justify or excuse piracy. FretShift **does not** distribute ripped or pirated music or assets.

## Upstream Credits & License

FretShift is licensed under the **[GNU Lesser General Public License v3.0](https://www.gnu.org/licenses/lgpl-3.0.en.html)** (or later); see [`LICENSE`](LICENSE). Full credit for the core rhythm game engine and ecosystem goes to the upstream communities that made this fork possible:

- **Upstream YARG:** [YARC-Official/YARG](https://github.com/YARC-Official/YARG) and [YARC-Official/YARG.Core](https://github.com/YARC-Official/YARG.Core)
- **Official YARC Launcher & Free Setlist:** [YARC-Official/YARC-Launcher](https://github.com/YARC-Official/YARC-Launcher/releases/)
- **Real Guitar Foundation:** [extralifemike/YARG](https://github.com/extralifemike/YARG)
- **Real Guitar Notes:** [REAL-GUITAR.md](REAL-GUITAR.md) and the [FretShift Player Manual](https://ty-lercox.github.io/FretShift/)

<details>
<summary><strong>Third-Party Licenses &amp; Dependencies</strong></summary>

### External Licenses

Libraries and assets packaged within the source tree retain their original licenses:

| Library / Asset | License |
| :--- | :--- |
| [NuGet for Unity](https://github.com/GlitchEnzo/NuGetForUnity) | [MIT](https://github.com/GlitchEnzo/NuGetForUnity/blob/master/LICENSE) |
| [Unity Standalone File Browser](https://github.com/gkngkc/UnityStandaloneFileBrowser) | [MIT](https://github.com/gkngkc/UnityStandaloneFileBrowser/blob/master/LICENSE.txt) |
| [Discord GameSDK](https://discord.com/developers/docs/game-sdk/sdk-starter-guide) | Licenseless |
| [Lucide](https://lucide.dev/) | [ISC](https://lucide.dev/license) |
| [Google Fonts](https://fonts.google.com/) *(bundled UI, CJK, and symbol typefaces; individual `OFL.txt` notices included with font files)* | [Open Font License](https://scripts.sil.org/cms/scripts/page.php?site_id=nrsi&id=OFL) |
| [PolyHaven](https://polyhaven.com/) | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| [BASS](https://www.un4seen.com/) | [Proprietary](https://www.un4seen.com/) (free for non-commercial use) |
| [Haukcode.sACN](https://github.com/HakanL/Haukcode.sACN) | [MIT](https://github.com/HakanL/Haukcode.sACN/blob/master/LICENSE) |
| [aperitif chatter.wav by soundslikewillem](https://freesound.org/s/449550/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |
| [Crowd after Encore.wav by soundslikewillem](https://freesound.org/s/193064/) | [Attribution NonCommercial 4.0](https://creativecommons.org/licenses/by-nc/4.0/) |

### External Assets and Libraries

Additional libraries installed via NuGet, Unity Package Manager, or Git submodules:

| Link | Type | Use |
| :--- | :--- | :--- |
| [YARG.Core](https://github.com/Ty-lerCox/YARG.Core) *(fork of [YARC-Official/YARG.Core](https://github.com/YARC-Official/YARG.Core))* | Submodule | Core rhythm engine, Real Guitar, runtime pitch shifting, and replay backend |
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

</details>
