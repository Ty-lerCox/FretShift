# Real Guitar, Capo, Transpose & Intonation

FretShift treats **22-Fret Real Guitar and Real Bass** as first-class citizens alongside 5-fret instruments and vocals, combining sub-millisecond direct pitch detection, low-latency amp monitoring, native stem transposition, and smart capo intonation tooling.

---

## How Real Guitar 22 Works Under the Hood

### Direct Audio Detection (`RealGuitarNoteDetector`)

Instead of MIDI pickups, FretShift analyzes your raw electric or electro-acoustic string signal directly from a **Rocksmith Real Tone Cable (`WASAPI Exclusive`)** or **ASIO audio interface**:

- **Zero-Extra-Latency Detection Path:** Your raw dry guitar signal feeds **unshifted at `0 ms`** directly into `RealGuitarNoteDetector` (`4096`-sample spectral window, `2048`-sample YIN fundamental pitch tracker across `35` to `1400 Hz`), while visual hit sparks fire immediately upon string detection.
- **Single Notes & Legato:** Single-note hits combine YIN pitch tracking (`+/-0.5` semitone window) with pick-attack onset detection (`4.5 dB` rise above a `-55 dBFS` noise gate). Hammer-ons, pull-offs, and taps automatically bypass the pick-attack gate so smooth legato lines register cleanly.
- **Chords & the `+/-35c` Intonation Ceiling:** Full chords evaluate `45 ms` after pick attack (`170 ms` window), requiring at least **`75%` string quorum** and **`87%` harmonic chord purity** (total spectral energy explained by the chord's target pitches and overtones). Physically, that `87%` harmonic purity gate corresponds to roughly **`+/-35 cents`** of string intonation tolerance, which is why FretShift's **2-Step Tuner** and **Auto-Trim** explicitly guard against sharp capo pull.
- **Never-Mute Band Audio:** Missing a note on Real Guitar never cuts out the studio guitar stem; instead, FretShift plays a subtle adjustable string clunk so the groove stays intact.

### 5 Progressive Real Guitar Difficulty Tiers

Every `.json` arrangement linked via `realguitar.json` scales smoothly across 5 playable levels:

1. **`Beginner` (`0.00`):** Foundational downbeat root notes and open anchors.
2. **`Easy · Root Notes` (`0.25`):** Single-note hooks and simplified two-note shapes.
3. **`Medium · Core Chords` (`0.50`):** Primary rhythm chord changes and main riffs.
4. **`Hard · Simplified Solos` (`0.75`):** Full voicings and position shifts with streamlined fast runs.
5. **`Expert (All 22 Frets) · Full Tab` (`1.00`):** Complete note-for-note transcription across all 22 frets.

### Low-Latency Live Guitar Monitor (`Dry`, `CleanAmp`, `Crunch`, `Acoustic`)

When **Hear My Guitar** is enabled (`Settings -> Sound & Real Guitar`, Rig Editor, Stage Dock, or Pause Menu), FretShift routes your guitar through four selectable voicings (**`Dry`**, **`CleanAmp`** [`Clean Amp`], **`Crunch`**, and **`Acoustic`**). When a song is transposed (`-6` to `+6` st), a dedicated zero-allocation mono WSOLA pitch shifter (`~12.7 ms` at `48 kHz`) shifts *only* your monitored speaker/headphone tone so what you hear matches the band without adding a single millisecond of delay to note detection.

---

## How Real Guitar Runtime Transpose Works

When you shift a song's key from **`-6` to `+6` semitones** (or enable **`Stay in Standard E`** on an Eb / D-Standard song):

1. **Native BASS Stem Pitch-Shifting (`yarg_audio.dll`):** `BassPitchShiftDsp` shifts pitched melodic stems (`Song`, `Guitar`, `Bass`, `Rhythm`, `Keys`, `Vocals`) by `2^(semitones / 12)`.
2. **Unshifted, Sample-Aligned Drums:** `Drums` and `Crowd` stems are **never pitch-shifted**, and FretShift automatically delays them by the exact DSP latency sample count so snares and kicks stay phase-coherent and locked to the beat grid.
3. **Synchronized Vocals & Fretboard:** Vocal MIDI targets, Real Guitar pitch detection targets, and your Live Guitar Monitor shift together in lockstep.

---

## Song's Charted Capo: Drop-Pedal vs. Move Physical Capo

Many acoustic and indie songs are charted with a **Song's Charted Capo** (for example, `Capo Fret 4`). When a singer shifts the song's key in the Pre-Song Lobby, FretShift gives the guitarist **two clear ways** to handle that key change via the **`Move Physical Capo`** switch:

| Capo Mode | Pre-Song Lobby Setting | Physical Capo Action | What Your Headphones / Speakers Play | Best For |
| :--- | :--- | :--- | :--- | :--- |
| **`Keep Capo on Fret N (Drop Pedal)`** *(Default)* | `Move Physical Capo: Off` | **Leave your physical capo on the song's original charted fret `N`** (or open neck `0`). Never move it between key shifts. | Digital drop-pedal shifts your Live Guitar Monitor by the full song shift so you sound 100% in key. | Headphone / studio monitor players who want zero physical capo juggling when singers experiment with keys. |
| **`Move Physical Capo`** *(Opt-In Smart Capo)* | `Move Physical Capo: On` | **Slide your physical capo down the neck** (or take it off) to absorb downward key shifts physically first (`EffectiveCapo = max(0, OriginalCapo + shift)`). | Natural unshifted guitar tone (`0 st` monitor shift) whenever the physical capo move covers the key shift; digital drop-pedal covers only leftover downward semitones past open strings. | Living-room acoustic players or open-back amp players who hear their physical strings directly in the room. |

### Concrete Example: A `Capo 4` Song Shifted Across Keys

Suppose a song is originally charted at **`Capo Fret 4`** and you play the exact same charted chord shapes above the capo bar:

| Song Key Shift | Default: `Keep Capo on Fret 4 (Drop Pedal)` | Opt-In: `Move Physical Capo` (Smart Capo) |
| :--- | :--- | :--- |
| **`0 st` (Original Key)** | Physical Capo on **Fret 4** · Monitor Shift **`0 st`** | Physical Capo on **Fret 4** · Monitor Shift **`0 st`** |
| **`-2 st`** | Physical Capo stays on **Fret 4** · Monitor Shift **`-2 st`** | **Slide Physical Capo to Fret 2** · Monitor Shift **`0 st`** *(100% natural string pitch!)* |
| **`-4 st`** | Physical Capo stays on **Fret 4** · Monitor Shift **`-4 st`** | **Take Physical Capo OFF (Open Neck)** · Monitor Shift **`0 st`** *(100% natural open strings!)* |
| **`-6 st`** | Physical Capo stays on **Fret 4** · Monitor Shift **`-6 st`** | **Take Physical Capo OFF (Open Neck)** + Monitor Shift **`-2 st`** *(4 semitones absorbed physically by removing capo, remaining `-2 st` handled by Drop Pedal!)* |

*(Bonus: On uniformly detuned songs such as Eb Standard `-1 st` or D Standard `-2 st`, keeping **`Stay in Standard E`** enabled lets your physical guitar remain in Standard E `EADGBE` without retuning pegs!)*

---

## The 2-Step Guided Tuner & Capo Intonation Physics

Whenever your open tuning or physical `EffectiveCapo` changes, FretShift launches its **2-Step Pre-Song Guided Tuner**:

### Step 1: Open-String Tune BEFORE Clamping Your Capo
- Always tune all 6 **open strings** (`Low E` to `High e`) within **`+/-4.0 cents`** (`0.35s` lock) *before* clamping a capo on the neck.
- **Capo-Left-On Guard:** If you forget a capo on the neck from the previous song, FretShift detects the shifted raw fundamental immediately and warns: **`Sounds like a Capo is clamped on Fret N! Take capo OFF first.`**

### Step 2: 3-Second Post-Capo Strum Check & 1-Click Auto-Trim (`+/-30c`)
Once open strings are locked, FretShift prompts **`Clamp Capo on Fret N & Quick Strum`**:

1. Clamp your capo on Fret `N` and brush all 6 strings once (`~3 seconds`).
2. If 5 or more strings read inside the green **`[-15c, +20c]`** clean window for `0.65s`, the song starts automatically (`Capo Fret N Seated Cleanly`).

!!! tip "Why Capos Pull Strings Sharp (and Two Instant Fixes)"
    Spring and trigger capos press the strings down onto the fretboard wood behind the fret wire. Clamping a capo **too far back in the middle of the fret space** or clamping it at an angle stretches extra tension into the strings, routinely pulling an in-tune guitar **`+20c` to `+35c` sharp** (right against the `+/-35c` chord purity limit!).

    Whenever Step 2 detects strings sharper than **`+20c`** (or flatter than **`-15c`**), FretShift pauses auto-start and offers two instant solutions:

    - **Physical Re-Seat (Best Acoustic Fix):** Unclamp and seat the capo **straight down right behind Fret `N`'s metal fret wire** (never on top of the wire, and never halfway back), then press :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Clear & Re-Strum`)**.
    - **1-Click Digital Auto-Trim:** Press :material-circle:{ style="color: #FFD166" } **Yellow Fret (`Auto-Trim Capo Pitch (+Nc)`)**! FretShift measures your median capo cent pull (clamped safely within **`+/-30 cents`**) and trims pitch detection automatically so every chord scores cleanly without touching tuning pegs.

---

## On-Highway Capo Aids, Pitch Health HUD & 60s Capo Lab

- **3D Studio Gold Capo Bar & Fret Labels:** In gameplay, FretShift renders a 3D **Studio Gold Capo Bar** and dark rubber pad across Fret `N`, dims frets behind the capo, and frames first-position chords right above the bar. Toggle **`Capo-Relative Fret Numbers`** under **`Settings -> Sound & Real Guitar -> Gtr Highway`**:
  - **Default (`Off`):** Physical neck fret numbers are large (`5`, `6`, `7`) with relative hints (`(+1)`, `(+2)`, `(+3)`).
  - **Opt-In (`On`):** Capo-relative fret numbers are primary (`1`, `2`, `3`) with physical neck hints (`(5)`, `(6)`, `(7)`).
- **In-Song Rolling Pitch Health HUD:** Completely invisible (`0%` opacity) whenever your guitar is in tune. If string drift or capo tension pulls your rolling average **`+/-18 cents`** or more off pitch across multiple notes, a gentle top-right toast fades in (`Guitar reading +Nc sharp - check capo tension (Pause to auto-trim)`).
- **Pause Menu Chromatic Mini-Tuner:** Press **Start / Esc** mid-song to check live chromatic pitch (`Live Pitch: {Note} ({+/-N}c)`), switch `0 ms Amp Tone` (`Dry | Clean Amp | Crunch | Acoustic`), adjust `Guitar Monitor` (`0%` to `200%`), or click **`Auto-Trim Capo`** with zero restart required.
- **60-Second Interactive `Real Guitar & Capo Lab`:** Click **`60s Capo & Tuner Lab`** in the Pre-Song Lobby (or under **`Settings -> Sound & Real Guitar`**) anytime to walk through a 4-step, 60-second hands-on sandbox (`1. Plug In & Hear` -> `2. Open Tune` -> `3. Capo Intonation` -> `4. Drop-Pedal Lab` over a live 100 BPM chord groove).
