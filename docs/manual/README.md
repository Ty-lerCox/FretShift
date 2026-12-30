# FretShift Player Manual (v0.6)

Read the live 10-chapter illustrated handbook (with instant search and the interactive Real Guitar Transpose & Tablature Simulator):

**https://ty-lercox.github.io/FretShift/**

## Chapters

1. **Welcome & Quick Start** (`index`)
2. **Hardware Rigs & Audio Setup** (`instruments-and-audio/`)
3. **Players, Bands & Couch Co-Op** (`players-and-couch-coop/`)
4. **Real Guitar (1 of 3): Plug In, Detection & Audio Chain** (`real-guitar-setup/`)
5. **Real Guitar (2 of 3): Transposing Songs, Tablature & Digital Pitch Shift** (`real-guitar-transpose/`)
6. **Real Guitar (3 of 3): Tuner, Chord Detection & Live Pitch Tools** (`real-guitar-detection/`)
7. **Vocals, Auto-Fit & Live Key Shift** (`vocals-and-transpose/`)
8. **Band Tour, Wagers & 3D Gear Shop** (`band-tour-and-shop/`)
9. **Online Band Room (Direct Co-Op)** (`online-coop/`)
10. **Pro & Charter Corner** (`songs-and-troubleshooting/`)

## Local Build & Verification

Requires Python 3.10+ (standard library only, zero external packages):

```bash
python docs/manual/build_site.py --out site --check
```

To preview locally:

```bash
python -m http.server 8080 --directory site
```
