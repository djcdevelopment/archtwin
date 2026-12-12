// client_exporters.js — Zero-dependency client-side CAD & Valheim exporters for ArchTwinMassingIR.v1.
// Used when user drops a custom .archtwin.json or when pre-compiled .NET 10 artifacts are absent.

window.ArchTwinExporters = (() => {
  const te = new TextEncoder();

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
    return meshes && meshes.length ? meshes : window.ArchTwinGeometry.triangulateAll(ir);
  }

  // =========================================================================
  // 1. Binary glTF 2.0 (.glb) — Right-handed Y-up meters, PBR materials, named CAD groups
  // =========================================================================
  function exportGlb(ir, meshesIn) {
    const meshes = ensureMeshes(ir, meshesIn);
    const geom = window.ArchTwinGeometry;

    // Group elements by (role, material) for clean Blender/FreeCAD outliner hierarchy
    const groups = new Map();
    const matList = [];
    const matIndexMap = new Map();

    const getMatIdx = (matName) => {
      const k = (matName || 'timber').toLowerCase();
      if (matIndexMap.has(k)) return matIndexMap.get(k);
      const p = geom.getMaterial(k);
      const idx = matList.length;
      const matDef = {
        name: p.label,
        pbrMetallicRoughness: {
          baseColorFactor: [p.r, p.g, p.b, k === 'glass' ? 0.45 : 1.0],
          roughnessFactor: p.roughness,
          metallicFactor: p.metallic,
        },
      };
      if (k === 'glass') matDef.alphaMode = 'BLEND';
      matList.push(matDef);
      matIndexMap.set(k, idx);
      return idx;
    };

    for (const m of meshes) {
      const role = m.element.role || 'solid';
      const mat = (m.element.material || 'timber').toLowerCase();
      const gKey = `${role}__${mat}`;
      if (!groups.has(gKey)) groups.set(gKey, { name: `${role}_${mat}`, matIdx: getMatIdx(mat), items: [] });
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
      const nodeIdx = nodes.length + 1; // +1 because root node is index 0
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
    // 12-byte GLB header
    dv.setUint32(0, 0x46546C67, true); // 'glTF'
    dv.setUint32(4, 2, true);          // version 2
    dv.setUint32(8, totalLength, true);

    // JSON chunk
    dv.setUint32(12, jsonChunkLen, true);
    dv.setUint32(16, 0x4E4F534A, true); // 'JSON'
    out.set(jsonRaw, 20);
    for (let i = 0; i < jsonPad; i++) out[20 + jsonRaw.byteLength + i] = 0x20;

    // BIN chunk
    const binHeaderOff = 20 + jsonChunkLen;
    dv.setUint32(binHeaderOff, binByteLength, true);
    dv.setUint32(binHeaderOff + 4, 0x004E4942, true); // 'BIN\0'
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
    const bounds = window.ArchTwinGeometry.computeBounds(meshes);
    const scale = 1000.0 / scaleDivisor; // 10 mm per meter at 1:100
    const minY = bounds.minY;

    let triCount = 0;
    for (const m of meshes) triCount += m.indices.length / 3;

    const buf = new ArrayBuffer(84 + 50 * triCount);
    const bytes = new Uint8Array(buf);
    const dv = new DataView(buf);

    const headerStr = `ArchTwin STL 1:${scaleDivisor}mm Z-up | ${ir.provenance?.surveyId || ir.buildingId || 'HABS'}`;
    const hdr = te.encode(headerStr.slice(0, 79));
    bytes.set(hdr, 0);
    dv.setUint32(80, triCount, true);

    // Right-handed +90 deg X rotation: (x, y, z) -> (x*s, -z*s, (y - minY)*s), det = +1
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
  // 3. Wavefront OBJ + MTL — Right-handed Y-up meters with material library
  // =========================================================================
  function exportObjMtl(ir, meshesIn, mtlFileName = 'model.mtl') {
    const meshes = ensureMeshes(ir, meshesIn);
    const geom = window.ArchTwinGeometry;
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
      const p = geom.getMaterial(mat);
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
    if (role === 'foundation' || role === 'porch_deck') return 'stone_floor_2x2';
    if (role === 'floor_slab') return (mat === 'concrete' || mat === 'stone' || mat === 'brick') ? 'stone_floor_2x2' : 'wood_floor';
    if (role === 'stair') return 'wood_stair';
    if (role === 'hearth') return 'hearth';
    if (role === 'chimney') return 'stone_wall_2x1';
    if (role === 'column') return (mat === 'stone' || mat === 'concrete' || mat === 'brick') ? 'stone_pillar' : 'wood_pole2';
    if (role === 'beam') return 'wood_beam';
    if (role === 'roof_slope' || role === 'wing_roof' || role === 'portico_roof') {
      return (mat === 'slate' || mat === 'metal') ? 'darkwood_roof_45' : 'wood_roof_45';
    }
    if (role === 'opening_frame') return 'crystal_wall_1x1';
    if (mat === 'stone' || mat === 'concrete' || mat === 'brick') return 'stone_wall_4x2';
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
            const pz = -(minZ + ((iz + 0.5) / nz) * sz); // RH +Z South -> Unity LH +Z North
            lines.push(`${prefab};Building;${fmt(px)};${fmt(py)};${fmt(pz)};0;${fmt(qy)};0;${fmt(qw)};`);
          }
        }
      }
    }
    return lines.join('\n') + '\n';
  }

  return {
    exportGlb,
    exportStl,
    exportObjMtl,
    exportValheimBlueprint,
  };
})();
