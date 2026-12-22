// Depo ve saha sahnelerinin ortak parçaları: ışık, dokular, araçlar, insan ve gerçekçi sürüş hareketi.
// Yön kuralı: her aracın önü kendi +x eksenidir; rotation.y = h iken ileri yön (cos h, -sin h) olur.
import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';

// ------------------------------------------------------------------ Sahne
export function cizerKur(kap) {
  const c = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
  c.setPixelRatio(Math.min(devicePixelRatio, 1.25));
  c.shadowMap.enabled = true; c.shadowMap.type = THREE.PCFSoftShadowMap;
  c.toneMapping = THREE.ACESFilmicToneMapping; c.toneMappingExposure = 1.05;
  kap.prepend(c.domElement);
  return c;
}
export function isikKur(sahne, cizer, merkez, yaricap) {
  const p = new THREE.PMREMGenerator(cizer);
  sahne.environment = p.fromScene(new RoomEnvironment(), .04).texture; p.dispose();
  sahne.traverse(o => { if (o.material) o.material.envMapIntensity ??= .5; });
  sahne.add(new THREE.HemisphereLight(0xffffff, 0xa7adb5, 1.25));
  const g = new THREE.DirectionalLight(0xfff4e2, 1.7);
  g.position.set(merkez.x + yaricap * .55, 42, merkez.z + yaricap * .75); g.target.position.copy(merkez);
  g.castShadow = true; g.shadow.mapSize.set(2048, 2048); g.shadow.bias = -.0004; g.shadow.normalBias = .03; g.shadow.radius = 5; g.shadow.intensity = .72;
  Object.assign(g.shadow.camera, { left: -yaricap, right: yaricap, top: yaricap, bottom: -yaricap, near: 1, far: 160 });
  sahne.add(g, g.target);
  return g;
}

// ------------------------------------------------------------------ Dokular (hepsi çizilerek üretilir, dosya indirilmez)
function tuval(w, h, ciz) { const c = document.createElement('canvas'); c.width = w; c.height = h; ciz(c.getContext('2d'), w, h); return c; }
function doku(w, h, ciz, tekrar) {
  const t = new THREE.CanvasTexture(tuval(w, h, ciz)); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8;
  if (tekrar) { t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(...tekrar); }
  return t;
}
let tohum = 7; const rs = () => (tohum = (tohum * 16807) % 2147483647) / 2147483647;
function benek(g, w, h, adet, ton, saydam) { for (let i = 0; i < adet; i++) { const v = ton + (rs() - .5) * 60; g.fillStyle = `rgba(${v},${v},${v},${saydam})`; g.fillRect(rs() * w, rs() * h, 1 + rs() * 2.5, 1 + rs() * 2.5); } }
export const betonDoku = (tx, tz) => doku(1024, 1024, (g, w, h) => {
  g.fillStyle = '#a9adb0'; g.fillRect(0, 0, w, h); benek(g, w, h, 9000, 165, .16);
  for (let i = 0; i < 26; i++) { const x = rs() * w, y = rs() * h, r = 60 + rs() * 170, d = g.createRadialGradient(x, y, 0, x, y, r), k = rs() > .5 ? 255 : 70; d.addColorStop(0, `rgba(${k},${k},${k},.07)`); d.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = d; g.fillRect(0, 0, w, h); }
  g.strokeStyle = 'rgba(60,64,70,.30)'; g.lineWidth = 1.4;
  for (let i = 0; i < 9; i++) { let x = rs() * w, y = rs() * h, a = rs() * 6.3; g.beginPath(); g.moveTo(x, y); for (let j = 0; j < 14; j++) { a += (rs() - .5) * .5; x += Math.cos(a) * 26; y += Math.sin(a) * 26; g.lineTo(x, y); } g.globalAlpha = .35; g.stroke(); g.globalAlpha = 1; }   // lastik izleri
  g.strokeStyle = 'rgba(70,74,80,.55)'; g.lineWidth = 3; g.strokeRect(0, 0, w, h);   // derz
}, [tx, tz]);
export const asfaltDoku = (tx, tz) => doku(512, 512, (g, w, h) => { g.fillStyle = '#54585d'; g.fillRect(0, 0, w, h); benek(g, w, h, 16000, 95, .28); }, [tx, tz]);
export const panelDoku = (tx, ty) => doku(256, 64, (g, w, h) => { g.fillStyle = '#dfe3e8'; g.fillRect(0, 0, w, h); for (let x = 0; x < w; x += 32) { g.fillStyle = '#c6ccd3'; g.fillRect(x, 0, 3, h); g.fillStyle = '#f1f3f6'; g.fillRect(x + 3, 0, 2, h); } }, [tx, ty]);
const koliDoku = doku(256, 256, (g, w, h) => {
  g.fillStyle = '#c69a68'; g.fillRect(0, 0, w, h); for (let i = 0; i < 500; i++) { g.fillStyle = `rgba(${rs() > .5 ? '255,235,205' : '110,75,40'},.07)`; g.fillRect(0, rs() * h, w, 1); }
  g.fillStyle = 'rgba(225,205,165,.75)'; g.fillRect(0, 112, w, 30);
  g.fillStyle = '#fbfbf9'; g.fillRect(142, 158, 88, 70); g.fillStyle = '#1b1f26'; for (let x = 150; x < 222; x += 2 + rs() * 5) g.fillRect(x, 188, 1 + rs() * 2.5, 28); g.fillRect(150, 166, 46, 5); g.fillRect(150, 175, 62, 4);
  g.strokeStyle = 'rgba(90,60,30,.55)'; g.lineWidth = 4; g.strokeRect(0, 0, w, h);
});
const ahsapDoku = doku(256, 64, (g, w, h) => { g.fillStyle = '#c29a66'; g.fillRect(0, 0, w, h); for (let i = 0; i < 90; i++) { g.strokeStyle = `rgba(${rs() > .5 ? '90,58,28' : '235,205,160'},.22)`; g.beginPath(); const y = rs() * h; g.moveTo(0, y); g.bezierCurveTo(80, y + rs() * 6 - 3, 170, y + rs() * 6 - 3, w, y); g.stroke(); } });
const iplikDoku = doku(64, 128, (g, w, h) => { g.fillStyle = '#fff'; g.fillRect(0, 0, w, h); for (let y = -64; y < h + 64; y += 5) { g.strokeStyle = 'rgba(0,0,0,.13)'; g.beginPath(); g.moveTo(0, y); g.lineTo(w, y + 22); g.stroke(); g.strokeStyle = 'rgba(0,0,0,.07)'; g.beginPath(); g.moveTo(0, y + 22); g.lineTo(w, y); g.stroke(); } });
const yelekDoku = doku(128, 128, (g, w, h) => { g.fillStyle = '#f2660f'; g.fillRect(0, 0, w, h); for (const y of [54, 86]) { g.fillStyle = '#d9f04a'; g.fillRect(0, y - 4, w, 20); g.fillStyle = '#eef0f2'; g.fillRect(0, y, w, 12); } });
export function yaziDoku(metin, { zemin = '#1e3a8a', renk = '#fff', w = 256, h = 128, punto = 74, cerceve = null } = {}) {
  return doku(w, h, g => { g.fillStyle = zemin; g.fillRect(0, 0, w, h); if (cerceve) { g.strokeStyle = cerceve; g.lineWidth = 8; g.strokeRect(4, 4, w - 8, h - 8); }
    g.fillStyle = renk; g.font = `700 ${punto}px "Segoe UI"`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(metin, w / 2, h / 2 + 4); });
}
export const plakaDoku = p => doku(256, 56, (g, w, h) => { g.fillStyle = '#fff'; g.fillRect(0, 0, w, h); g.fillStyle = '#1d4ed8'; g.fillRect(0, 0, 26, h); g.fillStyle = '#fff'; g.font = '700 15px "Segoe UI"'; g.fillText('TR', 4, 48); g.fillStyle = '#111'; g.font = '700 40px "Segoe UI"'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(p, 141, 30); g.strokeStyle = '#111'; g.lineWidth = 3; g.strokeRect(1, 1, w - 2, h - 2); });

// ------------------------------------------------------------------ Malzeme ve parça yardımcıları
const hazir = new Map();
export function mat(renk, puruz = .6, metal = 0, ek) {
  const k = ek ? null : `${renk}|${puruz}|${metal}`;
  if (k && hazir.has(k)) return hazir.get(k);
  const m = new THREE.MeshStandardMaterial({ color: renk, roughness: puruz, metalness: metal, envMapIntensity: .5, ...ek });
  if (k) hazir.set(k, m); return m;
}
export const lastik = mat(0x17181a, .92), celik = mat(0x9aa3ad, .35, .8), koyu = mat(0x23272d, .55, .2), camM = new THREE.MeshPhysicalMaterial({ color: 0x1b2a38, roughness: .08, metalness: .1, clearcoat: 1, envMapIntensity: 1.2 });
export function kutu(ust, w, h, d, m, x, y, z, yumusak = 0) {
  const o = new THREE.Mesh(yumusak ? new RoundedBoxGeometry(w, h, d, 3, yumusak) : new THREE.BoxGeometry(w, h, d), m);
  o.position.set(x, y, z); o.castShadow = o.receiveShadow = true; ust.add(o); return o;
}
export function silindir(ust, r1, r2, h, m, x, y, z, eksen = 'y', dilim = 20) {
  const o = new THREE.Mesh(new THREE.CylinderGeometry(r1, r2, h, dilim), m);
  if (eksen === 'z') o.rotation.x = Math.PI / 2; else if (eksen === 'x') o.rotation.z = Math.PI / 2;
  o.position.set(x, y, z); o.castShadow = true; ust.add(o); return o;
}
/** Dönen tekerlek: dış grup direksiyon açısını, iç grup yuvarlanmayı taşır. */
function teker(ust, r, en, x, z, jant = celik) {
  const dis = new THREE.Group(), ic = new THREE.Group(); dis.position.set(x, r, z); dis.add(ic); ust.add(dis);
  silindir(ic, r, r, en, lastik, 0, 0, 0, 'z', 26); silindir(ic, r * .56, r * .56, en + .02, jant, 0, 0, 0, 'z', 16);
  for (let i = 0; i < 5; i++) { const a = i / 5 * Math.PI * 2; silindir(ic, r * .07, r * .07, en + .04, koyu, Math.cos(a) * r * .34, Math.sin(a) * r * .34, 0, 'z', 6); }
  return { dis, ic, r };
}

// ------------------------------------------------------------------ Paletli yük
export const PALET_H = .144;
export const paletGeo = (() => {   // euro palet: 5 üst tahta, 9 takoz, 3 alt tahta
  const p = [], ekle = (w, h, d, x, y, z) => { const g = new THREE.BoxGeometry(w, h, d); g.translate(x, y, z); p.push(g); };
  for (let i = 0; i < 6; i++) ekle(1.2, .022, .13, 0, .133, -.435 + i * .174);
  for (const x of [-.53, 0, .53]) { ekle(.13, .022, 1, x, .111, 0); ekle(.13, .02, 1, x, .01, 0); for (const z of [-.42, 0, .42]) ekle(.13, .08, .14, x, .06, z); }
  return mergeGeometries(p);
})();
export const koliGeo = new THREE.BoxGeometry(.585, .385, .485), filmGeo = new THREE.BoxGeometry(1.16, 1, .97);
export const bobinGeo = (() => { const g = new THREE.CylinderGeometry(.078, .108, .175, 14), m = new THREE.CylinderGeometry(.026, .03, .2, 7); return mergeGeometries([g, m]); })();
export const paletM = mat(0xffffff, .85, 0, { map: ahsapDoku }), koliM = mat(0xffffff, .82, 0, { map: koliDoku }), bobinM = mat(0xffffff, .95, 0, { map: iplikDoku });
export const filmM = new THREE.MeshPhysicalMaterial({ color: 0xffffff, transparent: true, opacity: .13, roughness: .12, clearcoat: 1, depthWrite: false, envMapIntensity: 1.4 });
export const TIPLER = { palet: [paletGeo, paletM], koli: [koliGeo, koliM], bobin: [bobinGeo, bobinM], film: [filmGeo, filmM] };
const birim = new THREE.Quaternion(), donuk = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), Math.PI);
/** Bir paletin parçaları, palet tabanının ortasına göre: [tip, matris, renk]. Aynı fonksiyon hem rafta hem forkliftte kullanılır. */
export function yukParcalari({ doluluk, bobinli, renk, sapma = 0, enCok = 1.25 }) {
  const l = [['palet', new THREE.Matrix4(), 0xffffff]];
  const ekle = (t, x, y, z, q, r, s = 1) => l.push([t, new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), q, new THREE.Vector3(1, s, 1)), r]);
  if (bobinli) {
    const kat = Math.max(1, Math.min(Math.floor(enCok / .2), Math.round(doluluk * 6)));
    for (let k = 0; k < kat; k++) for (let i = 0; i < 5; i++) for (let j = 0; j < 4; j++) ekle('bobin', -.46 + i * .23, PALET_H + .1 + k * .2, -.345 + j * .23, birim, renk);
    ekle('film', 0, PALET_H + kat * .1 + .01, 0, birim, 0xffffff, kat * .2 + .02);
  } else {
    const kat = Math.max(1, Math.min(Math.floor(enCok / .39), Math.round(doluluk * 3)));
    for (let k = 0; k < kat; k++) for (let i = 0; i < 2; i++) for (let j = 0; j < 2; j++) {
      const s = Math.sin(sapma + k * 7 + i * 3 + j * 11), t = .93 + .07 * s;
      ekle('koli', (i - .5) * .595 + s * .004, PALET_H + .195 + k * .39, (j - .5) * .495, j ? birim : donuk, new THREE.Color(t, t, t).getHex());
    }
  }
  return l;
}
export function yukGrubu(yuk) {
  const g = new THREE.Group(), say = {};
  const l = yukParcalari(yuk); for (const [t] of l) say[t] = (say[t] || 0) + 1;
  for (const t in say) {
    const im = new THREE.InstancedMesh(...TIPLER[t], say[t]); let i = 0; const c = new THREE.Color();
    for (const [tt, m, r] of l) if (tt === t) { im.setMatrixAt(i, m); im.setColorAt(i++, c.set(r)); }
    im.castShadow = t !== 'film'; im.receiveShadow = true; g.add(im);
  }
  return g;
}
export function yukAt(g) { g.removeFromParent(); g.traverse(o => o.isInstancedMesh && o.dispose()); }

// ------------------------------------------------------------------ İnsan
export function insanYap({ yelek = true, baret = 0xf6c915, pantolon = 0x27384f, ten = 0xd6a07c, oturan = false } = {}) {
  const g = new THREE.Group(), T = mat(ten, .65), P = mat(pantolon, .85), K = mat(0x2b4a7a, .85), A = mat(0x2a201a, .7), E = mat(0x30353c, .8);
  const Y = yelek ? mat(0xffffff, .8, 0, { map: yelekDoku }) : K;
  const uzuv = { govde: new THREE.Group() }; uzuv.govde.position.y = .93; g.add(uzuv.govde);
  const kapsul = (r, u) => new THREE.CapsuleGeometry(r, u, 6, 14);
  const parca = (ust, geo, m, x, y, z, sx = 1, sy = 1, sz = 1) => { const o = new THREE.Mesh(geo, m); o.position.set(x, y, z); o.scale.set(sx, sy, sz); o.castShadow = true; ust.add(o); return o; };
  const B = uzuv.govde;   // gövde önü +x
  const profil = [[0, 0], [.135, 0], [.142, .1], [.15, .25], [.172, .4], [.165, .49], [.09, .545], [.055, .56], [0, .56]].map(p => new THREE.Vector2(...p));
  parca(B, new THREE.LatheGeometry(profil, 24), Y, 0, .02, 0, .78, 1, 1.12);
  parca(B, new THREE.SphereGeometry(.14, 18, 12), P, 0, .01, 0, .82, .75, 1.06);
  parca(B, new THREE.CylinderGeometry(.05, .058, .1, 12), T, .005, .6, 0);
  const bas = uzuv.bas = new THREE.Group(); bas.position.set(.01, .64, 0); B.add(bas);
  parca(bas, new THREE.SphereGeometry(.105, 22, 18), T, 0, .1, 0, 1, 1.18, .88); parca(bas, new THREE.SphereGeometry(.02, 8, 8), T, .108, .085, 0, 1, 1.3, .8);
  for (const s of [-1, 1]) { parca(bas, new THREE.SphereGeometry(.011, 8, 8), E, .094, .118, s * .037); parca(bas, new THREE.SphereGeometry(.02, 8, 8), T, 0, .1, s * .092, .7, 1.2, .5); }
  parca(bas, new THREE.SphereGeometry(.108, 18, 10, 0, 6.29, 0, 1.7), mat(0x2c211b, .95), -.012, .115, 0, 1, 1.1, .92);
  if (baret) { const M = mat(baret, .35); parca(bas, new THREE.SphereGeometry(.128, 24, 12, 0, 6.29, 0, 1.57), M, 0, .15, 0, 1.06, .98, .95); parca(bas, new THREE.CylinderGeometry(.135, .14, .014, 24), M, .02, .153, 0, 1.14, 1, .95); }
  for (const [ad, s] of [['sol', -1], ['sag', 1]]) {
    const kalca = new THREE.Group(); kalca.position.set(0, -.02, s * .085); B.add(kalca); parca(kalca, kapsul(.07, .29), P, 0, -.2, 0, 1, 1, .95);
    const diz = new THREE.Group(); diz.position.y = -.43; kalca.add(diz); parca(diz, kapsul(.054, .3), P, 0, -.19, 0);
    const bilek = new THREE.Group(); bilek.position.y = -.41; diz.add(bilek); parca(bilek, new RoundedBoxGeometry(.27, .09, .1, 3, .035), A, .055, -.03, 0);
    const omuz = new THREE.Group(); omuz.position.set(0, .47, s * .19); B.add(omuz); parca(omuz, new THREE.SphereGeometry(.062, 14, 10), K, 0, -.01, 0); parca(omuz, kapsul(.047, .2), K, 0, -.14, 0);
    const dirsek = new THREE.Group(); dirsek.position.y = -.29; omuz.add(dirsek); parca(dirsek, kapsul(.039, .18), K, 0, -.11, 0);
    const el = parca(dirsek, new THREE.SphereGeometry(.043, 12, 10), E, 0, -.265, 0, 1, 1.35, .7);
    uzuv[ad] = { kalca, diz, bilek, omuz, dirsek, el };
  }
  if (oturan) for (const ad of ['sol', 'sag']) { const u = uzuv[ad]; u.kalca.rotation.z = 1.42; u.diz.rotation.z = -1.35; u.omuz.rotation.z = .75; u.dirsek.rotation.z = .75; }
  g.userData = { uzuv, faz: 0, yuru: 0 };
  return g;
}
/** Yürüyüş: adım evresi gidilen yola bağlıdır, bu yüzden ayak yerde kaymaz. hiz 0 olunca duruşa yumuşak geçer. */
export function insanCanlandir(insan, dt, hiz, { itiyor = false, okutma = null } = {}) {
  const d = insan.userData, u = d.uzuv, y = d.yuru += (Math.min(1, hiz / 1.1) - d.yuru) * Math.min(1, dt * 7);
  d.faz += hiz * dt / .74 * Math.PI; d.nefes = (d.nefes || 0) + dt;
  for (const [ad, k] of [['sol', 0], ['sag', Math.PI]]) {
    const f = d.faz + k, s = Math.sin(f), c = Math.cos(f), p = u[ad];
    p.kalca.rotation.z = (s * .46 + .05) * y;                                      // öne savrulma
    p.diz.rotation.z = -(c > 0 ? Math.pow(c, 1.3) * 1.02 : .08 + .1 * Math.max(0, s)) * y;   // havadaki bacağın dizi bükülür
    p.bilek.rotation.z = (s > .3 ? .22 * s : c < 0 ? -.18 * Math.max(0, -s) : -.1) * y - p.kalca.rotation.z * .25;
    const nefes = Math.sin(d.nefes * 1.7) * .015;
    let om = -s * .42 * y + nefes, di = .22 + .25 * y + .12 * Math.max(0, -s) * y, yan = (ad === 'sol' ? -1 : 1) * -.07;
    if (itiyor) { om = -.38; di = .1; yan = 0; }
    if (okutma !== null && ad === 'sag') { om = 1.15 + okutma * .55; di = .5; yan = 0; } else if (okutma !== null) { om = .55; di = 1.1; }
    const a = Math.min(1, dt * 9); p.omuz.rotation.z += (om - p.omuz.rotation.z) * a; p.dirsek.rotation.z += (di - p.dirsek.rotation.z) * a; p.omuz.rotation.x += (yan - p.omuz.rotation.x) * a;
  }
  const B = u.govde; B.position.y = .925 + (Math.abs(Math.cos(d.faz)) * .032 - .02) * y; B.position.z = Math.sin(d.faz) * .022 * y;
  B.rotation.y = -Math.sin(d.faz) * .1 * y; B.rotation.z = -.05 * y; B.rotation.x = Math.sin(d.faz) * .03 * y;
  u.bas.rotation.y = Math.sin(d.faz) * .08 * y + (y < .2 && okutma === null ? Math.sin(d.nefes * .45) * .35 : 0); u.bas.rotation.z = okutma !== null ? .1 + okutma * .3 : 0;
}

// ------------------------------------------------------------------ Forklift (denge ağırlıklı). Başlangıç noktası ön aks ortasıdır.
export const FORK_YUK = 1.02;   // ön akstan yük merkezine
export function forkliftYap({ renk = 0xf2a20c, no = '1' } = {}) {
  const f = new THREE.Group(), R = mat(renk, .38, .1), S = mat(0x2a2e34, .6, .15);
  kutu(f, 1.25, .34, 1.02, R, -.72, .5, 0, .06); kutu(f, .62, .62, 1.06, R, -1.52, .68, 0, .16); kutu(f, .1, .3, .96, S, -1.84, .5, 0, .04);
  kutu(f, .5, .34, .8, R, -1.14, .82, 0, .07); kutu(f, .5, .05, .96, S, -.5, .4, 0); kutu(f, .5, .52, .9, R, -.06, .62, 0, .08);
  for (const s of [-1, 1]) { const l = new THREE.Mesh(new THREE.PlaneGeometry(.42, .21), new THREE.MeshStandardMaterial({ map: yaziDoku('F' + no, { zemin: '#1f2937', punto: 84 }), roughness: .6 })); l.position.set(-1.5, .72, s * .534); if (s < 0) l.rotation.y = Math.PI; f.add(l); }
  kutu(f, .46, .1, .48, koyu, -.98, 1.03, 0, .04); kutu(f, .1, .48, .46, koyu, -1.23, 1.28, 0, .04).rotation.z = .12;                 // koltuk
  const dir = new THREE.Group(); dir.position.set(-.36, 1.16, 0); dir.rotation.z = .55; f.add(dir); silindir(dir, .02, .02, .5, koyu, 0, -.22, 0); const simit = new THREE.Mesh(new THREE.TorusGeometry(.15, .016, 8, 24), koyu); simit.rotation.x = Math.PI / 2; dir.add(simit);
  for (const s of [-1, 1]) { const on = silindir(f, .026, .026, 1.36, S, -.1, 1.52, s * .46); on.rotation.z = .16; const ar = silindir(f, .026, .026, 1.3, S, -1.37, 1.58, s * .46); ar.rotation.z = -.06; kutu(f, 1.22, .045, .05, S, -.8, 2.2, s * .46); }
  for (let i = 0; i < 7; i++) kutu(f, .035, .03, .92, S, -.27 - i * .18, 2.2, 0);
  const surucu = insanYap({ oturan: true, baret: 0xffffff }); surucu.position.set(-1, .14, 0); f.add(surucu);
  const tepe = new THREE.Mesh(new THREE.CylinderGeometry(.05, .055, .1, 14), new THREE.MeshStandardMaterial({ color: 0xff8a00, emissive: 0xff7a00, emissiveIntensity: 2 })); tepe.position.set(-1.25, 2.28, 0); f.add(tepe);
  for (const s of [-1, 1]) { const l = new THREE.Mesh(new THREE.CylinderGeometry(.05, .05, .04, 14), new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0xfff3cf, emissiveIntensity: 1.6 })); l.rotation.z = Math.PI / 2; l.position.set(.02, 2.08, s * .4); f.add(l); }
  const mavi = new THREE.Mesh(new THREE.CircleGeometry(.24, 24), new THREE.MeshBasicMaterial({ color: 0x2f7bff, transparent: true, opacity: .65, depthWrite: false })); mavi.rotation.x = -Math.PI / 2; f.add(mavi);
  // Üç kademeli asansör
  const direk = new THREE.Group(); direk.position.set(.26, 0, 0); f.add(direk); const kademe = [];
  for (let k = 0; k < 3; k++) { const g = new THREE.Group(); direk.add(g); const z = .36 - k * .055; for (const s of [-1, 1]) kutu(g, .07, 1.95, .05, k ? celik : S, k * .012, 1.09, s * z); kutu(g, .05, .07, z * 2, k ? celik : S, -.01, 2.03, 0); if (!k) kutu(g, .05, .08, z * 2, S, -.01, .2, 0); kademe.push(g); }
  silindir(direk, .035, .035, 1.7, celik, -.05, 1.05, 0); for (const s of [-1, 1]) { const e = silindir(f, .03, .03, .5, celik, .05, .72, s * .3); e.rotation.z = 1.1; }
  const tabla = new THREE.Group(); direk.add(tabla);   // çatal tablası
  kutu(tabla, .04, .09, .94, S, .07, .1, 0); kutu(tabla, .04, .09, .94, S, .07, .46, 0); for (let i = 0; i < 7; i++) kutu(tabla, .025, .82, .025, S, .06, .72, -.42 + i * .14); kutu(tabla, .03, .03, .88, S, .06, 1.13, 0);
  for (const s of [-1, 1]) { kutu(tabla, .045, .46, .12, celik, .11, .24, s * .27); kutu(tabla, 1.12, .04, .12, celik, .66, .02, s * .27); }
  const yukYeri = new THREE.Group(); yukYeri.position.set(FORK_YUK - .26, -.075, 0); yukYeri.rotation.y = -Math.PI / 2; tabla.add(yukYeri);
  const onT = [teker(f, .29, .2, 0, .46), teker(f, .29, .2, 0, -.46)], arkaT = [teker(f, .23, .17, -1.42, .42), teker(f, .23, .17, -1.42, -.42)];
  const durum = { catal: .09, v: 0, t: 0 };
  function catalAyarla(y) { durum.catal = y; tabla.position.y = y; const k = Math.max(0, y - .35); kademe[1].position.y = k * .5; kademe[2].position.y = k * .92; }
  catalAyarla(.09);
  return { grup: f, yukYeri, catalAyarla, durum,
    canlandir(dt, v, egrilik) {   // egrilik: 1/yarıçap, işaretli
      durum.t += dt; for (const t of [...onT, ...arkaT]) t.ic.rotation.z -= v * dt / t.r;
      const a = -Math.atan(egrilik * 1.42); for (const t of arkaT) t.dis.rotation.y += (a - t.dis.rotation.y) * Math.min(1, dt * 6);
      simit.rotation.z += (egrilik * 2 - simit.rotation.z) * Math.min(1, dt * 5);
      tepe.material.emissiveIntensity = .4 + 3.2 * Math.pow(Math.max(0, Math.sin(durum.t * 7)), 4);
      mavi.position.set(v < -.05 ? -4 : 3.6, .012, 0); mavi.material.opacity = Math.abs(v) > .05 ? .6 : .15;
      surucu.userData.uzuv.bas.rotation.y += ((v < -.05 ? 2 : -egrilik * .6) - surucu.userData.uzuv.bas.rotation.y) * Math.min(1, dt * 5);   // geri giderken arkaya bakar
      surucu.userData.uzuv.govde.rotation.y += ((v < -.05 ? .45 : 0) - surucu.userData.uzuv.govde.rotation.y) * Math.min(1, dt * 5);
    } };
}

// ------------------------------------------------------------------ Transpalet
export function transpaletYap() {
  const g = new THREE.Group(), R = mat(0xc62828, .45, .1);
  for (const s of [-1, 1]) { kutu(g, 1.12, .05, .15, R, .62, .09, s * .19); silindir(g, .04, .04, .12, lastik, 1.08, .04, s * .19, 'z', 12); }
  kutu(g, .16, .36, .46, R, 0, .24, 0, .04); silindir(g, .085, .085, .16, lastik, -.03, .085, 0, 'z', 16);
  const kol = new THREE.Group(); kol.position.set(-.04, .3, 0); kol.rotation.z = .62; g.add(kol); silindir(kol, .018, .018, .98, koyu, 0, .49, 0); const h = new THREE.Mesh(new THREE.TorusGeometry(.12, .015, 8, 20, Math.PI), koyu); h.position.y = .97; h.rotation.y = Math.PI / 2; kol.add(h); silindir(kol, .014, .014, .24, koyu, 0, .97, 0, 'z', 8);
  const yukYeri = new THREE.Group(); yukYeri.position.set(.6, .03, 0); yukYeri.rotation.y = -Math.PI / 2; g.add(yukYeri);
  return { grup: g, yukYeri };
}

// ------------------------------------------------------------------ Tır: çekici + dorse. Başlangıç noktası çekicinin arka aksı (beşinci teker).
export const TIR = { zemin: 1.2, dorse: 13.6, arkaya: 12.4, en: 2.55, ic: 2.72 };   // arkaya: beşinci tekerden dorse arkasına
export function tirYap({ renk = 0x1d4ed8, plaka = '16 YMK 216', tente = '#f4f6f8', yazi = 'YUMAK İPLİK' } = {}) {
  const kok = new THREE.Group(), c = new THREE.Group(), d = new THREE.Group(); kok.add(c, d);
  const R = mat(renk, .28, .15), S = mat(0x20242a, .6, .2), tekerler = [], onlar = [];
  // Çekici
  kutu(c, 5.6, .22, .9, S, 1.5, .82, 0); kutu(c, 2.1, 2.45, 2.46, R, 3.35, 2.15, 0, .16); kutu(c, 1.5, .62, 2.3, R, 3.05, 3.62, 0, .2);
  const cam = kutu(c, .06, .98, 2.18, camM, 4.39, 2.62, 0, .025); cam.castShadow = false; for (const s of [-1, 1]) { kutu(c, .92, .78, .05, camM, 3.72, 2.58, s * 1.225, .02); kutu(c, .16, .5, .1, S, 4.3, 2.55, s * 1.44, .03); kutu(c, .05, 1.1, .03, celik, 3.12, 1.7, s * 1.24); kutu(c, .5, .1, .34, S, 3.6, .62, s * 1.12); kutu(c, 1.5, .6, .52, celik, 1.35, .86, s * .92, .1); kutu(c, 1.1, .06, .5, S, 0, 1.12, s * 1.02); kutu(c, 1.1, .06, .42, S, 3.7, 1.14, s * 1.05); }
  kutu(c, .1, .62, 2.1, S, 4.4, 1.5, 0, .03); for (let i = 0; i < 4; i++) kutu(c, .04, .03, 1.9, celik, 4.46, 1.3 + i * .14, 0); kutu(c, .2, .42, 2.46, R, 4.42, .78, 0, .06);
  const far = new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0xfff2d0, emissiveIntensity: 1.8 }), fren = new THREE.MeshStandardMaterial({ color: 0x9b1111, emissive: 0xff1a1a, emissiveIntensity: .5 });
  for (const s of [-1, 1]) kutu(c, .06, .2, .4, far, 4.52, .92, s * .94, .03).castShadow = false;
  silindir(c, .5, .5, .1, S, 0, 1.02, 0); silindir(c, .07, .07, 1.7, celik, 2.05, 2.5, 1);
  for (const s of [-1, 1]) { onlar.push(teker(c, .5, .32, 3.72, s * 1.03)); tekerler.push(teker(c, .5, .56, 0, s * .92)); }
  // Dorse
  const Z = TIR.zemin, x0 = 1.2, x1 = -TIR.arkaya, ort = (x0 + x1) / 2;
  kutu(d, TIR.dorse, .14, TIR.en, S, ort, Z - .07, 0); for (const s of [-1, 1]) kutu(d, TIR.dorse - 1, .2, .12, S, ort - .4, Z - .24, s * .5);
  const yan = doku(1024, 220, (g, w, h) => { g.fillStyle = tente; g.fillRect(0, 0, w, h); for (let x = 0; x < w; x += 46) { g.fillStyle = 'rgba(0,0,0,.055)'; g.fillRect(x, 0, 2, h); g.fillStyle = 'rgba(0,0,0,.35)'; g.fillRect(x + 20, h - 14, 5, 14); } const b = '#' + new THREE.Color(renk).getHexString(); g.fillStyle = b; g.fillRect(0, h * .74, w, 12); g.font = '800 92px "Segoe UI"'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(yazi, w / 2, h * .42); });
  const tenteM = mat(0xffffff, .55, 0, { map: yan, side: THREE.FrontSide }), icM = mat(0xdfe3e7, .8, 0, { side: THREE.BackSide });
  for (const s of [-1, 1]) { const t = new THREE.Mesh(new THREE.PlaneGeometry(TIR.dorse, TIR.ic), tenteM); t.position.set(ort, Z + TIR.ic / 2, s * TIR.en / 2); if (s < 0) t.rotation.y = Math.PI; t.castShadow = true; d.add(t); const ic = new THREE.Mesh(t.geometry, icM); ic.position.copy(t.position); ic.rotation.copy(t.rotation); d.add(ic); kutu(d, TIR.dorse, .1, .06, celik, ort, Z + TIR.ic, s * TIR.en / 2); kutu(d, TIR.dorse, .12, .05, celik, ort, Z + .02, s * TIR.en / 2); }
  kutu(d, .06, TIR.ic, TIR.en, mat(0xe6e9ed, .5), x0, Z + TIR.ic / 2, 0);
  const tavan = kutu(d, TIR.dorse, .05, TIR.en, mat(0xf1f3f5, .6), ort, Z + TIR.ic + .05, 0);
  const kapak = new THREE.Group(); d.add(kapak); for (const s of [-1, 1]) { kutu(kapak, .05, TIR.ic, TIR.en / 2 - .02, mat(0xe9ecef, .45, .1), x1 - .03, Z + TIR.ic / 2, s * TIR.en / 4); for (const q of [.2, .42]) silindir(kapak, .018, .018, TIR.ic - .1, celik, x1 - .07, Z + TIR.ic / 2, s * q * 1.2, 'y', 8); }
  kutu(d, .1, .14, TIR.en, S, x1 + .02, .62, 0); for (const s of [-1, 1]) { kutu(d, .06, .14, .42, fren, x1 - .04, .86, s * .95).castShadow = false; kutu(d, .1, .7, .1, S, -.9 - .9, .72, s * .7); for (const x of [-7.6, -8.95, -10.3]) tekerler.push(teker(d, .5, .4, x, s * .95)); kutu(d, 4.2, .05, .45, S, -8.95, 1.06, s * .98); }
  const pm = new THREE.MeshStandardMaterial({ map: plakaDoku(plaka), roughness: .5 });
  const po = new THREE.Mesh(new THREE.PlaneGeometry(.62, .14), pm); po.position.set(4.54, .66, 0); po.rotation.y = Math.PI / 2; c.add(po); const pa = po.clone(); pa.position.set(x1 - .09, .62, 0); pa.rotation.y = -Math.PI / 2; d.add(pa);
  return { grup: kok, cekici: c, dorse: d, tavan, kapak, plaka, far, fren,
    poz(p) { c.position.set(p.x, 0, p.z); c.rotation.y = p.h; d.position.set(p.x, 0, p.z); d.rotation.y = p.d; },
    canlandir(dt, v, egrilik = 0, frende = false) { for (const t of [...tekerler, ...onlar]) t.ic.rotation.z -= v * dt / t.r; for (const t of onlar) t.dis.rotation.y += (Math.atan(egrilik * 3.72) - t.dis.rotation.y) * Math.min(1, dt * 4); fren.emissiveIntensity = frende ? 3 : .5; } };
}

// ------------------------------------------------------------------ Yol: eşit aralıklı duruşlar {x,z,h,k(eğrilik)}; yön -1 ise geri geri sürülür
const ADIM = .05;
export const ileri = (p, m) => ({ x: p.x + Math.cos(p.h) * m, z: p.z - Math.sin(p.h) * m, h: p.h });
export function yayYolu(p, r, aci) {
  const n = Math.max(2, Math.ceil(r * Math.abs(aci) / ADIM)), s = Math.sign(aci), l = [];
  const mx = p.x + Math.cos(p.h + s * Math.PI / 2) * r, mz = p.z - Math.sin(p.h + s * Math.PI / 2) * r;
  for (let i = 0; i <= n; i++) { const h = p.h + aci * i / n; l.push({ x: mx - Math.cos(h + s * Math.PI / 2) * r, z: mz + Math.sin(h + s * Math.PI / 2) * r, h, k: s / r }); }
  return l;
}
export function duzYol(p, m) { const n = Math.max(1, Math.ceil(Math.abs(m) / ADIM)), l = []; for (let i = 0; i <= n; i++) l.push({ ...ileri(p, m * i / n), k: 0 }); return l; }
/** Köşeleri R yarıçaplı yaylarla yuvarlatılmış kırık çizgi. */
export function yuvarlakYol(noktalar, R) {
  const p = noktalar.filter((n, i) => !i || Math.hypot(n[0] - noktalar[i - 1][0], n[1] - noktalar[i - 1][1]) > .02), l = [];
  const yon = i => Math.atan2(-(p[i + 1][1] - p[i][1]), p[i + 1][0] - p[i][0]), boy = i => Math.hypot(p[i + 1][0] - p[i][0], p[i + 1][1] - p[i][1]);
  if (p.length < 2) return [];
  let bas = { x: p[0][0], z: p[0][1], h: yon(0) }, kullanilan = 0;
  for (let i = 0; i < p.length - 1; i++) {
    const h = yon(i), son = i === p.length - 2; bas.h = h;
    if (son) { l.push(...duzYol(bas, Math.max(0, boy(i) - kullanilan))); break; }
    let a = yon(i + 1) - h; a = Math.atan2(Math.sin(a), Math.cos(a));
    const t = Math.min(R * Math.tan(Math.abs(a) / 2), boy(i) - kullanilan, i + 1 === p.length - 2 ? boy(i + 1) : boy(i + 1) / 2);
    l.push(...duzYol(bas, Math.max(0, boy(i) - kullanilan - t))); bas = { ...l[l.length - 1], h };
    if (Math.abs(a) > .01 && t > .01) { const y = yayYolu(bas, t / Math.tan(Math.abs(a) / 2), a); l.push(...y); bas = { ...y[y.length - 1] }; }
    kullanilan = t;
  }
  return l;
}
export const tersYol = l => [...l].reverse();
/** Hız sınırlarını önceden hesaplar: virajda yavaşlar, sona gelirken fren mesafesi bırakır. */
export function yolHazirla(l, { enHiz = 2.4, ivme = .9, yanal = .9, yon = 1 } = {}) {
  const s = [0]; for (let i = 1; i < l.length; i++) s.push(s[i - 1] + Math.hypot(l[i].x - l[i - 1].x, l[i].z - l[i - 1].z));
  const v = l.map(p => Math.min(enHiz, p.k ? Math.sqrt(yanal / Math.abs(p.k)) : enHiz)); v[v.length - 1] = 0;
  for (let i = v.length - 2; i >= 0; i--) v[i] = Math.min(v[i], Math.sqrt(v[i + 1] ** 2 + 2 * ivme * (s[i + 1] - s[i])));
  return { l, s, v, ivme, yon, boy: s[s.length - 1] };
}
/** Yolu kare kare süren üreteç. a: {x,z,h,v,k,dur()}; olaylar: [[mesafe, iş]...] */
export function* sur(a, yol, olaylar = []) {
  let s = 0, i = 0; a.v = 0; const bekleyen = [...olaylar];
  while (s < yol.boy - .004) {
    const dt = yield;
    while (i < yol.s.length - 2 && yol.s[i + 1] <= s) i++;
    const ara = yol.s[i + 1] - yol.s[i], t = ara > 0 ? (s - yol.s[i]) / ara : 0, p = yol.l[i], q = yol.l[i + 1];
    const hedef = a.dur?.(yol.yon) ? 0 : Math.max(.06, yol.v[i] + (yol.v[i + 1] - yol.v[i]) * t), v = Math.abs(a.v);
    const yeni = v < hedef ? Math.min(hedef, v + yol.ivme * dt) : Math.max(hedef, v - (hedef === 0 ? 3.2 : 1.6) * yol.ivme * dt);
    a.v = yeni * yol.yon; s = Math.min(yol.boy, s + yeni * dt);
    let f = q.h - p.h; f = Math.atan2(Math.sin(f), Math.cos(f)); a.x = p.x + (q.x - p.x) * t; a.z = p.z + (q.z - p.z) * t; a.h = p.h + f * t; a.k = p.k || 0; a.kalan = yol.boy - s;
    while (bekleyen.length && s >= bekleyen[0][0]) bekleyen.shift()[1]();
  }
  const son = yol.l[yol.l.length - 1]; a.x = son.x; a.z = son.z; a.h = son.h; a.v = 0; a.k = 0; for (const o of bekleyen) o[1]();
}
export function* bekle(sn) { while (sn > 0) sn -= yield; }
export function* kosul(f) { while (!f()) yield; }

/**
 * Tırın rampadan çıkış izi: çekici yolu izler, dorse arkasından çekilir (gerçek römork denklemi). Aynı iz tersten oynatılınca
 * tır, sahadaki gibi önce rampayı geçip sonra geri geri yanaşır.
 */
export function tirIzi(bas, yolX, cikis = 150, R = 10) {
  const sgn = 1, l = yuvarlakYol([[bas.x, bas.z], [yolX, bas.z], [yolX, bas.z + sgn * cikis]], R); let d = bas.h; const iz = [];
  l.forEach((p, i) => { if (i) { const o = l[i - 1], ds = Math.hypot(p.x - o.x, p.z - o.z); d += Math.sin(p.h - d) * ds / 8.6; } iz.push({ ...p, d }); });
  return iz;
}
export function tirSur(tir, a) { return p => { tir.poz(p); }; }
/** İz üzerinde s metredeki duruş. */
export function izde(iz, s) { const i = Math.max(0, Math.min(iz.length - 1, Math.round(s / ADIM))); return iz[i]; }
export const IZ_ADIM = ADIM;
/** 0'dan boy'a yumuşak hızlanıp yavaşlayan ilerleme; her karede is(s, v) çağırır. */
export function* ilerle(boy, enHiz, ivme, is_) {
  let s = 0, v = 0;
  while (s < boy - .02) { const dt = yield; const h = Math.min(enHiz, Math.sqrt(2 * ivme * Math.max(.0005, boy - s))); v = Math.min(h, v + ivme * dt); s = Math.min(boy, s + v * dt); is_(s, v, dt, v >= h && h < enHiz * .98); }
  is_(boy, 0, .016, true);
}

/**
 * Temas gölgeli (GTAO) çizim: rafların altı, koli araları ve teker dipleri kararır. Kare hızı düşerse kendini kapatır,
 * böylece ekran kartı zayıf bilgisayarda hareket akıcı kalır.
 */
export function kaliteliCizim(cizer, sahne, kamera) {
  const hedef = new THREE.WebGLRenderTarget(4, 4, { type: THREE.HalfFloatType, samples: 2 });
  const b = new EffectComposer(cizer, hedef), ao = new GTAOPass(sahne, kamera, 4, 4);
  ao.updateGtaoMaterial({ radius: .5, distanceExponent: 1.4, thickness: 1, scale: 1.05, samples: 8, distanceFallOff: 1, screenSpaceRadius: false });
  ao.updatePdMaterial({ lumaPhi: 10, depthPhi: 2, normalPhi: 3, radius: 8, radiusExponent: 1.5, rings: 2, samples: 8 });
  // Saydam ve ışıklı yüzeyler temas gölgesine katılmaz
  const gizle = ao.overrideVisibility.bind(ao);
  ao.overrideVisibility = () => { gizle(); sahne.traverse(o => { if (o.isSprite || (o.isMesh && o.material.transparent)) { if (!ao._visibilityCache.has(o)) ao._visibilityCache.set(o, o.visible); o.visible = false; } }); };
  b.addPass(new RenderPass(sahne, kamera)); b.addPass(ao); b.addPass(new OutputPass());
  cizer.shadowMap.autoUpdate = false;
  // Tümleşik ekran kartında (dizüstüler) temas gölgesi kapalı başlar: yükün yarısından çoğu ondan gelir
  const gl = cizer.getContext(), bilgi = gl.getExtension("WEBGL_debug_renderer_info"), kart = String(gl.getParameter(bilgi ? bilgi.UNMASKED_RENDERER_WEBGL : gl.RENDERER));
  let duzey = /Radeon\(TM\) (RX )?(Vega \d+ )?Graphics|Intel|Iris|Basic Render|SwiftShader/i.test(kart) ? 1 : 0, sure = 0, vuru = 0, isinma = 2, golge = 0;   // düzey: 0 tam, 1 temas gölgesiz, 2 ayrıca düşük çözünürlük
  return { get acik() { return duzey === 0; }, get duzey() { return duzey; }, set duzey(v) { duzey = v; },
    boyut(w, h) { b.setPixelRatio(cizer.getPixelRatio()); b.setSize(w, h); },
    /** Ekranın yenileme temposunu izler; bilgisayar yetişemiyorsa kaliteyi bir basamak düşürür. */
    olc(dt) { if (duzey > 1 || dt > .5 || (isinma -= dt) > 0) return; sure += dt; vuru++; if (sure < 2.5) return; if (vuru / sure < 40) { duzey++; isinma = 1.5; if (duzey === 2) cizer.setPixelRatio(.8); } sure = vuru = 0; },
    ciz() { cizer.shadowMap.needsUpdate = golge++ % 2 === 0; duzey ? cizer.render(sahne, kamera) : b.render(); } };
}

/** Çizim döngüsü: normalde 30, fareyle gezerken 60 kare; pencere arkadayken 8, simge durumunda hiç çizmez (ekran kartını yormasın). */
export function donguKur(cizer, cizim, kareCiz) {
  let sonKare = 0, sonVuru = 0, etkin = 0, uyku = 0; const kipirda = () => { uyku = 0; etkin = performance.now() + 1200; }; let basili = false;
  window.uyku = v => { uyku = v; };
  const el = cizer.domElement; el.addEventListener('pointerdown', () => { basili = true; kipirda(); }); addEventListener('pointerup', () => basili = false); el.addEventListener('wheel', kipirda, { passive: true }); addEventListener('keydown', kipirda);
  cizer.setAnimationLoop(t => {
    if (!uyku && sonVuru) cizim.olc((t - sonVuru) / 1000); sonVuru = t;
    if (uyku === 2) return;
    const hedef = uyku ? 8 : basili || performance.now() < etkin ? 60 : 30;
    if (t - sonKare < 1000 / hedef - 5) return;
    const dt = sonKare ? (t - sonKare) / 1000 : .016; sonKare = t; kareCiz(dt); cizim.ciz();
  });
}

/** Tesis çevresi: çim, bordür, tel çit, ağaçlar, komşu binalar, aydınlatma direkleri ve uzaklık sisi. */
export function cevreYap(sahne, { x1, x2, z1, z2, y = 0, bos = null, zemin = true }) {
  sahne.fog = new THREE.Fog(sahne.background.getHex(), 75, 210);
  const cimM = mat(0xffffff, 1, 0, { map: doku(256, 256, (g, w, h) => { g.fillStyle = '#6f8f55'; g.fillRect(0, 0, w, h); for (let i = 0; i < 5000; i++) { g.fillStyle = `rgba(${rs() > .5 ? '150,180,105' : '55,80,40'},.25)`; g.fillRect(rs() * w, rs() * h, 1.5, 3); } }, [90, 90]) });
  if (zemin) { const c = new THREE.Mesh(new THREE.PlaneGeometry(700, 700), cimM); c.rotation.x = -Math.PI / 2; c.position.set((x1 + x2) / 2, y - .06, (z1 + z2) / 2); c.receiveShadow = true; sahne.add(c); }
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), ic = (x, z) => bos && x > bos[0] && x < bos[1] && z > bos[2] && z < bos[3];
  // Çit
  const dir = [], tel = []; const kenar = (ax, az, bx, bz) => { const u = Math.hypot(bx - ax, bz - az), n = Math.ceil(u / 3); for (let i = 0; i < n; i++) { const t = i / n, cx = ax + (bx - ax) * t, cz = az + (bz - az) * t; if (ic(cx, cz)) continue; dir.push([cx, cz]); tel.push([ax + (bx - ax) * (t + .5 / n), az + (bz - az) * (t + .5 / n), u / n, Math.atan2(-(bz - az), bx - ax)]); } };
  kenar(x1, z1, x1, z2); kenar(x1, z1, x2, z1); kenar(x1, z2, x2, z2); kenar(x2, z1, x2, z2);
  const D = new THREE.InstancedMesh(new THREE.CylinderGeometry(.035, .035, 2.2, 8), celik, dir.length); dir.forEach(([x, z], i) => D.setMatrixAt(i, m.makeTranslation(x, y + 1.1, z))); sahne.add(D);
  const td = doku(64, 64, (g, w) => { g.clearRect(0, 0, w, w); g.strokeStyle = '#8d979f'; g.lineWidth = 3; g.beginPath(); g.moveTo(0, 0); g.lineTo(w, w); g.moveTo(w, 0); g.lineTo(0, w); g.stroke(); }, [16, 11]);
  const T = new THREE.InstancedMesh(new THREE.PlaneGeometry(1, 2), new THREE.MeshStandardMaterial({ map: td, transparent: true, side: THREE.DoubleSide, roughness: .7, depthWrite: false }), tel.length); tel.forEach(([x, z, u, a], i) => T.setMatrixAt(i, m.compose(new THREE.Vector3(x, y + 1.05, z), q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), a), new THREE.Vector3(u, 1, 1)))); sahne.add(T);
  // Ağaçlar: gövde ve üç öbek yaprak
  const yer = []; for (let i = 0; i < 90; i++) { const k = i % 4, t = rs(), d = 3 + rs() * 16; const x = k === 0 ? x1 - d : k === 1 ? x2 + d : x1 + (x2 - x1) * t, z = k === 2 ? z1 - d : k === 3 ? z2 + d : z1 + (z2 - z1) * t; if (!ic(x, z)) yer.push([x, z, .8 + rs() * .7]); }
  const yaprak = mergeGeometries([[0, 3.4, 0, 1.35], [.75, 2.9, .3, 1], [-.65, 2.8, -.4, 1.05], [.1, 4.3, -.1, .95]].map(([x, h, z, r]) => { const g = new THREE.IcosahedronGeometry(r, 3), p = g.attributes.position; for (let i = 0; i < p.count; i++) { const f = 1 + .13 * Math.sin(p.getX(i) * 9) * Math.cos(p.getZ(i) * 8 + p.getY(i) * 7); p.setXYZ(i, p.getX(i) * f, p.getY(i) * f, p.getZ(i) * f); } g.computeVertexNormals(); g.translate(x, h, z); return g; }));
  const Y = new THREE.InstancedMesh(yaprak, mat(0xffffff, .95, 0, { envMapIntensity: .25 }), yer.length), G = new THREE.InstancedMesh(new THREE.CylinderGeometry(.1, .17, 2.6, 8).translate(0, 1.3, 0), mat(0x5d4632, .95), yer.length), renk = new THREE.Color();
  yer.forEach(([x, z, s], i) => { m.compose(new THREE.Vector3(x, y - .05, z), q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), i), new THREE.Vector3(s, s, s)); Y.setMatrixAt(i, m); G.setMatrixAt(i, m); Y.setColorAt(i, renk.setHSL(.25 + rs() * .06, .34, .26 + rs() * .1)); }); Y.castShadow = G.castShadow = true; sahne.add(Y, G);
  // Uzakta komşu fabrikalar
  for (const [x, z, w, h, d] of [[x1 - 55, z1 + 5, 34, 9, 46], [x1 - 60, z2 + 10, 28, 12, 34], [(x1 + x2) / 2 - 20, z1 - 60, 60, 10, 26], [(x1 + x2) / 2 + 45, z1 - 66, 34, 14, 30]]) { const b = kutu(sahne, w, h, d, mat(0xffffff, .8, 0, { map: panelDoku(w / 4, 1) }), x, y + h / 2, z); b.castShadow = false; kutu(sahne, w + .4, .7, d + .4, mat(0x475569, .7), x, y + h, z).castShadow = false; }
}
export function direk(sahne, x, z, y, yon = 1) { silindir(sahne, .07, .11, 7, celik, x, y + 3.5, z, 'y', 10); kutu(sahne, 1.5, .08, .1, celik, x + yon * .7, y + 7, z); kutu(sahne, .6, .07, .26, new THREE.MeshStandardMaterial({ color: 0xffffff, emissive: 0xfff4d6, emissiveIntensity: .9 }), x + yon * 1.3, y + 6.95, z); }
