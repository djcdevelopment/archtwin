// massing_gl.js — Right-handed Y-up (+X East, +Y Up, +Z South) watertight IR triangulator
// and WebGL2 fwidth() CAD floor-slicer with 4-Quad architectural sheet, picking, and E/Y/S gizmo.

window.ArchTwinGeometry = (() => {
  const MATERIAL_PALETTE = {
    timber: { r: 0.76, g: 0.59, b: 0.40, roughness: 0.78, metallic: 0.0, hex: '#C29666', label: 'Timber' },
    log: { r: 0.55, g: 0.37, b: 0.23, roughness: 0.85, metallic: 0.0, hex: '#8C5E3B', label: 'Hewn Log' },
    stone: { r: 0.58, g: 0.61, b: 0.65, roughness: 0.88, metallic: 0.0, hex: '#949CA6', label: 'Stone' },
    brick: { r: 0.66, g: 0.33, b: 0.25, roughness: 0.86, metallic: 0.0, hex: '#A85440', label: 'Brick' },
    concrete: { r: 0.67, g: 0.69, b: 0.71, roughness: 0.90, metallic: 0.0, hex: '#ABB0B5', label: 'Concrete' },
    shingle: { r: 0.32, g: 0.42, b: 0.52, roughness: 0.82, metallic: 0.0, hex: '#526B85', label: 'Shingle' },
    slate: { r: 0.24, g: 0.33, b: 0.44, roughness: 0.74, metallic: 0.05, hex: '#3D5470', label: 'Slate' },
    metal: { r: 0.48, g: 0.56, b: 0.64, roughness: 0.45, metallic: 0.55, hex: '#7A8FA3', label: 'Metal' },
    glass: { r: 0.55, g: 0.78, b: 0.88, roughness: 0.18, metallic: 0.10, hex: '#8CC7E0', label: 'Glazing' },
    hearth_masonry: { r: 0.74, g: 0.43, b: 0.31, roughness: 0.88, metallic: 0.0, hex: '#BD6E4F', label: 'Hearth Masonry' },
  };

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
          // Original tri (A,B,C): mask = [edgeBC, edgeCA, edgeAB]
          // Swapped tri (A,C,B): opposite A is CB (=BC), opposite C is BA (=AB), opposite B is AC (=CA)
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
    // 6 quad faces split into (a,b,c) + (a,c,d):
    // In (a,b,c): edgeBC=real(1), edgeCA=diag(0), edgeAB=real(1) -> [1,0,1]
    // In (a,c,d): edgeCD=real(1), edgeDA=real(1), edgeAC=diag(0) -> [1,1,0]
    const idx = [
      0, 1, 2,  0, 2, 3,
      4, 7, 6,  4, 6, 5,
      3, 2, 6,  3, 6, 7,
      1, 0, 4,  1, 4, 5,
      2, 1, 5,  2, 5, 6,
      0, 3, 7,  0, 7, 4,
    ];
    const masks = [];
    for (let f = 0; f < 6; f++) {
      masks.push([1, 0, 1], [1, 1, 0]);
    }
    ensureOutwardWinding(v, idx, masks);
    return { element: el, vertices: v, indices: idx, edgeMasks: masks };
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

    // Min cap (reversed: a, c, b)
    for (let i = 0; i < capTris.length; i += 3) {
      const a = capTris[i], b = capTris[i + 1], c = capTris[i + 2];
      idx.push(a, c, b);
      // Tri (a, c, b): opposite a is cb, opposite c is ba, opposite b is ac
      masks.push([isPolyBoundary(c, b) ? 1 : 0, isPolyBoundary(b, a) ? 1 : 0, isPolyBoundary(a, c) ? 1 : 0]);
    }
    // Max cap (a, b, c)
    for (let i = 0; i < capTris.length; i += 3) {
      const a = capTris[i], b = capTris[i + 1], c = capTris[i + 2];
      idx.push(n + a, n + b, n + c);
      masks.push([isPolyBoundary(b, c) ? 1 : 0, isPolyBoundary(c, a) ? 1 : 0, isPolyBoundary(a, b) ? 1 : 0]);
    }
    // Side quads: (i, j, n+j) and (i, n+j, n+i)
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
layout(location=4) in vec2 aMeta;
uniform vec3 uPivot, uRight, uUp, uForward;
uniform float uD, uF, uW, uH, uR, uOrtho;
out vec3 vNorm;
out vec3 vCol;
out vec3 vEdge;
out float vWorldY;
out vec2 vMeta;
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
    gl_Position = vec4(vx * (2.0 * s / uW), vy * (2.0 * s / uH), ndcZ, 1.0);
  } else {
    gl_Position = vec4(vx * (2.0 * uF / uW), vy * (2.0 * uF / uH), ((zf + zn) * dist - 2.0 * zf * zn) / (zf - zn), dist);
  }
  vNorm = aNorm;
  vCol = aCol;
  vEdge = aEdge;
  vWorldY = aPos.y;
  vMeta = aMeta;
}`;

  const FS_SOLID = `#version 300 es
precision highp float;
in vec3 vNorm;
in vec3 vCol;
in vec3 vEdge;
in float vWorldY;
in vec2 vMeta;
uniform float uSliceY;
uniform float uSliceActive;
out vec4 fragColor;
void main() {
  if (vWorldY > uSliceY) discard;
  vec3 n = normalize(gl_FrontFacing ? vNorm : -vNorm);
  vec3 keyL = normalize(vec3(0.54, 0.78, 0.34));
  vec3 fillL = normalize(vec3(-0.62, 0.38, -0.58));
  vec3 hemi = mix(vec3(0.24, 0.29, 0.37), vec3(0.48, 0.54, 0.62), n.y * 0.5 + 0.5);
  vec3 diff = max(dot(n, keyL), 0.0) * vec3(0.68, 0.64, 0.58)
            + max(dot(n, fillL), 0.0) * vec3(0.20, 0.27, 0.36);
  float spec = pow(max(dot(n, normalize(keyL + vec3(0.0, 0.42, 0.85))), 0.0), 26.0) * 0.11;
  vec3 fw = max(fwidth(vEdge), vec3(1e-4));
  vec3 d = vEdge / fw;
  float edge = 1.0 - smoothstep(0.55, 1.55, min(min(d.x, d.y), d.z));
  vec3 baseLit = clamp(vCol * (hemi + diff) + vec3(spec), 0.0, 1.0);
  if (!gl_FrontFacing) baseLit *= 0.82;
  // Blueprint CAD dark crease lines (plus subtle cyan highlight on selected)
  vec3 edgeCol = vMeta.y > 0.5 ? vec3(0.96, 0.62, 0.04) : vec3(0.05, 0.10, 0.17);
  vec3 col = mix(baseLit, edgeCol, edge * (vMeta.y > 0.5 ? 0.55 : 0.42));
  // Architectural section poché highlight right at the horizontal slice plane
  if (uSliceActive > 0.5) {
    float cutDist = uSliceY - vWorldY;
    if (cutDist >= 0.0 && cutDist < 0.075) {
      float band = 1.0 - smoothstep(0.0, 0.075, cutDist);
      col = mix(col, vec3(0.96, 0.62, 0.04), band * 0.85);
    }
  }
  fragColor = vec4(col, vMeta.x);
}`;

  const VS_PLANE = `#version 300 es
layout(location=0) in vec3 aPos;
uniform vec3 uPivot, uRight, uUp, uForward;
uniform float uD, uF, uW, uH, uR, uOrtho;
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
    gl_Position = vec4(vx * (2.0 * s / uW), vy * (2.0 * s / uH), ndcZ, 1.0);
  } else {
    gl_Position = vec4(vx * (2.0 * uF / uW), vy * (2.0 * uF / uH), ((zf + zn) * dist - 2.0 * zf * zn) / (zf - zn), dist);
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
        ['uPivot', 'uRight', 'uUp', 'uForward', 'uD', 'uF', 'uW', 'uH', 'uR', 'uOrtho', 'uSliceY', 'uSliceActive']
          .forEach(k => { uSolid[k] = gl.getUniformLocation(progSolid, k); });
        ['uPivot', 'uRight', 'uUp', 'uForward', 'uD', 'uF', 'uW', 'uH', 'uR', 'uOrtho', 'uColor']
          .forEach(k => { uPlane[k] = gl.getUniformLocation(progPlane, k); });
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
      isolatedMaterial: null,
      selectedId: null,
      gizmoHits: [],
      dpr: 1,
      cssW: 760,
      cssH: 480,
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
        y: vp.y + vp.h * 0.5 - vy * scale,
        depth: dist,
        scale,
      };
    }

    function rebuildBuffers() {
      if (!glActive) return;
      const opaqueVerts = [];
      const glassVerts = [];
      const dimCol = [0.09, 0.13, 0.21];
      const selCol = [0.99, 0.85, 0.42];
      const isoMat = state.isolatedMaterial ? state.isolatedMaterial.toLowerCase() : null;

      let idxSeed = 0;
      for (const m of state.meshes) {
        const el = m.element;
        const matKey = (el.material || 'timber').toLowerCase();
        const pal = window.ArchTwinGeometry.getMaterial(matKey);
        const isGlass = matKey === 'glass';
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
          // Subtle deterministic per-solid tonal variation so adjoining wall/stair segments read distinctly
          const jitter = 0.95 + (((idxSeed * 2654435761) >>> 0) % 11) * 0.01;
          col = [Math.min(1, pal.r * jitter), Math.min(1, pal.g * jitter), Math.min(1, pal.b * jitter)];
        }

        const alpha = isGlass ? (isoMat && !isIsoMatch ? 0.15 : 0.48) : 1.0;
        const selBoost = isSel ? 1.0 : 0.0;
        const target = isGlass ? glassVerts : opaqueVerts;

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

          const mk = masks ? masks[t / 3] : [1, 1, 1];
          const e0 = mk[0] ? 0.0 : 10.0; // edge opposite A (BC)
          const e1 = mk[1] ? 0.0 : 10.0; // edge opposite B (CA)
          const e2 = mk[2] ? 0.0 : 10.0; // edge opposite C (AB)

          // Vertex A: (1+e0, 0+e1, 0+e2)
          target.push(a[0], a[1], a[2], nx, ny, nz, col[0], col[1], col[2], 1 + e0, e1, e2, alpha, selBoost);
          // Vertex B: (0+e0, 1+e1, 0+e2)
          target.push(b[0], b[1], b[2], nx, ny, nz, col[0], col[1], col[2], e0, 1 + e1, e2, alpha, selBoost);
          // Vertex C: (0+e0, 0+e1, 1+e2)
          target.push(c[0], c[1], c[2], nx, ny, nz, col[0], col[1], col[2], e0, e1, 1 + e2, alpha, selBoost);
        }
        idxSeed++;
      }

      opaqueCount = opaqueVerts.length / 14;
      glassCount = glassVerts.length / 14;

      gl.bindBuffer(gl.ARRAY_BUFFER, vboOpaque);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(opaqueVerts), gl.STATIC_DRAW);
      gl.bindBuffer(gl.ARRAY_BUFFER, vboGlass);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(glassVerts), gl.STATIC_DRAW);
    }

    function bindSolidAttribs(vbo) {
      gl.bindBuffer(gl.ARRAY_BUFFER, vbo);
      const stride = 14 * 4;
      gl.vertexAttribPointer(0, 3, gl.FLOAT, false, stride, 0); gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(1, 3, gl.FLOAT, false, stride, 12); gl.enableVertexAttribArray(1);
      gl.vertexAttribPointer(2, 3, gl.FLOAT, false, stride, 24); gl.enableVertexAttribArray(2);
      gl.vertexAttribPointer(3, 3, gl.FLOAT, false, stride, 36); gl.enableVertexAttribArray(3);
      gl.vertexAttribPointer(4, 2, gl.FLOAT, false, stride, 48); gl.enableVertexAttribArray(4);
    }

    function getActiveViewports() {
      const w = state.cssW, h = state.cssH;
      if (state.viewMode === '4-quad') {
        const hw = Math.floor(w / 2), hh = Math.floor(h / 2);
        return [
          { id: 'iso', title: 'ISO 3D · ORBIT', x: 0, y: 0, w: hw, h: hh, yaw: state.yaw, pitch: state.pitch, zoom: state.zoom * 0.92, ortho: false, interactive: true },
          { id: 'front', title: 'SOUTH ELEVATION (FRONT)', x: hw, y: 0, w: w - hw, h: hh, yaw: 0, pitch: 0.001, zoom: state.zoom * 0.88, ortho: true, interactive: false },
          { id: 'side', title: 'EAST ELEVATION (SIDE)', x: 0, y: hh, w: hw, h: h - hh, yaw: Math.PI * 0.5, pitch: 0.001, zoom: state.zoom * 0.88, ortho: true, interactive: false },
          { id: 'plan', title: 'FLOOR PLAN (TOP-DOWN)', x: hw, y: hh, w: w - hw, h: h - hh, yaw: 0, pitch: Math.PI * 0.5 - 0.0005, zoom: state.zoom * 0.88, ortho: true, interactive: false },
        ];
      }
      const ortho = state.viewMode === 'front' || state.viewMode === 'plan';
      return [
        { id: state.viewMode, title: null, x: 0, y: 0, w, h, yaw: state.yaw, pitch: state.pitch, zoom: state.zoom, ortho, interactive: true },
      ];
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
      };

      gl.enable(gl.DEPTH_TEST);
      gl.depthFunc(gl.LEQUAL);
      gl.disable(gl.CULL_FACE);

      // 0. Depth-tested CAD blueprint ground grid at y = min(0, minY)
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
        for (let x = gx0; x <= gx1 + 0.001; x += step) {
          gridPts.push(x, gridY, gz0, x, gridY, gz1);
        }
        for (let z = gz0; z <= gz1 + 0.001; z += step) {
          gridPts.push(gx0, gridY, z, gx1, gridY, z);
        }
        gl.useProgram(progPlane);
        setCommonUniforms(uPlane);
        gl.uniform4f(uPlane.uColor, 0.22, 0.74, 0.97, 0.14);
        gl.bindBuffer(gl.ARRAY_BUFFER, vboPlane);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(gridPts), gl.DYNAMIC_DRAW);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 12, 0);
        gl.enableVertexAttribArray(0);
        gl.disableVertexAttribArray(1);
        gl.disableVertexAttribArray(2);
        gl.disableVertexAttribArray(3);
        gl.disableVertexAttribArray(4);
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.drawArrays(gl.LINES, 0, gridPts.length / 3);
      }

      // 1. Opaque CAD solids
      gl.useProgram(progSolid);
      setCommonUniforms(uSolid);
      gl.uniform1f(uSolid.uSliceY, sliceVal);
      gl.uniform1f(uSolid.uSliceActive, sliceActive ? 1.0 : 0.0);
      gl.disable(gl.BLEND);
      gl.depthMask(true);
      if (opaqueCount > 0) {
        bindSolidAttribs(vboOpaque);
        gl.drawArrays(gl.TRIANGLES, 0, opaqueCount);
      }

      // 2. Translucent glazing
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
        gl.disableVertexAttribArray(1);
        gl.disableVertexAttribArray(2);
        gl.disableVertexAttribArray(3);
        gl.disableVertexAttribArray(4);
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

    function drawOverlaySubView(vp, cam, sliceActive, showDims) {
      ctx.save();
      ctx.beginPath();
      ctx.rect(vp.x, vp.y, vp.w, vp.h);
      ctx.clip();

      const b = state.bounds;
      const gridY = Math.min(0, b.minY);

      // Warm amber cut-plane perimeter ring at Y = sliceY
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

        // Slice elevation tag only in single-viewport mode (4-Quad displays elevation in Plan corner badge)
        if (showDims) {
          const midFront = projectPoint([(b.minX + b.maxX) * 0.5, state.sliceY, b.minZ - sp], vp, cam);
          const label = `Floor Slice Y = ${state.sliceY.toFixed(2)} m`;
          ctx.font = '600 11px ui-monospace, monospace';
          const tw = ctx.measureText(label).width + 14;
          const lx = Math.max(vp.x + 10, Math.min(vp.x + vp.w - tw - 10, midFront.x - tw * 0.5));
          const ly = Math.max(vp.y + 24, Math.min(vp.y + vp.h - 24, midFront.y - 12));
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
      if (showDims && state.ir) {
        const env = state.ir.envelope || {};
        const W = env.widthM || b.width;
        const D = env.depthM || b.depth;
        const H = env.ridgeHeightM || b.maxY;
        const dimOff = 1.25;
        ctx.font = '600 11px ui-monospace, monospace';

        // Width along South (+Z) front
        const w0 = projectPoint([b.minX, gridY, b.maxZ + dimOff], vp, cam);
        const w1 = projectPoint([b.maxX, gridY, b.maxZ + dimOff], vp, cam);
        drawArrowLine(w0, w1, '#38BDF8');
        ctx.fillStyle = '#38BDF8';
        ctx.textAlign = 'center';
        ctx.fillText(`${W.toFixed(2)} m length`, (w0.x + w1.x) * 0.5, (w0.y + w1.y) * 0.5 + 15);

        // Depth along East (+X) side
        if (state.viewMode !== 'front') {
          const d0 = projectPoint([b.maxX + dimOff, gridY, b.maxZ], vp, cam);
          const d1 = projectPoint([b.maxX + dimOff, gridY, b.minZ], vp, cam);
          drawArrowLine(d0, d1, '#38BDF8');
          ctx.textAlign = 'left';
          ctx.fillText(`${D.toFixed(2)} m span`, (d0.x + d1.x) * 0.5 + 8, (d0.y + d1.y) * 0.5 + 4);
        }

        // Ridge Height along East-North corner (auto-flips text left if near right viewport edge)
        if (state.viewMode !== 'plan') {
          const h0 = projectPoint([b.maxX + dimOff, 0, b.minZ], vp, cam);
          const h1 = projectPoint([b.maxX + dimOff, b.maxY, b.minZ], vp, cam);
          drawArrowLine(h0, h1, '#38BDF8');
          const hLbl = `${H.toFixed(2)} m ridge`;
          const hW = ctx.measureText(hLbl).width;
          const rightX = Math.max(h0.x, h1.x) + 8;
          if (rightX + hW <= vp.x + vp.w - 8) {
            ctx.textAlign = 'left';
            ctx.fillText(hLbl, rightX, (h0.y + h1.y) * 0.5 + 4);
          } else {
            ctx.textAlign = 'right';
            ctx.fillText(hLbl, Math.min(h0.x, h1.x) - 8, (h0.y + h1.y) * 0.5 + 4);
          }
        }
        ctx.textAlign = 'left';
      }

      // 4-Quad sub-viewport corner label
      if (vp.title) {
        const title = vp.id === 'plan' && sliceActive
          ? `FLOOR PLAN · Y = ${state.sliceY.toFixed(2)} m`
          : vp.title;
        ctx.font = '600 10px ui-monospace, monospace';
        const tw = ctx.measureText(title).width + 14;
        ctx.fillStyle = 'rgba(11, 17, 32, 0.84)';
        ctx.strokeStyle = '#24324A';
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.roundRect(vp.x + 8, vp.y + 8, tw, 20, 4);
        ctx.fill();
        ctx.stroke();
        ctx.fillStyle = vp.id === 'iso' ? '#38BDF8' : '#CBD5E1';
        ctx.fillText(title, vp.x + 15, vp.y + 21);
      }

      ctx.restore();
    }

    function drawAxisGizmo() {
      state.gizmoHits = [];
      if (state.viewMode === '4-quad') return;
      const gx = state.cssW - 48, gy = 48, len = 24;
      const cam = getCameraBasis(state.yaw, state.pitch);
      ctx.save();
      ctx.fillStyle = 'rgba(11, 17, 32, 0.78)';
      ctx.strokeStyle = '#24324A';
      ctx.lineWidth = 1;
      ctx.beginPath(); ctx.arc(gx, gy, 34, 0, Math.PI * 2); ctx.fill(); ctx.stroke();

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
        ctx.beginPath(); ctx.arc(ex, ey, 4.5, 0, Math.PI * 2); ctx.fill();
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

      const sliceActive = Number.isFinite(state.sliceY) && state.sliceY < state.bounds.maxY - 0.05;
      const sliceVal = sliceActive ? state.sliceY : 1e6;
      const vps = getActiveViewports();

      for (const vp of vps) {
        const cam = { ...getCameraBasis(vp.yaw, vp.pitch), zoom: vp.zoom, ortho: vp.ortho };
        if (glActive) {
          drawGLSubView(vp, cam, sliceVal, sliceActive);
        }
        drawOverlaySubView(vp, cam, sliceActive, state.viewMode !== '4-quad');
      }

      if (state.viewMode === '4-quad') {
        const hw = Math.floor(w / 2), hh = Math.floor(h / 2);
        ctx.strokeStyle = '#24324A';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(hw + 0.5, 0); ctx.lineTo(hw + 0.5, h);
        ctx.moveTo(0, hh + 0.5); ctx.lineTo(w, hh + 0.5);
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

    // Ray-triangle Möller–Trumbore picking respecting uSliceY
    function pickElementAt(cssX, cssY) {
      const vps = getActiveViewports();
      const vp = vps.find(v => cssX >= v.x && cssX <= v.x + v.w && cssY >= v.y && cssY <= v.y + v.h);
      if (!vp) return null;
      const cam = getCameraBasis(vp.yaw, vp.pitch);
      const f = Math.min(vp.w, vp.h) * 0.92 * vp.zoom;
      const px = cssX - (vp.x + vp.w * 0.5);
      const py = (vp.y + vp.h * 0.5) - cssY;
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

    // Pointer interaction (orbit, pan, zoom, gizmo snap, solid pick)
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
        // Check axis gizmo hits first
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
      state.R = Math.max(b.width, b.height, b.depth, 3.0) * 0.58;
      state.D = Math.max(7.5, state.R * 2.15);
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
        state.pitch = 0.44;
        state.zoom = 1.05;
      } else if (m === 'front') {
        state.yaw = 0;
        state.pitch = 0.001;
        state.zoom = 1.12;
      } else if (m === 'plan') {
        state.yaw = 0;
        state.pitch = Math.PI * 0.5 - 0.0005;
        state.zoom = 1.12;
      } else if (m === '4-quad') {
        state.yaw = 0.62;
        state.pitch = 0.44;
        state.zoom = 1.22;
      }
      if (notify) callbacks.onViewModeChange?.(m);
      render();
    }

    function setSliceY(y) {
      state.sliceY = Number.isFinite(y) ? y : state.bounds.maxY + 0.5;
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
      setIsolatedMaterial,
      clearSelection,
      render,
      resize,
      getState: () => ({
        glActive,
        viewMode: state.viewMode,
        sliceY: state.sliceY,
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
