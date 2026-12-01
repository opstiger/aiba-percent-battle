/* Serve the project root locally and pass its URL in AIBA_QA_URL. */
import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import path from "node:path";
import { fileURLToPath } from "node:url";

const origin = new URL(process.env.AIBA_QA_URL || "http://127.0.0.1:4176").origin;
const require = createRequire(process.env.AIBA_PLAYWRIGHT || import.meta.url);
const { chromium } = require("playwright");
const captureDir = process.env.AIBA_RENDER_CAPTURE_DIR;
if (captureDir) await mkdir(captureDir, { recursive: true });

const browser = await chromium.launch({
  channel: process.env.AIBA_CHROME_CHANNEL || "chrome",
  args: ["--mute-audio", "--enable-unsafe-swiftshader"]
});
const errors = [];
const muted = fileURLToPath(new URL("./silence-browser.js", import.meta.url));
const focus = {
  indoor: "star30",
  theater90s: "nvidia23",
  walkingCastle: "husky",
  flowerCourt: "cat1"
};

async function openContext(options) {
  const context = await browser.newContext(options);
  await context.addInitScript({ path: muted });
  await context.route("**/*", route => {
    const url = new URL(route.request().url());
    return url.origin === origin || url.protocol === "data:" || url.protocol === "blob:"
      ? route.continue() : route.abort();
  });
  return context;
}

function watch(page, label) {
  const seen = new Set();
  const note = message => {
    if (seen.has(message)) return;
    seen.add(message);
    errors.push([label, message]);
    console.error(label, message.slice(0, 2400));
  };
  page.on("pageerror", error => note(error.stack || error.message));
  page.on("console", message => {
    if (/Shader Error|WebGLProgram|post pass disabled|contact occlusion disabled|CONTEXT_LOST|\[tripo\] 出错|模型加载失败/.test(message.text())) note(message.text());
  });
}

async function exerciseCourts(mobile) {
  const profile = mobile ? "touch-low" : "desktop";
  const context = await openContext(mobile
    ? { viewport: { width: 430, height: 820 }, isMobile: true, hasTouch: true, deviceScaleFactor: 1 }
    : { viewport: { width: 1152, height: 704 }, deviceScaleFactor: 1 });
  try {
    const page = await context.newPage();
    watch(page, profile);
    await page.goto(origin + "/index.html?intro=0&seed=82713" + (mobile ? "&quality=low" : ""), { waitUntil: "domcontentloaded" });
    await page.waitForFunction(() => window.BOOT_READY && typeof G !== "undefined" && G.state === "menu");
    const boot = await page.evaluate(() => ({
      revision: THREE.REVISION,
      gl: renderer.getContext().getParameter(renderer.getContext().VERSION),
      agx: renderer.toneMapping === THREE.AgXToneMapping,
      desktopFx: AIBAGrade.mode === "full",
      muted: window.__connectPatched
    }));
    assert.match(boot.gl, /^WebGL 2/);
    assert.deepEqual({ ...boot, gl: undefined }, { revision: "187", gl: undefined, agx: true, desktopFx: !mobile, muted: true });
    await page.locator('button.quickPlay[onclick*="contest"]').first().evaluate(button => button.click());
    await page.locator('button[onclick="pickDiff(\'easy\')"]').evaluate(button => button.click());
    await page.locator('button[onclick="startPractice()"]:visible').evaluate(button => button.click());
    await page.waitForFunction(() => G.state === "round" && G.canShoot && pBall.visible && !passing, null, { timeout: 25000 });
    await page.evaluate(() => setCameraMode(1, { silent: true }));
    const venues = await page.evaluate(() => Object.keys(SCENE_PRESETS));
    if (process.env.AIBA_QA_VENUES) venues.splice(0, venues.length, ...process.env.AIBA_QA_VENUES.split(","));
    for (const venue of venues) {
      const id = focus[venue] || "nvidia23";
      await page.evaluate(({ venue, id }) => {
        applyScenePreset(venue, { persist: false });
        if (venue === "walkingCastle") AIBAWalkingCastle.setSeason("spring");
        const star = LEGENDS.find(entry => entry.id === id);
        G.myStar = star;
        G.myNum = star.num;
        applyStarStyle(player, star);
      }, { venue, id });
      try {
        await page.waitForFunction(id => AIBATripo.ready && AIBATripo.modelId === id,
          id, { timeout: 14000 });
      } catch (error) {
        const state = await page.evaluate(() => ({
          venue: currentScenePreset, game: G.state, actor: AIBATripo.modelId,
          ready: AIBATripo.ready, loading: AIBATripo.loading, hold: AIBATripo.holdW,
          visible: player.g.visible, ball: pBall.visible, ballParent: pBall.parent?.name
        }));
        throw new Error("Model or pose did not settle: " + JSON.stringify(state), { cause: error });
      }

      const views = await page.evaluate(({ save, mobile, venue }) => {
        const aim = new THREE.Vector3(0, 2.45, -8);
        const frames = [];
        const gpu = renderer.getContext();
        const hasFloat = renderer.extensions.has("EXT_color_buffer_float");
        const original = { position: camera.position.clone(), quaternion: camera.quaternion.clone(), fov: camera.fov };
        const poseList = [[0, 3.3, 4.8], [-6.2, 3.7, 2.8]];
        const durations = [];
        try {
          for (const position of poseList) {
            camera.fov = mobile ? 78 : 62;
            camera.updateProjectionMatrix();
            camera.position.set(...position);
            camera.lookAt(aim);
            camera.updateMatrixWorld(true);
            AIBAFloorReflect.render(0);
            renderer.info.autoReset = false;
            renderer.info.reset();
            renderer.render(scene, camera);
            if (renderer.info.render.triangles < 1000) throw Error("Venue rendered no gameplay geometry");
            if (save) frames.push(renderer.domElement.toDataURL("image/webp", .92).split(",")[1]);
            if (!mobile) {
              for (let i = 0; i < 10; i++) {
                const start = performance.now();
                AIBAFloorReflect.render(0);
                renderer.render(scene, camera);
                gpu.finish();
                durations.push(performance.now() - start);
              }
            }
          }
          // Exercise progressive draw branches after the normal opening light.
          if (["flowerCourt", "rainforest", "lunarCrater", "beachSunset", "outdoorSunny"].includes(venue)) {
            if (venue === "flowerCourt") updateFlowerCourt(.96, .016);
            if (venue === "beachSunset") updateBeachSunset(.96, .016);
            AIBAWorldPlaces.update(.016, .96);
            renderer.render(scene, camera);
          }
          durations.sort((a, b) => a - b);
          return {
            frames, hasFloat, present: currentScenePreset, actor: AIBATripo.modelId,
            ao: AIBAGrade.contactOcclusionActive(), anisotropy: courtFloor.material.anisotropy || 0,
            frameP95: durations.length ? +durations[Math.ceil(durations.length * .95) - 1].toFixed(2) : null
          };
        } finally {
          renderer.info.autoReset = true;
          camera.position.copy(original.position);
          camera.quaternion.copy(original.quaternion);
          camera.fov = original.fov;
          camera.updateProjectionMatrix();
          camera.updateMatrixWorld(true);
        }
      }, { save: !!captureDir, mobile, venue });
      assert.equal(views.present, venue);
      assert.equal(views.actor, id);
      assert.equal(views.ao, !mobile && views.hasFloat, venue + " GTAO availability");
      assert.equal(views.anisotropy, venue === "indoor" ? .46 : venue === "theater90s" ? .26 : 0);
      if (captureDir) {
        for (const [index, image] of views.frames.entries()) {
          await writeFile(path.join(captureDir, `${profile}-${venue}-${index}.webp`), Buffer.from(image, "base64"));
        }
      }
      console.log(profile, venue, id, views.frameP95 === null ? "" : `P95 ${views.frameP95} ms`);
    }
    await page.evaluate(() => applyScenePreset("indoor", { persist: false }));
    await page.keyboard.down("Space");
    await page.waitForFunction(() => G.charging && G.apexed, null, { timeout: 15000 });
    await page.keyboard.up("Space");
    await page.waitForFunction(() => G.shotIdx === 1 && balls.length > 0, null, { timeout: 15000 });
    await page.waitForFunction(() => G.canShoot && G.shotIdx === 1 && !passing, null, { timeout: 25000 });
    return venues.length;
  } finally {
    await context.close();
  }
}

try {
  const count = await exerciseCourts(false);
  assert.equal(await exerciseCourts(true), count);
  const context = await openContext();
  try {
    await context.addInitScript(() => {
      const original = HTMLCanvasElement.prototype.getContext;
      HTMLCanvasElement.prototype.getContext = function (type, ...options) {
        return /^webgl2?$/.test(type) ? null : original.call(this, type, ...options);
      };
    });
    const page = await context.newPage();
    await page.goto(origin + "/index.html?intro=0", { waitUntil: "domcontentloaded" });
    await page.locator("#bootErr").waitFor();
    assert.match(await page.locator("#bootErr").textContent(), /无法启动 WebGL 2/);
  } finally {
    await context.close();
  }
  assert.deepEqual(errors, []);
  console.log(`PASS r187 and AgX on ${count} venues, desktop GTAO, touch low graphics and shot recovery`);
} finally {
  await browser.close();
}
