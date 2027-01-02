/* FretShift Player Manual: Instant Search (Ctrl+K / /), Lightbox, Mobile Nav & Copy Button */
(function () {
  var root = document.documentElement.getAttribute("data-root") || "./";

  // 1. Mobile sidebar menu toggle
  var menuBtn = document.getElementById("mobileMenuBtn");
  var navWrap = document.getElementById("navWrap");
  if (menuBtn && navWrap) {
    menuBtn.addEventListener("click", function () {
      var isOpen = navWrap.classList.toggle("open");
      menuBtn.setAttribute("aria-expanded", isOpen ? "true" : "false");
      menuBtn.textContent = isOpen ? "Close" : "Menu";
    });
  }

  // 2. Quiet Instant Search Modal (Ctrl+K or /)
  var modal = document.getElementById("searchModal");
  var input = document.getElementById("searchInput");
  var resultsEl = document.getElementById("searchResults");
  var openBtns = document.querySelectorAll("[data-open-search]");
  var indexData = null;
  var selIdx = 0;

  async function ensureIndex() {
    if (indexData) return indexData;
    try {
      var res = await fetch(root + "search-index.json");
      indexData = await res.json();
    } catch (e) {
      indexData = [];
    }
    return indexData;
  }

  function renderHits(query) {
    if (!resultsEl || !indexData) return;
    var q = (query || "").trim().toLowerCase();
    var terms = q.split(/\s+/).filter(Boolean);
    var hits = indexData;
    if (terms.length > 0) {
      hits = indexData
        .map(function (item) {
          var hay = (item.title + " " + item.keywords + " " + item.summary).toLowerCase();
          var score = 0;
          for (var i = 0; i < terms.length; i++) {
            var t = terms[i];
            if (hay.indexOf(t) === -1) return null;
            if (item.title.toLowerCase().indexOf(t) !== -1) score += 6;
            if (item.keywords.toLowerCase().indexOf(t) !== -1) score += 4;
            score += 1;
          }
          return { item: item, score: score };
        })
        .filter(Boolean)
        .sort(function (a, b) {
          return b.score - a.score;
        })
        .map(function (x) {
          return x.item;
        });
    }
    selIdx = 0;
    if (hits.length === 0) {
      resultsEl.innerHTML = '<div class="search-empty">No matching topics found. Try capo, drop pedal, vocals, tailscale, or tour.</div>';
      return;
    }
    resultsEl.innerHTML = hits
      .slice(0, 10)
      .map(function (h, i) {
        return (
          '<a class="search-hit' + (i === 0 ? " sel" : "") + '" href="' + root + h.path + '">' +
          '<div class="search-hit-title">' + h.title + "</div>" +
          '<div class="search-hit-desc">' + h.summary + "</div></a>"
        );
      })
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

  openBtns.forEach(function (btn) {
    btn.addEventListener("click", openSearch);
  });

  if (modal) {
    modal.addEventListener("click", function (e) {
      if (e.target === modal) closeSearch();
    });
  }

  if (input) {
    input.addEventListener("input", function () {
      renderHits(input.value);
    });
    input.addEventListener("keydown", function (e) {
      var items = resultsEl ? Array.from(resultsEl.querySelectorAll(".search-hit")) : [];
      if (e.key === "ArrowDown" && items.length) {
        e.preventDefault();
        selIdx = (selIdx + 1) % items.length;
        items.forEach(function (el, i) {
          el.classList.toggle("sel", i === selIdx);
        });
      } else if (e.key === "ArrowUp" && items.length) {
        e.preventDefault();
        selIdx = (selIdx - 1 + items.length) % items.length;
        items.forEach(function (el, i) {
          el.classList.toggle("sel", i === selIdx);
        });
      } else if (e.key === "Enter" && items[selIdx]) {
        e.preventDefault();
        window.location.href = items[selIdx].getAttribute("href");
      }
    });
  }

  // 3. Click-to-zoom lightbox on screenshots
  var lightbox = document.getElementById("lightbox");
  var lightboxImg = document.getElementById("lightboxImg");

  function closeLightbox() {
    if (lightbox) lightbox.classList.remove("open");
    if (lightboxImg) lightboxImg.removeAttribute("src");
  }

  if (lightbox && lightboxImg) {
    document.querySelectorAll(".shot img").forEach(function (img) {
      img.addEventListener("click", function () {
        lightboxImg.src = img.src;
        lightboxImg.alt = img.alt || "";
        lightbox.classList.add("open");
      });
    });
    lightbox.addEventListener("click", closeLightbox);
  }

  document.addEventListener("keydown", function (e) {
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

  // 4. Copy code button inside collapsed Technical details
  document.querySelectorAll("[data-copy-target]").forEach(function (btn) {
    btn.addEventListener("click", async function () {
      var target = document.getElementById(btn.getAttribute("data-copy-target"));
      if (!target) return;
      try {
        await navigator.clipboard.writeText(target.textContent);
        var orig = btn.textContent;
        btn.textContent = "Copied";
        setTimeout(function () {
          btn.textContent = orig;
        }, 1400);
      } catch (e) {}
    });
  });

  // 5. Level Filter for Basic / Intermediate / Advanced
  var levelBtns = Array.from(document.querySelectorAll("[data-level-filter]"));
  var tierGroups = Array.from(document.querySelectorAll(".tier-group[data-level]"));

  function applyLevelFilter(level) {
    levelBtns.forEach(function (btn) {
      var active = btn.getAttribute("data-level-filter") === level;
      btn.classList.toggle("active", active);
      btn.setAttribute("aria-pressed", active ? "true" : "false");
    });
    tierGroups.forEach(function (group) {
      var hide = level !== "all" && group.getAttribute("data-level") !== level;
      group.classList.toggle("tier-hidden", hide);
    });
  }

  function revealTargetTier(hash) {
    if (!hash || hash.length < 2) return;
    var el = document.getElementById(hash.slice(1));
    if (!el) return;
    var hiddenGroup = el.closest(".tier-group.tier-hidden");
    if (hiddenGroup) {
      applyLevelFilter("all");
    }
  }

  if (levelBtns.length && tierGroups.length) {
    levelBtns.forEach(function (btn) {
      btn.addEventListener("click", function () {
        applyLevelFilter(btn.getAttribute("data-level-filter") || "all");
      });
    });

    document.querySelectorAll('a[href^="#"]').forEach(function (link) {
      link.addEventListener("click", function () {
        revealTargetTier(link.getAttribute("href"));
      });
    });

    window.addEventListener("hashchange", function () {
      revealTargetTier(window.location.hash);
    });

    revealTargetTier(window.location.hash);
  }
})();
