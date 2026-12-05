#!/usr/bin/env node
"use strict";

const fs = require("node:fs");
const path = require("node:path");
const { execFileSync } = require("node:child_process");
const { VERSION_FILE, readVersion, isNewer, releaseNotes } = require("./release");

const ROOT = path.resolve(__dirname, "..");
const INVENTORY = "docs/HTML_ENTRIES.md";
const CHANGELOG = "CHANGELOG.md";
const LEGACY_SNAPSHOT = /(?:^|\/)block-3pt-kingv\d+(?:\.\d+)+-modular\.html$/i;
const TOOLING = /^(?:scripts\/|tools\/|\.github\/(?:pull_request_template\.md$|workflows\/pr-governance\.yml$))/;
const UNKNOWN = /^(?:unknown|unspecified|undisclosed|tbd|n\/?a|\?|<.+>)$/i;
const valueSeparator = "\x1e";

const git = (...args) => execFileSync("git", args, {
  cwd: ROOT, encoding: "utf8", maxBuffer: 16 * 1024 * 1024,
  stdio: ["ignore", "pipe", "ignore"]
});
const read = file => fs.readFileSync(path.join(ROOT, file), "utf8");
const files = output => output.split("\0").filter(Boolean);

function revision(ref) {
  return git("rev-parse", "--verify", "--end-of-options", `${ref}^{commit}`).trim();
}

function atRevision(ref, file) {
  if (!git("ls-tree", "--name-only", ref, "--", file).trim()) return "";
  return git("show", `${ref}:${file}`);
}

function commitRecords(range) {
  const format = "%H%x1f%P%x1f%(trailers:only,unfold,separator=%x1e)%x00";
  return git("log", `--format=${format}`, range, "--").split("\0").map(record => record.trimStart())
    .filter(record => record.trim())
    .map(record => {
      const [sha, parents, trailers] = record.split("\x1f");
      return { sha, isMerge: parents.includes(" "), trailers: trailers.trimEnd() };
    });
}

function attribution(trailers) {
  const pairs = [];
  const seen = new Set();
  const rows = trailers.split(valueSeparator);
  for (let index = 0; index < rows.length; index++) {
    const agentRow = /^Agent:\s*(.*)$/i.exec(rows[index]);
    if (!agentRow) {
      if (/^Model:/i.test(rows[index])) throw new Error("Model must follow its Agent trailer");
      continue;
    }
    const modelRow = /^Model:\s*(.*)$/i.exec(rows[index + 1] || "");
    const agent = agentRow[1].trim();
    const model = modelRow?.[1].trim();
    if (!agent || !model || UNKNOWN.test(agent) || UNKNOWN.test(model)) {
      throw new Error("each Agent trailer must be followed by a Model trailer with verifiable values");
    }
    if ((agent.toLowerCase() === "none") !== (model.toLowerCase() === "none")) {
      throw new Error("use both Agent: none and Model: none for a human-only commit");
    }
    const key = JSON.stringify([agent.toLowerCase(), model.toLowerCase()]);
    if (seen.has(key)) throw new Error("duplicate Agent/Model pair");
    seen.add(key);
    pairs.push({ agent, model });
    index++;
  }
  if (!pairs.length) throw new Error("missing Agent and Model commit trailers");
  if (pairs.length > 1 && pairs.some(pair => pair.agent.toLowerCase() === "none")) {
    throw new Error("Agent: none / Model: none is reserved for human-only commits");
  }
  return pairs;
}

function checkCommitMessage(file) {
  const trailers = git("interpret-trailers", "--parse", "--no-divider", "--", path.resolve(file));
  attribution(trailers.trimEnd().split("\n").join(valueSeparator));
}

function entries(source) {
  const result = new Map();
  for (const match of source.matchAll(/^\| `([^`]+\.html)` \| (production|tool|experiment|legacy) \|\s*([^|\n]*\S)\s*\|$/gmi)) {
    const [, file, kind] = match;
    if (result.has(file)) throw new Error(`duplicate HTML entry in ${INVENTORY}: ${file}`);
    result.set(file, kind.toLowerCase());
  }
  return result;
}

function requiresRelease(file, registered) {
  if (file === "index.html" || file === "vercel.json" || file === ".nojekyll") return true;
  if (registered.has(file)) return false;
  if (/\.md$/i.test(file) || [".gitignore", ".githooks/commit-msg"].includes(file) || TOOLING.test(file)) return false;
  return true;
}

function check(baseRef, headRef, iosIntegration = false) {
  const base = revision(baseRef);
  const head = revision(headRef);
  const issues = [];
  for (const { sha, trailers } of commitRecords(`${base}..${head}`)) {
    try {
      attribution(trailers);
    } catch (error) {
      issues.push(`${sha.slice(0, 12)}: ${error.message}`);
    }
  }

  const registered = entries(read(INVENTORY));
  const tracked = new Set(files(git("ls-files", "-z")).filter(file => /\.html$/i.test(file)));
  for (const file of tracked) {
    if (!registered.has(file)) issues.push(`Register ${file} in ${INVENTORY}`);
  }
  for (const [file, kind] of registered) {
    if (!tracked.has(file)) issues.push(`Remove missing entry ${file} from ${INVENTORY}`);
    if ((kind === "production") !== (file === "index.html")) {
      issues.push(`Only index.html may be registered as production: ${file}`);
    }
  }
  if (!tracked.has("index.html")) issues.push("Missing production entry index.html");

  const proposedChanges = `${base}...${head}`;
  const changed = files(git("diff", "--name-only", "--no-renames", "-z", proposedChanges, "--"));
  const added = files(git("diff", "--name-only", "--diff-filter=A", "--no-renames", "-z", proposedChanges, "--"));
  for (const file of added.filter(file => LEGACY_SNAPSHOT.test(file))) {
    issues.push(`Publish via a Git tag instead of adding a versioned HTML snapshot: ${file}`);
  }

  const previousEntries = entries(atRevision(base, INVENTORY));
  const recognizedEntries = new Map([...previousEntries, ...registered]);
  const runtimeFiles = changed.filter(file => {
    if (iosIntegration && file.startsWith("UnityProject/")) return false;
    return requiresRelease(file, recognizedEntries);
  });
  const version = readVersion(read(VERSION_FILE));
  if (runtimeFiles.length) {
    const previous = readVersion(atRevision(base, VERSION_FILE));
    if (!isNewer(version, previous)) {
      issues.push(`Runtime changes require a version greater than ${previous}: ${runtimeFiles.slice(0, 8).join(", ")}`);
    }
    if (!changed.includes(CHANGELOG) || !releaseNotes(read(CHANGELOG), version)
        || releaseNotes(atRevision(base, CHANGELOG), version)) {
      issues.push(`Add a new dated [${version}] section with release notes to ${CHANGELOG}`);
    }
  }
  if (issues.length) throw new Error(issues.map(issue => `- ${issue}`).join("\n"));
  console.log(`PR checks passed (${runtimeFiles.length ? `release ${version}` : "no version bump required"}; ${tracked.size} HTML entries)`);
}

function addCount(counts, labels) {
  const once = new Map(labels.map(label => [label.toLowerCase(), label]));
  for (const [key, label] of once) {
    if (!counts.has(key)) counts.set(key, { label, commits: 0 });
    counts.get(key).commits++;
  }
}

function report(range) {
  if (range.startsWith("-")) throw new Error("Expected a Git revision or revision range");
  const agents = new Map();
  const models = new Map();
  const combinations = new Map();
  let humanOnly = 0;
  let untracked = 0;
  let shared = 0;
  let attributed = 0;
  for (const record of commitRecords(range)) {
    let pairs;
    try {
      pairs = attribution(record.trailers);
    } catch {
      if (!record.isMerge) untracked++;
      continue;
    }
    if (pairs[0].agent.toLowerCase() === "none") {
      humanOnly++;
      continue;
    }
    attributed++;
    if (pairs.length > 1) shared++;
    addCount(agents, pairs.map(pair => pair.agent));
    addCount(models, pairs.map(pair => pair.model));
    addCount(combinations, pairs.map(pair => `${pair.agent} / ${pair.model}`));
  }
  console.log(`Range: ${range} | AI-attributed: ${attributed} | shared: ${shared} | human-only: ${humanOnly} | untracked: ${untracked}`);
  for (const [label, counts] of [["Agent", agents], ["Model", models], ["Agent / Model", combinations]]) {
    console.log(`\n${label}\tCommits`);
    for (const entry of [...counts.values()].sort((a, b) => b.commits - a.commits || a.label.localeCompare(b.label))) {
      console.log(`${entry.label}\t${entry.commits}`);
    }
  }
}

if (require.main === module) {
  const [command, first, second, ...rest] = process.argv.slice(2);
  try {
    if (command === "check" && first && second && !rest.length) check(first, second);
    else if (command === "check-ios" && first && second && !rest.length) check(first, second, true);
    else if (command === "commit-message" && first && !second) checkCommitMessage(first);
    else if (command === "report" && !second) report(first || "HEAD");
    else throw new Error("Usage: node scripts/governance.js check|check-ios <base> <head> | report [revision-range] | commit-message <file>");
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}

module.exports = { attribution, entries, requiresRelease };
