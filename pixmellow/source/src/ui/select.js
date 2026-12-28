"use strict";

// Trace the zero level of the AI logits once, keeping holes as separate loops.
// Edge IDs are shared by adjacent cells, so contours survive scaling and rotation.
function objectPath(field, w, h) {
  const raw = atob(field),
    stride = w + 2;
  if (raw.length !== w * h) throw Error("선택 정보를 읽지 못했습니다.");
  const grid = new Uint8Array(stride * (h + 2));
  for (let y = 0, k = 0; y < h; y++)
    for (let x = 0; x < w; x++)
      grid[(y + 1) * stride + x + 1] = raw.charCodeAt(k++);
  const links = new Map();
  function connect(a, b) {
    if (!links.has(a)) links.set(a, []);
    if (!links.has(b)) links.set(b, []);
    links.get(a).push(b);
    links.get(b).push(a);
  }
  for (let y = 0; y <= h; y++)
    for (let x = 0; x <= w; x++) {
      const i = y * stride + x,
        a = grid[i] >= 128,
        b = grid[i + 1] >= 128,
        c = grid[i + 1 + stride] >= 128,
        d = grid[i + stride] >= 128;
      if (a === b && b === c && c === d) continue;
      const top = 2 * i,
        left = top + 1,
        right = top + 3,
        bottom = top + 2 * stride;
      if (a === c && b === d) {
        connect(top, a ? left : right);
        connect(bottom, a ? right : left);
      } else {
        const edges = [];
        if (a !== b) edges.push(top);
        if (b !== c) edges.push(right);
        if (c !== d) edges.push(bottom);
        if (d !== a) edges.push(left);
        connect(edges[0], edges[1]);
      }
    }
  const path = new Path2D();
  let x0 = 1,
    y0 = 1,
    x1 = 0,
    y1 = 0;
  for (const first of links.keys()) {
    let edge = first;
    const loop = [];
    do {
      const i = edge >> 1,
        vertical = edge & 1,
        t = (127.5 - grid[i]) / (grid[i + (vertical ? stride : 1)] - grid[i]);
      const x = clamp(((i % stride) - 0.5 + (vertical ? 0 : t)) / w, 0, 1),
        y = clamp(
          (Math.floor(i / stride) - 0.5 + (vertical ? t : 0)) / h,
          0,
          1,
        );
      loop.push([x, y]);
      const [a, b] = links.get(edge);
      links.delete(edge);
      edge = links.has(a) ? a : b;
    } while (links.has(edge));
    if (loop.length < 8) continue;
    path.moveTo(...loop[0]);
    for (const [x, y] of loop) {
      path.lineTo(x, y);
      x0 = Math.min(x0, x);
      x1 = Math.max(x1, x);
      y0 = Math.min(y0, y);
      y1 = Math.max(y1, y);
    }
    path.closePath();
  }
  if (x1 <= x0 || y1 <= y0) throw Error("물체 안쪽을 다시 클릭하세요.");
  return { path, rect: [x0, y0, x1 - x0, y1 - y0] };
}

async function selectObject(op, x, y) {
  if (busy || !editor || tab !== 7) return;
  const refine = op.mask && [2, 3].includes(studio.action);
  const points = refine ? op.points.slice() : [];
  if (points.length >= 6)
    return toast(
      "한 번에 6곳까지 지정할 수 있습니다. 실행 취소하거나 새로 선택하세요.",
    );
  points.push([x, y, studio.action === 3 && refine ? 0 : 1]);
  const status = document.createElement("div");
  status.id = "selecting";
  status.innerHTML =
    '<span role="status">AI 물체 선택 중…</span>' +
    btn("stopSelection", "취소", "", "flat");
  let cancelled = false;
  cmds.stopSelection = () => {
    if (cancelled) return;
    cancelled = true;
    call("aiCancel");
    status.querySelector("button").disabled = true;
    status.querySelector("span").textContent = "취소 중…";
  };
  const escape = (e) => {
    if (e.key === "Escape") {
      e.preventDefault();
      cmds.stopSelection();
    }
  };
  document.addEventListener("keydown", escape);
  busy = true;
  $("#chrome").inert = true;
  const delay = setTimeout(() => $("#stage").append(status), 200);
  try {
    const base = renderImage(1024, null, false, op);
    const w = base.width,
      h = base.height;
    const data = ctx(base).getImageData(0, 0, w, h).data;
    base.width = 1;
    let str = "";
    for (let i = 0; i < data.length; i += 32768)
      str += String.fromCharCode(...data.subarray(i, i + 32768));
    const result = await ask("selectObject", {
      w,
      h,
      pixels: btoa(str),
      points,
    });
    if (!result || cancelled || pattern() !== op) return;
    const { path, rect } = objectPath(result.field, w, h);
    const id = crypto.randomUUID();
    studio.masks.set(id, path);
    Effects.changePreview();
    studio.guide = false;
    mutate(() => {
      Object.assign(op, { rect, mask: id, points });
      if (!refine) op.dx = op.dy = 0;
    }, true);
    // Retain only paths that can still be reached by undo or redo.
    const used = [...historyBack, ...historyNext, snapshot()].join("");
    for (const key of studio.masks.keys())
      if (!used.includes(key)) studio.masks.delete(key);
  } catch (e) {
    if (!cancelled) toast(e.message);
  } finally {
    clearTimeout(delay);
    status.remove();
    document.removeEventListener("keydown", escape);
    $("#chrome").inert = false;
    busy = false;
    if (cancelled) toast("물체 선택을 취소했습니다");
  }
}
