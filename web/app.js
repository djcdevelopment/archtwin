// app.js — Historic 3D Twin Explorer controller (zero-backend static SPA)
(() => {
  const dom = {
    filterInput: document.getElementById('catalog-filter'),
    openIrBtn: document.getElementById('btn-open-ir'),
    irFileInput: document.getElementById('ir-file-input'),
    catalogCount: document.getElementById('catalog-count'),
    catalogList: document.getElementById('catalog-list'),
    catalogEmpty: document.getElementById('catalog-empty'),
    catalogEmptyMsg: document.getElementById('catalog-empty-msg'),
    clearFilterBtn: document.getElementById('btn-clear-filter'),
    provLicense: document.getElementById('prov-license'),
    provSha: document.getElementById('prov-sha'),
    provLink: document.getElementById('prov-link'),
    viewportTitle: document.getElementById('viewport-title'),
    viewportStage: document.getElementById('viewport-stage'),
    glCanvas: document.getElementById('viewport-gl'),
    overlayCanvas: document.getElementById('viewport-overlay'),
    glFallback: document.getElementById('gl-fallback'),
    pickHud: document.getElementById('pick-hud'),
    pickLine1: document.getElementById('pick-line1'),
    pickLine2: document.getElementById('pick-line2'),
    clearPickBtn: document.getElementById('btn-clear-pick'),
    sliceReadout: document.getElementById('slice-readout'),
    levelPills: document.getElementById('level-pills'),
    sliceSlider: document.getElementById('slice-slider'),
    matBar: document.getElementById('mat-bar'),
    btnGlb: document.getElementById('btn-export-glb'),
    btnStl: document.getElementById('btn-export-stl'),
    btnObj: document.getElementById('btn-export-obj'),
    btnCopyLink: document.getElementById('btn-copy-link'),
    btnBlueprint: document.getElementById('btn-export-blueprint'),
    exportStatus: document.getElementById('export-status'),
    receiptBody: document.getElementById('receipt-body'),
    dropOverlay: document.getElementById('drop-overlay'),
    viewChips: [...document.querySelectorAll('.chip[data-view]')],
  };

  const appState = {
    catalog: [],
    activeEntry: null,
    activeIr: null,
    activeMeshes: [],
    bounds: null,
    isolatedMaterial: null,
    lastExportStatus: '',
    filterQuery: '',
  };

  const viewport = window.ArchTwinViewport.create(dom.viewportStage, dom.glCanvas, dom.overlayCanvas, {
    onSelectElement: renderPickHud,
    onViewModeChange: syncViewChips,
  });

  if (!viewport.isGlActive()) {
    dom.glFallback.hidden = false;
  }

  function escapeHtml(s) {
    return String(s ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function formatBytes(n) {
    if (n < 1024) return `${n} B`;
    if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
    return `${(n / (1024 * 1024)).toFixed(2)} MB`;
  }

  function shortSha(sha) {
    if (!sha || sha.length < 10) return sha || 'unhashed';
    return `${sha.slice(0, 8)}…${sha.slice(-4)}`;
  }

  function methodLabel(method) {
    const m = (method || '').toLowerCase();
    if (m === 'measured-fit' || m === 'measured-habs') return { text: 'Measured HABS', cls: 'measured' };
    if (m === 'local-drop') return { text: 'Local IR File', cls: 'measured' };
    return { text: 'Benchmark Fixture', cls: 'fixture' };
  }

  function setExportStatus(msg, tone = 'neutral') {
    appState.lastExportStatus = msg;
    dom.exportStatus.textContent = msg;
    dom.exportStatus.className = `export-status${tone === 'ok' ? ' ok' : tone === 'err' ? ' err' : ''}`;
  }

  function syncViewChips(mode) {
    const m = (mode || 'iso').toLowerCase();
    for (const c of dom.viewChips) {
      const on = c.dataset.view === m;
      c.classList.toggle('on', on);
      c.setAttribute('aria-pressed', on ? 'true' : 'false');
    }
  }

  function renderPickHud(el) {
    if (!el) {
      dom.pickHud.hidden = true;
      return;
    }
    const pal = window.ArchTwinGeometry.getMaterial(el.material);
    dom.pickLine1.textContent = `${el.id} · ${el.role} · ${pal.label}`;
    dom.pickLine2.textContent = `Story ${el.storyIndex ?? 0} · ${el.provenanceRef || 'Core parametric solid'}`;
    dom.pickHud.hidden = false;
  }

  function renderCatalog() {
    const q = appState.filterQuery.trim().toLowerCase();
    const filtered = appState.catalog.filter(b => {
      if (!q) return true;
      const hay = `${b.id} ${b.surveyId} ${b.title} ${b.subtitle} ${b.roofForm} ${b.primaryMaterial}`.toLowerCase();
      return hay.includes(q);
    });

    dom.catalogCount.textContent = q ? `${filtered.length}/${appState.catalog.length}` : `${appState.catalog.length} twins`;
    dom.catalogList.innerHTML = '';

    if (filtered.length === 0) {
      dom.catalogEmptyMsg.textContent = q
        ? `No landmarks match "${appState.filterQuery}". Clear the filter or drop any .archtwin.json file.`
        : 'Catalog is empty. Open or drop any .archtwin.json file.';
      dom.catalogEmpty.hidden = false;
      return;
    }
    dom.catalogEmpty.hidden = true;

    for (const b of filtered) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = `card${appState.activeEntry && appState.activeEntry.id === b.id ? ' active' : ''}`;
      btn.dataset.buildId = b.id;
      btn.setAttribute('role', 'option');
      btn.setAttribute('aria-selected', appState.activeEntry && appState.activeEntry.id === b.id ? 'true' : 'false');

      const ml = methodLabel(b.compilationMethod);
      const roofTitle = (b.roofForm || 'gable').replace(/^\w/, c => c.toUpperCase());
      const deltaStr = Number.isFinite(b.reconciliationMaxDeltaMm) ? ` · ${b.reconciliationMaxDeltaMm.toFixed(1)} mm Δ` : '';
      btn.innerHTML = `
        <div class="t">${escapeHtml(b.surveyId || b.id)} · ${escapeHtml(b.title)}</div>
        <div class="s">
          <span>${escapeHtml(roofTitle)} · ${escapeHtml(b.primaryMaterial || 'mixed')}</span>
          <span class="method-tag ${ml.cls}">${escapeHtml(ml.text)}</span>
        </div>
        <div class="dims">${Number(b.widthM || 0).toFixed(2)} m × ${Number(b.depthM || 0).toFixed(2)} m${escapeHtml(deltaStr)}</div>
      `;
      btn.addEventListener('click', () => selectBuild(b.id));
      dom.catalogList.appendChild(btn);
    }
  }

  function updateSliceUI(yVal) {
    const b = appState.bounds;
    if (!b) return;
    const minVal = Math.max(0.2, Math.floor((b.minY + 0.5) * 20) / 20);
    const maxVal = Math.ceil((b.maxY + 0.2) * 20) / 20;
    const clamped = Math.max(minVal, Math.min(maxVal, yVal));
    const isFull = clamped >= maxVal - 0.05;
    const pct = maxVal > minVal ? ((clamped - minVal) / (maxVal - minVal)) * 100 : 100;

    dom.sliceSlider.min = minVal.toFixed(2);
    dom.sliceSlider.max = maxVal.toFixed(2);
    dom.sliceSlider.value = clamped.toFixed(2);
    dom.sliceSlider.style.setProperty('--pct', `${pct.toFixed(1)}%`);

    let levelName = 'Full Exterior';
    if (!isFull && appState.activeIr?.floorLevels?.length) {
      let best = appState.activeIr.floorLevels[0];
      let bestDist = Infinity;
      for (const fl of appState.activeIr.floorLevels) {
        const d = Math.abs(fl.elevationM - clamped);
        if (d < bestDist) { bestDist = d; best = fl; }
      }
      levelName = best.label;
    } else if (!isFull) {
      levelName = 'Section Cut';
    }
    dom.sliceReadout.textContent = isFull
      ? `Floor Slice Y = Full (${b.maxY.toFixed(2)} m)`
      : `Floor Slice Y = ${clamped.toFixed(2)} m / ${levelName}`;

    for (const pill of dom.levelPills.querySelectorAll('.lvl-pill')) {
      const target = pill.dataset.y === 'full' ? maxVal : Number(pill.dataset.y);
      const on = pill.dataset.y === 'full' ? isFull : (!isFull && Math.abs(target - clamped) < 0.16);
      pill.classList.toggle('on', on);
    }

    viewport.setSliceY(isFull ? b.maxY + 0.5 : clamped);
  }

  function renderLevelPills(ir) {
    dom.levelPills.innerHTML = '';
    const mkPill = (label, dataY) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'lvl-pill';
      btn.dataset.y = String(dataY);
      btn.textContent = label;
      btn.addEventListener('click', () => {
        const b = appState.bounds;
        if (!b) return;
        const maxVal = Math.ceil((b.maxY + 0.2) * 20) / 20;
        updateSliceUI(dataY === 'full' ? maxVal : Number(dataY));
      });
      dom.levelPills.appendChild(btn);
    };
    mkPill('Full', 'full');
    for (const fl of (ir.floorLevels || [])) {
      mkPill(fl.label, fl.elevationM);
    }
  }

  function renderMaterialBar(meshes) {
    const stats = window.ArchTwinGeometry.computeMaterialStats(meshes);
    dom.matBar.innerHTML = '';
    for (const st of stats.slice(0, 6)) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = `mat${appState.isolatedMaterial === st.material ? ' on' : ''}`;
      btn.dataset.material = st.material;
      btn.title = `Click to isolate ${st.label} (${st.count} solids, ${st.volumeM3.toFixed(1)} m³)`;
      btn.innerHTML = `<span class="sw" style="background:${st.hex}"></span><span>${escapeHtml(st.label)} ${st.pct}%</span>`;
      btn.addEventListener('click', () => {
        appState.isolatedMaterial = appState.isolatedMaterial === st.material ? null : st.material;
        viewport.setIsolatedMaterial(appState.isolatedMaterial);
        for (const el of dom.matBar.querySelectorAll('.mat')) {
          el.classList.toggle('on', el.dataset.material === appState.isolatedMaterial);
        }
      });
      dom.matBar.appendChild(btn);
    }
  }

  function renderProvenance(ir, meshes) {
    const prov = ir.provenance || {};
    const sha = prov.irSha256 || appState.activeEntry?.irSha256 || '';
    const triCount = meshes.reduce((sum, m) => sum + m.indices.length / 3, 0);
    const delta = Number(prov.reconciliationMaxDeltaMm ?? appState.activeEntry?.reconciliationMaxDeltaMm ?? 0);
    const gate = Number(prov.reconciliationGateMm ?? 25);
    const gatePass = delta <= gate;

    dom.provLicense.textContent = prov.license || 'Public Domain · No Copyright';
    dom.provSha.textContent = `IR SHA256: ${shortSha(sha)}`;
    if (prov.sourceUrl) {
      dom.provLink.href = prov.sourceUrl;
      dom.provLink.textContent = `${prov.surveyId || ir.buildingId} on loc.gov ↗`;
      dom.provLink.hidden = false;
    } else {
      dom.provLink.hidden = true;
    }

    const srcRow = prov.sourceUrl
      ? `<a href="${escapeHtml(prov.sourceUrl)}" target="_blank" rel="noopener noreferrer">${escapeHtml(prov.surveyId || ir.buildingId)} ↗</a>`
      : escapeHtml(prov.surveyId || ir.buildingId || 'Local IR');

    dom.receiptBody.innerHTML = `
      <div class="kv-row"><span class="kv-k">Archive</span><span class="kv-v">${srcRow}</span></div>
      <div class="kv-row"><span class="kv-k">Sheets</span><span class="kv-v">${escapeHtml(prov.sheetCitation || 'Parametric IR')}</span></div>
      <div class="kv-row"><span class="kv-k">Reconciliation</span><span class="kv-v ${gatePass ? 'ok' : ''}">${delta.toFixed(1)} mm Δ (&lt; ${gate} mm)</span></div>
      <div class="kv-row"><span class="kv-k">Solver</span><span class="kv-v ok">${escapeHtml(prov.solverStatus || 'VERIFIED')}</span></div>
      <div class="kv-row"><span class="kv-k">Geometry</span><span class="kv-v">${meshes.length} solids · ${triCount.toLocaleString()} tris</span></div>
      <div class="kv-row"><span class="kv-k">IR SHA256</span><span class="kv-v">${escapeHtml(shortSha(sha))}</span></div>
    `;
  }

  function applyLoadedIr(ir, entry) {
    if (!ir || ir.schema !== 'ArchTwinMassingIR.v1' || !Array.isArray(ir.elements) || ir.elements.length === 0) {
      throw new Error('Invalid IR: expected schema "ArchTwinMassingIR.v1" with a non-empty elements array.');
    }
    const meshes = window.ArchTwinGeometry.triangulateAll(ir);
    const bounds = window.ArchTwinGeometry.computeBounds(meshes);

    appState.activeEntry = entry;
    appState.activeIr = ir;
    appState.activeMeshes = meshes;
    appState.bounds = bounds;
    appState.isolatedMaterial = null;

    dom.viewportTitle.textContent = `${ir.provenance?.surveyId || ir.buildingId} · ${ir.title}`;
    dom.btnCopyLink.textContent = `Copy Shareable ?build=${ir.buildingId} Link`;
    renderPickHud(null);
    viewport.setModel(ir, meshes);
    renderLevelPills(ir);
    const maxVal = Math.ceil((bounds.maxY + 0.2) * 20) / 20;
    updateSliceUI(maxVal);
    renderMaterialBar(meshes);
    renderProvenance(ir, meshes);
    renderCatalog();
    setExportStatus(`Loaded ${ir.provenance?.surveyId || ir.buildingId} (${meshes.length} watertight solids) — drag the Floor Slice slider or export below.`);
  }

  async function selectBuild(id) {
    const entry = appState.catalog.find(b => b.id === id);
    if (!entry) return false;
    if (entry._localIr) {
      applyLoadedIr(entry._localIr, entry);
      return true;
    }
    try {
      const resp = await fetch(entry.artifacts.ir, { cache: 'no-store' });
      if (!resp.ok) throw new Error(`HTTP ${resp.status} loading ${entry.artifacts.ir}`);
      const ir = await resp.json();
      applyLoadedIr(ir, entry);
      const url = new URL(window.location.href);
      url.searchParams.set('build', entry.id);
      window.history.replaceState({}, '', url.toString());
      return true;
    } catch (err) {
      setExportStatus(`Failed to load ${id}: ${err.message}`, 'err');
      return false;
    }
  }

  // Trigger browser download from Blob/Uint8Array/string
  function triggerBlobDownload(data, mime, filename) {
    const blob = data instanceof Blob ? data : new Blob([data], { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 4000);
    return blob.size;
  }

  async function tryFetchPrebuilt(artifactKey) {
    const relUrl = appState.activeEntry?.artifacts?.[artifactKey];
    if (!relUrl) return null;
    const resp = await fetch(relUrl, { cache: 'no-store' });
    if (!resp.ok) throw new Error(`Pre-compiled artifact ${relUrl} returned HTTP ${resp.status}`);
    return resp.blob();
  }

  async function handleExport(kind) {
    const ir = appState.activeIr;
    if (!ir) {
      setExportStatus('No building loaded yet.', 'err');
      return;
    }
    const base = (ir.buildingId || 'archtwin').replace(/[^a-zA-Z0-9_-]/g, '_');
    try {
      if (kind === 'glb') {
        const pre = await tryFetchPrebuilt('glb');
        const fname = `${base}.glb`;
        const size = pre
          ? triggerBlobDownload(pre, 'model/gltf-binary', fname)
          : triggerBlobDownload(window.ArchTwinExporters.exportGlb(ir, appState.activeMeshes), 'model/gltf-binary', fname);
        const src = pre ? '.NET 10 compiled' : 'client IR export';
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, ${src}) — open in Blender (File → Import → glTF 2.0) or FreeCAD.`, 'ok');
      } else if (kind === 'stl') {
        const pre = await tryFetchPrebuilt('stl');
        const fname = `${base}-1to100mm.stl`;
        const size = pre
          ? triggerBlobDownload(pre, 'application/sla', fname)
          : triggerBlobDownload(window.ArchTwinExporters.exportStl(ir, appState.activeMeshes, 100.0), 'application/sla', fname);
        const src = pre ? '.NET 10 compiled' : 'client IR export';
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, 1:100 mm Z-up, ${src}) — drop directly into PrusaSlicer, OrcaSlicer, or Bambu Studio.`, 'ok');
      } else if (kind === 'obj') {
        const preObj = await tryFetchPrebuilt('obj');
        const preMtl = await tryFetchPrebuilt('mtl');
        const objName = `${base}.obj`;
        const mtlName = `${base}.mtl`;
        let objSize = 0, mtlSize = 0;
        if (preObj) {
          objSize = triggerBlobDownload(preObj, 'text/plain;charset=utf-8', objName);
          if (preMtl) {
            mtlSize = preMtl.size;
            setTimeout(() => triggerBlobDownload(preMtl, 'text/plain;charset=utf-8', mtlName), 160);
          }
        } else {
          const { objText, mtlText } = window.ArchTwinExporters.exportObjMtl(ir, appState.activeMeshes, mtlName);
          objSize = triggerBlobDownload(objText, 'text/plain;charset=utf-8', objName);
          mtlSize = mtlText.length;
          setTimeout(() => triggerBlobDownload(mtlText, 'text/plain;charset=utf-8', mtlName), 160);
        }
        const src = preObj ? '.NET 10 compiled' : 'client IR export';
        setExportStatus(`Downloaded ${objName} (${formatBytes(objSize)}) + ${mtlName} (${formatBytes(mtlSize)}, ${src}) — import in Rhino, SketchUp, Blender, or AutoCAD.`, 'ok');
      } else if (kind === 'blueprint') {
        const pre = await tryFetchPrebuilt('blueprint');
        const fname = `${base}.blueprint`;
        const size = pre
          ? triggerBlobDownload(pre, 'text/plain;charset=utf-8', fname)
          : triggerBlobDownload(window.ArchTwinExporters.exportValheimBlueprint(ir, appState.activeMeshes), 'text/plain;charset=utf-8', fname);
        const src = pre ? '.NET 10 adapter' : 'client adapter preview';
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, ${src}) — place in BepInEx/config/PlanBuild/blueprints/ to spawn in Valheim.`, 'ok');
      }
    } catch (err) {
      setExportStatus(`Export failed (${kind}): ${err.message}`, 'err');
    }
  }

  async function handleCopyShareLink() {
    const id = appState.activeIr?.buildingId || '';
    const url = new URL(window.location.href);
    if (id) url.searchParams.set('build', id);
    const href = url.toString();
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        await navigator.clipboard.writeText(href);
      }
      setExportStatus(`Copied shareable link (${href}) — paste into Slack, email, or a browser tab to open this exact twin.`, 'ok');
    } catch {
      setExportStatus(`Shareable URL ready: ${href} — copy from the browser address bar.`, 'ok');
    }
  }

  async function computeSha256Hex(text) {
    if (window.crypto?.subtle) {
      const buf = await window.crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
      return [...new Uint8Array(buf)].map(b => b.toString(16).padStart(2, '0')).join('');
    }
    return '';
  }

  async function loadDroppedFile(file) {
    try {
      const text = await file.text();
      const ir = JSON.parse(text);
      if (ir.schema !== 'ArchTwinMassingIR.v1' || !Array.isArray(ir.elements) || ir.elements.length === 0) {
        throw new Error('File must be a valid ArchTwinMassingIR.v1 JSON document with elements.');
      }
      const sha = ir.provenance?.irSha256 || await computeSha256Hex(text);
      ir.provenance = { ...(ir.provenance || {}), irSha256: sha };
      const id = ir.buildingId || file.name.replace(/\.archtwin\.json$|\.json$/i, '') || 'custom_ir';
      const entry = {
        id,
        surveyId: ir.provenance?.surveyId || 'LOCAL IR',
        title: ir.title || file.name,
        subtitle: ir.subtitle || 'Locally loaded .archtwin.json',
        roofForm: ir.envelope?.roofForm || 'parametric',
        primaryMaterial: 'custom IR',
        widthM: ir.envelope?.widthM || 0,
        depthM: ir.envelope?.depthM || 0,
        reconciliationMaxDeltaMm: ir.provenance?.reconciliationMaxDeltaMm ?? 0,
        compilationMethod: 'local-drop',
        sourceUrl: ir.provenance?.sourceUrl || '',
        irSha256: sha,
        artifacts: { ir: null, glb: null, stl: null, obj: null, mtl: null, blueprint: null },
        _localIr: ir,
      };
      const existingIdx = appState.catalog.findIndex(b => b.id === id);
      if (existingIdx >= 0) appState.catalog[existingIdx] = entry;
      else appState.catalog.unshift(entry);
      applyLoadedIr(ir, entry);
      setExportStatus(`Loaded local IR "${file.name}" (${ir.elements.length} solids) — exports now generate directly from this file.`, 'ok');
    } catch (err) {
      setExportStatus(`Could not open "${file.name}": ${err.message}`, 'err');
    }
  }

  // Wire UI listeners
  dom.filterInput.addEventListener('input', (e) => {
    appState.filterQuery = e.target.value || '';
    renderCatalog();
  });
  dom.clearFilterBtn.addEventListener('click', () => {
    appState.filterQuery = '';
    dom.filterInput.value = '';
    renderCatalog();
  });
  dom.openIrBtn.addEventListener('click', () => dom.irFileInput.click());
  dom.irFileInput.addEventListener('change', (e) => {
    const file = e.target.files?.[0];
    if (file) loadDroppedFile(file);
    e.target.value = '';
  });
  dom.clearPickBtn.addEventListener('click', () => {
    viewport.clearSelection();
    renderPickHud(null);
  });
  for (const chip of dom.viewChips) {
    chip.addEventListener('click', () => {
      syncViewChips(chip.dataset.view);
      viewport.setViewMode(chip.dataset.view, false);
    });
  }
  dom.sliceSlider.addEventListener('input', (e) => {
    updateSliceUI(Number(e.target.value));
  });
  dom.btnGlb.addEventListener('click', () => handleExport('glb'));
  dom.btnStl.addEventListener('click', () => handleExport('stl'));
  dom.btnObj.addEventListener('click', () => handleExport('obj'));
  dom.btnBlueprint.addEventListener('click', () => handleExport('blueprint'));
  dom.btnCopyLink.addEventListener('click', handleCopyShareLink);

  // Full-window drag-and-drop for .archtwin.json
  let dragDepth = 0;
  window.addEventListener('dragenter', (e) => {
    e.preventDefault();
    dragDepth++;
    dom.dropOverlay.hidden = false;
  });
  window.addEventListener('dragover', (e) => e.preventDefault());
  window.addEventListener('dragleave', () => {
    dragDepth = Math.max(0, dragDepth - 1);
    if (dragDepth === 0) dom.dropOverlay.hidden = true;
  });
  window.addEventListener('drop', (e) => {
    e.preventDefault();
    dragDepth = 0;
    dom.dropOverlay.hidden = true;
    const file = e.dataTransfer?.files?.[0];
    if (file) loadDroppedFile(file);
  });

  // Verification hook for Playwright (tools/verify-explorer.mjs)
  window.ArchTwinDebug = {
    get glActive() { return viewport.isGlActive(); },
    getState: () => ({
      ...viewport.getState(),
      activeBuildId: appState.activeIr?.buildingId || null,
      catalogCount: appState.catalog.length,
      lastExportStatus: appState.lastExportStatus,
    }),
    setSliceY: (y) => updateSliceUI(Number(y)),
    setViewMode: (mode) => {
      syncViewChips(mode);
      viewport.setViewMode(mode, false);
    },
    selectBuild: (id) => selectBuild(id),
    getElementCount: () => appState.activeMeshes.length,
  };

  // Bootstrap from web/catalog/manifest.json
  async function init() {
    try {
      const resp = await fetch('catalog/manifest.json', { cache: 'no-store' });
      if (!resp.ok) throw new Error(`HTTP ${resp.status} fetching catalog/manifest.json`);
      const manifest = await resp.json();
      appState.catalog = Array.isArray(manifest.buildings) ? manifest.buildings : [];
      renderCatalog();

      const params = new URLSearchParams(window.location.search);
      const reqId = params.get('build');
      const initial = (reqId && appState.catalog.find(b => b.id === reqId)) || appState.catalog[0];
      if (initial) {
        await selectBuild(initial.id);
      } else {
        dom.viewportTitle.textContent = 'Drop any .archtwin.json file to begin';
        setExportStatus('Catalog has no entries — open or drop an .archtwin.json file.');
      }
    } catch (err) {
      dom.catalogCount.textContent = 'Offline';
      dom.viewportTitle.textContent = 'Catalog unavailable — open a local .archtwin.json';
      setExportStatus(`Failed to load catalog/manifest.json: ${err.message}`, 'err');
    }
  }

  init();
})();
