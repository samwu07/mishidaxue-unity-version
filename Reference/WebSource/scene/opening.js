import * as THREE from 'three';
import { config } from '../config.js';

const EXIT_TIME = 12.1;
const DURATION = 12.65;
const RING_TIME = 0.72;
const PICKUP_TIME = 3.08;
const POCKET_TIME = 5.18;
const NOTICE_INTERVAL = 0.046;
const MESSAGES = [
  ['阿凛', '外卖到了！！'],
  ['雨桐', '蓝棚那份帮我拿一下！'],
  ['小胖', '快快快！外卖架挤满啦！'],
  ['阿凛', '看群！看群！看群！'],
  ['群通知', '有人在楼下拿错了餐'],
  ['雨桐', '再不去汤都要凉啦'],
  ['小胖', '救命！先找我的外卖！'],
];
const WOOD = 0xb67b50;
const CREAM = 0xf0dfc3;
const GREEN = 0x426e60;
const FLOOR = 0xb8a893;
const INK = 0x253337;
const SKIN = 0xf1bc91;
const JACKET = 0xf2c14e;

function block(parent, color, size, position) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(...size), new THREE.MeshStandardMaterial({ color }));
  mesh.position.set(...position);
  parent.add(mesh);
  return mesh;
}

function panel(parent, w, h, fill, paint) {
  const canvas = document.createElement('canvas');
  const scale = Math.min(1024 / w, 1024 / h);
  canvas.width = Math.round(w * scale);
  canvas.height = Math.round(h * scale);
  const ctx = canvas.getContext('2d');
  ctx.scale(canvas.width / w, canvas.height / h);
  ctx.fillStyle = fill;
  ctx.fillRect(0, 0, w, h);
  paint(ctx);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  const mesh = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: texture, toneMapped: false }));
  parent.add(mesh);
  return mesh;
}

function label(ctx, text, x, y, size, color, bold = false) {
  ctx.fillStyle = color;
  ctx.font = `${bold ? '700 ' : ''}${size}px "Microsoft YaHei", sans-serif`;
  ctx.fillText(text, x, y);
}

function stage(color) {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(color);
  scene.add(new THREE.HemisphereLight(0xfff3df, 0x827780, 2.1));
  const sun = new THREE.DirectionalLight(0xffe7c2, 2.2);
  sun.position.set(-3, 7, 4);
  scene.add(sun);
  return scene;
}

function door(parent, x, z, width, height, color) {
  const hinge = new THREE.Group();
  hinge.position.set(x - width / 2, 0, z);
  parent.add(hinge);
  block(hinge, color, [width, height, 0.08], [width / 2, height / 2, 0]);
  block(hinge, 0xd4a657, [0.1, 0.065, 0.16], [width - 0.16, 1, 0]);
  return hinge;
}

function makePhone(parent) {
  const phone = new THREE.Group();
  parent.add(phone);
  block(phone, INK, [0.286, 0.485, 0.029], [0, 0, 0]);
  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 448;
  const ctx = canvas.getContext('2d');
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  const screen = new THREE.Mesh(new THREE.PlaneGeometry(0.261, 0.456),
    new THREE.MeshBasicMaterial({ map: texture, toneMapped: false }));
  screen.position.z = 0.016;
  screen.visible = false;
  phone.add(screen);
  return { phone, screen, ctx };
}

function drawNotificationFeed({ ctx, screen }, t) {
  const clock = (t - RING_TIME) / NOTICE_INTERVAL;
  const newest = Math.floor(clock);
  const slide = clock - newest;
  ctx.fillStyle = '#163b36';
  ctx.fillRect(0, 0, 256, 448);
  ctx.save();
  ctx.beginPath();
  ctx.rect(0, 76, 256, 372);
  ctx.clip();
  for (let age = 6; age >= 0; age--) {
    const id = newest - age;
    if (id < 0) continue;
    const [sender, message] = MESSAGES[id % MESSAGES.length];
    const x = 10 + (age === 0 ? (1 - slide) ** 2 * 196 : 0);
    const y = 24 + (age + slide) * 64;
    ctx.fillStyle = id % 4 === 0 ? '#f3d5a1' : '#dcebe3';
    ctx.beginPath();
    ctx.roundRect(x, y, 236, 74, 11);
    ctx.fill();
    ctx.fillStyle = '#558677';
    ctx.fillRect(x + 11, y + 13, 5, 34);
    label(ctx, sender, x + 25, y + 21, 13, '#476d63', true);
    label(ctx, message, x + 25, y + 45, 15, '#19352f', true);
  }
  ctx.restore();
  ctx.fillStyle = '#23534b';
  ctx.fillRect(0, 0, 256, 76);
  label(ctx, '梅园 6 栋 · 404 群', 16, 32, 20, '#f7fff9', true);
  label(ctx, `未读消息  ${newest + 1}`, 16, 57, 15, '#f3d5a1');
  screen.material.map.needsUpdate = true;
}

function bedroom() {
  const scene = stage(0xe4d1ad);
  block(scene, FLOOR, [6.4, 0.16, 6.4], [0, -0.08, 0]);
  block(scene, CREAM, [6.4, 3.2, 0.17], [0, 1.6, -3.12]);
  block(scene, CREAM, [0.17, 3.2, 6.4], [-3.12, 1.6, 0]);
  block(scene, CREAM, [0.17, 3.2, 3.5], [3.12, 1.6, -1.4]);
  block(scene, CREAM, [0.17, 3.2, 0.9], [3.12, 1.6, 2.76]);
  block(scene, FLOOR, [2.0, 0.15, 5.4], [4.05, -0.075, 0.93]);
  block(scene, CREAM, [0.15, 3.2, 5.4], [5.02, 1.6, 0.93]);
  block(scene, GREEN, [0.025, 0.7, 5.4], [4.935, 0.35, 0.93]);
  const exit = door(scene, 0, 0, 1.68, 2.48, GREEN);
  exit.position.set(3.03, 0, 2.28);
  exit.rotation.y = Math.PI / 2;
  block(scene, 0x8db8bf, [0.035, 1.44, 2.24], [-3.01, 1.97, -0.85]);
  for (const z of [-1.99, -0.85, 0.29]) block(scene, 0xfff6e4, [0.06, 1.48, 0.052], [-2.98, 1.97, z]);
  for (const y of [1.24, 1.93, 2.70]) block(scene, 0xfff6e4, [0.065, 0.052, 2.30], [-2.98, y, -0.85]);
  block(scene, WOOD, [2.65, 0.11, 1.12], [0, 0.82, 0]);
  for (const x of [-1.18, 1.18]) {
    block(scene, WOOD, [0.12, 0.8, 1.0], [x, 0.4, 0]);
  }
  block(scene, INK, [1.26, 0.72, 0.09], [-0.16, 1.49, -0.36]);
  block(scene, INK, [0.12, 0.27, 0.10], [-0.16, 1.01, -0.37]);
  block(scene, INK, [0.50, 0.04, 0.29], [-0.16, 0.89, -0.29]);
  const monitor = panel(scene, 1.18, 0.64, '#203748', ctx => {
    ctx.fillStyle = '#e9eee4';
    ctx.fillRect(0.065, 0.058, 1.05, 0.52);
    ctx.fillStyle = '#567d79';
    ctx.fillRect(0.065, 0.058, 1.05, 0.066);
    label(ctx, '课程作业 · 校园观察笔记', 0.103, 0.103, 0.029, '#fff');
    label(ctx, '午间校园观察记录', 0.128, 0.226, 0.054, '#25443e', true);
    for (let i = 0; i < 4; i++) {
      ctx.fillStyle = '#aabdb4';
      ctx.fillRect(0.13, 0.284 + i * 0.058, 0.72 - (i % 3) * 0.09, 0.013);
    }
  });
  monitor.position.set(-0.16, 1.49, -0.312);
  block(scene, INK, [0.70, 0.028, 0.24], [-0.15, 0.89, 0.25]);
  for (let row = 0; row < 4; row++) {
    for (let col = 0; col < 12; col++) block(scene, 0x87939b, [0.043, 0.012, 0.04], [-0.45 + col * 0.054, 0.908, 0.165 + row * 0.052]);
  }
  block(scene, 0xdfd4be, [0.13, 0.055, 0.2], [0.39, 0.91, 0.22]);
  const hands = [-0.34, 0.06].map(x => {
    const arm = new THREE.Group();
    scene.add(arm);
    block(arm, JACKET, [0.13, 0.12, 0.52], [0, -0.035, 0.35]);
    block(arm, SKIN, [0.12, 0.065, 0.18], [0, 0, 0.06]);
    arm.position.set(x, 0.97, 0.28);
    return arm;
  });
  block(scene, WOOD, [2.13, 0.12, 0.93], [-1.66, 1.88, -2.35]);
  block(scene, 0xe9a75c, [1.98, 0.19, 0.86], [-1.7, 2.02, -2.35]);
  block(scene, 0xffffe0, [0.43, 0.15, 0.80], [-2.44, 2.15, -2.35]);
  for (const x of [-2.64, -0.66]) block(scene, WOOD, [0.12, 2.14, 0.91], [x, 1.07, -2.35]);
  block(scene, GREEN, [1.35, 0.02, 1.4], [0, 0.013, 1.39]);
  for (let i = 0; i < 5; i++) block(scene, [GREEN, 0xd58c56, 0x526b98][i % 3], [0.09, 0.31 - i * 0.019, 0.24], [-1.15 + i * 0.10, 1.02 - i * 0.01, -0.27]);
  const deskPhone = makePhone(scene);
  deskPhone.phone.position.set(0.82, 0.899, 0.21);
  deskPhone.phone.rotation.set(-Math.PI / 2, 0, -0.15);
  return { scene, deskPhone, hands, exit };
}

function corridor(courtyard) {
  const scene = stage(0xe6d9c8);
  block(scene, FLOOR, [3.2, 0.15, 9], [0, -0.075, 0.75]);
  block(scene, FLOOR, [3.2, 0.15, 4.2], [0, -2.875, -9.85]);
  let roomDoor;
  for (const x of [-1.65, 1.65]) {
    block(scene, CREAM, [0.16, 5.9, 17.3], [x, 0.1, -3.12]);
    block(scene, GREEN, [0.04, 0.63, 8.9], [x * 0.94, 0.33, 0.82]);
  }
  block(scene, CREAM, [3.3, 0.16, 9], [0, 2.91, 0.72]);
  for (const z of [2.6, -0.25, -2.8]) {
    block(scene, 0xfff4ce, [0.92, 0.043, 0.25], [0, 2.80, z]);
    for (const x of [-1.53, 1.53]) {
      const sideDoor = door(scene, x, z, 1.04, 2.15, x < 0 ? WOOD : GREEN);
      sideDoor.position.x = x;
      sideDoor.position.z = z + 0.52;
      sideDoor.rotation.y = Math.PI / 2;
      if (x < 0 && z === 2.6) roomDoor = sideDoor;
    }
  }
  for (let i = 0; i < 14; i++) {
    const top = -0.2 * (i + 1);
    block(scene, i % 2 ? 0xbeb3a6 : 0xcbbdaf, [3.05, 0.22, 0.31], [0, top - 0.11, -3.90 - i * 0.30]);
  }
  const rail = block(scene, GREEN, [0.095, 0.09, 5.06], [1.29, -0.40, -5.85]);
  rail.rotation.x = -Math.atan2(2.8, 4.2);
  for (const i of [0, 4, 8, 12]) {
    block(scene, GREEN, [0.055, 1.10, 0.055], [1.29, 0.35 - 0.2 * i, -3.9 - 0.30 * i]);
  }
  const stairSign = panel(scene, 0.68, 0.26, '#315a50', ctx => label(ctx, '楼梯  ↓', 0.11, 0.184, 0.13, '#fff8dc', true));
  stairSign.position.set(0.72, 2.29, -3.59);
  const actor = courtyard.player.clone(true);
  actor.traverse(object => object.layers.set(0));
  scene.add(actor);
  const cloneLimb = limb => actor.children[courtyard.player.children.indexOf(limb)];
  const limbs = [
    { leg: cloneLimb(courtyard.leftLeg), arm: cloneLimb(courtyard.leftArm), side: 1 },
    { leg: cloneLimb(courtyard.rightLeg), arm: cloneLimb(courtyard.rightArm), side: -1 },
  ];
  return { scene, actor, limbs, roomDoor };
}

function lobby() {
  const scene = stage(0xbcd3cf);
  block(scene, 0xb8b09f, [8, 0.15, 9.5], [0, -0.075, 1.3]);
  block(scene, 0xb3bd96, [26, 0.16, 19], [0, -0.1, -12.7]);
  block(scene, 0xd2bda2, [4.0, 0.028, 12], [0, -0.002, -8.7]);
  for (const x of [-3.82, 3.82]) {
    block(scene, CREAM, [0.2, 3.4, 9.5], [x, 1.7, 1.3]);
    block(scene, CREAM, [2.85, 3.4, 0.23], [x * 0.64, 1.7, -3.18]);
    block(scene, GREEN, [2.85, 0.93, 0.018], [x * 0.64, 0.51, -3.04]);
    block(scene, 0x697f6e, [0.76, 0.07, 2.1], [x * 0.80, 0.54, -0.82]);
    for (const z of [-1.56, -0.12]) block(scene, WOOD, [0.56, 0.49, 0.10], [x * 0.80, 0.255, z]);
    block(scene, 0xa77a55, [0.16, 1.10, 0.17], [x * 1.55, 0.55, -7.9]);
    block(scene, 0x6c986a, [1.45, 1.4, 1.2], [x * 1.55, 1.67, -7.9]);
  }
  block(scene, CREAM, [7.7, 0.20, 9.5], [0, 3.4, 1.3]);
  block(scene, CREAM, [2.1, 0.74, 0.23], [0, 3.01, -3.18]);
  const sign = panel(scene, 1.46, 0.31, '#315a50', ctx => label(ctx, '梅园 6 栋 · 一楼大厅', 0.105, 0.212, 0.135, '#fff6db', true));
  sign.position.set(0, 2.98, -3.049);
  const left = door(scene, -0.51, -3.18, 1.02, 2.63, GREEN);
  const right = door(scene, 0.51, -3.18, 1.02, 2.63, GREEN);
  right.position.x = 1.02;
  right.scale.x = -1;
  block(scene, 0x678076, [2.04, 0.022, 1.0], [0, 0.018, -2.43]);
  for (let i = 0; i < 5; i++) block(scene, 0xe0d3bb, [7.28, 0.011, 0.031], [0, 0.008, -2 + i * 1.4]);
  return { scene, left, right };
}

const mix = THREE.MathUtils.lerp;
const ease = (t, from, to) => THREE.MathUtils.smoothstep(t, from, to);
const progress = (t, from, to) => THREE.MathUtils.clamp((t - from) / (to - from), 0, 1);

export class OpeningCinematic {
  constructor(courtyard) {
    this.camera = new THREE.PerspectiveCamera(64, 1, 0.035, 60);
    this.room = bedroom();
    this.hall = corridor(courtyard);
    this.lobby = lobby();
    this.room.scene.add(this.camera);
    this.held = makePhone(this.camera);
    this.held.screen.visible = true;
    this.held.phone.visible = false;
    block(this.held.phone, SKIN, [0.17, 0.26, 0.12], [0.15, -0.155, -0.067]);
    block(this.held.phone, SKIN, [0.058, 0.12, 0.074], [0.13, -0.12, 0.029]);
    const sleeve = block(this.held.phone, JACKET, [0.19, 0.45, 0.13], [0.22, -0.43, -0.105]);
    sleeve.rotation.z = 0.27;
    this.time = 0;
    this.lastSound = -1;
  }

  update(dt, courtyard, sound) {
    const { renderer } = courtyard;
    this.time = Math.min(DURATION, this.time + dt);
    const t = this.time;
    const w = renderer.domElement.clientWidth;
    const h = renderer.domElement.clientHeight;
    const aspect = w / Math.max(h, 1);
    this.camera.aspect = aspect;
    this.camera.fov = aspect < 0.8 ? 79 : 64;
    this.camera.updateProjectionMatrix();

    let scene;
    if (t < 6.1) scene = this.renderRoom(t);
    else if (t < 10.1) scene = this.renderCorridor(t);
    else if (t < EXIT_TIME) scene = this.renderLobby(t);
    else {
      const blend = progress(t, EXIT_TIME, DURATION);
      this.camera.fov = mix(this.camera.fov, courtyard.camera.fov, blend);
      this.camera.updateProjectionMatrix();
      this.camera.position.set(config.arena.spawn.x, 1.69, config.arena.dropoff.z);
      this.camera.position.lerp(courtyard.camera.position, blend);
      this.camera.rotation.set(-0.033, 0, 0, 'YXZ');
      this.camera.quaternion.slerp(courtyard.camera.quaternion, blend);
      scene = courtyard.scene;
    }
    this.playSound(t, sound);
    renderer.render(scene, this.camera);
    return t >= DURATION;
  }

  renderRoom(t) {
    const { scene, deskPhone, hands, exit } = this.room;
    const { phone, screen } = deskPhone;
    const ringing = t >= RING_TIME && t < POCKET_TIME;
    const look = ease(t, 0.87, 1.53);
    const reach = ease(t, 2.53, PICKUP_TIME);
    const lift = ease(t, PICKUP_TIME, 3.48);
    const rush = ease(t, 4.87, 5.21);
    const run = progress(t, 5.16, 6.1);
    const shake = ringing ? Math.sin(t * 91) : 0;
    phone.visible = t < PICKUP_TIME;
    screen.visible = ringing && phone.visible;
    this.held.phone.visible = t >= PICKUP_TIME && t < POCKET_TIME;
    if (ringing) drawNotificationFeed(phone.visible ? deskPhone : this.held, t);
    phone.position.set(0.82 + shake * 0.035, 0.899 + Math.abs(shake) * 0.022, 0.21);
    phone.rotation.z = -0.15 + shake * 0.12;
    hands[0].position.y = 0.97 + (t < RING_TIME ? Math.sin(t * 32) * 0.025 : 0);
    hands[1].position.set(mix(0.06, 0.72, reach), 0.97 + (t < RING_TIME ? Math.sin(t * 28) * 0.025 : 0), 0.28);
    hands.forEach(arm => { arm.visible = t < PICKUP_TIME; });
    this.held.phone.position.set(mix(0.16, 0.025, lift) + rush * 0.12 + shake * 0.008, mix(-0.44, -0.07, lift) - rush * 0.57, -0.58);
    this.held.phone.rotation.set(mix(-0.34, -0.08, lift), -0.07, mix(-0.18, 0.026, lift) + shake * 0.035);
    const eyeX = 0.09 + 3.37 * run;
    const eyeY = 1.57 + rush * 0.19 + (run > 0 ? Math.sin(run * 25) * 0.045 : 0);
    const eyeZ = 1.22 + run * 0.24;
    this.camera.position.set(eyeX, eyeY, eyeZ);
    this.camera.lookAt(
      mix(mix(-0.14, 0.48, look * (1 - lift)), eyeX + 1.7, rush),
      mix(mix(1.29, 0.97, look * (1 - lift)), 1.56, rush),
      mix(-0.08, 1.46, rush),
    );
    exit.rotation.y = Math.PI / 2 - ease(t, 4.99, 5.56) * 1.52;
    return scene;
  }

  renderCorridor(t) {
    const { scene, actor, limbs, roomDoor } = this.hall;
    roomDoor.rotation.y = Math.PI / 2 - (1 - ease(t, 6.50, 7.14)) * 1.52;
    this.held.phone.visible = false;
    const run = progress(t, 6.1, 8.17);
    const descend = progress(t, 8.17, 10.1);
    const gait = (t - 6.1) * 19;
    actor.position.set(mix(-1.34, 0.20, ease(t, 6.1, 6.67)), -2.8 * descend + Math.abs(Math.sin(gait)) * 0.069,
      mix(2.4, -3.74, run) - 4.40 * descend);
    actor.rotation.y = Math.PI - 0.73 * (1 - ease(t, 6.1, 6.66));
    for (const { leg, arm, side } of limbs) {
      leg.rotation.x = Math.sin(gait) * side * 0.83;
      arm.rotation.x = -Math.sin(gait) * side * 0.70;
    }
    if (t < 8.17) {
      this.camera.position.set(0.55, 1.73, 4.94);
      this.camera.lookAt(0.07, 1.10, -4.20);
    } else {
      this.camera.position.set(-0.86, 1.28, -3.67);
      this.camera.lookAt(0.20, -1.94, -7.80);
    }
    return scene;
  }

  renderLobby(t) {
    const { scene, left, right } = this.lobby;
    const walk = progress(t, 10.1, DURATION);
    const open = ease(t, 10.63, 11.65);
    left.rotation.y = open * 1.37;
    right.rotation.y = -open * 1.37;
    const z = mix(3.08, -4.49, walk);
    this.camera.position.set(Math.sin(walk * 24) * 0.043, 1.69 + Math.sin(walk * 48) * 0.033, z);
    this.camera.lookAt(0, 1.56, z - 4);
    return scene;
  }

  playSound(t, sound) {
    const tick = Math.floor(t / 0.06);
    if (tick === this.lastSound) return;
    this.lastSound = tick;
    if (t < RING_TIME && tick % 2 === 0) sound.play(164 + tick * 9, 0.045, 'triangle', 0.054);
    if (t >= RING_TIME && t < POCKET_TIME) {
      const pitch = [880, 1320, 1046, 1568, 1174, 1760][tick % 6];
      sound.play(pitch, 0.075, 'square', 0.051);
      if (tick % 2 === 0) sound.play(75, 0.10, 'sawtooth', 0.06);
    }
    if (t >= POCKET_TIME && t < DURATION && tick % (t > 10.1 ? 6 : 4) === 0) {
      sound.play(tick % 2 ? 116 : 84, 0.095, 'triangle', 0.13);
    }
  }

  dispose() {
    // The actor shares geometry and materials with the playable character.
    this.hall.actor.removeFromParent();
    for (const { scene } of [this.room, this.hall, this.lobby]) {
      scene.traverse(object => {
        if (!object.isMesh) return;
        object.geometry.dispose();
        object.material.map?.dispose();
        object.material.dispose();
      });
    }
  }
}
