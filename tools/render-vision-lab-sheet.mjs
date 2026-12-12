#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const LAB_DIR = path.join(ROOT, 'data/vision-lab');
const RESULTS = JSON.parse(fs.readFileSync(path.join(LAB_DIR, 'vision-lab-results.json'), 'utf8'));
const OUT_PATH = path.join(ROOT, 'docs/screenshots/vision-lab-experiments.png');
fs.mkdirSync(path.dirname(OUT_PATH), { recursive: true });

function uri(p) {
  if (!p || !fs.existsSync(p)) return '';
  const mime = p.toLowerCase().endsWith('.png') ? 'image/png' : 'image/jpeg';
  return `data:${mime};base64,${fs.readFileSync(p).toString('base64')}`;
}
const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');

// Section 1: Shader A/B Lab rows
const abHtml = (RESULTS.exp2_shader_ab_blind || []).map(r => {
  const basePath = path.join(ROOT, `web/catalog/${r.id}/thumb.png`);
  const labMap = { nc0497: 'bodie_shader_lab.png', ak0257: 'stgeorge_shader_lab.png', fl0132: 'fort_shader_lab.png' };
  const labPath = path.join(LAB_DIR, 'shader-renders', labMap[r.id] || '');
  const winBadge = r.mappedWinner === 'shader_lab'
    ? `<span class="badge win">BLIND VLM WINNER: PROCEDURAL SHADER LAB</span>`
    : (r.mappedWinner === 'baseline' ? `<span class="badge base">BLIND VLM WINNER: BASELINE</span>` : `<span class="badge tie">TIE</span>`);
  return `
    <div class="ab-row">
      <div class="tile"><img src="${uri(r.photo)}" /><span class="lbl">REAL PHOTO · ${esc(r.name)}</span></div>
      <div class="tile"><img src="${uri(basePath)}" /><span class="lbl">BASELINE (massing_gl.js)</span></div>
      <div class="tile"><img src="${uri(labPath)}" /><span class="lbl">FACTORY SHADER LAB (dFdx bump + tint + stripes)</span></div>
      <div class="card-info">
        <div class="cid">${esc(r.id)} · ${esc(r.name)}</div>
        ${winBadge}
        <div class="score-line">Blind scores: A=${r.score_a} · B=${r.score_b} (swapped=${r.swapped}) · conf=${Math.round((r.confidence||0)*100)}% · ${r.elapsedMs}ms</div>
        <div class="reason">${esc(r.reason)}</div>
      </div>
    </div>`;
}).join('\n');

// Section 2: Perspective Ablation (ak0257 iso vs front vs 4-quad)
const akViews = (RESULTS.exp1_perspective_ablation || []).filter(x => x.id === 'ak0257');
const perspHtml = akViews.map(v => `
  <div class="p-card">
    <div class="tile-sm"><img src="${uri(v.render)}" /><span class="lbl">${esc(v.viewKey.toUpperCase())} PROJECTION</span></div>
    <div class="p-meta">
      <div><b>Mat:</b> ${v.material_score} · <b>Sil:</b> ${v.silhouette_score} · <b>Fac:</b> ${v.facade_rhythm_score} · <b>Comp:</b> ${v.composite} (${v.elapsedMs}ms)</div>
      <div class="gap"><b>#1 Gap Caught:</b> ${esc(v.top_silhouette_gap)}</div>
      <div class="gap"><b>Suggested Roof:</b> <code>${esc(v.recommended_roof_form)}</code></div>
    </div>
  </div>`).join('\n');

// Section 3: HABS Sheet 5 vs Front Ortho
const h = RESULTS.exp3_habs_sheet_vs_ortho || {};
const habsSheet = path.join(LAB_DIR, 'habs/ak0257_habs_sheet5.png');
const frontOrtho = path.join(LAB_DIR, 'views/ak0257_front.png');
const dims = h.extracted_dimensions_ft || {};
const mats = h.extracted_material_notes || {};

const html = `<!doctype html><html><head><meta charset="utf-8"/><style>
*{box-sizing:border-box;margin:0;padding:0}
body{width:1720px;background:#070d19;color:#e6edf7;font-family:Inter,-apple-system,sans-serif;padding:24px 28px}
.hdr{display:flex;justify-content:space-between;align-items:flex-end;border-bottom:1px solid #1e2f4d;padding-bottom:14px;margin-bottom:18px}
h1{font-size:24px;color:#f8fafc}
.sub{font-size:13px;color:#94a3b8;margin-top:4px}
.pill{background:#0f1b30;border:1px solid #223556;border-radius:8px;padding:7px 12px;font-size:12px;color:#cbd5e1}
.pill b{color:#38bdf8}
h2{font-size:14px;letter-spacing:.07em;text-transform:uppercase;color:#38bdf8;margin:18px 0 10px}
.ab-row{display:grid;grid-template-columns:360px 360px 360px 1fr;gap:12px;background:#0c1526;border:1px solid #1b2c4a;border-radius:10px;padding:10px;margin-bottom:10px}
.tile,.tile-sm{position:relative;height:215px;border-radius:7px;overflow:hidden;background:#050a14;border:1px solid #1e3150}
.tile-sm{height:230px}
.tile img,.tile-sm img{width:100%;height:100%;object-fit:cover;display:block}
.lbl{position:absolute;top:7px;left:7px;background:rgba(7,13,25,.86);color:#e2e8f0;padding:3px 8px;border-radius:5px;font-size:10px;font-weight:700;border:1px solid #334155}
.card-info{display:flex;flex-direction:column;gap:7px;padding:4px}
.cid{font-size:15px;font-weight:700;color:#f8fafc}
.badge{display:inline-block;align-self:flex-start;padding:3px 9px;border-radius:5px;font-size:11px;font-weight:800}
.win{background:#064e3b;color:#6ee7b7;border:1px solid #10b981}
.base{background:#1e3a8a;color:#bfdbfe;border:1px solid #3b82f6}
.tie{background:#334155;color:#e2e8f0}
.score-line{font-size:11.5px;color:#93c5fd;font-family:ui-monospace,monospace}
.reason,.gap{font-size:12px;color:#cbd5e1;line-height:1.42}
.p-grid{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
.p-card{background:#0c1526;border:1px solid #1b2c4a;border-radius:10px;padding:10px;display:flex;flex-direction:column;gap:8px}
.p-meta{font-size:12px;display:flex;flex-direction:column;gap:5px}
.habs-grid{display:grid;grid-template-columns:560px 440px 1fr;gap:14px;background:#0c1526;border:1px solid #1b2c4a;border-radius:10px;padding:12px}
.habs-img{height:340px;background:#fff;border-radius:7px;overflow:hidden;position:relative;border:1px solid #334155}
.habs-img img{width:100%;height:100%;object-fit:contain;display:block}
.habs-ortho{height:340px;background:#050a14;border-radius:7px;overflow:hidden;position:relative;border:1px solid #1e3150}
.habs-ortho img{width:100%;height:100%;object-fit:contain;display:block}
.kv{background:#091222;border:1px solid #1c2e4d;border-radius:7px;padding:9px 11px;font-size:11.5px;line-height:1.5;color:#cbd5e1}
.kv b{color:#38bdf8}
code{background:#172542;color:#93c5fd;padding:1px 5px;border-radius:4px;font-size:11px}
</style></head><body>
  <div class="hdr">
    <div>
      <h1>ArchTwin · Sovereign Vision Lab Experiments (Factory + qwen4-vision-hybrid)</h1>
      <div class="sub">Blind Procedural Shader A/B · Perspective Alignment Ablation (iso / front / 4-quad) · HABS Measured-Drawing VLM vs Tesseract OCR · $0.00 Cloud</div>
    </div>
    <div class="pill">Seat: <b>${esc(RESULTS.visionSeat)}</b> · Concurrency: <b>C=${RESULTS.concurrency}</b></div>
  </div>

  <h2>Exp 1 · Blind WebGL2 Procedural Shader Lab A/B (Factory-Evolved GLSL vs Baseline)</h2>
  ${abHtml}

  <h2>Exp 2 · Perspective Alignment Ablation on St. George (ak0257): ISO vs FRONT Ortho vs 4-QUAD</h2>
  <div class="p-grid">${perspHtml}</div>

  <h2>Exp 3 · Official HABS Measured-Drawing Sheet 5 vs ArchTwin Front Ortho (VLM vs Tesseract 5.5)</h2>
  <div class="habs-grid">
    <div class="habs-img"><img src="${uri(habsSheet)}" /><span class="lbl">HABS SHEET 5 OF 7 (Tesseract 5.5 = garbage)</span></div>
    <div class="habs-ortho"><img src="${uri(frontOrtho)}" /><span class="lbl">ARCHTWIN FRONT ORTHO RENDER</span></div>
    <div class="card-info">
      <div class="cid">qwen4-vision-hybrid Extraction (${h.elapsedMs}ms · ortho score ${h.ortho_match_score}/5.0)</div>
      <div class="kv"><b>Measured Heights Read Directly From Sheet:</b><br/>
        Eave: <code>${esc(dims.eave)}</code> · Ridge: <code>${esc(dims.ridge)}</code> · Tower Eave: <code>${esc(dims.tower_eave)}</code> · Dome Apex: <code>${esc(dims.dome_apex)}</code></div>
      <div class="kv"><b>Printed MATERIAL NOTES Read Directly From Sheet:</b><br/>
        Foundation: ${esc(mats.foundation)}<br/>
        Walls: ${esc(mats.walls)}<br/>
        Roof Dome: ${esc(mats.roof_dome)} · Other: ${esc(mats.roof_other)}</div>
      <div class="kv"><b>Geometric Discrepancies Caught:</b><br/>
        ${(h.geometry_discrepancies || []).slice(0, 4).map(x => '• ' + esc(x)).join('<br/>')}</div>
    </div>
  </div>
</body></html>`;

const browser = await chromium.launch({ headless: true, args: ['--no-sandbox', '--disable-dev-shm-usage'] });
try {
  const page = await browser.newPage({ viewport: { width: 1720, height: 1000 }, deviceScaleFactor: 1 });
  await page.setContent(html, { waitUntil: 'load' });
  const height = await page.evaluate(() => document.body.scrollHeight);
  await page.setViewportSize({ width: 1720, height });
  await page.screenshot({ path: OUT_PATH, fullPage: true, type: 'png' });
  console.log(JSON.stringify({ ok: true, outPath: OUT_PATH, width: 1720, height }));
} finally {
  await browser.close();
}
