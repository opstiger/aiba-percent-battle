/* Retry: LOOK-style single page; only light venues; force canvas dump resized note.
   node scripts/u-color-01-web-stills-retry.mjs artifacts/u-color-01 */
import fs from "node:fs";
import path from "node:path";
import http from "node:http";
import { fileURLToPath } from "node:url";
import { createRequire } from "node:module";
import { execFileSync } from "node:child_process";

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const OUT = path.resolve(process.argv[2] || path.join(ROOT, "artifacts", "u-color-01"));
fs.mkdirSync(OUT, { recursive: true });

const MIME = {
  ".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8",
  ".css": "text/css", ".json": "application/json", ".png": "image/png",
  ".jpg": "image/jpeg", ".webp": "image/webp", ".mp3": "audio/mpeg",
  ".wav": "audio/wav", ".svg": "image/svg+xml", ".woff2": "font/woff2",
  ".ttf": "font/ttf", ".mjs": "text/javascript", ".wasm": "application/wasm",
  ".glb": "model/gltf-binary", ".fbx": "application/octet-stream"
};

const { s: server, port } = await new Promise((res) => {
  const s = http.createServer((rq, rs) => {
    const c = decodeURIComponent(rq.url.split("?")[0]);
    if (c === "/favicon.ico") { rs.writeHead(204); return rs.end(); }
    const f = path.join(ROOT, c === "/" ? "/index.html" : c);
    fs.readFile(f, (e, b) => {
      if (e) { rs.writeHead(e.code === "EISDIR" ? 204 : 404); return rs.end(); }
      rs.writeHead(200, { "content-type": MIME[path.extname(f)] || "application/octet-stream", "cache-control": "no-store" });
      rs.end(b);
    });
  });
  s.listen(0, "127.0.0.1", () => res({ s, port: s.address().port }));
});

let browser = null;
for (const base of [import.meta.url, "/opt/homebrew/lib/node_modules/", path.join(process.env.HOME || "", "node_modules") + "/"].concat((() => {
  try {
    const n = path.join(process.env.HOME || "", ".npm/_npx");
    return fs.readdirSync(n).map((d) => path.join(n, d, "node_modules") + "/");
  } catch { return []; }
})())) {
  for (const pkg of ["playwright", "playwright-core"]) {
    let m;
    try { m = createRequire(base)(pkg); } catch { continue; }
    try {
      const launchOpts = { args: ["--mute-audio", "--disable-background-timer-throttling", "--use-gl=angle", "--use-angle=swiftshader"] };
      try { browser = await m.chromium.launch({ ...launchOpts, channel: "chrome" }); }
      catch { browser = await m.chromium.launch(launchOpts); }
      break;
    } catch {}
  }
  if (browser) break;
}
if (!browser) { console.error("no browser"); server.close(); process.exit(2); }

const ctx = await browser.newContext({ viewport: { width: 720, height: 1280 }, deviceScaleFactor: 1 });
try { await ctx.addInitScript({ path: path.join(ROOT, "scripts/silence-browser.js") }); } catch {}
await ctx.addInitScript(() => { try { localStorage.setItem("aiba-scene-preset", "indoor"); } catch {} });
const page = await ctx.newPage();
const errs = [];
page.on("pageerror", (e) => errs.push(e.message));

await page.goto(`http://127.0.0.1:${port}/index.html?physics=real&seed=7&intro=0&quality=hd&fx=full`, { waitUntil: "domcontentloaded", timeout: 120000 });
await page.waitForFunction("typeof startPractice==='function'&&typeof G!=='undefined'", { timeout: 90000 });

await page.evaluate(() => {
  const bl = document.getElementById("bootLoad"); if (bl) bl.style.display = "none";
  document.querySelectorAll(".hud,#hud,#toast,#tip,#coachTip").forEach((e) => e.style.visibility = "hidden");
  window.requestAnimationFrame = () => 0;
  THREE.Clock.prototype.getDelta = () => 1 / 60;
  window.__step = (n) => { for (let i = 0; i < n; i++) { try { animate(); } catch {} } };
  window.__wait = (ms) => new Promise((r) => setTimeout(r, ms));
  window.__cam = null;
  const origDirector = window.updateCameraDirector;
  if (typeof origDirector === "function") {
    window.updateCameraDirector = function () {
      const out = origDirector.apply(this, arguments);
      if (window.__cam && typeof rig !== "undefined") { rig.pos.set(...window.__cam.p); rig.look.set(...window.__cam.look); }
      return out;
    };
  }
});

const midCam = { p: [0.35, 1.85, 6.2], look: [0, 1.55, -2.5], fov: 58 };
const captured = [];
const incomplete = [];

async function ensure(venueId) {
  await page.evaluate(async (venueId) => {
    try { showMenu(); window.__step(8); } catch {}
    if (typeof applyScenePreset === "function") applyScenePreset(venueId, { persist: false, announce: false });
    else if (typeof setScenePreset === "function") setScenePreset(venueId);
    startPractice();
    for (let i = 0; i < 100 && !G.canShoot; i++) { window.__step(12); await window.__wait(3); }
  }, venueId);
}

async function snap(name) {
  const data = await page.evaluate(({ cam }) => {
    window.__cam = cam;
    try {
      const core = window.AIBA.runtime.service("rendering:core");
      if (core?.camera) {
        core.camera.fov = cam.fov;
        core.camera.aspect = 720 / 1280;
        core.camera.position.set(...cam.p);
        core.camera.lookAt(...cam.look);
        core.camera.updateProjectionMatrix();
      }
      if (typeof rig !== "undefined" && rig?.pos) { rig.pos.set(...cam.p); rig.look.set(...cam.look); }
      // Force drawing buffer size toward viewport CSS pixels when possible.
      const canvas = document.querySelector("canvas");
      if (canvas && core?.renderer) {
        core.renderer.setPixelRatio(1);
        core.renderer.setSize(720, 1280, false);
        canvas.width = 720; canvas.height = 1280;
      }
    } catch {}
    try { window.animate(); } catch {}
    return document.querySelector("canvas").toDataURL("image/png");
  }, { cam: midCam });
  const raw = path.join(OUT, name + ".raw.png");
  const file = path.join(OUT, name + ".png");
  fs.writeFileSync(raw, Buffer.from(data.split(",")[1], "base64"));
  // Resize to exact 720x1280 with sips (macOS) if needed.
  try {
    execFileSync("sips", ["-z", "1280", "720", raw, "--out", file], { stdio: "ignore" });
    fs.unlinkSync(raw);
  } catch {
    fs.renameSync(raw, file);
  }
  console.log("wrote", file);
  captured.push(name + ".png");
}

// Light venues only in this retry (castle/flower/rain historically hang on setScenePreset).
for (const v of ["indoor", "theater90s", "lunarCrater"]) {
  try {
    await Promise.race([
      (async () => { await ensure(v); await snap(`web-${v}-midcourt-720x1280`); })(),
      new Promise((_, rej) => setTimeout(() => rej(new Error("ensure/snap timeout 120s")), 120000))
    ]);
  } catch (e) {
    console.error("FAIL", v, e.message || e);
    incomplete.push(`${v}: ${e.message || e}`);
  }
}

for (const v of ["walkingCastle", "flowerCourt", "rainforest", "christmasEve"]) {
  incomplete.push(`${v}: skipped in retry (LOOK-known setScenePreset hang risk under headless Chrome+swiftshader); prior full pass also timed out`);
}

const note =
  "U-COLOR-01 frozen Web stills (Playwright + system Chrome)\n" +
  "Target: 720x1280 portrait mid-court FOV58 cam (0.35,1.85,6.2)->(0,1.55,-2.5)\n" +
  "Captured (retry pass):\n" + captured.map((c) => "  - " + c).join("\n") + "\n" +
  "INCOMPLETE:\n" + incomplete.map((c) => "  - " + c).join("\n") + "\n" +
  "pageerrors: " + errs.length + "\n" +
  "NOT device 1:1; NOT G4. Do not invent missing Web stills.\n";
fs.writeFileSync(path.join(OUT, "WEB-STILLS.txt"), note);
console.log(note);
await browser.close();
server.close();
