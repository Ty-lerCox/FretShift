"""Chapters 01 to 05 of the FretShift Player Manual (Stage Noir V4)."""


def build_chapters_a(R: str) -> dict[str, dict]:
    """Return metadata and HTML bodies for Chapters 01 to 05 using root prefix R ('./' or '../')."""
    img = f"{R}assets/v3-crops"

    ch01_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">WELCOME TO FRETSHIFT · FULL PLAYER HANDBOOK</div>
        <h1>Play real guitar, sing in your key, and tour with friends.</h1>
        <p class="lead">Everything you need in ten visual chapters: plug in any instrument once, pass guitars on the couch without re-binding, shift any song to match your voice, and see how FretShift handles Real Guitar transposing, tablature, and pitch detection.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">Windows x64 Portable</span>
        <span class="pill cyan">10 Illustrated Chapters</span>
      </div>
    </section>

    <section class="grid-12">
      <div class="shot-frame">
        <img src="{img}/shot-main-menu.webp" alt="FretShift 0.6 Main Menu Hub" loading="eager" />
        <div class="shot-cap">
          <span>FretShift Living-Room Hub (v0.6)</span>
          <span>10-Foot UI · 5-Fret, Gamepad, Keyboard &amp; Mouse Ready</span>
        </div>
      </div>

      <div class="card gold-edge">
        <div class="card-head">
          <h2>First Song in 2 Minutes</h2>
          <span class="pill gold">Zero Installer</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num">1</div>
            <div>
              <div class="step-title">Unzip Anywhere &amp; Launch YARG.exe</div>
              <div class="step-body">Portable Windows build. Your save data lives safely under <span class="mono">%LOCALAPPDATA%Low\\YARC\\YARG\\dev\\</span>.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">2</div>
            <div>
              <div class="step-title">Point to Your Song Folders</div>
              <div class="step-body">Open <span class="txt-hi">Settings &rarr; Song Folders &amp; Library</span>, click <span class="txt-gold">Add Folder</span>, then press <span class="txt-hi">Refresh Library</span>.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">3</div>
            <div>
              <div class="step-title">Plug In Any Rig &amp; Hit Quickplay or Band Tour</div>
              <div class="step-body">Guitars, drums, USB mics, and Real Guitar cables appear immediately on your Main Menu lineup bar.</div>
            </div>
          </div>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-song-folders.webp" alt="Settings Song Folders and Library panel" loading="lazy" />
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h2>Complete 10-Chapter Handbook Map</h2>
        <span class="pill">Click any chapter to open</span>
      </div>
      <div class="grid-3">
        <a class="chapter-card" href="{R}instruments-and-audio/">
          <div class="ch-kicker cyan"><span>CH 02 · SETUP</span><span>HARDWARE</span></div>
          <div class="ch-title">Hardware Rigs &amp; Audio</div>
          <div class="ch-desc">Hardware Rigs vs. Player Accounts, 4-color live rig badges, gamepad prompts, Bluetooth mic warning, and ms calibration.</div>
        </a>
        <a class="chapter-card" href="{R}players-and-couch-coop/">
          <div class="ch-kicker cyan"><span>CH 03 · CO-OP</span><span>LIVING ROOM</span></div>
          <div class="ch-title">Players, Bands &amp; Couch Play</div>
          <div class="ch-desc">Personal speeds &amp; wallets that follow you, 1-click Pass-the-Guitar swaps, unlimited rigs via Stage Dock, and Guest Claim.</div>
        </a>
        <a class="chapter-card rg" href="{R}real-guitar-setup/">
          <div class="ch-kicker"><span>CH 04 · REAL GUITAR 1/3</span><span>SIGNAL PATH</span></div>
          <div class="ch-title">Real Guitar: Plug In &amp; Audio Chain</div>
          <div class="ch-desc">Real Tone Cable vs. ASIO interfaces, 0 ms direct pitch detection vs. 12.7 ms Live Amp Monitor, 5 tiers, and Practice Studio.</div>
        </a>
        <a class="chapter-card rg" href="{R}real-guitar-transpose/">
          <div class="ch-kicker"><span>CH 05 · REAL GUITAR 2/3</span><span>INTERACTIVE</span></div>
          <div class="ch-title">Transposing, Tablature &amp; Digital Shift</div>
          <div class="ch-desc">How key shifting affects guitar tabs, Virtual Drop Pedal (tab untouched), Smart Capo tab subtraction, Standard E &amp; live simulator.</div>
        </a>
        <a class="chapter-card rg" href="{R}real-guitar-detection/">
          <div class="ch-kicker"><span>CH 06 · REAL GUITAR 3/3</span><span>DETECTION</span></div>
          <div class="ch-title">Tuner, Chord Detection &amp; Pitch Tools</div>
          <div class="ch-desc">How chord purity (+/-35c) works, session tuner, 1-click +/-30c Auto-Trim, Rolling Pitch Health HUD, Pause Mini-Tuner &amp; 60s Lab.</div>
        </a>
        <a class="chapter-card" href="{R}vocals-and-transpose/">
          <div class="ch-kicker sage"><span>CH 07 · VOCALS</span><span>KEY SHIFT</span></div>
          <div class="ch-title">Vocals, Auto-Fit &amp; Live Key Shift</div>
          <div class="ch-desc">6 vocal range presets, 1-click Auto-Fit Voice, drums-locked stem shifting, gig-safe Pause Key Shift, and Mute Singer.</div>
        </a>
        <a class="chapter-card" href="{R}band-tour-and-shop/">
          <div class="ch-kicker sage"><span>CH 08 · PROGRESSION</span><span>CAREER</span></div>
          <div class="ch-title">Band Tour, Wagers &amp; Gear Shop</div>
          <div class="ch-desc">Curated vs. Auto-Generated tours, 4 Band Eras, Split Career XP, Inline Song Swapper, 3D Gear Shop, 6 stages, and AI Forge.</div>
        </a>
        <a class="chapter-card" href="{R}online-coop/">
          <div class="ch-kicker cyan"><span>CH 09 · MULTIPLAYER</span><span>DIRECT UDP</span></div>
          <div class="ch-title">Online Band Room (Co-Op)</div>
          <div class="ch-desc">Zero-account LAN, Direct IP, or Tailscale rooms, one-click invite links, shared library matching, and online Tour stakes.</div>
        </a>
        <a class="chapter-card" href="{R}songs-and-troubleshooting/">
          <div class="ch-kicker"><span>CH 10 · ADVANCED</span><span>CHARTERS</span></div>
          <div class="ch-title">Pro &amp; Charter Corner</div>
          <div class="ch-desc">Supported formats, .rglinks fast cache, 1-JSON custom tours, legal PDF-to-chart workflow, 4-gate quality benchmarks, and fixes.</div>
        </a>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h3>Every Menu Works With Your Guitar, Gamepad, Keyboard, or Mouse</h3>
        <span class="mono">5-Fret Universal Navigation</span>
      </div>
      <div class="fret-bar">
        <div class="fret-chip"><span class="dot" style="background:#56D364"></span>Green / Enter / A &rarr; Confirm &amp; Select</div>
        <div class="fret-chip"><span class="dot" style="background:#F85149"></span>Red / Esc / B &rarr; Back &amp; Close</div>
        <div class="fret-chip"><span class="dot" style="background:#F5BC4E"></span>Yellow / Y &rarr; Swap Player / Secondary Action</div>
        <div class="fret-chip"><span class="dot" style="background:#58A6FF"></span>Blue / X &rarr; Stage Dock / Filter / Category</div>
        <div class="fret-chip"><span class="dot" style="background:#F0883E"></span>Orange / RB &rarr; Next Sub-Tab / Search</div>
        <div class="fret-chip"><span class="dot" style="background:#B8B2A8"></span>Strum / D-Pad / Arrows &rarr; Navigate Lists</div>
      </div>
    </section>
    """

    ch02_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow cyan">CHAPTER 02 · HARDWARE RIGS &amp; AUDIO SETUP</div>
        <h1>Hardware rigs stay plugged in. Players swap freely.</h1>
        <p class="lead">FretShift retires old tangled "profiles" by separating physical gear (<span class="txt-hi">Instruments &amp; Audio</span>) from human players (<span class="txt-hi">Players &amp; Badges</span>). Bind each guitar, drum kit, mic, or Real Guitar cable once, then hand it to anyone in the room.</p>
      </div>
      <div class="hero-meta">
        <span class="pill cyan">Set Up Gear Once</span>
        <span class="pill gold">Per-Rig Calibration</span>
      </div>
    </section>

    <section class="grid-12">
      <div class="shot-frame">
        <img src="{img}/shot-instruments.webp" alt="Instruments and Audio hardware rigs screen" loading="eager" />
        <div class="shot-cap">
          <span>Main Menu &rarr; Instruments &amp; Audio (Hardware Only)</span>
          <span>Zero player accounts mixed into device setup</span>
        </div>
      </div>

      <div class="card cyan-edge">
        <div class="card-head">
          <h2>Hardware Rig vs. Player Account</h2>
          <span class="pill cyan">Why Split?</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num cyan">H</div>
            <div>
              <div class="step-title">Hardware Rig (The Physical Instrument)</div>
              <div class="step-body">Stores button bindings, USB/ASIO audio input, mic sensitivity, and <span class="txt-hi">Input Calibration (-25 to +25 ms)</span>. Rename rigs clearly (e.g., <span class="mono">Living Room Strat</span>, <span class="mono">USB Mic 1</span>).</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">P</div>
            <div>
              <div class="step-title">Player Account (The Human Holding It)</div>
              <div class="step-body">Stores personal Note Speed (<span class="mono">1-15</span>), Lefty Flip, Vocal Range, preferred difficulty, badges, and cash wallet. Never needs re-binding when you trade instruments.</div>
            </div>
          </div>
        </div>
        <div class="callout">
          <span class="callout-tag">Safe Cleanup</span>
          <p>Deleting or renaming a hardware rig NEVER deletes any player's scores, badges, band progress, or unlocked gear.</p>
        </div>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h2>Live 4-Color Rig Status Badges</h2>
        <span class="pill">Read Hardware Health at a Glance</span>
      </div>
      <div class="status-pill-row">
        <div class="status-box" style="border-color: var(--border-sage);">
          <div class="status-head"><span class="dot" style="background:#7EE787"></span>Seated · Ready</div>
          <div class="status-desc">Hardware is connected and holding an active seat in your band lineup (Seats 1-4 or Stage Dock).</div>
        </div>
        <div class="status-box" style="border-color: var(--border-gold);">
          <div class="status-head"><span class="dot" style="background:#F5BC4E"></span>Standby · Plugged In</div>
          <div class="status-desc">Device is detected and ready. Click <span class="txt-hi">Join Stage</span> or press a button to drop straight into the lineup.</div>
        </div>
        <div class="status-box" style="border-color: rgba(255,123,114,0.4);">
          <div class="status-head"><span class="dot" style="background:#FF7B72"></span>Unplugged! (Seated)</div>
          <div class="status-desc">A seated controller or USB mic lost power or connection. Reconnect the cable or wake the wireless dongle.</div>
        </div>
        <div class="status-box">
          <div class="status-head"><span class="dot" style="background:#847E75"></span>Unplugged / Setup</div>
          <div class="status-desc">Saved rig stored cleanly on standby while put away in the closet. Your bindings stay safe for next game night.</div>
        </div>
      </div>
    </section>

    <section class="grid-2">
      <div class="card">
        <div class="card-head">
          <h3>Supported Rigs &amp; Smart Prompts</h3>
          <span class="pill gold">Auto-Detected</span>
        </div>
        <ul class="clean-list">
          <li><span class="txt-hi">5-Fret Guitars &amp; Basses:</span> Xbox, PlayStation, Wii adapters, Santroller/Pico guitars, and keyboards bind cleanly in <span class="txt-hi">Edit Bindings</span>.</li>
          <li><span class="txt-hi">Drums &amp; Pro Keys:</span> 4-lane drums, Pro Cymbals (MIDI e-kits), and 5-lane / Pro MIDI keyboards.</li>
          <li><span class="txt-hi">Gamepad Menu-Only Prompt:</span> Plugging in a standard Xbox/DualSense controller asks whether to use it as a <span class="txt-gold">Menu Controller Only</span> (never takes a band seat) or an <span class="txt-hi">Instrument Rig</span>.</li>
          <li><span class="txt-hi">Per-Rig Input Calibration:</span> Adjust individual controller latency (<span class="mono">-25 ms</span> to <span class="mono">+25 ms</span>) so wireless guitars and wired USB kits land dead-on together.</li>
        </ul>
      </div>

      <div class="card crimson-edge">
        <div class="card-head">
          <h3>Microphones &amp; Bluetooth Warning</h3>
          <span class="pill crimson">BT HFP Guard</span>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-bindings.webp" alt="Real Guitar Direct Audio Input bindings screen" loading="lazy" />
        </div>
        <div class="callout crimson">
          <span class="callout-tag">Avoid Bluetooth Mics</span>
          <p>Bluetooth headsets marked <span class="mono">BT</span> drop Windows audio into mono 16 kHz HFP mode with <span class="txt-crimson">100-200 ms delay</span>. Always use a wired USB microphone or audio interface for crisp vocal pitch tracking.</p>
        </div>
      </div>
    </section>
    """

    ch03_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow cyan">CHAPTER 03 · PLAYERS, BANDS &amp; COUCH CO-OP</div>
        <h1>Pass any guitar on the couch in one click.</h1>
        <p class="lead">Your personal Note Speed, Lefty Flip, Vocal Range, difficulty, badges, and cash wallet travel with your <span class="txt-hi">Player Account</span>. Hand a guitar to a friend mid-session, seat 5, 6, or 8+ instruments in the Stage Dock, and let Guests claim surprise high scores afterward.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">1-Click Player Swap</span>
        <span class="pill sage">Unlimited Local Rigs</span>
      </div>
    </section>

    <section class="grid-couch-top">
      <div class="card">
        <div class="card-head">
          <h3>Your Player Account Card</h3>
          <span class="pill gold">Players &amp; Badges</span>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-players-badges.webp" alt="Players and Badges screen" loading="eager" style="max-height:540px; object-fit:contain; background:#141317;" />
        </div>
      </div>

      <div style="display:flex; flex-direction:column; gap:18px;">
        <div class="card">
          <div class="card-head">
            <h2>Personal Settings That Travel With You</h2>
            <span class="pill cyan">Auto-Applies on Swap</span>
          </div>
          <div class="perk-grid">
            <div class="perk-tile">
              <strong>Note Speed (1 to 15)</strong>
              <span>Default <span class="mono">6.0</span>. Applies instantly to whichever guitar or drum rig you pick up.</span>
            </div>
            <div class="perk-tile">
              <strong>Lefty Flip &amp; Difficulty</strong>
              <span>Remembers your flip preference and favorite difficulty per instrument family.</span>
            </div>
            <div class="perk-tile">
              <strong>Vocal Range &amp; Wallet</strong>
              <span>Your Auto-Fit vocal range, Cash (<span class="txt-gold">$</span>), Forge Tokens (<span class="txt-cyan">FT</span>), and flex badges stay yours.</span>
            </div>
          </div>
        </div>

        <div class="card gold-edge" style="flex:1;">
          <div class="card-head">
            <h2>Pass-the-Instrument (1-Click Swap)</h2>
            <span class="pill gold">Zero Re-Binding</span>
          </div>
          <div class="grid-2" style="align-items:center; gap:16px;">
            <div class="shot-frame">
              <img src="{img}/shot-pre-song-lobby.webp" alt="Pre-Song Lobby player swap and vocal auto-fit" loading="lazy" />
            </div>
            <ul class="clean-list">
              <li><span class="txt-hi">Pre-Song Lobby:</span> Click <span class="txt-gold">Swap</span> (or Yellow) on any seat to pick who is holding that instrument.</li>
              <li><span class="txt-hi">Score Screen:</span> Choose <span class="txt-gold">Swap Players / Lobby</span> (or hold Green <span class="mono">1.0s</span>) to trade seats between songs without leaving the gig!</li>
              <li><span class="txt-hi">Instant Switch:</span> Note Speed, Lefty Flip, and preferred difficulty update immediately.</li>
            </ul>
          </div>
        </div>
      </div>
    </section>

    <section class="grid-couch-bot">
      <div class="shot-frame">
        <img src="{img}/shot-stage-dock.webp" alt="Stage Dock for unlimited local instruments" loading="lazy" style="max-height:520px; object-fit:contain; background:#141317;" />
        <div class="shot-cap">
          <span>Stage Dock (Press Blue Fret on Main Menu)</span>
          <span>5, 6, 8+ living-room rigs in one scrollable dock</span>
        </div>
      </div>

      <div class="card sage-edge">
        <div class="card-head">
          <h2>Stage Dock &amp; Guest Score Claim</h2>
          <span class="pill sage">Party-Proof</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num sage">1</div>
            <div>
              <div class="step-title">Unlimited Local Instruments (5, 6, 8+)</div>
              <div class="step-body">Seats 1-4 stay pinned on the Main Menu dock. Press <span class="txt-hi">Blue</span> (or click <span class="mono">+N More Rigs</span>) to open the Stage Dock, seat extra guitars/mics, or swap players on any rig.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num">2</div>
            <div>
              <div class="step-title">Guest Solo Score Isolation</div>
              <div class="step-body">Friends dropping in as <span class="txt-hi">Guest</span> can jam immediately without cluttering personal stats, wallets, or solo score leaderboards.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num cyan">3</div>
            <div>
              <div class="step-title">Retroactive Post-Song Claim</div>
              <div class="step-body">Did a Guest just crush a 99% Full Combo? Click <span class="txt-cyan">Save Guest Score as Player</span> on the Score Screen to create or assign an account and keep the trophy forever!</div>
            </div>
          </div>
        </div>
      </div>
    </section>
    """

    ch04_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">CHAPTER 04 · REAL GUITAR (PART 1 OF 3)</div>
        <h1>Plug in a real guitar with zero detection lag.</h1>
        <p class="lead">FretShift listens directly to your real electric, bass, or acoustic-electric guitar over a USB cable or ASIO interface. Your raw strings hit the pitch detector at <span class="txt-gold">0 ms</span> while a separate studio path powers your live amp tone and pitch shifting.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">0 ms Raw Detection</span>
        <span class="pill cyan">WASAPI &amp; ASIO</span>
      </div>
    </section>

    <section class="grid-12">
      <div class="shot-frame">
        <img src="{img}/shot-audio-rg-chain.webp" alt="Sound and Real Guitar 4-stage live audio chain" loading="eager" />
        <div class="shot-cap">
          <span>Settings &rarr; Sound &amp; Real Guitar &rarr; Input &amp; Mic</span>
          <span>Live 4-stage signal monitor, Exclusive Mode &amp; 60s Lab launcher</span>
        </div>
      </div>

      <div class="card gold-edge">
        <div class="card-head">
          <h2>Two Ways to Plug In</h2>
          <span class="pill gold">Pick One</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num">1</div>
            <div>
              <div class="step-title">Rocksmith Real Tone USB Cable (Plug &amp; Play)</div>
              <div class="step-body">Leave <span class="txt-hi">Guitar Input</span> on <span class="mono">Automatic (Real Tone Cable)</span> and keep <span class="txt-gold">Exclusive Mode: On</span> for minimal Windows WASAPI delay.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num cyan">2</div>
            <div>
              <div class="step-title">USB Audio Interface (Focusrite, MOTU, Steinberg)</div>
              <div class="step-body">Select your <span class="txt-cyan">ASIO</span> driver in <span class="txt-hi">Guitar Input</span> and choose Channel 1 or 2. ASIO bypasses Windows mixing automatically for ultra-tight monitoring.</div>
            </div>
          </div>
          <div class="step">
            <div class="step-num sage">3</div>
            <div>
              <div class="step-title">Pick Your Live Guitar Monitor Tone</div>
              <div class="step-body">Switch anytime in Settings or Pause between <span class="mono">Dry</span>, <span class="mono">Clean Amp</span>, <span class="mono">Crunch</span>, or <span class="mono">Acoustic</span> (or mute if using a real floor amp).</div>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section class="card cyan-edge">
      <div class="card-head">
        <h2>The Dual-Path Audio Secret (Why Notes Never Feel Sluggish)</h2>
        <span class="pill cyan">Split Signal Architecture</span>
      </div>
      <div class="svg-wrap">
        <svg viewBox="0 0 1280 184" xmlns="http://www.w3.org/2000/svg">
          <defs>
            <marker id="arrG" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">
              <path d="M 0 1 L 10 5 L 0 9 z" fill="#F5BC4E"/>
            </marker>
            <marker id="arrC" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">
              <path d="M 0 1 L 10 5 L 0 9 z" fill="#69E2D0"/>
            </marker>
          </defs>
          <rect x="6" y="48" width="210" height="88" rx="16" fill="#151418" stroke="rgba(246,243,236,0.22)" stroke-width="1.5"/>
          <text x="26" y="80" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">RAW GUITAR INPUT</text>
          <text x="26" y="103" fill="#F6F3EC" font-family="Outfit, sans-serif" font-size="18" font-weight="700">Your 6 Strings</text>
          <text x="26" y="123" fill="#B8B2A8" font-family="Plus Jakarta Sans, sans-serif" font-size="12">Real Tone USB or ASIO</text>

          <path d="M 216 74 C 265 74, 265 44, 322 44" fill="none" stroke="#7EE787" stroke-width="2.5" marker-end="url(#arrC)"/>
          <path d="M 216 112 C 265 112, 265 142, 322 142" fill="none" stroke="#F5BC4E" stroke-width="2.5" marker-end="url(#arrG)"/>

          <rect x="332" y="10" width="446" height="68" rx="14" fill="rgba(126,231,135,0.09)" stroke="rgba(126,231,135,0.45)" stroke-width="1.5"/>
          <text x="352" y="34" fill="#7EE787" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">PATH A · GAMEPLAY HIT DETECTION (0 ms EXTRA LATENCY)</text>
          <text x="352" y="59" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="14" font-weight="600">Unshifted raw strings go straight to YIN Chord &amp; Note Detector</text>

          <path d="M 778 44 L 836 44" fill="none" stroke="#69E2D0" stroke-width="2.5" marker-end="url(#arrC)"/>
          <rect x="846" y="10" width="428" height="68" rx="14" fill="#151418" stroke="rgba(126,231,135,0.3)" stroke-width="1.5"/>
          <text x="866" y="34" fill="#7EE787" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">RESULT ON HIGHWAY</text>
          <text x="866" y="59" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="14" font-weight="600">Instant note hits even when song key is shifted -6 to +6 st</text>

          <rect x="332" y="106" width="246" height="68" rx="14" fill="rgba(245,188,78,0.09)" stroke="rgba(245,188,78,0.42)" stroke-width="1.5"/>
          <text x="352" y="130" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">PATH B · AMP TONE (0 ms)</text>
          <text x="352" y="155" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="14" font-weight="600">Dry / Clean / Crunch / Acoustic</text>

          <path d="M 578 140 L 612 140" fill="none" stroke="#F5BC4E" stroke-width="2.5" marker-end="url(#arrG)"/>

          <rect x="622" y="106" width="318" height="68" rx="14" fill="rgba(245,188,78,0.09)" stroke="rgba(245,188,78,0.42)" stroke-width="1.5"/>
          <text x="642" y="130" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">VIRTUAL DROP PEDAL (12.7 ms)</text>
          <text x="642" y="155" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="14" font-weight="600">Matches shifted song key (0 ms when 0 st)</text>

          <path d="M 940 140 L 974 140" fill="none" stroke="#F5BC4E" stroke-width="2.5" marker-end="url(#arrG)"/>

          <rect x="984" y="106" width="290" height="68" rx="14" fill="#151418" stroke="rgba(245,188,78,0.34)" stroke-width="1.5"/>
          <text x="1004" y="130" fill="#69E2D0" font-family="JetBrains Mono, monospace" font-size="11" font-weight="700">HEADPHONES / SPEAKERS</text>
          <text x="1004" y="155" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="14" font-weight="600">Stereo 48 kHz Living-Room Mix</text>
        </svg>
      </div>
    </section>

    <section class="grid-21">
      <div class="card">
        <div class="card-head">
          <h3>5 Progressive Difficulty Tiers</h3>
          <span class="pill gold">Grow Naturally</span>
        </div>
        <div class="steps">
          <div class="step">
            <div class="step-num sage">B</div>
            <div><div class="step-title">Beginner &amp; Easy</div><div class="step-body">Single root notes, open bass strings, and spacious downbeat strums so brand-new guitarists play full songs on day one.</div></div>
          </div>
          <div class="step">
            <div class="step-num">M</div>
            <div><div class="step-title">Medium &amp; Hard</div><div class="step-body">2-string power chords, signature riffs, steady strumming patterns, and simplified open/barre chord voicings.</div></div>
          </div>
          <div class="step">
            <div class="step-num cyan">E</div>
            <div><div class="step-title">Expert (Full 6-String Transcription)</div><div class="step-body">Complete 22-fret phrasing, full chord voicings, slides, hammer-ons, pull-offs, and sustained hand shapes.</div></div>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <h3>Practice Studio: Loop &amp; Auto-Ramp</h3>
          <span class="pill cyan">Pitch-Locked Slowdown</span>
        </div>
        <div class="shot-frame">
          <img src="{img}/shot-practice-studio.webp" alt="Practice Studio 6-string phrase preview and auto-ramp" loading="lazy" />
          <div class="shot-cap">
            <span>Slow down tricky solos to 50%-95% with zero pitch drift</span>
            <span>Auto-Ramp adds +5% speed after every 95%+ pass</span>
          </div>
        </div>
      </div>
    </section>
    """

    ch05_body = f"""
    <section class="hero">
      <div class="hero-left">
        <div class="eyebrow">CHAPTER 05 · REAL GUITAR (PART 2 OF 3) · TRANSPOSING &amp; TABLATURE</div>
        <h1>How transposing changes guitar tabs, and how FretShift shifts them digitally.</h1>
        <p class="lead">Changing a song's key normally breaks guitar tablature by turning open chords into awkward barre shapes or forcing a full retune. FretShift keeps your tablature playable by digitally pitch-shifting the band and your guitar monitor together while judging your raw strings at <span class="txt-gold">0 ms</span>.</p>
      </div>
      <div class="hero-meta">
        <span class="pill gold">Key Shift -6 to +6 st</span>
        <span class="pill cyan">Interactive Simulator Below</span>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h2>What Happens to Guitar Tablature When You Transpose a Song?</h2>
        <span class="pill">The Musical Problem</span>
      </div>
      <div class="problem-grid">
        <div class="step" style="background: rgba(245,188,78,0.05); border-color: rgba(245,188,78,0.2);">
          <div class="step-num">1</div>
          <div>
            <div class="step-title">Shifting a Song's Key Moves Every Musical Pitch</div>
            <div class="step-body">When a singer drops a song <span class="txt-gold">-3 semitones</span> (e.g., <span class="txt-hi">E Major &rarr; C# Major</span>, or <span class="txt-hi">G Major &rarr; E Major</span>), every pitched note in the song moves down 3 frets. FretShift shifts all melodic backing stems (vocals, guitars, bass, keys) together while leaving <span class="txt-sage">Drums &amp; Crowd at 0 st</span> so percussion stays punchy.</div>
          </div>
        </div>
        <div class="step" style="background: rgba(255,123,114,0.05); border-color: rgba(255,123,114,0.22);">
          <div class="step-num" style="background:#FF7B72">!</div>
          <div>
            <div class="step-title">Why You Can't Just Rewrite the Tab Numbers</div>
            <div class="step-body">A guitar's open strings (<span class="mono">E-A-D-G-B-e</span>) can't move below Fret 0! Subtracting 3 frets from open <span class="mono">G / C / D / Em</span> chords forces completely different barre fingerings, ruins riffs built on open strings, or forces you to retune all 6 strings floppy. <span class="txt-hi">FretShift solves this digitally instead.</span></div>
          </div>
        </div>
      </div>
    </section>

    <section class="mode-card drop">
      <div class="card-head">
        <div>
          <div class="eyebrow" style="margin-bottom:4px;">DEFAULT ENGINE · WORKS ON EVERY SONG (OPEN NECK OR CAPO, SHIFTING DOWN OR UP)</div>
          <h2>Digital Drop Pedal: Keep Your Original Tablature Untouched</h2>
        </div>
        <span class="pill gold">Default · Zero Tab Re-Learning</span>
      </div>

      <div class="svg-wrap">
        <svg viewBox="0 0 1280 226" xmlns="http://www.w3.org/2000/svg">
          <defs>
            <marker id="ar1" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">
              <path d="M 0 1 L 10 5 L 0 9 z" fill="#F5BC4E"/>
            </marker>
            <marker id="ar2" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">
              <path d="M 0 1 L 10 5 L 0 9 z" fill="#7EE787"/>
            </marker>
          </defs>

          <rect x="4" y="4" width="582" height="216" rx="16" fill="#131216" stroke="rgba(245,188,78,0.3)" stroke-width="1.4"/>
          <text x="24" y="29" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="11.5" font-weight="700">1. HIGHWAY TABLATURE &amp; YOUR FINGERS: 100% ORIGINAL</text>
          <text x="24" y="49" fill="#B8B2A8" font-family="Plus Jakarta Sans, sans-serif" font-size="12.8">Example: Song in E Major shifted -3 st to C# Major &rarr; you still play open E!</text>

          <rect x="24" y="64" width="542" height="104" rx="12" fill="#1B191F" stroke="rgba(246,243,236,0.12)"/>
          <text x="42" y="84" fill="#A865F0" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">e</text>
          <text x="42" y="99" fill="#3FBF5F" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">B</text>
          <text x="42" y="114" fill="#F28A2E" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">G</text>
          <text x="42" y="129" fill="#3D8FF2" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">D</text>
          <text x="42" y="144" fill="#F2C230" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">A</text>
          <text x="42" y="159" fill="#E8414B" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">E</text>

          <line x1="60" y1="80" x2="548" y2="80" stroke="rgba(246,243,236,0.16)"/>
          <line x1="60" y1="95" x2="548" y2="95" stroke="rgba(246,243,236,0.16)"/>
          <line x1="60" y1="110" x2="548" y2="110" stroke="rgba(246,243,236,0.16)"/>
          <line x1="60" y1="125" x2="548" y2="125" stroke="rgba(246,243,236,0.16)"/>
          <line x1="60" y1="140" x2="548" y2="140" stroke="rgba(246,243,236,0.16)"/>
          <line x1="60" y1="155" x2="548" y2="155" stroke="rgba(246,243,236,0.16)"/>

          <rect x="92" y="70" width="84" height="94" rx="8" fill="rgba(245,188,78,0.1)" stroke="rgba(245,188,78,0.45)"/>
          <text x="134" y="84" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0</text>
          <text x="134" y="99" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0</text>
          <text x="134" y="114" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">1</text>
          <text x="134" y="129" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">2</text>
          <text x="134" y="144" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">2</text>
          <text x="134" y="159" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0</text>

          <rect x="214" y="70" width="84" height="94" rx="8" fill="rgba(245,188,78,0.1)" stroke="rgba(245,188,78,0.45)"/>
          <text x="256" y="84" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0</text>
          <text x="256" y="99" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">2</text>
          <text x="256" y="114" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">2</text>
          <text x="256" y="129" text-anchor="middle" fill="#F5BC4E" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">2</text>
          <text x="256" y="144" text-anchor="middle" fill="#F6F3EC" font-family="JetBrains Mono,monospace" font-size="12" font-weight="700">0</text>
          <text x="256" y="159" text-anchor="middle" fill="#847E75" font-family="JetBrains Mono,monospace" font-size="12">x</text>

          <rect x="330" y="78" width="214" height="78" rx="10" fill="rgba(126,231,135,0.08)" stroke="rgba(126,231,135,0.35)"/>
          <text x="348" y="102" fill="#7EE787" font-family="JetBrains Mono,monospace" font-size="11" font-weight="700">TAB FRETS NEVER BREAK</text>
          <text x="348" y="123" fill="#F6F3EC" font-family="Plus Jakarta Sans,sans-serif" font-size="12.6" font-weight="600">Play the exact charted shapes</text>
          <text x="348" y="142" fill="#B8B2A8" font-family="Plus Jakarta Sans,sans-serif" font-size="11.8">Open strings, riffs &amp; solos stay intact</text>

          <text x="24" y="190" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="11.2" font-weight="700">SAME SHAPES FOR ANY SHIFT (-6 TO +6 ST)</text>
          <text x="24" y="208" fill="#7EE787" font-family="Plus Jakarta Sans, sans-serif" font-size="12.3" font-weight="600">Your hands never re-learn a chord, even when shifting UP (+3 st) or way down (-6 st).</text>

          <rect x="608" y="4" width="668" height="216" rx="16" fill="#131216" stroke="rgba(246,243,236,0.14)" stroke-width="1.4"/>
          <text x="628" y="29" fill="#69E2D0" font-family="JetBrains Mono, monospace" font-size="11.5" font-weight="700">2. HOW FRETSHIFT DIGITALLY ALTERS THE AUDIO BEHIND THE SCENES</text>

          <rect x="628" y="48" width="286" height="68" rx="12" fill="rgba(126,231,135,0.09)" stroke="rgba(126,231,135,0.4)"/>
          <text x="644" y="71" fill="#7EE787" font-family="JetBrains Mono, monospace" font-size="10.5" font-weight="700">PATH A · RAW DETECTION (0 ms)</text>
          <text x="644" y="93" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="13.2" font-weight="600">Reads your real unshifted strings</text>
          <text x="644" y="109" fill="#B8B2A8" font-family="Plus Jakarta Sans, sans-serif" font-size="11.4">Zero pitch-shift lag in hit grading</text>
          <path d="M 914 82 L 950 82" stroke="#7EE787" stroke-width="2.2" marker-end="url(#ar2)"/>
          <rect x="960" y="48" width="296" height="68" rx="12" fill="#1B191F" stroke="rgba(126,231,135,0.28)"/>
          <text x="976" y="71" fill="#7EE787" font-family="JetBrains Mono, monospace" font-size="10.5" font-weight="700">GRADED AGAINST ORIGINAL TAB</text>
          <text x="976" y="93" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="13.2" font-weight="600">Your E Major chord scores 100%!</text>
          <text x="976" y="109" fill="#B8B2A8" font-family="Plus Jakarta Sans, sans-serif" font-size="11.4">Detector &amp; highway frets always match</text>

          <rect x="628" y="132" width="286" height="72" rx="12" fill="rgba(245,188,78,0.1)" stroke="rgba(245,188,78,0.42)"/>
          <text x="644" y="154" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="10.5" font-weight="700">PATH B · VIRTUAL DROP PEDAL (-3 ST)</text>
          <text x="644" y="175" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="13.2" font-weight="600">Digitally shifts your amp monitor</text>
          <text x="644" y="192" fill="#B8B2A8" font-family="Plus Jakarta Sans, sans-serif" font-size="11.4">12.7 ms WSOLA DSP · sounds in C# Major</text>
          <path d="M 914 168 L 950 168" stroke="#F5BC4E" stroke-width="2.2" marker-end="url(#ar1)"/>
          <rect x="960" y="132" width="296" height="72" rx="12" fill="rgba(245,188,78,0.06)" stroke="rgba(245,188,78,0.34)"/>
          <text x="976" y="154" fill="#F5BC4E" font-family="JetBrains Mono, monospace" font-size="10.5" font-weight="700">WHAT YOU HEAR IN SPEAKERS</text>
          <text x="976" y="175" fill="#F6F3EC" font-family="Plus Jakarta Sans, sans-serif" font-size="13.2" font-weight="600">Band (-3 st) + Guitar (-3 st) = C#</text>
          <text x="976" y="192" fill="#7EE787" font-family="Plus Jakarta Sans, sans-serif" font-size="11.4">Drums stay 0 st unshifted &amp; tight</text>
        </svg>
      </div>
    </section>

    <section class="sim-card" id="rgTransposeSim">
      <div class="card-head">
        <div>
          <div class="eyebrow cyan" style="margin-bottom:4px;">TRY IT LIVE · EXACT IN-GAME ENGINE MATH</div>
          <h2>Interactive Transpose &amp; Tablature Simulator</h2>
        </div>
        <span class="pill cyan">Live Engine Preview</span>
      </div>

      <div class="sim-controls">
        <div class="sim-group">
          <div class="sim-label"><span>Song Key Shift</span><span id="simShiftReadout">-3 st</span></div>
          <input class="sim-range" id="simShift" type="range" min="-6" max="6" step="1" value="-3" aria-label="Song Key Shift semitones" />
          <div style="display:flex; justify-content:space-between; font-size:11px; color:var(--dim); font-family:'JetBrains Mono',monospace;"><span>-6 st</span><span>0 st</span><span>+6 st</span></div>
        </div>

        <div class="sim-group">
          <div class="sim-label"><span>Original Chart Setup</span><span>Preset</span></div>
          <select class="sim-select" id="simPreset" aria-label="Original Chart Setup">
            <option value="open_e">Open Neck (Standard E)</option>
            <option value="capo4_e" selected>Charted Capo 4 (Standard E)</option>
            <option value="capo2_e">Charted Capo 2 (Standard E)</option>
            <option value="eb_std">Eb Standard (-1 st) · Stay in Std E</option>
            <option value="d_std">D Standard (-2 st) · Stay in Std E</option>
          </select>
        </div>

        <div class="sim-group">
          <div class="sim-label"><span>Mode &amp; Fret Labels</span><span>Toggle</span></div>
          <div class="sim-toggles">
            <button type="button" class="sim-btn active" id="simModeDrop">Drop Pedal (Default)</button>
            <button type="button" class="sim-btn cyan" id="simModeSmart">Smart Capo</button>
          </div>
          <div class="sim-toggles">
            <button type="button" class="sim-btn active" id="simFretPhys">Physical Frets</button>
            <button type="button" class="sim-btn cyan" id="simFretRel">Capo-Relative</button>
          </div>
        </div>
      </div>

      <div class="sim-out">
        <div class="sim-metric">
          <div class="sk">Highway Tablature</div>
          <div class="sv" id="simOutTab">100% Unchanged</div>
          <div class="sd" id="simOutTabSub">Original tab frets stay identical.</div>
        </div>
        <div class="sim-metric">
          <div class="sk">Hit Detection (0 ms)</div>
          <div class="sv" id="simOutDetect">Capo 4 (0 ms)</div>
          <div class="sd" id="simOutDetectSub">Raw unshifted strings judged cleanly.</div>
        </div>
        <div class="sim-metric">
          <div class="sk">Live Guitar Monitor</div>
          <div class="sv" id="simOutMonitor">Drop Pedal -3 st</div>
          <div class="sd" id="simOutMonitorSub">12.7 ms DSP matches shifted band.</div>
        </div>
        <div class="sim-metric">
          <div class="sk">Highway Fret Labels</div>
          <div class="sv" id="simOutLabels">5 (+1)  6 (+2)  7 (+3)</div>
          <div class="sd" id="simOutLabelsSub">Physical neck fret primary.</div>
        </div>
      </div>

      <div class="sim-banner">
        <span id="simBannerText">ENGINE PLAN: Keep Capo on Fret 4 (Drop Pedal) · Effective Capo 4 · Drop Pedal -3 st</span>
        <span id="simBandStems" style="color:var(--sage);">Band Melodic Stems: -3 st · Drums &amp; Crowd: 0 st (Unshifted)</span>
      </div>
    </section>

    <section class="grid-2">
      <div class="card cyan-edge">
        <div class="card-head">
          <h2>Smart Capo Subtraction (Optional)</h2>
          <span class="pill cyan">For Acoustic / Room Amps</span>
        </div>
        <p>Playing an acoustic guitar or external amp where you hear your <span class="txt-hi">un-shifted strings in the room</span>? Toggle <span class="txt-cyan">Move Physical Capo</span> ON. When a song already has a charted capo and you shift down, FretShift <span class="txt-hi">automatically rewrites the highway tab down the neck</span> by the same number of frets so your chord hand shapes stay identical while reducing or eliminating digital pitch shift:</p>
        <div class="mini-facts">
          <div class="mf" style="border-color: var(--border-cyan);">
            <div class="mf-k">Fits Within Chart Capo</div>
            <div class="mf-v">Capo 4 shifted <span class="txt-cyan">-2 st</span> &rarr; Highway shifts <span class="txt-hi">-2 frets</span> (7&rarr;5, 6&rarr;4, 0 stays 0) · <span class="txt-sage">0 st digital shift!</span></div>
          </div>
          <div class="mf" style="border-color: var(--border-gold);">
            <div class="mf-k">Overflow Past Open Neck</div>
            <div class="mf-v">Capo 4 shifted <span class="txt-gold">-6 st</span> &rarr; Highway drops <span class="txt-hi">-4 frets</span> to open neck + Drop Pedal handles only leftover <span class="txt-gold">-2 st</span>.</div>
          </div>
        </div>
      </div>

      <div class="card sage-edge">
        <div class="card-head">
          <h2>Stay in Standard E (Detuned Songs)</h2>
          <span class="pill sage">ON by Default</span>
        </div>
        <p>Songs originally recorded in uniform lower tunings like <span class="txt-hi">Eb Standard (-1 st)</span> or <span class="txt-hi">D Standard (-2 st)</span> don't require touching your tuning pegs. FretShift applies the exact same Virtual Drop Pedal trick automatically:</p>
        <ul class="clean-list sage">
          <li><span class="txt-hi">Original Tab Unchanged:</span> Highway frets stay identical to the original Eb or D-Standard chart.</li>
          <li><span class="txt-hi">Standard E Detection:</span> Pitch detector automatically adjusts its reference target so your Standard E strings register cleanly at <span class="mono">0 ms</span>.</li>
          <li><span class="txt-hi">Drop Tunings Preserved:</span> Non-uniform tunings like <span class="txt-gold">Drop D</span> (only Low E lowered) keep true Drop D detection.</li>
        </ul>
      </div>
    </section>

    <section class="card">
      <div class="card-head">
        <h3>3D Real Guitar Highway Display Options (Settings &rarr; Sound &amp; Real Guitar &rarr; Gtr Highway)</h3>
        <span class="pill gold">Read Tabs Your Way</span>
      </div>
      <div class="grid-3">
        <div class="mf" style="border-color: var(--border-gold);">
          <div class="mf-k">Capo Fret Labels · Default OFF</div>
          <div class="mf-v">Shows <span class="txt-gold">Physical Frets 5 (+1), 6 (+2)</span> matching your neck inlay dots. Toggle ON for <span class="txt-cyan">Capo-Relative 1 (5), 2 (6)</span> tab numbering.</div>
        </div>
        <div class="mf">
          <div class="mf-k">Camera &amp; Hand Position Lane</div>
          <div class="mf-v"><span class="txt-hi">Zoom on the Hand</span> (angled Rocksmith view) + glowing cyan <span class="txt-cyan">Hand Lane</span> framing your active 4-fret hand zone.</div>
        </div>
        <div class="mf">
          <div class="mf-k">Clear Chords &amp; Repeat Boxes</div>
          <div class="mf-v">Draws open strings inside chords as thin color lines so gems stay unobstructed, with compact repeat frames for strumming.</div>
        </div>
      </div>
    </section>
    """

    return {
        "index": {
            "num": 1,
            "slug": "",
            "group": "start",
            "title": "Welcome & Quick Start",
            "sub_label": "Welcome & Quick Start",
            "keywords": "start install portable windows song folders controls 5-fret navigation quick start",
            "summary": "Portable install, 2-minute first song checklist, 10-chapter handbook map, and 5-fret controls legend.",
            "body": ch01_body,
        },
        "instruments-and-audio": {
            "num": 2,
            "slug": "instruments-and-audio",
            "group": "setup",
            "title": "Hardware Rigs & Audio Setup",
            "sub_label": "Setup & Co-Op · Hardware Rigs & Audio",
            "keywords": "hardware rigs profiles instruments audio calibration bluetooth mic hfp gamepad bindings",
            "summary": "Hardware Rigs vs. Player Accounts, 4-color live status badges, gamepad prompt, Bluetooth mic warning, and calibration.",
            "body": ch02_body,
        },
        "players-and-couch-coop": {
            "num": 3,
            "slug": "players-and-couch-coop",
            "group": "setup",
            "title": "Players, Bands & Couch Co-Op",
            "sub_label": "Setup & Co-Op · Players, Bands & Couch Co-Op",
            "keywords": "players accounts badges note speed lefty flip swap pass guitar stage dock guest claim couch coop",
            "summary": "Personal settings that travel with you, 1-click Pass-the-Guitar swaps, unlimited rigs via Stage Dock, and Guest Claim.",
            "body": ch03_body,
        },
        "real-guitar-setup": {
            "num": 4,
            "slug": "real-guitar-setup",
            "group": "rg",
            "title": "Real Guitar: Setup, Detection & Audio Chain",
            "sub_label": "Real Guitar (1 of 3) · Plug In, Detection & Audio Chain",
            "keywords": "real guitar real tone cable usb wasapi asio exclusive mode amp tone clean crunch acoustic practice studio auto ramp",
            "summary": "Real Tone Cable vs. ASIO interfaces, 0 ms direct detection vs. 12.7 ms amp monitor, 5 difficulty tiers, and Practice Studio.",
            "body": ch04_body,
        },
        "real-guitar-transpose": {
            "num": 5,
            "slug": "real-guitar-transpose",
            "group": "rg",
            "title": "Transposing Songs, Tablature & Digital Pitch Shift",
            "sub_label": "Real Guitar (2 of 3) · Transposing, Tablature & Digital Pitch Shift",
            "keywords": "transpose key shift tablature guitar tab drop pedal virtual drop pedal smart capo move physical capo standard e eb d standard fret labels simulator",
            "summary": "How transposing affects guitar tabs, Digital Drop Pedal (0 ms detection + 12.7 ms monitor), Smart Capo tab subtraction, Stay in Standard E, and live simulator.",
            "body": ch05_body,
        },
    }
