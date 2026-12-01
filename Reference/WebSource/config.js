export const AREA_LABEL = { campus: '梅园楼下' };

export const DEFAULT_DIFFICULTY = 'normal';

export const DIFFICULTIES = {
  easy: {
    label: '简单', description: '一次一单，晴天无干扰。',
    relaxed: true, phoneClueCounts: [0], weather: false, catChance: 0, catInterval: 18, thiefChance: [0, 0],
  },
  normal: {
    label: '普通', description: '有阵雨和大橘，偶尔需要到外卖应用查单。',
    relaxed: false, phoneClueCounts: [0, 0, 1, 1, 1, 2], weather: true, catChance: 0.12, catInterval: 18, thiefChance: [0, 0],
  },
  hard: {
    label: '离谱', description: '提防阵雨、大橘和偷餐贼。有更多室友只给线索，需要到外卖应用查单。',
    relaxed: false, phoneClueCounts: [3], weather: true, catChance: 0.12, catInterval: 18, thiefChance: [0.42, 0.52],
  },
  extreme: {
    label: '逆天', description: '大橘和偷餐贼更常出现，多数室友只在群聊里给线索。',
    relaxed: false, phoneClueCounts: [4], weather: true, catChance: 0.72, catInterval: 9, thiefChance: [0.72, 0.84],
  },
};

export const UPGRADES = [
  {
    id: 'shoes',
    name: '疾风运动鞋',
    icon: '👟',
    cost: 18,
    desc: '移速与冲刺提速 +25%，抓贼交餐快人一步',
  },
  {
    id: 'eagleEye',
    name: '鹰眼热敏镜',
    icon: '🔍',
    cost: 24,
    desc: '自动还原 1 位污损尾号，且更早识破伪装小偷',
  },
  {
    id: 'megaphone',
    name: '宿管大喇叭',
    icon: '📣',
    cost: 28,
    desc: '喝止抓贼/赶猫范围翻倍至 9 米，隔空震慑全场',
  },
  {
    id: 'catTreats',
    name: '冻干猫粮罐头',
    icon: '🥫',
    cost: 36,
    desc: '收编大橘成为保安猫！不再偷餐反而自动追咬小偷',
  },
];

export const config = {
  arena: {
    bounds: { minX: -12.5, maxX: 12.5, minZ: -8.5, maxZ: 9.2 },
    spawn: { x: 0, z: 5.2 },
    dropoff: { x: 0, z: 7.4, radius: 2.35 },
    racks: [
      { id: 0, code: 'A', name: '左翼 · 蓝棚 A 架', short: '左蓝架', color: 'blue', x: -5.8, z: -1.4, rotY: 0.48 },
      { id: 1, code: 'B', name: '中路 · 黄棚 B 架', short: '中黄架', color: 'yellow', x: 0, z: -3.6, rotY: 0 },
      { id: 2, code: 'C', name: '右翼 · 橙棚 C 架', short: '右橙架', color: 'orange', x: 5.8, z: -1.4, rotY: -0.48 },
    ],
    slotsPerRack: 5,
  },
  movement: {
    maxSpeed: 6.8,
    sprintSpeed: 10.2,
    accel: 42,
    decel: 30,
    jumpVelocity: 7.6,
    gravity: 22,
    playerRadius: 0.45,
    staminaDrain: 36,
    staminaRegen: 32,
  },
  camera: {
    near: 0.05,
    selfLayer: 1,
    eyeHeight: 1.92,
    eyeForward: 0.14,
    headMotion: {
      walk: { x: 0.008, y: 0.016, z: 0.002 },
      sprint: { x: 0.013, y: 0.029, z: 0.010 },
      turnRoll: 0.010,
      response: 17,
    },
    lookSensitivity: 0.0023,
    hoverSensitivity: 0.0024,
    keyTurnSpeed: 2.3,
    pitch: { min: -0.72, max: 0.55, default: -0.07 },
    fpFov: { desktop: 70, mobile: 76 },
  },
  rush: {
    shiftSeconds: 90,
    targetDeliveries: 5,
    maxReputation: 3,
    maxCarry: 2,
    grabDistance: 4.2,
    bustDistance: 4.6,
    megaphoneBustDistance: 9.2,
    deliveryTimeBonus: 8,
    bustTimeBonus: 5,
    deliveryBaseScore: 220,
    deliveryBaseCash: 6,
    thiefBustScore: 260,
    thiefBustCash: 10,
    catShooScore: 150,
    catShooCash: 5,
    act2Time: 30,
    act3Time: 60,
  },
  ad: { chance: 0.35, autoCloseSeconds: 4 },
};
