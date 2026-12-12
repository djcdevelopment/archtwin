# ArchTwin Visual Material & Form Grounding — Research Handoff

> **Created:** `2026-12-12` · **Target Repo:** `/home/derek/work/archtwin`  
> **Recommended Isolation:** Start in a fresh git worktree (`git worktree add ../archtwin-vision -b feat/visual-grounding`) OR own strictly `src/ArchTwin.Vision/` + `docs/VISUAL-GROUNDING-*.md` so there is zero collision with the main Atlas / World-Builder Kit track.

---

## 1. The Real Problem We Caught Live
Text-only classification from Library of Congress HABS/HAER metadata frequently hallucinates exterior materials and roof finishes when the archival catalog entry omits cladding/color details:
- **Concrete Example (caught visually by Derek):** *St. George Russian Orthodox Church* compiled with **brick + wood fascia**, whereas Alaskan Russian Orthodox churches are almost universally **white painted clapboard siding + green/copper metal roofs**.
- **Root Cause:** Text metadata (`title`, `description`, `subjects`) describes architectural type/history far better than surface material, paint color, window rhythm, or roof finish — whereas **real photographs and HABS measured-drawing sheets show surface materials unambiguously**.

## 2. Architecture Goal (`I1` Bounded Ownership)
Build a **100% local-hardware, zero-cloud-cost Visual Grounding & Fidelity Audit extension** (`src/ArchTwin.Vision/` — pure `.NET 10`, zero changes to `ArchTwin.Core`) that:
1. **Fetches real reference imagery cleanly (two complementary sources):**
   - **Wikimedia Commons API** (`commons.wikimedia.org/w/api.php`, public domain / CC-BY, high-res **color** photos — critical because HABS archival photos are mostly B&W, while modern Commons photos show actual paint/cladding/roof color with generous rate limits).
   - **Library of Congress `tile.loc.gov` / `cdn.loc.gov`** (`150 req/min` media bucket, separate from the `20 req/min` `loc.gov/?fo=json` API) for official HABS measured-drawing elevation sheets and historic photos.
2. **Extracts verified material + architectural-detail evidence on local sovereign hardware (`$0.00`):**
   - **Fast Tier (`omen-perception` `http://127.0.0.1:18099`, CLIP `ViT-L-14` + Tesseract 5.5 OCR, `4.15 img/s` CPU):**
     - Zero-shot CLIP material classifier against ArchTwin's 17 canonical `MaterialClass` values (`painted_clapboard`, `brick`, `stone`, `limestone`, `log`, `timber`, `warm_plaster`, `copper_patina`, `slate`, `shingle`, `terracotta`, `metal`, `wrought_iron`, etc.).
     - **Visual Drift Detector:** Compare each landmark's real reference photo against its rendered 3D studio thumbnail (`web/catalog/<id>/thumb.png`) via CLIP similarity to automatically rank the worst material/silhouette mismatches across all 200+ catalog twins!
   - **Deep Tier (Local VLM / Vision & OCR on HEARTH `:8710`):**
     - Query live `GET http://127.0.0.1:8710/v1/platform/fleet-state` + `GET http://127.0.0.1:8710/v1/platform/resolved-config` on Turn 1 to check live vision/VLM/OCR seats (do not guess from prose; respect `X-Hearth-Workload-Class: bulk_evolution` and never touch `fx99`).
     - Run structured VLM inspection on top-drift / popular landmarks (and OCR on HABS drawing title blocks/callouts) to output verified `{lower_mat, upper_mat, roof_mat, trim_mat, story_count, window_bays, confidence, evidence_notes}`.
3. **Writes non-destructively into SQLite WAL (`data/loc-master.db`):**
   - Add a `visual_grounding` table keyed by `item_id` (`photo_source`, `photo_url`, `local_cache_path`, `clip_lower_mat`, `clip_roof_mat`, `vlm_json`, `drift_score`, `verified_utc`).
   - `HabsCatalogBuilder` reads `visual_grounding` as a higher-priority override over text-only `fleet_specs` when `confidence >= 0.75` and records the photo source right inside each twin's `ProvenanceReceipt.EvidenceTags`.

## 3. Existing Repo Anchors (Read These First)
- **Master SQLite DB (`45,082` LoC records, `10,395` measured drawings, `1,200` GPU specs):** `/home/derek/work/archtwin/data/loc-master.db` (schema in [DiscoveryStore.cs](file:///home/derek/work/archtwin/src/ArchTwin.Cli/DiscoveryStore.cs)).
- **17 Canonical Materials:** [ArchitecturalMassingIR.cs](file:///home/derek/work/archtwin/src/ArchTwin.Core/ArchitecturalMassingIR.cs) (`MaterialClass` / `MaterialPalette`).
- **Catalog Compiler:** [HabsCatalogBuilder.cs](file:///home/derek/work/archtwin/src/ArchTwin.Cli/HabsCatalogBuilder.cs).
- **Live Catalog Thumbnails & Manifest:** `/home/derek/work/archtwin/web/catalog/manifest.json` + `web/catalog/<id>/thumb.png`.
- **Live Local CLIP + OCR Endpoint:** `http://127.0.0.1:18099` (`GET /health`, `POST /score`).
- **Standing Rules:** Pure `.NET 10` (`/home/derek/.local/share/discengine-dotnet/dotnet`, `TreatWarningsAsErrors=true`), never touch frozen `v3-holdout`, never bypass CAPTCHAs/Cloudflare, keep LoC API calls `<= 14 req/min`.

## 4. Recommended Thin Vertical Slice (Pilot First — `I4` Validation!)
1. **Slice V1 (10-Landmark Visual Audit Pilot):** Pick 10 popular / visibly mismatched landmarks (starting with **St. George Russian Orthodox Church**, **San Xavier del Bac Mission**, **Pueblo of Acoma**, **Grosse Point Lighthouse**, **Arlington Memorial Bridge**, **Louisville & Nashville Railroad Depot**, **Bodie Island Lighthouse**, **Fort Moultrie**, **Washington Monument**, **Octagon House MN**).
2. Fetch Wikimedia Commons color photos -> run local CLIP material scoring + local VLM inspection -> generate a **side-by-side Before / Real Photo / After 3D contact sheet** (`docs/screenshots/visual-grounding-pilot.png`) so Derek can eyeball the real fidelity jump in 5 seconds before scaling to all 250+ twins!
