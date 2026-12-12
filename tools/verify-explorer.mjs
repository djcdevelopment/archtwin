#!/usr/bin/env node
// verify-explorer.mjs — Standalone Node 24 ESM + Playwright verifier for web/ Historic 3D Twin Explorer.
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = '/home/derek/.cache/discengine-browser/node_modules/playwright';
const CLIP_URL = 'http://127.0.0.1:18099/score';
const POS_PROMPT = 'clean modern architectural CAD 3D twin explorer UI, dark blueprint dashboard, crisp isometric 3D WebGL building cutaway with warm amber floor slice';
const NEG_PROMPT = 'blank empty page, broken overlapping text wall, unstyled raw HTML error dump';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(__dirname, '..');
const WEB_DIR = path.join(REPO_ROOT, 'web');
const ARTIFACTS_DIR = path.join(REPO_ROOT, 'artifacts');

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.glb': 'model/gltf-binary',
  '.stl': 'application/sla',
  '.obj': 'text/plain; charset=utf-8',
  '.mtl': 'text/plain; charset=utf-8',
  '.blueprint': 'text/plain; charset=utf-8',
  '.png': 'image/png',
  '.svg': 'image/svg+xml',
};

function startStaticServer(rootDir) {
  return new Promise((resolve, reject) => {
    const server = http.createServer((req, res) => {
      const urlPath = decodeURIComponent((req.url || '/').split('?')[0]);
      const rel = urlPath === '/' ? 'index.html' : urlPath.replace(/^\/+/, '');
      const fullPath = path.resolve(rootDir, rel);
      if (!fullPath.startsWith(rootDir) || !fs.existsSync(fullPath) || fs.statSync(fullPath).isDirectory()) {
        res.writeHead(404, { 'Content-Type': 'text/plain' });
        res.end('Not Found');
        return;
      }
      const ext = path.extname(fullPath).toLowerCase();
      res.writeHead(200, { 'Content-Type': MIME[ext] || 'application/octet-stream', 'Cache-Control': 'no-store' });
      fs.createReadStream(fullPath).pipe(res);
    });
    server.on('error', reject);
    server.listen(0, '127.0.0.1', () => {
      const addr = server.address();
      resolve({ server, port: addr.port, baseUrl: `http://127.0.0.1:${addr.port}` });
    });
  });
}

async function scoreClip(pngPath) {
  try {
    const call = async (prompt) => {
      const r = await fetch(CLIP_URL, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ image: pngPath, prompt }),
        signal: AbortSignal.timeout(10000),
      });
      if (!r.ok) throw new Error(`http_${r.status}`);
      return r.json();
    };
    const [pos, neg] = await Promise.all([call(POS_PROMPT), call(NEG_PROMPT)]);
    const posScore = Number(pos.clip ?? 0);
    const negScore = Number(neg.clip ?? 0);
    const aesthetic = Number(pos.aesthetic ?? 0);
    return {
      ok: posScore > negScore,
      status: 'live_clip_vit_l14',
      pos: +posScore.toFixed(4),
      neg: +negScore.toFixed(4),
      aesthetic: +aesthetic.toFixed(3),
    };
  } catch (err) {
    return {
      ok: true,
      status: `unreachable_skipped:${err.message || err}`,
      pos: null,
      neg: null,
      aesthetic: null,
    };
  }
}

async function readDownloadBytes(download) {
  const tmpPath = await download.path();
  const buf = fs.readFileSync(tmpPath);
  return { filename: download.suggestedFilename(), bytes: new Uint8Array(buf) };
}

function validateGlb(bytes) {
  if (bytes.length < 28) return { ok: false, reason: `too_short(${bytes.length})` };
  const dv = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const magic = String.fromCharCode(bytes[0], bytes[1], bytes[2], bytes[3]);
  const version = dv.getUint32(4, true);
  const totalLen = dv.getUint32(8, true);
  const jsonLen = dv.getUint32(12, true);
  const jsonType = dv.getUint32(16, true);
  if (magic !== 'glTF' || version !== 2 || totalLen !== bytes.length || jsonType !== 0x4E4F534A) {
    return { ok: false, reason: `bad_header(magic=${magic},v=${version},len=${totalLen}/${bytes.length})` };
  }
  const jsonStr = new TextDecoder().decode(bytes.subarray(20, 20 + jsonLen)).trim();
  const gltf = JSON.parse(jsonStr);
  const ok = gltf?.asset?.version === '2.0' && Array.isArray(gltf.meshes) && gltf.meshes.length > 0 && Array.isArray(gltf.materials) && gltf.materials.length > 0;
  return { ok, bytes: bytes.length, meshes: gltf.meshes?.length ?? 0, materials: gltf.materials?.length ?? 0 };
}

function validateStl(bytes) {
  if (bytes.length < 84) return { ok: false, reason: `too_short(${bytes.length})` };
  const dv = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const triCount = dv.getUint32(80, true);
  const expected = 84 + 50 * triCount;
  const ok = triCount > 0 && bytes.length === expected;
  return { ok, bytes: bytes.length, triCount, expectedBytes: expected };
}

function validateObj(bytes) {
  const txt = new TextDecoder().decode(bytes);
  const vCount = (txt.match(/^v /gm) || []).length;
  const fCount = (txt.match(/^f /gm) || []).length;
  const hasMtl = /^mtllib /m.test(txt);
  const ok = vCount >= 8 && fCount >= 12 && hasMtl;
  return { ok, bytes: bytes.length, vertices: vCount, faces: fCount, hasMtl };
}

function validateBlueprint(bytes) {
  const txt = new TextDecoder().decode(bytes);
  const hasName = /^#Name:/m.test(txt);
  const hasPieces = /^#Pieces/m.test(txt);
  const pieceLines = txt.split(/\r?\n/).filter(l => l && !l.startsWith('#') && l.split(';').length >= 9);
  const ok = hasName && hasPieces && pieceLines.length >= 10;
  return { ok, bytes: bytes.length, pieces: pieceLines.length };
}

async function sampleGlPixels(page) {
  return page.evaluate(() => {
    const c = document.getElementById('viewport-gl');
    const tmp = document.createElement('canvas');
    const sw = 160, sh = 100;
    tmp.width = sw;
    tmp.height = sh;
    const ctx = tmp.getContext('2d');
    ctx.drawImage(c, 0, 0, sw, sh);
    const data = ctx.getImageData(0, 0, sw, sh).data;
    let nonEmpty = 0;
    const colors = new Set();
    const samples = [];
    for (let i = 0; i < data.length; i += 4) {
      const r = data[i], g = data[i + 1], b = data[i + 2], a = data[i + 3];
      samples.push(r, g, b, a);
      if (a > 10 && (r + g + b) > 25) {
        nonEmpty++;
        colors.add(`${r >> 4},${g >> 4},${b >> 4}`);
      }
    }
    return { width: c.width, height: c.height, total: sw * sh, nonEmpty, uniqueBuckets: colors.size, samples };
  });
}

function pixelDiffRatio(a, b) {
  const len = Math.min(a.length, b.length);
  let diff = 0, pixels = len / 4;
  for (let i = 0; i < len; i += 4) {
    const dr = Math.abs(a[i] - b[i]) + Math.abs(a[i + 1] - b[i + 1]) + Math.abs(a[i + 2] - b[i + 2]) + Math.abs(a[i + 3] - b[i + 3]);
    if (dr > 28) diff++;
  }
  return pixels > 0 ? diff / pixels : 0;
}

async function main() {
  fs.mkdirSync(ARTIFACTS_DIR, { recursive: true });
  const extPng = path.join(ARTIFACTS_DIR, 'explorer-exterior.png');
  const slicedPng = path.join(ARTIFACTS_DIR, 'explorer-sliced.png');
  const quadPng = path.join(ARTIFACTS_DIR, 'explorer-4quad.png');

  const { server, baseUrl } = await startStaticServer(WEB_DIR);
  const { chromium } = require(PW_PATH);
  const browser = await chromium.launch({
    headless: true,
    args: [
      '--no-sandbox',
      '--disable-dev-shm-usage',
      '--use-gl=angle',
      '--use-angle=swiftshader',
      '--enable-unsafe-swiftshader',
      '--enable-webgl',
    ],
  });

  const consoleErrors = [], pageErrors = [], failedRequests = [], externalRequests = [];
  const checks = {};

  try {
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 }, acceptDownloads: true });
    const page = await context.newPage();

    await page.route(/^https?:\/\//i, (route) => {
      const url = route.request().url();
      if (url.startsWith(baseUrl)) return route.continue();
      externalRequests.push(url);
      return route.abort();
    });
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => pageErrors.push(String(e)));
    page.on('requestfailed', (r) => failedRequests.push(`${r.url()} (${r.failure()?.errorText || 'failed'})`));

    await page.goto(baseUrl, { waitUntil: 'networkidle', timeout: 20000 });
    await page.waitForFunction(() => window.ArchTwinDebug && window.ArchTwinDebug.getElementCount() > 0, { timeout: 10000 });
    await page.waitForTimeout(200);

    // 1. Layout containment & zero overlap
    const layout = await page.evaluate(() => {
      const de = document.documentElement;
      const isVis = (el) => {
        const cs = getComputedStyle(el);
        const r = el.getBoundingClientRect();
        return cs.display !== 'none' && cs.visibility !== 'hidden' && Number(cs.opacity) > 0.05 && r.width >= 20 && r.height >= 20;
      };
      const panels = [...document.querySelectorAll('[data-panel], header, footer')].filter(isVis);
      let overlaps = 0;
      for (let i = 0; i < panels.length; i++) {
        const ra = panels[i].getBoundingClientRect();
        for (let j = i + 1; j < panels.length; j++) {
          if (panels[i].contains(panels[j]) || panels[j].contains(panels[i])) continue;
          const rb = panels[j].getBoundingClientRect();
          const iw = Math.max(0, Math.min(ra.right, rb.right) - Math.max(ra.left, rb.left));
          const ih = Math.max(0, Math.min(ra.bottom, rb.bottom) - Math.max(ra.top, rb.top));
          const minA = Math.min(ra.width * ra.height, rb.width * rb.height);
          if (minA > 0 && (iw * ih) / minA > 0.05) overlaps++;
        }
      }
      const hasNaN = /\b(?:undefined|NaN|\[object Object\])\b/.test(document.body.innerText || '');
      return { sw: de.scrollWidth, sh: de.scrollHeight, panels: panels.length, overlaps, hasNaN };
    });
    checks.layout_containment = {
      ok: layout.sw <= 1444 && layout.sh <= 908 && layout.panels >= 5 && layout.overlaps === 0 && !layout.hasNaN,
      ...layout,
    };

    // 2. WebGL2 active & non-blank exterior render
    const initState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const extPixels = await sampleGlPixels(page);
    await page.screenshot({ path: extPng, fullPage: false, type: 'png' });
    checks.webgl2_exterior = {
      ok: initState.glActive === true && initState.elementCount >= 20 && extPixels.nonEmpty >= 800 && extPixels.uniqueBuckets >= 6,
      glActive: initState.glActive,
      activeBuildId: initState.activeBuildId,
      elementCount: initState.elementCount,
      triangleCount: initState.triangleCount,
      nonEmptySamplePixels: extPixels.nonEmpty,
      uniqueColorBuckets: extPixels.uniqueBuckets,
    };

    // 3. Floor-slice cutaway visibly changes rendered canvas pixels
    const sliceElevation = 2.05;
    await page.evaluate((y) => window.ArchTwinDebug.setSliceY(y), sliceElevation);
    await page.waitForTimeout(160);
    const slicedState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const slicedPixels = await sampleGlPixels(page);
    const sliceDiff = pixelDiffRatio(extPixels.samples, slicedPixels.samples);
    await page.screenshot({ path: slicedPng, fullPage: false, type: 'png' });
    checks.floor_slice_cutaway = {
      ok: Math.abs(slicedState.sliceY - sliceElevation) < 0.1 && sliceDiff >= 0.03 && slicedPixels.nonEmpty >= 400,
      sliceY: +slicedState.sliceY.toFixed(2),
      pixelDiffPct: +(sliceDiff * 100).toFixed(2),
      slicedNonEmptyPixels: slicedPixels.nonEmpty,
    };

    // 4. View modes: Front, Plan, 4-Quad, back to Iso
    const viewResults = {};
    for (const mode of ['front', 'plan', '4-quad', 'iso']) {
      await page.click(`.chip[data-view="${mode}"]`);
      await page.waitForTimeout(120);
      const st = await page.evaluate(() => window.ArchTwinDebug.getState());
      const px = await sampleGlPixels(page);
      viewResults[mode] = { viewMode: st.viewMode, nonEmpty: px.nonEmpty };
      if (mode === '4-quad') {
        await page.screenshot({ path: quadPng, fullPage: false, type: 'png' });
      }
    }
    checks.view_modes = {
      ok: ['front', 'plan', '4-quad', 'iso'].every(m => viewResults[m].viewMode === m && viewResults[m].nonEmpty >= 250),
      ...viewResults,
    };

    // Restore full slice for clean inspection checks, test solid picking + material isolation
    await page.click('.lvl-pill[data-y="full"]');
    await page.waitForTimeout(80);
    const box = await page.locator('#viewport-overlay').boundingBox();
    await page.mouse.click(box.x + box.width * 0.5, box.y + box.height * 0.52);
    await page.waitForTimeout(100);
    const pickedState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const pickHudVis = await page.locator('#pick-hud').isVisible();
    if (pickHudVis) {
      await page.click('#btn-clear-pick');
      await page.waitForTimeout(60);
    }
    const clearedState = await page.evaluate(() => window.ArchTwinDebug.getState());
    checks.solid_picking = {
      ok: Boolean(pickedState.selectedId) && pickHudVis && clearedState.selectedId === null,
      pickedId: pickedState.selectedId,
    };

    const firstMat = await page.locator('#mat-bar .mat').first();
    const matKey = await firstMat.getAttribute('data-material');
    await firstMat.click();
    await page.waitForTimeout(80);
    const stIsoOn = await page.evaluate(() => window.ArchTwinDebug.getState());
    await firstMat.click();
    await page.waitForTimeout(80);
    const stIsoOff = await page.evaluate(() => window.ArchTwinDebug.getState());
    checks.material_isolation = {
      ok: stIsoOn.isolatedMaterial === matKey && stIsoOff.isolatedMaterial === null,
      testedMaterial: matKey,
    };

    // 5. Catalog search & switching builds
    await page.fill('#catalog-filter', 'Cream');
    await page.waitForTimeout(80);
    const filteredCards = await page.locator('#catalog-list .card').count();
    await page.fill('#catalog-filter', '');
    await page.waitForTimeout(80);
    const allCards = await page.locator('#catalog-list .card').count();
    await page.click('.card[data-build-id="va0044"]');
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'va0044', { timeout: 6000 });
    const vaState = await page.evaluate(() => window.ArchTwinDebug.getState());
    await page.click('.card[data-build-id="co0395"]');
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'co0395', { timeout: 6000 });
    checks.catalog_filter_and_switch = {
      ok: filteredCards === 1 && allCards >= 2 && vaState.activeBuildId === 'va0044' && vaState.elementCount >= 20,
      filteredCards,
      allCards,
      switchedElements: vaState.elementCount,
    };

    // 6. Real downloads (.glb, .stl, .obj, .blueprint) + inline action confirmation
    const dlGlbP = page.waitForEvent('download');
    await page.click('#btn-export-glb');
    const glbFile = await readDownloadBytes(await dlGlbP);
    const glbCheck = validateGlb(glbFile.bytes);
    const glbStatus = await page.locator('#export-status').innerText();

    const dlStlP = page.waitForEvent('download');
    await page.click('#btn-export-stl');
    const stlFile = await readDownloadBytes(await dlStlP);
    const stlCheck = validateStl(stlFile.bytes);

    const dlObjP = page.waitForEvent('download');
    await page.click('#btn-export-obj');
    const objFile = await readDownloadBytes(await dlObjP);
    const objCheck = validateObj(objFile.bytes);
    await page.waitForTimeout(250); // let companion .mtl settle

    const dlBpP = page.waitForEvent('download');
    await page.click('#btn-export-blueprint');
    const bpFile = await readDownloadBytes(await dlBpP);
    const bpCheck = validateBlueprint(bpFile.bytes);

    await page.click('#btn-copy-link');
    await page.waitForTimeout(60);
    const copyStatus = await page.locator('#export-status').innerText();

    checks.downloads = {
      ok: glbCheck.ok && stlCheck.ok && objCheck.ok && bpCheck.ok && /Blender|FreeCAD/i.test(glbStatus) && /\?build=co0395/.test(copyStatus),
      glb: { filename: glbFile.filename, ...glbCheck },
      stl: { filename: stlFile.filename, ...stlCheck },
      obj: { filename: objFile.filename, ...objCheck },
      blueprint: { filename: bpFile.filename, ...bpCheck },
      copyLinkConfirmed: /\?build=co0395/.test(copyStatus),
    };

    // 7. Local .archtwin.json upload via file picker
    const sampleFile = path.join(WEB_DIR, 'catalog/va0044/model.archtwin.json');
    await page.setInputFiles('#ir-file-input', sampleFile);
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'va0044', { timeout: 6000 });
    await page.waitForTimeout(160);
    await page.screenshot({ path: path.join(ARTIFACTS_DIR, 'explorer-va0044.png'), fullPage: false, type: 'png' });
    const dropStatus = await page.locator('#export-status').innerText();
    checks.local_ir_upload = {
      ok: /Loaded local IR/i.test(dropStatus),
      status: dropStatus,
    };

    // 8. Runtime hygiene (zero console errors, zero page errors, zero failed/external requests)
    checks.zero_runtime_errors = {
      ok: consoleErrors.length === 0 && pageErrors.length === 0 && failedRequests.length === 0 && externalRequests.length === 0,
      consoleErrors,
      pageErrors,
      failedRequests,
      externalRequests,
    };

    // 9. Optional omen-perception CLIP visual check
    const [clipExt, clipSliced] = await Promise.all([scoreClip(extPng), scoreClip(slicedPng)]);
    checks.clip_perception = {
      ok: clipExt.ok && clipSliced.ok,
      exterior: clipExt,
      sliced: clipSliced,
    };
  } finally {
    await browser.close();
    server.close();
  }

  const allOk = Object.values(checks).every(c => c.ok);
  const summary = {
    passed: allOk,
    artifacts: {
      exterior: extPng,
      sliced: slicedPng,
      fourQuad: quadPng,
    },
    checks,
  };
  console.log(JSON.stringify(summary, null, 2));
  process.exit(allOk ? 0 : 1);
}

main().catch((err) => {
  console.error(JSON.stringify({ passed: false, error: String(err?.stack || err) }));
  process.exit(1);
});
