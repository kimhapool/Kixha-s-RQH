"use strict";
const $ = (s) => document.querySelector(s),
  $$ = (s) => Array.from(document.querySelectorAll(s)),
  body = document.body,
  html = document.documentElement;
const esc = (v) =>
  String(v ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
const icon = (i, n = 16) =>
  `<svg aria-hidden="true" width="` +
  n +
  `" height="` +
  n +
  `" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round">` +
  icons[i] +
  "</svg>";
const btn = (id, label, i = "", cl = "", txt = "") =>
  `<button data-cmd="` +
  id +
  `" title="` +
  esc(label) +
  `" aria-label="` +
  esc(label) +
  `" class="` +
  cl +
  (i && !txt ? " icon" : "") +
  `">` +
  (i ? icon(i) : "") +
  (txt || (!i ? esc(label) : "")) +
  "</button>";
const group = (...a) => '<div class="group">' + a.join("") + "</div>";
const cmds = {},
  call = (op, obj = {}) => chrome.webview.postMessage({ op, ...obj });
let serial = 0;
const callbacks = new Map();
function ask(op, obj = {}) {
  return new Promise((ok, bad) => {
    let seq = ++serial;
    callbacks.set(seq, { ok, bad });
    call(op, { ...obj, seq });
  });
}
const clamp = (n, a, b) => Math.max(a, Math.min(b, n)),
  get = (k, d) => JSON.parse(localStorage.getItem(k) ?? JSON.stringify(d)),
  put = (k, v) => localStorage.setItem(k, JSON.stringify(v));
const el = (id) => $('[data-cmd="' + id + '"]');
const plane = $("#plane"),
  stage = $("#stage"),
  dlg = $("#dialog"),
  strip = $("#strip");
let photo = $("#photo"),
  albums = new Map(),
  all = new Map(),
  list = [],
  cur = null,
  scope = get("scope", "all"),
  key = get("key", ""),
  favs = get("fav", []),
  recent = get("recent", []),
  version = "",
  fonts = [],
  statusText = "",
  valid = false,
  full = false,
  editor = false,
  busy = false,
  restored = false,
  rotation = 0,
  scale = 0,
  panX = 0,
  panY = 0,
  slide = 0,
  loadnum = 0,
  restoreSelection = true,
  modalClose = null,
  toastId,
  playTimer,
  undoId,
  autoPlay = false;
let side = innerWidth >= 900,
  info = innerWidth >= 1100,
  settings = get("settings", {
    theme: "light",
    motion: true,
    seconds: 4,
    loop: true,
  });
const names = { all: "모든 사진", recent: "최근 항목", fav: "즐겨찾기" },
  reduced = matchMedia("(prefers-reduced-motion: reduce)"),
  systemDark = matchMedia("(prefers-color-scheme:dark)");
function theme() {
  const dark =
    settings.theme == "dark" ||
    (settings.theme == "system" && systemDark.matches);
  if (dark !== html.classList.contains("dark")) Effects.palette();
  html.classList.toggle("dark", dark);
  html.classList.toggle("still", !settings.motion);
  if (!motion()) Effects.stop();
  call("dark", { value: String(dark) });
  put("settings", settings);
  if (cur) title();
}
systemDark.onchange = theme;
function motion() {
  return settings.motion && !reduced.matches;
}
function toast(text, action = "", label = "") {
  let node = $("#toast");
  node.innerHTML =
    "<span>" +
    esc(text) +
    "</span>" +
    (action ? btn(action, label, "", "flat blue") : "");
  if (node.classList.contains("show"))
    Effects.enter(node.querySelector("span"), 0, 3, 140);
  node.className = "show";
  clearTimeout(toastId);
  toastId = setTimeout(() => (node.className = ""), action ? 8000 : 3200);
}
function modal(title, content, actions, onClose) {
  if (!dlg.open) {
    call("overlay", { on: true });
    dlg.showModal();
  }
  dlg.onchange = null;
  modalClose = onClose;
  dlg.innerHTML =
    "<h2>" +
    esc(title) +
    "</h2>" +
    content +
    '<div class="actions">' +
    actions +
    "</div>";
  (
    dlg.querySelector(".actions button") || dlg.querySelector("button")
  )?.focus();
}
function dismiss() {
  if (!dlg.open) return;
  if (studio?.running && $("#aiBar")) {
    cmds.aiCancel();
    return;
  }
  dlg.close();
  call("overlay", { on: false });
  let fn = modalClose;
  modalClose = null;
  fn?.();
}
dlg.oncancel = (e) => {
  e.preventDefault();
  dismiss();
};
dlg.onclick = (e) => {
  if (e.target === dlg) {
    let r = dlg.getBoundingClientRect();
    if (
      e.clientX < r.left ||
      e.clientX > r.right ||
      e.clientY < r.top ||
      e.clientY > r.bottom
    )
      dismiss();
  }
};
function settingsPage(tab = "일반") {
  const old = dlg.open ? Effects.box(dlg) : null,
    prev = Effects.selected(dlg.querySelector(".seg"));
  const prior = dlg.querySelector(".selected")?.textContent;
  const order = ["일반", "단축키", "크레딧"];
  let seg =
    '<div class="seg">' +
    ["일반", "단축키", "크레딧"]
      .map((name, i) => btn("set" + i, name, "", tab == name ? "selected" : ""))
      .join("") +
    "</div>";
  let content =
    tab == "일반"
      ? `<label class="row">화면 모드<select id="theme"><option value="light">라이트</option><option value="dark">다크</option><option value="system">시스템</option></select></label>
 <label class="row">애니메이션<input type="checkbox" id="motion"></label>
 <label class="row">마지막 사진에서 처음으로<input type="checkbox" id="loop"></label>
 <label class="row">슬라이드 쇼 간격<select id="secs">` +
        [2, 3, 4, 5, 7, 10, 15, 30]
          .map((s) => '<option value="' + s + '">' + s + "초</option>")
          .join("") +
        `</select></label>
 <section class="block"><h3>자동 업데이트</h3><div class="row">Pixmellow ` +
        version +
        btn("updates", "업데이트 확인") +
        '</div><div id="status">' +
        esc(statusText) +
        "</div></section>"
      : tab == "단축키"
        ? [
            "사진 열기|Ctrl + O",
            "새로 고침|Ctrl + R",
            "폴더 열기|Ctrl + Shift + O",
            "이전 · 다음|← / → / Space",
            "실제 크기 · 맞춤|1 / 0",
            "회전 · 즐겨찾기|R / F",
            "편집 · 정보|Ctrl + E / Ctrl + I",
            "전체 화면 · 슬라이드 쇼|F11 / F5",
            "삭제|Delete",
            "실행 취소 · 다시 실행|Ctrl + Z / Ctrl + Shift + Z",
            "저장 · 복사본으로 저장|Ctrl + S / Ctrl + Shift + S",
            "편집 커서 이동 · 적용|방향키 / Enter",
            "설정|Ctrl + ,",
          ]
            .map((s) => row(...s.split("|")))
            .join("")
        : '<div class="credits"><img src="mark.png" alt=""><h2>Pixmellow ' +
          version +
          "</h2><p>Powered By Kixha's R.Q.H</p>" +
          btn("licenses", "오픈 소스 라이선스") +
          "</div>";
  modal("설정", seg + content, btn("dismiss", "완료", "", "primary"));
  if (tab == "일반") {
    $("#theme").value = settings.theme;
    $("#motion").checked = settings.motion;
    $("#loop").checked = settings.loop;
    $("#secs").value = settings.seconds;
    dlg.onchange = () => {
      settings = {
        theme: $("#theme").value,
        motion: $("#motion").checked,
        loop: $("#loop").checked,
        seconds: +$("#secs").value,
      };
      theme();
    };
  } else dlg.onchange = null;
  Effects.settingsSwap(
    old,
    Math.sign(order.indexOf(tab) - order.indexOf(prior)),
  );
  if (prev) {
    prev.y = dlg.querySelector(".selected").getBoundingClientRect().top;
    Effects.move(dlg.querySelector(".seg"), prev);
  }
}
function initUI() {
  $("#lights").innerHTML =
    btn("close", "닫기", "X") +
    btn("min", "최소화", "Minus") +
    btn("max", "최대화 또는 복원", "Plus");
  el("max").addEventListener("pointermove", () =>
    call("snapHover", { active: true }),
  );
  el("max").addEventListener("pointerleave", () =>
    call("snapHover", { active: false }),
  );
  $("#viewer").innerHTML =
    btn("side", "사이드바", "PanelLeft") +
    group(
      btn("prev", "이전 사진 (←)", "ChevronLeft"),
      btn("next", "다음 사진 (→)", "ChevronRight"),
    ) +
    '<div id="title"></div>' +
    group(
      btn("minus", "축소", "Minus"),
      '<button id="zoom" data-cmd="fit" title="화면 맞춤 / 실제 크기">맞춤</button>',
      btn("plus", "확대", "Plus"),
    ) +
    group(
      btn("rotate", "오른쪽으로 회전 (R)", "RotateCw"),
      btn("heart", "즐겨찾기 (F)", "Heart"),
      btn("share", "공유", "Share"),
      btn("trash", "휴지통으로 이동 (Delete)", "Trash2"),
    ) +
    btn("info", "정보 (Ctrl+I)", "Info") +
    btn("edit", "편집");
  $("#bottom").innerHTML =
    btn("open", "사진 열기 (Ctrl+O)", "FolderOpen", "flat") +
    btn("refresh", "새로 고침 (Ctrl+R)", "RefreshCw", "flat") +
    btn("play", "슬라이드 쇼 (F5)", "Play", "flat") +
    btn("full", "전체 화면 (F11)", "Maximize", "flat") +
    btn("settings", "설정 (Ctrl+,)", "Settings", "flat");
  $("#edges").innerHTML = ["w", "e", "n", "nw", "ne", "s", "sw", "se"]
    .map(
      (d, i) =>
        '<i data-edge="' +
        (i + 10) +
        '" style="cursor:' +
        d +
        "-resize;" +
        (d.includes("w")
          ? "left:0;"
          : d.includes("e")
            ? "right:0;"
            : "left:6px;right:6px;") +
        (d.includes("n")
          ? "top:0;"
          : d.includes("s")
            ? "bottom:0;"
            : "top:6px;bottom:6px;") +
        (d.length == 2
          ? "width:6px;height:6px;"
          : d == "w" || d == "e"
            ? "width:4px;"
            : "height:4px;") +
        '"></i>',
    )
    .join("");
  theme();
  panels();
  empty(false);
}
function panels() {
  body.classList.toggle("noside", !side);
  body.classList.toggle("noinfo", !info);
  $("#screen").classList.toggle("open", side && !editor && !full);
  $("nav").inert = !side || editor || full;
  $("#info").inert = !info || editor || full;
  $("#viewer").inert = editor || full;
  $("footer").inert = editor || full;
  $("#tools").inert = !editor;
  $("#editor").inert = !editor;
  el("side").setAttribute("aria-expanded", side);
  el("info").setAttribute("aria-expanded", info);
  if (!editor && !full && cur) requestAnimationFrame(film);
  place("panels");
}
for (const [query, set] of [
  ["(min-width:900px)", (v) => (side = v)],
  ["(min-width:1100px)", (v) => (info = v)],
])
  matchMedia(query).onchange = (e) => {
    set(e.matches);
    panels();
  };
$("#screen").onclick = () => {
  side = false;
  panels();
};
function collection(k) {
  return k == "all"
    ? [...all.values()]
    : k == "recent" || k == "fav"
      ? (k == "recent" ? recent : favs).map((id) => all.get(id)).filter(Boolean)
      : albums.get(k)?.items || [];
}
function sidebar() {
  let item = (k, i, n, count, path) =>
    '<button class="entry flat ' +
    (k == scope ? "active" : "") +
    '" data-scope="' +
    k +
    '" title="' +
    esc(path || n) +
    '">' +
    icon(i) +
    "<span>" +
    esc(n) +
    "</span><small>" +
    count.toLocaleString() +
    "</small></button>";
  let lib = $("#library"),
    old = lib.scrollTop;
  const before = Effects.selected(lib);
  lib.classList.remove("moving");
  lib.innerHTML =
    "<h3>보관함</h3>" +
    Object.keys(names)
      .map((k, i) =>
        item(k, ["Image", "Clock", "Heart"][i], names[k], collection(k).length),
      )
      .join("") +
    "<h3>폴더" +
    btn("folder", "폴더 열기 (Ctrl+Shift+O)", "Plus", "flat") +
    "</h3>" +
    [...albums.values()]
      .map((a) => item(a.key, "Folder", a.name, a.items.length, a.path))
      .join("");
  lib.scrollTop = old;
  Effects.move(lib, before);
}
function recount() {
  all = new Map();
  for (let a of albums.values())
    for (let x of a.items) {
      x.folder = a.key;
      all.set(x.key, x);
    }
  list = collection(scope);
  sidebar();
}
function select(s, k) {
  scope = s;
  put("scope", s);
  list = collection(s);
  sidebar();
  show(list.find((x) => x.key == k) || list[0]);
}
function albumEvent(m) {
  let oldIndex = list.indexOf(cur);
  if (m.type == "album") albums.set(m.album.key, m.album);
  else albums.delete(m.key);
  recount();
  if (m.target) {
    restoreSelection = false;
    select(m.album.key, m.target);
    if (innerWidth < 900 && side) {
      side = false;
      panels();
    }
  } else if (!editor && restored) {
    if (m.type == "removed" && m.key == scope) select("all");
    else if (!cur || !list.some((x) => x.key == cur.key))
      show(list[clamp(oldIndex, 0, list.length - 1)]);
    else if (cur.stamp != all.get(cur.key)?.stamp) show(all.get(cur.key));
    else {
      cur = all.get(cur.key);
      title();
      film();
    }
  }
}
function title() {
  let i = list.indexOf(cur),
    p = cur ? names[scope] || albums.get(scope)?.name : "";
  $("#title").innerHTML =
    '<strong class="cut" title="' +
    esc(cur?.name || "Pixmellow") +
    '">' +
    esc(cur?.name || "Pixmellow") +
    "</strong>" +
    (cur
      ? '<small class="cut">' +
        esc(p) +
        ", " +
        list.length.toLocaleString() +
        "장 중 " +
        (i + 1).toLocaleString() +
        "번째</small>"
      : "");
  let fav = favs.includes(cur?.key);
  el("heart").classList.toggle("on", fav);
  el("heart").setAttribute("aria-pressed", fav);
  el("heart").querySelector("svg").style.fill = fav ? "currentColor" : "none";
  for (let c of [
    "zoom",
    "minus",
    "plus",
    "fit",
    "rotate",
    "edit",
    "play",
    "full",
  ])
    if (el(c)) el(c).disabled = !valid;
  for (let c of ["heart", "trash", "share"]) el(c).disabled = !cur;
  el("prev").disabled = list.length < 2 || (!settings.loop && i == 0);
  el("next").disabled =
    list.length < 2 || (!settings.loop && i == list.length - 1);
}
function film() {
  const positions = Effects.filmBefore();
  let n = list.indexOf(cur),
    from = Math.max(0, n - 45),
    to = Math.min(list.length, n + 46);
  if (
    strip.dataset.scope !== scope ||
    (+strip.dataset.start > 0 && n < +strip.dataset.start + 6) ||
    (+strip.dataset.end < list.length && n >= +strip.dataset.end - 6) ||
    strip.dataset.len != list.length ||
    !strip.querySelector('[data-key="' + cur?.key + '"]') ||
    strip.dataset.rev != revision()
  ) {
    let html = list
      .slice(from, to)
      .map(
        (x) =>
          '<button class="thumb" title="' +
          esc(x.name) +
          '" data-key="' +
          x.key +
          '"><img loading="lazy" alt="' +
          esc(x.name) +
          '" src="thumb/' +
          x.key +
          "?" +
          x.stamp +
          '"></button>',
      )
      .join("");
    strip.innerHTML = html;
    Object.assign(strip.dataset, {
      scope,
      start: from,
      end: to,
      len: list.length,
      rev: revision(),
    });
  }
  function revision() {
    return list.length < 100
      ? list.map((x) => x.stamp + x.key).join("")
      : list[0]?.stamp;
  }
  strip.querySelector(".selected")?.classList.remove("selected");
  let active = strip.querySelector('[data-key="' + cur?.key + '"]');
  if (active) {
    active.classList.add("selected");
    strip.scrollLeft =
      active.offsetLeft + active.offsetWidth / 2 - strip.clientWidth / 2;
    Effects.filmAfter(positions);
  }
}
strip.addEventListener(
  "error",
  (e) => {
    if (e.target.tagName == "IMG") {
      e.target.parentNode.setAttribute("aria-label", e.target.alt);
      e.target.outerHTML = icon("ImageOff");
    }
  },
  true,
);
strip.onwheel = (e) => {
  e.preventDefault();
  let d = e.deltaY || e.deltaX;
  if (
    d > 0 &&
    strip.scrollLeft + strip.clientWidth >= strip.scrollWidth - 1 &&
    +strip.dataset.end < list.length
  )
    show(list[+strip.dataset.end - 1]);
  else if (d < 0 && strip.scrollLeft <= 0 && +strip.dataset.start > 0)
    show(list[+strip.dataset.start]);
  else strip.scrollLeft += d;
};
function row(label, value) {
  return (
    '<div class="row"><span>' +
    esc(label) +
    '</span><span title="' +
    esc(value) +
    '">' +
    esc(value || "—") +
    "</span></div>"
  );
}
function details(meta = {}) {
  if (!cur) {
    $("#info").innerHTML = "";
    return;
  }
  const { format, color, date, time, shot, camera, aperture, shutter, iso } =
    meta;
  let dir = albums.get(cur.folder),
    size =
      cur.size < 1048576
        ? (cur.size / 1024).toFixed(1) + " KB"
        : (cur.size / 1048576).toFixed(1) + " MB";
  const captured = [shot, camera, aperture, shutter, iso].some(Boolean);
  $("#info").innerHTML =
    '<section class="block"><h3>일반</h3>' +
    row("종류", format || cur.name.split(".").pop().toUpperCase()) +
    row("크기", size) +
    row(
      "해상도",
      valid ? photo.naturalWidth + " × " + photo.naturalHeight : "",
    ) +
    (color ? row("색 공간", color) : "") +
    '</section><section class="block"><h3>' +
    (captured ? "촬영" : "파일") +
    "</h3>" +
    row(shot ? "날짜" : "수정 날짜", date) +
    row("시간", time) +
    (camera ? row("카메라", camera) : "") +
    (aperture ? row("조리개", aperture) : "") +
    (shutter ? row("셔터", shutter) : "") +
    (iso ? row("ISO", iso) : "") +
    '</section><section class="block"><h3>위치</h3><div class="row"><span>폴더</span>' +
    btn(
      "reveal",
      dir.path,
      "",
      "flat",
      '<span class="cut">' +
        esc(dir.path.split("\\").slice(-2).join(" › ")) +
        "</span>",
    ) +
    "</div></section>";
}
function empty(error) {
  Effects.cleanShot();
  plane.hidden = true;
  $("#empty").hidden = false;
  $("#empty").innerHTML = error
    ? icon("ImageOff", 36) +
      "<strong>이 파일은 열 수 없습니다</strong><div>" +
      btn("open", "열기") +
      (list.length > 1 ? btn("next", "다음 사진", "", "primary") : "") +
      "</div>"
    : '<div class="openFiles">' +
      btn("open", "사진 열기", "Image", "", "사진 열기") +
      btn("folder", "폴더 열기", "Folder", "", "폴더 열기") +
      "</div>";
  title();
  details();
  Effects.enter($("#empty"), 0, 7, 220);
}
const cache = new Map();
function preload(x) {
  let url = "img/" + x.key + "?" + x.stamp;
  if (!cache.has(url)) {
    let im = new Image();
    im.src = url;
    im.draggable = false;
    im.alt = x.name;
    cache.set(url, im);
  }
  let im = cache.get(url);
  cache.delete(url);
  cache.set(url, im);
  while (cache.size > 4) cache.delete(cache.keys().next().value);
  return im;
}
async function show(x, dir = 0) {
  let num = ++loadnum;
  const old = cur;
  if (!dir && old && x && old.folder === x.folder)
    dir = Math.sign(list.indexOf(x) - list.indexOf(old));
  cur = x;
  valid = false;
  scale = panX = panY = rotation = slide = 0;
  $("#zoom").textContent = "맞춤";
  if (!x) {
    strip.innerHTML = "";
    stopPlayback();
    empty(false);
    if (full) call("full");
    return;
  }
  key = x.key;
  put("key", key);
  film();
  title();
  $("#empty").hidden = true;
  let im = preload(x);
  // Keep the last decoded photo visible while disk I/O finishes.
  try {
    if (!im.complete) await im.decode();
    if (!im.naturalWidth) throw Error();
  } catch {
    if (num == loadnum) empty(true);
    return;
  }
  if (num != loadnum) return;
  Effects.photoChange(im, dir);
  photo.replaceWith(im);
  photo = im;
  photo.id = "photo";
  valid = true;
  plane.hidden = false;
  if (scope != "recent") {
    recent = [key, ...recent.filter((k) => k != key)].slice(0, 120);
    put("recent", recent);
    const count = $('[data-scope="recent"] small');
    if (count) count.textContent = collection("recent").length.toLocaleString();
  }
  title();
  place();
  details();
  ask("info", { key })
    .then((d) => {
      if (num === loadnum) details(d);
    })
    .catch(() => {});
  const i = list.indexOf(x);
  if (photo.naturalWidth * photo.naturalHeight < 26000000)
    for (let j of [i + 1, i - 1]) if (list[j]) preload(list[j]);
}
function step(delta) {
  if (editor || list.length < 2) return;
  let n = list.indexOf(cur) + delta;
  if (!settings.loop && (n < 0 || n >= list.length)) {
    stopPlayback();
    return;
  }
  show(list[(n + list.length) % list.length], Math.sign(delta));
}
function place(why = "") {
  if (!valid) return;
  const isEdit = editor && !original,
    w = isEdit ? outputW : photo.naturalWidth,
    h = isEdit ? outputH : photo.naturalHeight;
  let left = !full && !editor && side && innerWidth >= 900 ? 208 : 0,
    right = full ? 0 : editor ? 288 : info && innerWidth >= 1100 ? 256 : 0;
  let sw = innerWidth - left - right,
    sh = innerHeight - (full ? 0 : editor ? 52 : 120),
    pad = full ? 0 : editor ? 31 : 24;
  let rot = isEdit ? 0 : rotation,
    swap = rot % 180 !== 0;
  let fit = Math.min(
      (sw - 2 * pad) / (swap ? h : w),
      (sh - 2 * pad) / (swap ? w : h),
    ),
    k = editor || !scale ? fit : scale;
  if (!isFinite(k) || k <= 0) return;
  let dx = Math.max(0, ((swap ? h : w) * k - sw) / 2),
    dy = Math.max(0, ((swap ? w : h) * k - sh) / 2);
  panX = clamp(panX, -dx, dx);
  panY = clamp(panY, -dy, dy);
  let x = sw / 2 + panX + slide,
    y = sh / 2 + panY;
  plane.dataset.scale = k;
  plane.style.boxShadow = full
    ? "none"
    : "0 " +
      6 / k +
      "px " +
      22 / k +
      "px #00000019,0 " +
      1 / k +
      "px " +
      3 / k +
      "px #0002";
  const time =
    why == "panels"
      ? 250
      : why == "mode"
        ? 300
        : why == "zoom"
          ? 165
          : why == "rotate"
            ? 285
            : why == "snap"
              ? 190
              : 0;
  plane.style.transition =
    motion() && time ? "transform " + time + "ms var(--curve)" : "none";
  Object.assign(plane.style, {
    width: w + "px",
    height: h + "px",
    transform:
      "translate(" +
      x +
      "px," +
      y +
      "px) rotate(" +
      rot +
      "deg) scale(" +
      k +
      ") translate(-50%,-50%)",
  });
  stage.style.cursor = !editor && dx + dy ? "grab" : "default";
  $("#zoom").textContent = scale
    ? Math.round(scale * devicePixelRatio * 100) + "%"
    : "맞춤";
}
function zoom(
  f,
  x = stage.clientWidth / 2,
  y = stage.clientHeight / 2,
  instant = false,
) {
  if (!valid || editor) return;
  let old = +plane.dataset.scale;
  scale = f ? clamp(old * f, 0.005, 32) : scale ? 0 : 1 / devicePixelRatio;
  panX = scale
    ? ((panX + stage.clientWidth / 2 - x) * scale) / old +
      x -
      stage.clientWidth / 2
    : 0;
  panY = scale
    ? ((panY + stage.clientHeight / 2 - y) * scale) / old +
      y -
      stage.clientHeight / 2
    : 0;
  place(instant ? "" : "zoom");
}
window.addEventListener("resize", () => {
  place();
  if (editor) {
    drawOverlay();
    clearTimeout(settlePreview);
    settlePreview = setTimeout(() => {
      if (editor && !busy) render();
    }, 150);
  }
});
let swipeTimer,
  pan = null;
function releaseSwipe() {
  clearTimeout(swipeTimer);
  if (Math.abs(slide) > Math.min(95, stage.clientWidth * 0.15))
    step(slide > 0 ? -1 : 1);
  slide = 0;
  place("snap");
}
stage.onwheel = (e) => {
  if (editor || !valid) return;
  Effects.cleanShot();
  e.preventDefault();
  if (Math.abs(e.deltaX) > Math.abs(e.deltaY) && !e.ctrlKey) {
    slide = clamp(slide - e.deltaX, -stage.clientWidth, stage.clientWidth);
    place();
    clearTimeout(swipeTimer);
    swipeTimer = setTimeout(releaseSwipe, 110);
  } else {
    let r = stage.getBoundingClientRect();
    zoom(
      Math.exp(-clamp(e.deltaY * (e.ctrlKey ? 0.01 : 0.0017), -0.5, 0.5)),
      e.clientX - r.x,
      e.clientY - r.y,
      e.ctrlKey,
    );
  }
};
stage.onpointerdown = (e) => {
  if (!editor && valid && e.button == 0) {
    Effects.cleanShot();
    stage.setPointerCapture(e.pointerId);
    pan = [e.clientX, e.clientY, panX, panY];
  }
};
stage.onpointermove = (e) => {
  if (pan) {
    if (scale) {
      panX = pan[2] + e.clientX - pan[0];
      panY = pan[3] + e.clientY - pan[1];
    } else slide = e.clientX - pan[0];
    place();
  }
};
stage.onlostpointercapture = () => {
  if (pan) {
    pan = null;
    if (slide) releaseSwipe();
  }
};
stage.ondblclick = (e) => {
  if (!editor && valid) {
    let r = stage.getBoundingClientRect();
    zoom(0, e.clientX - r.x, e.clientY - r.y);
  }
};
function stopPlayback() {
  clearInterval(playTimer);
  autoPlay = false;
}
function play() {
  if (!valid) return;
  if (autoPlay) {
    stopPlayback();
    return;
  }
  if (!full) call("full");
  autoPlay = true;
  playTimer = setInterval(() => step(1), settings.seconds * 1000);
}
function toggleFav() {
  if (!cur) return;
  let i = list.indexOf(cur);
  favs = favs.includes(key) ? favs.filter((k) => k != key) : [key, ...favs];
  put("fav", favs);
  Effects.pulse(
    el("heart").querySelector("svg"),
    favs.includes(key) ? 1.24 : 1.04,
  );
  sidebar();
  title();
  if (scope == "fav") {
    list = collection(scope);
    show(list[Math.min(list.length - 1, i)]);
  }
}
async function trash() {
  if (!cur || busy) return;
  busy = true;
  stopPlayback();
  try {
    undoId = await ask("trash", { key });
    toast("휴지통으로 이동했습니다", "restore", "되돌리기");
  } finally {
    busy = false;
  }
}
async function restore() {
  if (!undoId) return;
  await ask("undoTrash", { key: undoId });
  undoId = null;
  toast("사진을 복원했습니다");
}
async function share(how) {
  dismiss();
  let t = await ask("share", { key, how });
  if (t) toast(t);
}
Object.assign(cmds, {
  refresh: () => call("refresh"),
  side: () => {
    side = !side;
    panels();
  },
  info: () => {
    info = !info;
    if (info)
      $$("#info section").forEach((node, i) =>
        Effects.enter(node, 9, 0, 205, 38 + i * 28),
      );
    panels();
  },
  close: () => (editor ? cancelEdit(true) : call("close")),
  min: () => call("min"),
  max: () => call("max"),
  open: () => call("open"),
  folder: () => call("folder"),
  settings: () => settingsPage(),
  set0: () => settingsPage(),
  set1: () => settingsPage("단축키"),
  set2: () => settingsPage("크레딧"),
  updates: () => call("updates"),
  licenses: () => call("licenses"),
  dismiss,
  next: () => step(1),
  prev: () => step(-1),
  plus: () => zoom(1.25),
  minus: () => zoom(0.8),
  fit: () => zoom(0),
  rotate: () => {
    rotation += 90;
    place("rotate");
  },
  heart: toggleFav,
  windows: () => share("windows"),
  share: () =>
    modal(
      "공유",
      '<div class="options">' +
        btn("windows", "Windows 공유", "Share", "", "Windows 공유") +
        '</div><div class="options">' +
        btn("copy", "파일 복사", "Copy", "", "파일 복사") +
        btn("path", "경로 복사", "Files", "", "경로 복사") +
        '</div><div class="options">' +
        btn("reveal", "폴더에서 보기") +
        btn("print", "인쇄") +
        "</div>",
      btn("dismiss", "닫기"),
    ),
  copy: () => share("copy"),
  path: () => share("path"),
  print: () => share("print"),
  reveal: () => share("reveal"),
  trash,
  restore,
  play,
  full: () => {
    if (valid || full) call("full");
  },
  edit: () => beginEdit(),
});
function run(cmd) {
  if (cmds[cmd])
    Promise.resolve()
      .then(cmds[cmd])
      .catch((e) => toast(e.message || e));
}
document.addEventListener("click", (e) => {
  let b = e.target.closest("button");
  if (!b || b.disabled) return;
  if (b.dataset.cmd) run(b.dataset.cmd);
  if (b.dataset.scope) {
    select(b.dataset.scope);
    if (innerWidth < 900) cmds.side();
  }
  if (b.dataset.key) show(all.get(b.dataset.key));
});
document.addEventListener("contextmenu", (e) => {
  let id = e.target.closest("[data-scope]")?.dataset.scope;
  if (id && albums.has(id)) {
    cmds.forget = () => {
      dismiss();
      call("forget", { key: id });
    };
    modal(
      albums.get(id).name,
      "",
      btn("dismiss", "취소") + btn("forget", "목록에서 제거", "", "danger"),
    );
  }
});
function dragArea(e) {
  return (
    !e.target.closest("button,input,textarea,select") &&
    (e.target.closest("header") || (e.target.closest("nav") && e.clientY < 52))
  );
}
document.addEventListener("mousedown", (e) => {
  if (e.button != 0) return;
  if (e.target.dataset.edge) call("edge", { edge: +e.target.dataset.edge });
  else if (dragArea(e)) {
    call(e.detail == 2 ? "max" : "drag");
  }
});
document.ondragover = (e) => {
  e.preventDefault();
  e.dataTransfer.dropEffect = editor && tab !== 7 ? "none" : "copy";
};
document.ondrop = (e) => {
  e.preventDefault();
  if (
    editor &&
    tab === 7 &&
    !dlg.open &&
    !busy &&
    e.dataTransfer.files.length
  ) {
    loadPattern(e.dataTransfer.files[0]).catch((e) => toast(e.message));
    return;
  }
  if (!editor && !dlg.open)
    chrome.webview.postMessageWithAdditionalObjects(
      { op: "drop" },
      Array.from(e.dataTransfer.files),
    );
};
document.onkeydown = (e) => {
  if (dlg.open || e.isComposing || busy) return;
  if (!editor && e.ctrlKey && e.key.toLowerCase() == "r") {
    e.preventDefault();
    call("refresh");
    return;
  }
  if (
    e.ctrlKey &&
    e.target.matches("input,textarea") &&
    ["z", "y"].includes(e.key.toLowerCase())
  )
    return;
  let k = e.key.toLowerCase(),
    cmd;
  if (
    (e.target.matches("input,textarea,select") &&
      !e.ctrlKey &&
      k != "escape") ||
    (k == " " && e.target.closest("button:focus-visible"))
  )
    return;
  if (e.repeat && ["delete", "f5", "f11", "f", "r"].includes(k)) return;
  if (editor) {
    cmd = e.ctrlKey
      ? {
          z: e.shiftKey ? "redo" : "undo",
          y: "redo",
          s: e.shiftKey ? "saveCopy" : "done",
          e: "done",
        }[k]
      : { escape: "cancel" }[k];
    if (!cmd && editKey(e)) e.preventDefault();
  } else if (full) {
    cmd = {
      f11: "full",
      escape: "full",
      arrowright: "next",
      arrowleft: "prev",
      " ": autoPlay ? "play" : "next",
      f5: "play",
    }[k];
  } else if (e.ctrlKey)
    cmd = {
      o: e.shiftKey ? "folder" : "open",
      e: "edit",
      i: "info",
      z: "restore",
      ",": "settings",
      c: "copy",
      p: "print",
    }[k];
  else
    cmd = {
      arrowleft: "prev",
      arrowright: "next",
      " ": "next",
      delete: "trash",
      f11: "full",
      f5: "play",
      r: "rotate",
      f: "heart",
      "+": "plus",
      "=": "plus",
      "-": "minus",
      0: "reset",
      1: "actual",
      home: "first",
      end: "last",
      escape: "hide",
    }[k];
  if (cmd) {
    e.preventDefault();
    if (!el(cmd)?.disabled) run(cmd);
  }
};
Object.assign(cmds, {
  reset: () => {
    scale = panX = panY = 0;
    place("zoom");
  },
  actual: () => {
    scale = 1 / devicePixelRatio;
    place("zoom");
  },
  first: () => show(list[0]),
  last: () => show(list.at(-1)),
  hide: () => {
    if (innerWidth < 900 && side) cmds.side();
    else if (innerWidth < 1100 && info) cmds.info();
  },
});
chrome.webview.addEventListener("message", ({ data: m }) => {
  if (m.seq) {
    let cb = callbacks.get(m.seq);
    callbacks.delete(m.seq);
    if (cb) m.error ? cb.bad(Error(m.error)) : cb.ok(m.result);
    return;
  }
  if (m.error) {
    toast(m.error);
    return;
  }
  switch (m.type) {
    case "aiProgress":
      aiProgress(m.value);
      break;
    case "init":
      version = m.version;
      fonts = m.fonts;
      $("nav").classList.toggle("acrylic", m.acrylic);
      break;
    case "album":
    case "removed":
      albumEvent(m);
      break;
    case "restored":
      restored = true;
      if (restoreSelection)
        select(scope in names || albums.has(scope) ? scope : "all", key);
      restoreSelection = false;
      break;
    case "quit":
      cancelEdit(true);
      break;
    case "queued":
      toast("편집을 마치면 요청한 사진이 열립니다");
      break;
    case "full":
      full = m.on;
      body.classList.toggle("full", full);
      if (!full) stopPlayback();
      panels();
      place();
      break;
    case "update":
      statusText = m.message;
      if ($("#status")) $("#status").textContent = statusText;
      break;
  }
});
initUI();
sidebar();
Effects.intro();
window.addEventListener("load", () => call("ready"));
