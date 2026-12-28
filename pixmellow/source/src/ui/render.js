"use strict";
const filters = [
  "원본",
  "선명하게",
  "따뜻하게",
  "시원하게",
  "필름",
  "빛바랜",
  "흑백",
  "누아르",
  "세피아",
  "새벽",
];
const adjustNames = [
  "노출",
  "대비",
  "하이라이트",
  "그림자",
  "채도",
  "색온도",
  "색조",
  "선명도",
  "노이즈",
];
const canvas = (w, h) => {
  let c = document.createElement("canvas");
  c.width = Math.max(1, Math.round(w));
  c.height = Math.max(1, Math.round(h));
  return c;
};
function ctx(c) {
  return c.getContext("2d", { willReadFrequently: true });
}
function drawScaled(img, w, h) {
  let c = canvas(w, h),
    g = ctx(c);
  g.imageSmoothingQuality = "high";
  g.drawImage(img, 0, 0, c.width, c.height);
  return c;
}
function adjust(c, a, index, strength) {
  if (!a.some(Boolean) && (!index || !strength)) return;
  let g = ctx(c),
    w = c.width,
    h = c.height,
    p = g.getImageData(0, 0, w, h),
    d = p.data;
  let [exp, contrast, hi, shadow, saturation, temp, tint, sharp, noise] = a,
    blur;
  if (sharp || noise < 0) {
    let b = canvas(w, h),
      bc = ctx(b);
    bc.filter = "blur(1.2px)";
    bc.drawImage(c, 0, 0);
    blur = bc.getImageData(0, 0, w, h).data;
  }
  let gain = 2 ** (exp / 55),
    con = 2 ** (contrast / 80),
    sat = 1 + saturation / 100,
    amount = strength / 100,
    detail = sharp / 62 + Math.min(noise, 0) / 100;
  for (let j = 0; j < d.length; j += 4) {
    let l = (d[j] * 0.2126 + d[j + 1] * 0.7152 + d[j + 2] * 0.0722) / 255;
    let common =
      128 -
      128 * con +
      hi * l * l +
      shadow * (1 - l) * (1 - l) +
      Math.max(0, noise) *
        ((((j * 1664525 + 1013904223) >>> 8) & 65535) / 65535 - 0.5);
    let r =
      ((d[j] - l * 255) * sat + l * 255) * gain * con +
      common +
      temp * 0.54 +
      tint * 0.24;
    let gr =
      ((d[j + 1] - l * 255) * sat + l * 255) * gain * con +
      common -
      tint * 0.46;
    let b =
      ((d[j + 2] - l * 255) * sat + l * 255) * gain * con +
      common -
      temp * 0.54 +
      tint * 0.24;
    if (blur) {
      r += (d[j] - blur[j]) * detail;
      gr += (d[j + 1] - blur[j + 1]) * detail;
      b += (d[j + 2] - blur[j + 2]) * detail;
    }
    if (index) {
      let y = 0.299 * r + 0.587 * gr + 0.114 * b,
        R,
        G,
        B;
      switch (index) {
        case 1:
          R = r * 1.35 - y * 0.22 - 13;
          G = gr * 1.35 - y * 0.22 - 13;
          B = b * 1.35 - y * 0.22 - 13;
          break;
        case 2:
          R = r * 1.11 + 12;
          G = gr * 1.03 + 4;
          B = b * 0.86;
          break;
        case 3:
          R = r * 0.9;
          G = gr * 1.03 + 3;
          B = b * 1.11 + 16;
          break;
        case 4:
          R = r * 1.08 + 8;
          G = gr * 0.94 + 7;
          B = b * 0.75 + 28;
          break;
        case 5:
          R = r * 0.72 + 52;
          G = gr * 0.72 + 50;
          B = b * 0.72 + 48;
          break;
        case 6:
          R = G = B = y;
          break;
        case 7:
          R = G = B = y * 1.65 - 84;
          break;
        case 8:
          R = y * 1.09 + 23;
          G = y * 0.95 + 14;
          B = y * 0.72 + 11;
          break;
        case 9:
          R = r * 1.02 + 6;
          G = gr * 0.9;
          B = b * 1.07 + 20;
          break;
      }
      r += (R - r) * amount;
      gr += (G - gr) * amount;
      b += (B - b) * amount;
    }
    d[j] = r;
    d[j + 1] = gr;
    d[j + 2] = b;
  }
  g.putImageData(p, 0, 0);
}
function transformImage(c, op, k) {
  const dest = canvas(op.w * k, op.h * k),
    g = ctx(dest),
    [x, y, w, h] = op.rect;
  g.imageSmoothingQuality = "high";
  g.scale(dest.width / w, dest.height / h);
  g.translate(0.5 - x, 0.5 - y);
  g.scale(1 / op.bw, 1 / op.bh);
  g.rotate((op.angle * Math.PI) / 180);
  g.scale(op.fx * op.fill, op.fy * op.fill);
  g.drawImage(c, -op.iw / 2, -op.ih / 2, op.iw, op.ih);
  g.resetTransform();
  return dest;
}
function stroke(g, op, w, h, k) {
  g.lineJoin = g.lineCap = "round";
  g.lineWidth = Math.max(0.5, op.size * k);
  g.beginPath();
  let [x, y] = op.points[0];
  g.moveTo(x * w, y * h);
  for (let [a, b] of op.points.slice(1)) g.lineTo(a * w, b * h);
  if (op.points.length == 1) g.lineTo(x * w + 0.01, y * h + 0.01);
  g.stroke();
}
function paint(g, op, k, under) {
  let w = g.canvas.width,
    h = g.canvas.height;
  g.save();
  if (op.type == "text") {
    g.fillStyle = op.color;
    g.font =
      op.weight +
      " " +
      op.size * k +
      'px "' +
      op.font.replaceAll('"', "") +
      '"';
    g.textAlign = op.align;
    g.textBaseline = "middle";
    const lines = op.text.split("\n");
    lines.forEach((t, i) =>
      g.fillText(
        t,
        op.x * w,
        op.y * h + (i - (lines.length - 1) / 2) * op.size * k * 1.22,
      ),
    );
  } else if (op.type == "mosaic") {
    let tmp = canvas(w, h),
      t = ctx(tmp);
    t.strokeStyle = "#fff";
    stroke(t, op, w, h, k);
    t.globalCompositeOperation = "source-in";
    if (op.mode == 0) {
      let size = Math.max(2, op.power * 0.65 * k);
      let small = drawScaled(under, w / size, h / size);
      t.imageSmoothingEnabled = false;
      t.drawImage(small, 0, 0, w, h);
    } else {
      t.filter = "blur(" + Math.max(0.6, op.power * 0.45 * k) + "px)";
      t.drawImage(under, 0, 0);
    }
    g.drawImage(tmp, 0, 0);
  } else {
    g.strokeStyle = op.color;
    if (op.mode == 1) g.globalAlpha = 0.42;
    if (op.mode == 2) g.globalCompositeOperation = "destination-out";
    stroke(g, op, w, h, k);
  }
  g.restore();
}
function renderImage(limit, extra = null) {
  const ops = extra ? [...state.ops, extra] : state.ops;
  let k = Math.min(1, limit / Math.max(sourceW, sourceH));
  let c = drawScaled(photo, sourceW * k, sourceH * k);
  adjust(c, state.a, state.filter, state.strength);
  let layer = null;
  function flatten() {
    if (layer) {
      ctx(c).drawImage(layer, 0, 0);
      layer = null;
    }
  }
  for (let op of ops) {
    if (op.type == "transform" || op.type == "resize") {
      flatten();
      k = Math.min(1, limit / Math.max(op.w, op.h));
      c =
        op.type == "resize"
          ? drawScaled(c, op.w * k, op.h * k)
          : transformImage(c, op, k);
    } else {
      if (!layer) layer = canvas(c.width, c.height);
      paint(ctx(layer), op, k, c);
    }
  }
  flatten();
  return c;
}
function distribution(c) {
  let small = drawScaled(c, 180, 120),
    d = ctx(small).getImageData(0, 0, 180, 120).data;
  let bins = new Array(72).fill(0),
    r = 0,
    b = 0,
    sat = 0,
    total = 0,
    sum = 0,
    sq = 0;
  for (let i = 0; i < d.length; i += 4) {
    if (!d[i + 3]) continue;
    const l = 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2];
    bins[Math.min(71, Math.floor((l / 256) * 72))]++;
    r += d[i];
    b += d[i + 2];
    total++;
    sum += l;
    sq += l * l;
    sat +=
      Math.max(d[i], d[i + 1], d[i + 2]) - Math.min(d[i], d[i + 1], d[i + 2]);
  }
  total = total || 1;
  return {
    bins,
    mean: sum / total,
    dev: Math.sqrt(Math.max(0, sq / total - (sum / total) ** 2)),
    balance: (b - r) / total,
    sat: sat / total,
  };
}
function histogram(c) {
  let hist = $("#hist");
  if (!hist) return;
  let { bins } = distribution(c),
    peak = Math.max(...bins, 1),
    g = ctx(hist);
  g.clearRect(0, 0, 512, 108);
  g.fillStyle = "#8e8e93";
  bins.forEach((n, i) => {
    let h = Math.sqrt(n / peak) * 102;
    g.fillRect((i * 512) / 72, 108 - h, 6, h);
  });
}
