# Band Tour, Wagers & Gear Shop

FretShift turns your song library into a persistent full-band or solo career powered by **Split Career XP**, **4 Band Eras**, **Curated & Auto-Generated Tours**, **Promoter Wagers**, and the **Gear Shop Studio**.

![FretShift Active Band Tour Hub](assets/Screen_BandTourHub.webp)

---

## Browsing & Searching the Tour Catalog

When your active band is not locked into a tour, opening **Band Tour** launches the **Tour Catalog & Search Browser**:

- **Category Filter Tabs (:material-circle:{ style="color: #4D96FF" } Blue Fret `Category`):** Switch between `Featured`, `Artist / Cover`, `Genres`, `Decades`, `Game & DLC`, and `Promoter Wagers`.
- **Instant Search (:material-circle:{ style="color: #FF9F1C" } Orange Fret `Search`):** Filter 2,000+ tours in under 5 ms across tour titles, artists, genres, eras, gig names, and required songs. Press :material-circle:{ style="color: #EF476F" } **Red Fret** or click `x` to clear the search bar.
- **Previewing Gig Stops (:material-circle:{ style="color: #FFD166" } Yellow Fret):** Toggle between `Compact Preview` and `All Stops` on the right-hand detail card while reviewing `Total Payout`, `Crowd Growth`, and `Exclusives`.

### Curated Era Tours vs. Auto-Generated Library Tours

Every row in the Tour Catalog displays an origin pill so you know how the tour was built:

| Origin Pill | How It Works | Setlist Rules |
| :--- | :--- | :--- |
| **`Curated`** (`Curated Tour`) | Authored JSON campaigns in `StreamingAssets/tours/` or your `custom/tours/` folder with bespoke gig themes, modifiers, and exclusive Gear Shop tags. | Mixes fixed `RequiredSong` anthems with smart `DynamicRule`, `BlindAudition`, and `PlayerChoice` slots. |
| **`Auto`** (`Auto-Matched`) | Synthesized automatically at boot by FretShift's `DynamicTourGenerator` from your installed song library (excluding calibration or utility test tracks). | Generates **`<Artist> Tribute Tour`** (3+ songs by an artist), **`<Genre> World Circuit`** (6+ songs), **`<Decade>s Era Anthology`** (`1970s` to `2020s`, 6+ songs), and **`<Source> Pack Tour`** (6+ songs). |

---

## Split Career XP & the 4 Band Eras

FretShift separates plastic-instrument showmanship from real-string mastery while letting mixed couch bands advance together:

=== "4 Band Eras (Band Fans)"

    Cumulative **Band Fans** unlock larger venues, tour tiers, and Gear Shop showrooms:

    | Era | Era Name | Fan Threshold | Band Transport |
    | :--- | :--- | :--- | :--- |
    | **Era 1** | `Analog & Garage` | `0` Fans | `Local Garage` |
    | **Era 2** | `Club & Indie Circuit` | `500` Fans | `Tour Van` |
    | **Era 3** | `Arena & Festival Rock` | `2,500` Fans | `Tour Bus` |
    | **Era 4** | `Stadium & Future Legends` | `10,000` Fans | `Private Jet` |

=== "Arena Tour vs. Session Pro XP"

    Runs played at `1.0x` song speed or faster award XP across two 10-rank career ladders (`0` to `15,000` XP):

    - **Arena Tour (Plastic & Vocals):** 5-Fret / 6-Fret Guitar & Bass, 4-Lane / 5-Lane / Pro Drums, Keys / Pro Keys, and Solo / Harmony Vocals. Driven by stars, Star Power activations, Full Combos, and Unison Phrases (`1. Open Mic Act` up to `10. Hall of Fame`).
    - **Session Pro (Real Instruments):** 22-Fret Real Guitar & Real Bass. Driven by stars, precision accuracy tiers (`85%`, `90%`, `95%`, `98%`, `FC`), and note streaks (`1. Bedroom Strummer` up to `10. Living Virtuoso`).
    - **Hybrid Couch Lineups:** When 5-fret players, singers, and Real Guitarists share the stage, FretShift runs in **Hybrid** mode and advances both XP tracks simultaneously.

---

## Active Tour Commitment & Full-Gig Rules

Pressing :material-circle:{ style="color: #2EC4B6" } **Green Fret (`Commit to Tour`)** locks your band into that tour and snapshots any dynamic setlists so your song lineup remains stable across play sessions.

1. **Safe Main Menu Exit:** Backing out to the Main Menu between gigs keeps your committed tour active.
2. **Inline Song Swapper (:material-circle:{ style="color: #FFD166" } Yellow Fret `Swap Songs`):** Click any song row or press Yellow Fret before launching a gig to open `Swap Song <N>`. Use :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Next Slot`)** to step through slots, :material-circle:{ style="color: #FFD166" } **Yellow Fret (`Auto-Sub` / `Random Pick`)** to fill missing or incompatible tracks, and :material-circle:{ style="color: #2EC4B6" } **Green Fret (`Assign Track`)** to confirm. In online rooms, shared songs owned by everyone are prioritized automatically.
3. **Full-Gig Multi-Song Execution (`Take the Stage · Gig <N>`):** Gigs play all slots back-to-back as a continuous setlist:
   - Backing out of the Pre-Song Lobby *before* Song 1 finishes cancels cleanly and refunds 100% of any Wager buy-in.
   - Quitting mid-setlist opens `Forfeit Tour Gig?`. Forfeiting drops that gig's payout (and any escrowed Wager buy-in) without losing your active tour commitment.
4. **Switching Tours (`Abandon Tour`):** Pressing :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Abandon Tour`)** releases the active tour pointer so your band can pick a different tour. Every cleared gig, dollar of Cash, Fan, Forge Token, and Gear Shop unlock remains permanently saved.

### Gig Modifiers & Promoter Wagers

Headliner stops and **Promoter Wagers** (`Enter Wager Circuit`) add stage conditions that test your band under pressure:

- **`Rowdy Crowd (1.5x drain)`:** Misses and overstrums drain the rock meter 1.5x faster.
- **`No Safety Net (Fail ON)`:** Forces No-Fail off for the entire gig.
- **`Label Scout (<X>* avg)`:** Requires a minimum band star average across all songs in the set.
- **`Accuracy Gate (<X>%)`:** Requires a minimum note accuracy percentage across the set.
- **`Blind Audition (+50%)`:** Sight-read bonus for unplayed mystery tracks.

!!! warning "How Promoter Wager Buy-Ins Work"
    Promoter Wagers escrow a cash buy-in upfront from the active player's **Personal Wallet** before Song 1 begins. Clearing every song and meeting all modifiers awards high-multiplier Cash, Fans, and `1` to `3` **Forge Tokens (`FT`)**. Failing a song, missing a star or accuracy gate, or forfeiting mid-set forfeits the buy-in.

---

## Gear Shop Studio, 3D Venues & AI Forge

Open **Gear Shop** from the Main Menu or press :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Tour Gear Shop`)** directly inside your Active Tour Hub.

![FretShift Gear Shop Studio with live 3D guitar showcase](assets/Screen_GearShopStudio.webp)

### Personal Wallets & Contextual Tour Gating

- **Per-Player Shopping (:material-circle:{ style="color: #FFD166" } Yellow Fret `Switch Shopper`):** Purchases come out of each human player's **Personal Wallet (`$`)**, while **Forge Tokens (`FT`)** fuel the AI Forge. Click the top-right wallet pill or press Yellow Fret to switch which seated couch player is shopping.
- **Spoiler-Free Showroom Gating:** To keep the showroom clean and focused, `Core` items unlock as your band reaches Eras 1 through 4, `ActiveOrCompletedTour` exclusives appear in **`Tour Gear`** as soon as you commit to (or clear gigs within) a matching tour, and `CompletedTourOnly` trophies unlock once you finish that campaign.

### Showroom Categories & 6 Playable 3D Stage Venues

Use :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Category`)** to browse:

- **`Tour Gear`:** Exclusive instruments, finishes, highways, and pins tied to your active or completed tours.
- **`Guitars`, `Basses`, and `Mics`:** Live 3D `.yarginst` instruments displayed on a `20 deg/sec` 3D studio turntable or posed directly on your 3D stage performer (compatible with both 5-Fret and 22-Fret Real Guitar/Bass).
- **`Characters`:** 54-bone humanoid `.yargchar` stage performers with inverse-kinematics animation.
- **`Venues`:** Stage Noir backdrops alongside FretShift's **6 bundled playable URP 3D `.yarground` concert stages**, which scale automatically across your tour tiers:
  1. *The Brick & Edison Coffeehouse* (Tier 1)
  2. *The Underground Brick Club* (Tier 2)
  3. *The Grand Velvet Proscenium* (Tier 3)
  4. *The Obsidian Truss Arena* (Tier 4)
  5. *Sunset Mainstage Open-Air* (Tier 5)
  6. *World Legends Night Stadium* (Tier 6)
- **`Highways`, `Fret Gems`, and `Badges`:** Custom seamless highway decks, 7-color fret/note/Star Power gem palettes, and cloisonne enamel collector pins with `[TAG]` player nameplates.
- **`AI Forge (<N> FT)` & Trophy Wall:** Spend `1 FT` per roll to craft permanent 1-of-1 gig-seeded **`1-of-1 Custom Highway`**, **`1-of-1 Guitar Finish`**, or **`1-of-1 Enamel Badge`** artifacts in `Signature`, `Mythic`, or `Tour Boss` rarity. Forged gear rolls capped **Tour-Mode-only** perks (`+10%` to `+15%` Tour Cash or Fans, or Rowdy Crowd drain shields, with `0%` effect in Quickplay) and is enshrined permanently on your **Trophy Wall** inside **Players & Badges** and under **`Owned`**.

---

## How Lightweight 1-JSON Tour Configurations Work

Every curated campaign in FretShift is defined by a single self-contained `.json` file (`Version: 3`) with zero recompilation required:

- **Built-In Curated Tours:** `<GameFolder>\YARG_Data\StreamingAssets\tours\*.json`
- **Custom Drop-In & Override Tours:** `%LOCALAPPDATA%Low\YARC\YARG\dev\custom\tours\*.json` (or `...\release\custom\tours\*.json`)

Drop any `.json` file into `custom\tours\` to add a brand-new tour (or override a built-in tour by matching its `"Id"`). Each gig combines flexible slot rules (`DynamicRule` genre/year/difficulty matchers, fixed `RequiredSong` picks, `BlindAudition` mystery tracks, and `PlayerChoice` encores) with era requirements, payouts, and optional `UnlockShopTag` rewards.

See **[Building Custom 1-JSON Tours](songs-and-troubleshooting.md#building-custom-1-json-tours)** for a complete copy-pasteable JSON template and field reference.
