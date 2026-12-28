"use strict";

// Tone curve: black, shadows, midtones, highlights and white, followed by
// chroma gain and RGB shifts for shadows, light, cool colors and warm colors.
const looks = [
  [
    "청량하게",
    [0, 65, 140, 205, 255],
    1.12,
    [-4, 2, 8],
    [0, 3, 4],
    [-12, 10, 15],
    [4, 1, -1],
  ],
  [
    "진하게",
    [0, 48, 117, 193, 250],
    1.28,
    [-2, 0, 3],
    [3, 1, 0],
    [-5, 0, 6],
    [7, 0, -6],
  ],
  [
    "맑은 하늘",
    [0, 63, 137, 202, 255],
    1.09,
    [-4, 1, 7],
    [1, 1, 1],
    [-23, 4, 21],
  ],
  [
    "뭉게구름",
    [0, 51, 126, 211, 252],
    0.94,
    [2, 1, 9],
    [6, 6, 7],
    [-19, -11, 12],
  ],
  [
    "코발트",
    [1, 49, 121, 187, 252],
    1.17,
    [-3, -3, 14],
    [3, 2, 1],
    [-14, -24, 30],
  ],
  [
    "여명",
    [12, 75, 137, 197, 249],
    0.83,
    [4, 0, 21],
    [15, 4, -7],
    [6, -6, 9],
    [10, 1, 6],
  ],
  [
    "햇살",
    [4, 74, 148, 218, 253],
    1.02,
    [8, 0, -5],
    [12, 7, -10],
    [7, 5, -8],
    [7, 3, -6],
  ],
  [
    "노을",
    [2, 55, 130, 203, 250],
    1.16,
    [8, -6, 9],
    [22, 3, -19],
    [7, -9, 7],
    [20, -3, -19],
  ],
  [
    "장밋빛",
    [9, 67, 136, 202, 248],
    0.89,
    [12, -5, 8],
    [18, -4, 2],
    [19, -8, 8],
    [10, -6, 8],
  ],
  [
    "보랏빛 구름",
    [4, 56, 124, 200, 250],
    1.05,
    [8, -8, 19],
    [14, 1, 9],
    [18, -13, 17],
    [10, -3, 12],
  ],
  [
    "비 갠 뒤",
    [0, 52, 143, 206, 252],
    0.88,
    [-7, 8, 10],
    [7, 7, 0],
    [-10, 13, 2],
    [5, 3, 1],
  ],

  [
    "에메랄드",
    [0, 59, 129, 199, 253],
    1.16,
    [-7, 8, 4],
    [0, 6, 1],
    [-14, 27, -9],
  ],
  [
    "얕은 바다",
    [7, 82, 158, 216, 255],
    0.89,
    [-6, 10, 13],
    [7, 6, 2],
    [-10, 24, 10],
    [7, 4, -3],
  ],
  [
    "쪽빛 바다",
    [0, 43, 108, 184, 247],
    1.27,
    [-3, 0, 16],
    [0, 4, 8],
    [-19, -13, 21],
  ],
  [
    "산호초",
    [3, 61, 141, 202, 251],
    1.22,
    [-8, 7, 12],
    [11, 1, -4],
    [-14, 17, 3],
    [24, -8, -4],
  ],
  [
    "백사장",
    [9, 77, 148, 209, 255],
    0.88,
    [7, 3, 0],
    [14, 9, -6],
    [-8, 9, 7],
    [9, 6, -3],
  ],
  ["물안개", [21, 85, 142, 196, 244], 0.63, [1, 8, 13], [5, 7, 8], [0, 7, 9]],
  [
    "윤슬",
    [1, 48, 126, 219, 255],
    1.02,
    [-5, 3, 8],
    [14, 11, 2],
    [-6, 8, 13],
    [14, 7, -9],
  ],
  [
    "해 질 녘",
    [3, 51, 125, 199, 248],
    1.09,
    [-6, 1, 15],
    [24, 6, -21],
    [-9, 5, 5],
    [18, 5, -20],
  ],
  ["파도", [0, 42, 132, 215, 255], 0.72, [-8, 6, 6], [3, 4, 6], [-13, 10, 9]],
  [
    "심해",
    [0, 29, 90, 165, 239],
    1.03,
    [-6, 3, 17],
    [-2, 10, 15],
    [-18, 3, 16],
  ],

  [
    "도시의 밤",
    [1, 51, 127, 207, 252],
    1.16,
    [-6, 2, 12],
    [14, 6, -4],
    [-4, 5, 13],
    [12, 2, -7],
  ],
  [
    "네온",
    [0, 44, 119, 214, 253],
    1.32,
    [8, -9, 21],
    [12, -3, 12],
    [-6, 1, 29],
    [20, -15, 20],
  ],
  [
    "블루아워",
    [4, 62, 135, 197, 251],
    1.04,
    [-6, 0, 25],
    [2, 4, 13],
    [-11, -3, 19],
    [6, 3, 0],
  ],
  [
    "가로등",
    [1, 49, 130, 203, 245],
    1.01,
    [9, 0, -8],
    [25, 12, -18],
    [6, 0, -12],
    [14, 5, -16],
  ],
  ["달빛", [5, 78, 152, 205, 245], 0.58, [-4, 3, 19], [3, 5, 12], [-5, 4, 13]],
  ["별밤", [0, 36, 119, 224, 255], 1.13, [2, -4, 13], [9, 8, 12], [-5, -5, 13]],
  [
    "비 오는 밤",
    [3, 47, 115, 190, 246],
    0.83,
    [-7, 9, 14],
    [12, 4, -1],
    [-12, 13, 2],
    [21, 1, -10],
  ],
  [
    "불꽃놀이",
    [0, 32, 128, 208, 245],
    1.48,
    [1, 0, 4],
    [4, 1, 3],
    [3, 5, 8],
    [7, -5, 1],
  ],
  ["그림자 복원", [1, 100, 163, 205, 250], 0.99, [1, 2, 5], [0, 0, 0]],
  ["은빛 거리", [1, 53, 145, 216, 252], 0.09, [-2, 2, 7], [3, 2, 0]],

  [
    "인물",
    [7, 77, 144, 203, 250],
    0.91,
    [7, 2, 1],
    [6, 2, 0],
    [-3, 1, 2],
    [6, 1, 2],
  ],
  [
    "숲속",
    [1, 55, 129, 197, 248],
    1.14,
    [-7, 7, 1],
    [9, 8, -7],
    [-7, 5, -2],
    [4, 3, -5],
  ],
];

// Build the luminance curves once. The pixel loop needs no per-pixel arrays.
const curves = looks.map(
  ([, levels, sat, shade, light, cool = [0, 0, 0], warm = [0, 0, 0]]) => {
    const lut = new Float32Array(256 * 4);
    for (let i = 0; i < 256; i++) {
      const x = i / 255,
        p = Math.min(3, i >> 6),
        t = (i - p * 64) / (p === 3 ? 63 : 64);
      const base = levels[p] * (1 - t) + levels[p + 1] * t;
      const blend = x * x * (3 - 2 * x);
      const protect = 0.24 + 3.04 * x * (1 - x);
      for (let c = 0; c < 3; c++)
        lut[4 * i + c] =
          base + protect * (shade[c] * (1 - blend) + light[c] * blend);
      lut[4 * i + 3] = sat;
    }
    return { lut, cool, warm };
  },
);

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
  ...looks.map((x) => x[0]),
];
const categories = ["하늘", "바다", "야경", "기타"];
const sharedFilters = [10, 11];
const series = (first, n) => Array.from({ length: n }, (_, i) => first + i);
const groups = [
  [12, 13, 14, 9, ...series(15, 6)],
  series(21, 10),
  series(31, 10),
  [41, 42, 1, 2, 3, 4, 5, 6, 7, 8],
];
let filterGroup = 0;

function filterPanel() {
  return (
    '<section class="block looks"><div id="filterHead">' +
    seg(categories, "category", filterGroup) +
    '<div class="lookName"><strong id="currentLook" aria-live="polite"></strong>' +
    btn("filter0", "필터 해제", "", "flat", "해제") +
    "</div>" +
    slider("강도", "strength", state.strength, 0) +
    '</div><div class="filters"></div></section>'
  );
}
function markFilter() {
  $("#currentLook").textContent = state.filter ? filters[state.filter] : "원본";
  el("filter0").disabled = !state.filter;
  const selected = el("filter" + state.filter);
  $$(".filters button").forEach((n) => {
    const active = n === selected;
    n.classList.toggle("on", active);
    n.setAttribute("aria-pressed", active);
  });
}

function fillFilters() {
  const grid = tools.querySelector(".filters");
  const ids = [...sharedFilters, ...groups[filterGroup]];
  grid.innerHTML = ids
    .map((i) =>
      btn(
        "filter" + i,
        filters[i],
        "",
        "flat",
        '<canvas width="232" height="136" aria-hidden="true"></canvas>' +
          filters[i],
      ),
    )
    .join("");
  const sample = canvas(232, 136),
    g = ctx(sample);
  const { stages, width, height } = renderPlan(state.ops, 360);
  // Keep at most one set of thumbnails per edit session. Rebuild after a crop,
  // resize, exposure change, or an AI source change.
  const m = stages[0].map;
  const key = JSON.stringify([width, height, m.toString(), state.ai, state.a]);
  if (studio.thumbs?.key !== key) studio.thumbs = { key, images: new Map() };
  const { images } = studio.thumbs;
  if (ids.some((i) => !images.has(i))) {
    const k = Math.max(sample.width / width, sample.height / height);
    g.translate(
      (sample.width - width * k) / 2,
      (sample.height - height * k) / 2,
    );
    g.scale(k, k);
    g.transform(m.a, m.b, m.c, m.d, m.e, m.f);
    g.imageSmoothingQuality = "high";
    g.drawImage(
      state.ai ? studio.assets.get(state.ai) : photo,
      0,
      0,
      sourceW,
      sourceH,
    );
    for (const i of ids) {
      if (images.has(i)) continue;
      const tile = drawScaled(sample, 232, 136);
      adjust(tile, state.a, i, 100);
      images.set(i, tile);
    }
  }
  grid
    .querySelectorAll("canvas")
    .forEach((node, i) => ctx(node).drawImage(images.get(ids[i]), 0, 0));
  markFilter();
  const tabs = tools.querySelector(".seg");
  tabs.setAttribute("role", "group");
  tabs.setAttribute("aria-label", "필터 종류");
  tabs.querySelectorAll("button").forEach((n, i) => {
    n.classList.toggle("selected", i === filterGroup);
    n.setAttribute("aria-pressed", i === filterGroup);
  });
}

categories.forEach(
  (_, i) =>
    (cmds["category" + i] = () => {
      if (tab !== 1 || filterGroup === i) return;
      const parent = tools.querySelector(".seg"),
        before = Effects.selected(parent);
      const direction = Math.sign(i - filterGroup);
      filterGroup = i;
      tools.scrollTop = 0;
      fillFilters();
      Effects.move(parent, before);
      Effects.enter(tools.querySelector(".filters"), direction * 7, 0, 170);
    }),
);

filters.forEach(
  (_, i) =>
    (cmds["filter" + i] = () => {
      if (tab !== 1 || state.filter === i) return;
      Effects.changePreview();
      mutate(() => (state.filter = i));
      markFilter();
    }),
);

tools.addEventListener("keydown", (e) => {
  if (tab !== 1 || !e.target.matches("button") || !e.key.startsWith("Arrow"))
    return;
  const upper = e.target.closest(".seg");
  const items = $$(upper ? ".looks .seg button" : ".filters button");
  const index = items.indexOf(e.target);
  if (index < 0) return;
  const dx = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -2, ArrowDown: 2 }[e.key];
  if (!dx || (upper && Math.abs(dx) > 1)) return;
  e.preventDefault();
  const next = items[clamp(index + dx, 0, items.length - 1)];
  if (next === e.target) return;
  next.focus({ preventScroll: true });
  if (!upper) next.scrollIntoView({ block: "nearest" });
  next.click();
});
