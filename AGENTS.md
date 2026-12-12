# Agent Entry Contract — `archtwin`

Game-agnostic **`.NET 10` + Zero-Backend WebGL2** platform converting measured architectural drawings (starting with the 46,000+ public-domain Library of Congress HABS / HAER / HALS collection) into verifiable parametric 3D CAD digital twins (`glTF 2.0 .glb`, watertight `STL`, `OBJ`, `BOM/CSV`, plus pluggable downstream adapters such as Valheim).

---

## 1. Non-Negotiable Architecture Invariants
1. **Game-Agnostic Core (`I1` Bounded Ownership):** `ArchTwin.Core` MUST NEVER depend on Valheim prefabs, Unity quaternions, or any single game engine. The core owns:
   - **Archive Ingest** (`loc.gov/?fo=json` API + OCR/metadata + CLIP/VLM perception),
   - **Metric Constraint Solver** (`RelationalEnvelopeSolver` reconciling multi-sheet dimensions to `< 25 mm`),
   - **Parametric Architectural Massing IR** (metric floors, walls, openings, gable/gambrel/hip roofs, dormers, wings/ells, classical porticos, interior room partitions, staircases, stairwell cutouts, hearths — pure right-handed meters + provenance citations!),
   - **Standard CAD/Mesh Exporters** (`glTF 2.0 .glb`, watertight `STL`, `OBJ`, `JSON IR`, `CSV BOM`).
   - Game-engine exporters (Valheim, Godot, Unreal, Minecraft) live strictly in `ArchTwin.Adapters.*` (or upstream repos) as optional downstream consumers.
2. **Pure `.NET 10` + Zero-Backend Browser (Zero Python Sprawl):**
   - SDK: `/home/derek/.local/share/discengine-dotnet/dotnet` (`net10.0`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`).
   - Scoring Oracles: Use compiled **`.NET 10` + in-process Roslyn (`Microsoft.CodeAnalysis.CSharp 4.8.0`)** for C# targets and standalone **Node 24 ESM + Playwright** (`/home/derek/.local/bin/node`, Playwright pre-installed at `/home/derek/.cache/discengine-browser/node_modules/playwright`) for browser/PNG visual gates (`tools/verify-wireframe-png.mjs`).
3. **Immutable Holdout Discipline (`I4`):**
   - Never tune, read, or train against the frozen upstream holdout (`real-ocr-audit-v3-holdout` / `loc-habs-v3-holdout`). Keep `bench-pack/habs-10.json` strictly on public-domain `dev` buildings.
4. **Verification ≠ Validation (`I4` + `design-methodology`):**
   - Load `/home/derek/.gemini/config/skills/design-methodology/SKILL.md` on any architecture/UX cut.
   - Compiling, passing Roslyn seeds, and passing Playwright gates prove **Form/Setup** — never customer **Substance**. Validate Slice 1 cold with Derek's non-gamer engineering buddies (opening `.glb` in Blender/FreeCAD or `.stl` in a slicer without coaching).
5. **Zero Fragile Cross-Repo Paths (`SG2`):**
   - Do **not** add `../../valheim-arch-intake/...` `<ProjectReference>` links into `archtwin`. Port clean, decoupled `.NET 10` modules into `src/ArchTwin.Core/` with explicit upstream provenance SHAs documented in `docs/LUMBERJACK-PIVOT-HANDOFF.md`.

---

## 2. Local Sovereign Fleet & Factory Workflow
- **Query live fleet state first (zero guessing):** `GET http://127.0.0.1:8710/v1/platform/fleet-state` (bearer token in `~/.config/hearth/handoff.key`).
- **MechNet.Factory (`:8790`) & Pure-`vLLM` Door (`:8710`):** Follow `/home/derek/.gemini/config/skills/mechnet-factory/SKILL.md` — slice tickets to focused `<= 120` LoC modules, run Pure-Unpinned FabShop (`seat: "auto"`, `pinSeat: false`, pure-`vLLM` fleet under OMEN `qwen4-hybrid` (`omen-qwen4-35b`) + `am4-vllm` + `i7-tool-5070` / `am4-tool-4070ti`, Batched CoW `n=2` on `am4.b50[0,1]`), dispatch batch Door classification unpinned (`model: "auto"`, `X-Hearth-Workload-Class: bulk_evolution`) with live slot discovery from `/v1/platform/fleet-state`, and score directly with compiled `.NET 10` Roslyn or Node 24 Playwright oracles.
- **Live `omen-perception` (`:18099`):** CLIP `ViT-L-14` + LAION aesthetic + OCR (`4096M` cgroup cap, `0.00%` PSI pressure).
- **Reusable PNG Wireframe Oracle:** `/home/derek/.local/bin/node tools/verify-wireframe-png.mjs --mode <atlas|studio|dyno|gtm-map> --candidate <file.html>`

---

## 3. Upstream Reference Map (Read-Only Provenance)
Do not mutate these repos from `archtwin`; read/port cleanly as needed:
- `/home/derek/work/valheim-arch-intake` (`main` @ `bfda3b5`) — proven `.NET 10` HABS solver, extractors, 6 architectural emitters, in-process Roslyn `ValheimArch.Oracle`, and `ValheimArch.Dyno` v1.0.
- `/home/derek/work/valheim-build-inspector` (`main` @ `815f003`, live at https://djcdevelopment.github.io/valheim-build-inspector/) — proven zero-backend WebGL2 `fwidth()` CAD floor-slicer & standalone Node 24 Playwright suite (`21/21`).
