import * as THREE from 'three';

export const HAND_SIZE_MULTIPLIER = 1.18;

// Neutral joint centers in hand-local units. The thumb has its own base,
// direction and two phalanges; the other four digits each have three.
const DIGITS = [
  { x: -27, y: -10, z: -0.5, angle: 1.02, length: 37, width: 8.8, depth: 8.0, first: 0.53, second: 0.53, rest: 0.15 },
  { x: -22, y: 22, z: 2.1, angle: 0.12, length: 56, width: 7.5, depth: 6.9, first: 0.43, second: 0.72, rest: 0.07 },
  { x: -7, y: 27, z: 2.5, angle: 0.025, length: 61, width: 7.8, depth: 7.1, first: 0.43, second: 0.72, rest: 0.09 },
  { x: 8.5, y: 25, z: 1.9, angle: -0.08, length: 57, width: 7.1, depth: 6.6, first: 0.43, second: 0.72, rest: 0.12 },
  { x: 22, y: 18, z: 0.4, angle: -0.18, length: 46, width: 6.2, depth: 5.7, first: 0.43, second: 0.72, rest: 0.17 },
].map((digit, index) => ({
  ...digit, index, sin: Math.sin(digit.angle), cos: Math.cos(digit.angle),
}));

// Wrist taper, metacarpal width, and dorsal/palmar thickness.
const PALM = [
  [-54, -2, 17, 8.5, -2.7],
  [-43, -2, 18.6, 10, -2.2],
  [-29, -3.1, 22.4, 12.2, -1.7],
  [-13, -1.5, 26.4, 12.8, -0.8],
  [4, -0.6, 29.8, 11.9, 0.1],
  [19, -0.9, 29.9, 10.2, 0.8],
  [32, -5.9, 23.7, 7.1, 1.1],
];
const FINGER = [
  [-0.16, 1.05, 0.97], [0.03, 1.00, 1.00], [0.24, 0.87, 0.87],
  [0.43, 0.90, 0.87], [0.58, 0.78, 0.78], [0.72, 0.78, 0.74],
  [0.84, 0.74, 0.69], [0.94, 0.66, 0.60], [1.0, 0.40, 0.38], [1.042, 0.04, 0.04],
];

const skin = new THREE.Color(0xcd9377);
const warm = new THREE.Color(0xdba48a);
const nail = new THREE.Color(0xe5bfae);
const cuff = new THREE.Color(0x485153);
const paint = new THREE.Color();
const smoothMin = (a, b, radius) => {
  const blend = Math.max(radius - Math.abs(a - b), 0) / radius;
  return Math.min(a, b) - blend * blend * radius * 0.25;
};
const mix = THREE.MathUtils.lerp;
const smooth = THREE.MathUtils.smoothstep;

function section(profile, position) {
  for (let i = 1; i < profile.length; i++) {
    if (position <= profile[i][0]) return i;
  }
  return profile.length - 1;
}

function palmField(x, y, z) {
  const i = section(PALM, y);
  const a = PALM[i - 1];
  const b = PALM[i];
  const t = THREE.MathUtils.clamp((y - a[0]) / (b[0] - a[0]), 0, 1);
  const width = mix(a[2], b[2], t);
  const depth = mix(a[3], b[3], t);
  const contour = (Math.hypot((x - mix(a[1], b[1], t)) / width, (z - mix(a[4], b[4], t)) / depth) - 1) * depth;
  const knuckleLine = 32 - 0.15 * Math.abs(x + 7) - 0.13 * Math.max(0, x);
  const wrist = Math.max(-54 - y, y - knuckleLine);
  const thenar = (Math.hypot((x + 19.5) / 14.5, (y + 14) / 19, (z + 0.6) / 11.4) - 1) * 11.4;
  return smoothMin(-smoothMin(-contour, -wrist, 4.2), thenar, 4);
}

function fingerField(digit, x, y, z, sample) {
  const dx = x - digit.x;
  const dy = y - digit.y;
  const along = (-dx * digit.sin + dy * digit.cos) / digit.length;
  const across = dx * digit.cos + dy * digit.sin;
  const dz = z - digit.z;
  const end = Math.max((-0.17 - along) * digit.length, (along - 1.044) * digit.length);
  if (end > 10 || Math.abs(across) > digit.width + 12 || Math.abs(dz) > digit.depth + 10) {
    return Math.max(end, Math.abs(across) - digit.width, Math.abs(dz) - digit.depth);
  }
  const i = section(FINGER, along);
  const a = FINGER[i - 1];
  const b = FINGER[i];
  const t = THREE.MathUtils.clamp((along - a[0]) / (b[0] - a[0]), 0, 1);
  const widening = digit.index === 0 ? 1 - 0.1 * smooth(along, 0.1, 0.92) : 1;
  const width = digit.width * mix(a[1], b[1], t) * widening;
  const depth = digit.depth * mix(a[2], b[2], t);
  const offset = digit.index === 0 ? -1.3 * smooth(along, 0.24, 0.85) : 0;
  const contour = (Math.hypot(across / width, (dz - offset) / depth) - 1) * Math.min(width, depth);
  if (sample) {
    sample.along = along;
    sample.nailWidth = across / width;
    sample.dorsal = (dz - offset) / depth;
  }
  return Math.max(contour, end);
}

function field(x, y, z) {
  const base = palmField(x, y, z);
  let digits = Infinity;
  for (const digit of DIGITS) digits = smoothMin(digits, fingerField(digit, x, y, z), 1.4);
  return smoothMin(base, digits, 4.2);
}

function skinVertex(x, y, z, indices, weights, colors) {
  const palm = palmField(x, y, z);
  let best = Infinity;
  let chosen = null;
  for (const digit of DIGITS) {
    const value = fingerField(digit, x, y, z);
    if (value < best) {
      best = value;
      chosen = digit;
    }
  }
  const sample = {};
  fingerField(chosen, x, y, z, sample);
  const { along, nailWidth, dorsal } = sample;
  const thumb = chosen.index === 0;
  const fingerAmount = (1 - smooth(best - palm, -3, 3)) * smooth(along ?? 0, -0.055, thumb ? 0.29 : 0.19);
  const first = 1 + chosen.index * 3;
  const middle = smooth(along ?? 0, chosen.first - 0.124, chosen.first + 0.108);
  const distal = thumb ? middle : smooth(along ?? 0, chosen.second - 0.095, chosen.second + 0.10);
  indices.push(0, first, first + 1, first + 2);
  weights.push(1 - fingerAmount, fingerAmount * (1 - middle),
    fingerAmount * (middle - distal), fingerAmount * distal);

  paint.copy(skin).lerp(warm, 0.23 + Math.max(0, z) * 0.014 + fingerAmount * 0.17);
  if (fingerAmount > 0.45) {
    const mask = smooth(along, 0.76, 0.84) * (1 - smooth(along, 0.95, 0.997))
      * (1 - smooth(Math.abs(nailWidth), 0.48, 0.80)) * smooth(dorsal, 0.78, 0.94);
    paint.lerp(nail, mask * 0.82);
  }
  // A fabric edge at the end of the continuous wrist, with no extra arm mesh.
  paint.lerp(cuff, (1 - smooth(y, -51, -47.2)) * 0.92);
  colors.push(paint.r, paint.g, paint.b);
}

const CORNERS = [
  [0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0],
  [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1],
];
const TETRAHEDRA = [
  [0, 5, 1, 6], [0, 1, 2, 6], [0, 2, 3, 6],
  [0, 3, 7, 6], [0, 7, 4, 6], [0, 4, 5, 6],
];

function contourGeometry() {
  const step = 1.8;
  const origin = [-72.3, -58.3, -20.3];
  const [nx, ny, nz] = [70, 87, 25];
  const count = nx * ny * nz;
  const values = new Float32Array(count);
  const xs = new Float32Array(count);
  const ys = new Float32Array(count);
  const zs = new Float32Array(count);
  const gridId = (i, j, k) => (k * ny + j) * nx + i;
  for (let k = 0; k < nz; k++) {
    for (let j = 0; j < ny; j++) {
      for (let i = 0; i < nx; i++) {
        const index = gridId(i, j, k);
        xs[index] = origin[0] + i * step;
        ys[index] = origin[1] + j * step;
        zs[index] = origin[2] + k * step;
        values[index] = field(xs[index], ys[index], zs[index]);
      }
    }
  }

  const positions = [], normals = [], colors = [], indices = [], weights = [], facets = [];
  const edges = new Map();
  const n = new THREE.Vector3();
  const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3();
  const edge = (i, j) => {
    const key = Math.min(i, j) * count + Math.max(i, j);
    let vertex = edges.get(key);
    if (vertex !== undefined) return vertex;
    vertex = positions.length / 3;
    const t = values[i] / (values[i] - values[j]);
    const x = mix(xs[i], xs[j], t);
    const y = mix(ys[i], ys[j], t);
    const z = mix(zs[i], zs[j], t);
    positions.push(x, y, z);
    const h = 0.12;
    n.set(field(x + h, y, z) - field(x - h, y, z),
      field(x, y + h, z) - field(x, y - h, z),
      field(x, y, z + h) - field(x, y, z - h)).normalize();
    normals.push(n.x, n.y, n.z);
    skinVertex(x, y, z, indices, weights, colors);
    edges.set(key, vertex);
    return vertex;
  };
  const triangle = (i, j, k) => {
    a.fromArray(positions, i * 3);
    b.fromArray(positions, j * 3).sub(a);
    c.fromArray(positions, k * 3).sub(a);
    b.cross(c);
    n.fromArray(normals, i * 3).add(c.fromArray(normals, j * 3)).add(c.fromArray(normals, k * 3));
    if (b.dot(n) >= 0) facets.push(i, j, k);
    else facets.push(i, k, j);
  };

  // Extract one watertight skin, with shared vertices along the palm and five digits.
  for (let k = 0; k < nz - 1; k++) {
    for (let j = 0; j < ny - 1; j++) {
      for (let i = 0; i < nx - 1; i++) {
        const cube = CORNERS.map(([x, y, z]) => gridId(i + x, j + y, k + z));
        const countInside = cube.reduce((sum, id) => sum + Number(values[id] < 0), 0);
        if (!countInside || countInside === 8) continue;
        for (const tetra of TETRAHEDRA) {
          const inside = [], outside = [];
          for (const corner of tetra) {
            const id = cube[corner];
            (values[id] < 0 ? inside : outside).push(id);
          }
          if (inside.length === 1) {
            const [source] = inside;
            triangle(edge(source, outside[0]), edge(source, outside[1]), edge(source, outside[2]));
          } else if (outside.length === 1) {
            const [source] = outside;
            triangle(edge(source, inside[0]), edge(source, inside[1]), edge(source, inside[2]));
          } else if (inside.length === 2) {
            const [p, q] = inside;
            const [r, s] = outside;
            const pr = edge(p, r), ps = edge(p, s), qr = edge(q, r), qs = edge(q, s);
            triangle(pr, ps, qs);
            triangle(pr, qs, qr);
          }
        }
      }
    }
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setIndex(facets);
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geometry.setAttribute('normal', new THREE.Float32BufferAttribute(normals, 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));
  geometry.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(indices, 4));
  geometry.setAttribute('skinWeight', new THREE.Float32BufferAttribute(weights, 4));
  return geometry;
}

let handGeometry;

export function strapSection(finger, offset, slide = 1) {
  const digit = DIGITS[finger.index];
  const tipY = digit.length * digit.second + finger.anchor.position.y + offset * 0.5;
  const rootY = Math.max(9.5, digit.length * (finger.thumb ? 0.30 : 0.175)) + offset;
  const y = mix(tipY, rootY, slide);
  const along = y / digit.length;
  const i = section(FINGER, along);
  const a = FINGER[i - 1];
  const b = FINGER[i];
  const t = THREE.MathUtils.clamp((along - a[0]) / (b[0] - a[0]), 0, 1);
  const thumbTaper = finger.thumb ? 1 - 0.1 * smooth(along, 0.1, 0.92) : 1;
  return {
    y,
    z: finger.thumb ? -1.3 * smooth(along, 0.24, 0.85) : 0,
    radiusX: digit.width * mix(a[1], b[1], t) * thumbTaper + 2.05,
    radiusZ: digit.depth * mix(a[2], b[2], t) + 2.05,
  };
}

const zeroBoneOffset = new THREE.Matrix4();
const shiftedBone = new THREE.Matrix4();
const anchorFrame = new THREE.Matrix4();

export function strapFrame(finger, section, frame) {
  const { length, first, second } = DIGITS[finger.index];
  const along = section.y / length;
  const middle = smooth(along, first - 0.124, first + 0.108);
  const distal = finger.thumb ? middle : smooth(along, second - 0.095, second + 0.10);
  const bones = [finger.finger, finger.joint, finger.tip];
  const starts = [0, first, second];
  const weights = [1 - middle, middle - distal, distal];
  // Use the same knuckle transition as the skin so an encircling strap can
  // travel between phalanges without abruptly changing planes.
  finger.tip.updateWorldMatrix(true, false);
  frame.elements.fill(0);
  bones.forEach((bone, i) => {
    if (weights[i] === 0) return;
    shiftedBone.copy(bone.matrixWorld)
      .multiply(zeroBoneOffset.makeTranslation(0, -starts[i] * length, 0));
    for (let element = 0; element < 16; element++) {
      frame.elements[element] += shiftedBone.elements[element] * weights[i];
    }
  });
  return frame;
}

export function strapAnchorPosition(finger, offset, vector) {
  const section = strapSection(finger, offset);
  return vector.set(0, section.y, section.z + section.radiusZ)
    .applyMatrix4(strapFrame(finger, section, anchorFrame));
}

export function gripPose(finger, pressure, extension) {
  const load = Math.min(0.65, pressure * 0.62);
  const rest = 1 - extension;
  const { thumb } = finger;
  // The visible surface is the back of the hand, so flexion goes away from the viewer.
  return {
    spread: finger.angle * mix(0.65, 1, extension),
    opposition: thumb ? -(0.14 + rest * 0.18 + load * 0.30) : 0,
    base: -(finger.rest + rest * 0.24 + load * (thumb ? 0.32 : 0.44)),
    middle: -(0.13 + rest * (thumb ? 0.19 : 0.47) + load * (thumb ? 0.35 : 0.61)),
    tip: -(0.07 + rest * (thumb ? 0.17 : 0.31) + load * (thumb ? 0.19 : 0.32)),
  };
}

const hitGeometry = new THREE.SphereGeometry(1, 8, 6);
const hitMaterial = new THREE.MeshBasicMaterial();

function fingerHitTarget(bone, side, index, y, width, length, depth) {
  const target = new THREE.Mesh(hitGeometry, hitMaterial);
  target.position.y = y;
  target.scale.set(width, length, depth);
  target.userData.finger = { side, index };
  target.visible = false;
  bone.add(target);
  return target;
}

export function makeHandModel(parent, side, { interactive = false } = {}) {
  handGeometry ??= contourGeometry();
  const group = new THREE.Group();
  group.visible = false;
  parent.add(group);
  const material = new THREE.MeshPhysicalMaterial({
    vertexColors: true, roughness: 0.89, metalness: 0, specularIntensity: 0.22,
  });
  const mesh = new THREE.SkinnedMesh(handGeometry, material);
  mesh.scale.x = side === 'left' ? -1 : 1;
  mesh.frustumCulled = false;
  group.add(mesh);
  const root = new THREE.Bone();
  root.name = 'palm';
  mesh.add(root);
  const bones = [root];
  const fingers = DIGITS.map(digit => {
    const swivel = new THREE.Group();
    swivel.position.set(digit.x, digit.y, digit.z);
    swivel.rotation.z = digit.angle;
    root.add(swivel);
    const finger = new THREE.Bone();
    const joint = new THREE.Bone();
    const tip = new THREE.Bone();
    const name = ['thumb', 'index', 'middle', 'ring', 'little'][digit.index];
    finger.name = name + '-base';
    joint.name = name + '-middle';
    tip.name = name + '-tip';
    swivel.add(finger);
    finger.add(joint);
    joint.position.y = digit.length * digit.first;
    joint.add(tip);
    tip.position.y = digit.length * (digit.second - digit.first);
    bones.push(finger, joint, tip);
    const anchor = new THREE.Object3D();
    anchor.name = name + '-handle';
    anchor.position.set(0, digit.length * (1 - digit.second) * 0.45, digit.depth * 0.77);
    tip.add(anchor);
    const hitTargets = [];
    if (interactive) {
      const firstLength = digit.length * digit.first;
      const middleLength = digit.length * (digit.second - digit.first);
      const tipLength = digit.length * (1 - digit.second);
      const addTarget = (bone, length) => {
        hitTargets.push(fingerHitTarget(bone, side, digit.index, length * 0.48,
          digit.width * 0.91, length * 0.57, digit.depth * 1.1));
      };
      addTarget(finger, firstLength);
      if (middleLength) addTarget(joint, middleLength);
      addTarget(tip, tipLength);
    }
    return { swivel, finger, joint, tip, anchor, hitTargets,
      index: digit.index, angle: digit.angle, rest: digit.rest, thumb: digit.index === 0 };
  });
  parent.updateMatrixWorld(true);
  mesh.bind(new THREE.Skeleton(bones));
  const belowPalm = new THREE.Object3D();
  belowPalm.position.set(0, -35, 0);
  group.add(belowPalm);
  return { group, mesh, palm: mesh, fingers, belowPalm, visibility: 0, extension: 0 };
}
