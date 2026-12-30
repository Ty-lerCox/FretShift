# Welcome & Quick Start

![FretShift Banner](assets/README-header.webp)

**FretShift** is a standalone, open-source full-band rhythm game fork built on **[YARG (Yet Another Rhythm Game)](https://github.com/YARC-Official/YARG)** and the Real Guitar engine lineage from **[extralifemike/YARG](https://github.com/extralifemike/YARG)**. It brings **5-fret plastic instruments, Pro Drums, Pro Keys, Vocals & Harmonies, and 22-Fret Real Guitar / Bass** together inside a cohesive living-room 10-foot **Stage Noir** experience.

![FretShift Main Menu Hub with Active Career Card and 4-Seat Lineup Dock](assets/Screen_MainMenuHub.webp)

---

## Download & Portable Install (Windows x64)

FretShift ships as a **self-contained Windows x64 portable `.zip` archive** with no installer, background service, or administrator rights required:

1. Download the latest FretShift Windows x64 `.zip` release from **[GitHub Releases](https://github.com/Ty-lerCox/FretShift/releases)**.
2. Right-click the `.zip` archive, open **Properties**, check **Unblock** (if Windows SmartScreen marks the download), and extract it to a regular user folder such as `D:\Games\FretShift\` (avoid extracting inside `C:\Program Files\` so updates and logs stay permission-free).
3. Launch **`YARG.exe`**.

!!! tip "Your Existing Official YARG Save Data Stays Safe"
    FretShift stores its unified settings, player accounts (`accounts.db`), and per-song key shifts (`song_transpose.json`) under `%LOCALAPPDATA%Low\YARC\YARG\` using strictly additive database tables. Existing song folders work in place without modifying or unpacking your library.

---

## 2-Minute First-Song Checklist

1. **Add Your Song Folders:** From the Main Menu, navigate down to the quick-access row, open **`Settings -> Song Folders & Library`**, add your song directory (Clone Hero, YARG, `.sng`, or Rock Band `CON` packs), and let the fast scan index your tracks.
2. **Plug In & Seat Your Instrument:** Plug in your 5-fret guitar, e-drum kit, USB microphone, or Real Tone Cable / ASIO guitar interface. Click its **`Plugged In`** card on the bottom 4-seat Band Lineup strip (or press **Start** / :material-circle:{ style="color: #4D96FF" } **Blue Fret `Stage Dock`**) to take a seat.
3. **Pick Your Human Player Account:** Click your seat card (or press `Swap` in the Pre-Song Lobby) to select your personal **Player Account** or **`Play as Guest`**.
4. **Launch Your First Song:** Open **`Quickplay`**, pick a track, optionally click **`Auto-Fit Voice`** or adjust **`Runtime Key Shift` (`-6` to `+6` st)** in the Pre-Song Lobby, and press :material-circle:{ style="color: #2EC4B6" } **Green Fret (`Start Song Now`)**!

---

## 5-Fret Guitar, Keyboard & Mouse Navigation Legend

Every 10-foot screen in FretShift supports **5-fret controllers, drum pads, standard gamepads, keyboard hotkeys, and full mouse point-and-click / scroll wheel** simultaneously:

| Menu Action | 5-Fret Controller | Default Keyboard | Bound Keyboard Preset (`WASD`) | Mouse |
| :--- | :--- | :--- | :--- | :--- |
| **Confirm / Primary Action** | :material-circle:{ style="color: #2EC4B6" } **Green Fret** | ++1++ or ++enter++ | ++1++ | Left Click |
| **Back / Cancel** | :material-circle:{ style="color: #EF476F" } **Red Fret** | ++2++ or ++escape++ | ++2++ | Back Button / Click Back |
| **Context Action 1** *(Swap / Key / Filter)* | :material-circle:{ style="color: #FFD166" } **Yellow Fret** | ++3++ | ++3++ | Click Pill / Action |
| **Context Action 2** *(Stage Dock / Search / Category)* | :material-circle:{ style="color: #4D96FF" } **Blue Fret** | ++4++ | ++4++ | Click Pill / Tab |
| **Context Action 3** *(Gear Shop / Add / Sub-Tab)* | :material-circle:{ style="color: #FF9F1C" } **Orange Fret** | ++5++ | ++5++ | Click Pill / Sub-Tab |
| **Instruments / Join / Pause** | **Start** | ++space++ | ++enter++ | Click Seat / Menu |
| **Now Playing / Secondary** | **Select** | ++backspace++ | ++backspace++ | Click Now Playing Pill |
| **Navigate Lists & Values** | **Strum Up / Down** or **D-Pad** | ++arrow-up++ ++arrow-down++ ++arrow-left++ ++arrow-right++ | ++w++ ++a++ ++s++ ++d++ or Arrows | Hover + Scroll Wheel |
| **Quick Search / Artist Jump** | Context Fret *(see footer)* | ++tab++ (`Search`), ++f1++ (`Artist`) | ++tab++, ++f1++ | Click Search Bar |
| **Fast Value Step / Fast Scroll** | Hold Nav Direction | Hold ++shift++ + Arrows | Hold ++shift++ | Hold ++shift++ + Wheel |

*(Every screen displays its active 5-fret button legend along the bottom footer bar.)*

---

## Explore the Player Manual

<div class="fs-card-grid" markdown>

<div class="fs-card" markdown>
### [Instruments & Audio Setup](instruments-and-audio.md)
Why FretShift retired legacy "Profiles", Hardware Rigs vs. Player Accounts, ASIO & Real Tone Cable setup, USB mics, and calibration.
</div>

<div class="fs-card" markdown>
### [Players, Bands & Couch Co-Op](players-and-couch-coop.md)
Personal wallets, Note Speed, Vocal Range, 1-click Pass-the-Instrument swaps, Guest score isolation & Claim flow, and 8+ local rigs.
</div>

<div class="fs-card" markdown>
### [Real Guitar, Capo & Intonation](real-guitar-capo-guide.md)
22-fret detection, Drop-Pedal vs. Move Physical Capo, 2-step guided tuner, 1-click Auto-Trim (`+/-30c`), and the 60-second Capo Lab.
</div>

<div class="fs-card" markdown>
### [Vocals, Auto-Fit & Key Shift](vocals-and-transpose.md)
Vocal range presets (`Bass` to `Soprano`), 1-click Auto-Fit, live `-6` to `+6` st stem transposition, and live Singer Mute.
</div>

<div class="fs-card" markdown>
### [Band Tour, Wagers & Gear Shop](band-tour-and-shop.md)
Curated & auto-generated tours, Split Career XP, Promoter Wagers, live 3D `.yarginst` showroom, 6 playable 3D stages, and AI Forge.
</div>

<div class="fs-card" markdown>
### [Online Band Room (Co-Op)](online-coop.md)
Zero-account LAN, Tailscale, and Direct-IP co-op with `fretshift://` links, shared song badges, and 5 ms live audio streaming.
</div>

<div class="fs-card" markdown>
### [AI Charting & Real Guitar Tabs](ai-charting-workflow.md)
Reference-guided PDF + pYIN vocal charting, 5-tier `realguitar.json` tabs, and objective automated `YARG.Core` chart benchmarking.
</div>

<div class="fs-card" markdown>
### [Songs, Custom Tours & Fixes](songs-and-troubleshooting.md)
Supported song formats, `.rglinks` fast startup cache, drop-in 1-JSON custom tour templates, and ASIO / Bluetooth / binding fixes.
</div>

</div>
