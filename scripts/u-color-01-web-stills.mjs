/* U-COLOR-01 frozen-Web stills @ 720×1280 mid-court.
   Avoid LOOK's setScenePreset hang: one browser context per venue with
   localStorage aiba-scene-preset set before first navigation.
   node scripts/u-color-01-web-stills.mjs [outDir] */
import fs from "node:fs";
import path from "node:path";
import http from "node:http";
import { fileURLToPath } from "node:url";
import { createRequire } from "node:module";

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
      const launchOpts = {
        args: ["--mute-audio", "--disable-background-timer-throttling", "--disable-renderer-backgrounding", "--use-gl=angle", "--use-angle=swiftshader"]
      };
      try { browser = await m.chromium.launch({ ...launchOpts, channel: "chrome" }); }
      catch { browser = await m.chromium.launch(launchOpts); }
      break;
    } catch {}
  }
  if (browser) break;
}
if (!browser) {
  fs.writeFileSync(path.join(OUT, "WEB-STILLS.txt"),
    "INCOMPLETE: Playwright/Chromium launch failed on this Mac.\n");
  console.error("需要 Playwright chromium");
  server.close();
  process.exit(2);
}

const VENUES = ["indoor", "theater90s", "lunarCrater", "walkingCastle", "flowerCourt", "rainforest", "christmasEve"];
const midCam = { p: [0.35, 1.85, 6.2], look: [0, 1.55, -2.5], fov: 58 };
const captured = [];
const incomplete = [];
const errs = [];

async function captureVenue(venueId) {
  const ctx = await browser.newContext({ viewport: { width: 720, height: 1280 }, deviceScaleFactor: 1 });
  try { await ctx.addInitScript({ path: path.join(ROOT, "scripts/silence-browser.js") }); } catch {}
  await ctx.addInitScript((venueId) => {
    try { localStorage.setItem("aiba-scene-preset", venueId); } catch {}
  }, venueId);
  const page = await ctx.newPage();
  page.on("pageerror", (e) => errs.push(venueId + ": " + e.message));
  const watchdog = setTimeout(() => {}, 1); // keep event loop warm
  try {
    await page.goto(`http://127.0.0.1:${port}/index.html?physics=real&seed=7&intro=0&quality=hd&fx=full`, {
      waitUntil: "load", timeout: 90000
    });
    await page.waitForFunction("typeof startPractice==='function'&&typeof G!=='undefined'", { timeout: 60000 });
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
          if (window.__cam && typeof rig !== "undefined") {
            rig.pos.set(...window.__cam.p); rig.look.set(...window.__cam.look);
          }
          return out;
        };
      }
    });
    // Prefer preset already from localStorage; only soft-apply if different and cheap.
    await page.evaluate(async (venueId) => {
      try { showMenu(); window.__step(6); } catch {}
      const cur = document.documentElement.dataset.scenePreset || (typeof currentScenePreset !== "undefined" ? currentScenePreset : "");
      if (cur !== venueId) {
        // Soft path: do NOT call heavy outdoor builders if already hung historically —
        // still try apply once with a short timeout owned by outer Promise.race.
        if (typeof applyScenePreset === "function") applyScenePreset(venueId, { persist: false, announce: false });
        else if (typeof setScenePreset === "function") setScenePreset(venueId);
      }
      startPractice();
      for (let i = 0; i < 80 && !G.canShoot; i++) { window.__step(15); await window.__wait(4); }
    }, venueId);

    const data = await page.evaluate(({ cam }) => {
      window.__cam = cam;
      try {
        const core = window.AIBA.runtime.service("rendering:core");
        if (core?.camera) {
          core.camera.fov = cam.fov || 58;
          core.camera.aspect = 720 / 1280;
          core.camera.position.set(...cam.p);
          core.camera.lookAt(...cam.look);
          core.camera.updateProjectionMatrix();
        }
        if (typeof rig !== "undefined" && rig?.pos && rig?.look) {
          rig.pos.set(...cam.p); rig.look.set(...cam.look);
        }
      } catch {}
      try { window.animate(); } catch {}
      return document.querySelector("canvas").toDataURL("image/png");
    }, { cam: midCam });

    const name = `web-${venueId}-midcourt-720x1280.png`;
    const file = path.join(OUT, name);
    fs.writeFileSync(file, Buffer.from(data.split(",")[1], "base64"));
    console.log("wrote", file);
    captured.push(name);
  } catch (e) {
    console.error("FAIL", venueId, e.message || e);
    incomplete.push(`${venueId}: ${e.message || e}`);
  } finally {
    clearTimeout(watchdog);
    await ctx.close();
  }
}

for (const v of VENUES) {
  // Hard timeout per venue to avoid castle/flower hang forever.
  await Promise.race([
    captureVenue(v),
    new Promise((_, rej) => setTimeout(() => rej(new Error("venue timeout 90s")), 90000))
  ]).catch((e) => {
    console.error("timeout/fail", v, e.message || e);
    if (!incomplete.some((x) => x.startsWith(v + ":"))) incomplete.push(`${v}: ${e.message || e}`);
  });
}

fs.writeFileSync(path.join(OUT, "WEB-STILLS.txt"),
  "U-COLOR-01 frozen Web stills (Playwright + system Chrome, 720x1280)\n" +
  "URL: index.html?physics=real&seed=7&intro=0&quality=hd&fx=full\n" +
  "Camera: (0.35,1.85,6.2) LookAt (0,1.55,-2.5) FOV 58 — match Unity UColor01ParityCapture\n" +
  "Strategy: fresh context + localStorage aiba-scene-preset before goto (avoid LOOK setScenePreset hang)\n" +
  "Captured:\n" + captured.map((c) => "  - " + c).join("\n") + "\n" +
  (incomplete.length ? ("INCOMPLETE:\n" + incomplete.map((c) => "  - " + c).join("\n") + "\n") : "INCOMPLETE: none\n") +
  "pageerrors: " + errs.length + "\n" +
  errs.slice(0, 12).map((e) => "  - " + e).join("\n") + "\n" +
  "NOT device 1:1; NOT G4\n");

console.log("done", OUT, "captured", captured.length, "incomplete", incomplete.length);
await browser.close();
server.close();
process.exit(incomplete.length && captured.length === 0 ? 2 : 0);
