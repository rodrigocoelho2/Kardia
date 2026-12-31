/* Kardia — the app's small bits of behaviour: journal tags, the Apple Watch key, copy buttons, light and dark, the menu,
   reading a chart with a finger, and the AI cards. Pages are rendered on the server; this only handles what changes
   without a reload. window.Kardia.init(root) wires up a page's content: once for the page that was opened, and again for
   every page motion.js swaps in. */
(function () {
  "use strict";
  var token = (document.querySelector('meta[name="request-verification-token"]') || {}).content || "";

  function post(url, data) {
    var body = new URLSearchParams();
    Object.keys(data || {}).forEach(function (key) { body.append(key, data[key]); });
    return fetch(url, {
      method: "POST",
      headers: { "RequestVerificationToken": token, "Accept": "application/json" },
      body: body,
      credentials: "same-origin"
    }).then(function (response) {
      if (response.status === 401) { location.href = "/sign-in?returnUrl=" + encodeURIComponent(location.pathname + location.search); throw new Error("signed out"); }
      return response.json();
    });
  }

  function errorText(result) {
    return (result && result.validationErrors && result.validationErrors.length ? result.validationErrors.map(function (e) { return e.message; }).join(" ") : "Something went wrong. Try again.");
  }

  var light = function () { return document.documentElement.getAttribute("data-theme") === "light"; };

  /* The phone's status bar takes the colour at the top of the sky. */
  var paintBar = function () {
    var meta = document.querySelector("meta[data-theme-color]");
    var app = document.querySelector("[data-app]");
    if (!meta || !app) return;
    var tops = { today: ["#AED8FF", "#0A1630"], recovery: ["#A6EBCB", "#041C16"], sleep: ["#0F1138", "#06071A"], strain: ["#FFBF95", "#1E0B12"], energy: ["#96DEF8", "#031626"] };
    var top = tops[app.getAttribute("data-scene")] || tops.today;
    meta.setAttribute("content", top[light() ? 0 : 1]);
    var strip = document.querySelector("[data-edge-strip]");
    if (strip) strip.style.backgroundColor = top[1];   // always the dark sky: the clock over it is white
  };

  var init = function (root) {

  /* Journal tags: one tap marks or unmarks, the server answers with the day's journal. */
  root.querySelectorAll("[data-journal]").forEach(function (box) {
    var date = box.getAttribute("data-date");
    box.addEventListener("click", function (event) {
      var button = event.target.closest("button[data-tag]");
      if (!button || button.getAttribute("aria-busy") === "true") return;
      var on = button.getAttribute("aria-pressed") !== "true";
      button.setAttribute("aria-pressed", String(on));
      button.setAttribute("aria-busy", "true");
      post("/journal/set", { date: date, tag: button.getAttribute("data-tag"), on: on })
        .then(function (result) {
          if (!result.isValid) { button.setAttribute("aria-pressed", String(!on)); alert(errorText(result)); return; }
          changed();
          var status = document.querySelector("[data-journal-status]");
          if (status) status.textContent = on ? "Saved: " + button.textContent.trim() : "Removed: " + button.textContent.trim();
        })
        .catch(function () { button.setAttribute("aria-pressed", String(!on)); })
        .finally(function () { button.removeAttribute("aria-busy"); });
    });
  });

  function revokeKey() {
    if (!confirm("Revoke the key? Health Auto Export and the Shortcut stop syncing until you make a new one.")) return;
    post("/settings/sync-key/revoke").then(function (result) {
      if (!result.isValid) { alert(errorText(result)); return; }
      location.reload();
    });
  }

  /* Apple Watch key: make one (shown once) or revoke it. */
  var keyPanel = root.querySelector("[data-key-panel]");
  if (keyPanel) {
    var show = keyPanel.querySelector("[data-key-new]");
    keyPanel.addEventListener("click", function (event) {
      var create = event.target.closest("[data-key-create]");
      var revoke = event.target.closest("[data-key-revoke]");
      if (create) {
        if (keyPanel.getAttribute("data-has-key") === "true" && !confirm("Make a new key? The old one stops working: update Health Auto Export with the new one.")) return;
        create.disabled = true;
        post("/settings/sync-key").then(function (result) {
          create.disabled = false;
          if (!result.isValid) { alert(errorText(result)); return; }
          keyPanel.setAttribute("data-has-key", "true");
          show.hidden = false;
          show.querySelector("code").textContent = result.data.key;
          keyPanel.querySelectorAll("[data-key-value]").forEach(function (el) { el.textContent = result.data.key; });
          var hint = keyPanel.querySelector("[data-key-hint]");
          if (hint) hint.textContent = result.data.status.keyHint;
          show.scrollIntoView({ behavior: "smooth", block: "center" });
        });
      }
      if (revoke) revokeKey();
    });
  }
  root.querySelectorAll("[data-garmin] [data-key-revoke]").forEach(function (button) { button.addEventListener("click", revokeKey); });

  /* Your device: the card shows what belongs to the one picked. */
  var devicePanel = root.querySelector("[data-device-panel]");
  if (devicePanel) {
    devicePanel.addEventListener("click", function (event) {
      var button = event.target.closest("button[data-device]");
      if (!button) return;
      var device = button.getAttribute("data-device");
      devicePanel.querySelectorAll("button[data-device]").forEach(function (other) { other.setAttribute("aria-pressed", String(other === button)); });
      root.querySelectorAll("[data-device-for]").forEach(function (part) { part.hidden = part.getAttribute("data-device-for").split(" ").indexOf(device) < 0; });
    });
  }

  /* Show or hide a pasted key. */
  root.querySelectorAll("[data-secret-toggle]").forEach(function (button) {
    button.addEventListener("click", function () {
      var input = document.getElementById(button.getAttribute("aria-controls"));
      var show = input.type === "password";
      input.type = show ? "text" : "password";
      button.textContent = show ? "Hide" : "Show";
    });
  });
  root.querySelectorAll("form[data-confirm]").forEach(function (form) {
    form.addEventListener("submit", function (event) { if (!confirm(form.getAttribute("data-confirm"))) event.preventDefault(); });
  });
  root.querySelectorAll("form[data-busy-form]").forEach(function (form) {
    form.addEventListener("submit", function () { var button = form.querySelector("button[type=submit]"); setTimeout(function () { button.disabled = true; }, 0); });
  });
  root.querySelectorAll("[data-garmin-change]").forEach(function (button) {
    button.addEventListener("click", function () {
      var form = document.getElementById("garmin-change");
      form.hidden = !form.hidden;
      button.setAttribute("aria-expanded", String(!form.hidden));
      if (!form.hidden) form.querySelector("input[name=key]").focus();
    });
  });

  /* Garmin: the history bar moves while Kardia reads it. */
  var garmin = root.querySelector('[data-garmin="busy"]');
  if (garmin) {
    var watch = function () {
      if (!garmin.isConnected) return;
      if (document.hidden) { setTimeout(watch, 4000); return; }
      fetch("/settings/garmin", { headers: { "Accept": "application/json" }, credentials: "same-origin" })
        .then(function (response) { return response.json(); })
        .then(function (result) {
          var state = result.isValid && result.data;
          if (!state) { setTimeout(watch, 15000); return; }
          if (!state.connected || state.keyRefused) { location.reload(); return; }
          var box = garmin.querySelector("[data-garmin-history]"), left = state.historyDays - state.historyDone;
          var days = state.historyDone + " of " + state.historyDays + " days";
          box.hidden = left <= 0;
          box.querySelector("[data-garmin-days]").textContent = days;
          box.querySelector(".meter").setAttribute("aria-label", days + " brought in");
          box.querySelector(".meter i").style.width = Math.round(100 * state.historyDone / state.historyDays) + "%";
          if (state.lastSync) garmin.querySelector("[data-garmin-last]").textContent = "Last sync " + state.lastSync;
          if (left > 0 || state.syncing) setTimeout(watch, state.syncing ? 3000 : 30000);
        })
        .catch(function () { setTimeout(watch, 15000); });
    };
    setTimeout(watch, 2000);
  }

  /* Setup guides: Health Auto Export / Shortcut tabs. */
  root.querySelectorAll("[data-tabs]").forEach(function (group) {
    var buttons = group.querySelectorAll("[role=tab]");
    buttons.forEach(function (button) {
      button.addEventListener("click", function () {
        buttons.forEach(function (other) {
          var on = other === button;
          other.setAttribute("aria-selected", String(on));
          var panel = document.getElementById(other.getAttribute("aria-controls"));
          if (panel) panel.hidden = !on;
        });
      });
    });
  });

  /* Forms that save as soon as a choice changes (appearance). */
  root.querySelectorAll("form[data-theme-form]").forEach(function (form) {
    form.addEventListener("change", function () {
      var picked = form.querySelector("input[name=theme]:checked");
      if (picked) setTheme(picked.value);
    });
  });

  /* Tonight's sleep goal: the bedtime answers at once, the choice is saved behind it. */
  root.querySelectorAll("form[data-goal-form]").forEach(function (form) {
    form.addEventListener("change", function () {
      var labels = Array.prototype.slice.call(form.querySelectorAll("label"));
      var at = labels.findIndex(function (l) { return l.querySelector("input").checked; });
      if (at < 0) return;
      form.style.setProperty("--i", at);
      var card = form.closest(".card");
      card.querySelector("[data-goal-bed]").textContent = labels[at].getAttribute("data-bed");
      card.querySelector("[data-goal-sleep]").textContent = labels[at].getAttribute("data-sleep");
      var next = card.querySelector("[data-goal-next]");
      if (next) next.textContent = labels[at].getAttribute("data-next");
      changed();
      fetch(form.action, { method: "POST", body: new FormData(form), credentials: "same-origin" })
        .then(function (r) { if (!r.ok) form.submit(); }).catch(function () { form.submit(); });
    });
  });

  /* A line you can read with a finger: the marker jumps to the nearest day and the number follows. */
  root.querySelectorAll("[data-scrub]").forEach(function (plot) {
    var days = JSON.parse(plot.getAttribute("data-scrub"));
    var card = plot.closest("[data-scrub-card]");
    var box = plot.querySelector(".draw-box"), hair = plot.querySelector(".hair"), grip = plot.querySelector(".grip");
    var value = card.querySelector("[data-scrub-value]"), when = card.querySelector("[data-scrub-when]");
    var shown = -1;
    var show = function (i) {
      if (i === shown) return;
      shown = i;
      var d = days[i];
      hair.style.left = grip.style.left = d[0] + "%";
      grip.style.top = d[1] + "%";
      value.textContent = d[2];
      when.textContent = i === days.length - 1 ? when.getAttribute("data-now") : d[3];
    };
    var read = function (e) {
      var b = box.getBoundingClientRect(), at = (e.clientX - b.left) / b.width * 100, best = 0;
      days.forEach(function (d, i) { if (Math.abs(d[0] - at) < Math.abs(days[best][0] - at)) best = i; });
      plot.classList.add("reading");
      show(best);
    };
    var rest = function () { plot.classList.remove("reading"); show(days.length - 1); };
    plot.addEventListener("pointerdown", read);
    plot.addEventListener("pointermove", read);
    plot.addEventListener("pointerleave", rest);
    plot.addEventListener("pointercancel", rest);
  });

  /* A minute of breathing over the page, without leaving it. */
  root.querySelectorAll("[data-breathe-open]").forEach(function (link) {
    link.addEventListener("click", function (e) {
      if (e.metaKey || e.ctrlKey || e.shiftKey) return;
      e.preventDefault();
      var over = document.createElement("div");
      over.className = "breathe-over";
      over.setAttribute("role", "dialog");
      over.setAttribute("aria-modal", "true");
      over.setAttribute("aria-label", "Guided breathing");
      over.innerHTML = '<div class="air" aria-hidden="true"><i></i><i></i><i></i></div><div class="words"><b>Breathe in</b><b>Breathe out</b><span></span></div>' +
        '<div class="acts"><button type="button" class="btn">Done</button><a class="btn ghost" href="/breathe">Longer</a></div>';
      var left = 60, words = over.querySelector("span"), done = over.querySelector("button");
      var tell = function () { words.textContent = left === 1 ? "1 second left" : left + " seconds left"; };
      var close = function () { clearInterval(clock); document.removeEventListener("keydown", key); over.remove(); link.focus({ preventScroll: true }); };
      var key = function (event) { if (event.key === "Escape") close(); };
      var clock = setInterval(function () { left--; if (left <= 0) close(); else tell(); }, 1000);
      tell();
      done.addEventListener("click", close);
      document.addEventListener("keydown", key);
      document.body.appendChild(over);
      done.focus();
    });
  });

  /* Print or save as PDF. */
  root.querySelectorAll("[data-print]").forEach(function (button) {
    button.addEventListener("click", function () { window.print(); });
  });

  /* AI coach on the AI screen: start an analysis, then wait for the report (a local model can take minutes). */
  var analyse = root.querySelector("[data-ai-analyse]");
  if (analyse) {
    var wait = root.querySelector("[data-ai-wait]");
    var failure = root.querySelector("[data-ai-error]");
    var poll = function () {
      if (!analyse.isConnected) return;
      fetch("/coach/state", { headers: { "Accept": "application/json" }, credentials: "same-origin" })
        .then(function (r) { return r.json(); })
        .then(function (result) {
          if (result.isValid && result.data && result.data.running) { setTimeout(poll, 3000); return; }
          location.reload();
        })
        .catch(function () { setTimeout(poll, 5000); });
    };
    analyse.addEventListener("click", function () {
      analyse.disabled = true;
      analyse.querySelector("[data-label]").textContent = "Analysing…";
      if (wait) wait.hidden = false;
      if (failure) failure.hidden = true;
      post("/coach/analyse", { topic: "Overview" }).then(function (result) {
        if (!result.isValid) { alert(errorText(result)); analyse.disabled = false; return; }
        setTimeout(poll, 2500);
      });
    });
    if (analyse.getAttribute("data-running") === "true") setTimeout(poll, 3000);
  }

  /* AI cards on every screen: a short report about that screen, written in place. */
  root.querySelectorAll("[data-ai-card]").forEach(function (card) {
    var topic = card.getAttribute("data-topic");
    var date = card.getAttribute("data-date");
    var query = "?topic=" + encodeURIComponent(topic) + (date ? "&date=" + date : "");
    var go = card.querySelector("[data-ai-go]");
    var q = function (sel) { return card.querySelector(sel); };
    var timer = null;

    var item = function (tag, text, cls) { var el = document.createElement(tag); el.textContent = text; if (cls) el.className = cls; return el; };

    var paint = function (state) {
      if (!state || !state.enabled) { if (card.classList.contains("ai-card")) card.hidden = true; return; }
      card.hidden = false;
      var running = Boolean(state.running);
      go.disabled = running;
      go.querySelector("[data-label]").textContent = running ? "Analysing…" : state.report ? "Again" : card.getAttribute("data-ask");
      q("[data-ai-wait]").hidden = !running;
      q("[data-ai-error]").hidden = !state.error;
      q("[data-ai-error]").textContent = state.error || "";
      var report = state.report;
      q("[data-ai-body]").hidden = !report;
      if (!report) return;
      q("[data-ai-headline]").textContent = report.headline || "Your coach's report";
      q("[data-ai-summary]").textContent = report.summary || "";
      var actions = q("[data-ai-actions]");
      actions.innerHTML = "";
      (report.actions || []).forEach(function (a) { actions.appendChild(item("li", a)); });
      actions.hidden = !(report.actions || []).length;
      var lists = q("[data-ai-lists]");
      lists.innerHTML = "";
      (report.wentWell || []).forEach(function (a) { lists.appendChild(item("li", a, "Good")); });
      (report.watch || []).forEach(function (a) { lists.appendChild(item("li", a, "Caution")); });
      q("[data-ai-more]").hidden = !lists.children.length;
      var when = new Date(report.generatedAt);
      q("[data-ai-meta]").textContent = "Written " + when.toLocaleString("en-GB", { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" }) +
        " from " + report.daysAnalysed + " days of data · " + (state.model || "AI") + " · can be wrong, not medical advice";
    };

    var load = function () {
      if (!card.isConnected) return Promise.resolve();
      return fetch("/coach/state" + query, { headers: { "Accept": "application/json" }, credentials: "same-origin" })
        .then(function (r) { return r.json(); })
        .then(function (result) {
          if (!result.isValid) return;
          var state = result.data;
          paint(state);
          clearTimeout(timer);
          if (state && state.running) { timer = setTimeout(load, 3000); return; }
        })
        .catch(function () { });
    };

    go.addEventListener("click", function () {
      go.disabled = true;
      q("[data-ai-wait]").hidden = false;
      q("[data-ai-error]").hidden = true;
      post("/coach/analyse", { topic: topic, date: date }).then(function (result) {
        if (!result.isValid) { go.disabled = false; q("[data-ai-wait]").hidden = true; alert(errorText(result)); return; }
        paint(result.data);
        timer = setTimeout(load, 2500);
      });
    });

    load();
  });

  /* Admin: delete an account. */
  root.querySelectorAll("[data-delete-user]").forEach(function (button) {
    button.addEventListener("click", function () {
      if (!confirm("Delete " + button.getAttribute("data-name") + " and all their data? This can't be undone.")) return;
      post("/settings/users/delete", { identifier: button.getAttribute("data-delete-user") }).then(function (result) {
        if (!result.isValid) { alert(errorText(result)); return; }
        button.closest("tr").remove();
      });
    });
  });

  };

  /* Copy buttons: data-copy="#id" or data-copy-text="…". */
  document.addEventListener("click", function (event) {
    var button = event.target.closest("[data-copy], [data-copy-text]");
    if (!button) return;
    var text = button.getAttribute("data-copy-text");
    if (text === null) { var source = document.querySelector(button.getAttribute("data-copy")); text = source ? (source.value || source.textContent).trim() : ""; }
    if (!text) return;
    var done = function () {
      var label = button.querySelector("[data-label]");
      var old = label ? label.textContent : null;
      if (label) label.textContent = "Copied";
      button.classList.add("copied");
      setTimeout(function () { if (label) label.textContent = old; button.classList.remove("copied"); }, 1600);
    };
    if (navigator.clipboard && window.isSecureContext) navigator.clipboard.writeText(text).then(done);
    else { var area = document.createElement("textarea"); area.value = text; document.body.appendChild(area); area.select(); document.execCommand("copy"); area.remove(); done(); }
  });

  /* Pages kept in memory are out of date once something was saved. */
  var changed = function () { document.dispatchEvent(new Event("kardia:changed")); };

  /* Light and dark switch in place with a soft cross-fade, and save in the background. */
  var applyTheme = function (choice) {
    var root = document.documentElement;
    var bright = choice === "light" || (choice === "system" && window.matchMedia && window.matchMedia("(prefers-color-scheme: light)").matches);
    var paint = function () {
      root.setAttribute("data-theme", bright ? "light" : "dark");
      var scheme = document.querySelector('meta[name="color-scheme"]');
      if (scheme) scheme.setAttribute("content", choice === "system" ? "dark light" : bright ? "light" : "dark");
      paintBar();
    };
    var still = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    if (still || !document.startViewTransition) { paint(); return; }
    root.classList.add("theme-vt");
    document.startViewTransition(paint).finished.finally(function () { root.classList.remove("theme-vt"); });
  };
  var setTheme = function (choice) {
    applyTheme(choice);
    changed();
    var body = new URLSearchParams();
    body.append("theme", choice);
    fetch("/settings/theme", { method: "POST", headers: { "RequestVerificationToken": token }, body: body, credentials: "same-origin", redirect: "manual" })
      .catch(function () { /* saved with the next change */ });
  };
  document.addEventListener("click", function (event) {
    if (!event.target.closest("[data-theme-flip]")) return;
    var next = light() ? "dark" : "light";
    setTheme(next);
    var radio = document.querySelector('[data-theme-form] input[value="' + next + '"]');
    if (radio) radio.checked = true;
  });

  /* The menu behind the avatar. */
  var menu = document.querySelector("[data-menu]");
  if (menu) {
    var opener = null;
    var closeMenu = function () {
      if (menu.hidden || menu.classList.contains("closing")) return;
      menu.classList.add("closing");
      setTimeout(function () { menu.hidden = true; menu.classList.remove("closing"); }, 200);
      if (opener && opener.isConnected) opener.focus({ preventScroll: true });
    };
    document.addEventListener("click", function (event) {
      var open = event.target.closest("[data-menu-open]");
      if (open && !event.metaKey && !event.ctrlKey && !event.shiftKey) {
        event.preventDefault();
        opener = open;
        menu.hidden = false;
        var first = menu.querySelector("a, button");
        if (first) first.focus({ preventScroll: true });
        return;
      }
      if (event.target.closest("[data-menu-close]") || (event.target.closest("a[href]") && menu.contains(event.target))) closeMenu();
    });
    document.addEventListener("keydown", function (event) {
      if (event.key === "Escape") closeMenu();
      if (event.key !== "Tab" || menu.hidden) return;
      var stops = menu.querySelectorAll("a, button"), first = stops[0], last = stops[stops.length - 1];
      if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
      else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
    });
  }

  window.Kardia = { init: init, paintBar: paintBar };
  init(document);
  paintBar();
})();
