import * as THREE from 'three';
import { config } from '../config.js';

export function nearbyRack(position) {
  let nearest = null;
  let distance = 3.15;
  for (const rack of config.arena.racks) {
    const dx = position.x - rack.x;
    const dz = position.z - rack.z;
    const front = dx * Math.sin(rack.rotY) + dz * Math.cos(rack.rotY);
    const next = Math.hypot(dx, dz);
    if (front < 0.55 || next > distance) continue;
    nearest = rack;
    distance = next;
  }
  return nearest;
}

const HORIZONTAL_LIMIT = 1.82;
const VERTICAL_LIMIT = 0.72;
const OBSERVATION_DISTANCE = 2.92;
const TRANSITION_SECONDS = 0.33;

export class RackCamera {
  constructor() {
    this.camera = new THREE.PerspectiveCamera(58, 1, 0.05, 140);
    this.target = new THREE.PerspectiveCamera(58, 1, 0.05, 140);
    this.original = new THREE.PerspectiveCamera();
  }

  enter(rack, camera) {
    this.rack = rack;
    this.original.copy(camera, false);
    this.panX = this.panY = this.offsetX = this.offsetY = this.blend = 0;
    this.camera.copy(this.original, false);
    this.camera.layers.set(0);
  }

  pan(horizontal, vertical) {
    this.panX = THREE.MathUtils.clamp(this.panX + horizontal, -HORIZONTAL_LIMIT, HORIZONTAL_LIMIT);
    this.panY = THREE.MathUtils.clamp(this.panY + vertical, -VERTICAL_LIMIT, VERTICAL_LIMIT);
  }

  update(delta, aspect, closing) {
    this.blend = THREE.MathUtils.clamp(this.blend + (closing ? -1 : 1) * delta / TRANSITION_SECONDS, 0, 1);
    const rack = this.rack;
    const step = 1 - Math.exp(-delta * 12);
    this.offsetX = THREE.MathUtils.lerp(this.offsetX, this.panX, step);
    this.offsetY = THREE.MathUtils.lerp(this.offsetY, this.panY, step);
    const sine = Math.sin(rack.rotY);
    const cosine = Math.cos(rack.rotY);
    const x = rack.x + cosine * this.offsetX;
    const y = 1.53 + this.offsetY;
    const z = rack.z - sine * this.offsetX;
    const narrowFov = THREE.MathUtils.radToDeg(2 * Math.atan(1.08 / (OBSERVATION_DISTANCE * aspect)));
    this.target.fov = Math.max(48, narrowFov);
    this.target.position.set(x + sine * OBSERVATION_DISTANCE, y + 0.22, z + cosine * OBSERVATION_DISTANCE);
    const lift = Math.tan(THREE.MathUtils.degToRad(this.target.fov * 0.5)) * 0.22;
    this.target.lookAt(x, y - OBSERVATION_DISTANCE * lift, z);
    const mix = THREE.MathUtils.smoothstep(this.blend, 0, 1);
    this.camera.position.lerpVectors(this.original.position, this.target.position, mix);
    this.camera.quaternion.slerpQuaternions(this.original.quaternion, this.target.quaternion, mix);
    this.camera.fov = THREE.MathUtils.lerp(this.original.fov, this.target.fov, mix);
    this.camera.aspect = aspect;
    this.camera.updateProjectionMatrix();
    this.camera.updateMatrixWorld(true);
    return this.blend;
  }
}
