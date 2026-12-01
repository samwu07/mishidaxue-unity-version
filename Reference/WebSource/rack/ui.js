import { FINGERS, HANDS } from './grip.js';
import './style.css';

const button = (action, copy, options = '') => `<button type="button" data-rack-action="${action}" ${options}>${copy}</button>`;

export class RackUI {
  constructor() {
    const root = document.createElement('section');
    root.id = 'rack-mode';
    root.className = 'rack-mode';
    root.setAttribute('aria-label', '外卖架拿取模式');
    root.hidden = true;
    root.innerHTML = `
      <div class="rack-pressure">
        <strong id="rack-pressure-title">手指压力</strong>
        <div class="rack-bars" aria-labelledby="rack-pressure-title">
          ${FINGERS.map(name => `<div class="rack-pressure-finger"><div class="rack-meter" role="img" aria-label="${name}：无压力"><i></i></div><small>${name}</small></div>`).join('')}
        </div>
      </div>
      <div class="rack-top-right">
        ${button('exit', '退出 <kbd>E / Esc</kbd>')}
      </div>
      <div class="rack-bag-labels"></div>
      <div class="rack-finger-targets">
        ${FINGERS.map((finger, i) => button('finger', '', `class="rack-finger-target" data-finger="${i}" aria-label="挂到${finger}" hidden`)).join('')}
      </div>
      <div class="rack-turn" aria-label="调整观察角度">
        ${button('up', '↑', 'aria-label="向上观察（W / ↑）"')}
        ${button('left', '←', 'aria-label="向左观察（A / ←）"')}
        ${button('down', '↓', 'aria-label="向下观察（S / ↓）"')}
        ${button('right', '→', 'aria-label="向右观察（D / →）"')}
      </div>
      <div class="rack-dock">
        <div class="rack-panel">
          <strong class="rack-title"></strong>
          <div class="rack-detail"></div>
          <div class="rack-message" role="status"></div>
          <div class="rack-tools">
            ${button('handle', '提手 A', 'data-handle="0" hidden')}
            ${button('handle', '提手 B', 'data-handle="1" hidden')}
            ${button('cancel', '取消', 'hidden')}
            ${button('return', '放回货架', 'hidden')}
            ${button('resume', '继续挂载', 'hidden')}
            ${button('discard', '取消并退出', 'hidden')}
          </div>
          <div class="rack-held" aria-label="已拿取的外卖"></div>
        </div>
      </div>
      <div class="rack-hand-controls" aria-label="选择操作手">
        ${Object.entries(HANDS).map(([side, name]) => button('hand', name, `data-hand="${side}" aria-pressed="false"`)).join('')}
      </div>`;
    this.root = root;
    this.title = root.querySelector('.rack-title');
    this.message = root.querySelector('.rack-message');
    this.detail = root.querySelector('.rack-detail');
    this.held = root.querySelector('.rack-held');
    this.worldLabels = root.querySelector('.rack-bag-labels');
    this.meters = [...root.querySelectorAll('.rack-meter')];
    this.fingers = [...root.querySelectorAll('.rack-finger-target')];
    this.labelButtons = new Map();
    document.querySelector('#game-shell').append(root);
  }

  open(rack) {
    this.root.hidden = false;
    this.title.textContent = rack.name;
    this.root.querySelector('[data-rack-action="exit"]').focus({ preventScroll: true });
  }

  close() {
    this.root.hidden = true;
    this.worldLabels.replaceChildren();
    this.labelButtons.clear();
  }

  showBag(bag) {
    this.detail.textContent = bag
      ? `${bag.platformLabel} #${bag.displayTail} · ${bag.food} · ${bag.stickerShort} · ${bag.note}`
      : '';
  }

  renderControls({ hand, draft, handle, held, confirmExit, closing }) {
    this.root.dataset.closing = String(closing);
    const pending = Boolean(draft);
    this.root.querySelectorAll('[data-hand]').forEach(el => {
      el.setAttribute('aria-pressed', String(el.dataset.hand === hand));
    });
    this.root.querySelectorAll('[data-handle]').forEach(el => {
      const index = Number(el.dataset.handle);
      const finger = draft?.grip.fingers[index];
      el.hidden = !pending || confirmExit;
      el.textContent = `提手 ${index === 0 ? 'A' : 'B'}${finger == null ? '' : ` · ${FINGERS[finger]}`}`;
      el.setAttribute('aria-pressed', String(pending && index === handle));
    });
    this.root.querySelector('[data-rack-action="cancel"]').hidden = !pending || confirmExit;
    this.root.querySelector('[data-rack-action="return"]').hidden = !draft?.held || confirmExit;
    this.root.querySelector('[data-rack-action="resume"]').hidden = !confirmExit;
    this.root.querySelector('[data-rack-action="discard"]').hidden = !confirmExit;
    this.held.replaceChildren();
    for (const bag of held) {
      const el = document.createElement('button');
      el.type = 'button';
      el.dataset.rackAction = 'held';
      el.dataset.bagId = bag.id;
      el.setAttribute('aria-pressed', String(draft?.bag.id === bag.id));
      el.textContent = `${HANDS[bag.grip?.hand] ?? '已拿取'} · #${bag.displayTail}`;
      el.title = '调整挂载或放回货架';
      this.held.append(el);
    }
  }

  pressure(hand, values) {
    this.root.querySelector('#rack-pressure-title').textContent = hand ? `${HANDS[hand]}压力` : '手指压力';
    values.forEach((pressure, i) => {
      const bar = this.meters[i];
      const level = pressure > 0.82 ? '高' : pressure > 0.42 ? '中' : pressure > 0 ? '低' : '无';
      bar.dataset.level = level;
      bar.style.setProperty('--load', Math.min(1, pressure / 1.15));
      bar.setAttribute('aria-label', `${FINGERS[i]}：${level}压力`);
    });
  }

  positionLabels(labels, selected) {
    const ids = new Set();
    for (const { bag, x, y } of labels) {
      ids.add(bag.id);
      let el = this.labelButtons.get(bag.id);
      if (!el) {
        el = document.createElement('button');
        el.type = 'button';
        el.dataset.rackAction = 'bag';
        el.dataset.bagId = bag.id;
        el.textContent = `#${bag.displayTail} · ${bag.stickerShort}`;
        el.setAttribute('aria-label', `选择外卖 ${bag.platformLabel} ${bag.displayTail} ${bag.stickerShort}`);
        this.labelButtons.set(bag.id, el);
        this.worldLabels.append(el);
      }
      el.style.left = `${x}px`;
      el.style.top = `${y}px`;
      el.setAttribute('aria-pressed', String(selected === bag.id));
    }
    for (const [id, el] of this.labelButtons) {
      if (ids.has(id)) continue;
      el.remove();
      this.labelButtons.delete(id);
    }
  }

  positionFingers(positions, valid) {
    this.fingers.forEach((el, i) => {
      const position = positions?.[i];
      el.hidden = !position;
      if (!position) return;
      const allowed = valid[i];
      el.setAttribute('aria-disabled', String(!allowed));
      el.title = allowed ? `挂到${FINGERS[i]}` : `${FINGERS[i]}超出可挂范围`;
      el.style.left = `${position.x}px`;
      el.style.top = `${position.y}px`;
    });
  }
}
