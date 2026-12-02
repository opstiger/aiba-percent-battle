"use strict";

const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { execFileSync, spawnSync } = require("node:child_process");
const test = require("node:test");
const { attribution, entries, requiresRelease } = require("./governance");
const { isNewer, releaseNotes } = require("./release");

const trailers = (...rows) => rows.join("\x1e");

test("attribution keeps Agent and Model paired and distinguishes human-only work", () => {
  assert.deepEqual(attribution(trailers("Agent: Codex", "Model: GPT-6", "Agent: Codex", "Model: GPT-5")), [
    { agent: "Codex", model: "GPT-6" }, { agent: "Codex", model: "GPT-5" }
  ]);
  assert.deepEqual(attribution(trailers("Agent: none", "Model: none")), [{ agent: "none", model: "none" }]);
  for (const invalid of [
    "", trailers("Model: GPT-6", "Agent: Codex"),
    trailers("Agent: Codex", "Model: unknown"),
    trailers("Agent: Codex", "Co-authored-by: someone", "Model: GPT-6"),
    trailers("Agent: none", "Model: GPT-6"),
    trailers("Agent: none", "Model: none", "Agent: Codex", "Model: GPT-6"),
    trailers("Agent: Codex", "Model: GPT-6", "Agent: codex", "Model: gpt-6")
  ]) assert.throws(() => attribution(invalid));
});

test("versions compare numerically and need substantive, dated release notes", () => {
  assert.equal(isNewer("v2.48.0", "v2.47.99"), true);
  assert.equal(isNewer("v2.47.9", "v2.47.19"), false);
  assert.equal(isNewer("v2.47.19", "v2.47.19"), false);
  assert.equal(isNewer("v2.48.00", "v2.47.19"), false);
  assert.ok(releaseNotes("## [v2.48.0] - 2026-12-01\r\n\r\n- 篮网改动", "v2.48.0"));
  assert.equal(releaseNotes("## [v2.48.0] - 2026-02-31\n- 调整", "v2.48.0"), null);
  assert.equal(releaseNotes("## [v2.48.0] - 2026-12-01\n- ", "v2.48.0"), null);
});

test("version policy defaults unknown paths to runtime and recognizes registered tools", () => {
  const registry = entries("| `viewer.html` | tool | 角色负责人。 |\n| `index.html` | production | 技术负责人。 |");
  assert.equal(registry.size, 2);
  for (const file of ["src/audio.js", "index.html", "vercel.json", "assets/wind.mp3", "unregistered.html"]) {
    assert.equal(requiresRelease(file, registry), true, file);
  }
  for (const file of ["viewer.html", "docs/current.md", "scripts/test.js", ".github/workflows/pr-governance.yml"]) {
    assert.equal(requiresRelease(file, registry), false, file);
  }
});

test("PR checks cover real commit trailers, release failures, mirrors and entry registration", t => {
  const folder = fs.mkdtempSync(path.join(os.tmpdir(), "aiba-governance-test-"));
  t.after(() => fs.rmSync(folder, { recursive: true, force: true }));
  const write = (name, contents) => {
    const file = path.join(folder, name);
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, contents);
  };
  for (const file of ["governance.js", "release.js", "stamp-versions.js"]) {
    write(`scripts/${file}`, fs.readFileSync(path.join(__dirname, file)));
  }
  const git = (...args) => execFileSync("git", args, { cwd: folder, encoding: "utf8" }).trim();
  const run = (file, ...args) => spawnSync(process.execPath, [`scripts/${file}.js`, ...args], { cwd: folder, encoding: "utf8" });
  const commit = (...args) => {
    git("add", "--all");
    git("-c", "user.name=Tester", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", ...args);
  };
  const publish = () => ["-m", "Change", "-m", "Agent: Codex\nModel: GPT-6"];

  git("init", "-q");
  write("index.html", '<title>aiBA v2.47.19 MODULAR</title>\n<div>MODULAR / v2.47.19</div>\n<script src="src/data/game-config.js"></script>');
  write("README.md", "Current version: `v2.47.19`");
  write("README.zh-CN.md", "当前版本：`v2.47.19`");
  write("src/data/game-config.js", 'const GAME_VERSION="v2.47.19";\n');
  write("docs/HTML_ENTRIES.md", "| `index.html` | production | Game lead |");
  write("CHANGELOG.md", "## [v2.47.19] - 2026-11-30\n\n- Base\n");
  commit("-m", "Baseline before adoption");
  const base = git("rev-parse", "HEAD");

  write("docs/readme.md", "New doc");
  commit("-m", "Missing attribution");
  let result = run("governance", "check", base, "HEAD");
  assert.equal(result.status, 1);
  assert.match(result.stderr, /missing Agent and Model/);
  git("reset", "--hard", base);

  write("docs/readme.md", "New doc");
  commit(...publish());
  assert.match(run("governance", "check", base, "HEAD").stdout, /no version bump required/);

  write("src/audio.js", "console.log('runtime');");
  commit(...publish());
  result = run("governance", "check", base, "HEAD");
  assert.equal(result.status, 1);
  assert.match(result.stderr, /version greater/);
  assert.match(result.stderr, /CHANGELOG\.md/);

  write("CHANGELOG.md", "## [v2.47.20] - 2026-12-01\n\n- Voice adjustment\n");
  assert.equal(run("release", "v2.47.20").status, 0);
  assert.equal(run("stamp-versions", "--check").status, 0);
  assert.match(fs.readFileSync(path.join(folder, "index.html"), "utf8"), /v2\.47\.20 MODULAR[\s\S]*game-config\.js\?v=[0-9a-f]{8}/);
  assert.match(fs.readFileSync(path.join(folder, "README.zh-CN.md"), "utf8"), /v2\.47\.20/);
  commit(...publish());
  assert.match(run("governance", "check", base, "HEAD").stdout, /release v2\.47\.20/);

  write("unregistered.html", "<title>Lab</title>");
  write("block-3pt-kingv2.47.20-modular.html", "<title>Snapshot</title>");
  commit("-m", "New HTML", "-m", "Agent: Codex\nModel: GPT-6\nAgent: Second\nModel: GPT-6");
  result = run("governance", "check", base, "HEAD");
  assert.equal(result.status, 1);
  assert.match(result.stderr, /Register unregistered\.html/);
  assert.match(result.stderr, /instead of adding a versioned HTML snapshot/);

  result = run("governance", "report", `${base}..HEAD`);
  assert.equal(result.status, 0);
  assert.match(result.stdout, /AI-attributed: 4 \| shared: 1/);
  assert.match(result.stdout, /\nGPT-6\t4/);
  assert.match(result.stdout, /\nSecond \/ GPT-6\t1/);
});
