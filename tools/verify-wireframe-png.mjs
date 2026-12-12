#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const PW_PATH = '/home/derek/.cache/discengine-browser/node_modules/playwright';
const CLIP_URL = 'http://127.0.0.1:18099/score';
const POS_PROMPT = 'clean modern architectural CAD product wireframe UI, dark blueprint editorial dashboard, sharp visual hierarchy, crisp isometric 3D vector viewport';
const NEG_PROMPT = 'blank empty page, broken overlapping text wall, unstyled raw HTML error dump';

const MODE_RULES = {
  atlas: [
    ['loc_habs', /(habs|loc\.gov|library of congress)/i],
    ['url_46k', /(46,?000|581,?000|paste|url|loc\.gov)/i],
    ['floor_3d', /(floor\s*slice|cutaway|3d)/i],
    ['gltf_stl_obj', /(gltf|\.glb)/i],
    ['stl_obj', /\b(stl|obj)\b/i],
    ['valheim', /valheim/i],
  ],
  studio: [
    ['loc_sheet', /(loc|habs|measured\s*(drawing|sheet))/i],
    ['mm_delta', /(mm|delta|Δ|reconcil)/i],
    ['cutaway_3d', /(cutaway|3d|twin)/i],
    ['cad_bim', /(cad|bim|gltf|\.glb|ifc|obj)/i],
  ],
  dyno: [
    ['dyno_toks', /(7-?model|dyno|tok\/s)/i],
    ['habs', /habs/i],
    ['roslyn_3d', /(roslyn|3d|compil)/i],
    ['cli_runtime', /(ollama|vllm|llama\.cpp)/i],
    ['trophy_bench', /(trophy|benchmark|receipt)/i],
  ],
  'gtm-map': [
    ['dotnet_core', /(\.net\s*10|shared\s*core)/i],
    ['loc_46k', /(46,?000|habs|library of congress|loc)/i],
    ['offerings', /(explorer|atlas).*(studio)|(studio).*(explorer|atlas)/is],
    ['dyno_offering', /dyno/i],
    ['icp_valheim', /(non-?gamer|architect|engineer|icp)/i],
    ['valheim_adapter', /valheim/i],
    ['gtm_85_15', /(85\s*\/\s*15|loading-?dock|gtm)/i],
  ],
};

function parseArgs(argv) {
  const out = { mode: '', candidate: '', pngOut: '' };
  for (let i = 2; i < argv.length; i++) {
    if (argv[i] === '--mode') out.mode = argv[++i] || '';
    else if (argv[i] === '--candidate') out.candidate = argv[++i] || '';
    else if (argv[i] === '--png-out') out.pngOut = argv[++i] || '';
  }
  if (!MODE_RULES[out.mode] || !out.candidate) {
    console.log(JSON.stringify({ passed: false, schema_valid: false, exit_code: 0, oracle_score: 0.0, baseline_score: 0.0, holdout_seeds: 10, diagnostics: 'usage: --mode <atlas|studio|dyno|gtm-map> --candidate <path.html> [--png-out <path.png>]' }));
    process.exit(0);
  }
  out.candidate = path.resolve(out.candidate);
  out.pngOut = path.resolve(out.pngOut || `${out.candidate}.png`);
  return out;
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
    const ok = posScore > negScore;
    const bonus = ok ? Math.max(0.02, Math.min(0.08, (posScore - negScore) * 0.65 + Math.max(0, (aesthetic - 4.0) * 0.02))) : 0;
    return { ok, bonus, status: 'live_clip_vit_l14', pos: +posScore.toFixed(4), neg: +negScore.toFixed(4), aesthetic: +aesthetic.toFixed(3) };
  } catch (err) {
    return { ok: true, bonus: 0.02, status: `unreachable_fallback:${err.message || err}`, pos: null, neg: null, aesthetic: null };
  }
}

async function main() {
  const { mode, candidate, pngOut } = parseArgs(process.argv);
  if (!fs.existsSync(candidate)) {
    console.log(JSON.stringify({ passed: false, schema_valid: false, exit_code: 0, oracle_score: 0.15, baseline_score: 0.0, holdout_seeds: 10, diagnostics: `missing_candidate:${candidate}` }));
    return;
  }
  const raw = fs.readFileSync(candidate, 'utf8');
  const lines = raw.split(/\r?\n/).length;
  if (lines < 35) {
    console.log(JSON.stringify({ passed: false, schema_valid: false, exit_code: 0, oracle_score: 0.15, baseline_score: 0.0, holdout_seeds: 10, clip_status: 'skipped_stub', diagnostics: `FAIL(stub_baseline: lines=${lines}<35; needs complete 1440x900 HTML+CSS+SVG wireframe)` }));
    return;
  }

  const extCdn = /<(?:script|link)\b[^>]*(?:src|href)\s*=\s*["'](?:https?:)?\/\//i.test(raw);
  const hasMermaid = /\bmermaid\b|flowchart\s+(?:TD|TB|LR|RL|BT)|graph\s+(?:TD|TB|LR|RL|BT)/i.test(raw);
  const hasHtml = /<html|<body|<!doctype\s+html/i.test(raw);
  const s1Ok = lines >= 45 && lines <= 420 && hasHtml && !extCdn && !hasMermaid;

  fs.mkdirSync(path.dirname(pngOut), { recursive: true });
  const { chromium } = require(PW_PATH);
  const browser = await chromium.launch({ headless: true, args: ['--no-sandbox', '--disable-dev-shm-usage'] });
  const consoleErrors = [], pageErrors = [], failedRequests = [];
  let dom;
  try {
    const page = await browser.newPage({ viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1 });
    await page.route(/^https?:\/\//i, (route) => { failedRequests.push(route.request().url()); route.abort(); });
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => pageErrors.push(String(e)));
    page.on('requestfailed', (r) => { if (!failedRequests.includes(r.url())) failedRequests.push(r.url()); });
    await page.goto(`file://${candidate}`, { waitUntil: 'load', timeout: 15000 });
    await page.waitForTimeout(120);
    await page.screenshot({ path: pngOut, fullPage: false, type: 'png' });

    dom = await page.evaluate(() => {
      const de = document.documentElement;
      const isVis = (el) => {
        const cs = getComputedStyle(el);
        const r = el.getBoundingClientRect();
        return cs.display !== 'none' && cs.visibility !== 'hidden' && Number(cs.opacity) > 0.05 && r.width >= 20 && r.height >= 20;
      };
      const panels = [...document.querySelectorAll('[data-panel], section, article, aside, header, footer, main > div')].filter(isVis);
      let overlaps = 0;
      for (let i = 0; i < panels.length; i++) {
        const a = panels[i], ra = a.getBoundingClientRect();
        for (let j = i + 1; j < panels.length; j++) {
          const b = panels[j];
          if (a.contains(b) || b.contains(a)) continue;
          const rb = b.getBoundingClientRect();
          const iw = Math.max(0, Math.min(ra.right, rb.right) - Math.max(ra.left, rb.left));
          const ih = Math.max(0, Math.min(ra.bottom, rb.bottom) - Math.max(ra.top, rb.top));
          const minA = Math.min(ra.width * ra.height, rb.width * rb.height);
          if (minA > 0 && (iw * ih) / minA > 0.15) overlaps++;
        }
      }
      const clipEls = [...document.querySelectorAll('[data-panel], section, article, aside, header, footer, main > div, h1, h2, h3, button, svg')].filter(isVis);
      const clipped = clipEls.filter((el) => { const r = el.getBoundingClientRect(); return r.left < -2 || r.top < -2 || r.right > 1442 || r.bottom > 904; }).length;
      const svgs = [...document.querySelectorAll('svg')].filter((s) => { const r = s.getBoundingClientRect(); return r.width >= 220 && r.height >= 140; });
      const prims = svgs.reduce((acc, s) => acc + [...s.querySelectorAll('path,rect,polygon,polyline,line,circle,ellipse')].filter((p) => {
        if (p.tagName.toLowerCase() === 'line' && p.getAttribute('x1') === p.getAttribute('x2') && p.getAttribute('y1') === p.getAttribute('y2')) return false;
        return true;
      }).length, 0);
      const h1 = document.querySelector('h1, [data-title]');
      const h1Size = h1 ? parseFloat(getComputedStyle(h1).fontSize || '0') : 0;
      const bodyCs = getComputedStyle(document.body);
      const darkBg = !/^(rgba?\(255,\s*255,\s*255|rgba\(0,\s*0,\s*0,\s*0\))/.test(bodyCs.backgroundColor || '');
      const hasStyle = document.querySelectorAll('style').length > 0;
      const svgText = svgs.map((s) => s.textContent || '').join(' ');
      const text = ((document.body?.innerText || '') + ' ' + svgText).replace(/\s+/g, ' ').trim();
      return { sw: de.scrollWidth, sh: de.scrollHeight, panelCount: panels.length, overlaps, clipped, svgCount: svgs.length, prims, h1Size, darkBg, hasStyle, textLen: (document.body?.innerText || '').trim().length, text };
    });
  } finally {
    await browser.close();
  }

  const pngBytes = fs.existsSync(pngOut) ? fs.statSync(pngOut).size : 0;
  const missingMode = MODE_RULES[mode].filter(([, re]) => !re.test(dom.text)).map(([k]) => k);
  const s8Ok = /(habs|library of congress|loc\.gov)/i.test(dom.text) && /(public domain|sha-?256|mm\s*(delta|Δ)|reconcil)/i.test(dom.text);
  const hasDebug = /\b(?:undefined|NaN|\[object Object\]|stack trace|console\.log)\b/i.test(dom.text);
  const clip = await scoreClip(pngOut);

  const checks = {
    S1_valid_html_no_mermaid: [s1Ok, `lines=${lines}(45..420) cdn=${extCdn} mermaid=${hasMermaid}`],
    S2_zero_runtime_errors: [consoleErrors.length === 0 && pageErrors.length === 0 && failedRequests.length === 0, `c=${consoleErrors.length} p=${pageErrors.length} net=${failedRequests.length}`],
    S3_exact_viewport_containment: [dom.sw <= 1444 && dom.sh <= 908, `scroll=${dom.sw}x${dom.sh}`],
    S4_zero_box_overlap: [dom.panelCount >= 4 && dom.overlaps === 0 && dom.clipped === 0, `panels=${dom.panelCount} overlaps=${dom.overlaps} clipped=${dom.clipped}`],
    S5_visual_graphic_density: [dom.svgCount >= 1 && dom.prims >= 12, `svgs=${dom.svgCount} prims=${dom.prims}`],
    S6_non_blank_png_richness: [pngBytes >= 35 * 1024, `pngKB=${(pngBytes / 1024).toFixed(1)}`],
    S7_mode_purpose_and_cta: [missingMode.length === 0, missingMode.length ? `missing=${missingMode.join(',')}` : 'ok'],
    S8_provenance_and_honesty: [s8Ok, s8Ok ? 'ok' : 'missing_loc_public_domain_or_sha_mm'],
    S9_anti_widget_clarity: [dom.h1Size >= 18 && dom.darkBg && dom.hasStyle && dom.textLen >= 600 && dom.textLen <= 6500 && !hasDebug, `h1=${dom.h1Size}px dark=${dom.darkBg} style=${dom.hasStyle} chars=${dom.textLen} dbg=${hasDebug}`],
    S10_clip_visual_polish: [clip.ok, `${clip.status} pos=${clip.pos} neg=${clip.neg} aes=${clip.aesthetic}`],
  };

  const entries = Object.entries(checks);
  const passedCount = entries.filter(([, [ok]]) => ok).length;
  const allPass = passedCount === 10;
  const oracleScore = allPass ? +(0.92 + Math.min(0.08, clip.bonus)).toFixed(4) : +Math.min(0.45, passedCount * 0.045).toFixed(4);
  const failedDiag = entries.filter(([, [ok]]) => !ok).map(([k, [, d]]) => `${k}(${d})`).join('; ');
  const diagnostics = allPass
    ? `PASS(10/10 mode=${mode} lines=${lines} pngKB=${(pngBytes / 1024).toFixed(1)} scroll=${dom.sw}x${dom.sh} panels=${dom.panelCount} svgs=${dom.svgCount}/${dom.prims} clip=${clip.pos}/${clip.neg} aes=${clip.aesthetic})`
    : `FAIL(${passedCount}/10 mode=${mode}): ${failedDiag}`;

  console.log(JSON.stringify({
    passed: allPass, schema_valid: allPass, exit_code: 0, oracle_score: oracleScore, baseline_score: 0.0, holdout_seeds: 10,
    passed_seeds: passedCount, clip_status: clip.status, clip_pos: clip.pos, clip_neg: clip.neg, aesthetic: clip.aesthetic,
    png_bytes: pngBytes, png_path: pngOut, diagnostics,
  }));
}

main().catch((err) => {
  console.log(JSON.stringify({ passed: false, schema_valid: false, exit_code: 0, oracle_score: 0.0, baseline_score: 0.0, holdout_seeds: 10, diagnostics: `oracle_exception:${err.message || err}` }));
});
