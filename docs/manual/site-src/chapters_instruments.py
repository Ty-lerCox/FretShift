"""Instrument-specific tiered guides: 5-Fret Guitar, Real Guitar, Bass, Drums & Pro Drums, Keys & Pro Keys."""

from __future__ import annotations

from chapters_a import MONO, SANS, details_block


def level_filter_html(label: str, jump_links: list[tuple[str, str]]) -> str:
    links_html = "\n".join(f'        <a href="{href}">{text}</a>' for href, text in jump_links)
    return (
        f'      <div class="level-bar" role="group" aria-label="Filter {label} guide by skill level">\n'
        '        <button type="button" class="level-btn active" data-level-filter="all" aria-pressed="true">All Levels</button>\n'
        '        <button type="button" class="level-btn" data-level-filter="basic" aria-pressed="false">Basic</button>\n'
        '        <button type="button" class="level-btn" data-level-filter="intermediate" aria-pressed="false">Intermediate</button>\n'
        '        <button type="button" class="level-btn" data-level-filter="advanced" aria-pressed="false">Advanced</button>\n'
        "      </div>\n\n"
        f'      <nav class="section-jumps" aria-label="{label} page sections">\n'
        f"{links_html}\n"
        "      </nav>"
    )


def shop_section(section_id: str, heading: str, intro: str, cards: list[dict]) -> str:
    cards_html = []
    for c in cards:
        featured_cls = " shop-card featured" if c.get("featured") else " shop-card"
        tag_cls = "shop-tag gold" if c.get("featured") else "shop-tag"
        tag_html = f'<span class="{tag_cls}">{c["tag"]}</span>' if c.get("tag") else ""
        cards_html.append(
            f'          <a class="{featured_cls.strip()}" href="{c["url"]}" target="_blank" rel="noopener noreferrer">\n'
            f'            <div class="shop-card-top">\n'
            f'              <span class="shop-name">{c["name"]}</span>\n'
            f'              {tag_html}\n'
            f"            </div>\n"
            f'            <div class="shop-desc">{c["desc"]}</div>\n'
            f'            <div class="shop-link-label">{c["domain"]} &rarr;</div>\n'
            f"          </a>"
        )
    joined = "\n".join(cards_html)
    return (
        f'      <section class="section-block" id="{section_id}" aria-labelledby="{section_id}-heading">\n'
        f'        <h2 id="{section_id}-heading">{heading}</h2>\n'
        f'        <p class="prose-note shop-intro">{intro}</p>\n'
        f'        <div class="shop-grid">\n'
        f"{joined}\n"
        f"        </div>\n"
        f"      </section>"
    )


def build_chapters_instruments(R: str) -> dict[str, dict]:
    """Return metadata and tiered HTML bodies for 5-Fret Guitar, Real Guitar, Bass, Drums, and Keys."""
    img = f"{R}assets/v3-crops"

    # ------------------------------------------------------------------
    # 5-Fret Guitar (Lead & Rhythm Guitar)
    # ------------------------------------------------------------------
    fg_controls = level_filter_html(
        "5-Fret Guitar",
        [
            ("#fg-highway", "Basic: Highway &amp; Roles"),
            ("#fg-skills", "Intermediate: HOPOs &amp; Strumming"),
            ("#fg-mastery", "Advanced: Anchoring &amp; Practice"),
            ("#fg-gear", "Where to Buy Gear"),
        ],
    )

    fg_gear = shop_section(
        "fg-gear",
        "Where to buy 5-Fret Guitar gear",
        "Modern wireless guitars work out of the box on PC with low-latency USB receivers. Official store pages open in a new tab.",
        [
            {
                "name": "Stage Tour",
                "tag": "Featured",
                "featured": True,
                "url": "https://stagetour.com",
                "domain": "stagetour.com",
                "desc": "Official Kramer Wireless Guitar Controller with Hall Effect click strum bar, rubber membrane frets, and full Band Kit bundles.",
            },
            {
                "name": "CRKD",
                "tag": "Featured",
                "featured": True,
                "url": "https://crkd.gg",
                "domain": "crkd.gg",
                "desc": "Officially licensed Gibson Les Paul (Pro and Encore editions) and Gibson SG controllers with rapid polling and swappable fret necks.",
            },
            {
                "name": "Turtle Beach / PDP",
                "tag": "Wireless",
                "url": "https://www.turtlebeach.com",
                "domain": "turtlebeach.com",
                "desc": "PDP Riffmaster wireless guitar controller with foldable neck and low-latency USB dongle for Xbox and PlayStation PC play.",
            },
            {
                "name": "RetroCultMods",
                "tag": "Adapters",
                "url": "https://shop.retrocultmods.com",
                "domain": "shop.retrocultmods.com",
                "desc": "V3 Wii Guitar Adapter and Revival solderless mechanical fret kits to upgrade classic Guitar Hero and Rock Band controllers.",
            },
        ],
    )

    fg_details = details_block(
        '          <p>Lead vs. Rhythm charts: on songs with separate tracks, pick <span class="tech-mono">FiveFretGuitar</span> (Lead) for melodies and solos, or switch to the Rhythm chart for steady chords and groove riffs.</p>\n'
        '          <p>Live track controls: open Pause or your multiplayer track overshell to adjust <span class="tech-mono">Note Speed</span> (<span class="tech-mono">1.0</span> to <span class="tech-mono">15.0</span>), toggle <span class="tech-mono">Lefty Flip</span>, or inspect input calibration (<span class="tech-mono">-25 ms</span> to <span class="tech-mono">+25 ms</span>).</p>\n'
        '          <p>Practice Studio shortcut: loop tough solos with pitch lock from <span class="tech-mono">50%</span> to <span class="tech-mono">95%</span> speed and Auto-Ramp (<span class="tech-mono">+5%</span> speed after every clean <span class="tech-mono">95%+</span> pass).</p>'
    )

    fg_body = f"""      <header class="page-header">
        <h1>5-Fret Guitar (Lead and Rhythm)</h1>
        <p class="subtitle">Master the classic 5-button controller highway, from first strums and chords to HOPOs, alt-strumming, and Star Power pathing.</p>
      </header>

{fg_controls}

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Learn the 5-lane highway, pick Lead or Rhythm, hold your fret hand comfortably, and strum in time with the Strike Line.</p>
        </div>

        <section class="section-block" id="fg-highway" aria-labelledby="fg-highway-heading">
          <h2 id="fg-highway-heading">Annotated 5-fret highway</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 318" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Annotated 5-Fret Guitar highway showing Green, Red, Yellow, Blue, and Orange lanes, Strike Line, standard strum gems, glowing HOPO notes, translucent Tap notes, sustain tails with Star Power glow, 2- and 3-note chords, 4x multiplier ring, and Overdrive bar">
              <!-- Outer panel divider -->
              <rect x="34" y="22" width="440" height="260" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />

              <!-- Highway perspective trapezoid -->
              <polygon points="154,36 354,36 444,244 64,244" fill="#101215" stroke="#4B5263" stroke-width="1.1" />

              <!-- 5 Lane dividers (G, R, Y, B, O) -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="194" y1="36" x2="140" y2="244" />
                <line x1="234" y1="36" x2="216" y2="244" />
                <line x1="274" y1="36" x2="292" y2="244" />
                <line x1="314" y1="36" x2="368" y2="244" />
              </g>

              <!-- Beat lines -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="138" y1="74" x2="370" y2="74" />
                <line x1="118" y1="120" x2="390" y2="120" />
                <line x1="94" y1="176" x2="414" y2="176" />
              </g>

              <!-- Star Power Phrase bar highlight -->
              <line x1="124" y1="106" x2="384" y2="106" stroke="#D4A853" stroke-width="1.2" stroke-dasharray="3 3" />

              <!-- Sustain tail + Star Power whammy glow on Blue lane -->
              <line x1="292" y1="74" x2="314" y2="142" stroke="#D4A853" stroke-width="11" stroke-linecap="round" opacity="0.28" />
              <line x1="292" y1="74" x2="314" y2="142" stroke="#4D9CF2" stroke-width="4.5" stroke-linecap="round" />

              <!-- Strike Line -->
              <line x1="60" y1="226" x2="448" y2="226" stroke="#ECEEF2" stroke-width="1.8" />
              <!-- 5 Fret receptors -->
              <circle cx="106" cy="226" r="10.5" fill="#0A0B0D" stroke="#45C47A" stroke-width="2" />
              <circle cx="180" cy="226" r="10.5" fill="#0A0B0D" stroke="#E05555" stroke-width="2" />
              <circle cx="254" cy="226" r="10.5" fill="#0A0B0D" stroke="#E5BE4F" stroke-width="2" />
              <circle cx="328" cy="226" r="10.5" fill="#0A0B0D" stroke="#4D9CF2" stroke-width="2" />
              <circle cx="402" cy="226" r="10.5" fill="#0A0B0D" stroke="#F2852C" stroke-width="2" />

              <!-- Standard Strum Note (3-note chord: G + R + Y near strike line) -->
              <g>
                <circle cx="122" cy="188" r="9.5" fill="#45C47A" stroke="#0A0B0D" stroke-width="1.5" />
                <circle cx="188" cy="188" r="9.5" fill="#E05555" stroke="#0A0B0D" stroke-width="1.5" />
                <circle cx="254" cy="188" r="9.5" fill="#E5BE4F" stroke="#0A0B0D" stroke-width="1.5" />
                <line x1="122" y1="188" x2="254" y2="188" stroke="#ECEEF2" stroke-width="1.2" opacity="0.5" />
              </g>

              <!-- HOPO Note (glowing white center cap on Red + Yellow) -->
              <circle cx="204" cy="144" r="9" fill="#E05555" stroke="#FFFFFF" stroke-width="2" />
              <circle cx="204" cy="144" r="3.8" fill="#FFFFFF" />
              <circle cx="314" cy="142" r="9" fill="#4D9CF2" stroke="#D4A853" stroke-width="2" />
              <circle cx="314" cy="142" r="3.4" fill="#FFFFFF" />

              <!-- Tap Note (translucent dashed ring on Orange) -->
              <circle cx="364" cy="96" r="8.5" fill="#101215" stroke="#F2852C" stroke-width="2" stroke-dasharray="2.5 2" />
              <circle cx="364" cy="96" r="3.5" fill="#F2852C" />

              <!-- Single Strum Note on Green -->
              <circle cx="152" cy="112" r="7.5" fill="#45C47A" stroke="#0A0B0D" stroke-width="1.3" />

              <!-- Lane color letter key below receptors -->
              <g font-family="{MONO}" font-size="10.5" font-weight="600" text-anchor="middle">
                <text x="106" y="264" fill="#45C47A">G</text>
                <text x="180" y="264" fill="#E05555">R</text>
                <text x="254" y="264" fill="#E5BE4F">Y</text>
                <text x="328" y="264" fill="#4D9CF2">B</text>
                <text x="402" y="264" fill="#F2852C">O</text>
              </g>

              <!-- Right-side clear legend -->
              <g font-family="{SANS}">
                <text x="498" y="48" fill="#ECEEF2" font-size="12.5" font-weight="500">Legend</text>

                <!-- Sustain + SP Glow -->
                <line x1="500" y1="74" x2="526" y2="74" stroke="#D4A853" stroke-width="9" stroke-linecap="round" opacity="0.3" />
                <line x1="500" y1="74" x2="526" y2="74" stroke="#4D9CF2" stroke-width="3.5" stroke-linecap="round" />
                <text x="538" y="72" fill="#ECEEF2" font-size="11.5" font-weight="500">Sustain + Whammy Glow</text>
                <text x="538" y="86" fill="#8E95A2" font-size="10">Whammy golden tails for extra SP</text>

                <!-- Tap note -->
                <circle cx="513" cy="116" r="7" fill="#101215" stroke="#F2852C" stroke-width="2" stroke-dasharray="2.5 2" />
                <circle cx="513" cy="116" r="2.8" fill="#F2852C" />
                <text x="538" y="114" fill="#ECEEF2" font-size="11.5" font-weight="500">Tap Note</text>
                <text x="538" y="128" fill="#8E95A2" font-size="10">Fret anytime without strumming</text>

                <!-- HOPO note -->
                <circle cx="513" cy="156" r="7" fill="#E05555" stroke="#FFFFFF" stroke-width="1.8" />
                <circle cx="513" cy="156" r="2.8" fill="#FFFFFF" />
                <text x="538" y="154" fill="#ECEEF2" font-size="11.5" font-weight="500">HOPO (Hammer-On / Pull-Off)</text>
                <text x="538" y="168" fill="#8E95A2" font-size="10">No strum needed during active combo</text>

                <!-- Strum & Chords -->
                <circle cx="505" cy="196" r="6" fill="#45C47A" />
                <circle cx="520" cy="196" r="6" fill="#E05555" />
                <text x="538" y="194" fill="#ECEEF2" font-size="11.5" font-weight="500">Strum Notes &amp; Chords</text>
                <text x="538" y="208" fill="#8E95A2" font-size="10">Hold 1, 2, or 3 frets and strum</text>

                <!-- Strike Line -->
                <line x1="498" y1="234" x2="528" y2="234" stroke="#ECEEF2" stroke-width="2" />
                <text x="538" y="232" fill="#ECEEF2" font-size="11.5" font-weight="500">Strike Line</text>
                <text x="538" y="246" fill="#8E95A2" font-size="10">Strum as gems cross the bar</text>

                <!-- Multiplier + Overdrive -->
                <line x1="498" y1="262" x2="706" y2="262" stroke="#1E2128" stroke-width="1" />
                <circle cx="514" cy="284" r="14" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.8" />
                <text x="514" y="288" fill="#ECEEF2" font-family="{MONO}" font-size="10.5" font-weight="600" text-anchor="middle">4x</text>
                <rect x="540" y="278" width="166" height="12" rx="6" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
                <rect x="542" y="280" width="96" height="8" rx="4" fill="#D4A853" />
                <text x="623" y="305" fill="#8E95A2" font-size="10" text-anchor="middle">Overdrive / Star Power (50%+ activates)</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Lead vs. Rhythm Guitar</div>
              <div class="extra-desc">Lead plays main riffs, single-note melodies, and solos. Rhythm focuses on chord progressions and steady backing grooves, making it great for warm-ups and couch co-op duos.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Comfortable Hand Position</div>
              <div class="extra-desc">Rest your index finger on Green or Red instead of straining your pinky across four frets. Slide your entire hand one button up to hit Orange cleanly once Hard and Expert begin.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Note Speed &amp; Lefty Flip</div>
              <div class="extra-desc">Adjust Note Speed in Pause or Overshell to space dense notes farther apart visually without changing audio tempo. Toggle Lefty Flip if you hold the guitar neck with your right hand.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Move smoothly from Medium to Hard by linking HOPOs, alt-strumming fast riffs, and milking Star Power sustains.</p>
        </div>

        <section class="section-block" id="fg-skills" aria-labelledby="fg-skills-heading">
          <h2 id="fg-skills-heading">Core techniques to break into Hard</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">HOPOs &amp; Tap Notes</div>
              <div class="extra-desc">Glowing white-capped Hammer-Ons and Pull-Offs only need a button press while your combo is alive. Translucent Tap notes never require a strum, even if you miss the note before them.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Alt-Strumming</div>
              <div class="extra-desc">Alternate down-up strum clicks on repeated notes and driving Rhythm chords. Alt-strumming doubles your endurance and keeps fast 8th- and 16th-note runs locked on the beat.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Whammying Star Power</div>
              <div class="extra-desc">Pump the whammy bar during golden sustain tails to squeeze extra Overdrive energy into your meter. Tilt the neck straight up (or press Select) once the bar passes 50% during dense chords or solos.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Conquering Orange</div>
              <div class="extra-desc">Shift to home position on Red-Yellow-Blue-Orange (R-Y-B-O) and reach back with your index finger for Green. Almost all fast rock solos feel easier when your index finger does the sliding.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Lock down Expert solos with anchoring, smart Star Power pathing, Practice Studio drills, and Real Guitar crossovers.</p>
        </div>

        <section class="section-block" id="fg-mastery" aria-labelledby="fg-mastery-heading">
          <h2 id="fg-mastery-heading">Expert mastery and how to improve faster</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Anchoring &amp; Trills</div>
              <div class="extra-desc">While tapping higher HOPO notes, keep your index finger held down on the lowest fret of the pattern. Returning from high notes takes zero guesswork because your base fret is already pressed.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Star Power Pathing</div>
              <div class="extra-desc">Delay Overdrive activation until right before dense chord streams or sustained sections to double your score during 4x streaks (8x with Overdrive active) and beat Band Tour star targets.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">70% -> 85% -> 100% Drills</div>
              <div class="extra-desc">Open Practice Studio, set an A/B loop around one tricky riff, and slow it to 70% with pitch lock. Only raise the speed once you hit 95%+ cleanly three times in a row.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Bridge to Real Guitar</div>
              <div class="extra-desc">Ready for real strings? Your timing, ear, and fret-hand coordination carry straight into <a class="inline-link" href="{R}real-guitar-setup/">Real Guitar</a> starting on Beginner root notes.</div>
            </div>
          </div>
        </section>
      </div>

{fg_gear}

{fg_details}"""

    # ------------------------------------------------------------------
    # Real Guitar (Upgraded with Tier Filter, SVG Highway & Gear Shop)
    # ------------------------------------------------------------------
    rg_controls = level_filter_html(
        "Real Guitar",
        [
            ("#rg-highway", "Basic: 22-Fret Highway &amp; Setup"),
            ("#rg-tiers", "Intermediate: 5 Tiers &amp; Capo"),
            ("#rg-mastery", "Advanced: Audio, Tuning &amp; Practice"),
            ("#rg-gear", "Where to Buy Gear"),
        ],
    )

    rg_gear = shop_section(
        "rg-gear",
        "Where to buy Real Guitar gear",
        "Plug any electric, bass, or acoustic-electric guitar into your PC via USB audio interface or Real Tone Cable.",
        [
            {
                "name": "Focusrite",
                "tag": "Featured",
                "featured": True,
                "url": "https://focusrite.com",
                "domain": "focusrite.com",
                "desc": "Scarlett Solo and 2i2 USB audio interfaces with dedicated Hi-Z instrument inputs and crisp ASIO drivers for minimal delay.",
            },
            {
                "name": "Real Tone Cable (Ubisoft)",
                "tag": "Plug & Play",
                "url": "https://www.ubisoft.com/en-us/game/rocksmith/plus",
                "domain": "ubisoft.com",
                "desc": "Standard 1/4-inch to USB Rocksmith Real Tone Cable detected automatically in FretShift with Exclusive Mode.",
            },
        ],
    )

    ch04_details = details_block(
        '          <p>Real Tone Cable: leave Guitar Input on <span class="tech-mono">Automatic (Real Tone Cable)</span> and keep <span class="tech-mono">Real Guitar Exclusive Mode</span> enabled for minimal Windows WASAPI delay. Turn Exclusive Mode off only if sharing the cable with Discord or OBS.</p>\n'
        '          <p>ASIO interfaces (Focusrite, MOTU, Steinberg): pick your <span class="tech-mono">ASIO</span> driver in <span class="tech-mono">Settings &gt; Sound &amp; Real Guitar &gt; Output &amp; ASIO</span> and assign Channel 1 or 2.</p>\n'
        f'          <p>Latency and Practice Studio: raw string detection runs at <span class="tech-mono">0 ms</span> added pitch-shift delay; live amp monitoring runs at <span class="tech-mono">0 ms</span> unshifted (<span class="tech-mono">12.7 ms</span> when digitally shifted). Practice Studio loops any section from <span class="tech-mono">50%</span> to <span class="tech-mono">95%</span> speed with pitch lock and Auto-Ramp (<span class="tech-mono">+5%</span> speed after every <span class="tech-mono">95%+</span> pass). For synthesized vocal <span class="tech-mono">Guide Pitch</span> and harmony <span class="tech-mono">View Track</span> isolation, see <a class="inline-link" href="{R}vocals-and-transpose/#vocal-practice">Vocal Practice Studio</a>.</p>'
    )

    ch04_body = f"""      <header class="page-header">
        <h1>Real Guitar (22-Fret)</h1>
        <p class="subtitle">Plug in any electric, bass, or acoustic-electric guitar and play real 6-string, 22-fret tablature with live amp tones.</p>
      </header>

{rg_controls}

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Connect your guitar cable or interface, read the 6 color-coded strings and fret numbers, and start on Beginner root notes.</p>
        </div>

        <section class="section-block" id="rg-highway" aria-labelledby="rg-highway-heading">
          <h2 id="rg-highway-heading">Annotated 22-fret Real Guitar highway</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 278" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Annotated 22-fret Real Guitar highway showing six color-coded strings E A D G B e, fret numbers, chord shape box, capo fret bar, and dual-path audio routing summary">
              <!-- String rows (low E at bottom -> high e at top, matching real tab) -->
              <rect x="34" y="24" width="672" height="176" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />

              <!-- Fret grid columns -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="128" y1="36" x2="128" y2="188" />
                <line x1="212" y1="36" x2="212" y2="188" />
                <line x1="296" y1="36" x2="296" y2="188" />
                <line x1="380" y1="36" x2="380" y2="188" />
                <line x1="464" y1="36" x2="464" y2="188" />
                <line x1="548" y1="36" x2="548" y2="188" />
                <line x1="632" y1="36" x2="632" y2="188" />
              </g>

              <!-- Capo bar on fret 2 -->
              <rect x="207" y="34" width="10" height="156" rx="3" fill="#D4A853" />
              <text x="212" y="20" fill="#D4A853" font-family="{SANS}" font-size="10.5" font-weight="500" text-anchor="middle">Capo Bar (Fret 2)</text>

              <!-- Now Line -->
              <line x1="128" y1="32" x2="128" y2="192" stroke="#ECEEF2" stroke-width="1.8" />
              <text x="128" y="20" fill="#ECEEF2" font-family="{SANS}" font-size="10.5" text-anchor="middle">Strike Line</text>

              <!-- 6 Color-coded Strings (Top e -> Bottom E) -->
              <line x1="78" y1="50" x2="686" y2="50" stroke="#3FD8F5" stroke-width="1.2" opacity="0.65" />
              <line x1="78" y1="74" x2="686" y2="74" stroke="#45C47A" stroke-width="1.4" opacity="0.65" />
              <line x1="78" y1="98" x2="686" y2="98" stroke="#F2852C" stroke-width="1.6" opacity="0.65" />
              <line x1="78" y1="122" x2="686" y2="122" stroke="#4D9CF2" stroke-width="1.8" opacity="0.65" />
              <line x1="78" y1="146" x2="686" y2="146" stroke="#E5BE4F" stroke-width="2" opacity="0.65" />
              <line x1="78" y1="170" x2="686" y2="170" stroke="#E05555" stroke-width="2.2" opacity="0.65" />

              <!-- String labels -->
              <g font-family="{MONO}" font-size="11" font-weight="600" text-anchor="middle">
                <text x="58" y="54" fill="#3FD8F5">e</text>
                <text x="58" y="78" fill="#45C47A">B</text>
                <text x="58" y="102" fill="#F2852C">G</text>
                <text x="58" y="126" fill="#4D9CF2">D</text>
                <text x="58" y="150" fill="#E5BE4F">A</text>
                <text x="58" y="174" fill="#E05555">E</text>
              </g>

              <!-- Single riff notes with fret numbers -->
              <rect x="276" y="158" width="40" height="24" rx="4" fill="#E05555" />
              <text x="296" y="174" fill="#0A0B0D" font-family="{MONO}" font-size="11.5" font-weight="700" text-anchor="middle">3</text>

              <rect x="360" y="134" width="40" height="24" rx="4" fill="#E5BE4F" />
              <text x="380" y="150" fill="#0A0B0D" font-family="{MONO}" font-size="11.5" font-weight="700" text-anchor="middle">5</text>

              <rect x="444" y="110" width="40" height="24" rx="4" fill="#4D9CF2" />
              <text x="464" y="126" fill="#0A0B0D" font-family="{MONO}" font-size="11.5" font-weight="700" text-anchor="middle">5</text>

              <!-- Chord Box -->
              <rect x="526" y="42" width="108" height="118" rx="4" fill="#101215" stroke="#D4A853" stroke-width="1.3" />
              <text x="580" y="20" fill="#D4A853" font-family="{SANS}" font-size="10.5" text-anchor="middle">Chord Box (Strum)</text>
              <g font-family="{MONO}" font-size="10.5" font-weight="700" text-anchor="middle">
                <rect x="560" y="64" width="40" height="18" rx="3" fill="#45C47A" />
                <text x="580" y="77" fill="#0A0B0D">2</text>
                <rect x="560" y="88" width="40" height="18" rx="3" fill="#F2852C" />
                <text x="580" y="101" fill="#0A0B0D">2</text>
                <rect x="560" y="112" width="40" height="18" rx="3" fill="#4D9CF2" />
                <text x="580" y="125" fill="#0A0B0D">0</text>
              </g>
              <text x="580" y="149" fill="#ECEEF2" font-family="{SANS}" font-size="9.5" text-anchor="middle">A Major</text>

              <!-- Bottom 3-column summary -->
              <g font-family="{SANS}" font-size="11" fill="#ECEEF2" font-weight="500">
                <text x="34" y="232">Direct Hit Detection</text>
                <text x="274" y="232">Live Guitar Monitor</text>
                <text x="514" y="232">5 Progressive Tiers</text>
              </g>
              <g font-family="{SANS}" font-size="10.5" fill="#8E95A2">
                <text x="34" y="250">Reads raw unshifted strings directly</text>
                <text x="274" y="250">Dry, Clean, Crunch, or Acoustic amp</text>
                <text x="514" y="250">Beginner roots up to Expert full tab</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Plug In &amp; Test Signal</div>
              <div class="extra-desc">Open Settings &gt; Sound &amp; Real Guitar to pick your Real Tone Cable or ASIO interface, then audition Dry, Clean, Crunch, or Acoustic amp tones inside the 60-Second Guitar Lab.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Dual-Path Audio</div>
              <div class="extra-desc">FretShift grades your raw strings directly for crisp note detection while routing a separate live monitor signal to your speakers or headphones. Mute the built-in monitor if you play through a physical amp.</div>
            </div>
          </div>

          <figure class="shot" style="margin-top: 20px;">
            <img src="{img}/shot-audio-rg-chain.webp" alt="Sound and Real Guitar input and monitor settings" width="1600" height="900" loading="lazy" />
            <figcaption>Sound and Real Guitar settings with input selection, Exclusive Mode, and the 60-Second Lab.</figcaption>
          </figure>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Climb through the five progressive tiers, play capo songs without retuning, and use the Digital Drop Pedal.</p>
        </div>

        <section class="section-block" id="rg-tiers" aria-labelledby="rg-tiers-heading">
          <h2 id="rg-tiers-heading">Five tiers and smart transposing</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Beginner &amp; Easy</div>
              <div class="extra-desc">Start with single root notes on Beginner and open strums on Easy to build clean fretting, muting, and picking rhythm before full chords appear.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Medium &amp; Hard</div>
              <div class="extra-desc">Medium teaches core riffs and primary chord changes. Hard adds simplified solos and transitions that prep your fingers for full 22-fret Expert charts.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Expert (Full 22-Fret)</div>
              <div class="extra-desc">Complete authentic chord voicings, slides, bends, and solos across the entire fretboard with Capo Fret Numbers toggled to physical inlays or capo-relative tab numbers.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Shift Any Song</div>
              <div class="extra-desc">Use the built-in Digital Drop Pedal or Move Physical Capo without re-learning chords; see <a class="inline-link" href="{R}real-guitar-transpose/">Transposing Real Guitar</a> for diagrams and examples.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Keep intonation locked tight with Auto-Trim, run the 60-Second Lab, and drill solos in Practice Studio.</p>
        </div>

        <section class="section-block" id="rg-mastery" aria-labelledby="rg-mastery-heading">
          <h2 id="rg-mastery-heading">Tuning stability and Practice Studio drills</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Tuning &amp; Auto-Trim</div>
              <div class="extra-desc">Run the session-aware tuner once per tuning and tap Yellow if a tight capo pulls chords slightly sharp; see <a class="inline-link" href="{R}real-guitar-detection/">Tuning and Pitch Checks</a>.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Practice Studio Loops</div>
              <div class="extra-desc">Isolate difficult transitions with pitch-locked slowdown and Auto-Ramp so your picking and fretting hands stay synchronized as tempo rises.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Clean Tone &amp; Noise Gate</div>
              <div class="extra-desc">Lower input gain if hot humbuckers clip or cause phantom triggers, and keep strings fresh so high-fret chords ring with clear harmonic purity.</div>
            </div>
          </div>
        </section>
      </div>

{rg_gear}

{ch04_details}"""

    # ------------------------------------------------------------------
    # Bass (5-Fret Bass & Pro/Real Bass)
    # ------------------------------------------------------------------
    bass_controls = level_filter_html(
        "Bass",
        [
            ("#bass-highway", "Basic: Open Notes &amp; 6x Groove"),
            ("#bass-skills", "Intermediate: Alt-Strum &amp; Pocket"),
            ("#bass-mastery", "Advanced: Real Bass &amp; Gallops"),
            ("#bass-gear", "Where to Buy Gear"),
        ],
    )

    bass_gear = shop_section(
        "bass-gear",
        "Where to buy Bass gear",
        "Play 5-Fret Bass with any modern 5-fret guitar controller, or plug a real 4-string electric bass into a USB audio interface.",
        [
            {
                "name": "Stage Tour",
                "tag": "Featured",
                "featured": True,
                "url": "https://stagetour.com",
                "domain": "stagetour.com",
                "desc": "Kramer Wireless Guitar Controller (plays both Guitar and 5-Fret Bass), Duo bundles, and full Band Kits.",
            },
            {
                "name": "CRKD",
                "tag": "Featured",
                "featured": True,
                "url": "https://crkd.gg",
                "domain": "crkd.gg",
                "desc": "Gibson Les Paul and SG controllers with crisp Hall Effect click strum bars ideal for sustained 8th- and 16th-note bass lines.",
            },
            {
                "name": "Focusrite",
                "tag": "Real Bass",
                "url": "https://focusrite.com",
                "domain": "focusrite.com",
                "desc": "Scarlett Solo and 2i2 USB audio interfaces with Hi-Z instrument inputs for playing 4-string Pro / Real Bass.",
            },
        ],
    )

    bass_details = details_block(
        '          <p>Bass Groove multiplier: Bass climbs past Guitar\'s <span class="tech-mono">4x</span> ceiling up to <span class="tech-mono">6x</span> (<span class="tech-mono">12x</span> during Overdrive!) when you keep a clean streak going.</p>\n'
        '          <p>Open Notes: the full-width purple bar means strum with zero fret buttons held down. Press any fret cleanly before the next fretted note arrives.</p>\n'
        '          <p>Pro / Real Bass: connect a 4-string electric bass via USB audio interface or Real Tone Cable in <span class="tech-mono">Settings &gt; Sound &amp; Real Guitar</span> and choose <span class="tech-mono">ProBass_22Fret</span>.</p>'
    )

    bass_body = f"""      <header class="page-header">
        <h1>Bass (5-Fret and Real Bass)</h1>
        <p class="subtitle">Lock in the low-end pocket with full-width Open Notes, the 6x Bass Groove multiplier, and a smooth step into 4-string Real Bass.</p>
      </header>

{bass_controls}

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Read the Bass highway, nail full-width Purple Open Notes with zero frets held, and hold down a 6x Bass Groove.</p>
        </div>

        <section class="section-block" id="bass-highway" aria-labelledby="bass-highway-heading">
          <h2 id="bass-highway-heading">Annotated Bass highway</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 306" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Annotated Bass highway showing the full-width Purple Open Note bar, five fret lanes Green through Orange, sustain tail, Strike Line, 6x Bass Groove multiplier ring, and Overdrive bar">
              <rect x="34" y="22" width="440" height="252" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <polygon points="154,36 354,36 444,240 64,240" fill="#101215" stroke="#4B5263" stroke-width="1.1" />

              <!-- Lanes -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="194" y1="36" x2="140" y2="240" />
                <line x1="234" y1="36" x2="216" y2="240" />
                <line x1="274" y1="36" x2="292" y2="240" />
                <line x1="314" y1="36" x2="368" y2="240" />
                <line x1="126" y1="98" x2="382" y2="98" />
                <line x1="98" y1="164" x2="410" y2="164" />
              </g>

              <!-- Full-width Purple Open Note Bar (near strike line) -->
              <rect x="86" y="182" width="336" height="12" rx="6" fill="#A66EF0" stroke="#ECEEF2" stroke-width="1.2" />

              <!-- Earlier Open Note Bar -->
              <rect x="130" y="92" width="248" height="9" rx="4.5" fill="#A66EF0" opacity="0.92" />

              <!-- Green & Red groove notes + sustain -->
              <line x1="202" y1="118" x2="192" y2="152" stroke="#E05555" stroke-width="5" stroke-linecap="round" />
              <circle cx="192" cy="152" r="8.5" fill="#E05555" stroke="#0A0B0D" stroke-width="1.4" />
              <circle cx="202" cy="118" r="7.5" fill="#E05555" stroke="#FFFFFF" stroke-width="1.8" />
              <circle cx="202" cy="118" r="3" fill="#FFFFFF" />
              <circle cx="152" cy="64" r="7" fill="#45C47A" stroke="#0A0B0D" stroke-width="1.3" />

              <!-- Strike Line & receptors -->
              <line x1="60" y1="222" x2="448" y2="222" stroke="#ECEEF2" stroke-width="1.8" />
              <circle cx="106" cy="222" r="10" fill="#0A0B0D" stroke="#45C47A" stroke-width="2" />
              <circle cx="180" cy="222" r="10" fill="#0A0B0D" stroke="#E05555" stroke-width="2" />
              <circle cx="254" cy="222" r="10" fill="#0A0B0D" stroke="#E5BE4F" stroke-width="2" />
              <circle cx="328" cy="222" r="10" fill="#0A0B0D" stroke="#4D9CF2" stroke-width="2" />
              <circle cx="402" cy="222" r="10" fill="#0A0B0D" stroke="#F2852C" stroke-width="2" />

              <text x="254" y="259" fill="#A66EF0" font-family="{SANS}" font-size="11" font-weight="500" text-anchor="middle">Purple Bar = Release all frets and strum open</text>

              <!-- Right legend -->
              <g font-family="{SANS}">
                <text x="498" y="48" fill="#ECEEF2" font-size="12.5" font-weight="500">Bass Legend</text>

                <rect x="498" y="68" width="32" height="9" rx="4.5" fill="#A66EF0" stroke="#ECEEF2" stroke-width="1" />
                <text x="540" y="74" fill="#ECEEF2" font-size="11.5" font-weight="500">Open Note</text>
                <text x="540" y="88" fill="#8E95A2" font-size="10">Strum with zero frets held down</text>

                <circle cx="514" cy="118" r="7" fill="#E05555" stroke="#FFFFFF" stroke-width="1.8" />
                <circle cx="514" cy="118" r="2.8" fill="#FFFFFF" />
                <text x="540" y="116" fill="#ECEEF2" font-size="11.5" font-weight="500">Open-to-Fret HOPO</text>
                <text x="540" y="130" fill="#8E95A2" font-size="10">Tap fret directly after open strum</text>

                <line x1="500" y1="158" x2="528" y2="158" stroke="#E05555" stroke-width="4.5" stroke-linecap="round" />
                <text x="540" y="156" fill="#ECEEF2" font-size="11.5" font-weight="500">Sustain Groove</text>
                <text x="540" y="170" fill="#8E95A2" font-size="10">Hold cleanly to lock the pocket</text>

                <line x1="498" y1="196" x2="706" y2="196" stroke="#1E2128" stroke-width="1" />

                <!-- 6x Bass Groove Ring -->
                <circle cx="520" cy="232" r="20" fill="#0A0B0D" stroke="#A66EF0" stroke-width="2.4" />
                <text x="520" y="237" fill="#ECEEF2" font-family="{MONO}" font-size="12" font-weight="700" text-anchor="middle">6x</text>
                <text x="552" y="229" fill="#ECEEF2" font-size="11.5" font-weight="500">Bass Groove Multiplier</text>
                <text x="552" y="244" fill="#8E95A2" font-size="10">Higher cap than Guitar (12x in OD)</text>

                <rect x="498" y="266" width="208" height="12" rx="6" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
                <rect x="500" y="268" width="124" height="8" rx="4" fill="#D4A853" />
                <text x="602" y="294" fill="#8E95A2" font-size="10" text-anchor="middle">Band Overdrive Meter (50%+ activates)</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Bass Role vs. Guitar</div>
              <div class="extra-desc">Bass locks with the drummer's kick and snare instead of chasing rapid chords. Keeping a clean streak earns a massive 6x multiplier (12x during Overdrive), often matching or beating Lead Guitar scores.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Purple Open Notes</div>
              <div class="extra-desc">Whenever the full-width purple bar crosses the Strike Line, release every fret button and strum cleanly. Beginners often hold Green by mistake, so lift your fingers slightly early before each open bar.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Build crisp alt-strumming endurance, clean open-to-fret hand timing, and smart co-op Overdrive timing.</p>
        </div>

        <section class="section-block" id="bass-skills" aria-labelledby="bass-skills-heading">
          <h2 id="bass-skills-heading">Building a rock-solid groove</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Steady Alt-Strumming</div>
              <div class="extra-desc">Use relaxed down-up strums on driving 8th-note punk and rock lines. Keep your wrist loose and listen to the kick drum so your attacks stay right inside the beat instead of rushing ahead.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Clean Open Transitions</div>
              <div class="extra-desc">Practice alternating Open -> Green -> Open -> Red slowly. Release your fret cleanly as you strum open so you never trigger accidental double-strums or dead notes.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Co-Op Overdrive Sync</div>
              <div class="extra-desc">In Band Tour or Couch Co-Op, coordinate Overdrive activations with your guitarist and drummer to keep a combined band multiplier roaring through chorus sections.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Tackle fast gallops, open-note HOPO chains, and step up to real 4-string Pro / Real Bass.</p>
        </div>

        <section class="section-block" id="bass-mastery" aria-labelledby="bass-mastery-heading">
          <h2 id="bass-mastery-heading">Gallops, open chains, and Real Bass</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Gallops &amp; Triplets</div>
              <div class="extra-desc">On metal and classic rock gallops (down-up-down patterns), accent the first beat of each triplet slightly and drill at 75% speed in Practice Studio before pushing back to 100%.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Open-Note HOPO Chains</div>
              <div class="extra-desc">Some modern Expert charts chain glowing notes straight off an open bar. Once you hit the opening strum, press and release frets cleanly without extra strums until the chain breaks.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Pro / Real Bass Upgrade</div>
              <div class="extra-desc">Plug a real 4-string electric bass into a USB audio interface or Real Tone Cable, select ProBass_22Fret, and check <a class="inline-link" href="{R}real-guitar-setup/">Real Guitar setup</a> for ASIO and monitor tone tips.</div>
            </div>
          </div>
        </section>
      </div>

{bass_gear}

{bass_details}"""

    # ------------------------------------------------------------------
    # Drums & Pro Drums (4-Lane Plastic Kits & MIDI E-Kits)
    # ------------------------------------------------------------------
    drums_controls = level_filter_html(
        "Drums",
        [
            ("#drums-highway", "Basic: Pads, Cymbals &amp; Kick"),
            ("#drums-skills", "Intermediate: Fills &amp; Independence"),
            ("#drums-mastery", "Advanced: MIDI E-Kits &amp; Double Bass"),
            ("#drums-gear", "Where to Buy Gear"),
        ],
    )

    drums_gear = shop_section(
        "drums-gear",
        "Where to buy Drums &amp; Pro Drums gear",
        "Stage Tour builds dedicated rhythm-game kits, while class-compliant USB-MIDI e-kits plug straight into PC with zero adapter required.",
        [
            {
                "name": "Stage Tour",
                "tag": "Featured",
                "featured": True,
                "url": "https://stagetour.com",
                "domain": "stagetour.com",
                "desc": "Official Stage Tour Drum Kit, Pro Cymbal Expansion Kit, and Extra Kick Pedal add-on for double-bass charts.",
            },
            {
                "name": "Alesis Drums (Nitro Max)",
                "tag": "USB-MIDI",
                "url": "https://www.alesisdrums.com/electronic-drum-kits/nitro-max-kit/",
                "domain": "alesisdrums.com",
                "desc": "Quiet mesh-head electronic drum kit with direct USB-MIDI PC output and full Pro Drums cymbal layout.",
            },
            {
                "name": "Roland V-Drums",
                "tag": "Pro E-Kit",
                "url": "https://www.roland.com",
                "domain": "roland.com",
                "desc": "Stage-grade mesh electronic drum kits known for crisp rebound, durable cymbals, and low-crosstalk triggering.",
            },
            {
                "name": "Roll Limitless",
                "tag": "Adapters",
                "url": "https://rolllimitless.com",
                "domain": "rolllimitless.com",
                "desc": "Cross-play MIDI adapter for routing electronic drum kits across consoles and multi-platform setups.",
            },
        ],
    )

    drums_details = details_block(
        '          <p>4-Lane Drums vs. Pro Drums: standard kits use four rectangular pad bars (<span class="tech-mono">Red</span>, <span class="tech-mono">Yellow</span>, <span class="tech-mono">Blue</span>, <span class="tech-mono">Green</span>) plus Kick. Pro Drums adds round cymbal gems (<span class="tech-mono">Yellow</span> Hi-Hat, <span class="tech-mono">Blue</span> Ride, <span class="tech-mono">Green</span> Crash).</p>\n'
        '          <p>PC USB-MIDI setup: plug a USB-MIDI e-kit straight into your PC, open <span class="tech-mono">Instruments &amp; Audio</span>, and bind each pad, cymbal, and kick pedal once. Raise pad threshold or crosstalk rejection inside your drum module if hard snare hits double-trigger a nearby tom.</p>\n'
        '          <p>Double Bass: charts labeled <span class="tech-mono">2x Kick</span> support a second pedal bound to the same kick action or an alternate kick input.</p>'
    )

    drums_body = f"""      <header class="page-header">
        <h1>Drums and Pro Drums</h1>
        <p class="subtitle">Read 4-lane pad bars vs. round Pro Cymbal gems, lock in the Orange kick pedal, and connect a real USB-MIDI electronic drum kit.</p>
      </header>

{drums_controls}

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Tell Tom bars apart from Cymbal gems at a glance, grip sticks loosely for rebound, and keep steady time with your kick foot.</p>
        </div>

        <section class="section-block" id="drums-highway" aria-labelledby="drums-highway-heading">
          <h2 id="drums-highway-heading">Annotated Pro Drums highway</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 318" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Annotated Pro Drums highway contrasting rectangular 4-lane drum pad bars for Red Snare, Yellow Tom, Blue Tom, and Green Floor Tom against round circular Pro Cymbal gems for Yellow Hi-Hat, Blue Ride, and Green Crash, plus full-width Orange Kick pedal bar, Star Power activation fill, Ghost and Accent markers, and Big Rock Ending">
              <rect x="34" y="22" width="440" height="260" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <polygon points="154,36 354,36 444,244 64,244" fill="#101215" stroke="#4B5263" stroke-width="1.1" />

              <!-- Star Power activation fill shimmer band -->
              <rect x="138" y="64" width="232" height="30" rx="3" fill="#45C47A" opacity="0.16" stroke="#45C47A" stroke-width="1" stroke-dasharray="3 2" />
              <text x="254" y="83" fill="#ECEEF2" font-family="{SANS}" font-size="9.5" text-anchor="middle">Activation Fill (hit Green crash to deploy)</text>

              <!-- 4 pad lane dividers -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="204" y1="36" x2="159" y2="244" />
                <line x1="254" y1="36" x2="254" y2="244" />
                <line x1="304" y1="36" x2="349" y2="244" />
              </g>

              <!-- Orange Kick Pedal bar -->
              <rect x="82" y="186" width="344" height="10" rx="5" fill="#F2852C" stroke="#0A0B0D" stroke-width="1.2" />

              <!-- Rectangular Pad / Tom Bars -->
              <rect x="106" y="148" width="60" height="14" rx="3" fill="#E05555" stroke="#0A0B0D" stroke-width="1.2" />
              <!-- Ghost snare note (smaller, hollow ring) -->
              <rect x="128" y="118" width="44" height="10" rx="2" fill="#101215" stroke="#E05555" stroke-width="1.6" />
              <rect x="190" y="150" width="54" height="13" rx="3" fill="#E5BE4F" stroke="#0A0B0D" stroke-width="1.2" />
              <rect x="266" y="116" width="56" height="13" rx="3" fill="#4D9CF2" stroke="#0A0B0D" stroke-width="1.2" />
              <!-- Accent floor tom bar (bold white outline) -->
              <rect x="330" y="150" width="60" height="15" rx="3" fill="#45C47A" stroke="#FFFFFF" stroke-width="2" />

              <!-- Round Pro Cymbal Gems (Yellow Hi-Hat, Blue Ride, Green Crash) -->
              <ellipse cx="222" cy="116" rx="21" ry="9" fill="#E5BE4F" stroke="#FFFFFF" stroke-width="1.6" />
              <ellipse cx="294" cy="150" rx="21" ry="9" fill="#4D9CF2" stroke="#FFFFFF" stroke-width="1.6" />
              <ellipse cx="364" cy="114" rx="22" ry="9" fill="#45C47A" stroke="#D4A853" stroke-width="1.8" />

              <!-- Strike Line -->
              <line x1="60" y1="226" x2="448" y2="226" stroke="#ECEEF2" stroke-width="1.8" />
              <!-- 4 Pad Receptors -->
              <rect x="86" y="219" width="62" height="14" rx="3" fill="#0A0B0D" stroke="#E05555" stroke-width="2" />
              <rect x="172" y="219" width="62" height="14" rx="3" fill="#0A0B0D" stroke="#E5BE4F" stroke-width="2" />
              <rect x="274" y="219" width="62" height="14" rx="3" fill="#0A0B0D" stroke="#4D9CF2" stroke-width="2" />
              <rect x="360" y="219" width="62" height="14" rx="3" fill="#0A0B0D" stroke="#45C47A" stroke-width="2" />

              <!-- Bottom labels -->
              <g font-family="{SANS}" font-size="10" text-anchor="middle">
                <text x="117" y="263" fill="#E05555">Snare</text>
                <text x="203" y="263" fill="#E5BE4F">Hi-Hat / Tom</text>
                <text x="305" y="263" fill="#4D9CF2">Ride / Tom</text>
                <text x="391" y="263" fill="#45C47A">Crash / Floor</text>
              </g>

              <!-- Right legend -->
              <g font-family="{SANS}">
                <text x="498" y="48" fill="#ECEEF2" font-size="12.5" font-weight="500">Pads vs. Cymbals</text>

                <!-- Rectangular Tom -->
                <rect x="498" y="66" width="32" height="11" rx="2.5" fill="#4D9CF2" />
                <text x="540" y="72" fill="#ECEEF2" font-size="11.5" font-weight="500">Drum Pad / Tom Bar</text>
                <text x="540" y="86" fill="#8E95A2" font-size="10">Flat rectangle (R, Y, B, G)</text>

                <!-- Round Cymbal -->
                <ellipse cx="514" cy="112" rx="16" ry="7" fill="#E5BE4F" stroke="#FFFFFF" stroke-width="1.5" />
                <text x="540" y="112" fill="#ECEEF2" font-size="11.5" font-weight="500">Pro Cymbal Gem</text>
                <text x="540" y="126" fill="#8E95A2" font-size="10">Round oval (Hi-Hat, Ride, Crash)</text>

                <!-- Kick -->
                <rect x="498" y="148" width="32" height="8" rx="4" fill="#F2852C" />
                <text x="540" y="152" fill="#ECEEF2" font-size="11.5" font-weight="500">Kick Pedal Bar</text>
                <text x="540" y="166" fill="#8E95A2" font-size="10">Full-width Orange foot strike</text>

                <!-- Ghost vs Accent -->
                <rect x="498" y="186" width="14" height="9" rx="2" fill="#101215" stroke="#E05555" stroke-width="1.5" />
                <rect x="516" y="185" width="14" height="11" rx="2" fill="#45C47A" stroke="#FFFFFF" stroke-width="1.8" />
                <text x="540" y="191" fill="#ECEEF2" font-size="11.5" font-weight="500">Ghost &amp; Accent Notes</text>
                <text x="540" y="205" fill="#8E95A2" font-size="10">Soft tap (outlined) vs. loud hit</text>

                <!-- Big Rock Ending -->
                <rect x="498" y="226" width="32" height="11" rx="2" fill="#45C47A" opacity="0.25" stroke="#D4A853" stroke-width="1" stroke-dasharray="2 2" />
                <text x="540" y="232" fill="#ECEEF2" font-size="11.5" font-weight="500">Fills &amp; Big Rock Endings</text>
                <text x="540" y="246" fill="#8E95A2" font-size="10">Freestyle ending then final crash</text>

                <line x1="498" y1="264" x2="706" y2="264" stroke="#1E2128" stroke-width="1" />
                <text x="602" y="286" fill="#D4A853" font-size="10.5" font-weight="500" text-anchor="middle">PC supports USB-MIDI directly</text>
                <text x="602" y="301" fill="#8E95A2" font-size="10" text-anchor="middle">No console adapter needed on Windows</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">4-Lane vs. Pro Drums</div>
              <div class="extra-desc">Standard 4-Lane Drums maps everything to four pads plus Kick. Pro Drums separates rectangular Tom bars from round Cymbal gems (Yellow Hi-Hat, Blue Ride, Green Crash) so you play true drum parts.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Relaxed Grip &amp; Kick Timing</div>
              <div class="extra-desc">Hold sticks loosely between thumb and index finger so the tip rebounds off the pad instead of digging in. Rest your right foot softly on the kick pedal between beats to keep your ankle relaxed.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">First Rock Beat</div>
              <div class="extra-desc">Loop steady Yellow hi-hat 8th notes with your right hand, drop Red snare on beats 2 and 4 with your left, and plant Orange kick on beats 1 and 3. Almost every pop and rock track builds from this pattern.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Master instant Tom vs. Cymbal recognition, clean limb independence, dynamic hits, and Overdrive activation fills.</p>
        </div>

        <section class="section-block" id="drums-skills" aria-labelledby="drums-skills-heading">
          <h2 id="drums-skills-heading">Limb independence and dynamic playing</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Tom vs. Cymbal Muscle Memory</div>
              <div class="extra-desc">Keep your eyes slightly ahead of the Strike Line to spot circular shapes early. Raising your elbow slightly for cymbals while keeping forearms flat for toms cuts down accidental pad/cymbal swaps.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Star Power Fills &amp; Endings</div>
              <div class="extra-desc">When your Overdrive meter passes 50%, glowing activation lanes invite you to freestyle a fill and strike the final Green crash on the beat to activate 2x band scoring. Finish Big Rock Endings with the final unison crash.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Ghost &amp; Accent Notes</div>
              <div class="extra-desc">On Pro charts with dynamics, light ghost taps keep the pocket breathing between loud accented snare cracks. Turn on velocity mapping with a USB-MIDI e-kit for authentic studio feel.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Configure a real USB-MIDI electronic kit cleanly, eliminate crosstalk double-hits, and conquer Double Bass charts.</p>
        </div>

        <section class="section-block" id="drums-mastery" aria-labelledby="drums-mastery-heading">
          <h2 id="drums-mastery-heading">MIDI e-kits, crosstalk tuning, and Double Bass</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Direct USB-MIDI Setup</div>
              <div class="extra-desc">Plug your e-kit's USB-B or USB-C cable straight into your PC, open <a class="inline-link" href="{R}instruments-and-audio/">Instruments and Audio</a>, and map each pad, cymbal, and kick pedal once. Zero console adapter is required on Windows.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Thresholds &amp; Crosstalk</div>
              <div class="extra-desc">If heavy floor-tom or kick hits fire phantom notes on neighboring pads, raise Pad Threshold slightly and nudge Crosstalk Rejection up inside your drum module until every strike registers once.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Double Bass (2x Kick)</div>
              <div class="extra-desc">Add a second kick pedal (or double-beater pedal on a mesh tower) and drill fast 16th-note kick runs slowly in Practice Studio at 70% speed, focusing on even left/right foot spacing.</div>
            </div>
          </div>
        </section>
      </div>

{drums_gear}

{drums_details}"""

    # ------------------------------------------------------------------
    # Keys & Pro Keys (5-Lane Plastic Keys & 25-Key MIDI Pro Keys)
    # ------------------------------------------------------------------
    keys_controls = level_filter_html(
        "Keys",
        [
            ("#keys-highway", "Basic: 5-Lane vs. 25-Key Pro"),
            ("#keys-skills", "Intermediate: Range Shifts &amp; Chords"),
            ("#keys-mastery", "Advanced: Arpeggios &amp; Live Synth"),
            ("#keys-gear", "Where to Buy Gear"),
        ],
    )

    keys_gear = shop_section(
        "keys-gear",
        "Where to buy Keys &amp; Pro Keys gear",
        "Any class-compliant 25-key (or larger) USB-MIDI keyboard works directly on PC for both 5-Lane Keys and full 25-Key Pro Keys.",
        [
            {
                "name": "Akai Professional",
                "tag": "Compact",
                "featured": True,
                "url": "https://www.akaipro.com",
                "domain": "akaipro.com",
                "desc": "LPK25 and MPK Mini USB-MIDI controllers with crisp 25-key layouts that fit easily on a coffee table or couch stand.",
            },
            {
                "name": "Arturia (KeyStep)",
                "tag": "Pro Feel",
                "featured": True,
                "url": "https://www.arturia.com",
                "domain": "arturia.com",
                "desc": "KeyStep slim-key controllers built with responsive synth action ideal for rapid arpeggios and trills.",
            },
            {
                "name": "Novation (Launchkey)",
                "tag": "Full-Size",
                "url": "https://novationmusic.com",
                "domain": "novationmusic.com",
                "desc": "Launchkey 25 and 49 full-size synth-action keyboards with reliable plug-and-play USB-MIDI support.",
            },
            {
                "name": "Alesis (V25 / V49)",
                "tag": "Value",
                "url": "https://www.alesis.com",
                "domain": "alesis.com",
                "desc": "Affordable full-size USB-MIDI keyboards with velocity-sensitive keys great for learning Pro Keys chords.",
            },
        ],
    )

    keys_details = details_block(
        '          <p>Modes: choose <span class="tech-mono">FiveLaneKeys</span> (standard 5-button layout playable on any guitar or mini keyboard) or <span class="tech-mono">ProKeys</span> (authentic 25-key keyboard spanning C3 to C5 with octave range shifts).</p>\n'
        '          <p>Live MIDI synth feedback: enable <span class="tech-mono">Pro Keys MIDI Synth Playback</span> inside Pause or Overshell to hear your keyboard notes blended live into the song mix while practicing.</p>\n'
        '          <p>Setup: plug any USB-MIDI keyboard into PC before opening <span class="tech-mono">Instruments &amp; Audio</span> and select it directly; no extra console adapter or driver setup is needed on modern keyboards.</p>'
    )

    keys_body = f"""      <header class="page-header">
        <h1>Keys and Pro Keys</h1>
        <p class="subtitle">Choose between approachable 5-Lane Keys or authentic 25-Key MIDI Pro Keys with range shifts, white/black key clusters, and live synth playback.</p>
      </header>

{keys_controls}

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Compare 5-Lane Keys vs. 25-Key Pro Keys, connect a USB-MIDI keyboard, and read white natural keys vs. raised black sharp/flat keys.</p>
        </div>

        <section class="section-block" id="keys-highway" aria-labelledby="keys-highway-heading">
          <h2 id="keys-highway-heading">5-Lane Keys vs. 25-Key Pro Keys</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 278" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Split comparison diagram showing 5-Lane Keys on the left and 25-Key Pro Keys on the right with a visible 10-key viewport window, color-coded octave range shift markers, white natural keys, raised black sharp/flat keys, triad chord cluster, and sustain tails">
              <!-- Left Panel: 5-Lane Keys -->
              <rect x="28" y="22" width="212" height="232" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <text x="134" y="46" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">5-Lane Keys</text>
              <text x="134" y="62" fill="#8E95A2" font-family="{SANS}" font-size="10" text-anchor="middle">Play on keyboard or 5-fret</text>

              <!-- 5 Lanes -->
              <rect x="52" y="76" width="164" height="140" rx="3" fill="#101215" stroke="#1E2128" stroke-width="1" />
              <g stroke="#1E2128" stroke-width="1">
                <line x1="85" y1="76" x2="85" y2="216" />
                <line x1="118" y1="76" x2="118" y2="216" />
                <line x1="150" y1="76" x2="150" y2="216" />
                <line x1="183" y1="76" x2="183" y2="216" />
              </g>
              <line x1="52" y1="196" x2="216" y2="196" stroke="#ECEEF2" stroke-width="1.6" />
              <!-- 5 colored blocks -->
              <rect x="58" y="162" width="21" height="11" rx="2" fill="#45C47A" />
              <rect x="91" y="162" width="21" height="11" rx="2" fill="#E05555" />
              <rect x="124" y="122" width="21" height="11" rx="2" fill="#E5BE4F" />
              <rect x="156" y="122" width="21" height="11" rx="2" fill="#4D9CF2" />
              <rect x="189" y="96" width="21" height="11" rx="2" fill="#F2852C" />
              <line x1="134" y1="96" x2="134" y2="122" stroke="#E5BE4F" stroke-width="3" opacity="0.5" />
              <text x="134" y="238" fill="#8E95A2" font-family="{SANS}" font-size="10" text-anchor="middle">Simple 5-button layout</text>

              <!-- Right Panel: 25-Key Pro Keys -->
              <rect x="262" y="22" width="450" height="232" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <text x="487" y="46" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">25-Key Pro Keys (Visible 10-Key Window)</text>
              <text x="487" y="62" fill="#D4A853" font-family="{SANS}" font-size="10" text-anchor="middle">Active octave shifts slide cleanly across C3 - C5</text>

              <!-- Range shift preview marker rail -->
              <rect x="292" y="76" width="390" height="14" rx="2" fill="#101215" stroke="#1E2128" stroke-width="1" />
              <rect x="406" y="77" width="166" height="12" rx="2" fill="#D4A853" opacity="0.22" stroke="#D4A853" stroke-width="1.2" />
              <text x="489" y="86.5" fill="#D4A853" font-family="{MONO}" font-size="8.5" font-weight="600" text-anchor="middle">SHIFT WINDOW (C4)</text>

              <!-- Note highway above keyboard (white & black key blocks + sustain) -->
              <rect x="292" y="96" width="390" height="84" rx="2" fill="#101215" stroke="#1E2128" stroke-width="1" />
              <!-- Sustain tail on F -->
              <line x1="422" y1="108" x2="422" y2="146" stroke="#3FD8F5" stroke-width="4" opacity="0.55" />
              <!-- Triad chord cluster (1-3-5: C-E-G white keys) -->
              <rect x="330" y="148" width="26" height="11" rx="2" fill="#FFFFFF" />
              <rect x="409" y="148" width="26" height="11" rx="2" fill="#FFFFFF" />
              <rect x="487" y="148" width="26" height="11" rx="2" fill="#FFFFFF" />
              <!-- Black sharp/flat key notes -->
              <rect x="369" y="122" width="18" height="10" rx="2" fill="#4D9CF2" stroke="#ECEEF2" stroke-width="1" />
              <rect x="526" y="114" width="18" height="10" rx="2" fill="#4D9CF2" stroke="#ECEEF2" stroke-width="1" />
              <text x="422" y="172" fill="#8E95A2" font-family="{MONO}" font-size="9" text-anchor="middle">1 - 3 - 5 Triad Chord</text>

              <!-- Visible 10 White Keys -->
              <g fill="#ECEEF2" stroke="#0A0B0D" stroke-width="1">
                <rect x="292" y="182" width="39" height="44" rx="2" />
                <rect x="331" y="182" width="39" height="44" rx="2" />
                <rect x="370" y="182" width="39" height="44" rx="2" />
                <rect x="409" y="182" width="39" height="44" rx="2" />
                <rect x="448" y="182" width="39" height="44" rx="2" />
                <rect x="487" y="182" width="39" height="44" rx="2" />
                <rect x="526" y="182" width="39" height="44" rx="2" />
                <rect x="565" y="182" width="39" height="44" rx="2" />
                <rect x="604" y="182" width="39" height="44" rx="2" />
                <rect x="643" y="182" width="39" height="44" rx="2" />
              </g>
              <!-- Raised Black Sharp/Flat Keys -->
              <g fill="#101215" stroke="#4B5263" stroke-width="1">
                <rect x="319" y="182" width="24" height="27" rx="1.5" />
                <rect x="358" y="182" width="24" height="27" rx="1.5" />
                <rect x="436" y="182" width="24" height="27" rx="1.5" />
                <rect x="475" y="182" width="24" height="27" rx="1.5" />
                <rect x="514" y="182" width="24" height="27" rx="1.5" />
                <rect x="592" y="182" width="24" height="27" rx="1.5" />
                <rect x="631" y="182" width="24" height="27" rx="1.5" />
              </g>

              <g font-family="{SANS}" font-size="10" fill="#8E95A2" text-anchor="middle">
                <text x="380" y="242">White bars = Natural keys</text>
                <text x="580" y="242">Blue raised = Sharp / flat black keys</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">5-Lane vs. Pro Keys</div>
              <div class="extra-desc">Start on 5-Lane Keys if you want arcade simplicity playable on any keyboard or 5-button guitar. Switch to Pro Keys to read real white and black piano keys across a two-octave 25-key layout.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">USB-MIDI Plug &amp; Play</div>
              <div class="extra-desc">Connect any class-compliant USB-MIDI keyboard to your PC, open <a class="inline-link" href="{R}instruments-and-audio/">Instruments and Audio</a>, and bind your keybed once.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Anticipate octave range shifts smoothly and lock in common 3-note triad chord shapes.</p>
        </div>

        <section class="section-block" id="keys-skills" aria-labelledby="keys-skills-heading">
          <h2 id="keys-skills-heading">Range shifts and 1-3-5 chords</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Pro Keys Range Shifts</div>
              <div class="extra-desc">Only 10 white keys fit cleanly on screen at once. Watch the color-coded shift preview marker appear before the camera slides so your hand moves cleanly to the new octave in time.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">1-3-5 Triad Shapes</div>
              <div class="extra-desc">Most rock and pop keyboard parts repeat classic thumb-middle-pinky (1-3-5) chords. Hold your hand in a relaxed arch over the white keys so moving chords feel like sliding one frozen shape.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Sustains &amp; Overdrive</div>
              <div class="extra-desc">Hold chord sustains cleanly until the tail finishes before releasing, and trigger Overdrive during chorus chord holds for big score boosts.</div>
            </div>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Conquer fast arpeggios, syncopated synth solos, and enable live MIDI synth feedback.</p>
        </div>

        <section class="section-block" id="keys-mastery" aria-labelledby="keys-mastery-heading">
          <h2 id="keys-mastery-heading">Live synth monitoring and solo drills</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Live MIDI Synth Playback</div>
              <div class="extra-desc">Turn on Pro Keys MIDI Synth Playback inside Pause or Overshell to hear your live keyboard notes blended into the song mix while dialing in tricky harmonies and solos.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Arpeggios &amp; Trills</div>
              <div class="extra-desc">Break fast broken chords into small 3- or 4-note hand shapes rather than hunting single keys. Drill tricky passages in Practice Studio at 70% -> 85% -> 100% with pitch lock.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Ergonomic Wrist Angle</div>
              <div class="extra-desc">Keep wrists flat and elbows level with the white keys during rapid synth solos to prevent forearm fatigue across full Band Tour setlists.</div>
            </div>
          </div>
        </section>
      </div>

{keys_gear}

{keys_details}"""

    return {
        "five-fret-guitar": {
            "num": 4,
            "slug": "five-fret-guitar",
            "nav_label": "5-Fret Guitar",
            "title": "5-Fret Guitar (Lead and Rhythm)",
            "summary": "Learn the 5-button guitar highway, Lead vs Rhythm roles, HOPOs, tap notes, alt-strumming, anchoring, and where to buy Stage Tour and CRKD guitars.",
            "keywords": "5-fret guitar five fret lead rhythm hopo hammer on pull off tap note alt strum whammy star power overdrive anchoring stage tour kramer crkd gibson les paul sg riffmaster retrocultmods",
            "search_sections": [
                {
                    "title": "Basic - 5-Fret Guitar: Highway, Lead vs Rhythm, and Hand Position",
                    "path": "five-fret-guitar/#fg-highway",
                    "summary": "5-lane Green-to-Orange highway, Strike Line, Lead vs Rhythm guitar, Note Speed, and Lefty Flip.",
                    "keywords": "basic 5-fret guitar lead rhythm green red yellow blue orange strike line note speed lefty flip",
                },
                {
                    "title": "Intermediate - 5-Fret Guitar: HOPOs, Tap Notes, and Alt-Strumming",
                    "path": "five-fret-guitar/#fg-skills",
                    "summary": "Mastering glowing HOPOs, translucent Tap notes, alt-strumming, whammy Star Power, and conquering Orange fret.",
                    "keywords": "intermediate 5-fret hopo tap note alt strum whammy star power orange fret hard",
                },
                {
                    "title": "Advanced - 5-Fret Guitar: Anchoring, Pathing, and Practice Drills",
                    "path": "five-fret-guitar/#fg-mastery",
                    "summary": "Expert anchoring, trills, Star Power pathing, 70-85-100 Practice Studio drills, and bridging to Real Guitar.",
                    "keywords": "advanced 5-fret expert anchoring trill star power pathing practice studio",
                },
                {
                    "title": "Where to Buy 5-Fret Guitar Gear (Stage Tour, CRKD, PDP, RetroCultMods)",
                    "path": "five-fret-guitar/#fg-gear",
                    "summary": "Official store links for Stage Tour Kramer Wireless Guitar, CRKD Gibson Les Paul & SG, Riffmaster, and RetroCultMods adapters.",
                    "keywords": "buy 5-fret guitar stage tour crkd kramer gibson les paul sg riffmaster turtle beach pdp retrocultmods",
                },
            ],
            "body": fg_body,
        },
        "real-guitar-setup": {
            "num": 5,
            "slug": "real-guitar-setup",
            "nav_label": "Real Guitar",
            "title": "Real Guitar (22-Fret)",
            "summary": "Plug in any electric, bass, or acoustic-electric guitar for 22-fret tablature, live amp tones, 5 progressive tiers, and Focusrite / cable gear links.",
            "keywords": "real guitar 22-fret tab real tone cable usb asio focusrite scarlett dual path monitor clean crunch acoustic tiers beginner expert capo practice studio",
            "search_sections": [
                {
                    "title": "Basic - Real Guitar: 22-Fret Highway and Dual-Path Audio",
                    "path": "real-guitar-setup/#rg-highway",
                    "summary": "Six color-coded strings, fret numbers, chord boxes, capo bar, and live amp monitor setup.",
                    "keywords": "basic real guitar 22-fret strings chord box capo bar dual path monitor real tone cable asio",
                },
                {
                    "title": "Intermediate - Real Guitar: 5 Progressive Tiers and Transposing",
                    "path": "real-guitar-setup/#rg-tiers",
                    "summary": "Climb from Beginner root notes through Easy, Medium, Hard, and Expert full tab with Digital Drop Pedal.",
                    "keywords": "intermediate real guitar tiers beginner easy medium hard expert transpose drop pedal capo",
                },
                {
                    "title": "Where to Buy Real Guitar Gear (Focusrite, Real Tone Cable)",
                    "path": "real-guitar-setup/#rg-gear",
                    "summary": "Official links for Focusrite Scarlett USB audio interfaces and Rocksmith Real Tone Cables.",
                    "keywords": "buy real guitar focusrite scarlett interface real tone cable ubisoft",
                },
            ],
            "body": ch04_body,
        },
        "bass": {
            "num": 6,
            "slug": "bass",
            "nav_label": "Bass",
            "title": "Bass (5-Fret and Real Bass)",
            "summary": "Master full-width Purple Open Notes, the 6x Bass Groove multiplier, alt-strumming, and upgrading to 4-string Pro/Real Bass.",
            "keywords": "bass 5-fret real bass pro bass open note purple bar 6x groove multiplier 12x overdrive alt strum gallop stage tour crkd focusrite",
            "search_sections": [
                {
                    "title": "Basic - Bass: Open Notes and 6x Bass Groove Multiplier",
                    "path": "bass/#bass-highway",
                    "summary": "Full-width Purple Open Note bar, Bass vs Guitar role, and the 6x Bass Groove multiplier (12x in Overdrive).",
                    "keywords": "basic bass open note purple bar 6x groove multiplier pocket",
                },
                {
                    "title": "Advanced - Bass: Gallops, Open HOPO Chains, and Real Bass",
                    "path": "bass/#bass-mastery",
                    "summary": "Fast gallop patterns, open-note HOPO chains, and plugging in a real 4-string electric bass.",
                    "keywords": "advanced bass gallop triplet open hopo real bass pro bass focusrite",
                },
                {
                    "title": "Where to Buy Bass Gear (Stage Tour, CRKD, Focusrite)",
                    "path": "bass/#bass-gear",
                    "summary": "Official links for Stage Tour & CRKD 5-fret controllers and Focusrite interfaces for Real Bass.",
                    "keywords": "buy bass stage tour crkd focusrite real bass",
                },
            ],
            "body": bass_body,
        },
        "drums": {
            "num": 7,
            "slug": "drums",
            "nav_label": "Drums & Pro Drums",
            "title": "Drums and Pro Drums",
            "summary": "Contrast 4-lane pad bars vs round Pro Cymbal gems, read the Orange kick bar, set up USB-MIDI e-kits with crosstalk tuning, and buy Stage Tour or Alesis kits.",
            "keywords": "drums pro drums 4-lane cymbal hi-hat ride crash tom floor kick pedal orange bar ghost accent big rock ending midi e-kit crosstalk double bass 2x kick stage tour alesis nitro max roland v-drums roll limitless",
            "search_sections": [
                {
                    "title": "Basic - Drums: 4-Lane Pads, Pro Cymbals, and Kick Pedal",
                    "path": "drums/#drums-highway",
                    "summary": "Rectangular Tom bars vs round Pro Cymbal gems, Orange kick bar, grip, and basic rock beat.",
                    "keywords": "basic drums pro drums pads cymbals tom hi-hat ride crash kick pedal orange bar",
                },
                {
                    "title": "Intermediate - Drums: Fills, Dynamics, and Independence",
                    "path": "drums/#drums-skills",
                    "summary": "Tom vs cymbal muscle memory, Star Power activation fills, Big Rock Endings, and Ghost/Accent notes.",
                    "keywords": "intermediate drums star power fill big rock ending ghost accent independence",
                },
                {
                    "title": "Advanced - Drums: USB-MIDI E-Kits, Crosstalk, and Double Bass",
                    "path": "drums/#drums-mastery",
                    "summary": "Direct PC USB-MIDI setup, pad threshold & crosstalk rejection tuning, and 2x Kick Double Bass charts.",
                    "keywords": "advanced drums midi e-kit usb crosstalk threshold double bass 2x kick",
                },
                {
                    "title": "Where to Buy Drums Gear (Stage Tour, Alesis, Roland, Roll Limitless)",
                    "path": "drums/#drums-gear",
                    "summary": "Official store links for Stage Tour Drum Kit & Pro Cymbals, Alesis Nitro Max, Roland V-Drums, and Roll Limitless.",
                    "keywords": "buy drums stage tour alesis nitro max roland v-drums roll limitless cymbal expansion",
                },
            ],
            "body": drums_body,
        },
        "keys": {
            "num": 8,
            "slug": "keys",
            "nav_label": "Keys & Pro Keys",
            "title": "Keys and Pro Keys",
            "summary": "Compare 5-Lane Keys vs 25-Key MIDI Pro Keys, master octave range shifts and 1-3-5 triad chords, enable live synth playback, and browse USB-MIDI gear.",
            "keywords": "keys pro keys 5-lane 25-key midi keyboard range shift octave white black sharp flat triad chord arpeggio live synth playback akai arturia keystep novation launchkey alesis",
            "search_sections": [
                {
                    "title": "Basic - Keys: 5-Lane Keys vs 25-Key MIDI Pro Keys",
                    "path": "keys/#keys-highway",
                    "summary": "Visible 10-key window, white natural vs raised black sharp/flat keys, and USB-MIDI plug-and-play setup.",
                    "keywords": "basic keys pro keys 5-lane 25-key midi white black keys",
                },
                {
                    "title": "Intermediate - Keys: Range Shifts and 1-3-5 Triad Chords",
                    "path": "keys/#keys-skills",
                    "summary": "Anticipating octave range shift markers, thumb-middle-pinky chord shapes, and sustain control.",
                    "keywords": "intermediate keys range shift octave marker triad chord 1-3-5 sustain",
                },
                {
                    "title": "Advanced - Keys: Live MIDI Synth Playback and Arpeggios",
                    "path": "keys/#keys-mastery",
                    "summary": "Turning on live Pro Keys MIDI synth monitoring and drilling fast arpeggios and trills in Practice Studio.",
                    "keywords": "advanced keys live midi synth playback arpeggio trill practice studio",
                },
                {
                    "title": "Where to Buy Keys Gear (Akai, Arturia, Novation, Alesis)",
                    "path": "keys/#keys-gear",
                    "summary": "Official store links for Akai LPK25/MPK Mini, Arturia KeyStep, Novation Launchkey, and Alesis V25/V49.",
                    "keywords": "buy keys midi keyboard akai arturia keystep novation launchkey alesis",
                },
            ],
            "body": keys_body,
        },
    }
