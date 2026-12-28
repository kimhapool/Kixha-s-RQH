// Edge renderer regression. Native file and encoder checks run separately in the Windows app.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const path = require("node:path");
const fs = require("node:fs");
async function run() {
  const browser = await chromium.launch({ channel: "msedge", headless: true });
  try {
    const page = await browser.newPage({
      viewport: { width: 800, height: 560 },
      reducedMotion: "reduce",
    });
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.route("**/*", (route) => {
      const file = path.basename(new URL(route.request().url()).pathname);
      const asset = path.join(__dirname, "../src/ui", file);
      if (!file || !fs.existsSync(asset)) return route.abort();
      return route.fulfill({ path: asset });
    });
    await page.addInitScript(() => {
      window.chrome.webview = {
        addEventListener() {},
        postMessage(m) {
          if (m.op === "selectObject") {
            const field = new Uint8Array(m.w * m.h);
            for (let i = 0; i < field.length; i++) {
              const d = Math.hypot(
                (i % m.w) / m.w - 0.5,
                Math.floor(i / m.w) / m.h - 0.5,
              );
              if (d > 0.12 && d < 0.35) field[i] = 255;
            }
            let s = "";
            for (let i = 0; i < field.length; i += 8192)
              s += String.fromCharCode(...field.subarray(i, i + 8192));
            callbacks.get(m.seq).ok({ field: btoa(s) });
          }
          if (m.op === "save") {
            const image = new Image();
            image.onload = () => {
              window.saved = [image.width, image.height, m.copy];
              callbacks.get(m.seq).ok(null);
            };
            image.src = "data:image/png;base64," + m.bytes;
          }
        },
      };
    });
    await page.goto("https://pixmellow.local/index.html");
    const click = (id) =>
      page.locator('[data-cmd="' + id + '"]').click({ timeout: 2500 });
    const key = (k) => page.keyboard.press(k);
    const read = (expr) => page.evaluate(expr);
    await page.evaluate(async () => {
      const img = canvas(320, 180);
      ctx(img).fillRect(0, 0, 320, 180);
      photo.src = img.toDataURL();
      await photo.decode();
      plane.hidden = false;
      valid = true;
      cur = { name: "test.png", stamp: "test" };
      fonts = ["Pretendard"];
      $("#empty").style.display = "none";
      beginEdit();
      settingsPage();
      dismiss();
    });
    // A small color chart makes duplicate effects and strength/alpha regressions observable.
    await click("tab1");
    const grades = await page.evaluate(() => {
      const c = canvas(64, 32),
        g = ctx(c),
        p = g.createImageData(64, 32);
      for (let i = 0; i < p.data.length; i += 4) {
        p.data.set(
          [
            (i >> 2) % 256,
            ((i * 17) >> 2) % 256,
            ((i * 3) >> 4) % 256,
            i % 16 === 0 ? 128 : 255,
          ],
          i,
        );
      }
      g.putImageData(p, 0, 0);
      const base = g.getImageData(0, 0, 64, 32).data;
      const signatures = new Set();
      for (const id of [...sharedFilters, ...groups.flat()]) {
        g.putImageData(p, 0, 0);
        adjust(c, state.a, id, 0);
        if (g.getImageData(0, 0, 64, 32).data.some((v, i) => v !== base[i]))
          throw Error("zero strength " + id);
        adjust(c, state.a, id, 100);
        const result = g.getImageData(0, 0, 64, 32).data;
        if (result.some((v, i) => i % 4 === 3 && v !== base[i]))
          throw Error("alpha " + id);
        if (result.every((v, i) => v === base[i]))
          throw Error("no change " + id);
        signatures.add(c.toDataURL());
      }
      return [
        categories,
        signatures.size,
        new Set(filters).size,
        groups.map((x) => x.length),
      ];
    });
    assert.deepEqual(grades, [
      ["하늘", "바다", "야경", "기타"],
      42,
      43,
      [10, 10, 10, 10],
    ]);
    for (let i = 0; i < 4; i++) {
      await click("category" + i);
      assert.deepEqual(
        await read('$$(".filters button").map(n=>n.innerText).slice(0,2)'),
        ["청량하게", "진하게"],
      );
      assert(
        await read(
          "tools.clientWidth===tools.scrollWidth && historyBack.length===0",
        ),
      );
    }
    await key("ArrowLeft");
    assert.equal(await read("filterGroup"), 2);
    await click("filter32");
    await key("ArrowDown");
    assert.equal(await read('$("#currentLook").textContent'), "가로등");
    await click("category1");
    assert.equal(await read("state.filter"), 34);
    await click("filter21");
    await click("undo");
    assert.deepEqual(await read("[state.filter,filterGroup]"), [34, 2]);
    await click("redo");
    assert.deepEqual(await read("[state.filter,filterGroup]"), [21, 1]);
    await click("filter0");
    assert.equal(await read("state.filter"), 0);
    await read("historyBack=[];historyNext=[];syncHistory()");
    console.log(
      "PASS 42 distinct effects, strength 0, alpha, 4 categories, keyboard, undo and reset",
    );
    // Cover mode must never tile or expose the base, even when rotated
    // and panned to the maximum offset. Test both orientations.
    await click("tab7");
    await page.locator("#patternFile").setInputFiles({
      name: "긴_파일명_".repeat(18) + "표면.png",
      mimeType: "image/png",
      buffer: Buffer.from(
        await page.evaluate(() => {
          const tile = canvas(128, 27),
            g = ctx(tile);
          g.fillStyle = "red";
          g.fillRect(0, 0, 64, 27);
          g.fillStyle = "blue";
          g.fillRect(64, 0, 64, 27);
          return tile.toDataURL().split(",")[1];
        }),
        "base64",
      ),
    });
    await page.waitForFunction(() => !!pattern());
    assert.equal(await read("pattern().repeat"), 2);
    assert(await read("tools.clientWidth===tools.scrollWidth"));
    assert.equal(await read("pattern().shape"), 3);
    await click("done");
    assert.equal(await read("dlg.open"), false);
    await page.locator("#gestures").focus();
    await key("Enter");
    console.log(
      "Testing AI selection via keyboard and a mask with an interior hole",
    );
    await page.waitForFunction(() => !!pattern().mask, null, { timeout: 1500 });
    assert(
      await read(
        "ctx(preview).isPointInPath(patternPath(pattern(),100,100),70,50,'evenodd')",
      ),
    );
    assert.equal(
      await read(
        "ctx(preview).isPointInPath(patternPath(pattern(),100,100),50,50,'evenodd')",
      ),
      false,
    );
    await click("undo");
    assert.equal(await read("pattern().mask"), null);
    await click("redo");
    assert(
      await read("pattern().mask && tools.clientWidth===tools.scrollWidth"),
    );
    await click("shape1");
    const probe = await page.evaluate(() => {
      const op = pattern(),
        results = [];
      op.light = 0;
      for (const ratio of [
        [0.1, 0.1, 0.8, 0.8],
        [0.4, 0.1, 0.2, 0.8],
      ])
        for (const projection of [0, 1, 2])
          for (const turn of [0, 33, 90, -159]) {
            Object.assign(op, {
              rect: ratio,
              turn,
              projection,
              dx: turn ? 2 : 0,
              dy: turn ? -2 : 0,
            });
            const c = renderImage(320),
              d = ctx(c).getImageData(0, 0, 320, 180).data;
            let holes = 0,
              leaks = 0,
              changes = 0,
              last;
            for (let y = 0; y < 180; y++)
              for (let x = 0; x < 320; x++) {
                const i = (y * 320 + x) * 4,
                  filled = d[i] + d[i + 2] > 100;
                const inside =
                  x + 0.5 >= ratio[0] * 320 &&
                  x + 0.5 < (ratio[0] + ratio[2]) * 320 &&
                  y >= 18 &&
                  y < 162;
                if (inside && !filled) holes++;
                if (!inside && filled) leaks++;
                if (inside && y === 90 && !turn) {
                  const color = d[i] > d[i + 2];
                  if (last !== undefined && last !== color) changes++;
                  last = color;
                }
              }
            results.push([holes, leaks, turn ? 0 : changes]);
          }
      return results;
    });
    assert(
      probe.length === 24 &&
        probe.every(
          ([holes, leaks, changes]) => !holes && !leaks && changes <= 1,
        ),
      JSON.stringify(probe),
    );
    await click("repeat1");
    await click("undo");
    assert.equal(await read("pattern().repeat"), 2);
    await click("removePattern");
    await read("historyBack=[];historyNext=[];syncHistory()");
    console.log(
      "PASS 24 cover cases, two region shapes, rotation, pan, long name, undo",
    );
    await click("tab4");
    await page.locator("#text").fill("선명한 글자");
    await key("Control+s");
    assert.equal(await read('$("#saveEdge").value'), "3840");
    await key("Shift+Tab");
    assert.equal(await read("document.activeElement.id"), "saveEdge");
    await key("ArrowDown");
    assert.equal(await read('$("#saveEdge").value'), "320");
    await click("saveCopy");
    await page.waitForFunction(() => window.saved && !busy);
    assert.deepEqual(await read("saved"), [320, 180, true]);
    await read("window.saved=null");
    await key("Control+Shift+s");
    await page.waitForFunction(() => window.saved && !busy);
    assert.deepEqual(await read("saved"), [3840, 2160, true]);
    await click("tab6");
    await page.locator("#width").fill("960");
    await click("applySize");
    assert.equal(await read("saveSizes().preferred"), 960);
    await click("undo");
    assert.equal(await read("saveSizes().preferred"), 3840);
    await click("redo");
    assert.equal(await read("saveSizes().preferred"), 960);
    await click("done");
    assert.equal(await read('$("#saveEdge")'), null);
    assert.match(await read("dlg.innerText"), /960 × 540 px/);
    await key("Escape");
    await page.waitForFunction(() => !dlg.open);
    await click("undo");
    await click("undo");
    assert.equal(await read("saveSizes().preferred"), 320);
    await click("applySize");
    await read(
      'opAdd({type:"pen",mode:0,size:1,color:"#fff",points:[[0,0],[1,1]]})',
    );
    assert.equal(await read("saveSizes().preferred"), 320);
    assert.deepEqual(errors, []);
    console.log(
      "PASS keyboard, save + copy sizes, explicit resize, history, no page errors",
    );
  } finally {
    await browser.close();
  }
}
run().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
