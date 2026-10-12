// Generates SnipTool.ico (16-256 px): a blue-to-violet rounded square with white crop-frame
// corners around a small captured picture (mountains and sun).
//   node make-icon.js [preview.png]       writes SnipTool.ico next to this file
// Pure Node, no dependencies. Shapes are signed-distance functions rendered with 4x4 supersampling
// for smooth edges at every size.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const SIZES = [16, 24, 32, 48, 64, 128, 256];

// ---- shapes (coordinates are -0.5..0.5 across the icon, y pointing down) ---------------------
const rrect = (x, y, cx, cy, hw, hh, r) => {
  const dx = Math.abs(x - cx) - (hw - r), dy = Math.abs(y - cy) - (hh - r);
  return Math.hypot(Math.max(dx, 0), Math.max(dy, 0)) + Math.min(Math.max(dx, dy), 0) - r;
};
const rect = (x, y, cx, cy, hw, hh) => rrect(x, y, cx, cy, hw, hh, 0);
const circle = (x, y, cx, cy, r) => Math.hypot(x - cx, y - cy) - r;
// > 0 inside the triangle, -1 outside (a mask, not a true distance)
const tri = (x, y, a, b, c) => {
  const s = (p, q) => (x - q[0]) * (p[1] - q[1]) - (p[0] - q[0]) * (y - q[1]);
  const d1 = s(a, b), d2 = s(b, c), d3 = s(c, a);
  return (d1 < 0 && d2 < 0 && d3 < 0) || (d1 > 0 && d2 > 0 && d3 > 0) ? 1 : -1; // same side of all three edges = inside
};

const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
const BLUE = [0, 160, 255], VIOLET = [110, 70, 230];
const WHITE = [255, 255, 255], MOUNT1 = [108, 99, 255], MOUNT2 = [41, 182, 246], SUN = [255, 193, 7];

/** Colour (r,g,b,a 0-1) at one point for an icon of `size` px. */
function sample(x, y, size) {
  // thicker frame corners at small sizes so they stay visible
  const T = size <= 24 ? 0.095 : size <= 32 ? 0.078 : 0.062, L = size <= 24 ? 0.19 : 0.16, F = 0.355;

  if (rrect(x, y, 0, 0, 0.47, 0.47, 0.2) > 0) return [0, 0, 0, 0];
  let c = mix(BLUE, VIOLET, (x + y + 1) / 2);
  const over = (rgb, a = 1) => { c = mix(c, rgb, a); };

  // the captured picture
  if (rrect(x, y, 0, 0.01, 0.215, 0.165, 0.035) < 0) {
    over(WHITE, 0.97);
    if (size > 16) {
      if (tri(x, y, [-0.2, 0.185], [-0.07, -0.01], [0.07, 0.185]) > 0) over(MOUNT1);
      if (tri(x, y, [-0.01, 0.185], [0.095, 0.04], [0.2, 0.185]) > 0) over(MOUNT2);
      if (circle(x, y, 0.105, -0.07, 0.04) < 0) over(SUN);
    }
  }
  // crop-frame corners
  for (const sx of [-1, 1]) for (const sy of [-1, 1]) {
    const arm = L / 2 + T / 4;
    const horizontal = rect(x, y, sx * (F - L / 2 + T / 4), sy * F, arm, T / 2);
    const vertical = rect(x, y, sx * F, sy * (F - L / 2 + T / 4), T / 2, arm);
    if (Math.min(horizontal, vertical) < 0) over(WHITE);
  }
  return [c[0], c[1], c[2], 1];
}

function render(size) {
  const SS = 4, px = Buffer.alloc(size * size * 4);
  for (let j = 0; j < size; j++) for (let i = 0; i < size; i++) {
    let r = 0, g = 0, b = 0, a = 0;
    for (let sj = 0; sj < SS; sj++) for (let si = 0; si < SS; si++) {
      const s = sample(((i + (si + 0.5) / SS) / size) - 0.5, ((j + (sj + 0.5) / SS) / size) - 0.5, size);
      r += s[0] * s[3]; g += s[1] * s[3]; b += s[2] * s[3]; a += s[3];
    }
    const n = SS * SS, o = (j * size + i) * 4;
    px[o] = a ? Math.round(r / a) : 0; px[o + 1] = a ? Math.round(g / a) : 0; px[o + 2] = a ? Math.round(b / a) : 0;
    px[o + 3] = Math.round((a / n) * 255);
  }
  return px;
}

// ---- encoders ---------------------------------------------------------------------------------
const crcTable = Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c >>> 0; });
const crc32 = (b) => { let c = 0xffffffff; for (const v of b) c = crcTable[(c ^ v) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
function png(size, px) {
  const chunk = (type, data) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
    const td = Buffer.concat([Buffer.from(type), data]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td));
    return Buffer.concat([len, td, crc]);
  };
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(size, 0); ihdr.writeUInt32BE(size, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((size * 4 + 1) * size);
  for (let y = 0; y < size; y++) px.copy(raw, y * (size * 4 + 1) + 1, y * size * 4, (y + 1) * size * 4);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
// Classic BMP-in-ICO entry (works everywhere, including very old tools)
function dib(size, px) {
  const header = Buffer.alloc(40);
  header.writeUInt32LE(40, 0); header.writeInt32LE(size, 4); header.writeInt32LE(size * 2, 8);
  header.writeUInt16LE(1, 12); header.writeUInt16LE(32, 14);
  const pixels = Buffer.alloc(size * size * 4);
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const s = (y * size + x) * 4, d = ((size - 1 - y) * size + x) * 4; // bottom-up, BGRA
    pixels[d] = px[s + 2]; pixels[d + 1] = px[s + 1]; pixels[d + 2] = px[s]; pixels[d + 3] = px[s + 3];
  }
  const maskRow = Math.ceil(size / 32) * 4;
  return Buffer.concat([header, pixels, Buffer.alloc(maskRow * size)]); // AND mask: all zero (alpha does the work)
}

const images = SIZES.map((s) => { const px = render(s); return { size: s, px, data: s >= 64 ? png(s, px) : dib(s, px) }; });
const head = Buffer.alloc(6); head.writeUInt16LE(1, 2); head.writeUInt16LE(images.length, 4);
let offset = 6 + images.length * 16;
const dir = images.map((im) => {
  const e = Buffer.alloc(16);
  e[0] = im.size === 256 ? 0 : im.size; e[1] = im.size === 256 ? 0 : im.size;
  e.writeUInt16LE(1, 4); e.writeUInt16LE(32, 6); e.writeUInt32LE(im.data.length, 8); e.writeUInt32LE(offset, 12);
  offset += im.data.length;
  return e;
});
const out = path.join(__dirname, 'SnipTool.ico');
fs.writeFileSync(out, Buffer.concat([head, ...dir, ...images.map((im) => im.data)]));
console.log('wrote', out, fs.statSync(out).size, 'bytes:', SIZES.join(', '), 'px');

// optional preview: the 256 px icon, plus 16/24/32/48 enlarged 6x (nearest neighbour) to judge small sizes
if (process.argv[2]) {
  const big = images.find((i) => i.size === 256);
  fs.writeFileSync(process.argv[2], big.data);
  const small = SIZES.filter((s) => s <= 48), W = small.reduce((a, s) => a + s * 6 + 12, 12), H = 48 * 6 + 24;
  const sheet = Buffer.alloc(W * H * 4);
  for (let i = 0; i < W * H; i++) { sheet[i * 4] = 40; sheet[i * 4 + 1] = 40; sheet[i * 4 + 2] = 44; sheet[i * 4 + 3] = 255; }
  let x0 = 12;
  for (const s of small) {
    const px = images.find((i) => i.size === s).px;
    for (let y = 0; y < s * 6; y++) for (let x = 0; x < s * 6; x++) {
      const src = (Math.floor(y / 6) * s + Math.floor(x / 6)) * 4, dst = ((12 + y) * W + x0 + x) * 4, a = px[src + 3] / 255;
      for (let k = 0; k < 3; k++) sheet[dst + k] = Math.round(px[src + k] * a + sheet[dst + k] * (1 - a));
    }
    x0 += s * 6 + 12;
  }
  fs.writeFileSync(process.argv[2].replace(/\.png$/, '-small.png'), png2(W, H, sheet));
}
function png2(w, h, px) { // non-square PNG for the preview sheet
  const chunk = (type, data) => { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]); };
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) px.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}
