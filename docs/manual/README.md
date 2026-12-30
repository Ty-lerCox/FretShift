# FretShift Player Manual

Minimalist, diagram-first documentation for FretShift (`https://ty-lercox.github.io/FretShift/`).

## Topics

1. **Quick Start** (`/`)
2. **Instruments** (`instruments-and-audio/`)
3. **Couch Co-Op** (`players-and-couch-coop/`)
4. **Real Guitar** (`real-guitar-setup/`)
5. **Transposing** (`real-guitar-transpose/`)
6. **Tuning** (`real-guitar-detection/`)
7. **Vocals** (`vocals-and-transpose/`)
8. **Band Tour** (`band-tour-and-shop/`)
9. **Online Co-Op** (`online-coop/`)
10. **Charting** (`songs-and-troubleshooting/`)

## Local Build & Verification

Requires Python 3.10+ (standard library only):

```bash
python docs/manual/build_site.py --out site --check
```

Preview locally:

```bash
python -m http.server 8080 --directory site
```
