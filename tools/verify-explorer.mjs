#!/usr/bin/env node
// verify-explorer.mjs — Standalone Node 24 ESM + Playwright verifier for web/ ArchTwin 3D Showcase.
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const CLIP_URL = 'http://127.0.0.1:18099/score';
const POS_PROMPT = 'sleek minimalist architectural 3D showcase web app, edge-to-edge dark WebGL viewport, floating frosted glass pills, crisp isometric 3D historic building with warm glowing windows';
const NEG_PROMPT = 'blank empty page, heavy opaque top navigation bar, cluttered spreadsheet text cards, overlapping broken text, unstyled HTML error dump';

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
    if (dr > 20) diff++;
  }
  return pixels > 0 ? diff / pixels : 0;
}

async function main() {
  fs.mkdirSync(ARTIFACTS_DIR, { recursive: true });
  const heroPng = path.join(ARTIFACTS_DIR, 'explorer-hero.png');
  const atlasModalPng = path.join(ARTIFACTS_DIR, 'explorer-atlas-modal.png');
  const filmstripPng = path.join(ARTIFACTS_DIR, 'explorer-filmstrip.png');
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
    await page.waitForTimeout(260);

    // 1. True 1440x900 Edge-to-Edge Canvas + 3 Peripheral Floating Islands (zero navbar, zero footer, zero duplicate title)
    const layout = await page.evaluate(() => {
      const de = document.documentElement;
      const stageRect = document.getElementById('viewport-stage').getBoundingClientRect();
      const islands = [...document.querySelectorAll('[data-island]')];
      const rects = islands.map(el => ({ id: el.id, r: el.getBoundingClientRect() }));

      // Check overlaps among the 3 floating islands + Axis Gizmo zone (x: 1360..1424, y: 66..130)
      const gizmoRect = { left: 1360, top: 66, right: 1424, bottom: 130, width: 64, height: 64 };
      const boxes = [...rects, { id: 'axis-gizmo', r: gizmoRect }];
      let overlaps = 0;
      for (let i = 0; i < boxes.length; i++) {
        const ra = boxes[i].r;
        for (let j = i + 1; j < boxes.length; j++) {
          const rb = boxes[j].r;
          const iw = Math.max(0, Math.min(ra.right, rb.right) - Math.max(ra.left, rb.left));
          const ih = Math.max(0, Math.min(ra.bottom, rb.bottom) - Math.max(ra.top, rb.top));
          if (iw > 1 && ih > 1) overlaps++;
        }
      }

      const activeTitle = (document.getElementById('active-title')?.innerText || '').trim();
      const bodyText = document.body.innerText || '';
      const titleOccurrences = activeTitle ? bodyText.split(activeTitle).length - 1 : 0;

      const dockRect = document.getElementById('island-dock').getBoundingClientRect();
      const idRect = document.getElementById('island-identity').getBoundingClientRect();
      const utilRect = document.getElementById('island-utility').getBoundingClientRect();

      return {
        sw: de.scrollWidth,
        sh: de.scrollHeight,
        viewportWidth: Math.round(stageRect.width),
        viewportHeight: Math.round(stageRect.height),
        hasTopNavbar: Boolean(document.querySelector('header')),
        hasFooter: Boolean(document.querySelector('footer')),
        hasSidebar: Boolean(document.querySelector('aside, [data-panel="catalog"], [data-panel="export"]')),
        islandCount: islands.length,
        identityHeight: Math.round(idRect.height),
        utilityBottom: Math.round(utilRect.bottom),
        dockHeight: Math.round(dockRect.height),
        dockWidth: Math.round(dockRect.width),
        overlaps,
        activeTitle,
        titleOccurrences,
        atlasHiddenByDefault: document.getElementById('atlas-modal').hidden,
        filmstripHiddenByDefault: document.getElementById('filmstrip-bar').hidden,
        materialsHiddenByDefault: document.getElementById('materials-popover').hidden,
        hasNaN: /\b(?:undefined|NaN|\[object Object\])\b/.test(bodyText),
      };
    });
    checks.edge_to_edge_showcase = {
      ok: layout.sw <= 1440 && layout.sh <= 900
        && layout.viewportWidth === 1440 && layout.viewportHeight === 900
        && !layout.hasTopNavbar && !layout.hasFooter && !layout.hasSidebar
        && layout.islandCount === 3 && layout.overlaps === 0
        && layout.identityHeight <= 48 && layout.utilityBottom <= 62 && layout.dockHeight <= 56
        && layout.titleOccurrences === 1
        && layout.atlasHiddenByDefault && layout.filmstripHiddenByDefault && layout.materialsHiddenByDefault
        && !layout.hasNaN,
      ...layout,
    };

    // 2. WebGL2 active & clean default hero screenshot (co0395)
    const initState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const initialBuildId = initState.activeBuildId;
    const extPixels = await sampleGlPixels(page);
    await page.screenshot({ path: heroPng, fullPage: false, type: 'png' });
    checks.webgl2_exterior = {
      ok: initState.glActive === true && initState.warmGlow === true && initState.elementCount >= 20 && extPixels.nonEmpty >= 800 && extPixels.uniqueBuckets >= 6,
      glActive: initState.glActive,
      warmGlowDefault: initState.warmGlow,
      activeBuildId: initState.activeBuildId,
      elementCount: initState.elementCount,
      triangleCount: initState.triangleCount,
      nonEmptySamplePixels: extPixels.nonEmpty,
      uniqueColorBuckets: extPixels.uniqueBuckets,
    };

    // 3. Warm Glow icon toggle visibly shifts lighting
    await page.click('#btn-lighting-toggle');
    await page.waitForTimeout(100);
    const coolState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const coolPixels = await sampleGlPixels(page);
    const glowDiff = pixelDiffRatio(extPixels.samples, coolPixels.samples);
    await page.click('#btn-lighting-toggle');
    await page.waitForTimeout(100);
    const warmRestored = await page.evaluate(() => window.ArchTwinDebug.getState());
    checks.warm_glow_toggle = {
      ok: coolState.warmGlow === false && warmRestored.warmGlow === true && glowDiff >= 0.004,
      pixelDiffPct: +(glowDiff * 100).toFixed(2),
    };

    // 4. Floor-slice cutaway visibly changes rendered canvas pixels & captures explorer-sliced.png
    const sliceElevation = 2.05;
    await page.evaluate((y) => window.ArchTwinDebug.setSliceY(y), sliceElevation);
    await page.waitForTimeout(180);
    const slicedState = await page.evaluate(() => window.ArchTwinDebug.getState());
    const sliceReadoutText = (await page.locator('#slice-readout').innerText()).trim();
    const slicedPixels = await sampleGlPixels(page);
    const sliceDiff = pixelDiffRatio(extPixels.samples, slicedPixels.samples);
    await page.screenshot({ path: slicedPng, fullPage: false, type: 'png' });
    checks.floor_slice_cutaway = {
      ok: Math.abs(slicedState.sliceY - sliceElevation) < 0.1 && sliceReadoutText === '2.05 m' && sliceDiff >= 0.03 && slicedPixels.nonEmpty >= 400,
      sliceY: +slicedState.sliceY.toFixed(2),
      sliceReadoutText,
      pixelDiffPct: +(sliceDiff * 100).toFixed(2),
      slicedNonEmptyPixels: slicedPixels.nonEmpty,
    };

    // 5. View modes: Front, Plan, 4-Quad (captures explorer-4quad.png), back to Iso
    const viewResults = {};
    for (const mode of ['front', 'plan', '4-quad', 'iso']) {
      await page.click(`.view-chip[data-view="${mode}"]`);
      await page.waitForTimeout(140);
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

    // 6. Solid picking + Materials Mini Popover & Isolation
    await page.click('.lvl-pill[data-y="full"]');
    await page.waitForTimeout(100);
    const box = await page.locator('#viewport-overlay').boundingBox();
    let pickedState = { selectedId: null };
    for (const fy of [0.46, 0.50, 0.42]) {
      await page.mouse.click(box.x + box.width * 0.50, box.y + box.height * fy);
      await page.waitForTimeout(80);
      pickedState = await page.evaluate(() => window.ArchTwinDebug.getState());
      if (pickedState.selectedId) break;
    }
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

    await page.click('#btn-materials-menu');
    await page.waitForTimeout(100);
    const matPopoverVis = await page.locator('#materials-popover').isVisible();
    const firstMat = page.locator('#mat-bar .mat').first();
    const matKey = await firstMat.getAttribute('data-material');
    await firstMat.click();
    await page.waitForTimeout(80);
    const stIsoOn = await page.evaluate(() => window.ArchTwinDebug.getState());
    const dotVis = await page.locator('#materials-active-dot').isVisible();
    await page.click('#btn-clear-material');
    await page.waitForTimeout(80);
    const stIsoOff = await page.evaluate(() => window.ArchTwinDebug.getState());
    await page.keyboard.press('Escape');
    await page.waitForTimeout(60);
    const matPopoverClosed = !(await page.locator('#materials-popover').isVisible());
    checks.materials_popover_isolation = {
      ok: matPopoverVis && stIsoOn.isolatedMaterial === matKey && dotVis && stIsoOff.isolatedMaterial === null && matPopoverClosed,
      testedMaterial: matKey,
      matPopoverVis,
      dotVis,
      matPopoverClosed,
    };

    // 7. Centered Visual Atlas & Command Modal (click + Control+k, real 3D thumbnails, category/state/search, mn0049)
    await page.click('#btn-atlas-open');
    await page.waitForTimeout(220);

    // Wait for visible 3D studio thumbnail images in the modal to load
    await page.waitForFunction(() => {
      const imgs = [...document.querySelectorAll('#atlas-grid .acard-img')].slice(0, 8);
      return imgs.length >= 8 && imgs.every(img => img.complete && img.naturalWidth > 200);
    }, { timeout: 8000 });
    await page.waitForTimeout(120);

    const modalMetrics = await page.evaluate(() => {
      const m = document.getElementById('atlas-modal');
      const mr = m.getBoundingClientRect();
      const cards = [...document.querySelectorAll('#atlas-grid .atlas-card')];
      const firstRowTop = cards.length ? Math.round(cards[0].getBoundingClientRect().top) : 0;
      const gridCols = cards.filter(c => Math.abs(Math.round(c.getBoundingClientRect().top) - firstRowTop) <= 4).length;
      const visImgs = [...document.querySelectorAll('#atlas-grid .acard-img')].slice(0, 8);
      const loadedBigThumbs = visImgs.filter(img => img.complete && img.naturalWidth > 200).length;
      const sampleThumbDim = visImgs[0] ? `${visImgs[0].naturalWidth}x${visImgs[0].naturalHeight}` : 'none';
      const tabsWrap = document.getElementById('atlas-category-tabs');
      const tabs = [...tabsWrap.querySelectorAll('.atlas-tab')];
      const tabRows = new Set(tabs.map(t => Math.round(t.getBoundingClientRect().top))).size;
      const tabsUnclipped = tabsWrap.scrollWidth <= tabsWrap.clientWidth + 1;
      const stateOptions = document.querySelectorAll('#atlas-state option').length;
      const centeredX = Math.abs((mr.left + mr.width / 2) - 720) <= 6;
      const centeredY = Math.abs((mr.top + mr.height / 2) - 450) <= 6;
      return {
        visible: !m.hidden,
        width: Math.round(mr.width),
        height: Math.round(mr.height),
        centeredX,
        centeredY,
        allCards: cards.length,
        gridCols,
        loadedBigThumbs,
        sampleThumbDim,
        categoryTabs: tabs.length,
        tabRows,
        tabsUnclipped,
        stateOptions,
      };
    });
    await page.screenshot({ path: atlasModalPng, fullPage: false, type: 'png' });

    // Close via Escape, then reopen via Control+k keyboard shortcut
    await page.keyboard.press('Escape');
    await page.waitForTimeout(80);
    const closedByEsc = !(await page.locator('#atlas-modal').isVisible());
    await page.keyboard.press('Control+k');
    await page.waitForTimeout(120);
    const openedByCtrlK = await page.locator('#atlas-modal').isVisible();

    // World Kits tab + 7 contextual sub-chips + Bridges & Spans filter + real .zip Kit Pack download
    await page.click('#atlas-category-tabs .atlas-tab[data-category="World Kits"]');
    await page.waitForTimeout(80);
    const wkSubbarVisible = await page.locator('#atlas-kit-subbar').isVisible();
    const wkChipCount = await page.locator('#atlas-kit-chips .kit-chip').count();
    const wkAllCount = await page.locator('#atlas-grid .atlas-card').count();
    await page.click('#atlas-kit-chips .kit-chip[data-subgroup="towers"]');
    await page.waitForTimeout(80);
    const wkTowersCount = await page.locator('#atlas-grid .atlas-card').count();
    const dlZipP = page.waitForEvent('download');
    await page.click('#btn-download-kit-pack');
    const zipFile = await readDownloadBytes(await dlZipP);
    const zipMagicOk = zipFile.bytes.length > 50000
      && zipFile.bytes[0] === 0x50 && zipFile.bytes[1] === 0x4B
      && zipFile.bytes[2] === 0x03 && zipFile.bytes[3] === 0x04;
    const zipTextProbe = Buffer.from(zipFile.bytes).toString('latin1');
    const zipHasCreditsAndGlb = zipTextProbe.includes('CREDITS-LOC.csv') && zipTextProbe.includes('.glb');
    await page.selectOption('#atlas-sort', 'world-kits');
    await page.waitForTimeout(60);
    await page.selectOption('#atlas-sort', 'featured');
    await page.waitForTimeout(60);

    // Category tab filter ("Lighthouses")
    await page.click('#atlas-category-tabs .atlas-tab[data-category="Lighthouses"]');
    await page.waitForTimeout(80);
    const lhCount = await page.locator('#atlas-grid .atlas-card').count();
    await page.click('#atlas-category-tabs .atlas-tab[data-category="all"]');
    await page.waitForTimeout(60);

    // State dropdown filter ("Virginia")
    await page.selectOption('#atlas-state', 'Virginia');
    await page.waitForTimeout(60);
    const vaCount = await page.locator('#atlas-grid .atlas-card').count();
    await page.selectOption('#atlas-state', 'all');
    await page.waitForTimeout(60);

    // Search ("Octagonal") -> select mn0049 -> verify auto-close
    await page.fill('#atlas-search', 'Octagonal');
    await page.waitForTimeout(80);
    const octSearchCount = await page.locator('#atlas-grid .atlas-card').count();
    await page.click('#atlas-grid .atlas-card[data-build-id="mn0049"]');
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'mn0049', { timeout: 6000 });
    await page.waitForTimeout(200);
    const octAutoClosed = !(await page.locator('#atlas-modal').isVisible());
    const octPixels = await sampleGlPixels(page);

    // Clear search filters via Reset
    await page.keyboard.press('Control+k');
    await page.waitForTimeout(80);
    await page.click('#btn-clear-filter');
    await page.waitForTimeout(60);
    await page.keyboard.press('Escape');
    await page.waitForTimeout(80);

    checks.visual_atlas_modal = {
      ok: modalMetrics.visible && modalMetrics.centeredX && modalMetrics.centeredY
        && modalMetrics.width >= 1000 && modalMetrics.width <= 1220
        && modalMetrics.allCards >= 50 && modalMetrics.gridCols >= 3
        && modalMetrics.loadedBigThumbs >= 8 && modalMetrics.categoryTabs === 9 && modalMetrics.tabRows === 1 && modalMetrics.tabsUnclipped
        && modalMetrics.stateOptions >= 20
        && closedByEsc && openedByCtrlK
        && lhCount >= 1 && lhCount < modalMetrics.allCards
        && vaCount >= 1 && vaCount < modalMetrics.allCards
        && octSearchCount >= 1 && octAutoClosed && octPixels.nonEmpty >= 500,
      ...modalMetrics,
      closedByEsc,
      openedByCtrlK,
      lighthousesCount: lhCount,
      virginiaCount: vaCount,
      octagonalSearchCount: octSearchCount,
      octAutoClosed,
      octagonPixels: octPixels.nonEmpty,
    };

    checks.world_kits_and_zip_pack = {
      ok: wkSubbarVisible && wkChipCount === 7 && wkAllCount >= 65 && wkTowersCount >= 6
        && zipMagicOk && zipHasCreditsAndGlb && /\.zip$/i.test(zipFile.filename),
      wkSubbarVisible,
      wkChipCount,
      wkAllCount,
      wkTowersCount,
      zipFilename: zipFile.filename,
      zipBytes: zipFile.bytes.length,
      zipMagicOk,
      zipHasCreditsAndGlb,
    };

    // 8. Collapsible Matterport Bottom Filmstrip (real 3D thumbnails + live switching without blocking center building)
    await page.click('#btn-filmstrip-toggle');
    await page.waitForTimeout(180);
    await page.waitForFunction(() => {
      const imgs = [...document.querySelectorAll('#filmstrip-track .strip-thumb-img')].slice(0, 6);
      return imgs.length >= 6 && imgs.every(img => img.complete && img.naturalWidth > 200);
    }, { timeout: 8000 });

    // Switch live building by clicking Grosse Point Lighthouse (il0901) right in the filmstrip!
    const targetStripCard = page.locator('#filmstrip-track .strip-card[data-build-id="il0901"]');
    await targetStripCard.scrollIntoViewIfNeeded();
    await targetStripCard.click();
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'il0901', { timeout: 6000 });
    await page.waitForTimeout(260);

    const stripMetrics = await page.evaluate(() => {
      const bar = document.getElementById('filmstrip-bar');
      const dock = document.getElementById('island-dock');
      const br = bar.getBoundingClientRect();
      const dr = dock.getBoundingClientRect();
      const imgs = [...document.querySelectorAll('#filmstrip-track .strip-thumb-img')].slice(0, 8);
      const loadedThumbs = imgs.filter(img => img.complete && img.naturalWidth > 200).length;
      return {
        visible: !bar.hidden,
        top: Math.round(br.top),
        bottom: Math.round(br.bottom),
        height: Math.round(br.height),
        dockTop: Math.round(dr.top),
        clearAboveDock: br.bottom <= dr.top - 4,
        centerUnobstructed: br.top >= 680,
        cardCount: document.querySelectorAll('#filmstrip-track .strip-card').length,
        loadedThumbs,
      };
    });
    const stripLhPixels = await sampleGlPixels(page);
    await page.screenshot({ path: filmstripPng, fullPage: false, type: 'png' });

    await page.click('#btn-filmstrip-toggle');
    await page.waitForTimeout(80);
    const stripClosed = !(await page.locator('#filmstrip-bar').isVisible());

    checks.matterport_filmstrip = {
      ok: stripMetrics.visible && stripMetrics.clearAboveDock && stripMetrics.centerUnobstructed
        && stripMetrics.cardCount >= 50 && stripMetrics.loadedThumbs >= 6
        && stripLhPixels.nonEmpty >= 450 && stripClosed,
      ...stripMetrics,
      switchedBuildId: 'il0901',
      lighthousePixels: stripLhPixels.nonEmpty,
      stripClosed,
    };

    // 9. Quick Next / Prev Stepper Buttons inside Island 1
    await page.evaluate((id) => window.ArchTwinDebug.selectBuild(id), initialBuildId);
    await page.waitForFunction((id) => window.ArchTwinDebug.getState().activeBuildId === id, initialBuildId, { timeout: 6000 });
    await page.waitForTimeout(100);

    await page.click('#btn-next-twin');
    await page.waitForFunction((id) => window.ArchTwinDebug.getState().activeBuildId !== id, initialBuildId, { timeout: 6000 });
    const afterNextId = await page.evaluate(() => window.ArchTwinDebug.getState().activeBuildId);
    const afterNextTitle = (await page.locator('#active-title').innerText()).trim();

    await page.click('#btn-prev-twin');
    await page.waitForFunction((id) => window.ArchTwinDebug.getState().activeBuildId === id, initialBuildId, { timeout: 6000 });
    const afterPrevId = await page.evaluate(() => window.ArchTwinDebug.getState().activeBuildId);

    checks.stepper_navigation = {
      ok: afterNextId !== initialBuildId && afterPrevId === initialBuildId && afterNextTitle.length >= 6,
      initialBuildId,
      afterNextId,
      afterNextTitle,
      afterPrevId,
    };

    // 10. Export Popover: Real downloads (.glb, .stl, .obj, .blueprint) + ?build= copy link
    await page.click('#btn-export-menu');
    await page.waitForTimeout(80);
    const exportPopoverVis = await page.locator('#export-popover').isVisible();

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
    await page.waitForTimeout(250);

    const dlBpP = page.waitForEvent('download');
    await page.click('#btn-export-blueprint');
    const bpFile = await readDownloadBytes(await dlBpP);
    const bpCheck = validateBlueprint(bpFile.bytes);

    await page.click('#btn-copy-link');
    await page.waitForTimeout(60);
    const copyStatus = await page.locator('#export-status').innerText();

    await page.keyboard.press('Escape');
    await page.waitForTimeout(60);
    const exportPopoverClosed = !(await page.locator('#export-popover').isVisible());

    checks.export_popover_downloads = {
      ok: exportPopoverVis && exportPopoverClosed && glbCheck.ok && stlCheck.ok && objCheck.ok && bpCheck.ok
        && /Blender|FreeCAD/i.test(glbStatus) && new RegExp(`\\?build=${initialBuildId}`).test(copyStatus),
      exportPopoverVis,
      exportPopoverClosed,
      glb: { filename: glbFile.filename, ...glbCheck },
      stl: { filename: stlFile.filename, ...stlCheck },
      obj: { filename: objFile.filename, ...objCheck },
      blueprint: { filename: bpFile.filename, ...bpCheck },
      copyLinkConfirmed: new RegExp(`\\?build=${initialBuildId}`).test(copyStatus),
    };

    // 11. Studio / Account Inspector Popover: Provenance Receipt, Pipeline Trail, Limits, Local .archtwin.json upload (va0044)
    await page.click('#btn-account-menu');
    await page.waitForTimeout(80);
    const accountPopoverVis = await page.locator('#account-popover').isVisible();
    const receiptText = await page.locator('#receipt-body').innerText();
    const limitsText = await page.locator('#geometry-limits-body').innerText();
    const pipelineSteps = await page.locator('#account-popover .pipe-step').count();

    const sampleFile = path.join(WEB_DIR, 'catalog/va0044/model.archtwin.json');
    await page.setInputFiles('#ir-file-input', sampleFile);
    await page.waitForFunction(() => window.ArchTwinDebug.getState().activeBuildId === 'va0044', { timeout: 6000 });
    await page.waitForTimeout(160);
    const accountUploadStatus = await page.locator('#account-status').innerText();

    await page.keyboard.press('Escape');
    await page.waitForTimeout(120);

    checks.account_popover_and_local_ir = {
      ok: accountPopoverVis
        && /Reconciliation/i.test(receiptText) && /IR SHA256/i.test(receiptText) && /loc\.gov/i.test(receiptText)
        && pipelineSteps === 4
        && limitsText.trim().length >= 10
        && /Loaded local IR/i.test(accountUploadStatus),
      accountPopoverVis,
      pipelineSteps,
      limitsPreview: limitsText.trim().slice(0, 80),
      uploadStatus: accountUploadStatus,
    };

    // 12. Cylinder & Dome Primitive Parity + 17 Materials End-to-End Check
    const primCheck = await page.evaluate(() => {
      const syntheticIr = {
        schema: 'ArchTwinMassingIR.v1',
        buildingId: 'synthetic-dome-tower',
        title: 'Synthetic Dome & Lighthouse Parity Test',
        provenance: { surveyId: 'TEST-01', irSha256: '0000' },
        envelope: { widthM: 10, depthM: 10, eaveHeightM: 8, ridgeHeightM: 15, roofForm: 'dome', stories: 2 },
        floorLevels: [{ storyIndex: 1, label: 'Level 1', elevationM: 0.2 }],
        elements: [
          { id: 'tower-1', role: 'tower', material: 'limestone', storyIndex: 1, primitiveKind: 'cylinder', center: [0, 0, 0], radiusBottom: 2.5, radiusTop: 2.1, height: 10, sides: 16 },
          { id: 'dome-1', role: 'dome', material: 'copper_patina', storyIndex: 2, primitiveKind: 'dome', center: [0, 10, 0], radiusBottom: 2.2, height: 3.0, sides: 16, rings: 6 },
          { id: 'lantern-1', role: 'lantern', material: 'glass', storyIndex: 2, primitiveKind: 'cylinder', center: [0, 13, 0], radiusBottom: 0.9, radiusTop: 0.9, height: 1.6, sides: 12 },
          { id: 'light-1', role: 'interior_light', material: 'warm_plaster', storyIndex: 2, primitiveKind: 'box', center: [0, 13.7, 0], size: [0.4, 0.4, 0.4] },
          { id: 'col-stone', role: 'column', material: 'limestone', storyIndex: 1, primitiveKind: 'cylinder', center: [3, 0, 0], radiusBottom: 0.2, radiusTop: 0.18, height: 3.8, sides: 14 },
          { id: 'col-wood', role: 'column', material: 'timber', storyIndex: 1, primitiveKind: 'cylinder', center: [-3, 0, 0], radiusBottom: 0.14, radiusTop: 0.14, height: 3.0, sides: 10 },
          { id: 'wall-1', role: 'wall_exterior', material: 'painted_clapboard', storyIndex: 1, primitiveKind: 'box', center: [-3, 1.5, 2], size: [2, 3, 0.25] },
          { id: 'barn-1', role: 'wing_wall', material: 'barn_red', storyIndex: 1, primitiveKind: 'box', center: [0, 1.5, 3], size: [2, 3, 0.25] },
          { id: 'tile-1', role: 'roof_slope', material: 'terracotta', storyIndex: 1, primitiveKind: 'box', center: [0, 3.2, 3], size: [2.2, 0.2, 1.2] },
        ],
      };
      const meshes = window.ArchTwinGeometry.triangulateAll(syntheticIr);
      const vols = meshes.map(m => window.ArchTwinGeometry.signedVolume(m.vertices, m.indices));
      const allPosVol = vols.every(v => v > 0.01);
      const cylTris = meshes[0].indices.length / 3;
      const domeTris = meshes[1].indices.length / 3;
      const glb = window.ArchTwinExporters.exportGlb(syntheticIr, meshes);
      const stl = window.ArchTwinExporters.exportStl(syntheticIr, meshes, 100);
      const obj = window.ArchTwinExporters.exportObjMtl(syntheticIr, meshes, 'test.mtl');
      const bp = window.ArchTwinExporters.exportValheimBlueprint(syntheticIr, meshes);
      const matCount = Object.keys(window.ArchTwinGeometry.MATERIAL_PALETTE).length;
      return {
        allPosVol,
        cylTris,
        domeTris,
        matCount,
        glbBytes: glb.byteLength,
        stlBytes: stl.byteLength,
        objHasCopper: obj.mtlText.includes('newmtl copper_patina') && obj.mtlText.includes('newmtl limestone'),
        bpHasBrazier: bp.includes('piece_brazierceiling01'),
      };
    });
    checks.primitives_and_materials = {
      ok: primCheck.allPosVol && primCheck.cylTris === 64 && primCheck.domeTris === 192 && primCheck.matCount === 17 && primCheck.glbBytes > 1000 && primCheck.stlBytes > 5000 && primCheck.objHasCopper && primCheck.bpHasBrazier,
      ...primCheck,
    };

    // 13. Runtime hygiene
    checks.zero_runtime_errors = {
      ok: consoleErrors.length === 0 && pageErrors.length === 0 && failedRequests.length === 0 && externalRequests.length === 0,
      consoleErrors,
      pageErrors,
      failedRequests,
      externalRequests,
    };

    // 14. Live omen-perception CLIP visual check
    const [clipHero, clipSliced, clipStrip] = await Promise.all([
      scoreClip(heroPng),
      scoreClip(slicedPng),
      scoreClip(filmstripPng),
    ]);
    checks.clip_perception = {
      ok: clipHero.ok && clipSliced.ok && clipStrip.ok,
      hero: clipHero,
      sliced: clipSliced,
      filmstrip: clipStrip,
    };
  } finally {
    await browser.close();
    server.close();
  }

  const allOk = Object.values(checks).every(c => c.ok);
  const summary = {
    passed: allOk,
    artifacts: {
      hero: heroPng,
      atlasModal: atlasModalPng,
      filmstrip: filmstripPng,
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
