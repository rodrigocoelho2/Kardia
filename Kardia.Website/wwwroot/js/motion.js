/* Kardia — motion. The sky, the rings and the glass bar stay on the screen while the pages change under them: a tap
   moves the scene at once, the next page is fetched (or was already waiting), and its cards come up. Also: numbers that
   roll, cards that arrive as you scroll to them, the sky drifting as you scroll, and swiping (the rings for the next
   screen, the days strip for the week before, the cards for the day before).
   Pure progressive enhancement: without this file, or if anything goes wrong, every link simply opens its page. */
(function () {
  "use strict";
  var app = document.querySelector("[data-app]");
  if (!app) return;
  var calm = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  // Automated browsers (screenshots, tests) see every card at once.
  var still = calm || navigator.webdriver;
  var SCENES = ["today", "recovery", "sleep", "strain", "energy"];
  var $ = function (sel, root) { return (root || document).querySelector(sel); };
  var $$ = function (sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); };

  /* iOS only shows :active with a touch listener on the page. */
  document.addEventListener("touchstart", function () { }, { passive: true });

  /* ------------------------------------------------------------- numbers */

  var plain = /^-?\d+(\.\d+)?$/;
  var write = function (el, v, decimals) {
    el.textContent = decimals ? v.toFixed(decimals) : String(Math.round(v)).replace(/\B(?=(\d{3})+$)/g, "\u2009");
  };
  /* From what the number shows (or 0 the first time) to what it should be. */
  var roll = function (el, from) {
    var text = el.getAttribute("data-n");
    if (!plain.test(text)) { el.textContent = text; return; }
    var to = Number(text), decimals = (text.split(".")[1] || "").length, start = null;
    var run = el._roll = {};
    if (still || from === to) { write(el, to, decimals); return; }
    var step = function (now) {
      if (el._roll !== run) return;
      if (start === null) start = now;
      var k = Math.min(1, (now - start) / 1100);
      write(el, from + (to - from) * (1 - Math.pow(1 - k, 4)), decimals);
      if (k < 1) requestAnimationFrame(step);
    };
    write(el, from, decimals);
    requestAnimationFrame(step);
  };

  /* --------------------------------------------------------------- cards */

  var watcher = "IntersectionObserver" in window && !still ? new IntersectionObserver(function (entries) {
    var order = 0;
    entries.forEach(function (entry) {
      if (!entry.isIntersecting) return;
      watcher.unobserve(entry.target);
      entry.target.style.setProperty("--d", order++);
      entry.target.classList.remove("waiting");
      $$("[data-n]", entry.target).forEach(function (n) { roll(n, 0); });
    });
  }, { rootMargin: "0px 0px -6% 0px", threshold: 0.05 }) : null;
  var arrive = function (page) {
    if (!watcher) return;
    var first = 0, fold = window.innerHeight * 0.96;
    $$(".rise", page).forEach(function (card) {
      if (card.getBoundingClientRect().top + window.scrollY > fold) { card.classList.add("waiting"); watcher.observe(card); return; }
      card.style.setProperty("--d", first++);
      $$("[data-n]", card).forEach(function (n) { roll(n, 0); });
    });
  };

  /* ----------------------------------------------------------------- sky */

  var sky = $("[data-sky]"), hills = $$("[data-hill]", sky), queued = 0;
  var drift = function () {
    queued = 0;
    var s = Math.max(0, window.scrollY), stage = $(".stage", app), depth = app.getAttribute("data-stage") === "on" ? 620 : 330;
    sky.style.transform = "translate3d(0," + Math.round(-s * 0.42) + "px,0)";
    sky.style.opacity = Math.max(0, 1 - s / depth).toFixed(3);
    hills.forEach(function (h) { h.style.transform = "translateY(" + (s * Number(h.getAttribute("data-hill"))).toFixed(1) + "px)"; });
    if (stage && !stage.classList.contains("leaving")) {
      stage.style.transform = s ? "translateY(" + (s * 0.3).toFixed(1) + "px) scale(" + Math.max(0.82, 1 - s / 1900).toFixed(3) + ")" : "";
      stage.style.opacity = s ? Math.max(0, 1 - s / 330).toFixed(3) : "";
    }
  };
  if (!calm) window.addEventListener("scroll", function () { if (!queued) queued = requestAnimationFrame(drift); }, { passive: true });

  /* ----------------------------------------------- one page into another */

  /* Brings an element (and what's in it) to the state of its twin in the next page, keeping the element itself, so CSS
     transitions run from the old state to the new one. */
  var become = function (from, to) {
    if (from.nodeType === 3) { if (from.data !== to.data) from.data = to.data; return; }
    if (from.nodeType !== 1) return;
    var rolls = from.hasAttribute("data-n") && to.hasAttribute("data-n");
    var was = rolls ? Number(from.getAttribute("data-n")) || 0 : 0;
    $$attrs(from).forEach(function (a) { if (!to.hasAttribute(a) && !(a === "style" && from.classList.contains("stage"))) from.removeAttribute(a); });
    $$attrs(to).forEach(function (a) { if (from.getAttribute(a) !== to.getAttribute(a)) from.setAttribute(a, to.getAttribute(a)); });
    if (rolls) { if (was !== Number(to.getAttribute("data-n"))) roll(from, was); return; }
    var a = from.childNodes, b = to.childNodes;
    var same = a.length === b.length && Array.prototype.every.call(a, function (n, i) { return n.nodeName === b[i].nodeName; });
    if (!same) { from.replaceChildren.apply(from, Array.prototype.map.call(b, function (n) { return document.importNode(n, true); })); return; }
    for (var i = 0; i < a.length; i++) become(a[i], b[i]);
  };
  var $$attrs = function (el) { return Array.prototype.map.call(el.attributes, function (a) { return a.name; }); };

  /* Pages waiting in memory: a minute, and none of them once something was saved. */
  var kept = new Map(), KEEP = 60000;
  document.addEventListener("kardia:changed", function () { kept.clear(); });
  document.addEventListener("submit", function () { kept.clear(); });
  var fetchPage = function (url) {
    var hit = kept.get(url);
    if (hit && Date.now() - hit.at < KEEP) return hit.page;
    var page = fetch(url, { credentials: "same-origin", headers: { "Accept": "text/html" } }).then(function (r) {
      if (!r.ok || new URL(r.url).pathname !== new URL(url, location.href).pathname) throw new Error("not a page of the app");
      return r.text();
    });
    page.then(function (html) { if (html.indexOf("data-down") > 0) kept.delete(url); }, function () { });
    page.catch(function () { kept.delete(url); });
    kept.set(url, { at: Date.now(), page: page });
    if (kept.size > 24) kept.delete(kept.keys().next().value);
    return page;
  };

  /* The bar at the top: only when a page takes a moment. */
  var bar = document.createElement("div"), barTimer = 0;
  bar.className = "nav-progress";
  document.body.appendChild(bar);
  var busy = function (on) { clearTimeout(barTimer); if (on) barTimer = setTimeout(function () { bar.classList.add("on"); }, 250); else bar.classList.remove("on"); };
  window.addEventListener("pageshow", function () { busy(false); });
  document.addEventListener("submit", function () { busy(true); });

  /* Which scene a link leads to, when it's one of the five screens with rings. */
  var sceneOf = function (path) { return { "/": "today", "/recovery": "recovery", "/sleep": "sleep", "/strain": "strain", "/energy": "energy", "/stress": "energy" }[path] || null; };
  var soft = function (url) { return url.origin === location.origin && !/^\/(settings|breathe|about|sign-in|sign-out|create-account|sync|api)(\/|$)/.test(url.pathname) && !app.hasAttribute("data-whole"); };

  var turn = 0;
  var tabbar = $(".tabbar", app);
  var setScene = function (scene) {
    var was = SCENES.indexOf(app.getAttribute("data-scene")), is = SCENES.indexOf(scene);
    if (was !== is) tabbar.setAttribute("data-dir", is < was ? "back" : "on");
    app.setAttribute("data-scene", scene);
    if (window.Kardia) window.Kardia.paintBar();
  };
  var setTab = function (scene) {
    $$("a", tabbar).forEach(function (a, i) {
      var on = a.getAttribute("data-scene") === scene;
      if (on) { a.setAttribute("aria-current", "page"); tabbar.style.setProperty("--ix", i); } else a.removeAttribute("aria-current");
    });
    if (scene) tabbar.removeAttribute("data-none"); else tabbar.setAttribute("data-none", "true");
  };

  var go = function (url, push) {
    var mine = ++turn, page = $("[data-page]", app), scene = sceneOf(url.pathname);
    if (push) { history.replaceState({ y: window.scrollY }, ""); }
    /* Move at once: the finger shouldn't wait for the server. */
    if (scene && app.getAttribute("data-stage") === "on") { setScene(scene); setTab(scene); }
    page.classList.add("leaving");
    busy(true);
    var gone = new Promise(function (ok) { setTimeout(ok, still ? 0 : 170); });
    Promise.all([fetchPage(url.pathname + url.search), gone]).then(function (r) {
      if (mine !== turn) return;
      var next = new DOMParser().parseFromString(r[0], "text/html"), to = $("[data-app]", next);
      if (!to || to.hasAttribute("data-whole")) throw new Error("opens in full");
      if (push) history.pushState({ y: 0 }, "", url.href);
      show(next, to, url, push ? 0 : (history.state && history.state.y) || 0);
      busy(false);
    }).catch(function () { if (mine === turn) location.href = url.href; });
  };

  var show = function (next, to, url, y) {
    document.title = next.title;
    setScene(to.getAttribute("data-scene"));
    app.setAttribute("data-section", to.getAttribute("data-section"));
    app.setAttribute("data-stage", to.getAttribute("data-stage"));
    /* The parts over the sky change in place; the rings appear or go when only one of the pages has them. */
    ["week", "stage"].forEach(function (name) {
      var old = $("[data-slot=" + name + "]:not(.leaving)", app), fresh = $("[data-slot=" + name + "]", to);
      if (old && fresh) { become(old, fresh); if (name === "stage") { old.style.transform = ""; old.style.opacity = ""; } return; }
      if (fresh) {
        fresh = document.importNode(fresh, true);
        fresh.classList.add("arriving");
        $("[data-page]", app).before(fresh);
        $$("[data-n]", fresh).forEach(function (n) { roll(n, 0); });
        setTimeout(function () { fresh.classList.remove("arriving"); }, 600);
      } else if (old) old.remove();
    });
    become($("[data-slot=top]", app), $("[data-slot=top]", to));
    var dir = tabbar.getAttribute("data-dir");
    become(tabbar, $(".tabbar", to));
    if (dir) tabbar.setAttribute("data-dir", dir);
    var page = document.importNode($("[data-page]", to), true);
    $("[data-page]", app).replaceWith(page);
    window.scrollTo({ top: y, behavior: "instant" });
    drift();
    if (window.Kardia) window.Kardia.init(page);
    arrive(page);
    swipeDays(page);
    if (url.hash) { var at = document.getElementById(url.hash.slice(1)); if (at) at.scrollIntoView({ behavior: "instant", block: "start" }); }
    waitFor();
  };

  document.addEventListener("click", function (e) {
    var a = e.target.closest && e.target.closest("a[href]");
    if (!a || a.getAttribute("href") === "" || e.defaultPrevented || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey || e.button !== 0 || a.target || a.hasAttribute("download")) return;
    if (Date.now() - swiped < 350 && a.closest(".stage, .week")) { e.preventDefault(); return; }
    if (a.hasAttribute("data-back") && cameFrom) { e.preventDefault(); history.back(); return; }
    var url = new URL(a.href, location.href);
    if (url.pathname === location.pathname && url.search === location.search) {
      if (url.hash) return;
      e.preventDefault();
      window.scrollTo({ top: 0, behavior: calm ? "auto" : "smooth" });
      return;
    }
    if (!soft(url)) { if (url.origin === location.origin) busy(true); return; }
    e.preventDefault();
    cameFrom = true;
    go(url, true);
  });
  var cameFrom = document.referrer.indexOf(location.origin) === 0 && !/\/(sign-in|create-account)/.test(document.referrer);
  if ("scrollRestoration" in history && !app.hasAttribute("data-whole")) {
    history.scrollRestoration = "manual";
    window.addEventListener("popstate", function () { var url = new URL(location.href); if (soft(url)) go(url, false); else location.reload(); });
  }

  /* While nothing else is going on, get the other four screens ready, so a tap opens them at once. */
  var waitFor = function () {
    clearTimeout(waitFor.timer);
    if (still || app.hasAttribute("data-whole") || (navigator.connection && navigator.connection.saveData)) return;
    waitFor.timer = setTimeout(function () {
      if (document.hidden) return;
      var links = $$("a", tabbar).filter(function (a) { return a.getAttribute("aria-current") !== "page"; });
      (function next() {
        var a = links.shift();
        if (a) { var url = new URL(a.href); fetchPage(url.pathname + url.search).catch(function () { }).then(next); }
      })();
    }, 700);
  };
  /* And a link starts loading as the finger lands on it. */
  document.addEventListener("pointerdown", function (e) {
    var a = e.target.closest && e.target.closest("a[href]");
    if (!a || a.target) return;
    var url = new URL(a.href, location.href);
    if (soft(url) && (url.pathname !== location.pathname || url.search !== location.search)) fetchPage(url.pathname + url.search).catch(function () { });
  }, { passive: true });

  /* Coming back to the app after a while: the numbers have moved on. */
  var left = Date.now();
  document.addEventListener("visibilitychange", function () {
    if (document.hidden) { left = Date.now(); return; }
    if (Date.now() - left < 300000 || app.hasAttribute("data-whole") || app.getAttribute("data-stage") !== "on" || window.scrollY > 40) return;
    kept.clear();
    go(new URL(location.href), false);
  });

  /* --------------------------------------------------------------- swipe */

  var swiped = 0, sx = 0, sy = 0, held = null;
  document.addEventListener("pointerdown", function (e) { held = e.target.closest(".stage, .week"); sx = e.clientX; sy = e.clientY; });
  var release = function (e) {
    if (!held) return;
    var on = held, dx = (e.clientX !== undefined ? e.clientX : sx) - sx, dy = (e.clientY || sy) - sy;
    held = null;
    if (Math.abs(dx) < 46 || Math.abs(dx) < Math.abs(dy) * 1.4) return;
    var href;
    if (on.classList.contains("stage")) {
      var at = SCENES.indexOf(app.getAttribute("data-scene")) + (dx < 0 ? 1 : -1), tab = $$("a", tabbar)[at];
      href = tab && tab.href;
    } else href = on.getAttribute(dx > 0 ? "data-before" : "data-after");
    swiped = Date.now();
    if (href) go(new URL(href, location.href), true);
  };
  document.addEventListener("pointerup", release);
  document.addEventListener("dragstart", function (e) { if (e.target.closest && e.target.closest(".stage, .week")) e.preventDefault(); });

  /* Swiping the cards goes to the day before or after; the page follows the finger a little. */
  var swipeDays = function (page) {
    if (!window.matchMedia("(pointer: coarse)").matches || app.getAttribute("data-stage") !== "on") return;
    var x0 = 0, y0 = 0, dx = 0, on = false, decided = false, across = false, before = null, after = null;
    page.addEventListener("touchstart", function (e) {
      on = e.touches.length === 1 && !e.target.closest(".scroll-x, input, select, textarea, [data-scrub], .seg3, .tabs-seg");
      if (!on) return;
      var days = $$(".week a", app), at = days.findIndex(function (a) { return a.getAttribute("aria-current"); });
      before = at > 0 ? days[at - 1].href : null;
      after = at >= 0 && days[at + 1] ? days[at + 1].href : null;
      x0 = e.touches[0].clientX; y0 = e.touches[0].clientY; dx = 0; decided = across = false;
    }, { passive: true });
    page.addEventListener("touchmove", function (e) {
      if (!on) return;
      var mx = e.touches[0].clientX - x0, my = e.touches[0].clientY - y0;
      if (!decided && (Math.abs(mx) > 10 || Math.abs(my) > 10)) { decided = true; across = Math.abs(mx) > Math.abs(my) * 1.6; }
      if (!across) return;
      dx = (mx < 0 ? after : before) ? mx : mx * 0.25;
      page.classList.add("swiping");
      page.style.transform = "translateX(" + dx * 0.4 + "px)";
      page.style.opacity = String(1 - Math.min(0.4, Math.abs(dx) / 500));
    }, { passive: true });
    var end = function () {
      if (!on || !across) { on = false; return; }
      on = false;
      page.classList.remove("swiping");
      var href = dx < -70 ? after : dx > 70 ? before : null;
      if (href) { go(new URL(href), true); return; }
      page.classList.add("swipe-back");
      page.style.transform = page.style.opacity = "";
      setTimeout(function () { page.classList.remove("swipe-back"); }, 600);
    };
    page.addEventListener("touchend", end);
    page.addEventListener("touchcancel", end);
  };

  /* -------------------------------------------------------------- start */

  if (!still) $$("[data-slot=stage] [data-n]").forEach(function (n) { roll(n, 0); });
  $$(".page [data-n]").forEach(function (n) { if (still) roll(n, 0); });
  arrive($("[data-page]"));
  swipeDays($("[data-page]"));
  waitFor();
})();
