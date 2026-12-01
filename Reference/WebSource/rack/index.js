import * as THREE from 'three';
import { config } from '../config.js';
import { RackCamera } from './camera.js';
import { FINGERS, HANDS, beginGrip, canAttachFinger, fingerPressure, isComplete } from './grip.js';
import { RackHands } from './hands.js';
import { RackUI } from './ui.js';

const lookSteps = { up: [0, 0.31], down: [0, -0.31], left: [-0.44, 0], right: [0.44, 0] };
const lookKeys = {
  ArrowUp: 'up', KeyW: 'up', ArrowDown: 'down', KeyS: 'down',
  ArrowLeft: 'left', KeyA: 'left', ArrowRight: 'right', KeyD: 'right',
};
const point = new THREE.Vector3();

export class RackPickup {
  constructor(game, scene, sound, onExit) {
    this.game = game;
    this.world = scene;
    this.sound = sound;
    this.onExit = onExit;
    this.view = new RackCamera();
    this.hands = new RackHands();
    this.ui = new RackUI();
    this.raycast = new THREE.Raycaster();
    this.keys = new Set();
    this.active = false;
    this.ui.root.addEventListener('click', event => this.click(event));
    this.ui.root.addEventListener('pointermove', event => this.hover(event));
    this.ui.root.addEventListener('pointerleave', () => {
      this.setHover(null);
      this.setPreview(null);
    });
    this.ui.root.addEventListener('focusin', event => {
      if (event.target.matches(':focus-visible')) this.setPreview(event.target.dataset.hand ?? null);
    });
    this.ui.root.addEventListener('focusout', event => {
      if (event.target.dataset.hand) this.setPreview(null);
    });
  }

  enter(rack) {
    this.rack = rack;
    this.active = true;
    this.closing = false;
    this.confirmExit = false;
    this.hand = null;
    this.previewHand = null;
    this.hands.reset();
    this.draft = null;
    this.hovered = null;
    this.handle = 0;
    this.keys.clear();
    this.view.enter(rack, this.world.camera);
    document.body.classList.add('rack-picking');
    this.ui.open(rack);
    this.show('用 WASD、方向键或屏幕箭头查看货架。点选左手或右手开始拿取。');
  }

  show(message) {
    this.ui.showBag(this.draft?.bag ?? this.hovered);
    this.ui.message.textContent = message;
    this.ui.renderControls({ ...this, held: this.game.heldBags });
    const mounts = this.mounts();
    this.pressures = {
      left: fingerPressure(mounts, 'left'),
      right: fingerPressure(mounts, 'right'),
    };
    this.renderPressure();
  }

  setPreview(hand) {
    if (this.previewHand === hand || this.closing) return;
    this.previewHand = hand;
    this.renderPressure();
  }

  renderPressure() {
    if (!this.pressures) return;
    const visible = this.previewHand ?? this.hand;
    this.ui.pressure(visible, this.pressures[visible] ?? [0, 0, 0, 0, 0]);
  }

  mounts() {
    const draftGrip = this.draft?.grip;
    const preview = draftGrip?.fingers.some(finger => finger !== null);
    const mounts = this.game.heldBags.flatMap(bag => {
      const grip = preview && bag === this.draft.bag ? draftGrip : bag.grip;
      return grip ? [{ bag, grip }] : [];
    });
    if (preview && !this.draft.held) mounts.push({ bag: this.draft.bag, grip: draftGrip });
    return mounts;
  }

  chooseHand(side) {
    if (!Object.hasOwn(HANDS, side) || side === this.hand) return;
    if (this.draft && this.draft.grip.hand !== side
      && !isComplete(this.draft.grip) && this.draft.grip.fingers.some(finger => finger !== null)) {
      this.show('请先挂完这袋，或取消本次挂载再换手。');
      return;
    }
    this.hand = side;
    this.previewHand = null;
    if (this.draft) {
      this.draft.grip = beginGrip(this.draft.bag, side);
      this.handle = 0;
    }
    this.show(this.draft ? '选择提手，再点一根手指。' : `${HANDS[side]}已伸出，选择货架上的外卖。`);
  }

  selectBag(id, held) {
    const bag = this.game.getBagById(id);
    if (!bag || (held ? bag.status !== 'held' : bag.status !== 'rack' || bag.rackIndex !== this.rack.id)) return;
    if (this.draft?.bag === bag) return;
    if (this.draft && !isComplete(this.draft.grip)) {
      this.show('请先挂完当前外卖，或取消当前挂载。');
      return;
    }
    if (!held && !this.hand) {
      this.show('先选一只手，再拿外卖。');
      return;
    }
    if (!held && this.game.heldBags.length >= config.rush.maxCarry) {
      this.show(`已经拿满 ${config.rush.maxCarry} 袋。可以调整手上的外卖，或放回一袋。`);
      return;
    }
    if (held) this.hand = bag.grip?.hand ?? this.hand ?? 'left';
    this.draft = { bag, held, grip: beginGrip(bag, this.hand) };
    this.handle = 0;
    this.show(held ? '选择要调整的提手，或把这袋放回货架。' : '点手指挂上提手 A，也可以先选提手 B。');
  }

  attach(side, finger) {
    const draft = this.draft;
    if (!draft || this.confirmExit || this.closing) return;
    if (side !== draft.grip.hand || !Number.isInteger(finger) || !FINGERS[finger]) {
      this.show('请点亮起的操作手手指。');
      return;
    }
    if (!canAttachFinger(draft.grip, this.handle, finger)) {
      this.show('另一个提手只能挂在已挂手指的前后两指内，也可以挂同一根。');
      return;
    }
    const previous = draft.grip.fingers[this.handle];
    if (!draft.held && draft.grip.fingers.every(index => index === null)) {
      const source = this.pickupOrigin(draft.bag);
      if (source) this.hands.startPickup(draft.bag.id, source);
    }
    draft.grip.fingers[this.handle] = finger;
    if (!isComplete(draft.grip)) {
      this.handle = draft.grip.fingers.indexOf(null);
      this.sound.play(520, 0.07);
      this.show(`已挂上${FINGERS[finger]}。还剩一个提手。`);
      return;
    }
    if (!draft.held) {
      const result = this.game.pickupBag(draft.bag.id);
      if (!result.ok) {
        draft.grip.fingers[this.handle] = previous;
        this.show(result.reason === 'full' ? '已达携带上限，先放回一袋。' : '这袋已经无法拿取。');
        return;
      }
      draft.held = true;
      this.world.syncBags(this.game);
      this.hovered = null;
    }
    draft.bag.grip = { hand: draft.grip.hand, fingers: [...draft.grip.fingers] };
    this.sound.grab();
    this.show('两个提手都已挂好。可以继续拿取、调整或退出。');
  }

  pickupOrigin(bag) {
    const mesh = this.world.bagMeshes.get(bag.id);
    if (!mesh) return null;
    const rect = this.ui.root.getBoundingClientRect();
    const center = mesh.localToWorld(new THREE.Vector3(0, 0.43, 0.25)).project(this.view.camera);
    const upper = mesh.localToWorld(new THREE.Vector3(0, 0.83, 0.25)).project(this.view.camera);
    const height = Math.abs(upper.y - center.y) * rect.height;
    return {
      x: THREE.MathUtils.clamp((center.x + 1) * rect.width / 2, 0, rect.width),
      y: THREE.MathUtils.clamp((center.y + 1) * rect.height / 2, 0, rect.height),
      scale: THREE.MathUtils.clamp(height / (48 * this.hands.bagScale), 0.75, 4.4),
    };
  }

  requestExit() {
    if (this.closing) return;
    if (this.draft && !isComplete(this.draft.grip)) {
      this.confirmExit = true;
      this.show('这袋还没挂好。继续挂载，或取消本次操作并退出。');
      return;
    }
    this.close();
  }

  close() {
    this.world.carryMotion.reset(this.world.player.position, this.world.yaw);
    this.world.carry.beginHandoff(this.hands);
    this.closing = true;
    this.previewHand = null;
    this.confirmExit = false;
    this.draft = null;
    this.hovered = null;
    this.keys.clear();
    this.show('正在返回角色视角…');
  }

  keydown(event) {
    if (this.closing) return;
    if (Object.hasOwn(lookKeys, event.code)) {
      event.preventDefault();
      this.keys.add(event.code);
    } else if ((event.code === 'KeyE' || event.code === 'Escape') && !event.repeat) {
      event.preventDefault();
      this.requestExit();
    }
  }

  keyup(event) {
    this.keys.delete(event.code);
  }

  click(event) {
    if (this.closing) return;
    const button = event.target.closest('button');
    const action = button?.dataset.rackAction;
    if (action === 'exit') this.requestExit();
    else if (action === 'discard') this.close();
    else if (action === 'resume') {
      this.confirmExit = false;
      this.show('继续挂上剩余的提手。');
    } else if (this.confirmExit) return;
    else if (action === 'hand') this.chooseHand(button.dataset.hand);
    else if (action === 'bag' || action === 'held') this.selectBag(button.dataset.bagId, action === 'held');
    else if (action === 'handle') {
      this.handle = Number(button.dataset.handle);
      this.show('点击操作手上的一根手指。');
    } else if (action === 'finger') this.attach(this.hand, Number(button.dataset.finger));
    else if (action === 'cancel') {
      this.draft = null;
      this.show('已取消本次选择。');
    } else if (action === 'return') {
      const bag = this.game.returnHeldBag(this.draft.bag.id, this.rack.id);
      this.draft = null;
      if (bag) this.world.syncBags(this.game);
      this.show(bag ? '已放回货架，手指压力已更新。' : '这袋已经不在手上。');
    } else if (Object.hasOwn(lookSteps, action)) this.view.pan(...lookSteps[action]);
    else if (!button && !event.target.closest('.rack-panel, .rack-pressure')) {
      const rect = this.ui.root.getBoundingClientRect();
      const finger = this.hands.hitFinger(event.clientX - rect.left, event.clientY - rect.top, rect);
      if (finger) this.attach(finger.side, finger.index);
      else {
        const bag = this.hitBag(event, rect);
        if (bag) this.selectBag(bag.id, false);
      }
    }
  }

  hover(event) {
    if (this.closing || event.pointerType === 'touch') return;
    const button = event.target.closest('button');
    this.setPreview(button?.dataset.hand ?? null);
    const bag = button?.dataset.rackAction === 'bag'
      ? this.game.getBagById(button.dataset.bagId)
      : !button && !event.target.closest('.rack-panel, .rack-pressure')
        ? this.hitBag(event, this.ui.root.getBoundingClientRect()) : null;
    this.setHover(bag);
  }

  setHover(bag) {
    if (this.hovered === bag) return;
    this.hovered = bag;
    this.ui.showBag(this.draft?.bag ?? bag);
  }

  hitBag(event, rect) {
    if (this.view.blend < 0.80) return null;
    const x = (event.clientX - rect.left) / rect.width * 2 - 1;
    const y = 1 - (event.clientY - rect.top) / rect.height * 2;
    this.raycast.setFromCamera(new THREE.Vector2(x, y), this.view.camera);
    const bodies = this.rackBags().flatMap(({ mesh }) => mesh.visible ? [mesh.userData.body] : []);
    const hit = this.raycast.intersectObjects(bodies, false)[0];
    return hit ? this.game.getBagById(hit.object.parent.userData.bagId) : null;
  }

  rackBags() {
    return this.game.bags.flatMap(bag => {
      const mesh = this.world.bagMeshes.get(bag.id);
      return bag.status === 'rack' && bag.rackIndex === this.rack.id && mesh ? [{ bag, mesh }] : [];
    });
  }

  update(delta) {
    const rect = this.ui.root.getBoundingClientRect();
    if (this.keys.size) {
      const pressed = new Set([...this.keys].map(code => lookKeys[code]));
      const step = (p, n) => Number(pressed.has(p)) - Number(pressed.has(n));
      this.view.pan(step('right', 'left') * delta * 2.5, step('up', 'down') * delta * 1.85);
    }
    const blend = this.view.update(delta, rect.width / rect.height, this.closing);
    if (this.closing && blend === 0) {
      this.active = false;
      this.hands.updateBags([]);
      this.ui.close();
      document.body.classList.remove('rack-picking');
      this.onExit();
      return;
    }

    const picked = this.draft?.bag;
    const rackBags = this.rackBags();
    const labels = [];
    for (const { bag, mesh } of rackBags) {
      mesh.visible = !(bag === picked && !this.draft.held && this.draft.grip.fingers.some(finger => finger !== null));
      const highlight = !this.closing && (bag === picked || bag === this.hovered);
      const body = mesh.userData.body.material;
      mesh.userData.highlight = highlight ? 'rack' : 0;
      body.emissive.setHex(highlight ? (bag === picked ? 0xffb84f : 0x54e1b0) : 0);
      body.emissiveIntensity = highlight ? (bag === picked ? 0.75 : 0.48) : 0;
      mesh.position.y += (mesh.userData.baseY - mesh.position.y) * Math.min(1, delta * 16);
      mesh.scale.setScalar(THREE.MathUtils.lerp(mesh.scale.x, 1, Math.min(1, delta * 16)));
      if (!mesh.visible || blend < 0.85 || this.closing) continue;
      const pos = mesh.localToWorld(point.set(0, 0.19, 0.28)).project(this.view.camera);
      if (Math.abs(pos.x) < 1 && Math.abs(pos.y) < 1 && pos.z <= 1) {
        labels.push({ bag, x: (pos.x + 1) * rect.width / 2, y: (1 - pos.y) * rect.height / 2 });
      }
    }
    this.ui.positionLabels(labels, picked?.id);
    const { renderer, scene, carry, carryMotion } = this.world;
    renderer.render(scene, this.view.camera);
    if (this.closing) {
      carry.render(renderer, delta, 0, this.game.heldBags, carryMotion);
      this.ui.positionFingers(null);
      return;
    }
    const visibleHand = this.previewHand ?? this.hand;
    const handLayout = visibleHand ?? '';
    if (this.ui.root.dataset.displayHand !== handLayout) this.ui.root.dataset.displayHand = handLayout;
    const canAttach = this.draft && this.hand && visibleHand === this.hand && !this.confirmExit && !this.closing;
    const validFingers = canAttach
      ? FINGERS.map((_, index) => canAttachFinger(this.draft.grip, this.handle, index))
      : null;
    this.hands.update(delta, rect, visibleHand, this.mounts(), this.pressures, blend);
    this.hands.render(renderer);
    const ready = canAttach && this.hands.hands[this.hand].extension > 0.78;
    this.ui.positionFingers(ready ? this.hands.fingerPositions(this.hand, rect.height) : null, validFingers);
  }
}
