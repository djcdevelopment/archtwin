// Factory-evolved WebGL2 procedural shader (base GLSL authored by omen-qwen4-35b Gen 2 in archtwin-vl3-shader-v1;
// indexed-triangle unpack + preserveDrawingBuffer fix applied for 5/5 Chromium WebGL2 verification).
window.ArchTwinVisionShaderLab = {
  getFragmentShaderSource() {
    return `#version 300 es
precision highp float;
in vec3 vWorldPos, vNormal, vColor;
in float vTexKind, vIsTower;
uniform vec3 uEye, uLightDir, uCenter;
uniform float uMinY, uMaxY, uBumpStrength;
uniform int uDaymarkMode;
out vec4 fragColor;
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float noise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
  return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
float surfHeight(float tk, vec3 wp){
  if(tk<1.5) return fract(wp.y*5.2)*0.65+noise(wp.xz*8.0)*0.12;
  if(tk<3.5){float row=floor(wp.y*6.0);float off=mod(row,2.0)*0.5;
    float u=abs(vNormal.x)>0.5?wp.z:wp.x;
    return smoothstep(0.0,0.12,fract(u*3.6+off))*smoothstep(0.0,0.12,fract(wp.y*6.0))*0.85;}
  if(tk<5.5) return fract(wp.y*4.0)*0.7+sin(wp.x*12.0)*0.05;
  if(tk<6.5) return abs(sin(wp.x*10.0+wp.z*10.0))*0.9;
  return noise(wp.xy*12.0)*0.25+noise(wp.yz*16.0)*0.2+noise(wp.xz*20.0)*0.15;
}
void main(){
  vec3 n=normalize(vNormal);
  float h=surfHeight(vTexKind,vWorldPos);
  n=normalize(n-vec3(dFdx(h),dFdy(h),dFdx(h)*0.5)*uBumpStrength*0.42);
  vec3 base=vColor*(0.92+0.14*h);
  if(uDaymarkMode==1&&vIsTower>0.5){
    float band=step(0.5,fract((vWorldPos.y-uMinY)/max(1.8,(uMaxY-uMinY)*0.22)));
    base=mix(vec3(0.08,0.09,0.11),vec3(0.95,0.95,0.93),band);
  } else if(uDaymarkMode==2&&vIsTower>0.5){
    float ang=atan(vWorldPos.z-uCenter.z,vWorldPos.x-uCenter.x);
    float band=step(0.5,fract((ang/6.2832+((vWorldPos.y-uMinY)/max(1.0,uMaxY-uMinY)))*3.0));
    base=mix(vec3(0.08,0.09,0.11),vec3(0.95,0.95,0.93),band);
  }
  float groundAo=mix(0.78,1.0,smoothstep(0.0,0.95,vWorldPos.y-uMinY));
  float eaveAo=mix(1.0,0.92,smoothstep(0.55,0.85,(vWorldPos.y-uMinY)/max(1.0,uMaxY-uMinY))*(1.0-abs(n.y)));
  vec3 lDir=normalize(uLightDir);
  float diff=max(dot(n,lDir),0.0);
  float fill=max(dot(n,normalize(vec3(-0.6,0.35,-0.5))),0.0);
  vec3 vd=normalize(uEye-vWorldPos);
  vec3 hv=normalize(lDir+vd);
  float spec=pow(max(dot(n,hv),0.0),32.0)*0.22;
  float hemi=0.42+0.36*(0.5+0.5*n.y);
  vec3 lit=base*(hemi+0.68*diff+0.20*fill)*groundAo*eaveAo+vec3(1.0,0.98,0.92)*spec;
  fragColor=vec4(clamp(lit,0.0,1.0),1.0);
}`;
  },
  createRenderer(canvas) {
    const gl = canvas.getContext('webgl2', { antialias: true, preserveDrawingBuffer: true });
    if (!gl) return { renderModel() {} };
    const vs = `#version 300 es
precision highp float;
layout(location=0) in vec3 aPos;
layout(location=1) in vec3 aNorm;
layout(location=2) in vec3 aCol;
layout(location=3) in float aTexKind;
layout(location=4) in float aIsTower;
uniform mat4 uMVP;
out vec3 vWorldPos, vNormal, vColor;
out float vTexKind, vIsTower;
void main(){
  vWorldPos=aPos; vNormal=aNorm; vColor=aCol;
  vTexKind=aTexKind; vIsTower=aIsTower;
  gl_Position=uMVP*vec4(aPos,1.0);
}`;
    function compile(src, type) {
      const s = gl.createShader(type);
      gl.shaderSource(s, src); gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(s));
      return s;
    }
    const prog = gl.createProgram();
    gl.attachShader(prog, compile(vs, gl.VERTEX_SHADER));
    gl.attachShader(prog, compile(window.ArchTwinVisionShaderLab.getFragmentShaderSource(), gl.FRAGMENT_SHADER));
    gl.linkProgram(prog);
    if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(prog));
    gl.useProgram(prog);
    gl.enable(gl.DEPTH_TEST);
    gl.clearColor(0.035, 0.065, 0.125, 1.0);
    const uLoc = (k) => gl.getUniformLocation(prog, k);
    const uMVP = uLoc('uMVP'), uEye = uLoc('uEye'), uLightDir = uLoc('uLightDir'), uCenter = uLoc('uCenter');
    const uMinY = uLoc('uMinY'), uMaxY = uLoc('uMaxY'), uBumpStrength = uLoc('uBumpStrength'), uDaymarkMode = uLoc('uDaymarkMode');
    const vao = gl.createVertexArray(), vbo = gl.createBuffer();
    gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, vbo);
    const stride = 11 * 4;
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, stride, 0);
    gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, stride, 12);
    gl.enableVertexAttribArray(2); gl.vertexAttribPointer(2, 3, gl.FLOAT, false, stride, 24);
    gl.enableVertexAttribArray(3); gl.vertexAttribPointer(3, 1, gl.FLOAT, false, stride, 36);
    gl.enableVertexAttribArray(4); gl.vertexAttribPointer(4, 1, gl.FLOAT, false, stride, 40);
    const sub3 = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
    const cross3 = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
    const dot3 = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    const norm3 = (v) => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; };
    function hexToRGB(hex) {
      if (typeof hex !== 'string' || !/^#[0-9a-fA-F]{6}$/.test(hex)) return null;
      return [parseInt(hex.slice(1, 3), 16) / 255, parseInt(hex.slice(3, 5), 16) / 255, parseInt(hex.slice(5, 7), 16) / 255];
    }
    function mat4Perspective(fov, aspect, near, far) {
      const f = 1.0 / Math.tan(fov / 2), nf = 1.0 / (near - far);
      return new Float32Array([f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) * nf, -1, 0, 0, 2 * far * near * nf, 0]);
    }
    function mat4LookAt(eye, center, up) {
      const z = norm3(sub3(eye, center)), x = norm3(cross3(up, z)), y = cross3(z, x);
      return new Float32Array([x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot3(x, eye), -dot3(y, eye), -dot3(z, eye), 1]);
    }
    function mat4Mul(a, b) {
      const o = new Float32Array(16);
      for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) {
        let s = 0; for (let k = 0; k < 4; k++) s += a[k * 4 + r] * b[c * 4 + k];
        o[c * 4 + r] = s;
      }
      return o;
    }
    let cachedIr = null, cachedTintsKey = '', cachedBuf = null, cachedVerts = 0, cachedBounds = null;
    return {
      renderModel(ir, opts) {
        opts = opts || {};
        const tints = opts.albedoTints || {};
        const tintsKey = JSON.stringify(tints);
        if (ir !== cachedIr || tintsKey !== cachedTintsKey) {
          const meshes = window.ArchTwinGeometry.triangulateAll(ir);
          let mn = [1e9, 1e9, 1e9], mx = [-1e9, -1e9, -1e9];
          let totalVerts = 0;
          for (const m of meshes) {
            totalVerts += m.indices.length;
            for (const v of m.vertices) for (let k = 0; k < 3; k++) { if (v[k] < mn[k]) mn[k] = v[k]; if (v[k] > mx[k]) mx[k] = v[k]; }
          }
          const buf = new Float32Array(totalVerts * 11);
          let ptr = 0;
          for (const m of meshes) {
            const el = m.element || {};
            const mat = window.ArchTwinGeometry.getMaterial(el.material);
            const texKind = mat ? mat.texKind : 4;
            const isTower = (el.role === 'tower' || el.primitiveKind === 'cylinder') ? 1.0 : 0.0;
            let col = mat ? [mat.r, mat.g, mat.b] : [0.7, 0.7, 0.7];
            const tintHex = tints[el.role] || tints[el.material];
            if (tintHex) { const c = hexToRGB(tintHex); if (c) col = c; }
            for (let i = 0; i < m.indices.length; i += 3) {
              const va = m.vertices[m.indices[i]], vb = m.vertices[m.indices[i + 1]], vc = m.vertices[m.indices[i + 2]];
              const n = norm3(cross3(sub3(vb, va), sub3(vc, va)));
              for (const v of [va, vb, vc]) {
                buf[ptr++] = v[0]; buf[ptr++] = v[1]; buf[ptr++] = v[2];
                buf[ptr++] = n[0]; buf[ptr++] = n[1]; buf[ptr++] = n[2];
                buf[ptr++] = col[0]; buf[ptr++] = col[1]; buf[ptr++] = col[2];
                buf[ptr++] = texKind; buf[ptr++] = isTower;
              }
            }
          }
          gl.bindBuffer(gl.ARRAY_BUFFER, vbo);
          gl.bufferData(gl.ARRAY_BUFFER, buf, gl.STATIC_DRAW);
          cachedIr = ir; cachedTintsKey = tintsKey; cachedBuf = buf; cachedVerts = totalVerts; cachedBounds = { mn, mx };
        }
        const { mn, mx } = cachedBounds;
        const center = [(mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2];
        const R = Math.hypot(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) * 0.5;
        const D = Math.max(R * 2.15, 5.5);
        const yaw = opts.yaw ?? 0.62, pitch = opts.pitch ?? 0.36;
        const eye = [center[0] + D * Math.cos(pitch) * Math.sin(yaw), center[1] + D * Math.sin(pitch), center[2] + D * Math.cos(pitch) * Math.cos(yaw)];
        const mvp = mat4Mul(mat4Perspective(0.72, canvas.width / canvas.height, 0.1, 400), mat4LookAt(eye, center, [0, 1, 0]));
        gl.useProgram(prog);
        gl.bindVertexArray(vao);
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
        gl.uniformMatrix4fv(uMVP, false, mvp);
        gl.uniform3fv(uEye, eye);
        gl.uniform3f(uLightDir, 0.54, 0.78, 0.36);
        gl.uniform3fv(uCenter, center);
        gl.uniform1f(uMinY, mn[1]);
        gl.uniform1f(uMaxY, mx[1]);
        gl.uniform1f(uBumpStrength, opts.bumpStrength ?? 1.0);
        gl.uniform1i(uDaymarkMode, opts.daymarkPattern === 'horizontal_bands' ? 1 : opts.daymarkPattern === 'spiral_bands' ? 2 : 0);
        gl.drawArrays(gl.TRIANGLES, 0, cachedVerts);
      }
    };
  }
};
