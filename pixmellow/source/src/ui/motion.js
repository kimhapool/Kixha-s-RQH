"use strict";
// Keep motion independent of the image transform used for pan, rotate and zoom.
const Effects = (() => {
  const ease = "cubic-bezier(.19,.82,.23,1)",
    smooth = "cubic-bezier(.25,.72,.23,1)";
  const jobs = new Set(),
    channels = new WeakMap();
  let covering = true,
    lastFrame = -Infinity,
    ghost = null,
    paletteTimer,
    endIntro;
  function tween(node, frames, ms, delay = 0, curve = ease, lane = "move") {
    if (!node || !motion()) return;
    let tracks = channels.get(node);
    if (!tracks) {
      tracks = new Map();
      channels.set(node, tracks);
    }
    tracks.get(lane)?.cancel();
    const a = node.animate(frames, {
      duration: ms,
      easing: curve,
      delay,
      fill: "backwards",
    });
    tracks.set(lane, a);
    jobs.add(a);
    const release = () => {
      jobs.delete(a);
      if (tracks.get(lane) === a) tracks.delete(lane);
    };
    a.finished.then(release, release);
    return a;
  }
  function cleanShot() {
    ghost?.remove();
    ghost = null;
    channels.get(plane)?.get("photo")?.cancel();
  }
  function stop() {
    endIntro?.();
    cleanShot();
    for (let a of jobs) a.cancel();
    document.querySelectorAll(".runner").forEach((n) => {
      n.parentNode.classList.remove("moving");
      n.remove();
    });
  }
  function intro() {
    const cover = $("#splash"),
      signature = cover.firstElementChild,
      logo = signature.querySelector("img"),
      name = signature.querySelector("span");
    let started = false,
      finished = false,
      exiting = false,
      timeout,
      escapeTimer;
    function skip(e) {
      if (
        e.type === "keydown" &&
        ["Control", "Shift", "Alt", "Meta"].includes(e.key)
      )
        return;
      if (e.type === "keydown" && !e.ctrlKey && !e.altKey) {
        e.preventDefault();
        e.stopImmediatePropagation();
      }
      finish();
    }
    function finish() {
      if (finished) return;
      finished = true;
      covering = false;
      clearTimeout(timeout);
      clearTimeout(escapeTimer);
      document.removeEventListener("keydown", skip, true);
      document.removeEventListener("dragenter", skip, true);
      cover.remove();
      body.classList.remove("launching");
      call("present");
    }
    endIntro = finish;
    reduced.addEventListener("change", () => {
      if (!motion()) stop();
    });
    if (!motion()) {
      finish();
      return;
    }
    document.addEventListener("keydown", skip, true);
    document.addEventListener("dragenter", skip, true);
    cover.addEventListener("pointerdown", skip, { once: true });
    escapeTimer = setTimeout(finish, 2600);
    function reveal() {
      if (finished || exiting) return;
      exiting = true;
      if (!motion()) {
        finish();
        return;
      }
      const fade = tween(
        cover,
        [{ opacity: 1 }, { opacity: 0 }],
        360,
        0,
        "ease-out",
      );
      for (const [node, x, y, delay] of [
        [$("nav"), -14, 0, 0],
        [$("#viewer"), 0, -9, 20],
        [$("#info"), 14, 0, 15],
        [$("footer"), 0, 12, 45],
        [stage, 0, 5, 10],
      ]) {
        tween(
          node,
          [
            { translate: x + "px " + y + "px", opacity: 0.25 },
            { translate: "0px 0px", opacity: 1 },
          ],
          360,
          delay,
          ease,
          "launch",
        );
      }
      fade?.finished.then(finish, finish);
    }
    function start() {
      if (started || finished) return;
      started = true;
      if (!motion()) {
        finish();
        return;
      }
      logo.style.opacity = name.style.opacity = "1";
      tween(
        logo,
        [
          {
            opacity: 0,
            transform: "translateY(16px) scale(.79) rotate(-5deg)",
          },
          { opacity: 1, transform: "translateY(0) scale(1) rotate(0deg)" },
        ],
        520,
        0,
        "cubic-bezier(.18,.79,.18,1)",
      );
      tween(
        name,
        [
          { opacity: 0, transform: "translateY(11px)" },
          { opacity: 1, transform: "translateY(0)" },
        ],
        430,
        115,
        smooth,
      );
      const exit = tween(
        signature,
        [
          { opacity: 1, transform: "scale(1)" },
          { opacity: 0, transform: "translateY(-7px) scale(.935)" },
        ],
        255,
        905,
        "cubic-bezier(.4,0,.28,1)",
      );
      exit.finished.then(
        () => {
          signature.style.opacity = 0;
        },
        () => {},
      );
      timeout = setTimeout(reveal, 1045);
    }
    Promise.race([
      Promise.allSettled([
        document.fonts.load("670 34px Pretendard", "Pixmellow"),
        logo.decode(),
      ]),
      new Promise((r) => setTimeout(r, 170)),
    ]).then(() => requestAnimationFrame(start));
  }
  function palette() {
    if (!motion() || covering) return;
    body.classList.add("palette");
    clearTimeout(paletteTimer);
    paletteTimer = setTimeout(() => body.classList.remove("palette"), 235);
  }
  function enter(element, x = 0, y = 5, ms = 195, delay = 0) {
    if (covering || !motion()) return;
    tween(
      element,
      [
        { opacity: 0, translate: x + "px " + y + "px" },
        { opacity: 1, translate: "0px 0px" },
      ],
      ms,
      delay,
      smooth,
      "appear",
    );
  }
  function pulse(node, peak = 1.13) {
    if (covering || !motion()) return;
    tween(
      node,
      [{ scale: 0.88 }, { scale: peak, offset: 0.52 }, { scale: 1 }],
      255,
      0,
      "cubic-bezier(.25,.6,.32,1)",
      "pulse",
    );
  }
  function box(node) {
    if (covering || !motion() || !node) return null;
    let r = node.getBoundingClientRect();
    return r.width ? { x: r.x, y: r.y, w: r.width, h: r.height } : null;
  }
  function selected(parent) {
    return box(
      parent?.querySelector(".runner") ||
        parent?.querySelector(".selected,.active"),
    );
  }
  function move(parent, old) {
    if (!parent || !old || !motion() || covering) return;
    const target = parent.querySelector(".active,.selected");
    if (!target) return;
    const b = box(target);
    if (!b || Math.abs(old.x - b.x) + Math.abs(old.y - b.y) < 1) return;
    const base = parent.getBoundingClientRect(),
      runner = document.createElement("i");
    runner.className = "runner";
    runner.ariaHidden = "true";
    Object.assign(runner.style, {
      left: b.x - base.x + parent.scrollLeft + "px",
      top: b.y - base.y + parent.scrollTop + "px",
      width: b.w + "px",
      height: b.h + "px",
    });
    parent.querySelector(".runner")?.remove();
    parent.classList.add("moving");
    parent.prepend(runner);
    let fx = tween(
      runner,
      [
        {
          transform:
            "translate(" +
            (old.x - b.x) +
            "px," +
            (old.y - b.y) +
            "px) scale(" +
            old.w / b.w +
            "," +
            old.h / b.h +
            ")",
        },
        { transform: "none" },
      ],
      235,
    );
    const done = () => {
      if (runner.parentElement === parent) {
        runner.remove();
        parent.classList.remove("moving");
      }
    };
    fx.finished.then(done, done);
  }
  function filmBefore() {
    if (covering || !motion() || editor || full || !strip.children.length)
      return;
    const r = strip.getBoundingClientRect(),
      data = new Map();
    for (let node of strip.children) {
      const b = node.getBoundingClientRect();
      if (b.right > r.left - 70 && b.left < r.right + 70)
        data.set(node.dataset.key, [b.left, b.width]);
    }
    return data;
  }
  function filmAfter(data) {
    if (!data?.size || !motion()) return;
    let targets = [];
    for (const node of strip.children) {
      const prev = data.get(node.dataset.key);
      if (!prev) continue;
      channels.get(node)?.get("film")?.cancel();
      targets.push([node, prev]);
    }
    const moves = targets.map(([node, [x, w]]) => {
      let b = node.getBoundingClientRect();
      return [node, x - b.left + (w - b.width) / 2, w / b.width];
    });
    for (let [node, dx, s] of moves)
      if (Math.abs(dx) > 0.6 || s !== 1)
        tween(
          node,
          [
            { transform: "translateX(" + dx + "px) scaleX(" + s + ")" },
            { transform: "none" },
          ],
          198,
          0,
          ease,
          "film",
        );
  }
  function photoChange(im, direction) {
    cleanShot();
    const now = performance.now(),
      rapid = now - lastFrame < 115;
    lastFrame = now;
    if (covering || !motion() || editor || im === photo || rapid) return;
    const outgoing = photo,
      hasOld = !plane.hidden && outgoing.naturalWidth;
    const ms = autoPlay ? 445 : hasOld ? 195 : 245;
    const shift = autoPlay ? 0 : direction * 24;
    if (hasOld) {
      const layer = document.createElement("div");
      ghost = layer;
      layer.className = "outgoing";
      layer.setAttribute("aria-hidden", "true");
      Object.assign(layer.style, {
        width: plane.style.width,
        height: plane.style.height,
        transform: getComputedStyle(plane).transform,
      });
      stage.append(layer);
      // The original node is already decoded. Move it only after replacement.
      queueMicrotask(() => {
        if (layer === ghost && photo !== outgoing) layer.append(outgoing);
      });
      const fx = tween(
        layer,
        [
          { opacity: 1, translate: "0px" },
          { opacity: 0, translate: -shift * 0.65 + "px" },
        ],
        ms,
        0,
        smooth,
      );
      const done = () => {
        layer.remove();
        if (layer === ghost) ghost = null;
      };
      fx.finished.then(done, done);
    }
    tween(
      plane,
      [
        { translate: shift + "px 0", opacity: hasOld ? 0.75 : 0 },
        { translate: "0px 0", opacity: 1 },
      ],
      ms,
      0,
      smooth,
      "photo",
    );
    enter($("#title"), 0, 3, 165);
  }
  function toolPage(dir) {
    if (!motion() || covering) return;
    [...tools.children].forEach((node, i) =>
      enter(node, dir * 12, 2, 230, Math.min(i, 4) * 25),
    );
    $$(".filters button").forEach((n, i) =>
      enter(n, 0, 6, 190, Math.floor(i / 2) * 18),
    );
    if ($("#hist"))
      tween(
        $("#hist"),
        [
          { scale: "1 .35", opacity: 0 },
          { scale: "1 1", opacity: 1 },
        ],
        320,
      );
  }
  function settingsSwap(prev, dir) {
    if (!motion() || !prev) return;
    channels.get(dlg)?.get("shape")?.cancel();
    const height = dlg.getBoundingClientRect().height;
    if (Math.abs(prev.h - height) > 1) {
      const style = (h) => ({ height: h + "px", overflow: "hidden" });
      tween(dlg, [style(prev.h), style(height)], 250, 0, smooth, "shape");
    }
    Array.from(dlg.children)
      .slice(2, -1)
      .forEach((n, i) => enter(n, dir * 8, 2, 175, Math.min(i, 5) * 10));
    enter(dlg.querySelector(".credits img"), 0, 5, 255, 55);
  }
  function changePreview() {
    if (!motion() || !editor || !preview.width) return;
    const layer = document.createElement("canvas");
    layer.width = preview.width;
    layer.height = preview.height;
    layer.getContext("2d").drawImage(preview, 0, 0);
    layer.className = "previous";
    layer.style.pointerEvents = "none";
    layer.style.display = "block";
    layer.setAttribute("aria-hidden", "true");
    plane.querySelector(".previous")?.remove();
    plane.insertBefore(layer, surface);
    const fade = tween(
      layer,
      [{ opacity: 1 }, { opacity: 0 }],
      180,
      0,
      "ease-out",
    );
    fade.finished.then(
      () => layer.remove(),
      () => layer.remove(),
    );
  }
  return {
    intro,
    stop,
    enter,
    box,
    selected,
    move,
    filmBefore,
    filmAfter,
    photoChange,
    pulse,
    toolPage,
    settingsSwap,
    palette,
    changePreview,
    cleanShot,
  };
})();
