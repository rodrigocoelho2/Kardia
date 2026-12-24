/* Kardia — landing page motion: the scroll reveal, the phone that plays the app's screens and the "move last night"
   recovery demo. Every number here is an example; the demo uses a simplified copy of the app's recovery formula. */
(function () {
  "use strict";
  var root = document.querySelector(".lp");
  if (!root) return;
  var still = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  /* Reveal sections as they scroll in. */
  if ("IntersectionObserver" in window && !still) {
    root.classList.add("js-reveal");
    var seen = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) { entry.target.classList.add("in"); seen.unobserve(entry.target); }
      });
    }, { rootMargin: "0px 0px -8% 0px", threshold: 0.08 });
    root.querySelectorAll(".reveal").forEach(function (el) { seen.observe(el); });
  }

  /* The phone plays the app's own five screens; tap one of its tabs to take over. */
  var app = root.querySelector("[data-demo-app]");
  if (app) {
    var tabbar = app.querySelector(".tabbar"), tabs = Array.prototype.slice.call(tabbar.querySelectorAll("a")), at = 0, playing = !still, seenNow = true;
    var open = function (i) {
      tabbar.setAttribute("data-dir", i < at ? "back" : "on");
      at = i;
      tabbar.style.setProperty("--ix", i);
      tabs.forEach(function (t, n) { if (n === i) t.setAttribute("aria-current", "page"); else t.removeAttribute("aria-current"); });
      app.setAttribute("data-scene", tabs[i].getAttribute("data-scene"));
    };
    tabs.forEach(function (tab, i) { tab.addEventListener("click", function (e) { e.preventDefault(); playing = false; open(i); }); });
    if ("IntersectionObserver" in window) new IntersectionObserver(function (e) { seenNow = e[0].isIntersecting; }).observe(app);
    setInterval(function () { if (playing && seenNow && !document.hidden) open((at + 1) % tabs.length); }, 3600);
  }

  /* The sky moves off as you scroll. */
  var sky = root.querySelector(":scope > [data-sky]");
  if (sky && !still) window.addEventListener("scroll", function () {
    requestAnimationFrame(function () { sky.style.transform = "translate3d(0," + Math.round(-window.scrollY * 0.42) + "px,0)"; sky.style.opacity = Math.max(0, 1 - window.scrollY / 760).toFixed(3); });
  }, { passive: true });

  /* Move last night: HRV, resting heart rate and sleep → recovery, zone and strain target. */
  var demo = root.querySelector("[data-demo]");
  if (demo) {
    var input = function (name) { return demo.querySelector('[data-in="' + name + '"]'); };
    var output = function (name) { return demo.querySelector('[data-out="' + name + '"]'); };
    var ring = demo.querySelector("[data-ring] svg");
    var arc = ring && ring.querySelector(".arc");
    var NEED = 495;
    var WORDS = {
      High: ["Ready to push", "var(--rec)", "Your body is ready: intervals, a long ride or a heavy session will pay off.", "rec"],
      Medium: ["Steady day", "var(--mid)", "A normal day: train, but keep the hardest work for a green day.", "mid"],
      Low: ["Take it easy", "var(--low)", "Keep it light: walk, stretch, sleep early. Hard training today costs more than it gives.", "low"]
    };

    var duration = function (minutes) { return Math.floor(minutes / 60) + "h " + String(minutes % 60).padStart(2, "0") + "m"; };
    var clamp = function (v, lo, hi) { return Math.max(lo, Math.min(hi, v)); };

    var paint = function () {
      var hrv = Number(input("hrv").value), rhr = Number(input("rhr").value), sleep = Number(input("sleep").value);
      [["hrv", -40, 40], ["rhr", -6, 10], ["sleep", 240, 600]].forEach(function (s) {
        var el = input(s[0]);
        el.style.setProperty("--p", ((Number(el.value) - s[1]) / (s[2] - s[1]) * 100) + "%");
      });
      output("hrv").textContent = (hrv > 0 ? "+" : hrv < 0 ? "−" : "±") + Math.abs(hrv) + "%";
      output("rhr").textContent = (rhr > 0 ? "+" : rhr < 0 ? "−" : "±") + Math.abs(rhr) + " bpm";
      output("sleep").textContent = duration(sleep);

      /* Same shape as the app: z-scores against your normal, weighted, through a logistic curve. */
      var hrvZ = clamp(Math.log(1 + hrv / 100) / 0.16, -3, 3);
      var rhrZ = clamp(-rhr / 3, -3, 3);
      var performance = Math.min(100, sleep / NEED * 100);
      var sleepZ = clamp((performance - 85) / 10, -3, 2);
      var signal = 0.45 * hrvZ + 0.25 * rhrZ + 0.2 * sleepZ;
      var score = Math.round(clamp(100 / (1 + Math.exp(-1.3 * (signal + 0.35))), 1, 99));
      var zone = score >= 67 ? "High" : score >= 34 ? "Medium" : "Low";
      var centre = clamp(5.5 + score * 0.115, 4, 19);

      output("score").textContent = score;
      output("zone").textContent = WORDS[zone][0];
      output("zone").style.color = WORDS[zone][1];
      output("advice").textContent = WORDS[zone][2];
      output("target").textContent = (centre - 1).toFixed(1) + "–" + (centre + 1).toFixed(1);

      if (arc) { arc.style.setProperty("--off", 100 - score); ring.setAttribute("class", "ring p-" + WORDS[zone][3]); }
    };

    demo.addEventListener("input", paint);
    paint();
  }
})();
