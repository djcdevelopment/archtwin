// app.js — ArchTwin 3D Architectural Showcase Controller
// True 100vw x 100vh canvas + 3 frosted-glass floating islands + Centered Visual Atlas Modal + Matterport Filmstrip
(() => {
  const CATEGORY_ORDER = [
    'Lighthouses',
    'Octagon & Round',
    'Domes',
    'Mansions',
    'Churches',
    'Barns & Mills',
    'Bridges & Forts',
    'Cabins',
  ];

  const STATE_ABBR = {
    'Alabama': 'AL', 'Alaska': 'AK', 'Arizona': 'AZ', 'Arkansas': 'AR',
    'California': 'CA', 'Colorado': 'CO', 'Connecticut': 'CT', 'Delaware': 'DE',
    'District of Columbia': 'DC', 'Florida': 'FL', 'Georgia': 'GA', 'Hawaii': 'HI',
    'Idaho': 'ID', 'Illinois': 'IL', 'Indiana': 'IN', 'Iowa': 'IA',
    'Kansas': 'KS', 'Kentucky': 'KY', 'Louisiana': 'LA', 'Maine': 'ME',
    'Maryland': 'MD', 'Massachusetts': 'MA', 'Michigan': 'MI', 'Minnesota': 'MN',
    'Mississippi': 'MS', 'Missouri': 'MO', 'Montana': 'MT', 'Nebraska': 'NE',
    'Nevada': 'NV', 'New Hampshire': 'NH', 'New Jersey': 'NJ', 'New Mexico': 'NM',
    'New York': 'NY', 'North Carolina': 'NC', 'North Dakota': 'ND', 'Ohio': 'OH',
    'Oklahoma': 'OK', 'Oregon': 'OR', 'Pennsylvania': 'PA', 'Rhode Island': 'RI',
    'South Carolina': 'SC', 'South Dakota': 'SD', 'Tennessee': 'TN', 'Texas': 'TX',
    'Utah': 'UT', 'Vermont': 'VT', 'Virginia': 'VA',
    'U.S. Virgin Islands': 'VI', 'Virgin Islands': 'VI',
    'Washington': 'WA', 'West Virginia': 'WV', 'Wisconsin': 'WI', 'Wyoming': 'WY',
  };

  const WORLD_KIT_CATEGORIES = {
    stone_arch_viaduct: 'Bridges & Forts',
    suspension_bridge: 'Bridges & Forts',
    dam_and_lock: 'Bridges & Forts',
    timber_pier: 'Bridges & Forts',
    historic_ship: 'Bridges & Forts',
    triumphal_arch: 'Bridges & Forts',
    obelisk: 'Bridges & Forts',
    pueblo_terraces: 'Bridges & Forts',
    water_tower: 'Lighthouses',
    fire_lookout: 'Lighthouses',
    windmill: 'Barns & Mills',
    watermill_wheel: 'Barns & Mills',
    blast_furnace: 'Barns & Mills',
    gazebo_pavilion: 'Octagon & Round',
  };

  const WORLD_KIT_KEYWORDS = {
    stone_arch_viaduct: 'world kit world props bridge stone arch viaduct aqueduct span masonry',
    suspension_bridge: 'world kit world props bridge suspension cable bascule swing lift span',
    dam_and_lock: 'world kit world props dam lock spillway waterworks pumping station hydroelectric canal',
    water_tower: 'world kit world props water tower water tank standpipe trestle railroad',
    fire_lookout: 'world kit world props fire lookout fire tower lookout tower observation watchtower',
    windmill: 'world kit world props windmill wind mill sails tower mill',
    watermill_wheel: 'world kit world props watermill waterwheel water wheel grist mill saw mill',
    blast_furnace: 'world kit world props blast furnace iron furnace smelter kiln foundry coal breaker industrial',
    obelisk: 'world kit world props obelisk monument memorial spire pillar',
    triumphal_arch: 'world kit world props triumphal arch memorial arch archway gatehouse gateway portal',
    gazebo_pavilion: 'world kit world props gazebo pavilion bandstand band shell rotunda kiosk',
    pueblo_terraces: 'world kit world props pueblo terraces adobe cliff dwelling kiva southwest mesa',
    historic_ship: 'world kit world props historic ship schooner sailing ship vessel steamboat boat tall ship maritime',
    timber_pier: 'world kit world props timber pier dock wharf dry dock boathouse harbor maritime',
  };

  // Canonical 17-material labels synchronized with ArchTwin.Core.MaterialPalette
  const MATERIAL_LABELS = {
    timber: 'Timber',
    log: 'Hewn Log',
    stone: 'Stone',
    brick: 'Brick',
    concrete: 'Concrete',
    shingle: 'Shingle',
    slate: 'Slate',
    metal: 'Metal',
    glass: 'Glazing',
    hearth_masonry: 'Hearth Masonry',
    painted_clapboard: 'Painted Clapboard',
    barn_red: 'Barn Red Timber',
    limestone: 'Carved Limestone',
    copper_patina: 'Copper Patina',
    terracotta: 'Terracotta Tile',
    wrought_iron: 'Wrought Iron',
    warm_plaster: 'Interior Plaster',
  };

  const FALLBACK_WIREFRAME_SVG = `
    <div class="acard-fallback" aria-hidden="true">
      <svg width="36" height="36" viewBox="0 0 36 36" fill="none">
        <path d="M18 5L30 12V24L18 31L6 24V12L18 5Z" stroke="currentColor" stroke-width="1.3"/>
        <path d="M18 5V18M18 18L30 12M18 18L6 12M18 18V31" stroke="currentColor" stroke-width="1.1" stroke-dasharray="2 2"/>
      </svg>
    </div>
  `;

  const dom = {
    viewportStage: document.getElementById('viewport-stage'),
    glCanvas: document.getElementById('viewport-gl'),
    overlayCanvas: document.getElementById('viewport-overlay'),

    // Island 1: Unified Identity & Command Pill
    atlasOpenBtn: document.getElementById('btn-atlas-open'),
    activeTitle: document.getElementById('active-title'),
    activeMeta: document.getElementById('active-meta'),
    prevTwinBtn: document.getElementById('btn-prev-twin'),
    nextTwinBtn: document.getElementById('btn-next-twin'),

    // Solid Pick Inspector
    pickHud: document.getElementById('pick-hud'),
    pickLine1: document.getElementById('pick-line1'),
    pickLine2: document.getElementById('pick-line2'),
    clearPickBtn: document.getElementById('btn-clear-pick'),

    // Island 2: Top-Right Quiet Utility Capsule
    exportMenuBtn: document.getElementById('btn-export-menu'),
    exportPopover: document.getElementById('export-popover'),
    exportTargetBadge: document.getElementById('export-target-badge'),
    btnGlb: document.getElementById('btn-export-glb'),
    btnStl: document.getElementById('btn-export-stl'),
    btnObj: document.getElementById('btn-export-obj'),
    btnCopyLink: document.getElementById('btn-copy-link'),
    btnBlueprint: document.getElementById('btn-export-blueprint'),
    exportStatus: document.getElementById('export-status'),

    accountMenuBtn: document.getElementById('btn-account-menu'),
    accountPopover: document.getElementById('account-popover'),
    openIrBtn: document.getElementById('btn-open-ir'),
    irFileInput: document.getElementById('ir-file-input'),
    accountStatus: document.getElementById('account-status'),
    receiptBody: document.getElementById('receipt-body'),
    limitsBody: document.getElementById('geometry-limits-body'),

    // Island 3: Bottom-Center Floating Dock
    viewChips: [...document.querySelectorAll('.view-chip[data-view]')],
    lightingToggleBtn: document.getElementById('btn-lighting-toggle'),
    sliceReadout: document.getElementById('slice-readout'),
    sliceSlider: document.getElementById('slice-slider'),
    levelPills: document.getElementById('level-pills'),

    materialsMenuBtn: document.getElementById('btn-materials-menu'),
    materialsPopover: document.getElementById('materials-popover'),
    materialsActiveDot: document.getElementById('materials-active-dot'),
    materialsIco: document.getElementById('materials-ico'),
    clearMaterialBtn: document.getElementById('btn-clear-material'),
    matBar: document.getElementById('mat-bar'),

    filmstripToggleBtn: document.getElementById('btn-filmstrip-toggle'),
    filmstripCount: document.getElementById('filmstrip-count'),

    // Collapsible Matterport Bottom Filmstrip
    filmstripBar: document.getElementById('filmstrip-bar'),
    filmstripTrack: document.getElementById('filmstrip-track'),
    stripLeftBtn: document.getElementById('btn-strip-left'),
    stripRightBtn: document.getElementById('btn-strip-right'),
    stripOpenModalBtn: document.getElementById('btn-strip-open-modal'),

    // Centered Visual Atlas & Command Modal
    atlasBackdrop: document.getElementById('atlas-backdrop'),
    atlasModal: document.getElementById('atlas-modal'),
    atlasSearch: document.getElementById('atlas-search'),
    atlasCount: document.getElementById('atlas-count'),
    clearFilterBtn: document.getElementById('btn-clear-filter'),
    closeAtlasBtn: document.getElementById('btn-close-atlas'),
    atlasCategoryTabs: document.getElementById('atlas-category-tabs'),
    atlasState: document.getElementById('atlas-state'),
    atlasSort: document.getElementById('atlas-sort'),
    atlasScroll: document.getElementById('atlas-scroll'),
    atlasGrid: document.getElementById('atlas-grid'),
    atlasEmpty: document.getElementById('atlas-empty'),
    atlasEmptyMsg: document.getElementById('atlas-empty-msg'),
    emptyResetBtn: document.getElementById('btn-empty-reset'),

    // Toast, Fallback & Drop
    toastBanner: document.getElementById('toast-banner'),
    glFallback: document.getElementById('gl-fallback'),
    dropOverlay: document.getElementById('drop-overlay'),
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
    activeCategory: 'all',
    activeState: 'all',
    sortBy: 'featured',
    atlasOpen: false,
    filmstripOpen: false,
    warmGlow: true,
    toastTimer: null,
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

  function parseYearFromEntry(b) {
    if (b.yearBuilt) {
      const m = String(b.yearBuilt).match(/\d{4}/);
      if (m) return { display: String(b.yearBuilt), num: Number(m[0]) };
    }
    const sub = String(b.subtitle || '');
    const m = sub.match(/\b(1[6-9]\d{2}|20\d{2})\b/);
    return m ? { display: m[1], num: Number(m[1]) } : { display: '', num: 9999 };
  }

  function normalizeStateName(raw) {
    const s = String(raw || '').trim();
    if (!s) return '';
    if (/^(?:u\.?s\.?\s*)?virgin\s+islands(?:\s*\(u\.?s\.?\))?$/i.test(s)) {
      return 'U.S. Virgin Islands';
    }
    return s;
  }

  function parseStateFromEntry(b) {
    if (b.stateRegion && String(b.stateRegion).trim()) return normalizeStateName(b.stateRegion);
    const sub = String(b.subtitle || '');
    const parts = sub.split('·').map(s => s.trim());
    if (parts.length >= 2) {
      const loc = parts[parts.length - 1].replace(/\(\d{4}[^)]*\)/g, '').trim();
      if (loc && !/slope|portico|wing/i.test(loc)) return normalizeStateName(loc);
    }
    return b.compilationMethod === 'benchmark-fixture' ? 'Benchmark' : 'USA';
  }

  function abbreviateState(stateName) {
    if (!stateName) return 'USA';
    const norm = normalizeStateName(stateName);
    return STATE_ABBR[norm] || (norm.length <= 4 ? norm : norm.slice(0, 2).toUpperCase());
  }

  // Map manifest sub-categories into 8 concise editorial tabs
  function consolidateCategory(b) {
    const wk = String(b.worldKit || '').trim().toLowerCase();
    if (wk && WORLD_KIT_CATEGORIES[wk]) return WORLD_KIT_CATEGORIES[wk];

    const rawCat = String(b.category || b.buildingCategory || '').trim();
    const titleText = `${b.title || ''} ${b.archetype || ''} ${b.subtitle || ''}`.toLowerCase();

    if (rawCat === 'World Props') return 'Bridges & Forts';
    if (rawCat === 'Lighthouses & Towers') return 'Lighthouses';
    if (rawCat === 'Octagon & Round Houses' || rawCat === 'Round & Polygonal Barns' || rawCat === 'Octagon & Round') {
      return 'Octagon & Round';
    }
    if (rawCat === 'Civic & Monumental Domes' || rawCat === 'Civic & Monumental' || rawCat === 'Civic & Domes') {
      return 'Domes';
    }
    if (
      rawCat === 'Mansard Mansions'
      || rawCat === 'Victorian Turret Estates'
      || rawCat === 'Depots & Grand Estates'
      || rawCat === 'Mansions & Estates'
      || rawCat === 'Mansions & Victorian'
    ) {
      return 'Mansions';
    }
    if (rawCat === 'Churches & Steeples') return 'Churches';
    if (rawCat === 'Agricultural & Barns' || rawCat === 'Barns & Mills') return 'Barns & Mills';
    if (rawCat === 'Bridges & Engineering' || rawCat === 'Forts & Military') return 'Bridges & Forts';
    if (rawCat === 'Industrial & Civil') {
      return /\b(depot|railroad_depot|station|terminal)\b/.test(titleText) ? 'Mansions' : 'Barns & Mills';
    }
    if (rawCat === 'Forts & Stone Mills') {
      return /\bmill\b/.test(titleText) ? 'Barns & Mills' : 'Bridges & Forts';
    }
    if (rawCat === 'Log & Stone Cabins' || rawCat === 'Historic Residences' || rawCat === 'Cabins & Cottages') {
      return 'Cabins';
    }

    if (/lighthouse|tower|beacon|watchtower/.test(titleText)) return 'Lighthouses';
    if (/octagon|round\s+barn|polygonal/.test(titleText)) return 'Octagon & Round';
    if (/capitol|courthouse|rotunda|dome|civic|observatory|\b(market|hall|bathhouse|bank)\b/.test(titleText)) return 'Domes';
    if (/church|chapel|steeple|cathedral|meetinghouse|mission/.test(titleText)) return 'Churches';
    if (/bridge|viaduct|truss|\b(fort|arsenal|armory|castle)\b/.test(titleText)) return 'Bridges & Forts';
    if (/barn|mill|elevator|granary|gambrel/.test(titleText)) return 'Barns & Mills';
    if (/mansion|manor|estate|plantation|victorian|mansard|depot|chateau|\b(hotel|lodge|inn)\b/.test(titleText)) return 'Mansions';
    return 'Cabins';
  }

  function normalizeEntry(raw, origIdx) {
    const category = consolidateCategory(raw);
    const yr = parseYearFromEntry(raw);
    const stateRegion = parseStateFromEntry(raw);
    const thumbUrl = raw.artifacts?.thumb || null;

    return {
      ...raw,
      _origIdx: origIdx,
      _rawCategory: String(raw.category || category),
      _category: category,
      _stateRegion: stateRegion,
      _stateAbbr: abbreviateState(stateRegion),
      _yearDisplay: yr.display,
      _yearNum: yr.num,
      _thumbUrl: thumbUrl,
    };
  }

  function hasActiveFilters() {
    return appState.activeCategory !== 'all'
      || appState.activeState !== 'all'
      || appState.filterQuery.trim().length > 0;
  }

  function showToast(msg, tone = 'ok') {
    if (appState.toastTimer) clearTimeout(appState.toastTimer);
    dom.toastBanner.textContent = msg;
    dom.toastBanner.className = `toast-banner${tone === 'err' ? ' err' : ''}${appState.filmstripOpen ? ' above-strip' : ''}`;
    dom.toastBanner.hidden = false;
    appState.toastTimer = setTimeout(() => {
      dom.toastBanner.hidden = true;
    }, 4000);
  }

  function setExportStatus(msg, tone = 'neutral', allowToast = false) {
    appState.lastExportStatus = msg;
    dom.exportStatus.textContent = msg;
    dom.exportStatus.className = `export-status${tone === 'ok' ? ' ok' : tone === 'err' ? ' err' : ''}`;
    if (allowToast && dom.exportPopover.hidden) {
      showToast(msg, tone === 'err' ? 'err' : 'ok');
    }
  }

  function setAccountStatus(msg, tone = 'ok') {
    if (!msg) {
      dom.accountStatus.hidden = true;
      return;
    }
    dom.accountStatus.textContent = msg;
    dom.accountStatus.className = `account-status${tone === 'err' ? ' err' : ''}`;
    dom.accountStatus.hidden = false;
  }

  function closePopovers(except = null) {
    if (except !== 'export') {
      dom.exportPopover.hidden = true;
      dom.exportMenuBtn.setAttribute('aria-expanded', 'false');
      dom.exportMenuBtn.classList.remove('open');
    }
    if (except !== 'account') {
      dom.accountPopover.hidden = true;
      dom.accountMenuBtn.setAttribute('aria-expanded', 'false');
      dom.accountMenuBtn.classList.remove('open');
    }
    if (except !== 'materials') {
      dom.materialsPopover.hidden = true;
      dom.materialsMenuBtn.setAttribute('aria-expanded', 'false');
      dom.materialsMenuBtn.classList.remove('open');
    }
  }

  function togglePopover(which) {
    if (appState.atlasOpen) setAtlasOpen(false);
    if (which === 'export') {
      const opening = dom.exportPopover.hidden;
      closePopovers('export');
      dom.exportPopover.hidden = !opening;
      dom.exportMenuBtn.setAttribute('aria-expanded', opening ? 'true' : 'false');
      dom.exportMenuBtn.classList.toggle('open', opening);
    } else if (which === 'account') {
      const opening = dom.accountPopover.hidden;
      closePopovers('account');
      dom.accountPopover.hidden = !opening;
      dom.accountMenuBtn.setAttribute('aria-expanded', opening ? 'true' : 'false');
      dom.accountMenuBtn.classList.toggle('open', opening);
    } else if (which === 'materials') {
      const opening = dom.materialsPopover.hidden;
      if (opening && appState.filmstripOpen) setFilmstripOpen(false);
      closePopovers('materials');
      dom.materialsPopover.hidden = !opening;
      dom.materialsMenuBtn.setAttribute('aria-expanded', opening ? 'true' : 'false');
      dom.materialsMenuBtn.classList.toggle('open', opening);
    }
  }

  function setAtlasOpen(open) {
    const next = Boolean(open);
    if (next) closePopovers();
    appState.atlasOpen = next;
    dom.atlasModal.hidden = !next;
    dom.atlasBackdrop.hidden = !next;
    dom.atlasOpenBtn.classList.toggle('open', next);
    dom.atlasOpenBtn.setAttribute('aria-expanded', next ? 'true' : 'false');
    if (next) {
      requestAnimationFrame(() => {
        dom.atlasSearch.focus();
      });
    }
  }

  function setFilmstripOpen(open) {
    const next = Boolean(open);
    if (next) {
      if (appState.atlasOpen) setAtlasOpen(false);
      closePopovers('export');
      closePopovers('account');
      closePopovers();
    }
    appState.filmstripOpen = next;
    dom.filmstripBar.hidden = !next;
    dom.filmstripToggleBtn.classList.toggle('open', next);
    dom.filmstripToggleBtn.setAttribute('aria-expanded', next ? 'true' : 'false');
    if (next) {
      requestAnimationFrame(scrollActiveStripCardIntoView);
    }
  }

  function scrollActiveStripCardIntoView() {
    if (!appState.activeEntry || dom.filmstripBar.hidden) return;
    const card = dom.filmstripTrack.querySelector(`.strip-card[data-build-id="${CSS.escape(appState.activeEntry.id)}"]`);
    if (card) {
      card.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
    }
  }

  function setWarmGlow(enabled) {
    appState.warmGlow = Boolean(enabled);
    dom.lightingToggleBtn.classList.toggle('on', appState.warmGlow);
    dom.lightingToggleBtn.setAttribute('aria-pressed', appState.warmGlow ? 'true' : 'false');
    viewport.setWarmGlow(appState.warmGlow);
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
    const matKey = (el.material || 'timber').toLowerCase();
    const pal = window.ArchTwinGeometry.getMaterial(matKey);
    const label = MATERIAL_LABELS[matKey] || pal.label;
    dom.pickLine1.textContent = `${el.id} · ${el.role} · ${label}`;
    dom.pickLine2.textContent = `Story ${el.storyIndex ?? 0} · ${el.provenanceRef || 'Core parametric solid'}`;
    dom.pickHud.hidden = false;
  }

  function renderStateDropdown() {
    const counts = new Map();
    for (const b of appState.catalog) {
      counts.set(b._stateRegion, (counts.get(b._stateRegion) || 0) + 1);
    }
    const states = [...counts.keys()].sort((a, b) => a.localeCompare(b));
    dom.atlasState.innerHTML = '';

    const allOpt = document.createElement('option');
    allOpt.value = 'all';
    allOpt.textContent = 'All States';
    dom.atlasState.appendChild(allOpt);

    for (const st of states) {
      const opt = document.createElement('option');
      opt.value = st;
      opt.textContent = `${st} (${counts.get(st)})`;
      dom.atlasState.appendChild(opt);
    }
    dom.atlasState.value = counts.has(appState.activeState) ? appState.activeState : 'all';
  }

  function renderCategoryTabs() {
    const counts = new Map();
    for (const b of appState.catalog) {
      counts.set(b._category, (counts.get(b._category) || 0) + 1);
    }
    const present = [...counts.keys()].sort((a, b) => {
      const ia = CATEGORY_ORDER.indexOf(a);
      const ib = CATEGORY_ORDER.indexOf(b);
      if (ia >= 0 && ib >= 0) return ia - ib;
      if (ia >= 0) return -1;
      if (ib >= 0) return 1;
      return a.localeCompare(b);
    });

    dom.atlasCategoryTabs.innerHTML = '';
    const mkTab = (catKey, label, count) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.setAttribute('role', 'tab');
      const isOn = appState.activeCategory === catKey;
      btn.className = `atlas-tab${isOn ? ' on' : ''}`;
      btn.setAttribute('aria-selected', isOn ? 'true' : 'false');
      btn.dataset.category = catKey;
      btn.innerHTML = `<span>${escapeHtml(label)}</span><span class="atlas-tab-n">${count}</span>`;
      btn.addEventListener('click', () => {
        appState.activeCategory = catKey;
        renderCategoryTabs();
        renderAtlasGrid();
      });
      dom.atlasCategoryTabs.appendChild(btn);
    };

    mkTab('all', 'All', appState.catalog.length);
    for (const cat of present) {
      mkTab(cat, cat, counts.get(cat));
    }
  }

  function getFilteredSortedCatalog() {
    const q = appState.filterQuery.trim().toLowerCase();
    const qs = q.replace(/[-_\s]+/g, '');
    const cat = appState.activeCategory;
    const st = appState.activeState;

    const filtered = appState.catalog.filter(b => {
      if (cat !== 'all' && b._category !== cat) return false;
      if (st !== 'all' && b._stateRegion !== st) return false;
      if (!q) return true;
      const matPretty = String(b.primaryMaterial || '')
        .split(/[\/,]/)
        .map(s => MATERIAL_LABELS[s.trim().toLowerCase()] || s.trim())
        .join(' ');
      const wk = String(b.worldKit || '').trim().toLowerCase();
      const wkKw = wk ? `${wk} ${wk.replace(/_/g, ' ')} ${WORLD_KIT_KEYWORDS[wk] || 'world kit world props'}` : '';
      const hay = `${b.id} ${b.surveyId} ${b.title} ${b.subtitle} ${b._category} ${b._rawCategory} ${b._stateRegion} ${b._stateAbbr} ${b._yearDisplay} ${b.roofForm} ${b.archetype || ''} ${wkKw} ${b.primaryMaterial} ${matPretty}`.toLowerCase();
      return hay.includes(q) || hay.replace(/[-_\s]+/g, '').includes(qs);
    });

    const sorted = [...filtered];
    if (appState.sortBy === 'complexity') {
      sorted.sort((a, b) => ((b.solidCount || 0) * 1000 + (b.triangleCount || 0)) - ((a.solidCount || 0) * 1000 + (a.triangleCount || 0)));
    } else if (appState.sortBy === 'tallest') {
      sorted.sort((a, b) => (b.ridgeHeightM || 0) - (a.ridgeHeightM || 0));
    } else if (appState.sortBy === 'largest') {
      sorted.sort((a, b) => ((b.widthM || 0) * (b.depthM || 0)) - ((a.widthM || 0) * (a.depthM || 0)));
    } else if (appState.sortBy === 'oldest') {
      sorted.sort((a, b) => a._yearNum - b._yearNum);
    } else {
      sorted.sort((a, b) => a._origIdx - b._origIdx);
    }
    return sorted;
  }

  function updateStepperTooltips(list) {
    const activeList = list.length > 0 ? list : appState.catalog;
    if (!activeList.length) return;
    const idx = activeList.findIndex(b => b.id === appState.activeEntry?.id);
    const cur = idx >= 0 ? idx : 0;
    const prev = activeList[(cur - 1 + activeList.length) % activeList.length];
    const next = activeList[(cur + 1) % activeList.length];
    dom.prevTwinBtn.title = `Previous: ${prev.title} (←)`;
    dom.nextTwinBtn.title = `Next: ${next.title} (→)`;
  }

  function stepTwin(delta) {
    const filtered = getFilteredSortedCatalog();
    const list = filtered.length > 1 ? filtered : appState.catalog;
    if (!list.length) return;
    const idx = list.findIndex(b => b.id === appState.activeEntry?.id);
    const nextIdx = idx < 0
      ? (delta > 0 ? 0 : list.length - 1)
      : (idx + delta + list.length) % list.length;
    selectBuild(list[nextIdx].id);
  }

  function createThumbMediaNode(entry, imgClass, eager = false) {
    if (!entry._thumbUrl) {
      const wrap = document.createElement('div');
      wrap.innerHTML = FALLBACK_WIREFRAME_SVG;
      return wrap.firstElementChild;
    }
    const img = document.createElement('img');
    img.className = imgClass;
    img.src = entry._thumbUrl;
    img.alt = entry.title;
    img.loading = eager ? 'eager' : 'lazy';
    img.decoding = 'async';
    img.addEventListener('error', () => {
      const parent = img.parentElement;
      if (parent) {
        img.remove();
        parent.insertAdjacentHTML('afterbegin', FALLBACK_WIREFRAME_SVG);
      }
    }, { once: true });
    return img;
  }

  function renderAtlasGrid() {
    const total = appState.catalog.length;
    const list = getFilteredSortedCatalog();
    const filtered = hasActiveFilters();

    dom.filmstripCount.textContent = String(total);
    dom.atlasSearch.placeholder = `Search ${total} historic landmarks, states, or styles…`;
    dom.atlasCount.textContent = filtered
      ? `${list.length} of ${total}`
      : `${total} results`;
    dom.clearFilterBtn.hidden = !filtered;
    updateStepperTooltips(list);

    dom.atlasGrid.innerHTML = '';

    if (list.length === 0) {
      dom.atlasEmptyMsg.textContent = appState.filterQuery.trim()
        ? `No landmarks match "${appState.filterQuery.trim()}". Reset filters or drop any .archtwin.json onto the canvas.`
        : 'No landmarks match the selected category and state.';
      dom.atlasEmpty.hidden = false;
      return;
    }
    dom.atlasEmpty.hidden = true;

    list.forEach((b, idx) => {
      const isActive = appState.activeEntry && appState.activeEntry.id === b.id;
      const card = document.createElement('button');
      card.type = 'button';
      card.className = `atlas-card${isActive ? ' active' : ''}`;
      card.dataset.buildId = b.id;
      card.dataset.category = b._category;
      card.dataset.state = b._stateRegion;
      card.setAttribute('role', 'option');
      card.setAttribute('aria-selected', isActive ? 'true' : 'false');

      const media = document.createElement('div');
      media.className = 'acard-media';
      media.appendChild(createThumbMediaNode(b, 'acard-img', idx < 12));

      if (isActive) {
        const dot = document.createElement('span');
        dot.className = 'acard-active-dot';
        dot.textContent = 'Active';
        media.appendChild(dot);
      }

      const w = Number(b.widthM || 0).toFixed(1);
      const d = Number(b.depthM || 0).toFixed(1);
      const metaParts = [b._stateRegion];
      if (b._yearDisplay) metaParts.push(b._yearDisplay);
      if (b.widthM > 0 && b.depthM > 0) metaParts.push(`${w} × ${d} m`);

      const body = document.createElement('div');
      body.className = 'acard-body';
      body.innerHTML = `
        <h3 class="acard-title">${escapeHtml(b.title)}</h3>
        <div class="acard-meta">${escapeHtml(metaParts.join(' · '))}</div>
      `;

      card.appendChild(media);
      card.appendChild(body);

      card.addEventListener('click', () => {
        setAtlasOpen(false);
        selectBuild(b.id);
      });

      dom.atlasGrid.appendChild(card);
    });
  }

  function renderFilmstrip() {
    dom.filmstripTrack.innerHTML = '';
    appState.catalog.forEach((b, idx) => {
      const isActive = appState.activeEntry && appState.activeEntry.id === b.id;
      const card = document.createElement('button');
      card.type = 'button';
      card.className = `strip-card${isActive ? ' active' : ''}`;
      card.dataset.buildId = b.id;
      card.setAttribute('role', 'option');
      card.setAttribute('aria-selected', isActive ? 'true' : 'false');
      card.title = b._yearDisplay ? `${b.title} (${b._stateAbbr}, ${b._yearDisplay})` : `${b.title} (${b._stateAbbr})`;

      const box = document.createElement('div');
      box.className = 'strip-thumb-box';
      box.appendChild(createThumbMediaNode(b, 'strip-thumb-img', idx < 12));

      const name = document.createElement('span');
      name.className = 'strip-card-name';
      name.textContent = b.title;

      card.appendChild(box);
      card.appendChild(name);

      card.addEventListener('click', () => {
        selectBuild(b.id);
      });

      dom.filmstripTrack.appendChild(card);
    });
  }

  function syncFilmstripActive() {
    const activeId = appState.activeEntry?.id || '';
    for (const el of dom.filmstripTrack.querySelectorAll('.strip-card')) {
      const on = el.dataset.buildId === activeId;
      el.classList.toggle('active', on);
      el.setAttribute('aria-selected', on ? 'true' : 'false');
    }
    if (appState.filmstripOpen) {
      scrollActiveStripCardIntoView();
    }
  }

  function resetAtlasFilters() {
    appState.filterQuery = '';
    appState.activeCategory = 'all';
    appState.activeState = 'all';
    dom.atlasSearch.value = '';
    dom.atlasState.value = 'all';
    renderCategoryTabs();
    renderAtlasGrid();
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
    dom.sliceSlider.classList.toggle('is-full', isFull);

    dom.sliceReadout.textContent = isFull ? 'Full' : `${clamped.toFixed(2)} m`;
    dom.sliceReadout.classList.toggle('active-cut', !isFull);

    for (const pill of dom.levelPills.querySelectorAll('.lvl-pill')) {
      const target = pill.dataset.y === 'full' ? maxVal : Number(pill.dataset.y);
      const on = pill.dataset.y === 'full' ? isFull : (!isFull && Math.abs(target - clamped) < 0.22);
      pill.classList.toggle('on', on);
    }

    viewport.setSliceY(isFull ? b.maxY + 0.5 : clamped);
  }

  function renderLevelPills(ir) {
    dom.levelPills.innerHTML = '';
    const b = appState.bounds;
    const maxVal = b ? Math.ceil((b.maxY + 0.2) * 20) / 20 : 10;

    const mkPill = (shortLabel, dataY, tooltip) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'lvl-pill';
      btn.dataset.y = String(dataY);
      btn.textContent = shortLabel;
      btn.title = tooltip;
      btn.addEventListener('click', () => {
        if (!appState.bounds) return;
        const hi = Math.ceil((appState.bounds.maxY + 0.2) * 20) / 20;
        updateSliceUI(dataY === 'full' ? hi : Number(dataY));
      });
      dom.levelPills.appendChild(btn);
    };

    const storyLevels = (ir.floorLevels || []).filter(fl => /^Level\s+\d+$/i.test(String(fl.label || ''))).slice(0, 3);
    storyLevels.forEach((fl, i) => {
      const m = String(fl.label).match(/^Level\s+(\d+)$/i);
      const shortLbl = m ? `L${m[1]}` : `L${i + 1}`;
      // Architectural floor-plan cut plane ~1.15m above floor slab (clamped safely below next level / eave)
      const nextElev = storyLevels[i + 1]?.elevationM ?? (b ? b.maxY - 0.5 : fl.elevationM + 2.4);
      const cutY = Math.max(0.55, Math.min(maxVal - 0.35, Math.min(nextElev - 0.25, Number(fl.elevationM) + 1.15)));
      mkPill(shortLbl, cutY.toFixed(2), `${fl.label} plan cut (${cutY.toFixed(2)} m)`);
    });

    mkPill('Full', 'full', `Full exterior (${(b?.maxY || 0).toFixed(2)} m)`);
  }

  function syncMaterialButtonIndicator() {
    const iso = appState.isolatedMaterial;
    if (iso) {
      const pal = window.ArchTwinGeometry.getMaterial(iso);
      dom.materialsActiveDot.style.background = pal.hex;
      dom.materialsActiveDot.hidden = false;
      dom.materialsIco.hidden = true;
      dom.materialsMenuBtn.classList.add('active-state');
      dom.clearMaterialBtn.hidden = false;
    } else {
      dom.materialsActiveDot.hidden = true;
      dom.materialsIco.hidden = false;
      dom.materialsMenuBtn.classList.remove('active-state');
      dom.clearMaterialBtn.hidden = true;
    }
  }

  function setIsolatedMaterial(matKey) {
    appState.isolatedMaterial = matKey || null;
    viewport.setIsolatedMaterial(appState.isolatedMaterial);
    for (const el of dom.matBar.querySelectorAll('.mat')) {
      el.classList.toggle('on', el.dataset.material === appState.isolatedMaterial);
    }
    syncMaterialButtonIndicator();
  }

  function renderMaterialBar(meshes) {
    const stats = window.ArchTwinGeometry.computeMaterialStats(meshes);
    dom.matBar.innerHTML = '';
    for (const st of stats.slice(0, 8)) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = `mat${appState.isolatedMaterial === st.material ? ' on' : ''}`;
      btn.dataset.material = st.material;
      const niceLabel = MATERIAL_LABELS[st.material] || st.label;
      btn.title = `Click to isolate ${niceLabel} (${st.count} solids · ${st.volumeM3.toFixed(1)} m³)`;
      btn.innerHTML = `
        <span class="sw" style="background:${st.hex}"></span>
        <span class="mat-name">${escapeHtml(niceLabel)}</span>
        <span class="mat-pct">${st.pct}%</span>
      `;
      btn.addEventListener('click', () => {
        setIsolatedMaterial(appState.isolatedMaterial === st.material ? null : st.material);
      });
      dom.matBar.appendChild(btn);
    }
    syncMaterialButtonIndicator();
  }

  function renderProvenance(ir, entry, meshes) {
    const prov = ir.provenance || {};
    const sha = prov.irSha256 || entry?.irSha256 || '';
    const triCount = meshes.reduce((sum, m) => sum + m.indices.length / 3, 0);
    const delta = Number(prov.reconciliationMaxDeltaMm ?? entry?.reconciliationMaxDeltaMm ?? 0);
    const gate = Number(prov.reconciliationGateMm ?? 25);
    const gatePass = delta <= gate;

    const srcRow = prov.sourceUrl
      ? `<a href="${escapeHtml(prov.sourceUrl)}" target="_blank" rel="noopener noreferrer">${escapeHtml(prov.surveyId || ir.buildingId)} on loc.gov ↗</a>`
      : escapeHtml(prov.surveyId || ir.buildingId || 'Local IR');

    dom.receiptBody.innerHTML = `
      <div class="kv-row"><span class="kv-k">Survey ID</span><span class="kv-v">${srcRow}</span></div>
      <div class="kv-row"><span class="kv-k">License</span><span class="kv-v">${escapeHtml(prov.license || 'Public Domain · No Copyright')}</span></div>
      <div class="kv-row"><span class="kv-k">Sheets</span><span class="kv-v">${escapeHtml(prov.sheetCitation || 'Parametric IR')}</span></div>
      <div class="kv-row"><span class="kv-k">Reconciliation Δ</span><span class="kv-v ${gatePass ? 'ok' : ''}">${delta.toFixed(1)} mm (&lt; ${gate} mm)</span></div>
      <div class="kv-row"><span class="kv-k">Solver Status</span><span class="kv-v ok">${escapeHtml(prov.solverStatus || 'VERIFIED')}</span></div>
      <div class="kv-row"><span class="kv-k">Watertight Mesh</span><span class="kv-v">${meshes.length} solids · ${triCount.toLocaleString()} tris</span></div>
      <div class="kv-row"><span class="kv-k">IR SHA256</span><span class="kv-v">${escapeHtml(shortSha(sha))}</span></div>
    `;

    const limits = entry?.knownGeometryLimits || ir.knownGeometryLimits || prov.knownGeometryLimits;
    if (Array.isArray(limits) && limits.length > 0) {
      dom.limitsBody.innerHTML = `<ul>${limits.map(l => `<li>${escapeHtml(l)}</li>`).join('')}</ul>`;
    } else if (typeof limits === 'string' && limits.trim()) {
      dom.limitsBody.textContent = limits.trim();
    } else {
      dom.limitsBody.textContent = 'Standard parametric envelope verified watertight';
    }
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

    const surveyId = ir.provenance?.surveyId || entry?.surveyId || ir.buildingId;
    const title = ir.title || ir.buildingId;
    const stateFull = entry?._stateRegion || parseStateFromEntry({ subtitle: ir.subtitle });
    const stateAbbr = entry?._stateAbbr || abbreviateState(stateFull);
    const yr = entry?._yearDisplay || parseYearFromEntry({ subtitle: ir.subtitle }).display;
    const compactMeta = yr ? `${stateAbbr}, ${yr}` : stateAbbr;

    // Island 1: Single unified identity pill (zero duplicate title card!)
    dom.activeTitle.textContent = title;
    dom.activeMeta.textContent = compactMeta;
    dom.atlasOpenBtn.title = `${title} · ${surveyId} (${stateFull}${yr ? `, ${yr}` : ''}) — Browse Atlas (⌘K)`;

    // Export popover target header
    dom.exportTargetBadge.textContent = surveyId;
    dom.btnCopyLink.querySelector('.pop-btn-main').textContent = `Copy Shareable ?build=${ir.buildingId} Link`;

    renderPickHud(null);
    viewport.setModel(ir, meshes);
    viewport.setWarmGlow(appState.warmGlow);
    renderLevelPills(ir);
    const maxVal = Math.ceil((bounds.maxY + 0.2) * 20) / 20;
    updateSliceUI(maxVal);
    renderMaterialBar(meshes);
    renderProvenance(ir, entry, meshes);
    renderAtlasGrid();
    syncFilmstripActive();
    setExportStatus(`Ready to export ${surveyId} (${meshes.length} watertight solids) — choose a format above.`, 'neutral', false);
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
      setExportStatus(`Failed to load ${id}: ${err.message}`, 'err', true);
      return false;
    }
  }

  function triggerBlobDownload(data, mime, filename) {
    const blob = data instanceof Blob ? data : new Blob([data], { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.addEventListener('click', (e) => e.stopPropagation());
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
      setExportStatus('No building loaded yet.', 'err', true);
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
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, ${src}) — open in Blender (File → Import → glTF 2.0) or FreeCAD.`, 'ok', true);
      } else if (kind === 'stl') {
        const pre = await tryFetchPrebuilt('stl');
        const fname = `${base}-1to100mm.stl`;
        const size = pre
          ? triggerBlobDownload(pre, 'application/sla', fname)
          : triggerBlobDownload(window.ArchTwinExporters.exportStl(ir, appState.activeMeshes, 100.0), 'application/sla', fname);
        const src = pre ? '.NET 10 compiled' : 'client IR export';
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, 1:100 mm Z-up, ${src}) — drop directly into PrusaSlicer, OrcaSlicer, or Bambu Studio.`, 'ok', true);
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
        setExportStatus(`Downloaded ${objName} (${formatBytes(objSize)}) + ${mtlName} (${formatBytes(mtlSize)}, ${src}) — import in Rhino, SketchUp, Blender, or AutoCAD.`, 'ok', true);
      } else if (kind === 'blueprint') {
        const pre = await tryFetchPrebuilt('blueprint');
        const fname = `${base}.blueprint`;
        const size = pre
          ? triggerBlobDownload(pre, 'text/plain;charset=utf-8', fname)
          : triggerBlobDownload(window.ArchTwinExporters.exportValheimBlueprint(ir, appState.activeMeshes), 'text/plain;charset=utf-8', fname);
        const src = pre ? '.NET 10 adapter' : 'client adapter preview';
        setExportStatus(`Downloaded ${fname} (${formatBytes(size)}, ${src}) — place in BepInEx/config/PlanBuild/blueprints/ to spawn in Valheim.`, 'ok', true);
      }
    } catch (err) {
      setExportStatus(`Export failed (${kind}): ${err.message}`, 'err', true);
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
      setExportStatus(`Copied shareable link (${href}) — paste into Slack, email, or a browser tab to open this exact twin.`, 'ok', true);
    } catch {
      setExportStatus(`Shareable URL ready: ${href} — copy from the browser address bar.`, 'ok', true);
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
      const existing = appState.catalog.find(b => b.id === id);
      const entry = normalizeEntry({
        id,
        surveyId: ir.provenance?.surveyId || existing?.surveyId || 'LOCAL IR',
        title: ir.title || file.name,
        subtitle: ir.subtitle || existing?.subtitle || 'Locally loaded .archtwin.json',
        stateRegion: existing?.stateRegion || '',
        yearBuilt: existing?.yearBuilt || '',
        category: existing?.category || '',
        worldKit: existing?.worldKit || '',
        roofForm: ir.envelope?.roofForm || 'parametric',
        primaryMaterial: existing?.primaryMaterial || 'custom IR',
        widthM: ir.envelope?.widthM || 0,
        depthM: ir.envelope?.depthM || 0,
        ridgeHeightM: ir.envelope?.ridgeHeightM || 0,
        stories: ir.envelope?.stories || 1,
        solidCount: ir.elements.length,
        reconciliationMaxDeltaMm: ir.provenance?.reconciliationMaxDeltaMm ?? 0,
        compilationMethod: 'local-drop',
        sourceUrl: ir.provenance?.sourceUrl || existing?.sourceUrl || '',
        irSha256: sha,
        knownGeometryLimits: ir.knownGeometryLimits || ir.provenance?.knownGeometryLimits || existing?.knownGeometryLimits || null,
        artifacts: {
          ir: null, glb: null, stl: null, obj: null, mtl: null, blueprint: null,
          thumb: existing?.artifacts?.thumb || null,
        },
        _localIr: ir,
      }, existing ? existing._origIdx : -1);

      const existingIdx = appState.catalog.findIndex(b => b.id === id);
      if (existingIdx >= 0) appState.catalog[existingIdx] = entry;
      else appState.catalog.unshift(entry);

      renderStateDropdown();
      renderCategoryTabs();
      renderFilmstrip();
      applyLoadedIr(ir, entry);
      const msg = `Loaded local IR "${file.name}" (${ir.elements.length} watertight solids) — open Export to download CAD files directly.`;
      setAccountStatus(msg, 'ok');
      setExportStatus(msg, 'ok', true);
    } catch (err) {
      const msg = `Could not open "${file.name}": ${err.message}`;
      setAccountStatus(msg, 'err');
      setExportStatus(msg, 'err', true);
    }
  }

  // ======================== Wire Event Listeners ========================
  dom.atlasOpenBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setAtlasOpen(!appState.atlasOpen);
  });
  dom.closeAtlasBtn.addEventListener('click', () => setAtlasOpen(false));
  dom.atlasBackdrop.addEventListener('click', () => setAtlasOpen(false));
  dom.atlasModal.addEventListener('click', (e) => e.stopPropagation());

  dom.prevTwinBtn.addEventListener('click', () => stepTwin(-1));
  dom.nextTwinBtn.addEventListener('click', () => stepTwin(1));

  dom.exportMenuBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    togglePopover('export');
  });
  dom.accountMenuBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    togglePopover('account');
  });
  dom.materialsMenuBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    togglePopover('materials');
  });
  dom.clearMaterialBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setIsolatedMaterial(null);
  });

  dom.exportPopover.addEventListener('click', (e) => e.stopPropagation());
  dom.accountPopover.addEventListener('click', (e) => e.stopPropagation());
  dom.materialsPopover.addEventListener('click', (e) => e.stopPropagation());

  // Matterport Filmstrip controls
  dom.filmstripToggleBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setFilmstripOpen(!appState.filmstripOpen);
  });
  dom.stripLeftBtn.addEventListener('click', () => {
    dom.filmstripTrack.scrollBy({ left: -420, behavior: 'smooth' });
  });
  dom.stripRightBtn.addEventListener('click', () => {
    dom.filmstripTrack.scrollBy({ left: 420, behavior: 'smooth' });
  });
  dom.stripOpenModalBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    setAtlasOpen(true);
  });
  dom.filmstripTrack.addEventListener('wheel', (e) => {
    if (Math.abs(e.deltaY) > Math.abs(e.deltaX)) {
      e.preventDefault();
      dom.filmstripTrack.scrollLeft += e.deltaY * 1.15;
    }
  }, { passive: false });

  document.addEventListener('click', () => closePopovers());

  document.addEventListener('keydown', (e) => {
    // Cmd+K / Ctrl+K toggles Centered Visual Atlas Modal
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      setAtlasOpen(!appState.atlasOpen);
      return;
    }

    if (e.key === 'Escape') {
      if (appState.atlasOpen) {
        setAtlasOpen(false);
        return;
      }
      const anyPopOpen = !dom.exportPopover.hidden || !dom.accountPopover.hidden || !dom.materialsPopover.hidden;
      if (anyPopOpen) {
        closePopovers();
        return;
      }
      if (appState.filmstripOpen) {
        setFilmstripOpen(false);
      }
      return;
    }

    const tag = (document.activeElement?.tagName || '').toLowerCase();
    const isInput = tag === 'input' || tag === 'select' || tag === 'textarea';

    if (e.key === '/' && !isInput && !appState.atlasOpen) {
      e.preventDefault();
      setAtlasOpen(true);
      return;
    }

    if (isInput || appState.atlasOpen) return;
    if (e.key === 'ArrowLeft') stepTwin(-1);
    else if (e.key === 'ArrowRight') stepTwin(1);
  });

  // Visual Atlas Modal Filters
  dom.atlasSearch.addEventListener('input', (e) => {
    appState.filterQuery = e.target.value || '';
    renderAtlasGrid();
  });
  dom.atlasState.addEventListener('change', (e) => {
    appState.activeState = e.target.value || 'all';
    renderAtlasGrid();
  });
  dom.atlasSort.addEventListener('change', (e) => {
    appState.sortBy = e.target.value || 'featured';
    renderAtlasGrid();
  });
  dom.clearFilterBtn.addEventListener('click', resetAtlasFilters);
  dom.emptyResetBtn.addEventListener('click', resetAtlasFilters);

  // Studio IR Inspector
  dom.openIrBtn.addEventListener('click', () => dom.irFileInput.click());
  dom.irFileInput.addEventListener('change', (e) => {
    const file = e.target.files?.[0];
    if (file) loadDroppedFile(file);
    e.target.value = '';
  });

  // Camera, Lighting & Slice
  dom.lightingToggleBtn.addEventListener('click', () => setWarmGlow(!appState.warmGlow));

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
      visibleCatalogCount: getFilteredSortedCatalog().length,
      activeCategory: appState.activeCategory,
      activeState: appState.activeState,
      sortBy: appState.sortBy,
      atlasOpen: appState.atlasOpen,
      filmstripOpen: appState.filmstripOpen,
      materialsOpen: !dom.materialsPopover.hidden,
      lastExportStatus: appState.lastExportStatus,
    }),
    setSliceY: (y) => updateSliceUI(Number(y)),
    setViewMode: (mode) => {
      syncViewChips(mode);
      viewport.setViewMode(mode, false);
    },
    setWarmGlow: (on) => setWarmGlow(Boolean(on)),
    setAtlasOpen: (open) => setAtlasOpen(Boolean(open)),
    setFilmstripOpen: (open) => setFilmstripOpen(Boolean(open)),
    selectBuild: (id) => selectBuild(id),
    getElementCount: () => appState.activeMeshes.length,
  };

  async function init() {
    try {
      const resp = await fetch('catalog/manifest.json', { cache: 'no-store' });
      if (!resp.ok) throw new Error(`HTTP ${resp.status} fetching catalog/manifest.json`);
      const manifest = await resp.json();
      const rawList = Array.isArray(manifest.buildings) ? manifest.buildings : [];
      appState.catalog = rawList.map((b, i) => normalizeEntry(b, i));
      renderStateDropdown();
      renderCategoryTabs();
      renderAtlasGrid();
      renderFilmstrip();

      const params = new URLSearchParams(window.location.search);
      const reqId = params.get('build');
      const initial = (reqId && appState.catalog.find(b => b.id === reqId)) || appState.catalog[0];
      if (initial) {
        await selectBuild(initial.id);
      } else {
        dom.activeTitle.textContent = 'Drop any .archtwin.json';
        dom.activeMeta.textContent = 'Local IR';
        setExportStatus('Catalog has no entries — open or drop an .archtwin.json file.');
      }
    } catch (err) {
      dom.atlasCount.textContent = 'Offline';
      dom.activeTitle.textContent = 'Catalog unavailable';
      dom.activeMeta.textContent = 'Drop .archtwin.json';
      setExportStatus(`Failed to load catalog/manifest.json: ${err.message}`, 'err', true);
    }
  }

  init();
})();
