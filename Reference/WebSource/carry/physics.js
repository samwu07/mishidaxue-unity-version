import * as THREE from 'three';

export const CARRY_PHYSICS = Object.freeze({
  step: 1 / 120,
  gravity: 440,
  spring: 68,
  damping: 8.5,
  drag: 2.0,
  angularDrag: 5.8,
  straighten: 22,
  maxStretch: 1.38,
  accelerationScale: 9.2,
  turnScale: 43,
  collision: Object.freeze({ padding: 3, restitution: 0.16 }),
});

const AXES = ['x', 'y', 'z'];

// Shortest-axis contact for two upright, rotation-expanded bag bounds.
export function resolveBagContact(a, b) {
  let axis = null;
  let depth = Infinity;
  let direction = 1;
  for (const dimension of AXES) {
    const separation = b.position[dimension] - a.position[dimension];
    const padding = a.params.collision.padding + b.params.collision.padding;
    const overlap = a.bounds[dimension] + b.bounds[dimension] + padding - Math.abs(separation);
    if (overlap <= 0) return false;
    if (overlap < depth) {
      axis = dimension;
      depth = overlap;
      direction = separation < 0 ? -1 : 1;
    }
  }
  const inverseA = 1 / a.params.mass;
  const inverseB = 1 / b.params.mass;
  const combined = inverseA + inverseB;
  const correction = Math.max(depth - 0.65, 0) * 0.83 / combined;
  a.position[axis] -= correction * inverseA * direction;
  b.position[axis] += correction * inverseB * direction;
  const normalSpeed = (b.velocity[axis] - a.velocity[axis]) * direction;
  if (normalSpeed < 0) {
    const restitution = normalSpeed < -18 ? Math.min(a.params.collision.restitution, b.params.collision.restitution) : 0;
    const impulse = -(1 + restitution) * normalSpeed / combined;
    a.velocity[axis] -= impulse * inverseA * direction;
    b.velocity[axis] += impulse * inverseB * direction;
    for (const tangent of AXES) {
      if (tangent === axis) continue;
      const relative = (b.velocity[tangent] - a.velocity[tangent]) / combined;
      const sliding = THREE.MathUtils.clamp(relative, -0.14 * impulse, 0.14 * impulse);
      a.velocity[tangent] += sliding * inverseA;
      b.velocity[tangent] -= sliding * inverseB;
    }
  }
  return true;
}

// Centers and velocities are in the carry scene's view-relative units. Each
// strap is a tension-only spring, with its own finger, rest length and force.
export class CarryPhysics {
  constructor() {
    this.accumulator = 0;
    this.force = new THREE.Vector3();
    this.torque = new THREE.Vector3();
    this.arm = new THREE.Vector3();
    this.offset = new THREE.Vector3();
    this.axis = new THREE.Vector3();
    this.surfaceVelocity = new THREE.Vector3();
    this.anchorVelocity = new THREE.Vector3();
    this.anchor = new THREE.Vector3();
    this.impulse = new THREE.Vector3();
    this.spin = new THREE.Quaternion();
    this.baseline = new THREE.Vector3();
    this.inertia = new THREE.Vector3();
    this.rotationMatrix = new THREE.Matrix4();
    this.contacts = 0;
  }

  reset() {
    this.accumulator = 0;
    this.contacts = 0;
  }

  createBody(item, scale) {
    const position = item.target.clone();
    const rotation = new THREE.Quaternion();
    const shape = new THREE.Vector3(26, 27, 11).multiply(item.scale);
    const mass = item.bag.weight;
    const params = {
      ...CARRY_PHYSICS, mass,
      collision: { ...CARRY_PHYSICS.collision, halfSize: shape },
    };
    const body = {
      params, position, rotation, velocity: new THREE.Vector3(), angularVelocity: new THREE.Vector3(),
      bounds: shape.clone(),
      invInertia: new THREE.Vector3(
        3 / (mass * (shape.y ** 2 + shape.z ** 2)),
        3 / (mass * (shape.x ** 2 + shape.z ** 2)),
        3 / (mass * (shape.x ** 2 + shape.y ** 2)),
      ),
      handles: item.handles.map((handle, index) => {
        const anchor = item.anchors[index];
        const rim = this.baseline.copy(item.mounts[index]).multiply(item.scale).add(item.target);
        const sag = (params.gravity * scale * mass) / (2 * params.spring);
        return {
          id: handle.id, finger: handle.finger, tension: 0,
          previousAnchor: anchor.clone(), restLength: Math.max(18 * scale, anchor.distanceTo(rim) - sag),
        };
      }),
    };
    return body;
  }

  update(delta, items, scale, motion) {
    for (const item of items) {
      if (!item.body) item.body = this.createBody(item, scale);
    }
    if (!(delta > 0)) return;
    this.contacts = 0;
    if (!items.length) {
      this.accumulator = 0;
      return;
    }

    const { accelerationScale, turnScale, step } = CARRY_PHYSICS;
    const { x, z } = motion.acceleration;
    // The rig uses +z toward the player. Forward acceleration therefore pulls
    // the free bags toward the player, and braking pulls them back outward.
    this.inertia.set(-x * accelerationScale + motion.turnRate * turnScale, -z * 1.25, -z * accelerationScale)
      .clampLength(0, 300).multiplyScalar(scale);
    this.accumulator = Math.min(this.accumulator + delta, step * 9);
    const count = Math.floor(this.accumulator / step);
    if (!count) return;
    for (let tick = 0; tick < count; tick++) {
      const blend = (tick + 1) / count;
      for (const item of items) this.integrate(item, step, scale, blend, delta);
      for (const item of items) {
        this.updateBounds(item.body);
        this.contain(item, scale);
      }
      if (items.length > 1) this.solveContacts(items);
    }
    this.accumulator -= count * step;
    for (const item of items) {
      item.body.handles.forEach((handle, i) => handle.previousAnchor.copy(item.anchors[i]));
    }
  }

  integrate(item, step, scale, blend, frameTime) {
    const { body } = item;
    const { params, position, rotation, velocity, angularVelocity } = body;
    const mass = params.mass;
    this.force.copy(this.inertia);
    this.force.x += (item.target.x - position.x) * 4;
    this.force.z += (item.target.z - position.z) * 19;
    this.force.y -= params.gravity * scale;
    this.force.addScaledVector(velocity, -params.drag).multiplyScalar(mass);
    // Small restoring torques keep the paper bag generally upright; the two
    // separate rim forces can still pitch, roll and twist it around this rest pose.
    this.torque.set(0, 0, 0);
    body.handles.forEach((handle, i) => {
      this.arm.copy(item.mounts[i]).multiply(item.scale).applyQuaternion(rotation);
      this.offset.copy(position).add(this.arm);
      this.anchor.lerpVectors(handle.previousAnchor, item.anchors[i], blend);
      this.axis.subVectors(this.anchor, this.offset);
      const length = this.axis.length();
      if (length < 0.01) return;
      this.axis.divideScalar(length);
      this.surfaceVelocity.crossVectors(angularVelocity, this.arm).add(velocity);
      this.anchorVelocity.subVectors(item.anchors[i], handle.previousAnchor).divideScalar(frameTime);
      const separating = this.anchorVelocity.sub(this.surfaceVelocity).dot(this.axis);
      const extension = length - handle.restLength;
      handle.tension = extension > 0
        ? THREE.MathUtils.clamp(extension * params.spring + separating * params.damping, 0, mass * 1800 * scale) : 0;
      this.impulse.copy(this.axis).multiplyScalar(handle.tension);
      this.force.add(this.impulse);
      this.torque.add(this.offset.crossVectors(this.arm, this.impulse));
    });

    velocity.addScaledVector(this.force, step / mass).clampLength(0, 525 * scale);
    position.addScaledVector(velocity, step);

    const axis = this.axis.set(rotation.x, rotation.y, rotation.z).multiplyScalar(rotation.w < 0 ? -2 : 2);
    this.torque.multiply(body.invInertia)
      .addScaledVector(angularVelocity, -params.angularDrag)
      .addScaledVector(axis, -params.straighten);
    angularVelocity.addScaledVector(this.torque, step).clampLength(0, 6);
    const angle = angularVelocity.length() * step;
    if (angle > 1e-6) {
      this.spin.setFromAxisAngle(this.axis.copy(angularVelocity).normalize(), angle);
      rotation.premultiply(this.spin).normalize();
    }
  }

  solveContacts(items) {
    for (let i = 0; i < items.length; i++) {
      for (let j = i + 1; j < items.length; j++) {
        if (resolveBagContact(items[i].body, items[j].body)) this.contacts++;
      }
    }
  }

  updateBounds(body) {
    const m = this.rotationMatrix.makeRotationFromQuaternion(body.rotation).elements;
    const { x, y, z } = body.params.collision.halfSize;
    body.bounds.set(
      Math.abs(m[0]) * x + Math.abs(m[4]) * y + Math.abs(m[8]) * z,
      Math.abs(m[1]) * x + Math.abs(m[5]) * y + Math.abs(m[9]) * z,
      Math.abs(m[2]) * x + Math.abs(m[6]) * y + Math.abs(m[10]) * z,
    );
  }

  contain(item, scale) {
    const { position, rotation, velocity, handles, params } = item.body;
    handles.forEach((handle, i) => {
      this.arm.copy(item.mounts[i]).multiply(item.scale).applyQuaternion(rotation);
      this.axis.copy(position).add(this.arm).sub(item.anchors[i]);
      const distance = this.axis.length();
      const limit = handle.restLength * params.maxStretch + 5 * scale;
      if (distance > limit) {
        this.axis.divideScalar(distance);
        position.addScaledVector(this.axis, -Math.min(distance - limit, 8 * scale) * 0.65);
        const speed = velocity.dot(this.axis);
        if (speed > 0) velocity.addScaledVector(this.axis, -speed * 0.75);
      }
    });
    // The palm is a kinematic stop, not a parent transform of the bag.
    const top = item.palmY - item.body.bounds.y - 5 * scale;
    if (position.y > top) {
      position.y = top;
      if (velocity.y > 0) velocity.y *= -0.14;
    }
    const floor = item.body.bounds.y + 8 * scale;
    if (top > floor && position.y < floor) {
      position.y = floor;
      if (velocity.y < 0) velocity.y *= -0.14;
    }
    // The rendered wrist is in front of the suspended bag, even at the end of its swing.
    if (Number.isFinite(item.palmDepth)) {
      const frontLimit = item.palmDepth - 14 * scale - item.body.bounds.z;
      if (position.z > frontLimit) {
        position.z = frontLimit;
        if (velocity.z > 0) velocity.z *= -0.18;
      }
    }
  }
}
