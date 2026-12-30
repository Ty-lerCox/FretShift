/* FretShift Player Manual: Instant Search (Ctrl+K), Lightbox, Copy Button & Live Real Guitar Transpose Simulator */
(function () {
  const root = document.documentElement.getAttribute("data-root") || "./";

  // 1. Instant Search Modal (Ctrl+K or /)
  const modal = document.getElementById("searchModal");
  const openBtn = document.getElementById("openSearchBtn");
  const input = document.getElementById("searchInput");
  const resultsEl = document.getElementById("searchResults");
  let indexData = null;
  let selIdx = 0;

  async function ensureIndex() {
    if (indexData) return indexData;
    try {
      const res = await fetch(root + "search-index.json");
      indexData = await res.json();
    } catch (e) {
      indexData = [];
    }
    return indexData;
  }

  function renderHits(query) {
    if (!resultsEl || !indexData) return;
    const q = (query || "").trim().toLowerCase();
    const terms = q.split(/\s+/).filter(Boolean);
    let hits = indexData;
    if (terms.length > 0) {
      hits = indexData
        .map((item) => {
          const hay = (item.title + " " + item.section + " " + item.keywords + " " + item.summary).toLowerCase();
          let score = 0;
          for (const t of terms) {
            if (!hay.includes(t)) return null;
            if (item.title.toLowerCase().includes(t)) score += 6;
            if (item.keywords.toLowerCase().includes(t)) score += 4;
            score += 1;
          }
          return { item, score };
        })
        .filter(Boolean)
        .sort((a, b) => b.score - a.score)
        .map((x) => x.item);
    }
    selIdx = 0;
    if (hits.length === 0) {
      resultsEl.innerHTML = '<div class="search-empty">No matching topics found. Try "capo", "drop pedal", "vocal", "tailscale", or "stage dock".</div>';
      return;
    }
    resultsEl.innerHTML = hits
      .slice(0, 10)
      .map(
        (h, i) =>
          `<a class="search-hit${i === 0 ? " sel" : ""}" href="${root}${h.path}">` +
          `<div class="search-hit-top"><span class="search-hit-title">${h.title}</span><span class="search-hit-ch">CH ${String(h.chapter).padStart(2, "0")}</span></div>` +
          `<div class="search-hit-desc">${h.summary}</div></a>`
      )
      .join("");
  }

  async function openSearch() {
    if (!modal) return;
    modal.classList.add("open");
    await ensureIndex();
    renderHits(input ? input.value : "");
    if (input) {
      input.focus();
      input.select();
    }
  }

  function closeSearch() {
    if (modal) modal.classList.remove("open");
  }

  if (openBtn) openBtn.addEventListener("click", openSearch);
  if (modal) {
    modal.addEventListener("click", (e) => {
      if (e.target === modal) closeSearch();
    });
  }
  if (input) {
    input.addEventListener("input", () => renderHits(input.value));
    input.addEventListener("keydown", (e) => {
      const items = resultsEl ? Array.from(resultsEl.querySelectorAll(".search-hit")) : [];
      if (e.key === "ArrowDown" && items.length) {
        e.preventDefault();
        selIdx = (selIdx + 1) % items.length;
        items.forEach((el, i) => el.classList.toggle("sel", i === selIdx));
      } else if (e.key === "ArrowUp" && items.length) {
        e.preventDefault();
        selIdx = (selIdx - 1 + items.length) % items.length;
        items.forEach((el, i) => el.classList.toggle("sel", i === selIdx));
      } else if (e.key === "Enter" && items[selIdx]) {
        e.preventDefault();
        window.location.href = items[selIdx].getAttribute("href");
      }
    });
  }

  document.addEventListener("keydown", (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
      e.preventDefault();
      if (modal && modal.classList.contains("open")) closeSearch();
      else openSearch();
    } else if (e.key === "/" && !["INPUT", "TEXTAREA", "SELECT"].includes((document.activeElement || {}).tagName)) {
      e.preventDefault();
      openSearch();
    } else if (e.key === "Escape") {
      closeSearch();
      closeLightbox();
    }
  });

  // 2. Click-to-Zoom Lightbox for Screenshots
  const lightbox = document.getElementById("lightbox");
  const lightboxImg = document.getElementById("lightboxImg");

  function closeLightbox() {
    if (lightbox) lightbox.classList.remove("open");
  }

  if (lightbox && lightboxImg) {
    document.querySelectorAll(".shot-frame img").forEach((img) => {
      img.addEventListener("click", () => {
        lightboxImg.src = img.src;
        lightboxImg.alt = img.alt || "";
        lightbox.classList.add("open");
      });
    });
    lightbox.addEventListener("click", closeLightbox);
  }

  // 3. Copy Code Button
  document.querySelectorAll("[data-copy-target]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const target = document.getElementById(btn.getAttribute("data-copy-target"));
      if (!target) return;
      try {
        await navigator.clipboard.writeText(target.textContent);
        const orig = btn.textContent;
        btn.textContent = "Copied!";
        setTimeout(() => (btn.textContent = orig), 1400);
      } catch (e) {}
    });
  });

  // 4. Live Real Guitar Transpose & Tablature Simulator (Exact RealGuitarTranspose.cs parity)
  const simRoot = document.getElementById("rgTransposeSim");
  if (simRoot) {
    const shiftInput = document.getElementById("simShift");
    const shiftReadout = document.getElementById("simShiftReadout");
    const presetSel = document.getElementById("simPreset");
    const btnDrop = document.getElementById("simModeDrop");
    const btnSmart = document.getElementById("simModeSmart");
    const btnPhys = document.getElementById("simFretPhys");
    const btnRel = document.getElementById("simFretRel");

    const outTab = document.getElementById("simOutTab");
    const outTabSub = document.getElementById("simOutTabSub");
    const outDetect = document.getElementById("simOutDetect");
    const outDetectSub = document.getElementById("simOutDetectSub");
    const outMonitor = document.getElementById("simOutMonitor");
    const outMonitorSub = document.getElementById("simOutMonitorSub");
    const outLabels = document.getElementById("simOutLabels");
    const outLabelsSub = document.getElementById("simOutLabelsSub");
    const outBanner = document.getElementById("simBannerText");
    const outBandStems = document.getElementById("simBandStems");

    let smartCapo = false;
    let capoRel = false;

    const PRESETS = {
      open_e: { origCapo: 0, uniformTuning: 0, keepStd: true, sampleFrets: [0, 2, 2, 1], label: "Open Neck (Standard E)" },
      capo4_e: { origCapo: 4, uniformTuning: 0, keepStd: true, sampleFrets: [7, 6, 0, 7], label: "Charted Capo 4 (Standard E)" },
      capo2_e: { origCapo: 2, uniformTuning: 0, keepStd: true, sampleFrets: [5, 4, 0, 5], label: "Charted Capo 2 (Standard E)" },
      eb_std: { origCapo: 0, uniformTuning: -1, keepStd: true, sampleFrets: [0, 2, 2, 1], label: "Eb Standard (-1 st) w/ Stay in Std E" },
      d_std: { origCapo: 0, uniformTuning: -2, keepStd: true, sampleFrets: [0, 2, 2, 1], label: "D Standard (-2 st) w/ Stay in Std E" },
    };

    function fmtSigned(n) {
      return n > 0 ? "+" + n : String(n);
    }

    function fmtFret(phys, effCapo, relPrimary) {
      if (phys <= 0) return "0";
      if (effCapo <= 0 || phys <= effCapo) return String(phys);
      return relPrimary
        ? (phys - effCapo) + " (" + phys + ")"
        : phys + " (+" + (phys - effCapo) + ")";
    }

    function updateSim() {
      const songTranspose = Math.max(-6, Math.min(6, parseInt(shiftInput.value, 10) || 0));
      const p = PRESETS[presetSel.value] || PRESETS.open_e;
      const virtualStd = p.keepStd && p.uniformTuning !== 0;
      const virtualTuning = virtualStd ? p.uniformTuning : 0;
      const totalShift = virtualTuning + songTranspose;
      const capoDrop = smartCapo && p.origCapo > 0 && totalShift < 0 ? Math.min(p.origCapo, -totalShift) : 0;
      const effectiveCapo = p.origCapo - capoDrop;
      const guitarMonitorShift = totalShift + capoDrop;

      shiftReadout.textContent = songTranspose === 0 ? "0 st (Original Key)" : fmtSigned(songTranspose) + " st";
      btnDrop.classList.toggle("active", !smartCapo);
      btnSmart.classList.toggle("active", smartCapo);
      btnPhys.classList.toggle("active", !capoRel);
      btnRel.classList.toggle("active", capoRel);

      const shiftedFrets = p.sampleFrets.map((f) => (f > 0 ? Math.max(0, f - capoDrop) : 0));
      if (capoDrop > 0) {
        outTab.textContent = "Rewritten -" + capoDrop + " frets";
        outTabSub.textContent = "Example chord: " + p.sampleFrets.join("-") + " -> " + shiftedFrets.join("-") + " (same hand shape!)";
      } else {
        outTab.textContent = "100% Unchanged";
        outTabSub.textContent = "Original tab frets stay identical (" + p.sampleFrets.join("-") + ").";
      }

      if (virtualStd) {
        outDetect.textContent = "Standard E (0 ms)";
        outDetectSub.textContent = "Raw unshifted Standard E strings; detector compensates " + fmtSigned(-p.uniformTuning) + " st.";
      } else if (effectiveCapo > 0) {
        outDetect.textContent = "Capo " + effectiveCapo + " (0 ms)";
        outDetectSub.textContent = "Raw unshifted strings judged against Effective Capo " + effectiveCapo + ".";
      } else {
        outDetect.textContent = "Open Neck (0 ms)";
        outDetectSub.textContent = "Raw unshifted strings judged straight against original open frets.";
      }

      if (guitarMonitorShift === 0) {
        outMonitor.textContent = "Natural Tone (0 st)";
        outMonitorSub.textContent = "0 ms amp tone monitor. Zero digital pitch shifting required.";
      } else {
        outMonitor.textContent = "Drop Pedal " + fmtSigned(guitarMonitorShift) + " st";
        outMonitorSub.textContent = "12.7 ms mono DSP shifts your live amp monitor to match the band.";
      }

      if (effectiveCapo > 0) {
        const ex = [effectiveCapo + 1, effectiveCapo + 2, effectiveCapo + 3]
          .map((f) => fmtFret(f, effectiveCapo, capoRel))
          .join("  ");
        outLabels.textContent = ex;
        outLabelsSub.textContent = capoRel ? "Capo-relative fret primary (physical hint)." : "Physical neck fret primary (relative hint).";
      } else {
        outLabels.textContent = "1 · 2 · 3 · 4";
        outLabelsSub.textContent = "Open neck active: standard physical fret numbers.";
      }

      const modeTxt = smartCapo ? "Move Physical Capo" : (p.origCapo > 0 ? "Keep Capo on Fret " + p.origCapo + " (Drop Pedal)" : "Keep Neck Open (Drop Pedal)");
      const monTxt = guitarMonitorShift === 0 ? "Natural Tone (0 st)" : "Drop Pedal " + fmtSigned(guitarMonitorShift) + " st";
      outBanner.textContent = "ENGINE PLAN: " + modeTxt + " · Effective Capo " + effectiveCapo + " · " + monTxt;
      outBandStems.textContent = "Band Melodic Stems: " + (songTranspose === 0 ? "0 st" : fmtSigned(songTranspose) + " st") + " · Drums & Crowd: 0 st (Unshifted)";
    }

    shiftInput.addEventListener("input", updateSim);
    presetSel.addEventListener("change", updateSim);
    btnDrop.addEventListener("click", () => { smartCapo = false; updateSim(); });
    btnSmart.addEventListener("click", () => { smartCapo = true; updateSim(); });
    btnPhys.addEventListener("click", () => { capoRel = false; updateSim(); });
    btnRel.addEventListener("click", () => { capoRel = true; updateSim(); });
    updateSim();
  }
})();
