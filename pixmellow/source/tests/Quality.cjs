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
      valid = true;
      cur = { name: "test.png", stamp: "test" };
      fonts = ["Pretendard"];
      $("#empty").style.display = "none";
      beginEdit();
      settingsPage();
      dismiss();
    });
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
