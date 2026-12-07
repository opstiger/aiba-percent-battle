/* FZ-03 reproducible muted visual & animation-event capture script.
 * Usage:
 *   node tools/capture-fz03.mjs [--out artifacts/fz-03] [--save-telemetry docs/migration/fz-03-telemetry.json]
 * Env:
 *   AIBA_PLAYWRIGHT: optional path to node_modules containing playwright
 *   AIBA_CHROME_CHANNEL: optional browser channel (default "chrome")
 */
import http from "node:http";
import fs from "node:fs";
import fsp from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { createRequire } from "node:module";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, "..");
const SILENCE_SCRIPT = path.join(ROOT, "scripts/silence-browser.js");
const SEED = 20261203;
const TARGET_HOLD_MS = 360;

function argValue(flag, fallback) {
  const idx = process.argv.indexOf(flag);
  return idx >= 0 && process.argv[idx + 1] ? process.argv[idx + 1] : fallback;
}

const OUT_DIR = path.resolve(ROOT, argValue("--out", "artifacts/fz-03"));
const TELEMETRY_OUT = argValue("--save-telemetry", "");

function loadPlaywright() {
  const candidates = [
    process.env.AIBA_PLAYWRIGHT,
    path.join(ROOT, "node_modules"),
    "/opt/homebrew/lib/node_modules",
    import.meta.url,
  ].filter(Boolean);
  for (const base of candidates) {
    try {
      const req = createRequire(base.endsWith(".mjs") || base.endsWith(".js") ? base : path.join(base, "_"));
      return req("playwright");
    } catch (_) {}
  }
  throw new Error("Playwright not found. Set AIBA_PLAYWRIGHT to a node_modules path containing playwright.");
}

const { chromium } = loadPlaywright();

const MIME = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript; charset=utf-8",
  ".mjs": "application/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".webp": "image/webp",
  ".svg": "image/svg+xml",
  ".glb": "model/gltf-binary",
  ".hdr": "application/octet-stream",
  ".mp3": "audio/mpeg",
  ".wav": "audio/wav",
  ".ogg": "audio/ogg",
  ".wasm": "application/wasm",
  ".woff2": "font/woff2",
};

function startServer() {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const urlPath = decodeURIComponent((req.url || "/").split("?")[0]);
      const rel = urlPath === "/" ? "index.html" : urlPath.replace(/^\/+/, "");
      const filePath = path.join(ROOT, rel);
      if (!filePath.startsWith(ROOT) || !fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
        res.writeHead(404);
        res.end("Not found");
        return;
      }
      const ext = path.extname(filePath).toLowerCase();
      res.writeHead(200, { "Content-Type": MIME[ext] || "application/octet-stream" });
      fs.createReadStream(filePath).pipe(res);
    });
    server.listen(0, "127.0.0.1", () => {
      const { port } = server.address();
      resolve({ server, origin: `http://127.0.0.1:${port}` });
    });
  });
}

async function saveDataUrl(dataUrl, filePath) {
  const b64 = dataUrl.split(",")[1];
  await fsp.writeFile(filePath, Buffer.from(b64, "base64"));
}

async function openMutedContext(browser, origin, opts) {
  const context = await browser.newContext(opts);
  await context.addInitScript({ path: SILENCE_SCRIPT });
  await context.route("**/*", (route) => {
    const u = new URL(route.request().url());
    return u.origin === origin || u.protocol === "data:" || u.protocol === "blob:"
      ? route.continue()
      : route.abort();
  });
  return context;
}

async function captureEventSnapshot(page, prefix, eventMeta) {
  const data = await page.evaluate((meta) => {
    const p = player.g.position.clone();
    const yaw = player.g.rotation.y;
    const fwd = new THREE.Vector3(Math.sin(yaw), 0, Math.cos(yaw)).normalize();
    const right = new THREE.Vector3(Math.cos(yaw), 0, -Math.sin(yaw)).normalize();

    const tripoRoot = (typeof AIBATripo !== "undefined" && AIBATripo.root) ? AIBATripo.root : null;
    const bones = {};
    let meshMinY = null, meshMaxY = null, meshWidthX = null, meshDepthZ = null;
    if (tripoRoot) {
      tripoRoot.updateMatrixWorld(true);
      const box = new THREE.Box3().setFromObject(tripoRoot);
      meshMinY = +box.min.y.toFixed(4);
      meshMaxY = +box.max.y.toFixed(4);
      meshWidthX = +(box.max.x - box.min.x).toFixed(3);
      meshDepthZ = +(box.max.z - box.min.z).toFixed(3);
      tripoRoot.traverse((o) => {
        if (!o.isBone) return;
        const n = o.name.replace(/^mixamorig\d*:?/, "");
        if (["RightHand", "LeftHand", "RightHandMiddle1", "LeftHandMiddle1", "RightFoot", "LeftFoot", "RightToeBase", "LeftToeBase"].includes(n)) {
          const wp = new THREE.Vector3();
          o.getWorldPosition(wp);
          bones[n] = [+wp.x.toFixed(4), +wp.y.toFixed(4), +wp.z.toFixed(4)];
        }
      });
    }

    // Active ball position: held pBall when visible, otherwise latest in-flight ball in balls[]
    const ballWorld = new THREE.Vector3();
    let ballSource = "none";
    if (pBall.visible) {
      pBall.getWorldPosition(ballWorld);
      ballSource = "pBall(held)";
    } else if (typeof balls !== "undefined" && balls.length > 0) {
      balls[balls.length - 1].mesh.getWorldPosition(ballWorld);
      ballSource = `balls[${balls.length - 1}](in-flight)`;
    }

    const dist3 = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
    const bArr = [ballWorld.x, ballWorld.y, ballWorld.z];
    const rHand = bones.RightHandMiddle1 || bones.RightHand || null;
    const lHand = bones.LeftHandMiddle1 || bones.LeftHand || null;
    const rightHandToBallCenter = (rHand && ballSource !== "none") ? +dist3(rHand, bArr).toFixed(4) : null;
    const leftHandToBallCenter = (lHand && ballSource !== "none") ? +dist3(lHand, bArr).toFixed(4) : null;
    const rightHandToBallSurface = rightHandToBallCenter !== null ? +(rightHandToBallCenter - BALL_RADIUS).toFixed(4) : null;
    const leftHandToBallSurface = leftHandToBallCenter !== null ? +(leftHandToBallCenter - BALL_RADIUS).toFixed(4) : null;

    const orig = { pos: camera.position.clone(), quat: camera.quaternion.clone(), fov: camera.fov };
    const renderView = (pos, lookAt, fov) => {
      if (pos) {
        camera.fov = fov;
        camera.updateProjectionMatrix();
        camera.position.copy(pos);
        camera.lookAt(lookAt);
        camera.updateMatrixWorld(true);
      }
      if (typeof AIBAFloorReflect !== "undefined" && AIBAFloorReflect.render) AIBAFloorReflect.render(0);
      renderer.render(scene, camera);
      return renderer.domElement.toDataURL("image/png");
    };

    const target = new THREE.Vector3(p.x, p.y + 0.98, p.z);
    const out = {};
    try {
      out.match = renderView(null, null, orig.fov);
      out.front = renderView(new THREE.Vector3(p.x + fwd.x * 3.2, p.y + 1.1, p.z + fwd.z * 3.2), target, 42);
      // Unobstructed full-body side (-right is opposite of the ball rack)
      out.side_clear = renderView(new THREE.Vector3(p.x - right.x * 3.6, p.y + 0.98, p.z - right.z * 3.6), target, 44);
    } finally {
      camera.position.copy(orig.pos);
      camera.quaternion.copy(orig.quat);
      camera.fov = orig.fov;
      camera.updateProjectionMatrix();
      camera.updateMatrixWorld(true);
    }

    return {
      images: out,
      telemetry: {
        ...meta,
        gameState: G.state,
        canShoot: !!G.canShoot,
        pBallVisible: !!pBall.visible,
        pendingRelease: !!(player.shot && player.shot.pendingRelease),
        ballsCount: typeof balls !== "undefined" ? balls.length : 0,
        ballSource,
        playerPos: [+p.x.toFixed(4), +p.y.toFixed(4), +p.z.toFixed(4)],
        ballPos: [+ballWorld.x.toFixed(4), +ballWorld.y.toFixed(4), +ballWorld.z.toFixed(4)],
        rightHandToBallCenter,
        rightHandToBallSurface,
        leftHandToBallCenter,
        leftHandToBallSurface,
        leftFootY: bones.LeftFoot ? bones.LeftFoot[1] : null,
        rightFootY: bones.RightFoot ? bones.RightFoot[1] : null,
        leftToeY: bones.LeftToeBase ? bones.LeftToeBase[1] : null,
        rightToeY: bones.RightToeBase ? bones.RightToeBase[1] : null,
        meshMinY,
        meshMaxY,
        meshWidthX,
        meshDepthZ,
        modelId: AIBATripo.modelId,
      },
    };
  }, eventMeta);

  await saveDataUrl(data.images.match, path.join(OUT_DIR, `${prefix}_match.png`));
  await saveDataUrl(data.images.front, path.join(OUT_DIR, `${prefix}_front.png`));
  await saveDataUrl(data.images.side_clear, path.join(OUT_DIR, `${prefix}_side_clear.png`));
  return data.telemetry;
}

async function main() {
  await fsp.mkdir(OUT_DIR, { recursive: true });
  const { server, origin } = await startServer();
  const browser = await chromium.launch({
    channel: process.env.AIBA_CHROME_CHANNEL || "chrome",
    args: ["--mute-audio", "--enable-unsafe-swiftshader"],
  });

  const report = {
    baselineSha: "71d350909d13859c5ad2626d4e6cedce5ad33c3c",
    version: "v2.49.16",
    seed: SEED,
    targetHoldMs: TARGET_HOLD_MS,
    mutedVerified: false,
    rimGeometry: {
      centerlineRadiusM: 0.30,
      tubeRadiusM: 0.035,
      innerRadiusM: 0.265,
      innerDiameterM: 0.530,
      outerDiameterM: 0.670,
      ballRadiusM: 0.160,
    },
    venueViews: {},
    characters: {},
    iphonePortrait: {},
  };

  try {
    const ctx = await openMutedContext(browser, origin, {
      viewport: { width: 1152, height: 704 },
      deviceScaleFactor: 1,
    });
    const page = await ctx.newPage();
    await page.goto(`${origin}/index.html?intro=0&seed=${SEED}&scene=indoor`, { waitUntil: "domcontentloaded" });
    await page.waitForFunction(() => window.BOOT_READY && typeof G !== "undefined" && G.state === "menu", null, { timeout: 20000 });
    report.mutedVerified = await page.evaluate(() => !!window.__connectPatched);

    await page.locator('button.quickPlay[onclick*="contest"]').first().evaluate((b) => b.click());
    await page.locator('button[onclick="pickDiff(\'easy\')"]').evaluate((b) => b.click());
    await page.locator('button[onclick="startPractice()"]:visible').evaluate((b) => b.click());
    await page.waitForFunction(() => G.state === "round" && G.canShoot && pBall.visible && !passing, null, { timeout: 25000 });
    await page.evaluate(() => {
      applyScenePreset("indoor", { persist: false });
      setCameraMode(1, { silent: true });
    });

    // Venue views
    const venueShots = await page.evaluate(() => {
      const orig = { pos: camera.position.clone(), quat: camera.quaternion.clone(), fov: camera.fov };
      const views = [
        { name: "venue_indoor_arc", pos: [0, 3.3, 4.8], look: [0, 2.45, -8], fov: 62 },
        { name: "venue_indoor_corner", pos: [-6.6, 3.4, 2.2], look: [0, 2.45, -8], fov: 62 },
        { name: "venue_indoor_hoop_side", pos: [4.2, 2.9, -6.2], look: [0, 2.8, -8.3], fov: 48 },
      ];
      const imgs = {};
      const metrics = {};
      try {
        for (const v of views) {
          camera.fov = v.fov;
          camera.updateProjectionMatrix();
          camera.position.set(...v.pos);
          camera.lookAt(...v.look);
          camera.updateMatrixWorld(true);
          if (typeof AIBAFloorReflect !== "undefined" && AIBAFloorReflect.render) AIBAFloorReflect.render(0);
          renderer.info.autoReset = false;
          renderer.info.reset();
          renderer.render(scene, camera);
          imgs[v.name] = renderer.domElement.toDataURL("image/png");
          metrics[v.name] = { calls: renderer.info.render.calls, triangles: renderer.info.render.triangles, camPos: v.pos, lookAt: v.look, fov: v.fov };
        }
      } finally {
        camera.position.copy(orig.pos);
        camera.quaternion.copy(orig.quat);
        camera.fov = orig.fov;
        camera.updateProjectionMatrix();
        camera.updateMatrixWorld(true);
      }
      return { imgs, metrics };
    });
    for (const [k, dataUrl] of Object.entries(venueShots.imgs)) {
      await saveDataUrl(dataUrl, path.join(OUT_DIR, `${k}.png`));
    }
    report.venueViews = venueShots.metrics;

    // Event-calibrated captures for 3 body types
    const charIds = argValue("--characters", "star30,nvidia23,husky")
      .split(",")
      .map((id) => id.trim())
      .filter(Boolean);
    for (const id of charIds) {
      await page.evaluate((cid) => {
        const star = LEGENDS.find((e) => e.id === cid);
        G.myStar = star;
        G.myNum = star.num;
        applyStarStyle(player, star);
      }, id);
      await page.waitForFunction((cid) => AIBATripo.ready && AIBATripo.modelId === cid, id, { timeout: 20000 });
      await page.waitForFunction(() => G.state === "round" && G.canShoot && pBall.visible && !passing, null, { timeout: 15000 });

      // 1. Ready event
      const ready = await captureEventSnapshot(page, `${id}_01_ready`, { event: "ready", tSinceKeyupMs: null });

      // 2. Clean uninterrupted hold -> release (NO screenshot during hold!)
      const holdInfo = await page.evaluate((holdMs) => new Promise((resolve) => {
        const prevBalls = typeof balls !== "undefined" ? balls.length : 0;
        const tDown = performance.now();
        dispatchEvent(new KeyboardEvent("keydown", { code: "Space", bubbles: true }));
        const step = () => {
          const elapsed = performance.now() - tDown;
          if (elapsed >= holdMs) {
            const tUp = performance.now();
            dispatchEvent(new KeyboardEvent("keyup", { code: "Space", bubbles: true }));
            resolve({ actualHoldMs: +(tUp - tDown).toFixed(1), tUp, prevBalls });
          } else {
            requestAnimationFrame(step);
          }
        };
        requestAnimationFrame(step);
      }), TARGET_HOLD_MS);

      // 3. Set-point / pendingRelease (captured while pBall is still held in hands after keyup)
      const setPointMs = await page.evaluate((tUp) => +(performance.now() - tUp).toFixed(1), holdInfo.tUp);
      const set_point = await captureEventSnapshot(page, `${id}_02_set_point`, {
        event: "set_point(pendingRelease)",
        actualHoldMs: holdInfo.actualHoldMs,
        tSinceKeyupMs: setPointMs,
      });

      // 4. Exact ball-release event: first frame where balls.length > prevBalls && !pBall.visible
      const releaseTiming = await page.evaluate(({ prevBalls, tUp }) => new Promise((resolve) => {
        const deadline = performance.now() + 3000;
        const waitRelease = () => {
          if ((typeof balls !== "undefined" && balls.length > prevBalls && !pBall.visible) || performance.now() > deadline) {
            resolve({ tSinceKeyupMs: +(performance.now() - tUp).toFixed(1), tRelease: performance.now() });
          } else {
            requestAnimationFrame(waitRelease);
          }
        };
        requestAnimationFrame(waitRelease);
      }), holdInfo);

      const release = await captureEventSnapshot(page, `${id}_03_release`, {
        event: "ball_released(in_flight)",
        actualHoldMs: holdInfo.actualHoldMs,
        tSinceKeyupMs: releaseTiming.tSinceKeyupMs,
      });

      // 5. Exact landing event: first frame after release where player.g.position.y <= 0.015 (min 120ms post-release)
      const landTiming = await page.evaluate((tRelease) => new Promise((resolve) => {
        const deadline = performance.now() + 3000;
        const waitLand = () => {
          const dt = performance.now() - tRelease;
          if ((dt >= 120 && player.g.position.y <= 0.015) || performance.now() > deadline) {
            resolve({ tSinceReleaseMs: +dt.toFixed(1) });
          } else {
            requestAnimationFrame(waitLand);
          }
        };
        requestAnimationFrame(waitLand);
      }), releaseTiming.tRelease);

      const land = await captureEventSnapshot(page, `${id}_04_land`, {
        event: "landed(grounded)",
        tSinceReleaseMs: landTiming.tSinceReleaseMs,
      });

      report.characters[id] = { ready, set_point, release, land };

      if (id !== charIds[charIds.length - 1]) {
        await page.waitForFunction(() => G.state === "round" && G.canShoot && pBall.visible && !passing, null, { timeout: 15000 });
      }
    }
    await ctx.close();

    // iPhone Portrait Rack Rush HUD (430x932, DPR=2)
    const mCtx = await openMutedContext(browser, origin, {
      viewport: { width: 430, height: 932 },
      isMobile: true,
      hasTouch: true,
      deviceScaleFactor: 2,
    });
    const mPage = await mCtx.newPage();
    await mPage.goto(`${origin}/index.html?intro=0&seed=${SEED}&scene=indoor`, { waitUntil: "domcontentloaded" });
    await mPage.waitForFunction(() => window.BOOT_READY && typeof G !== "undefined" && G.state === "menu", null, { timeout: 20000 });
    await mPage.evaluate(() => {
      const bl = document.getElementById("bootLoad");
      if (bl) bl.style.display = "none";
      applyScenePreset("indoor", { persist: false });
      goDiff("rackrush");
      pickDiff("normal");
    });
    await mPage.locator(".rushModeCard").first().dispatchEvent("click", {}, { timeout: 15000 });
    await mPage.waitForTimeout(400);
    await mPage.evaluate(() => {
      const skip = document.getElementById("pregameSkip");
      if (skip) skip.click();
    });
    await mPage.waitForFunction(() => G.state === "rackrush" && G.canShoot, null, { timeout: 25000 });
    await mPage.evaluate(() => {
      const star = LEGENDS.find((e) => e.id === "star30");
      G.myStar = star;
      G.myNum = star.num;
      applyStarStyle(player, star);
    });
    await mPage.waitForFunction(() => AIBATripo.ready && AIBATripo.modelId === "star30", null, { timeout: 15000 });
    await mPage.waitForTimeout(400);
    await mPage.screenshot({ path: path.join(OUT_DIR, "iphone_portrait_rack_rush_hud.png") });
    report.iphonePortrait = await mPage.evaluate(() => ({
      viewport: [window.innerWidth, window.innerHeight],
      dpr: window.devicePixelRatio,
      mode: G.mode,
      state: G.state,
      calls: renderer.info.render.calls,
      triangles: renderer.info.render.triangles,
    }));
    await mCtx.close();

    const jsonText = JSON.stringify(report, null, 2);
    await fsp.writeFile(path.join(OUT_DIR, "telemetry.json"), jsonText);
    if (TELEMETRY_OUT) {
      const absOut = path.resolve(ROOT, TELEMETRY_OUT);
      await fsp.mkdir(path.dirname(absOut), { recursive: true });
      await fsp.writeFile(absOut, jsonText);
    }
    console.log("FZ-03 event-calibrated capture complete.");
    console.log(jsonText);
  } finally {
    await browser.close();
    server.close();
  }
}

main().catch((e) => { console.error(e); process.exit(1); });
