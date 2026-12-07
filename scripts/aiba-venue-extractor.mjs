#!/usr/bin/env node
/**
 * AiBA A+ Cross-Engine Scene Audit & Lossless Asset Extractor (Three.js r187 -> Unity)
 *
 * Strictly muted (injects scripts/silence-browser.js + --mute-audio).
 * Usage:
 *   node scripts/aiba-venue-extractor.mjs --venue lunarCrater --out artifacts/aplus-extract/lunarCrater
 */
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';

const ROOT = process.cwd();
const args = process.argv.slice(2);
function getArg(name, def) {
  const idx = args.indexOf(`--${name}`);
  return idx >= 0 && args[idx + 1] ? args[idx + 1] : def;
}

const VENUE = getArg('venue', 'lunarCrater');
const OUT_DIR = path.resolve(ROOT, getArg('out', `artifacts/aplus-extract/${VENUE}`));
const CHROME_BIN = getArg(
  'chrome',
  '/Users/tigeryao/Library/Caches/ms-playwright/chromium-1243/chrome-mac-arm64/Google Chrome for Testing.app/Contents/MacOS/Google Chrome for Testing'
);

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.mjs': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.webp': 'image/webp',
  '.svg': 'image/svg+xml',
  '.glb': 'model/gltf-binary',
  '.gltf': 'model/gltf+json',
  '.wasm': 'application/wasm',
  '.mp3': 'audio/mpeg',
  '.wav': 'audio/wav',
  '.ogg': 'audio/ogg',
  '.woff2': 'font/woff2'
};

// 5 fixed canonical cameras in Three.js world space (Hoop is at z = +8.36? Let's inspect actual COURT/hoop Z dynamically and anchor cameras to hoop!)
// Note: In frozen web Three.js, near hoop is at z ≈ -8.36 or +8.36; our in-page script reads actual hoop/court coordinates!

let uploadedExtractResult = null;

function startStaticServer() {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const cleanUrl = (req.url || '/').split('?')[0];
      if (req.method === 'POST' && cleanUrl === '/__aplus_upload') {
        const chunks = [];
        req.on('data', (c) => chunks.push(c));
        req.on('end', () => {
          try {
            uploadedExtractResult = JSON.parse(Buffer.concat(chunks).toString('utf8'));
            res.writeHead(200, { 'Content-Type': 'application/json', 'Connection': 'close' });
            res.end('{"ok":true}');
          } catch (e) {
            res.writeHead(500);
            res.end(String(e));
          }
        });
        return;
      }
      let rel = decodeURIComponent(cleanUrl === '/' ? '/index.html' : cleanUrl).replace(/^\/+/, '');
      let filePath = path.resolve(ROOT, rel);
      if (!filePath.startsWith(ROOT) || !fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
        res.writeHead(404);
        res.end('Not found');
        return;
      }
      const ext = path.extname(filePath).toLowerCase();
      res.writeHead(200, { 'Content-Type': MIME[ext] || 'application/octet-stream', 'Connection': 'close' });
      fs.createReadStream(filePath).pipe(res);
    });
    server.listen(0, '127.0.0.1', () => {
      const addr = server.address();
      resolve({ server, port: addr.port });
    });
  });
}

class CdpClient {
  constructor(wsUrl) {
    this.ws = new WebSocket(wsUrl);
    this.id = 0;
    this.pending = new Map();
    this.ready = new Promise((res, rej) => {
      this.ws.addEventListener('open', res);
      this.ws.addEventListener('error', rej);
    });
    this.ws.addEventListener('message', (ev) => {
      const msg = JSON.parse(ev.data.toString());
      if (msg.id && this.pending.has(msg.id)) {
        const { res, rej } = this.pending.get(msg.id);
        this.pending.delete(msg.id);
        if (msg.error) rej(new Error(JSON.stringify(msg.error)));
        else res(msg.result);
      }
    });
  }
  async send(method, params = {}, timeoutMs = 180000) {
    await this.ready;
    const id = ++this.id;
    return new Promise((res, rej) => {
      const timer = setTimeout(() => {
        if (this.pending.has(id)) {
          this.pending.delete(id);
          rej(new Error(`CDP timeout on ${method}`));
        }
      }, timeoutMs);
      this.pending.set(id, {
        res: (v) => { clearTimeout(timer); res(v); },
        rej: (e) => { clearTimeout(timer); rej(e); }
      });
      this.ws.send(JSON.stringify({ id, method, params }));
    });
  }
  async evalJson(expression, timeoutMs = 180000) {
    const r = await this.send('Runtime.evaluate', {
      expression,
      awaitPromise: true,
      returnByValue: true
    }, timeoutMs);
    if (r.exceptionDetails) {
      throw new Error(`Page exception: ${r.exceptionDetails.text} ${r.exceptionDetails.exception?.description || ''}`);
    }
    return r.result?.value;
  }
  close() {
    try { this.ws.close(); } catch {}
  }
}

async function launchChrome() {
  const userDataDir = fs.mkdtempSync('/tmp/aiba-aplus-chrome-');
  const proc = spawn(CHROME_BIN, [
    '--headless=new',
    '--mute-audio',
    '--use-mock-keychain',
    '--password-store=basic',
    '--no-first-run',
    '--no-default-browser-check',
    '--no-sandbox',
    '--disable-background-timer-throttling',
    '--window-size=1280,720',
    '--remote-debugging-port=0',
    `--user-data-dir=${userDataDir}`,
    'about:blank'
  ], { stdio: ['ignore', 'pipe', 'pipe'] });

  const wsUrl = await new Promise((resolve, reject) => {
    let stderr = '';
    let resolved = false;
    const timer = setTimeout(() => reject(new Error(`Chrome launch timeout. stderr:\n${stderr}`)), 20000);
    const onData = (chunk) => {
      if (resolved) return;
      stderr += chunk.toString();
      const m = stderr.match(/DevTools listening on (ws:\/\/[^\s]+)/);
      if (m) {
        resolved = true;
        stderr = '';
        clearTimeout(timer);
        resolve(m[1]);
      }
    };
    proc.stdout.resume();
    proc.stderr.on('data', onData);
    proc.on('exit', (code) => {
      clearTimeout(timer);
      reject(new Error(`Chrome exited ${code}: ${stderr}`));
    });
  });

  // Fetch or create page target websocket URL
  const portMatch = wsUrl.match(/:(\d+)\//);
  const debugPort = portMatch[1];
  let pageTarget = null;
  for (let i = 0; i < 20; i++) {
    const targets = await (await fetch(`http://127.0.0.1:${debugPort}/json/list`)).json();
    pageTarget = targets.find((t) => t.type === 'page' && t.webSocketDebuggerUrl);
    if (pageTarget) break;
    await new Promise((r) => setTimeout(r, 150));
  }
  if (!pageTarget) {
    pageTarget = await (await fetch(`http://127.0.0.1:${debugPort}/json/new?about:blank`, { method: 'PUT' })).json();
  }
  return { proc, pageWsUrl: pageTarget.webSocketDebuggerUrl, userDataDir };
}

async function main() {
  fs.mkdirSync(path.join(OUT_DIR, 'textures'), { recursive: true });
  fs.mkdirSync(path.join(OUT_DIR, 'renders'), { recursive: true });

  const { server, port } = await startStaticServer();
  const { proc, pageWsUrl, userDataDir } = await launchChrome();
  const cdp = new CdpClient(pageWsUrl);

  try {
    await cdp.send('Page.enable');
    await cdp.send('Runtime.enable');
    await cdp.send('Emulation.setDeviceMetricsOverride', {
      width: 1280,
      height: 720,
      deviceScaleFactor: 1,
      mobile: false
    });

    // Mandatory silent browser preload before any page script runs
    const silenceCode = fs.readFileSync(path.join(ROOT, 'scripts/silence-browser.js'), 'utf8');
    await cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: silenceCode });

    console.log(`[A+] Loading http://127.0.0.1:${port}/index.html ...`);
    // Use non-blocking location assignment so CDP never stalls on subresource load
    await cdp.evalJson(`(location.href = ${JSON.stringify(`http://127.0.0.1:${port}/index.html`)}, true)`);
    await new Promise((r) => setTimeout(r, 800));

    // Wait for Three.js scene & applyScenePreset to be ready
    for (let i = 0; i < 40; i++) {
      try {
        const ready = await cdp.evalJson(`Boolean(window.THREE && typeof applyScenePreset === 'function' && typeof scene !== 'undefined' && typeof camera !== 'undefined' && typeof renderer !== 'undefined')`, 3000);
        if (ready) break;
      } catch {}
      await new Promise((r) => setTimeout(r, 300));
    }

    // Step A: Apply target venue synchronously (while rAF and async texture loaders are active)
    console.log(`[A+] Switching Web scene to venue="${VENUE}" ...`);
    await cdp.evalJson(`(() => {
      applyScenePreset(${JSON.stringify(VENUE)}, { persist: false });
      if (typeof resetProgressiveSceneForRun === 'function') resetProgressiveSceneForRun();
      return true;
    })()`, 30000);

    // Step B: Wait on Node side (2.2s) for async JPG/PNG textures (e.g. regolith_albedo.jpg) to finish loading
    await new Promise((r) => setTimeout(r, 2200));

    // Step C: Freeze rAF, hide DOM & SkinnedMesh characters synchronously
    const initInfo = await cdp.evalJson(`(() => {
      window.requestAnimationFrame = () => 0;

      // Hide DOM HUD/menus for clean pure-3D benchmark captures
      for (const el of document.querySelectorAll('body > *:not(canvas)')) {
        el.style.display = 'none';
      }

      // Keep all venue, courtFloor, courtLine/courtMark/courtZone, hoop, and indoor roots; hide only dynamic characters/balls/racks/markers
      const hideRootSet = new Set();
      for (const g of [
        typeof playerGroup !== 'undefined' ? playerGroup : null,
        typeof shooterGroup !== 'undefined' ? shooterGroup : null,
        typeof passerGroup !== 'undefined' ? passerGroup : null,
        typeof ballMesh !== 'undefined' ? ballMesh : null,
        typeof ballRackGroup !== 'undefined' ? ballRackGroup : null,
        typeof spotMarker !== 'undefined' ? spotMarker : null,
        typeof guideRing !== 'undefined' ? guideRing : null
      ]) {
        if (g) hideRootSet.add(g);
      }
      if (typeof balls !== 'undefined' && Array.isArray(balls)) {
        for (const b of balls) if (b?.mesh) hideRootSet.add(b.mesh);
      }
      if (typeof courtFloor !== 'undefined' && courtFloor && !courtFloor.name) courtFloor.name = 'courtFloor';

      const hiddenNames = [];
      for (const ch of scene.children) {
        if (ch.isLight) continue;
        const nm = (ch.name || '').toLowerCase();
        const isCharOrBall = hideRootSet.has(ch) ||
          nm.includes('player') || nm.includes('shooter') || nm.includes('passer') ||
          nm.includes('rebound') || nm.includes('ball') || nm.includes('rack') ||
          nm.includes('defender') || nm.includes('avatar') || nm.includes('spot') ||
          nm.includes('marker') || nm.includes('indicator') || nm.includes('shadow');
        if (isCharOrBall) {
          ch.visible = false;
          hiddenNames.push(ch.name || ch.type);
        }
      }
      // Hide only SkinnedMesh characters directly (never climb up and hide shared scene Groups containing courtLine/courtFloor!)
      scene.traverse((o) => {
        if (o.isSkinnedMesh) {
          o.visible = false;
          hiddenNames.push('Skinned:' + (o.name || o.type));
        }
      });

      scene.updateMatrixWorld(true);
      const courtSpec = typeof COURT !== 'undefined' && COURT ? { hoopZ: COURT.hoopZ, midZ: COURT.midZ, width: COURT.width, length: COURT.length } : null;
      return {
        threeRevision: window.THREE?.REVISION || 'unknown',
        envChildren: typeof environmentRoot !== 'undefined' && environmentRoot ? environmentRoot.children.length : -1,
        hiddenNames: Array.from(new Set(hiddenNames)),
        courtSpec
      };
    })()`, 30000);
    console.log('[A+] Web init info:', JSON.stringify(initInfo));

    // Wait a couple of frames for async textures/updates
    await new Promise((r) => setTimeout(r, 600));

    // Phase 1 + Phase 2 in-page audit & lossless extraction
    console.log('[A+] Running Phase 1 Audit + Phase 2 Scene Graph Extraction...');
    const extractAck = await cdp.evalJson(`(async () => {
      scene.updateMatrixWorld(true);

      // Identify pure venue roots (exclude dynamic player/ball/rack)
      const excludeRoots = new Set();
      if (typeof playerGroup !== 'undefined' && playerGroup) excludeRoots.add(playerGroup);
      if (typeof shooterGroup !== 'undefined' && shooterGroup) excludeRoots.add(shooterGroup);
      if (typeof ballMesh !== 'undefined' && ballMesh) excludeRoots.add(ballMesh);
      if (typeof ballRackGroup !== 'undefined' && ballRackGroup) excludeRoots.add(ballRackGroup);
      if (typeof balls !== 'undefined' && Array.isArray(balls)) {
        for (const b of balls) if (b?.mesh) excludeRoots.add(b.mesh);
      }

      function isExcluded(obj) {
        let cur = obj;
        while (cur) {
          if (excludeRoots.has(cur)) return true;
          if (!cur.visible) return true;
          cur = cur.parent;
        }
        return false;
      }

      const audit = {
        venue: ${JSON.stringify(VENUE)},
        threeRevision: window.THREE?.REVISION || 'unknown',
        meshCount: 0,
        instancedMeshCount: 0,
        totalInstanceCount: 0,
        totalVertices: 0,
        totalTriangles: 0,
        materialTypes: {},
        textureChannels: { map: 0, normalMap: 0, roughnessMap: 0, metalnessMap: 0, alphaMap: 0, emissiveMap: 0, bumpMap: 0 },
        shaderMaterials: [],
        lights: [],
        fog: null,
        background: null,
        renderer: {
          toneMapping: renderer.toneMapping,
          toneMappingExposure: renderer.toneMappingExposure,
          outputColorSpace: renderer.outputColorSpace || null
        }
      };

      if (scene.fog) {
        audit.fog = {
          type: scene.fog.isFogExp2 ? 'FogExp2' : 'Fog',
          color: '#' + scene.fog.color.getHexString(),
          near: scene.fog.near ?? null,
          far: scene.fog.far ?? null,
          density: scene.fog.density ?? null
        };
      }
      if (scene.background && scene.background.isColor) {
        audit.background = '#' + scene.background.getHexString();
      }

      // Texture deduplication & lossless PNG export
      const texMap = new Map();
      const textures = []; // { id, width, height, wrapS, wrapT, repeat, offset, colorSpace, flipY, dataUrl }

      function registerTexture(tex, channel) {
        if (!tex) return -1;
        audit.textureChannels[channel] = (audit.textureChannels[channel] || 0) + 1;
        if (texMap.has(tex)) return texMap.get(tex);

        let dataUrl = null;
        let w = 0, h = 0;
        try {
          const img = tex.image;
          if (img) {
            if (img instanceof HTMLCanvasElement) {
              w = img.width; h = img.height;
              dataUrl = img.toDataURL('image/png');
            } else if (img instanceof HTMLImageElement || img instanceof ImageBitmap) {
              w = img.naturalWidth || img.width; h = img.naturalHeight || img.height;
              const c = document.createElement('canvas');
              c.width = w; c.height = h;
              c.getContext('2d').drawImage(img, 0, 0);
              dataUrl = c.toDataURL('image/png');
            } else if (img.data && img.width && img.height) {
              // DataTexture
              w = img.width; h = img.height;
              const c = document.createElement('canvas');
              c.width = w; c.height = h;
              const ctx = c.getContext('2d');
              const idata = ctx.createImageData(w, h);
              const src = img.data;
              if (src.length === w * h * 4) {
                for (let i = 0; i < src.length; i++) idata.data[i] = src[i];
              } else if (src.length === w * h * 3) {
                for (let i = 0, j = 0; i < src.length; i += 3, j += 4) {
                  idata.data[j] = src[i]; idata.data[j+1] = src[i+1]; idata.data[j+2] = src[i+2]; idata.data[j+3] = 255;
                }
              }
              ctx.putImageData(idata, 0, 0);
              dataUrl = c.toDataURL('image/png');
            }
          }
        } catch (e) {
          dataUrl = null;
        }
        const id = textures.length;
        texMap.set(tex, id);
        textures.push({
          id,
          name: tex.name || ('tex_' + id),
          width: w,
          height: h,
          repeat: [tex.repeat?.x ?? 1, tex.repeat?.y ?? 1],
          offset: [tex.offset?.x ?? 0, tex.offset?.y ?? 0],
          flipY: tex.flipY !== false,
          colorSpace: tex.colorSpace || 'srgb',
          dataUrl
        });
        return id;
      }

      const matMap = new Map();
      const materials = [];

      function registerMaterial(m, ownerName) {
        if (!m) return -1;
        if (matMap.has(m)) return matMap.get(m);
        const type = m.type || 'Unknown';
        audit.materialTypes[type] = (audit.materialTypes[type] || 0) + 1;

        const id = materials.length;
        matMap.set(m, id);

        if (m.isShaderMaterial) {
          const uniformNames = Object.keys(m.uniforms || {});
          audit.shaderMaterials.push({
            id,
            ownerName,
            name: m.name || ('shader_' + id),
            uniforms: uniformNames,
            transparent: !!m.transparent,
            depthWrite: m.depthWrite !== false,
            side: m.side,
            blending: m.blending
          });
        }

        // Capture any custom onBeforeCompile injected overlay texture & bounds (e.g., lunarMarkings + lunarMarkingBounds)
        let overlayMapId = -1;
        let overlayBounds = null;
        if (typeof m.onBeforeCompile === 'function' && m.onBeforeCompile !== THREE.Material.prototype.onBeforeCompile) {
          try {
            const fakeShader = { uniforms: {}, vertexShader: '', fragmentShader: '' };
            m.onBeforeCompile(fakeShader, renderer);
            for (const [uk, uv] of Object.entries(fakeShader.uniforms || {})) {
              const val = uv?.value;
              if (val && val.isTexture && overlayMapId < 0) {
                overlayMapId = registerTexture(val, 'overlayMap');
              } else if (val && val.isVector4 && uk.toLowerCase().includes('bound')) {
                overlayBounds = [val.x, val.y, val.z, val.w];
              }
            }
          } catch {}
        }

        const rec = {
          id,
          type,
          name: m.name || ('mat_' + id),
          color: m.color ? [m.color.r, m.color.g, m.color.b] : [1, 1, 1],
          emissive: m.emissive ? [m.emissive.r, m.emissive.g, m.emissive.b] : [0, 0, 0],
          emissiveIntensity: m.emissiveIntensity ?? 1,
          roughness: m.roughness ?? 0.8,
          metalness: m.metalness ?? 0.0,
          opacity: m.opacity ?? 1.0,
          transparent: !!m.transparent,
          alphaTest: m.alphaTest ?? 0.0,
          side: m.side ?? 0,
          fog: m.fog !== false,
          depthWrite: m.depthWrite !== false,
          blending: m.blending ?? 1,
          vertexColors: !!m.vertexColors,
          flatShading: !!m.flatShading,
          wireframe: !!m.wireframe,
          map: registerTexture(m.map, 'map'),
          normalMap: registerTexture(m.normalMap, 'normalMap'),
          roughnessMap: registerTexture(m.roughnessMap, 'roughnessMap'),
          metalnessMap: registerTexture(m.metalnessMap, 'metalnessMap'),
          alphaMap: registerTexture(m.alphaMap, 'alphaMap'),
          emissiveMap: registerTexture(m.emissiveMap, 'emissiveMap'),
          bumpMap: registerTexture(m.bumpMap, 'bumpMap'),
          bumpScale: m.bumpScale ?? 1.0,
          overlayMap: overlayMapId,
          overlayBounds,
          isShaderMaterial: !!m.isShaderMaterial,
          shaderOwner: m.isShaderMaterial ? ownerName : null
        };
        materials.push(rec);
        return id;
      }

      // Geometry binary chunks collected as base64 per mesh (simple, zero corruption)
      const meshes = [];
      const tmpMat = new THREE.Matrix4();

      scene.traverse((obj) => {
        if (obj.isLight && !isExcluded(obj)) {
          const wp = new THREE.Vector3();
          obj.getWorldPosition(wp);
          const lRec = {
            name: obj.name || obj.type,
            type: obj.type,
            color: '#' + obj.color.getHexString(),
            groundColor: obj.groundColor ? ('#' + obj.groundColor.getHexString()) : null,
            intensity: obj.intensity,
            position: wp.toArray(),
            distance: obj.distance ?? 0,
            angle: obj.angle ?? 0,
            penumbra: obj.penumbra ?? 0,
            castShadow: !!obj.castShadow
          };
          if (obj.target) {
            const tp = new THREE.Vector3();
            obj.target.getWorldPosition(tp);
            lRec.target = tp.toArray();
          }
          audit.lights.push(lRec);
          return;
        }

        if (!obj.isMesh || isExcluded(obj)) return;
        const g = obj.geometry;
        if (!g || !g.attributes?.position) return;

        const isInst = !!obj.isInstancedMesh;
        const instCount = isInst ? obj.count : 1;
        if (isInst) {
          audit.instancedMeshCount++;
          audit.totalInstanceCount += instCount;
        } else {
          audit.meshCount++;
        }

        const posAttr = g.attributes.position;
        const normAttr = g.attributes.normal;
        const uvAttr = g.attributes.uv;
        const colAttr = g.attributes.color;
        const idxAttr = g.index;

        const vCount = posAttr.count;
        const tCount = idxAttr ? Math.floor(idxAttr.count / 3) : Math.floor(vCount / 3);
        audit.totalVertices += vCount * instCount;
        audit.totalTriangles += tCount * instCount;

        // Material(s)
        const matIds = Array.isArray(obj.material)
          ? obj.material.map((mm) => registerMaterial(mm, obj.name || 'mesh'))
          : [registerMaterial(obj.material, obj.name || 'mesh')];

        // Pack Float32 arrays into raw arrays for binary serialization in Node
        const positions = new Float32Array(vCount * 3);
        for (let i = 0; i < vCount; i++) {
          positions[i*3] = posAttr.getX(i);
          positions[i*3+1] = posAttr.getY(i);
          positions[i*3+2] = posAttr.getZ(i);
        }
        let normals = null;
        if (normAttr) {
          normals = new Float32Array(vCount * 3);
          for (let i = 0; i < vCount; i++) {
            normals[i*3] = normAttr.getX(i);
            normals[i*3+1] = normAttr.getY(i);
            normals[i*3+2] = normAttr.getZ(i);
          }
        }
        let uvs = null;
        if (uvAttr) {
          uvs = new Float32Array(vCount * 2);
          for (let i = 0; i < vCount; i++) {
            uvs[i*2] = uvAttr.getX(i);
            uvs[i*2+1] = uvAttr.getY(i);
          }
        }
        let colors = null;
        if (colAttr) {
          colors = new Float32Array(vCount * 3);
          for (let i = 0; i < vCount; i++) {
            colors[i*3] = colAttr.getX(i);
            colors[i*3+1] = colAttr.getY(i);
            colors[i*3+2] = colAttr.getZ(i);
          }
        }
        let indices = null;
        if (idxAttr) {
          indices = new Uint32Array(idxAttr.count);
          for (let i = 0; i < idxAttr.count; i++) indices[i] = idxAttr.getX(i);
        }

        function f32ToB64(ta) {
          if (!ta) return null;
          const bytes = new Uint8Array(ta.buffer, ta.byteOffset, ta.byteLength);
          let bin = '';
          const chunk = 0x8000;
          for (let i = 0; i < bytes.length; i += chunk) {
            bin += String.fromCharCode.apply(null, bytes.subarray(i, i + chunk));
          }
          return btoa(bin);
        }

        let instanceMatrices = null;
        let instanceColors = null;
        if (isInst) {
          const im = new Float32Array(instCount * 16);
          for (let k = 0; k < instCount; k++) {
            obj.getMatrixAt(k, tmpMat);
            im.set(tmpMat.elements, k * 16);
          }
          instanceMatrices = f32ToB64(im);
          if (obj.instanceColor) {
            const ic = new Float32Array(instCount * 3);
            for (let k = 0; k < instCount; k++) {
              ic[k*3] = obj.instanceColor.getX(k);
              ic[k*3+1] = obj.instanceColor.getY(k);
              ic[k*3+2] = obj.instanceColor.getZ(k);
            }
            instanceColors = f32ToB64(ic);
          }
        }

        // Submesh groups if multi-material
        const groups = g.groups && g.groups.length > 0 ? g.groups : null;

        meshes.push({
          id: 'mesh_' + meshes.length,
          name: obj.name || ('Mesh_' + meshes.length),
          parentName: obj.parent?.name || '',
          isInstanced: isInst,
          instanceCount: instCount,
          worldMatrix: Array.from(obj.matrixWorld.elements),
          materialIds: matIds,
          groups,
          castShadow: !!obj.castShadow,
          receiveShadow: !!obj.receiveShadow,
          renderOrder: obj.renderOrder || 0,
          vertexCount: vCount,
          indexCount: indices ? indices.length : 0,
          positionsB64: f32ToB64(positions),
          normalsB64: f32ToB64(normals),
          uvsB64: f32ToB64(uvs),
          colorsB64: f32ToB64(colors),
          indicesB64: f32ToB64(indices),
          instanceMatricesB64: instanceMatrices,
          instanceColorsB64: instanceColors
        });
      });

      const resp = await fetch('/__aplus_upload', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ audit, textures, materials, meshes })
      });
      if (!resp.ok) throw new Error('Upload failed: ' + resp.status);
      return { ok: true, meshCount: meshes.length, texCount: textures.length };
    })()`, 180000);
    const extractResult = uploadedExtractResult;
    if (!extractResult) throw new Error('No uploaded extract payload received');

    // Write textures to lossless PNG files & pack geometry into single geometry.bin
    let texSaved = 0;
    const texManifest = [];
    for (const t of extractResult.textures) {
      let fileRel = null;
      if (t.dataUrl && t.dataUrl.startsWith('data:image/png;base64,')) {
        fileRel = `textures/tex_${t.id}.png`;
        const buf = Buffer.from(t.dataUrl.slice('data:image/png;base64,'.length), 'base64');
        fs.writeFileSync(path.join(OUT_DIR, fileRel), buf);
        texSaved++;
      }
      texManifest.push({
        id: t.id,
        name: t.name,
        width: t.width,
        height: t.height,
        repeat: t.repeat,
        offset: t.offset,
        flipY: t.flipY,
        colorSpace: t.colorSpace,
        file: fileRel
      });
    }

    const binChunks = [];
    let binOffset = 0;
    function appendB64(b64) {
      if (!b64) return { offset: -1, length: 0 };
      const buf = Buffer.from(b64, 'base64');
      // 4-byte alignment
      const pad = (4 - (binOffset % 4)) % 4;
      if (pad > 0) {
        binChunks.push(Buffer.alloc(pad));
        binOffset += pad;
      }
      const offset = binOffset;
      binChunks.push(buf);
      binOffset += buf.length;
      return { offset, length: buf.length };
    }

    const meshManifest = [];
    for (const m of extractResult.meshes) {
      const pos = appendB64(m.positionsB64);
      const norm = appendB64(m.normalsB64);
      const uv = appendB64(m.uvsB64);
      const col = appendB64(m.colorsB64);
      const idx = appendB64(m.indicesB64);
      const instM = appendB64(m.instanceMatricesB64);
      const instC = appendB64(m.instanceColorsB64);
      meshManifest.push({
        id: m.id,
        name: m.name,
        parentName: m.parentName,
        isInstanced: m.isInstanced,
        instanceCount: m.instanceCount,
        worldMatrix: m.worldMatrix,
        materialIds: m.materialIds,
        groups: m.groups,
        castShadow: m.castShadow,
        receiveShadow: m.receiveShadow,
        renderOrder: m.renderOrder,
        vertexCount: m.vertexCount,
        indexCount: m.indexCount,
        pos, norm, uv, col, idx, instM, instC
      });
    }

    fs.writeFileSync(path.join(OUT_DIR, 'geometry.bin'), Buffer.concat(binChunks));

    // Capture 5 canonical fixed-camera Web ground-truth renders!
    const cameras = [
      { id: 'cam0_top_key', pos: [0.0, 2.35, 3.6], lookAt: [0.0, 2.15, -8.36], fov: 50 },
      { id: 'cam1_left_corner', pos: [-7.2, 2.2, -5.8], lookAt: [0.0, 2.2, -8.36], fov: 52 },
      { id: 'cam2_right_wing', pos: [7.6, 2.5, -1.8], lookAt: [-1.5, 2.2, -8.36], fov: 52 },
      { id: 'cam3_hoop_closeup', pos: [0.0, 2.8, -2.5], lookAt: [0.0, 3.0, -8.36], fov: 48 },
      { id: 'cam4_wide_overview', pos: [0.0, 6.2, 8.5], lookAt: [0.0, 1.8, -10.0], fov: 55 }
    ];

    for (const cam of cameras) {
      await cdp.evalJson(`(() => {
        camera.fov = ${cam.fov};
        camera.aspect = 1280 / 720;
        camera.position.set(${cam.pos[0]}, ${cam.pos[1]}, ${cam.pos[2]});
        camera.lookAt(${cam.lookAt[0]}, ${cam.lookAt[1]}, ${cam.lookAt[2]});
        camera.updateProjectionMatrix();
        camera.updateMatrixWorld(true);
        renderer.render(scene, camera);
        return true;
      })()`);
      await new Promise((r) => setTimeout(r, 120));
      const shot = await cdp.send('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(path.join(OUT_DIR, 'renders', `web_${cam.id}.png`), Buffer.from(shot.data, 'base64'));
    }

    const fullManifest = {
      schemaVersion: 'aiba-aplus-v1',
      venue: VENUE,
      extractedAt: new Date().toISOString(),
      audit: extractResult.audit,
      cameras,
      textures: texManifest,
      materials: extractResult.materials,
      meshes: meshManifest,
      geometryBinBytes: binOffset
    };

    fs.writeFileSync(path.join(OUT_DIR, 'audit.json'), JSON.stringify(extractResult.audit, null, 2));
    fs.writeFileSync(path.join(OUT_DIR, 'manifest.json'), JSON.stringify(fullManifest));

    console.log(`[A+] DONE! Venue=${VENUE}`);
    console.log(`  Meshes=${extractResult.audit.meshCount}, InstancedMeshes=${extractResult.audit.instancedMeshCount} (instances=${extractResult.audit.totalInstanceCount})`);
    console.log(`  Vertices=${extractResult.audit.totalVertices}, Triangles=${extractResult.audit.totalTriangles}`);
    console.log(`  Materials=${extractResult.materials.length}, ShaderMaterials=${extractResult.audit.shaderMaterials.length}`);
    console.log(`  Textures saved=${texSaved}/${texManifest.length}, geometry.bin=${(binOffset / 1024).toFixed(1)} KB`);
    console.log(`  5 Web ground-truth renders saved to ${path.join(OUT_DIR, 'renders')}`);
  } finally {
    cdp.close();
    proc.kill('SIGTERM');
    server.close();
    try { fs.rmSync(userDataDir, { recursive: true, force: true }); } catch {}
  }
}

main().catch((err) => {
  console.error('[A+] FAILED:', err);
  process.exit(1);
});
