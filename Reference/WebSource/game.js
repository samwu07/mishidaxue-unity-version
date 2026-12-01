import { DEFAULT_DIFFICULTY, DIFFICULTIES, UPGRADES, config } from './config.js';
import { createBagEntity, createFillerBag, createRoommateOrder, createShiftRoommates } from './dayData.js';

export function formatTime(seconds) {
  const safe = Math.max(0, Math.ceil(seconds));
  const m = Math.floor(safe / 60).toString().padStart(2, '0');
  const s = Math.floor(safe % 60).toString().padStart(2, '0');
  return `${m}:${s}`;
}

export function runnerTitle(wallet, shiftCount) {
  if (wallet >= 100 || shiftCount >= 6) return '梅园防盗传奇';
  if (wallet >= 55 || shiftCount >= 4) return '闪电带饭侠';
  if (wallet >= 22 || shiftCount >= 2) return '寝室课代表';
  return '干饭新人';
}

const SAVE_KEY = 'takeout_rush_save_v3';

function loadSave() {
  try {
    const raw = window.localStorage?.getItem(SAVE_KEY);
    if (!raw) return { wallet: 0, shiftIndex: 0, bestScore: 0, upgrades: {} };
    const parsed = JSON.parse(raw);
    return {
      wallet: Number(parsed.wallet) || 0,
      shiftIndex: Number(parsed.shiftIndex) || 0,
      bestScore: Number(parsed.bestScore) || 0,
      upgrades: parsed.upgrades && typeof parsed.upgrades === 'object' ? parsed.upgrades : {},
    };
  } catch {
    return { wallet: 0, shiftIndex: 0, bestScore: 0, upgrades: {} };
  }
}

function writeSave(state) {
  try {
    window.localStorage?.setItem(SAVE_KEY, JSON.stringify({
      wallet: state.wallet,
      shiftIndex: state.shiftIndex,
      bestScore: state.bestScore,
      upgrades: state.upgrades,
    }));
  } catch {}
}

export class RushGame {
  constructor() {
    const saved = loadSave();
    this.wallet = saved.wallet;
    this.shiftIndex = saved.shiftIndex;
    this.bestScore = saved.bestScore;
    this.upgrades = { ...saved.upgrades };

    this.difficulty = DEFAULT_DIFFICULTY;
    this.phase = 'intro'; // intro | playing | settled
    this.remainingTime = config.rush.shiftSeconds;
    this.elapsed = 0;
    this.act = 1; // 1: 开场 | 2: 阵雨/爆单 | 3: 下课终极修罗场
    this.isRain = false;
    this.reputation = config.rush.maxReputation;
    this.score = 0;
    this.shiftCash = 0;
    this.combo = 0;
    this.maxCombo = 0;
    this.stamina = 100;
    this.sprintExhausted = false;

    this.deliveredCount = 0;
    this.wrongDeliveries = 0;
    this.thievesCaught = 0;
    this.bagsStolen = 0;
    this.falseAccusations = 0;
    this.catShooed = 0;

    this.shiftRoommates = [];
    this.remainingRoommates = [];
    this.usedTails = new Set();
    this.bags = []; // 所有在架 / 手持 / 被偷的袋子
    this.activeOrders = []; // 当前待送的 1~2 条室友催单
    this.heldBags = []; // 玩家左右手正拎着的袋子（最多 2 袋）
    this.result = null;
    this.onOrderSpawned = null;
    this.onActChange = null;
  }

  setDifficulty(id) {
    if (this.phase === 'intro' && Object.hasOwn(DIFFICULTIES, id)) this.difficulty = id;
  }

  get difficultyRules() {
    return DIFFICULTIES[this.difficulty];
  }

  get orderLimit() {
    return this.act >= 3 && !this.difficultyRules.relaxed ? 2 : 1;
  }

  hasUpgrade(id) {
    return Boolean(this.upgrades[id]);
  }

  buyUpgrade(id) {
    const item = UPGRADES.find((u) => u.id === id);
    if (!item || this.hasUpgrade(id) || this.wallet < item.cost) return false;
    this.wallet -= item.cost;
    this.upgrades[id] = true;
    writeSave(this);
    return true;
  }

  get moveSpeedMult() {
    return this.hasUpgrade('shoes') ? 1.25 : 1;
  }

  get bustRange() {
    return this.hasUpgrade('megaphone') ? config.rush.megaphoneBustDistance : config.rush.bustDistance;
  }

  startShift(advanceShift = false) {
    if (advanceShift) this.shiftIndex += 1;
    this.phase = 'playing';
    this.remainingTime = config.rush.shiftSeconds;
    this.elapsed = 0;
    this.act = 1;
    this.isRain = false;
    this.reputation = config.rush.maxReputation;
    this.score = 0;
    this.shiftCash = 0;
    this.combo = 0;
    this.maxCombo = 0;
    this.stamina = 100;
    this.sprintExhausted = false;

    this.deliveredCount = 0;
    this.wrongDeliveries = 0;
    this.thievesCaught = 0;
    this.bagsStolen = 0;
    this.falseAccusations = 0;
    this.catShooed = 0;
    this.result = null;

    this.shiftRoommates = createShiftRoommates(this.difficultyRules.phoneClueCounts);
    this.remainingRoommates = [];
    this.usedTails.clear();
    this.bags = [];
    this.activeOrders = [];
    this.heldBags = [];

    for (let r = 0; r < config.arena.racks.length; r++) {
      for (let s = 0; s < 3; s++) {
        this.bags.push(createFillerBag(r, s, this.usedTails));
      }
    }
    this.spawnNextOrder(0);
    // 简单档用一份普通外卖补齐标准架面数量。
    if (this.difficultyRules.relaxed) this.refillAmbientBag();
  }

  findFreeSlot(preferredRack = -1) {
    const rackOrder = preferredRack >= 0
      ? [preferredRack, ...[0, 1, 2].filter((r) => r !== preferredRack)]
      : [0, 1, 2].sort(() => Math.random() - 0.5);
    for (const r of rackOrder) {
      const taken = new Set(
        this.bags.filter((b) => b.status === 'rack' && b.rackIndex === r).map((b) => b.slotIndex),
      );
      for (let s = 0; s < config.arena.slotsPerRack; s++) {
        if (!taken.has(s)) return { rackIndex: r, slotIndex: s };
      }
    }
    // 满了就替换掉一袋无主填充袋
    const filler = this.bags.find((b) => b.status === 'rack' && !b.orderId);
    if (filler) {
      filler.status = 'takenByNpc';
      return { rackIndex: filler.rackIndex, slotIndex: filler.slotIndex };
    }
    return { rackIndex: 1, slotIndex: 0 };
  }

  spawnNextOrder(forcedDifficulty = null) {
    if (this.activeOrders.length >= this.orderLimit) return null;

    const slot = this.findFreeSlot();
    const { relaxed } = this.difficultyRules;
    if (!this.remainingRoommates.length) this.remainingRoommates = [...this.shiftRoommates];
    const senderIndex = Math.floor(Math.random() * this.remainingRoommates.length);
    const [sender] = this.remainingRoommates.splice(senderIndex, 1);
    const diff = relaxed ? 0 : forcedDifficulty ?? Math.min(this.deliveredCount, 2);
    const { order, targetBag, twinBagSpec } = createRoommateOrder({
      difficulty: diff,
      ...sender,
      includeTwin: !relaxed,
      rackIndex: slot.rackIndex,
      slotIndex: slot.slotIndex,
      usedTails: this.usedTails,
      eagleEye: this.hasUpgrade('eagleEye'),
      isRain: this.isRain,
    });
    order.createdAt = this.elapsed;
    this.bags.push(targetBag);
    this.activeOrders.push(order);

    // 同架追加 1 袋形似干扰袋，制造真实 1.5 秒眼力核对乐趣
    if (twinBagSpec) {
      const twinSlot = this.findFreeSlot(slot.rackIndex);
      if (twinSlot.rackIndex === slot.rackIndex) {
        this.bags.push(createBagEntity({
          rackIndex: twinSlot.rackIndex,
          slotIndex: twinSlot.slotIndex,
          ...twinBagSpec,
          orderId: null,
        }));
      }
    }

    this.onOrderSpawned?.(order, targetBag);
    return order;
  }

  refillAmbientBag() {
    const rackBags = this.bags.filter((b) => b.status === 'rack');
    if (rackBags.length >= 11) return null;
    const slot = this.findFreeSlot();
    const filler = createFillerBag(slot.rackIndex, slot.slotIndex, this.usedTails);
    this.bags.push(filler);
    return filler;
  }

  getBagById(id) {
    return this.bags.find((b) => b.id === id) ?? null;
  }

  getActiveOrderBagsOnRack() {
    const ids = new Set(this.activeOrders.map((o) => o.bagId));
    return this.bags.filter((b) => b.status === 'rack' && ids.has(b.id));
  }

  pickupBag(bagId) {
    if (this.phase !== 'playing') return { ok: false, reason: 'inactive' };
    if (this.heldBags.length >= config.rush.maxCarry) return { ok: false, reason: 'full' };
    const bag = this.getBagById(bagId);
    if (!bag || bag.status !== 'rack') return { ok: false, reason: 'missing' };
    bag.status = 'held';
    this.heldBags.push(bag);
    return { ok: true, bag, isTarget: this.activeOrders.some((o) => o.bagId === bag.id) };
  }

  dropLastBagToRack(rackIndex) {
    if (!this.heldBags.length) return null;
    const bag = this.heldBags.at(-1);
    const preferredRack = this.difficultyRules.relaxed ? bag.rackIndex : rackIndex;
    return this.returnHeldBag(bag.id, preferredRack);
  }

  returnHeldBag(id, rackIndex) {
    const heldIndex = this.heldBags.findIndex(bag => bag.id === id);
    if (heldIndex < 0) return null;
    const [bag] = this.heldBags.splice(heldIndex, 1);
    const slot = this.findFreeSlot(rackIndex);
    bag.rackIndex = slot.rackIndex;
    bag.slotIndex = slot.slotIndex;
    bag.status = 'rack';
    bag.grip = null;
    const order = this.activeOrders.find(order => order.bagId === bag.id);
    if (order && order.rackIndex !== slot.rackIndex) {
      const rack = config.arena.racks[slot.rackIndex];
      if (!order.needPhone) order.chatLine = order.chatLine.replace(order.rackShort, rack.short);
      order.rackIndex = rack.id;
      order.rackShort = rack.short;
    }
    return bag;
  }

  deliverHeldBags() {
    if (this.phase !== 'playing' || !this.heldBags.length) return null;
    const delivered = [];
    const wrong = [];
    const bagsToProcess = [...this.heldBags];
    this.heldBags = [];

    bagsToProcess.forEach((bag) => {
      const orderIdx = this.activeOrders.findIndex((o) => o.bagId === bag.id);
      if (orderIdx >= 0) {
        const order = this.activeOrders.splice(orderIdx, 1)[0];
        bag.status = 'delivered';
        this.deliveredCount += 1;
        this.combo += 1;
        this.maxCombo = Math.max(this.maxCombo, this.combo);
        const mult = Math.min(2.5, 1 + (this.combo - 1) * 0.25) * (this.act >= 3 ? 1.5 : 1);
        const pts = Math.round(config.rush.deliveryBaseScore * mult);
        const cash = Math.round(config.rush.deliveryBaseCash * (this.act >= 3 ? 2 : 1));
        this.score += pts;
        this.shiftCash += cash;
        this.remainingTime = Math.min(99, this.remainingTime + config.rush.deliveryTimeBonus);
        delivered.push({ bag, order, pts, cash });
      } else {
        bag.status = 'delivered';
        this.wrongDeliveries += 1;
        this.combo = 0;
        this.reputation = Math.max(0, this.reputation - 1);
        wrong.push({ bag });
      }
    });

    if (this.reputation <= 0) {
      this.settle('reputation');
      return { delivered, wrong, settled: true };
    }

    // 立刻补充下一波室友催单，保持零空档心流
    while (this.activeOrders.length < this.orderLimit) {
      if (!this.spawnNextOrder()) break;
    }
    if (this.difficultyRules.relaxed) wrong.forEach(() => this.refillAmbientBag());
    return { delivered, wrong, settled: false };
  }

  recordThiefBust(savedBag = null) {
    this.thievesCaught += 1;
    this.combo += 1;
    this.maxCombo = Math.max(this.maxCombo, this.combo);
    const mult = Math.min(2.5, 1 + (this.combo - 1) * 0.25);
    const pts = Math.round(config.rush.thiefBustScore * mult);
    const cash = config.rush.thiefBustCash;
    this.score += pts;
    this.shiftCash += cash;
    this.remainingTime = Math.min(99, this.remainingTime + config.rush.bustTimeBonus);
    if (savedBag && savedBag.status === 'stolen') {
      savedBag.status = 'rack';
    }
    return { pts, cash, combo: this.combo };
  }

  recordFalseAccusation() {
    this.falseAccusations += 1;
    this.combo = 0;
    this.reputation = Math.max(0, this.reputation - 1);
    if (this.reputation <= 0) {
      this.settle('reputation');
      return { settled: true };
    }
    return { settled: false, reputation: this.reputation };
  }

  recordBagStolenEscape(bag) {
    this.bagsStolen += 1;
    this.combo = 0;
    this.reputation = Math.max(0, this.reputation - 1);
    if (bag) {
      bag.status = 'takenByNpc';
      const idx = this.activeOrders.findIndex((o) => o.bagId === bag.id);
      if (idx >= 0) this.activeOrders.splice(idx, 1);
    }
    if (this.reputation <= 0) {
      this.settle('reputation');
      return { settled: true };
    }
    this.spawnNextOrder();
    return { settled: false, reputation: this.reputation };
  }

  recordCatShoo(savedBag = null) {
    this.catShooed += 1;
    this.combo += 1;
    this.maxCombo = Math.max(this.maxCombo, this.combo);
    this.score += config.rush.catShooScore;
    this.shiftCash += config.rush.catShooCash;
    if (savedBag && savedBag.status === 'stolen') savedBag.status = 'rack';
    return { pts: config.rush.catShooScore, cash: config.rush.catShooCash };
  }

  updateMovementPhysics(delta, { moving, wantSprint }) {
    const mv = config.movement;
    let sprinting = false;
    if (moving && wantSprint && !this.sprintExhausted && this.stamina > 0) {
      sprinting = true;
      this.stamina = Math.max(0, this.stamina - mv.staminaDrain * delta);
      if (this.stamina === 0) this.sprintExhausted = true;
    } else {
      this.stamina = Math.min(100, this.stamina + mv.staminaRegen * delta);
      if (this.sprintExhausted && this.stamina >= 22) this.sprintExhausted = false;
    }
    const base = sprinting ? mv.sprintSpeed : mv.maxSpeed;
    return { sprinting, targetSpeed: base * this.moveSpeedMult };
  }

  tick(delta) {
    if (this.phase !== 'playing') return null;
    this.elapsed += delta;
    this.remainingTime = Math.max(0, this.remainingTime - delta);

    if (!this.difficultyRules.relaxed) {
      const nextAct = this.elapsed >= config.rush.act3Time ? 3 : this.elapsed >= config.rush.act2Time ? 2 : 1;
      if (nextAct > this.act) {
        this.act = nextAct;
        this.isRain = this.difficultyRules.weather && this.act >= 2;
        if (this.act === 3) this.spawnNextOrder(2);
        this.onActChange?.(this.act, this.isRain);
      }
    }

    if (this.remainingTime === 0) {
      this.settle('timeup');
      return 'settled';
    }
    return null;
  }

  settle(reason = 'timeup') {
    if (this.phase === 'settled') return this.result;
    this.phase = 'settled';
    const survived = reason === 'timeup' && this.deliveredCount >= 1;
    const bonusRep = survived ? this.reputation * 120 : 0;
    const finalScore = this.score + bonusRep;
    const grade = !survived
      ? 'D'
      : finalScore >= 2400
        ? 'SSS'
        : finalScore >= 1700
          ? 'S'
          : finalScore >= 1100
            ? 'A'
            : finalScore >= 600
              ? 'B'
              : 'C';

    this.wallet += this.shiftCash;
    if (finalScore > this.bestScore) this.bestScore = finalScore;
    writeSave(this);

    this.result = {
      reason,
      survived,
      score: finalScore,
      bonusRep,
      grade,
      shiftCash: this.shiftCash,
      wallet: this.wallet,
      bestScore: this.bestScore,
      deliveredCount: this.deliveredCount,
      thievesCaught: this.thievesCaught,
      catShooed: this.catShooed,
      wrongDeliveries: this.wrongDeliveries,
      falseAccusations: this.falseAccusations,
      bagsStolen: this.bagsStolen,
      maxCombo: this.maxCombo,
      reputation: this.reputation,
    };
    return this.result;
  }
}
