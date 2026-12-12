#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = process.env.PLAYWRIGHT_PATH || '/home/derek/.cache/discengine-browser/node_modules/playwright';
const { chromium } = require(PW_PATH);

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const WEB_DIR = path.join(ROOT, 'web');
const OUT_DIR = path.join(ROOT, 'data/vision-lab/views');
fs.mkdirSync(OUT_DIR, { recursive: true });

const IDS = ['ak0257', 'nc0497', 'il0901', 'ak0101', 'nm0047'];
const VIEWS = [
  { key: 'iso', mode: 'iso', w: 512, h: 340 },
  { key: 'front', mode: 'front', w: 512, h: 340 },
  { key: 'plan', mode: 'plan', w: 512, h: 340 },
  { key: '4quad', mode: '4-quad', w: 640, h: 420 },
];
const MIME = { '.html': 'text/html', '.js': 'application/javascript', '.json': 'application/json' };

const server = http.createServer((req, res) => {
  const u = (req.url || '/').split('?')[0];
  const fp = path.resolve(WEB_DIR, '.' + u);
  if (!fp.startsWith(WEB_DIR) || !fs.existsSync(fp) || fs.statSync(fp).isDirectory()) { res.writeHead(404); res.end(); return; }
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
  const page = await browser.newPage({ viewport: { width: 640, height: 420 }, deviceScaleFactor: 1 });
  await page.setContent(`<!doctype html><html><body style="margin:0;overflow:hidden;background:#08101f">
    <div id="stage" style="position:relative;width:640px;height:420px">
      <canvas id="gl" width="640" height="420" style="position:absolute;inset:0;width:100%;height:100%"></canvas>
      <canvas id="ov" width="640" height="420" style="position:absolute;inset:0;width:100%;height:100%"></canvas>
    </div>
    <script src="http://127.0.0.1:${port}/massing_gl.js"></script>
  </body></html>`, { waitUntil: 'networkidle' });

  let count = 0;
  for (const id of IDS) {
    const ir = JSON.parse(fs.readFileSync(path.join(WEB_DIR, `catalog/${id}/model.archtwin.json`), 'utf8'));
    for (const v of VIEWS) {
      await page.setViewportSize({ width: v.w, height: v.h });
      await page.evaluate(({ ir, v }) => {
        const st = document.getElementById('stage');
        const gl = document.getElementById('gl');
        const ov = document.getElementById('ov');
        st.style.width = v.w + 'px'; st.style.height = v.h + 'px';
        gl.width = v.w; gl.height = v.h; ov.width = v.w; ov.height = v.h;
        if (!window._mv) {
          window._mv = window.ArchTwinViewport.create(st, gl, ov, { cleanThumb: true });
        }
        window._mv.resize();
        window._mv.setModel(ir, window.ArchTwinGeometry.triangulateAll(ir));
        window._mv.setWarmGlow(true);
        window._mv.setViewMode(v.mode);
      }, { ir, v });
      await page.screenshot({ path: path.join(OUT_DIR, `${id}_${v.key}.png`), type: 'png' });
      count++;
    }
  }
  console.log(JSON.stringify({ ok: true, rendered: count, outDir: OUT_DIR }));
} finally {
  await browser.close();
  server.close();
}
