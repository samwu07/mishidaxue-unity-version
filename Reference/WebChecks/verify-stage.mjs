import * as THREE from 'three';
import assert from 'node:assert/strict';
import { getCameraRelativeMovement } from '../src/scene/movement.js';
import { config } from '../src/config.js';
import { makeDay, isCorrectBag, ZONE_BY_KIND, SHOPS } from '../src/dayData.js';
import { TakeoutGame } from '../src/game.js';
import {
  openGame, startGame, finishCurrentDay, navigateTo, clickBag3D,
  rackPlan, standAtRack, unlockDoor, returnToDormDoor, assertNoErrors,
} from './browser-helpers.mjs';

const correctPositions = new Set();
const zoneHits = new Set();
for (let index = 0; index < 240; index++) {
  const day = makeDay();
  assert.equal(new Set(day.order.tail).size, 4);
  assert.equal(day.racks.length, 6);
  const bags = day.racks.flatMap((rack) => rack.bags);
  assert.equal(bags.length, 13);
  day.racks.forEach((rack) => assert.ok(rack.bags.length === 2 || rack.bags.length === 3));
  assert.equal(new Set(bags.map((bag) => bag.tail)).size, 13, 'every bag tail must be unique');
  const correctBags = bags.filter((bag) => isCorrectBag(bag, day.order));
  assert.equal(correctBags.length, 1);
  assert.equal(correctBags[0].tail, day.order.tail);
  assert.ok(day.order.hint && day.order.sticker && day.order.note);

  // 店名决定存放区：食堂店楼下、普通店校门口、品牌店外卖柜
  const expectedZone = ZONE_BY_KIND[day.order.kind];
  assert.equal(day.zoneBase, expectedZone * 2, `${day.order.shop} 应存放在第 ${expectedZone} 区的取餐点`);
  assert.equal(day.zone.kind, day.order.kind);
  assert.equal(day.zone.id, config.interaction.zones[expectedZone].id);
  zoneHits.add(day.zone.id);
  day.racks.forEach((rack, rackIndex) => {
    assert.equal(rack.sceneIndex, rackIndex);
    const rackZone = config.interaction.zones.find((zone) => zone.zoneBase <= rackIndex && rackIndex < zone.zoneBase + 2);
    assert.ok(rack.full.startsWith(rackZone.name));
    const unitLabel = rackZone.id === 'locker' ? '柜' : '架';
    assert.ok(rack.name.endsWith(unitLabel));
  });
  const correctRack = day.racks.find((rack) => rack.bags.some((bag) => isCorrectBag(bag, day.order)));
  assert.ok(correctRack.sceneIndex >= day.zoneBase && correctRack.sceneIndex < day.zoneBase + 2);

  bags.forEach((bag) => {
    assert.equal(bag.food, day.order.food);
    assert.equal(bag.name, day.order.name);
    assert.equal(bag.shop, day.order.shop);
    assert.ok(bag.sticker && typeof bag.stickerColor === 'number');
  });
  day.racks.forEach((rack, rackIndex) => {
    const bagIndex = rack.bags.findIndex((bag) => isCorrectBag(bag, day.order));
    if (bagIndex >= 0) {
      correctPositions.add(`${rackIndex}-${bagIndex}`);
      if (day.order.event.id !== 'cat') assert.equal(day.order.rackId, rack.id);
    }
  });
}
assert.equal(correctPositions.size, 18);
assert.equal(zoneHits.size, 3, '三类店名应覆盖三个存放区');
assert.deepEqual([...zoneHits].sort(), ['canteen', 'street', 'brand'].map((kind) => config.interaction.zones[ZONE_BY_KIND[kind]].id).sort());
assert.equal(new Set(SHOPS.map((shop) => shop.kind)).size, 3);


// 调试参数可强制六架中的任意一架，同时仍遵守店名分类规则。
for (let rackId = 1; rackId <= 6; rackId++) {
  for (let sample = 0; sample < 12; sample++) {
    const day = makeDay('calm', String(rackId));
    const forcedRack = day.racks.find((rack) => rack.id === rackId);
    assert.equal(forcedRack.bags.filter((bag) => isCorrectBag(bag, day.order)).length, 1);
    assert.equal(new Set(day.racks.flatMap((rack) => rack.bags).map((bag) => bag.tail)).size, 13);
  }
}

const tailOnlyDay = makeDay();
assert.equal(isCorrectBag({ tail: tailOnlyDay.order.tail, note: '完全不同的备注' }, tailOnlyDay.order), true);
assert.equal(isCorrectBag({ tail: tailOnlyDay.order.tail, note: tailOnlyDay.order.note }, tailOnlyDay.order), true);
assert.equal(isCorrectBag({ tail: '0000', note: tailOnlyDay.order.note }, tailOnlyDay.order), false);

for (const eventId of ['rain', 'cat', 'crowd', 'calm']) {
  const day = makeDay(eventId);
  assert.equal(day.order.event.id, eventId);
  const bags = day.racks.flatMap((rack) => rack.bags);
  assert.equal(bags.length, 13);
  day.racks.forEach((rack) => assert.ok(rack.bags.length === 2 || rack.bags.length === 3));
  assert.equal(new Set(bags.map((bag) => bag.tail)).size, 13);
  assert.equal(bags.filter((bag) => isCorrectBag(bag, day.order)).length, 1);
}

// 门禁：未验证不能出门，刷脸有概率失败，扫码必定通过
const doorGame = new TakeoutGame(makeDay);
doorGame.start();
assert.equal(doorGame.doorUnlocked, false);
assert.equal(doorGame.recordExit(), false, '未验证身份不应出门');
assert.equal(doorGame.trips, 0);
assert.equal(doorGame.tryFace(0.01), false, '随机数很小时刷脸应失败');
assert.equal(doorGame.doorUnlocked, false);
assert.equal(doorGame.recordExit(), false);
assert.equal(doorGame.tryFace(0.99), true, '随机数很大时刷脸应通过');
assert.equal(doorGame.doorUnlocked, true);
assert.equal(doorGame.recordExit(), true);
assert.equal(doorGame.trips, 1);
assert.equal(doorGame.isOutside, true);
assert.equal(doorGame.recordReturn().type, 'empty-return');
assert.equal(doorGame.doorUnlocked, false, '回寝后门禁应重新锁定');
assert.equal(doorGame.recordExit(), false, '重新锁定后需要再次验证');
assert.equal(doorGame.unlockByCode(), true);
assert.equal(doorGame.recordExit(), true);
assert.equal(config.rules.faceFailChance, 0.3);

const compositeGame = new TakeoutGame(makeDay);
compositeGame.start();
assert.equal(compositeGame.isDelivered, true);
const compositeBags = compositeGame.day.racks.flatMap((rack) => rack.bags);
const compositeWrongBag = compositeBags.find((bag) => bag.tail !== compositeGame.day.order.tail);
compositeGame.heldBag = compositeWrongBag;
compositeGame.unlockByCode();
compositeGame.recordExit();
assert.equal(compositeGame.recordReturn().type, 'wrong-return');
const correctBag = compositeBags.find((bag) => isCorrectBag(bag, compositeGame.day.order));
assert.equal(compositeGame.selectBag(correctBag.id).id, correctBag.id);

const statsGame = new TakeoutGame(makeDay);
statsGame.start();
const statsBags = statsGame.day.racks.flatMap((rack) => rack.bags);
statsGame.unlockByCode();
statsGame.recordExit();
statsGame.selectBag(statsBags[0].id);
statsGame.selectBag(statsBags[1].id);
statsGame.pickupSelected();
statsGame.selectBag(statsBags[2].id);
statsGame.pickupSelected();
assert.equal(statsGame.bagsViewed, 3);
assert.equal(statsGame.swaps, 1);
statsGame.putBackHeld();
assert.equal(statsGame.putBacks, 1);
assert.equal(statsGame.heldBag, null);

const scoringGame = new TakeoutGame(makeDay);
scoringGame.start();
scoringGame.unlockByCode();
scoringGame.recordExit();
scoringGame.tick(10);
config.timing.pauseWhileInspecting = true;
scoringGame.phase = 'inspecting';
scoringGame.tick(20);
assert.equal(scoringGame.elapsed, 10);
config.timing.pauseWhileInspecting = false;
scoringGame.phase = 'playing';
scoringGame.tick(5);
assert.equal(scoringGame.elapsed, 15);
scoringGame.phase = 'door';
scoringGame.tick(30);
assert.equal(scoringGame.elapsed, 15, '门禁验证期间计时必须暂停');
scoringGame.phase = 'playing';
scoringGame.heldBag = scoringGame.day.racks.flatMap((rack) => rack.bags).find((bag) => isCorrectBag(bag, scoringGame.day.order));
scoringGame.bagsViewed = 4;
scoringGame.swaps = 1;
const scoreResult = scoringGame.recordReturn();
assert.equal(scoreResult.success, true);
assert.equal(scoringGame.elapsed, 15);
assert.equal(scoreResult.base, config.scoring.correctBase);
assert.equal(scoreResult.timeBonus, config.scoring.timeBonusMax - 15 * config.scoring.timePenaltyPerSecond);
assert.equal(scoreResult.tripBonus, config.scoring.tripBonuses[0]);
assert.equal(scoreResult.score, scoreResult.base + scoreResult.timeBonus + scoreResult.tripBonus + scoreResult.freshnessBonus + scoreResult.intactBonus);
assert.equal(scoreResult.freshnessBonus, config.scoring.freshnessBonus.find((item) => 15 <= item.maximum).points);
assert.equal(scoreResult.intactBonus, config.scoring.intactBonus);
assert.equal(scoreResult.grade, config.scoring.grades.find((item) => scoreResult.score >= item.minimum).grade);
assert.ok(scoreResult.freshness);
assert.equal(scoreResult.bagsViewed, 4);
assert.equal(scoreResult.swaps, 1);

const wrongTailGame = new TakeoutGame(makeDay);
wrongTailGame.start();
wrongTailGame.trips = 2;
wrongTailGame.unlockByCode();
wrongTailGame.recordExit();
wrongTailGame.heldBag = wrongTailGame.day.racks.flatMap((rack) => rack.bags).find((bag) => bag.tail !== wrongTailGame.day.order.tail);
const wrongTailResult = wrongTailGame.recordReturn();
assert.equal(wrongTailResult.success, false);
assert.equal(wrongTailResult.score, config.scoring.wrongBagPoints);
const emptyGame = new TakeoutGame(makeDay);
emptyGame.start();
emptyGame.trips = 2;
emptyGame.unlockByCode();
emptyGame.recordExit();
const emptyResult = emptyGame.recordReturn();
assert.equal(emptyResult.success, false);
assert.equal(emptyResult.score, 0);

const camera = new THREE.PerspectiveCamera();
camera.position.set(17, 21, -24);
camera.lookAt(0, 0, 0);
camera.updateMatrixWorld();
const center = new THREE.Vector3().project(camera);
const projections = {
  W: getCameraRelativeMovement(camera, 0, 1).project(camera),
  S: getCameraRelativeMovement(camera, 0, -1).project(camera),
  A: getCameraRelativeMovement(camera, -1, 0).project(camera),
  D: getCameraRelativeMovement(camera, 1, 0).project(camera),
};
assert.ok(projections.W.y > center.y && projections.S.y < center.y);
assert.ok(projections.A.x < center.x && projections.D.x > center.x);

const { browser, page, errors } = await openGame('http://localhost:5173/?debug&event=calm&rack=3', { width: 1100, height: 700 });
try {
  await startGame(page);
  await page.waitForTimeout(900);
  const clueUI = await page.evaluate(({ threshold, selfLayer }) => {
    const { game, campus } = window.__takeoutDebug;
    return {
      tail: document.querySelector('.phone-order em').textContent === game.day.order.tail,
      hint: document.querySelector('#phone-hint').textContent === game.day.order.hint,
      event: document.querySelector('#phone-event').textContent.includes(game.day.order.event.name),
      clueRowRemoved: document.querySelector('.phone-clue') === null,
      crowdEnabled: campus.crowdCollider.enabled,
      delivered: game.isDelivered,
      head: document.querySelector('.phone-head small').textContent,
      place: document.querySelector('.chat-rule').textContent.includes('食堂店楼下'),
      inside: campus.player.position.z > threshold,
      gateBlocked: campus.gateCollider.enabled,
      unlocked: game.doorUnlocked,
      upperHidden: campus.dormUpper.visible === false,
      upperVisible: campus.dormUpper.visible,
      ceilingVisible: campus.dormCeiling.visible,
      lobbyLight: Boolean(campus.lobbyLight?.isLight),
      near: campus.camera.near,
      selfExcluded: campus.camera.layers.isEnabled(selfLayer) === false,
      eyeAligned: campus.camera.position.distanceTo(campus.eyeAnchor.getWorldPosition(campus.desiredPosition.clone())) < 1e-6,
      headOnSelfLayer: (() => {
        const head = campus.player.children.find((child) => child.isMesh && child.geometry.type === 'IcosahedronGeometry');
        return head?.layers.isEnabled(selfLayer) && head.castShadow;
      })(),
      handBagOnWorldLayer: campus.handBag.children.every((child) => child.layers.isEnabled(0)),
      selfShadow: campus.selfShadowDebug.passes > 0
        && campus.selfShadowDebug.selfLayerIncluded
        && campus.selfShadowDebug.maskRestored
        && campus.camera.layers.isEnabled(selfLayer) === false,
    };
  }, { threshold: config.interaction.exitThresholdZ, selfLayer: config.camera.selfLayer });
  assert.equal(clueUI.tail, true);
  assert.equal(clueUI.hint, true);
  assert.equal(clueUI.event, true);
  assert.equal(clueUI.clueRowRemoved, true);
  assert.equal(clueUI.crowdEnabled, false);
  assert.equal(clueUI.delivered, true);
  assert.match(clueUI.head, /已送达/);
  assert.equal(clueUI.place, true, '手机里应写明按店名分类的存放规则');
  assert.equal(clueUI.inside, true, '开局应在一楼大厅内');
  assert.equal(clueUI.gateBlocked, true, '开局闸门关闭');
  assert.equal(clueUI.unlocked, false);
  assert.equal(clueUI.upperHidden, false, '第一人称在楼内时应保留上层楼体与屋顶');
  assert.equal(clueUI.upperVisible, true);
  assert.equal(clueUI.ceilingVisible, true, '第一人称大厅应有独立天花板');
  assert.equal(clueUI.lobbyLight, true, '保留屋顶后大厅应有补充照明');
  assert.equal(clueUI.near, 0.05, '第一人称近裁剪面应为 0.05');
  assert.equal(clueUI.selfExcluded, true, '第一人称相机应剔除角色自身层');
  assert.equal(clueUI.eyeAligned, true, '第一人称相机应直接对齐眼锚');
  assert.equal(clueUI.headOnSelfLayer, true, '头部应在自身层并保留投影');
  assert.equal(clueUI.handBagOnWorldLayer, true, '手中外卖应留在世界层');
  assert.equal(clueUI.selfShadow, true, '阴影Pass应实际临时包含自身层，并在绘制后恢复主相机遮罩');

  await page.evaluate(() => window.__takeoutDebug.campus.setViewMode('overhead'));
  await page.waitForFunction(() => window.__takeoutDebug.campus.dormUpper.visible === false);
  const overhead = await page.evaluate((selfLayer) => ({
    upperVisible: window.__takeoutDebug.campus.dormUpper.visible,
    ceilingVisible: window.__takeoutDebug.campus.dormCeiling.visible,
    lampVisible: window.__takeoutDebug.campus.lobbyLamp.visible,
    selfIncluded: window.__takeoutDebug.campus.camera.layers.isEnabled(selfLayer),
  }), config.camera.selfLayer);
  assert.equal(overhead.upperVisible, false, '只有俯视模式在楼内隐藏上层');
  assert.equal(overhead.ceilingVisible, false);
  assert.equal(overhead.lampVisible, false, '隐藏天花板时吊灯也应一起隐藏');
  assert.equal(overhead.selfIncluded, true, '俯视模式应重新显示完整角色');
  await page.evaluate(() => window.__takeoutDebug.campus.setViewMode('first-person'));
  await page.waitForFunction(() => window.__takeoutDebug.campus.dormUpper.visible === true);

  const initialVisible = await page.evaluate(() => {
    const { game, campus } = window.__takeoutDebug;
    const correctIndex = game.day.racks.flatMap((rack) => rack.bags).findIndex((bag) => bag.tail === game.day.order.tail);
    return campus.bags3D[correctIndex].visible;
  });
  assert.equal(initialVisible, true);

  // 没验证身份时，往门口走也出不去
  await page.keyboard.down('KeyW');
  await page.waitForTimeout(2200);
  await page.keyboard.up('KeyW');
  const blocked = await page.evaluate(() => ({
    z: window.__takeoutDebug.campus.player.position.z,
    trips: window.__takeoutDebug.game.trips,
    outside: window.__takeoutDebug.game.isOutside,
  }));
  assert.ok(blocked.z > 18.5, `闸门关闭时不应走出楼栋（z=${blocked.z.toFixed(2)}）`);
  assert.equal(blocked.trips, 0);
  assert.equal(blocked.outside, false);

  // 长按 W 会因相机相对移动沿闸门东移，验证“出不去”后把玩家摆回闸机正前方再开门
  await page.evaluate(() => {
    const campus = window.__takeoutDebug.campus;
    campus.player.position.set(0, 0, 19.8);
    campus.updateFollowTarget();
  });
  await page.waitForFunction(() => window.__takeoutDebug.campus.isNearDoor() === true);

  // 按 E 打开手机门禁 App
  await page.keyboard.press('KeyE');
  await page.waitForFunction(() => document.querySelector('#door-modal').classList.contains('visible'));
  const doorModal = await page.evaluate(() => ({
    phase: window.__takeoutDebug.game.phase,
    elapsed: window.__takeoutDebug.game.elapsed,
    status: document.querySelector('#door-status').textContent,
    bodyDim: document.body.classList.contains('door-open'),
  }));
  assert.equal(doorModal.phase, 'door', '门禁界面应暂停计时');
  assert.equal(doorModal.bodyDim, true);
  assert.match(doorModal.status, /扫码|验证方式/);
  await page.waitForTimeout(600);
  assert.equal(await page.evaluate(() => window.__takeoutDebug.game.elapsed), doorModal.elapsed);

  // 收起手机后按 2 直接刷脸：失败可重试，全程不应打开门禁 App
  await page.keyboard.press('Escape');
  await page.waitForFunction(() => window.__takeoutDebug.game.phase === 'playing');
  await page.evaluate(() => { window.__random = Math.random; Math.random = () => 0.02; });
  await page.keyboard.press('Digit2');
  await page.waitForFunction(() => window.__takeoutDebug.game.phase === 'door');
  assert.equal(await page.locator('#door-modal').evaluate((modal) => modal.classList.contains('visible')), false);
  assert.match(await page.locator('#toast').textContent(), /正在刷脸/);
  await page.waitForFunction(() => window.__takeoutDebug.game.phase === 'playing');
  assert.match(await page.locator('#toast').textContent(), /刷脸失败/);
  assert.equal(await page.evaluate(() => window.__takeoutDebug.game.doorUnlocked), false);
  await page.evaluate(() => { Math.random = () => 0.99; });
  await page.keyboard.press('Digit2');
  await page.waitForFunction(() => window.__takeoutDebug.game.doorUnlocked === true && window.__takeoutDebug.game.phase === 'playing');
  assert.equal(await page.locator('#door-modal').evaluate((modal) => modal.classList.contains('visible')), false);
  assert.equal(await page.evaluate(() => window.__takeoutDebug.campus.gateCollider.enabled), false, '刷脸通过应开闸');
  await page.evaluate(() => { Math.random = window.__random; });

  await finishCurrentDay(page);
  const firstResult = await page.evaluate(() => ({
    viewed: document.querySelector('#final-viewed').textContent,
    swaps: document.querySelector('#final-swaps').textContent,
    displayed: Number(document.querySelector('#final-score').textContent),
    actual: window.__takeoutDebug.game.result.score,
    grade: document.querySelector('#score-grade').textContent,
    actualGrade: window.__takeoutDebug.game.result.grade,
    trips: document.querySelector('#final-trips').textContent,
  }));
  assert.match(firstResult.viewed, /袋/);
  assert.match(firstResult.swaps, /次/);
  assert.equal(firstResult.displayed, firstResult.actual);
  assert.equal(firstResult.grade, firstResult.actualGrade);
  assert.equal(firstResult.trips, '1 次');

  await page.getByRole('button', { name: '再跑一趟' }).click();
  await page.waitForTimeout(400);
  const freshDay = await page.evaluate(() => ({
    trips: window.__takeoutDebug.game.trips,
    unlocked: window.__takeoutDebug.game.doorUnlocked,
    gateBlocked: window.__takeoutDebug.campus.gateCollider.enabled,
    z: window.__takeoutDebug.campus.player.position.z,
    modal: document.querySelector('#door-modal').classList.contains('visible'),
  }));
  assert.equal(freshDay.trips, 0);
  assert.equal(freshDay.unlocked, false, '新的一天门禁重新上锁');
  assert.equal(freshDay.gateBlocked, true);
  assert.equal(freshDay.modal, false);
  assert.ok(freshDay.z > 19.5);

  // 第一人称：相机贴在头部高度、广角视野，建筑不再需要半透明淡化
  const fpView = await page.evaluate(() => ({
    eye: window.__takeoutDebug.campus.camera.position.y - window.__takeoutDebug.campus.player.position.y,
    faded: window.__takeoutDebug.campus.fadedOccluders.size,
    fov: window.__takeoutDebug.campus.camera.fov,
  }));
  assert.ok(Math.abs(fpView.eye - config.camera.eyeHeight) < 0.35, `第一人称相机应贴在头部高度（eye=${fpView.eye.toFixed(2)}）`);
  assert.equal(fpView.faded, 0, '第一人称下不应淡化建筑');
  assert.ok(fpView.fov >= 60, '第一人称应使用广角视野');
  await page.evaluate(() => {
    const campus = window.__takeoutDebug.campus;
    campus.player.position.set(0, 0, 19.8);
    campus.updateFollowTarget();
  });
  await page.waitForFunction(() => window.__takeoutDebug.campus.isNearDoor() === true);

  // 未验证时直接往外走不会计趟（闸门关着，走不出去）
  await page.keyboard.down('KeyW');
  await page.waitForTimeout(2400);
  await page.keyboard.up('KeyW');
  const stillInside = await page.evaluate(() => ({
    trips: window.__takeoutDebug.game.trips,
    outside: window.__takeoutDebug.game.isOutside,
    z: window.__takeoutDebug.campus.player.position.z,
  }));
  assert.equal(stillInside.trips, 0, '未验证身份不应自动出门');
  assert.equal(stillInside.outside, false);
  assert.ok(stillInside.z > 18.5, `闸门应挡住玩家（z=${stillInside.z.toFixed(2)}）`);

  // 相机相对移动会让玩家长按 W 时沿闸门向东偏移，验证完“走不出去”后把玩家摆回闸机正前方再开门
  await page.evaluate(() => {
    const campus = window.__takeoutDebug.campus;
    campus.player.position.set(0, 0, 19.8);
    campus.updateFollowTarget();
  });
  await page.waitForFunction(() => window.__takeoutDebug.campus.isNearDoor() === true);
  await unlockDoor(page);
  await navigateTo(page, { x: 0, z: 13.4 }, 0.7);
  const autoExit = await page.evaluate(() => ({
    trips: window.__takeoutDebug.game.trips,
    outside: window.__takeoutDebug.game.isOutside,
    elapsed: window.__takeoutDebug.game.elapsed,
    upperShown: window.__takeoutDebug.campus.dormUpper.visible,
  }));
  assert.equal(autoExit.trips, 1);
  assert.equal(autoExit.outside, true);
  assert.ok(autoExit.elapsed > 0);
  assert.equal(autoExit.upperShown, true, '出楼后楼体应恢复显示');

  await page.locator('#help-btn').click();
  await page.waitForFunction(() => document.querySelector('#help-modal').classList.contains('visible'));
  const beforeHelp = await page.evaluate(() => window.__takeoutDebug.game.elapsed);
  await page.waitForTimeout(700);
  const afterHelp = await page.evaluate(() => window.__takeoutDebug.game.elapsed);
  assert.equal(afterHelp, beforeHelp);
  await page.locator('#got-it-btn').click();
  await page.waitForFunction(() => !document.querySelector('#help-modal').classList.contains('visible'));

  const plan = await rackPlan(page);
  assert.equal(plan.sceneIndex, plan.rackIndex);
  const nudged = await standAtRack(page, plan);
  await page.keyboard.press('KeyE');
  await page.waitForFunction(() => {
    const campus = window.__takeoutDebug.campus;
    return campus.inspecting && campus.camera.position.distanceTo(campus.desiredPosition) < 0.06;
  });
  const inspectHead = await page.evaluate((selfLayer) => {
    const game = window.__takeoutDebug.game;
    return {
      rackTitle: document.querySelector('#receipt-rack').textContent === game.day.racks[game.day.racks.findIndex((r) => r.bags.some((b) => b.tail === game.day.order.tail))].full,
      tail: document.querySelector('#order-ref-tail').textContent === game.day.order.tail,
      visible: getComputedStyle(document.querySelector('#inspect-order')).display !== 'none',
      options: document.querySelectorAll('.bag-option').length,
      selfIncluded: window.__takeoutDebug.campus.camera.layers.isEnabled(selfLayer),
    };
  }, config.camera.selfLayer);
  assert.equal(inspectHead.rackTitle, true, '小票标题应显示当前取餐点全名');
  assert.equal(inspectHead.tail, true);
  assert.equal(inspectHead.visible, true);
  assert.equal(inspectHead.options, 3);
  assert.equal(inspectHead.selfIncluded, true, '检查货架时应重新显示完整角色');

  await page.keyboard.press('ArrowRight');
  await page.waitForFunction(() => window.__takeoutDebug.campus.selectedBag >= 0);
  assert.equal(await page.locator('#receipt').evaluate((el) => el.classList.contains('visible')), true);

  await clickBag3D(page, plan.wrongIndex);
  await page.getByRole('button', { name: '确认拿这袋' }).click();
  await page.waitForFunction(() => Boolean(window.__takeoutDebug.game.heldBag)
    && document.querySelector('#task-find').classList.contains('done')
    && document.querySelector('#inventory').classList.contains('visible'));
  const neutralPickup = await page.evaluate(() => ({
    toast: document.querySelector('#toast').textContent,
    taskFindDone: document.querySelector('#task-find').classList.contains('done'),
    held: Boolean(window.__takeoutDebug.game.heldBag),
    heldWrong: window.__takeoutDebug.game.heldBag.tail !== window.__takeoutDebug.game.day.order.tail,
    handBagVisible: window.__takeoutDebug.campus.handBag.visible,
    invTail: document.querySelector('#inventory').querySelector('b').textContent === (window.__takeoutDebug.game.heldBag.displayTail ?? window.__takeoutDebug.game.heldBag.tail),
    invNoteRemoved: document.querySelector('#inv-note') === null && document.querySelector('#inv-pack') === null,
    freshness: document.querySelector('#freshness').textContent.length > 0,
  }));
  assert.match(neutralPickup.toast, /已拿起这袋/);
  assert.doesNotMatch(neutralPickup.toast, /尾号正确/);
  assert.equal(neutralPickup.taskFindDone, true);
  assert.equal(neutralPickup.held, true);
  assert.equal(neutralPickup.heldWrong, true, '拿起的必须是尾号不符的袋子');
  assert.equal(neutralPickup.handBagVisible, true);
  assert.equal(neutralPickup.invTail, true);
  assert.equal(neutralPickup.invNoteRemoved, true);
  assert.equal(neutralPickup.freshness, true);

  await returnToDormDoor(page);
  await page.keyboard.press('KeyE');
  await page.waitForFunction(() => !window.__takeoutDebug.game.isOutside);
  const wrongReturn = await page.evaluate(() => ({
    trips: window.__takeoutDebug.game.trips,
    phase: window.__takeoutDebug.game.phase,
    toast: document.querySelector('#toast').textContent,
    unlocked: window.__takeoutDebug.game.doorUnlocked,
  }));
  assert.equal(wrongReturn.trips, 1);
  assert.equal(wrongReturn.phase, 'playing');
  assert.match(wrongReturn.toast, /不是你的（尾号/);
  assert.equal(wrongReturn.unlocked, false, '回寝后需要重新验证身份');
  await page.waitForFunction(() => document.querySelector('#dorm-summary').classList.contains('visible'));
  await page.getByRole('button', { name: '再次出门' }).click();
  await page.waitForFunction(() => document.querySelector('#door-modal').classList.contains('visible'));
  assert.equal(await page.evaluate(() => window.__takeoutDebug.game.phase), 'door', '再次出门要先验证');
  await unlockDoor(page);
  await navigateTo(page, { x: 0, z: 13.4 }, 0.7);
  await page.waitForFunction(() => window.__takeoutDebug.game.trips === 2 && window.__takeoutDebug.game.isOutside);
  const secondPlan = await rackPlan(page);
  await standAtRack(page, secondPlan);
  await page.keyboard.press('KeyE');
  await page.waitForFunction(() => {
    const campus = window.__takeoutDebug.campus;
    return campus.inspecting && campus.camera.position.distanceTo(campus.desiredPosition) < 0.06;
  });
  await clickBag3D(page, secondPlan.correctIndex);
  await page.getByRole('button', { name: '换成这份' }).click();
  const replaced = await page.evaluate(() => {
    const game = window.__takeoutDebug.game;
    return {
      correct: game.heldBag.tail === game.day.order.tail,
      trips: game.trips,
      swaps: game.swaps,
    };
  });
  assert.equal(replaced.correct, true);
  assert.equal(replaced.trips, 2);
  assert.ok(replaced.swaps >= 1);
  await returnToDormDoor(page);
  await page.keyboard.press('KeyE');
  await page.waitForTimeout(600);
  assert.match(await page.locator('#final-order').textContent(), /正确/);
  assert.equal(await page.locator('#final-trips').textContent(), '2 次');
  assert.match(await page.locator('#score-breakdown').textContent(), /正确取餐[\s\S]*时间奖励[\s\S]*趟数奖励/);
  const finalScore = await page.evaluate(() => ({
    displayed: Number(document.querySelector('#final-score').textContent),
    actual: window.__takeoutDebug.game.result.score,
    grade: document.querySelector('#score-grade').textContent,
    actualGrade: window.__takeoutDebug.game.result.grade,
  }));
  assert.equal(finalScore.displayed, finalScore.actual);
  assert.equal(finalScore.grade, finalScore.actualGrade);
  assertNoErrors(errors);
  console.log(JSON.stringify({
    stage: 'dorm-gate-zones',
    uniqueTails: true,
    zoneRouting: [...zoneHits].sort(),
    doorLock: true,
    faceRetry: true,
    autoExit: true,
    deliveredAtStart: true,
    neutralPickup: true,
    helpPause: true,
    keyboardSelect: true,
    handBag: true,
    processStats: true,
    rackNudged: nudged,
    playthrough: 'success',
    errors,
  }, null, 2));
} finally {
  await browser.close();
}

const rain = await openGame('http://localhost:5173/?debug&event=rain');
try {
  await startGame(rain.page);
  const rainState = await rain.page.evaluate(() => ({
    body: document.body.classList.contains('event-rain'),
    blur: getComputedStyle(document.querySelector('#receipt-note')).filter,
    event: document.querySelector('#phone-event').textContent,
  }));
  assert.equal(rainState.body, true);
  assert.match(rainState.blur, /blur/);
  assert.match(rainState.event, /阵雨/);
  assertNoErrors(rain.errors);
} finally {
  await rain.browser.close();
}

const crowd = await openGame('http://localhost:5173/?debug&event=crowd');
try {
  await startGame(crowd.page);
  const crowdState = await crowd.page.evaluate(() => ({
    enabled: window.__takeoutDebug.campus.crowdCollider.enabled,
    visible: window.__takeoutDebug.campus.crowdStall.visible,
    event: document.querySelector('#phone-event').textContent,
  }));
  assert.equal(crowdState.enabled, true);
  assert.equal(crowdState.visible, true);
  assert.match(crowdState.event, /社团招新/);
  assertNoErrors(crowd.errors);
} finally {
  await crowd.browser.close();
}
const tablet = await openGame('http://localhost:5173/?debug&event=calm&rack=5', { width: 820, height: 1180 }, { touch: true });
try {
  await startGame(tablet.page, true);
  const touchPlan = await finishCurrentDay(tablet.page, true);
  assert.equal(touchPlan.zoneId, 'locker');
  assert.match(await tablet.page.locator('#final-order').textContent(), /正确/);
  assertNoErrors(tablet.errors);
} finally {
  await tablet.browser.close();
}

const calendar = await openGame('http://localhost:5173/?debug&event=calm');
try {
  await startGame(calendar.page);
  assert.equal(await calendar.page.locator('#day-date').textContent(), '第一周周一');
  await finishCurrentDay(calendar.page);
  await calendar.page.locator('#restart-btn').click();
  await calendar.page.waitForFunction(() => document.querySelector('#day-date').textContent === '第一周周二');
  assert.equal(await calendar.page.evaluate(() => window.__takeoutDebug.game.dayIndex), 1);
  await calendar.page.evaluate(() => { window.__takeoutDebug.game.dayIndex = 13; });
  await calendar.page.waitForFunction(() => document.querySelector('#day-date').textContent === '第二周周天');
  assertNoErrors(calendar.errors);
} finally {
  await calendar.browser.close();
}

const ads = await openGame('http://localhost:5173/?debug&event=calm');
try {
  await startGame(ads.page);
  await ads.page.locator('#phone-pill').click();
  await ads.page.evaluate(() => { window.__rand = Math.random; Math.random = () => 0.5; });
  await ads.page.locator('.home-app[data-view="sms"]').click();
  assert.equal(await ads.page.evaluate(() => document.querySelector('#ad-screen').classList.contains('visible')), false);
  assert.equal(await ads.page.evaluate(() => document.querySelector('.phone-screen').dataset.view), 'sms');
  await ads.page.locator('.phone-app-sms .phone-home-btn').click();
  await ads.page.evaluate(() => { Math.random = () => 0.1; });
  await ads.page.locator('.home-app[data-view="yellow"]').click();
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').classList.contains('visible'));
  assert.equal(await ads.page.evaluate(() => document.querySelector('#ad-screen').dataset.mode), 'ad');
  // dev 下海报是 /src/ui/ads/*.webp URL，单文件构建里才内联为 data: URI，两者都算加载成功；
  // 广告屏刚显示时图片还在加载，先等 complete 再断言
  await ads.page.waitForFunction(() => {
    const img = document.querySelector('#ad-poster');
    return img.complete && img.naturalWidth > 0;
  }, {}, { timeout: 10000 });
  assert.equal(await ads.page.evaluate(() => {
    const src = document.querySelector('#ad-poster').src;
    return src.startsWith('data:') || src.includes('.webp');
  }), true);
  await ads.page.keyboard.press('KeyW');
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').dataset.mode === 'classroom');
  // 遮罩的 visibility 过渡在软件渲染下可能晚于 data-mode 落定，等按钮真正可见再断言
  await ads.page.locator('#ad-exit').waitFor({ state: 'visible' });
  assert.equal(await ads.page.locator('#ad-exit').isVisible(), true);
  await ads.page.locator('#ad-exit').click();
  await ads.page.waitForFunction(() => !document.querySelector('#ad-screen').classList.contains('visible'));
  assert.equal(await ads.page.evaluate(() => document.querySelector('.phone-screen').dataset.view), 'yellow');
  await ads.page.locator('.phone-app-yellow .phone-home-btn').click();
  await ads.page.locator('.home-app[data-view="blue"]').click();
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').classList.contains('visible'));
  await ads.page.locator('#ad-close').click();
  await ads.page.waitForFunction(() => !document.querySelector('#ad-screen').classList.contains('visible'));
  assert.equal(await ads.page.evaluate(() => document.querySelector('.phone-screen').dataset.view), 'blue');
  await ads.page.locator('.phone-app-blue .phone-home-btn').click();
  await ads.page.locator('.home-app[data-view="door"]').click();
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').classList.contains('visible'));
  await ads.page.waitForFunction(() => !document.querySelector('#ad-screen').classList.contains('visible'), {}, { timeout: 8000 });
  assert.equal(await ads.page.evaluate(() => document.querySelector('.phone-screen').dataset.view), 'door');
  await ads.page.locator('.phone-app-door .phone-home-btn').click();
  await ads.page.locator('.home-app[data-view="sms"]').click();
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').classList.contains('visible'));
  await ads.page.locator('#ad-poster').click({ position: { x: 60, y: 200 } });
  await ads.page.waitForFunction(() => document.querySelector('#ad-screen').dataset.mode === 'classroom');
  await ads.page.locator('#ad-exit').click();
  await ads.page.waitForFunction(() => !document.querySelector('#ad-screen').classList.contains('visible'));
  await ads.page.evaluate(() => { Math.random = window.__rand; });
  assertNoErrors(ads.errors);
} finally {
  await ads.browser.close();
}

const tutorial = await openGame('http://localhost:5173/?debug&tutorial');
try {
  assert.equal(await tutorial.page.locator('#skip-tutorial-btn').isVisible(), true);
  await startGame(tutorial.page);
  // D1 开局教学说明卡：暂停游戏，点按钮关闭
  await tutorial.page.waitForSelector('#tutorial-intro.visible');
  assert.equal(await tutorial.page.locator('#tutorial-intro-title').textContent(), '第 1 课 · 离开宿舍取餐');
  await tutorial.page.locator('#tutorial-intro-btn').click();
  await tutorial.page.waitForFunction(() => !document.querySelector('#tutorial-intro').classList.contains('visible'));
  const d1 = await tutorial.page.evaluate(() => {
    const g = window.__takeoutDebug.game;
    const rack = g.day.racks.find((r) => r.id === g.day.order.rackId);
    return { dayIndex: g.dayIndex, guided: g.tutorialDay.guided, face: g.tutorialDay.faceEnabled, bags: rack.bags.length, tail: g.day.order.tail, event: g.day.order.event.id };
  });
  assert.deepEqual(d1, { dayIndex: 0, guided: 'strong', face: false, bags: 1, tail: '3052', event: 'calm' });
  assert.equal(await tutorial.page.locator('#tutorial-tag').textContent(), '教学 1/3');
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.campus.tutorialMarker.visible), true);
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.campus.tutorialPillar.visible), true);
  // 阶段 1（离开宿舍前）：只保留唯一操作教学卡，其余正式 HUD 全部隐藏
  const stage1Hud = await tutorial.page.evaluate(() => {
    const visible = (sel) => {
      const el = document.querySelector(sel);
      if (!el) return false;
      const st = getComputedStyle(el);
      return st.display !== 'none' && st.visibility !== 'hidden' && Number(st.opacity) > 0;
    };
    return {
      tutorialCard: visible('#tutorial-card'),
      key: document.querySelector('#tutorial-key').textContent,
      step: document.querySelector('#tutorial-step').textContent,
      taskCard: visible('.task-card'),
      statsCard: visible('.stats-card'),
      minimap: visible('.minimap-card'),
      phone: visible('.phone-card'),
      objective: visible('#objective'),
      prompt: visible('#interaction-prompt'),
      dayStatus: visible('.day-status'),
    };
  });
  assert.deepEqual(stage1Hud, {
    tutorialCard: true,
    key: 'WASD',
    step: '离开宿舍',
    taskCard: false,
    statsCard: false,
    minimap: false,
    phone: false,
    objective: false,
    prompt: false,
    dayStatus: false,
  });
  // D1 闸门常开：门禁 App 不出现，刷脸键无效
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.game.doorUnlocked), true);
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.campus.gateCollider.enabled), false);
  await tutorial.page.keyboard.press('Digit2');
  await tutorial.page.waitForTimeout(300);
  assert.equal(await tutorial.page.evaluate(() => document.querySelector('#door-modal').classList.contains('visible')), false);
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.game.phase), 'playing');
  // 教学日无广告（即使随机数必中）· 出门后进入阶段 2（计时器 + 手机 + 地图解锁，补救次数暂不展开）
  await tutorial.page.waitForFunction(() => document.querySelector('#tutorial-step').textContent === '离开宿舍');
  await tutorial.page.evaluate(() => {
    const { campus, config } = window.__takeoutDebug;
    campus.player.position.set(config.interaction.doorPoint.x, 0, config.interaction.doorPoint.z + 1.4);
    campus.updateFollowTarget();
  });
  await tutorial.page.keyboard.press('KeyE');
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.isOutside && window.__takeoutDebug.game.trips === 1);
  assert.equal(await tutorial.page.evaluate(() => document.querySelector('#door-modal').classList.contains('visible')), false, '教学第一天不应弹出门禁 App');
  const stage2Hud = await tutorial.page.evaluate(() => ({
    z: window.__takeoutDebug.campus.player.position.z,
    stats: getComputedStyle(document.querySelector('.stats-card')).display !== 'none',
    tripsHidden: getComputedStyle(document.querySelector('#trips-block')).display === 'none',
    phone: getComputedStyle(document.querySelector('.phone-card')).display !== 'none',
    minimap: getComputedStyle(document.querySelector('.minimap-card')).display !== 'none',
    taskHidden: getComputedStyle(document.querySelector('.task-card')).display === 'none',
  }));
  assert.ok(stage2Hud.z < config.interaction.exitThresholdZ, '离开宿舍后玩家坐标应位于闸机外侧');
  assert.equal(stage2Hud.stats, true);
  assert.equal(stage2Hud.tripsHidden, true, '阶段 2 仅展示计时器，补救次数留到阶段 3');
  assert.equal(stage2Hud.phone, true);
  assert.equal(stage2Hud.minimap, true);
  assert.equal(stage2Hud.taskHidden, true);
  await tutorial.page.locator('#phone-pill').click();
  await tutorial.page.evaluate(() => { window.__rand = Math.random; Math.random = () => 0.1; });
  await tutorial.page.locator('.home-app[data-view="sms"]').click();
  assert.equal(await tutorial.page.evaluate(() => document.querySelector('#ad-screen').classList.contains('visible')), false);
  assert.equal(await tutorial.page.evaluate(() => document.querySelector('.phone-screen').dataset.view), 'sms');
  await tutorial.page.evaluate(() => { Math.random = window.__rand; window.__takeoutDebug.ui.setPhoneCollapsed(true); });
  await tutorial.page.evaluate(() => {
    const { campus } = window.__takeoutDebug;
    campus.player.position.set(-6, 0, 17.1);
    campus.updateFollowTarget();
  });
  await tutorial.page.waitForFunction(() => document.querySelector('#tutorial-step').textContent.includes('查看小票'));
  assert.equal(await tutorial.page.locator('#tutorial-key').textContent(), 'E');
  assert.equal(await tutorial.page.evaluate(() => getComputedStyle(document.querySelector('#interaction-prompt')).display), 'none', '教学期间 E 提示应合并进教学卡');
  await tutorial.page.keyboard.press('KeyE');
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.phase === 'inspecting');
  assert.equal(await tutorial.page.locator('.bag-option').count(), 1);
  await tutorial.page.locator('.bag-option').first().click();
  await tutorial.page.locator('#pickup-btn').click();
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.heldBag?.tail === '3052');
  await tutorial.page.waitForFunction(() => document.querySelector('#tutorial-step').textContent.includes('回宿舍'));
  // 阶段 3（返回宿舍）：解锁右上出门次数/补救说明，靠近门口时教学卡切换为 E 结算
  assert.equal(await tutorial.page.evaluate(() => getComputedStyle(document.querySelector('#trips-block')).display !== 'none'), true);
  await tutorial.page.evaluate(() => {
    const { campus, config } = window.__takeoutDebug;
    campus.player.position.set(config.interaction.doorPoint.x, 0, config.interaction.doorPoint.z + 1.4);
    campus.updateFollowTarget();
  });
  await tutorial.page.waitForFunction(() => document.querySelector('#tutorial-key').textContent === 'E');
  await tutorial.page.keyboard.press('KeyE');
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.phase === 'settled');
  await tutorial.page.waitForSelector('#settlement.visible');
  assert.equal(await tutorial.page.locator('#settlement-tutorial').isVisible(), true);
  assert.equal(await tutorial.page.locator('#score-grade').textContent(), 'S');
  // D2：hint 细条、3 袋不同尾号、刷脸仍禁、有地面光环无光柱
  await tutorial.page.locator('#restart-btn').click();
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.dayIndex === 1);
  await tutorial.page.waitForSelector('#tutorial-intro.visible');
  assert.equal(await tutorial.page.locator('#tutorial-intro-title').textContent(), '第 2 课 · 核对手机尾号');
  await tutorial.page.locator('#tutorial-intro-btn').click();
  const d2 = await tutorial.page.evaluate(() => {
    const g = window.__takeoutDebug.game;
    const rack = g.day.racks.find((r) => r.id === g.day.order.rackId);
    return { guided: g.tutorialDay.guided, face: g.tutorialDay.faceEnabled, tails: rack.bags.map((b) => b.tail).sort(), slim: document.querySelector('#tutorial-card').classList.contains('slim'), marker: window.__takeoutDebug.campus.tutorialMarker.visible, pillar: window.__takeoutDebug.campus.tutorialPillar.visible };
  });
  assert.deepEqual(d2, { guided: 'hint', face: false, tails: ['4826', '7319', '9103'], slim: true, marker: true, pillar: false });
  // D3：校外、陷阱袋（同贴纸近尾号）、刷脸开放、无步骤卡
  await tutorial.page.evaluate(() => window.__takeoutDebug.ui.actions.restart());
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.dayIndex === 2);
  await tutorial.page.waitForSelector('#tutorial-intro.visible');
  assert.equal(await tutorial.page.locator('#tutorial-intro-title').textContent(), '第 3 课 · 独立去校外');
  await tutorial.page.locator('#tutorial-intro-btn').click();
  const d3 = await tutorial.page.evaluate(() => {
    const g = window.__takeoutDebug.game;
    const rack = g.day.racks.find((r) => r.id === g.day.order.rackId);
    return { area: g.day.order.area, face: g.tutorialDay.faceEnabled, sameSticker: rack.bags.filter((b) => b.note === g.day.order.note).length, card: document.querySelector('#tutorial-card').classList.contains('visible') };
  });
  assert.deepEqual(d3, { area: 'outside', face: true, sameSticker: 2, card: false });
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.campus.tutorialMarker.visible), false);
  // D4：正式日，广告恢复 50%，无教学开局卡
  await tutorial.page.evaluate(() => window.__takeoutDebug.ui.actions.restart());
  await tutorial.page.waitForFunction(() => document.querySelector('#day-date').textContent === '第一周周四');
  assert.equal(await tutorial.page.evaluate(() => Boolean(window.__takeoutDebug.game.tutorialDay)), false);
  assert.equal(await tutorial.page.evaluate(() => document.querySelector('#tutorial-intro').classList.contains('visible')), false);
  await tutorial.page.locator('#phone-pill').click();
  await tutorial.page.evaluate(() => { window.__rand = Math.random; Math.random = () => 0.1; });
  await tutorial.page.locator('.home-app[data-view="yellow"]').click();
  await tutorial.page.waitForFunction(() => document.querySelector('#ad-screen').classList.contains('visible'));
  await tutorial.page.locator('#ad-close').click();
  await tutorial.page.waitForFunction(() => !window.__takeoutDebug.ui.adBlocking);
  await tutorial.page.evaluate(() => { Math.random = window.__rand; });
  // 跳过教学：首屏按钮直达第一周周四
  await tutorial.page.goto('http://localhost:5173/?debug&tutorial');
  await tutorial.page.waitForFunction(() => window.__takeoutDebug);
  await tutorial.page.locator('#skip-tutorial-btn').click();
  await tutorial.page.waitForFunction(() => window.__takeoutDebug.game.phase === 'playing');
  assert.equal(await tutorial.page.evaluate(() => window.__takeoutDebug.game.dayIndex), 3);
  await tutorial.page.waitForFunction(() => document.querySelector('#day-date').textContent === '第一周周四');
  assert.equal(await tutorial.page.locator('#day-date').textContent(), '第一周周四');
  assertNoErrors(tutorial.errors);
} finally {
  await tutorial.browser.close();
}

console.log(JSON.stringify({ events: ['rain', 'cat', 'crowd', 'calm'], zones: ['dorm', 'gate', 'locker'], door: ['code', 'face'], freshnessBonus: true, npcClue: true, calendar: '第一周周一→第二周周天', splashAd: '50%·手机内·X/5s/点击移动跳小课堂', tutorial: '前三天教学·梯度放手·禁广告·可跳过·教学徽标', verified: true }, null, 2));
