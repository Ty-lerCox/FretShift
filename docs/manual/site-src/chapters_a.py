"""Topics 1 to 5 of the minimalist FretShift Player Manual."""

from __future__ import annotations

SANS = "Inter, -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif"
MONO = "ui-monospace, SFMono-Regular, Menlo, Consolas, monospace"

CHEVRON_SVG = (
    '<svg class="tech-chevron" viewBox="0 0 12 12" fill="none" '
    'xmlns="http://www.w3.org/2000/svg" aria-hidden="true">'
    '<polyline points="4,2.5 8,6 4,9.5" stroke-width="1.5" '
    'stroke-linecap="round" stroke-linejoin="round" />'
    "</svg>"
)


def details_block(inner_html: str) -> str:
    return (
        '      <details class="tech-details">\n'
        "        <summary>\n"
        f"          {CHEVRON_SVG}\n"
        "          <span>Technical details</span>\n"
        "        </summary>\n"
        '        <div class="tech-body">\n'
        f"{inner_html}\n"
        "        </div>\n"
        "      </details>"
    )


def build_chapters_a(R: str) -> dict[str, dict]:
    """Return metadata and minimalist HTML bodies for Topics 1 to 5."""
    img = f"{R}assets/v3-crops"

    # ------------------------------------------------------------------
    # Topic 1: Quick Start (exact approved prototype)
    # ------------------------------------------------------------------
    ch01_body = f"""      <header class="page-header">
        <h1>FretShift Manual</h1>
        <p class="subtitle">Play real guitar, shift any song to your voice, and jam with friends.</p>
      </header>

      <ol class="quick-steps">
        <li><span class="step-num">1.</span><span>Unzip FretShift and launch YARG.exe.</span></li>
        <li><span class="step-num">2.</span><span>Open Settings &gt; Song Folders to add your tracks.</span></li>
        <li><span class="step-num">3.</span><span>Plug in any instrument and press Start to join.</span></li>
      </ol>

      <figure class="shot">
        <img src="{img}/shot-main-menu.webp" alt="FretShift main menu showing Band Tour and connected instruments" width="1600" height="900" loading="eager" />
        <figcaption>Main menu with active tour progress and connected instruments along the bottom dock.</figcaption>
      </figure>

      <section aria-labelledby="topics-heading">
        <h2 id="topics-heading">Jump to a topic</h2>
        <div class="topic-group">
          <div class="topic-group-label">Basic</div>
          <div class="topic-grid">
            <a class="topic-row" href="{R}instruments-and-audio/">
              <span class="topic-title">Instruments</span>
              <span class="topic-desc">Connect guitars, drums, and mics</span>
            </a>
            <a class="topic-row" href="{R}players-and-couch-coop/">
              <span class="topic-title">Couch Co-Op</span>
              <span class="topic-desc">Unlimited local players and swaps</span>
            </a>
          </div>
        </div>
        <div class="topic-group">
          <div class="topic-group-label">Intermediate</div>
          <div class="topic-grid">
            <a class="topic-row" href="{R}real-guitar-setup/">
              <span class="topic-title">Real Guitar</span>
              <span class="topic-desc">Audio interfaces, cables, and tiers</span>
            </a>
            <a class="topic-row" href="{R}real-guitar-transpose/">
              <span class="topic-title">Transposing</span>
              <span class="topic-desc">Shift songs without re-learning chords</span>
            </a>
            <a class="topic-row" href="{R}vocals-and-transpose/">
              <span class="topic-title">Vocals</span>
              <span class="topic-desc">Highway guide, harmonies, scroll speed, and key shift</span>
            </a>
            <a class="topic-row" href="{R}band-tour-and-shop/">
              <span class="topic-title">Band Tour</span>
              <span class="topic-desc">Venues, fans, and gear unlocks</span>
            </a>
          </div>
        </div>
        <div class="topic-group">
          <div class="topic-group-label">Advanced</div>
          <div class="topic-grid">
            <a class="topic-row" href="{R}real-guitar-detection/">
              <span class="topic-title">Tuning</span>
              <span class="topic-desc">Quick tuner and pitch checks</span>
            </a>
            <a class="topic-row" href="{R}online-coop/">
              <span class="topic-title">Online Co-Op</span>
              <span class="topic-desc">Jam over LAN or Tailscale</span>
            </a>
            <a class="topic-row" href="{R}songs-and-troubleshooting/">
              <span class="topic-title">Charting</span>
              <span class="topic-desc">Song folders and custom tracks</span>
            </a>
          </div>
        </div>
      </section>"""

    # ------------------------------------------------------------------
    # Topic 2: Instruments
    # ------------------------------------------------------------------
    ch02_details = details_block(
        '          <p>Calibration: adjust per-rig input latency (<span class="tech-mono">-25 ms</span> to <span class="tech-mono">+25 ms</span>) inside <span class="tech-mono">Instruments &amp; Audio</span> so wireless guitars and wired USB kits stay aligned.</p>\n'
        '          <p>Gamepads: connecting a standard Xbox or DualSense controller prompts you to assign it as Menu Controller Only (never occupies a band seat) or as an Instrument Rig.</p>\n'
        '          <p>Microphones: avoid Bluetooth headsets marked <span class="tech-mono">BT</span>, which drop Windows audio to 16 kHz mono with <span class="tech-mono">100 to 200 ms</span> lag. Use a wired USB mic or audio interface and lower mic sensitivity if room speakers bleed into vocal tracking.</p>'
    )

    ch02_body = f"""      <header class="page-header">
        <h1>Instruments and Audio</h1>
        <p class="subtitle">Bind each physical guitar, drum kit, or mic once, then hand it to anyone in the room.</p>
      </header>

      <section class="section-block" aria-labelledby="split-heading">
        <h2 id="split-heading">Hardware rigs stay separate from player accounts</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 198" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Hardware Rig stores bindings, audio input, and calibration; Player Account stores speed, vocal range, and wallet; swap players anytime without re-binding">
            <!-- Left node: Hardware Rig -->
            <rect x="28" y="26" width="252" height="146" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="48" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13.5" font-weight="500">Hardware Rig</text>
            <text x="48" y="72" fill="#5E6573" font-family="{SANS}" font-size="11.5">Physical cable or controller</text>
            <line x1="48" y1="86" x2="260" y2="86" stroke="#1E2128" stroke-width="1" />
            <text x="48" y="108" fill="#8E95A2" font-family="{SANS}" font-size="12">Button bindings and layout</text>
            <text x="48" y="131" fill="#8E95A2" font-family="{SANS}" font-size="12">USB or ASIO audio input</text>
            <text x="48" y="154" fill="#8E95A2" font-family="{SANS}" font-size="12">Input timing calibration</text>

            <!-- Center bidirectional swap link (single gold accent) -->
            <text x="370" y="78" fill="#D4A853" font-family="{SANS}" font-size="12" font-weight="500" text-anchor="middle">Swap anytime</text>
            <line x1="302" y1="96" x2="438" y2="96" stroke="#D4A853" stroke-width="1.35" />
            <polyline points="309,91 301,96 309,101" fill="none" stroke="#D4A853" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" />
            <polyline points="431,91 439,96 431,101" fill="none" stroke="#D4A853" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" />
            <text x="370" y="118" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Zero re-binding</text>

            <!-- Right node: Player Account -->
            <rect x="460" y="26" width="252" height="146" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="480" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13.5" font-weight="500">Player Account</text>
            <text x="480" y="72" fill="#5E6573" font-family="{SANS}" font-size="11.5">Person playing the rig</text>
            <line x1="480" y1="86" x2="692" y2="86" stroke="#1E2128" stroke-width="1" />
            <text x="480" y="108" fill="#8E95A2" font-family="{SANS}" font-size="12">Note speed and lefty flip</text>
            <text x="480" y="131" fill="#8E95A2" font-family="{SANS}" font-size="12">Vocal range and difficulty</text>
            <text x="480" y="154" fill="#8E95A2" font-family="{SANS}" font-size="12">Scores, badges, and wallet</text>
          </svg>
        </div>
        <p class="prose-note">Physical devices live in Instruments and Audio while personal preferences live on Player Accounts. Renaming or removing a rig never deletes anyone's scores, badges, or gear.</p>
      </section>

      <section class="section-block" aria-labelledby="status-heading">
        <h2 id="status-heading">Live rig status</h2>
        <div class="extra-rows">
          <div class="extra-row">
            <div class="extra-title"><span class="status-dot solid-light" aria-hidden="true"></span><span>Seated</span></div>
            <div class="extra-desc">Connected and holding an active seat in your band lineup.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title"><span class="status-dot solid-accent" aria-hidden="true"></span><span>Standby</span></div>
            <div class="extra-desc">Plugged in and ready. Press a button or select Join Stage to enter.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title"><span class="status-dot ring-muted" aria-hidden="true"></span><span>Unplugged</span></div>
            <div class="extra-desc">Saved instrument currently put away with all bindings preserved.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title"><span class="status-dot ring-accent" aria-hidden="true"></span><span>Needs Setup</span></div>
            <div class="extra-desc">Detected hardware waiting for button bindings or an audio channel.</div>
          </div>
        </div>
      </section>

      <section class="section-block" aria-label="Instruments and Audio screen">
        <figure class="shot">
          <img src="{img}/shot-instruments.webp" alt="Instruments and Audio hardware setup screen" width="1600" height="820" loading="lazy" />
          <figcaption>Instruments and Audio manages cables, bindings, and calibration separately from players.</figcaption>
        </figure>
      </section>

{ch02_details}"""

    # ------------------------------------------------------------------
    # Topic 3: Couch Co-Op
    # ------------------------------------------------------------------
    ch03_details = details_block(
        '          <p>Unlimited local instruments: Seats 1 through 4 stay pinned along the Main Menu dock. Press <span class="tech-mono">Blue</span> (or click <span class="tech-mono">+N More Rigs</span>) to open Stage Dock and seat 5, 6, or 8+ local controllers and microphones.</p>\n'
        '          <p>Fast swaps between songs: choose <span class="tech-mono">Swap Players</span> on the Score Screen (or hold <span class="tech-mono">Green</span> for <span class="tech-mono">1.0s</span>) to trade seats without leaving an active Band Tour gig.</p>\n'
        '          <p>Guest Claim: Guest runs stay isolated from personal leaderboards. If a guest posts a standout run, select <span class="tech-mono">Save Guest Score as Player</span> on the Score Screen to assign or create an account and keep the score.</p>'
    )

    ch03_body = f"""      <header class="page-header">
        <h1>Couch Co-Op</h1>
        <p class="subtitle">Pass guitars between friends in one click and seat as many local players as your room holds.</p>
      </header>

      <section class="section-block" aria-labelledby="pass-heading">
        <h2 id="pass-heading">Pass any instrument in one click</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 218" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Swapping players on any seated guitar moves their note speed, lefty flip, vocal range, and wallet automatically while Stage Dock expands beyond four seats">
            <!-- Left: Bound Instrument -->
            <rect x="28" y="34" width="176" height="92" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="116" y="64" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Seated Guitar</text>
            <text x="116" y="84" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Hardware stays bound</text>
            <text x="116" y="106" fill="#5E6573" font-family="{SANS}" font-size="11" text-anchor="middle">Lobby or Score Screen</text>

            <!-- Arrow 1 -->
            <line x1="204" y1="80" x2="246" y2="80" stroke="#D4A853" stroke-width="1.3" />
            <polyline points="240,75.5 247,80 240,84.5" fill="none" stroke="#D4A853" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Middle: Swap Player (single gold highlight) -->
            <rect x="250" y="34" width="196" height="92" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="348" y="63" fill="#D4A853" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">1-Click Player Swap</text>
            <text x="348" y="85" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Player 1  to  Player 2</text>
            <text x="348" y="106" fill="#5E6573" font-family="{SANS}" font-size="11" text-anchor="middle">No controller setup needed</text>

            <!-- Arrow 2 -->
            <line x1="446" y1="80" x2="488" y2="80" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="482,75.5 489,80 482,84.5" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Right: Settings follow player -->
            <rect x="492" y="34" width="220" height="92" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="602" y="62" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Follows Player 2</text>
            <text x="602" y="83" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Note speed and lefty flip</text>
            <text x="602" y="104" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Vocal range and cash wallet</text>

            <!-- Bottom Stage Dock summary rail -->
            <line x1="28" y1="154" x2="712" y2="154" stroke="#1E2128" stroke-width="1" />
            <text x="28" y="182" fill="#8E95A2" font-family="{SANS}" font-size="12">Seats 1 to 4 stay pinned on the Main Menu</text>
            <line x1="322" y1="178" x2="368" y2="178" stroke="#4B5263" stroke-width="1.2" />
            <polyline points="363,174 369,178 363,182" fill="none" stroke="#4B5263" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round" />
            <text x="384" y="182" fill="#ECEEF2" font-family="{SANS}" font-size="12">Stage Dock expands for 5, 6, or 8+ local rigs</text>
          </svg>
        </div>
        <p class="prose-note">Select Swap on any seat in the Pre-Song Lobby or after a song to hand off an instrument. Your personal speed, lefty flip, preferred difficulty, and wallet travel with you.</p>
      </section>

      <section class="section-block" aria-label="Pre-Song Lobby screenshot">
        <figure class="shot">
          <img src="{img}/shot-pre-song-lobby.webp" alt="Pre-Song Lobby showing per-seat Swap buttons and open seats" width="1600" height="820" loading="lazy" />
          <figcaption>Pre-Song Lobby with one-click player swaps, per-seat difficulty, and open seats.</figcaption>
        </figure>
      </section>

      <section class="extra-rows" aria-label="Couch co-op extras">
        <div class="extra-row">
          <div class="extra-title">Unlimited Stage Dock</div>
          <div class="extra-desc">Open Stage Dock from the Main Menu whenever more than four local instruments are connected.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Guest Score Claim</div>
          <div class="extra-desc">Drop in as a Guest anytime and retroactively claim a standout high score on the Score Screen.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Dual Vocals &amp; Bot Assist</div>
          <div class="extra-desc">Sing 2-mic harmonies or preview any instrument hands-free; see the <a class="inline-link" href="{R}vocals-and-transpose/">Vocals UI guide</a>.</div>
        </div>
      </section>

{ch03_details}"""

    # ------------------------------------------------------------------
    # Topic 4: Real Guitar
    # ------------------------------------------------------------------
    ch04_details = details_block(
        '          <p>Real Tone Cable: leave Guitar Input on <span class="tech-mono">Automatic (Real Tone Cable)</span> and keep <span class="tech-mono">Real Guitar Exclusive Mode</span> enabled for minimal Windows WASAPI delay. Turn Exclusive Mode off only if sharing the cable with Discord or OBS.</p>\n'
        '          <p>ASIO interfaces (Focusrite, MOTU, Steinberg): pick your <span class="tech-mono">ASIO</span> driver in <span class="tech-mono">Settings &gt; Sound &amp; Real Guitar &gt; Output &amp; ASIO</span> and assign Channel 1 or 2.</p>\n'
        f'          <p>Latency and Practice Studio: raw string detection runs at <span class="tech-mono">0 ms</span> added pitch-shift delay; live amp monitoring runs at <span class="tech-mono">0 ms</span> unshifted (<span class="tech-mono">12.7 ms</span> when digitally shifted). Practice Studio loops any section from <span class="tech-mono">50%</span> to <span class="tech-mono">95%</span> speed with pitch lock and Auto-Ramp (<span class="tech-mono">+5%</span> speed after every <span class="tech-mono">95%+</span> pass). For synthesized vocal <span class="tech-mono">Guide Pitch</span> and harmony <span class="tech-mono">View Track</span> isolation, see <a class="inline-link" href="{R}vocals-and-transpose/#vocal-practice">Vocal Practice Studio</a>.</p>'
    )

    ch04_body = f"""      <header class="page-header">
        <h1>Real Guitar</h1>
        <p class="subtitle">Plug in any electric, bass, or acoustic-electric guitar and play real 22-fret tablature.</p>
      </header>

      <section class="section-block" aria-labelledby="chain-heading">
        <h2 id="chain-heading">Dual-path guitar audio</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 214" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Guitar cable or ASIO interface splits into direct hit detection for the highway and a live amp monitor path to your speakers or headphones">
            <!-- Left source node -->
            <rect x="28" y="77" width="152" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="104" y="103" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Guitar Input</text>
            <text x="104" y="121" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">USB cable or ASIO</text>

            <!-- Split lines -->
            <path d="M 180 107 L 200 107 C 214 107, 214 58, 228 58 L 238 58" fill="none" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="233,54 239,58 233,62" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <path d="M 180 107 L 200 107 C 214 107, 214 156, 228 156 L 238 156" fill="none" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="233,152 239,156 233,160" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Upper path: Direct Hit Detection -->
            <rect x="242" y="28" width="204" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="344" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Direct Hit Detection</text>
            <text x="344" y="72" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Listens to raw strings</text>

            <line x1="446" y1="58" x2="480" y2="58" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="475,54 481,58 475,62" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <rect x="484" y="28" width="228" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="598" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Note Highway</text>
            <text x="598" y="72" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Instant chord and note grading</text>

            <!-- Lower path: Live Guitar Monitor (gold accent) -->
            <rect x="242" y="126" width="204" height="60" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="344" y="152" fill="#D4A853" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Live Guitar Monitor</text>
            <text x="344" y="170" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Dry, Clean, Crunch, or Acoustic</text>

            <line x1="446" y1="156" x2="480" y2="156" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="475,152 481,156 475,160" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <rect x="484" y="126" width="228" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="598" y="152" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Speakers / Headphones</text>
            <text x="598" y="170" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Blended into the band mix</text>
          </svg>
        </div>
        <p class="prose-note">FretShift reads your raw strings directly for responsive grading while sending a separate signal to your amp tone monitor. Mute the built-in monitor anytime if you use a physical floor amp.</p>
      </section>

      <section class="section-block" aria-labelledby="tiers-heading">
        <h2 id="tiers-heading">Five progressive tiers</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 108" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Five Real Guitar tiers from Beginner root notes up to Expert full 22-fret tab">
            <!-- Horizontal progression rail -->
            <line x1="74" y1="36" x2="666" y2="36" stroke="#4B5263" stroke-width="1.25" />
            <line x1="518" y1="36" x2="666" y2="36" stroke="#D4A853" stroke-width="1.5" />

            <!-- 5 nodes -->
            <circle cx="74" cy="36" r="5" fill="#101215" stroke="#8E95A2" stroke-width="1.5" />
            <circle cx="222" cy="36" r="5" fill="#101215" stroke="#8E95A2" stroke-width="1.5" />
            <circle cx="370" cy="36" r="5" fill="#101215" stroke="#ECEEF2" stroke-width="1.5" />
            <circle cx="518" cy="36" r="5" fill="#101215" stroke="#ECEEF2" stroke-width="1.5" />
            <circle cx="666" cy="36" r="6" fill="#D4A853" />

            <!-- Labels -->
            <g font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">
              <text x="74" y="64" fill="#ECEEF2">Beginner</text>
              <text x="222" y="64" fill="#ECEEF2">Easy</text>
              <text x="370" y="64" fill="#ECEEF2">Medium</text>
              <text x="518" y="64" fill="#ECEEF2">Hard</text>
              <text x="666" y="64" fill="#D4A853">Expert</text>
            </g>
            <g font-family="{SANS}" font-size="11" fill="#8E95A2" text-anchor="middle">
              <text x="74" y="83">Root notes</text>
              <text x="222" y="83">Open strums</text>
              <text x="370" y="83">Core riffs</text>
              <text x="518" y="83">Simplified tab</text>
              <text x="666" y="83">Full 22-fret tab</text>
            </g>
          </svg>
        </div>
        <p class="prose-note">Start with single root notes on Beginner and build smoothly up to full chord voicings, slides, and solos on Expert.</p>
      </section>

      <section class="section-block" aria-label="Sound and Real Guitar settings screenshot">
        <figure class="shot">
          <img src="{img}/shot-audio-rg-chain.webp" alt="Sound and Real Guitar input and monitor settings" width="1600" height="900" loading="lazy" />
          <figcaption>Sound and Real Guitar settings with input selection, Exclusive Mode, and the 60-Second Lab.</figcaption>
        </figure>
      </section>

{ch04_details}"""

    # ------------------------------------------------------------------
    # Topic 5: Transposing (exact approved prototype)
    # ------------------------------------------------------------------
    ch05_details = details_block(
        '          <p>Latency: Hit detection reads raw unshifted strings (<span class="tech-mono">0 ms</span> added pitch-shift latency). The live guitar monitor uses a <span class="tech-mono">12.7 ms</span> real-time pitch shifter (<span class="tech-mono">0 ms</span> bypass at <span class="tech-mono">0 st</span>).</p>\n'
        '          <p>Capo overflow: If a downward shift exceeds your charted capo (for example, Capo 4 shifted <span class="tech-mono">-6 st</span>), FretShift removes the capo (<span class="tech-mono">-4</span> frets on the highway) and uses the digital drop pedal for the remaining <span class="tech-mono">-2 st</span>.</p>\n'
        '          <p>Settings path: <span class="tech-mono">Settings &gt; Sound &amp; Real Guitar</span> (<span class="tech-mono">Move Physical Capo</span>, <span class="tech-mono">Stay in Standard E</span>, and <span class="tech-mono">Guitar Highway &gt; Capo Fret Labels</span>). Per-song shifts save automatically to <span class="tech-mono">song_transpose.json</span>.</p>'
    )

    ch05_body = f"""      <header class="page-header">
        <h1>Transposing Real Guitar</h1>
        <p class="subtitle">Shift any song to fit your voice without retuning or re-learning chords.</p>
      </header>

      <section class="section-block" aria-labelledby="problem-heading">
        <h2 id="problem-heading">Why shifting normally breaks guitar tabs</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 214" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Open E chord shifted minus 3 semitones hits the nut at fret 0 because fret minus 3 does not exist">
            <text x="54" y="32" fill="#8E95A2" font-family="{SANS}" font-size="12">Open E chord (0 2 2 1 0 0)</text>

            <g fill="#5E6573" font-family="{MONO}" font-size="10.5" text-anchor="middle">
              <text x="30" y="64">e</text>
              <text x="30" y="80">B</text>
              <text x="30" y="96">G</text>
              <text x="30" y="112">D</text>
              <text x="30" y="128">A</text>
              <text x="30" y="144">E</text>
            </g>

            <g stroke="#1E2128" stroke-width="1">
              <line x1="126" y1="54" x2="126" y2="146" />
              <line x1="182" y1="54" x2="182" y2="146" />
              <line x1="238" y1="54" x2="238" y2="146" />
            </g>

            <g stroke="#4B5263" stroke-width="1">
              <line x1="70" y1="60" x2="252" y2="60" />
              <line x1="70" y1="76" x2="252" y2="76" />
              <line x1="70" y1="92" x2="252" y2="92" />
              <line x1="70" y1="108" x2="252" y2="108" />
              <line x1="70" y1="124" x2="252" y2="124" />
              <line x1="70" y1="140" x2="252" y2="140" />
            </g>

            <line x1="70" y1="52" x2="70" y2="148" stroke="#ECEEF2" stroke-width="2.2" />

            <g fill="#101215" stroke="#ECEEF2" stroke-width="1.25">
              <circle cx="54" cy="60" r="6.8" />
              <circle cx="54" cy="76" r="6.8" />
              <circle cx="54" cy="140" r="6.8" />
            </g>
            <g fill="#ECEEF2" font-family="{MONO}" font-size="9.5" text-anchor="middle">
              <text x="54" y="63.3">0</text>
              <text x="54" y="79.3">0</text>
              <text x="54" y="143.3">0</text>
            </g>

            <g fill="#ECEEF2">
              <circle cx="98" cy="92" r="7.2" />
              <circle cx="154" cy="108" r="7.2" />
              <circle cx="154" cy="124" r="7.2" />
            </g>
            <g fill="#0A0B0D" font-family="{MONO}" font-size="9.5" font-weight="600" text-anchor="middle">
              <text x="98" y="95.3">1</text>
              <text x="154" y="111.3">2</text>
              <text x="154" y="127.3">2</text>
            </g>

            <g fill="#5E6573" font-family="{MONO}" font-size="10" text-anchor="middle">
              <text x="54" y="172">0</text>
              <text x="98" y="172">1</text>
              <text x="154" y="172">2</text>
              <text x="210" y="172">3</text>
            </g>

            <text x="326" y="90" fill="#D4A853" font-family="{SANS}" font-size="11.5" font-weight="500" text-anchor="middle">-3 semitones</text>
            <line x1="282" y1="102" x2="368" y2="102" stroke="#D4A853" stroke-width="1.4" />
            <polyline points="362,97 369,102 362,107" fill="none" stroke="#D4A853" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" />

            <text x="412" y="32" fill="#8E95A2" font-family="{SANS}" font-size="12">Open strings blocked by nut (fret -3)</text>

            <g stroke="#1E2128" stroke-width="1">
              <line x1="590" y1="54" x2="590" y2="146" />
              <line x1="646" y1="54" x2="646" y2="146" />
              <line x1="702" y1="54" x2="702" y2="146" />
            </g>

            <g stroke="#4B5263" stroke-width="1" stroke-dasharray="2.5 3.5" opacity="0.65">
              <line x1="416" y1="60" x2="534" y2="60" />
              <line x1="416" y1="76" x2="534" y2="76" />
              <line x1="454" y1="92" x2="534" y2="92" />
              <line x1="492" y1="108" x2="534" y2="108" />
              <line x1="492" y1="124" x2="534" y2="124" />
              <line x1="416" y1="140" x2="534" y2="140" />
            </g>

            <g stroke="#4B5263" stroke-width="1">
              <line x1="534" y1="60" x2="710" y2="60" />
              <line x1="534" y1="76" x2="710" y2="76" />
              <line x1="534" y1="92" x2="710" y2="92" />
              <line x1="534" y1="108" x2="710" y2="108" />
              <line x1="534" y1="124" x2="710" y2="124" />
              <line x1="534" y1="140" x2="710" y2="140" />
            </g>

            <text x="534" y="44" fill="#ECEEF2" font-family="{MONO}" font-size="9.5" text-anchor="middle">Nut</text>
            <line x1="534" y1="50" x2="534" y2="150" stroke="#D4A853" stroke-width="2.4" />

            <g fill="#101215" stroke="#D4A853" stroke-width="1.35">
              <circle cx="420" cy="60" r="8.2" />
              <circle cx="420" cy="76" r="8.2" />
              <circle cx="420" cy="140" r="8.2" />
            </g>
            <g fill="#D4A853" font-family="{MONO}" font-size="9" font-weight="500" text-anchor="middle">
              <text x="420" y="63.2">-3</text>
              <text x="420" y="79.2">-3</text>
              <text x="420" y="143.2">-3</text>
            </g>

            <g fill="#101215" stroke="#5E6573" stroke-width="1.15">
              <circle cx="458" cy="92" r="8.2" />
              <circle cx="496" cy="108" r="8.2" />
              <circle cx="496" cy="124" r="8.2" />
            </g>
            <g fill="#8E95A2" font-family="{MONO}" font-size="9" text-anchor="middle">
              <text x="458" y="95.2">-2</text>
              <text x="496" y="111.2">-1</text>
              <text x="496" y="127.2">-1</text>
            </g>

            <g font-family="{MONO}" font-size="10" text-anchor="middle">
              <text x="420" y="172" fill="#D4A853">-3</text>
              <text x="458" y="172" fill="#5E6573">-2</text>
              <text x="496" y="172" fill="#5E6573">-1</text>
              <text x="524" y="172" fill="#ECEEF2">0</text>
              <text x="562" y="172" fill="#5E6573">1</text>
              <text x="618" y="172" fill="#5E6573">2</text>
              <text x="674" y="172" fill="#5E6573">3</text>
            </g>
          </svg>
        </div>
        <p class="prose-note">Open strings cannot move below fret 0, so shifting a song normally forces awkward barre chords or retuning.</p>
      </section>

      <section class="section-block" aria-labelledby="solution-heading">
        <h2 id="solution-heading">How FretShift solves it</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 218" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Your Guitar splits into two paths: Hit Detection to Original Tab, and Digital Drop Pedal minus 3 to Speakers and Headphones">
            <rect x="28" y="79" width="136" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="96" y="105" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Your Guitar</text>
            <text x="96" y="123" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Original frets</text>

            <path d="M 164 109 L 186 109 C 200 109, 200 58, 214 58 L 224 58" fill="none" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="219,54 225,58 219,62" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <path d="M 164 109 L 186 109 C 200 109, 200 160, 214 160 L 224 160" fill="none" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="219,156 225,160 219,164" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <rect x="228" y="28" width="184" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="320" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Hit Detection</text>
            <text x="320" y="72" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Grades raw strings</text>

            <line x1="412" y1="58" x2="446" y2="58" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="441,54 447,58 441,62" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <rect x="450" y="28" width="262" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="581" y="54" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Original Tab</text>
            <text x="581" y="72" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Play the exact charted shapes</text>

            <rect x="228" y="130" width="184" height="60" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="320" y="156" fill="#D4A853" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Digital Drop Pedal (-3)</text>
            <text x="320" y="174" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Shifts live guitar audio</text>

            <line x1="412" y1="160" x2="446" y2="160" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="441,156 447,160 441,164" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <rect x="450" y="130" width="262" height="60" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="581" y="156" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Speakers / Headphones</text>
            <text x="581" y="174" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Matches the shifted band; drums stay unshifted</text>
          </svg>
        </div>
        <p class="prose-note">By default, FretShift leaves the on-screen tab untouched and grades your unshifted strings directly.<br />A built-in drop pedal shifts your guitar audio to match the band while drums stay at original pitch.</p>
      </section>

      <section class="section-block" aria-labelledby="capo-heading">
        <h2 id="capo-heading">Playing acoustic or through a room amp</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 236" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Before and after fretboard showing a Capo 4 song shifted minus 2 by sliding the capo to Fret 2 while keeping the identical chord shape">
            <text x="28" y="60" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500">Charted song</text>
            <text x="28" y="77" fill="#8E95A2" font-family="{SANS}" font-size="11.5">Capo on fret 4</text>

            <g stroke="#1E2128" stroke-width="1">
              <line x1="244" y1="38" x2="244" y2="88" />
              <line x1="308" y1="38" x2="308" y2="88" />
              <line x1="372" y1="38" x2="372" y2="88" />
              <line x1="436" y1="38" x2="436" y2="88" />
              <line x1="500" y1="38" x2="500" y2="88" />
              <line x1="564" y1="38" x2="564" y2="88" />
              <line x1="628" y1="38" x2="628" y2="88" />
            </g>

            <g stroke="#4B5263" stroke-width="1">
              <line x1="180" y1="38" x2="628" y2="38" />
              <line x1="180" y1="48" x2="628" y2="48" />
              <line x1="180" y1="58" x2="628" y2="58" />
              <line x1="180" y1="68" x2="628" y2="68" />
              <line x1="180" y1="78" x2="628" y2="78" />
              <line x1="180" y1="88" x2="628" y2="88" />
            </g>
            <line x1="180" y1="36" x2="180" y2="90" stroke="#ECEEF2" stroke-width="2" />

            <rect x="399" y="32" width="10" height="62" rx="3" fill="#4B5263" stroke="#8E95A2" stroke-width="1" />

            <g fill="#ECEEF2">
              <circle cx="468" cy="58" r="5.2" />
              <circle cx="532" cy="68" r="5.2" />
              <circle cx="532" cy="78" r="5.2" />
            </g>
            <text x="646" y="67" fill="#8E95A2" font-family="{SANS}" font-size="11.5">Hand shape</text>

            <line x1="404" y1="115" x2="284" y2="115" stroke="#D4A853" stroke-width="1.4" />
            <polyline points="290,110 283,115 290,120" fill="none" stroke="#D4A853" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" />
            <text x="418" y="119" fill="#D4A853" font-family="{SANS}" font-size="11.5" font-weight="500">Slide capo -2 frets</text>

            <text x="28" y="162" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500">Shifted -2</text>
            <text x="28" y="179" fill="#D4A853" font-family="{SANS}" font-size="11.5">Capo on fret 2</text>

            <g stroke="#1E2128" stroke-width="1">
              <line x1="244" y1="140" x2="244" y2="190" />
              <line x1="308" y1="140" x2="308" y2="190" />
              <line x1="372" y1="140" x2="372" y2="190" />
              <line x1="436" y1="140" x2="436" y2="190" />
              <line x1="500" y1="140" x2="500" y2="190" />
              <line x1="564" y1="140" x2="564" y2="190" />
              <line x1="628" y1="140" x2="628" y2="190" />
            </g>

            <g stroke="#4B5263" stroke-width="1">
              <line x1="180" y1="140" x2="628" y2="140" />
              <line x1="180" y1="150" x2="628" y2="150" />
              <line x1="180" y1="160" x2="628" y2="160" />
              <line x1="180" y1="170" x2="628" y2="170" />
              <line x1="180" y1="180" x2="628" y2="180" />
              <line x1="180" y1="190" x2="628" y2="190" />
            </g>
            <line x1="180" y1="138" x2="180" y2="192" stroke="#ECEEF2" stroke-width="2" />

            <rect x="271" y="134" width="10" height="62" rx="3" fill="#D4A853" />

            <g fill="#ECEEF2">
              <circle cx="340" cy="160" r="5.2" />
              <circle cx="404" cy="170" r="5.2" />
              <circle cx="404" cy="180" r="5.2" />
            </g>
            <text x="646" y="169" fill="#ECEEF2" font-family="{SANS}" font-size="11.5">Same shape</text>

            <g font-family="{MONO}" font-size="10" text-anchor="middle">
              <text x="168" y="216" fill="#5E6573">0</text>
              <text x="212" y="216" fill="#5E6573">1</text>
              <text x="276" y="216" fill="#D4A853" font-weight="600">2</text>
              <text x="340" y="216" fill="#5E6573">3</text>
              <text x="404" y="216" fill="#8E95A2">4</text>
              <text x="468" y="216" fill="#5E6573">5</text>
              <text x="532" y="216" fill="#5E6573">6</text>
              <text x="596" y="216" fill="#5E6573">7</text>
            </g>
          </svg>
        </div>
        <p class="prose-note">Turn on Move Physical Capo in Sound &amp; Real Guitar if you hear your un-amplified strings in the room.</p>
      </section>

      <section class="extra-rows" aria-label="Additional Real Guitar options">
        <div class="extra-row">
          <div class="extra-title">Stay in Standard E</div>
          <div class="extra-desc">Play Eb or D-Standard songs without touching your tuning pegs.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Capo Fret Numbers</div>
          <div class="extra-desc">Switch between physical inlay numbers and capo-relative tab numbers.</div>
        </div>
      </section>

{ch05_details}"""

    return {
        "index": {
            "num": 1,
            "slug": "",
            "nav_label": "Quick Start",
            "title": "FretShift Manual",
            "summary": "Play real guitar, shift any song to your voice, and jam with friends.",
            "keywords": "quick start install unzip yarg song folders main menu overview",
            "body": ch01_body,
        },
        "instruments-and-audio": {
            "num": 2,
            "slug": "instruments-and-audio",
            "nav_label": "Instruments",
            "title": "Instruments and Audio",
            "summary": "Separate hardware rigs from player accounts, check live rig status, and calibrate devices.",
            "keywords": "instruments audio hardware rig player account bindings calibration bluetooth mic seated standby unplugged gamepad",
            "body": ch02_body,
        },
        "players-and-couch-coop": {
            "num": 3,
            "slug": "players-and-couch-coop",
            "nav_label": "Couch Co-Op",
            "title": "Couch Co-Op",
            "summary": "Pass instruments in one click, expand beyond four seats with Stage Dock, and claim guest scores.",
            "keywords": "couch coop local multiplayer pass guitar swap player stage dock unlimited rigs guest score claim note speed lefty flip",
            "body": ch03_body,
        },
        "real-guitar-setup": {
            "num": 4,
            "slug": "real-guitar-setup",
            "nav_label": "Real Guitar",
            "title": "Real Guitar",
            "summary": "Plug in with a Real Tone Cable or ASIO interface, dual-path audio, and five progressive tiers.",
            "keywords": "real guitar real tone cable usb asio focusrite dual path monitor clean crunch acoustic tiers practice studio auto ramp",
            "body": ch04_body,
        },
        "real-guitar-transpose": {
            "num": 5,
            "slug": "real-guitar-transpose",
            "nav_label": "Transposing",
            "title": "Transposing Real Guitar",
            "summary": "Shift songs without re-learning chords using Digital Drop Pedal, optional Move Physical Capo, and Standard E.",
            "keywords": "transposing transpose real guitar tab drop pedal digital shift move physical capo smart capo standard e capo fret numbers",
            "body": ch05_body,
        },
    }
