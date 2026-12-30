# Instruments & Audio Setup

Open **`Instruments & Audio`** from the Main Menu quick-access row (or press **Start** on the Main Menu) to configure physical controllers, microphones, Real Guitar audio interfaces, per-device calibration, and button bindings.

---

## Why FretShift Retired Legacy "Profiles"

Traditional rhythm games bundle **physical controller bindings** and **human player progression** into a single "Profile" object. On a real living-room couch, that design breaks down immediately: the moment two friends trade the plastic guitar and the microphone between songs, they either pollute each other's scores and note speeds or have to maintain duplicate `"Alex (Guitar)"`, `"Alex (Drums)"`, and `"Alex (Mic)"` profiles with redundant button bindings.

FretShift replaces legacy profiles with **two cleanly separated layers**:

| Layer | Where It Lives | What It Owns |
| :--- | :--- | :--- |
| **1. Configured Instruments (Hardware Rigs)** | **`Instruments & Audio`** | Physical USB/wireless controllers, vocal microphones, Real Tone Cable / ASIO channels, per-device Input Calibration (`ms`), Default Capo Policy, and button bindings. **Zero Player Accounts appear on this screen.** |
| **2. Player Accounts (Humans)** | **`Players & Badges`** | Human identity, Personal Wallet (`$`), Flex Badges, Split Career XP, personal Note Speed (`1` to `15`), Lefty Flip, Vocal Range Auto-Fit, and per-family preferred difficulty. |

At play time, you pair **any Human Player** with **any Hardware Rig** in 1 click on the **Stage Dock** or **Pre-Song Lobby** (see [Players, Bands & Couch Co-Op](players-and-couch-coop.md)).

---

## Live Hardware Rig Status Badges

Every configured rig in **`Instruments & Audio`** (and along the Main Menu bottom lineup strip) displays its real-time connection state:

| Status Badge | Main Menu Lineup Label | Meaning & 1-Click Action |
| :--- | :--- | :--- |
| **`Seat {N} · Ready`** (`Seated`) | `{PlayerName} · Seated` | Actively seated in the band lineup and ready to play. Click to open **Stage Dock** options. |
| **`Standby`** | `Plugged In` | Hardware is connected and verified, waiting on the rack. Click on the Main Menu to **seat in 1 click**, or press :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Toggle Seat`)** in `Instruments & Audio`. |
| **`Unplugged!`** *(Crimson)* | `Unplugged!` | A currently seated instrument lost its USB, wireless, or audio connection. Reconnect the cable or receiver to resume immediately. |
| **`Unplugged`** | `Unplugged · Check USB / Audio` | Previously configured rig whose hardware is currently powered off or unplugged. |
| **`Setup`** | `Needs Setup · Click to Assign` | Blank or newly created rig waiting for a physical controller, mic, or audio channel assignment. |

---

## Gamepad Menu-Only vs. Instrument Rig Prompt

Dedicated rhythm hardware (5-fret guitars, e-drum kits, Rocksmith Real Tone Cables, and wired USB microphones) **auto-provisions** a ready-to-play Hardware Rig automatically when plugged in.

Standard **Xbox / PlayStation gamepads** and general MIDI devices do *not* auto-clutter your instrument rack. Instead, pressing **Start** on an unclaimed gamepad pops up **`Controller Detected: {DeviceName}`**:

- **`Use as Menu Controller Only`:** Lets you browse songs and menus comfortably from the couch without creating a highway seat.
- **`Set Up as 5-Fret / Instrument Rig`:** Creates and seats a playable rig immediately and opens the Stage Dock.
- **`Open Instruments & Audio`:** Opens the full Hardware Rig Editor for custom setup.

---

## Setting Up Guitars, Drums, Keys & Microphones

Press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Add Instrument`)** in `Instruments & Audio` to add any detected unconfigured device (or create a blank rig), or press :material-circle:{ style="color: #2EC4B6" } **Green Fret (`Edit Instrument`)** on an existing card to open **`Edit Instrument · {RigName}`**.

=== "5-Fret Guitars, Pro Drums & Pro Keys"

    1. Choose the **Instrument Type**: `5-Fret Guitar / Bass`, `Pro Drums`, or `Pro Keys`.
    2. Press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Pick Controller`)** to assign the physical USB, wireless, or MIDI device.
    3. Press :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Edit Input Bindings`)** to open **`Controller & Input Bindings`**:
       - Use the top-right toggle (or :material-circle:{ style="color: #FF9F1C" } **Orange Fret**) to switch between **`Gameplay Bindings`** and **`Menu Navigation`**.
       - Press :material-circle:{ style="color: #2EC4B6" } **Green Fret** on any row to listen for an input (`Esc` cancels; click `X` to unbind; :material-circle:{ style="color: #FFD166" } **Yellow Fret** resets defaults).
       - Verify analog sensors using the live **`Live Whammy Axis`** (`0%` to `100%`) and **`Tilt Sensor Axis`** (`0` to `90 deg`) meters on the right column.

=== "USB & Audio Interface Microphones"

    1. Select or add a **`Vocals & Harmonies`** rig and press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Pick Vocal Mic`)**.
    2. Check the live **`-60` to `0 dBFS`** peak meter (`Silent` / `Idle` / `Active` / `Hot` above `-6 dBFS`) while singing at performance volume.
    3. On the **Stage Dock**, you can also click the vocal hardware card or press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`1-Click Mic / Input Switch`)** to cycle connected mics on the fly.

    !!! warning "Avoid Bluetooth Hands-Free (`HFP`) Headset Mics"
        Bluetooth headsets switch Windows audio into high-latency telephone mode (`HFP`) whenever their mic opens, adding `100+ ms` of vocal delay and degrading speaker quality. FretShift never auto-provisions Bluetooth mics and sorts them to the bottom of `Pick Vocal Mic` with a **`BT`** badge (`Bluetooth HFP (higher latency)`). Always use a **wired USB mic**, an **XLR audio interface mic**, or a dedicated **2.4 GHz USB dongle** mic.

---

## Real Guitar 22 Audio Inputs & Live Monitor Tones

Real Guitar (`Real Guitar 22`) listens directly to your electric or electro-acoustic guitar/bass string signal rather than button bindings. Select your Real Guitar rig and press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Guitar Audio` / `Pick Audio Input`)** to open **`Real Guitar Audio Input`**:

| Input Driver | Best For | Recommended Configuration |
| :--- | :--- | :--- |
| **`Auto` / `WASAPI`** | **Rocksmith Real Tone Cable** or plug-and-play USB guitar cables | Locks automatically onto a detected Real Tone Cable. Enable **Exclusive Mode** (`RealGuitarExclusive`) in **`Settings -> Sound & Real Guitar`** for lowest Windows latency, and select `Channel1`, `Channel2`, or `MonoSum` if using a 2-channel USB interface in WASAPI mode. |
| **`ASIO`** | Dedicated audio interfaces (Focusrite Scarlett, MOTU, Audient, Steinberg, Universal Audio) | Pick **`ASIO: {Driver} · In {Ch}`** matching your Hi-Z `Inst` jack (for example, `In 2` on a Scarlett Solo). ASIO guitar input works even when FretShift's speaker output uses regular Windows audio. Click **`Rescan Inputs`** anytime after plugging in hardware. |

### 0 ms Live Guitar Monitor Voicings

If you are playing through PC speakers or headphones without an external guitar amp, enable **Hear My Guitar** (`Monitor: On`) and click the **`Tone`** chip (in the Rig Editor, Stage Dock, Capo Lab, Pause Menu, or **`Settings -> Sound & Real Guitar`**) to cycle four low-latency monitor voicings:

- **`Dry`:** Uncolored direct instrument pickup signal.
- **`CleanAmp` (`Clean Amp`):** Warm studio tube-clean voicing with balanced cabinet body.
- **`Crunch`:** Responsive edge-of-breakup rock overdrive.
- **`Acoustic`:** Crisp body resonance tailored for strummed capo and open-chord tracks.

When you transpose a song (`-6` to `+6` st), FretShift automatically pitch-shifts your monitored headphone/speaker tone to match the band's new key while keeping raw pitch detection at `0 ms` extra delay!

---

## Input Calibration (`ms`) & Safe Rig Management

- **Per-Rig Input Calibration (`ms`):** Every rig in `Edit Instrument` has its own **`Input Calibration`** stepper (`-25, -15, -10, -5, 0, +5, +10, +15, +25 ms`) to compensate for subtle hardware differences (such as a Bluetooth 5-fret guitar alongside a wired e-drum kit). Set your TV/system baseline first using the **`Interactive A/V Calibrator`** under **`Settings -> Calibration & General`**.
- **Rename (`Yellow` Fret) & Duplicate:** Give each rig a clear living-room label (such as `"Sunburst Strat (ASIO In 2)"`, `"Riffmaster Wireless"`, or `"Shure Stage Mic"`), or click **`Duplicate`** to clone calibration settings onto a second controller.
- **Safe Removal (`Remove`):** Clicking **`Remove`** deletes *only* that hardware rig card and its button bindings. **Player Accounts, Personal Wallets, solo high scores, career XP, and unlocked Gear Shop items are never deleted.**
