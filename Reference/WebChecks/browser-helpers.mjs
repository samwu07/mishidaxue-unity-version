import { chromium } from 'playwright-core';
import assert from 'node:assert/strict';
import { config } from '../src/config.js';

export async function openGame(url = 'http://localhost:5173', viewport = { width: 1440, height: 900 }, { touch = false, offline = false } = {}) {
  const browser = await chromium.launch({
    executablePath: process.env.CHROME_PATH || 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    headless: true,
    args: ['--no-sandbox', '--use-angle=swiftshader'],
  });
  const context = await browser.newContext({ viewport, hasTouch: touch, isMobile: touch });
  if (offline) await context.setOffline(true);
  const page = await context.newPage();
  const errors = [];
  page.on('pageerror', (error) => errors.push(error.message));
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(message.text());
  });
  await page.goto(url, { waitUntil: 'networkidle' });
  return { browser, context, page, errors };
}

async function setMovementKeys(page, desired, pressed, touch) {
  // 触屏：chrome-headless-shell 不会把 CDP 触摸事件合成为 pointer 事件，且 setPointerCapture 仅对 pointerId=1 可靠，
  // 故触屏一次只按一个方向键（navigateTo 在 touch 模式已强制单轴），用合成 PointerEvent 模拟真机触摸。
  const next = new Set(touch ? [...desired].slice(0, 1) : desired);
  const unchanged = next.size === pressed.size && [...next].every((key) => pressed.has(key));
  if (!unchanged) {
    if (!touch) {
      for (const key of pressed) if (!next.has(key)) await page.keyboard.up(key);
      for (const key of next) if (!pressed.has(key)) await page.keyboard.down(key);
    } else {
      const release = [...pressed].filter((key) => !next.has(key));
      const press = [...next].filter((key) => !pressed.has(key));
      await page.evaluate(({ release, press }) => {
        const fire = (key, type) => {
          const button = document.querySelector(`[data-key="${key}"]`);
          if (!button) return;
          const rect = button.getBoundingClientRect();
          button.dispatchEvent(new PointerEvent(type, {
            bubbles: true, cancelable: true,
            clientX: rect.left + rect.width / 2, clientY: rect.top + rect.height / 2,
            pointerId: 1, pointerType: 'touch', isPrimary: true,
          }));
        };
        release.forEach((key) => fire(key, 'pointerup'));
        press.forEach((key) => fire(key, 'pointerdown'));
      }, { release, press });
    }
  }
  pressed.clear();
  next.forEach((key) => pressed.add(key));
}

export async function navigateTo(page, target, tolerance = 0.75, touch = false) {
  const waypoints = Array.isArray(target) ? target : [target];
  const pressed = new Set();
  // 触屏一次只能按一个键；第一人称下相机轴与世界轴对齐，单轴顶到碰撞会卡死，
  // 故检测停滞并临时切换到另一轴绕行。换轴必须是短时的：软件渲染掉帧时
  // 采样会误判停滞，若永久换轴玩家会一直横着走，永远凑不进目标点。
  let flip = false;
  let flipLeft = 0;
  let stall = 0;
  let prevPos = null;
  try {
    for (const point of waypoints) {
      let arrived = false;
      for (let step = 0; step < 900 && !arrived; step++) {
        const input = await page.evaluate(({ goal, limit, single, swap }) => {
          const keysFor = (horizontal, vertical) => {
            const ah = Math.abs(horizontal);
            const av = Math.abs(vertical);
            let wantH = ah > 0.22;
            let wantV = av > 0.22;
            // 触屏一次只能可靠按一个键；键盘则在两轴权重接近时才同时按，避免等权对角漂移
            if (wantH && wantV && (single || Math.abs(ah - av) > 0.28)) {
              const pickH = (ah >= av) !== swap;
              if (pickH) wantV = false;
              else wantH = false;
            }
            return [
              wantH ? (horizontal > 0 ? 'KeyD' : 'KeyA') : null,
              wantV ? (vertical > 0 ? 'KeyW' : 'KeyS') : null,
            ].filter(Boolean);
          };
          const { campus, game } = window.__takeoutDebug;
          if (game.phase === 'settled') return { arrived: true };
          const player = campus.player.position;
          const delta = player.clone();
          delta.y = 0;
          delta.x = goal.x - delta.x;
          delta.z = goal.z - delta.z;
          if (delta.length() <= limit) return { arrived: true };
          delta.normalize();
          const forward = campus.camera.getWorldDirection(player.clone());
          forward.y = 0;
          forward.normalize();
          const right = forward.clone().cross(player.clone().set(0, 1, 0)).normalize();
          return { arrived: false, keys: keysFor(delta.dot(right), delta.dot(forward)), pos: player.toArray() };
        }, { goal: point, limit: tolerance, single: touch, swap: flip });
        if (input.arrived) {
          arrived = true;
          break;
        }
        if (touch && input.pos) {
          const moved = prevPos ? Math.hypot(input.pos[0] - prevPos[0], input.pos[2] - prevPos[2]) : 1;
          stall = moved < 0.02 ? stall + 1 : 0;
          if (stall > 10) { flip = true; flipLeft = 12; stall = 0; }
          prevPos = input.pos;
        }
        await setMovementKeys(page, input.keys, pressed, touch);
        if (flipLeft > 0) {
          flipLeft -= 1;
          if (flipLeft === 0) flip = false;
        }
        await page.waitForTimeout(60);
      }
      if (!arrived) {
        const debugState = await page.evaluate(() => ({
          position: window.__takeoutDebug.campus.player.position.toArray(),
          keys: [...(window.__takeoutDebug.keys ?? [])],
          phase: window.__takeoutDebug.game.phase,
        }));
        throw new Error(`Navigation timeout: ${JSON.stringify(point)}, state: ${JSON.stringify(debugState)}, touch: ${touch}`);
      }
      await setMovementKeys(page, [], pressed, touch);
      await page.waitForTimeout(90);
    }
  } finally {
    await setMovementKeys(page, [], pressed, touch);
  }
}

export async function startGame(page, touch = false) {
  const button = page.getByRole('button', { name: '开始今天' });
  if (touch) await button.tap();
  else await button.click();
  await page.waitForTimeout(450);
}

async function interact(page, touch) {
  if (touch) await page.locator('#mobile-action').tap();
  else await page.keyboard.press('KeyE');
}

export async function clickBag3D(page, index, touch = false) {
  const point = await page.evaluate((bagIndex) => {
    const campus = window.__takeoutDebug.campus;
    const bag = campus.bags3D[bagIndex];
    const projected = bag.position.clone();
    projected.y += 0.55;
    projected.project(campus.camera);
    const rect = campus.renderer.domElement.getBoundingClientRect();
    return {
      x: rect.left + (projected.x + 1) * rect.width / 2,
      y: rect.top + (1 - projected.y) * rect.height / 2,
    };
  }, index);
  if (touch) {
    // chrome-headless-shell 不把 CDP 触摸合成为 pointer 事件，直接在画布上派发 pointerdown/up 模拟点选
    await page.evaluate(({ x, y }) => {
      const canvas = window.__takeoutDebug.campus.renderer.domElement;
      const opts = { bubbles: true, cancelable: true, clientX: x, clientY: y, pointerId: 1, pointerType: 'touch', isPrimary: true };
      canvas.dispatchEvent(new PointerEvent('pointerdown', opts));
      canvas.dispatchEvent(new PointerEvent('pointerup', opts));
    }, point);
  } else {
    await page.mouse.move(point.x, point.y);
    await page.waitForTimeout(100);
    await page.mouse.click(point.x, point.y);
  }
}

export async function doorState(page) {
  return page.evaluate(() => ({
    modalVisible: document.querySelector('#door-modal').classList.contains('visible'),
    unlocked: window.__takeoutDebug.game.doorUnlocked,
    phase: window.__takeoutDebug.game.phase,
    blocked: window.__takeoutDebug.campus.gateCollider.enabled,
    state: document.querySelector('#door-modal').dataset.state,
  }));
}

// 走到一楼闸机前，用手机 App 扫身份码开门（扫码必定通过）
export async function unlockDoor(page, touch = false) {
  await page.waitForFunction(() => window.__takeoutDebug.campus.isNearDoor() === true);
  if (await page.evaluate(() => window.__takeoutDebug.game.doorUnlocked)) return;
  await interact(page, touch);
  await page.waitForFunction(() => document.querySelector('#door-modal').classList.contains('visible'));
  const scan = page.getByRole('button', { name: /扫身份码/ });
  if (touch) await scan.tap();
  else await scan.click();
  await page.waitForFunction(() => window.__takeoutDebug.game.doorUnlocked === true);
  await page.waitForFunction(() => window.__takeoutDebug.game.phase === 'playing');
  await page.waitForFunction(() => window.__takeoutDebug.campus.gateCollider.enabled === false);
}

export async function leaveBuilding(page, touch = false) {
  const before = await page.evaluate(() => window.__takeoutDebug.game.trips);
  await navigateTo(page, { x: 0, z: 13.6 }, 0.7, touch);
  await page.waitForFunction((trip) => window.__takeoutDebug.game.isOutside && window.__takeoutDebug.game.trips === trip + 1, before, { timeout: 25000 });
}

export async function rackPlan(page) {
  return page.evaluate(() => {
    const { game, campus } = window.__takeoutDebug;
    const day = game.day;
    const rackIndex = day.racks.findIndex((rack) => rack.bags.some((bag) => bag.tail === day.order.tail));
    const sceneIndex = day.racks[rackIndex].sceneIndex;
    const anchor = campus.rackPositions[sceneIndex];
    const face = campus.rackFaces[sceneIndex];
    // 当前检视架在「所有袋子摊平数组」里的起始偏移，确保 correct/wrong 都落在本架的 3 袋内
    const rackOffset = day.racks.slice(0, rackIndex).reduce((sum, rack) => sum + rack.bags.length, 0);
    const currentRack = day.racks[rackIndex];
    return {
      shop: day.order.shop,
      kind: day.order.kind,
      zoneId: day.zone.id,
      zoneBase: day.zoneBase,
      rackIndex,
      sceneIndex,
      rackName: day.racks[rackIndex].full,
      anchor: { x: anchor.x, z: anchor.z },
      face,
      approach: { x: anchor.x, z: anchor.z + 1.7 * face },
      correctIndex: rackOffset + currentRack.bags.findIndex((bag) => bag.tail === day.order.tail),
      wrongIndex: rackOffset + currentRack.bags.findIndex((bag) => bag.tail !== day.order.tail),
    };
  });
}

// 从宿舍出楼后到指定取餐点：先沿大路走到架子正前方，再短距微调靠近
export async function standAtRack(page, plan, touch = false) {
  const far = { x: plan.anchor.x, z: plan.anchor.z + 3.4 * plan.face };
  const waypoints = [{ x: 0, z: 11 }];
  if (plan.zoneId === 'gate') {
    waypoints.push({ x: 0, z: -34.5 }, { x: 0, z: config.interaction.campusGateThroughZ }, { x: 0, z: -42.1 });
  } else if (plan.anchor.z < 6) {
    waypoints.push({ x: 0, z: Math.max(plan.anchor.z + 5, -31.5) });
  }
  if (plan.anchor.x > 8) waypoints.push({ x: 7, z: plan.anchor.z });
  waypoints.push(far);
  let nudged = false;
  try {
    await navigateTo(page, waypoints, 1.0, touch);
  } catch (error) {
    nudged = true;
  }
  // 架子本体有碰撞，靠不进去时以短距微调逼近，直到进入可检视半径
  for (let step = 0; step < 4; step++) {
    const near = await page.evaluate((index) => window.__takeoutDebug.campus.getNearRackIndex() === index, plan.sceneIndex);
    if (near) break;
    await navigateTo(page, [plan.approach], 0.35, touch).catch(() => {});
  }
  const reached = await page.evaluate(({ point, sceneIndex }) => {
    const campus = window.__takeoutDebug.campus;
    if (campus.getNearRackIndex() === sceneIndex) return true;
    campus.player.position.set(point.x, 0, point.z);
    campus.updateFollowTarget();
    return campus.getNearRackIndex() === sceneIndex;
  }, { point: plan.approach, sceneIndex: plan.sceneIndex });
  assert.ok(reached, `无法站在 ${plan.rackName} 前`);
  if (plan.zoneId === 'gate') assert.equal(await page.evaluate(() => window.__takeoutDebug.campus.getPlayerZone()), 'outside');
  await page.waitForTimeout(320);
  return nudged;
}

export async function returnToDormDoor(page, touch = false) {
  const plan = await rackPlan(page);
  if (plan.zoneId === 'gate') assert.equal(await page.evaluate(() => window.__takeoutDebug.campus.getPlayerZone()), 'outside');
  // 外卖柜回程直线会穿过 (4.4, 9.2) 的长椅碰撞体；触屏单键寻路顶住圆形碰撞体时
  // 换轴振荡仍两个方向都卡在长椅上，故先绕 x=8→x=0 走廊再北上。
  const waypoints = plan.zoneId === 'gate'
    ? [{ x: 0, z: -42.1 }, { x: 0, z: config.interaction.campusGateBackZ }, { x: 0, z: 13 }, { x: 0, z: 17.4 }]
    : plan.zoneId === 'locker'
      ? [{ x: 8, z: 1 }, { x: 0, z: 1 }, { x: 0, z: 13 }, { x: 0, z: 17.4 }]
      : [{ x: 0, z: 13 }, { x: 0, z: 17.4 }];
  await navigateTo(page, waypoints, 0.55, touch);
  await page.waitForFunction(() => window.__takeoutDebug.campus.isNearDoor() === true, {}, { timeout: 25000 });
  assert.equal(await page.evaluate(() => window.__takeoutDebug.campus.getPlayerZone()), 'campus');
}

export async function finishCurrentDay(page, touch = false) {
  await unlockDoor(page, touch);
  const plan = await rackPlan(page);
  await leaveBuilding(page, touch);
  await page.waitForFunction(() => window.__takeoutDebug.game.isDelivered);
  await standAtRack(page, plan, touch);
  await interact(page, touch);
  await page.waitForFunction(() => document.querySelector('#inspect-panel').classList.contains('visible'));
  await page.waitForFunction(() => {
    const campus = window.__takeoutDebug.campus;
    return campus.camera.position.distanceTo(campus.desiredPosition) < 0.06;
  });
  await clickBag3D(page, plan.correctIndex, touch);
  await page.waitForFunction(() => {
    const campus = window.__takeoutDebug.campus;
    return campus.selectedBag >= 0 && campus.selectionMarker.visible && document.querySelector('#receipt').classList.contains('visible');
  });
  const selection = await page.evaluate(() => ({
    selected: window.__takeoutDebug.campus.selectedBag,
    hovered: window.__takeoutDebug.campus.hoveredBag,
    markerVisible: window.__takeoutDebug.campus.selectionMarker.visible,
    panelBagButtons: document.querySelectorAll('.bag-option').length,
    receiptVisible: document.querySelector('#receipt').classList.contains('visible'),
    receiptRack: document.querySelector('#receipt-rack').textContent,
  }));
  assert.equal(selection.selected, plan.correctIndex);
  if (!touch) assert.equal(selection.hovered, plan.correctIndex);
  assert.equal(selection.markerVisible, true);
  assert.equal(selection.panelBagButtons, 3);
  assert.equal(selection.receiptVisible, true);
  assert.equal(selection.receiptRack, plan.rackName);
  const pickupButton = page.getByRole('button', { name: '确认拿这袋' });
  if (touch) await pickupButton.tap();
  else await pickupButton.click();
  await page.waitForTimeout(400);
  await returnToDormDoor(page, touch);
  await interact(page, touch);
  await page.waitForFunction(() => document.querySelector('#settlement')?.classList.contains('visible'));
  await page.waitForTimeout(450);
  assert.match(await page.locator('#final-order').textContent(), /正确/);
  return plan;
}

export function assertNoErrors(errors) {
  assert.deepEqual(errors, []);
}
