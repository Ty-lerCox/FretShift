# AI-Assisted Song Charting & Real Guitar Tablature

FretShift supports a modern, reproducible charting architecture designed for community creators who want to turn **their own legally obtained audio files and high-quality sheet music or tablature in PDF format** into studio-grade full-band charts and 5-tier 22-fret Real Guitar arrangements.

!!! important "Respecting Artists & Copyright"
    FretShift never distributes copyrighted music, tabs, or ripped assets. Always build custom charts exclusively from your own legally purchased audio recordings and legally obtained sheet music or tablature PDFs for personal practice or licensed original releases.

---

## End-to-End Charting Pipeline Overview

A high-accuracy FretShift song package combines multi-track audio stems, a beat-locked MIDI chart (`notes.mid`), metadata (`song.ini`), and a 5-tier Real Guitar arrangement (`realguitar.json`):

1. **Stem Separation & Beat-Grid Tempo Anchoring:** Isolate clean instrument stems (`vocals.ogg`, `guitar.ogg`, `bass.ogg`, `drums.ogg`, and backing `song.ogg`) and anchor the MIDI `SyncTrack` tempo map directly to drum and percussive transients.
2. **Reference-Guided Vocal Charting (Sheet Music PDF + pYIN):** Fuse structured vocal notation from clean sheet-music PDFs with frame-level pYIN pitch tracking on the isolated vocal stem.
3. **5-Lane Neck-Flow & 5-Tier Real Guitar (`realguitar.json`):** Translate clean PDF tablature into ergonomic 5-lane fret highways and 5 progressive 22-fret Real Guitar tiers with explicit tuning and capo metadata.
4. **Objective Automated Benchmarking (`YARG.Core.dll` + Native DSP):** Grade every chart against deterministic pitch, ergonomic, capo-math, and audio pitch-shift metrics before loading it on stage.

---

## 1. Stem Separation & Tempo Map Anchoring

Every downstream chart track depends on a rock-solid beat grid:

- **Multi-Stem Isolation:** Separating a stereo master into isolated `vocals.ogg`, `guitar.ogg`, `bass.ogg`, `drums.ogg`, and remaining backing stems allows FretShift's native BASS stem mixer to mute, solo, and pitch-shift pitched instruments independently while leaving `drums.ogg` unshifted during Runtime Key Shift.
- **Transient-Locked `SyncTrack`:** Anchoring measure and beat markers to real drum onsets prevents cumulative tempo drift across live recordings, ensuring sustain tails, vocal phrase tubes, and overdrive phrases snap cleanly to musical subdivisions.

---

## 2. Reference-Guided Vocal Charting (Sheet Music + pYIN)

Pure blind pitch detection on an isolated vocal stem often hallucinates notes on breath noise, reverb tails, or background bleed, whereas raw vocal sheet-music PDFs capture exact intended pitches and lyrics but rarely match the micro-timing, expressive slides, or phrasing variations of the studio vocal take.

Combining both sources solves each failure mode:

- **Symbolic Pitch & Lyric Prior (PDF Notation):** Structured vocal notation extracted from clean sheet-music PDFs supplies true diatonic target pitches, syllable hyphenation, and phrase structure.
- **Acoustic Ground Truth (pYIN on `vocals.ogg`):** Frame-level **pYIN** probabilistic fundamental-frequency (`f0`) estimation tracks the singer's exact onset times, vibrato center, portamento slides (`+`), and phrase cutoffs on the isolated vocal stem.
- **Dynamic-Programming Alignment:** Aligning the PDF melody sequence against the pYIN pitch contour locks every lyric syllable and MIDI pitch tube to the exact millisecond the singer performs it on the recording, while flagging unvoiced percussion vocals (`#`) cleanly.

---

## 3. 5-Lane Neck-Flow & 5-Tier Real Guitar (`realguitar.json`)

Guitar and bass parts in FretShift span both classic 5-button plastic controllers and 22-fret real electric or acoustic instruments:

- **5-Lane Neck-Flow Ergonomics (`PART GUITAR` / `PART BASS`):** Translating pitch contours and chord voicings into 5 lanes (`Green` through `Orange`) using a neck-flow cost model keeps melodic runs intuitive, preserves chord density consistency, and steps difficulty down cleanly from `Expert` to `Hard`, `Medium`, and `Easy`.
- **5-Tier Stepped Real Guitar (`realguitar.json`):** High-quality PDF guitar and bass tablature compiles into FretShift's `"yarg-realguitar"` arrangement JSON format (`version: 1`) with explicit 6-string tuning offsets, physical `capo` fret metadata, optional `defaultTranspose`, and **5 progressive playable tiers** per phrase:

| Playable Difficulty | `RealGuitarTrackBuilder` Fraction | Musical Role on the Fretboard |
| :--- | :--- | :--- |
| **`Beginner`** | `0.00` (Level 0) | Sparse root notes and downbeat open anchors so first-day players lock in hand timing. |
| **`Easy`** | `0.25` | Simplified single-note melody hooks and two-note power/dyad shapes. |
| **`Medium`** | `0.50` | Core rhythm strumming patterns and primary riff phrases without rapid shifts. |
| **`Hard`** | `0.75` | Full chord voicings, hammer-ons/pull-offs, and position shifts with simplified fast ornaments. |
| **`Expert`** | `1.00` (`MaxLevel`) | Complete note-for-note transcription matching the source tablature. |

---

## Why Objective Automated Chart Benchmarking Stands Out

In traditional rhythm-game charting, quality control relies almost entirely on **subjective visual inspection** inside a chart editor or **playtesting by ear**. While human review is great for musical feel, manual inspection routinely misses subtle 30-cent vocal pitch drift, slightly off-grid phrase endings, awkward 5-lane hand stretches on lower difficulties, or broken `realguitar.json` capo math when a player transposes a song down `-4` semitones.

FretShift's automated **Chart Quality Benchmark & Validation Suite** (part of the upcoming public `FretShift-Tooling` and `YARG.Core` validation suite) turns chart QA into repeatable engineering by grading every song folder against four objective metrics:

1. **Vocal Pitch & Phrase Accuracy:** Compares charted `PART VOCALS` MIDI note tubes directly against frame-level **pYIN** pitch tracking on the isolated vocal stem (`vocals.ogg`) to measure median pitch error in semitones and cents alongside exact vocal phrase coverage.
2. **5-Lane Neck-Flow Ergonomics:** Audits hand-position jumps, chord shape consistency, sustain clearances, and difficulty density curves across `Easy`, `Medium`, `Hard`, and `Expert` so lower tiers never contain accidental Expert stretches.
3. **Real Guitar & Capo Math Verification (`YARG.Core.dll`):** Parses `notes.mid`, `song.ini`, and 5-tier `realguitar.json` directly through the real public `YARG.Core` parser DLL and verifies **Drop-Pedal (`Keep Capo on Fret N`)** and **Smart Capo (`Move Physical Capo`)** fret/MIDI offsets across multiple transpositions (`0`, `-2`, `-4`, and `-6` semitones).
4. **DSP Pitch-Shift Precision (`<= 15 cents`):** Measures live stem transposition accuracy in cents across `-2`, `-4`, `-5`, and `+2` semitone shifts directly through the native `yarg_audio.dll` + BASS audio pipeline, enforcing a strict `<= 15 cents` pitch accuracy budget while confirming drums remain unshifted and sample-aligned.

---

## Automated Validation with Public `YARG.Core` DLLs

Because FretShift's core parser and transposition math live in the open-source [`Ty-lerCox/YARG.Core`](https://github.com/Ty-lerCox/YARG.Core) submodule inside [`Ty-lerCox/FretShift`](https://github.com/Ty-lerCox/FretShift), community tool builders can compile `YARG.Core.dll` with the standard .NET SDK and validate generated charts headlessly before ever launching Unity:

```csharp
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Chart.RealGuitar;

// 1. Parse notes.mid or notes.chart with the exact in-game parser
var parseSettings = ParseSettings.Default;
SongChart chart = SongChart.FromFile(in parseSettings, @"path\to\SongFolder\notes.mid");

// 2. Load and link realguitar.json + 5-tier arrangement JSON
if (RealGuitarLink.TryLoad(@"path\to\SongFolder", out var rgLink))
{
    RealGuitarLinker.Apply(chart, rgLink);
    var arrangement = rgLink.FindArrangement(Instrument.ProGuitar_22Fret);

    // 3. Verify all 5 difficulty tiers build cleanly against the MIDI SyncTrack
    var track = RealGuitarTrackBuilder.Build(
        arrangement,
        Instrument.ProGuitar_22Fret,
        chart.SyncTrack,
        timeOffset: 0.0,
        timeScale: 1.0);

    // 4. Audit Drop-Pedal vs. Smart Capo transposition math across 0..-6 semitones
    foreach (int shift in new[] { 0, -2, -4, -6 })
    {
        var dropPlan  = RealGuitarTranspose.ComputeForArrangement(arrangement, shift, keepStandardTuning: true, smartCapoSubtraction: false);
        var smartPlan = RealGuitarTranspose.ComputeForArrangement(arrangement, shift, keepStandardTuning: true, smartCapoSubtraction: true);
    }
}
```

---

## Non-Destructive Audio Transposition Best Practices

When building your personal song library:

- **Keep Master Charts at Studio Pitch (`0 st`):** Author `notes.mid`, audio stems, and `realguitar.json` at the original recording's true key and physical capo fret.
- **Shift Live on Stage with Runtime Key Shift:** Use FretShift's in-game **Auto-Fit** or **`-6` to `+6` st Runtime Key Shift** (see [Vocals, Auto-Fit & Runtime Key Shift](vocals-and-transpose.md)) so any singer can shift the song non-destructively at runtime while Real Guitarists stay synced automatically.
- **Optional Offline Vocal-Range Masters:** If you prefer dedicated pre-shifted offline song folders for specific vocal ranges (such as `C3` to `D4`), apply formant-preserving offline pitch shifting (such as Rubber Band 4.0) exclusively to pitched stems while leaving `drums.ogg` unshifted and transposing `PART VOCALS` MIDI notes by the exact integer semitone delta.
