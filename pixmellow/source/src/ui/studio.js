"use strict";
let studio;
function resetStudio() {
  studio = {
    assets: new Map(),
    masks: new Map(),
    split: 0,
    factor: 2,
    action: 0,
    guide: true,
    comparison: null,
  };
}
resetStudio();
function aiPanel() {
  const [w, h] = dims(),
    f = studio.factor;
  if (state.ai)
    return (
      section(
        "AI 확대",
        '<div class="row"><span>적용 배율</span><b>' +
          state.ai +
          '배</b></div><div class="row"><span>편집 크기</span>' +
          sizeLabel(Math.max(w, h)) +
          "</div>",
      ) +
      section(
        "비교",
        slider("원본 비율", "split", studio.split, 0, 100) +
          opts(btn("splitHalf", "반반 보기"), btn("splitNone", "결과 보기")),
      )
    );
  const tooLarge =
    Math.max(sourceW, sourceH) * f > 32000 ||
    sourceW * sourceH * f * f > 40000000 ||
    w * h * f * f > 80000000 ||
    Math.max(w, h) * f > 32000;
  return section(
    "AI 확대",
    seg(["2배", "4배"], "factor", f === 2 ? 0 : 1) +
      '<div class="row"><span>현재 크기</span>' +
      sizeLabel(Math.max(w, h)) +
      '</div><div class="row"><span>확대 결과</span><b>' +
      sizeLabel(Math.max(w, h) * f) +
      "</b></div>" +
      (tooLarge
        ? '<p role="alert">원본 확대 한도는 4천만 화소, 한 변 32,000px입니다.</p>'
        : opts(btn("enhance", "AI로 확대", "", "primary"))),
  );
}
function aiProgress(value) {
  const p = $("#aiBar");
  if (!p) return;
  p.value = value;
  $("#aiValue").textContent = value + "%";
}
async function enhance() {
  if (!editor || busy || state.ai || tab !== 8 || !el("enhance")) return;
  const f = studio.factor,
    [w, h] = dims(),
    nw = w * f,
    nh = h * f;
  let cancelled = false,
    complete = false;
  busy = true;
  studio.running = true;
  modal(
    "AI 확대",
    '<div class="row"><span>' +
      sizeLabel(Math.max(nw, nh)) +
      '</span><b id="aiValue">0%</b></div><progress id="aiBar" value="0" max="100"></progress>',
    btn("aiCancel", "취소"),
    () => {
      if (!complete) cmds.aiCancel();
    },
  );
  cmds.aiCancel = () => {
    if (cancelled) return;
    cancelled = true;
    call("aiCancel");
    if (el("aiCancel")) {
      el("aiCancel").disabled = true;
      el("aiCancel").textContent = "취소 중…";
    }
  };
  try {
    if (!studio.assets.has(f)) {
      const url = await ask("ai", { key, stamp: cur.stamp, factor: f });
      if (!url || cancelled) return;
      const im = new Image();
      im.src = url;
      await im.decode();
      if (im.naturalWidth !== sourceW * f || im.naturalHeight !== sourceH * f)
        throw Error("사진이 변경되었습니다. 다시 열어 주세요.");
      if (cancelled) return;
      studio.assets.set(f, im);
    }
    studio.split = 0;
    mutate(() => {
      state.ai = f;
      state.ops.push({ type: "resize", w: nw, h: nh, enhance: true });
    }, true);
    aiProgress(100);
    Effects.enter(preview, 0, 0, 275);
  } finally {
    studio.running = false;
    complete = true;
    if (dlg.open) dismiss();
    busy = false;
    if (cancelled) toast("확대를 취소했습니다");
  }
}
function aiOverlay(g, px) {
  if (!state.ai || !studio.split) return;
  const w = surface.width,
    h = surface.height,
    x = (w * studio.split) / 100;
  if (!studio.comparison) {
    const ai = state.ai;
    try {
      state.ai = 0;
      studio.comparison = renderImage(Math.max(w, h));
    } finally {
      state.ai = ai;
    }
  }
  g.save();
  g.beginPath();
  g.rect(0, 0, x, h);
  g.clip();
  g.drawImage(studio.comparison, 0, 0, w, h);
  g.restore();
  if (x < w) {
    g.fillStyle = "#0006";
    g.fillRect(x - px * 2, 0, px * 4, h);
    g.fillStyle = "white";
    g.fillRect(x - px, 0, px * 2, h);
  }
}
function setSplit(v) {
  studio.split = v;
  const n = $('[data-range="split"]');
  n.value = v;
  updateRange(n);
  drawOverlay();
}
Object.assign(cmds, {
  enhance,
  factor0: () => {
    studio.factor = 2;
    buildTools();
  },
  factor1: () => {
    studio.factor = 4;
    buildTools();
  },
  splitHalf: () => setSplit(50),
  splitNone: () => setSplit(0),
});
function studioInput(node, id, v) {
  if (id === "split") return setSplit(v);
  const op = pattern();
  if (!op) return;
  rangeStart ??= snapshot();
  op[id] = v;
  queuePreview();
}
function resetStudioRange(n) {
  const id = n.dataset.range;
  n.value =
    id === "split"
      ? 0
      : id === "size"
        ? [80, 28, 100][pattern().repeat]
        : patternDefaults()[id];
  n.dispatchEvent(new Event("input", { bubbles: true }));
  n.dispatchEvent(new Event("change", { bubbles: true }));
}
