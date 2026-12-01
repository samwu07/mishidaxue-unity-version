import { MathUtils, Vector3 } from 'three';
import { config } from '../config.js';

const { lerp, clamp } = MathUtils;

export class FirstPersonCameraMotion {
  constructor() {
    this.offset = new Vector3();
    this.roll = 0;
  }

  reset() {
    this.offset.set(0, 0, 0);
    this.roll = 0;
  }

  apply(camera, dt, motion) {
    const { walk, sprint, turnRoll, response } = config.camera.headMotion;
    const { gait, phase, run, turnRate, yaw } = motion;
    const step = 1 - Math.exp(-dt * response);
    this.offset.x = lerp(this.offset.x, Math.sin(phase) * lerp(walk.x, sprint.x, run) * gait, step);
    this.offset.y = lerp(this.offset.y, Math.cos(phase * 2) * lerp(walk.y, sprint.y, run) * gait, step);
    this.offset.z = lerp(this.offset.z, Math.sin(phase * 2) * lerp(walk.z, sprint.z, run) * gait, step);
    this.roll = lerp(this.roll, -clamp(turnRate / 8, -1, 1) * turnRoll, step);
    const sin = Math.sin(yaw);
    const cos = Math.cos(yaw);
    camera.position.x += this.offset.x * cos + this.offset.z * sin;
    camera.position.y += this.offset.y;
    camera.position.z += this.offset.z * cos - this.offset.x * sin;
    camera.rotation.z += this.roll;
  }
}
