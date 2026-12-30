/* WuGesture 预览站点交互脚本（demo 预览） */
(function () {
  "use strict";

  var root = document.documentElement;
  var doc = document;

  /* ---------- 主题切换 ---------- */
  var themeToggle = doc.getElementById("themeToggle");
  var mq = window.matchMedia("(prefers-color-scheme: dark)");

  function applyTheme(theme) {
    root.dataset.theme = theme;
  }

  if (themeToggle) {
    themeToggle.addEventListener("click", function () {
      var next = root.dataset.theme === "dark" ? "light" : "dark";
      applyTheme(next);
      try {
        localStorage.setItem("wg-theme", next);
      } catch (e) {}
    });
  }

  if (mq.addEventListener) {
    mq.addEventListener("change", function (e) {
      var saved = null;
      try {
        saved = localStorage.getItem("wg-theme");
      } catch (err) {}
      if (!saved) applyTheme(e.matches ? "dark" : "light");
    });
  }

  /* ---------- 滚动状态：进度条、导航阴影、回到顶部 ---------- */
  var header = doc.getElementById("siteHeader");
  var progress = doc.getElementById("scrollProgress");
  var toTop = doc.getElementById("toTop");
  var ticking = false;

  function onScroll() {
    var y = window.scrollY || doc.documentElement.scrollTop;
    var max = doc.documentElement.scrollHeight - window.innerHeight;
    if (header) header.classList.toggle("is-scrolled", y > 8);
    if (progress) progress.style.transform = "scaleX(" + (max > 0 ? Math.min(1, y / max) : 0) + ")";
    if (toTop) toTop.classList.toggle("is-visible", y > 640);
    ticking = false;
  }

  window.addEventListener(
    "scroll",
    function () {
      if (!ticking) {
        ticking = true;
        window.requestAnimationFrame(onScroll);
      }
    },
    { passive: true }
  );
  onScroll();

  if (toTop) {
    toTop.addEventListener("click", function () {
      window.scrollTo({ top: 0, behavior: "smooth" });
    });
  }

  /* ---------- 导航高亮 ---------- */
  var navLinks = Array.prototype.slice.call(doc.querySelectorAll(".site-nav a[href^='#']"));
  var navSections = navLinks
    .map(function (a) {
      return doc.querySelector(a.getAttribute("href"));
    })
    .filter(Boolean);

  if ("IntersectionObserver" in window && navSections.length) {
    var spy = new IntersectionObserver(
      function (entries) {
        entries.forEach(function (entry) {
          if (!entry.isIntersecting) return;
          var id = "#" + entry.target.id;
          navLinks.forEach(function (a) {
            a.classList.toggle("is-active", a.getAttribute("href") === id);
          });
        });
      },
      { rootMargin: "-40% 0px -55% 0px", threshold: 0 }
    );
    navSections.forEach(function (s) {
      spy.observe(s);
    });
    window.addEventListener(
      "scroll",
      function () {
        if ((window.scrollY || 0) < 120) {
          navLinks.forEach(function (a) {
            a.classList.remove("is-active");
          });
        }
      },
      { passive: true }
    );
  }

  /* ---------- 移动端导航菜单 ---------- */
  var navToggle = doc.getElementById("navToggle");
  var siteNav = doc.getElementById("siteNav");

  function setNav(open) {
    if (!navToggle || !siteNav) return;
    siteNav.classList.toggle("open", open);
    navToggle.setAttribute("aria-expanded", open ? "true" : "false");
    navToggle.setAttribute("aria-label", open ? "关闭导航菜单" : "打开导航菜单");
  }

  if (navToggle && siteNav) {
    navToggle.addEventListener("click", function () {
      setNav(!siteNav.classList.contains("open"));
    });
    siteNav.addEventListener("click", function (e) {
      if (e.target.closest("a")) setNav(false);
    });
    doc.addEventListener("click", function (e) {
      if (!siteNav.classList.contains("open")) return;
      if (e.target.closest("#siteNav") || e.target.closest("#navToggle")) return;
      setNav(false);
    });
    doc.addEventListener("keydown", function (e) {
      if (e.key === "Escape") setNav(false);
    });
  }

  /* ---------- 滚动进入动画 ---------- */
  var reveals = Array.prototype.slice.call(doc.querySelectorAll(".reveal"));
  if (reveals.length) {
    if ("IntersectionObserver" in window) {
      var revealObserver = new IntersectionObserver(
        function (entries, obs) {
          entries.forEach(function (entry) {
            if (entry.isIntersecting) {
              entry.target.classList.add("is-visible");
              obs.unobserve(entry.target);
            }
          });
        },
        { rootMargin: "0px 0px -8% 0px", threshold: 0.08 }
      );
      reveals.forEach(function (el) {
        revealObserver.observe(el);
      });
    } else {
      reveals.forEach(function (el) {
        el.classList.add("is-visible");
      });
    }
  }

  /* ---------- 截图灯箱 ---------- */
  var lightbox = doc.getElementById("lightbox");
  var lbImg = doc.getElementById("lightboxImg");
  var lbTitle = doc.getElementById("lightboxTitle");
  var lbDesc = doc.getElementById("lightboxDesc");
  var lbClose = doc.getElementById("lightboxClose");

  if (lightbox && lbImg && typeof lightbox.showModal === "function") {
    Array.prototype.slice.call(doc.querySelectorAll(".shot-zoom")).forEach(function (btn) {
      btn.addEventListener("click", function () {
        var img = btn.querySelector("img");
        lbImg.src = btn.dataset.full || "";
        lbImg.alt = img ? img.alt : "";
        if (lbTitle) lbTitle.textContent = btn.dataset.title || "";
        if (lbDesc) lbDesc.textContent = btn.dataset.desc || "";
        lightbox.showModal();
      });
    });
    if (lbClose) {
      lbClose.addEventListener("click", function () {
        lightbox.close();
      });
    }
    lightbox.addEventListener("click", function (e) {
      if (e.target === lightbox) lightbox.close();
    });
  }

  /* ---------- 手势试玩 ---------- */
  var stage = doc.getElementById("pgStage");
  var trailSvg = doc.getElementById("pgTrail");
  var trailLine = doc.getElementById("pgTrailLine");
  var trailGlow = doc.getElementById("pgTrailGlow");
  var feedback = doc.getElementById("pgFeedback");
  var dirEl = doc.getElementById("pgDir");
  var actionEl = doc.getElementById("pgAction");
  var picks = Array.prototype.slice.call(doc.querySelectorAll(".pg-pick"));

  if (stage && trailLine && trailGlow && trailSvg && feedback && dirEl && actionEl) {
    // 默认手势规则（与默认配置一致）：键为方向序列，preset 为归一化演示路径。
    var RULES = {
      L: { dirs: ["L"], label: "返回", action: "快捷键 Alt + ←", preset: [[0.76, 0.5], [0.24, 0.5]] },
      R: { dirs: ["R"], label: "前进", action: "快捷键 Alt + →", preset: [[0.24, 0.5], [0.76, 0.5]] },
      U: { dirs: ["U"], label: "复制", action: "快捷键 Ctrl + C", preset: [[0.5, 0.76], [0.5, 0.24]] },
      D: { dirs: ["D"], label: "粘贴", action: "快捷键 Ctrl + V", preset: [[0.5, 0.24], [0.5, 0.76]] },
      "D R": {
        dirs: ["D", "R"],
        label: "关闭窗口",
        action: "窗口操作 · 关闭",
        preset: [[0.3, 0.24], [0.3, 0.66], [0.74, 0.66]]
      },
      DL: { dirs: ["DL"], label: "最小化", action: "窗口操作 · 最小化", preset: [[0.72, 0.26], [0.28, 0.7]] },
      "D L": {
        dirs: ["D", "L"],
        label: "Enter",
        action: "快捷键 Enter",
        preset: [[0.72, 0.24], [0.72, 0.64], [0.28, 0.64]]
      },
      UR: { dirs: ["UR"], label: "最大化", action: "窗口操作 · 最大化", preset: [[0.28, 0.72], [0.72, 0.28]] }
    };
    var ORDER = ["L", "R", "U", "D", "D R", "UR", "DL", "D L"];
    var ARROW = { L: "←", R: "→", U: "↑", D: "↓", UR: "↗", DR: "↘", DL: "↙", UL: "↖" };
    var reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    var state = {
      mode: "idle",
      active: false,
      pointerId: null,
      points: []
    };
    var generation = 0;
    var autoOn = false;
    var autoPos = 0;
    var resumeTimer = 0;
    var resetTimer = 0;
    var lastDraw = { points: [], state: "" };

    function nextFrame() {
      return new Promise(function (resolve) {
        window.requestAnimationFrame(function () {
          resolve();
        });
      });
    }

    function sleep(ms, gen) {
      return new Promise(function (resolve) {
        window.setTimeout(function () {
          resolve(gen === generation);
        }, ms);
      });
    }

    function sleepPlain(ms) {
      return new Promise(function (resolve) {
        window.setTimeout(resolve, ms);
      });
    }

    function stageSize() {
      var r = stage.getBoundingClientRect();
      return { w: r.width || 1, h: r.height || 1 };
    }

    function clamp01(v) {
      return Math.max(0.02, Math.min(0.98, v));
    }

    function distToSegment(p, a, b) {
      var dx = b.x - a.x;
      var dy = b.y - a.y;
      if (dx === 0 && dy === 0) return Math.hypot(p.x - a.x, p.y - a.y);
      var t = ((p.x - a.x) * dx + (p.y - a.y) * dy) / (dx * dx + dy * dy);
      t = Math.max(0, Math.min(1, t));
      return Math.hypot(p.x - (a.x + t * dx), p.y - (a.y + t * dy));
    }

    // Ramer–Douglas–Peucker 简化，过滤抖动、保留拐点。
    function simplify(points, eps) {
      if (points.length <= 2) return points.slice();
      var keep = new Array(points.length);
      keep[0] = true;
      keep[points.length - 1] = true;
      var stack = [[0, points.length - 1]];
      while (stack.length) {
        var seg = stack.pop();
        var s = seg[0];
        var e = seg[1];
        var maxD = 0;
        var idx = -1;
        for (var i = s + 1; i < e; i++) {
          var d = distToSegment(points[i], points[s], points[e]);
          if (d > maxD) {
            maxD = d;
            idx = i;
          }
        }
        if (maxD > eps && idx > 0) {
          keep[idx] = true;
          stack.push([s, idx], [idx, e]);
        }
      }
      return points.filter(function (_, i) {
        return keep[i];
      });
    }

    function directionOf(dx, dy) {
      var deg = (Math.atan2(dy, dx) * 180) / Math.PI; // 0=右, 90=下
      var idx = Math.round(deg / 45);
      if (idx === 4 || idx === -4) return "L";
      return { "-3": "UL", "-2": "U", "-1": "UR", 0: "R", 1: "DR", 2: "D", 3: "DL" }[String(idx)];
    }

    function analyze(points, w, h) {
      if (points.length < 2) return [];
      var px = points.map(function (p) {
        return { x: p[0] * w, y: p[1] * h };
      });
      var minSeg = Math.max(24, Math.min(w, h) * 0.13);
      var simp = simplify(px, Math.max(7, Math.min(w, h) * 0.04));
      var dirs = [];
      for (var i = 1; i < simp.length; i++) {
        var dx = simp[i].x - simp[i - 1].x;
        var dy = simp[i].y - simp[i - 1].y;
        if (Math.hypot(dx, dy) < minSeg) continue;
        var d = directionOf(dx, dy);
        if (!d) continue;
        if (dirs.length === 0 || dirs[dirs.length - 1] !== d) dirs.push(d);
      }
      return dirs;
    }

    function matchDirs(dirs) {
      if (!dirs.length) return null;
      var key = dirs.join(" ");
      return RULES[key] ? { key: key, rule: RULES[key] } : null;
    }

    function dirsText(dirs) {
      if (!dirs.length) return "—";
      return dirs
        .map(function (d) {
          return ARROW[d] || "?";
        })
        .join(" ");
    }

    function setFeedback(kind, dirs, rule, hintText) {
      feedback.dataset.state = kind;
      dirEl.textContent = dirsText(dirs || []);
      if (kind === "matched" && rule) {
        actionEl.textContent = rule.label + " · " + rule.action;
      } else if (kind === "unmatched") {
        actionEl.textContent = "未匹配手势，换个方向再试";
      } else if (hintText) {
        actionEl.textContent = hintText;
      } else {
        actionEl.textContent = "等待手势...";
      }
    }

    function drawTrail(points, kind) {
      lastDraw = { points: points.slice(), state: kind || "" };
      if (!points.length) {
        trailLine.setAttribute("d", "");
        trailGlow.setAttribute("d", "");
        trailSvg.classList.remove("is-matched", "is-unmatched");
        stage.classList.remove("has-trail");
        return;
      }
      var sz = stageSize();
      var d = "";
      for (var i = 0; i < points.length; i++) {
        var x = (points[i][0] * sz.w).toFixed(1);
        var y = (points[i][1] * sz.h).toFixed(1);
        d += (i === 0 ? "M" : "L") + x + " " + y + " ";
      }
      trailLine.setAttribute("d", d);
      trailGlow.setAttribute("d", d);
      stage.classList.add("has-trail");
      trailSvg.classList.toggle("is-matched", kind === "matched");
      trailSvg.classList.toggle("is-unmatched", kind === "unmatched");
    }

    function clearPlaying() {
      picks.forEach(function (b) {
        b.classList.remove("is-playing");
      });
    }

    function stopAuto() {
      autoOn = false;
    }

    function scheduleAutoResume(delay) {
      stopAuto();
      window.clearTimeout(resumeTimer);
      resumeTimer = window.setTimeout(function () {
        if (!state.active && (state.mode === "idle" || state.mode === "result")) {
          state.mode = "idle";
          runAuto();
        }
      }, delay);
    }

    async function playPreset(key) {
      var rule = RULES[key];
      if (!rule) return false;
      var gen = ++generation;
      state.active = false;
      state.mode = "preset";
      picks.forEach(function (b) {
        b.classList.toggle("is-playing", b.dataset.gesture === key);
      });
      drawTrail([], "");
      setFeedback("idle", []);

      var preset = rule.preset;
      var segs = preset.length - 1;
      var per = Math.max(320, 620 / segs);
      var pts = [preset[0]];
      drawTrail(pts, "active");

      for (var s = 1; s <= segs; s++) {
        var t0 = window.performance.now();
        while (true) {
          if (gen !== generation) return false;
          var t = Math.min(1, (window.performance.now() - t0) / per);
          var ease = t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
          var a = preset[s - 1];
          var b = preset[s];
          var cur = [a[0] + (b[0] - a[0]) * ease, a[1] + (b[1] - a[1]) * ease];
          var temp = pts.concat([cur]);
          drawTrail(temp, "active");
          var sz = stageSize();
          var dirs = analyze(temp, sz.w, sz.h);
          setFeedback("active", dirs, null, dirs.length ? "识别中..." : "继续拖动...");
          await nextFrame();
          if (t >= 1) break;
        }
        pts.push(preset[s]);
      }

      var alive = await sleep(140, gen);
      if (!alive) return false;
      state.mode = "result";
      drawTrail(preset, "matched");
      setFeedback("matched", rule.dirs, rule);
      return true;
    }

    async function runAuto() {
      if (autoOn) return;
      autoOn = true;
      while (autoOn) {
        var key = ORDER[autoPos % ORDER.length];
        autoPos++;
        var ok = await playPreset(key);
        if (!ok || !autoOn) break;
        await sleepPlain(1500);
        if (!autoOn) break;
        drawTrail([], "");
        setFeedback("idle", []);
        clearPlaying();
        await sleepPlain(650);
      }
      autoOn = false;
    }

    /* ---- 用户手动绘制 ---- */
    var renderQueued = false;

    function normPoint(e) {
      var r = stage.getBoundingClientRect();
      return [clamp01((e.clientX - r.left) / (r.width || 1)), clamp01((e.clientY - r.top) / (r.height || 1))];
    }

    function queueUserRender() {
      if (renderQueued) return;
      renderQueued = true;
      window.requestAnimationFrame(function () {
        renderQueued = false;
        if (!state.active) return;
        drawTrail(state.points, "active");
        var sz = stageSize();
        var dirs = analyze(state.points, sz.w, sz.h);
        setFeedback("active", dirs, null, dirs.length ? "识别中..." : "继续拖动...");
      });
    }

    function startUser(e) {
      if (e.pointerType === "mouse" && e.button !== 0 && e.button !== 2) return;
      e.preventDefault();
      generation++;
      stopAuto();
      window.clearTimeout(resumeTimer);
      window.clearTimeout(resetTimer);
      state.mode = "user";
      state.active = true;
      state.pointerId = e.pointerId;
      state.points = [];
      clearPlaying();
      drawTrail([], "");
      setFeedback("idle", []);
      if (stage.setPointerCapture) {
        try {
          stage.setPointerCapture(e.pointerId);
        } catch (err) {}
      }
      state.points.push(normPoint(e));
      queueUserRender();
    }

    function moveUser(e) {
      if (!state.active || e.pointerId !== state.pointerId) return;
      var p = normPoint(e);
      var last = state.points[state.points.length - 1];
      if (last && Math.hypot(p[0] - last[0], p[1] - last[1]) < 0.004) return;
      state.points.push(p);
      queueUserRender();
    }

    function endUser(e) {
      if (!state.active || (e && e.pointerId !== state.pointerId)) return;
      state.active = false;
      state.pointerId = null;
      var sz = stageSize();
      var dirs = analyze(state.points, sz.w, sz.h);
      var matched = matchDirs(dirs);
      var gen = generation;

      if (!dirs.length) {
        drawTrail([], "");
        setFeedback("idle", []);
        state.mode = "idle";
        scheduleAutoResume(3200);
        return;
      }

      if (matched) {
        drawTrail(state.points, "matched");
        setFeedback("matched", dirs, matched.rule);
      } else {
        drawTrail(state.points, "unmatched");
        setFeedback("unmatched", dirs, null);
      }
      state.mode = "result";

      window.clearTimeout(resetTimer);
      resetTimer = window.setTimeout(function () {
        if (gen !== generation) return;
        drawTrail([], "");
        setFeedback("idle", []);
        state.mode = "idle";
        scheduleAutoResume(1400);
      }, 2600);
    }

    async function startPresetFromClick(key) {
      stopAuto();
      window.clearTimeout(resetTimer);
      window.clearTimeout(resumeTimer);
      var ok = await playPreset(key);
      if (!ok) return;
      var gen = generation;
      await sleepPlain(1500);
      if (gen !== generation) return;
      drawTrail([], "");
      setFeedback("idle", []);
      clearPlaying();
      state.mode = "idle";
      scheduleAutoResume(1800);
    }

    stage.addEventListener("pointerdown", startUser);
    stage.addEventListener("pointermove", moveUser);
    stage.addEventListener("pointerup", endUser);
    stage.addEventListener("pointercancel", endUser);
    stage.addEventListener("contextmenu", function (e) {
      e.preventDefault();
    });

    picks.forEach(function (btn) {
      btn.addEventListener("click", function () {
        var key = btn.dataset.gesture;
        if (key && RULES[key]) startPresetFromClick(key);
      });
    });

    window.addEventListener("resize", function () {
      if (lastDraw.points.length) drawTrail(lastDraw.points, lastDraw.state);
    });

    setFeedback("idle", []);
    if (!reduceMotion) {
      window.setTimeout(function () {
        if (state.mode === "idle" && !state.active && !autoOn) runAuto();
      }, 500);
    }
  }
})();
