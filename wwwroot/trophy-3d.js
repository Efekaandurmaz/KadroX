window.kadroxTrophy3d = (function () {
    const instances = new WeakMap();

    // ===== Minimal 3D Math =====
    function mat4Identity() {
        return new Float32Array([1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1]);
    }
    function mat4Perspective(fovRad, aspect, near, far) {
        const f = 1.0 / Math.tan(fovRad / 2);
        const nf = 1 / (near - far);
        return new Float32Array([
            f / aspect, 0, 0, 0,
            0, f, 0, 0,
            0, 0, (far + near) * nf, -1,
            0, 0, (2 * far * near) * nf, 0
        ]);
    }
    function mat4Mul(a, b) {
        const out = new Float32Array(16);
        for (let i = 0; i < 4; i++) {
            const bi0 = b[i*4], bi1 = b[i*4+1], bi2 = b[i*4+2], bi3 = b[i*4+3];
            out[i*4]   = a[0]*bi0 + a[4]*bi1 + a[8]*bi2  + a[12]*bi3;
            out[i*4+1] = a[1]*bi0 + a[5]*bi1 + a[9]*bi2  + a[13]*bi3;
            out[i*4+2] = a[2]*bi0 + a[6]*bi1 + a[10]*bi2 + a[14]*bi3;
            out[i*4+3] = a[3]*bi0 + a[7]*bi1 + a[11]*bi2 + a[15]*bi3;
        }
        return out;
    }
    function mat4Translate(x, y, z) {
        const m = mat4Identity();
        m[12] = x; m[13] = y; m[14] = z;
        return m;
    }
    function mat4RotX(rad) {
        const c = Math.cos(rad), s = Math.sin(rad);
        return new Float32Array([1,0,0,0, 0,c,s,0, 0,-s,c,0, 0,0,0,1]);
    }
    function mat4RotY(rad) {
        const c = Math.cos(rad), s = Math.sin(rad);
        return new Float32Array([c,0,-s,0, 0,1,0,0, s,0,c,0, 0,0,0,1]);
    }
    function norm3(v) {
        const l = Math.hypot(v[0], v[1], v[2]) || 1;
        return [v[0]/l, v[1]/l, v[2]/l];
    }
    function sub3(a, b) { return [a[0]-b[0], a[1]-b[1], a[2]-b[2]]; }
    function cross3(a, b) {
        return [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]];
    }

    // ===== Mesh Builder =====
    function createBuilder() {
        const pos = [], nor = [], col = [];
        function addTri(p1, p2, p3, c, n1, n2, n3) {
            if (!n1) {
                const fn = norm3(cross3(sub3(p2, p1), sub3(p3, p1)));
                n1 = fn; n2 = fn; n3 = fn;
            }
            pos.push(p1[0],p1[1],p1[2], p2[0],p2[1],p2[2], p3[0],p3[1],p3[2]);
            nor.push(n1[0],n1[1],n1[2], n2[0],n2[1],n2[2], n3[0],n3[1],n3[2]);
            col.push(c[0],c[1],c[2], c[0],c[1],c[2], c[0],c[1],c[2]);
        }
        function addQuad(p1, p2, p3, p4, c, n1, n2, n3, n4) {
            addTri(p1, p2, p3, c, n1, n2, n3);
            addTri(p1, p3, p4, c, n1, n3, n4);
        }
        function addLathe(profile, segments, c, smooth) {
            for (let i = 0; i < profile.length - 1; i++) {
                const [r0, y0] = profile[i];
                const [r1, y1] = profile[i+1];
                const dr = r1 - r0, dy = y1 - y0;
                const nl = Math.hypot(dy, -dr) || 1;
                const nr = dy / nl, ny = -dr / nl;

                for (let s = 0; s < segments; s++) {
                    const a0 = (s / segments) * Math.PI * 2;
                    const a1 = ((s + 1) / segments) * Math.PI * 2;
                    const ca0 = Math.cos(a0), sa0 = Math.sin(a0);
                    const ca1 = Math.cos(a1), sa1 = Math.sin(a1);
                    const p1 = [r0*ca0, y0, r0*sa0];
                    const p2 = [r1*ca0, y1, r1*sa0];
                    const p3 = [r1*ca1, y1, r1*sa1];
                    const p4 = [r0*ca1, y0, r0*sa1];
                    if (smooth) {
                        const n1 = norm3([nr*ca0, ny, nr*sa0]);
                        const n2 = norm3([nr*ca1, ny, nr*sa1]);
                        addQuad(p1, p4, p3, p2, c, n1, n2, n2, n1);
                    } else {
                        addQuad(p1, p4, p3, p2, c);
                    }
                }
            }
        }
        function addTube(points, radii, radialSegs, c) {
            const rings = [];
            for (let i = 0; i < points.length; i++) {
                const prev = points[Math.max(0, i-1)];
                const next = points[Math.min(points.length-1, i+1)];
                const tang = norm3(sub3(next, prev));
                const up = Math.abs(tang[2]) < 0.9 ? [0,0,1] : [0,1,0];
                const bin = norm3(cross3(tang, up));
                const norv = norm3(cross3(bin, tang));
                const ring = [];
                const r = radii[i];
                for (let s = 0; s < radialSegs; s++) {
                    const a = (s / radialSegs) * Math.PI * 2;
                    const ca = Math.cos(a), sa = Math.sin(a);
                    const nx = ca*bin[0] + sa*norv[0];
                    const ny = ca*bin[1] + sa*norv[1];
                    const nz = ca*bin[2] + sa*norv[2];
                    ring.push({
                        p: [points[i][0]+nx*r, points[i][1]+ny*r, points[i][2]+nz*r],
                        n: norm3([nx, ny, nz])
                    });
                }
                rings.push(ring);
            }
            for (let i = 0; i < rings.length - 1; i++) {
                const r0 = rings[i], r1 = rings[i+1];
                for (let s = 0; s < radialSegs; s++) {
                    const sn = (s + 1) % radialSegs;
                    addQuad(r0[s].p, r0[sn].p, r1[sn].p, r1[s].p, c, r0[s].n, r0[sn].n, r1[sn].n, r1[s].n);
                }
            }
        }
        function addBoxTransformed(cx, cy, cz, sx, sy, sz, rotZ, c) {
            const cr = Math.cos(rotZ), sr = Math.sin(rotZ);
            function tf(x, y, z) {
                const rx = x * cr - y * sr;
                const ry = x * sr + y * cr;
                return [cx + rx, cy + ry, cz + z];
            }
            const hx = sx/2, hy = sy/2, hz = sz/2;
            const v = [
                tf(-hx,-hy,-hz), tf(hx,-hy,-hz), tf(hx,hy,-hz), tf(-hx,hy,-hz),
                tf(-hx,-hy, hz), tf(hx,-hy, hz), tf(hx,hy, hz), tf(-hx,hy, hz)
            ];
            addQuad(v[4],v[5],v[6],v[7], c);
            addQuad(v[1],v[0],v[3],v[2], c);
            addQuad(v[0],v[4],v[7],v[3], c);
            addQuad(v[5],v[1],v[2],v[6], c);
            addQuad(v[3],v[7],v[6],v[2], c);
            addQuad(v[0],v[1],v[5],v[4], c);
        }
        function addPedestal(goldCol, obsCol) {
            // Octagonal dark obsidian base with crisp gold trim rings
            addLathe([
                [0.0, -1.32],
                [0.78, -1.32],
                [0.78, -1.24],
                [0.72, -1.16],
                [0.64, -0.78],
                [0.54, -0.68],
                [0.0, -0.68]
            ], 8, obsCol, false);
            // Gold bottom ring
            addLathe([[0.79, -1.24], [0.81, -1.21], [0.79, -1.18]], 8, goldCol, false);
            // Gold top trim
            addLathe([[0.65, -0.77], [0.67, -0.74], [0.56, -0.67]], 8, goldCol, false);
        }
        return {
            addTri, addQuad, addLathe, addTube, addBoxTransformed, addPedestal,
            build: function () {
                return {
                    positions: new Float32Array(pos),
                    normals: new Float32Array(nor),
                    colors: new Float32Array(col),
                    count: pos.length / 3
                };
            }
        };
    }

    function buildTrophyMesh(type, locked) {
        const b = createBuilder();
        const gold = locked ? [0.46, 0.48, 0.52] : [0.98, 0.78, 0.24];
        const goldDark = locked ? [0.34, 0.36, 0.40] : [0.82, 0.58, 0.14];
        const obs = locked ? [0.12, 0.14, 0.16] : [0.11, 0.13, 0.13];
        const purple = locked ? [0.42, 0.44, 0.50] : [0.74, 0.36, 0.98];

        b.addPedestal(gold, obs);

        if (type === 'GolKrali') {
            // Vertical gold mounting post
            b.addLathe([[0.12, -0.68], [0.065, -0.64], [0.065, -0.20], [0.11, -0.14], [0.0, -0.14]], 20, gold, true);
            // Sculpted tilted golden football boot (lofted cross-sections)
            const tilt = 0.26;
            const ct = Math.cos(tilt), st = Math.sin(tilt);
            const slices = [
                { x: -0.72, cy: 0.24, ry: 0.24, rz: 0.19 }, // heel back
                { x: -0.56, cy: 0.28, ry: 0.32, rz: 0.24 }, // ankle collar
                { x: -0.34, cy: 0.22, ry: 0.29, rz: 0.25 }, // rear instep
                { x: -0.06, cy: 0.15, ry: 0.23, rz: 0.26 }, // midfoot
                { x:  0.26, cy: 0.10, ry: 0.17, rz: 0.24 }, // forefoot
                { x:  0.56, cy: 0.05, ry: 0.12, rz: 0.20 }, // toe vamp
                { x:  0.76, cy: 0.01, ry: 0.06, rz: 0.12 }, // toe tip
                { x:  0.80, cy: 0.00, ry: 0.005, rz: 0.005 }
            ];
            const segs = 20;
            const rings = slices.map(sl => {
                const ring = [];
                for (let s = 0; s < segs; s++) {
                    const a = (s / segs) * Math.PI * 2;
                    let ly = Math.sin(a) * sl.ry;
                    // Flatten bottom slightly like a football boot soleplate
                    if (ly < -sl.ry * 0.55) ly = -sl.ry * 0.55;
                    const lz = Math.cos(a) * sl.rz;
                    const px = sl.x;
                    const py = sl.cy + ly;
                    const rx = px * ct - py * st;
                    const ry = px * st + py * ct + 0.12;
                    ring.push([rx, ry, lz]);
                }
                return ring;
            });
            for (let i = 0; i < rings.length - 1; i++) {
                for (let s = 0; s < segs; s++) {
                    const sn = (s + 1) % segs;
                    const p1 = rings[i][s], p2 = rings[i][sn], p3 = rings[i+1][sn], p4 = rings[i+1][s];
                    const n1 = norm3(cross3(sub3(p4, p1), sub3(p2, p1)));
                    b.addQuad(p1, p4, p3, p2, gold, n1, n1, n1, n1);
                }
            }
            // Heel cap
            const heelCenter = [-0.74 * ct - 0.22 * st, -0.74 * st + 0.22 * ct + 0.12, 0];
            for (let s = 0; s < segs; s++) {
                const sn = (s + 1) % segs;
                b.addTri(heelCenter, rings[0][s], rings[0][sn], goldDark);
            }
            // Studs under soleplate
            const studs = [[-0.50, -0.10], [-0.46, 0.10], [0.22, -0.13], [0.22, 0.13], [0.50, -0.09], [0.50, 0.09]];
            studs.forEach(([sx, sz]) => {
                const sy = -0.02;
                const wx = sx * ct - sy * st;
                const wy = sx * st + sy * ct + 0.06;
                b.addBoxTransformed(wx, wy, sz, 0.075, 0.10, 0.075, tilt, goldDark);
            });
        } else if (type === 'Motm') {
            // Gold crown collar
            b.addLathe([
                [0.0, -0.68], [0.34, -0.64], [0.28, -0.54], [0.38, -0.34],
                [0.54, 0.02], [0.60, 0.14], [0.52, 0.14], [0.42, -0.20], [0.0, -0.26]
            ], 12, gold, false);
            // Crown points around collar
            for (let i = 0; i < 6; i++) {
                const ang = (i / 6) * Math.PI * 2;
                const bx = Math.cos(ang) * 0.56, bz = Math.sin(ang) * 0.56;
                const tx = Math.cos(ang) * 0.66, tz = Math.sin(ang) * 0.66;
                const lx = Math.cos(ang - 0.28) * 0.52, lz = Math.sin(ang - 0.28) * 0.52;
                const rx = Math.cos(ang + 0.28) * 0.52, rz = Math.sin(ang + 0.28) * 0.52;
                b.addTri([lx, 0.12, lz], [rx, 0.12, rz], [tx, 0.60, tz], gold);
                b.addTri([rx, 0.12, rz], [lx, 0.12, lz], [bx, 0.04, bz], goldDark);
            }
            // Faceted glowing 3D 5-point amethyst crystal star
            const sy = 0.42, outerR = 0.62, innerR = 0.26, depth = 0.22;
            const ringPts = [];
            for (let i = 0; i < 10; i++) {
                const a = Math.PI / 2 + (i * Math.PI) / 5;
                const r = (i % 2 === 0) ? outerR : innerR;
                ringPts.push([Math.cos(a) * r, sy + Math.sin(a) * r, 0]);
            }
            const front = [0, sy, depth];
            const back = [0, sy, -depth];
            for (let i = 0; i < 10; i++) {
                const ni = (i + 1) % 10;
                b.addTri(front, ringPts[i], ringPts[ni], purple);
                b.addTri(back, ringPts[ni], ringPts[i], purple);
            }
        } else {
            // Championship chalice cup (Sampiyon)
            b.addLathe([
                [0.0, -0.68],
                [0.34, -0.66],
                [0.30, -0.56],
                [0.14, -0.44],
                [0.11, -0.18],
                [0.24, -0.02],
                [0.44, 0.22],
                [0.54, 0.56],
                [0.58, 0.88],
                [0.64, 0.96],
                [0.56, 0.99],
                [0.49, 0.88],
                [0.42, 0.34],
                [0.0, 0.18]
            ], 32, gold, true);
            // Decorative mid-band ring
            b.addLathe([[0.45, 0.24], [0.49, 0.28], [0.47, 0.32]], 32, goldDark, true);
            // Twin sculpted handles
            [-1, 1].forEach(side => {
                const pts = [
                    [side * 0.52, 0.84, 0],
                    [side * 0.86, 0.96, 0],
                    [side * 0.98, 0.72, 0],
                    [side * 0.86, 0.38, 0],
                    [side * 0.60, 0.16, 0],
                    [side * 0.40, 0.10, 0]
                ];
                const rads = [0.055, 0.068, 0.065, 0.058, 0.052, 0.048];
                b.addTube(pts, rads, 14, gold);
            });
        }

        return b.build();
    }

    function compile(gl, type, src) {
        const sh = gl.createShader(type);
        gl.shaderSource(sh, src);
        gl.compileShader(sh);
        if (!gl.getShaderParameter(sh, gl.COMPILE_STATUS)) {
            console.warn(gl.getShaderInfoLog(sh));
            gl.deleteShader(sh);
            return null;
        }
        return sh;
    }

    function mount(canvas, trophyType, isLocked) {
        if (!canvas) return false;
        unmount(canvas);

        const gl = canvas.getContext('webgl', { alpha: true, antialias: true })
            || canvas.getContext('experimental-webgl', { alpha: true, antialias: true });
        if (!gl) return false;

        const vsSrc = `
            attribute vec3 aPos;
            attribute vec3 aNor;
            attribute vec3 aCol;
            uniform mat4 uProj;
            uniform mat4 uView;
            uniform mat4 uModel;
            varying vec3 vNor;
            varying vec3 vPos;
            varying vec3 vCol;
            void main() {
                vec4 world = uModel * vec4(aPos, 1.0);
                vPos = world.xyz;
                vNor = mat3(uModel) * aNor;
                vCol = aCol;
                gl_Position = uProj * uView * world;
            }`;
        const fsSrc = `
            precision mediump float;
            varying vec3 vNor;
            varying vec3 vPos;
            varying vec3 vCol;
            uniform vec3 uRimCol;
            void main() {
                vec3 N = normalize(vNor);
                vec3 V = normalize(vec3(0.0, 0.15, 4.2) - vPos);
                vec3 L1 = normalize(vec3(2.4, 3.2, 3.6));
                vec3 L2 = normalize(vec3(-3.0, 0.8, 1.2));
                vec3 H1 = normalize(L1 + V);
                float diff1 = max(dot(N, L1), 0.0);
                float diff2 = max(dot(N, L2), 0.0) * 0.45;
                float spec = pow(max(dot(N, H1), 0.0), 42.0) * 0.85;
                float fresnel = pow(1.0 - max(dot(N, V), 0.0), 2.6);
                vec3 ambient = vCol * 0.24;
                vec3 color = ambient + vCol * (diff1 * 0.95) + uRimCol * (diff2 * 0.5 + fresnel * 0.65) + vec3(1.0, 0.97, 0.86) * spec;
                gl_FragColor = vec4(color, 1.0);
            }`;

        const vs = compile(gl, gl.VERTEX_SHADER, vsSrc);
        const fs = compile(gl, gl.FRAGMENT_SHADER, fsSrc);
        if (!vs || !fs) return false;

        const prog = gl.createProgram();
        gl.attachShader(prog, vs);
        gl.attachShader(prog, fs);
        gl.linkProgram(prog);
        if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) return false;
        gl.useProgram(prog);

        const mesh = buildTrophyMesh(trophyType, !!isLocked);

        function bindBuf(attr, data) {
            const buf = gl.createBuffer();
            gl.bindBuffer(gl.ARRAY_BUFFER, buf);
            gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
            const loc = gl.getAttribLocation(prog, attr);
            gl.enableVertexAttribArray(loc);
            gl.vertexAttribPointer(loc, 3, gl.FLOAT, false, 0, 0);
            return buf;
        }
        const bPos = bindBuf('aPos', mesh.positions);
        const bNor = bindBuf('aNor', mesh.normals);
        const bCol = bindBuf('aCol', mesh.colors);

        const uProj = gl.getUniformLocation(prog, 'uProj');
        const uView = gl.getUniformLocation(prog, 'uView');
        const uModel = gl.getUniformLocation(prog, 'uModel');
        const uRimCol = gl.getUniformLocation(prog, 'uRimCol');

        const rim = isLocked
            ? [0.45, 0.52, 0.58]
            : (trophyType === 'Motm' ? [0.76, 0.42, 1.0] : [0.08, 0.92, 0.44]);
        gl.uniform3f(uRimCol, rim[0], rim[1], rim[2]);

        gl.enable(gl.DEPTH_TEST);
        gl.clearColor(0, 0, 0, 0);

        let yaw = 0.35;
        let pitch = 0.14;
        let velY = 0;
        let velX = 0;
        let dragging = false;
        let lastX = 0;
        let lastY = 0;
        let rafId = 0;
        let alive = true;

        function resize() {
            const dpr = Math.min(window.devicePixelRatio || 1, 2);
            const w = Math.max(1, Math.floor(canvas.clientWidth * dpr));
            const h = Math.max(1, Math.floor(canvas.clientHeight * dpr));
            if (canvas.width !== w || canvas.height !== h) {
                canvas.width = w;
                canvas.height = h;
            }
            gl.viewport(0, 0, w, h);
            return w / h;
        }

        function onDown(ev) {
            dragging = true;
            lastX = ev.clientX;
            lastY = ev.clientY;
            velY = 0;
            velX = 0;
            try { canvas.setPointerCapture(ev.pointerId); } catch (_) { }
        }
        function onMove(ev) {
            if (!dragging) return;
            const dx = ev.clientX - lastX;
            const dy = ev.clientY - lastY;
            lastX = ev.clientX;
            lastY = ev.clientY;
            yaw += dx * 0.014;
            pitch = Math.max(-0.55, Math.min(0.65, pitch + dy * 0.010));
            velY = dx * 0.012;
            velX = dy * 0.008;
        }
        function onUp() {
            dragging = false;
        }

        canvas.addEventListener('pointerdown', onDown);
        canvas.addEventListener('pointermove', onMove);
        canvas.addEventListener('pointerup', onUp);
        canvas.addEventListener('pointercancel', onUp);
        canvas.addEventListener('pointerleave', onUp);

        function frame() {
            if (!alive) return;
            const aspect = resize();
            if (!dragging) {
                if (Math.abs(velY) > 0.001 || Math.abs(velX) > 0.001) {
                    yaw += velY;
                    pitch = Math.max(-0.55, Math.min(0.65, pitch + velX));
                    velY *= 0.93;
                    velX *= 0.92;
                } else {
                    yaw += 0.009;
                }
            }

            const proj = mat4Perspective(0.68, aspect, 0.1, 20.0);
            const view = mat4Translate(0, 0.14, -4.35);
            const model = mat4Mul(mat4RotX(pitch), mat4RotY(yaw));

            gl.uniformMatrix4fv(uProj, false, proj);
            gl.uniformMatrix4fv(uView, false, view);
            gl.uniformMatrix4fv(uModel, false, model);

            gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
            gl.drawArrays(gl.TRIANGLES, 0, mesh.count);

            rafId = window.requestAnimationFrame(frame);
        }
        rafId = window.requestAnimationFrame(frame);

        instances.set(canvas, {
            unmount: function () {
                alive = false;
                if (rafId) window.cancelAnimationFrame(rafId);
                canvas.removeEventListener('pointerdown', onDown);
                canvas.removeEventListener('pointermove', onMove);
                canvas.removeEventListener('pointerup', onUp);
                canvas.removeEventListener('pointercancel', onUp);
                canvas.removeEventListener('pointerleave', onUp);
                try {
                    gl.deleteBuffer(bPos);
                    gl.deleteBuffer(bNor);
                    gl.deleteBuffer(bCol);
                    gl.deleteProgram(prog);
                    gl.deleteShader(vs);
                    gl.deleteShader(fs);
                } catch (_) { }
            }
        });
        return true;
    }

    function unmount(canvas) {
        const inst = canvas ? instances.get(canvas) : null;
        if (inst) {
            inst.unmount();
            instances.delete(canvas);
        }
    }

    return { mount: mount, unmount: unmount };
})();
