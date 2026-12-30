# Vocals, Auto-Fit & Runtime Key Shift

Singing a song written four semitones above your natural passagio causes vocal strain and missed phrases. FretShift lets every singer store their personal **Vocal Range**, snap any song into their sweet spot with **1-Click Auto-Fit**, and shift full-band stems live from **`-6` to `+6` semitones** without degrading drum punch or desyncing guitarists.

---

## 1. Set Your Personal Vocal Range (`Bass` to `Soprano`)

Save your comfortable singing range once on your **Player Account** inside **`Players & Badges`** (also accessible from the **Stage Dock** vocal seat drawer or **`Settings -> Sound & Real Guitar -> Input & Mic`**).

Click the **`Vocal Range (1-Click Auto-Fit)`** preset pill to cycle all 6 standard voice types, or use the **`Low` (`- / +`)** and **`High` (`- / +`)** 1-semitone steppers to set a custom range anywhere from `A1` to `E6`:

| Vocal Range Preset | Note Span | MIDI Note Range | Typical Comfort Sweet Spot |
| :--- | :--- | :--- | :--- |
| **`Bass`** | `E2 to E3` | `40` to `52` | Deep low-register chest voice |
| **`Baritone`** | `G2 to G3` | `43` to `55` | Warm lower-mid male / low contralto chest range |
| **`Baritenor`** *(Default)* | `C3 to D4` | `48` to `62` | Versatile living-room chest/mix range for most casual singers |
| **`Tenor`** | `C3 to G4` | `48` to `67` | High male chest/mix & contemporary pop range |
| **`Alto`** | `F3 to F5` | `53` to `77` | Full alto / mezzo chest-to-head span |
| **`Soprano`** | `C4 to C6` | `60` to `84` | High soprano & bright upper-register melodies |

Because your Vocal Range lives on your **Player Account**, switching who holds the microphone via **1-Click Pass-the-Instrument** automatically updates Auto-Fit recommendations for the new singer!

---

## 2. 1-Click `Auto-Fit Voice` in the Pre-Song Lobby

Whenever you enter the **Pre-Song Lobby** on a song with pitched vocals, the top **`Vocal Range Fit`** tile evaluates all 13 semitone shifts (`-6` to `+6` st) against the seated vocalist's saved range (with octave-register awareness and highway pitch-clamp protection):

- **Improvement Available:** Displays **`{Current}% -> {Best}% ({+/-N} st)`** (`1-Click fits {Low} to {High}`). Click the tile once to apply that exact semitone shift!
- **Already Locked In:** Displays **`{Fit}% Optimal Fit`** (`Range {Low} to {High} locked`).
- **Rap / Unpitched Tracks:** Displays **`Talkies Only`** or **`Instrumental`** when key shifting does not affect pitched vocal scoring.

---

## 3. Live `-6` to `+6` Semitone Runtime Key Shift

You can also dial any key shift manually from **`-6` to `+6` semitones** in the Pre-Song Lobby using the **`- / +`** buttons, :material-circle:{ style="color: #FFD166" } **Yellow Fret (`Adjust Key Shift`)**, or the mouse scroll wheel:

- **Saved Per Song Automatically:** Your chosen shift is remembered per song in `song_transpose.json` (`0 st` restores `Original Key · 0 st`).
- **Full-Band Sync, Unshifted Drums:** Native `yarg_audio.dll` + BASS pitch-shifts all pitched stems (`Song`, `Guitar`, `Bass`, `Rhythm`, `Keys`, `Vocals`) while leaving **`Drums` and `Crowd` unshifted and sample-aligned** so kicks, snares, and cymbals never sound mushy or phasey.
- **Zero-Friction Guitar Sync:** 5-fret highways remain unchanged, while **22-Fret Real Guitar & Bass** sync automatically via **Drop-Pedal** (`Keep Capo on Fret N`, default) or **Smart Capo** (`Move Physical Capo`, opt-in). See [Real Guitar, Capo & Intonation](real-guitar-capo-guide.md) for details.

---

## 4. Pause-Menu Key Shift & Gig-Safe Quick Restart

Realized ten seconds into the first chorus that the song is still two semitones too high? You do not have to back out to the song list:

1. Press **Start** or ++escape++ to open the **Pause Menu**.
2. On the right-hand **`Runtime Key Shift`** card, click **`-`** or **`+`** (or press ++arrow-left++ / ++arrow-right++) to stage a new `-6` to `+6` st shift (and optionally toggle `Keep Capo` vs. `Move Physical Capo`).
3. Press :material-circle:{ style="color: #FFD166" } **Yellow Fret (`APPLY KEY (+/-N ST) & RESTART`)**. FretShift reloads the song stems and vocal chart in the new key immediately while **preserving your active Band Tour Gig or Promoter Wager run**.

*(Note: During Online Co-Op sessions, Runtime Key Shift is controlled by the Room Host and displays `Synced to Host` on client machines.)*

---

## 5. Live Singer / Guide Vocals Volume & Instant Mute

Whether you want the original artist singing full-volume beside you as a pitch guide or pure karaoke backing tracks so your own voice owns the room, FretShift gives you instant zero-restart control over the studio vocal stem:

- **In the Pre-Song Lobby:** Click the **`GUIDE VOCALS`** pill on the bottom launch bar to cycle **`GUIDE VOCALS: 100%`** -> **`50%`** -> **`25%`** -> **`MUTE`** before starting.
- **Mid-Song in the Pause Menu:** Use the **`Singer / Vocals`** slider (`0%` to `100%`) or click the 1-click **`Mute Singer` / `Unmute Singer`** pill on the **Live Studio Mix** card. Changes apply live to the audio mixer with **zero song restart required**.
