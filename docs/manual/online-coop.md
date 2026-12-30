# Online Band Room (Co-Op)

FretShift's **Online Band Room** lets up to 4 stage seats jam together in Quickplay or full Band Tours over **LAN**, **Tailscale**, or **Direct IP** with zero central servers or third-party accounts required.

![FretShift Online Band Room for Tailscale, LAN and Direct-IP co-op](assets/Screen_OnlineBandRoom.webp)

---

## Hosting & Joining in Two Steps

Open **Online Co-Op** from the Main Menu to enter the **Online Band Room**. Press :material-circle:{ style="color: #FF9F1C" } **Orange Fret (`Host / Join`)** or click the top-right switch to toggle between **`Host Room`** and **`Join a Friend`**.

=== "Host a Band Room"

    1. Select **`Host Room`** under `Step 1 of 2 · Invite Your Band`.
    2. Press :material-circle:{ style="color: #2EC4B6" } **Green Fret (`Open Room & Copy Invite Link`)**. FretShift opens UDP port `27777`, generates a 6-character session PIN, and copies an invite URI directly to your clipboard:
       ```text
       fretshift://100.x.y.z:27777?pin=K7M4P9
       ```
       FretShift automatically prefers your **Tailscale IPv4** address first, falling back to your physical **LAN IPv4** while filtering out WSL, Docker, Hyper-V, and VMware virtual adapters.
    3. Send the copied `fretshift://...` link to your bandmates over Discord or chat. You can click **`Browse Songs While Waiting`** while friends connect.
    4. Once 2 or more peers connect, `Step 2 of 2 · Everyone Is Here` unlocks automatically. Launch **`Start Band Tour`** or **`Browse Quickplay`**.

=== "Join a Friend's Room"

    1. Switch to **`Join a Friend`** (displays **`Join a Friend (<N> LAN)`** whenever nearby home-network rooms are broadcasting on UDP `27778`).
    2. Connect using any of four fast paths:
       - **1-Click Clipboard Join:** Copy your friend's `fretshift://...` link and press :material-circle:{ style="color: #FFD166" } **Yellow Fret (`Paste Invite & Join`)**.
       - **1-Click LAN Discovery:** Click any detected **`LAN Room: <BandName>`** row on the same Wi-Fi or Ethernet network.
       - **Manual IP + PIN / Recent Hosts:** Enter `<host>:27777` and the 6-character `PIN`, or pick a saved **`Recent: <BandName>`** host.
       - **Command-Line Auto-Join:** Launch FretShift directly into a room with `YARG.exe -join "fretshift://100.x.y.z:27777?pin=K7M4P9"`.
    3. Once seated in `Step 2 of 2 · Everyone Is Here`, you can **`Browse & Suggest Songs`**, **`View Host Band Tour`**, shop in **`Gear Shop (Host Era)`**, and toggle **`Your Status: Ready`**.

---

## Automatic Shared Song Library Matching

As soon as bandmates connect (or rescan folders), FretShift streams compact MTU-safe library manifests across the room and tags every song row with live ownership badges:

| Song Badge | Meaning |
| :--- | :--- |
| **`[4/4]`** | Every connected peer owns the exact matching chart hash. Ready for instant launch. |
| **`[3/4 EXACT · 1 DIFF CHART]`** | Everyone owns the same normalized `Title + Artist`, with one peer holding an alternate chart version. |
| **`[2/4 HAVE SONG]`** | One or more connected bandmates are missing this track in their local song folders. |

!!! tip "Smart Setlists in Online Tours"
    When the Host opens **Band Tour** or the **Inline Song Swapper** during an online session, FretShift automatically prioritizes and auto-substitutes songs owned by **all connected bandmates** first.

---

## Online Session Options & 5 ms Live Audio

Press :material-circle:{ style="color: #4D96FF" } **Blue Fret (`Session Options`)** inside the Online Band Room to customize highways, live audio streaming, and pause permissions:

- **`Show Remote Bandmate Highways: On / Off`:** Choose whether to render live scrolling note highways and vocal pitch tubes for remote bandmates on screen, or keep the stage uncluttered with compact top-right score telemetry cards.
- **`Broadcast 5ms Live Audio (USB Guitar & Mic): On / Off`:** Streams your live USB/ASIO Real Guitar and vocal microphone audio to bandmates in ultra-low-latency 5 ms UDP frames.
- **`Hear Band Live Audio: OFF (STUDIO) / MIX 50% / LIVE 100%`:** Blend your friends' live guitar and vocal performance with the studio backing stems per seat. If Wi-Fi jitter spikes, FretShift smoothly falls back to studio stems so the rhythm never stutters.
- **`Allow Friends to Pause Band: On / Host Only`:** Host-only toggle letting trusted bandmates pause the song globally (protected by a 15-second anti-spam cooldown).

---

## Host-Replicated Band Tour & Wager Settlement

Online Band Tours keep everyone invested without overwriting anyone's local band saves:

- **Host Band Broadcast:** The Host's active band sets the stage Era, Transport, venue unlocks, and active tour progress for the session.
- **Gear Shop (Host Era):** Clients can open **`Gear Shop (Host Era)`** directly from the lobby to browse items unlocked by the higher of their own Era or the Host's Era (plus the Host's active/completed tour tags), paying from their own local **Personal Wallet**.
- **Wager Stakes Choice:** When the Host selects a Promoter Wager gig, clients can toggle between **`Wager Stakes: Matched (100%)`** (escrow the full buy-in for full multiplier rewards and Forge Tokens) or **`Wager Stakes: Session Cut (25%)`** (zero personal buy-in risk for a 25% session cut).
- **Clean Local SQLite Settlement:** At the Score Screen, the Host saves band-level Fans and gig clears to the Host's database, while every Client settles earned **Cash, Split Career XP, Forge Tokens, and completed-tour shop unlock tags** strictly to their own local `PlayerAccounts` in `accounts.db`.

---

## Ports, Tailscale & Firewall Tips

FretShift uses two lightweight direct UDP ports (displayed in the bottom lobby strip as `Direct UDP 27777 · LAN 27778`):

| Port | Protocol | Purpose |
| :--- | :--- | :--- |
| **`27777`** | UDP | Gameplay sync, lobby state, library manifests, and 5 ms live audio frames. |
| **`27778`** | UDP | Local network (`LAN`) room discovery beacon (auto-pruned after 8 seconds). |

- **Playing Across the Internet (Recommended: Tailscale):** Install [Tailscale](https://tailscale.com/) on each bandmate's PC and join the same tailnet or share your machine. Tailscale assigns a direct `100.x.y.z` WireGuard IP that punches cleanly through home NAT and CGNAT without router port-forwarding.
- **Direct Public IP Hosting:** Forward **UDP port `27777`** on the Host's router to the Host PC's LAN IPv4 address.
- **Windows Defender Firewall:** Allow `YARG.exe` on **Private** (and **Public**, if needed) networks when Windows prompts on your first hosted room so UDP `27777` and `27778` packets are not dropped.
