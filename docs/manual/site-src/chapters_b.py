"""Topics 6 to 10 of the minimalist FretShift Player Manual."""

from __future__ import annotations

from chapters_a import MONO, SANS, details_block


def build_chapters_b(R: str) -> dict[str, dict]:
    """Return metadata and minimalist HTML bodies for Topics 6 to 10."""
    img = f"{R}assets/v3-crops"

    # ------------------------------------------------------------------
    # Topic 6: Tuning
    # ------------------------------------------------------------------
    ch06_details = details_block(
        '          <p>Chord purity: multi-string chords require <span class="tech-mono">75%</span> string quorum and <span class="tech-mono">87%</span> harmonic purity (roughly <span class="tech-mono">+/-35c</span>). On capo songs, a quick strum launches automatically when all strings fall within <span class="tech-mono">-15c</span> to <span class="tech-mono">+20c</span>.</p>\n'
        '          <p>Software Auto-Trim: pressing <span class="tech-mono">Yellow (Y)</span> shifts the pitch detector reference window (clamped to <span class="tech-mono">+/-30c</span>) across Quickplay, Practice, and Tour for the current session.</p>\n'
        '          <p>Live diagnostics: the Pitch Health indicator stays hidden unless rolling pitch drifts past <span class="tech-mono">+/-18c</span> with <span class="tech-mono">2+</span> intonation misses. Open Pause anytime to use the live chromatic Mini-Tuner without leaving an active Tour gig.</p>'
    )

    ch06_body = f"""      <header class="page-header">
        <h1>Tuning and Pitch Checks</h1>
        <p class="subtitle">Stay locked in tune with fast session checks, one-click capo trim, and zero on-screen clutter.</p>
      </header>

      <section class="section-block" aria-labelledby="tuner-heading">
        <h2 id="tuner-heading">Session tuner and Auto-Trim</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 198" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Three-step tuning flow: Open Tune once per tuning, Quick Capo Check strum, and optional one-click Auto-Trim; Pitch Health stays hidden during play unless strings drift">
            <!-- Step 1 -->
            <rect x="28" y="34" width="194" height="72" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="125" y="64" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">1. Open Tune</text>
            <text x="125" y="84" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Verifies once per tuning</text>

            <line x1="222" y1="70" x2="262" y2="70" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="256,65.5 263,70 256,74.5" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Step 2 -->
            <rect x="266" y="34" width="206" height="72" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="369" y="64" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">2. Quick Capo Check</text>
            <text x="369" y="84" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Fast 6-string strum test</text>

            <line x1="472" y1="70" x2="512" y2="70" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="506,65.5 513,70 506,74.5" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Step 3 (gold focal highlight) -->
            <rect x="516" y="34" width="196" height="72" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="614" y="64" fill="#D4A853" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">Auto-Trim (Optional)</text>
            <text x="614" y="84" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">1-click offset if sharp</text>

            <!-- Quiet gameplay indicator strip -->
            <line x1="28" y1="136" x2="712" y2="136" stroke="#1E2128" stroke-width="1" />
            <circle cx="40" cy="164" r="4" fill="none" stroke="#8E95A2" stroke-width="1.25" />
            <text x="56" y="168" fill="#8E95A2" font-family="{SANS}" font-size="12">During gameplay: Pitch Health stays invisible unless your strings drift out of tune.</text>
          </svg>
        </div>
        <p class="prose-note">The session tuner verifies your strings once and skips automatically on consecutive songs in the same tuning. If a tight capo pulls notes slightly sharp, press Yellow to trim the detector in software.</p>
      </section>

      <section class="section-block" aria-labelledby="lab-heading">
        <h2 id="lab-heading">60-Second Guitar Lab</h2>
        <div class="extra-rows">
          <div class="extra-row">
            <div class="extra-title">1. Signal and Amp</div>
            <div class="extra-desc">Check input levels and audition Dry, Clean, Crunch, and Acoustic monitor tones.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title">2. Quick Tune</div>
            <div class="extra-desc">Lock all six strings with automatic warning if you left a capo clamped on.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title">3. Pitch and Trim</div>
            <div class="extra-desc">Inspect per-string offsets and test one-click software Auto-Trim live.</div>
          </div>
          <div class="extra-row">
            <div class="extra-title">4. Drop-Pedal Test</div>
            <div class="extra-desc">Strum over a built-in backing groove while switching key shifts in real time.</div>
          </div>
        </div>
      </section>

{ch06_details}"""

    # ------------------------------------------------------------------
    # Topic 7: Vocals
    # ------------------------------------------------------------------
    ch07_details = details_block(
        '          <p>Vocal presets (plus custom <span class="tech-mono">A1</span> to <span class="tech-mono">E6</span>): Bass (<span class="tech-mono">E2-E3</span>), Baritone (<span class="tech-mono">G2-G3</span>), Baritenor default (<span class="tech-mono">C3-D4</span>), Tenor (<span class="tech-mono">C3-G4</span>), Alto (<span class="tech-mono">F3-F5</span>), and Soprano (<span class="tech-mono">C4-C6</span>).</p>\n'
        '          <p>Key shift range: <span class="tech-mono">-6</span> to <span class="tech-mono">+6</span> semitones, saved automatically per song to <span class="tech-mono">song_transpose.json</span> without modifying your song files.</p>\n'
        '          <p>Shortcuts and controls: cycle <span class="tech-mono">Guide Vocals</span> (<span class="tech-mono">100% / 50% / 25% / Mute</span>) in the Pre-Song Lobby, or tap <span class="tech-mono">- / +</span> and <span class="tech-mono">Apply Key &amp; Restart</span> inside Pause without abandoning an active Tour gig.</p>'
    )

    ch07_body = f"""      <header class="page-header">
        <h1>Vocals and Key Shift</h1>
        <p class="subtitle">Fit any song to your natural singing voice while keeping the full band locked in sync.</p>
      </header>

      <section class="section-block" aria-labelledby="autofit-heading">
        <h2 id="autofit-heading">Vocal range Auto-Fit</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 214" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Pitch bar diagram showing an original song shifted down 3 semitones into your comfortable vocal range while drums remain unshifted">
            <!-- Pitch grid lines (stop cleanly at divider above Drums row) -->
            <g stroke="#1E2128" stroke-width="1">
              <line x1="210" y1="36" x2="210" y2="156" />
              <line x1="305" y1="36" x2="305" y2="156" />
              <line x1="400" y1="36" x2="400" y2="156" />
              <line x1="495" y1="36" x2="495" y2="156" />
              <line x1="590" y1="36" x2="590" y2="156" />
              <line x1="685" y1="36" x2="685" y2="156" />
            </g>

            <!-- Pitch scale labels -->
            <g fill="#5E6573" font-family="{MONO}" font-size="10" text-anchor="middle">
              <text x="210" y="26">E2</text>
              <text x="305" y="26">C3</text>
              <text x="400" y="26">G3</text>
              <text x="495" y="26">D4</text>
              <text x="590" y="26">A4</text>
              <text x="685" y="26">E5</text>
            </g>

            <!-- Player comfortable range highlight zone (C3 to D4: x=305..495) -->
            <rect x="305" y="38" width="190" height="106" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" stroke-dasharray="3 3" />
            <text x="400" y="54" fill="#8E95A2" font-family="{SANS}" font-size="10.5" text-anchor="middle">Your comfortable range</text>

            <!-- Row 1: Original song -->
            <text x="28" y="84" fill="#8E95A2" font-family="{SANS}" font-size="12.5">Original song</text>
            <rect x="392" y="69" width="174" height="22" rx="4" fill="#0A0B0D" stroke="#8E95A2" stroke-width="1.1" />
            <text x="479" y="84" fill="#ECEEF2" font-family="{SANS}" font-size="11" text-anchor="middle">Too high on chorus</text>

            <!-- Auto-Fit shift arrow -->
            <line x1="552" y1="103" x2="498" y2="103" stroke="#D4A853" stroke-width="1.35" />
            <polyline points="504,99 497,103 504,107" fill="none" stroke="#D4A853" stroke-width="1.35" stroke-linecap="round" stroke-linejoin="round" />
            <text x="564" y="107" fill="#D4A853" font-family="{SANS}" font-size="11.5" font-weight="500">Auto-Fit (-3)</text>

            <!-- Row 2: Shifted band (single gold accent) -->
            <text x="28" y="129" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500">Shifted band</text>
            <rect x="315" y="114" width="174" height="22" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.3" />
            <text x="402" y="129" fill="#D4A853" font-family="{SANS}" font-size="11" font-weight="500" text-anchor="middle">Fits inside your range</text>

            <!-- Row 3: Drums stay unshifted -->
            <line x1="28" y1="156" x2="712" y2="156" stroke="#1E2128" stroke-width="1" />
            <text x="28" y="180" fill="#8E95A2" font-family="{SANS}" font-size="12">Drums and crowd</text>
            <text x="305" y="180" fill="#ECEEF2" font-family="{SANS}" font-size="12">Stay unshifted at original pitch for crisp timing</text>
          </svg>
        </div>
        <p class="prose-note">Set your vocal range once on your Player Account, then select Auto-Fit Voice in the Pre-Song Lobby. FretShift remembers your shift per song and keeps drums unshifted so every groove stays punchy.</p>
      </section>

      <section class="section-block" aria-label="Pause menu key shift screenshot">
        <figure class="shot">
          <img src="{img}/shot-pause-keyshift.webp" alt="Pause menu with Runtime Key Shift and Mute Singer controls" width="1600" height="760" loading="lazy" />
          <figcaption>Pause menu lets you shift the key or mute the studio singer mid-song without losing a Tour gig.</figcaption>
        </figure>
      </section>

      <section class="extra-rows" aria-label="Vocal options">
        <div class="extra-row">
          <div class="extra-title">Mute Singer</div>
          <div class="extra-desc">Lower or mute the studio guide vocalist in the Pre-Song Lobby or anytime from the Pause menu.</div>
        </div>
      </section>

{ch07_details}"""

    # ------------------------------------------------------------------
    # Topic 8: Band Tour
    # ------------------------------------------------------------------
    ch08_details = details_block(
        '          <p>Curated and auto-generated tours: pick built-in themed circuits or play automatically generated Artist tours (<span class="tech-mono">3+</span> songs) and Genre or Decade tours (<span class="tech-mono">6+</span> songs) assembled from your installed library.</p>\n'
        '          <p>Promoter Wagers and AI Forge: accept optional score or star wagers for bonus cash and Forge Tokens (<span class="tech-mono">1 FT</span>) to craft permanent custom keepsakes. Tour gear perks apply only inside Band Tour and have <span class="tech-mono">0%</span> effect on Quickplay scores.</p>\n'
        '          <p>Inline song swapper: if a curated gig lists a track you do not own, select <span class="tech-mono">Swap Track</span> or <span class="tech-mono">Auto-Sub</span> directly inside the Active Tour Hub. Backing out to the Main Menu keeps your tour commitment paused safely.</p>'
    )

    ch08_body = f"""      <header class="page-header">
        <h1>Band Tour and Gear Shop</h1>
        <p class="subtitle">Grow your band across four eras, tour your own song library, and unlock 3D stage gear.</p>
      </header>

      <section class="section-block" aria-labelledby="era-heading">
        <h2 id="era-heading">Era progression and split career</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 218" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Four band eras from Local Garage to Private Jet unlock fans, cash, and Tour Gear while Arena Tour and Session Pro careers progress together">
            <!-- Era track line -->
            <line x1="86" y1="46" x2="654" y2="46" stroke="#4B5263" stroke-width="1.25" />
            <line x1="464" y1="46" x2="654" y2="46" stroke="#D4A853" stroke-width="1.5" />

            <!-- 4 Era nodes -->
            <circle cx="86" cy="46" r="5" fill="#101215" stroke="#8E95A2" stroke-width="1.5" />
            <circle cx="275" cy="46" r="5" fill="#101215" stroke="#ECEEF2" stroke-width="1.5" />
            <circle cx="464" cy="46" r="5" fill="#101215" stroke="#ECEEF2" stroke-width="1.5" />
            <circle cx="654" cy="46" r="6" fill="#D4A853" />

            <g font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">
              <text x="86" y="74" fill="#ECEEF2">Local Garage</text>
              <text x="275" y="74" fill="#ECEEF2">Tour Van</text>
              <text x="464" y="74" fill="#ECEEF2">Tour Bus</text>
              <text x="654" y="74" fill="#D4A853">Private Jet</text>
            </g>
            <g font-family="{MONO}" font-size="10.5" fill="#8E95A2" text-anchor="middle">
              <text x="86" y="93">0 fans</text>
              <text x="275" y="93">500 fans</text>
              <text x="464" y="93">2,500 fans</text>
              <text x="654" y="93">10,000 fans</text>
            </g>

            <!-- Divider -->
            <line x1="28" y1="118" x2="712" y2="118" stroke="#1E2128" stroke-width="1" />

            <!-- Split Career row -->
            <text x="28" y="164" fill="#8E95A2" font-family="{SANS}" font-size="12">Shared career progress</text>

            <rect x="210" y="138" width="236" height="54" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="328" y="161" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">Arena Tour Rank</text>
            <text x="328" y="179" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">5-fret, drums, keys, and vocals</text>

            <rect x="476" y="138" width="236" height="54" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="594" y="161" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">Session Pro Rank</text>
            <text x="594" y="179" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">Real Guitar, Pro Bass, Pro Drums</text>
          </svg>
        </div>
        <p class="prose-note">Clear gigs to earn fans, cash, and Tour Gear Shop unlocks. Career progression and your permanent gear locker stay shared across solo sessions and full couch band nights.</p>
      </section>

      <section class="section-block" aria-label="Active Tour Hub screenshot">
        <figure class="shot">
          <img src="{img}/shot-active-tour.webp" alt="Active Tour Hub with gig progress and inline song swaps" width="1600" height="860" loading="lazy" />
          <figcaption>Active Tour Hub showing gig setlists, inline song swaps, and Tour Gear Shop unlocks.</figcaption>
        </figure>
      </section>

      <section class="extra-rows" aria-label="Band Tour extras">
        <div class="extra-row">
          <div class="extra-title">3D Gear Shop</div>
          <div class="extra-desc">Spend tour earnings on 3D instruments, highways, fret gems, badges, and six playable 3D stages.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Inline Song Swapper</div>
          <div class="extra-desc">Replace any missing track in a curated gig inline, or use Auto-Sub to fill the setlist.</div>
        </div>
      </section>

{ch08_details}"""

    # ------------------------------------------------------------------
    # Topic 9: Online Co-Op
    # ------------------------------------------------------------------
    ch09_details = details_block(
        '          <p>Direct networking: peer rooms connect over <span class="tech-mono">UDP 27777</span> and discover local hosts on the same network over <span class="tech-mono">UDP 27778</span>. No user account or central matchmaking server is required.</p>\n'
        '          <p>Internet play: install free Tailscale on each PC and share your Tailscale IPv4 inside the <span class="tech-mono">fretshift://&lt;host&gt;:27777?pin=&lt;XXXXXX&gt;</span> link for zero router port-forwarding. For Direct IP hosting, forward <span class="tech-mono">UDP 27777</span> and allow <span class="tech-mono">YARG.exe</span> through Windows Firewall.</p>\n'
        '          <p>Audio and tour sync: vocals and Real Guitar audio stream directly with low latency, Smart Capo drops sync on song start, and online wager guests can choose Matched Stakes (<span class="tech-mono">100%</span>) or a risk-free Session Cut (<span class="tech-mono">25%</span>).</p>'
    )

    ch09_body = f"""      <header class="page-header">
        <h1>Online Co-Op</h1>
        <p class="subtitle">Host a private Band Room over LAN or Tailscale with zero accounts or central servers.</p>
      </header>

      <section class="section-block" aria-labelledby="direct-heading">
        <h2 id="direct-heading">Direct host-to-friend session</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 198" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Three-step online flow: Host creates room and shares invite link, friends connect directly over LAN or Tailscale, and shared songs match automatically">
            <!-- Node 1 -->
            <rect x="28" y="38" width="194" height="76" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="125" y="69" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">1. Host Room</text>
            <text x="125" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Copies private invite link</text>

            <line x1="222" y1="76" x2="264" y2="76" stroke="#D4A853" stroke-width="1.3" />
            <polyline points="258,71.5 265,76 258,80.5" fill="none" stroke="#D4A853" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Node 2 (gold focal highlight) -->
            <rect x="268" y="38" width="204" height="76" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="370" y="69" fill="#D4A853" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">2. Direct Join</text>
            <text x="370" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">LAN or Tailscale peer link</text>

            <line x1="472" y1="76" x2="514" y2="76" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="508,71.5 515,76 508,80.5" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Node 3 -->
            <rect x="518" y="38" width="194" height="76" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="615" y="69" fill="#ECEEF2" font-family="{SANS}" font-size="13" font-weight="500" text-anchor="middle">3. Play Together</text>
            <text x="615" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11.5" text-anchor="middle">Shared songs auto-matched</text>

            <!-- Quiet bottom note -->
            <line x1="28" y1="142" x2="712" y2="142" stroke="#1E2128" stroke-width="1" />
            <text x="370" y="170" fill="#8E95A2" font-family="{SANS}" font-size="12" text-anchor="middle">Direct peer-to-peer connection with live vocal and guitar audio streaming</text>
          </svg>
        </div>
        <p class="prose-note">Open Online Band Room, copy your invite link, and send it to friends. The song list automatically highlights tracks everyone owns and warns if someone has a different chart version.</p>
      </section>

      <section class="section-block" aria-label="Online Band Room screenshot">
        <figure class="shot">
          <img src="{img}/shot-online-ready.webp" alt="Online Band Room lobby with four ready players and shared library status" width="1600" height="860" loading="lazy" />
          <figcaption>Online Band Room showing connected players, live latency, and shared library status.</figcaption>
        </figure>
      </section>

      <section class="extra-rows" aria-label="Online Co-Op extras">
        <div class="extra-row">
          <div class="extra-title">Online Band Tours</div>
          <div class="extra-desc">Hosts can launch active Band Tour gigs for the whole room, sharing progress across every seat.</div>
        </div>
      </section>

{ch09_details}"""

    # ------------------------------------------------------------------
    # Topic 10: Charting
    # ------------------------------------------------------------------
    sample_tour_json = """{
  "Version": 3,
  "Id": "custom-acoustic-night",
  "Name": "Unplugged Living Room",
  "Description": "Three acoustic favorites for couch night.",
  "Gigs": [
    {
      "Name": "Coffeehouse Opener",
      "VenueId": "coffeehouse",
      "Songs": ["Song Title 1", "Song Title 2", "Song Title 3"]
    }
  ]
}"""

    ch10_details = details_block(
        '          <p>Supported formats: <span class="tech-mono">notes.mid</span>, <span class="tech-mono">notes.chart</span>, packed <span class="tech-mono">.sng</span>, RB CON packages, and linked 5-tier <span class="tech-mono">realguitar.json</span> charts. FretShift builds a lightweight <span class="tech-mono">.rglinks</span> index so large libraries scan quickly on startup.</p>\n'
        '          <p>Four benchmark gates: Gate 1 Vocals (pYIN vocal pitch alignment), Gate 2 5-Fret (neck-flow ergonomics), Gate 3 Real Guitar (<span class="tech-mono">YARG.Core</span> capo and transpose verification), and Gate 4 Audio DSP (live pitch shift accuracy within <span class="tech-mono">&lt;= 15 cents</span> with drums unshifted).</p>\n'
        '          <p>Custom tour location: place a <span class="tech-mono">.json</span> file in <span class="tech-mono">%LOCALAPPDATA%Low\\YARC\\YARG\\dev\\custom\\tours\\</span> and reopen Band Tour:</p>\n'
        '          <div class="tech-pre-wrap">\n'
        '            <button type="button" class="copy-btn" data-copy-target="tourJsonSample">Copy</button>\n'
        f'            <pre class="tech-pre" id="tourJsonSample">{sample_tour_json}</pre>\n'
        "          </div>"
    )

    ch10_body = f"""      <header class="page-header">
        <h1>Charting and Custom Tours</h1>
        <p class="subtitle">Build verified charts from legal sources, manage song folders, and drop in one-file custom tours.</p>
      </header>

      <section class="section-block" aria-labelledby="chart-flow-heading">
        <h2 id="chart-flow-heading">Charting and quality verification</h2>
        <div class="diagram-frame">
          <svg viewBox="0 0 740 198" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Four-stage charting pipeline: Audio and PDF sheet music, Auto-Chart, 4-Gate Benchmark Check, and Drop into Song Folder">
            <!-- Stage 1 -->
            <rect x="24" y="40" width="150" height="72" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="99" y="69" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">1. Legal Sources</text>
            <text x="99" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">Audio + clean PDF</text>

            <line x1="174" y1="76" x2="201" y2="76" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="196,72 202,76 196,80" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Stage 2 -->
            <rect x="204" y="40" width="150" height="72" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="279" y="69" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">2. Auto-Chart</text>
            <text x="279" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">Vocals and guitar</text>

            <line x1="354" y1="76" x2="381" y2="76" stroke="#D4A853" stroke-width="1.25" />
            <polyline points="376,72 382,76 376,80" fill="none" stroke="#D4A853" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Stage 3 (gold focal highlight) -->
            <rect x="384" y="40" width="152" height="72" rx="4" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.25" />
            <text x="460" y="69" fill="#D4A853" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">3. 4-Gate Check</text>
            <text x="460" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">Pitch, flow, capo, DSP</text>

            <line x1="536" y1="76" x2="563" y2="76" stroke="#8E95A2" stroke-width="1.25" />
            <polyline points="558,72 564,76 558,80" fill="none" stroke="#8E95A2" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round" />

            <!-- Stage 4 -->
            <rect x="566" y="40" width="150" height="72" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
            <text x="641" y="69" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500" text-anchor="middle">4. Song Folder</text>
            <text x="641" y="89" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="middle">Refresh and play</text>

            <!-- Quiet bottom note -->
            <line x1="24" y1="142" x2="716" y2="142" stroke="#1E2128" stroke-width="1" />
            <text x="370" y="170" fill="#8E95A2" font-family="{SANS}" font-size="12" text-anchor="middle">Song folders stay clean: per-song key shifts save separately from chart files</text>
          </svg>
        </div>
        <p class="prose-note">Build charts from your own legally obtained audio and clean PDF sheet music or tablature, verify them across four automated accuracy checks, and refresh your library to play.</p>
      </section>

      <section class="section-block" aria-labelledby="custom-tours-heading">
        <h2 id="custom-tours-heading">One-file custom tours</h2>
        <p class="prose-note">Drop a single JSON file into your custom tours folder to publish your own themed Band Tour circuits directly in the Tour Catalog. Open Technical details below for the folder path and template.</p>
      </section>

      <section class="extra-rows" aria-label="Quick fixes">
        <div class="extra-row">
          <div class="extra-title">Crackling Guitar Input</div>
          <div class="extra-desc">Set Windows input to 48000 Hz or pick an ASIO driver in Sound and Real Guitar.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Muffled Vocal Mic</div>
          <div class="extra-desc">Switch from Bluetooth headphones to a wired USB mic to avoid low-bandwidth headset mode.</div>
        </div>
        <div class="extra-row">
          <div class="extra-title">Missing New Songs</div>
          <div class="extra-desc">Open Settings &gt; Song Folders and select Refresh Library to update the scan cache.</div>
        </div>
      </section>

{ch10_details}"""

    return {
        "real-guitar-detection": {
            "num": 6,
            "slug": "real-guitar-detection",
            "nav_label": "Tuning",
            "title": "Tuning and Pitch Checks",
            "summary": "Session-aware tuner, quick capo verification, one-click Auto-Trim, and the 60-Second Guitar Lab.",
            "keywords": "tuning tuner pitch check auto trim capo guard pitch health pause mini tuner 60s guitar lab chord detection",
            "body": ch06_body,
        },
        "vocals-and-transpose": {
            "num": 7,
            "slug": "vocals-and-transpose",
            "nav_label": "Vocals",
            "title": "Vocals and Key Shift",
            "summary": "Fit any song to your vocal range with Auto-Fit, keep drums unshifted, and mute the studio singer.",
            "keywords": "vocals auto fit voice key shift range presets bass baritone baritenor tenor alto soprano mute singer guide vocals pause",
            "body": ch07_body,
        },
        "band-tour-and-shop": {
            "num": 8,
            "slug": "band-tour-and-shop",
            "nav_label": "Band Tour",
            "title": "Band Tour and Gear Shop",
            "summary": "Four band eras, shared solo and band career progression, inline song swaps, and the 3D Gear Shop.",
            "keywords": "band tour era local garage tour van bus private jet split career arena pro gear shop 3d stages inline song swapper wagers ai forge",
            "body": ch08_body,
        },
        "online-coop": {
            "num": 9,
            "slug": "online-coop",
            "nav_label": "Online Co-Op",
            "title": "Online Co-Op",
            "summary": "Host direct peer-to-peer Band Rooms over LAN or Tailscale with automatic shared library matching.",
            "keywords": "online coop multiplayer band room host invite link lan tailscale direct ip udp 27777 27778 shared library tour stakes",
            "body": ch09_body,
        },
        "songs-and-troubleshooting": {
            "num": 10,
            "slug": "songs-and-troubleshooting",
            "nav_label": "Charting",
            "title": "Charting and Custom Tours",
            "summary": "Legal PDF-to-chart verification, song formats, one-file JSON custom tours, and quick audio fixes.",
            "keywords": "charting custom tours json song folders rglinks benchmark gates pdf sheet music troubleshooting crackling guitar bluetooth mic",
            "body": ch10_body,
        },
    }
