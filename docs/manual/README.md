# FretShift Player Manual

Minimalist, diagram-first documentation for FretShift (`https://ty-lercox.github.io/FretShift/`).

## Start Here

- **Quick Start** (`/`)
- **Gear & Buying Guide** (`instruments-and-audio/`)
- **Couch Co-Op** (`players-and-couch-coop/`)

## By Instrument Type

- **5-Fret Guitar (Lead & Rhythm)** (`five-fret-guitar/`)
- **Real Guitar (22-Fret)** (`real-guitar-setup/`)
- **Bass (5-Fret & Real Bass)** (`bass/`)
- **Drums & Pro Drums** (`drums/`)
- **Keys & Pro Keys** (`keys/`)
- **Vocals** (`vocals-and-transpose/`)

## Modes & Deep Dives

- **Transposing** (`real-guitar-transpose/`)
- **Tuning** (`real-guitar-detection/`)
- **Band Tour & Shop** (`band-tour-and-shop/`)
- **Online Co-Op** (`online-coop/`)
- **Charting** (`songs-and-troubleshooting/`)

## Local Build & Verification

Requires Python 3.10+ (standard library only):

```bash
python docs/manual/build_site.py --out site --check
```

Preview locally:

```bash
python -m http.server 8080 --directory site
```
