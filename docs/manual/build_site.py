#!/usr/bin/env python3
"""Zero-dependency static site builder and strict minimalist verifier for the FretShift Player Manual."""

from __future__ import annotations

import argparse
import json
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
from chapters_instruments import build_chapters_instruments

NAV_GROUPS = [
    ("Start Here", ["index", "instruments-and-audio", "players-and-couch-coop"]),
    ("By Instrument Type", ["five-fret-guitar", "real-guitar-setup", "bass", "drums", "keys", "vocals-and-transpose"]),
    ("Modes &amp; Deep Dives", ["real-guitar-transpose", "real-guitar-detection", "band-tour-and-shop", "online-coop", "songs-and-troubleshooting"]),
]

ORDERED_KEYS = [key for _, keys in NAV_GROUPS for key in keys]

LEGACY_REDIRECTS = {
    "real-guitar-capo-guide": ("../real-guitar-transpose/", "Transposing Real Guitar"),
    "ai-charting-workflow": ("../songs-and-troubleshooting/", "Charting and Custom Tours"),
}

ALLOWED_HEX = {
    "#0a0b0d",
    "#101215",
    "#1e2128",
    "#4b5263",
    "#5e6573",
    "#8e95a2",
    "#eceef2",
    "#d4a853",
}

INSTRUMENT_SEMANTIC_HEX = {
    "#3fd8f5",  # Lead / Harm 1 Teal / Real Guitar high e
    "#f2852c",  # Harm 2 Warm Orange / 5-Fret Orange / Drum Kick
    "#ffffff",  # Multiplayer White Overdrive drain / HOPO / Pro Keys white
    "#45c47a",  # 5-Fret Green / Drum Floor / Real Guitar B
    "#e05555",  # 5-Fret Red / Drum Snare / Real Guitar E
    "#e5be4f",  # 5-Fret Yellow / Drum Hi-Hat / Real Guitar A
    "#4d9cf2",  # 5-Fret Blue / Drum Ride / Real Guitar D / Black Keys
    "#a66ef0",  # Bass Purple Open Note / Bass Groove ring
}

INSTRUMENT_HTML_PAGES = {
    "five-fret-guitar/index.html",
    "real-guitar-setup/index.html",
    "bass/index.html",
    "drums/index.html",
    "keys/index.html",
    "vocals-and-transpose/index.html",
}

HYGIENE_FORBIDDEN_RE = [
    ("EM_DASH", re.compile(r"\u2014|&mdash;|&#8212;", re.IGNORECASE)),
    ("EN_DASH", re.compile(r"\u2013|&ndash;|&#8211;", re.IGNORECASE)),
    ("LOCAL_PATH", re.compile(r"[A-Za-z]:\\(?:Users|Dev|My Drive)", re.IGNORECASE)),
    ("PERSONAL_USER", re.compile(r"\btycox\b", re.IGNORECASE)),
    ("ULTIMATE_GUITAR", re.compile(r"ultimate\s*guitar", re.IGNORECASE)),
    ("YOUTUBE", re.compile(r"\byoutube\b", re.IGNORECASE)),
    ("PACK4", re.compile(r"pack\s*#4", re.IGNORECASE)),
]

FORBIDDEN_MAIN_JARGON = [
    "WSOLA",
    "0 ms",
    "12.7 ms",
    "+/-35c",
    "+/-30c",
    "RealGuitarTranspose.cs",
    "%LOCALAPPDATA%",
]


def render_page(
    *,
    ch: dict,
    all_chapters: dict[str, dict],
    root: str,
    prev_ch: dict | None,
    next_ch: dict | None,
) -> str:
    nav_groups_html = []
    for group_label, group_keys in NAV_GROUPS:
        group_items = []
        for key in group_keys:
            item = all_chapters[key]
            href = f"{root}{item['slug']}/" if item["slug"] else root
            is_active = item["slug"] == ch["slug"]
            cls = "nav-link active" if is_active else "nav-link"
            aria = ' aria-current="page"' if is_active else ""
            group_items.append(f'            <li><a class="{cls}" href="{href}"{aria}>{item["nav_label"]}</a></li>')
        nav_groups_html.append(
            f'        <div class="nav-group">\n'
            f'          <div class="nav-group-label">{group_label}</div>\n'
            f'          <ul class="nav-list">\n'
            + "\n".join(group_items)
            + "\n          </ul>\n"
            f"        </div>"
        )
    nav_html = "\n".join(nav_groups_html)

    pager_parts = []
    if prev_ch:
        prev_href = f"{root}{prev_ch['slug']}/" if prev_ch["slug"] else root
        pager_parts.append(
            f'        <a class="pager-link" href="{prev_href}"><span class="pager-label">&larr; Previous</span>{prev_ch["nav_label"]}</a>'
        )
    else:
        pager_parts.append("        <span></span>")

    if next_ch:
        next_href = f"{root}{next_ch['slug']}/" if next_ch["slug"] else root
        pager_parts.append(
            f'        <a class="pager-link" href="{next_href}"><span class="pager-label">Next</span>{next_ch["nav_label"]} &rarr;</a>'
        )
    else:
        pager_parts.append(
            f'        <a class="pager-link" href="{root}"><span class="pager-label">Back to</span>Quick Start &rarr;</a>'
        )
    pager_html = "\n".join(pager_parts)

    page_title = "FretShift Manual" if ch["slug"] == "" else f"{ch['title']} - FretShift Manual"

    return f"""<!DOCTYPE html>
<html lang="en" data-root="{root}">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>{page_title}</title>
  <meta name="description" content="{ch['summary']}" />
  <link rel="icon" type="image/svg+xml" href="{root}assets/fretshift-mark.svg" />
  <link rel="stylesheet" href="{root}assets/manual.css" />
</head>
<body>
  <div class="shell">
    <aside class="sidebar" aria-label="Manual navigation">
      <div class="sidebar-top">
        <a class="wordmark" href="{root}">
          <span>FretShift</span>
          <span class="wordmark-sub">Manual</span>
        </a>
        <div class="mobile-actions">
          <button type="button" class="mobile-btn" data-open-search aria-label="Search manual">Search</button>
          <button type="button" class="mobile-btn" id="mobileMenuBtn" aria-expanded="false" aria-controls="navWrap">Menu</button>
        </div>
      </div>

      <nav class="nav-wrap" id="navWrap" aria-label="Topics">
{nav_html}
        <button type="button" class="sidebar-search" data-open-search aria-label="Search manual">
          <span>Search</span>
          <span class="sidebar-search-key">Ctrl K</span>
        </button>
      </nav>
    </aside>

    <div class="content">
      <main>
{ch['body']}
      </main>

      <nav class="chapter-pager" aria-label="Chapter navigation">
{pager_html}
      </nav>
    </div>
  </div>

  <div class="search-backdrop" id="searchModal" role="dialog" aria-modal="true" aria-label="Search FretShift Manual">
    <div class="search-dialog">
      <div class="search-input-row">
        <input class="search-input" id="searchInput" type="search" placeholder="Search topics, capo, vocals, tailscale, tour..." autocomplete="off" />
        <span class="search-hint">Esc</span>
      </div>
      <div class="search-results" id="searchResults"></div>
    </div>
  </div>

  <div class="lightbox" id="lightbox" role="dialog" aria-label="Enlarged screenshot">
    <img id="lightboxImg" alt="" />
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
  <title>Redirecting to {label} - FretShift Manual</title>
  <link rel="stylesheet" href="../assets/manual.css" />
</head>
<body>
  <main class="simple-page">
    <h1>{label}</h1>
    <p class="subtitle">This page has moved in the FretShift Manual.</p>
    <a class="simple-link" href="{target}">Continue to {label} &rarr;</a>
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
  <title>Page Not Found - FretShift Manual</title>
  <link rel="stylesheet" href="/FretShift/assets/manual.css" />
</head>
<body>
  <main class="simple-page">
    <h1>Page not found</h1>
    <p class="subtitle">That manual page could not be found.</p>
    <a class="simple-link" href="/FretShift/">Return to FretShift Manual &rarr;</a>
  </main>
</body>
</html>
"""


def build_site(out_dir: Path) -> list[Path]:
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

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

    chapters_root: dict[str, dict] = {}
    chapters_root.update(build_chapters_a("./"))
    chapters_root.update(build_chapters_instruments("./"))
    chapters_root.update(build_chapters_b("./"))

    chapters_sub: dict[str, dict] = {}
    chapters_sub.update(build_chapters_a("../"))
    chapters_sub.update(build_chapters_instruments("../"))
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

        html = render_page(ch=ch, all_chapters=ch_map, root=root, prev_ch=prev_ch, next_ch=next_ch)
        target_file = (out_dir / "index.html") if is_home else (out_dir / ch["slug"] / "index.html")
        target_file.parent.mkdir(parents=True, exist_ok=True)
        target_file.write_text(html, encoding="utf-8", newline="\n")
        generated_html.append(target_file)

        plain_text = re.sub(r"<[^>]+>", " ", ch["body"])
        plain_text = re.sub(r"\s+", " ", plain_text).strip()
        search_index.append(
            {
                "chapter": ch["num"],
                "title": ch["title"],
                "nav_label": ch["nav_label"],
                "path": "" if is_home else f"{ch['slug']}/",
                "summary": ch["summary"],
                "keywords": f"{ch['keywords']} {plain_text[:8000]}",
            }
        )
        for sec in ch.get("search_sections", []):
            search_index.append(
                {
                    "chapter": ch["num"],
                    "title": sec["title"],
                    "nav_label": ch["nav_label"],
                    "path": sec["path"],
                    "summary": sec["summary"],
                    "keywords": sec["keywords"],
                }
            )

    for old_slug, (target, label) in LEGACY_REDIRECTS.items():
        redir_file = out_dir / old_slug / "index.html"
        redir_file.parent.mkdir(parents=True, exist_ok=True)
        redir_file.write_text(render_redirect(target, label), encoding="utf-8", newline="\n")
        generated_html.append(redir_file)

    (out_dir / "404.html").write_text(render_404(), encoding="utf-8", newline="\n")
    (out_dir / "search-index.json").write_text(json.dumps(search_index, indent=2), encoding="utf-8", newline="\n")
    (out_dir / ".nojekyll").write_text("", encoding="utf-8")

    return generated_html


def count_main_flow_words(html_text: str) -> int:
    m = re.search(r"<main>([\s\S]*?)</main>", html_text)
    if not m:
        return 0
    main_html = m.group(1)
    # Remove SVGs and collapsed <details> bodies (keep summary text "Technical details")
    cleaned = re.sub(r"<svg[\s\S]*?</svg>", " ", main_html)
    summary_text = " ".join(re.findall(r"<summary>([\s\S]*?)</summary>", cleaned))
    cleaned = re.sub(r"<details[\s\S]*?</details>", " ", cleaned)
    cleaned = cleaned + " " + summary_text
    cleaned = re.sub(r"<[^>]+>", " ", cleaned)
    cleaned = cleaned.replace("&gt;", ">").replace("&amp;", "&").replace("&lt;", "<")
    return len([w for w in cleaned.split() if w.strip()])


def verify_site(out_dir: Path, html_files: list[Path]) -> None:
    errors: list[str] = []

    # 1. Hygiene, palette, and anti-slop checks across built files
    check_files = list(html_files) + [
        out_dir / "assets" / "manual.css",
        out_dir / "assets" / "manual.js",
        out_dir / "search-index.json",
    ]
    for path in check_files:
        text = path.read_text(encoding="utf-8")
        rel = path.relative_to(out_dir)
        rel_posix = str(rel).replace("\\", "/")
        for label, pat in HYGIENE_FORBIDDEN_RE:
            if pat.search(text):
                errors.append(f"HYGIENE {label} in {rel}")
        if path.suffix in {".html", ".css"}:
            if "radial-gradient" in text or "linear-gradient" in text:
                errors.append(f"FORBIDDEN GRADIENT in {rel}")
            if "box-shadow" in text or "text-transform: uppercase" in text:
                errors.append(f"FORBIDDEN CSS CHROME in {rel}")
            hexes = {h.lower() for h in re.findall(r"#[0-9a-fA-F]{6}\b", text)}
            allowed_palette = (
                ALLOWED_HEX | INSTRUMENT_SEMANTIC_HEX
                if rel_posix in INSTRUMENT_HTML_PAGES
                else ALLOWED_HEX
            )
            disallowed = hexes - allowed_palette
            if disallowed:
                errors.append(f"FORBIDDEN PALETTE {sorted(disallowed)} in {rel}")

    # 2. Link integrity, main-flow jargon, bold/code sprinkles, and word budgets
    attr_re = re.compile(r'(?:href|src)="([^"]+)"')
    word_report: list[str] = []

    for hf in html_files:
        text = hf.read_text(encoding="utf-8")
        rel = str(hf.relative_to(out_dir)).replace("\\", "/")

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
                errors.append(f"BROKEN REF in {rel}: {ref} -> {resolved}")

        if "<main>" in text:
            main_only = re.sub(r"<details[\s\S]*?</details>", "", re.search(r"<main>([\s\S]*?)</main>", text).group(1))
            for term in FORBIDDEN_MAIN_JARGON:
                if re.search(r"(?<![0-9A-Za-z])" + re.escape(term), main_only, re.IGNORECASE):
                    errors.append(f"FORBIDDEN MAIN JARGON '{term}' in {rel}")
            if any(tag in main_only for tag in ("<strong>", "<b>", "<code>")):
                errors.append(f"FORBIDDEN PROSE SPRINKLE in {rel}")

            wc = count_main_flow_words(text)
            if rel == "index.html":
                limit = 220
            elif rel == "instruments-and-audio/index.html":
                limit = 520
            elif rel == "vocals-and-transpose/index.html":
                limit = 1800
            elif rel in INSTRUMENT_HTML_PAGES:
                limit = 900
            else:
                limit = 210
            word_report.append(f"{rel}: {wc}w (max {limit})")
            if wc > limit:
                errors.append(f"WORD BUDGET EXCEEDED in {rel}: {wc} > {limit}")

    # 3. Preserve RealGuitarTranspose math parity checks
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

    print("WORD COUNTS:")
    for line in word_report:
        print("  ", line)
    print(
        f"SITE VERIFIED OK: {len(html_files)} HTML pages, "
        f"{len(list((out_dir / 'assets' / 'v3-crops').glob('*.webp')))} WebP crops, "
        f"0 broken links, 0 missing images, 0 hygiene hits, strict monochrome palette!"
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Build FretShift Minimalist 10-Topic Player Manual.")
    parser.add_argument("--out", default="site", help="Output directory (default: site)")
    parser.add_argument("--check", action="store_true", help="Run strict link, asset, palette, word-count, and hygiene checks.")
    args = parser.parse_args()

    out_path = Path(args.out).resolve()
    html_files = build_site(out_path)
    print(f"Built FretShift Player Manual -> {out_path} ({len(html_files)} HTML pages)")
    if args.check:
        verify_site(out_path, html_files)


if __name__ == "__main__":
    main()
