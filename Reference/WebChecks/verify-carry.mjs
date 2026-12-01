import assert from 'node:assert/strict';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { openGame, assertNoErrors } from './browser-helpers.mjs';

const filename = process.argv[2] ?? 'dist/index.html';
const stage = process.argv[3] ?? 'all';
const url = pathToFileURL(resolve(filename)).href;
const touch = process.env.CARRY_TOUCH === '1';
const viewport = touch ? { width: 390, height: 844 } : { width: 1280, height: 720 };
const { browser, page, errors } = await openGame(`${url}?debug`, viewport, { offline: true, touch });
page.setDefaultTimeout(20000);
const tap = selector => touch ? page.locator(selector).tap() : page.locator(selector).click();
const run = (fn, args) => page.evaluate(fn, args);

try {
  await tap('#start-btn');
  await tap('#skip-opening-btn');
  const ids = await run(() => {
    const { scene, game, config } = window.__takeoutDebug;
    const order = game.activeOrders[0];
    const rack = config.arena.racks[order.rackIndex];
    scene.player.position.set(rack.x + Math.sin(rack.rotY) * 2.35, 0, rack.z + Math.cos(rack.rotY) * 2.35);
    scene.yaw = rack.rotY;
    return [order.bagId, game.bags.find(bag => bag.rackIndex === rack.id && !bag.orderId).id];
  });
  if (touch) await tap('#rack-prompt');
  else await page.keyboard.press('KeyE');
  await page.waitForFunction(() => window.__takeoutDebug.rackPickup.view.blend === 1);
  for (const [i, hand] of ['left', 'right'].entries()) {
    const id = ids[i];
    if (i) await tap('[data-rack-action="cancel"]');
    await tap(`[data-hand="${hand}"]`);
    await run((bagId) => {
      const { rackPickup, scene, game } = window.__takeoutDebug;
      const bag = game.getBagById(bagId);
      const rack = rackPickup.view.rack;
      const pos = scene.slotAnchors[bag.rackIndex][bag.slotIndex].pos;
      const localX = (pos.x - rack.x) * Math.cos(rack.rotY) - (pos.z - rack.z) * Math.sin(rack.rotY);
      rackPickup.view.pan(localX - rackPickup.view.panX, pos.y + 0.42 - 1.53 - rackPickup.view.panY);
    }, id);
    await page.waitForFunction(() => {
      const view = window.__takeoutDebug.rackPickup.view;
      return Math.abs(view.offsetX - view.panX) < 0.02 && Math.abs(view.offsetY - view.panY) < 0.02;
    });
    await tap(`[data-rack-action="bag"][data-bag-id="${id}"]`);
    await tap(`[data-finger="${i}"]`);
    await tap(`[data-finger="${i + 2}"]`);
  }
  await page.waitForFunction(id => window.__takeoutDebug.rackPickup.hands.bags.has(id), ids[1]);
  const rackPose = await run(id => window.__takeoutDebug.rackPickup.hands.bags.get(id).group.position.toArray(), ids[1]);
  if (touch) await tap('[data-rack-action="exit"]');
  else await page.keyboard.press('Escape');
  await page.waitForFunction(() => !window.__takeoutDebug.rackPickup.active);
  await page.waitForFunction(() => !window.__takeoutDebug.scene.carry.handoff);
  const carried = await run(() => {
    const { game, scene } = window.__takeoutDebug;
    return {
      items: [...scene.carry.items.values()].map(item => ({
        id: item.bag.id, side: item.grip.hand, fingers: item.handles.map(handle => handle.finger),
        y: item.model.group.position.y, yPalm: scene.carry.hands[item.grip.hand].group.position.y,
        independent: item.model.group.parent === scene.carry.scene,
      })),
      fingers: Object.values(scene.carry.hands).map(hand => hand.fingers.length),
      ids: game.heldBags.map(bag => bag.id),
    };
  });
  assert.deepEqual(carried.ids, ids);
  assert.deepEqual(carried.fingers, [5, 5]);
  assert.deepEqual(carried.items.map(({ id, side, fingers }) => ({ id, side, fingers })), [
    { id: ids[0], side: 'left', fingers: [0, 2] },
    { id: ids[1], side: 'right', fingers: [1, 3] },
  ]);
  assert.ok(carried.items.every(item => item.independent && item.y > 8 && item.y < item.yPalm), JSON.stringify(carried));
  assert.ok(rackPose.every(Number.isFinite));
  console.log('1 · 第一人称双手、独立外卖模型与挂载继承通过');
  if (stage !== 'display') {
    const handRange = () => run(async () => {
      const { scene } = window.__takeoutDebug;
      const values = [];
      for (let i = 0; i < 24; i++) {
        await new Promise(requestAnimationFrame);
        values.push(scene.carry.hands.right.group.position.y);
      }
      return Math.max(...values) - Math.min(...values);
    });
    const reposition = () => run(() => {
      const { scene, game } = window.__takeoutDebug;
      scene.player.position.set(10.6, 0, 6.4);
      scene.velocity.set(0, 0, 0);
      scene.yaw = 0;
      game.stamina = 100;
      scene.carryMotion.reset(scene.player.position, scene.yaw);
    });
    await reposition();
    const still = await handRange();
    await page.keyboard.down('KeyW');
    await page.waitForFunction(() => window.__takeoutDebug.scene.carryMotion.speed > 4);
    const walk = await handRange();
    await page.keyboard.up('KeyW');
    await reposition();
    await page.keyboard.down('ShiftLeft');
    await page.keyboard.down('KeyW');
    await page.waitForFunction(() => window.__takeoutDebug.scene.carryMotion.run > 0.65);
    const runRange = await handRange();
    await page.keyboard.up('KeyW');
    await page.keyboard.up('ShiftLeft');
    assert.ok(still < 2 && walk > still + 2 && runRange > walk + 3, JSON.stringify({ still, walk, runRange }));
    console.log('2 · 静止、行走和奔跑手部动作通过', { still, walk, run: runRange });
  }
  if (!['display', 'motion'].includes(stage)) {
    const result = await run(async ids => {
      const { scene } = window.__takeoutDebug;
      scene.player.position.set(10.6, 0, 5.5);
      scene.velocity.set(0, 0, 0);
      scene.carryMotion.reset(scene.player.position, scene.yaw);
      for (let i = 0; i < 65; i++) await new Promise(requestAnimationFrame);
      const [left, right] = ids.map(id => scene.carry.items.get(id));
      const quiet = left.body.velocity.length();
      const leftBefore = left.body.position.clone();
      const rightBefore = right.body.position.clone();
      left.body.velocity.x += 100;
      await new Promise(resolve => setTimeout(resolve, 250));
      const result = {
        quiet,
        leftDelta: left.body.position.distanceTo(leftBefore),
        rightDelta: right.body.position.distanceTo(rightBefore),
        restraints: [...scene.carry.items.values()].map(item => item.body.handles.map((handle, i) => {
          const rim = item.mounts[i].clone().multiply(item.scale).applyQuaternion(item.body.rotation).add(item.body.position);
          const hook = item.model.group.localToWorld(item.model.handles[i].tip.clone());
          return { id: handle.id, finger: handle.finger, tension: handle.tension,
            stretch: item.anchors[i].distanceTo(rim) / handle.restLength,
            hookError: hook.distanceTo(item.anchors[i]) };
        })),
      };
      return result;
    }, ids);
    assert.ok(result.quiet < 12 && result.leftDelta > 6 && result.rightDelta < 6, JSON.stringify(result));
    for (const [i, straps] of result.restraints.entries()) {
      assert.deepEqual(straps.map(strap => strap.id), ['front', 'back']);
      assert.deepEqual(straps.map(strap => strap.finger), [i, i + 2]);
      assert.ok(straps.every(strap => Number.isFinite(strap.tension) && strap.stretch < 1.46 && strap.hookError < 5));
      assert.ok(straps.some(strap => strap.tension > 0));
    }
    console.log('3 · 两个独立提手、袋体惯性和约束通过');
  }
  if (['inertia', 'collision', 'camera', 'all'].includes(stage)) {
    await run(() => {
      const { scene } = window.__takeoutDebug;
      scene.player.position.set(10.6, 0, 6.4);
      scene.velocity.set(0, 0, 0);
      scene.yaw = 0;
      scene.carryMotion.reset(scene.player.position, scene.yaw);
    });
    await page.keyboard.down('KeyW');
    await page.waitForFunction(() => window.__takeoutDebug.scene.carry.physics.inertia.z > 28);
    await page.waitForFunction(() => window.__takeoutDebug.scene.carryMotion.speed > 4.5);
    await page.keyboard.up('KeyW');
    await page.waitForFunction(() => window.__takeoutDebug.scene.carry.physics.inertia.z < -25);
    const brakeSpeed = await run(id => Math.abs(window.__takeoutDebug.scene.carry.items.get(id).body.velocity.z), ids[0]);
    assert.ok(brakeSpeed > 1, brakeSpeed);
    await run(() => { window.__takeoutDebug.scene.yaw += 0.52; });
    await page.waitForFunction(() => window.__takeoutDebug.scene.carry.physics.inertia.x > 22);
    await page.waitForFunction(() => window.__takeoutDebug.scene.carry.physics.inertia.length() < 2);
    console.log('4 · 真实移动输入下的加速、急停与转向惯性通过');
  }
  if (['collision', 'camera', 'all'].includes(stage)) {
    const result = await run(async ids => {
      const { scene, game } = window.__takeoutDebug;
      const bag = game.getBagById(ids[1]);
      const originalGrip = bag.grip;
      bag.grip = { hand: 'left', fingers: [1, 3] };
      for (let i = 0; i < 8; i++) await new Promise(requestAnimationFrame);
      const [a, b] = ids.map(id => scene.carry.items.get(id));
      const anchor = a.target.clone();
      a.body.position.copy(anchor);
      a.body.position.x -= 16;
      b.body.position.copy(anchor);
      b.body.position.x += 16;
      a.body.velocity.set(40, 0, 0);
      b.body.velocity.set(-40, 0, 0);
      let contacts = 0;
      let separation = 0;
      for (let i = 0; i < 14; i++) {
        await new Promise(requestAnimationFrame);
        contacts += scene.carry.physics.contacts;
        separation = Math.max(separation, a.body.position.distanceTo(b.body.position));
      }
      const maxSpeed = Math.max(a.body.velocity.length(), b.body.velocity.length());
      bag.grip = originalGrip;
      return { contacts, separation, maxSpeed };
    }, ids);
    assert.ok(result.contacts > 0 && result.separation > 35 && result.maxSpeed < 260, JSON.stringify(result));
    console.log('5 · 同一只手的两个袋体产生接触并分离通过');
  }
  if (['camera', 'all'].includes(stage)) {
    await run(() => {
      const { scene } = window.__takeoutDebug;
      scene.player.position.set(10.6, 0, 6.4);
      scene.velocity.set(0, 0, 0);
      scene.yaw = 0;
      scene.carryMotion.reset(scene.player.position, scene.yaw);
      scene.headMotion.reset();
    });
    await page.waitForFunction(() => window.__takeoutDebug.scene.headMotion.offset.length() < 0.002);
    const cameraDelta = await run(async id => {
      const { scene } = window.__takeoutDebug;
      for (let i = 0; i < 5; i++) await new Promise(requestAnimationFrame);
      const start = scene.camera.position.clone();
      scene.carry.items.get(id).body.velocity.set(180, -35, 40);
      for (let i = 0; i < 10; i++) await new Promise(requestAnimationFrame);
      return scene.camera.position.distanceTo(start);
    }, ids[0]);
    assert.ok(cameraDelta < 0.003, cameraDelta);
    await page.keyboard.down('KeyW');
    await page.waitForFunction(() => window.__takeoutDebug.scene.headMotion.offset.length() > 0.005);
    await page.keyboard.up('KeyW');
    console.log('6 · 头部起伏与袋体晃动解耦通过');
  }
  if (stage === 'all') {
    const composition = await run(() => {
      const { scene } = window.__takeoutDebug;
      const { camera, hands, items } = scene.carry;
      return {
        height: camera.top,
        palms: Object.values(hands).map(hand => hand.group.position.y),
        bagTops: [...items.values()].map(item => item.body.position.y + item.body.bounds.y),
        bagDepths: [...items.values()].map(item => item.palmDepth - item.body.position.z - item.body.bounds.z),
      };
    });
    assert.ok(composition.palms.every(y => y < composition.height * 0.43));
    assert.ok(composition.bagTops.every(y => y < composition.height * 0.44 && y > 30), JSON.stringify(composition));
    assert.ok(composition.bagDepths.every(depth => depth >= 10 * (touch ? 0.69 : 1.10)));
    await page.screenshot({ path: `artifacts/carry-${touch ? 'mobile' : 'desktop'}.png` });
    await page.keyboard.press('KeyV');
    const state = await run(() => {
      const { game, scene, config } = window.__takeoutDebug;
      return {
        firstPerson: !scene.camera.layers.isEnabled(config.camera.selfLayer),
        rendered: scene.carry.items.size,
        held: game.heldBags.length,
      };
    });
    assert.deepEqual(state, { firstPerson: true, rendered: 2, held: 2 });
    console.log('7 · 构图、比例和袋身稳定性通过');
  }
  assertNoErrors(errors);
} finally {
  await browser.close();
}
