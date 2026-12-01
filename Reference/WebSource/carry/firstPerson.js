import { CarryPhysics } from './physics.js';
import * as THREE from 'three';
import { fingerPressure } from '../rack/grip.js';
import { animateLoop, disposeHeldBag, handleSlotOffsets, makeHeldBag } from '../rack/hands.js';
import { HAND_SIZE_MULTIPLIER, gripPose, makeHandModel, strapAnchorPosition } from './handModel.js';

const SIDES = ['left', 'right'];
const BASE_SIZE = [52, 54, 22];
const HAND_FADE_SECONDS = 0.16;
const mix = THREE.MathUtils.lerp;

const poseOf = group => ({
  position: group.position.clone(),
  quaternion: group.quaternion.clone(),
  scale: group.scale.clone(),
});

export class FirstPersonCarry {
  constructor() {
    this.scene = new THREE.Scene();
    this.scene.add(new THREE.HemisphereLight(0xfff4e1, 0x9caac4, 2.05));
    const key = new THREE.DirectionalLight(0xffe8ca, 2.2);
    key.position.set(-180, 260, 480);
    this.scene.add(key);
    this.camera = new THREE.OrthographicCamera(0, 1, 1, 0, 0.1, 1500);
    this.camera.position.z = 800;
    this.hands = Object.fromEntries(SIDES.map(side => [side, makeHandModel(this.scene, side)]));
    this.items = new Map();
    this.physics = new CarryPhysics();
    this.scale = 1;
    this.handoff = null;
  }

  sync(bags) {
    const active = bags.filter(bag => SIDES.includes(bag.grip?.hand)
      && bag.grip.fingers.length === 2 && bag.grip.fingers.every(index => Number.isInteger(index) && index >= 0 && index < 5));
    const ids = new Set(active.map(bag => bag.id));
    for (const [id, item] of this.items) {
      if (ids.has(id)) continue;
      disposeHeldBag(item.model);
      this.items.delete(id);
    }
    for (const bag of active) {
      let item = this.items.get(bag.id);
      if (!item) {
        const origin = this.handoff?.items.get(bag.id);
        item = { bag, model: makeHeldBag(this.scene, bag), origin,
          anchors: [new THREE.Vector3(), new THREE.Vector3()], target: new THREE.Vector3(),
          scale: new THREE.Vector3(), mounts: [new THREE.Vector3(), new THREE.Vector3()] };
        this.items.set(bag.id, item);
      }
      if (item.grip !== bag.grip) {
        item.grip = bag.grip;
        item.handles = bag.handles.map((handle, index) => ({ id: handle.id, finger: bag.grip.fingers[index] }));
        item.body = null;
      }
    }
  }

  beginHandoff(rackHands) {
    const hands = {};
    for (const side of SIDES) {
      const source = rackHands.hands[side];
      if (source.group.visible) {
        hands[side] = { ...poseOf(source.group), fingers: source.fingers.map(finger => [
          finger.finger.rotation.x, finger.joint.rotation.x, finger.tip.rotation.x,
          finger.swivel.rotation.y, finger.swivel.rotation.z,
        ]) };
      }
    }
    const items = new Map([...rackHands.bags].filter(([, model]) => model.group.visible)
      .map(([id, model]) => [id, { ...poseOf(model.group), strapProgress: model.handles.map(loop => loop.slide) }]));
    for (const item of this.items.values()) disposeHeldBag(item.model);
    this.items.clear();
    this.physics.reset();
    this.hideHands();
    this.handoff = { hands, items, elapsed: 0 };
  }

  reset() {
    this.sync([]);
    this.physics.reset();
    this.hideHands();
    this.handoff = null;
  }

  hideHands() {
    for (const hand of Object.values(this.hands)) {
      hand.visibility = 0;
      hand.group.visible = false;
    }
  }

  updateHands(delta, elapsed, width, height, motion) {
    const mounts = [...this.items.values()];
    const t = this.handoff ? THREE.MathUtils.smoothstep(this.handoff.elapsed, 0, 0.36) : 1;
    for (const [i, side] of SIDES.entries()) {
      const hand = this.hands[side];
      const origin = this.handoff?.hands[side];
      const sign = i === 0 ? -1 : 1;
      const pressure = fingerPressure(mounts, side);
      const loadedHand = mounts.some(item => item.grip.hand === side);
      if (loadedHand && origin && this.handoff.elapsed <= delta) hand.visibility = 1;
      const fade = (loadedHand ? 1 : -1) * delta / HAND_FADE_SECONDS;
      hand.visibility = THREE.MathUtils.clamp(hand.visibility + fade, 0, 1);
      hand.group.visible = hand.visibility > 0;
      if (!hand.group.visible && !loadedHand) continue;
      const { material } = hand.mesh;
      material.opacity = THREE.MathUtils.smoothstep(hand.visibility, 0, 1);
      const blending = hand.visibility < 1;
      if (material.transparent !== blending) {
        material.transparent = blending;
        material.needsUpdate = true;
      }
      const phase = motion.phase + i * Math.PI;
      const loaded = 1 / (1 + pressure.reduce((sum, load) => sum + load, 0) * 0.18);
      const swing = Math.sin(phase) * motion.gait * loaded;
      const counterSwing = Math.cos(phase) * motion.gait;
      const compact = width < 760;
      const x = width * 0.5 + sign * Math.min(width * (compact ? 0.29 : 0.22), 335)
        + (swing * mix(2.5, 5, motion.run) + motion.turnRate * 2.1 - motion.acceleration.x * 0.12) * this.scale;
      const baseY = compact ? Math.min(height * 0.34, 226) : Math.min(height * 0.26, 176);
      const y = baseY + Math.sin(elapsed * 1.4 + i * 1.2) * 0.55
        + swing * mix(3.5, 9.5, motion.run) * this.scale;
      const z = 72 + (counterSwing * mix(5.5, 15, motion.run) - motion.acceleration.z * 0.23) * this.scale;
      const entryY = t < 1 ? (loadedHand ? y - 30 * this.scale : -90) : y;
      hand.group.position.set(mix(origin?.position.x ?? x, x, t),
        mix(origin?.position.y ?? entryY, y, t), mix(origin?.position.z ?? z, z, t));
      hand.group.rotation.set(-0.12 + counterSwing * mix(0.045, 0.14, motion.run),
        sign * 0.25 + motion.turnRate * 0.016, sign * 0.30 + swing * 0.036);
      if (origin) hand.group.quaternion.slerpQuaternions(origin.quaternion, hand.group.quaternion, t);
      const handScale = this.scale * HAND_SIZE_MULTIPLIER;
      hand.group.scale.setScalar(mix(origin?.scale.x ?? handScale, handScale, t));
      hand.fingers.forEach((finger, index) => {
        const pose = gripPose(finger, pressure[index], 0.47);
        const previous = origin?.fingers[index];
        finger.swivel.rotation.y = mix(previous?.[3] ?? pose.opposition, pose.opposition, t);
        finger.swivel.rotation.z = mix(previous?.[4] ?? pose.spread, pose.spread, t);
        finger.finger.rotation.x = mix(previous?.[0] ?? pose.base, pose.base, t);
        finger.joint.rotation.x = mix(previous?.[1] ?? pose.middle, pose.middle, t);
        finger.tip.rotation.x = mix(previous?.[2] ?? pose.tip, pose.tip, t);
      });
    }
    this.scene.updateMatrixWorld(true);
  }

  updateItems(delta, motion) {
    const active = [...this.items.values()];
    const strapOffsets = handleSlotOffsets(active);
    const handCount = { left: 0, right: 0 };
    for (const { grip } of active) handCount[grip.hand]++;
    const slots = { left: 0, right: 0 };
    const t = this.handoff ? THREE.MathUtils.smoothstep(this.handoff.elapsed, 0, 0.36) : 1;
    for (const item of active) {
      const { bag, grip, model, anchors, target, scale } = item;
      const hand = this.hands[grip.hand];
      const offsets = strapOffsets.get(bag.id);
      for (const [i, handle] of item.handles.entries()) strapAnchorPosition(hand.fingers[handle.finger], offsets[i], anchors[i]);
      const dimensions = bag.dimensions ?? BASE_SIZE;
      scale.set(...dimensions.map((length, i) => this.scale * length / BASE_SIZE[i]));
      const slot = slots[grip.hand]++ - (handCount[grip.hand] - 1) * 0.5;
      item.palmY = hand.belowPalm.getWorldPosition(target).y;
      item.palmDepth = hand.group.position.z;
      target.set(mix((anchors[0].x + anchors[1].x) * 0.5, hand.group.position.x, 0.55) + slot * 44 * this.scale,
        item.palmY - 39 * scale.y, item.palmDepth - 42 * this.scale);
      const firstOnLeft = anchors[0].x <= anchors[1].x;
      for (const [i, loop] of model.handles.entries()) {
        const center = (i === 0) === firstOnLeft ? -10 : 10;
        loop.start.x = center - 8;
        loop.end.x = center + 8;
        item.mounts[i].lerpVectors(loop.start, loop.end, 0.5);
      }
    }

    this.physics.update(delta, active, this.scale, motion);
    for (const { bag, grip, model, body, scale, anchors, handles, origin } of active) {
      model.group.position.copy(body.position);
      model.group.quaternion.copy(body.rotation);
      model.group.scale.copy(scale);
      if (origin && t < 1) {
        model.group.position.lerpVectors(origin.position, body.position, t);
        model.group.quaternion.slerpQuaternions(origin.quaternion, body.rotation, t);
        model.group.scale.lerpVectors(origin.scale, scale, t);
      }
      model.group.updateMatrixWorld(true);
      for (const [i, loop] of model.handles.entries()) {
        const finger = this.hands[grip.hand].fingers[handles[i].finger];
        animateLoop(model, loop, anchors[i], finger, grip.hand, strapOffsets.get(bag.id)[i], delta,
          origin?.strapProgress[i] ?? 1);
      }
    }
  }

  render(renderer, delta, elapsed, bags, motion) {
    this.sync(bags);
    if (!this.items.size && !this.handoff && SIDES.every(side => !this.hands[side].group.visible)) return;
    const { clientWidth: width, clientHeight: height } = renderer.domElement;
    if (!width || !height) return;
    const scale = Math.min(THREE.MathUtils.clamp(width / 995, 0.69, 1.10),
      THREE.MathUtils.clamp(height / 455, 0.63, 1.10));
    if (this.scale !== scale && !this.handoff) {
      for (const item of this.items.values()) item.body = null;
      this.physics.reset();
    }
    this.scale = scale;
    this.camera.right = width;
    this.camera.top = height;
    this.camera.updateProjectionMatrix();
    this.camera.updateMatrixWorld();
    if (this.handoff) this.handoff.elapsed += delta;
    this.updateHands(delta, elapsed, width, height, motion);
    this.updateItems(delta, motion);
    if (this.handoff?.elapsed >= 0.36) {
      this.handoff = null;
      for (const item of this.items.values()) item.origin = null;
    }
    if (!SIDES.some(side => this.hands[side].group.visible) && !this.items.size) return;
    const autoClear = renderer.autoClear;
    renderer.autoClear = false;
    renderer.clearDepth();
    renderer.render(this.scene, this.camera);
    renderer.autoClear = autoClear;
  }
}
