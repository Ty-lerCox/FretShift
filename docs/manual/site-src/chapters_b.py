"""Chapters 06 to 10 of the FretShift Player Manual (Stage Noir V4)."""


def build_chapters_b(R: str) -> dict[str, dict]:
    """Return metadata and HTML bodies for Chapters 06 to 10 using root prefix R ('./' or '../')."""
    img = f"{R}assets/v3-crops"

    ch06_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">CHAPTER 06 · REAL GUITAR (PART 3 OF 3) · DETECTION &amp; LIVE TOOLS</div>
        <h1>How chord detection, auto-trim, and live pitch tools keep hits locked.</h1>
        <p class="lead">FretShift tracks polyphonic chords in real time and builds smart software safety nets around your tuning: a session-aware tuner, <span class="txt-gold">1-click +/-30c Auto-Trim</span> pitch compensation, an invisible Pitch Health HUD, a Pause Mini-Tuner, and the 60-Second Interactive Guitar Lab.</p>
      </div>
      <div class="hero-meta">
        <span class="pill sage">Session-Aware Tuner</span>
        <span class="pill gold">1-Click Auto-Trim</span>
      </div>
    </section>

    <section class="card gold-edge">
      <div class="card-head">
        <h2>How Real Guitar Chord Detection Grades Pitch (+/-35 Cent Purity Wall)</h2>
        <span class="pill gold">75% Quorum · 87% Purity</span>
      </div>
      <p>Single notes are forgiving, but multi-string chords require <span class="txt-hi">75% string quorum</span> and <span class="txt-hi">87% harmonic purity</span> (roughly <span class="txt-gold">+/-35 cents</span>). If string tension, intonation, or a tight capo nudges pitch sharp past +20c, FretShift catches it and compensates in software.</p>

      <div class="svg-wrap">
        <svg viewBox="0 0 1280 122" xmlns="http://www.w3.org/2000/svg">
          <rect x="20" y="34" width="1240" height="30" rx="15" fill="#131216" stroke="rgba(246,243,236,0.14)"/>
          <rect x="20" y="34" width="186" height="30" rx="15" fill="rgba(255,123,114,0.28)"/>
          <rect x="206" y="34" width="248" height="30" fill="rgba(245,188,78,0.22)"/>
          <rect x="454" y="34" width="434" height="30" fill="rgba(126,231,135,0.28)"/>
          <rect x="888" y="34" width="124" height="30" fill="rgba(245,188,78,0.34)"/>
          <rect x="1012" y="34" width="248" height="30" rx="15" fill="rgba(255,123,114,0.34)"/>

          <line x1="640" y1="24" x2="640" y2="74" stroke="#F6F3EC" stroke-width="2.5"/>
          <text x="640" y="18" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0c DEAD-ON</text>

          <line x1="206" y1="24" x2="206" y2="74" stroke="#FF7B72" stroke-width="2" stroke-dasharray="4 3"/>
          <line x1="454" y1="30" x2="454" y2="68" stroke="#7EE787" stroke-width="2"/>
          <line x1="888" y1="30" x2="888" y2="68" stroke="#7EE787" stroke-width="2"/>
          <line x1="1012" y1="30" x2="1012" y2="68" stroke="#F5BC4E" stroke-width="2"/>
          <line x1="1074" y1="24" x2="1074" y2="74" stroke="#FF7B72" stroke-width="2.5" stroke-dasharray="4 3"/>

          <text x="114" y="54" text-anchor="middle" fill="#FF7B72" font-family="Plus Jakarta Sans,sans-serif" font-size="12" font-weight="700">FLAT MISS</text>
          <text x="330" y="54" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">CHECK TUNING</text>
          <text x="671" y="54" text-anchor="middle" fill="#7EE787" font-family="Plus Jakarta Sans,sans-serif" font-size="13" font-weight="700">CLEAN AUTO-START ZONE (-15c to +20c)</text>
          <text x="950" y="54" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="11.5" font-weight="700">AUTO-TRIM</text>
          <text x="1152" y="54" text-anchor="middle" fill="#FF7B72" font-family="Plus Jakarta Sans,sans-serif" font-size="12.5" font-weight="700">CHORDS MISS (+35c+)</text>

          <text x="206" y="94" text-anchor="middle" fill="#FF7B72" font-family="JetBrains Mono,monospace" font-size="11.5">-35c Wall</text>
          <text x="454" y="94" text-anchor="middle" fill="#7EE787" font-family="JetBrains Mono,monospace" font-size="11.5">-15c Hold</text>
          <text x="888" y="94" text-anchor="middle" fill="#7EE787" font-family="JetBrains Mono,monospace" font-size="11.5">+20c Hold</text>
          <text x="1012" y="94" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="11.5">+30c Trim</text>
          <text x="1120" y="112" text-anchor="middle" fill="#FF7B72" font-family="JetBrains Mono,monospace" font-size="11.5" font-weight="700">+35c Purity Wall</text>
        </svg>
      </div>
    </section>

    <section class="grid-2">
      <div class="card sage-edge">
        <div class="card-head">
          <h2>Session-Aware Pre-Song Tuner</h2>
          <span class="pill sage">Skips Automatically When Tuned</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num sage">1</div>
            <div>
              <div class="step-title">Fast Precision Lock (+/-4c for 0.35s)</div>
              <div class="step-body">Verifies your strings once per tuning per session, then skips automatically on consecutive songs in the same tuning (press <span class="mono">Enter</span> or Green anytime to bypass).</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">!</div>
            <div>
              <div class="step-title">Automatic Capo-Left-On Guard</div>
              <div class="step-body">If you switch from a capo song back to an open song and forget to take the capo off, the tuner recognizes the uniform pitch jump and warns you instead of asking you to detune.</div>
            </div>
          </div>
        </div>
      </div>

      <div class="card gold-edge">
        <div class="card-head">
          <h2>3-Second Strum Check &amp; Software Auto-Trim</h2>
          <span class="pill gold">+/-30c Detector Offset</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num">2</div>
            <div>
              <div class="step-title">Instant Post-Capo Verification</div>
              <div class="step-body">On capo songs, a quick 6-string strum confirms intonation. When all strings fall inside <span class="txt-sage">[-15c, +20c]</span>, the song launches automatically with zero extra clicks.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num cyan">Y</div>
            <div>
              <div class="step-title">1-Click Auto-Trim Pitch (Press Yellow / Y)</div>
              <div class="step-body">Reading +22c sharp from string tension? Press <span class="txt-gold">Yellow (Y)</span> and FretShift shifts the pitch detector's reference window (clamped <span class="mono">+/-30c</span>) across Quickplay, Practice, and Tour for the rest of the session.</div>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section class="grid-2">
      <div class="card cyan-edge">
        <div class="card-head">
          <h3>Invisible-Until-Needed Pitch Health HUD</h3>
          <span class="pill cyan">Zero Highway Clutter</span>
        </div>
        <p>When your pitch is healthy, nothing appears on screen. Only if rolling detected pitch drifts past <span class="mono">+/-18c</span> alongside <span class="mono">2+</span> intonation misses does a subtle diagnostic pill fade in at top-right:</p>
        <div style="padding:13px 18px; border-radius:999px; background:#141317; border:1.5px solid rgba(245,188,78,0.5); display:flex; align-items:center; gap:10px;">
          <span class="dot" style="background:#F5BC4E"></span>
          <span style="font-size:13.5px; font-weight:600; color:#F6F3EC;">Guitar reading +23c sharp - Pause to check tuning or auto-trim</span>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <h3>Pause Chromatic Mini-Tuner</h3>
          <span class="pill">Mid-Song Diagnostics</span>
        </div>
        <p>Open Pause anytime to inspect your guitar's live pitch without restarting or abandoning an active Band Tour Gig.</p>
        <ul class="clean-list">
          <li>Displays live note name and exact cents offset (<span class="mono">G3 +22c</span>) as you pluck any string.</li>
          <li>Apply or reset <span class="txt-gold">Auto-Trim</span> on the spot, or switch monitor tones (<span class="mono">Dry / Clean / Crunch / Acoustic</span>).</li>
        </ul>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h2>60-Second Interactive Guitar &amp; Drop-Pedal Lab</h2>
        <span class="pill gold">Pre-Song Lobby · Practice Studio · Settings</span>
      </div>
      <div class="lab-steps">
        <div class="lab-card">
          <div class="lk">STEP 1 · 15 SEC</div>
          <div class="lt">Signal &amp; Amp Audition</div>
          <div class="ld">Verify input dBFS meter, channel lock, and audition all 4 live amp tones at 0 ms before starting a song.</div>
        </div>
        <div class="lab-card">
          <div class="lk">STEP 2 · 15 SEC</div>
          <div class="lt">Chromatic Quick Tune</div>
          <div class="ld">Interactive 6-string lock test with live needle readout and automatic Capo-Left-On guard.</div>
        </div>
        <div class="lab-card">
          <div class="lk">STEP 3 · 15 SEC</div>
          <div class="lt">Pitch &amp; Auto-Trim Meter</div>
          <div class="ld">Inspect live per-string cent offsets against the +/-35c chord boundary and test 1-click Auto-Trim live.</div>
        </div>
        <div class="lab-card" style="border-color: var(--border-gold); background: rgba(245,188,78,0.06);">
          <div class="lk">STEP 4 · 15 SEC</div>
          <div class="lt">Drop-Pedal Playground</div>
          <div class="ld">Play over a built-in warm chord groove while toggling <span class="mono">0 / -3 / -6 st</span> and hearing the Virtual Drop Pedal in real time!</div>
        </div>
      </div>
    </section>
    """

    ch07_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow sage">CHAPTER 07 · VOCALS, AUTO-FIT &amp; RUNTIME KEY SHIFT</div>
        <h1>Sing every song comfortably in your natural range.</h1>
        <p class="lead">Set your vocal range once on your Player Account, click <span class="txt-gold">Auto-Fit Voice</span> in the Pre-Song Lobby, and FretShift shifts backing stems, vocal pitch targets, and Real Guitar audio together while keeping drums crisp and unshifted.</p>
      </div>
      <div class="hero-meta">
        <span class="pill sage">6 Vocal Presets + Custom</span>
        <span class="pill gold">Gig-Safe Pause Shift</span>
      </div>
    </section>

    <section class="card sage-edge">
      <div class="card-head">
        <h2>Vocal Range Presets (Or Set Any Custom Span A1 to E6)</h2>
        <span class="pill sage">Saved to Your Player Account</span>
      </div>
      <div class="svg-wrap">
        <svg viewBox="0 0 1280 218" xmlns="http://www.w3.org/2000/svg">
          <text x="200" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">E2</text>
          <text x="360" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">C3</text>
          <text x="560" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">G3</text>
          <text x="740" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">D4</text>
          <text x="940" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">C5</text>
          <text x="1160" y="20" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="11">C6</text>

          <line x1="205" y1="28" x2="205" y2="208" stroke="rgba(246,243,236,0.08)"/>
          <line x1="365" y1="28" x2="365" y2="208" stroke="rgba(246,243,236,0.08)"/>
          <line x1="565" y1="28" x2="565" y2="208" stroke="rgba(246,243,236,0.08)"/>
          <line x1="745" y1="28" x2="745" y2="208" stroke="rgba(246,243,236,0.08)"/>
          <line x1="945" y1="28" x2="945" y2="208" stroke="rgba(246,243,236,0.08)"/>
          <line x1="1165" y1="28" x2="1165" y2="208" stroke="rgba(246,243,236,0.08)"/>

          <text x="18" y="50" fill="#F6F3EC" font-family="Outfit,sans-serif" font-size="14" font-weight="700">Bass</text>
          <rect x="205" y="34" width="230" height="22" rx="11" fill="rgba(105,226,208,0.22)" stroke="#69E2D0"/>
          <text x="450" y="50" fill="#B8B2A8" font-family="JetBrains Mono,monospace" font-size="11.5">E2 to E3</text>

          <text x="18" y="80" fill="#F6F3EC" font-family="Outfit,sans-serif" font-size="14" font-weight="700">Baritone</text>
          <rect x="275" y="64" width="290" height="22" rx="11" fill="rgba(105,226,208,0.22)" stroke="#69E2D0"/>
          <text x="580" y="80" fill="#B8B2A8" font-family="JetBrains Mono,monospace" font-size="11.5">G2 to G3</text>

          <text x="18" y="111" fill="#F5BC4E" font-family="Outfit,sans-serif" font-size="14.5" font-weight="800">Baritenor (Default)</text>
          <rect x="365" y="94" width="380" height="24" rx="12" fill="rgba(245,188,78,0.28)" stroke="#F5BC4E" stroke-width="2"/>
          <text x="760" y="111" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">C3 to D4 · 1-Click Auto-Fit Ready</text>

          <text x="18" y="142" fill="#F6F3EC" font-family="Outfit,sans-serif" font-size="14" font-weight="700">Tenor</text>
          <rect x="365" y="126" width="470" height="22" rx="11" fill="rgba(126,231,135,0.22)" stroke="#7EE787"/>
          <text x="850" y="142" fill="#B8B2A8" font-family="JetBrains Mono,monospace" font-size="11.5">C3 to G4</text>

          <text x="18" y="172" fill="#F6F3EC" font-family="Outfit,sans-serif" font-size="14" font-weight="700">Alto</text>
          <rect x="520" y="156" width="490" height="22" rx="11" fill="rgba(126,231,135,0.22)" stroke="#7EE787"/>
          <text x="1025" y="172" fill="#B8B2A8" font-family="JetBrains Mono,monospace" font-size="11.5">F3 to F5</text>

          <text x="18" y="202" fill="#F6F3EC" font-family="Outfit,sans-serif" font-size="14" font-weight="700">Soprano</text>
          <rect x="695" y="186" width="470" height="22" rx="11" fill="rgba(245,188,78,0.18)" stroke="#F5BC4E"/>
          <text x="1180" y="202" fill="#B8B2A8" font-family="JetBrains Mono,monospace" font-size="11.5">C4 to C6</text>
        </svg>
      </div>
    </section>

    <section class="grid-12">
      <div class="shot-frame">
        <img src="{img}/shot-pause-keyshift.webp" alt="Pause menu Runtime Key Shift and Singer Mute controls" loading="eager" />
        <div class="shot-cap">
          <span>Pause Menu Mid-Song Controls (Live Key Shift + Mute Singer)</span>
          <span>Adjust key &amp; restart cleanly without losing an active Tour Gig</span>
        </div>
      </div>

      <div class="card gold-edge">
        <div class="card-head">
          <h2>How Auto-Fit &amp; Key Shift Work</h2>
          <span class="pill gold">-6 to +6 Semitones</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num">1</div>
            <div>
              <div class="step-title">1-Click Auto-Fit Voice (Pre-Song Lobby)</div>
              <div class="step-body">Scans the song's vocal chart melody against your Player Account's comfortable range and picks the cleanest shift automatically.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num cyan">2</div>
            <div>
              <div class="step-title">Remembered Per Song Automatically</div>
              <div class="step-body">Your preferred shift saves to <span class="mono">song_transpose.json</span> so every future playthrough starts in your exact key.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num sage">3</div>
            <div>
              <div class="step-title">Mid-Song Key Shift + Quick Restart</div>
              <div class="step-body">Realize on Verse 1 it's still 2 steps high? Open Pause, tap <span class="mono">- / +</span>, and click <span class="txt-gold">Apply Key &amp; Restart</span> (keeps your Tour Gig active!).</div>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section class="grid-2">
      <div class="card">
        <div class="card-head">
          <h3>Guide Vocals &amp; Live Singer Mute</h3>
          <span class="pill cyan">Karaoke Ready</span>
        </div>
        <p>Learning a song? Keep the studio singer audible at <span class="mono">100%</span> or <span class="mono">50%</span>. Ready to own the room? Cycle <span class="txt-hi">GUIDE VOCALS</span> (<span class="mono">100% / 50% / 25% / MUTE</span>) in Pre-Song Lobby or hit <span class="txt-gold">Mute Singer</span> inside Pause anytime.</p>
      </div>

      <div class="card">
        <div class="card-head">
          <h3>Full-Band Stem Sync Guarantee</h3>
          <span class="pill sage">Drums Stay Crisp</span>
        </div>
        <p>FretShift's native DSP (<span class="mono">yarg_audio.dll</span>) pitch-shifts <span class="txt-hi">Vocals, Guitars, Bass, and Keys</span> together in real time while leaving <span class="txt-sage">Drums &amp; Crowd at 0 st</span>, keeping every snare crack and kick transient sample-aligned.</p>
      </div>
    </section>
    """

    ch08_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">CHAPTER 08 · BAND TOUR, WAGERS &amp; 3D GEAR SHOP</div>
        <h1>Build a band, tour your library, and unlock 3D stage gear.</h1>
        <p class="lead">Commit to curated era circuits or auto-generated Artist, Genre, and Decade tours built from your own song library. Grow your band across four eras, take Promoter Wagers, and outfit your locker with live 3D instruments, 6 playable stages, and AI Forge keepsakes.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">Curated + Auto Tours</span>
        <span class="pill cyan">6 Playable 3D Stages</span>
      </div>
    </section>

    <section class="grid-2">
      <div class="shot-frame">
        <img src="{img}/shot-tour-catalog.webp" alt="Band Tour Catalog curated and auto-generated circuits" loading="eager" />
        <div class="shot-cap">
          <span>Tour Catalog: Curated &amp; Auto Tours</span>
          <span>Artist (3+) · Genre / Decade (6+)</span>
        </div>
      </div>

      <div class="shot-frame">
        <img src="{img}/shot-active-tour.webp" alt="Active Tour Hub with inline song swapper" loading="eager" />
        <div class="shot-cap">
          <span>Active Tour Hub: Inline Song Swapper</span>
          <span>Click Swap Track or Auto-Sub inline</span>
        </div>
      </div>
    </section>

    <section class="card gold-edge">
      <div class="card-head">
        <h2>4 Band Eras &amp; Split Career Progression</h2>
        <span class="pill gold">Arena Tour XP + Session Pro XP</span>
      </div>
      <div class="era-bar">
        <div class="era-box">
          <div class="ek">ERA 1 · 0 FANS</div>
          <div class="et">Local Garage</div>
          <div class="ed">Coffeehouse &amp; dive-bar gigs, starter payouts, and first Tour Gear unlocks.</div>
        </div>
        <div class="era-box">
          <div class="ek">ERA 2 · 500 FANS</div>
          <div class="et">Tour Van</div>
          <div class="ed">Club showcases, Promoter Wager multipliers, and regional circuits.</div>
        </div>
        <div class="era-box">
          <div class="ek">ERA 3 · 2,500 FANS</div>
          <div class="et">Tour Bus</div>
          <div class="ed">Theater headliners, high-stakes wagers, and signature 3D instruments.</div>
        </div>
        <div class="era-box" style="border-color: var(--border-gold); background: rgba(245,188,78,0.08);">
          <div class="ek">ERA 4 · 10,000 FANS</div>
          <div class="et">Private Jet</div>
          <div class="ed">Festival mainstages, mega-stadium finales, and prestige badges.</div>
        </div>
      </div>
      <p style="font-size:13.8px;"><span class="txt-hi">Split Career Tracks:</span> Every song advances both <span class="txt-gold">Arena Tour Rank</span> (5-fret / drums / keys / vocals) and <span class="txt-cyan">Session Pro Rank</span> (Real Guitar 22 / Pro Bass / Pro Drums) independently on your Player Account.</p>
    </section>

    <section class="grid-2">
      <div class="card">
        <div class="card-head">
          <h3>3D Gear Shop Studio &amp; AI Forge</h3>
          <span class="pill gold">Permanent Locker</span>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-gear-shop.webp" alt="Gear Shop Studio 3D turntable preview" loading="lazy" />
        </div>
        <ul class="clean-list">
          <li><span class="txt-hi">Contextual Tour Gear:</span> Inspect live 3D <span class="mono">.yarginst</span> guitars, basses, mics, highways, fret gems, badges, and 6 playable 3D <span class="mono">.yarground</span> stages.</li>
          <li><span class="txt-hi">AI Forge (1 FT):</span> Clear Headliners or Wager Gigs to earn Forge Tokens and craft permanent 1-of-1 keepsakes (capped Tour-only perks, <span class="txt-sage">0% Quickplay effect</span>).</li>
        </ul>
      </div>

      <div class="card">
        <div class="card-head">
          <h3>Score Screen &amp; Promoter Wagers</h3>
          <span class="pill sage">Full Breakdown</span>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-score-summary.webp" alt="Score Screen progression and split career XP" loading="lazy" />
        </div>
        <ul class="clean-list sage">
          <li><span class="txt-hi">Active Commitment:</span> Backing out to Main Menu keeps your active tour paused cleanly; finish full gigs to bank cash, fans, and unlocks.</li>
          <li><span class="txt-hi">Promoter Wagers:</span> Accept optional score/star challenges in the Tour Catalog for bonus cash and Forge Tokens.</li>
        </ul>
      </div>
    </section>
    """

    ch09_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow cyan">CHAPTER 09 · ONLINE BAND ROOM (DIRECT CO-OP)</div>
        <h1>Jam with friends over Tailscale, LAN, or Direct IP.</h1>
        <p class="lead">No accounts, no matchmaking servers, and no subscriptions. Host a private Band Room in one click, paste an invite link into Discord, filter automatically to songs everyone owns, and run full Band Tours together with 5 ms live audio streaming.</p>
      </div>
      <div class="hero-meta">
        <span class="pill cyan">Zero Central Accounts</span>
        <span class="pill sage">UDP 27777 · LAN 27778</span>
      </div>
    </section>

    <section class="grid-12">
      <div class="shot-frame">
        <img src="{img}/shot-online-ready.webp" alt="Online Band Room lobby with shared library and ready players" loading="eager" />
        <div class="shot-cap">
          <span>Online Band Room (Ready State · Direct UDP Co-Op)</span>
          <span>Live ping telemetry, shared song count, and 1-click Ready toggle</span>
        </div>
      </div>

      <div class="card cyan-edge">
        <div class="card-head">
          <h2>Host &amp; Join in 3 Steps</h2>
          <span class="pill cyan">Tailscale Recommended</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num cyan">1</div>
            <div>
              <div class="step-title">Host Clicks "Host Room" &amp; Copies Invite Link</div>
              <div class="step-body">Generates a private room PIN and one-click link: <span class="mono">fretshift://&lt;host&gt;:27777?pin=&lt;XXXXXX&gt;</span>.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">2</div>
            <div>
              <div class="step-title">Friends Paste Link or Pick LAN Discovery</div>
              <div class="step-body">On the same home Wi-Fi, rooms appear automatically over <span class="mono">UDP 27778</span>. Over the internet, <span class="txt-hi">Tailscale</span> connects everyone directly with zero router port-forwarding!</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num sage">3</div>
            <div>
              <div class="step-title">Ready Up &amp; Pick Shared Songs</div>
              <div class="step-body">Song Library automatically shows overlap badges so nobody wastes time picking tracks a friend doesn't have installed.</div>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section class="grid-3">
      <div class="card">
        <div class="card-head">
          <h3>Shared Library Badges</h3>
          <span class="pill sage">Auto-Matched</span>
        </div>
        <ul class="clean-list sage">
          <li><span class="mono">[4/4]</span> &rarr; Everyone in the room has the exact same chart hash ready to play.</li>
          <li><span class="mono">[3/4 EXACT · 1 DIFF CHART]</span> &rarr; Warns when a friend has an alternate version so you can swap cleanly.</li>
          <li><span class="txt-hi">Smart Capo Sync:</span> Remote Real Guitar Smart Capo drops sync cleanly on song start so every highway stays accurate.</li>
        </ul>
      </div>

      <div class="card gold-edge">
        <div class="card-head">
          <h3>Online Tour &amp; Wager Stakes</h3>
          <span class="pill gold">Host Replicated</span>
        </div>
        <p>The host can launch any active <span class="txt-hi">Band Tour</span> gig for the whole room! On Promoter Wager gigs, each guest picks their own comfort level:</p>
        <ul class="clean-list">
          <li><span class="txt-gold">Matched Stakes (100%):</span> Put up the full wager entry for 100% payout and bonus Forge Tokens.</li>
          <li><span class="txt-cyan">Session Cut (25%):</span> Play risk-free for a flat 25% session musician cut.</li>
        </ul>
      </div>

      <div class="card">
        <div class="card-head">
          <h3>Live Audio &amp; Network Tips</h3>
          <span class="pill cyan">5 ms Streaming</span>
        </div>
        <ul class="clean-list cyan">
          <li><span class="txt-hi">Low-Latency Audio:</span> Streams vocals and Real Guitar audio with automatic jitter-buffer fallback on bumpy Wi-Fi.</li>
          <li><span class="txt-hi">Direct IP Port Forward:</span> If not using Tailscale, forward <span class="mono">UDP 27777</span> on the host router and allow <span class="mono">YARG.exe</span> through Windows Firewall.</li>
          <li><span class="txt-hi">LAN Auto-Discovery:</span> Uses local broadcast on <span class="mono">UDP 27778</span>.</li>
        </ul>
      </div>
    </section>

    <div class="callout cyan">
      <span class="callout-tag">Quickest Internet Setup</span>
      <p>Install free <span class="txt-hi">Tailscale</span> on each PC, share your Tailscale IPv4 address in the <span class="mono">fretshift://</span> invite link, and you get encrypted peer-to-peer co-op in under two minutes with zero router configuration.</p>
    </div>
    """

    ch10_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">CHAPTER 10 · PRO &amp; CHARTER CORNER</div>
        <h1>Custom tours, song formats, chart benchmarks &amp; fast fixes.</h1>
        <p class="lead">Power-user reference kept neatly out of everyday play: drop in custom 1-file JSON tours, inspect supported song caches, build &amp; verify charts strictly from your own legally obtained audio and PDF sheet music, and fix common Windows audio quirks in seconds.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">1-JSON Custom Tours</span>
        <span class="pill sage">4-Gate GOLD PASS</span>
      </div>
    </section>

    <section class="grid-2">
      <div class="card gold-edge">
        <div class="card-head">
          <h2>Drop-In 1-File Custom Tours</h2>
          <span class="pill gold">Schema Version 3</span>
        </div>
        <p>Drop any <span class="mono">.json</span> file into <span class="mono">%LOCALAPPDATA%Low\\YARC\\YARG\\dev\\custom\\tours\\</span> and restart or reopen Band Tour: your custom circuit appears automatically in the catalog!</p>
        <div class="code-wrap">
          <button type="button" class="copy-btn" data-copy-target="tourJsonSample">Copy JSON</button>
          <div class="code-box" id="tourJsonSample">{{
  "Version": 3,
  "Id": "custom-acoustic-night",
  "Name": "Unplugged Living Room Showcase",
  "Description": "Five acoustic favorites for couch night.",
  "Gigs": [
    {{
      "Name": "Coffeehouse Opener",
      "VenueId": "coffeehouse",
      "Songs": ["Song Title 1", "Song Title 2", "Song Title 3"]
    }}
  ]
}}</div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <h2>Supported Formats &amp; Fast Scan Cache</h2>
          <span class="pill cyan">.rglinks Accelerated</span>
        </div>
        <ul class="clean-list cyan">
          <li><span class="txt-hi">Chart Formats:</span> Standard <span class="mono">notes.mid</span>, <span class="mono">notes.chart</span>, packed <span class="mono">.sng</span>, RB CON packages, and linked 5-tier <span class="mono">realguitar.json</span> arrangements.</li>
          <li><span class="txt-hi">Fast Startup Cache:</span> FretShift builds a lightweight <span class="mono">.rglinks</span> index so multi-thousand-song libraries scan in seconds on launch.</li>
          <li><span class="txt-hi">Per-Song Metadata:</span> Keep custom song folders clean: Runtime Key Shift preferences live separately in <span class="mono">song_transpose.json</span> without modifying your song files.</li>
          <li><span class="txt-hi">Safe Local Paths:</span> All personal saves, databases (<span class="mono">accounts.db</span>), settings, and custom tours live strictly in <span class="mono">%LOCALAPPDATA%Low\\YARC\\YARG\\dev\\</span>.</li>
        </ul>
      </div>
    </section>

    <section class="card sage-edge">
      <div class="card-head">
        <h2>Charting From Legal Sources &amp; Automated 4-Gate Quality Benchmark</h2>
        <span class="pill sage">GOLD PASS Standard</span>
      </div>
      <p>FretShift's charter workflow builds charts strictly from <span class="txt-hi">your own legally obtained audio files and high-quality sheet music or tablature in PDF format</span> (beat-grid anchoring, PDF + pYIN vocal alignment, ergonomic 5-lane neck flow, and 5-tier <span class="mono">realguitar.json</span>). Every finished chart is audited through four objective automated gates:</p>
      <div class="gate-grid">
        <div class="gate">
          <div class="gate-k">GATE 1 · VOCALS</div>
          <div class="gate-t">pYIN Pitch Accuracy</div>
          <div class="gate-d">Compares charted vocal MIDI notes directly against isolated vocal stem pYIN pitch tracks for tight syllable alignment.</div>
        </div>
        <div class="gate">
          <div class="gate-k">GATE 2 · 5-FRET</div>
          <div class="gate-t">Neck-Flow Ergonomics</div>
          <div class="gate-d">Audits hand-position continuity, playable chord shapes, sustain padding, and difficulty stair-stepping across tiers.</div>
        </div>
        <div class="gate">
          <div class="gate-k">GATE 3 · REAL GUITAR</div>
          <div class="gate-t">YARG.Core Capo Math</div>
          <div class="gate-d">Runs headless <span class="mono">YARG.Core.dll</span> verification across <span class="mono">0, -2, -4, -6 st</span> shifts for both Drop Pedal and Smart Capo.</div>
        </div>
        <div class="gate">
          <div class="gate-k">GATE 4 · AUDIO DSP</div>
          <div class="gate-t">Native Pitch Precision</div>
          <div class="gate-d">Verifies live <span class="mono">bass.dll</span> + <span class="mono">yarg_audio.dll</span> transpose output within <span class="txt-sage">&lt;= 15 cents</span> across shifts with drums unshifted.</div>
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h2>Fast Troubleshooting Checklist</h2>
        <span class="pill">4 Most Common Fixes</span>
      </div>
      <div class="grid-2">
        <div class="step">
          <div class="step-num">1</div>
          <div>
            <div class="step-title">No Sound or Crackling on Real Guitar Input</div>
            <div class="step-body">Match Windows sound format to <span class="mono">48000 Hz (16/24-bit)</span>. Toggle <span class="txt-hi">Real Guitar Exclusive Mode</span> Off if sharing the interface with Discord/OBS, or switch to an <span class="txt-cyan">ASIO</span> driver.</div>
          </div>
        </div>
        <div class="step">
          <div class="step-num cyan">2</div>
          <div>
            <div class="step-title">Vocals Lagging or Sounding Muffled</div>
            <div class="step-body">Check for the <span class="mono">BT</span> badge in <span class="txt-hi">Instruments &amp; Audio</span>. Disable Hands-Free Telephony on Bluetooth headphones or switch to a wired USB microphone.</div>
          </div>
        </div>
        <div class="step">
          <div class="step-num sage">3</div>
          <div>
            <div class="step-title">Controller Buttons Mapped Wrong or Stuck</div>
            <div class="step-body">Open <span class="txt-hi">Instruments &amp; Audio &rarr; Edit Bindings</span> and press <span class="txt-gold">Yellow (Reset Defaults)</span> to copy clean defaults back to <span class="mono">bindings.json</span>.</div>
          </div>
        </div>
        <div class="step">
          <div class="step-num">4</div>
          <div>
            <div class="step-title">Newly Added Songs Not Showing Up</div>
            <div class="step-body">Open <span class="txt-hi">Settings &rarr; Song Folders &amp; Library</span> and click <span class="txt-gold">Refresh Library</span> to rebuild the <span class="mono">.rglinks</span> cache cleanly.</div>
          </div>
        </div>
      </div>
    </section>
    """

    return {
        "real-guitar-detection": {
            "num": 6,
            "slug": "real-guitar-detection",
            "group": "rg",
            "title": "Tuner, Chord Detection & Live Pitch Tools",
            "sub_label": "Real Guitar (3 of 3) · Tuner, Chord Detection & Live Pitch Tools",
            "keywords": "tuner chord detection purity 35c auto-trim 30c pitch health hud pause mini-tuner 60s capo lab guitar lab",
            "summary": "How chord purity (+/-35c) works, session-aware tuner, 1-click +/-30c Auto-Trim, Pitch Health HUD, Pause Mini-Tuner, and 60s Lab.",
            "body": ch06_body,
        },
        "vocals-and-transpose": {
            "num": 7,
            "slug": "vocals-and-transpose",
            "group": "vocals",
            "title": "Vocals, Auto-Fit & Live Key Shift",
            "sub_label": "Vocals & Tour · Vocals, Auto-Fit & Live Key Shift",
            "keywords": "vocals auto-fit voice range bass baritone baritenor tenor alto soprano key shift pause mute singer guide vocals",
            "summary": "6 vocal presets + custom A1-E6 range, 1-click Auto-Fit Voice, drums-unshifted stems, gig-safe Pause shift, and Mute Singer.",
            "body": ch07_body,
        },
        "band-tour-and-shop": {
            "num": 8,
            "slug": "band-tour-and-shop",
            "group": "vocals",
            "title": "Band Tour, Wagers & 3D Gear Shop",
            "sub_label": "Vocals & Tour · Band Tour, Wagers & 3D Gear Shop",
            "keywords": "band tour curated auto generated artist genre decade eras local garage tour van bus private jet split career arena pro wagers gear shop 3d venues ai forge",
            "summary": "Curated vs. Auto-Generated tours, 4 Band Eras, Split Career XP, Inline Song Swapper, Wagers, 3D Gear Shop, and AI Forge.",
            "body": ch08_body,
        },
        "online-coop": {
            "num": 9,
            "slug": "online-coop",
            "group": "online",
            "title": "Online Band Room (Co-Op)",
            "sub_label": "Online & Pro · Online Band Room (Co-Op)",
            "keywords": "online multiplayer band room host join tailscale lan direct ip udp 27777 27778 invite link shared library wager stakes",
            "summary": "Zero-account Direct UDP co-op over Tailscale, LAN, or Direct IP, shared library matching, 5 ms audio streaming, and online Tour stakes.",
            "body": ch09_body,
        },
        "songs-and-troubleshooting": {
            "num": 10,
            "slug": "songs-and-troubleshooting",
            "group": "online",
            "title": "Pro & Charter Corner",
            "sub_label": "Online & Pro · Custom Tours, Benchmarks & Troubleshooting",
            "keywords": "custom tours json schema version 3 rglinks cache formats charting pdf sheet music pyin benchmark gold pass troubleshooting asio bluetooth",
            "summary": "Drop-in 1-JSON custom tours, song formats & .rglinks cache, legal PDF-to-chart 4-gate benchmarks, and fast audio/controller fixes.",
            "body": ch10_body,
        },
    }
