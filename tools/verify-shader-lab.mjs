#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const args = process.argv.slice(2);
let candidatePath = '';
let outDir = '';
for (let i = 0; i < args.length; i++) {
  if (args[i] === '--candidate' && args[i + 1]) candidatePath = path.resolve(args[++i]);
  else if (args[i] === '--out-dir' && args[i + 1]) outDir = path.resolve(args[++i]);
}

function emit(passed, score, seeds, diagnostics, seedScores = {}) {
  const payload = {
    passed,
    schema_valid: passed,
    exit_code: passed ? 0 : 1,
    oracle_score: Number(score.toFixed(4)),
    baseline_score: 0.0,
    holdout_seeds: seeds,
    diagnostics: String(diagnostics).slice(0, 1400),
    seed_scores: seedScores,
  };
  console.log(JSON.stringify(payload));
  process.exit(passed ? 0 : 1);
}

if (!candidatePath || !fs.existsSync(candidatePath)) {
  emit(false, 0.0, 0, `missing candidate file: ${candidatePath}`);
}

const src = fs.readFileSync(candidatePath, 'utf8');
const loc = src.split('\n').filter(l => l.trim().length > 0).length;
if (loc > 260) {
  emit(false, 0.05, 5, `policy_error: non-blank LoC ${loc} > 260`);
}

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const WEB_DIR = path.join(ROOT, 'web');
const MIME = { '.html': 'text/html', '.js': 'application/javascript', '.json': 'application/json' };

const server = http.createServer((req, res) => {
  const u = (req.url || '/').split('?')[0];
  if (u === '/candidate.js') {
    res.writeHead(200, { 'Content-Type': 'application/javascript' });
    res.end(src);
    return;
  }
  const fp = path.resolve(WEB_DIR, '.' + u);
  if (!fp.startsWith(WEB_DIR) || !fs.existsSync(fp) || fs.statSync(fp).isDirectory()) {
    res.writeHead(404); res.end(); return;
  }
  res.writeHead(200, { 'Content-Type': MIME[path.extname(fp)] || 'application/octet-stream' });
  fs.createReadStream(fp).pipe(res);
});

await new Promise(r => server.listen(0, '127.0.0.1', r));
const port = server.address().port;

const browser = await chromium.launch({
  headless: true,
  args: ['--no-sandbox', '--disable-dev-shm-usage', '--use-gl=angle', '--use-angle=swiftshader', '--enable-webgl'],
});

try {
  const page = await browser.newPage({ viewport: { width: 420, height: 260 }, deviceScaleFactor: 1 });
  const pageErrors = [];
  const consoleErrors = [];
  page.on('pageerror', e => pageErrors.push(e.message));
  page.on('console', m => { if (m.type() === 'error') consoleErrors.push(m.text()); });

  await page.setContent(`<!doctype html><html><body style="margin:0;background:#08101f">
    <canvas id="gl" width="420" height="260" style="width:420px;height:260px;display:block"></canvas>
    <script src="http://127.0.0.1:${port}/massing_gl.js"></script>
    <script src="http://127.0.0.1:${port}/candidate.js"></script>
  </body></html>`, { waitUntil: 'networkidle' });

  const readIr = (id) => JSON.parse(fs.readFileSync(path.join(WEB_DIR, `catalog/${id}/model.archtwin.json`), 'utf8'));
  const irBodie = readIr('nc0497');
  const irGeorge = readIr('ak0257');
  const irFort = readIr('fl0132');

  let evalRes;
  try {
    evalRes = await page.evaluate(({ irBodie, irGeorge, irFort }) => {
    const lab = window.ArchTwinVisionShaderLab;
    if (!lab || typeof lab.createRenderer !== 'function' || typeof lab.getFragmentShaderSource !== 'function') {
      return { ok: false, err: 'window.ArchTwinVisionShaderLab must export createRenderer(glCanvas) and getFragmentShaderSource()' };
    }
    const fsSrc = String(lab.getFragmentShaderSource() || '');
    const hasDfdx = /dFdx\s*\(/.test(fsSrc) && /dFdy\s*\(/.test(fsSrc);
    const hasBands = /horizontal_bands|uDaymarkMode|daymark/i.test(fsSrc);
    const hasEaveAo = /eave|uMaxY|uMinY|ao/i.test(fsSrc);

    const canvas = document.getElementById('gl');
    const r = lab.createRenderer(canvas);
    if (!r || typeof r.renderModel !== 'function') {
      return { ok: false, err: 'createRenderer(canvas) must return { renderModel(ir, opts) }' };
    }

    const gl = canvas.getContext('webgl2');
    function samplePixels() {
      const w = canvas.width, h = canvas.height;
      const buf = new Uint8Array(w * h * 4);
      gl.readPixels(0, 0, w, h, gl.RGBA, gl.UNSIGNED_BYTE, buf);
      let nonBg = 0, darkModel = 0, brightModel = 0, greenRoof = 0, sumLum = 0;
      const colStripes = [];
      for (let y = 0; y < h; y++) {
        let rowLum = 0, rowCnt = 0;
        for (let x = 0; x < w; x++) {
          const i = (y * w + x) * 4;
          const R = buf[i], G = buf[i + 1], B = buf[i + 2];
          // background is dark navy (R<20, G<30, B<50)
          if (R > 26 || G > 36 || B > 58) {
            nonBg++;
            const lum = 0.2126 * R + 0.7152 * G + 0.0722 * B;
            sumLum += lum;
            if (lum < 85) darkModel++;
            if (lum > 170) brightModel++;
            if (G > R + 22 && G > B + 8) greenRoof++;
            if (x > w * 0.42 && x < w * 0.58) { rowLum += lum; rowCnt++; }
          }
        }
        if (rowCnt > 4) colStripes.push(rowLum / rowCnt);
      }
      // Count horizontal luminance transitions along center column (stripe detector!)
      let transitions = 0;
      for (let k = 2; k < colStripes.length; k++) {
        const a = colStripes[k - 2] > 125;
        const b = colStripes[k] > 125;
        if (a !== b) transitions++;
      }
      return { nonBg, darkModel, brightModel, greenRoof, meanLum: nonBg ? sumLum / nonBg : 0, transitions };
    }

    // 1. Bodie Island with horizontal black/white daymark bands
    const t0 = performance.now();
    r.renderModel(irBodie, { viewMode: 'iso', daymarkPattern: 'horizontal_bands', bumpStrength: 1.0, albedoTints: {} });
    const bodieStats = samplePixels();

    // 2. St. George with custom emerald green roof tint + bump vs flat bump=0
    r.renderModel(irGeorge, { viewMode: 'iso', daymarkPattern: 'none', bumpStrength: 1.0, albedoTints: { roof_slope: '#0D704D', wall_exterior: '#F4F1EA' } });
    const georgeStats = samplePixels();

    // 3. Fort Jefferson with brick bump & benchmark 10 frames for WebGL frame time
    const f0 = performance.now();
    for (let k = 0; k < 10; k++) {
      r.renderModel(irFort, { viewMode: 'iso', daymarkPattern: 'none', bumpStrength: 1.0, yaw: 0.62 + k * 0.04, albedoTints: {} });
    }
    const msPerFrame = (performance.now() - f0) / 10.0;
    const fortStats = samplePixels();

    return { ok: true, hasDfdx, hasBands, hasEaveAo, bodieStats, georgeStats, fortStats, msPerFrame, totalMs: performance.now() - t0 };
  }, { irBodie, irGeorge, irFort });
  } catch (err) {
    emit(false, 0.08, 5, `candidate_eval_exception: ${err?.message || err}`);
  }

  if (!evalRes.ok || pageErrors.length > 0 || consoleErrors.length > 0) {
    emit(false, 0.10, 5, `runtime_or_shader_error: ${evalRes.err || ''} pageErrors=[${pageErrors.join('; ')}] consoleErrors=[${consoleErrors.join('; ')}]`);
  }

  // Optional artifact export when --out-dir is passed (for our Lab A/B visual sheet!)
  if (outDir) {
    fs.mkdirSync(outDir, { recursive: true });
    for (const [name, ir, opts] of [
      ['bodie_shader_lab.png', irBodie, { viewMode: 'iso', daymarkPattern: 'horizontal_bands', bumpStrength: 1.0, albedoTints: {} }],
      ['stgeorge_shader_lab.png', irGeorge, { viewMode: 'iso', daymarkPattern: 'none', bumpStrength: 1.0, albedoTints: { roof_slope: '#0D704D', wall_exterior: '#F4F1EA' } }],
      ['fort_shader_lab.png', irFort, { viewMode: 'iso', daymarkPattern: 'none', bumpStrength: 1.0, albedoTints: {} }],
    ]) {
      await page.evaluate(({ ir, opts }) => {
        const c = document.getElementById('gl');
        const r = window._labR || (window._labR = window.ArchTwinVisionShaderLab.createRenderer(c));
        r.renderModel(ir, opts);
      }, { ir, opts });
      await page.screenshot({ path: path.join(outDir, name), type: 'png' });
    }
  }

  const s1 = (evalRes.hasDfdx && evalRes.hasBands && evalRes.hasEaveAo) ? 1.0 : 0.0;
  const s2 = (evalRes.bodieStats.nonBg > 3500 && evalRes.bodieStats.transitions >= 3 && evalRes.bodieStats.brightModel > 300 && evalRes.bodieStats.darkModel > 250) ? 1.0 : 0.0;
  const s3 = (evalRes.georgeStats.nonBg > 3500 && evalRes.georgeStats.greenRoof > 350) ? 1.0 : 0.0;
  const s4 = (evalRes.fortStats.nonBg > 3500 && evalRes.fortStats.meanLum > 50) ? 1.0 : 0.0;
  const s5 = (evalRes.msPerFrame < 45.0) ? 1.0 : 0.0; // generous for SwiftShader CPU GL; GPU is < 2ms

  const seedScores = {
    s1_shader_features: s1,
    s2_bodie_stripes: s2,
    s3_stgeorge_emerald_tint: s3,
    s4_fort_render: s4,
    s5_frame_budget: s5,
  };
  const avg = Object.values(seedScores).reduce((a, b) => a + b, 0) / 5.0;
  const passed = Object.values(seedScores).every(v => v >= 0.99);
  const bonus = passed ? Math.max(0, (260 - loc) / 260) * 0.04 : 0;
  const diag = `${passed ? 'PASS' : 'FAIL'}(loc=${loc} ms=${evalRes.msPerFrame.toFixed(1)} bodieTr=${evalRes.bodieStats.transitions} georgeG=${evalRes.georgeStats.greenRoof} nonBg=${evalRes.bodieStats.nonBg} dfdx=${evalRes.hasDfdx} bands=${evalRes.hasBands})`;
  emit(passed, avg + bonus, 5, diag, seedScores);
} finally {
  await browser.close();
  server.close();
}
