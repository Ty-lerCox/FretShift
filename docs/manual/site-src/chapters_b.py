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
    # Topic 7: Vocals (Complete 0.7.3 Visual Vocals UI & Key Shift Guide)
    # ------------------------------------------------------------------
    ch07_details = details_block(
        '          <p>Vocal range presets (plus custom <span class="tech-mono">A1</span> to <span class="tech-mono">E6</span>): Bass (<span class="tech-mono">E2-E3</span>), Baritone (<span class="tech-mono">G2-G3</span>), Baritenor default (<span class="tech-mono">C3-D4</span>), Tenor (<span class="tech-mono">C3-G4</span>), Alto (<span class="tech-mono">F3-F5</span>), and Soprano (<span class="tech-mono">C4-C6</span>). Runtime Key Shift spans <span class="tech-mono">-6</span> to <span class="tech-mono">+6</span> semitones and saves per song to <span class="tech-mono">song_transpose.json</span> without modifying chart files.</p>\n'
        '          <p>Scroll Speed and chart metadata: personal <span class="tech-mono">Scroll Speed</span> persists across your Player Account (<span class="tech-mono">3000</span> to <span class="tech-mono">1700 ms</span>, default <span class="tech-mono">2300 ms</span>) and combines automatically with per-chart <span class="tech-mono">song_scroll_speed</span> values defined in Rock Band <span class="tech-mono">.dta</span> or <span class="tech-mono">song.ini</span> metadata.</p>\n'
        '          <p>Harmony and lyric rules: <span class="tech-mono">Shared Harmony Parts (RB3)</span> defaults to <span class="tech-mono">On</span> across Settings, Vocal Options, and Pause. Real chart <span class="tech-mono">$</span>-prefixed harmony lyrics render in both scrolling and static modes, while duplicate <span class="tech-mono">H3</span> syllables matching <span class="tech-mono">H2</span> timing and duration are suppressed on the combined 2-lane rail.</p>'
    )

    ch07_body = f"""      <header class="page-header">
        <h1>Vocals UI and Key Shift</h1>
        <p class="subtitle">Read every bar, arrow, harmony lane, rating callout, scroll speed preset, and practice control in the 0.7.3 Vocals HUD.</p>
      </header>

      <div class="level-bar" role="group" aria-label="Filter vocals guide by skill level">
        <button type="button" class="level-btn active" data-level-filter="all" aria-pressed="true">All Levels</button>
        <button type="button" class="level-btn" data-level-filter="basic" aria-pressed="false">Basic</button>
        <button type="button" class="level-btn" data-level-filter="intermediate" aria-pressed="false">Intermediate</button>
        <button type="button" class="level-btn" data-level-filter="advanced" aria-pressed="false">Advanced</button>
      </div>

      <nav class="section-jumps" aria-label="Vocals page sections">
        <a href="#highway-anatomy">Basic: Highway &amp; Pitch</a>
        <a href="#harmony-lanes">Intermediate: Harmonies &amp; Ratings</a>
        <a href="#scroll-speed-range">Intermediate: Scroll Speed</a>
        <a href="#song-failed-preview">Intermediate: Song Failed</a>
        <a href="#arrows-talkies-duets">Advanced: Duets &amp; Shared Harmonies</a>
        <a href="#vocal-practice">Advanced: Practice &amp; Bot Assist</a>
      </nav>

      <div class="tier-group" id="tier-basic" data-level="basic">
        <div class="tier-head">
          <div class="tier-badge">Basic</div>
          <p class="tier-summary">Start singing right away: read the highway, follow the comet trail, hit talkies, and fit songs to your voice.</p>
        </div>

        <section class="section-block" id="highway-anatomy" aria-labelledby="anatomy-heading">
          <h2 id="anatomy-heading">Annotated vocal highway and core controls</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 430" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Annotated FretShift 0.7.3 Vocals UI diagram showing the vertical Now Line, color-coded H1 Teal, H2 Orange, and H3 Gold pitch tubes, lowered top and bottom lyric rails, hit-gated comet trail, staggered duet arrows, talkie cloud, live hit percentage, multiplier ring, Overdrive drain colors, and Score Box">
              <!-- Top callout labels -->
              <g font-family="{SANS}" font-size="11" fill="#ECEEF2" text-anchor="middle">
                <text x="116" y="24">Pitch Arrows + Trail</text>
                <text x="218" y="24">Now Line</text>
                <text x="382" y="24">Pitch Tubes (True Pitch Height)</text>
                <text x="566" y="24">Talkie Cloud (Any Pitch)</text>
              </g>
              <g font-family="{SANS}" font-size="10" fill="#8E95A2" text-anchor="middle">
                <text x="116" y="39">Lights only on hit</text>
                <text x="218" y="39">Sing here</text>
                <text x="382" y="39">H3 Gold / H2 Orange / H1 Teal</text>
                <text x="566" y="39">Italic spoken or shouted</text>
              </g>
              <!-- Top leader lines -->
              <g stroke="#4B5263" stroke-width="1">
                <line x1="116" y1="45" x2="152" y2="128" />
                <line x1="218" y1="45" x2="218" y2="62" />
                <line x1="382" y1="45" x2="382" y2="100" />
                <line x1="566" y1="45" x2="566" y2="98" />
              </g>

              <!-- Outer Vocal Highway Frame -->
              <rect x="40" y="64" width="660" height="148" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1.1" />
              <!-- Top and Bottom Lyric Gutter Dividers -->
              <line x1="40" y1="90" x2="700" y2="90" stroke="#1E2128" stroke-width="1" />
              <line x1="40" y1="186" x2="700" y2="186" stroke="#1E2128" stroke-width="1" />

              <!-- Subtle Pitch Staff Grid -->
              <g stroke="#1E2128" stroke-width="1">
                <line x1="40" y1="109" x2="700" y2="109" />
                <line x1="40" y1="128" x2="700" y2="128" />
                <line x1="40" y1="147" x2="700" y2="147" />
                <line x1="40" y1="166" x2="700" y2="166" />
                <line x1="496" y1="90" x2="496" y2="186" stroke="#4B5263" />
              </g>

              <!-- Lowered Top Harmony Lyric Rail -->
              <text x="52" y="81" fill="#8E95A2" font-family="{SANS}" font-size="10">Top Rail (H2+H3)</text>
              <text x="226" y="81" fill="#D4A853" font-family="{SANS}" font-size="11.5" font-weight="500">Warm</text>
              <text x="342" y="81" fill="#F2852C" font-family="{SANS}" font-size="11.5" font-weight="500">up in</text>
              <text x="520" y="81" fill="#D4A853" font-family="{SANS}" font-size="11.5" font-style="italic">Hey!</text>

              <!-- Lowered Bottom Lead Lyric Rail -->
              <text x="52" y="203" fill="#8E95A2" font-family="{SANS}" font-size="10">Bottom Rail (H1)</text>
              <text x="226" y="203" fill="#3FD8F5" font-family="{SANS}" font-size="11.5" font-weight="500">Warm</text>
              <text x="342" y="203" fill="#3FD8F5" font-family="{SANS}" font-size="11.5" font-weight="500">up in</text>
              <text x="520" y="203" fill="#3FD8F5" font-family="{SANS}" font-size="11.5" font-style="italic">Hey!</text>

              <!-- Hit-Gated Comet Trail (left of Now Line) -->
              <line x1="88" y1="138" x2="196" y2="138" stroke="#3FD8F5" stroke-width="5" stroke-linecap="round" opacity="0.28" />
              <line x1="112" y1="138" x2="198" y2="138" stroke="#3FD8F5" stroke-width="2" stroke-linecap="round" />

              <!-- Phrase 1: True-Pitch Unison Tube (H1 + H2 at identical vertical pitch) -->
              <rect x="190" y="134" width="118" height="8" rx="4" fill="#3FD8F5" stroke="#F2852C" stroke-width="1.4" />
              <text x="226" y="161" fill="#8E95A2" font-family="{SANS}" font-size="10">Unison: exact same pitch</text>

              <!-- Vertical Now Line (Strike Bar) -->
              <line x1="218" y1="64" x2="218" y2="212" stroke="#ECEEF2" stroke-width="1.8" />

              <!-- Horizontally Staggered Dual Pitch Arrows on Now Line -->
              <polygon points="196,138 206,133 204,138 206,143" fill="#D4A853" />
              <polygon points="207,138 220,132 217,138 220,144" fill="#3FD8F5" />

              <!-- Phrase 2: 3-Part Harmony Chord (H3 Gold high, H2 Orange mid, H1 Teal low) -->
              <rect x="338" y="103" width="118" height="7" rx="3.5" fill="#D4A853" />
              <rect x="338" y="125" width="118" height="7" rx="3.5" fill="#F2852C" />
              <rect x="338" y="147" width="118" height="7" rx="3.5" fill="#3FD8F5" />
              <g font-family="{MONO}" font-size="9.5" font-weight="600">
                <text x="464" y="110" fill="#D4A853">H3</text>
                <text x="464" y="132" fill="#F2852C">H2</text>
                <text x="464" y="154" fill="#3FD8F5">H1</text>
              </g>

              <!-- Phrase 3: Unpitched Talkie Cloud -->
              <rect x="514" y="101" width="108" height="72" rx="4" fill="#101215" stroke="#8E95A2" stroke-width="1.1" stroke-dasharray="3 3" />
              <text x="568" y="134" fill="#ECEEF2" font-family="{SANS}" font-size="10.5" text-anchor="middle">Talkie Cloud</text>
              <text x="568" y="150" fill="#8E95A2" font-family="{SANS}" font-size="9.5" text-anchor="middle">Shimmer on hit</text>

              <!-- Phrase 4: Golden Overdrive Phrase Preview -->
              <rect x="642" y="125" width="46" height="7" rx="3.5" fill="#D4A853" />
              <text x="665" y="117" fill="#D4A853" font-family="{MONO}" font-size="9.5" text-anchor="middle">OD</text>

              <!-- Lower HUD Row: Crowd Meter, Hit %, Orb + H3/H2/H1 Fill Stack, Callout, Overdrive Bar, Timer & Score Box -->
              <!-- Crowd Meter -->
              <rect x="48" y="236" width="14" height="94" rx="7" fill="#0A0B0D" stroke="#4B5263" stroke-width="1.1" />
              <rect x="50" y="274" width="10" height="54" rx="5" fill="#D4A853" />
              <text x="55" y="346" fill="#8E95A2" font-family="{SANS}" font-size="10" text-anchor="middle">Crowd</text>

              <!-- Live Vocal Hit % Pill -->
              <rect x="102" y="252" width="58" height="26" rx="5" fill="#0A0B0D" stroke="#4B5263" stroke-width="1.1" />
              <text x="131" y="269" fill="#ECEEF2" font-family="{MONO}" font-size="11.5" font-weight="600" text-anchor="middle">99.9%</text>

              <!-- Multiplier Ring -->
              <circle cx="186" cy="265" r="18" fill="#0A0B0D" stroke="#3FD8F5" stroke-width="2.2" />
              <text x="186" y="269" fill="#ECEEF2" font-family="{SANS}" font-size="12" font-weight="600" text-anchor="middle">4x</text>

              <!-- Stacked H3 / H2 / H1 Phrase Fill Bars -->
              <rect x="214" y="246" width="78" height="9" rx="4.5" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <rect x="215" y="247" width="48" height="7" rx="3.5" fill="#D4A853" />
              <text x="298" y="254" fill="#D4A853" font-family="{MONO}" font-size="8.5">H3</text>

              <rect x="214" y="260" width="78" height="9" rx="4.5" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <rect x="215" y="261" width="58" height="7" rx="3.5" fill="#F2852C" />
              <text x="298" y="268" fill="#F2852C" font-family="{MONO}" font-size="8.5">H2</text>

              <rect x="214" y="274" width="78" height="9" rx="4.5" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />
              <rect x="215" y="275" width="70" height="7" rx="3.5" fill="#3FD8F5" />
              <text x="298" y="282" fill="#3FD8F5" font-family="{MONO}" font-size="8.5">H1</text>

              <!-- Phrase Rating Callout Pill -->
              <rect x="122" y="296" width="156" height="22" rx="11" fill="#0A0B0D" stroke="#D4A853" stroke-width="1.1" />
              <text x="200" y="311" fill="#D4A853" font-family="{MONO}" font-size="10.5" font-weight="600" text-anchor="middle">DOUBLE PERFECT!</text>

              <!-- Centered Overdrive Drain Bar (Split Key: Solo Studio Gold vs Multiplayer White) -->
              <rect x="342" y="258" width="180" height="14" rx="7" fill="#0A0B0D" stroke="#4B5263" stroke-width="1.1" />
              <rect x="344" y="260" width="86" height="10" rx="5" fill="#D4A853" />
              <rect x="434" y="260" width="86" height="10" rx="5" fill="#FFFFFF" />
              <line x1="432" y1="256" x2="432" y2="274" stroke="#0A0B0D" stroke-width="2" />
              <text x="432" y="292" fill="#ECEEF2" font-family="{SANS}" font-size="10.5" text-anchor="middle">Overdrive Bar</text>
              <text x="432" y="307" fill="#8E95A2" font-family="{SANS}" font-size="10" text-anchor="middle">Solo: Gold  |  Multiplayer: White</text>

              <!-- Song Timer & Score Box -->
              <text x="698" y="246" fill="#ECEEF2" font-family="{MONO}" font-size="10.5" text-anchor="end">1:13 / 5:09</text>
              <rect x="562" y="254" width="138" height="36" rx="5" fill="#0A0B0D" stroke="#4B5263" stroke-width="1.1" />
              <line x1="598" y1="254" x2="598" y2="290" stroke="#1E2128" stroke-width="1" />
              <text x="580" y="276" fill="#ECEEF2" font-family="{SANS}" font-size="12" font-weight="600" text-anchor="middle">2x</text>
              <text x="688" y="277" fill="#ECEEF2" font-family="{MONO}" font-size="13" font-weight="600" text-anchor="end">148,250</text>

              <!-- Bottom 4-column HUD summary legend -->
              <line x1="40" y1="362" x2="700" y2="362" stroke="#1E2128" stroke-width="1" />
              <g font-family="{SANS}" font-size="11" fill="#ECEEF2" font-weight="500">
                <text x="40" y="384">Live Hit %</text>
                <text x="202" y="384">1x-4x + H3/H2/H1</text>
                <text x="382" y="384">Overdrive Drain</text>
                <text x="556" y="384">Timer + Score Box</text>
              </g>
              <g font-family="{SANS}" font-size="10.5" fill="#8E95A2">
                <text x="40" y="402">Caps at 99.9% until 100%</text>
                <text x="202" y="402">Matches 3-lane lyric stack</text>
                <text x="382" y="402">Triggers at 50%+ fill</text>
                <text x="556" y="402">Box hides in Continue Song</text>
              </g>
            </svg>
          </div>

          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Now Line &amp; Pitch Tubes</div>
              <div class="extra-desc">Sing each note as its tube crosses the vertical Now Line. Higher bars mean higher musical pitch: Lead / Harm 1 is Teal, Harm 2 is Warm Orange, and Harm 3 is Studio Gold. Unison notes sit at the exact same pitch height without artificial vertical offsets.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Pitch Arrow &amp; Comet Trail</div>
              <div class="extra-desc">Your pitch arrow folds octaves automatically so singing an octave higher or lower still counts. Its glowing comet trail lights up only while actively hitting a note and flows continuously across long sustains without resetting; when off-pitch or between phrases, the arrow stays plain and unflamed.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Unpitched Talkie Notes</div>
              <div class="extra-desc">Spoken or shouted lyrics appear in italics inside shaded talkie clouds instead of pitch tubes. Speak or sing at any pitch to fill the phrase and illuminate the talkie cloud with a shimmer flare.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Live Hit % &amp; Multiplier</div>
              <div class="extra-desc">Shows live phrase accuracy next to the multiplier ring. Any partial clear below full completion caps at 99.9% so you can distinguish a near-clear from a true 100.0% full clear. Consecutive full phrases build your vocal ring from 1x to 4x (up to 8x during Overdrive).</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Auto-Fit &amp; Mute Singer</div>
              <div class="extra-desc">Save your vocal range on your Player Account for 1-click Auto-Fit (-6 to +6 st, keeping drums unshifted) in the Pre-Song Lobby. Cycle Guide Vocals (100% / 50% / 25% / Mute) in Lobby or adjust Runtime Key Shift and Mute Singer inside Pause.</div>
            </div>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-comet-offnote.webp" alt="Plain unflamed vocal pitch arrow when between notes or off pitch" width="1400" height="292" loading="lazy" />
              <figcaption>Between phrases or off-pitch: the pitch arrow tracks your voice cleanly with no comet flame.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-comet-sustain.webp" alt="Continuous glowing cyan comet trail streaming across a long vocal sustain with an upcoming talkie cloud" width="1400" height="292" loading="lazy" />
              <figcaption>Active sustain: the hit-gated comet trail lights up and streams continuously across the held note ahead of an italic talkie cloud.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-talkie-perfect.webp" alt="Illuminated unpitched talkie cloud with shimmer flare and PERFECT! callout badge" width="1400" height="292" loading="lazy" />
              <figcaption>Unpitched talkie hit: speaking or singing into a talkie illuminates the cloud with a shimmer flare and grades the completed phrase.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-pause-keyshift.webp" alt="Pause menu showing live Runtime Key Shift and Singer Vocals Mute Singer stem slider" width="1400" height="637" loading="lazy" />
              <figcaption>Pause menu with live Runtime Key Shift (-6 to +6 st) and Singer / Vocals stem mixing.</figcaption>
            </figure>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-intermediate" data-level="intermediate">
        <div class="tier-head">
          <div class="tier-badge">Intermediate</div>
          <p class="tier-summary">Master harmony lyric lanes, phrase ratings, Overdrive drain colors, Vocal Scroll Speed, and fail options.</p>
        </div>

        <section class="section-block" id="harmony-lanes" aria-labelledby="lanes-heading">
          <h2 id="lanes-heading">Harmony lyric rails and layout modes</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">1-Lane &amp; 2-Lane Combined</div>
              <div class="extra-desc">Solo vocals uses a single lowered bottom lyric rail clear of the track border. Songs with 2 or 3 harmonies default to 2-Lane Combined: Lead (H1) on the bottom rail and Harm 2 + Harm 3 on the top rail, with duplicate H3 lyrics on identical H2/H3 notes hidden automatically.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">3-Lane View All Tracks</div>
              <div class="extra-desc">Enabling View All Tracks gives every part its own dedicated lyric rail matching the HUD fill stack (H3 Gold top, H2 Orange middle, H1 Teal bottom), with $-flagged chart harmony lyrics unhidden across scrolling and static modes.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Static Lyrics &amp; Position</div>
              <div class="extra-desc">Toggle Static Lyrics live mid-song in Pause or Vocal Options to read phrase-by-phrase lines instead of scrolling syllables, or switch highway placement between Top-Anchored (RB3/RB4 default) and Bottom-Anchored (RB2 layout).</div>
            </div>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-2lane-unison.webp" alt="2-lane combined vocal highway showing lowered lyric rails, true-pitch H1 and H2 unison tubes, and unhidden harmony lyrics" width="1400" height="292" loading="lazy" />
              <figcaption>2-Lane Combined harmony highway: lowered top and bottom lyric gutters, unhidden $ harmony lyrics, and true-pitch unison tubes.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-3lane-order.webp" alt="3-lane View All Tracks vocal highway showing H3 Gold top, H2 Orange middle, and H1 Teal bottom lyric rails" width="1400" height="292" loading="lazy" />
              <figcaption>3-Lane View All Tracks mode: top H3 Gold, middle H2 Warm Orange, and bottom H1 Teal lyric rails match the H3/H2/H1 fill bars below.</figcaption>
            </figure>
          </div>
        </section>

        <section class="section-block" id="hud-overdrive-ratings" aria-labelledby="gauges-heading">
          <h2 id="gauges-heading">Overdrive drain colors and phrase ratings</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Stacked H1 / H2 / H3 Bars</div>
              <div class="extra-desc">Individual phrase progress bars sit beside the multiplier orb, stacked bottom-to-top for H1 Teal, H2 Orange, and H3 Gold so you can read which part is still short of a clear.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Overdrive Drain Key</div>
              <div class="extra-desc">Clearing golden Overdrive phrases charges the center bar; trigger it once half-full or higher during free-form vocal windows. Singleplayer vocals drains in Studio Gold, while Multiplayer vocals drains in crisp White because any singer can activate shared band vocal Overdrive.</div>
            </div>
          </div>

          <div class="ref-table-wrap">
            <table class="ref-table" aria-label="Vocal phrase rating callouts">
              <thead>
                <tr>
                  <th>Phrase Hit %</th>
                  <th>Solo / Single Part</th>
                  <th>2 or 3 Harmonies</th>
                  <th>Meaning</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>100.0%</td>
                  <td><span class="callout-tag gold">PERFECT!</span></td>
                  <td><span class="callout-tag gold">DOUBLE PERFECT!</span> / <span class="callout-tag gold">TRIPLE PERFECT!</span></td>
                  <td>Full phrase clear; builds streak multiplier and awards maximum phrase points.</td>
                </tr>
                <tr>
                  <td>90.0% - 99.9%</td>
                  <td><span class="callout-tag">AWESOME!</span></td>
                  <td><span class="callout-tag">DOUBLE AWESOME!</span> / <span class="callout-tag">TRIPLE AWESOME!</span></td>
                  <td>Just shy of 100% (HUD percentage caps at 99.9% whenever any fraction is missed).</td>
                </tr>
                <tr>
                  <td>80.0% - 89.9%</td>
                  <td><span class="callout-tag">STRONG</span></td>
                  <td>Uses highest part tier</td>
                  <td>Solid pitch lock across most of the phrase, below multiplier streak threshold.</td>
                </tr>
                <tr>
                  <td>70.0% - 79.9%</td>
                  <td><span class="callout-tag">GOOD</span></td>
                  <td>Uses highest part tier</td>
                  <td>Moderate phrase fill; keeps crowd meter stable without advancing streak.</td>
                </tr>
                <tr>
                  <td>60.0% - 69.9%</td>
                  <td><span class="callout-tag">OKAY</span></td>
                  <td>Uses highest part tier</td>
                  <td>Partial phrase hit; check octave comfort or shift song key in Pause.</td>
                </tr>
                <tr>
                  <td>10.0% - 59.9%</td>
                  <td><span class="callout-tag">MESSY</span></td>
                  <td>Uses highest part tier</td>
                  <td>Brief pitch contact; crowd meter drops if No-Fail Mode is Off.</td>
                </tr>
                <tr>
                  <td>0.0% - 9.9%</td>
                  <td><span class="callout-tag">AWFUL</span></td>
                  <td>Uses highest part tier</td>
                  <td>Missed phrase; clears immediately as soon as your live Hit % rises on the next phrase.</td>
                </tr>
              </tbody>
            </table>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-double-perfect.webp" alt="Vocal HUD showing DOUBLE PERFECT! callout when two harmony parts clear 100 percent" width="1400" height="292" loading="lazy" />
              <figcaption>Two harmony parts clearing 100% trigger DOUBLE PERFECT! beneath the multiplier orb.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-od-singleplayer.webp" alt="Singleplayer vocal Overdrive draining in Studio Gold alongside a 2x multiplier and TRIPLE PERFECT! callout" width="1400" height="292" loading="lazy" />
              <figcaption>Singleplayer Overdrive drains in Studio Gold (shown alongside a 3-part TRIPLE PERFECT! clear).</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-od-multiplayer.webp" alt="Multiplayer vocal Overdrive draining in crisp White with suppressed duplicate H3 harmony lyrics" width="1400" height="292" loading="lazy" />
              <figcaption>Multiplayer Overdrive drains in crisp White, and identical H2/H3 syllables render cleanly once on the top rail.</figcaption>
            </figure>
          </div>
        </section>

        <section class="section-block" id="scroll-speed-range" aria-labelledby="scroll-heading">
          <h2 id="scroll-heading">Vocal Scroll Speed (3000 to 1700 ms)</h2>
          <div class="diagram-frame">
            <svg viewBox="0 0 740 236" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Top scale showing all nine RB3DX Vocal Scroll Speed presets from 3000 ms Slowest through 2300 ms Normal to 1700 ms Fastest; bottom pitch ruler showing Solo Auto-Fit and Duet Fit Both, Fit S1, and Fit S2 shifting the song while drums stay unshifted">
              <!-- Top half: 9 RB3DX Scroll Speed Presets -->
              <text x="28" y="28" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500">Vocal Scroll Speed (ms across highway)</text>
              <text x="712" y="28" fill="#8E95A2" font-family="{SANS}" font-size="11" text-anchor="end">Larger ms = slower  |  Smaller ms = faster</text>

              <line x1="60" y1="58" x2="680" y2="58" stroke="#4B5263" stroke-width="1.3" />
              <g fill="#101215" stroke="#8E95A2" stroke-width="1.4">
                <circle cx="60" cy="58" r="4.5" />
                <circle cx="137.5" cy="58" r="4" />
                <circle cx="215" cy="58" r="4" />
                <circle cx="292.5" cy="58" r="4" />
                <circle cx="447.5" cy="58" r="4" />
                <circle cx="525" cy="58" r="4" />
                <circle cx="602.5" cy="58" r="4" />
                <circle cx="680" cy="58" r="4.5" />
              </g>
              <circle cx="370" cy="58" r="6" fill="#D4A853" />

              <g font-family="{MONO}" font-size="10.5" fill="#ECEEF2" text-anchor="middle">
                <text x="60" y="80">3000</text>
                <text x="137.5" y="80" fill="#8E95A2">2750</text>
                <text x="215" y="80" fill="#8E95A2">2600</text>
                <text x="292.5" y="80" fill="#8E95A2">2450</text>
                <text x="370" y="80" fill="#D4A853" font-weight="600">2300</text>
                <text x="447.5" y="80" fill="#8E95A2">2150</text>
                <text x="525" y="80" fill="#8E95A2">2000</text>
                <text x="602.5" y="80" fill="#8E95A2">1850</text>
                <text x="680" y="80">1700</text>
              </g>
              <g font-family="{SANS}" font-size="10" fill="#5E6573" text-anchor="middle">
                <text x="60" y="96">Slowest</text>
                <text x="370" y="96" fill="#D4A853">Normal (Default)</text>
                <text x="680" y="96">Fastest</text>
              </g>

              <!-- Divider -->
              <line x1="28" y1="114" x2="712" y2="114" stroke="#1E2128" stroke-width="1" />

              <!-- Bottom half: Solo Auto-Fit & Duet Range Fit Ruler -->
              <text x="28" y="138" fill="#ECEEF2" font-family="{SANS}" font-size="12.5" font-weight="500">Range Auto-Fit &amp; Duet Fit (-6 to +6 st)</text>
              <g fill="#5E6573" font-family="{MONO}" font-size="9.5" text-anchor="middle">
                <text x="286" y="138">E2</text>
                <text x="366" y="138">C3</text>
                <text x="446" y="138">G3</text>
                <text x="526" y="138">D4</text>
                <text x="606" y="138">A4</text>
                <text x="686" y="138">E5</text>
              </g>

              <!-- Singer 1 and Singer 2 Range Bars -->
              <text x="28" y="166" fill="#8E95A2" font-family="{SANS}" font-size="11.5">Singer 1 (C3-D4)</text>
              <rect x="366" y="153" width="160" height="18" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />

              <text x="28" y="192" fill="#8E95A2" font-family="{SANS}" font-size="11.5">Singer 2 (F3-F5)</text>
              <rect x="424" y="179" width="222" height="18" rx="4" fill="#0A0B0D" stroke="#4B5263" stroke-width="1" />

              <!-- Fit Both Gold Overlap Zone -->
              <rect x="424" y="151" width="102" height="48" rx="4" fill="none" stroke="#D4A853" stroke-width="1.35" stroke-dasharray="3 2" />
              <text x="475" y="179" fill="#D4A853" font-family="{SANS}" font-size="10.5" font-weight="500" text-anchor="middle">Fit Both</text>

              <text x="28" y="220" fill="#8E95A2" font-family="{SANS}" font-size="11">1-click lobby presets: Fit Both, Fit S1, or Fit S2. Drums and crowd always stay unshifted.</text>
            </svg>
          </div>

          <p class="prose-note">Vocals uses Scroll Speed in milliseconds across the highway, separate from Guitar and Drums Note Speed. Pick a larger number for a slower scroll and longer reading window, or a smaller number for a faster scroll that spreads rapid lyrics apart.</p>

          <div class="ref-table-wrap">
            <table class="ref-table" aria-label="RB3DX Vocal Scroll Speed presets">
              <thead>
                <tr>
                  <th>Scroll Speed (ms)</th>
                  <th>Relative Pace</th>
                  <th>When to Use</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>3000 (Slowest)</td>
                  <td>0.77x speed</td>
                  <td>Maximum look-ahead time on relaxed ballads and sight-reading sessions.</td>
                </tr>
                <tr>
                  <td>2750 / 2600 / 2450</td>
                  <td>0.84x - 0.94x</td>
                  <td>Slightly calmer travel than default while keeping syllable spacing distinct.</td>
                </tr>
                <tr>
                  <td>2300 (Normal)</td>
                  <td>1.00x default</td>
                  <td>Standard RB3/RB3DX vocal highway window; combines automatically with chart song_scroll_speed.</td>
                </tr>
                <tr>
                  <td>2150 / 2000 / 1850</td>
                  <td>1.07x - 1.24x</td>
                  <td>Opens extra horizontal space between dense rock, pop, and rapid-fire harmony syllables.</td>
                </tr>
                <tr>
                  <td>1700 (Fastest)</td>
                  <td>1.35x speed</td>
                  <td>Widest note separation for high-tempo rap, punk, and fast syncopated runs.</td>
                </tr>
              </tbody>
            </table>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-scroll-speed-dock.webp" alt="Stage Dock vocal card showing Bleed Guard and Scroll Speed 2300 Normal slider" width="964" height="930" loading="lazy" />
              <figcaption>Stage Dock vocal card with per-mic Bleed Guard and Vocals-only Scroll Speed (2300 Normal).</figcaption>
            </figure>
          </div>
        </section>

        <section class="section-block" id="song-failed-preview" aria-labelledby="failed-heading">
          <h2 id="failed-heading">Song Failed screen, Continue Song, and Live No-Fail modes</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Song Failed &amp; Continue</div>
              <div class="extra-desc">If the crowd meter drains empty, FretShift opens a dedicated Song Failed screen showing album art, % Complete, and section name. Choosing Continue Song finishes the track in free-play with 0 extra score gained, Score Box hidden, empty crowd meter, live song timer kept visible, and global No-Fail left Off.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Live No-Fail Modes</div>
              <div class="extra-desc">Switch mid-song in Pause or Overshell between Off (normal crowd meter fail), On (Hide Meter) for a clean stage view, and On (Keep Meter) to keep the crowd meter visible without failing.</div>
            </div>
          </div>

          <div class="shot-grid">
            <figure class="shot">
              <img src="{img}/shot-vocals-song-failed.webp" alt="Dedicated Stage Noir Song Failed screen highlighting Continue Song with album art, 22 percent complete, and section badge" width="1360" height="705" loading="lazy" />
              <figcaption>Dedicated Song Failed screen with Continue Song, Restart, Practice, No-Fail Mode, and Back to Music Library.</figcaption>
            </figure>
            <figure class="shot">
              <img src="{img}/shot-vocals-continue-freeplay.webp" alt="Continue Song free-play vocal HUD with empty crowd meter, hidden Score Box, and visible 1:13 / 5:09 song timer" width="1400" height="591" loading="lazy" />
              <figcaption>Continue Song free-play: Score Box hides and awards 0 extra points while the 1:13 / 5:09 song timer stays visible.</figcaption>
            </figure>
          </div>
        </section>
      </div>

      <div class="tier-group" id="tier-advanced" data-level="advanced">
        <div class="tier-head tier-advanced">
          <div class="tier-badge gold">Advanced</div>
          <p class="tier-summary">Dial in RB3 shared harmonies, living-room duets, RB4-style Vocal Practice Studio, chart scroll metadata, and Bot Assist.</p>
        </div>

        <section class="section-block" id="arrows-talkies-duets" aria-labelledby="duets-heading">
          <h2 id="duets-heading">Shared Harmony Parts (RB3), Dual Vocals, and Duet Range Fit</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Shared Harmony (RB3)</div>
              <div class="extra-desc">With Shared Harmony Parts (RB3) enabled by default in Settings, Vocal Options, and Pause, any microphone can dynamically sing and score any active harmony part (H1, H2, or H3), switching arrow color automatically to match whichever melody you sing.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Dual Vocals &amp; Bleed Guard</div>
              <div class="extra-desc">Two simultaneous singers get horizontally staggered Gold and Teal arrows (staying readable even on identical unison notes), non-overlapping opposite-corner vocal overshells, per-mic Bleed Guard noise gating (Default -43 dB) for room separation, and automatic Solo-to-Harm1 unison fallback on solo-only charts.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Duet Range Fit &amp; Stems</div>
              <div class="extra-desc">Use 1-click Fit Both, Fit S1, or Fit S2 presets on the Duet Range Fit ruler (-6 to +6 st) when two singers share the stage, alongside live mic monitoring and stem mixing inside Pause.</div>
            </div>
          </div>
        </section>

        <section class="section-block" id="vocal-practice" aria-labelledby="practice-heading">
          <h2 id="practice-heading">Vocal Practice Studio (RB4-style)</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Guide Pitch</div>
              <div class="extra-desc">Cycle Off, Harm 1, Harm 2, Harm 3, or All (Orange button) to play a synthesized reference pitch for one harmony melody or the full chord. Lead is unified directly with Harm 1.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">View Track Isolation</div>
              <div class="extra-desc">Cycle Lead &amp; Harmonies, Harm 1 (Lead), Harm 2 Only, or Harm 3 Only (Blue button) to dim unselected pitch tubes and hide other lyric rails while learning an inner harmony part.</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Set A / B &amp; Phrases Hit</div>
              <div class="extra-desc">Press Yellow (Set A / B) to loop a single section or multi-section span, dial down pitch-locked Speed, and track live Accuracy, Best, and exact Phrases Hit counts.</div>
            </div>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-practice-studio.webp" alt="RB4-style Vocal Practice Studio showing unified Harm 1 Guide Pitch, Harm 1 Lead View Track isolation, Set A/B section loop, and Phrases Hit counter" width="1400" height="556" loading="lazy" />
              <figcaption>Vocal Practice Studio isolating Harm 1 (Lead) on the highway with synthesized Guide Pitch, Set A / B multi-section loop, and Phrases Hit tracking.</figcaption>
            </figure>
          </div>
        </section>

        <section class="section-block" id="bot-assist-chart-speed" aria-labelledby="bot-heading">
          <h2 id="bot-heading">Bot Assist (Autoplay) preview and chart scroll speed</h2>
          <div class="extra-rows">
            <div class="extra-row">
              <div class="extra-title">Bot Assist Preview</div>
              <div class="extra-desc">Turn Bot Assist On in Stage Dock, Instruments and Audio, Pre-Song Lobby, or Pause to preview any charted vocal, harmony, or band instrument part (12 modes) hands-free with zero hardware plugged in (runs stay unranked).</div>
            </div>
            <div class="extra-row">
              <div class="extra-title">Chart song_scroll_speed</div>
              <div class="extra-desc">Rock Band .dta and song.ini song_scroll_speed metadata scales automatically alongside your personal Scroll Speed preset so custom and official charts keep their authored pacing.</div>
            </div>
          </div>

          <div class="shot-stack">
            <figure class="shot">
              <img src="{img}/shot-vocals-bot-assist-lobby.webp" alt="Pre-Song Lobby showing Vocal Range Fit, Guide Vocals 100 percent, and Bot Assist Autoplay previewing Real Guitar Lead 22 without hardware" width="1400" height="752" loading="lazy" />
              <figcaption>Pre-Song Lobby with 1-click Vocal Range Fit, Guide Vocals control, and Bot Assist (Autoplay) previewing any charted instrument without hardware.</figcaption>
            </figure>
          </div>
        </section>
      </div>

      <section class="section-block" id="vocal-gear" aria-labelledby="vocal-gear-heading">
        <h2 id="vocal-gear-heading">Where to buy vocal gear</h2>
        <p class="prose-note shop-intro">Use any wired USB microphone, official Stage Tour mic, or XLR studio microphone routed through a USB audio interface. Avoid Bluetooth headsets to eliminate audio lag.</p>
        <div class="shop-grid">
          <a class="shop-card featured" href="https://stagetour.com" target="_blank" rel="noopener noreferrer">
            <div class="shop-card-top">
              <span class="shop-name">Stage Tour</span>
              <span class="shop-tag gold">Featured</span>
            </div>
            <div class="shop-desc">Official wired and wireless Stage Tour Microphones built for low-latency rhythm singing and full Band Kit bundles.</div>
            <div class="shop-link-label">stagetour.com &rarr;</div>
          </a>
          <a class="shop-card" href="https://www.shure.com" target="_blank" rel="noopener noreferrer">
            <div class="shop-card-top">
              <span class="shop-name">Shure</span>
              <span class="shop-tag">Dynamic Mics</span>
            </div>
            <div class="shop-desc">Iconic SM58 and MV7X vocal mics with tight cardioid rejection that keep speaker bleed out of living-room duets.</div>
            <div class="shop-link-label">shure.com &rarr;</div>
          </a>
          <a class="shop-card" href="https://www.audio-technica.com" target="_blank" rel="noopener noreferrer">
            <div class="shop-card-top">
              <span class="shop-name">Audio-Technica</span>
              <span class="shop-tag">USB &amp; XLR</span>
            </div>
            <div class="shop-desc">Reliable wired dynamic and USB vocal microphones suited for solo singing, harmonies, and streaming setups.</div>
            <div class="shop-link-label">audio-technica.com &rarr;</div>
          </a>
          <a class="shop-card" href="https://focusrite.com" target="_blank" rel="noopener noreferrer">
            <div class="shop-card-top">
              <span class="shop-name">Focusrite</span>
              <span class="shop-tag">Interfaces</span>
            </div>
            <div class="shop-desc">Scarlett Solo and 2i2 USB audio interfaces for connecting one or two XLR microphones with clean zero-lag monitoring.</div>
            <div class="shop-link-label">focusrite.com &rarr;</div>
          </a>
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
            "title": "Vocals UI and Key Shift",
            "summary": "Complete 0.7.3 visual guide to the vocal highway, harmonies, comet trails, talkies, phrase ratings, scroll speed, practice studio, and Continue Song.",
            "keywords": "vocals ui 0.7.3 basic intermediate advanced highway anatomy now line pitch tubes unison lyric rails view all tracks static lyrics top bottom anchored pitch arrow comet trail talkie shimmer shared harmony parts rb3 dual vocals bleed guard overdrive drain gold white perfect double triple awesome strong good okay messy awful scroll speed 3000 2300 1700 song_scroll_speed auto fit duet fit both guide pitch view track phrases hit song failed continue song no fail bot assist autoplay",
            "search_sections": [
                {
                    "title": "Basic - Vocals: Highway Anatomy and Core Controls",
                    "path": "vocals-and-transpose/#highway-anatomy",
                    "summary": "Now Line, pitch tubes, hit-gated comet trail, unpitched talkie shimmer, live Hit % & multiplier, Auto-Fit, and Mute Singer.",
                    "keywords": "basic vocals now line pitch tubes unison pitch arrow comet trail sustain talkie talkies unpitched shimmer live hit percent multiplier auto fit mute singer guide vocals octave",
                },
                {
                    "title": "Intermediate - Vocals: Harmony Lyric Rails and Layouts",
                    "path": "vocals-and-transpose/#harmony-lanes",
                    "summary": "1-Lane & 2-Lane Combined (duplicate H3 suppression), 3-Lane View All Tracks (H3 Gold / H2 Orange / H1 Teal), and Static Lyrics.",
                    "keywords": "intermediate vocals lyric rails view all tracks 2-lane 3-lane duplicate h3 dollar lyrics static lyrics top anchored bottom anchored rb2 rb3 rb4",
                },
                {
                    "title": "Intermediate - Vocals: Overdrive Colors and Phrase Ratings",
                    "path": "vocals-and-transpose/#hud-overdrive-ratings",
                    "summary": "Stacked H1/H2/H3 fill bars, Solo Studio Gold vs Multiplayer White Overdrive drain, and PERFECT!, DOUBLE/TRIPLE PERFECT!, AWESOME! to AWFUL.",
                    "keywords": "intermediate vocals overdrive star power gold white perfect double perfect triple perfect awesome double awesome triple awesome strong good okay messy awful",
                },
                {
                    "title": "Intermediate - Vocals: Scroll Speed (3000-1700 ms)",
                    "path": "vocals-and-transpose/#scroll-speed-range",
                    "summary": "All 9 RB3DX Vocal Scroll Speed presets from 3000 (Slowest) through 2300 (Normal) to 1700 (Fastest) plus Duet Range Fit ruler.",
                    "keywords": "intermediate vocals scroll speed 3000 2750 2600 2450 2300 2150 2000 1850 1700 slowest normal fastest stage dock",
                },
                {
                    "title": "Intermediate - Vocals: Song Failed, Continue Song, and No-Fail",
                    "path": "vocals-and-transpose/#song-failed-preview",
                    "summary": "Dedicated Song Failed screen, Continue Song free-play HUD (0 score, timer visible), and live No-Fail modes.",
                    "keywords": "intermediate vocals song failed continue song free play crowd meter score box timer no fail hide meter keep meter",
                },
                {
                    "title": "Advanced - Vocals: Shared Harmonies, Dual Vocals, and Duet Fit",
                    "path": "vocals-and-transpose/#arrows-talkies-duets",
                    "summary": "Shared Harmony Parts (RB3) any-mic scoring, staggered Gold/Teal duet arrows, Bleed Guard, and Fit Both / S1 / S2 presets.",
                    "keywords": "advanced vocals shared harmony parts rb3 dual vocals duet bleed guard staggered arrows opposite corner overshell fit both fit s1 fit s2 stem mixing",
                },
                {
                    "title": "Advanced - Vocals: Practice Studio (Guide Pitch and View Track)",
                    "path": "vocals-and-transpose/#vocal-practice",
                    "summary": "Synthesized Guide Pitch (Off / Harm 1 / Harm 2 / Harm 3 / All), View Track harmony isolation, Set A / B loops, and Phrases Hit.",
                    "keywords": "advanced vocals practice studio guide pitch view track harm 1 lead harm 2 harm 3 isolate set a b loop phrases hit speed",
                },
                {
                    "title": "Advanced - Vocals: Bot Assist Preview and song_scroll_speed",
                    "path": "vocals-and-transpose/#bot-assist-chart-speed",
                    "summary": "Zero-hardware Bot Assist (Autoplay) preview across 12 charted modes and automatic .dta / song.ini song_scroll_speed scaling.",
                    "keywords": "advanced vocals bot assist autoplay preview zero hardware unranked song_scroll_speed dta song.ini",
                },
            ],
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
