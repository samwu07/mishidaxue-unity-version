import assert from 'node:assert/strict';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { openGame, assertNoErrors } from './browser-helpers.mjs';

const touch = process.env.CARRY_TOUCH === '1';
const viewport = touch ? { width: 390, height: 844 } : { width: 1280, height: 720 };
const url = pathToFileURL(resolve(process.argv[2] ?? 'dist/index.html')).href;
const { browser, page, errors } = await openGame(`${url}?debug`, viewport, { touch, offline: true });
page.setDefaultTimeout(20000);
const activate = selector => touch ? page.locator(selector).tap() : page.locator(selector).click();
const snapshot = () => page.evaluate(() => {
  const { game, scene } = window.__takeoutDebug;
  return {
    grips: game.heldBags.map(bag => ({ id: bag.id, ...bag.grip })),
    visible: Object.values(scene.carry.hands).map(hand => hand.group.visible),
  };
});

async function expectHands(left, right, count) {
  await page.waitForFunction(({ left, right, count }) => {
    const { game, scene } = window.__takeoutDebug;
    const hands = scene.carry.hands;
    return game.heldBags.length === count && scene.carry.items.size === count
      && hands.left.group.visible === left && hands.right.group.visible === right
      && hands.left.visibility === Number(left) && hands.right.visibility === Number(right);
  }, { left, right, count });
}

async function take(id, hand, fingers) {
  await page.evaluate(bagId => {
    const { game, scene, config } = window.__takeoutDebug;
    const bag = game.getBagById(bagId);
    const rack = config.arena.racks[bag.rackIndex];
    scene.player.position.set(rack.x + Math.sin(rack.rotY) * 2.35, 0, rack.z + Math.cos(rack.rotY) * 2.35);
    scene.velocity.set(0, 0, 0);
    scene.yaw = rack.rotY;
  }, id);
  await page.locator('#rack-prompt').waitFor({ state: 'visible' });
  if (touch) await activate('#rack-prompt');
  else await page.keyboard.press('KeyE');
  await page.waitForFunction(() => window.__takeoutDebug.rackPickup.view.blend === 1);
  await activate(`[data-hand="${hand}"]`);
  await page.evaluate(bagId => {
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
  await activate(`[data-rack-action="bag"][data-bag-id="${id}"]`);
  for (const finger of fingers) await activate(`[data-finger="${finger}"]`);
  await page.waitForFunction(bagId => window.__takeoutDebug.game.heldBags.some(bag => bag.id === bagId), id);
  if (touch) await activate('[data-rack-action="exit"]');
  else await page.keyboard.press('Escape');
  await page.waitForFunction(() => !window.__takeoutDebug.rackPickup.active && !window.__takeoutDebug.scene.carry.handoff);
}

async function drop() {
  if (touch) await activate('#mobile-drop');
  else await page.keyboard.press('KeyQ');
}

try {
  await activate('#start-btn');
  await activate('#skip-opening-btn');
  await expectHands(false, false, 0);

  const ids = await page.evaluate(() => {
    const { game, scene, rackPickup } = window.__takeoutDebug;
    const left = scene.carry.hands.left;
    const right = scene.carry.hands.right;
    const order = game.activeOrders[0];
    const rack = rackPickup.hands.hands.left;
    const sharedRackSkin = rack.mesh.isSkinnedMesh && rack.mesh.geometry === left.mesh.geometry
      && rack.fingers.every(finger => finger.hitTargets.length >= 2);
    return {
      target: order.bagId,
      other: game.bags.find(bag => bag.rackIndex === order.rackIndex && !bag.orderId).id,
      sharedSkin: left.mesh.isSkinnedMesh && right.mesh.isSkinnedMesh && left.mesh.geometry === right.mesh.geometry,
      bones: left.mesh.skeleton.bones.length,
      sharedRackSkin,
    };
  });
  assert.ok(ids.sharedSkin && ids.sharedRackSkin && ids.bones === 16);

  await take(ids.target, 'left', [1, 2]);
  await expectHands(true, false, 1);
  await take(ids.other, 'left', [0, 2]);
  await expectHands(true, false, 2);
  await drop();
  await expectHands(true, false, 1);
  await drop();
  await expectHands(false, false, 0);

  await take(ids.other, 'right', [2, 4]);
  await expectHands(false, true, 1);
  await take(ids.target, 'left', [1, 3]);
  await expectHands(true, true, 2);
  const frames = await page.evaluate(id => {
    const { scene } = window.__takeoutDebug;
    const item = scene.carry.items.get(id);
    const hand = scene.carry.hands.left;
    const anchors = item.grip.fingers.map((index, handle) =>
      hand.fingers[index].finger.worldToLocal(item.anchors[handle].clone()).y);
    return {
      anchors, fingers: [...item.grip.fingers],
      gripAngle: hand.fingers[1].joint.rotation.x,
      idleAngle: hand.fingers[2].joint.rotation.x,
      tensions: item.body.handles.map(handle => handle.tension),
    };
  }, ids.target);
  assert.deepEqual(frames.fingers, [1, 3]);
  assert.ok(frames.anchors.every(distance => distance > 8 && distance < 16));
  assert.ok(Math.abs(frames.gripAngle) > Math.abs(frames.idleAngle) + 0.08);
  assert.ok(frames.tensions.every(Number.isFinite));

  await page.screenshot({ path: `artifacts/fp-hands-${touch ? 'mobile' : 'desktop'}.png` });
  await page.evaluate(() => {
    window.handFadeSamples = [];
    function record() {
      const hand = window.__takeoutDebug.scene.carry.hands.left;
      window.handFadeSamples.push(hand.mesh.material.opacity);
      if (window.handFadeSamples.length < 100 && hand.group.visible) requestAnimationFrame(record);
    }
    requestAnimationFrame(record);
  });
  await drop();
  await expectHands(false, true, 1);
  const fade = await page.evaluate(() => window.handFadeSamples);
  assert.ok(fade.some(opacity => opacity > 0 && opacity < 1), 'outgoing hand should fade');
  assert.deepEqual((await snapshot()).grips, [{ id: ids.other, hand: 'right', fingers: [2, 4] }]);

  await drop();
  await expectHands(false, false, 0);
  await page.screenshot({ path: `artifacts/fp-empty-${touch ? 'mobile' : 'desktop'}.png` });
  assertNoErrors(errors);
  console.log(`第一人称手部验收通过 · ${touch ? '触屏' : '桌面'} · 连续模型、左右手分别显示、同手两袋、放回、重拿和渐隐`);
} finally {
  await browser.close();
}
