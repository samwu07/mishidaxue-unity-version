import * as THREE from 'three';

const mix = THREE.MathUtils.lerp;
const clamp = THREE.MathUtils.clamp;
const yawDifference = (next, previous) => Math.atan2(Math.sin(next - previous), Math.cos(next - previous));

export class CarryMotion {
  constructor() {
    this.lastPosition = new THREE.Vector3();
    this.velocity = new THREE.Vector3();
    this.worldAcceleration = new THREE.Vector3();
    this.acceleration = new THREE.Vector3();
    this.rawVelocity = new THREE.Vector3();
    this.deltaVelocity = new THREE.Vector3();
    this.ready = false;
    this.reset();
  }

  reset(position = null, yaw = 0) {
    if (position) this.lastPosition.copy(position);
    this.yaw = yaw;
    this.ready = Boolean(position);
    this.velocity.set(0, 0, 0);
    this.worldAcceleration.set(0, 0, 0);
    this.acceleration.set(0, 0, 0);
    this.turnRate = this.speed = this.gait = this.run = this.phase = 0;
  }

  update(dt, position, yaw, sprinting, airborne) {
    if (!(dt > 0)) return;
    this.rawVelocity.subVectors(position, this.lastPosition);
    if (!this.ready || this.rawVelocity.lengthSq() > 1.44) {
      this.reset(position, yaw);
      return;
    }
    this.lastPosition.copy(position);
    this.rawVelocity.divideScalar(dt);
    this.rawVelocity.y = 0;
    this.deltaVelocity.copy(this.velocity);
    this.velocity.lerp(this.rawVelocity, 1 - Math.exp(-dt * 17));
    this.deltaVelocity.subVectors(this.velocity, this.deltaVelocity).divideScalar(dt).clampLength(0, 34);
    this.worldAcceleration.lerp(this.deltaVelocity, 1 - Math.exp(-dt * 13));
    const sin = Math.sin(yaw);
    const cos = Math.cos(yaw);
    const { x, z } = this.worldAcceleration;
    this.acceleration.set(cos * x - sin * z, 0, sin * x + cos * z);
    this.speed = Math.hypot(this.velocity.x, this.velocity.z);
    const step = 1 - Math.exp(-dt * 9);
    this.turnRate = mix(this.turnRate, clamp(yawDifference(yaw, this.yaw) / dt, -8, 8), step);
    this.yaw = yaw;
    this.gait = mix(this.gait, airborne ? 0 : clamp(this.speed / 5.6, 0, 1), step);
    this.run = mix(this.run, sprinting ? clamp((this.speed - 3) / 5.6, 0, 1) : 0, step);
    this.phase = (this.phase + dt * mix(7, 15.5, clamp(this.speed / 10, 0, 1))) % (2 * Math.PI);
  }
}
