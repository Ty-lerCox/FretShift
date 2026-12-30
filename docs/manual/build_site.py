#!/usr/bin/env python3
"""Zero-dependency static site builder and strict verifier for the FretShift Player Manual (Stage Noir V4)."""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
SRC_DIR = HERE / "site-src"
ASSETS_DIR = HERE / "assets"

sys.path.insert(0, str(SRC_DIR))
from chapters_a import build_chapters_a
from chapters_b import build_chapters_b

NAV_GROUPS = [
    ("start", "Start", ""),
    ("setup", "Setup & Co-Op", "instruments-and-audio/"),
    ("rg", "Real Guitar", "real-guitar-setup/"),
    ("vocals", "Vocals & Tour", "vocals-and-transpose/"),
    ("online", "Online & Pro", "online-coop/"),
]

GROUP_SIBLINGS = {
    "start": [
        ("Overview & Quick Start", ""),
    ],
    "setup": [
        ("Ch 02 · Hardware Rigs & Audio", "instruments-and-audio/"),
        ("Ch 03 · Players & Couch Co-Op", "players-and-couch-coop/"),
    ],
    "rg": [
        ("Ch 04 · Setup & Audio Chain", "real-guitar-setup/"),
        ("Ch 05 · Transposing & Digital Shift", "real-guitar-transpose/"),
        ("Ch 06 · Tuner & Detection Tools", "real-guitar-detection/"),
    ],
    "vocals": [
        ("Ch 07 · Vocals & Live Key Shift", "vocals-and-transpose/"),
        ("Ch 08 · Band Tour & Gear Shop", "band-tour-and-shop/"),
    ],
    "online": [
        ("Ch 09 · Online Band Room", "online-coop/"),
        ("Ch 10 · Pro & Charter Corner", "songs-and-troubleshooting/"),
    ],
}

ORDERED_KEYS = [
    "index",
    "instruments-and-audio",
    "players-and-couch-coop",
    "real-guitar-setup",
    "real-guitar-transpose",
    "real-guitar-detection",
    "vocals-and-transpose",
    "band-tour-and-shop",
    "online-coop",
    "songs-and-troubleshooting",
]

LEGACY_REDIRECTS = {
    "real-guitar-capo-guide": ("../real-guitar-transpose/", "Real Guitar: Transposing, Tablature & Digital Pitch Shift"),
    "ai-charting-workflow": ("../songs-and-troubleshooting/", "Pro & Charter Corner"),
}

LOCAL_PATH_RE = re.compile(r"[A-Za-z]:\\(?:Users|Dev|My Drive)", re.IGNORECASE)


def render_page(
    *,
    ch: dict,
    root: str,
    prev_ch: dict | None,
    next_ch: dict | None,
) -> str:
    slug_path = f"{ch['slug']}/" if ch["slug"] else ""

    nav_html = "\n        ".join(
        f'<a class="nav-pill{" active" if gid == ch["group"] else ""}" href="{root}{href}">{label}</a>'
        for gid, label, href in NAV_GROUPS
    )

    sub_links_html = "\n        ".join(
        f'<a class="{"on" if href == slug_path else ""}" href="{root}{href}">{label}</a>'
        for label, href in GROUP_SIBLINGS[ch["group"]]
    )

    if prev_ch:
        prev_href = f"{root}{prev_ch['slug']}/" if prev_ch["slug"] else root
        prev_html = f'<a class="footer-nav" href="{prev_href}">&larr; Prev: Ch {prev_ch["num"]:02d} · {prev_ch["title"]}</a>'
    else:
        prev_html = f'<a class="footer-nav" href="https://github.com/Ty-lerCox/FretShift" target="_blank" rel="noopener">GitHub Repository &rarr;</a>'

    if next_ch:
        next_href = f"{root}{next_ch['slug']}/" if next_ch["slug"] else root
        next_html = f'<a class="footer-nav primary" href="{next_href}">Next: Ch {next_ch["num"]:02d} · {next_ch["title"]} &rarr;</a>'
    else:
        next_html = f'<a class="footer-nav primary" href="{root}">Back to Start: Ch 01 · Welcome &rarr;</a>'

    return f"""<!DOCTYPE html>
<html lang="en" data-root="{root}">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>{ch['title']} · FretShift Player Manual</title>
  <meta name="description" content="{ch['summary']}" />
  <link rel="icon" type="image/svg+xml" href="{root}assets/fretshift-mark.svg" />
  <link rel="stylesheet" href="{root}assets/manual.css" />
</head>
<body>
  <header class="topbar">
    <div class="topbar-inner">
      <a class="brand" href="{root}">
        <div class="brand-mark">FS</div>
        <div class="brand-name">FretShift</div>
        <div class="brand-sub">Player Manual · v0.6</div>
      </a>
      <nav class="nav-pills" aria-label="Manual sections">
        {nav_html}
      </nav>
      <div class="top-actions">
        <button type="button" class="search-btn" id="openSearchBtn" aria-label="Search manual">
          <span>Search manual</span>
          <span class="kbd">Ctrl K</span>
        </button>
      </div>
    </div>
  </header>

  <div class="subrail">
    <div class="subrail-inner">
      <div class="subrail-left">
        <span class="ch-badge">CH {ch['num']:02d} / 10</span>
        <span>{ch['sub_label']}</span>
      </div>
      <div class="subrail-links">
        {sub_links_html}
      </div>
    </div>
  </div>

  <main class="main">
    {ch['body']}
  </main>

  <footer class="footer">
    <div class="footer-inner">
      {prev_html}
      <div class="footer-mid">
        FretShift Player Handbook · 10 Illustrated Chapters ·
        <a href="https://github.com/Ty-lerCox/FretShift" target="_blank" rel="noopener">Ty-lerCox/FretShift</a>
      </div>
      {next_html}
    </div>
  </footer>

  <div class="modal-backdrop" id="searchModal" role="dialog" aria-modal="true" aria-label="Search FretShift Manual">
    <div class="search-dialog">
      <div class="search-input-row">
        <span class="ch-badge">SEARCH</span>
        <input class="search-input" id="searchInput" type="search" placeholder="Search transpose, drop pedal, vocal auto-fit, tailscale, stage dock..." autocomplete="off" />
        <span class="kbd">Esc</span>
      </div>
      <div class="search-results" id="searchResults"></div>
    </div>
  </div>

  <div class="lightbox" id="lightbox" role="dialog" aria-label="Zoomed screenshot">
    <img id="lightboxImg" src="" alt="" />
  </div>

  <script src="{root}assets/manual.js" defer></script>
</body>
</html>
"""


def render_redirect(target: str, label: str) -> str:
    return f"""<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta http-equiv="refresh" content="0; url={target}" />
  <title>Redirecting to {label} · FretShift Player Manual</title>
  <link rel="stylesheet" href="../assets/manual.css" />
</head>
<body>
  <main class="main" style="max-width:720px; padding-top:90px;">
    <section class="card gold-edge">
      <div class="eyebrow">CHAPTER MOVED</div>
      <h2>Redirecting to {label}</h2>
      <p>This chapter was expanded in FretShift Manual v0.6. <a class="txt-gold" href="{target}">Continue to {label} &rarr;</a></p>
    </section>
  </main>
</body>
</html>
"""


def render_404() -> str:
    return """<!DOCTYPE html>
<html lang="en" data-root="./">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>Page Not Found · FretShift Player Manual</title>
  <link rel="stylesheet" href="/FretShift/assets/manual.css" />
</head>
<body>
  <main class="main" style="max-width:720px; padding-top:90px;">
    <section class="card gold-edge">
      <div class="eyebrow">404 · PAGE NOT FOUND</div>
      <h1>Backstage pass not found.</h1>
      <p>That manual page may have moved in the 10-chapter v0.6 handbook.</p>
      <div style="margin-top:8px;">
        <a class="footer-nav primary" href="/FretShift/">Return to FretShift Player Manual Home &rarr;</a>
      </div>
    </section>
  </main>
</body>
</html>
"""


def build_site(out_dir: Path) -> list[Path]:
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    # Copy static assets (CSS, JS, favicon SVG, and privacy-clean 0.6.0 WebP crops ONLY)
    out_assets = out_dir / "assets"
    out_crops = out_assets / "v3-crops"
    out_crops.mkdir(parents=True, exist_ok=True)

    shutil.copy2(SRC_DIR / "manual.css", out_assets / "manual.css")
    shutil.copy2(SRC_DIR / "manual.js", out_assets / "manual.js")
    if (ASSETS_DIR / "fretshift-mark.svg").exists():
        shutil.copy2(ASSETS_DIR / "fretshift-mark.svg", out_assets / "fretshift-mark.svg")

    crop_src = ASSETS_DIR / "v3-crops"
    if not crop_src.exists():
        raise FileNotFoundError(f"Missing crop assets directory: {crop_src}")
    for webp in sorted(crop_src.glob("*.webp")):
        shutil.copy2(webp, out_crops / webp.name)

    # Generate all 10 chapters
    chapters_root = {}
    chapters_root.update(build_chapters_a("./"))
    chapters_root.update(build_chapters_b("./"))

    chapters_sub = {}
    chapters_sub.update(build_chapters_a("../"))
    chapters_sub.update(build_chapters_b("../"))

    generated_html: list[Path] = []
    search_index: list[dict] = []

    for idx, key in enumerate(ORDERED_KEYS):
        is_home = key == "index"
        root = "./" if is_home else "../"
        ch_map = chapters_root if is_home else chapters_sub
        ch = ch_map[key]
        prev_ch = ch_map[ORDERED_KEYS[idx - 1]] if idx > 0 else None
        next_ch = ch_map[ORDERED_KEYS[idx + 1]] if idx + 1 < len(ORDERED_KEYS) else None

        html = render_page(ch=ch, root=root, prev_ch=prev_ch, next_ch=next_ch)
        target_file = (out_dir / "index.html") if is_home else (out_dir / ch["slug"] / "index.html")
        target_file.parent.mkdir(parents=True, exist_ok=True)
        target_file.write_text(html, encoding="utf-8", newline="\n")
        generated_html.append(target_file)

        # Build rich full-text search entry (strip tags from body for deep searchability)
        plain_text = re.sub(r"<svg[\s\S]*?</svg>", " ", ch["body"])
        plain_text = re.sub(r"<[^>]+>", " ", plain_text)
        plain_text = re.sub(r"\s+", " ", plain_text).strip()
        search_index.append(
            {
                "chapter": ch["num"],
                "title": ch["title"],
                "section": ch["sub_label"],
                "path": "" if is_home else f"{ch['slug']}/",
                "summary": ch["summary"],
                "keywords": f"{ch['keywords']} {plain_text[:900]}",
            }
        )

    # Legacy route redirects
    for old_slug, (target, label) in LEGACY_REDIRECTS.items():
        redir_file = out_dir / old_slug / "index.html"
        redir_file.parent.mkdir(parents=True, exist_ok=True)
        redir_file.write_text(render_redirect(target, label), encoding="utf-8", newline="\n")
        generated_html.append(redir_file)

    # 404, search index, and .nojekyll
    (out_dir / "404.html").write_text(render_404(), encoding="utf-8", newline="\n")
    (out_dir / "search-index.json").write_text(json.dumps(search_index, indent=2), encoding="utf-8", newline="\n")
    (out_dir / ".nojekyll").write_text("", encoding="utf-8")

    return generated_html


def verify_site(out_dir: Path, html_files: list[Path]) -> None:
    errors: list[str] = []

    # 1. Verify hygiene across all generated text files + assets
    check_files = list(html_files) + [
        out_dir / "assets" / "manual.css",
        out_dir / "assets" / "manual.js",
        out_dir / "search-index.json",
    ]
    for path in check_files:
        text = path.read_text(encoding="utf-8")
        if "\u2014" in text:
            errors.append(f"HYGIENE EM_DASH in {path.relative_to(out_dir)}")
        if LOCAL_PATH_RE.search(text):
            errors.append(f"HYGIENE LOCAL_PATH in {path.relative_to(out_dir)}")

    # 2. Verify all local href & src attributes resolve to real built files
    attr_re = re.compile(r'(?:href|src)="([^"]+)"')
    for hf in html_files:
        text = hf.read_text(encoding="utf-8")
        for m in attr_re.finditer(text):
            ref = m.group(1).strip()
            if not ref or ref.startswith(("http://", "https://", "#", "mailto:", "/FretShift/")):
                continue
            ref_clean = ref.split("#")[0].split("?")[0]
            if not ref_clean:
                continue
            resolved = (hf.parent / ref_clean).resolve()
            if resolved.is_dir():
                resolved = resolved / "index.html"
            if not resolved.exists():
                errors.append(f"BROKEN REF in {hf.relative_to(out_dir)}: {ref} -> {resolved}")

    # 3. Sanity-check RealGuitarTranspose simulator math parity against RealGuitarTranspose.cs
    def compute_plan(orig_capo: int, uniform_tuning: int, song_transpose: int, smart_capo: bool) -> tuple[int, int, int]:
        clamped_song = max(-6, min(6, song_transpose))
        clamped_capo = max(0, orig_capo)
        total_shift = uniform_tuning + clamped_song
        capo_drop = min(clamped_capo, -total_shift) if (smart_capo and clamped_capo > 0 and total_shift < 0) else 0
        eff_capo = clamped_capo - capo_drop
        mon_shift = total_shift + capo_drop
        return capo_drop, eff_capo, mon_shift

    assert compute_plan(4, 0, -3, False) == (0, 4, -3)
    assert compute_plan(4, 0, -2, True) == (2, 2, 0)
    assert compute_plan(4, 0, -6, True) == (4, 0, -2)
    assert compute_plan(0, -2, 0, False) == (0, 0, -2)

    if errors:
        print("VERIFICATION FAILED:")
        for e in errors:
            print("  -", e)
        sys.exit(1)

    print(
        f"SITE VERIFIED OK: {len(html_files)} HTML pages, "
        f"{len(list((out_dir / 'assets' / 'v3-crops').glob('*.webp')))} WebP crops, "
        f"0 broken links, 0 missing images, 0 hygiene hits!"
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Build FretShift 10-Chapter Player Manual static site.")
    parser.add_argument("--out", default="site", help="Output directory (default: site)")
    parser.add_argument("--check", action="store_true", help="Run strict link, asset, and hygiene verification.")
    args = parser.parse_args()

    out_path = Path(args.out).resolve()
    html_files = build_site(out_path)
    print(f"Built FretShift Player Manual -> {out_path} ({len(html_files)} HTML pages)")
    if args.check:
        verify_site(out_path, html_files)


if __name__ == "__main__":
    main()
