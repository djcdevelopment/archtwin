# ArchTwin Sovereign Vision Lab — R&D Field Report (`2026-12-12`)

> **Branch / Worktree:** `feat/visual-grounding` (`/home/derek/work/archtwin-vision`) · **Cloud Spend:** `$0.00`  
> **Hardware Used:** `MechNet.Factory :8790` (`32` live pure-`vLLM` GPU slots across `omen-qwen4-35b`, `am4-vllm`, `i7-tool-5070`, `am4-tool-4070ti`), `qwen4-vision-hybrid` (`omen-qwen4-35b` multimodal `<=2` images/prompt at `C=2`), `omen-perception :18099` (`CLIP ViT-L-14` + `Tesseract 5.5.0`, `0 MiB` GPU VRAM).  
> **Primary Visual Proof:** [vision-lab-experiments.png](screenshots/vision-lab-experiments.png) · [visual-grounding-pilot.png](screenshots/visual-grounding-pilot.png) · Raw JSON: `data/vision-lab/vision-lab-results.json`

---

## 1. The Big Proven Win (Shipped to Production `web/massing_gl.js`)

### Zero-Asset Procedural WebGL2 Shader Upgrade — Swept `3 / 3` Blind VLM A/B Tests
Starting from `omen-qwen4-35b`'s Gen 2 Factory GLSL (`archtwin-vl3-shader-v1`), we tested a **zero-texture, `0.1 ms/frame`** procedural WebGL2 upgrade combining:
- Analytical **`dFdx/dFdy` screen-space procedural normal bump** (clapboard shadow-lap bevels, running-bond brick mortar relief, shingle courses, standing-seam metal ribs, exterior stucco micro-grain),
- **Lighthouse Daymark procedural stripes** (`texKind 12` horizontal bands, `texKind 13` spiral bands),
- **VLM-grounded per-role albedo tints** passed non-destructively via `provenance.evidenceTags` (`visual_daymark:*`, `visual_tint:<role>=#RRGGBB` — **zero changes to `ArchTwin.Core`**).

**Blind 2-Image A/B Verdict (`omen-qwen4-35b` `qwen4-vision-hybrid`, including position-swapped control):**

| Landmark | Left/Right Control | Blind VLM Winner | Blind Score (Lab vs Base) | Promoted Production CLIP Gain (`Before → After`) |
| :--- | :---: | :---: | :---: | :--- |
| `nc0497` Bodie Island Lighthouse (NC) | Unswapped | **Shader Lab** | **`0.85` vs `0.20`** (`4.54 s`) | `0.4701 → 0.5570` (**`+0.0869`**) |
| `ak0257` Saint George Russian Orthodox Church (AK) | **Swapped (Lab=Left)** | **Shader Lab** | **`0.85` vs `0.40`** (`4.55 s`) | `0.5220 → 0.5307` (**`+0.0087`**) |
| `fl0132` Fort Jefferson (FL) | Unswapped | **Shader Lab** | **`0.85` vs `0.40`** (`2.00 s`) | `0.4462 → 0.4880` (**`+0.0418`**) |

- **Production Integration Verification:** Promoted into [massing_gl.js](file:///home/derek/work/archtwin-vision/web/massing_gl.js) and wired in [HabsCatalogBuilder.cs](file:///home/derek/work/archtwin-vision/src/ArchTwin.Cli/HabsCatalogBuilder.cs). Full 10-landmark mean CLIP alignment rose **`0.4542 → 0.4749 (+0.0207)`**, `210/210` buildings remain **100% WATERTIGHT**, and the entire live Playwright Explorer suite (`tools/verify-explorer.mjs`) passed with `0` regressions (aesthetic `5.00–5.32`).

---

## 2. Five Concrete Lab Findings & How We Weigh Them

### Finding 1 — Perspective Alignment Ablation (`iso` vs `front` vs `4-quad`): **`4-quad` Wins as the Architectural Critic Input**
We paired the exact same real photos with `iso`, `front` ortho, and `4-quad` (`ISO + Front + Side + Plan` in one `640×420` PNG) across `ak0257`, `nc0497`, and `il0901` (`9` calls at `C=2`, `3.26–5.53 s/call`):
- Single-view `front` ortho routinely lost roof/tower depth (`ak0257` `comp=1.2`, `il0901` `comp=1.2`).
- **`4-quad`** was the **only** projection where `omen-qwen4-35b` diagnosed St. George's true structural massing bug (*"long nave with a gable roof and a smaller, distinct bell tower"* vs our centered square hip-box) and raised Grosse Point diagnostic precision to `3.4` (`3.88 s`, identifying *"cross-gables and deep eaves on the keeper's house"*).
- **Decision Weight:** Standardize on **`4-quad`** as Image 2 in future 2-image CAD grading loops (packs 4 projections into 1 image slot with zero extra SMED or token tax).

### Finding 2 — HABS Measured Drawings (`qwen4-vision-hybrid` vs `Tesseract 5.5`): **Verbatim Material Notes, Margin-Crop Required for Tiny Heights**
On official HABS Section Sheet 5 of St. George (`ak0257_habs_sheet5.png`, `1024×682`):
- `omen-perception :18099` Tesseract 5.5 (`278 ms`) emitted unusable noise (`'= — : G» come See i'`).
- `omen-qwen4-35b` (`6.93 s`, `602` tok) read the entire hand-lettered **`MATERIAL NOTES`** block **verbatim** (`9" CAST-IN-PLACE REINFORCED CONCRETE WALLS`, `1/2" x 4" BEVELED HORIZONTAL WOOD SIDING ... ALL SIDING AND TRIM IS PAINTED WHITE`, `DOME: COPPER SHEATHING`, `OTHER: SAWN CEDAR WOOD SHINGLES`) and nailed `dome_apex: 48' 8 1/2"`.
- **Honest `I4` Catch:** At full-sheet `1024px` scale, tiny left-margin fractional heights (`9' 10 1/4"`, `21' 9"`) drifted (`25' 3 3/4"`).
- **Decision Weight:** Across our `10,395` HABS measured-drawing corpus, use `qwen4-vision-hybrid`'s 2-image slot as **`[Full Sheet, 2× Margin Crop]`** for deterministic metric height extraction before feeding `RelationalEnvelopeSolver`.

### Finding 3 — Silhouette Geometry Is Now the Primary Fidelity Bottleneck (Not Materials)
Every single view of Bodie Island (`nc0497`) scored `0.2–0.5 / 5.0` on silhouette: *"completely lacks the tall, tapered conical tower... replacing them with a squat, blocky structure."* Similarly, St. George (`ak0257`) now has authentic white clapboard + emerald roof + dark metallic dome, making its hip-box massing the #1 remaining mismatch.
- **Decision Weight:** Material grounding closed the surface-color gap; the highest-ROI Factory evolution wave for `ArchTwin.Core` next is **vision-graded silhouette upgrades**:
  1. Tall tapered conical lighthouse tower + offset keeper's cottage (`ExtravagantFormBuilder`),
  2. Elongated gable-nave Russian Orthodox church with front-offset bell tower + onion dome (`CruciformAndBastionBuilder` / church emitter).

### Finding 4 — Batch Vision Economics (`C=2`) & a `~2 s` Post-Shift Attestation Timing Gap
- `13` two-image `qwen4-vision-hybrid` calls ran cleanly at `C=2` in **~35 s** (`~2.7 s/call` amortized, `0` errors, `0` thermal drains), with clean SMED shifts (`103.6 s` in, `96.4 s` back to `qwen4-hybrid`).
- **Batch sizing:** A full **210-building Atlas pass** projects to **~9.5 min GPU + 3.3 min SMED** (`CatalogDriftRanker.EvaluateSmedBatch` enforces SMED break-even automatically so tiny 1–2 item checks stay in Stage-1 `omen-perception`).
- **Platform micro-finding reported to `/architect`:** Calling Door `10 ms` after `POST /v1/platform/configuration` returns `200 ready` hit `422 seat_lacks_vision` until `mechnet-collector` finished its next `~2 s` `HFSLAB01` attestation tick; clients should wait for `fleet-state.seats[*].supports_vision == true` before dispatching.

### Finding 5 — Parallel `MechNet.Factory` Lab Telemetry (`4` Disjoint Lanes, `16` Unpinned Cells)
- **Won autonomously on local silicon (`< 2 min`):**
  - `archtwin-vl1-viewpoint-v1` → `ViewpointAlignmentEngine.cs` (**`6/6`, `1.0263`**, Gen 1 by **`omen-qwen4-35b`**)
  - `archtwin-vl4-triage-v1` → `CatalogDriftRanker.cs` (**`5/5`, `1.0205`**, Gen 2 by **`am4-vllm`**, self-healed from `0.12`)
- **Actionable Factory Spec Engineering Lessons from `vl2` & `vl3`:**
  1. Always include exact sibling C# record property names (`MaterialPalette.All.ContainsKey`, `footprint.Provenance.EvidenceTags`) in `scoring_oracle` prompts so models never waste generations guessing `.Contains()` / top-level fields.
  2. Always wrap Playwright `page.evaluate(...)` inside `try/catch` in visual scoring oracles so candidate JS runtime errors emit valid fail JSON (`exit_code: 1`) instead of raw Node stack traces that trip Factory's `failed_setup` circuit breaker.

---

## 3. Recommended Next Wave (Ready to Run)
1. **Wave A — Full 210-Landmark Visual Grounding Sweep (`~13 min` total, `$0.00`):** Run Stage-0 polite Wikimedia Commons harvest + Stage-1 `CatalogDriftRanker` (`C=2` CPU `omen-perception`) → single batched `C=2` `qwen4-vision-hybrid` pass emitting verified materials, daymarks, albedo tints, and `4-quad` silhouette scores into `data/loc-master.db`.
2. **Wave B — Vision-Guided `ArchTwin.Core` Silhouette Upgrades (Factory `recursive_evolve`):** Target the exact top-2 structural gaps exposed by our `4-quad` critic (slender tapered lighthouse + offset keeper's cottage; elongated gable-nave Orthodox church + front-offset bell tower), graded by Roslyn watertightness + `4-quad` visual critic score.

---

## 7. Wave 2 Production Scale-Up Results (`2026-12-12 10:55 PST`)
- **Stage-0/1 Harvest (`ArchTwin.Vision harvest-wave`):** Harvested `46` state-verified Wikimedia color landmarks into `data/vision-cache/wave-queue.json` using fast 2-call `omen-perception :18099` CLIP drift ranking (`0 MiB` VRAM, SMED break-even `ShouldShiftNow=True`).
- **Stage-2 Paced `C=1` Vision Sweep (`qwen4-vision-hybrid` → auto-restored `qwen4-hybrid`):**
  - Added bounded `HTTP 503`/`429` `card0_thermal_contention_drain` backoff (`6s → 30s`, 6 retries) + `card0.drain_admit_new_work` pre-check in `FleetVlmAuditor.cs`, plus fail-closed self-contradiction guard capping `confidence <= 0.35` whenever `evidence_notes` flags a wrong/panoramic photo.
  - **Clean Catalog Grounding:** **`23` newly verified genuine-photo Wave 2 twins → `33` total verified catalog landmarks** (`10` Slice V1 + `23` Wave 2), with **`10` non-building/mismatched photos honestly held `< 0.75`** (`6` auto-held by `omen-qwen4-35b`: `id0505` F-15E jet, `md0488` APG seal, `co0168` deer, `ak0069` icon, `az0054` library, `nh0134` wrong schoolhouse; `4` caught on visual audit & fail-closed guard: `nc0605`, `wi0665`, `ny1323`, `ak0596`).
  - **CLIP Alignment Across All `33` Verified Twins:** **`0.4877 → 0.5009` (`+0.0132` mean delta)**; `210/210` watertight catalog; `verify-explorer.mjs` green (`aesthetic 5.09–5.33`); zero edits to `src/ArchTwin.Core/`.
  - **Showcase Sheet (`16/16` genuine-photo Wave 2 winners):** `docs/screenshots/visual-grounding-wave2.png` (highlights: `sc1192` Taveau Church `+0.0587`, `va0686` Christ Church `+0.0480`, `ri0392` Block Island Southeast Light `+0.0246`, `ca0291` Mission San Gabriel Arcangel `+0.0244`, `ak0004` St. Michael's Cathedral Sitka powder-blue + emerald copper patina `+0.0144`, `ak0270` Russian Bishop's House Sitka ochre yellow + red metal roof `+0.0083`, `me0062` Fort Halifax hewn log blockhouse `+0.0074`).

