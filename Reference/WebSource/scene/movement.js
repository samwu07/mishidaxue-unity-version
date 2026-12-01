import * as THREE from 'three';

const worldUp = new THREE.Vector3(0, 1, 0);

export function getCameraRelativeMovement(camera, horizontal, vertical) {
  const forward = camera.getWorldDirection(new THREE.Vector3());
  forward.y = 0;
  forward.normalize();
  const right = forward.clone().cross(worldUp).normalize();
  const direction = right.multiplyScalar(horizontal).add(forward.multiplyScalar(vertical));
  return direction.lengthSq() > 1 ? direction.normalize() : direction;
}
