#!/usr/bin/env node
import { execFileSync } from "node:child_process";
import { mkdtemp, readFile, rm, copyFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const revision = "0.187.0";
const esbuildVersion = "0.19.12";
const root = fileURLToPath(new URL("../", import.meta.url));
const prefix = process.argv[2] ? path.resolve(process.argv[2]) : await mkdtemp(path.join(tmpdir(), "aiba-three-"));

function replaceOnce(source, before, after) {
  if (source.split(before).length !== 2) throw Error("Three.js patch no longer matches: " + before);
  return source.replace(before, after);
}

try {
  if (!process.argv[2]) {
    execFileSync("npm", ["install", "--prefix", prefix, "--no-audit", "--no-fund", "--save-exact",
      "three@" + revision, "esbuild@" + esbuildVersion], { stdio: "inherit" });
  }
  const require = createRequire(path.join(prefix, "package.json"));
  const packageRoot = path.dirname(path.dirname(require.resolve("three")));
  const manifest = JSON.parse(await readFile(path.join(packageRoot, "package.json"), "utf8"));
  const esbuild = require("esbuild");
  if (manifest.version !== revision || esbuild.version !== esbuildVersion) {
    throw Error("Expected three@" + revision + " and esbuild@" + esbuildVersion);
  }

  const runtime = path.join(packageRoot, "src/Three.js");
  await esbuild.build({
    entryPoints: [path.join(root, "scripts/three-r187-entry.mjs")],
    outfile: path.join(root, "vendor/three.r187.aiba.js"),
    bundle: true,
    minify: true,
    format: "iife",
    target: "es2019",
    legalComments: "inline",
    banner: { js: "/* aiBA Three.js r187. Rebuild with node scripts/build-three-r187.mjs. */" },
    plugins: [{
      name: "aiba-display-space-targets",
      setup(build) {
        build.onResolve({ filter: /^three$/ }, () => ({ path: runtime }));
        build.onResolve({ filter: /^three\/addons\// }, args => ({
          path: path.join(packageRoot, "examples/jsm", args.path.slice("three/addons/".length))
        }));
        build.onLoad({ filter: /[\/\\](WebGLRenderer|WebGLPrograms)\.js$/ }, async args => {
          const target = path.basename(args.path) === "WebGLRenderer.js" ? "_currentRenderTarget" : "currentRenderTarget";
          const xr = target + ".isXRRenderTarget === true";
          const source = await readFile(args.path, "utf8");
          // The compositor and court reflection read display-space bytes. Only
          // the explicitly marked targets get screen output and tone mapping.
          const color = xr + " ? " + target + ".texture.colorSpace : ColorManagement.workingColorSpace";
          const tone = target + " === null || " + xr + " )";
          const display = target + ".aibaDisplayColorSpace";
          const patched = replaceOnce(replaceOnce(source, color, display + " || ( " + color + " )"),
            tone, target + " === null || " + xr + " || " + display + " )");
          return { contents: patched, loader: "js" };
        });
      }
    }]
  });
  await copyFile(path.join(packageRoot, "LICENSE"), path.join(root, "vendor/three.r187.LICENSE"));
} finally {
  if (!process.argv[2]) await rm(prefix, { recursive: true, force: true });
}
