// massing_gl.js — Right-handed Y-up (+X East, +Y Up, +Z South) watertight IR triangulator
// (box, extruded_poly, frustum, cylinder, dome) and WebGL2 architectural shader + fwidth() CAD floor-slicer.

window.ArchTwinGeometry = (() => {
  // 17 canonical materials synchronized 1:1 with ArchTwin.Core.MaterialPalette
  // texKind: 1=clapboard/timber, 2=log, 3=brick/hearth, 4=stone/limestone/concrete,
  //          5=shingle/slate/terracotta, 6=metal/copper/iron, 7=glass mullions,
  //          8=fluted stone/limestone column, 9=milled wood column/beam/truss,
  //          10=warm_plaster, 11=interior_light
  const MATERIAL_PALETTE = {
    timber:            { r: 0.76, g: 0.59, b: 0.40, roughness: 0.78, metallic: 0.00, hex: '#C29666', label: 'Timber',            texKind: 1 },
    log:               { r: 0.55, g: 0.37, b: 0.23, roughness: 0.85, metallic: 0.00, hex: '#8C5E3B', label: 'Hewn Log',          texKind: 2 },
    stone:             { r: 0.58, g: 0.61, b: 0.65, roughness: 0.88, metallic: 0.00, hex: '#949CA6', label: 'Stone',             texKind: 4 },
    brick:             { r: 0.66, g: 0.33, b: 0.25, roughness: 0.86, metallic: 0.00, hex: '#A85440', label: 'Brick',             texKind: 3 },
    concrete:          { r: 0.67, g: 0.69, b: 0.71, roughness: 0.90, metallic: 0.00, hex: '#ABB0B5', label: 'Concrete',          texKind: 4 },
    shingle:           { r: 0.32, g: 0.42, b: 0.52, roughness: 0.82, metallic: 0.00, hex: '#526B85', label: 'Shingle',           texKind: 5 },
    slate:             { r: 0.24, g: 0.33, b: 0.44, roughness: 0.74, metallic: 0.05, hex: '#3D5470', label: 'Slate',             texKind: 5 },
    metal:             { r: 0.48, g: 0.56, b: 0.64, roughness: 0.45, metallic: 0.55, hex: '#7A8FA3', label: 'Metal',             texKind: 6 },
    glass:             { r: 0.55, g: 0.78, b: 0.88, roughness: 0.18, metallic: 0.10, hex: '#8CC7E0', label: 'Glazing',           texKind: 7 },
    hearth_masonry:    { r: 0.74, g: 0.43, b: 0.31, roughness: 0.88, metallic: 0.00, hex: '#BD6E4F', label: 'Hearth Masonry',    texKind: 3 },
    painted_clapboard: { r: 0.89, g: 0.87, b: 0.82, roughness: 0.72, metallic: 0.00, hex: '#E3DDD0', label: 'Painted Clapboard', texKind: 1 },
    barn_red:          { r: 0.60, g: 0.22, b: 0.17, roughness: 0.84, metallic: 0.00, hex: '#99382B', label: 'Barn Red Timber',   texKind: 1 },
    limestone:         { r: 0.82, g: 0.79, b: 0.71, roughness: 0.82, metallic: 0.00, hex: '#D1C9B5', label: 'Carved Limestone',  texKind: 4 },
    copper_patina:     { r: 0.32, g: 0.60, b: 0.52, roughness: 0.52, metallic: 0.45, hex: '#529985', label: 'Copper Patina',     texKind: 6 },
    terracotta:        { r: 0.76, g: 0.38, b: 0.25, roughness: 0.80, metallic: 0.00, hex: '#C26140', label: 'Terracotta Tile',   texKind: 5 },
    wrought_iron:      { r: 0.22, g: 0.25, b: 0.29, roughness: 0.42, metallic: 0.72, hex: '#38404A', label: 'Wrought Iron',      texKind: 6 },
    warm_plaster:      { r: 0.91, g: 0.85, b: 0.73, roughness: 0.90, metallic: 0.00, hex: '#E8D9BA', label: 'Interior Plaster',  texKind: 10 },
  };

  const INTERIOR_ROLES = new Set([
    'floor_slab',
    'wall_interior',
    'stair',
    'hearth',
    'interior_light',
  ]);

  function getMaterial(name) {
    const key = (name || 'timber').toLowerCase();
    return MATERIAL_PALETTE[key] || MATERIAL_PALETTE.timber;
  }

  function cross2D(a, b, c) {
    return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
  }

  function pointInTri2D(p, a, b, c) {
    const c1 = cross2D(a, b, p);
    const c2 = cross2D(b, c, p);
    const c3 = cross2D(c, a, p);
    return c1 >= -1e-9 && c2 >= -1e-9 && c3 >= -1e-9;
  }

  function triangulateSimplePolygon2D(pts) {
    const tris = [];
    const rem = pts.map((_, i) => i);
    let guard = pts.length * pts.length + 10;
    while (rem.length > 3 && guard-- > 0) {
      let clipped = false;
      for (let i = 0; i < rem.length; i++) {
        const iPrev = rem[(i + rem.length - 1) % rem.length];
        const iCurr = rem[i];
        const iNext = rem[(i + 1) % rem.length];
        const a = pts[iPrev], b = pts[iCurr], c = pts[iNext];
        if (cross2D(a, b, c) <= 1e-9) continue;
        let inside = false;
        for (let j = 0; j < rem.length; j++) {
          const idx = rem[j];
          if (idx === iPrev || idx === iCurr || idx === iNext) continue;
          if (pointInTri2D(pts[idx], a, b, c)) { inside = true; break; }
        }
        if (inside) continue;
        tris.push(iPrev, iCurr, iNext);
        rem.splice(i, 1);
        clipped = true;
        break;
      }
      if (!clipped) break;
    }
    if (rem.length === 3) tris.push(rem[0], rem[1], rem[2]);
    return tris;
  }

  function signedVolume(verts, indices) {
    let vol6 = 0;
    for (let i = 0; i < indices.length; i += 3) {
      const a = verts[indices[i]];
      const b = verts[indices[i + 1]];
      const c = verts[indices[i + 2]];
      const cx = b[1] * c[2] - b[2] * c[1];
      const cy = b[2] * c[0] - b[0] * c[2];
      const cz = b[0] * c[1] - b[1] * c[0];
      vol6 += a[0] * cx + a[1] * cy + a[2] * cz;
    }
    return vol6 / 6.0;
  }

  // Ensures outward CCW winding; also swaps corresponding edge-mask components (mask[1] <-> mask[2])
  function ensureOutwardWinding(verts, indices, edgeMasks) {
    if (signedVolume(verts, indices) < 0) {
      for (let i = 0; i < indices.length; i += 3) {
        const tmp = indices[i + 1];
        indices[i + 1] = indices[i + 2];
        indices[i + 2] = tmp;
        if (edgeMasks) {
          const m = edgeMasks[i / 3];
          const t = m[1];
          m[1] = m[2];
          m[2] = t;
        }
      }
    }
  }

  function buildBox(el) {
    const c = el.center || [0, 0, 0];
    const s = el.size || [1, 1, 1];
    const hx = Math.max(0.001, Math.abs(s[0]) * 0.5);
    const hy = Math.max(0.001, Math.abs(s[1]) * 0.5);
    const hz = Math.max(0.001, Math.abs(s[2]) * 0.5);
    const rad = ((el.yawDeg || 0) * Math.PI) / 180.0;
    const cos = Math.cos(rad), sin = Math.sin(rad);
    const tf = (x, y, z) => [c[0] + x * cos + z * sin, c[1] + y, c[2] - x * sin + z * cos];

    const v = [
      tf(-hx, -hy, -hz), tf(+hx, -hy, -hz), tf(+hx, -hy, +hz), tf(-hx, -hy, +hz),
      tf(-hx, +hy, -hz), tf(+hx, +hy, -hz), tf(+hx, +hy, +hz), tf(-hx, +hy, +hz),
    ];
    const idx = [
      0, 1, 2,  0, 2, 3,
      4, 7, 6,  4, 6, 5,
      3, 2, 6,  3, 6, 7,
      1, 0, 4,  1, 4, 5,
      2, 1, 5,  2, 5, 6,
      0, 3, 7,  0, 7, 4,
    ];
    const masks = [];
    for (let f = 0; f < 6; f++) masks.push([1, 0, 1], [1, 1, 0]);
    ensureOutwardWinding(v, idx, masks);
    return { element: el, vertices: v, indices: idx, edgeMasks: masks };
  }

  // Exact 1:1 parity with ArchTwin.Core.SolidMeshBuilder.BuildCylinder
  function buildCylinder(el) {
    if (!Array.isArray(el.center) || el.center.length !== 3) {
      throw new Error(`Cylinder '${el.id}' requires center[3].`);
    }
    const sides = Math.max(4, Math.min(32, Math.round(el.sides > 0 ? el.sides : 12)));
    const rb = Math.max(0.04, Number(el.radiusBottom || 0));
    const rt = Math.max(0.04, Number(el.radiusTop || 0));
    const h = Math.max(0.04, Number(el.height || 0));
    const cx = Number(el.center[0]), by = Number(el.center[1]), cz = Number(el.center[2]);
    const yaw = (Number(el.yawDeg || 0) * Math.PI) / 180.0;

    // Vertices: 0..sides-1 bottom ring, sides..2*sides-1 top ring, 2*sides bottom center, 2*sides+1 top center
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
    const masks = [];
    for (let i = 0; i < sides; i++) {
      const j = (i + 1) % sides;
      // Side quad: (i, sides+i, sides+j) and (i, sides+j, j)
      idx.push(i, sides + i, sides + j);
      masks.push([1, 0, 1]);
      idx.push(i, sides + j, j);
      masks.push([1, 1, 0]);
      // Bottom cap: (botC, i, j) -> rim (i,j) opposite botC
      idx.push(botC, i, j);
      masks.push([1, 0, 0]);
      // Top cap: (topC, sides+j, sides+i) -> rim opposite topC
      idx.push(topC, sides + j, sides + i);
      masks.push([1, 0, 0]);
    }
    ensureOutwardWinding(verts, idx, masks);
    return { element: el, vertices: verts, indices: idx, edgeMasks: masks };
  }

  // Exact 1:1 parity with ArchTwin.Core.SolidMeshBuilder.BuildDome
  function buildDome(el) {
    if (!Array.isArray(el.center) || el.center.length !== 3) {
      throw new Error(`Dome '${el.id}' requires center[3].`);
    }
    const sides = Math.max(6, Math.min(32, Math.round(el.sides > 0 ? el.sides : 16)));
    const rings = Math.max(3, Math.min(12, Math.round(el.rings > 0 ? el.rings : 6)));
    const r = Math.max(0.08, Number(el.radiusBottom || 0));
    const h = Math.max(0.08, Number(el.height || 0));
    const cx = Number(el.center[0]), by = Number(el.center[1]), cz = Number(el.center[2]);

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
    const masks = [];
    // Bottom cap
    for (let si = 0; si < sides; si++) {
      const sj = (si + 1) % sides;
      idx.push(botC, si, sj);
      masks.push([1, 0, 0]);
    }
    // Latitude bands
    for (let ri = 0; ri < rings - 1; ri++) {
      const rowA = ri * sides;
      const rowB = (ri + 1) * sides;
      for (let si = 0; si < sides; si++) {
        const sj = (si + 1) % sides;
        idx.push(rowA + si, rowB + si, rowB + sj);
        masks.push([1, 0, 1]);
        idx.push(rowA + si, rowB + sj, rowA + sj);
        masks.push([1, 1, 0]);
      }
    }
    // Top apex fan
    const topRow = (rings - 1) * sides;
    for (let si = 0; si < sides; si++) {
      const sj = (si + 1) % sides;
      idx.push(topRow + si, apex, topRow + sj);
      masks.push([1, 1, 1]);
    }
    ensureOutwardWinding(verts, idx, masks);
    return { element: el, vertices: verts, indices: idx, edgeMasks: masks };
  }

  function buildExtrudedPoly(el) {
    const rawPts = el.profile2D || [];
    if (rawPts.length < 3) throw new Error(`ExtrudedPoly '${el.id}' needs >= 3 profile points.`);
    const eMin = Math.min(el.extrudeMin || 0, el.extrudeMax || 0);
    const eMax = Math.max(el.extrudeMin || 0, el.extrudeMax || 0);
    const pts = rawPts.map(p => [Number(p[0]), Number(p[1])]);
    let area2 = 0;
    for (let i = 0; i < pts.length; i++) {
      const a = pts[i], b = pts[(i + 1) % pts.length];
      area2 += a[0] * b[1] - b[0] * a[1];
    }
    if (area2 < 0) pts.reverse();

    const axis = (el.extrudeAxis || 'x').toLowerCase();
    const mapPt = (u, v, w) => {
      if (axis === 'x') return [w, v, u];
      if (axis === 'y') return [u, w, v];
      return [u, v, w];
    };

    const n = pts.length;
    const verts = new Array(n * 2);
    for (let i = 0; i < n; i++) {
      verts[i] = mapPt(pts[i][0], pts[i][1], eMin);
      verts[n + i] = mapPt(pts[i][0], pts[i][1], eMax);
    }

    const isPolyBoundary = (a, b) => ((a + 1) % n === b) || ((b + 1) % n === a);
    const capTris = triangulateSimplePolygon2D(pts);
    const idx = [];
    const masks = [];

    for (let i = 0; i < capTris.length; i += 3) {
      const a = capTris[i], b = capTris[i + 1], c = capTris[i + 2];
      idx.push(a, c, b);
      masks.push([isPolyBoundary(c, b) ? 1 : 0, isPolyBoundary(b, a) ? 1 : 0, isPolyBoundary(a, c) ? 1 : 0]);
    }
    for (let i = 0; i < capTris.length; i += 3) {
      const a = capTris[i], b = capTris[i + 1], c = capTris[i + 2];
      idx.push(n + a, n + b, n + c);
      masks.push([isPolyBoundary(b, c) ? 1 : 0, isPolyBoundary(c, a) ? 1 : 0, isPolyBoundary(a, b) ? 1 : 0]);
    }
    for (let i = 0; i < n; i++) {
      const j = (i + 1) % n;
      idx.push(i, j, n + j);
      masks.push([1, 0, 1]);
      idx.push(i, n + j, n + i);
      masks.push([1, 1, 0]);
    }

    ensureOutwardWinding(verts, idx, masks);
    return { element: el, vertices: verts, indices: idx, edgeMasks: masks };
  }

  function buildFrustum(el) {
    const bMinX = Math.min(el.baseMinX, el.baseMaxX), bMaxX = Math.max(el.baseMinX, el.baseMaxX);
    const bMinZ = Math.min(el.baseMinZ, el.baseMaxZ), bMaxZ = Math.max(el.baseMinZ, el.baseMaxZ);
    let tMinX = Math.min(el.topMinX, el.topMaxX), tMaxX = Math.max(el.topMinX, el.topMaxX);
    let tMinZ = Math.min(el.topMinZ, el.topMaxZ), tMaxZ = Math.max(el.topMinZ, el.topMaxZ);
    if (tMaxX - tMinX < 0.04) { const m = (tMinX + tMaxX) * 0.5; tMinX = m - 0.02; tMaxX = m + 0.02; }
    if (tMaxZ - tMinZ < 0.04) { const m = (tMinZ + tMaxZ) * 0.5; tMinZ = m - 0.02; tMaxZ = m + 0.02; }
    const baseY = Number(el.baseY || 0), topY = Number(el.topY || baseY + 1);
    const v = [
      [bMinX, baseY, bMinZ], [bMaxX, baseY, bMinZ], [bMaxX, baseY, bMaxZ], [bMinX, baseY, bMaxZ],
      [tMinX, topY, tMinZ], [tMaxX, topY, tMinZ], [tMaxX, topY, tMaxZ], [tMinX, topY, tMaxZ],
    ];
    const idx = [
      0, 1, 2,  0, 2, 3,
      4, 7, 6,  4, 6, 5,
      3, 2, 6,  3, 6, 7,
      1, 0, 4,  1, 4, 5,
      2, 1, 5,  2, 5, 6,
      0, 3, 7,  0, 7, 4,
    ];
    const masks = [];
    for (let f = 0; f < 6; f++) masks.push([1, 0, 1], [1, 1, 0]);
    ensureOutwardWinding(v, idx, masks);
    return { element: el, vertices: v, indices: idx, edgeMasks: masks };
  }

  function triangulateElement(el) {
    const kind = (el.primitiveKind || 'box').toLowerCase();
    if (kind === 'box') return buildBox(el);
    if (kind === 'extruded_poly') return buildExtrudedPoly(el);
    if (kind === 'frustum') return buildFrustum(el);
    if (kind === 'cylinder') return buildCylinder(el);
    if (kind === 'dome') return buildDome(el);
    throw new Error(`Unsupported primitiveKind '${el.primitiveKind}' on element '${el.id}'`);
  }

  function triangulateAll(ir) {
    const els = Array.isArray(ir?.elements) ? ir.elements : [];
    return els.map(triangulateElement);
  }

  function computeBounds(meshes) {
    if (!meshes.length) {
      return { minX: -5, maxX: 5, minY: 0, maxY: 6, minZ: -5, maxZ: 5, width: 10, height: 6, depth: 10 };
    }
    let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity, minZ = Infinity, maxZ = -Infinity;
    for (const m of meshes) {
      for (const v of m.vertices) {
        if (v[0] < minX) minX = v[0];
        if (v[0] > maxX) maxX = v[0];
        if (v[1] < minY) minY = v[1];
        if (v[1] > maxY) maxY = v[1];
        if (v[2] < minZ) minZ = v[2];
        if (v[2] > maxZ) maxZ = v[2];
      }
    }
    return {
      minX, maxX, minY, maxY, minZ, maxZ,
      width: Math.max(0.1, maxX - minX),
      height: Math.max(0.1, maxY - minY),
      depth: Math.max(0.1, maxZ - minZ),
    };
  }

  function computeMaterialStats(meshes) {
    const map = new Map();
    let totalVol = 0;
    for (const m of meshes) {
      const mat = (m.element.material || 'timber').toLowerCase();
      const vol = Math.max(0.01, Math.abs(signedVolume(m.vertices, m.indices)));
      totalVol += vol;
      const prev = map.get(mat) || { material: mat, count: 0, volumeM3: 0 };
      prev.count += 1;
      prev.volumeM3 += vol;
      map.set(mat, prev);
    }
    const list = [...map.values()].sort((a, b) => b.volumeM3 - a.volumeM3);
    for (const item of list) {
      const p = getMaterial(item.material);
      item.label = p.label;
      item.hex = p.hex;
      item.pct = totalVol > 0 ? Math.max(1, Math.round((item.volumeM3 / totalVol) * 100)) : 0;
    }
    return list;
  }

  return {
    MATERIAL_PALETTE,
    INTERIOR_ROLES,
    getMaterial,
    triangulateElement,
    triangulateAll,
    signedVolume,
    computeBounds,
    computeMaterialStats,
  };
})();

window.ArchTwinViewport = (() => {
  const VS_SOLID = `#version 300 es
layout(location=0) in vec3 aPos;
layout(location=1) in vec3 aNorm;
layout(location=2) in vec3 aCol;
layout(location=3) in vec3 aEdge;
layout(location=4) in vec4 aMeta; // alpha, selBoost, texKind, interiorFactor
layout(location=5) in vec3 aAux;  // curvedFactor, localU, localV
uniform vec3 uPivot, uRight, uUp, uForward;
uniform float uD, uF, uW, uH, uR, uOrtho, uNdcShiftY;
out vec3 vWorldPos;
out vec3 vNorm;
out vec3 vCol;
out vec3 vEdge;
out vec4 vMeta;
out vec3 vAux;
void main() {
  vec3 dp = aPos - uPivot;
  float vx = dot(dp, uRight);
  float vy = dot(dp, uUp);
  float vz = dot(dp, uForward);
  float dist = uD + vz;
  float zn = max(0.15, uD * 0.01);
  float zf = max(400.0, uD * 8.0 + uR * 6.0);
  if (uOrtho > 0.5) {
    float s = uF / max(0.5, uD);
    float ndcZ = ((dist - zn) / (zf - zn)) * 2.0 - 1.0;
    gl_Position = vec4(vx * (2.0 * s / uW), vy * (2.0 * s / uH) + uNdcShiftY, ndcZ, 1.0);
  } else {
    gl_Position = vec4(vx * (2.0 * uF / uW), vy * (2.0 * uF / uH) + uNdcShiftY * dist, ((zf + zn) * dist - 2.0 * zf * zn) / (zf - zn), dist);
  }
  vWorldPos = aPos;
  vNorm = aNorm;
  vCol = aCol;
  vEdge = aEdge;
  vMeta = aMeta;
  vAux = aAux;
}`;

  const FS_SOLID = `#version 300 es
precision highp float;
in vec3 vWorldPos;
in vec3 vNorm;
in vec3 vCol;
in vec3 vEdge;
in vec4 vMeta;
in vec3 vAux;
uniform float uSliceY;
uniform float uSliceActive;
uniform float uWarmGlow;
uniform vec3 uModelCenter;
uniform float uModelRadius;
uniform float uMinY;
uniform float uMaxY;
out vec4 fragColor;

float hash21(vec2 p) {
  p = fract(p * vec2(234.34, 435.345));
  p += dot(p, p + 34.23);
  return fract(p.x * p.y);
}

// Anti-aliased periodic line helper that fades smoothly before aliasing at distance
float aaGridLine(float coord, float widthPx) {
  float fw = max(fwidth(coord), 1e-4);
  float d = abs(fract(coord - 0.5) - 0.5) / fw;
  float line = 1.0 - smoothstep(widthPx * 0.45, widthPx * 0.45 + 1.15, d);
  float fade = 1.0 - smoothstep(0.24, 0.56, fw);
  return line * fade;
}

void main() {
  if (vWorldPos.y > uSliceY) discard;

  vec3 n = normalize(gl_FrontFacing ? vNorm : -vNorm);
  float alpha = vMeta.x;
  float selBoost = vMeta.y;
  float tk = vMeta.z;
  float interiorFactor = vMeta.w;
  float curved = vAux.x;
  vec2 uv = vAux.yz;

  // Horizontal tangent strictly parallel to eaves/wall plane for ANY facade or roof angle
  float radLen = length(n.xz);
  vec2 slopeDir = radLen > 0.03 ? (n.xz / radLen) : vec2(0.0, 1.0);
  vec2 eaveTan = vec2(-slopeDir.y, slopeDir.x);
  float ang = radLen > 0.01 ? atan(n.z, n.x) : 0.0;
  float horizFlat = dot(vWorldPos.xz, eaveTan);
  float horizCoord = curved > 0.5 ? (ang * 2.2) : horizFlat;

  vec3 albedo = vCol;
  float specMul = 0.11;
  float specPow = 26.0;
  vec3 emissive = vec3(0.0);
  float bumpH = 0.0;
  float bumpFade = 0.0;

  // --- Procedural World-Space Architectural Materials ---
  if (tk > 0.5 && tk < 1.5) {
    // 1: Clapboard / Timber / Barn Red (refined 0.22 m horizontal siding courses w/ smooth distance blend)
    if (abs(n.y) < 0.84) {
      float cy = vWorldPos.y / 0.22;
      float f = fract(cy);
      float fw = max(fwidth(cy), 1e-4);
      float fade = 1.0 - smoothstep(0.22, 0.56, fw);
      float groove = aaGridLine(cy, 0.95);
      float bevel = mix(0.93, 1.045, f);
      float plankVar = (hash21(vec2(floor(cy), floor(horizCoord * 0.35))) - 0.5) * 0.035;
      albedo *= mix(1.0, bevel + plankVar, fade * 0.85);
      albedo *= (1.0 - groove * 0.16);
      bumpH = f * 0.65;
      bumpFade = fade;
    } else {
      // Deck / plank flooring
      float px = vWorldPos.x / 0.22;
      float groove = aaGridLine(px, 0.85);
      float pVar = (hash21(vec2(floor(px), floor(vWorldPos.z * 0.5))) - 0.5) * 0.04;
      albedo *= (1.0 + pVar) * (1.0 - groove * 0.13);
    }
  } else if (tk > 1.5 && tk < 2.5) {
    // 2: Hewn Log (0.34 m rounded timber courses + subtle chinking)
    if (abs(n.y) < 0.85) {
      float cy = vWorldPos.y / 0.34;
      float f = fract(cy);
      float fw = max(fwidth(cy), 1e-4);
      float fade = 1.0 - smoothstep(0.24, 0.58, fw);
      float roundProf = sin(clamp((f - 0.08) / 0.84, 0.0, 1.0) * 3.14159);
      float logVar = (hash21(vec2(floor(cy), 5.17)) - 0.5) * 0.08;
      float chink = 1.0 - smoothstep(0.05, 0.12, min(f, 1.0 - f));
      vec3 logTint = albedo * (0.80 + 0.28 * roundProf + logVar);
      vec3 chinkCol = vec3(0.28, 0.23, 0.18);
      albedo = mix(albedo, mix(logTint, chinkCol, chink * 0.56), fade);
    }
  } else if (tk > 2.5 && tk < 3.5) {
    // 3: Brick / Hearth Masonry (refined running bond, ~40% softer mortar + moire-free fwidth blend)
    if (abs(n.y) < 0.88) {
      float rowCoord = vWorldPos.y / 0.088;
      float rowIdx = floor(rowCoord);
      float colCoord = horizCoord / 0.24 + mod(rowIdx, 2.0) * 0.5;
      float colIdx = floor(colCoord);
      float mH = aaGridLine(rowCoord, 0.95);
      float mV = aaGridLine(colCoord, 0.85);
      float mortar = max(mH, mV);
      float fade = 1.0 - smoothstep(0.22, 0.54, max(fwidth(rowCoord), fwidth(colCoord)));
      float jitter = (hash21(vec2(colIdx, rowIdx)) - 0.5) * 0.085;
      vec3 brickCol = albedo * (1.0 + jitter * fade);
      vec3 mortarCol = mix(albedo * 0.86, vec3(0.74, 0.71, 0.66), 0.52);
      albedo = mix(brickCol, mortarCol, mortar * 0.28 * fade);
      bumpH = (1.0 - mortar * 0.85) * 0.75;
      bumpFade = fade;
    }
  } else if (tk > 3.5 && tk < 4.5) {
    // 4: Dressed Ashlar Stone / Limestone / Concrete walls (~40% softer joints, refined architectural scale)
    if (abs(n.y) < 0.88) {
      float rowCoord = vWorldPos.y / 0.30;
      float rowIdx = floor(rowCoord);
      float colCoord = horizCoord / 0.62 + mod(rowIdx, 2.0) * 0.5;
      float colIdx = floor(colCoord);
      float jH = aaGridLine(rowCoord, 0.95);
      float jV = aaGridLine(colCoord, 0.88);
      float joint = max(jH, jV);
      float fade = 1.0 - smoothstep(0.22, 0.54, max(fwidth(rowCoord), fwidth(colCoord)));
      float blockVar = (hash21(vec2(colIdx * 1.3, rowIdx * 2.1)) - 0.5) * 0.075;
      float microGrain = (hash21(floor(vec2(horizCoord, vWorldPos.y) * 9.0)) - 0.5) * 0.022;
      albedo = albedo * (1.0 + (blockVar + microGrain) * fade) * (1.0 - joint * 0.13 * fade);
    } else {
      float jX = aaGridLine(vWorldPos.x / 0.72, 0.85);
      float jZ = aaGridLine(vWorldPos.z / 0.72, 0.85);
      albedo *= (1.0 - max(jX, jZ) * 0.10);
    }
  } else if (tk > 4.5 && tk < 5.5) {
    // 5: Shingle / Slate / Terracotta (strictly eave-parallel horizontal courses on gable/gambrel/hip/octagon/cone)
    if (abs(n.y) < 0.94) {
      float rowCoord = vWorldPos.y / 0.205;
      float rowIdx = floor(rowCoord);
      float eavePos = curved > 0.5 ? (ang * 3.6) : horizFlat;
      float acrossCoord = eavePos / 0.25 + mod(rowIdx, 2.0) * 0.5;
      float colIdx = floor(acrossCoord);
      float cLine = aaGridLine(rowCoord, 1.05);
      float sLine = aaGridLine(acrossCoord, 0.80);
      float shVar = (hash21(vec2(colIdx, rowIdx)) - 0.5) * 0.095;
      float fade = 1.0 - smoothstep(0.24, 0.56, fwidth(rowCoord));
      float grad = mix(0.90, 1.05, fract(rowCoord));
      albedo = albedo * mix(1.0, grad + shVar, fade * 0.85) * (1.0 - cLine * 0.22 - sLine * 0.09);
      bumpH = fract(rowCoord) * 0.65;
      bumpFade = fade;
    } else {
      float jX = aaGridLine(vWorldPos.x / 0.45, 0.8);
      float jZ = aaGridLine(vWorldPos.z / 0.45, 0.8);
      albedo *= (1.0 - max(jX, jZ) * 0.09);
    }
    specMul = 0.14;
  } else if (tk > 5.5 && tk < 6.5) {
    // 6: Standing-Seam Metal / Copper Patina / Wrought Iron (ribs aligned straight ridge-to-eave along slope!)
    float seamCoord;
    if (abs(n.y) < 0.94) {
      seamCoord = curved > 0.5 ? (ang * 18.0 / 6.2831853) : (horizFlat / 0.46);
    } else {
      seamCoord = vWorldPos.x / 0.46;
    }
    float rib = aaGridLine(seamCoord, 1.25);
    float panelSheen = 0.95 + 0.08 * sin(fract(seamCoord) * 3.14159);
    float patinaVar = (hash21(vec2(floor(seamCoord), floor(vWorldPos.y * 0.35))) - 0.5) * 0.055;
    albedo = albedo * (panelSheen + patinaVar);
    albedo = mix(albedo, albedo * 0.70, rib * 0.52);
    bumpH = (1.0 - rib * 0.85) * 0.55;
    bumpFade = 0.75;
    specMul = 0.30;
    specPow = 44.0;
  } else if (tk > 6.5 && tk < 7.5) {
    // 7: Window Glazing with crisp 2x3 historic muntin sash lattice + Warm Tungsten Interior Glow
    vec2 fuv = max(fwidth(uv), vec2(0.002));
    float borderX = max(1.0 - smoothstep(0.065, 0.065 + fuv.x * 1.4, uv.x),
                        1.0 - smoothstep(0.065, 0.065 + fuv.x * 1.4, 1.0 - uv.x));
    float borderY = max(1.0 - smoothstep(0.055, 0.055 + fuv.y * 1.4, uv.y),
                        1.0 - smoothstep(0.055, 0.055 + fuv.y * 1.4, 1.0 - uv.y));
    float frame = clamp(max(borderX, borderY), 0.0, 1.0);
    float mVert = 1.0 - smoothstep(0.022, 0.022 + fuv.x * 1.4, abs(uv.x - 0.5));
    float mH1 = 1.0 - smoothstep(0.018, 0.018 + fuv.y * 1.4, abs(uv.y - 0.3333));
    float mH2 = 1.0 - smoothstep(0.018, 0.018 + fuv.y * 1.4, abs(uv.y - 0.6667));
    float muntin = clamp(max(frame, max(mVert, max(mH1, mH2))), 0.0, 1.0);

    vec3 skyReflect = mix(vec3(0.24, 0.42, 0.58), vec3(0.58, 0.80, 0.94), clamp(uv.y, 0.0, 1.0));
    float glint = smoothstep(0.80, 0.98, 1.0 - abs((uv.x * 0.7 + uv.y * 0.5) - 0.72)) * 0.22;
    vec3 paneCol = mix(albedo * 0.65, skyReflect, 0.68) + vec3(glint);

    if (uWarmGlow > 0.5 && selBoost < 0.5) {
      float paneWarm = 0.72 + 0.28 * (1.0 - abs(uv.x - 0.5) * 1.2) * (1.0 - uv.y * 0.35);
      vec3 tungsten = mix(vec3(0.96, 0.60, 0.22), vec3(1.0, 0.82, 0.46), paneWarm);
      paneCol = mix(paneCol, tungsten, 0.74);
      emissive = tungsten * (0.48 * (1.0 - muntin));
      alpha = mix(0.84, 0.96, muntin);
    } else {
      alpha = mix(alpha, 0.92, muntin);
    }
    vec3 sashColor = vec3(0.86, 0.84, 0.78);
    albedo = mix(paneCol, sashColor, muntin);
    specMul = mix(0.34, 0.08, muntin);
    specPow = 48.0;
  } else if (tk > 7.5 && tk < 8.5) {
    // 8: Classical Fluted Stone / Limestone / Concrete Columns & Carved Plinths/Capitals (ZERO mortar grid!)
    if (abs(n.y) < 0.88) {
      float vGrad = mix(0.92, 1.05, clamp(uv.y, 0.0, 1.0));
      if (uv.x < -0.5) {
        // Carved smooth limestone plinth base or capital abacus (subtle classical molding bevel)
        float moldBand = smoothstep(0.0, 0.25, uv.y) * 0.045 - smoothstep(0.75, 1.0, uv.y) * 0.035;
        float fineGrain = (hash21(floor(vec2(horizFlat, vWorldPos.y) * 14.0)) - 0.5) * 0.02;
        albedo = albedo * (vGrad + moldBand + fineGrain);
      } else if (curved > 0.5) {
        // Cylindrical classical 16-flute Doric/Ionic shaft + necking astragal rings
        float flutePhase = ang * 16.0;
        float fwF = max(fwidth(flutePhase), 1e-4);
        float fFade = 1.0 - smoothstep(1.4, 3.6, fwF);
        float shaftMask = smoothstep(0.025, 0.095, uv.y) * smoothstep(0.025, 0.095, 1.0 - uv.y);
        float wave = cos(flutePhase);
        float fluteShade = (wave * 0.085 + pow(max(0.0, wave), 4.0) * 0.04) * shaftMask * fFade;
        float astragal = (1.0 - smoothstep(0.008, 0.024, abs(uv.y - 0.94)))
                       + (1.0 - smoothstep(0.008, 0.024, abs(uv.y - 0.06)));
        float vein = sin(ang * 3.0 + uv.y * 5.0) * 0.015;
        float fineGrain = (hash21(floor(vec2(ang * 10.0, uv.y * 26.0))) - 0.5) * 0.022 * fFade;
        albedo = albedo * (vGrad + fluteShade + vein + fineGrain) * (1.0 - clamp(astragal, 0.0, 1.0) * 0.13);
      } else {
        // Tall square stone pilaster / pier: 5 vertical recessed flutes + clean corner margins
        float margin = smoothstep(0.08, 0.15, uv.x) * smoothstep(0.08, 0.15, 1.0 - uv.x);
        float shaftMask = smoothstep(0.04, 0.10, uv.y) * smoothstep(0.04, 0.10, 1.0 - uv.y);
        float flutePhase = (uv.x - 0.5) * 5.0 * 6.2831853;
        float fFade = 1.0 - smoothstep(1.2, 3.2, max(fwidth(flutePhase), 1e-4));
        float fluteShade = cos(flutePhase) * 0.065 * margin * shaftMask * fFade;
        float fineGrain = (hash21(floor(uv * 24.0)) - 0.5) * 0.02;
        albedo = albedo * (vGrad + fluteShade + fineGrain);
      }
      specMul = 0.16;
      specPow = 34.0;
    } else {
      albedo *= 1.03;
      specMul = 0.14;
    }
  } else if (tk > 8.5 && tk < 9.5) {
    // 9: Milled Vertical Wood Columns, Posts, Beams & Bridge Trusses (ZERO horizontal clapboard!)
    float across = curved > 0.5 ? (ang / 6.2831853 + 0.5) : clamp(uv.x, 0.0, 1.0);
    float along = clamp(uv.y, 0.0, 1.0);
    float freq = curved > 0.5 ? 24.0 : 16.0;
    float fwG = max(fwidth(across * freq), 1e-4);
    float gFade = 1.0 - smoothstep(0.45, 1.45, fwG);
    float grain = (sin(across * freq * 6.2831853 + sin(along * 5.5) * 0.85) * 0.030
                 + sin(across * freq * 2.4 * 6.2831853) * 0.014) * gFade;
    float grad = mix(0.93, 1.045, along);
    float trimShadow = 0.0;
    if (curved > 0.5) {
      // Turned cylindrical post astragal ring near base & capital
      float collar = (1.0 - smoothstep(0.008, 0.025, abs(along - 0.93)))
                   + (1.0 - smoothstep(0.008, 0.025, abs(along - 0.07)));
      trimShadow = clamp(collar, 0.0, 1.0) * 0.12;
    } else {
      // Subtle chamfered corner edge bevel on square wood posts & beams
      float edgeDist = min(uv.x, 1.0 - uv.x);
      float chamfer = 1.0 - smoothstep(0.0, 0.10, edgeDist);
      trimShadow = chamfer * 0.10;
    }
    albedo = albedo * (grad + grain) * (1.0 - trimShadow);
    specMul = 0.13;
    specPow = 28.0;
  } else if (tk > 9.5 && tk < 10.5) {
    // 10: Warm Plaster / Stucco with subtle masonry grain & chair-rail molding
    float rail = 1.0 - smoothstep(0.02, 0.05, abs(fract(vWorldPos.y / 2.8) - 0.36));
    float stucco = (hash21(floor(vec2(horizCoord, vWorldPos.y) * 14.0)) - 0.5) * 0.032;
    albedo *= (1.0 + stucco) * (1.0 - rail * 0.06);
    bumpH = stucco * 6.0;
    bumpFade = 0.35;
  } else if (tk > 10.5 && tk < 11.5) {
    // 11: Interior Light / Lantern Beacon
    if (uWarmGlow > 0.5) {
      albedo = vec3(1.0, 0.86, 0.52);
      emissive = vec3(0.95, 0.72, 0.34) * 0.78;
    }
  } else if (tk > 11.5 && tk < 12.5) {
    // 12: Lighthouse Horizontal Daymark Bands (e.g. Bodie Island black & white painted masonry)
    float spanY = max(2.0, uMaxY - uMinY);
    float bandPeriod = max(1.8, spanY * 0.22);
    float band = step(0.5, fract((vWorldPos.y - uMinY) / bandPeriod));
    albedo = mix(vec3(0.10, 0.11, 0.13), vec3(0.94, 0.93, 0.90), band);
    float fine = (hash21(floor(vec2(ang * 12.0, vWorldPos.y * 5.0))) - 0.5) * 0.03;
    albedo *= (1.0 + fine);
    specMul = 0.18;
    specPow = 32.0;
  } else if (tk > 12.5) {
    // 13: Lighthouse Spiral Daymark Bands (e.g. Cape Hatteras barber-pole masonry)
    float spanY = max(2.0, uMaxY - uMinY);
    float band = step(0.5, fract((ang / 6.2831853 + (vWorldPos.y - uMinY) / spanY) * 3.0));
    albedo = mix(vec3(0.10, 0.11, 0.13), vec3(0.94, 0.93, 0.90), band);
    specMul = 0.18;
    specPow = 32.0;
  }

  // --- Analytical Screen-Space Procedural Normal Perturbation (dFdx/dFdy, Vision Lab proven 3/3) ---
  if (bumpFade > 0.01 && selBoost < 0.5) {
    vec3 bumpGrad = clamp(vec3(dFdx(bumpH), dFdy(bumpH), dFdx(bumpH) * 0.5), vec3(-0.55), vec3(0.55));
    n = normalize(n - bumpGrad * (0.28 * bumpFade));
  }

  // --- Architectural Vertical Grounding AO & Elevation Highlight Gradient ---
  float gradeH = max(0.0, vWorldPos.y - uMinY);
  float groundAO = mix(0.86, 1.0, smoothstep(0.0, 0.82, gradeH));
  float elevNorm = clamp(gradeH / max(1.0, uMaxY - uMinY), 0.0, 1.0);
  float upperLift = mix(1.0, 1.055, smoothstep(0.30, 1.0, elevNorm));
  float verticalDepth = groundAO * upperLift;

  // --- Studio Architectural 3-Point + Sky/Ground Hemisphere Lighting ---
  vec3 keyL = normalize(vec3(0.54, 0.78, 0.36));
  vec3 fillL = normalize(vec3(-0.64, 0.40, -0.56));
  vec3 rimL = normalize(vec3(-0.22, 0.35, 0.88));

  vec3 hemiGround = uWarmGlow > 0.5 ? vec3(0.24, 0.23, 0.29) : vec3(0.20, 0.25, 0.34);
  vec3 hemiSky = vec3(0.52, 0.58, 0.68);
  vec3 hemi = mix(hemiGround, hemiSky, smoothstep(-0.75, 0.85, n.y));

  vec3 keyCol = uWarmGlow > 0.5 ? vec3(0.72, 0.66, 0.58) : vec3(0.68, 0.66, 0.62);
  vec3 diff = max(dot(n, keyL), 0.0) * keyCol
            + max(dot(n, fillL), 0.0) * vec3(0.21, 0.28, 0.38)
            + max(dot(n, rimL), 0.0) * vec3(0.10, 0.14, 0.20);

  vec3 halfVec = normalize(keyL + vec3(0.0, 0.44, 0.84));
  float spec = pow(max(dot(n, halfVec), 0.0), specPow) * specMul;

  vec3 baseLit = albedo * (hemi + diff) * verticalDepth + vec3(spec) + emissive;

  // --- Warm Interior Hearth / Dollhouse Bounce Light (especially rich in Floor Slice cutaway!) ---
  if (uWarmGlow > 0.5 && selBoost < 0.5) {
    float distCenter = length(vWorldPos.xz - uModelCenter.xz) / max(1.5, uModelRadius);
    float radialWarm = clamp(1.15 - distCenter * 0.75, 0.15, 1.0);
    float sliceBoost = uSliceActive > 0.5 ? 1.35 : 0.72;
    float interiorMask = max(interiorFactor, (!gl_FrontFacing ? 0.65 : 0.0));
    if (interiorMask > 0.05) {
      vec3 warmBounce = vec3(1.0, 0.72, 0.38) * (0.26 * radialWarm * sliceBoost * interiorMask);
      baseLit += albedo * warmBounce + warmBounce * 0.16;
    }
  }

  if (!gl_FrontFacing) baseLit *= 0.84;
  baseLit = clamp(baseLit, 0.0, 1.0);

  // --- Crisp fwidth() CAD Creases (softened on smooth curved cylinders/domes & fluted columns) ---
  vec3 fw = max(fwidth(vEdge), vec3(1e-4));
  vec3 d = vEdge / fw;
  float edge = 1.0 - smoothstep(0.55, 1.55, min(min(d.x, d.y), d.z));
  float isColumnTex = (tk > 7.5 && tk < 9.5) ? 1.0 : 0.0;
  float creaseWeight = selBoost > 0.5 ? 0.56 : (curved > 0.5 ? (isColumnTex > 0.5 ? 0.05 : 0.12) : 0.34);
  if (tk > 6.5 && tk < 7.5) creaseWeight *= 0.5;
  vec3 edgeCol = selBoost > 0.5 ? vec3(0.96, 0.62, 0.04) : vec3(0.05, 0.10, 0.17);
  vec3 col = mix(baseLit, edgeCol, edge * creaseWeight);

  // --- Architectural Section Poché Glow right at the Horizontal Floor-Slice Plane ---
  if (uSliceActive > 0.5) {
    float cutDist = uSliceY - vWorldPos.y;
    if (cutDist >= 0.0 && cutDist < 0.085) {
      float band = 1.0 - smoothstep(0.0, 0.085, cutDist);
      col = mix(col, vec3(0.98, 0.66, 0.09), band * 0.88);
    }
  }

  fragColor = vec4(col, alpha);
}`;

  const VS_PLANE = `#version 300 es
layout(location=0) in vec3 aPos;
uniform vec3 uPivot, uRight, uUp, uForward;
uniform float uD, uF, uW, uH, uR, uOrtho, uNdcShiftY;
void main() {
  vec3 dp = aPos - uPivot;
  float vx = dot(dp, uRight);
  float vy = dot(dp, uUp);
  float vz = dot(dp, uForward);
  float dist = uD + vz;
  float zn = max(0.15, uD * 0.01);
  float zf = max(400.0, uD * 8.0 + uR * 6.0);
  if (uOrtho > 0.5) {
    float s = uF / max(0.5, uD);
    float ndcZ = ((dist - zn) / (zf - zn)) * 2.0 - 1.0;
    gl_Position = vec4(vx * (2.0 * s / uW), vy * (2.0 * s / uH) + uNdcShiftY, ndcZ, 1.0);
  } else {
    gl_Position = vec4(vx * (2.0 * uF / uW), vy * (2.0 * uF / uH) + uNdcShiftY * dist, ((zf + zn) * dist - 2.0 * zf * zn) / (zf - zn), dist);
  }
}`;

  const FS_PLANE = `#version 300 es
precision highp float;
uniform vec4 uColor;
out vec4 fragColor;
void main() { fragColor = uColor; }`;

  function compileShader(gl, type, src) {
    const s = gl.createShader(type);
    gl.shaderSource(s, src);
    gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) {
      console.error('Shader compile error:', gl.getShaderInfoLog(s));
      return null;
    }
    return s;
  }

  function linkProgram(gl, vsSrc, fsSrc) {
    const vs = compileShader(gl, gl.VERTEX_SHADER, vsSrc);
    const fs = compileShader(gl, gl.FRAGMENT_SHADER, fsSrc);
    if (!vs || !fs) return null;
    const p = gl.createProgram();
    gl.attachShader(p, vs);
    gl.attachShader(p, fs);
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) {
      console.error('Program link error:', gl.getProgramInfoLog(p));
      return null;
    }
    return p;
  }

  function computeBoxLocalUV(el, pt, nx, ny, nz) {
    const c = el.center || [0, 0, 0];
    const s = el.size || [1, 1, 1];
    const sx = Math.max(0.01, Math.abs(s[0]));
    const sy = Math.max(0.01, Math.abs(s[1]));
    const sz = Math.max(0.01, Math.abs(s[2]));
    const rad = -((el.yawDeg || 0) * Math.PI) / 180.0;
    const cos = Math.cos(rad), sin = Math.sin(rad);
    const dx = pt[0] - c[0], dy = pt[1] - c[1], dz = pt[2] - c[2];
    const lx = dx * cos + dz * sin;
    const ly = dy;
    const lz = -dx * sin + dz * cos;
    const lnx = Math.abs(nx * cos + nz * sin);
    const lny = Math.abs(ny);
    const lnz = Math.abs(-nx * sin + nz * cos);
    if (lnz >= lnx && lnz >= lny) return [lx / sx + 0.5, ly / sy + 0.5];
    if (lnx >= lny) return [lz / sz + 0.5, ly / sy + 0.5];
    return [lx / sx + 0.5, lz / sz + 0.5];
  }

  function create(container, glCanvas, overlayCanvas, callbacks = {}) {
    const gl = glCanvas.getContext('webgl2', { antialias: true, preserveDrawingBuffer: true, alpha: true });
    const ctx = overlayCanvas.getContext('2d');
    let glActive = false;
    let progSolid = null, progPlane = null;
    let uSolid = {}, uPlane = {};
    let vboOpaque = null, vboGlass = null, vboPlane = null;
    let opaqueCount = 0, glassCount = 0;

    if (gl) {
      progSolid = linkProgram(gl, VS_SOLID, FS_SOLID);
      progPlane = linkProgram(gl, VS_PLANE, FS_PLANE);
      if (progSolid && progPlane) {
        [
          'uPivot', 'uRight', 'uUp', 'uForward', 'uD', 'uF', 'uW', 'uH', 'uR', 'uOrtho',
          'uNdcShiftY', 'uSliceY', 'uSliceActive', 'uWarmGlow', 'uModelCenter', 'uModelRadius',
          'uMinY', 'uMaxY',
        ].forEach(k => { uSolid[k] = gl.getUniformLocation(progSolid, k); });
        [
          'uPivot', 'uRight', 'uUp', 'uForward', 'uD', 'uF', 'uW', 'uH', 'uR', 'uOrtho', 'uNdcShiftY', 'uColor',
        ].forEach(k => { uPlane[k] = gl.getUniformLocation(progPlane, k); });
        vboOpaque = gl.createBuffer();
        vboGlass = gl.createBuffer();
        vboPlane = gl.createBuffer();
        glActive = true;
      }
    }

    const state = {
      ir: null,
      meshes: [],
      bounds: { minX: -5, maxX: 5, minY: 0, maxY: 8, minZ: -5, maxZ: 5, width: 10, height: 8, depth: 10 },
      pivot: [0, 3, 0],
      defaultPivot: [0, 3, 0],
      R: 10,
      D: 28,
      yaw: 0.62,
      pitch: 0.44,
      zoom: 1.0,
      viewMode: 'iso', // 'iso' | 'front' | 'plan' | '4-quad'
      sliceY: Infinity,
      warmGlow: true,
      showScaleFigure: false,
      visualScale: 1.0,
      isolatedMaterial: null,
      selectedId: null,
      gizmoHits: [],
      dpr: 1,
      cssW: 960,
      cssH: 640,
    };

    function getCameraBasis(yaw, pitch) {
      const cy = Math.cos(yaw), sy = Math.sin(yaw);
      const cp = Math.cos(pitch), sp = Math.sin(pitch);
      const camDir = [cp * sy, sp, cp * cy];
      const forward = [-camDir[0], -camDir[1], -camDir[2]];
      const right = [cy, 0, -sy];
      const up = [-sp * sy, cp, -sp * cy];
      return { camDir, forward, right, up };
    }

    function projectPoint(pt, vp, cam) {
      const dx = pt[0] - state.pivot[0];
      const dy = pt[1] - state.pivot[1];
      const dz = pt[2] - state.pivot[2];
      const vx = dx * cam.right[0] + dy * cam.right[1] + dz * cam.right[2];
      const vy = dx * cam.up[0] + dy * cam.up[1] + dz * cam.up[2];
      const vz = dx * cam.forward[0] + dy * cam.forward[1] + dz * cam.forward[2];
      const f = Math.min(vp.w, vp.h) * 0.92 * cam.zoom;
      const dist = Math.max(0.25, state.D + vz);
      const scale = cam.ortho ? (f / Math.max(0.5, state.D)) : (f / dist);
      return {
        x: vp.x + vp.w * 0.5 + vx * scale,
        y: vp.y + vp.h * 0.5 + (vp.shiftY || 0) - vy * scale,
        depth: dist,
        scale,
      };
    }

    function computeSmoothNormal(el, pt, flatN) {
      const kind = (el.primitiveKind || 'box').toLowerCase();
      if (kind === 'cylinder' && Math.abs(flatN[1]) < 0.94 && Array.isArray(el.center)) {
        const cx = Number(el.center[0]), cz = Number(el.center[2]);
        const rb = Math.max(0.04, Number(el.radiusBottom || 0));
        const rt = Math.max(0.04, Number(el.radiusTop || 0));
        const h = Math.max(0.04, Number(el.height || 0));
        const rx = pt[0] - cx, rz = pt[2] - cz;
        const rl = Math.hypot(rx, rz);
        if (rl > 1e-4) {
          const dr = rb - rt;
          const sl = Math.hypot(h, dr) || 1;
          return [(rx / rl) * (h / sl), dr / sl, (rz / rl) * (h / sl)];
        }
      } else if (kind === 'dome' && Array.isArray(el.center)) {
        const cx = Number(el.center[0]), by = Number(el.center[1]), cz = Number(el.center[2]);
        const r = Math.max(0.08, Number(el.radiusBottom || 0));
        const h = Math.max(0.08, Number(el.height || 0));
        if (flatN[1] < -0.92 && pt[1] <= by + 0.015) return flatN;
        const dx = (pt[0] - cx) / (r * r);
        const dy = Math.max(0.0, pt[1] - by) / (h * h);
        const dz = (pt[2] - cz) / (r * r);
        const dl = Math.hypot(dx, dy, dz);
        if (dl > 1e-5) return [dx / dl, dy / dl, dz / dl];
        return [0, 1, 0];
      }
      return flatN;
    }

    function rebuildBuffers() {
      if (!glActive) return;
      const opaqueVerts = [];
      const glassVerts = [];
      const dimCol = [0.09, 0.13, 0.21];
      const selCol = [0.99, 0.85, 0.42];
      const isoMat = state.isolatedMaterial ? state.isolatedMaterial.toLowerCase() : null;
      const geom = window.ArchTwinGeometry;

      const STONE_LIKE = new Set(['stone', 'limestone', 'concrete']);
      const WOOD_LIKE = new Set(['timber', 'painted_clapboard', 'barn_red', 'log']);
      const POST_BEAM_ROLES = new Set(['column', 'beam', 'balustrade', 'bridge_truss']);
      const clamp01 = (v) => Math.max(0, Math.min(1, v));

      // Parse optional Vision-grounded procedural metadata from provenance.evidenceTags (zero Core schema break)
      let visualDaymark = '';
      const visualTints = new Map();
      const evTags = state.ir?.provenance?.evidenceTags;
      if (Array.isArray(evTags)) {
        for (const tag of evTags) {
          if (typeof tag !== 'string') continue;
          if (tag.startsWith('visual_daymark:')) {
            visualDaymark = tag.slice('visual_daymark:'.length).trim().toLowerCase();
          } else if (tag.startsWith('visual_tint:')) {
            const rest = tag.slice('visual_tint:'.length);
            const eq = rest.indexOf('=');
            if (eq > 0) {
              const k = rest.slice(0, eq).trim().toLowerCase();
              const hex = rest.slice(eq + 1).trim();
              if (/^#[0-9a-fA-F]{6}$/.test(hex)) {
                visualTints.set(k, [
                  parseInt(hex.slice(1, 3), 16) / 255,
                  parseInt(hex.slice(3, 5), 16) / 255,
                  parseInt(hex.slice(5, 7), 16) / 255,
                ]);
              }
            }
          }
        }
      }

      let idxSeed = 0;
      for (const m of state.meshes) {
        const el = m.element;
        const matKey = (el.material || 'timber').toLowerCase();
        const role = (el.role || '').toLowerCase();
        const kind = (el.primitiveKind || 'box').toLowerCase();
        const pal = geom.getMaterial(matKey);
        const isGlass = matKey === 'glass';
        const isLight = role === 'interior_light';
        const isSel = state.selectedId && el.id === state.selectedId;
        const isIsoMatch = !isoMat || matKey === isoMat;

        let col;
        if (isSel) {
          col = selCol;
        } else if (isoMat && !isIsoMatch) {
          col = [
            pal.r * 0.20 + dimCol[0] * 0.80,
            pal.g * 0.20 + dimCol[1] * 0.80,
            pal.b * 0.20 + dimCol[2] * 0.80,
          ];
        } else {
          const jitter = 0.96 + (((idxSeed * 2654435761) >>> 0) % 9) * 0.01;
          const tint = visualTints.get(role) || visualTints.get(matKey);
          const br = tint ? tint[0] : pal.r;
          const bg = tint ? tint[1] : pal.g;
          const bb = tint ? tint[2] : pal.b;
          col = [Math.min(1, br * jitter), Math.min(1, bg * jitter), Math.min(1, bb * jitter)];
        }

        const alpha = isGlass ? (isoMat && !isIsoMatch ? 0.16 : 0.56) : 1.0;
        const selBoost = isSel ? 1.0 : 0.0;
        let texKind;
        if (isLight) {
          texKind = 11.0;
        } else if (isoMat && !isIsoMatch) {
          texKind = 0.0;
        } else if (visualDaymark === 'horizontal_bands' && (role === 'tower' || (kind === 'cylinder' && !POST_BEAM_ROLES.has(role)))) {
          texKind = 12.0;
        } else if (visualDaymark === 'spiral_bands' && (role === 'tower' || (kind === 'cylinder' && !POST_BEAM_ROLES.has(role)))) {
          texKind = 13.0;
        } else if (POST_BEAM_ROLES.has(role) && STONE_LIKE.has(matKey)) {
          texKind = 8.0; // Classical fluted stone/limestone/concrete column or carved plinth/capital
        } else if (POST_BEAM_ROLES.has(role) && WOOD_LIKE.has(matKey)) {
          texKind = 9.0; // Milled vertical/axial wood column, post, beam, or bridge truss
        } else {
          texKind = pal.texKind || 0.0;
        }
        const interiorFactor = isLight ? 1.6 : (geom.INTERIOR_ROLES.has(role) || matKey === 'warm_plaster' ? 1.0 : 0.0);
        const target = isGlass ? glassVerts : opaqueVerts;
        const cylSides = Math.round(el.sides > 0 ? el.sides : 12);

        const verts = m.vertices;
        const indices = m.indices;
        const masks = m.edgeMasks;
        for (let t = 0; t < indices.length; t += 3) {
          const a = verts[indices[t]], b = verts[indices[t + 1]], c = verts[indices[t + 2]];
          const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
          const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
          let nx = aby * acz - abz * acy;
          let ny = abz * acx - abx * acz;
          let nz = abx * acy - aby * acx;
          const nl = Math.hypot(nx, ny, nz) || 1;
          nx /= nl; ny /= nl; nz /= nl;
          const flatN = [nx, ny, nz];

          // Smooth curved normals for round cylinders (sides >= 10) & domes; keep octagons/squares crisp planar facets!
          const isCurvedTri = (kind === 'cylinder' && cylSides >= 10 && Math.abs(ny) < 0.94) ||
                              (kind === 'dome' && !(ny < -0.92 && a[1] <= Number(el.center?.[1] || 0) + 0.015));
          const curvedVal = isCurvedTri ? 1.0 : 0.0;

          const nA = isCurvedTri ? computeSmoothNormal(el, a, flatN) : flatN;
          const nB = isCurvedTri ? computeSmoothNormal(el, b, flatN) : flatN;
          const nC = isCurvedTri ? computeSmoothNormal(el, c, flatN) : flatN;

          let uvA = [0.5, 0.5], uvB = [0.5, 0.5], uvC = [0.5, 0.5];
          if (isGlass) {
            if (kind === 'box') {
              uvA = computeBoxLocalUV(el, a, nx, ny, nz);
              uvB = computeBoxLocalUV(el, b, nx, ny, nz);
              uvC = computeBoxLocalUV(el, c, nx, ny, nz);
            } else if (kind === 'cylinder' && Array.isArray(el.center)) {
              const by = Number(el.center[1]), h = Math.max(0.04, Number(el.height || 1));
              uvA = [0.0, (a[1] - by) / h];
              uvB = [0.0, (b[1] - by) / h];
              uvC = [1.0, (c[1] - by) / h];
              if (Math.abs(a[1] - c[1]) < 0.01) { uvA[0] = 0.0; uvB[0] = 1.0; uvC[0] = 1.0; }
            }
          } else if (texKind === 8.0 || texKind === 9.0) {
            if (kind === 'cylinder' && Array.isArray(el.center)) {
              const by = Number(el.center[1]), h = Math.max(0.04, Number(el.height || 1));
              uvA = [0.5, clamp01((a[1] - by) / h)];
              uvB = [0.5, clamp01((b[1] - by) / h)];
              uvC = [0.5, clamp01((c[1] - by) / h)];
            } else if (kind === 'box') {
              const s = el.size || [1, 1, 1];
              const sx = Math.abs(s[0]), sy = Math.abs(s[1]), sz = Math.abs(s[2]);
              uvA = computeBoxLocalUV(el, a, nx, ny, nz);
              uvB = computeBoxLocalUV(el, b, nx, ny, nz);
              uvC = computeBoxLocalUV(el, c, nx, ny, nz);
              if (texKind === 8.0 && sy <= 0.45) {
                // Signal carved smooth limestone plinth/capital (no flutes, no mortar grid)
                uvA = [-1.0, uvA[1]];
                uvB = [-1.0, uvB[1]];
                uvC = [-1.0, uvC[1]];
              } else if (texKind === 9.0 && Math.max(sx, sz) > sy * 1.35) {
                // Horizontal wood beam: orient grain along the beam's long axis
                uvA = [uvA[1], uvA[0]];
                uvB = [uvB[1], uvB[0]];
                uvC = [uvC[1], uvC[0]];
              }
            }
          }

          const mk = masks ? masks[t / 3] : [1, 1, 1];
          const e0 = mk[0] ? 0.0 : 10.0;
          const e1 = mk[1] ? 0.0 : 10.0;
          const e2 = mk[2] ? 0.0 : 10.0;

          target.push(
            a[0], a[1], a[2], nA[0], nA[1], nA[2], col[0], col[1], col[2], 1 + e0, e1, e2, alpha, selBoost, texKind, interiorFactor, curvedVal, uvA[0], uvA[1],
            b[0], b[1], b[2], nB[0], nB[1], nB[2], col[0], col[1], col[2], e0, 1 + e1, e2, alpha, selBoost, texKind, interiorFactor, curvedVal, uvB[0], uvB[1],
            c[0], c[1], c[2], nC[0], nC[1], nC[2], col[0], col[1], col[2], e0, e1, 1 + e2, alpha, selBoost, texKind, interiorFactor, curvedVal, uvC[0], uvC[1]
          );
        }
        idxSeed++;
      }

      opaqueCount = opaqueVerts.length / 19;
      glassCount = glassVerts.length / 19;

      gl.bindBuffer(gl.ARRAY_BUFFER, vboOpaque);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(opaqueVerts), gl.STATIC_DRAW);
      gl.bindBuffer(gl.ARRAY_BUFFER, vboGlass);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(glassVerts), gl.STATIC_DRAW);
    }

    function bindSolidAttribs(vbo) {
      gl.bindBuffer(gl.ARRAY_BUFFER, vbo);
      const stride = 19 * 4;
      gl.vertexAttribPointer(0, 3, gl.FLOAT, false, stride, 0); gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(1, 3, gl.FLOAT, false, stride, 12); gl.enableVertexAttribArray(1);
      gl.vertexAttribPointer(2, 3, gl.FLOAT, false, stride, 24); gl.enableVertexAttribArray(2);
      gl.vertexAttribPointer(3, 3, gl.FLOAT, false, stride, 36); gl.enableVertexAttribArray(3);
      gl.vertexAttribPointer(4, 4, gl.FLOAT, false, stride, 48); gl.enableVertexAttribArray(4);
      gl.vertexAttribPointer(5, 3, gl.FLOAT, false, stride, 64); gl.enableVertexAttribArray(5);
    }

    function disableSolidExtraAttribs() {
      gl.disableVertexAttribArray(1);
      gl.disableVertexAttribArray(2);
      gl.disableVertexAttribArray(3);
      gl.disableVertexAttribArray(4);
      gl.disableVertexAttribArray(5);
    }

    function getActiveViewports() {
      const w = state.cssW, h = state.cssH;
      if (state.viewMode === '4-quad') {
        // Reserve clean top (64px) and bottom (106px) bands for floating Matterport HUDs
        const topPad = Math.min(66, Math.floor(h * 0.11));
        const botPad = Math.min(108, Math.floor(h * 0.18));
        const usableH = Math.max(180, h - topPad - botPad);
        const hw = Math.floor(w / 2);
        const hh = Math.floor(usableH / 2);
        return [
          { id: 'iso', title: 'ISO 3D · ORBIT', x: 0, y: topPad, w: hw, h: hh, shiftY: 0, yaw: state.yaw, pitch: state.pitch, zoom: state.zoom * 0.90, ortho: false, interactive: true },
          { id: 'front', title: 'SOUTH ELEVATION (FRONT)', x: hw, y: topPad, w: w - hw, h: hh, shiftY: 0, yaw: 0, pitch: 0.001, zoom: state.zoom * 0.86, ortho: true, interactive: false },
          { id: 'side', title: 'EAST ELEVATION (SIDE)', x: 0, y: topPad + hh, w: hw, h: usableH - hh, shiftY: 0, yaw: Math.PI * 0.5, pitch: 0.001, zoom: state.zoom * 0.86, ortho: true, interactive: false },
          { id: 'plan', title: 'FLOOR PLAN (TOP-DOWN)', x: hw, y: topPad + hh, w: w - hw, h: usableH - hh, shiftY: 0, yaw: 0, pitch: Math.PI * 0.5 - 0.0005, zoom: state.zoom * 0.86, ortho: true, interactive: false },
        ];
      }
      const ortho = state.viewMode === 'front' || state.viewMode === 'plan';
      // Shift building gently upward so it sits centered above the floating bottom Floor Slice dock
      const shiftY = callbacks.cleanThumb ? 0 : -Math.min(28, Math.round(h * 0.032));
      return [
        { id: state.viewMode, title: null, x: 0, y: 0, w, h, shiftY, yaw: state.yaw, pitch: state.pitch, zoom: callbacks.cleanThumb ? 1.24 : state.zoom, ortho, interactive: true },
      ];
    }

    function getScaleFigureAnchor() {
      const b = state.bounds;
      const gridY = Math.min(0, b.minY);
      const hx = b.maxX + Math.max(1.2, Math.min(2.8, b.width * 0.08));
      const hz = b.maxZ - Math.min(1.0, b.depth * 0.15);
      const figH = 1.80 / Math.max(0.25, Math.min(3.0, state.visualScale || 1.0));
      return { hx, gridY, hz, figH };
    }

    function buildHumanFigureGeometry(hx, baseY, hz, H) {
      const triPts = [];
      const edgePts = [];
      const ringPts = [];

      const pushBox = (cx, y0, y1, sx, sz) => {
        const x0 = cx - sx * 0.5, x1 = cx + sx * 0.5;
        const z0 = hz - sz * 0.5, z1 = hz + sz * 0.5;
        const v = [
          [x0, y0, z0], [x1, y0, z0], [x1, y0, z1], [x0, y0, z1],
          [x0, y1, z0], [x1, y1, z0], [x1, y1, z1], [x0, y1, z1],
        ];
        const tris = [
          0, 1, 2,  0, 2, 3,
          4, 7, 6,  4, 6, 5,
          3, 2, 6,  3, 6, 7,
          1, 0, 4,  1, 4, 5,
          2, 1, 5,  2, 5, 6,
          0, 3, 7,  0, 7, 4,
        ];
        for (let i = 0; i < tris.length; i++) {
          const p = v[tris[i]];
          triPts.push(p[0], p[1], p[2]);
        }
        const edges = [
          0, 1, 1, 2, 2, 3, 3, 0,
          4, 5, 5, 6, 6, 7, 7, 4,
          0, 4, 1, 5, 2, 6, 3, 7,
        ];
        for (let i = 0; i < edges.length; i++) {
          const p = v[edges[i]];
          edgePts.push(p[0], p[1], p[2]);
        }
      };

      // Clean 1.80 m (5'11") architectural human mannequin (6 boxes = 72 triangles)
      pushBox(hx - 0.064 * H, baseY,             baseY + 0.465 * H, 0.068 * H, 0.082 * H); // left leg
      pushBox(hx + 0.064 * H, baseY,             baseY + 0.465 * H, 0.068 * H, 0.082 * H); // right leg
      pushBox(hx,             baseY + 0.455 * H, baseY + 0.830 * H, 0.206 * H, 0.112 * H); // torso
      pushBox(hx - 0.142 * H, baseY + 0.450 * H, baseY + 0.812 * H, 0.052 * H, 0.064 * H); // left arm
      pushBox(hx + 0.142 * H, baseY + 0.450 * H, baseY + 0.812 * H, 0.052 * H, 0.064 * H); // right arm
      pushBox(hx,             baseY + 0.852 * H, baseY + 1.000 * H, 0.112 * H, 0.120 * H); // head

      // Subtle circular ground contact ring beneath feet
      const ringSegs = 20;
      const ringR = 0.24 * H;
      const ringY = baseY + 0.005;
      for (let i = 0; i < ringSegs; i++) {
        const a0 = (Math.PI * 2 * i) / ringSegs;
        const a1 = (Math.PI * 2 * (i + 1)) / ringSegs;
        ringPts.push(
          hx + Math.cos(a0) * ringR, ringY, hz + Math.sin(a0) * ringR,
          hx + Math.cos(a1) * ringR, ringY, hz + Math.sin(a1) * ringR
        );
      }
      return { triPts, edgePts, ringPts };
    }

    function drawGLSubView(vp, cam, sliceVal, sliceActive) {
      const dpr = state.dpr;
      const gx = Math.round(vp.x * dpr);
      const gw = Math.round(vp.w * dpr);
      const gh = Math.round(vp.h * dpr);
      const gy = glCanvas.height - Math.round((vp.y + vp.h) * dpr);

      gl.viewport(gx, gy, gw, gh);
      gl.scissor(gx, gy, gw, gh);
      gl.enable(gl.SCISSOR_TEST);
      gl.clearColor(0, 0, 0, 0);
      gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);

      const fPx = Math.min(gw, gh) * 0.92 * cam.zoom;
      const ndcShiftY = (-(vp.shiftY || 0) * 2.0) / Math.max(1, vp.h);

      const setCommonUniforms = (u) => {
        gl.uniform3f(u.uPivot, state.pivot[0], state.pivot[1], state.pivot[2]);
        gl.uniform3f(u.uRight, cam.right[0], cam.right[1], cam.right[2]);
        gl.uniform3f(u.uUp, cam.up[0], cam.up[1], cam.up[2]);
        gl.uniform3f(u.uForward, cam.forward[0], cam.forward[1], cam.forward[2]);
        gl.uniform1f(u.uD, state.D);
        gl.uniform1f(u.uF, fPx);
        gl.uniform1f(u.uW, gw);
        gl.uniform1f(u.uH, gh);
        gl.uniform1f(u.uR, state.R);
        gl.uniform1f(u.uOrtho, cam.ortho ? 1.0 : 0.0);
        gl.uniform1f(u.uNdcShiftY, ndcShiftY);
      };

      gl.enable(gl.DEPTH_TEST);
      gl.depthFunc(gl.LEQUAL);
      gl.disable(gl.CULL_FACE);

      // 0. Depth-tested blueprint CAD ground grid
      if (state.meshes.length > 0) {
        const b = state.bounds;
        const gridY = Math.min(0, b.minY) - 0.01;
        const pad = Math.max(2.5, Math.max(b.width, b.depth) * 0.30);
        const step = Math.max(2, Math.round(Math.max(b.width, b.depth) / 10));
        const gx0 = Math.floor((b.minX - pad) / step) * step;
        const gx1 = Math.ceil((b.maxX + pad) / step) * step;
        const gz0 = Math.floor((b.minZ - pad) / step) * step;
        const gz1 = Math.ceil((b.maxZ + pad) / step) * step;
        const gridPts = [];
        for (let x = gx0; x <= gx1 + 0.001; x += step) gridPts.push(x, gridY, gz0, x, gridY, gz1);
        for (let z = gz0; z <= gz1 + 0.001; z += step) gridPts.push(gx0, gridY, z, gx1, gridY, z);

        gl.useProgram(progPlane);
        setCommonUniforms(uPlane);
        gl.uniform4f(uPlane.uColor, 0.22, 0.74, 0.97, 0.13);
        gl.bindBuffer(gl.ARRAY_BUFFER, vboPlane);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(gridPts), gl.DYNAMIC_DRAW);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 12, 0);
        gl.enableVertexAttribArray(0);
        disableSolidExtraAttribs();
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.drawArrays(gl.LINES, 0, gridPts.length / 3);
      }

      // 1. Opaque CAD solids with procedural architectural surface shaders
      gl.useProgram(progSolid);
      setCommonUniforms(uSolid);
      gl.uniform1f(uSolid.uSliceY, sliceVal);
      gl.uniform1f(uSolid.uSliceActive, sliceActive ? 1.0 : 0.0);
      gl.uniform1f(uSolid.uWarmGlow, state.warmGlow ? 1.0 : 0.0);
      gl.uniform3f(uSolid.uModelCenter, state.defaultPivot[0], state.defaultPivot[1], state.defaultPivot[2]);
      gl.uniform1f(uSolid.uModelRadius, Math.max(2.0, state.R));
      gl.uniform1f(uSolid.uMinY, state.bounds.minY);
      gl.uniform1f(uSolid.uMaxY, state.bounds.maxY);
      gl.disable(gl.BLEND);
      gl.depthMask(true);
      if (opaqueCount > 0) {
        bindSolidAttribs(vboOpaque);
        gl.drawArrays(gl.TRIANGLES, 0, opaqueCount);
      }

      // 1.5. 1.80 m Architectural Human Scale Reference Figure (depth-tested against building & grid)
      if (state.showScaleFigure && state.meshes.length > 0) {
        const { hx, gridY, hz, figH } = getScaleFigureAnchor();
        const fig = buildHumanFigureGeometry(hx, gridY, hz, figH);

        gl.useProgram(progPlane);
        setCommonUniforms(uPlane);
        gl.bindBuffer(gl.ARRAY_BUFFER, vboPlane);
        disableSolidExtraAttribs();
        gl.enableVertexAttribArray(0);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 12, 0);

        // Solid vivid cyan-mint (#34D399) mannequin
        gl.disable(gl.BLEND);
        gl.depthMask(true);
        gl.uniform4f(uPlane.uColor, 0.204, 0.827, 0.600, 1.0);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(fig.triPts), gl.DYNAMIC_DRAW);
        gl.drawArrays(gl.TRIANGLES, 0, fig.triPts.length / 3);

        // Crisp architectural crease lines on mannequin boxes
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.uniform4f(uPlane.uColor, 0.024, 0.306, 0.231, 0.68);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(fig.edgePts), gl.DYNAMIC_DRAW);
        gl.drawArrays(gl.LINES, 0, fig.edgePts.length / 3);

        // Subtle glowing ground contact ring at feet
        gl.uniform4f(uPlane.uColor, 0.204, 0.827, 0.600, 0.72);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(fig.ringPts), gl.DYNAMIC_DRAW);
        gl.drawArrays(gl.LINES, 0, fig.ringPts.length / 3);

        gl.useProgram(progSolid);
      }

      // 2. Glazing (procedural 2x3 historic muntins + warm tungsten glow)
      if (glassCount > 0) {
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        bindSolidAttribs(vboGlass);
        gl.drawArrays(gl.TRIANGLES, 0, glassCount);
      }

      // 3. Translucent warm amber floor-slice plane at Y = uSliceY
      if (sliceActive && state.meshes.length > 0) {
        const b = state.bounds;
        const pad = 0.75;
        const sy = state.sliceY;
        const quad = new Float32Array([
          b.minX - pad, sy, b.minZ - pad,
          b.maxX + pad, sy, b.minZ - pad,
          b.maxX + pad, sy, b.maxZ + pad,
          b.minX - pad, sy, b.minZ - pad,
          b.maxX + pad, sy, b.maxZ + pad,
          b.minX - pad, sy, b.maxZ + pad,
        ]);
        gl.useProgram(progPlane);
        setCommonUniforms(uPlane);
        gl.uniform4f(uPlane.uColor, 0.96, 0.62, 0.04, 0.14);
        gl.bindBuffer(gl.ARRAY_BUFFER, vboPlane);
        gl.bufferData(gl.ARRAY_BUFFER, quad, gl.DYNAMIC_DRAW);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 12, 0);
        gl.enableVertexAttribArray(0);
        disableSolidExtraAttribs();
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.drawArrays(gl.TRIANGLES, 0, 6);
      }

      gl.depthMask(true);
      gl.disable(gl.BLEND);
      gl.disable(gl.SCISSOR_TEST);
    }

    function drawArrowLine(p0, p1, color) {
      ctx.strokeStyle = color;
      ctx.fillStyle = color;
      ctx.lineWidth = 1.25;
      ctx.beginPath();
      ctx.moveTo(p0.x, p0.y);
      ctx.lineTo(p1.x, p1.y);
      ctx.stroke();
      const dx = p1.x - p0.x, dy = p1.y - p0.y;
      const len = Math.hypot(dx, dy);
      if (len < 18) return;
      const ux = dx / len, uy = dy / len;
      const head = 6, wid = 3.2;
      for (const [tip, dir] of [[p0, 1], [p1, -1]]) {
        ctx.beginPath();
        ctx.moveTo(tip.x, tip.y);
        ctx.lineTo(tip.x + ux * head * dir - uy * wid, tip.y + uy * head * dir + ux * wid);
        ctx.lineTo(tip.x + ux * head * dir + uy * wid, tip.y + uy * head * dir - ux * wid);
        ctx.closePath();
        ctx.fill();
      }
    }

    function drawDimPill(text, x, y, align = 'center') {
      ctx.font = '600 10.5px ui-monospace, monospace';
      const tw = ctx.measureText(text).width + 10;
      const th = 17;
      let bx = x - tw * 0.5;
      if (align === 'left') bx = x;
      else if (align === 'right') bx = x - tw;
      const by = y - th * 0.5;
      ctx.fillStyle = 'rgba(9, 14, 26, 0.80)';
      ctx.strokeStyle = 'rgba(56, 189, 248, 0.35)';
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.roundRect(bx, by, tw, th, 4);
      ctx.fill();
      ctx.stroke();
      ctx.fillStyle = '#7DD3FC';
      ctx.textAlign = 'left';
      ctx.fillText(text, bx + 5, by + 12);
      return { x: bx, y: by, w: tw, h: th };
    }

    function drawOverlaySubView(vp, cam, sliceActive, showDims) {
      ctx.save();
      ctx.beginPath();
      ctx.rect(vp.x, vp.y, vp.w, vp.h);
      ctx.clip();

      const b = state.bounds;
      const gridY = Math.min(0, b.minY);

      if (sliceActive) {
        const sp = 0.75;
        const corners = [
          [b.minX - sp, state.sliceY, b.minZ - sp],
          [b.maxX + sp, state.sliceY, b.minZ - sp],
          [b.maxX + sp, state.sliceY, b.maxZ + sp],
          [b.minX - sp, state.sliceY, b.maxZ + sp],
        ].map(p => projectPoint(p, vp, cam));

        ctx.strokeStyle = '#F59E0B';
        ctx.lineWidth = 2.0;
        ctx.beginPath();
        ctx.moveTo(corners[0].x, corners[0].y);
        for (let i = 1; i < 4; i++) ctx.lineTo(corners[i].x, corners[i].y);
        ctx.closePath();
        ctx.stroke();

        if (showDims) {
          const midFront = projectPoint([(b.minX + b.maxX) * 0.5, state.sliceY, b.minZ - sp], vp, cam);
          const label = `Floor Slice Y = ${state.sliceY.toFixed(2)} m`;
          ctx.font = '600 11px ui-monospace, monospace';
          const tw = ctx.measureText(label).width + 14;
          const lx = Math.max(vp.x + 12, Math.min(vp.x + vp.w - tw - 12, midFront.x - tw * 0.5));
          const ly = Math.max(vp.y + 72, Math.min(vp.y + vp.h - 118, midFront.y - 12));
          ctx.fillStyle = 'rgba(11, 17, 32, 0.90)';
          ctx.strokeStyle = 'rgba(245, 158, 11, 0.90)';
          ctx.lineWidth = 1;
          ctx.beginPath();
          ctx.roundRect(lx, ly - 12, tw, 20, 5);
          ctx.fill();
          ctx.stroke();
          ctx.fillStyle = '#F59E0B';
          ctx.fillText(label, lx + 7, ly + 2);
        }
      }

      // Metric dimension callouts (W, D, H) in single-viewport mode
      const dimRects = [];
      if (showDims && state.ir) {
        const env = state.ir.envelope || {};
        const vs = Math.max(0.25, Math.min(3.0, state.visualScale || 1.0));
        const W = (env.widthM || b.width) * vs;
        const D = (env.depthM || b.depth) * vs;
        const H = Math.max(env.ridgeHeightM || 0, b.maxY) * vs;
        const dimOff = Math.max(1.2, Math.min(2.6, Math.max(b.width, b.depth) * 0.08));

        // Width along South (+Z) front
        const w0 = projectPoint([b.minX, gridY, b.maxZ + dimOff], vp, cam);
        const w1 = projectPoint([b.maxX, gridY, b.maxZ + dimOff], vp, cam);
        drawArrowLine(w0, w1, 'rgba(56, 189, 248, 0.85)');
        dimRects.push(drawDimPill(`${W.toFixed(2)} m length`, (w0.x + w1.x) * 0.5, (w0.y + w1.y) * 0.5 + 14, 'center'));

        // Depth along East (+X) side
        if (state.viewMode !== 'front') {
          const d0 = projectPoint([b.maxX + dimOff, gridY, b.maxZ], vp, cam);
          const d1 = projectPoint([b.maxX + dimOff, gridY, b.minZ], vp, cam);
          drawArrowLine(d0, d1, 'rgba(56, 189, 248, 0.85)');
          dimRects.push(drawDimPill(`${D.toFixed(2)} m span`, (d0.x + d1.x) * 0.5 + 10, (d0.y + d1.y) * 0.5, 'left'));
        }

        // Height along East-North corner
        if (state.viewMode !== 'plan') {
          const h0 = projectPoint([b.maxX + dimOff, 0, b.minZ], vp, cam);
          const h1 = projectPoint([b.maxX + dimOff, b.maxY, b.minZ], vp, cam);
          drawArrowLine(h0, h1, 'rgba(56, 189, 248, 0.85)');
          const hLbl = `${H.toFixed(2)} m height`;
          const rightX = Math.max(h0.x, h1.x) + 10;
          const align = (rightX + 95 <= vp.x + vp.w - 10) ? 'left' : 'right';
          dimRects.push(drawDimPill(hLbl, align === 'left' ? rightX : Math.min(h0.x, h1.x) - 10, (h0.y + h1.y) * 0.5, align));
        }
      }

      // 1.80 m (5'11") vertical tick + pill label above human scale reference figure
      if (state.showScaleFigure && !callbacks.cleanThumb && state.meshes.length > 0) {
        const { hx, gridY: figY, hz, figH } = getScaleFigureAnchor();
        const pFoot = projectPoint([hx, figY, hz], vp, cam);
        const pHead = projectPoint([hx, figY + figH, hz], vp, cam);
        const tickDx = Math.max(0.24 * figH, 0.22);
        const t0 = projectPoint([hx + tickDx, figY, hz], vp, cam);
        const t1 = projectPoint([hx + tickDx, figY + figH, hz], vp, cam);
        const tickSpan = Math.hypot(t1.x - t0.x, t1.y - t0.y);

        if (tickSpan >= 5) {
          ctx.strokeStyle = 'rgba(52, 211, 153, 0.90)';
          ctx.lineWidth = 1.35;
          ctx.beginPath();
          ctx.moveTo(t0.x, t0.y);
          ctx.lineTo(t1.x, t1.y);
          ctx.moveTo(t0.x - 3.5, t0.y);
          ctx.lineTo(t0.x + 3.5, t0.y);
          ctx.moveTo(t1.x - 3.5, t1.y);
          ctx.lineTo(t1.x + 3.5, t1.y);
          ctx.stroke();
        }

        const label = state.viewMode === '4-quad' ? '1.8 m' : "1.8 m (5'11\")";
        ctx.font = '600 10px ui-monospace, monospace';
        const tw = ctx.measureText(label).width + 10;
        const th = 16;
        const topY = Math.min(pHead.y, pFoot.y);
        const lx = Math.max(vp.x + 8, Math.min(vp.x + vp.w - tw - 8, pHead.x - tw * 0.5));
        let ly = Math.max(vp.y + 8, Math.min(vp.y + vp.h - th - 8, topY - th - 7));
        // Avoid overlapping any nearby W/D/H dimension pill
        for (const r of dimRects) {
          const hitX = lx < r.x + r.w + 4 && lx + tw + 4 > r.x;
          const hitY = ly < r.y + r.h + 4 && ly + th + 4 > r.y;
          if (hitX && hitY) {
            ly = Math.max(vp.y + 8, r.y - th - 6);
          }
        }
        ctx.fillStyle = 'rgba(6, 18, 28, 0.88)';
        ctx.strokeStyle = 'rgba(52, 211, 153, 0.72)';
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.roundRect(lx, ly, tw, th, 4);
        ctx.fill();
        ctx.stroke();
        ctx.fillStyle = '#6EE7B7';
        ctx.textAlign = 'left';
        ctx.fillText(label, lx + 5, ly + 11.5);
      }

      // 4-Quad sub-viewport corner label
      if (vp.title) {
        const title = vp.id === 'plan' && sliceActive
          ? `FLOOR PLAN · Y = ${state.sliceY.toFixed(2)} m`
          : vp.title;
        ctx.font = '600 10px ui-monospace, monospace';
        const tw = ctx.measureText(title).width + 14;
        ctx.fillStyle = 'rgba(11, 17, 32, 0.86)';
        ctx.strokeStyle = '#24324A';
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.roundRect(vp.x + 10, vp.y + 8, tw, 20, 4);
        ctx.fill();
        ctx.stroke();
        ctx.fillStyle = vp.id === 'iso' ? '#38BDF8' : '#CBD5E1';
        ctx.fillText(title, vp.x + 17, vp.y + 21);
      }

      ctx.restore();
    }

    function drawAxisGizmo() {
      state.gizmoHits = [];
      if (state.viewMode === '4-quad') return;
      // Positioned cleanly beneath top-right floating view/lighting toolbar
      const gx = state.cssW - 48, gy = 98, len = 23;
      const cam = getCameraBasis(state.yaw, state.pitch);
      ctx.save();
      ctx.fillStyle = 'rgba(11, 17, 32, 0.78)';
      ctx.strokeStyle = 'rgba(56, 189, 248, 0.25)';
      ctx.lineWidth = 1;
      ctx.beginPath(); ctx.arc(gx, gy, 32, 0, Math.PI * 2); ctx.fill(); ctx.stroke();

      const projAxis = (vx, vy, vz) => ({
        x: vx * cam.right[0] + vy * cam.right[1] + vz * cam.right[2],
        y: vx * cam.up[0] + vy * cam.up[1] + vz * cam.up[2],
        z: vx * cam.forward[0] + vy * cam.forward[1] + vz * cam.forward[2],
      });
      const axes = [
        { id: 'E', lbl: 'E', col: '#F87171', v: projAxis(1, 0, 0), mode: 'iso', yaw: Math.PI * 0.5, pitch: 0.02 },
        { id: 'Y', lbl: 'Y', col: '#10B981', v: projAxis(0, 1, 0), mode: 'plan', yaw: 0, pitch: Math.PI * 0.5 - 0.001 },
        { id: 'S', lbl: 'S', col: '#38BDF8', v: projAxis(0, 0, 1), mode: 'front', yaw: 0, pitch: 0.001 },
      ].sort((a, b) => b.v.z - a.v.z);

      for (const a of axes) {
        const ex = gx + a.v.x * len, ey = gy - a.v.y * len;
        ctx.strokeStyle = a.col; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(gx, gy); ctx.lineTo(ex, ey); ctx.stroke();
        ctx.fillStyle = a.col;
        ctx.beginPath(); ctx.arc(ex, ey, 4.2, 0, Math.PI * 2); ctx.fill();
        ctx.font = 'bold 10px ui-monospace, monospace';
        ctx.fillText(a.lbl, ex + (a.v.x >= 0 ? 6 : -13), ey + (a.v.y >= 0 ? -3 : 11));
        state.gizmoHits.push({ x: ex, y: ey, id: a.id, yaw: a.yaw, pitch: a.pitch, mode: a.mode });
      }
      ctx.restore();
    }

    function render() {
      const w = state.cssW, h = state.cssH;
      if (w < 10 || h < 10) return;
      ctx.setTransform(state.dpr, 0, 0, state.dpr, 0, 0);
      ctx.clearRect(0, 0, w, h);

      if (glActive) {
        gl.disable(gl.SCISSOR_TEST);
        gl.viewport(0, 0, glCanvas.width, glCanvas.height);
        gl.clearColor(0, 0, 0, 0);
        gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
      }

      const sliceActive = Number.isFinite(state.sliceY) && state.sliceY < state.bounds.maxY - 0.05;
      const sliceVal = sliceActive ? state.sliceY : 1e6;
      const vps = getActiveViewports();

      for (const vp of vps) {
        const cam = { ...getCameraBasis(vp.yaw, vp.pitch), zoom: vp.zoom, ortho: vp.ortho };
        if (glActive) drawGLSubView(vp, cam, sliceVal, sliceActive);
        if (!callbacks.cleanThumb) drawOverlaySubView(vp, cam, sliceActive, state.viewMode !== '4-quad');
      }

      if (callbacks.cleanThumb) return;

      if (state.viewMode === '4-quad' && vps.length === 4) {
        const topY = vps[0].y;
        const botY = vps[2].y + vps[2].h;
        const midX = vps[1].x;
        const midY = vps[2].y;
        ctx.strokeStyle = 'rgba(56, 189, 248, 0.25)';
        ctx.lineWidth = 1.25;
        ctx.beginPath();
        ctx.moveTo(midX + 0.5, topY); ctx.lineTo(midX + 0.5, botY);
        ctx.moveTo(0, midY + 0.5); ctx.lineTo(w, midY + 0.5);
        ctx.moveTo(0, topY + 0.5); ctx.lineTo(w, topY + 0.5);
        ctx.moveTo(0, botY + 0.5); ctx.lineTo(w, botY + 0.5);
        ctx.stroke();
      } else {
        drawAxisGizmo();
      }
    }

    function resize() {
      const rect = container.getBoundingClientRect();
      const w = Math.max(120, Math.floor(rect.width));
      const h = Math.max(120, Math.floor(rect.height));
      const dpr = Math.min(2, window.devicePixelRatio || 1);
      state.cssW = w;
      state.cssH = h;
      state.dpr = dpr;
      glCanvas.width = Math.round(w * dpr);
      glCanvas.height = Math.round(h * dpr);
      overlayCanvas.width = Math.round(w * dpr);
      overlayCanvas.height = Math.round(h * dpr);
      render();
    }

    function pickElementAt(cssX, cssY) {
      const vps = getActiveViewports();
      const vp = vps.find(v => cssX >= v.x && cssX <= v.x + v.w && cssY >= v.y && cssY <= v.y + v.h);
      if (!vp) return null;
      const cam = getCameraBasis(vp.yaw, vp.pitch);
      const f = Math.min(vp.w, vp.h) * 0.92 * vp.zoom;
      const px = cssX - (vp.x + vp.w * 0.5);
      const py = (vp.y + vp.h * 0.5 + (vp.shiftY || 0)) - cssY;
      let rayO, rayD;
      if (vp.ortho) {
        const s = f / Math.max(0.5, state.D);
        const u = px / s, v = py / s;
        rayO = [
          state.pivot[0] + cam.camDir[0] * state.D + cam.right[0] * u + cam.up[0] * v,
          state.pivot[1] + cam.camDir[1] * state.D + cam.right[1] * u + cam.up[1] * v,
          state.pivot[2] + cam.camDir[2] * state.D + cam.right[2] * u + cam.up[2] * v,
        ];
        rayD = cam.forward;
      } else {
        rayO = [
          state.pivot[0] + cam.camDir[0] * state.D,
          state.pivot[1] + cam.camDir[1] * state.D,
          state.pivot[2] + cam.camDir[2] * state.D,
        ];
        const u = px / f, v = py / f;
        const dx = cam.forward[0] + cam.right[0] * u + cam.up[0] * v;
        const dy = cam.forward[1] + cam.right[1] * u + cam.up[1] * v;
        const dz = cam.forward[2] + cam.right[2] * u + cam.up[2] * v;
        const dl = Math.hypot(dx, dy, dz) || 1;
        rayD = [dx / dl, dy / dl, dz / dl];
      }

      const sliceMax = Number.isFinite(state.sliceY) ? state.sliceY + 0.01 : 1e9;
      let bestT = Infinity, bestEl = null;
      const EPS = 1e-6;

      for (const m of state.meshes) {
        const verts = m.vertices, idx = m.indices;
        for (let i = 0; i < idx.length; i += 3) {
          const v0 = verts[idx[i]], v1 = verts[idx[i + 1]], v2 = verts[idx[i + 2]];
          const e1x = v1[0] - v0[0], e1y = v1[1] - v0[1], e1z = v1[2] - v0[2];
          const e2x = v2[0] - v0[0], e2y = v2[1] - v0[1], e2z = v2[2] - v0[2];
          const pxv = rayD[1] * e2z - rayD[2] * e2y;
          const pyv = rayD[2] * e2x - rayD[0] * e2z;
          const pzv = rayD[0] * e2y - rayD[1] * e2x;
          const det = e1x * pxv + e1y * pyv + e1z * pzv;
          if (Math.abs(det) < EPS) continue;
          const invDet = 1.0 / det;
          const tx = rayO[0] - v0[0], ty = rayO[1] - v0[1], tz = rayO[2] - v0[2];
          const u = (tx * pxv + ty * pyv + tz * pzv) * invDet;
          if (u < 0 || u > 1) continue;
          const qx = ty * e1z - tz * e1y;
          const qy = tz * e1x - tx * e1z;
          const qz = tx * e1y - ty * e1x;
          const v = (rayD[0] * qx + rayD[1] * qy + rayD[2] * qz) * invDet;
          if (v < 0 || u + v > 1) continue;
          const t = (e2x * qx + e2y * qy + e2z * qz) * invDet;
          if (t > 0.05 && t < bestT) {
            const hitY = rayO[1] + rayD[1] * t;
            if (hitY <= sliceMax) {
              bestT = t;
              bestEl = m.element;
            }
          }
        }
      }
      return bestEl;
    }

    let drag = null;
    overlayCanvas.addEventListener('contextmenu', e => e.preventDefault());
    overlayCanvas.addEventListener('pointerdown', (e) => {
      overlayCanvas.setPointerCapture(e.pointerId);
      const rect = overlayCanvas.getBoundingClientRect();
      drag = {
        id: e.pointerId,
        startX: e.clientX - rect.left,
        startY: e.clientY - rect.top,
        lastX: e.clientX,
        lastY: e.clientY,
        pan: e.button === 2 || e.shiftKey,
        moved: false,
      };
    });
    overlayCanvas.addEventListener('pointermove', (e) => {
      if (!drag || drag.id !== e.pointerId) return;
      const dx = e.clientX - drag.lastX;
      const dy = e.clientY - drag.lastY;
      drag.lastX = e.clientX;
      drag.lastY = e.clientY;
      if (Math.hypot(dx, dy) > 1.5) drag.moved = true;

      if (drag.pan) {
        const cam = getCameraBasis(state.yaw, state.pitch);
        const scale = state.D / (Math.min(state.cssW, state.cssH) * 0.92 * state.zoom);
        state.pivot[0] -= (cam.right[0] * dx - cam.up[0] * dy) * scale;
        state.pivot[1] -= (cam.right[1] * dx - cam.up[1] * dy) * scale;
        state.pivot[2] -= (cam.right[2] * dx - cam.up[2] * dy) * scale;
      } else {
        if (state.viewMode === 'front' || state.viewMode === 'plan') {
          state.viewMode = 'iso';
          callbacks.onViewModeChange?.('iso');
        }
        state.yaw -= dx * 0.0085;
        state.pitch = Math.max(-1.48, Math.min(1.55, state.pitch + dy * 0.0085));
      }
      render();
    });
    overlayCanvas.addEventListener('pointerup', (e) => {
      if (!drag || drag.id !== e.pointerId) return;
      const wasMoved = drag.moved;
      const rect = overlayCanvas.getBoundingClientRect();
      const cx = e.clientX - rect.left;
      const cy = e.clientY - rect.top;
      drag = null;

      if (!wasMoved) {
        for (const g of state.gizmoHits) {
          if (Math.hypot(cx - g.x, cy - g.y) <= 13) {
            state.yaw = g.yaw;
            state.pitch = g.pitch;
            state.viewMode = g.mode;
            callbacks.onViewModeChange?.(g.mode);
            render();
            return;
          }
        }
        const hit = pickElementAt(cx, cy);
        state.selectedId = hit ? hit.id : null;
        rebuildBuffers();
        render();
        callbacks.onSelectElement?.(hit);
      }
    });
    overlayCanvas.addEventListener('wheel', (e) => {
      e.preventDefault();
      const factor = e.deltaY > 0 ? 0.91 : 1.10;
      state.zoom = Math.max(0.42, Math.min(4.5, state.zoom * factor));
      render();
    }, { passive: false });

    const ro = new ResizeObserver(resize);
    ro.observe(container);

    function setModel(ir, meshes) {
      state.ir = ir;
      state.meshes = meshes;
      state.bounds = window.ArchTwinGeometry.computeBounds(meshes);
      const b = state.bounds;
      state.defaultPivot = [(b.minX + b.maxX) * 0.5, (b.minY + b.maxY) * 0.5, (b.minZ + b.maxZ) * 0.5];
      state.pivot = [...state.defaultPivot];
      state.R = Math.max(Math.hypot(b.width, b.height, b.depth) * 0.52, 2.5);
      state.D = Math.max(8.5, state.R * 2.12);
      state.selectedId = null;
      state.isolatedMaterial = null;
      state.sliceY = b.maxY + 0.5;
      setViewMode(state.viewMode === '4-quad' ? '4-quad' : 'iso', false);
      rebuildBuffers();
      resize();
    }

    function setViewMode(mode, notify = false) {
      const m = (mode || 'iso').toLowerCase();
      state.viewMode = m;
      state.pivot = [...state.defaultPivot];
      if (m === 'iso') {
        state.yaw = 0.62;
        state.pitch = 0.42;
        state.zoom = 1.04;
      } else if (m === 'front') {
        state.yaw = 0;
        state.pitch = 0.001;
        state.zoom = 1.08;
      } else if (m === 'plan') {
        state.yaw = 0;
        state.pitch = Math.PI * 0.5 - 0.0005;
        state.zoom = 1.08;
      } else if (m === '4-quad') {
        state.yaw = 0.62;
        state.pitch = 0.42;
        state.zoom = 1.18;
      }
      if (notify) callbacks.onViewModeChange?.(m);
      render();
    }

    function setSliceY(y) {
      state.sliceY = Number.isFinite(y) ? y : state.bounds.maxY + 0.5;
      render();
    }

    function setWarmGlow(enabled) {
      state.warmGlow = Boolean(enabled);
      render();
    }

    function setScaleFigure(enabled) {
      state.showScaleFigure = Boolean(enabled);
      render();
    }

    function setVisualScale(mult) {
      const v = Number(mult);
      state.visualScale = Number.isFinite(v) ? Math.max(0.25, Math.min(3.0, v)) : 1.0;
      render();
    }

    function setIsolatedMaterial(mat) {
      state.isolatedMaterial = mat || null;
      rebuildBuffers();
      render();
    }

    function clearSelection() {
      state.selectedId = null;
      rebuildBuffers();
      render();
    }

    return {
      isGlActive: () => glActive,
      setModel,
      setViewMode,
      setSliceY,
      setWarmGlow,
      setScaleFigure,
      setVisualScale,
      setIsolatedMaterial,
      clearSelection,
      render,
      resize,
      getState: () => ({
        glActive,
        viewMode: state.viewMode,
        sliceY: state.sliceY,
        warmGlow: state.warmGlow,
        showScaleFigure: state.showScaleFigure,
        visualScale: state.visualScale,
        bounds: state.bounds,
        isolatedMaterial: state.isolatedMaterial,
        selectedId: state.selectedId,
        elementCount: state.meshes.length,
        triangleCount: state.meshes.reduce((s, m) => s + m.indices.length / 3, 0),
        yaw: state.yaw,
        pitch: state.pitch,
        zoom: state.zoom,
      }),
    };
  }

  return { create };
})();
