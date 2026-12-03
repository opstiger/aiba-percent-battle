import assert from "node:assert/strict";
import fs from "node:fs/promises";
import { createRequire } from "node:module";

const physics = createRequire(import.meta.url)("../src/gameplay/ball-physics.js");
const seed = 2024;
const baselineWebSha = "71d350909d13859c5ad2626d4e6cedce5ad33c3c";
const quantize = value => +value.toFixed(6);

function referenceTrajectories() {
  const rim = physics.GEOM.rim;
  const tf = ([x, , z]) => 0.78 + Math.hypot(x - rim.x, z - rim.z) * 0.062;
  const arcSpot = [0, 2.6, -0.96];
  const meterSpot = [0, 2.6, -0.37];
  const cases = [0, 0.9, -0.9, 1.2, -1.2, 1.6, -1.6, 2.5, -2.5].flatMap(u =>
    [0, 0.04, -0.04, 0.15, -0.15, 0.28].map(lat => ({
      start: arcSpot, tf: tf(arcSpot), u, lat, noise: 0, luck: 0.5,
    })));
  for (let power = 80; power <= 100; power++) {
    cases.push({ start: meterSpot, tf: tf(meterSpot), u: (power - 74) / 5.5, power, ideal: 74 });
  }

  const remaining = new Set(["swish", "bank", "rattleIn", "rimOut", "air"]);
  const results = {};
  for (const { start, ...options } of cases) {
    const launch = physics.launch(start, options);
    const shot = physics.simulate(launch, { colliders: physics.INDOOR_COLLIDERS });
    if (!remaining.delete(shot.kind)) continue;

    results[shot.kind] = {
      input: { start, ...options, luck: options.luck ?? -1 },
      initialVelocity: launch.v,
      initialSpin: launch.w,
      made: shot.made,
      events: shot.events.map(({ type, t }) => ({ type, seconds: quantize(t) })),
      points: [0, 0.25, 0.5, 0.75, 1, 1.25].map(seconds => {
        const p = physics.sampleAt(shot.path, seconds);
        return { seconds, position: [p.x, p.y, p.z].map(quantize) };
      }),
    };
    if (!remaining.size) break;
  }
  assert.deepEqual([...remaining], [], "all reference outcome types must be present");
  return results;
}

export function referenceLaunches() {
  const spots = [[0, 2.6, -0.96], [-6.6, 2.6, -5.9], [5, 2.6, -2.9]];
  return Object.entries(physics.DIFF_MAPS).flatMap(([difficulty, map]) => spots.map((start, i) => {
    const tf = 0.78 + Math.hypot(start[0] - physics.GEOM.rim.x, start[2] - physics.GEOM.rim.z) * 0.062;
    const input = { start, tf, u: [-1.25, 0.3, 1.4][i], lat: 0.02, noise: -0.4, luck: 0.48, difficulty };
    const launch = physics.launch(start, { ...input, map });
    return { input, initialVelocity: launch.v, initialSpin: launch.w };
  }));
}

export async function captureRackRushReference(page) {
  const trajectory = referenceTrajectories();
  const setup = await page.evaluate(seedValue => {
    AIBARandom.reseed(seedValue);
    const metadata = {
      version: GAME_VERSION, rackSpot: G.rush.spot, player: G.myStar.id, difficulty: G.diff,
      scene: currentScenePreset,
      levels: RACK_RUSH_LEVELS.map(({ name, time, feed, targets }) => ({
        name, seconds: time, feedSeconds: feed, target: targets?.[G.diff] ?? null,
      })),
    };
    return metadata;
  }, seed);
  assert.equal(setup.version, "v2.49.16");
  assert.equal(setup.rackSpot, 2);
  assert.equal(setup.difficulty, "normal");
  assert.equal(setup.player, "curry");
  assert.equal(setup.scene, "indoor");

  const observations = [];
  for (let i = 1; i <= 16; i++) {
    const ready = await page.waitForFunction(() => {
      if (G.rush.level !== 0 || G.buzzed) return "ended";
      return G.canShoot && !G.charging ? "ready" : false;
    }, null, { polling: 40, timeout: 40_000 });
    assert.equal(await ready.jsonValue(), "ready", "first level ended before reaching its target");

    const command = await page.evaluate(() => {
      const { total: score, shotNo: previous, supply } = G.rush;
      const before = { previous, score, stock: supply.stock.length, remainingSeconds: G.timer };
      G.charging = true;
      const ideal = weatherAdjustedIdeal(G.shot, true);
      G.power = ideal;
      doRelease();
      return { ...before, power: ideal };
    });
    const shotHandle = await page.waitForFunction(number => {
      if (G.rush.shotNo !== number) return false;
      const ball = balls.findLast(item => item.rushRunId === G.rush.id);
      if (!ball) return false;
      window.__rackReferenceBall = ball;
      return {
        number, outcome: ball.outcome, value: ball.val, bonus: ball.bonus,
        money: ball.money, releasedWithSeconds: ball.timeLeft,
        origin: ball.p0.toArray(), simulationOrigin: ball.simP0.toArray(),
      };
    }, i, { polling: 10, timeout: 10_000 });
    const shot = await shotHandle.jsonValue();
    assert.equal(shot.money, i % 5 === 0);
    assert.equal(shot.value, (shot.money ? 3 : 2) + shot.bonus);

    if (i === 1) {
      await page.keyboard.press("Escape");
      const paused = () => page.evaluate(() => ({
        paused: PAUSE.on, timer: G.timer, readyIn: G.rush.supply.readyIn,
        stock: G.rush.supply.stock.slice(),
      }));
      const before = await paused();
      assert.equal(before.paused, true);
      await page.waitForTimeout(350);
      assert.deepEqual(await paused(), before, "timer and supply freeze during pause");
      await page.keyboard.press("Escape");
      await page.waitForFunction(() => !PAUSE.on && G.running);
      observations.push({ kind: "pause", atShot: i, ...before });
    }
    observations.push({ kind: "release", ...command, ...shot });

    const result = await page.waitForFunction(() => {
      const ball = window.__rackReferenceBall;
      const decided = ball.events.findIndex(event => event.type === "decided");
      if (!ball.made && (ball.willMake || decided < 0 || ball.evi <= decided)) return false;
      return { made: ball.made, total: G.rush.total, cleared: G.rush.levelCleared };
    }, null, { polling: 25, timeout: 8_000 });
    const score = await result.jsonValue();
    assert.equal(score.total - command.score, score.made ? shot.value : 0, "score for resolved ball");
    observations.push({ kind: "resolved", afterShot: i, ...score });
    if (score.cleared) break;
  }

  await page.waitForFunction(() => G.rush.level === 1 && G.state === "rackrush" && G.canShoot,
    null, { polling: 80, timeout: 45_000 });
  const advance = await page.evaluate(() => ({
    level: G.rush.level + 1, prior: G.rush.levels[0], total: G.rush.total,
    readyStock: G.rush.supply.stock.length, shots: G.rush.shotNo, levelScore: G.rush.levelScore,
  }));
  assert.equal(advance.prior.passed, true);
  assert.equal(advance.total, advance.prior.score);
  assert.equal(advance.levelScore, 0);
  assert.equal(advance.shots, 0);
  assert.ok(advance.readyStock > 0);

  await page.waitForFunction(() => G.state === "rushend" && G.rushResultRecord,
    null, { polling: 80, timeout: 55_000 });
  const end = await page.evaluate(() => {
    const { total, attempts, makes, highestLevel, levels, completed } = G.rushResultRecord;
    return { total, attempts, makes, highestLevel, levels, completed, runId: G.rush.id };
  });
  assert.equal(end.completed, false);
  assert.equal(end.highestLevel, 2);
  assert.equal(end.levels[1].passed, false);
  assert.equal(end.levels[1].attempts, 0);
  assert.equal(end.total, advance.total);

  await page.locator('button[onclick^="startRackRush("]').dispatchEvent("click");
  await page.locator("#pregameSkip").dispatchEvent("click", {}, { timeout: 60_000 });
  await page.waitForFunction(oldId => G.state === "rackrush" && G.canShoot && G.rush.id > oldId,
    end.runId, { polling: 80, timeout: 40_000 });
  const retry = await page.evaluate(() => ({
    runId: G.rush.id, total: G.rush.total, shots: G.rush.attempts, level: G.rush.level + 1,
    previousRecordCleared: G.rushResultRecord === null, stock: G.rush.supply.stock.length,
  }));
  assert.equal(retry.total, 0);
  assert.equal(retry.shots, 0);
  assert.equal(retry.level, 1);
  assert.equal(retry.previousRecordCleared, true);
  assert.ok(retry.stock > 0);
  const output = { source: { baselineWebSha, seed, ...setup }, observations, advance, end, retry, trajectory, launchCalibration: referenceLaunches() };
  if (process.env.AIBA_RACK_REFERENCE_OUT) {
    await fs.writeFile(process.env.AIBA_RACK_REFERENCE_OUT, JSON.stringify(output, null, 2) + "\n");
  }
  console.log("Rack Rush reference:", JSON.stringify({ releases: observations.filter(row => row.kind === "release").length,
    advance, end, retry, outcomes: Object.keys(trajectory) }));
}
