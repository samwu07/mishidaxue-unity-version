import { FirstPersonCameraMotion } from '../carry/cameraMotion.js';
import { CarryMotion } from '../carry/motion.js';
import { FirstPersonCarry } from '../carry/firstPerson.js';
import * as THREE from 'three';
import { config } from '../config.js';
import { getCameraRelativeMovement } from './movement.js';

const RACK_THEMES = {
  blue: { frame: 0x2c4e59, shelf: 0x4b7b87, trim: 0xf2c14e, badge: '#386b78' },
  yellow: { frame: 0x826318, shelf: 0xf0be43, trim: 0xfff3d4, badge: '#c7931d' },
  orange: { frame: 0x854627, shelf: 0xe67c47, trim: 0xffebd6, badge: '#d46835' },
};

const PAL = {
  skySun: 0xdde9d8,
  skyRain: 0x9fb0b8,
  grass: 0xa4bc86,
  plaza: 0xe9e2d2,
  plazaEdge: 0xd5ccb8,
  asphalt: 0x5c6261,
  roadLine: 0xf4e8c9,
  dormWall: 0xeadbc4,
  dormBase: 0xd4cab8,
  dormRoof: 0xdf8252,
  glass: 0x629699,
  ink: 0x243330,
  skin: 0xf0c9a8,
  hair: 0x362d2a,
  hoodie: 0x2b2d34,
  orange: 0xe87b48,
  gold: 0xffc83d,
  red: 0xe0483e,
  green: 0x4ca66d,
  leaf: 0x5f8f59,
  leafLite: 0x82b073,
  trunk: 0x8a6443,
};

const matCache = new Map();
const boxGeoCache = new Map();
const cylGeoCache = new Map();
const _v1 = new THREE.Vector3();
const _v2 = new THREE.Vector3();
const _proj = new THREE.Vector3();

function mat(color, roughness = 0.88, unique = false) {
  if (unique) return new THREE.MeshStandardMaterial({ color, roughness, flatShading: true });
  const key = `${color}_${roughness}`;
  let m = matCache.get(key);
  if (!m) {
    m = new THREE.MeshStandardMaterial({ color, roughness, flatShading: true });
    matCache.set(key, m);
  }
  return m;
}

function boxGeo(w, h, d) {
  const key = `${w}_${h}_${d}`;
  let g = boxGeoCache.get(key);
  if (!g) {
    g = new THREE.BoxGeometry(w, h, d);
    boxGeoCache.set(key, g);
  }
  return g;
}

function cylGeo(rt, rb, h, seg = 8) {
  const key = `${rt}_${rb}_${h}_${seg}`;
  let g = cylGeoCache.get(key);
  if (!g) {
    g = new THREE.CylinderGeometry(rt, rb, h, seg);
    cylGeoCache.set(key, g);
  }
  return g;
}

function box(w, h, d, color, x = 0, y = 0, z = 0, shadow = false, unique = false) {
  const m = new THREE.Mesh(boxGeo(w, h, d), mat(color, 0.88, unique));
  m.position.set(x, y, z);
  m.castShadow = shadow;
  m.receiveShadow = shadow;
  return m;
}

function cyl(rt, rb, h, color, seg = 8, shadow = false, unique = false) {
  const m = new THREE.Mesh(cylGeo(rt, rb, h, seg), mat(color, 0.88, unique));
  m.castShadow = shadow;
  m.receiveShadow = shadow;
  return m;
}

function signMesh(text, w, h, bg, fg) {
  const aspect = Math.max(0.5, w / Math.max(0.1, h));
  const ch = 160;
  const cw = Math.max(160, Math.round(ch * aspect));
  const canvas = document.createElement('canvas');
  canvas.width = cw;
  canvas.height = ch;
  const ctx = canvas.getContext('2d');
  ctx.fillStyle = bg;
  ctx.fillRect(0, 0, cw, ch);
  ctx.fillStyle = fg;
  let fs = Math.floor(ch * 0.56);
  ctx.font = `900 ${fs}px "PingFang SC", "Microsoft YaHei", sans-serif`;
  const maxW = cw * 0.86;
  const m = ctx.measureText(text).width;
  if (m > maxW) {
    fs = Math.floor((fs * maxW) / m);
    ctx.font = `900 ${fs}px "PingFang SC", "Microsoft YaHei", sans-serif`;
  }
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(text, cw / 2, ch / 2 + 3);
  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  return new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: tex }));
}

export class RushCourtyardScene {
  scene = new THREE.Scene();
  camera = new THREE.PerspectiveCamera(70, 1, config.camera.near, 140);
  renderer;
  container;

  // 玩家实体与运动状态
  player = new THREE.Group();
  eyeAnchor = new THREE.Object3D();
  velocity = new THREE.Vector3();
  leftLeg = new THREE.Group();
  rightLeg = new THREE.Group();
  leftArm = new THREE.Group();
  rightArm = new THREE.Group();
  carry = new FirstPersonCarry();
  carryMotion = new CarryMotion();
  headMotion = new FirstPersonCameraMotion();
  jumpY = 0;
  jumpVy = 0;
  bobOffset = 0;
  walkPhase = 0;
  landingDip = 0;
  cameraRoll = 0;
  cameraShake = 0;
  hitstopTimer = 0;
  sprinting = false;

  yaw = 0;
  pitch = config.camera.pitch.default;
  freeLookPaused = false;
  canControlCamera = null;
  allowPointerLock = true;
  pointerLockRequest = null;
  onPointerLockChange = null;
  onPrimaryAction = null;

  // 箱庭场景组件
  colliders = [];
  slotAnchors = []; // [rackIdx][slotIdx] -> { pos: Vector3, rotY: number }
  bagMeshes = new Map(); // bagId -> THREE.Group
  dropoffRing = null;
  dropoffBeacon = null;

  // 活体实体：路人学生、伪装外卖小偷、大橘猫、路边骑手、粒子与雨丝
  npcs = [];
  npcSpawnTimer = 1.6;
  cat = null;
  catState = 'hidden'; // hidden | prowling | grabbing | fleeing | shooed | guardPatrol | guardChase
  catTargetBagId = null;
  catTargetNpc = null;
  catTimer = 14;
  catGrabTimer = 0;
  catBandana = null;
  catMouthBag = null;
  catWarnRing = null;
  scooter = null;
  scooterX = -22;
  scooterActive = false;

  particles = [];
  rainGroup = null;
  rainPositions = null;
  rainActive = false;
  sunLight = null;
  hemiLight = null;

  // 准星锁定的交互目标
  focusTarget = null; // { kind: 'bag'|'npc'|'cat', id, obj, screenPos, distance }
  onSceneEvent = null;

  constructor(container) {
    this.container = container;
    this.renderer = new THREE.WebGLRenderer({
      antialias: true,
      alpha: false,
      powerPreference: 'high-performance',
    });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.5));
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.06;
    container.appendChild(this.renderer.domElement);

    this.scene.background = new THREE.Color(PAL.skySun);
    this.scene.fog = new THREE.Fog(PAL.skySun, 26, 78);

    this.hemiLight = new THREE.HemisphereLight(0xfff9ea, 0x6f8567, 2.05);
    this.scene.add(this.hemiLight);
    this.sunLight = new THREE.DirectionalLight(0xfff0d4, 2.8);
    this.sunLight.position.set(-14, 26, 16);
    this.sunLight.castShadow = true;
    this.sunLight.shadow.mapSize.set(1024, 1024);
    this.sunLight.shadow.camera.left = -20;
    this.sunLight.shadow.camera.right = 20;
    this.sunLight.shadow.camera.top = 20;
    this.sunLight.shadow.camera.bottom = -20;
    this.sunLight.shadow.camera.near = 2;
    this.sunLight.shadow.camera.far = 65;
    this.sunLight.shadow.bias = -4e-4;
    this.scene.add(this.sunLight);

    this.buildCourtyard();
    this.createPlayer();
    this.createCat();
    this.createDeliveryScooter();
    this.createRainSystem();
    this.bindPointer();
    this.updateFirstPersonCamera(0);
    this.resize();
    window.addEventListener('resize', () => this.resize());
  }

  buildCourtyard() {
    // 1. 地面与石板广场（干净明朗的梅园楼下小广场）
    const lawn = box(90, 0.4, 90, PAL.grass, 0, -0.25, 0, false);
    lawn.receiveShadow = true;
    this.scene.add(lawn);
    const plazaEdge = box(25, 0.14, 17.5, PAL.plazaEdge, 0, 0.02, 0.6, false);
    plazaEdge.receiveShadow = true;
    this.scene.add(plazaEdge);
    const plaza = box(23.8, 0.16, 16.4, PAL.plaza, 0, 0.04, 0.6, false);
    plaza.receiveShadow = true;
    this.scene.add(plaza);

    // 路缘与校内主路（骑手放餐车道）
    const road = box(60, 0.1, 4.6, PAL.asphalt, 0, 0.01, -9.8, false);
    road.receiveShadow = true;
    this.scene.add(road);
    for (let x = -22; x <= 22; x += 6) {
      this.scene.add(box(2.6, 0.12, 0.22, PAL.roadLine, x, 0.04, -9.8, false));
    }

    // 2. 背后：梅园 6 栋大门 + 宿管交餐窗（发光拱门）
    const dorm = new THREE.Group();
    dorm.position.set(0, 0, 10.6);
    dorm.add(box(22, 7.5, 4.4, PAL.dormWall, 0, 3.75, 0, true));
    dorm.add(box(22.6, 0.45, 5.0, PAL.dormRoof, 0, 7.65, 0, true));
    dorm.add(box(22.4, 0.5, 4.8, PAL.dormBase, 0, 0.25, 0, false));
    // 门厅拱框
    dorm.add(box(4.8, 3.1, 0.4, 0x2f535b, 0, 1.65, -2.3, false));
    dorm.add(box(3.8, 2.6, 0.45, 0xfff2cf, 0, 1.45, -2.28, false));
    const dormSign = signMesh('梅园 6 栋 · 交餐窗口', 4.6, 0.85, '#2f535b', '#fff5dc');
    dormSign.position.set(0, 3.85, -2.32);
    dormSign.rotation.y = Math.PI;
    dorm.add(dormSign);
    // 宿舍窗户（InstancedMesh 合批）
    const winDummy = new THREE.Object3D();
    const winInst = new THREE.InstancedMesh(boxGeo(1.4, 1.4, 0.12), mat(PAL.glass), 12);
    let wi = 0;
    for (let row = 0; row < 2; row++) {
      for (let col = -3; col <= 3; col++) {
        if (col === 0) continue;
        winDummy.position.set(col * 2.8, 2.6 + row * 2.4, -2.22);
        winDummy.updateMatrix();
        winInst.setMatrixAt(wi++, winDummy.matrix);
      }
    }
    winInst.instanceMatrix.needsUpdate = true;
    dorm.add(winInst);
    this.scene.add(dorm);
    this.colliders.push({ type: 'box', minX: -11.5, maxX: 11.5, minZ: 8.2, maxZ: 13.5 });

    // 交餐区地面呼吸光环
    this.dropoffRing = new THREE.Mesh(
      new THREE.RingGeometry(1.55, 1.9, 32),
      new THREE.MeshBasicMaterial({ color: PAL.green, transparent: true, opacity: 0.72, side: THREE.DoubleSide }),
    );
    this.dropoffRing.rotation.x = -Math.PI / 2;
    this.dropoffRing.position.set(config.arena.dropoff.x, 0.14, config.arena.dropoff.z);
    this.scene.add(this.dropoffRing);

    this.dropoffBeacon = new THREE.Mesh(
      new THREE.CylinderGeometry(1.5, 1.75, 2.8, 24, 1, true),
      new THREE.MeshBasicMaterial({ color: PAL.green, transparent: true, opacity: 0.18, side: THREE.DoubleSide, depthWrite: false }),
    );
    this.dropoffBeacon.position.set(config.arena.dropoff.x, 1.5, config.arena.dropoff.z);
    this.dropoffBeacon.visible = false;
    this.scene.add(this.dropoffBeacon);

    // 3. 三排半圆形包围外卖架（A 蓝 / B 黄 / C 橙），每个架子 5 个错层展位（上3下2）视野通透！
    this.slotAnchors = config.arena.racks.map((rackDef) => {
      const theme = RACK_THEMES[rackDef.color] ?? RACK_THEMES.blue;
      const group = new THREE.Group();
      group.position.set(rackDef.x, 0, rackDef.z);
      group.rotation.y = rackDef.rotY;

      group.add(box(5.4, 0.16, 1.65, PAL.dormBase, 0, 0.12, 0, false));
      [-2.45, 2.45].forEach((px) => {
        group.add(box(0.14, 3.1, 0.14, theme.frame, px, 1.65, -0.58, true));
        group.add(box(0.14, 3.1, 0.14, theme.frame, px, 1.65, 0.58, false));
      });
      group.add(box(5.05, 0.12, 1.35, theme.shelf, 0, 0.72, 0, false)); // 下层货架
      group.add(box(5.05, 0.12, 1.35, theme.shelf, 0, 1.78, 0, false)); // 上层货架
      group.add(box(5.6, 0.22, 1.9, theme.trim, 0, 3.22, 0, true)); // 遮雨顶棚

      const titleSign = signMesh(rackDef.name, 3.5, 0.65, '#fff8ea', '#26444b');
      titleSign.position.set(0.32, 2.84, 0.85);
      group.add(titleSign);
      const codeBadge = signMesh(rackDef.code, 0.66, 0.66, theme.badge, '#ffffff');
      codeBadge.position.set(-2.12, 2.84, 0.86);
      group.add(codeBadge);

      this.scene.add(group);
      // 近似圆弧碰撞盒保护货架不穿模
      this.colliders.push({ type: 'circle', x: rackDef.x, z: rackDef.z, r: 1.55 });
      this.colliders.push({
        type: 'circle',
        x: rackDef.x - Math.cos(rackDef.rotY) * 1.65,
        z: rackDef.z + Math.sin(rackDef.rotY) * 1.65,
        r: 0.95,
      });
      this.colliders.push({
        type: 'circle',
        x: rackDef.x + Math.cos(rackDef.rotY) * 1.65,
        z: rackDef.z - Math.sin(rackDef.rotY) * 1.65,
        r: 0.95,
      });

      // 计算 5 个槽位的世界坐标（下层 3 格 y=0.78，上层 2 格 y=1.84）
      const localSlots = [
        [-1.6, 0.78, 0.12],
        [0, 0.78, 0.12],
        [1.6, 0.78, 0.12],
        [-0.95, 1.84, 0.12],
        [0.95, 1.84, 0.12],
      ];
      group.updateMatrixWorld(true);
      return localSlots.map(([lx, ly, lz]) => {
        const worldPos = new THREE.Vector3(lx, ly, lz).applyMatrix4(group.matrixWorld);
        return { pos: worldPos, rotY: rackDef.rotY };
      });
    });

    // 4. 周边校园低模布景（树、花坛、路灯、远处背景楼，营造清爽通透的包围感）
    [[-11.8, -5.5], [-12.2, 4.2], [11.8, -5.5], [12.2, 4.2], [-8.5, -13.5], [8.5, -13.5]].forEach(([tx, tz]) => {
      const tree = new THREE.Group();
      const trunk = cyl(0.18, 0.28, 2.2, PAL.trunk, 7, false);
      trunk.position.y = 1.1;
      tree.add(trunk);
      const crown = new THREE.Mesh(new THREE.IcosahedronGeometry(1.35, 1), mat(PAL.leaf));
      crown.position.y = 2.95;
      crown.castShadow = true;
      tree.add(crown);
      const crown2 = new THREE.Mesh(new THREE.IcosahedronGeometry(0.92, 1), mat(PAL.leafLite));
      crown2.position.set(0.65, 2.6, 0.3);
      tree.add(crown2);
      tree.position.set(tx, 0, tz);
      this.scene.add(tree);
      this.colliders.push({ type: 'circle', x: tx, z: tz, r: 0.55 });
    });

    // 远景教学楼/食堂轮廓（无碰撞，纯天际线氛围）
    this.scene.add(box(14, 9, 7, 0xdfe4d3, -12, 4.5, -20, false));
    this.scene.add(box(14.6, 0.5, 7.6, 0x4b7b87, -12, 9.2, -20, false));
    this.scene.add(box(13, 6.5, 7, 0xead5c1, 11, 3.25, -20, false));
    this.scene.add(box(13.6, 0.5, 7.6, PAL.orange, 11, 6.7, -20, false));
  }

  createPlayer() {
    const legGeo = boxGeo(0.26, 0.72, 0.3);
    const lLeg = new THREE.Mesh(legGeo, mat(0x3a4f5e));
    lLeg.position.y = -0.34;
    const rLeg = lLeg.clone();
    this.leftLeg.position.set(-0.2, 0.76, 0);
    this.rightLeg.position.set(0.2, 0.76, 0);
    this.leftLeg.add(lLeg);
    this.rightLeg.add(rLeg);
    this.player.add(this.leftLeg, this.rightLeg);

    const body = cyl(0.4, 0.45, 0.92, 0xf2c14e, 8, true);
    body.position.y = 1.24;
    this.player.add(body);
    const head = new THREE.Mesh(new THREE.IcosahedronGeometry(0.35, 2), mat(PAL.skin));
    head.position.y = 2.02;
    head.castShadow = true;
    this.player.add(head);
    const hair = new THREE.Mesh(new THREE.SphereGeometry(0.36, 9, 5, 0, Math.PI * 2, 0, Math.PI / 2), mat(PAL.hair));
    hair.position.y = 2.13;
    this.player.add(hair);

    const arm = cyl(0.11, 0.12, 0.68, 0xf2c14e, 7, false);
    arm.position.y = -0.28;
    this.leftArm.position.set(-0.46, 1.58, 0);
    this.rightArm.position.set(0.46, 1.58, 0);
    this.leftArm.add(arm);
    this.rightArm.add(arm.clone());
    this.player.add(this.leftArm, this.rightArm);

    this.player.traverse((o) => {
      if (o.isMesh) o.layers.set(config.camera.selfLayer);
    });
    this.eyeAnchor.position.set(0, config.camera.eyeHeight, config.camera.eyeForward);
    this.player.add(this.eyeAnchor);
    this.player.position.set(config.arena.spawn.x, 0, config.arena.spawn.z);
    this.scene.add(this.player);

    this.scene.add(this.camera);
  }

  createBagMesh(bagData) {
    const g = new THREE.Group();
    const body = box(0.68, 0.78, 0.5, bagData.bagColor, 0, 0.39, 0, true, true);
    g.add(body);
    g.userData.body = body;
    g.add(box(0.7, 0.06, 0.52, PAL.orange, 0, 0.64, 0, false));
    const handleGeo = new THREE.TorusGeometry(0.18, 0.028, 5, 10, Math.PI);
    bagData.handles.forEach((data, index) => {
      const handle = new THREE.Mesh(handleGeo, mat(PAL.ink));
      handle.position.set((index - 0.5) * 0.14, 0.78, (index - 0.5) * 0.18);
      handle.rotation.y = index === 0 ? 0.18 : -0.18;
      handle.userData.handleId = data.id;
      g.add(handle);
    });
    // 白色热敏小票贴纸
    const receipt = box(0.3, 0.34, 0.02, 0xffffff, 0.09, 0.44, 0.26, false);
    receipt.rotation.z = -0.06;
    g.add(receipt);
    // 醒目的彩色封口圆贴纸（一眼辨认）
    const sticker = cyl(0.11, 0.11, 0.025, bagData.stickerColor, 10, false);
    sticker.rotation.x = Math.PI / 2;
    sticker.position.set(-0.17, 0.24, 0.26);
    g.add(sticker);
    g.userData.bagId = bagData.id;
    g.userData.highlight = 0;
    return g;
  }

  syncBags(game) {
    const activeIds = new Set();
    for (const bag of game.bags) {
      if (bag.status !== 'rack') continue;
      activeIds.add(bag.id);
      let mesh = this.bagMeshes.get(bag.id);
      if (!mesh) {
        mesh = this.createBagMesh(bag);
        this.bagMeshes.set(bag.id, mesh);
        this.scene.add(mesh);
      }
      const anchor = this.slotAnchors[bag.rackIndex]?.[bag.slotIndex];
      if (anchor) {
        mesh.position.x = anchor.pos.x;
        mesh.position.z = anchor.pos.z;
        mesh.userData.baseY = anchor.pos.y;
        if (!mesh.userData.inited) {
          mesh.position.y = anchor.pos.y;
          mesh.userData.inited = true;
        }
        mesh.rotation.y = anchor.rotY;
      }
      mesh.visible = true;
    }
    for (const [id, mesh] of this.bagMeshes.entries()) {
      if (!activeIds.has(id)) {
        this.scene.remove(mesh);
        this.bagMeshes.delete(id);
      }
    }

    this.dropoffBeacon.visible = game.heldBags.length > 0;
  }

  createNpcMesh(isThief) {
    const group = new THREE.Group();
    const shirtColors = [0x6ca6c1, 0xe08a6d, 0x7eb37f, 0xc98ab5, 0xe6b655];
    const bodyColor = isThief ? PAL.hoodie : shirtColors[Math.floor(Math.random() * shirtColors.length)];

    const lLeg = new THREE.Group();
    const rLeg = new THREE.Group();
    lLeg.position.set(-0.16, 0.68, 0);
    rLeg.position.set(0.16, 0.68, 0);
    lLeg.add(box(0.22, 0.66, 0.24, isThief ? 0x1a1c20 : 0x3b4d5c, 0, -0.33, 0, false));
    rLeg.add(box(0.22, 0.66, 0.24, isThief ? 0x1a1c20 : 0x3b4d5c, 0, -0.33, 0, false));
    group.add(lLeg, rLeg);

    const torso = cyl(0.32, 0.39, 0.88, bodyColor, 8, true);
    torso.position.y = 1.12;
    group.add(torso);

    const headGroup = new THREE.Group();
    headGroup.position.set(0, 1.82, 0);
    headGroup.add(new THREE.Mesh(new THREE.IcosahedronGeometry(0.29, 1), mat(PAL.skin)));
    if (isThief) {
      // 小偷特征破绽：压低鸭舌帽 + 墨镜 + 鬼祟微弓背
      headGroup.add(box(0.62, 0.22, 0.62, 0x1d1f26, 0, 0.16, 0, false));
      headGroup.add(box(0.52, 0.06, 0.36, 0x14161b, 0, 0.08, 0.32, false)); // 帽檐
      headGroup.add(box(0.46, 0.11, 0.1, 0x0e0e11, 0, 0.02, 0.26, false)); // 墨镜
      torso.rotation.x = 0.14;
    } else {
      const hair = new THREE.Mesh(new THREE.SphereGeometry(0.3, 8, 5, 0, Math.PI * 2, 0, Math.PI / 2), mat(PAL.hair));
      hair.position.y = 0.08;
      headGroup.add(hair);
    }
    group.add(headGroup);

    const lArm = new THREE.Group();
    const rArm = new THREE.Group();
    lArm.position.set(-0.42, 1.44, 0);
    rArm.position.set(0.42, 1.44, 0);
    lArm.add(cyl(0.09, 0.1, 0.62, bodyColor, 6, false));
    rArm.add(cyl(0.09, 0.1, 0.62, bodyColor, 6, false));
    lArm.children[0].position.y = -0.26;
    rArm.children[0].position.y = -0.26;
    if (!isThief) {
      // 普通学生低头刷手机特征
      const phone = box(0.14, 0.03, 0.24, 0x89d6ff, 0, -0.42, 0.25, false);
      rArm.add(phone);
      rArm.rotation.x = -0.75;
    }
    group.add(lArm, rArm);

    // 手中赃物袋（小偷得手后显形）
    const stolenBagMesh = box(0.46, 0.52, 0.34, 0xffd24c, 0.42, 0.92, 0.3, false, true);
    stolenBagMesh.visible = false;
    group.add(stolenBagMesh);

    // 警戒红圈与头顶叹号（小偷动手偷窃时显形）
    const warnRing = new THREE.Mesh(
      new THREE.RingGeometry(0.68, 0.88, 24),
      new THREE.MeshBasicMaterial({ color: PAL.red, transparent: true, opacity: 0.9, side: THREE.DoubleSide }),
    );
    warnRing.rotation.x = -Math.PI / 2;
    warnRing.position.y = 0.14;
    warnRing.visible = false;
    group.add(warnRing);

    const alertCone = new THREE.Mesh(
      new THREE.ConeGeometry(0.18, 0.5, 4),
      new THREE.MeshBasicMaterial({ color: PAL.red }),
    );
    alertCone.rotation.z = Math.PI;
    alertCone.position.set(0, 2.65, 0);
    alertCone.visible = false;
    group.add(alertCone);

    return { group, headGroup, lLeg, rLeg, lArm, rArm, stolenBagMesh, warnRing, alertCone };
  }

  spawnNpc(game) {
    const thiefChance = game.difficultyRules.thiefChance[game.act >= 2 ? 1 : 0];
    if (!thiefChance || this.npcs.length >= (game.act >= 3 ? 5 : 3)) return;
    const activeOrderBags = game.getActiveOrderBagsOnRack();
    const activeThieves = this.npcs.filter((n) => n.isThief && n.state !== 'fleeing').length;
    const maxThieves = game.act >= 3 ? 2 : 1;
    const shouldBeThief = activeOrderBags.length > 0 && activeThieves < maxThieves && Math.random() < thiefChance;

    let targetBag = null;
    if (shouldBeThief) {
      // 小偷直奔玩家室友的真外卖（且尽量挑没被另一小偷盯上的）
      const claimed = new Set(this.npcs.map((n) => n.targetBagId));
      targetBag = activeOrderBags.find((b) => !claimed.has(b.id)) ?? activeOrderBags[0];
    } else {
      const fillers = game.bags.filter((b) => b.status === 'rack' && !b.orderId);
      targetBag = fillers.length ? fillers[Math.floor(Math.random() * fillers.length)] : null;
    }
    if (!targetBag) return;

    const anchor = this.slotAnchors[targetBag.rackIndex]?.[targetBag.slotIndex];
    if (!anchor) return;
    const fromLeft = Math.random() < 0.5;
    const startX = fromLeft ? -13.5 : 13.5;
    const startZ = -6.8 + Math.random() * 2.5;
    const standPos = anchor.pos.clone();
    standPos.y = 0;
    standPos.x += Math.sin(anchor.rotY) * 1.45;
    standPos.z += Math.cos(anchor.rotY) * 1.45;

    const parts = this.createNpcMesh(shouldBeThief);
    parts.group.position.set(startX, 0, startZ);
    this.scene.add(parts.group);

    this.npcs.push({
      id: `npc-${Math.random().toString(36).slice(2, 8)}`,
      isThief: shouldBeThief,
      state: 'approaching', // approaching | inspecting | reaching | stealingExit | leaving | fleeing
      targetBagId: targetBag.id,
      standPos,
      exitPos: new THREE.Vector3(fromLeft ? 14.5 : -14.5, 0, -7.2),
      speed: shouldBeThief ? (game.act >= 3 ? 3.5 : 3.0) : 2.5,
      timer: 0,
      phase: Math.random() * 6,
      ...parts,
    });
  }

  bustNpc(npc, game) {
    if (!npc || npc.state === 'fleeing') return null;
    if (npc.isThief) {
      npc.state = 'fleeing';
      npc.warnRing.visible = false;
      npc.alertCone.visible = false;
      npc.stolenBagMesh.visible = false;
      // 高举双手投降逃跑动画
      npc.lArm.rotation.x = -2.6;
      npc.rArm.rotation.x = -2.6;
      const savedBag = game.getBagById(npc.targetBagId);
      const res = game.recordThiefBust(savedBag);
      this.hitstopTimer = 0.065; // 65ms 爽感顿帧
      this.cameraShake = 0.24;
      this.spawnBurst(npc.group.position.clone().setY(1.4), PAL.gold, 16);
      return { kind: 'thief-caught', ...res, npc };
    }
    // 冤枉无辜同学！
    npc.state = 'leaving';
    npc.timer = 0;
    this.cameraShake = 0.18;
    const res = game.recordFalseAccusation();
    return { kind: 'false-accusation', ...res, npc };
  }

  createCat() {
    const g = new THREE.Group();
    const fur = 0xe88934;
    const belly = 0xfff3de;
    g.add(box(0.42, 0.32, 0.72, fur, 0, 0.32, 0, true));
    g.add(box(0.34, 0.12, 0.56, belly, 0, 0.2, 0.02, false));
    g.add(box(0.38, 0.32, 0.34, fur, 0, 0.5, 0.36, false));
    [-0.12, 0.12].forEach((ex) => {
      const ear = new THREE.Mesh(new THREE.ConeGeometry(0.08, 0.16, 4), mat(fur));
      ear.position.set(ex, 0.72, 0.36);
      g.add(ear);
    });
    // 升级「冻干猫粮罐头」后的红色保安领巾！
    this.catBandana = box(0.42, 0.1, 0.38, PAL.red, 0, 0.42, 0.22, false);
    this.catBandana.visible = false;
    g.add(this.catBandana);

    this.catMouthBag = box(0.42, 0.46, 0.3, 0xffd24c, 0, 0.38, 0.72, false, true);
    this.catMouthBag.visible = false;
    g.add(this.catMouthBag);

    this.catWarnRing = new THREE.Mesh(
      new THREE.RingGeometry(0.65, 0.86, 20),
      new THREE.MeshBasicMaterial({ color: PAL.orange, transparent: true, opacity: 0.9, side: THREE.DoubleSide }),
    );
    this.catWarnRing.rotation.x = -Math.PI / 2;
    this.catWarnRing.position.y = 0.14;
    this.catWarnRing.visible = false;
    g.add(this.catWarnRing);

    g.position.set(-14, 0, -4);
    g.visible = false;
    this.cat = g;
    this.scene.add(g);
  }

  shooCat(game) {
    if (this.catState !== 'prowling' && this.catState !== 'grabbing' && this.catState !== 'fleeing') return null;
    const saved = game.getBagById(this.catTargetBagId);
    this.catState = 'shooed';
    this.catMouthBag.visible = false;
    this.catWarnRing.visible = false;
    this.hitstopTimer = 0.045;
    this.spawnBurst(this.cat.position.clone().setY(0.6), PAL.orange, 12);
    return game.recordCatShoo(saved);
  }

  createDeliveryScooter() {
    const g = new THREE.Group();
    g.add(box(0.6, 0.32, 1.55, 0xffbe0b, 0, 0.56, 0, true));
    g.add(box(0.75, 0.72, 0.74, 0xffbe0b, 0, 1.04, -0.68, false));
    const rider = cyl(0.26, 0.32, 0.74, 0x26383e, 7, false);
    rider.position.set(0, 1.24, 0.04);
    g.add(rider);
    const helm = new THREE.Mesh(new THREE.SphereGeometry(0.26, 8, 6), mat(0xffbe0b));
    helm.position.set(0, 1.76, 0.08);
    g.add(helm);
    g.rotation.y = Math.PI / 2;
    g.position.set(-22, 0, -9.2);
    g.visible = false;
    this.scooter = g;
    this.scene.add(g);
  }

  triggerRiderDriveBy() {
    this.scooterX = -22;
    this.scooterActive = true;
    this.scooter.visible = true;
  }

  createRainSystem() {
    const count = 240;
    const geo = new THREE.BufferGeometry();
    const pos = new Float32Array(count * 3);
    for (let i = 0; i < count; i++) {
      pos[i * 3] = (Math.random() - 0.5) * 28;
      pos[i * 3 + 1] = Math.random() * 14;
      pos[i * 3 + 2] = (Math.random() - 0.5) * 24;
    }
    geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    const pts = new THREE.Points(
      geo,
      new THREE.PointsMaterial({ color: 0xdff2ff, size: 0.14, transparent: true, opacity: 0.72 }),
    );
    pts.visible = false;
    this.rainPositions = pos;
    this.rainGroup = pts;
    this.scene.add(pts);
  }

  setRain(enabled) {
    this.rainActive = Boolean(enabled);
    if (this.rainGroup) this.rainGroup.visible = this.rainActive;
    const col = this.rainActive ? PAL.skyRain : PAL.skySun;
    this.scene.background.setHex(col);
    this.scene.fog.color.setHex(col);
    this.sunLight.intensity = this.rainActive ? 1.85 : 2.8;
  }

  spawnBurst(origin, colorHex, count = 12) {
    const geo = boxGeo(0.14, 0.14, 0.14);
    const m = mat(colorHex);
    for (let i = 0; i < count; i++) {
      const mesh = new THREE.Mesh(geo, m);
      mesh.position.copy(origin);
      this.scene.add(mesh);
      const angle = (i / count) * Math.PI * 2 + Math.random() * 0.4;
      const spd = 2.4 + Math.random() * 3.4;
      this.particles.push({
        mesh,
        vx: Math.cos(angle) * spd,
        vy: 3.2 + Math.random() * 3.2,
        vz: Math.sin(angle) * spd,
        life: 0.55 + Math.random() * 0.25,
      });
    }
  }

  bindPointer() {
    let activeId = null;
    let downX = 0;
    let downY = 0;
    let lastX = 0;
    let lastY = 0;
    let hasLast = false;
    let dragged = false;
    const canvas = this.renderer.domElement;

    const look = (dx, dy, sens) => {
      this.yaw -= dx * sens;
      this.pitch = THREE.MathUtils.clamp(this.pitch - dy * sens, config.camera.pitch.min, config.camera.pitch.max);
    };

    canvas.addEventListener('contextmenu', (e) => e.preventDefault());
    document.addEventListener('pointerlockchange', () => {
      this.pointerLockRequest = null;
      const locked = this.pointerLocked;
      if (locked && this.canControlCamera?.() === false) {
        this.exitPointerLock(true);
        return;
      }
      hasLast = false;
      document.body.classList.toggle('pointer-locked', locked);
      if (locked) this.freeLookPaused = false;
      this.onPointerLockChange?.(locked);
    });
    document.addEventListener('pointerlockerror', () => this.failPointerLock(this.pointerLockRequest));

    canvas.addEventListener('pointerdown', (e) => {
      activeId = e.pointerId;
      downX = e.clientX;
      downY = e.clientY;
      lastX = e.clientX;
      lastY = e.clientY;
      hasLast = true;
      dragged = false;
    });

    document.addEventListener('mousemove', (e) => {
      if (document.pointerLockElement !== canvas) return;
      if (this.canControlCamera && !this.canControlCamera()) return;
      look(e.movementX, e.movementY, config.camera.lookSensitivity);
    });

    window.addEventListener('pointermove', (e) => {
      if (document.pointerLockElement === canvas) return;
      if (activeId === e.pointerId && Math.hypot(e.clientX - downX, e.clientY - downY) > 6) dragged = true;
      if (this.canControlCamera && !this.canControlCamera()) {
        hasLast = false;
        return;
      }
      if (e.pointerType === 'touch') {
        if (e.buttons > 0 && hasLast) look(e.clientX - lastX, e.clientY - lastY, config.camera.lookSensitivity);
        lastX = e.clientX;
        lastY = e.clientY;
        hasLast = true;
        return;
      }
      if (e.target !== canvas || (this.freeLookPaused && e.buttons === 0)) {
        hasLast = false;
        return;
      }
      if (!hasLast) {
        lastX = e.clientX;
        lastY = e.clientY;
        hasLast = true;
        return;
      }
      const dx = e.clientX - lastX;
      const dy = e.clientY - lastY;
      lastX = e.clientX;
      lastY = e.clientY;
      if (Math.hypot(dx, dy) > 130 && e.buttons === 0) return;
      look(dx, dy, e.buttons > 0 ? config.camera.lookSensitivity : config.camera.hoverSensitivity);
    });

    canvas.addEventListener('pointerup', (e) => {
      const wasDrag = dragged || Math.hypot(e.clientX - downX, e.clientY - downY) > 6;
      activeId = null;
      if (wasDrag) return;
      if (this.canControlCamera && !this.canControlCamera()) return;
      if (e.pointerType === 'mouse' && e.button === 0) {
        // 准星有交互目标时左键直接抓袋/抓贼，同时顺手开启指针锁，零操作摩擦！
        if (this.focusTarget) this.onPrimaryAction?.();
        if (document.pointerLockElement !== canvas && this.canControlCamera?.() !== false) this.lockPointer();
      }
    });

    canvas.addEventListener('pointerleave', () => { hasLast = false; });
    window.addEventListener('blur', () => { hasLast = false; });
  }

  get pointerLocked() {
    return document.pointerLockElement === this.renderer.domElement;
  }

  lockPointer(onError) {
    this.freeLookPaused = false;
    if (!this.allowPointerLock || this.pointerLocked || this.canControlCamera?.() === false) return;
    const canvas = this.renderer.domElement;
    if (!canvas.requestPointerLock || window.matchMedia?.('(pointer: coarse)').matches) {
      onError?.();
      return;
    }
    if (this.pointerLockRequest) {
      this.pointerLockRequest.onError ??= onError;
      return;
    }
    const request = { onError };
    this.pointerLockRequest = request;
    try {
      canvas.requestPointerLock()?.catch(() => this.failPointerLock(request));
    } catch {
      this.failPointerLock(request);
    }
  }

  failPointerLock(request) {
    if (!request || request !== this.pointerLockRequest) return;
    this.pointerLockRequest = null;
    request.onError?.();
  }

  exitPointerLock(pauseFreeLook = false) {
    this.freeLookPaused = pauseFreeLook;
    if (this.pointerLocked) document.exitPointerLock?.();
  }

  jump() {
    if (this.jumpY > 0.04) return false;
    this.jumpVy = config.movement.jumpVelocity;
    return true;
  }

  getMovementDirection(horizontal, vertical) {
    return getCameraRelativeMovement(this.camera, horizontal, vertical);
  }

  // 加减速惯性与跳跃
  movePlayer(inputDir, strafeInput, delta, targetSpeed, sprinting) {
    this.sprinting = sprinting;
    const mv = config.movement;

    const wasInAir = this.jumpY > 0.05;
    if (this.jumpY > 0 || this.jumpVy !== 0) {
      this.jumpY += this.jumpVy * delta;
      this.jumpVy -= mv.gravity * delta;
      if (this.jumpY <= 0) {
        this.jumpY = 0;
        this.jumpVy = 0;
        if (wasInAir) this.landingDip = 0.14;
      }
    }
    this.landingDip *= Math.exp(-16 * delta);

    if (inputDir.lengthSq() > 0.01) {
      _v1.copy(inputDir).normalize().multiplyScalar(targetSpeed);
      const rate = Math.min(1, mv.accel * delta / Math.max(1, targetSpeed));
      this.velocity.x += (_v1.x - this.velocity.x) * rate;
      this.velocity.z += (_v1.z - this.velocity.z) * rate;
    } else {
      const friction = Math.exp(-mv.decel * 0.38 * delta);
      this.velocity.x *= friction;
      this.velocity.z *= friction;
      if (Math.hypot(this.velocity.x, this.velocity.z) < 0.06) this.velocity.set(0, 0, 0);
    }

    const spd = Math.hypot(this.velocity.x, this.velocity.z);
    if (spd > 0.02) {
      _v2.copy(this.player.position);
      _v2.x += this.velocity.x * delta;
      _v2.z += this.velocity.z * delta;
      const b = config.arena.bounds;
      _v2.x = THREE.MathUtils.clamp(_v2.x, b.minX, b.maxX);
      _v2.z = THREE.MathUtils.clamp(_v2.z, b.minZ, b.maxZ);
      this.resolveCollisions(_v2);
      this.player.position.x = _v2.x;
      this.player.position.z = _v2.z;

      this.walkPhase += delta * (sprinting ? 14.5 : 10.5);
      const swing = Math.sin(this.walkPhase) * (sprinting ? 0.75 : 0.52);
      this.leftLeg.rotation.x = swing;
      this.rightLeg.rotation.x = -swing;
      this.leftArm.rotation.x = -swing * 0.7;
      this.rightArm.rotation.x = swing * 0.7;
      const tgtBob = this.jumpY > 0.02 ? 0 : Math.abs(Math.sin(this.walkPhase * 2)) * (sprinting ? 0.036 : 0.02);
      this.bobOffset += (tgtBob - this.bobOffset) * Math.min(1, delta * 18);
    } else {
      const decay = Math.exp(-14 * delta);
      this.leftLeg.rotation.x *= decay;
      this.rightLeg.rotation.x *= decay;
      this.leftArm.rotation.x *= decay;
      this.rightArm.rotation.x *= decay;
      this.bobOffset *= decay;
    }
    this.player.position.y = this.jumpY + this.bobOffset;
    const targetRoll = -strafeInput * (sprinting ? 0.024 : 0.014);
    this.cameraRoll += (targetRoll - this.cameraRoll) * Math.min(1, delta * 12);
  }

  resolveCollisions(next) {
    const r = config.movement.playerRadius;
    for (const c of this.colliders) {
      if (c.type === 'circle') {
        const dx = next.x - c.x;
        const dz = next.z - c.z;
        const d = Math.hypot(dx, dz);
        const min = c.r + r;
        if (d < min && d > 1e-4) {
          const p = (min - d) / d;
          next.x += dx * p;
          next.z += dz * p;
        }
      } else {
        const minX = c.minX - r;
        const maxX = c.maxX + r;
        const minZ = c.minZ - r;
        const maxZ = c.maxZ + r;
        if (next.x > minX && next.x < maxX && next.z > minZ && next.z < maxZ) {
          const min = Math.min(next.x - minX, maxX - next.x, next.z - minZ, maxZ - next.z);
          if (min === next.x - minX) next.x = minX;
          else if (min === maxX - next.x) next.x = maxX;
          else if (min === next.z - minZ) next.z = minZ;
          else next.z = maxZ;
        }
      }
    }
  }

  isAtDropoff() {
    const d = config.arena.dropoff;
    return Math.hypot(this.player.position.x - d.x, this.player.position.z - d.z) <= d.radius;
  }

  stepToward(pos, target, speed, delta) {
    const dx = target.x - pos.x;
    const dz = target.z - pos.z;
    const dist = Math.hypot(dx, dz);
    if (dist < 0.28) return { arrived: true, angle: Math.atan2(dx, dz) };
    const step = Math.min(dist, speed * delta);
    pos.x += (dx / dist) * step;
    pos.z += (dz / dist) * step;
    return { arrived: false, angle: Math.atan2(dx, dz) };
  }

  updateWorldAI(delta, elapsed, game) {
    if (game.phase !== 'playing') return;

    // 1. 生成普通取餐学生与伪装外卖小偷
    this.npcSpawnTimer -= delta;
    if (this.npcSpawnTimer <= 0) {
      this.spawnNpc(game);
      this.npcSpawnTimer = game.act >= 3 ? 2.8 : game.act >= 2 ? 3.8 : 4.8;
    }

    const eagleEye = game.hasUpgrade('eagleEye');
    for (let i = this.npcs.length - 1; i >= 0; i--) {
      const npc = this.npcs[i];
      npc.phase += delta * (npc.state === 'fleeing' ? 18 : 10);
      const legSwing = Math.sin(npc.phase) * (npc.state === 'fleeing' ? 0.85 : 0.45);

      if (npc.state === 'approaching') {
        const res = this.stepToward(npc.group.position, npc.standPos, npc.speed, delta);
        npc.group.rotation.y = res.angle;
        npc.lLeg.rotation.x = legSwing;
        npc.rLeg.rotation.x = -legSwing;
        if (npc.isThief) {
          // 鬼祟特征：边走边高频左右张望！
          npc.headGroup.rotation.y = Math.sin(elapsed * 7.5 + i) * 0.68;
          if (eagleEye) npc.warnRing.visible = true;
        }
        if (res.arrived) {
          const bag = game.getBagById(npc.targetBagId);
          if (!bag || bag.status !== 'rack') {
            npc.state = 'leaving';
          } else if (npc.isThief) {
            npc.state = 'reaching';
            npc.timer = eagleEye ? 4.4 : 3.4; // 给玩家充分的反应抓包窗口
            npc.warnRing.visible = true;
            npc.alertCone.visible = true;
            this.onSceneEvent?.('thief-reaching', npc);
          } else {
            npc.state = 'inspecting';
            npc.timer = 2.6;
          }
        }
      } else if (npc.state === 'inspecting') {
        npc.lLeg.rotation.x *= 0.85;
        npc.rLeg.rotation.x *= 0.85;
        npc.timer -= delta;
        if (npc.timer <= 0) {
          const bag = game.getBagById(npc.targetBagId);
          if (bag && bag.status === 'rack' && !bag.orderId) {
            bag.status = 'takenByNpc';
            npc.stolenBagMesh.material.color.setHex(bag.bagColor);
            npc.stolenBagMesh.visible = true;
            game.refillAmbientBag();
          }
          npc.state = 'leaving';
        }
      } else if (npc.state === 'reaching') {
        npc.lLeg.rotation.x *= 0.85;
        npc.rLeg.rotation.x *= 0.85;
        npc.headGroup.rotation.y = Math.sin(elapsed * 11) * 0.78;
        npc.rArm.rotation.x = -1.15 + Math.sin(elapsed * 9) * 0.25;
        npc.warnRing.scale.setScalar(1 + Math.sin(elapsed * 10) * 0.14);
        npc.alertCone.position.y = 2.65 + Math.sin(elapsed * 10) * 0.14;
        npc.timer -= delta;
        const bag = game.getBagById(npc.targetBagId);
        if (!bag || bag.status !== 'rack') {
          npc.warnRing.visible = false;
          npc.alertCone.visible = false;
          npc.state = 'leaving';
        } else if (npc.timer <= 0) {
          // 小偷得手，叼袋逃跑！玩家在它逃出广场前仍可追上抓包！
          bag.status = 'stolen';
          npc.stolenBagMesh.material.color.setHex(bag.bagColor);
          npc.stolenBagMesh.visible = true;
          npc.state = 'stealingExit';
          this.onSceneEvent?.('thief-snatched', npc);
        }
      } else if (npc.state === 'stealingExit') {
        const res = this.stepToward(npc.group.position, npc.exitPos, 4.1, delta);
        npc.group.rotation.y = res.angle;
        npc.lLeg.rotation.x = legSwing * 1.4;
        npc.rLeg.rotation.x = -legSwing * 1.4;
        if (res.arrived) {
          const stolen = game.getBagById(npc.targetBagId);
          this.scene.remove(npc.group);
          this.npcs.splice(i, 1);
          this.onSceneEvent?.('thief-escaped', stolen);
        }
      } else if (npc.state === 'leaving' || npc.state === 'fleeing') {
        const spd = npc.state === 'fleeing' ? 7.8 : 2.8;
        const res = this.stepToward(npc.group.position, npc.exitPos, spd, delta);
        npc.group.rotation.y = res.angle;
        npc.lLeg.rotation.x = legSwing;
        npc.rLeg.rotation.x = -legSwing;
        if (res.arrived) {
          this.scene.remove(npc.group);
          this.npcs.splice(i, 1);
        }
      }
    }

    // 2. 大橘猫 AI（未买猫粮=偷餐反派；已买冻干猫粮罐头=巡逻保安猫自动咬跑小偷！）
    this.updateCatAI(delta, elapsed, game);

    // 3. 路边送餐骑手车流
    if (this.scooterActive) {
      this.scooterX += 11.5 * delta;
      this.scooter.position.x = this.scooterX;
      if (this.scooterX > 22) {
        this.scooterActive = false;
        this.scooter.visible = false;
      }
    }
  }

  updateCatAI(delta, elapsed, game) {
    const { catChance, catInterval, thiefChance } = game.difficultyRules;
    if (!catChance) return;
    const isGuard = game.hasUpgrade('catTreats');
    if (isGuard && !thiefChance[0]) return;
    this.catBandana.visible = isGuard;

    if (isGuard) {
      this.cat.visible = true;
      this.catWarnRing.visible = false;
      this.catMouthBag.visible = false;
      const activeThief = this.npcs.find((n) => n.isThief && (n.state === 'reaching' || n.state === 'stealingExit' || n.state === 'approaching'));
      if (activeThief) {
        this.catState = 'guardChase';
        const res = this.stepToward(this.cat.position, activeThief.group.position, 6.4, delta);
        this.cat.rotation.y = res.angle;
        this.cat.position.y = Math.abs(Math.sin(elapsed * 16)) * 0.14;
        if (this.cat.position.distanceTo(activeThief.group.position) < 1.15) {
          const bust = this.bustNpc(activeThief, game);
          if (bust) this.onSceneEvent?.('guard-cat-bust', bust);
        }
      } else {
        this.catState = 'guardPatrol';
        const patrolTarget = _v1.set(Math.sin(elapsed * 0.7) * 5.2, 0, 1.8 + Math.cos(elapsed * 0.5) * 1.6);
        const res = this.stepToward(this.cat.position, patrolTarget, 2.6, delta);
        this.cat.rotation.y = res.angle;
        this.cat.position.y = Math.abs(Math.sin(elapsed * 10)) * 0.05;
      }
      return;
    }

    // 野生馋嘴大橘：定时从灌木窜出突袭活跃室友订单！
    if (this.catState === 'hidden') {
      this.catTimer -= delta;
      if (this.catTimer <= 0) {
        const target = game.getActiveOrderBagsOnRack()[0];
        this.catTimer = catInterval;
        if (target && Math.random() < catChance) {
          this.catTargetBagId = target.id;
          this.cat.position.set(Math.random() < 0.5 ? -12.2 : 12.2, 0, 1.5);
          this.cat.visible = true;
          this.catWarnRing.visible = true;
          this.catState = 'prowling';
          this.onSceneEvent?.('cat-spawn');
        }
      }
    } else if (this.catState === 'prowling') {
      const bag = game.getBagById(this.catTargetBagId);
      const anchor = bag ? this.slotAnchors[bag.rackIndex]?.[bag.slotIndex] : null;
      if (!bag || bag.status !== 'rack' || !anchor) {
        this.catState = 'shooed';
        return;
      }
      const res = this.stepToward(this.cat.position, _v1.set(anchor.pos.x, 0, anchor.pos.z + 0.9), 3.4, delta);
      this.cat.rotation.y = res.angle;
      this.cat.position.y = Math.abs(Math.sin(elapsed * 14)) * 0.08;
      if (res.arrived) {
        this.catState = 'grabbing';
        this.catGrabTimer = 3.0;
      }
    } else if (this.catState === 'grabbing') {
      this.cat.position.y = Math.abs(Math.sin(elapsed * 10)) * 0.16;
      this.catGrabTimer -= delta;
      const bag = game.getBagById(this.catTargetBagId);
      if (!bag || bag.status !== 'rack') {
        this.catState = 'shooed';
      } else if (this.catGrabTimer <= 0) {
        bag.status = 'stolen';
        this.catMouthBag.material.color.setHex(bag.bagColor);
        this.catMouthBag.visible = true;
        this.catState = 'fleeing';
        this.onSceneEvent?.('cat-stole');
      }
    } else if (this.catState === 'fleeing' || this.catState === 'shooed') {
      const escape = _v1.set(-14.5, 0, -3.5);
      const spd = this.catState === 'shooed' ? 7.2 : 3.8;
      const res = this.stepToward(this.cat.position, escape, spd, delta);
      this.cat.rotation.y = res.angle;
      this.cat.position.y = Math.abs(Math.sin(elapsed * 15)) * 0.1;
      if (res.arrived) {
        const wasFlee = this.catState === 'fleeing';
        const stolen = game.getBagById(this.catTargetBagId);
        this.cat.visible = false;
        this.catMouthBag.visible = false;
        this.catWarnRing.visible = false;
        this.catState = 'hidden';
        this.catTimer = catInterval;
        if (wasFlee) this.onSceneEvent?.('thief-escaped', stolen);
      }
    }
  }

  // 统一准星焦点扫描：自动判定准星对准了袋子 / 可疑人 / 大橘猫
  updateFocusTarget(game) {
    if (game.phase !== 'playing') {
      this.focusTarget = null;
      return;
    }
    this.camera.updateMatrixWorld();
    const width = this.container.clientWidth || window.innerWidth;
    const height = this.container.clientHeight || window.innerHeight;
    const bustRange = game.bustRange;
    const grabRange = config.rush.grabDistance;

    let best = null;
    let bestScore = Infinity;

    const consider = (kind, id, worldPos, maxDist, bonusPriority = 0, extra = null) => {
      const dist = this.player.position.distanceTo(worldPos);
      if (dist > maxDist) return;
      _proj.copy(worldPos).project(this.camera);
      if (_proj.z > 1) return;
      const aimDist = Math.hypot(_proj.x, _proj.y * 0.8);
      if (aimDist > 0.42) return;
      const score = aimDist - bonusPriority + dist * 0.018;
      if (score < bestScore) {
        bestScore = score;
        best = {
          kind,
          id,
          distance: dist,
          extra,
          screenPos: {
            x: Math.round(THREE.MathUtils.clamp((_proj.x * 0.5 + 0.5) * width, 130, Math.max(140, width - 130))),
            y: Math.round(THREE.MathUtils.clamp((-_proj.y * 0.5 + 0.5) * height, 230, Math.max(240, height - 130))),
          },
        };
      }
    };

    // 1. 检测大橘猫（非保安模式）
    if (this.cat.visible && ['prowling', 'grabbing', 'fleeing'].includes(this.catState)) {
      consider('cat', 'cat', _v1.set(this.cat.position.x, 0.7, this.cat.position.z), bustRange, 0.14);
    }

    // 2. 检测场内人物（小偷/普通学生）
    for (const npc of this.npcs) {
      if (npc.state === 'fleeing') continue;
      const urgent = npc.isThief && (npc.state === 'reaching' || npc.state === 'stealingExit') ? 0.16 : 0;
      consider('npc', npc.id, _v1.set(npc.group.position.x, 1.45, npc.group.position.z), bustRange, urgent, npc);
    }

    // 3. 检测货架上的外卖袋
    for (const [id, mesh] of this.bagMeshes.entries()) {
      if (!mesh.visible) continue;
      consider('bag', id, _v1.set(mesh.position.x, mesh.position.y + 0.45, mesh.position.z), grabRange, 0.04, game.getBagById(id));
    }

    this.focusTarget = best;
  }

  updateFirstPersonCamera(delta) {
    this.player.rotation.y = Math.PI + this.yaw;
    this.player.updateMatrixWorld(true);
    this.eyeAnchor.getWorldPosition(this.camera.position);
    this.camera.position.y -= this.landingDip + this.bobOffset;
    this.camera.rotation.set(this.pitch, this.yaw, this.cameraRoll, 'YXZ');
    this.headMotion.apply(this.camera, delta, this.carryMotion);
  }

  renderFrame(delta, elapsed, game) {
    // 顿帧冻结带来干净利落的抓贼打击感！
    if (this.hitstopTimer > 0) {
      this.hitstopTimer = Math.max(0, this.hitstopTimer - delta);
      this.renderer.render(this.scene, this.camera);
      if (game.phase === 'playing') this.carry.render(this.renderer, 0, elapsed, game.heldBags, this.carryMotion);
      return;
    }

    this.carryMotion.update(delta, this.player.position, this.yaw, this.sprinting, this.jumpY > 0.08);
    this.updateFirstPersonCamera(delta);

    if (this.cameraShake > 0.002) {
      const m = this.cameraShake * 0.28;
      this.camera.position.x += Math.sin(elapsed * 52) * m;
      this.camera.position.y += Math.cos(elapsed * 44) * m * 0.6;
      this.cameraShake = Math.max(0, this.cameraShake - delta * 1.8);
    } else {
      this.cameraShake = 0;
    }

    const spd = Math.hypot(this.velocity.x, this.velocity.z);

    // FOV 速度反馈
    const width = this.container.clientWidth || 1280;
    const fSet = config.camera.fpFov;
    const targetFov = (width < 720 ? fSet.mobile : fSet.desktop) + (this.sprinting && spd > 2 ? 5.5 : 0);
    if (Math.abs(this.camera.fov - targetFov) > 0.08) {
      this.camera.fov += (targetFov - this.camera.fov) * Math.min(1, delta * 10);
      this.camera.updateProjectionMatrix();
    }

    // 交餐光环呼吸
    const hasBags = game.heldBags.length > 0;
    this.dropoffRing.material.opacity = hasBags ? 0.55 + Math.sin(elapsed * 7) * 0.35 : 0.35;
    this.dropoffRing.scale.setScalar(hasBags ? 1 + Math.sin(elapsed * 6) * 0.08 : 1);

    // 货架外卖袋悬浮高亮
    const aimedBagId = this.focusTarget?.kind === 'bag' ? this.focusTarget.id : null;
    const step = Math.min(1, delta * 14);
    for (const [id, mesh] of this.bagMeshes.entries()) {
      const hl = id === aimedBagId ? 1 : 0;
      const targetY = (mesh.userData.baseY ?? 0.78) + (hl ? 0.16 : 0);
      mesh.position.y += (targetY - mesh.position.y) * step;
      const s = mesh.scale.x + ((hl ? 1.1 : 1) - mesh.scale.x) * step;
      mesh.scale.setScalar(s);
      if (mesh.userData.highlight !== hl) {
        mesh.userData.highlight = hl;
        mesh.userData.body.material.emissive.setHex(hl ? PAL.orange : 0);
        mesh.userData.body.material.emissiveIntensity = hl ? 0.36 : 0;
      }
    }

    // 粒子物理更新
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.life -= delta;
      if (p.life <= 0) {
        this.scene.remove(p.mesh);
        this.particles.splice(i, 1);
        continue;
      }
      p.vy -= 14 * delta;
      p.mesh.position.x += p.vx * delta;
      p.mesh.position.y += p.vy * delta;
      p.mesh.position.z += p.vz * delta;
      p.mesh.rotation.x += 7 * delta;
      p.mesh.scale.setScalar(Math.max(0.1, p.life * 1.4));
    }

    // 雨丝下落
    if (this.rainActive && this.rainPositions) {
      for (let i = 0; i < this.rainPositions.length; i += 3) {
        this.rainPositions[i + 1] -= 19 * delta;
        if (this.rainPositions[i + 1] < 0) this.rainPositions[i + 1] = 14;
      }
      this.rainGroup.geometry.attributes.position.needsUpdate = true;
    }

    this.updateFocusTarget(game);
    this.renderer.render(this.scene, this.camera);
    if (game.phase === 'playing') this.carry.render(this.renderer, delta, elapsed, game.heldBags, this.carryMotion);
  }

  reset(game) {
    this.carry.reset();
    this.carryMotion.reset();
    this.headMotion.reset();
    for (const npc of this.npcs) this.scene.remove(npc.group);
    this.npcs = [];
    for (const p of this.particles) this.scene.remove(p.mesh);
    this.particles = [];
    this.npcSpawnTimer = 1.4;
    this.catState = 'hidden';
    this.catTimer = game.difficultyRules.catInterval;
    this.cat.visible = false;
    this.catMouthBag.visible = false;
    this.catWarnRing.visible = false;
    this.scooterActive = false;
    this.scooter.visible = false;
    this.setRain(false);
    this.player.position.set(config.arena.spawn.x, 0, config.arena.spawn.z);
    this.velocity.set(0, 0, 0);
    this.jumpY = 0;
    this.jumpVy = 0;
    this.bobOffset = 0;
    this.landingDip = 0;
    this.cameraRoll = 0;
    this.cameraShake = 0;
    this.hitstopTimer = 0;
    this.yaw = 0;
    this.pitch = config.camera.pitch.default;
    this.focusTarget = null;
    this.syncBags(game);
    this.updateFirstPersonCamera(0);
    this.resize();
  }

  resize() {
    const w = this.container.clientWidth || window.innerWidth;
    const h = this.container.clientHeight || window.innerHeight;
    this.renderer.setSize(w, h);
    this.camera.aspect = w / h;
    const fSet = config.camera.fpFov;
    this.camera.fov = w < 720 ? fSet.mobile : fSet.desktop;
    this.camera.updateProjectionMatrix();
  }
}
