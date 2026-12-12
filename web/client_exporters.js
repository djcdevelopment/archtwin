// client_exporters.js — Zero-dependency client-side CAD & Valheim exporters for ArchTwinMassingIR.v1.
// Supports box, extruded_poly, frustum, cylinder, and dome primitives + all 17 canonical PBR materials.

window.ArchTwinExporters = (() => {
  const te = new TextEncoder();

  // Synchronized 1:1 with ArchTwin.Core.MaterialPalette
  const MATERIAL_PALETTE = {
    timber:            { r: 0.76, g: 0.59, b: 0.40, roughness: 0.78, metallic: 0.00, hex: '#C29666', label: 'Timber' },
    log:               { r: 0.55, g: 0.37, b: 0.23, roughness: 0.85, metallic: 0.00, hex: '#8C5E3B', label: 'Hewn Log' },
    stone:             { r: 0.58, g: 0.61, b: 0.65, roughness: 0.88, metallic: 0.00, hex: '#949CA6', label: 'Stone' },
    brick:             { r: 0.66, g: 0.33, b: 0.25, roughness: 0.86, metallic: 0.00, hex: '#A85440', label: 'Brick' },
    concrete:          { r: 0.67, g: 0.69, b: 0.71, roughness: 0.90, metallic: 0.00, hex: '#ABB0B5', label: 'Concrete' },
    shingle:           { r: 0.32, g: 0.42, b: 0.52, roughness: 0.82, metallic: 0.00, hex: '#526B85', label: 'Shingle' },
    slate:             { r: 0.24, g: 0.33, b: 0.44, roughness: 0.74, metallic: 0.05, hex: '#3D5470', label: 'Slate' },
    metal:             { r: 0.48, g: 0.56, b: 0.64, roughness: 0.45, metallic: 0.55, hex: '#7A8FA3', label: 'Metal' },
    glass:             { r: 0.55, g: 0.78, b: 0.88, roughness: 0.18, metallic: 0.10, hex: '#8CC7E0', label: 'Glazing' },
    hearth_masonry:    { r: 0.74, g: 0.43, b: 0.31, roughness: 0.88, metallic: 0.00, hex: '#BD6E4F', label: 'Hearth Masonry' },
    painted_clapboard: { r: 0.89, g: 0.87, b: 0.82, roughness: 0.72, metallic: 0.00, hex: '#E3DDD0', label: 'Painted Clapboard' },
    barn_red:          { r: 0.60, g: 0.22, b: 0.17, roughness: 0.84, metallic: 0.00, hex: '#99382B', label: 'Barn Red Timber' },
    limestone:         { r: 0.82, g: 0.79, b: 0.71, roughness: 0.82, metallic: 0.00, hex: '#D1C9B5', label: 'Carved Limestone' },
    copper_patina:     { r: 0.32, g: 0.60, b: 0.52, roughness: 0.52, metallic: 0.45, hex: '#529985', label: 'Copper Patina' },
    terracotta:        { r: 0.76, g: 0.38, b: 0.25, roughness: 0.80, metallic: 0.00, hex: '#C26140', label: 'Terracotta Tile' },
    wrought_iron:      { r: 0.22, g: 0.25, b: 0.29, roughness: 0.42, metallic: 0.72, hex: '#38404A', label: 'Wrought Iron' },
    warm_plaster:      { r: 0.91, g: 0.85, b: 0.73, roughness: 0.90, metallic: 0.00, hex: '#E8D9BA', label: 'Interior Plaster' },
  };

  function getMaterial(name) {
    const key = (name || 'timber').toLowerCase();
    return MATERIAL_PALETTE[key] || window.ArchTwinGeometry?.getMaterial?.(key) || MATERIAL_PALETTE.timber;
  }

  function signedVolume(verts, indices) {
    let vol6 = 0;
    for (let i = 0; i < indices.length; i += 3) {
      const a = verts[indices[i]], b = verts[indices[i + 1]], c = verts[indices[i + 2]];
      vol6 += a[0] * (b[1] * c[2] - b[2] * c[1])
            + a[1] * (b[2] * c[0] - b[0] * c[2])
            + a[2] * (b[0] * c[1] - b[1] * c[0]);
    }
    return vol6 / 6.0;
  }

  function ensureOutwardWinding(verts, indices) {
    if (signedVolume(verts, indices) < 0) {
      for (let i = 0; i < indices.length; i += 3) {
        const tmp = indices[i + 1];
        indices[i + 1] = indices[i + 2];
        indices[i + 2] = tmp;
      }
    }
  }

  // Standalone 1:1 parity with ArchTwin.Core.SolidMeshBuilder.BuildCylinder
  function triangulateCylinder(el) {
    const sides = Math.max(4, Math.min(32, Math.round(el.sides > 0 ? el.sides : 12)));
    const rb = Math.max(0.04, Number(el.radiusBottom || 0));
    const rt = Math.max(0.04, Number(el.radiusTop || 0));
    const h = Math.max(0.04, Number(el.height || 0));
    const c = el.center || [0, 0, 0];
    const cx = Number(c[0]), by = Number(c[1]), cz = Number(c[2]);
    const yaw = (Number(el.yawDeg || 0) * Math.PI) / 180.0;

    const verts = new Array(sides * 2 + 2);
    for (let i = 0; i < sides; i++) {
      const a = yaw + (2.0 * Math.PI * i) / sides;
      const ca = Math.cos(a), sa = Math.sin(a);
      verts[i] = [cx + rb * ca, by, cz + rb * sa];
      verts[sides + i] = [cx + rt * ca, by + h, cz + rt * sa];
    }
    const botC = sides * 2;
    const topC = sides * 2 + 1;
    verts[botC] = [cx, by, cz];
    verts[topC] = [cx, by + h, cz];

    const idx = [];
    for (let i = 0; i < sides; i++) {
      const j = (i + 1) % sides;
      idx.push(i, sides + i, sides + j);
      idx.push(i, sides + j, j);
      idx.push(botC, i, j);
      idx.push(topC, sides + j, sides + i);
    }
    ensureOutwardWinding(verts, idx);
    return { element: el, vertices: verts, indices: idx };
  }

  // Standalone 1:1 parity with ArchTwin.Core.SolidMeshBuilder.BuildDome
  function triangulateDome(el) {
    const sides = Math.max(6, Math.min(32, Math.round(el.sides > 0 ? el.sides : 16)));
    const rings = Math.max(3, Math.min(12, Math.round(el.rings > 0 ? el.rings : 6)));
    const r = Math.max(0.08, Number(el.radiusBottom || 0));
    const h = Math.max(0.08, Number(el.height || 0));
    const c = el.center || [0, 0, 0];
    const cx = Number(c[0]), by = Number(c[1]), cz = Number(c[2]);

    const verts = [];
    for (let ri = 0; ri < rings; ri++) {
      const phi = (Math.PI * 0.5 * ri) / rings;
      const rr = Math.max(0.03, r * Math.cos(phi));
      const yy = by + h * Math.sin(phi);
      for (let si = 0; si < sides; si++) {
        const a = (2.0 * Math.PI * si) / sides;
        verts.push([cx + rr * Math.cos(a), yy, cz + rr * Math.sin(a)]);
      }
    }
    const botC = verts.length;
    verts.push([cx, by, cz]);
    const apex = verts.length;
    verts.push([cx, by + h, cz]);

    const idx = [];
    for (let si = 0; si < sides; si++) {
      const sj = (si + 1) % sides;
      idx.push(botC, si, sj);
    }
    for (let ri = 0; ri < rings - 1; ri++) {
      const rowA = ri * sides;
      const rowB = (ri + 1) * sides;
      for (let si = 0; si < sides; si++) {
        const sj = (si + 1) % sides;
        idx.push(rowA + si, rowB + si, rowB + sj);
        idx.push(rowA + si, rowB + sj, rowA + sj);
      }
    }
    const topRow = (rings - 1) * sides;
    for (let si = 0; si < sides; si++) {
      const sj = (si + 1) % sides;
      idx.push(topRow + si, apex, topRow + sj);
    }
    ensureOutwardWinding(verts, idx);
    return { element: el, vertices: verts, indices: idx };
  }

  function faceNormal(a, b, c) {
    const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
    const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
    let nx = aby * acz - abz * acy;
    let ny = abz * acx - abx * acz;
    let nz = abx * acy - aby * acx;
    const l = Math.hypot(nx, ny, nz) || 1;
    return [nx / l, ny / l, nz / l];
  }

  function ensureMeshes(ir, meshes) {
    if (meshes && meshes.length) return meshes;
    if (window.ArchTwinGeometry?.triangulateAll) {
      return window.ArchTwinGeometry.triangulateAll(ir);
    }
    const els = Array.isArray(ir?.elements) ? ir.elements : [];
    return els.map(el => {
      const k = (el.primitiveKind || 'box').toLowerCase();
      if (k === 'cylinder') return triangulateCylinder(el);
      if (k === 'dome') return triangulateDome(el);
      throw new Error(`ArchTwinGeometry required for primitiveKind '${el.primitiveKind}'.`);
    });
  }

  // =========================================================================
  // 1. Binary glTF 2.0 (.glb) — Right-handed Y-up meters, PBR materials, named CAD groups
  // =========================================================================
  function exportGlb(ir, meshesIn) {
    const meshes = ensureMeshes(ir, meshesIn);

    const groups = new Map();
    const matList = [];
    const matIndexMap = new Map();

    const getMatIdx = (matName, role) => {
      const k = (matName || 'timber').toLowerCase();
      const isEmissive = (role || '').toLowerCase() === 'interior_light';
      const cacheKey = isEmissive ? `${k}__emissive` : k;
      if (matIndexMap.has(cacheKey)) return matIndexMap.get(cacheKey);
      const p = getMaterial(k);
      const idx = matList.length;
      const matDef = {
        name: isEmissive ? `${p.label} (Warm Light)` : p.label,
        pbrMetallicRoughness: {
          baseColorFactor: [p.r, p.g, p.b, k === 'glass' ? 0.45 : 1.0],
          roughnessFactor: p.roughness,
          metallicFactor: p.metallic,
        },
      };
      if (k === 'glass') matDef.alphaMode = 'BLEND';
      if (isEmissive) matDef.emissiveFactor = [0.95, 0.72, 0.35];
      matList.push(matDef);
      matIndexMap.set(cacheKey, idx);
      return idx;
    };

    for (const m of meshes) {
      const role = m.element.role || 'solid';
      const mat = (m.element.material || 'timber').toLowerCase();
      const gKey = `${role}__${mat}`;
      if (!groups.has(gKey)) groups.set(gKey, { name: `${role}_${mat}`, matIdx: getMatIdx(mat, role), items: [] });
      groups.get(gKey).items.push(m);
    }

    const binChunks = [];
    let binByteLength = 0;
    const bufferViews = [];
    const accessors = [];
    const gltfMeshes = [];
    const nodes = [];
    const childNodeIndices = [];

    const appendBin = (typedArray, target) => {
      const bytes = new Uint8Array(typedArray.buffer, typedArray.byteOffset, typedArray.byteLength);
      const pad = (4 - (binByteLength % 4)) % 4;
      if (pad > 0) {
        binChunks.push(new Uint8Array(pad));
        binByteLength += pad;
      }
      const byteOffset = binByteLength;
      binChunks.push(bytes);
      binByteLength += bytes.byteLength;
      const bvIdx = bufferViews.length;
      const bv = { buffer: 0, byteOffset, byteLength: bytes.byteLength };
      if (target) bv.target = target;
      bufferViews.push(bv);
      return bvIdx;
    };

    for (const grp of groups.values()) {
      const posArr = [];
      const normArr = [];
      const idxArr = [];
      let minX = Infinity, minY = Infinity, minZ = Infinity;
      let maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
      let vCount = 0;

      for (const m of grp.items) {
        const verts = m.vertices, idx = m.indices;
        for (let i = 0; i < idx.length; i += 3) {
          const a = verts[idx[i]], b = verts[idx[i + 1]], c = verts[idx[i + 2]];
          const n = faceNormal(a, b, c);
          for (const p of [a, b, c]) {
            posArr.push(p[0], p[1], p[2]);
            normArr.push(n[0], n[1], n[2]);
            if (p[0] < minX) minX = p[0]; if (p[0] > maxX) maxX = p[0];
            if (p[1] < minY) minY = p[1]; if (p[1] > maxY) maxY = p[1];
            if (p[2] < minZ) minZ = p[2]; if (p[2] > maxZ) maxZ = p[2];
            idxArr.push(vCount++);
          }
        }
      }
      if (vCount === 0) continue;

      const bvPos = appendBin(new Float32Array(posArr), 34962);
      const bvNorm = appendBin(new Float32Array(normArr), 34962);
      const bvIdx = appendBin(new Uint32Array(idxArr), 34963);

      const accPos = accessors.length;
      accessors.push({
        bufferView: bvPos, componentType: 5126, count: vCount, type: 'VEC3',
        min: [minX, minY, minZ], max: [maxX, maxY, maxZ],
      });
      const accNorm = accessors.length;
      accessors.push({ bufferView: bvNorm, componentType: 5126, count: vCount, type: 'VEC3' });
      const accIdx = accessors.length;
      accessors.push({ bufferView: bvIdx, componentType: 5125, count: idxArr.length, type: 'SCALAR' });

      const meshIdx = gltfMeshes.length;
      gltfMeshes.push({
        name: grp.name,
        primitives: [{
          attributes: { POSITION: accPos, NORMAL: accNorm },
          indices: accIdx,
          material: grp.matIdx,
        }],
      });
      const nodeIdx = nodes.length + 1;
      childNodeIndices.push(nodeIdx);
      nodes.push({ name: grp.name, mesh: meshIdx });
    }

    const rootNode = {
      name: ir.buildingId || 'archtwin_model',
      children: childNodeIndices,
      extras: {
        schema: ir.schema || 'ArchTwinMassingIR.v1',
        surveyId: ir.provenance?.surveyId || '',
        title: ir.title || '',
        sourceUrl: ir.provenance?.sourceUrl || '',
        license: ir.provenance?.license || '',
        irSha256: ir.provenance?.irSha256 || '',
      },
    };
    const allNodes = [rootNode, ...nodes];

    const binPad = (4 - (binByteLength % 4)) % 4;
    if (binPad > 0) {
      binChunks.push(new Uint8Array(binPad));
      binByteLength += binPad;
    }

    const gltf = {
      asset: { version: '2.0', generator: 'ArchTwin Web Client Exporter (ArchTwinMassingIR.v1)' },
      scene: 0,
      scenes: [{ name: ir.title || ir.buildingId || 'ArchTwin', nodes: [0] }],
      nodes: allNodes,
      meshes: gltfMeshes,
      materials: matList,
      buffers: [{ byteLength: binByteLength }],
      bufferViews,
      accessors,
    };

    const jsonRaw = te.encode(JSON.stringify(gltf));
    const jsonPad = (4 - (jsonRaw.byteLength % 4)) % 4;
    const jsonChunkLen = jsonRaw.byteLength + jsonPad;
    const totalLength = 12 + 8 + jsonChunkLen + 8 + binByteLength;

    const out = new Uint8Array(totalLength);
    const dv = new DataView(out.buffer);
    dv.setUint32(0, 0x46546C67, true);
    dv.setUint32(4, 2, true);
    dv.setUint32(8, totalLength, true);

    dv.setUint32(12, jsonChunkLen, true);
    dv.setUint32(16, 0x4E4F534A, true);
    out.set(jsonRaw, 20);
    for (let i = 0; i < jsonPad; i++) out[20 + jsonRaw.byteLength + i] = 0x20;

    const binHeaderOff = 20 + jsonChunkLen;
    dv.setUint32(binHeaderOff, binByteLength, true);
    dv.setUint32(binHeaderOff + 4, 0x004E4942, true);
    let cur = binHeaderOff + 8;
    for (const c of binChunks) {
      out.set(c, cur);
      cur += c.byteLength;
    }
    return out;
  }

  // =========================================================================
  // 2. Binary STL (.stl) — 1:100 scale in mm, Z-up, resting on Z=0 build plate
  // =========================================================================
  function exportStl(ir, meshesIn, scaleDivisor = 100.0) {
    const meshes = ensureMeshes(ir, meshesIn);
    let minY = Infinity;
    let triCount = 0;
    for (const m of meshes) {
      triCount += m.indices.length / 3;
      for (const v of m.vertices) {
        if (v[1] < minY) minY = v[1];
      }
    }
    if (!Number.isFinite(minY)) minY = 0;
    const scale = 1000.0 / scaleDivisor;

    const buf = new ArrayBuffer(84 + 50 * triCount);
    const bytes = new Uint8Array(buf);
    const dv = new DataView(buf);

    const headerStr = `ArchTwin STL 1:${scaleDivisor}mm Z-up | ${ir.provenance?.surveyId || ir.buildingId || 'HABS'}`;
    const hdr = te.encode(headerStr.slice(0, 79));
    bytes.set(hdr, 0);
    dv.setUint32(80, triCount, true);

    const tf = (p) => [p[0] * scale, -p[2] * scale, (p[1] - minY) * scale];
    let off = 84;
    for (const m of meshes) {
      const verts = m.vertices, idx = m.indices;
      for (let i = 0; i < idx.length; i += 3) {
        const a = tf(verts[idx[i]]);
        const b = tf(verts[idx[i + 1]]);
        const c = tf(verts[idx[i + 2]]);
        const n = faceNormal(a, b, c);
        dv.setFloat32(off, n[0], true); dv.setFloat32(off + 4, n[1], true); dv.setFloat32(off + 8, n[2], true);
        dv.setFloat32(off + 12, a[0], true); dv.setFloat32(off + 16, a[1], true); dv.setFloat32(off + 20, a[2], true);
        dv.setFloat32(off + 24, b[0], true); dv.setFloat32(off + 28, b[1], true); dv.setFloat32(off + 32, b[2], true);
        dv.setFloat32(off + 36, c[0], true); dv.setFloat32(off + 40, c[1], true); dv.setFloat32(off + 44, c[2], true);
        dv.setUint16(off + 48, 0, true);
        off += 50;
      }
    }
    return bytes;
  }

  // =========================================================================
  // 3. Wavefront OBJ + MTL — Right-handed Y-up meters with 17-material library
  // =========================================================================
  function exportObjMtl(ir, meshesIn, mtlFileName = 'model.mtl') {
    const meshes = ensureMeshes(ir, meshesIn);
    const objLines = [
      `# ArchTwin Wavefront OBJ (${ir.schema || 'ArchTwinMassingIR.v1'})`,
      `# Building: ${ir.provenance?.surveyId || ir.buildingId || ''} - ${ir.title || ''}`,
      `# Source: ${ir.provenance?.sourceUrl || ''}`,
      `# Units: meters (right-handed Y-up: +X East, +Y Up, +Z South)`,
      `# IR SHA256: ${ir.provenance?.irSha256 || ''}`,
      `mtllib ${mtlFileName}`,
      '',
    ];

    const usedMats = new Set();
    let vOffset = 1;
    let nOffset = 1;

    for (const m of meshes) {
      const el = m.element;
      const mat = (el.material || 'timber').toLowerCase();
      usedMats.add(mat);
      objLines.push(`o ${el.id || 'solid'}`);
      objLines.push(`g ${el.role || 'massing'}`);
      objLines.push(`usemtl ${mat}`);

      for (const v of m.vertices) {
        objLines.push(`v ${v[0].toFixed(5)} ${v[1].toFixed(5)} ${v[2].toFixed(5)}`);
      }
      const idx = m.indices;
      for (let i = 0; i < idx.length; i += 3) {
        const a = m.vertices[idx[i]], b = m.vertices[idx[i + 1]], c = m.vertices[idx[i + 2]];
        const n = faceNormal(a, b, c);
        objLines.push(`vn ${n[0].toFixed(5)} ${n[1].toFixed(5)} ${n[2].toFixed(5)}`);
        const i0 = vOffset + idx[i], i1 = vOffset + idx[i + 1], i2 = vOffset + idx[i + 2];
        objLines.push(`f ${i0}//${nOffset} ${i1}//${nOffset} ${i2}//${nOffset}`);
        nOffset++;
      }
      vOffset += m.vertices.length;
      objLines.push('');
    }

    const mtlLines = [
      `# ArchTwin Material Library (${ir.buildingId || ''})`,
      '',
    ];
    for (const mat of usedMats) {
      const p = getMaterial(mat);
      const spec = (1.0 - p.roughness) * 0.4;
      mtlLines.push(`newmtl ${mat}`);
      mtlLines.push(`Ka ${(p.r * 0.25).toFixed(4)} ${(p.g * 0.25).toFixed(4)} ${(p.b * 0.25).toFixed(4)}`);
      mtlLines.push(`Kd ${p.r.toFixed(4)} ${p.g.toFixed(4)} ${p.b.toFixed(4)}`);
      mtlLines.push(`Ks ${spec.toFixed(4)} ${spec.toFixed(4)} ${spec.toFixed(4)}`);
      mtlLines.push(`Ns ${Math.round((1.0 - p.roughness) * 120 + 8)}`);
      mtlLines.push(`d ${mat === 'glass' ? '0.4500' : '1.0000'}`);
      mtlLines.push('illum 2');
      mtlLines.push('');
    }

    return { objText: objLines.join('\n'), mtlText: mtlLines.join('\n') };
  }

  // =========================================================================
  // 4. Optional Valheim PlanBuild (.blueprint) downstream adapter preview
  // =========================================================================
  function pickValheimPrefab(el) {
    const role = (el.role || '').toLowerCase();
    const mat = (el.material || '').toLowerCase();
    const isMasonry = mat === 'stone' || mat === 'concrete' || mat === 'brick' || mat === 'limestone';
    if (role === 'foundation' || role === 'porch_deck') return 'stone_floor_2x2';
    if (role === 'floor_slab') return isMasonry ? 'stone_floor_2x2' : 'wood_floor';
    if (role === 'stair') return 'wood_stair';
    if (role === 'hearth') return 'hearth';
    if (role === 'interior_light' || role === 'lantern') return 'piece_brazierceiling01';
    if (role === 'chimney') return 'stone_wall_2x1';
    if (role === 'arch') return 'stone_arch';
    if (role === 'balustrade') return mat === 'wrought_iron' ? 'iron_grate' : 'wood_fence';
    if (role === 'bridge_truss') return mat === 'wrought_iron' || mat === 'metal' ? 'wood_beam_iron' : 'wood_beam';
    if (role === 'column') return isMasonry ? 'stone_pillar' : 'wood_pole2';
    if (role === 'beam') return mat === 'wrought_iron' || mat === 'metal' ? 'wood_beam_iron' : 'wood_beam';
    if (role === 'tower') return isMasonry ? 'stone_wall_4x2' : 'wood_wall';
    if (role === 'dome' || role === 'cupola' || role === 'roof_slope' || role === 'wing_roof' || role === 'portico_roof') {
      return (mat === 'slate' || mat === 'metal' || mat === 'copper_patina' || mat === 'terracotta') ? 'darkwood_roof_45' : 'wood_roof_45';
    }
    if (role === 'opening_frame' || role === 'window_mullion' || mat === 'glass') return 'crystal_wall_1x1';
    if (isMasonry) return 'stone_wall_4x2';
    if (mat === 'log') return 'wood_wall_log_4x0.5';
    return 'wood_wall';
  }

  function exportValheimBlueprint(ir, meshesIn) {
    const meshes = ensureMeshes(ir, meshesIn);
    const safeName = (ir.buildingId || 'archtwin_build').replace(/[^a-zA-Z0-9_-]/g, '_');
    const lines = [
      `#Name:${safeName}`,
      `#Creator:ArchTwin.Adapters.Valheim (Client Preview)`,
      `#Description:${ir.provenance?.surveyId || safeName} · ${ir.title || ''} · Derived from game-agnostic ArchTwinMassingIR.v1 (${(ir.provenance?.irSha256 || '').slice(0, 12)})`,
      `#Category:ArchTwin`,
      `#Pieces`,
    ];

    const fmt = (n) => Number(n).toFixed(3).replace(/\.?0+$/, '') || '0';
    for (const m of meshes) {
      const el = m.element;
      let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity, minZ = Infinity, maxZ = -Infinity;
      for (const v of m.vertices) {
        if (v[0] < minX) minX = v[0]; if (v[0] > maxX) maxX = v[0];
        if (v[1] < minY) minY = v[1]; if (v[1] > maxY) maxY = v[1];
        if (v[2] < minZ) minZ = v[2]; if (v[2] > maxZ) maxZ = v[2];
      }
      const prefab = pickValheimPrefab(el);
      const sx = maxX - minX, sy = maxY - minY, sz = maxZ - minZ;
      const stepX = prefab.includes('4x2') ? 4 : 2;
      const stepY = prefab.includes('floor') || prefab === 'hearth' ? Math.max(2, sy + 1) : 2;
      const stepZ = prefab.includes('wall') && sz < 0.8 ? Math.max(2, sz + 1) : 2;
      const nx = Math.max(1, Math.round(sx / stepX));
      const ny = Math.max(1, Math.round(sy / stepY));
      const nz = Math.max(1, Math.round(sz / stepZ));
      const rot90 = prefab.includes('wall') && sz > sx * 1.4;
      const qy = rot90 ? 0.7071 : 0;
      const qw = rot90 ? 0.7071 : 1;

      for (let ix = 0; ix < nx; ix++) {
        for (let iy = 0; iy < ny; iy++) {
          for (let iz = 0; iz < nz; iz++) {
            const px = minX + ((ix + 0.5) / nx) * sx;
            const py = minY + ((iy + 0.5) / ny) * sy;
            const pz = -(minZ + ((iz + 0.5) / nz) * sz);
            lines.push(`${prefab};Building;${fmt(px)};${fmt(py)};${fmt(pz)};0;${fmt(qy)};0;${fmt(qw)};`);
          }
        }
      }
    }
    return lines.join('\n') + '\n';
  }

  // =========================================================================
  // 5. Pure Zero-Dependency PKZIP Store (method = 0) Archive Builder
  // =========================================================================
  const CRC32_TABLE = (() => {
    const t = new Uint32Array(256);
    for (let i = 0; i < 256; i++) {
      let c = i;
      for (let k = 0; k < 8; k++) {
        c = (c & 1) ? (0xEDB88320 ^ (c >>> 1)) : (c >>> 1);
      }
      t[i] = c >>> 0;
    }
    return t;
  })();

  function crc32(bytes) {
    let c = 0xFFFFFFFF;
    for (let i = 0; i < bytes.length; i++) {
      c = CRC32_TABLE[(c ^ bytes[i]) & 0xFF] ^ (c >>> 8);
    }
    return (c ^ 0xFFFFFFFF) >>> 0;
  }

  function toUint8Array(data) {
    if (typeof data === 'string') return te.encode(data);
    if (data instanceof Uint8Array) return data;
    if (ArrayBuffer.isView(data)) return new Uint8Array(data.buffer, data.byteOffset, data.byteLength);
    if (data instanceof ArrayBuffer) return new Uint8Array(data);
    return new Uint8Array(0);
  }

  function buildZip(files) {
    const list = Array.isArray(files) ? files : [];
    const now = new Date();
    const dosTime = ((now.getHours() & 0x1F) << 11)
      | ((now.getMinutes() & 0x3F) << 5)
      | ((now.getSeconds() >> 1) & 0x1F);
    const dosDate = (((Math.max(1980, now.getFullYear()) - 1980) & 0x7F) << 9)
      | (((now.getMonth() + 1) & 0x0F) << 5)
      | (now.getDate() & 0x1F);

    const prepared = [];
    let localTotal = 0;
    let cdTotal = 0;

    for (const f of list) {
      const cleanName = String(f?.name || 'file.bin').replace(/\\/g, '/').replace(/^\/+/, '');
      const nameBytes = te.encode(cleanName);
      const dataBytes = toUint8Array(f?.data);
      const crc = crc32(dataBytes);
      const localOffset = localTotal;
      localTotal += 30 + nameBytes.length + dataBytes.length;
      cdTotal += 46 + nameBytes.length;
      prepared.push({ nameBytes, dataBytes, crc, localOffset });
    }

    const totalSize = localTotal + cdTotal + 22;
    const out = new Uint8Array(totalSize);
    const dv = new DataView(out.buffer);
    let pos = 0;

    // Local File Headers + File Data (method = 0 Store, UTF-8 flag = 0x0800)
    for (const item of prepared) {
      const nLen = item.nameBytes.length;
      const dLen = item.dataBytes.length;
      dv.setUint32(pos, 0x04034b50, true);
      dv.setUint16(pos + 4, 20, true);
      dv.setUint16(pos + 6, 0x0800, true);
      dv.setUint16(pos + 8, 0, true);
      dv.setUint16(pos + 10, dosTime, true);
      dv.setUint16(pos + 12, dosDate, true);
      dv.setUint32(pos + 14, item.crc, true);
      dv.setUint32(pos + 18, dLen, true);
      dv.setUint32(pos + 22, dLen, true);
      dv.setUint16(pos + 26, nLen, true);
      dv.setUint16(pos + 28, 0, true);
      pos += 30;
      out.set(item.nameBytes, pos);
      pos += nLen;
      out.set(item.dataBytes, pos);
      pos += dLen;
    }

    // Central Directory File Headers
    const cdOffset = pos;
    for (const item of prepared) {
      const nLen = item.nameBytes.length;
      const dLen = item.dataBytes.length;
      dv.setUint32(pos, 0x02014b50, true);
      dv.setUint16(pos + 4, 20, true);
      dv.setUint16(pos + 6, 20, true);
      dv.setUint16(pos + 8, 0x0800, true);
      dv.setUint16(pos + 10, 0, true);
      dv.setUint16(pos + 12, dosTime, true);
      dv.setUint16(pos + 14, dosDate, true);
      dv.setUint32(pos + 16, item.crc, true);
      dv.setUint32(pos + 20, dLen, true);
      dv.setUint32(pos + 24, dLen, true);
      dv.setUint16(pos + 28, nLen, true);
      dv.setUint16(pos + 30, 0, true);
      dv.setUint16(pos + 32, 0, true);
      dv.setUint16(pos + 34, 0, true);
      dv.setUint16(pos + 36, 0, true);
      dv.setUint32(pos + 38, 0, true);
      dv.setUint32(pos + 42, item.localOffset, true);
      pos += 46;
      out.set(item.nameBytes, pos);
      pos += nLen;
    }

    // End of Central Directory Record
    dv.setUint32(pos, 0x06054b50, true);
    dv.setUint16(pos + 4, 0, true);
    dv.setUint16(pos + 6, 0, true);
    dv.setUint16(pos + 8, prepared.length, true);
    dv.setUint16(pos + 10, prepared.length, true);
    dv.setUint32(pos + 12, cdTotal, true);
    dv.setUint32(pos + 16, cdOffset, true);
    dv.setUint16(pos + 20, 0, true);

    return out;
  }

  return {
    MATERIAL_PALETTE,
    triangulateCylinder,
    triangulateDome,
    exportGlb,
    exportStl,
    exportObjMtl,
    exportValheimBlueprint,
    buildZip,
  };
})();
