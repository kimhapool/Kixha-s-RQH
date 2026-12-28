"use strict";
let sourceW = 0,
  sourceH = 0,
  outputW = 0,
  outputH = 0,
  original = false,
  tab = 0,
  state,
  historyBack = [],
  historyNext = [],
  baseline = "",
  gesture = null,
  modeTimer,
  previewFrame,
  rangeStart = null,
  crop,
  pen,
  textTool,
  blurTool,
  sizeTool,
  cursor = null;
const tools = $("#tools"),
  preview = $("#preview"),
  surface = $("#gestures");
const tabs = [
  "조정",
  "필터",
  "자르기",
  "그리기",
  "텍스트",
  "모자이크",
  "크기",
  "표면",
  "AI 확대",
];
const seg = (choices, key, value) =>
  '<div class="seg">' +
  choices
    .map((label, i) => btn(key + i, label, "", i === value ? "selected" : ""))
    .join("") +
  "</div>";
$("#editor").innerHTML =
  group(
    btn("undo", "실행 취소 (Ctrl+Z)", "Undo2"),
    btn("redo", "다시 실행 (Ctrl+Shift+Z)", "Redo2"),
  ) +
  '<div id="tabs"></div><div class="right">' +
  btn("original", "원본 보기") +
  btn("cancel", "취소") +
  btn("done", "완료", "", "primary") +
  "</div>";
function mode(on) {
  editor = on;
  call("edit", { on });
  body.classList.add("changing");
  clearTimeout(modeTimer);
  modeTimer = setTimeout(() => body.classList.remove("changing"), 320);
  body.classList.toggle("edit", on);
  plane.classList.toggle("editing", on);
  panels();
  place("mode");
}
function dims() {
  let w = sourceW,
    h = sourceH;
  for (let op of state.ops)
    if (op.w) {
      w = op.w;
      h = op.h;
    }
  return [w, h];
}
function beginEdit() {
  if (!valid || editor || busy) return;
  stopPlayback();
  Effects.cleanShot();
  resetStudio();
  sourceW = photo.naturalWidth;
  sourceH = photo.naturalHeight;
  if (sourceW * sourceH > 80000000 || Math.max(sourceW, sourceH) > 32000) {
    toast("편집 가능한 최대 크기는 8천만 화소, 한 변 32,000px입니다");
    return;
  }
  state = { a: Array(9).fill(0), filter: 0, strength: 100, ops: [] };
  let turn = (rotation / 90) % 4;
  if (turn) state.ops.push(rotateOp(sourceW, sourceH, turn));
  baseline = JSON.stringify(state);
  historyBack = [];
  historyNext = [];
  tab = 0;
  gesture = null;
  cursor = null;
  original = false;
  let unit = clamp(Math.round(Math.max(sourceW, sourceH) / 100), 2, 150);
  pen = { mode: 0, color: "#0066cc", size: unit };
  textTool = {
    text: "",
    font: "Pretendard",
    weight: 600,
    size: unit * 5,
    color: "#ffffff",
    align: "center",
    x: 0.5,
    y: 0.5,
  };
  blurTool = { mode: 0, size: Math.min(600, unit * 8), power: 55 };
  scale = panX = panY = 0;
  [outputW, outputH] = dims();
  buildTools();
  render();
  mode(true);
  Effects.toolPage(1);
  drawOverlay();
}
function rotateOp(w, h, turn) {
  return {
    type: "transform",
    iw: w,
    ih: h,
    bw: turn % 2 ? h : w,
    bh: turn % 2 ? w : h,
    rect: [0, 0, 1, 1],
    angle: turn * 90,
    fx: 1,
    fy: 1,
    fill: 1,
    w: turn % 2 ? h : w,
    h: turn % 2 ? w : h,
  };
}
function syncHistory() {
  el("undo").disabled = !historyBack.length && !(tab == 2 && changedCrop());
  el("redo").disabled = !historyNext.length;
}
function snapshot() {
  return JSON.stringify(state);
}
function commit(old) {
  if (old === snapshot()) return;
  historyBack.push(old);
  if (historyBack.length > 60) historyBack.shift();
  historyNext = [];
  syncHistory();
}
function mutate(fn, refresh = false) {
  let old = snapshot();
  fn();
  commit(old);
  if (refresh) buildTools();
  render();
}
function opAdd(op) {
  mutate(() => state.ops.push(op));
}
function historyMove(back) {
  const a = back ? historyBack : historyNext,
    b = back ? historyNext : historyBack;
  if (tab == 2 && changedCrop() && back) {
    crop = blankCrop();
    buildTools();
    render();
    return;
  }
  if (!a.length) return;
  b.push(snapshot());
  state = JSON.parse(a.pop());
  if (pattern()?.shape === 3 && !pattern().mask) tab = 7;
  gesture = null;
  textTool.text = "";
  initTab();
  buildTools();
  render();
}
function blankCrop() {
  return { rect: [0, 0, 1, 1], angle: 0, fx: 1, fy: 1, ratio: 0 };
}
function initTab() {
  cursor = null;
  gesture = null;
  let [w, h] = dims();
  studio.split = 0;
  studio.guide = true;
  studio.action = 0;
  crop = blankCrop();
  sizeTool = { w, h, locked: true, pct: 100 };
}
function switchTab(n) {
  if (tab === n) return;
  if (!applyPending()) return;
  const direction = Math.sign(n - tab);
  tab = n;
  initTab();
  buildTools();
  render();
  Effects.toolPage(direction);
}
function section(name, items, action = "") {
  return (
    '<section class="block"><h3>' +
    name +
    action +
    "</h3>" +
    items +
    "</section>"
  );
}
function opts(...a) {
  return '<div class="options">' + a.join("") + "</div>";
}
function slider(name, id, value, lo = -100, hi = 100) {
  return (
    '<label class="slider"><span>' +
    name +
    '</span><input type="range" min="' +
    lo +
    '" max="' +
    hi +
    '" value="' +
    value +
    '" data-range="' +
    id +
    '" aria-label="' +
    name +
    '"><output></output></label>'
  );
}
function updateRange(node) {
  let v = +node.value,
    lo = +node.min,
    hi = +node.max,
    mid = lo < 0 ? 0 : lo;
  node.style.setProperty(
    "--from",
    (100 * (Math.min(mid, v) - lo)) / (hi - lo) + "%",
  );
  node.style.setProperty(
    "--to",
    (100 * (Math.max(mid, v) - lo)) / (hi - lo) + "%",
  );
  node.nextElementSibling.textContent = (lo < 0 && v >= 0 ? "+" : "") + v;
}
function colorInput(v) {
  return (
    '<label class="options">색상<input type="color" value="' +
    v +
    '" id="color"></label>'
  );
}
function numberInput(name, id, v, max = 32000) {
  return (
    '<label class="options">' +
    name +
    '<input type="number" min="1" max="' +
    max +
    '" id="' +
    id +
    '" value="' +
    v +
    '"></label>'
  );
}
function buildTools() {
  const oldTab = Effects.selected($("#tabs .seg")),
    oldOption = Effects.selected(tools.querySelector(".seg"));
  const previousName = $("#tabs .selected")?.textContent;
  if (previousName !== tabs[tab]) {
    $("#tabs").innerHTML = seg(tabs, "tab", tab);
    Effects.move($("#tabs .seg"), oldTab);
  }
  syncHistory();
  let html = "";
  if (tab == 0) {
    html = section("", '<canvas id="hist" width="512" height="108"></canvas>');
    for (let [name, start, end] of [
      ["빛", 0, 4],
      ["색상", 4, 7],
      ["디테일", 7, 9],
    ])
      html += section(
        name,
        adjustNames
          .slice(start, end)
          .map((s, i) => slider(s, "a" + (start + i), state.a[i + start]))
          .join(""),
        btn("auto" + start, "자동", "", "flat"),
      );
  }
  if (tab == 1)
    html = section(
      "필터",
      slider("강도", "strength", state.strength, 0) +
        '<div class="filters">' +
        filters
          .map((f, i) =>
            btn(
              "filter" + i,
              f,
              "",
              "flat " + (i == state.filter ? "on" : ""),
              "<canvas></canvas>" + f,
            ),
          )
          .join("") +
        "</div>",
    );
  if (tab == 2)
    html =
      section(
        "비율",
        seg(["자유", "1:1", "4:3", "16:9"], "ratio", crop.ratio) +
          slider("기울기", "angle", crop.angle, -45, 45) +
          opts(
            btn("flipX", "좌우 뒤집기", "FlipHorizontal", "", "좌우"),
            btn("flipY", "상하 뒤집기", "FlipVertical", "", "상하"),
          ) +
          opts(
            btn("leftTurn", "왼쪽 회전", "RotateCcw"),
            btn("rightTurn", "오른쪽 회전", "RotateCw"),
          ),
      ) +
      opts(
        btn("resetCrop", "재설정"),
        btn("applyCrop", "자르기 적용", "", "primary"),
      );
  if (tab == 3)
    html = section(
      "그리기",
      seg(["펜", "형광펜", "지우개"], "pen", pen.mode) +
        colorInput(pen.color) +
        slider("굵기", "penSize", pen.size, 1, 300),
    );
  if (tab == 4)
    html = section(
      "텍스트",
      '<textarea id="text" aria-label="텍스트" rows="3" maxlength="2000">' +
        esc(textTool.text) +
        '</textarea><label class="options">글꼴<select id="font">' +
        fonts
          .map(
            (f) =>
              "<option " +
              (textTool.font == f ? "selected" : "") +
              ">" +
              esc(f) +
              "</option>",
          )
          .join("") +
        "</select></label>" +
        numberInput("크기", "fontSize", textTool.size, 3000) +
        colorInput(textTool.color) +
        seg(
          ["왼쪽", "가운데", "오른쪽"],
          "align",
          ["left", "center", "right"].indexOf(textTool.align),
        ) +
        opts(btn("textAdd", "텍스트 추가", "", "primary")),
    );
  if (tab == 5)
    html = section(
      "모자이크",
      seg(["모자이크", "흐림"], "blur", blurTool.mode) +
        slider("브러시 크기", "blurSize", blurTool.size, 2, 1000) +
        slider("강도", "power", blurTool.power, 1, 100),
    );
  if (tab == 6)
    html = section(
      "크기",
      numberInput("가로 (px)", "width", sizeTool.w) +
        numberInput("세로 (px)", "height", sizeTool.h) +
        '<label class="options">비율 잠금<input id="lock" type="checkbox" ' +
        (sizeTool.locked ? "checked" : "") +
        "></label>" +
        numberInput("퍼센트 (%)", "pct", sizeTool.pct, 3200) +
        opts(
          btn("resetSize", "재설정"),
          btn("applySize", "크기 적용", "", "primary"),
        ),
    );
  if (tab === 7) html = patternPanel();
  if (tab === 8) html = aiPanel();
  const scroll = tools.scrollTop;
  tools.innerHTML = html;
  tools.scrollTop = previousName === tabs[tab] ? scroll : 0;
  if (previousName === tabs[tab])
    Effects.move(tools.querySelector(".seg"), oldOption);
  $$("#tools input[type=range]").forEach(updateRange);
  if (tab == 1) {
    let sample = drawScaled(photo, 240, 160);
    let w = photo.naturalWidth,
      h = photo.naturalHeight,
      k = Math.max(240 / w, 160 / h);
    ctx(sample).drawImage(
      photo,
      (240 - w * k) / 2,
      (160 - h * k) / 2,
      w * k,
      h * k,
    );
    $$(".filters canvas").forEach((node, i) => {
      node.width = 240;
      node.height = 160;
      ctx(node).drawImage(sample, 0, 0);
      adjust(node, state.a, i, 100);
    });
  }
  surface.style.cursor = [
    "default",
    "default",
    "crosshair",
    "crosshair",
    "text",
    "crosshair",
    "default",
    "crosshair",
    "default",
  ][tab];
  if (tab === 7)
    surface.style.cursor = studio.action === 1 ? "move" : "crosshair";
  surface.tabIndex = [2, 3, 4, 5, 7].includes(tab) ? 0 : -1;
  if (tab === 7 && $("#patternFile"))
    $("#patternFile").onchange = (e) => {
      let file = e.target.files[0];
      if (file) loadPattern(file).catch((e) => toast(e.message));
    };
}
function cropOp() {
  let [w, h] = dims(),
    angle = (crop.angle * Math.PI) / 180;
  return {
    type: "transform",
    iw: w,
    ih: h,
    bw: w,
    bh: h,
    angle: crop.angle,
    fx: crop.fx,
    fy: crop.fy,
    fill: Math.cos(angle) + Math.abs(Math.sin(angle)) * Math.max(w / h, h / w),
    rect: [...crop.rect],
    w: Math.max(1, Math.round(crop.rect[2] * w)),
    h: Math.max(1, Math.round(crop.rect[3] * h)),
  };
}
function changedCrop() {
  return JSON.stringify(crop) != JSON.stringify(blankCrop());
}
function applyCrop() {
  if (changedCrop()) {
    let op = cropOp();
    crop = blankCrop();
    opAdd(op);
    buildTools();
  }
}
function addText() {
  if (textTool.text.trim()) {
    let op = { ...textTool, type: "text" };
    textTool.text = "";
    opAdd(op);
    $("#text").value = "";
  }
}
function applySize(explicit = false) {
  const { w, h } = sizeTool;
  if (
    !Number.isInteger(w) ||
    !Number.isInteger(h) ||
    w < 1 ||
    h < 1 ||
    w > 32000 ||
    h > 32000 ||
    w * h > 8e7
  ) {
    toast("한 변 1~32,000px, 8천만 화소 이하로 입력하세요");
    return false;
  }
  if (
    w != dims()[0] ||
    h != dims()[1] ||
    ((explicit || sizeTool.changed) &&
      !state.ops.some((op) => op.type === "resize"))
  )
    opAdd({ type: "resize", w, h });
  sizeTool.changed = false;
  sizeTool.pct = 100;
  buildTools();
  return true;
}
function applyPending() {
  if (
    state.ops.some((op) => op.type === "wrap" && op.shape === 3 && !op.mask)
  ) {
    if (tab !== 7) {
      tab = 7;
      initTab();
      buildTools();
      render();
    }
    toast("사진에서 입힐 물체를 클릭하세요.");
    surface.focus();
    return false;
  }
  if (tab == 2) applyCrop();
  if (tab == 4) addText();
  if (tab == 6) return applySize();
  return true;
}
function adjustAuto(i) {
  Effects.changePreview();
  let { mean, dev, balance, sat } = distribution(photo);
  let val =
    i == 0
      ? [
          (122 - mean) * 0.32,
          (56 - dev) * 0.6,
          -Math.max(0, mean + dev - 162) * 0.45,
          Math.max(0, 65 - mean + dev) * 0.72,
        ]
      : i == 4
        ? [(70 - sat) * 0.35, balance * 0.42, 0]
        : [dev < 42 ? 26 : 14, -8];
  mutate(
    () =>
      state.a.splice(
        i,
        val.length,
        ...val.map((v) => clamp(Math.round(v), -90, 90)),
      ),
    true,
  );
}
function setRatio(i) {
  crop.ratio = i;
  let r = ([0, 1, 4 / 3, 16 / 9][i] * outputH) / outputW;
  let w = r ? Math.min(1, r) : 1,
    h = r ? Math.min(1, 1 / r) : 1;
  crop.rect = [(1 - w) / 2, (1 - h) / 2, w, h];
  buildTools();
  drawOverlay();
}
let settlePreview;
function queuePreview() {
  cancelAnimationFrame(previewFrame);
  clearTimeout(settlePreview);
  previewFrame = requestAnimationFrame(() => render(true));
  settlePreview = setTimeout(() => {
    if (editor) render();
  }, 140);
}
function render(fast = false) {
  if (!fast) clearTimeout(settlePreview);
  cancelAnimationFrame(previewFrame);
  const extra =
    tab == 2
      ? { ...cropOp(), rect: [0, 0, 1, 1], w: dims()[0], h: dims()[1] }
      : null;
  [outputW, outputH] = dims();
  let c = renderImage(
    fast
      ? 900
      : Math.min(
          3072,
          Math.max(
            1120,
            Math.max(innerWidth - 288, innerHeight - 52) * devicePixelRatio,
          ),
        ),
    extra,
  );
  studio.comparison = null;
  preview.width = c.width;
  preview.height = c.height;
  ctx(preview).drawImage(c, 0, 0);
  surface.width = c.width;
  surface.height = c.height;
  histogram(c);
  drawOverlay();
  if (editor) place();
}
function drawOverlay() {
  if (!editor) return;
  let g = ctx(surface),
    w = surface.width,
    h = surface.height,
    k = w / outputW;
  const map = new DOMMatrix().scaleSelf(k, h / outputH);
  g.clearRect(0, 0, w, h);
  let px = w / Math.max(1, surface.getBoundingClientRect().width);
  if (tab === 7) return patternOverlay(g, px);
  if (tab === 8) return aiOverlay(g, px);
  if (tab == 2) {
    syncHistory();
    let [x, y, a, b] = crop.rect;
    x *= w;
    y *= h;
    a *= w;
    b *= h;
    g.fillStyle = "#0007";
    g.fillRect(0, 0, w, h);
    g.clearRect(x, y, a, b);
    g.lineWidth = px;
    g.strokeStyle = "#ffffffcd";
    g.strokeRect(x, y, a, b);
    g.beginPath();
    for (let i = 1; i <= 2; i++) {
      g.moveTo(x + (a * i) / 3, y);
      g.lineTo(x + (a * i) / 3, y + b);
      g.moveTo(x, y + (b * i) / 3);
      g.lineTo(x + a, y + (b * i) / 3);
    }
    g.stroke();
    g.strokeStyle = "#fff";
    g.lineWidth = 3 * px;
    g.beginPath();
    for (let u of [0, 1])
      for (let v of [0, 1]) {
        let i = x + u * a,
          j = y + v * b;
        g.moveTo(i + (1 - 2 * u) * 13 * px, j);
        g.lineTo(i, j);
        g.lineTo(i, j + (1 - 2 * v) * 13 * px);
      }
    g.stroke();
  }
  if (tab == 4 && textTool.text)
    paint(g, { ...textTool, type: "text" }, map, preview, outputW, outputH);
  if (gesture?.points) {
    if (gesture.type == "pen" && gesture.mode == 2) {
      let overlay = renderImage(Math.max(w, h), gesture);
      g.drawImage(overlay, 0, 0, w, h);
    } else paint(g, gesture, map, preview, outputW, outputH);
  }
  if (cursor && [3, 5].includes(tab)) {
    g.beginPath();
    g.arc(
      cursor[0] * w,
      cursor[1] * h,
      ((tab == 3 ? pen : blurTool).size * k) / 2,
      0,
      Math.PI * 2,
    );
    g.strokeStyle = "#0009";
    g.lineWidth = px * 2.5;
    g.stroke();
    g.strokeStyle = "white";
    g.lineWidth = px;
    g.stroke();
  }
}
function xy(e) {
  let r = surface.getBoundingClientRect();
  return [
    clamp((e.clientX - r.left) / r.width, 0, 1),
    clamp((e.clientY - r.top) / r.height, 0, 1),
  ];
}
function startAt([x, y]) {
  if (tab === 7) return beginPattern(x, y);
  if (tab == 2) {
    let [a, b, w, h] = crop.rect,
      rect = surface.getBoundingClientRect();
    let ix = Math.abs(x - a) < 0.045 ? 0 : Math.abs(x - a - w) < 0.045 ? 1 : -1,
      iy = Math.abs(y - b) < 0.055 ? 0 : Math.abs(y - b - h) < 0.055 ? 1 : -1;
    let move =
      x > a &&
      x < a + w &&
      y > b &&
      y < b + h &&
      ix < 0 &&
      iy < 0 &&
      (w < 0.999 || h < 0.999);
    gesture = {
      move,
      x,
      y,
      rect: [a, b, w, h],
      ax: ix < 0 ? x : a + (1 - ix) * w,
      ay: iy < 0 ? y : b + (1 - iy) * h,
    };
  } else if (tab == 4) {
    gesture = { type: "text" };
    textTool.x = x;
    textTool.y = y;
  } else if (tab == 3 || tab == 5) {
    gesture = {
      ...(tab == 3 ? pen : blurTool),
      type: tab == 3 ? "pen" : "mosaic",
      points: [[x, y]],
    };
  }
  drawOverlay();
}
function moveAt([x, y]) {
  cursor = [x, y];
  if (tab === 7) {
    if (
      !gesture &&
      document.activeElement === surface &&
      surface.matches(":focus-visible")
    )
      drawOverlay();
    return movePattern(x, y);
  }
  if (gesture) {
    if (tab == 2) {
      let {
        rect: [a, b, w, h],
        ax,
        ay,
        move,
      } = gesture;
      if (move)
        crop.rect = [
          clamp(a + x - gesture.x, 0, 1 - w),
          clamp(b + y - gesture.y, 0, 1 - h),
          w,
          h,
        ];
      else {
        let r = ([0, 1, 4 / 3, 16 / 9][crop.ratio] * outputH) / outputW;
        let dw = Math.abs(x - ax),
          dh = Math.abs(y - ay);
        if (r) {
          dw = Math.min(dw, dh * r);
          dh = dw / r;
        }
        if (dw > 0.01 && dh > 0.01)
          crop.rect = [ax - (x < ax ? dw : 0), ay - (y < ay ? dh : 0), dw, dh];
      }
    } else if (tab == 4) {
      textTool.x = x;
      textTool.y = y;
    } else if (gesture.points) gesture.points.push([x, y]);
  }
  drawOverlay();
}
function finishGesture() {
  let op = gesture;
  gesture = null;
  if (op?.wrap) return endPattern(op);
  if (op?.points) opAdd(op);
  drawOverlay();
}
surface.onpointerdown = (e) => {
  if (e.button || original || busy) return;
  surface.setPointerCapture(e.pointerId);
  startAt(xy(e));
};
surface.onpointermove = (e) => {
  if ([2, 3, 4, 5, 7].includes(tab)) moveAt(xy(e));
};
surface.onlostpointercapture = finishGesture;
surface.onpointerleave = () => {
  if (!gesture) {
    cursor = null;
    drawOverlay();
  }
};
function editKey(e) {
  if (document.activeElement !== surface) return false;
  let k = e.key,
    step = e.shiftKey ? 0.05 : 0.005,
    [x, y] = cursor || [0.5, 0.5];
  if (k == "Enter" || k == " ") {
    if (gesture) finishGesture();
    else startAt([x, y]);
    return true;
  }
  if (!k.startsWith("Arrow")) return false;
  moveAt([
    clamp(x + step * ((k == "ArrowRight") - (k == "ArrowLeft")), 0, 1),
    clamp(y + step * ((k == "ArrowDown") - (k == "ArrowUp")), 0, 1),
  ]);
  return true;
}
tools.oninput = (e) => {
  let t = e.target,
    id = t.dataset.range,
    v = +t.value;
  if (tab === 7 && t.id === "patternSolid")
    return updatePattern((op) => (op.solid = t.checked));
  if (tab === 7 && t.id === "paper") {
    rangeStart ??= snapshot();
    pattern().paper = t.value;
    queuePreview();
    return;
  }
  if (id) {
    updateRange(t);
    if (tab === 7 || tab === 8) return studioInput(t, id, v);
    if (/^a\d$/.test(id) || id == "strength") {
      rangeStart ??= snapshot();
      if (id == "strength") state.strength = v;
      else state.a[+id.slice(1)] = v;
      queuePreview();
    } else if (id == "angle") {
      crop.angle = v;
      queuePreview();
    } else if (id == "penSize") pen.size = v;
    else if (id == "blurSize") blurTool.size = v;
    else if (id == "power") blurTool.power = v;
  } else if (t.id == "color") {
    (tab == 4 ? textTool : pen).color = t.value;
    drawOverlay();
  } else if (tab == 4) {
    if (t.id == "text") textTool.text = t.value;
    if (t.id == "font") textTool.font = t.value;
    if (t.id == "fontSize") textTool.size = clamp(v, 1, 3000);
    drawOverlay();
  } else if (tab == 6) {
    let [w, h] = dims();
    if (t.id == "lock") {
      sizeTool.locked = t.checked;
      if (!t.checked) return;
      v = sizeTool.w;
    }
    if (t.id !== "lock") sizeTool.changed = true;
    if (t.id == "pct") {
      sizeTool.w = Math.round((w * v) / 100);
      sizeTool.h = Math.round((h * v) / 100);
      sizeTool.pct = v;
    } else if (t.id == "height") {
      sizeTool.h = v;
      if (sizeTool.locked) sizeTool.w = Math.round((v * w) / h);
      sizeTool.pct = Math.round((v / h) * 100);
    } else {
      sizeTool.w = v;
      if (sizeTool.locked) sizeTool.h = Math.round((v * h) / w);
      sizeTool.pct = Math.round((v / w) * 100);
    }
    for (let [id, k] of [
      ["width", "w"],
      ["height", "h"],
      ["pct", "pct"],
    ])
      if (id != t.id) $("#" + id).value = sizeTool[k];
  }
};
tools.onchange = () => {
  if (rangeStart != null) {
    commit(rangeStart);
    rangeStart = null;
  }
};
tools.ondblclick = (e) => {
  let n = e.target;
  if (n.type == "range") {
    if (tab === 7 || tab === 8) return resetStudioRange(n);
    n.value = n.dataset.range == "strength" ? 100 : Math.max(0, +n.min);
    n.dispatchEvent(new Event("input", { bubbles: true }));
    n.dispatchEvent(new Event("change", { bubbles: true }));
  }
};
function compare(on) {
  original = on;
  plane.classList.toggle("original", on);
  el("original").classList.toggle("on", on);
  place();
}
el("original").onpointerdown = (e) => {
  if (e.button) return;
  el("original").setPointerCapture(e.pointerId);
  compare(true);
};
el("original").onlostpointercapture = () => compare(false);
function leave() {
  compare(false);
  clearTimeout(settlePreview);
  cancelAnimationFrame(previewFrame);
  cursor = gesture = null;
  rangeStart = null;
  plane.querySelector(".previous")?.remove();
  resetStudio();
  mode(false);
  preview.width = surface.width = 1;
}
function cancelEdit(exit = false) {
  if (busy) return;
  let discard = () => {
    dismiss();
    leave();
    if (exit) call("close");
  };
  if (
    snapshot() == baseline &&
    !(tab == 2 && changedCrop()) &&
    !(tab == 4 && textTool.text) &&
    !(tab == 6 && (sizeTool.w != dims()[0] || sizeTool.h != dims()[1]))
  )
    return discard();
  cmds.discard = discard;
  modal(
    "변경 사항을 버릴까요?",
    "",
    btn("dismiss", "계속 편집") +
      btn("discard", "변경 사항 버리기", "", "danger"),
  );
}
const qualityEdge = 3840;
function saveSizes() {
  const [w, h] = dims(),
    edge = Math.max(w, h);
  const fixed = state.ops.some((op) => op.type === "resize");
  const annotated = state.ops.some(
    (op) =>
      op.type === "wrap" ||
      op.type === "text" ||
      op.type === "mosaic" ||
      (op.type === "pen" && op.mode !== 2),
  );
  const high = !fixed && edge < qualityEdge ? qualityEdge : edge;
  return { edge, high, preferred: annotated ? high : edge };
}
function sizeLabel(edge) {
  const [w, h] = dims(),
    k = edge / Math.max(w, h);
  return (
    [w, h]
      .map((n) => Math.max(1, Math.round(n * k)).toLocaleString("ko-KR"))
      .join(" × ") + " px"
  );
}
function resolutionChoice() {
  const { edge, high, preferred } = saveSizes();
  if (edge === high)
    return (
      '<div class="row"><span>저장 크기</span><span>' +
      sizeLabel(edge) +
      "</span></div>"
    );
  const option = (n, name) =>
    '<option value="' +
    n +
    '" ' +
    (n === preferred ? "selected" : "") +
    ">" +
    name +
    " · " +
    sizeLabel(n) +
    "</option>";
  return (
    '<label class="row">저장 크기<select id="saveEdge">' +
    option(high, "고화질") +
    option(edge, "편집 크기") +
    "</select></label>"
  );
}
async function save(copy) {
  if (busy || !editor || !applyPending()) return;
  const { edge, high, preferred } = saveSizes();
  const chosen = dlg.open ? Number($("#saveEdge")?.value) : null;
  const target = chosen === edge || chosen === high ? chosen : preferred;
  dismiss();
  busy = true;
  body.inert = true;
  toast("저장 중…");
  try {
    await document.fonts.ready;
    await new Promise((r) => setTimeout(r, 40));
    let out = renderImage(target, null, true);
    const bytes = await new Promise((ok, bad) =>
      out.toBlob((b) => {
        if (!b) {
          bad(Error("이미지 변환 실패"));
          return;
        }
        let r = new FileReader();
        r.onload = () => ok(r.result.split(",")[1]);
        r.onerror = () => bad(r.error);
        r.readAsDataURL(b);
      }, "image/png"),
    );
    out.width = 1;
    let id = await ask("save", { key, stamp: cur.stamp, copy, bytes });
    if (id) {
      rotation = 0;
      leave();
      toast(copy ? "복사본을 저장했습니다" : "저장했습니다");
    } else $("#toast").className = "";
  } finally {
    body.inert = false;
    busy = false;
  }
}
function done() {
  if (!applyPending()) return;
  let can = /\.(png|jpe?g|jfif|webp|bmp|tiff?)$/i.test(cur.name);
  modal(
    "편집한 사진 저장",
    resolutionChoice(),
    btn("dismiss", "취소") +
      btn("saveCopy", "복사본으로 저장", "", can ? "" : "primary") +
      (can ? btn("save", "저장", "", "primary") : ""),
  );
}
Object.assign(cmds, {
  undo: () => historyMove(true),
  redo: () => historyMove(false),
  cancel: () => cancelEdit(),
  done,
  save: () => save(false),
  saveCopy: () => save(true),
  resetCrop: () => {
    crop = blankCrop();
    buildTools();
    render();
  },
  applyCrop,
  flipX: () => {
    crop.fx *= -1;
    render();
  },
  flipY: () => {
    crop.fy *= -1;
    render();
  },
  leftTurn: () => {
    applyCrop();
    opAdd(rotateOp(...dims(), 3));
  },
  rightTurn: () => {
    applyCrop();
    opAdd(rotateOp(...dims(), 1));
  },
  textAdd: addText,
  resetSize: () => {
    initTab();
    buildTools();
  },
  applySize: () => applySize(true),
});
el("original").onkeydown = (e) => {
  if (e.key == "Enter" || e.key == " ") {
    e.preventDefault();
    compare(true);
  }
};
el("original").onkeyup = () => compare(false);
tabs.forEach((_, i) => (cmds["tab" + i] = () => switchTab(i)));
filters.forEach(
  (_, i) =>
    (cmds["filter" + i] = () => {
      if (state.filter === i) return;
      Effects.changePreview();
      mutate(() => (state.filter = i));
      $$(".filters button").forEach((n, j) =>
        n.classList.toggle("on", j === i),
      );
      Effects.pulse(el("filter" + i).querySelector("canvas"), 1.015);
    }),
);
for (let i of [0, 4, 7]) cmds["auto" + i] = () => adjustAuto(i);
for (let i = 0; i < 4; i++) {
  cmds["ratio" + i] = () => setRatio(i);
  cmds["pen" + i] = () => {
    pen.mode = i;
    if (i == 1 && pen.color == "#0066cc") pen.color = "#ffda00";
    buildTools();
  };
  cmds["blur" + i] = () => {
    blurTool.mode = i;
    buildTools();
  };
  cmds["align" + i] = () => {
    textTool.align = ["left", "center", "right"][i];
    buildTools();
    drawOverlay();
  };
}
