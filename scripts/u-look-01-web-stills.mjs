/* U-LOOK-01 frozen-Web stills @ 720×1280. Run:
   node scripts/u-look-01-web-stills.mjs [outDir]
   Mirrors Unity ULook01ParityCapture cameras for ball + hoop 45°. */
import fs from "node:fs";
import path from "node:path";
import http from "node:http";
import { fileURLToPath } from "node:url";
import { createRequire } from "node:module";

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const OUT = path.resolve(process.argv[2] || path.join(ROOT, "artifacts", "u-look-01"));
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
      // Prefer system Chrome when Playwright's bundled Chromium is missing.
      try { browser = await m.chromium.launch({ ...launchOpts, channel: "chrome" }); }
      catch { browser = await m.chromium.launch(launchOpts); }
      break;
    } catch {}
  }
  if (browser) break;
}
if (!browser) {
  fs.writeFileSync(path.join(OUT, "WEB-STILLS.txt"),
    "INCOMPLETE: Playwright/Chromium launch failed on this Mac.\n" +
    "Unity stills may still exist; Web paired originals were not captured.\n");
  console.error("需要 Playwright chromium");
  server.close();
  process.exit(2);
}

const ctx = await browser.newContext({ viewport: { width: 720, height: 1280 }, deviceScaleFactor: 1 });
try { await ctx.addInitScript({ path: path.join(ROOT, "scripts/silence-browser.js") }); } catch {}
const page = await ctx.newPage();
const errs = [];
page.on("pageerror", (e) => errs.push(e.message));

await page.goto(`http://127.0.0.1:${port}/index.html?physics=real&seed=7&intro=0&quality=hd`, { waitUntil: "load", timeout: 90000 });
await page.waitForFunction("typeof startPractice==='function'&&typeof G!=='undefined'", { timeout: 60000 });

await page.evaluate(() => {
  const core = window.AIBA.runtime.service("rendering:core");
  const r = core.renderer, orig = r.render.bind(r);
  window.__cam = null;
  const origDirector = window.updateCameraDirector;
  window.updateCameraDirector = function () {
    const out = origDirector.apply(this, arguments);
    if (window.__cam) { rig.pos.set(...window.__cam.p); rig.look.set(...window.__cam.look); }
    return out;
  };
  r.render = (sc, cam) => orig(sc, cam);
  const bl = document.getElementById("bootLoad"); if (bl) bl.style.display = "none";
  document.querySelectorAll(".hud,#hud,#toast,#tip,#coachTip").forEach((e) => e.style.visibility = "hidden");
  window.requestAnimationFrame = () => 0;
  THREE.Clock.prototype.getDelta = () => 1 / 60;
  window.__step = (n) => { for (let i = 0; i < n; i++) { try { animate(); } catch {} } };
  window.__wait = (ms) => new Promise((r) => setTimeout(r, ms));
});

async function ensurePractice(venueId) {
  await page.evaluate(async (venueId) => {
    try { showMenu(); window.__step(10); } catch {}
    if (typeof setScenePreset === "function") setScenePreset(venueId);
    else if (typeof applyScenePreset === "function") applyScenePreset(venueId);
    else if (window.currentScenePreset !== undefined) {
      try { currentScenePreset = venueId; if (typeof rebuildScene === "function") rebuildScene(); } catch {}
    }
    startPractice();
    for (let i = 0; i < 120 && !G.canShoot; i++) { window.__step(20); await window.__wait(4); }
    // Hold a visible ball near rim for close-ups when possible.
    try {
      if (typeof syncBallVenue === "function") syncBallVenue(venueId);
      if (ball && ball.mesh) {
        ball.mesh.visible = true;
        ball.mesh.position.set(0.05, 2.55, -6.6);
      } else if (typeof matBall !== "undefined" && typeof ballGeo !== "undefined") {
        // no-op; scene already has balls
      }
    } catch {}
  }, venueId);
}

async function snapPng(name, cam) {
  const data = await page.evaluate(({ cam }) => {
    window.__cam = cam;
    // Match Unity ULook01ParityCapture FOV roughly via camera.fov when possible.
    try {
      const core = window.AIBA.runtime.service("rendering:core");
      if (core?.camera) {
        core.camera.fov = cam.fov || 40;
        core.camera.aspect = 720 / 1280;
        core.camera.updateProjectionMatrix();
      }
    } catch {}
    window.animate();
    return document.querySelector("canvas").toDataURL("image/png");
  }, { cam });
  const file = path.join(OUT, name + ".png");
  fs.writeFileSync(file, Buffer.from(data.split(",")[1], "base64"));
  console.log("wrote", file);
}

// Cameras matched to Unity capture (HoopCenter ≈ 0,3.05,-8)
const hoopCam = { p: [0.95, 3.20, -6.85], look: [0, 2.93, -8.0], fov: 40 };
const ballCam = { p: [0.47, 2.65, -6.05], look: [0.05, 2.55, -6.6], fov: 34 };

await ensurePractice("indoor");
await snapPng("web-indoor-ball-closeup-720x1280", ballCam);
await snapPng("web-indoor-hoop-net-45-720x1280", hoopCam);

await ensurePractice("theater90s");
await snapPng("web-theater90s-hoop-net-45-720x1280", hoopCam);

await ensurePractice("walkingCastle");
await snapPng("web-walkingCastle-hoop-chain-45-720x1280", hoopCam);

await ensurePractice("flowerCourt");
await snapPng("web-flowerCourt-hoop-chain-45-720x1280", hoopCam);

fs.writeFileSync(path.join(OUT, "WEB-STILLS.txt"),
  "U-LOOK-01 frozen Web stills (Playwright, 720x1280)\n" +
  "URL: index.html?physics=real&seed=7&intro=0&quality=hd\n" +
  "Cameras matched to Unity ULook01ParityCapture (hoop + ball).\n" +
  "Venues: indoor, theater90s, walkingCastle, flowerCourt\n" +
  "pageerrors: " + errs.length + "\n" +
  errs.slice(0, 8).map((e) => "  - " + e).join("\n") + "\n");

console.log("done", OUT, "errs", errs.length);
await browser.close();
server.close();
