#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const LAB_DIR = path.join(ROOT, 'data/vision-lab');
const SHADER_DIR = path.join(LAB_DIR, 'shader-renders');
const AB_DIR = path.join(LAB_DIR, 'shader-ab');
fs.mkdirSync(AB_DIR, { recursive: true });

function dataUri(p) {
  return `data:image/png;base64,${fs.readFileSync(p).toString('base64')}`;
}

const pairs = [
  { id: 'nc0497', base: path.join(ROOT, 'web/catalog/nc0497/thumb.png'), lab: path.join(SHADER_DIR, 'bodie_shader_lab.png'), swapped: false },
  { id: 'ak0257', base: path.join(ROOT, 'web/catalog/ak0257/thumb.png'), lab: path.join(SHADER_DIR, 'stgeorge_shader_lab.png'), swapped: true },
  { id: 'fl0132', base: path.join(ROOT, 'web/catalog/fl0132/thumb.png'), lab: path.join(SHADER_DIR, 'fort_shader_lab.png'), swapped: false },
];

const browser = await chromium.launch({ headless: true, args: ['--no-sandbox', '--disable-dev-shm-usage'] });
try {
  const page = await browser.newPage({ viewport: { width: 868, height: 284 }, deviceScaleFactor: 1 });
  let written = 0;
  for (const p of pairs) {
    if (!fs.existsSync(p.base) || !fs.existsSync(p.lab)) continue;
    const leftUri = dataUri(p.swapped ? p.lab : p.base);
    const rightUri = dataUri(p.swapped ? p.base : p.lab);
    await page.setContent(`<!doctype html><html><body style="margin:0;background:#070d19;padding:12px;display:flex;gap:12px;font-family:sans-serif">
      <div style="position:relative;width:420px;height:260px;border:2px solid #334155;border-radius:8px;overflow:hidden">
        <img src="${leftUri}" style="width:100%;height:100%;object-fit:cover;display:block"/>
        <span style="position:absolute;top:8px;left:8px;background:rgba(15,23,42,.88);color:#f8fafc;padding:3px 10px;border-radius:5px;font-size:13px;font-weight:700">RENDER A</span>
      </div>
      <div style="position:relative;width:420px;height:260px;border:2px solid #334155;border-radius:8px;overflow:hidden">
        <img src="${rightUri}" style="width:100%;height:100%;object-fit:cover;display:block"/>
        <span style="position:absolute;top:8px;left:8px;background:rgba(15,23,42,.88);color:#f8fafc;padding:3px 10px;border-radius:5px;font-size:13px;font-weight:700">RENDER B</span>
      </div>
    </body></html>`, { waitUntil: 'load' });
    await page.screenshot({ path: path.join(AB_DIR, `pair_${p.id}.png`), type: 'png' });
    written++;
  }
  console.log(JSON.stringify({ ok: true, written, abDir: AB_DIR }));
} finally {
  await browser.close();
}
