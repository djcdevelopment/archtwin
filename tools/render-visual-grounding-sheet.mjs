#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const reportArgIdx = process.argv.indexOf('--report');
const outArgIdx = process.argv.indexOf('--out');
const REPORT_PATH = reportArgIdx >= 0 ? path.resolve(process.argv[reportArgIdx + 1]) : path.join(ROOT, 'data/vision-cache/pilot-report.json');
const OUT_PATH = outArgIdx >= 0 ? path.resolve(process.argv[outArgIdx + 1]) : path.join(ROOT, 'docs/screenshots/visual-grounding-pilot.png');

const report = JSON.parse(fs.readFileSync(REPORT_PATH, 'utf8'));
fs.mkdirSync(path.dirname(OUT_PATH), { recursive: true });

function toDataUri(filePath) {
  if (!filePath || !fs.existsSync(filePath)) return '';
  const ext = path.extname(filePath).toLowerCase();
  const mime = ext === '.png' ? 'image/png' : 'image/jpeg';
  return `data:${mime};base64,${fs.readFileSync(filePath).toString('base64')}`;
}

function esc(s) {
  return String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
}

function swatch(hex, label) {
  return `<span class="mat-pill"><i class="dot" style="background:${esc(hex || '#888')}"></i>${esc(label)}</span>`;
}

const rowsHtml = report.items.map((it, idx) => {
  const beforeUri = toDataUri(it.beforeThumbPath);
  const photoUri = toDataUri(it.realPhotoPath);
  const afterUri = toDataUri(it.afterThumbPath);
  const delta = Number(it.clipSimDelta || 0);
  const deltaSign = delta >= 0 ? '+' : '';
  const deltaClass = delta > 0.002 ? 'delta-pos' : (delta < -0.002 ? 'delta-neg' : 'delta-flat');
  const beforeLabel = it.beforeLowerMat && it.beforeUpperMat && it.beforeLowerMat !== it.beforeUpperMat
    ? `${it.beforeLowerMat} / ${it.beforeUpperMat}`
    : (it.beforeLowerMat || it.beforePrimaryMat);
  const afterWallLabel = it.afterLowerMat === it.afterUpperMat
    ? it.afterLowerMat
    : `${it.afterLowerMat} / ${it.afterUpperMat}`;
  const confPct = Math.round(Number(it.confidence || 0) * 100);
  const shortLicense = (it.photoLicense || 'Wikimedia Commons').slice(0, 26);

  const afterBadge = it.appliedOverride
    ? `<span class="tag tag-after">AFTER · Visually Grounded</span>`
    : `<span class="tag tag-hold">HELD · conf ${confPct}% &lt; 75% Gate</span>`;
  const afterMatsHtml = it.appliedOverride
    ? `${swatch(it.afterLowerHex, afterWallLabel)} ${swatch(it.afterRoofHex, `roof: ${it.afterRoofMat}`)}`
    : `<span class="cap-meta">Proposed: <b>${esc(afterWallLabel)}</b> / <b>${esc(it.afterRoofMat)}</b> (needs VLM pass)</span>`;

  return `
    <div class="row">
      <div class="col-img">
        <div class="img-frame">
          <img src="${beforeUri}" class="thumb3d" />
          <span class="tag tag-before">BEFORE · Text-Only</span>
        </div>
        <div class="img-cap">
          ${swatch(it.beforeLowerHex, beforeLabel)}
          ${swatch(it.beforeRoofHex, `roof: ${it.beforeRoofMat || 'shingle'}`)}
        </div>
      </div>

      <div class="col-img">
        <div class="img-frame photo-frame">
          <img src="${photoUri}" class="photo-real" />
          <span class="tag tag-photo">REAL PHOTO · ${esc(shortLicense)}</span>
        </div>
        <div class="img-cap">
          <span class="cap-meta">CLIP top-1: <b>${esc(it.clipLowerMat)}</b> wall · <b>${esc(it.clipRoofMat)}</b> roof</span>
        </div>
      </div>

      <div class="col-img">
        <div class="img-frame">
          <img src="${afterUri}" class="thumb3d" />
          ${afterBadge}
        </div>
        <div class="img-cap">
          ${afterMatsHtml}
        </div>
      </div>

      <div class="col-meta">
        <div class="meta-head">
          <span class="row-num">#${idx + 1}</span>
          <span class="item-id">${esc(it.itemId)}</span>
          <span class="state-chip">${esc(it.stateRegion)}</span>
          <span class="conf-chip">conf ${confPct}%</span>
        </div>
        <div class="title">${esc(it.title)}</div>
        <div class="sub">${esc(it.surveyId)} · ${esc(it.archetype)} · ${esc(it.roofForm)} roof</div>
        <div class="metrics">
          <span>CLIP sim: <b>${Number(it.clipSimBefore).toFixed(3)}</b> → <b>${Number(it.clipSimAfter).toFixed(3)}</b> <em class="${deltaClass}">(${deltaSign}${delta.toFixed(3)})</em></span>
          <span>Seat: <b>${esc(it.vlmSeat)}</b></span>
        </div>
        <div class="notes">${esc(it.evidenceNotes)}</div>
      </div>
    </div>`;
}).join('\n');

const meanDelta = Number(report.meanClipSimDelta || 0);
const meanDeltaSign = meanDelta >= 0 ? '+' : '';
const modeLabel = report.liveVisionSeat
  ? `Direct VLM (${report.liveVisionSeat})`
  : `SG8 Degraded Mode: CLIP ViT-L-14 + Regional HSV + Door LLM (${report.activeConfiguration})`;

const html = `<!doctype html>
<html>
<head>
<meta charset="utf-8" />
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body {
    width: 1720px;
    background: #070d19;
    color: #e6edf7;
    font-family: Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
    padding: 24px 28px 28px;
  }
  .header {
    display: flex;
    justify-content: space-between;
    align-items: flex-end;
    padding-bottom: 16px;
    margin-bottom: 16px;
    border-bottom: 1px solid #1e2f4d;
  }
  .header h1 { font-size: 24px; font-weight: 700; letter-spacing: -0.02em; color: #f8fafc; }
  .header .subtitle { font-size: 13px; color: #94a3b8; margin-top: 4px; }
  .stats { display: flex; gap: 10px; flex-wrap: wrap; justify-content: flex-end; }
  .stat {
    background: #0f1b30;
    border: 1px solid #223556;
    border-radius: 8px;
    padding: 7px 12px;
    font-size: 12px;
    color: #cbd5e1;
  }
  .stat b { color: #38bdf8; }
  .stat .pos { color: #4ade80; font-weight: 700; }

  .col-headers {
    display: grid;
    grid-template-columns: 390px 390px 390px 1fr;
    gap: 14px;
    padding: 0 12px 10px;
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.08em;
    text-transform: uppercase;
    color: #64748b;
  }

  .rows { display: flex; flex-direction: column; gap: 12px; }
  .row {
    display: grid;
    grid-template-columns: 390px 390px 390px 1fr;
    gap: 14px;
    background: #0c1526;
    border: 1px solid #1b2c4a;
    border-radius: 12px;
    padding: 12px;
    align-items: stretch;
  }

  .col-img { display: flex; flex-direction: column; gap: 6px; }
  .img-frame {
    position: relative;
    width: 390px;
    height: 224px;
    border-radius: 8px;
    overflow: hidden;
    background: #050a14;
    border: 1px solid #1e3150;
  }
  .photo-frame { background: #111827; }
  .img-frame img { width: 100%; height: 100%; display: block; }
  .thumb3d { object-fit: cover; }
  .photo-real { object-fit: cover; object-position: center; }

  .tag {
    position: absolute;
    top: 8px;
    left: 8px;
    padding: 3px 8px;
    border-radius: 5px;
    font-size: 10px;
    font-weight: 700;
    letter-spacing: 0.04em;
    backdrop-filter: blur(6px);
  }
  .tag-before { background: rgba(153, 27, 27, 0.85); color: #fecaca; border: 1px solid rgba(248, 113, 113, 0.45); }
  .tag-photo  { background: rgba(15, 23, 42, 0.82); color: #e2e8f0; border: 1px solid rgba(148, 163, 184, 0.4); }
  .tag-after  { background: rgba(6, 95, 70, 0.88); color: #a7f3d0; border: 1px solid rgba(52, 211, 153, 0.5); }
  .tag-hold   { background: rgba(146, 64, 14, 0.88); color: #fde68a; border: 1px solid rgba(251, 191, 36, 0.55); }

  .img-cap { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; min-height: 22px; }
  .mat-pill {
    display: inline-flex;
    align-items: center;
    gap: 5px;
    background: #13213a;
    border: 1px solid #24385c;
    border-radius: 5px;
    padding: 2px 7px;
    font-size: 11px;
    color: #dbeafe;
    font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
  }
  .dot { width: 9px; height: 9px; border-radius: 50%; display: inline-block; border: 1px solid rgba(255,255,255,0.35); }
  .cap-meta { font-size: 11px; color: #94a3b8; }
  .cap-meta b { color: #e2e8f0; font-family: ui-monospace, SFMono-Regular, Menlo, monospace; }

  .col-meta {
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    padding: 2px 4px;
    gap: 6px;
  }
  .meta-head { display: flex; gap: 6px; align-items: center; flex-wrap: wrap; }
  .row-num { font-size: 11px; font-weight: 800; color: #38bdf8; }
  .item-id {
    font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
    font-size: 11px;
    background: #172542;
    color: #93c5fd;
    padding: 2px 6px;
    border-radius: 4px;
  }
  .state-chip {
    font-size: 11px;
    background: #162235;
    color: #cbd5e1;
    padding: 2px 6px;
    border-radius: 4px;
  }
  .conf-chip {
    margin-left: auto;
    font-size: 11px;
    font-weight: 700;
    background: #064e3b;
    color: #6ee7b7;
    padding: 2px 7px;
    border-radius: 4px;
  }
  .title { font-size: 16px; font-weight: 700; color: #f8fafc; line-height: 1.2; }
  .sub { font-size: 11.5px; color: #94a3b8; }
  .metrics {
    display: flex;
    flex-direction: column;
    gap: 3px;
    background: #091222;
    border: 1px solid #1c2e4d;
    border-radius: 7px;
    padding: 7px 9px;
    font-size: 11.5px;
    color: #cbd5e1;
  }
  .metrics b { color: #f8fafc; font-family: ui-monospace, SFMono-Regular, Menlo, monospace; }
  .delta-pos { color: #4ade80; font-style: normal; font-weight: 700; }
  .delta-neg { color: #f87171; font-style: normal; font-weight: 700; }
  .delta-flat { color: #94a3b8; font-style: normal; }
  .notes { font-size: 11.5px; line-height: 1.42; color: #cbd5e1; }
  .footer {
    margin-top: 14px;
    font-size: 11px;
    color: #64748b;
    display: flex;
    justify-content: space-between;
  }
</style>
</head>
<body>
  <div class="header">
    <div>
      <h1>${esc(report.sheetTitle || 'ArchTwin · Visual Grounding & Material Fidelity Pilot')}</h1>
      <div class="subtitle">${report.items.length} Showcased (${report.appliedOverrides} Verified Live HABS Landmarks) · ${esc(modeLabel)} · $0.00 Cloud Cost</div>
    </div>
    <div class="stats">
      <div class="stat">Fast Tier: <b>omen-perception :18099</b> (CLIP ViT-L-14)</div>
      <div class="stat">Mean CLIP Alignment: <b>${Number(report.meanClipSimBefore).toFixed(4)} → ${Number(report.meanClipSimAfter).toFixed(4)}</b> <span class="pos">(${meanDeltaSign}${meanDelta.toFixed(4)})</span></div>
      <div class="stat">Overrides Applied: <b>${report.appliedOverrides}/${report.totalLandmarks}</b></div>
    </div>
  </div>
  <div class="col-headers">
    <div>1. Before 3D (Text-Only Fleet Spec)</div>
    <div>2. Real Reference Photo (Wikimedia Commons)</div>
    <div>3. After 3D (Visually Grounded Override)</div>
    <div>4. Audit Evidence &amp; CLIP Drift Telemetry</div>
  </div>
  <div class="rows">${rowsHtml}</div>
  <div class="footer">
    <span>ArchTwin.Vision (.NET 10) · Non-destructive SQLite WAL table: visual_grounding (confidence &gt;= 0.75 override) · Zero changes to ArchTwin.Core</span>
    <span>Generated ${esc(report.generatedAtUtc)}</span>
  </div>
</body>
</html>`;

const browser = await chromium.launch({ headless: true, args: ['--no-sandbox', '--disable-dev-shm-usage'] });
try {
  const page = await browser.newPage({ viewport: { width: 1720, height: 1000 }, deviceScaleFactor: 1 });
  await page.setContent(html, { waitUntil: 'load' });
  const height = await page.evaluate(() => document.body.scrollHeight);
  await page.setViewportSize({ width: 1720, height });
  await page.screenshot({ path: OUT_PATH, fullPage: true, type: 'png' });
  console.log(JSON.stringify({ ok: true, outPath: OUT_PATH, width: 1720, height, items: report.items.length }));
} finally {
  await browser.close();
}
