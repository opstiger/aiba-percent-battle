#!/usr/bin/env node
"use strict";

const fs = require("node:fs");
const path = require("node:path");
const { stamp } = require("./stamp-versions");

const VERSION_FILE = "src/data/game-config.js";
const VERSION = "v(0|[1-9]\\d*)\\.(0|[1-9]\\d*)\\.(0|[1-9]\\d*)";
const FORMAT = new RegExp(`^${VERSION}$`);
const DEFINITION = new RegExp(`^const GAME_VERSION="(${VERSION})";$`, "m");
const ROOT = path.resolve(__dirname, "..");
const MIRRORS = {
  "index.html": version => [`${version} MODULAR</title>`, `MODULAR / ${version}</div>`],
  "README.md": version => [`Current version: \`${version}\``],
  "README.zh-CN.md": version => [`当前版本：\`${version}\``]
};

function readVersion(source) {
  const match = DEFINITION.exec(source);
  if (!match) throw new Error(`Missing valid GAME_VERSION in ${VERSION_FILE}`);
  return match[1];
}

function isNewer(candidate, base) {
  const next = FORMAT.exec(candidate);
  const previous = FORMAT.exec(base);
  if (!next || !previous) return false;

  for (let part = 1; part <= 3; part++) {
    const difference = BigInt(next[part]) - BigInt(previous[part]);
    if (difference !== 0n) return difference > 0n;
  }
  return false;
}

function releaseNotes(source, version) {
  const sections = source.replaceAll("\r\n", "\n").split(/(?=^## )/m);
  const matching = sections.filter(section => section.startsWith(`## [${version}]`));
  if (matching.length !== 1) return null;
  const [heading, ...body] = matching[0].split("\n");
  const date = heading.slice(`## [${version}] - `.length);
  if (heading !== `## [${version}] - ${date}` || !/^\d{4}-\d{2}-\d{2}$/.test(date)) return null;
  const day = new Date(`${date}T00:00:00.000Z`);
  if (!Number.isFinite(day.getTime()) || day.toISOString().slice(0, 10) !== date) return null;
  if (!body.some(line => /^- \S/.test(line))) return null;
  return matching[0].trim();
}

function bump(version) {
  const read = file => fs.readFileSync(path.join(ROOT, file), "utf8");
  const write = (file, source) => fs.writeFileSync(path.join(ROOT, file), source);
  const config = read(VERSION_FILE);
  const previous = readVersion(config);
  if (version !== previous && !isNewer(version, previous)) {
    throw new Error(`Version must be vX.Y.Z and greater than ${previous}`);
  }
  if (!releaseNotes(read("CHANGELOG.md"), version)) {
    throw new Error(`Add a dated [${version}] section with release notes to CHANGELOG.md first`);
  }

  const updates = Object.entries(MIRRORS).map(([file, markersFor]) => {
    const oldMarkers = markersFor(previous);
    const newMarkers = markersFor(version);
    let source = read(file);
    oldMarkers.forEach((marker, index) => {
      if (!source.includes(marker) && !source.includes(newMarkers[index])) {
        throw new Error(`Missing version marker in ${file}: ${marker}`);
      }
      source = source.replace(marker, newMarkers[index]);
    });
    return [file, source];
  });

  write(VERSION_FILE, config.replace(DEFINITION, `const GAME_VERSION="${version}";`));
  for (const [file, source] of updates) {
    write(file, file === "index.html" ? stamp(source).html : source);
  }
  console.log(`Release files synchronized for ${version}`);
}

if (require.main === module) {
  const [version, ...rest] = process.argv.slice(2);
  try {
    if (!version || rest.length) throw new Error("Usage: node scripts/release.js vX.Y.Z");
    bump(version);
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}

module.exports = { MIRRORS, VERSION_FILE, isNewer, readVersion, releaseNotes };
