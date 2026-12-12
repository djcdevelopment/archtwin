#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const LAB_DIR = path.join(ROOT, 'data/vision-lab');
fs.mkdirSync(LAB_DIR, { recursive: true });

const KEY = fs.readFileSync(path.join(os.homedir(), '.config/hearth/handoff.key'), 'utf8').trim();
const DOOR = 'http://127.0.0.1:8710';

function imgToDataUrl(filePath) {
  const ext = path.extname(filePath).toLowerCase();
  const mime = ext === '.png' ? 'image/png' : 'image/jpeg';
  return `data:${mime};base64,${fs.readFileSync(filePath).toString('base64')}`;
}

async function callVlm(systemPrompt, userText, imagePaths) {
  const content = [{ type: 'text', text: userText }];
  for (const p of imagePaths) {
    content.push({ type: 'image_url', image_url: { url: imgToDataUrl(p) } });
  }
  const t0 = Date.now();
  const resp = await fetch(`${DOOR}/v1/chat/completions`, {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${KEY}`,
      'Content-Type': 'application/json',
      'X-Hearth-Workload-Class': 'bulk_evolution',
    },
    body: JSON.stringify({
      model: 'omen-qwen4-35b',
      temperature: 0.1,
      max_tokens: 1800,
      chat_template_kwargs: { enable_thinking: false },
      messages: [
        { role: 'system', content: systemPrompt },
        { role: 'user', content },
      ],
    }),
  });
  const text = await resp.text();
  if (!resp.ok) throw new Error(`Door ${resp.status}: ${text.slice(0, 300)}`);
  const d = JSON.parse(text);
  const raw = d.choices?.[0]?.message?.content || '';
  const cleaned = raw.replace(/<think>[\s\S]*?<\/think>/gi, '').replace(/```json\s*/gi, '').replace(/```/g, '').trim();
  const s = cleaned.indexOf('{');
  const e = cleaned.lastIndexOf('}');
  const jsonStr = s >= 0 && e > s ? cleaned.slice(s, e + 1) : cleaned;
  return {
    parsed: JSON.parse(jsonStr),
    elapsedMs: Date.now() - t0,
    tokens: d.usage?.completion_tokens || 0,
    seat: resp.headers.get('x-hearth-seat') || d.model || 'omen-qwen4-35b',
  };
}

// Run tasks with strict C=2 concurrency bound (standing rule for qwen4-vision-hybrid)
async function runC2(items, fn) {
  const out = new Array(items.length);
  let next = 0;
  async function worker() {
    while (true) {
      const idx = next++;
      if (idx >= items.length) break;
      out[idx] = await fn(items[idx], idx);
    }
  }
  await Promise.all([worker(), worker()]);
  return out;
}

const CRITIC_SYS = `You are a strict 3D architectural CAD critic comparing Image 1 (REAL historic landmark photo) against Image 2 (our 3D CAD render).
Grade strictly 0.0-5.0 on 3 orthogonal axes:
- material_score: wall/roof/dome material & color fidelity
- silhouette_score: massing shape, roof form (gable/hip/dome/gambrel), tower/wing placement, aspect ratio
- facade_rhythm_score: stories, window bay rhythm, openings
Return ONLY valid JSON:
{"material_score":0.0,"silhouette_score":0.0,"facade_rhythm_score":0.0,"viewpoint":"oblique_3q_left|oblique_3q_right|front_elevation|side_elevation|aerial_plan","recommended_roof_form":"gable|hip|gambrel|dome|mansard|flat","recommended_daymark":"none|horizontal_bands|spiral_bands","top_silhouette_gap":"concise 1 sentence","critique":"concise 1-2 sentences"}`;

// EXP 1: Perspective Alignment Ablation (iso vs front vs 4-quad) on 3 landmarks (ak0257, nc0497, il0901) = 9 calls at C=2
console.log('=== EXP 1: PERSPECTIVE ALIGNMENT ABLATION (iso vs front vs 4-quad, C=2) ===');
const exp1Jobs = [];
for (const [id, name] of [['ak0257', 'Saint George Russian Orthodox Church'], ['nc0497', 'Bodie Island Lighthouse'], ['il0901', 'Grosse Point Lighthouse']]) {
  const photo = path.join(ROOT, `data/vision-cache/${id}/real_photo.jpg`);
  for (const viewKey of ['iso', 'front', '4quad']) {
    exp1Jobs.push({ id, name, viewKey, photo, render: path.join(LAB_DIR, `views/${id}_${viewKey}.png`) });
  }
}
const exp1Results = await runC2(exp1Jobs, async (j) => {
  const r = await callVlm(
    CRITIC_SYS,
    `Landmark: ${j.name} (${j.id}). Image 1 is the real color photo. Image 2 is our 3D render in '${j.viewKey}' projection. Score material, silhouette, and facade rhythm strictly and identify the #1 silhouette gap.`,
    [j.photo, j.render]
  );
  const p = r.parsed;
  const comp = +(0.4 * p.material_score + 0.4 * p.silhouette_score + 0.2 * p.facade_rhythm_score).toFixed(3);
  console.log(`  [Exp1] ${j.id} ${j.viewKey.padEnd(5)} -> mat=${p.material_score} sil=${p.silhouette_score} fac=${p.facade_rhythm_score} comp=${comp} (${r.elapsedMs}ms) | gap=${p.top_silhouette_gap}`);
  return { ...j, ...p, composite: comp, elapsedMs: r.elapsedMs, tokens: r.tokens };
});

// EXP 2: Blind WebGL2 Procedural Shader A/B Preference (Baseline massing_gl.js vs Factory-Evolved vision_shader_lab.js)
console.log('=== EXP 2: BLIND PROCEDURAL WEBGL2 SHADER A/B PREFERENCE (C=2) ===');
const AB_SYS = `You are a blind architectural rendering evaluator. Image 1 is the REAL landmark photo. Image 2 is a side-by-side comparison showing Render A (LEFT) vs Render B (RIGHT) of the exact same 3D model under two different WebGL2 shaders.
Pick which render (A or B) looks MORE faithful to the real building's surface texture, stripes/patterns, color, and architectural depth.
Return ONLY valid JSON: {"winner":"A|B|tie","confidence":0.0,"score_a":0.0,"score_b":0.0,"reason":"concise 1-2 sentences"}`;

const exp2Jobs = [];
const abDir = path.join(LAB_DIR, 'shader-ab');
for (const [id, name, pairFile, swapped] of [
  ['nc0497', 'Bodie Island Lighthouse', 'pair_nc0497.png', false], // Left=Baseline, Right=LabShader (horizontal bands!)
  ['ak0257', 'Saint George Russian Orthodox Church', 'pair_ak0257.png', true], // Swapped! Left=LabShader (emerald tint+bump), Right=Baseline
  ['fl0132', 'Fort Jefferson', 'pair_fl0132.png', false], // Left=Baseline, Right=LabShader (brick bump)
]) {
  const pairPath = path.join(abDir, pairFile);
  if (fs.existsSync(pairPath)) {
    exp2Jobs.push({ id, name, pairPath, swapped, photo: path.join(ROOT, `data/vision-cache/${id}/real_photo.jpg`) });
  }
}
const exp2Results = await runC2(exp2Jobs, async (j) => {
  const r = await callVlm(
    AB_SYS,
    `Landmark: ${j.name}. Image 1 = Real Photo. Image 2 = Left (Render A) vs Right (Render B). Which shader render better matches the real building?`,
    [j.photo, j.pairPath]
  );
  const rawW = String(r.parsed.winner || 'tie').toUpperCase();
  const mappedWinner = rawW === 'TIE' ? 'tie' : (j.swapped ? (rawW === 'A' ? 'shader_lab' : 'baseline') : (rawW === 'B' ? 'shader_lab' : 'baseline'));
  console.log(`  [Exp2] ${j.id} raw=${rawW} (swapped=${j.swapped}) -> WINNER=${mappedWinner} (A=${r.parsed.score_a}, B=${r.parsed.score_b}, ${r.elapsedMs}ms) | ${r.parsed.reason}`);
  return { ...j, ...r.parsed, mappedWinner, elapsedMs: r.elapsedMs };
});

// EXP 3: HABS Measured-Drawing Elevation Sheet vs ArchTwin 'front' Ortho (where Tesseract 5.5 failed!)
console.log('=== EXP 3: HABS MEASURED-DRAWING SHEET VLM EXTRACTION + ORTHO COMPARISON ===');
const habsSheet = path.join(LAB_DIR, 'habs/ak0257_habs_sheet5.png');
const frontOrtho = path.join(LAB_DIR, 'views/ak0257_front.png');
const HABS_SYS = `You are an architectural CAD engineer analyzing Image 1 (an official Library of Congress HABS measured drawing sheet) and Image 2 (our 3D model's front orthographic projection).
Read the hand-lettered MATERIAL NOTES and ELEVATION DIMENSIONS directly from the HABS drawing, then list the exact geometric discrepancies between the HABS drawing and our 3D model.
Return ONLY valid JSON:
{"sheet_title":"","extracted_dimensions_ft":{"eave":"","ridge":"","tower_eave":"","dome_apex":""},"extracted_material_notes":{"foundation":"","walls":"","roof_dome":"","roof_other":""},"ortho_match_score":0.0,"geometry_discrepancies":["..."],"recommended_core_fixes":["..."]}`;
const exp3Res = await callVlm(
  HABS_SYS,
  'Compare Image 1 (HABS Sheet 5 of 7 for Saint George Russian Orthodox Church) against Image 2 (our current ArchTwin front orthographic render). Extract the printed MATERIAL NOTES and elevation heights in feet/inches, and diagnose exact silhouette discrepancies.',
  [habsSheet, frontOrtho]
);
console.log(`  [Exp3] HABS VLM (${exp3Res.elapsedMs}ms, ${exp3Res.tokens} tok): score=${exp3Res.parsed.ortho_match_score} dims=${JSON.stringify(exp3Res.parsed.extracted_dimensions_ft)} mats=${JSON.stringify(exp3Res.parsed.extracted_material_notes)}`);

const summary = {
  generatedAtUtc: new Date().toISOString(),
  visionSeat: 'omen-qwen4-35b (qwen4-vision-hybrid)',
  concurrency: 2,
  exp1_perspective_ablation: exp1Results,
  exp2_shader_ab_blind: exp2Results,
  exp3_habs_sheet_vs_ortho: { ...exp3Res.parsed, elapsedMs: exp3Res.elapsedMs, tokens: exp3Res.tokens },
};
const outFile = path.join(LAB_DIR, 'vision-lab-results.json');
fs.writeFileSync(outFile, JSON.stringify(summary, null, 2));
console.log('Saved lab results ->', outFile);
