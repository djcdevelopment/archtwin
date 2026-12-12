# ArchTwin

**Open, verifiable pipeline turning public-domain measured architectural drawings (Library of Congress HABS / HAER / HALS — 46,000+ historic structures) into interactive, floor-sliceable 3D CAD digital twins and multi-target exports (`glTF`, `STL`, `OBJ`, `IFC`, and pluggable game/physics adapters).**

- **Runtime:** Pure `.NET 10` (`TreatWarningsAsErrors=true`, zero Python in core/oracles) + Zero-Backend WebGL2 CAD Explorer
- **Provenance First:** Every solved wall, roof slope, dormer, and floor slice traces back to its archival Library of Congress sheet citation, SHA256 receipt, and millimeter reconciliation delta (`< 25 mm`).
- **Extensible Target Adapters:** The architectural **Massing IR** is 100% game-agnostic. Standard CAD/3D-print exporters (`glTF 2.0 .glb`, watertight `STL`, `OBJ`) are first-class citizens; game & survival-physics engines (`Valheim .rewind`/`.blueprint`, `Unreal`, `Godot`, `Minecraft`) plug in as optional downstream adapters without owning the core domain.

## Start Here
- **Product & GTM Strategy:** [docs/PRODUCT-STRATEGY-AND-GTM.md](docs/PRODUCT-STRATEGY-AND-GTM.md)
- **Lumberjack Pivot & Provenance Map:** [docs/LUMBERJACK-PIVOT-HANDOFF.md](docs/LUMBERJACK-PIVOT-HANDOFF.md)
- **Evolved Product & GTM PNG Wireframes (2×2 Contact Sheet):** [docs/wireframes/00-gtm-wireframes-contact-sheet.png](docs/wireframes/00-gtm-wireframes-contact-sheet.png)
- **Agent Contract:** [AGENTS.md](AGENTS.md)
- **Fresh-Session Cold-Start Prompt:** [HANDOFF-PROMPT.md](HANDOFF-PROMPT.md)
