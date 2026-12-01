import * as THREE from 'three';
import { HAND_SIZE_MULTIPLIER, gripPose, makeHandModel, strapAnchorPosition, strapFrame, strapSection } from '../carry/handModel.js';

const mix = THREE.MathUtils.lerp;
const smooth = THREE.MathUtils.smoothstep;
const up = new THREE.Vector3(0, 1, 0);
const direction = new THREE.Vector3();
const attach = [new THREE.Vector3(), new THREE.Vector3()];
const palmBase = new THREE.Vector3();
const BAG_HALF_HEIGHT = 27;
const BAG_HALF_WIDTH = 26;
const segmentGeometry = new THREE.CylinderGeometry(1.32, 1.32, 1, 8);
const TAIL_STEPS = 5;
const WRAP_STEPS = 10;
const STRAP_STEPS = TAIL_STEPS * 2 + WRAP_STEPS;
const BAG_OPENING = 0.96;
const bandFrame = new THREE.Matrix4();
const fingerToBag = new THREE.Matrix4();
const bagToFinger = new THREE.Matrix4();
const down = new THREE.Vector3();
const tangent = new THREE.Vector3();
const control = new THREE.Vector3();
const tailCurve = new THREE.CubicBezierCurve3();
const rim = new THREE.Vector3();

function mesh(parent, geometry, color, roughness = 0.76) {
  const item = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color, roughness }));
  parent.add(item);
  return item;
}

export function makeHeldBag(scene, bag, origin) {
  const group = new THREE.Group();
  scene.add(group);
  // Broad base, tapering top and folded rim read as a paper bag from the hand view.
  const body = mesh(group, new THREE.CylinderGeometry(0.83, 1, 48, 4, 1), bag.bagColor);
  body.rotation.y = Math.PI / 4;
  body.scale.set(36, 1, 16);
  const rim = mesh(group, new THREE.BoxGeometry(45, 5, 20), 0xb57550);
  rim.position.y = 24;
  const sticker = mesh(group, new THREE.CylinderGeometry(5, 5, 1.5, 12), bag.stickerColor);
  sticker.position.set(-10, 2, 10.5);
  sticker.rotation.x = Math.PI / 2;
  const ticket = mesh(group, new THREE.BoxGeometry(11, 13, 1.2), 0xfff7e6);
  ticket.position.set(8, 4, 10.5);
  ticket.rotation.z = -0.09;
  const handles = bag.handles.map((handle, i) => {
    const color = i === 0 ? 0x2f4e48 : 0x674e3c;
    const parts = Array.from({ length: STRAP_STEPS }, () => mesh(group, segmentGeometry, color));
    return {
      id: handle.id, parts, finger: null, hand: null, age: 1, slide: 0,
      tip: new THREE.Vector3(),
      wrapped: Array.from({ length: STRAP_STEPS + 1 }, () => new THREE.Vector3()),
      from: Array.from({ length: STRAP_STEPS + 1 }, () => new THREE.Vector3()),
      start: new THREE.Vector3(-17, 24, i === 0 ? 8 : -7),
      end: new THREE.Vector3(17, 24, i === 0 ? 8 : -7),
      relaxed: new THREE.Vector3(i === 0 ? -5 : 5, 34, i === 0 ? 10 : -9),
      points: Array.from({ length: parts.length + 1 }, () => new THREE.Vector3()),
    };
  });
  return { group, handles, origin, age: origin ? 0 : 1, positioned: false };
}

function segment(part, start, end) {
  direction.subVectors(end, start);
  part.position.copy(start).addScaledVector(direction, 0.5);
  part.scale.y = Math.max(0.015, direction.length() + 0.55);
  part.quaternion.setFromUnitVectors(up, direction.normalize());
}

// Distribute straps along the finger when more than one loop uses the same digit.
export function handleSlotOffsets(mounts) {
  const offsets = new Map();
  const groups = new Map();
  for (const { bag, grip } of mounts) {
    const slots = [0, 0];
    offsets.set(bag.id, slots);
    grip.fingers.forEach((finger, index) => {
      if (finger === null) return;
      const key = `${grip.hand}:${finger}`;
      if (!groups.has(key)) groups.set(key, []);
      groups.get(key).push({ slots, index });
    });
  }
  for (const group of groups.values()) {
    group.forEach(({ slots, index }, position) => {
      slots[index] = position * 3.0;
    });
  }
  return offsets;
}

function writeFolded(loop, points) {
  rim.lerpVectors(loop.start, loop.end, 0.5).negate().add(loop.relaxed);
  for (const [i, point] of points.entries()) {
    const t = i / STRAP_STEPS;
    const raise = Math.sin(Math.PI * t);
    point.lerpVectors(loop.start, loop.end, t).addScaledVector(rim, raise);
  }
}

function writeWrap(points, section, angle, reversed) {
  const { y, z, radiusX, radiusZ } = section;
  const sweep = (Math.PI - BAG_OPENING) * 2;
  for (let i = 0; i <= WRAP_STEPS; i++) {
    const t = i / WRAP_STEPS;
    const around = angle + BAG_OPENING + sweep * (reversed ? 1 - t : t);
    points[TAIL_STEPS + i].set(radiusX * Math.cos(around), y, z + radiusZ * Math.sin(around))
      .applyMatrix4(fingerToBag);
  }
}

function writeTail(points, offset, rimPoint, collarPoint, reversed) {
  tailCurve.v0.copy(rimPoint);
  tailCurve.v1.copy(rimPoint).lerp(collarPoint, 0.27);
  tailCurve.v1.z = Math.min(tailCurve.v1.z, rimPoint.z);
  tailCurve.v2.copy(collarPoint).addScaledVector(tangent, Math.min(12, rimPoint.distanceTo(collarPoint) * 0.33));
  tailCurve.v3.copy(collarPoint);
  for (let i = 0; i <= TAIL_STEPS; i++) {
    const t = i / TAIL_STEPS;
    tailCurve.getPoint(reversed ? 1 - t : t, points[offset + i]);
  }
}

function wrappedPoints(model, loop, finger, offset) {
  const section = strapSection(finger, offset, smooth(loop.slide, 0, 1));
  fingerToBag.copy(model.group.matrixWorld).invert().multiply(strapFrame(finger, section, bandFrame));
  bagToFinger.copy(fingerToBag).invert();
  const { z, radiusX, radiusZ } = section;
  rim.lerpVectors(loop.start, loop.end, 0.5).applyMatrix4(bagToFinger);
  down.set(rim.x, 0, rim.z - z);
  if (down.lengthSq() < 1) down.set(0, 0, -1);
  const angle = Math.atan2(down.z / radiusZ, down.x / radiusX);
  const points = loop.wrapped;
  writeWrap(points, section, angle, false);
  const right = TAIL_STEPS + WRAP_STEPS;
  if (points[TAIL_STEPS].x > points[right].x) writeWrap(points, section, angle, true);
  // Carry each side off the finger in the direction of the bag. The uncovered
  // lower sector joins the hanging sides, leaving a continuous opening around the digit.
  tangent.set(Math.cos(angle) * radiusX, 0, Math.sin(angle) * radiusZ);
  control.set(0, 0, 0).applyMatrix4(fingerToBag);
  tangent.applyMatrix4(fingerToBag).sub(control).normalize();
  writeTail(points, 0, loop.start, points[TAIL_STEPS], false);
  writeTail(points, right, loop.end, points[right], true);
}

export function animateLoop(model, loop, anchor, finger, hand, offset, delta, existingSlide = null) {
  const fingerIndex = finger?.index ?? null;
  const firstFrame = loop.hand === null;
  if (loop.hand !== hand || loop.finger !== fingerIndex) {
    loop.points.forEach((point, i) => loop.from[i].copy(point));
    loop.age = existingSlide === null ? 0 : 1;
    loop.slide = existingSlide ?? 0;
    loop.hand = hand;
    loop.finger = fingerIndex;
  }
  if (finger && anchor) {
    model.group.worldToLocal(loop.tip.copy(anchor));
    const travelTime = loop.age === 1 ? delta : Math.max(0, delta - (1 - loop.age) * 0.18);
    loop.slide = Math.min(1, loop.slide + travelTime / 0.34);
    wrappedPoints(model, loop, finger, offset);
  } else {
    loop.tip.copy(loop.relaxed);
    writeFolded(loop, loop.wrapped);
  }
  if (firstFrame && !finger) loop.age = 1;
  if (firstFrame && finger) writeFolded(loop, loop.from);
  loop.age = Math.min(1, loop.age + delta / 0.18);
  const blend = smooth(loop.age, 0, 1);
  loop.points.forEach((point, i) => point.lerpVectors(loop.from[i], loop.wrapped[i], blend));
  loop.parts.forEach((part, i) => segment(part, loop.points[i], loop.points[i + 1]));
}

export function disposeHeldBag(model) {
  model.group.removeFromParent();
  model.group.traverse(object => {
    if (!object.isMesh) return;
    if (object.geometry !== segmentGeometry) object.geometry.dispose();
    object.material.dispose();
  });
}

export class RackHands {
  constructor() {
    this.scene = new THREE.Scene();
    this.scene.add(new THREE.HemisphereLight(0xfff4e1, 0x9caac4, 2.05));
    const light = new THREE.DirectionalLight(0xffe8ca, 2.2);
    light.position.set(-180, 260, 480);
    this.scene.add(light);
    const fill = new THREE.DirectionalLight(0xaeddd8, 0.85);
    fill.position.set(250, -50, 160);
    this.scene.add(fill);
    this.camera = new THREE.OrthographicCamera(0, 1, 1, 0, 0.1, 1500);
    this.camera.position.z = 800;
    this.hands = {
      left: makeHandModel(this.scene, 'left', { interactive: true }),
      right: makeHandModel(this.scene, 'right', { interactive: true }),
    };
    this.bags = new Map();
    this.origins = new Map();
    this.scale = 1;
    this.raycast = new THREE.Raycaster();
    this.reset();
  }

  reset() {
    for (const hand of Object.values(this.hands)) {
      hand.extension = 0;
      hand.group.visible = false;
    }
    this.origins.clear();
  }

  startPickup(id, screenPosition) {
    if (!this.bags.has(id)) this.origins.set(id, screenPosition);
  }

  get bagScale() {
    return this.scale * 1.25;
  }

  update(delta, rect, visibleHand, mounts, pressures, blend) {
    const { width, height } = rect;
    this.camera.right = width;
    this.camera.top = height;
    this.camera.updateProjectionMatrix();
    this.camera.updateMatrixWorld();
    const step = 1 - Math.exp(-delta * 15);
    this.scale = Math.min(
      THREE.MathUtils.clamp(width / 520, 1.00, 1.40),
      THREE.MathUtils.clamp(height / 405, 0.75, 1.40),
    );
    const raisedPalm = THREE.MathUtils.clamp(height * 0.28, 156, 218);
    for (const [side, hand] of Object.entries(this.hands)) {
      const selected = visibleHand === side;
      hand.extension = mix(hand.extension, Number(selected), step);
      if (hand.extension < 0.012 && !selected) hand.extension = 0;
      hand.group.visible = hand.extension > 0.035 && blend > 0.02;
      const reach = smooth(hand.extension, 0, 1);
      const sideSign = side === 'left' ? -1 : 1;
      const spread = Math.min(width * 0.28, 235) + (1 - reach) * 58;
      hand.group.position.set(width / 2 + sideSign * spread,
        mix(-128, raisedPalm, reach) - (1 - blend) * 135,
        mix(16, 66, reach));
      hand.group.scale.setScalar(this.scale * HAND_SIZE_MULTIPLIER * mix(0.82, 1, reach));
      hand.group.rotation.set(mix(0.32, -0.10, reach), sideSign * mix(0.42, 0.12, reach), sideSign * mix(0.43, 0.14, reach));
      for (const [index, item] of hand.fingers.entries()) {
        const pose = gripPose(item, pressures[side][index], mix(0.25, 0.90, reach));
        item.swivel.rotation.y = mix(item.swivel.rotation.y, pose.opposition, step);
        item.swivel.rotation.z = mix(item.swivel.rotation.z, pose.spread, step);
        item.finger.rotation.x = mix(item.finger.rotation.x, pose.base, step);
        item.joint.rotation.x = mix(item.joint.rotation.x, pose.middle, step);
        item.tip.rotation.x = mix(item.tip.rotation.x, pose.tip, step);
      }
    }
    this.scene.updateMatrixWorld(true);
    this.updateBags(mounts, delta);
  }

  updateBags(mounts, delta = 0) {
    const ids = new Set();
    const occupiedMounts = mounts.filter(({ grip }) => grip.fingers.some(finger => finger !== null));
    const strapOffsets = handleSlotOffsets(occupiedMounts);
    const handCounts = { left: 0, right: 0 };
    for (const { grip } of occupiedMounts) handCounts[grip.hand]++;
    const handSlots = { left: 0, right: 0 };
    for (const { bag, grip } of occupiedMounts) {
      ids.add(bag.id);
      let model = this.bags.get(bag.id);
      if (!model) {
        model = makeHeldBag(this.scene, bag, this.origins.get(bag.id));
        this.origins.delete(bag.id);
        this.bags.set(bag.id, model);
      }
      const hand = this.hands[grip.hand];
      model.group.visible = hand.group.visible;
      const scale = this.bagScale;
      const order = handSlots[grip.hand]++;
      const slotOffset = order - (handCounts[grip.hand] - 1) / 2;
      const offsets = strapOffsets.get(bag.id);
      const occupied = grip.fingers.map((finger, i) => finger === null ? null
        : strapAnchorPosition(hand.fingers[finger], offsets[i], attach[i]));
      const hooked = occupied.filter(Boolean);
      const x = hooked.reduce((sum, point) => sum + point.x, 0) / hooked.length;
      const restX = (x + hand.group.position.x) * 0.5 + slotOffset * 50 * scale;
      model.age = Math.min(1, model.age + delta / 0.43);
      const arrive = smooth(model.age, 0, 1);
      const targetZ = hand.group.position.z - 32 * hand.group.scale.x - 8 - order * 3;
      const turn = (hooked.length === 2 ? THREE.MathUtils.clamp((hooked[1].y - hooked[0].y) / 95, -0.19, 0.19) : -0.17);
      const kick = (1 - model.age) * Math.sin(model.age * Math.PI * 2) * 0.27;
      const step = model.positioned && model.age === 1 ? 1 - Math.exp(-delta * 18) : 1;
      const rotation = mix(model.group.rotation.z, turn + kick, step);
      // Keep the highest tilted corner of the bag below the palm, even when the fingers curl.
      const upperEdge = BAG_HALF_HEIGHT * Math.cos(rotation) + BAG_HALF_WIDTH * Math.abs(Math.sin(rotation));
      const palmY = hand.belowPalm.getWorldPosition(palmBase).y;
      const restY = palmY - (upperEdge + 8 + order * 6) * scale;
      const origin = model.origin;
      const targetX = origin ? mix(origin.x, restX, arrive) : restX;
      const targetY = origin ? mix(origin.y, restY, arrive) + Math.sin(Math.PI * arrive) * 30 * scale : restY;
      model.group.position.x = mix(model.group.position.x, targetX, step);
      const nextY = mix(model.group.position.y, targetY, step);
      model.group.position.y = arrive === 1 ? Math.min(nextY, restY) : nextY;
      model.group.position.z = targetZ;
      model.group.rotation.z = rotation;
      model.group.scale.setScalar(scale * (origin ? mix(origin.scale, 1, arrive) : 1));
      model.group.updateMatrixWorld(true);
      const reachLoop = !origin || model.age > 0.57;
      // Keep each strap over its own side of the bag so they don't cross over the palm.
      const firstOnLeft = hooked.length < 2 || hooked[0].x <= hooked[1].x;
      model.handles.forEach((loop, i) => {
        const anchor = reachLoop ? occupied[i] : null;
        const separate = reachLoop && hooked.length === 2;
        const center = !separate ? 0 : (i === 0) === firstOnLeft ? -10 : 10;
        const halfWidth = separate ? 8 : 13;
        const settle = 1 - Math.exp(-delta * 16);
        loop.start.x = mix(loop.start.x, center - halfWidth, settle);
        loop.end.x = mix(loop.end.x, center + halfWidth, settle);
        const finger = anchor ? hand.fingers[grip.fingers[i]] : null;
        animateLoop(model, loop, anchor, finger, grip.hand, offsets[i], delta);
      });
      model.positioned = true;
    }
    for (const [id, model] of this.bags) {
      if (ids.has(id)) continue;
      disposeHeldBag(model);
      this.bags.delete(id);
    }
  }

  hitFinger(x, y, rect) {
    this.raycast.setFromCamera(new THREE.Vector2(x / rect.width * 2 - 1, 1 - y / rect.height * 2), this.camera);
    const visibleHands = Object.values(this.hands).filter(hand => hand.group.visible);
    const targets = visibleHands.flatMap(hand => hand.fingers.flatMap(finger => finger.hitTargets));
    return this.raycast.intersectObjects(targets, false)[0]?.object.userData.finger;
  }

  fingerPositions(side, height) {
    return this.hands[side].fingers.map(({ anchor }) => {
      const pos = anchor.getWorldPosition(new THREE.Vector3());
      return { x: pos.x, y: height - pos.y };
    });
  }

  render(renderer) {
    if (!Object.values(this.hands).some(hand => hand.group.visible)) return;
    const autoClear = renderer.autoClear;
    renderer.autoClear = false;
    renderer.clearDepth();
    renderer.render(this.scene, this.camera);
    renderer.autoClear = autoClear;
  }
}
