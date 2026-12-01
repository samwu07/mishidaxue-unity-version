import assert from 'node:assert/strict';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { openGame, assertNoErrors } from './browser-helpers.mjs';

const fileUrl = pathToFileURL(resolve('校园取外卖小游戏.html')).href;
const results = [];

async function verifyDevice(name, viewport, touch) {
  const { browser, page, errors } = await openGame(`${fileUrl}?debug`, viewport, { touch, offline: true });
  try {
    if (touch) assert.equal(await page.locator('.mobile-controls').isVisible(), true);
    const startBtn = page.locator('#start-btn');
    if (touch) await startBtn.tap();
    else await startBtn.click();
    const skip = page.locator('#skip-opening-btn');
    if (touch) await skip.tap();
    else await skip.click();
    await page.waitForFunction(() => window.__takeoutDebug.game.phase === 'playing');
    await page.waitForTimeout(260);
    const hints = page.locator('.key-hints');
    assert.equal(await hints.isVisible(), !touch);
    assert.equal(await page.locator('#view-btn').count(), 0);
    if (!touch) {
      const bounds = await hints.boundingBox();
      assert.ok(bounds.x > viewport.width / 2 && bounds.y < 100);
      assert.equal(await hints.getByText('H', { exact: true }).count(), 1);
      const lockState = () => page.evaluate(() => document.pointerLockElement !== null);
      if (await lockState()) await page.keyboard.press('KeyH');
      await page.waitForFunction(() => document.pointerLockElement === null);
      await page.keyboard.press('KeyH');
      await page.waitForFunction(() => document.pointerLockElement === window.__takeoutDebug.scene.renderer.domElement);
      await page.keyboard.press('KeyH');
      await page.waitForFunction(() => document.pointerLockElement === null);

      await page.keyboard.press('KeyV');
      await page.evaluate(() => {
        const { scene } = window.__takeoutDebug;
        const canvas = scene.renderer.domElement;
        for (let i = 0; i < 24; i++) {
          canvas.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, cancelable: true }));
        }
      });
      await page.waitForFunction(() => {
        const { scene, config } = window.__takeoutDebug;
        return !scene.camera.layers.isEnabled(config.camera.selfLayer)
          && scene.camera.position.distanceTo(scene.player.position) < 2.2
          && scene.camera.fov === config.camera.fpFov.desktop;
      });
    }

    const perf = await page.evaluate(() => ({
      drawCalls: window.__takeoutDebug.scene.renderer.info.render.calls,
      programs: window.__takeoutDebug.scene.renderer.info.programs?.length ?? 0,
      overflowHidden: getComputedStyle(document.body).overflow === 'hidden',
    }));
    assert.equal(perf.overflowHidden, true);

    if (!touch) {
      await page.screenshot({ path: 'artifacts/routeC-courtyard.png' });
    }

    const ids = await page.evaluate(() => {
      const { game, scene, config } = window.__takeoutDebug;
      const order = game.activeOrders[0];
      const rack = config.arena.racks[order.rackIndex];
      scene.player.position.set(rack.x + Math.sin(rack.rotY) * 3.65, 0, rack.z + Math.cos(rack.rotY) * 3.65);
      scene.yaw = rack.rotY;
      scene.pitch = -0.08;
      return {
        target: order.bagId,
        filler: game.bags.find(bag => bag.status === 'rack' && bag.rackIndex === rack.id && !bag.orderId).id,
      };
    });
    const prompt = page.locator('#rack-prompt');
    assert.equal(await prompt.isVisible(), false);
    await page.keyboard.down('KeyW');
    await prompt.waitFor({ state: 'visible' });
    await page.keyboard.up('KeyW');

    const mode = page.locator('#rack-mode');
    const buttons = (selector) => mode.locator(selector);
    const activate = async (locator) => touch ? locator.tap() : locator.click();
    const action = name => buttons(`[data-rack-action="${name}"]`).first();
    const hand = name => buttons(`[data-hand="${name}"]`);
    const finger = index => buttons(`[data-finger="${index}"]`);
    const handle = index => buttons(`[data-handle="${index}"]`);
    const rackBag = id => buttons(`[data-rack-action="bag"][data-bag-id="${id}"]`);
    const held = id => buttons(`[data-rack-action="held"][data-bag-id="${id}"]`);
    const count = () => page.evaluate(() => window.__takeoutDebug.game.heldBags.length);
    const grip = id => page.evaluate(bagId => window.__takeoutDebug.game.getBagById(bagId).grip, id);
    async function verifyWrap(id, atRack = true) {
      const args = { id, atRack };
      await page.waitForFunction(({ id, atRack }) => {
        const { scene, rackPickup } = window.__takeoutDebug;
        const model = atRack ? rackPickup.hands.bags.get(id) : scene.carry.items.get(id)?.model;
        return model?.handles.every(loop => loop.age === 1 && loop.slide === 1 && loop.finger !== null);
      }, args);
      const wraps = await page.evaluate(({ id, atRack }) => {
        const { scene, rackPickup } = window.__takeoutDebug;
        const model = atRack ? rackPickup.hands.bags.get(id) : scene.carry.items.get(id).model;
        const hands = atRack ? rackPickup.hands.hands : scene.carry.hands;
        return model.handles.map(loop => {
          const finger = hands[loop.hand].fingers[loop.finger];
          const ring = loop.points.slice(5, 16).map(point =>
            finger.finger.worldToLocal(model.group.localToWorld(point.clone())));
          const angles = ring.map(point => Math.atan2(point.z, point.x));
          const winding = angles.slice(1).reduce((total, angle, i) =>
            total + Math.atan2(Math.sin(angle - angles[i]), Math.cos(angle - angles[i])), 0);
          return { finger: loop.finger, shaft: ring[0].y, sweep: Math.abs(winding),
            atBase: ring.every(point => point.y >= 8 && point.y < finger.joint.position.y * 0.7),
            planar: ring.every(point => Math.abs(point.y - ring[0].y) < 0.01),
            outside: ring.every(point => Math.hypot(point.x, point.z) > 3.3) };
        });
      }, args);
      assert.ok(wraps.every(wrap => wrap.atBase && wrap.planar && wrap.outside && wrap.sweep > Math.PI), JSON.stringify(wraps));
      if (wraps[0].finger === wraps[1].finger) {
        assert.ok(Math.abs(wraps[0].shaft - wraps[1].shaft) > 2.9, '同指两个提手应占不同位置');
      }
    }
    async function enter() {
      if (touch) await activate(prompt);
      else await page.keyboard.press('KeyE');
      await mode.waitFor({ state: 'visible' });
      await page.waitForFunction(() => window.__takeoutDebug.rackPickup.view.blend === 1);
    }
    async function frameBag(id) {
      await page.evaluate(bagId => {
        const { game, scene, rackPickup } = window.__takeoutDebug;
        const bag = game.getBagById(bagId);
        const { pos } = scene.slotAnchors[bag.rackIndex][bag.slotIndex];
        const view = rackPickup.view;
        const rack = view.rack;
        const x = (pos.x - rack.x) * Math.cos(rack.rotY) - (pos.z - rack.z) * Math.sin(rack.rotY);
        view.pan(x - view.panX, pos.y + 0.42 - 1.53 - view.panY);
      }, id);
      await page.waitForFunction(() => {
        const { view } = window.__takeoutDebug.rackPickup;
        return Math.abs(view.offsetX - view.panX) < 0.02 && Math.abs(view.offsetY - view.panY) < 0.02;
      });
      await rackBag(id).waitFor({ state: 'visible' });
    }
    async function exit() {
      if (touch) await activate(action('exit'));
      else await page.keyboard.press('Escape');
      await mode.waitFor({ state: 'hidden' });
    }

    // Observe the rack, then cancel a half-mounted bag without taking it.
    await enter();
    const duration = await page.evaluate(() => window.__takeoutDebug.game.remainingTime);
    assert.deepEqual(await page.evaluate(() => {
      const { rackPickup } = window.__takeoutDebug;
      return Object.values(rackPickup.hands.hands).map(hand => hand.group.visible);
    }), [false, false]);
    assert.ok(await page.evaluate(() => {
      const { camera, rack } = window.__takeoutDebug.rackPickup.view;
      return Math.hypot(camera.position.x - rack.x, camera.position.z - rack.z) < 3;
    }));
    if (!touch) {
      await hand('left').hover();
      await page.waitForFunction(() => window.__takeoutDebug.rackPickup.hands.hands.left.extension > 0.8);
      await page.mouse.move(1, 1);
      await page.waitForFunction(() => !window.__takeoutDebug.rackPickup.hands.hands.left.group.visible);
      await page.keyboard.down('ArrowRight');
      await page.waitForFunction(() => window.__takeoutDebug.rackPickup.view.panX === 1.82);
      await page.keyboard.up('ArrowRight');
      await page.keyboard.down('KeyW');
      await page.waitForFunction(() => window.__takeoutDebug.rackPickup.view.panY === 0.72);
      await page.keyboard.up('KeyW');
      assert.equal(await page.evaluate(() => window.__takeoutDebug.keys.size), 0);
    } else {
      await activate(action('left'));
      assert.ok(await page.evaluate(() => window.__takeoutDebug.rackPickup.view.panX < 0));
    }
    await frameBag(ids.filler);
    await activate(hand('left'));
    await page.waitForFunction(() => window.__takeoutDebug.rackPickup.hands.hands.left.extension > 0.80);
    if (touch) await activate(rackBag(ids.filler));
    else {
      const hit = await page.evaluate(id => {
        const { scene, rackPickup } = window.__takeoutDebug;
        const mesh = scene.bagMeshes.get(id);
        const pos = mesh.localToWorld(mesh.position.clone().set(0, 0.50, 0.26)).project(rackPickup.view.camera);
        return { x: (pos.x + 1) * innerWidth / 2, y: (1 - pos.y) * innerHeight / 2 };
      }, ids.filler);
      await page.mouse.move(hit.x, hit.y);
      await page.waitForFunction(id => window.__takeoutDebug.rackPickup.hovered?.id === id, ids.filler);
      await page.mouse.click(hit.x, hit.y);
    }
    await activate(finger(2));
    await page.waitForFunction(id => Boolean(window.__takeoutDebug.rackPickup.hands.bags.get(id)?.origin), ids.filler);
    assert.equal(await count(), 0);
    assert.notEqual(await buttons('.rack-meter').nth(2).getAttribute('data-level'), '无');
    if (touch) await activate(action('exit'));
    else await page.keyboard.press('Escape');
    await action('resume').waitFor({ state: 'visible' });
    assert.equal(await page.evaluate(() => window.__takeoutDebug.game.remainingTime), duration);
    await activate(action('discard'));
    await mode.waitFor({ state: 'hidden' });

    // Take the filler first, put both handles on one finger, then redistribute the load.
    await enter();
    await frameBag(ids.filler);
    await activate(hand('left'));
    await activate(rackBag(ids.filler));
    await activate(handle(1));
    await activate(finger(2));
    await activate(finger(2));
    assert.equal(await count(), 1);
    assert.deepEqual(await grip(ids.filler), { hand: 'left', fingers: [2, 2] });
    await verifyWrap(ids.filler);
    await rackBag(ids.filler).waitFor({ state: 'hidden' });
    await activate(handle(0));
    await activate(finger(0));
    assert.deepEqual(await grip(ids.filler), { hand: 'left', fingers: [0, 2] });
    assert.notEqual(await buttons('.rack-meter').nth(0).getAttribute('data-level'), '无');

    await activate(action('cancel'));
    await activate(hand('right'));
    await frameBag(ids.target);
    await activate(rackBag(ids.target));
    await activate(finger(1));
    await buttons('[data-finger="4"][aria-disabled="true"]').waitFor({ state: 'visible' });
    await finger(4).dispatchEvent('click');
    assert.equal(await count(), 1);
    assert.match(await mode.locator('.rack-message').textContent(), /前后两指/);
    assert.equal(await finger(3).getAttribute('aria-disabled'), 'false');
    await activate(finger(3));
    assert.deepEqual(await grip(ids.target), { hand: 'right', fingers: [1, 3] });
    assert.equal(await count(), 2);
    await verifyWrap(ids.target);
    const geometry = await page.evaluate(id => {
      const { hands } = window.__takeoutDebug.rackPickup;
      const model = hands.bags.get(id);
      const hand = hands.hands.right;
      const point = model.group.position.clone();
      const palmY = hand.belowPalm.getWorldPosition(point).y;
      const bagTop = Math.max(...[-26, 26].map(x => model.group.localToWorld(point.set(x, 27, 0)).y));
      const bagBottom = Math.min(...[-26, 26].map(x => model.group.localToWorld(point.set(x, -24, 0)).y));
      return { palmY, bagTop, bagBottom, handScale: hand.group.scale.x, bagScale: model.group.scale.x };
    }, ids.target);
    assert.ok(geometry.bagTop + 4 < geometry.palmY, '袋口应垂在手掌下方');
    assert.ok(geometry.bagBottom > 18, '袋身应完整留在画面内');
    assert.ok(geometry.handScale > (touch ? 0.83 : 1.22));
    assert.ok(geometry.bagScale > geometry.handScale);
    const occlusion = await page.evaluate(id => {
      const { rackPickup, scene } = window.__takeoutDebug;
      const { hands, view } = rackPickup;
      const hand = hands.hands.right;
      const model = hands.bags.get(id);
      const { renderer } = scene;
      const gl = renderer.getContext();
      const candidates = [];

      for (const { parts } of model.handles) {
        for (const part of parts) {
          const point = part.getWorldPosition(part.position.clone()).project(hands.camera);
          hands.raycast.setFromCamera(point, hands.camera);
          const palm = hands.raycast.intersectObject(hand.palm)[0];
          const strap = hands.raycast.intersectObject(part)[0];
          if (!palm || !strap) continue;
          const palmY = hand.mesh.worldToLocal(palm.point.clone()).y;
          if (palmY < -28 || palmY > 19) continue;
          candidates.push({
            x: Math.floor((point.x + 1) * gl.drawingBufferWidth / 2),
            y: Math.floor((point.y + 1) * gl.drawingBufferHeight / 2),
            front: palm.distance < strap.distance,
          });
        }
      }
      const render = () => {
        renderer.render(scene.scene, view.camera);
        const autoClear = renderer.autoClear;
        renderer.autoClear = false;
        renderer.clearDepth();
        renderer.render(hands.scene, hands.camera);
        renderer.autoClear = autoClear;
      };
      const pixels = () => candidates.map(({ x, y }) => {
        const rgba = new Uint8Array(4);
        gl.readPixels(x, y, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, rgba);
        return rgba.join(',');
      });
      try {
        render();
        const both = pixels();
        model.group.visible = false;
        render();
        const palmOnly = pixels();
        model.group.visible = true;
        hand.group.visible = false;
        render();
        const strapOnly = pixels();
        return {
          intersections: candidates.length,
          depthCorrect: candidates.every(candidate => candidate.front),
          occludedPixels: both.filter((pixel, i) => pixel === palmOnly[i] && pixel !== strapOnly[i]).length,
        };
      } finally {
        hand.group.visible = model.group.visible = true;
        render();
      }
    }, ids.target);
    assert.ok(occlusion.intersections > 0 && occlusion.depthCorrect, '重叠的提手段应在手掌后方');
    assert.ok(occlusion.occludedPixels > 0, '渲染中应有提手像素被手掌遮住');
    await page.screenshot({ path: `artifacts/rack-${name}.png` });

    await activate(held(ids.filler));
    await activate(action('return'));
    await frameBag(ids.filler);
    assert.equal(await count(), 1);
    assert.equal(await grip(ids.filler), null);
    await exit();

    await verifyWrap(ids.target, false);

    // Grips survive exiting and reopening. The normal movement keys and delivery still work.
    if (touch) await activate(prompt);
    else await page.keyboard.press('KeyE');
    await mode.waitFor({ state: 'visible' });
    await activate(held(ids.target));
    assert.deepEqual(await grip(ids.target), { hand: 'right', fingers: [1, 3] });
    assert.notEqual(await buttons('.rack-meter').nth(3).getAttribute('data-level'), '无');
    await exit();
    assert.equal(await page.evaluate(() => {
      const { scene, config } = window.__takeoutDebug;
      return !scene.camera.layers.isEnabled(config.camera.selfLayer) && scene.camera.position.distanceTo(scene.player.position) < 2.2;
    }), true);
    const playerPosition = () => page.evaluate(() => window.__takeoutDebug.scene.player.position.toArray());
    const beforeMove = await playerPosition();
    await page.keyboard.down('KeyS');
    await page.waitForFunction(before => {
      const player = window.__takeoutDebug.scene.player.position;
      return Math.hypot(player.x - before[0], player.z - before[2]) > 0.25;
    }, beforeMove);
    await page.keyboard.up('KeyS');

    // 2. 转身冲进背后梅园 6 栋绿色交餐窗，验证零延迟自动送达
    await page.evaluate(() => {
      window.__takeoutDebug.scene.player.position.set(0, 0, 7.2);
    });
    await page.waitForFunction(() => window.__takeoutDebug.game.deliveredCount === 1);

    // 3. 刷出小偷并验证现场抓贼 + 连击 + 赏金结算 + 黑市购买装备
    const bustAndShop = await page.evaluate(() => {
      const { game, scene, ui } = window.__takeoutDebug;
      // 强制生成一个小偷并立即抓获，测试奖励闭环
      scene.spawnNpc(game);
      let thief = scene.npcs.find((n) => n.isThief);
      if (!thief) {
        const fake = scene.createNpcMesh(true);
        fake.group.position.set(0, 0, 1);
        scene.scene.add(fake.group);
        thief = { id: 'test-thief', isThief: true, state: 'reaching', targetBagId: game.activeOrders[0].bagId, ...fake };
        scene.npcs.push(thief);
      }
      const bustRes = scene.bustNpc(thief, game);
      // 给足够跑腿费测试结算 + 黑市购买「冻干猫粮罐头」
      game.shiftCash += 36;
      game.settle('timeup');
      ui.showSettlement(game);
      const bought = game.buyUpgrade('catTreats');
      ui.renderShop(game);
      return {
        bustKind: bustRes.kind,
        delivered: game.result.deliveredCount,
        thievesCaught: game.result.thievesCaught,
        score: game.result.score,
        grade: game.result.grade,
        boughtCatGuard: bought && game.hasUpgrade('catTreats'),
      };
    });
    assert.equal(bustAndShop.bustKind, 'thief-caught');
    assert.equal(bustAndShop.delivered, 1);
    assert.equal(bustAndShop.thievesCaught, 1);
    assert.equal(bustAndShop.boughtCatGuard, true);

    if (!touch) {
      await page.waitForTimeout(260);
      await page.screenshot({ path: 'artifacts/routeC-settlement-shop.png' });
    }

    assertNoErrors(errors);
    results.push({ device: name, offline: true, touch, ...perf, ...bustAndShop, errors });
  } finally {
    await browser.close();
  }
}

const normal = await openGame(fileUrl);
try {
  assert.equal(await normal.page.evaluate(() => typeof window.__takeoutDebug), 'undefined');
  assertNoErrors(normal.errors);
} finally {
  await normal.browser.close();
}

await verifyDevice('desktop', { width: 1440, height: 900 }, false);
await verifyDevice('mobile', { width: 390, height: 844 }, true);
console.log(JSON.stringify({ mode: 'Route-C-RushCourtyard', singleFile: '校园取外卖小游戏.html', normalModeDebugHidden: true, results }, null, 2));
