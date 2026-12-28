"use strict";
const patternDefaults = () => ({
  shape: 3,
  mask: null,
  points: [],
  projection: 2,
  repeat: 2,
  solid: true,
  paper: "#faf8f2",
  size: 100,
  turn: 0,
  curve: 76,
  light: 80,
  opacity: 100,
  dx: 0,
  dy: 0,
  rect: [0.25, 0.25, 0.5, 0.5],
  outline: [],
});
function pattern() {
  for (let i = state.ops.length - 1; i >= 0; i--) {
    const op = state.ops[i];
    if (op.type === "wrap") return op;
    if (!op.enhance) return null;
  }
}
function patternPanel() {
  const op = pattern(),
    asset = op && studio.assets.get(op.asset);
  const file =
    '<input type="file" id="patternFile" accept="image/png,image/jpeg,image/webp,image/bmp,image/gif,image/avif">';
  if (!asset)
    return section(
      "표면에 입힐 사진",
      file + opts(btn("loadPattern", "사진 선택", "", "primary")),
    );
  return (
    section(
      "표면에 입힐 사진",
      file +
        '<div class="texture"><img id="patternPreview" alt="" src="' +
        asset.thumb +
        '"><span id="patternName" title="' +
        esc(asset.name) +
        '">' +
        esc(asset.name) +
        "</span>" +
        btn("loadPattern", "변경") +
        "</div>" +
        seg(["한 장", "반복 무늬", "전체 덮기"], "repeat", op.repeat) +
        (asset.alpha
          ? '<div class="matte"><label><input type="checkbox" id="patternSolid" ' +
            (op.solid ? "checked" : "") +
            '>투명 영역 채우기</label><input aria-label="바탕색" id="paper" type="color" value="' +
            op.paper +
            '" ' +
            (op.solid ? "" : "disabled") +
            "></div>"
          : ""),
    ) +
    section(
      op.shape === 3 && !op.mask ? "입힐 물체 클릭" : "영역",
      seg(["타원", "사각형", "자유", "AI 선택"], "shape", op.shape) +
        (op.shape === 3
          ? op.mask
            ? seg(
                ["새 선택", "추가", "제외", "무늬 이동"],
                "pick",
                [0, 3, 1, 2][studio.action],
              )
            : ""
          : seg(["영역 조절", "무늬 이동"], "drag", studio.action)),
      op.shape === 3 && !op.mask
        ? ""
        : btn("guide", studio.guide ? "윤곽 숨기기" : "윤곽 보기", "", "flat"),
    ) +
    section(
      "표면",
      seg(["평면", "원통", "둥근 면"], "projection", op.projection) +
        (op.projection ? slider("곡률", "curve", op.curve, 0, 100) : "") +
        slider(
          op.repeat === 2 ? "확대" : "크기",
          "size",
          op.size,
          op.repeat === 2 ? 100 : 5,
          250,
        ) +
        slider("회전", "turn", op.turn, -180, 180) +
        slider("빛과 음영", "light", op.light, 0, 100) +
        slider("불투명도", "opacity", op.opacity, 0, 100),
    ) +
    opts(
      btn("removePattern", "제거", "", "danger"),
      btn("resetPattern", "재설정"),
      btn("finishPattern", "적용", "", "primary"),
    )
  );
}
async function loadPattern(file) {
  if (!editor || tab !== 7 || busy) return;
  const session = studio;
  const token = (session.request = Symbol());
  if (
    file.size > 64000000 ||
    !/\.(png|jpe?g|jfif|webp|gif|bmp|avif)$/i.test(file.name)
  )
    throw Error(
      "64MB 이하의 PNG, JPEG, WebP, GIF, BMP, AVIF 사진을 선택하세요.",
    );
  const im = new Image(),
    url = URL.createObjectURL(file);
  try {
    im.src = url;
    try {
      await im.decode();
    } catch {
      throw Error("표면 사진을 읽을 수 없습니다. 다른 사진을 선택하세요.");
    }
    if (
      !editor ||
      tab !== 7 ||
      studio !== session ||
      busy ||
      token !== session.request
    )
      return;
    if (im.naturalWidth * im.naturalHeight > 8e7)
      throw Error("표면 사진은 8천만 화소 이하로 선택하세요.");
    const k = Math.min(1, 4096 / Math.max(im.naturalWidth, im.naturalHeight));
    const used = Array.from(session.assets.values()).reduce(
      (n, a) => n + (a.img ? a.img.width * a.img.height : 0),
      0,
    );
    if (used + im.naturalWidth * im.naturalHeight * k * k > 80000000)
      throw Error(
        "표면 사진의 메모리 한도에 도달했습니다. 복사본으로 저장한 뒤 다시 편집하세요.",
      );
    const img = drawScaled(im, im.naturalWidth * k, im.naturalHeight * k);
    const id = crypto.randomUUID();
    const thumbScale = 96 / Math.max(img.width, img.height);
    const sample = drawScaled(img, 96, 96);
    const alpha = ctx(sample)
      .getImageData(0, 0, 96, 96)
      .data.some((v, i) => i % 4 === 3 && v < 255);
    session.assets.set(id, {
      alpha,
      img,
      name: file.name,
      thumb: drawScaled(
        img,
        img.width * thumbScale,
        img.height * thumbScale,
      ).toDataURL(),
    });
    const old = pattern();
    if (!old) studio.action = 0;
    studio.guide = true;
    mutate(() => {
      if (old) old.asset = id;
      else state.ops.push({ type: "wrap", asset: id, ...patternDefaults() });
    }, true);
    Effects.toolPage(1);
  } finally {
    URL.revokeObjectURL(url);
    if ($("#patternFile")) $("#patternFile").value = "";
  }
}
function updatePattern(fn) {
  const op = pattern();
  if (op) mutate(() => fn(op), true);
}
function patternAction(n) {
  studio.action = n;
  studio.guide = pattern()?.shape !== 3 || n === 2 || n === 3;
  buildTools();
  drawOverlay();
}
Object.assign(cmds, {
  loadPattern: () => $("#patternFile").click(),
  removePattern: () =>
    updatePattern((op) => state.ops.splice(state.ops.indexOf(op), 1)),
  resetPattern: () => {
    studio.guide = true;
    studio.action = 0;
    updatePattern((op) => Object.assign(op, patternDefaults()));
  },
  guide: () => {
    studio.guide = !studio.guide;
    buildTools();
    drawOverlay();
  },
  finishPattern: () => {
    studio.guide = false;
    switchTab(0);
  },
  pick0: () => patternAction(0),
  pick1: () => patternAction(2),
  pick2: () => patternAction(3),
  pick3: () => patternAction(1),
  drag0: () => patternAction(0),
  drag1: () => patternAction(1),
});
for (let i = 0; i < 4; i++) {
  cmds["shape" + i] = () => {
    studio.guide = true;
    studio.action = 0;
    updatePattern((op) => {
      if (op.shape === i) return;
      if (op.shape === 3 || i === 3) {
        op.mask = null;
        op.points = [];
        op.rect = patternDefaults().rect;
      }
      op.shape = i;
      op.outline = [];
    });
  };
  if (i === 3) break;
  cmds["projection" + i] = () => updatePattern((op) => (op.projection = i));
  cmds["repeat" + i] = () =>
    updatePattern((op) => {
      if (op.repeat !== i) {
        op.repeat = i;
        op.size = [80, 28, 100][i];
        op.solid = i === 2;
        op.dx = op.dy = 0;
      }
    });
}
function patternPath(op, w, h) {
  const [x, y, a, b] = op.rect,
    p = new Path2D();
  if (op.shape === 3) {
    if (op.mask)
      p.addPath(studio.masks.get(op.mask), new DOMMatrix().scale(w, h));
    return p;
  }
  if (op.shape === 2 && op.outline.length > 2) {
    for (const [u, v] of op.outline) p.lineTo((x + u * a) * w, (y + v * b) * h);
    p.closePath();
  } else if (op.shape === 1) p.rect(x * w, y * h, a * w, b * h);
  else
    p.ellipse(
      (x + a / 2) * w,
      (y + b / 2) * h,
      (a * w) / 2,
      (b * h) / 2,
      0,
      0,
      Math.PI * 2,
    );
  return p;
}
function patternOverlay(g, px) {
  const op = pattern();
  if (!op) return;
  if (
    op.shape === 3 &&
    cursor &&
    document.activeElement === surface &&
    surface.matches(":focus-visible")
  ) {
    g.save();
    g.beginPath();
    g.arc(
      cursor[0] * g.canvas.width,
      cursor[1] * g.canvas.height,
      6 * px,
      0,
      2 * Math.PI,
    );
    g.strokeStyle = "#0009";
    g.lineWidth = 3 * px;
    g.stroke();
    g.strokeStyle = "#fff";
    g.lineWidth = px;
    g.stroke();
    g.restore();
  }
  if (!studio.guide || (op.shape === 3 && !op.mask)) return;
  const { width: w, height: h } = g.canvas;
  let [x, y, a, b] = op.rect;
  g.save();
  let p = patternPath(op, w, h);
  if (gesture?.lasso?.length) {
    p = new Path2D();
    for (const [u, v] of gesture.lasso) p.lineTo(u * w, v * h);
  }
  g.lineWidth = px * 2.5;
  g.strokeStyle = "#0007";
  g.stroke(p);
  g.setLineDash([5 * px, 4 * px]);
  g.lineWidth = px * 1.4;
  g.strokeStyle = "#fff";
  g.stroke(p);
  g.setLineDash([]);
  if (op.shape !== 3 && !gesture?.lasso && !studio.action) {
    for (const u of [x, x + a])
      for (const v of [y, y + b]) {
        g.beginPath();
        g.arc(u * w, v * h, 4.4 * px, 0, Math.PI * 2);
        g.fillStyle = "#fff";
        g.fill();
        g.strokeStyle = "#06c";
        g.stroke();
      }
  }
  g.restore();
}
function beginPattern(x, y) {
  const op = pattern();
  if (!op) return;
  if (op.shape === 3 && (studio.action !== 1 || !op.mask))
    return selectObject(op, x, y);
  if (!studio.guide && op.shape !== 3) {
    studio.guide = true;
    buildTools();
  }
  const [l, t, w, h] = op.rect,
    r = surface.getBoundingClientRect();
  const corner = [0, 1, 2, 3].find(
    (i) =>
      Math.abs((l + w * (i % 2) - x) * r.width) < 11 &&
      Math.abs((t + h * (i >> 1) - y) * r.height) < 11,
  );
  gesture = {
    wrap: true,
    x,
    y,
    rect: op.rect.slice(),
    before: snapshot(),
    dx: op.dx,
    dy: op.dy,
    mode: studio.action,
  };
  if (!studio.action) {
    if (corner !== undefined) {
      gesture.anchor = [
        l + w * (1 - (corner % 2)),
        t + h * (1 - (corner >> 1)),
      ];
    } else if (op.shape === 2) gesture.lasso = [[x, y]];
    else if (x < l || x > l + w || y < t || y > t + h) gesture.anchor = [x, y];
  }
  drawOverlay();
}
function movePattern(x, y) {
  const a = gesture,
    op = pattern();
  if (!op || !a?.wrap) return;
  const [l, t, w, h] = a.rect;
  if (a.lasso) {
    const [u, v] = a.lasso.at(-1);
    if (Math.hypot(x - u, y - v) > 0.0015 && a.lasso.length < 4000)
      a.lasso.push([x, y]);
    drawOverlay();
    return;
  }
  if (a.mode) {
    op.dx = clamp(a.dx + (x - a.x) / w, -2, 2);
    op.dy = clamp(a.dy + (y - a.y) / h, -2, 2);
  } else if (a.anchor) {
    const [u, v] = a.anchor;
    if (Math.abs(x - u) > 0.005 && Math.abs(y - v) > 0.005)
      op.rect = [
        Math.min(x, u),
        Math.min(y, v),
        Math.abs(x - u),
        Math.abs(y - v),
      ];
  } else
    op.rect = [
      clamp(l + x - a.x, 0, 1 - w),
      clamp(t + y - a.y, 0, 1 - h),
      w,
      h,
    ];
  queuePreview();
}
function endPattern(a) {
  const op = pattern();
  if (!op) return;
  if (a.lasso?.length >= 3) {
    const xs = a.lasso.map((p) => p[0]),
      ys = a.lasso.map((p) => p[1]);
    const x = Math.min(...xs),
      y = Math.min(...ys),
      w = Math.max(...xs) - x,
      h = Math.max(...ys) - y;
    if (w > 0.005 && h > 0.005) {
      op.rect = [x, y, w, h];
      op.outline = a.lasso.map(([u, v]) => [(u - x) / w, (v - y) / h]);
    }
  } else if (a.lasso?.length === 1) {
    op.rect[0] = clamp(a.x - op.rect[2] / 2, 0, 1 - op.rect[2]);
    op.rect[1] = clamp(a.y - op.rect[3] / 2, 0, 1 - op.rect[3]);
  }
  commit(a.before);
  render();
}

// Inverse-map destination pixels onto the selected plane, cylinder or dome.
// Work in narrow strips so a small decal never allocates a second full photo.
function paintPattern(g, op, stage, under) {
  const asset = studio.assets.get(op.asset);
  if (!asset || !op.opacity || (op.shape === 3 && !op.mask)) return;
  const img = asset.img,
    m = stage.map,
    inv = m.inverse();
  const [u, v, r, s] = op.rect,
    w = r * stage.w,
    h = s * stage.h;
  const ox = u * stage.w,
    oy = v * stage.h;
  const corners = [
    [0, 0],
    [0, h],
    [w, 0],
    [w, h],
  ].map(([x, y]) => m.transformPoint({ x: ox + x, y: oy + y }));
  const xs = corners.map((p) => p.x),
    ys = corners.map((p) => p.y);
  const left = Math.max(0, Math.floor(Math.min(...xs))),
    right = Math.min(under.width, Math.ceil(Math.max(...xs)));
  const top = Math.max(0, Math.floor(Math.min(...ys))),
    bottom = Math.min(under.height, Math.ceil(Math.max(...ys)));
  const bw = right - left;
  if (bw <= 0 || bottom <= top) return;
  const cover = op.repeat === 2,
    rad = (op.turn * Math.PI) / 180,
    cs = Math.cos(rad),
    sn = Math.sin(rad);
  const boxW = Math.abs(w * cs) + Math.abs(h * sn),
    boxH = Math.abs(h * cs) + Math.abs(w * sn);
  // Fit transparent artwork on its matte without cropping off its top or bottom.
  const matte = cover && op.shape === 3 && asset.alpha && op.solid;
  const ratio = img.width / img.height,
    tw =
      ((cover && !matte
        ? Math.max(boxW, boxH * ratio)
        : Math.min(w, h * ratio)) *
        op.size) /
      100,
    th = tw / ratio;
  const target = Math.min(4096, Math.ceil(tw * Math.hypot(m.a, m.b) * 1.25));
  const down = Math.min(1, Math.max(1, target) / img.width);
  const tex =
    down < 0.95 ? drawScaled(img, img.width * down, img.height * down) : img;
  const sw = tex.width,
    sh = tex.height;
  const pixels = ctx(tex).getImageData(0, 0, sw, sh).data;
  const offsetX = op.dx * w * cs + op.dy * h * sn,
    offsetY = op.dy * h * cs - op.dx * w * sn;
  const panX =
    cover && !matte
      ? clamp(offsetX, (boxW - tw) / 2, (tw - boxW) / 2)
      : offsetX;
  const panY =
    cover && !matte
      ? clamp(offsetY, (boxH - th) / 2, (th - boxH) / 2)
      : offsetY;
  const paper = [1, 3, 5].map((i) => parseInt(op.paper.slice(i, i + 2), 16));
  const solid = op.solid && asset.alpha;
  const strength = op.projection ? op.curve * 0.0099 : 0;
  const sphere = op.projection === 2,
    light = op.light / 100;
  const arc = Math.asin(strength) || 1;
  // Sample the broad illumination separately from the old printed pattern.
  const relief = canvas(96, 96),
    rc = ctx(relief);
  if (light) {
    rc.imageSmoothingQuality = "high";
    rc.drawImage(under, left, top, bw, bottom - top, 0, 0, 96, 96);
    const blur = canvas(96, 96),
      bg = ctx(blur);
    bg.filter = "blur(3.5px)";
    bg.drawImage(relief, 0, 0);
    rc.drawImage(blur, 0, 0);
  }
  const stripe = canvas(bw, Math.min(256, bottom - top)),
    out = ctx(stripe);
  g.save();
  g.setTransform(m);
  g.clip(
    patternPath(op, stage.w, stage.h),
    op.shape === 3 ? "evenodd" : "nonzero",
  );
  g.resetTransform();
  g.globalAlpha = op.opacity / 100;
  for (let y0 = top; y0 < bottom; y0 += stripe.height) {
    const rows = Math.min(stripe.height, bottom - y0);
    const base = ctx(under).getImageData(left, y0, bw, rows).data;
    let lit = base;
    if (light) {
      out.clearRect(0, 0, bw, rows);
      out.drawImage(relief, 0, top - y0, bw, bottom - top);
      lit = out.getImageData(0, 0, bw, rows).data;
    }
    const frame = out.createImageData(bw, rows),
      d = frame.data;
    for (let j = 0, i = 0; j < rows; j++) {
      const y = y0 + j + 0.5;
      let a = inv.a * (left + 0.5) + inv.c * y + inv.e - ox,
        b = inv.b * (left + 0.5) + inv.d * y + inv.f - oy;
      for (let col = 0; col < bw; col++, a += inv.a, b += inv.b, i += 4) {
        if (a < 0 || b < 0 || a > w || b > h) continue;
        const nx = (a * 2) / w - 1,
          ny = (b * 2) / h - 1;
        let x1 = nx,
          y1 = ny;
        if (cover && strength) {
          // A bounded projection keeps all four sides inside a single photograph.
          x1 = Math.asin(nx * strength) / arc;
          if (sphere) {
            y1 = Math.asin(ny * strength) / arc;
            x1 += 0.32 * strength * ny * ny * x1 * (1 - x1 * x1);
          }
        } else if (strength) {
          const lat = sphere ? ny * strength : 0;
          const lon = (nx * strength) / Math.sqrt(1 - lat * lat);
          x1 =
            (Math.asin(clamp(lon, -1, 1)) +
              Math.sign(lon) * Math.max(0, Math.abs(lon) - 1)) /
            strength;
          if (sphere) y1 = Math.asin(lat) / strength;
        }
        const dx = x1 * 0.5 * w,
          dy = y1 * 0.5 * h;
        let tx = (dx * cs + dy * sn - panX) / tw + 0.5,
          ty = (dy * cs - dx * sn - panY) / th + 0.5;
        const outside = matte && (tx < 0 || ty < 0 || tx >= 1 || ty >= 1);
        if (cover) {
          tx = clamp(tx, 0, 0.99999999);
          ty = clamp(ty, 0, 0.99999999);
        } else if (op.repeat === 1) {
          tx -= Math.floor(tx);
          ty -= Math.floor(ty);
        } else if (tx < 0 || ty < 0 || tx >= 1 || ty >= 1) continue;
        const idx = (Math.floor(ty * sh) * sw + Math.floor(tx * sw)) * 4;
        if (!solid && !pixels[idx + 3]) continue;
        const mix = outside ? 0 : solid ? pixels[idx + 3] / 255 : 1;
        const luminance =
          0.2126 * lit[i] + 0.7152 * lit[i + 1] + 0.0722 * lit[i + 2];
        const rim = Math.min(1, nx * nx + (sphere ? ny * ny : 0)) * strength;
        const shade =
          1 +
          light * (Math.min(1.01, 0.28 + 0.00305 * luminance) - 1 - 0.31 * rim);
        const highlight = Math.max(
          0,
          1 - ((nx + 0.31) ** 2 * 10 + (ny + 0.42) ** 2 * 3),
        );
        const gloss =
          light *
          (Math.max(0, luminance - 175) * 0.53 +
            64 * strength * highlight ** 3);
        for (let c = 0; c < 3; c++)
          d[i + c] =
            (pixels[idx + c] * mix + paper[c] * (1 - mix)) * shade +
            gloss +
            light * 0.09 * (lit[i + c] - luminance);
        d[i + 3] = solid ? base[i + 3] : (pixels[idx + 3] * base[i + 3]) / 255;
      }
    }
    out.putImageData(frame, 0, 0);
    g.drawImage(stripe, 0, 0, bw, rows, left, y0, bw, rows);
  }
  g.restore();
  stripe.width = 1;
}
