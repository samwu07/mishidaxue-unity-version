import './style.css';
import { config } from './config.js';
import { RushGame } from './game.js';
import { RushCourtyardScene } from './scene/index.js';
import { nearbyRack } from './rack/camera.js';
import { RackPickup } from './rack/index.js';
import { OpeningCinematic } from './scene/opening.js';
import { GameUI } from './ui/index.js';
import { SoundEffects } from './ui/audio.js';

const THIEF_QUOTES = [
  '大哥我拿错了别挂表白墙！！',
  '救命啊我只是帮舍友看一眼！！',
  '别吹哨了哥！袋子还你！！',
];
const INNOCENT_QUOTES = [
  '你有病吧？这是我自己点的麻辣烫！',
  '冤枉好人！我要发墙吐槽梅园 6 栋！',
  '看清楚啊哥，我拿的是我自己单！',
];

const game = new RushGame();
const sound = new SoundEffects();
const keys = new Set();
let helpOpen = false;
let lastTs = performance.now();
let elapsedVisual = 0;
let opening = null;

const ui = new GameUI(document.querySelector('#app'), {
  start: startOpening,
  canOpenPhone: () => scene.canControlCamera(),
  allowPhoneAd: () => !game.difficultyRules.relaxed,
  skipOpening: () => finishOpening(true),
  nextShift: () => beginShift(true),
  toggleCursor,
  toggleSound() {
    ui.setSound(sound.toggle());
  },
  help(visible) {
    helpOpen = visible;
    if (visible) {
      scene.exitPointerLock(true);
      keys.clear();
    } else if (game.phase === 'playing' && !ui.phoneOpen) {
      scene.lockPointer();
    }
  },
  interact: handlePrimaryInteract,
  openRack,
  dropBag: handleDropBag,
  refreshPhone: () => ui.renderPhone(game),
  onPhoneOpen() {
    scene.exitPointerLock(true);
    keys.clear();
  },
  onPhoneClose() {
    if (game.phase === 'playing' && !helpOpen) scene.lockPointer();
  },
  buyUpgrade(id) {
    const ok = game.buyUpgrade(id);
    if (ok) {
      sound.buy();
      ui.toast('装备已生效！下一班直接起飞！', 'good');
    }
    return ok;
  },
});

const scene = new RushCourtyardScene(ui.$('scene-container'));
const rackPickup = new RackPickup(game, scene, sound, () => {
  keys.clear();
  scene.freeLookPaused = false;
});
scene.onPointerLockChange = (locked) => ui.setCursorLocked(locked);
scene.onPrimaryAction = handlePrimaryInteract;
scene.canControlCamera = () => (
  game.phase === 'playing'
  && !helpOpen
  && !ui.phoneOpen
  && !rackPickup.active
  && document.body.classList.contains('started')
);

game.onOrderSpawned = (order) => {
  scene.syncBags(game);
  scene.triggerRiderDriveBy();
  sound.honk();
  if (order.needPhone) {
    ui.toast('📱 有新的催单，先看宿舍群聊里的线索。', 'warn');
  }
};

game.onActChange = (act, isRain) => {
  scene.setRain(isRain);
  if (act === 2 && isRain) {
    sound.play(420, 0.14);
    ui.showActBanner('🌧️ 第二幕 · 突发午后阵雨！', '小票受潮缺墨，认准袋色、贴纸和备注。');
  } else if (act === 3) {
    sound.schoolBell();
    ui.showActBanner('🔔 终幕 · 下课铃响 · 双单暴走！', '同时激活 2 份室友催单，送达收益翻倍！守住外卖架！');
    scene.syncBags(game);
  }
};

scene.onSceneEvent = (type, payload) => {
  if (type === 'thief-reaching') {
    sound.play(360, 0.12, 'sawtooth', 0.05);
    ui.toast('⚠️ 有人鬼祟摸向目标外卖架！快转头抓包！', 'danger');
  } else if (type === 'thief-snatched') {
    sound.wrong();
    scene.syncBags(game);
    ui.toast('🚨 外卖被小偷拎走了！趁他逃出广场前按 E 拦下！', 'danger');
  } else if (type === 'thief-escaped') {
    const res = game.recordBagStolenEscape(payload);
    scene.syncBags(game);
    sound.wrong();
    ui.toast('😱 糟了！室友的外卖被偷跑了！宿舍风评 -1 ❤️', 'danger');
    if (res.settled) finishShift();
  } else if (type === 'cat-spawn') {
    sound.meow();
    ui.toast('🐾 馋嘴大橘窜出来了！快去赶走它！', 'warn');
  } else if (type === 'cat-stole') {
    sound.meow();
    scene.syncBags(game);
    ui.toast('🐱 大橘叼走了外卖！快追上去按 E 抢回来！', 'danger');
  } else if (type === 'guard-cat-bust') {
    sound.meow();
    sound.whistle();
    scene.syncBags(game);
    ui.toast(`🥫 保安大橘立大功！咬跑小偷 +¥${payload.cash} & +5s！`, 'good');
  }
};

function startOpening(difficulty) {
  if (opening || game.phase !== 'intro') return;
  game.setDifficulty(difficulty);
  sound.unlock();
  ui.setHelp(false);
  keys.clear();
  document.body.classList.add('opening-playing');
  opening = new OpeningCinematic(scene);
  ui.$('skip-opening-btn').focus({ preventScroll: true });
}

function finishOpening(lockPointer) {
  if (!opening) return;
  opening.dispose();
  opening = null;
  document.body.classList.remove('opening-playing');
  beginShift(false, lockPointer);
}

function beginShift(advance, lockPointer = true) {
  sound.unlock();
  helpOpen = false;
  keys.clear();
  game.startShift(advance);
  scene.reset(game);
  ui.hideSettlement();
  ui.setPhoneOpen(false);
  ui.start();
  if (lockPointer) scene.lockPointer();
  else scene.freeLookPaused = false;
  sound.deliver(1);
  const { label, thiefChance } = game.difficultyRules;
  const guardTip = thiefChance[0] && game.hasUpgrade('catTreats') ? '保安大橘已就位！' : '';
  const orderTip = game.shiftRoommates.some(sender => sender.needPhone)
    ? '按 Tab 看宿舍群聊。遇到只有线索的催单，再去对应的外卖应用查订单。'
    : '按 Tab 打开手机，在宿舍群聊认准外卖，带到绿色交餐窗口。';
  const tip = guardTip + orderTip;
  ui.showActBanner(`🍱 第 ${game.shiftIndex + 1} 班 · ${label}`, tip);
}

function toggleCursor() {
  if (!scene.canControlCamera()) return;
  if (scene.pointerLocked) {
    scene.allowPointerLock = false;
    scene.exitPointerLock();
    return;
  }
  scene.allowPointerLock = true;
  scene.lockPointer(() => ui.toast('浏览器未允许锁定鼠标，请点击游戏画面重试。', 'warn'));
}

function finishShift() {
  scene.exitPointerLock(true);
  keys.clear();
  ui.showSettlement(game);
}

function currentRack() {
  return game.phase === 'playing' && !helpOpen && !ui.phoneOpen && !rackPickup.active
    ? nearbyRack(scene.player.position) : null;
}

function openRack() {
  const rack = currentRack();
  if (!rack) return false;
  keys.clear();
  scene.exitPointerLock();
  ui.$('rack-prompt').hidden = true;
  rackPickup.enter(rack);
  return true;
}

function handleDropBag() {
  if (game.phase !== 'playing' || rackPickup.active || !game.heldBags.length) return;
  const dropped = game.dropLastBagToRack(1);
  if (dropped) {
    scene.syncBags(game);
    sound.play(380, 0.08);
    ui.toast(`已把 ${dropped.platformLabel} #${dropped.displayTail} 放回货架`);
  }
}

function handlePrimaryInteract() {
  if (game.phase !== 'playing' || helpOpen || ui.phoneOpen || rackPickup.active) return;
  const target = scene.focusTarget;
  if (!target) {
    if (openRack()) return;
    if (game.heldBags.length > 0 && scene.isAtDropoff()) {
      handleDropoff();
    }
    return;
  }

  if (target.kind === 'bag') {
    openRack();
    return;
  }

  if (target.kind === 'cat') {
    const res = scene.shooCat(game);
    if (res) {
      scene.syncBags(game);
      sound.meow();
      sound.whistle();
      ui.toast(`🐱 成功赶走馋嘴大橘！护餐赏金 +¥${res.cash}`, 'good');
    }
    return;
  }

  if (target.kind === 'npc' && target.extra) {
    const res = scene.bustNpc(target.extra, game);
    if (!res) return;
    scene.syncBags(game);
    if (res.kind === 'thief-caught') {
      sound.whistle();
      const q = THIEF_QUOTES[Math.floor(Math.random() * THIEF_QUOTES.length)];
      ui.toast(`🕵️ 人赃俱获！"${q}" (+¥${res.cash} · +5s · 连击×${res.combo})`, 'good');
    } else {
      sound.wrong();
      const q = INNOCENT_QUOTES[Math.floor(Math.random() * INNOCENT_QUOTES.length)];
      ui.toast(`😬 冤枉好人！"${q}" (风评 -1 ❤️)`, 'danger');
      if (res.settled) finishShift();
    }
  }
}

function handleDropoff() {
  const res = game.deliverHeldBags();
  if (!res) return;
  scene.syncBags(game);
  if (res.delivered.length > 0) {
    sound.deliver(game.combo);
    scene.spawnBurst(scene.player.position.clone().setY(1.3), 0x4ca66d, 16);
    const totalCash = res.delivered.reduce((s, d) => s + d.cash, 0);
    const praise = res.delivered[0].order.roommate.praise;
    ui.toast(`✅ 送达成功！"${praise}" (+¥${totalCash} · +${res.delivered.length * config.rush.deliveryTimeBonus}s)`, 'good');
  }
  if (res.wrong.length > 0) {
    sound.wrong();
    scene.cameraShake = 0.25;
    ui.toast(`💀 拿错别人外卖！已被挂梅园表白墙！(风评 -${res.wrong.length} ❤️)`, 'danger');
  }
  if (res.settled) finishShift();
}

function animate(ts) {
  const dt = Math.min((ts - lastTs) / 1000, 0.05);
  lastTs = ts;
  elapsedVisual += dt;

  if (opening) {
    if (opening.update(dt, scene, sound)) finishOpening(false);
    requestAnimationFrame(animate);
    return;
  }

  if (rackPickup.active) {
    rackPickup.update(dt);
    requestAnimationFrame(animate);
    return;
  }

  const active = game.phase === 'playing' && !helpOpen && !ui.adBlocking;
  if (active) {
    const horiz = Number(keys.has('KeyD') || keys.has('ArrowRight')) - Number(keys.has('KeyA') || keys.has('ArrowLeft'));
    const vert = Number(keys.has('KeyW') || keys.has('ArrowUp')) - Number(keys.has('KeyS') || keys.has('ArrowDown'));
    const dir = (horiz || vert) && !ui.phoneOpen ? scene.getMovementDirection(horiz, vert) : scene.velocity.clone().set(0, 0, 0);
    const wantSprint = (keys.has('ShiftLeft') || keys.has('ShiftRight')) && !ui.phoneOpen;
    const { sprinting, targetSpeed } = game.updateMovementPhysics(dt, { moving: Boolean(horiz || vert) && !ui.phoneOpen, wantSprint });
    scene.movePlayer(dir, ui.phoneOpen ? 0 : horiz, dt, targetSpeed, sprinting);

    // 拎着外卖冲进宿舍绿色交餐窗即零延迟自动交付！
    if (game.heldBags.length > 0 && scene.isAtDropoff()) {
      handleDropoff();
    }

    scene.updateWorldAI(dt, elapsedVisual, game);
    if (game.tick(dt) === 'settled') {
      finishShift();
    }
  }

  scene.renderFrame(dt, elapsedVisual, game);
  ui.render(game, scene.focusTarget, currentRack());
  requestAnimationFrame(animate);
}

document.addEventListener('keydown', (e) => {
  if (opening) return;
  if (rackPickup.active) {
    rackPickup.keydown(e);
    return;
  }
  if (ui.phoneOpen && e.code !== 'Tab' && e.code !== 'Escape') return;
  if (game.phase === 'playing' && ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Space', 'Tab'].includes(e.code)) e.preventDefault();
  if (e.code === 'AltLeft' || e.code === 'AltRight') {
    e.preventDefault();
    scene.exitPointerLock(true);
    return;
  }
  if (e.code === 'Escape') {
    if (helpOpen) ui.setHelp(false);
    else if (ui.phoneOpen) ui.setPhoneOpen(false);
    else scene.exitPointerLock(true);
    return;
  }
  if (helpOpen) return;
  if (e.code === 'Tab' && !e.repeat && game.phase === 'playing') {
    ui.togglePhone();
    return;
  }
  if (ui.phoneOpen) return;
  if (e.code === 'KeyH' && !e.repeat && !e.ctrlKey && !e.altKey && !e.metaKey) {
    toggleCursor();
    return;
  }
  if (e.code === 'Space' && !e.repeat && game.phase === 'playing') {
    if (scene.jump()) sound.jump();
  }
  if (e.code === 'KeyE' && !e.repeat && !openRack()) handlePrimaryInteract();
  if (e.code === 'KeyQ' && !e.repeat) handleDropBag();
  if (game.phase === 'playing') keys.add(e.code);
});

document.addEventListener('keyup', (e) => {
  keys.delete(e.code);
  if (rackPickup.active) rackPickup.keyup(e);
  if ((e.code === 'AltLeft' || e.code === 'AltRight') && scene.canControlCamera()) {
    scene.freeLookPaused = false;
  }
});
window.addEventListener('blur', () => {
  keys.clear();
  rackPickup.keys.clear();
});

document.querySelectorAll('[data-key]').forEach((btn) => {
  btn.addEventListener('pointerdown', (e) => {
    if (helpOpen || rackPickup.active || game.phase !== 'playing') return;
    e.preventDefault();
    btn.setPointerCapture(e.pointerId);
    keys.add(btn.dataset.key);
  });
  ['pointerup', 'pointercancel', 'lostpointercapture'].forEach((n) => {
    btn.addEventListener(n, () => keys.delete(btn.dataset.key));
  });
});

if (import.meta.env.DEV || new URLSearchParams(window.location.search).has('debug')) {
  window.__takeoutDebug = { game, scene, keys, config, ui, rackPickup };
}
requestAnimationFrame(animate);
