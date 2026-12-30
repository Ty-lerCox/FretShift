# Song Libraries, Custom Tours & Troubleshooting

Use this reference to configure song folders, understand fast startup caching, drop in custom 1-JSON tours, and resolve common Windows audio or controller issues.

![FretShift Unified 10-Foot Settings with 206 searchable options](assets/Screen_Settings10Ft.webp)

---

## Supported Song & Chart Formats

Add one or more root song directories under **`Settings -> Song Folders & Library`**. FretShift recursively indexes all standard community rhythm-game containers without modifying your files:

| Container Format | Supported Chart & Audio Files | Real Guitar Companion Path |
| :--- | :--- | :--- |
| **Unpacked Song Folder (`song.ini`)** | `notes.mid` / `notes.midi`, `notes.chart`, UltraStar `.txt`; multi-track stems (`song`, `guitar`, `bass`, `rhythm`, `keys`, `vocals`, `drums`, `crowd` in `.ogg`, `.opus`, `.mp3`, `.wav`) + `.yarground`/video/image backgrounds. | `<SongFolder>\realguitar.json` |
| **Packed `.sng` Single-File Package** | Self-contained Clone Hero / YARG `.sng` packages (never unpacked on disk). | `<Song.sng>.realguitar\realguitar.json` |
| **Rock Band `CON` / `LIVE` & `ExCON`** | Console `CON` packages and extracted `songs.dta` folders (`.mid`, `.mogg`, `.milo_xbox`, plus `upgrades.dta` Pro Guitar/Bass `.mid` upgrades). | `<PackFile>.realguitar\<SafeSongName>\realguitar.json` |

---

## Fast Startup Scanning & the `.rglinks` Cache

Large libraries (3,000+ songs or cloud-synced folders such as Google Drive / OneDrive) can stall traditional rhythm games if every folder is probed for custom sidecars on boot.

FretShift solves this with a lightweight **`.rglinks` sidecar file** stored right beside `songcache.bin`:

- **On QuickScan Startup:** FretShift reads `<songcache.bin>.rglinks` (a newline-delimited index of only the song folders that contain an active `realguitar.json`) and refreshes Real Guitar metadata in **under 5 ms** without touching the rest of the disk.
- **When Adding New Songs or `realguitar.json` Charts:** Open **`Settings -> Song Folders & Library`** and run **Rescan All** / **Full Scan** (or let the automatic background `.rglinks` refresh finish) so newly linked Real Guitar arrangements appear in the `Real Guitar` song filter.

---

## Save Data & Custom Content Locations

FretShift stores your persistent player accounts, per-song transpose overrides, custom drop-in tours, and forged gear inside Unity's local persistent data folder on Windows:

- **Development / Custom Build Channel:** `%LOCALAPPDATA%Low\YARC\YARG\dev\`
- **Release Channel:** `%LOCALAPPDATA%Low\YARC\YARG\release\`

*(Tip: Paste `%USERPROFILE%\AppData\LocalLow\YARC\YARG\` directly into the Windows File Explorer address bar to jump straight there.)*

| File / Folder | Purpose |
| :--- | :--- |
| **`accounts.db`** | SQLite database storing Player Accounts, Personal Wallets, Badges, Bands, Split Career XP, Tour gig clears, Owned Gear, and Forged Item records. |
| **`settings.json`** | Unified 10-Foot Settings configuration, audio drivers, and display presets. |
| **`song_transpose.json`** | Saved per-song Runtime Key Shift overrides (`-6` to `+6` semitones). |
| **`custom\tours\*.json`** | User drop-in 1-JSON tour definitions and built-in tour overrides. |
| **`forged\*.png`** | Locally rendered 1-of-1 AI Forge highways, guitar finishes, and enamel badges. |

---

## Building Custom 1-JSON Tours

You can create your own multi-gig Band Tour in minutes by saving a single `.json` file into:

```text
%LOCALAPPDATA%Low\YARC\YARG\dev\custom\tours\
```

- **New Tour:** Choose a unique `"Id"` (for example, `"indie_garage_circuit"`). FretShift loads it automatically on next boot under your chosen `"Category"`.
- **Override a Built-In Tour:** Match an existing `"Id"` from `<GameFolder>\YARG_Data\StreamingAssets\tours\*.json`. Malformed JSON files are safely skipped on boot so a typo never crashes the game.

### Annotated Custom Tour JSON Example

Save the example below as `indie_garage_circuit.json` inside `custom\tours\`:

```json
{
  "Version": 3,
  "Id": "indie_garage_circuit",
  "Name": "Midnight Garage · Indie Circuit",
  "Subtitle": "2-Gig Custom Club Run (2000s & 2010s Indie & Alternative)",
  "Description": "Start under buzzing neon lights and headline the downtown theater with your favorite indie rock tracks.",
  "Category": "Genre",
  "BandFormat": "Full Band",
  "Tags": ["indie", "alternative", "garage", "custom"],
  "DifficultyProgression": "Era 1 -> Era 2",
  "CompletionBonusCash": 1200,
  "CompletionBonusFans": 850,
  "CompletionForgeTokens": 1,
  "UnlockShopTag": "",
  "IsWager": false,
  "Gigs": [
    {
      "Id": "indie_gig1_basement_opener",
      "CampaignId": "indie_garage_circuit",
      "CampaignName": "Midnight Garage · Indie Circuit",
      "BandFormat": "Full Band",
      "VenueId": "fretshift_venue_01_coffeehouse",
      "VenueName": "Corner Brick Coffeehouse",
      "RequiredEra": 1,
      "Name": "1. Open Mic Warmup",
      "Description": "Two approachable indie cuts plus a player request encore.",
      "IsHeadliner": false,
      "IsWager": false,
      "WagerBuyIn": 0,
      "BonusCash": 350,
      "BonusFans": 200,
      "ForgeTokenReward": 0,
      "MinAverageStars": 3.0,
      "MinAveragePercent": 0.0,
      "Modifiers": [],
      "Slots": [
        {
          "Kind": "DynamicRule",
          "Label": "2000s Indie Opener",
          "PreferredGenres": ["Indie", "Alternative", "Rock"],
          "YearMin": 2000,
          "YearMax": 2015,
          "MinDifficulty": 1,
          "MaxDifficulty": 4,
          "PreferRealGuitar": false,
          "PreferOfficialSetlist": false
        },
        {
          "Kind": "BlindAudition",
          "Label": "Promoter's Mystery Pick"
        },
        {
          "Kind": "PlayerChoice",
          "Label": "Crowd Request Encore"
        }
      ]
    },
    {
      "Id": "indie_gig2_velvet_headliner",
      "CampaignId": "indie_garage_circuit",
      "CampaignName": "Midnight Garage · Indie Circuit",
      "BandFormat": "Full Band",
      "VenueId": "fretshift_venue_03_theater",
      "VenueName": "Downtown Velvet Theater",
      "RequiredEra": 2,
      "Name": "2. Velvet Theater Headliner",
      "Description": "Hold a 4.0-star band average with Label Scout watching.",
      "IsHeadliner": true,
      "IsWager": false,
      "WagerBuyIn": 0,
      "BonusCash": 650,
      "BonusFans": 420,
      "ForgeTokenReward": 1,
      "MinAverageStars": 4.0,
      "MinAveragePercent": 0.0,
      "Modifiers": ["LabelScout", "RowdyCrowd"],
      "Slots": [
        {
          "Kind": "RequiredSong",
          "Label": "Signature Opener",
          "RequiredTitle": "Your Song Title Here",
          "RequiredArtist": "Your Artist Name Here",
          "RequiredSourceHint": ""
        },
        {
          "Kind": "DynamicRule",
          "Label": "Up-Tempo Closer",
          "PreferredGenres": ["Indie", "Alternative"],
          "YearMin": 1995,
          "YearMax": 2026,
          "MinDifficulty": 3,
          "MaxDifficulty": 6,
          "PreferRealGuitar": true,
          "PreferOfficialSetlist": false
        }
      ]
    }
  ]
}
```

- **Valid `Category` values:** `"Featured"`, `"GameAndDlc"`, `"Genre"`, `"Decade"`, `"Artist"`, `"RealGuitar"`, `"Wager"`.
- **Valid `Slots[].Kind` values:** `"DynamicRule"` (matches your installed library automatically), `"RequiredSong"` (matches normalized `Title + Artist`, or lets you swap inline if missing), `"BlindAudition"` (unplayed surprise bonus), and `"PlayerChoice"` (open pick).
- **Valid `Modifiers[]` values:** `"RowdyCrowd"`, `"LabelScout"`, `"NoSafetyNet"`, `"AccuracyGate"`, `"BlindBonus"`.

---

## Audio, Microphone & Controller Troubleshooting

??? question "My ASIO interface or Rocksmith Real Tone Cable is silent or missing"
    1. Open **`Instruments & Audio`** (or **`Settings -> Sound & Real Guitar`**) and click **`Rescan Inputs`**.
    2. **Real Tone Cable (WASAPI):** In Windows Sound Settings (`mmsys.cpl` -> *Recording* tab -> *Rocksmith USB Guitar Adapter* -> *Properties*), ensure **Default Format** is `1 channel, 16 bit, 48000 Hz`, Input Level is `80` to `100`, and **Allow applications to take exclusive control** is checked. Close any DAW, browser tab, or standalone amp sim holding the cable open.
    3. **ASIO Interfaces (Focusrite, MOTU, Audient, Steinberg):** Install your manufacturer's native Windows ASIO driver (avoid generic `ASIO4ALL` wrappers when a native driver exists), pick the exact `Input Channel` your guitar is plugged into (for example, `Input 2 / Inst`), and set the ASIO buffer size to **`64` or `128` samples at `48 kHz`**.

??? question "Bluetooth headset microphones sound muffled, laggy, or drop game audio"
    When Windows opens the microphone on a standard **Bluetooth** headset, Bluetooth switches from high-quality stereo `A2DP` playback into bidirectional **Hands-Free Profile (`HFP`)** telephone mode (`8 kHz` / `16 kHz` mono with `100+ ms` of latency), crushing both vocal pitch accuracy and backing-track audio quality.

    **Fix:** Disable the Bluetooth headset's Hands-Free microphone in Windows Sound Settings and sing through a **wired USB microphone** (such as a Rock Band / Guitar Hero USB mic), an XLR mic connected to a USB audio interface, or a dedicated low-latency **2.4 GHz USB wireless dongle** mic.

??? question "Notes feel slightly early or late on my TV / soundbar"
    1. Enable **Game Mode** on your TV to eliminate 40 to 120 ms of HDMI video post-processing delay, and route audio over PCM stereo rather than Dolby Digital re-encoding if your soundbar adds DSP lag.
    2. Run the **`Interactive A/V Calibrator`** under **`Settings -> Calibration & General`**, then fine-tune per-device **Input Calibration (`-25` to `+25 ms`)** on individual wireless vs. wired controllers inside **`Instruments & Audio`**.

??? question "An Xbox / PlayStation gamepad keeps joining as a 5-fret guitar (or vice versa)"
    FretShift explicitly distinguishes **Menu-Only Gamepads** (for couch browsing without taking up a stage highway) from **Configured Instrument Rigs**. Open **`Instruments & Audio`**, select the device card, and click **`Remove`** so you are prompted cleanly (`Use as Menu Controller Only` vs. `Set Up as 5-Fret / Instrument Rig`) the next time you press **Start** on that controller. To reset tangled button mappings on an existing rig, open its card in **`Instruments & Audio`**, select **`Edit Input Bindings`**, and press **Yellow Fret (`Reset Defaults`)**.
