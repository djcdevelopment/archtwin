#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const WEB_DIR = path.resolve(path.dirname(new URL(import.meta.url).pathname), '../web');
const MANIFEST_PATH = path.join(WEB_DIR, 'catalog/manifest.json');
const MIME = { '.html': 'text/html', '.css': 'text/css', '.js': 'application/javascript', '.json': 'application/json', '.png': 'image/png' };
const readJson = (p) => JSON.parse(fs.readFileSync(p, 'utf8').replace(/^\uFEFF/, ''));

const server = http.createServer((req, res) => {
  const u = (req.url || '/').split('?')[0];
  const fp = path.resolve(WEB_DIR, '.' + (u === '/' ? '/index.html' : u));
  if (!fp.startsWith(WEB_DIR) || !fs.existsSync(fp) || fs.statSync(fp).isDirectory()) { res.writeHead(404); res.end(); return; }
  res.writeHead(200, { 'Content-Type': MIME[path.extname(fp)] || 'application/octet-stream' });
  fs.createReadStream(fp).pipe(res);
});

await new Promise(r => server.listen(0, '127.0.0.1', r));
const port = server.address().port;

const manifest = readJson(MANIFEST_PATH);
const onlyIdx = process.argv.indexOf('--only');
const onlySet = onlyIdx >= 0 && process.argv[onlyIdx + 1]
  ? new Set(process.argv[onlyIdx + 1].split(',').map(s => s.trim().toLowerCase()).filter(Boolean))
  : null;
const browser = await chromium.launch({
  headless: true,
  args: ['--no-sandbox', '--disable-dev-shm-usage', '--use-gl=angle', '--use-angle=swiftshader', '--enable-webgl'],
});

try {
  const page = await browser.newPage({ viewport: { width: 420, height: 260 }, deviceScaleFactor: 1 });
  await page.setContent(`<!doctype html><html><body style="margin:0;width:420px;height:260px;overflow:hidden;background:radial-gradient(circle at 50% 42%, #13223a 0%, #091120 75%, #060b15 100%)"><div id="stage" style="position:relative;width:420px;height:260px"><canvas id="gl" width="420" height="260" style="position:absolute;inset:0;width:420px;height:260px"></canvas><canvas id="ov" width="420" height="260" style="position:absolute;inset:0;width:420px;height:260px"></canvas></div><script src="http://127.0.0.1:${port}/massing_gl.js"></script></body></html>`, { waitUntil: 'networkidle' });

  let rendered = 0;
  for (const b of manifest.buildings) {
    const thumbRel = `catalog/${b.id}/thumb.png`;
    if (onlySet && !onlySet.has(String(b.id).toLowerCase())) {
      if (fs.existsSync(path.join(WEB_DIR, thumbRel))) b.artifacts.thumb = thumbRel;
      continue;
    }
    const irRel = b.artifacts?.ir;
    if (!irRel) continue;
    const irPath = path.join(WEB_DIR, irRel);
    if (!fs.existsSync(irPath)) continue;
    const ir = readJson(irPath);

    await page.evaluate((irObj) => {
      if (!window._thumbViewer) {
        const stage = document.getElementById('stage');
        const gl = document.getElementById('gl');
        const ov = document.getElementById('ov');
        window._thumbViewer = window.ArchTwinViewport.create(stage, gl, ov, { cleanThumb: true });
        window._thumbViewer.resize();
      }
      const v = window._thumbViewer;
      const meshes = window.ArchTwinGeometry.triangulateAll(irObj);
      v.setModel(irObj, meshes);
      v.setWarmGlow(true);
      v.setViewMode('iso');
    }, ir);

    await page.screenshot({ path: path.join(WEB_DIR, thumbRel), type: 'png' });
    b.artifacts.thumb = thumbRel;
    rendered++;
  }

  fs.writeFileSync(MANIFEST_PATH, JSON.stringify(manifest, null, 2));
  console.log(JSON.stringify({ ok: true, rendered, total: manifest.buildings.length }));
} finally {
  await browser.close();
  server.close();
}
