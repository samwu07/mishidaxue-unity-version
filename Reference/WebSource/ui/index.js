import { DIFFICULTIES, UPGRADES, config } from '../config.js';
import { formatTime, runnerTitle } from '../game.js';
import { icons } from './icons.js';
import { gameTemplate } from './template.js';
import adPoster1 from './ads/ad1.webp';
import adPoster2 from './ads/ad2.webp';
import adPoster3 from './ads/ad3.webp';
import adClassroom from './ads/classroom.webp';

const PHONE_APPS = { chat: '宿舍群聊', yellow: '小黄外卖', blue: '小蓝外卖' };

const AD_POSTERS = [adPoster1, adPoster2, adPoster3];
const AD_MOVE_KEYS = new Set(['KeyW', 'KeyA', 'KeyS', 'KeyD', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight']);

export class GameUI {
  constructor(root, actions) {
    this.actions = actions;
    this._els = Object.create(null);
    this._cache = Object.create(null);
    this.toastTimer = 0;
    this.bannerTimer = 0;
    this.phoneOpen = false;
    this.phoneApp = 'home';
    this.phoneAdAttempted = false;
    this.adMode = '';
    this.adTimer = 0;
    root.innerHTML = gameTemplate;
    this.bindEvents();
    this.bindAd();
  }

  $(id) {
    return this._els[id] || (this._els[id] = document.getElementById(id));
  }

  setText(id, val) {
    const k = `t:${id}`;
    if (this._cache[k] === val) return;
    this._cache[k] = val;
    const el = this.$(id);
    if (el) el.textContent = val;
  }

  setClass(id, cls, on) {
    const f = Boolean(on);
    const k = `c:${id}:${cls}`;
    if (this._cache[k] === f) return;
    this._cache[k] = f;
    const el = this.$(id);
    if (el) el.classList.toggle(cls, f);
  }

  bindEvents() {
    const difficulty = this.$('intro').querySelector('.difficulty-select');
    difficulty.addEventListener('change', (event) => {
      this.setText('difficulty-description', DIFFICULTIES[event.target.value].description);
    });
    this.$('start-btn').addEventListener('click', () => {
      this.actions.start(difficulty.querySelector(':checked').value);
    });
    this.$('skip-opening-btn').addEventListener('click', () => this.actions.skipOpening());
    this.$('next-shift-btn').addEventListener('click', () => this.actions.nextShift());
    this.$('help-btn').addEventListener('click', () => this.setHelp(true));
    this.$('close-help').addEventListener('click', () => this.setHelp(false));
    this.$('got-it-btn').addEventListener('click', () => this.setHelp(false));
    this.$('help-modal').addEventListener('click', (e) => {
      if (e.target === this.$('help-modal')) this.setHelp(false);
    });
    this.$('sound-btn').addEventListener('click', () => this.actions.toggleSound());
    this.$('cursor-btn').addEventListener('click', () => this.actions.toggleCursor());
    this.$('open-phone-btn').addEventListener('click', () => this.togglePhone());
    this.$('close-phone-btn').addEventListener('click', () => this.setPhoneOpen(false));
    this.$('phone-home-btn').addEventListener('click', () => this.setPhoneApp('home'));
    this.$('mobile-action').addEventListener('click', () => this.actions.interact());
    this.$('rack-prompt').addEventListener('click', () => this.actions.openRack());
    this.$('mobile-drop').addEventListener('click', () => this.actions.dropBag());

    this.$('phone-home').addEventListener('click', (event) => {
      const button = event.target.closest('[data-phone-app]');
      if (button) this.setPhoneApp(button.dataset.phoneApp);
    });
  }

  bindAd() {
    this.$('ad-classroom').src = adClassroom;
    this.adKeyHandler = (e) => {
      if (this.adMode === 'ad' && AD_MOVE_KEYS.has(e.code)) this.jumpToClassroom();
    };
    this.$('ad-close').addEventListener('click', (e) => {
      e.stopPropagation();
      this.closeAd();
    });
    this.$('ad-exit').addEventListener('click', (e) => {
      e.stopPropagation();
      this.closeAd();
    });
    this.$('ad-screen').addEventListener('pointerdown', (e) => {
      if (e.target.closest('#ad-close') || e.target.closest('#ad-exit')) return;
      if (this.adMode === 'ad') this.jumpToClassroom();
    });
  }

  get adBlocking() {
    return this.adMode !== '';
  }

  showAd() {
    this.$('ad-poster').src = AD_POSTERS[Math.floor(Math.random() * AD_POSTERS.length)];
    this.adMode = 'ad';
    const sc = this.$('ad-screen');
    sc.dataset.mode = 'ad';
    sc.classList.add('visible');
    sc.setAttribute('aria-hidden', 'false');
    window.addEventListener('keydown', this.adKeyHandler);
    this.adTimer = window.setTimeout(() => this.closeAd(), config.ad.autoCloseSeconds * 1000);
  }

  jumpToClassroom() {
    if (this.adMode !== 'ad') return;
    window.clearTimeout(this.adTimer);
    this.adMode = 'classroom';
    this.$('ad-screen').dataset.mode = 'classroom';
  }

  closeAd() {
    if (!this.adMode) return;
    window.clearTimeout(this.adTimer);
    window.removeEventListener('keydown', this.adKeyHandler);
    this.adMode = '';
    const sc = this.$('ad-screen');
    sc.classList.remove('visible');
    sc.setAttribute('aria-hidden', 'true');
  }

  togglePhone() {
    this.setPhoneOpen(!this.phoneOpen);
  }

  setPhoneOpen(open) {
    if (open === this.phoneOpen || (open && !this.actions.canOpenPhone())) return;
    this.phoneOpen = open;
    this.phoneAdAttempted = false;
    this.$('open-phone-btn').setAttribute('aria-expanded', String(open));
    this.$('phone-overlay').classList.toggle('hidden', !open);
    document.body.classList.toggle('phone-open', open);
    this.setPhoneApp('home');
    if (open) {
      this.actions.onPhoneOpen?.();
    } else {
      this.closeAd();
      this.actions.onPhoneClose?.();
    }
  }

  setPhoneApp(app) {
    const home = app === 'home';
    const previous = this.phoneApp;
    this.phoneApp = app;
    this.$('phone-home').classList.toggle('hidden', !home);
    this.$('phone-page').classList.toggle('hidden', home);
    this.$('phone-screen').classList.toggle('at-home', home);
    const body = this.$('phone-body');
    body.replaceChildren();
    body.scrollTop = 0;
    this._cache.phoneKey = null;

    if (!this.phoneOpen) return;
    if (home) {
      const target = this.$('phone-home').querySelector(`[data-phone-app="${previous}"]`)
        ?? this.$('phone-home').querySelector('button');
      target.focus({ preventScroll: true });
      return;
    }
    this.setText('phone-app-title', PHONE_APPS[app]);
    this.actions.refreshPhone();
    this.$('phone-home-btn').focus({ preventScroll: true });
    if (app !== 'chat' && !this.phoneAdAttempted) {
      this.phoneAdAttempted = true;
      if (this.actions.allowPhoneAd() && Math.random() < config.ad.chance) this.showAd();
    }
  }

  renderPhone(game) {
    if (!this.phoneOpen || this.phoneApp === 'home') return;
    const chat = this.phoneApp === 'chat';
    const orders = chat ? game.activeOrders
      : game.activeOrders.filter(o => o.phoneApp === this.phoneApp || o.phoneApp === 'kraft');
    const key = orders.map(o => `${o.id}:${o.rackIndex}`).join('|');
    if (this._cache.phoneKey === key) return;
    this._cache.phoneKey = key;
    const body = this.$('phone-body');
    if (chat) {
      this.renderOrders(body, orders);
      return;
    }
    if (!orders.length) {
      body.innerHTML = '<div class="phone-empty">当前平台暂无催单。</div>';
      return;
    }
    body.innerHTML = orders.map((o) => `
      <div class="phone-order-card">
        <div class="poc-top"><b>${o.shop} · ${o.food}</b><span>${o.rackShort}</span></div>
        <div class="poc-tail">完整尾号 <em>#${o.tail}</em></div>
        <div class="poc-tags"><i>${o.platformLabel}</i><i>${o.sticker}</i><i>${o.note}</i></div>
        <small>下单人：${o.roommate.name}</small>
      </div>
    `).join('');
  }

  start() {
    this.$('intro').classList.add('hidden');
    document.body.classList.add('started');
  }

  showActBanner(title, sub) {
    window.clearTimeout(this.bannerTimer);
    this.$('act-title').textContent = title;
    this.$('act-sub').textContent = sub;
    this.$('act-banner').classList.add('visible');
    this.bannerTimer = window.setTimeout(() => this.$('act-banner').classList.remove('visible'), 3200);
  }

  toast(message, tone = 'normal') {
    window.clearTimeout(this.toastTimer);
    const el = this.$('drama-toast');
    el.textContent = message;
    el.dataset.tone = tone;
    el.classList.add('visible');
    this.toastTimer = window.setTimeout(() => el.classList.remove('visible'), 2400);
  }

  renderOrders(body, orders) {
    if (!orders.length) {
      body.innerHTML = '<div class="order-empty">等待下一位室友下单…</div>';
      return;
    }
    body.innerHTML = orders.map((o) => `
      <div class="order-card" data-platform="${o.platform}">
        <div class="oc-head">
          <span class="oc-avatar" style="background:${o.roommate.color}">${o.roommate.avatar}</span>
          <b>${o.roommate.name}</b>
          <em class="oc-tail">${o.needPhone ? '查订单' : `#${o.tail}`}</em>
        </div>
        <p class="oc-msg">${o.chatLine}</p>
        ${o.needPhone ? '' : `<div class="oc-tags">
          <i style="background:${o.pillBg};color:${o.pillFg}">${o.platformLabel}</i>
          <i>${o.rackShort}</i>
          <i>${o.stickerShort}</i>
          <i>${o.note}</i>
        </div>`}
      </div>
    `).join('');
  }

  renderCarry(game) {
    const key = game.heldBags.map((b) => b.id).join('|');
    if (this._cache.carryKey === key) return;
    this._cache.carryKey = key;
    this.setText('carry-count', `${game.heldBags.length} / ${config.rush.maxCarry}`);
    const slots = this.$('carry-slots');
    if (!game.heldBags.length) {
      slots.innerHTML = '<div class="carry-empty">双手空空 · 靠近货架按 E 取餐</div>';
      this.setClass('carry-dock', 'has-bags', false);
      return;
    }
    this.setClass('carry-dock', 'has-bags', true);
    slots.innerHTML = game.heldBags.map((b) => `
      <div class="carry-item" data-platform="${b.platform}">
        <b>${b.platformLabel} · #${b.displayTail}</b>
        <small>${b.stickerShort} · ${b.note}</small>
      </div>
    `).join('');
  }

  renderFocusCallout(game, focus) {
    const box = this.$('aim-callout');
    const visible = Boolean(focus && game.phase === 'playing' && !this.phoneOpen);
    this.setClass('aim-callout', 'visible', visible);
    this.setClass('crosshair', 'locked', visible);
    if (!visible) return;

    const posKey = `${focus.screenPos.x},${focus.screenPos.y}`;
    if (this._cache.aimPos !== posKey) {
      this._cache.aimPos = posKey;
      box.style.transform = `translate3d(${focus.screenPos.x}px, ${focus.screenPos.y}px, 0) translate(-50%, -100%)`;
    }

    const isBag = focus.kind === 'bag';
    this.setClass('aim-bag-view', 'hidden', !isBag);
    this.setClass('aim-entity-view', 'hidden', isBag);

    if (isBag && focus.extra) {
      const b = focus.extra;
      const plat = this.$('aim-platform');
      this.setText('aim-platform', b.platformLabel);
      plat.dataset.platform = b.platform;
      this.setText('aim-sticker', b.sticker);
      this.setText('aim-tail-num', b.displayTail);
      this.setText('aim-food-text', `${b.food} · ${b.note}`);
      this.setText('aim-bag-act', '靠近货架按 E 取餐');
    } else if (focus.kind === 'cat') {
      this.setText('aim-entity-tag', '🐱 馋嘴大橘偷餐中！');
      this.setText('aim-entity-desc', '趁它还没把外卖叼跑，立刻赶走！');
      this.setText('aim-entity-act', '喝止赶走大橘！');
    } else if (focus.kind === 'npc' && focus.extra) {
      const npc = focus.extra;
      const redHanded = npc.isThief && (npc.state === 'reaching' || npc.state === 'stealingExit');
      this.setText('aim-entity-tag', redHanded ? '🚨 嫌疑人正在伸手摸袋！' : '🚶 取餐同学 / 疑似路人');
      this.setText('aim-entity-desc', redHanded ? '当场抓包 +¥10 & +5s！' : '仔细看穿搭与动作：冤枉好人扣风评！');
      this.setText('aim-entity-act', redHanded ? '吹哨现场抓贼！' : '大喊：站住！你是小偷！');
    }
  }

  render(game, focus, rack = null) {
    const rackPrompt = this.$('rack-prompt');
    rackPrompt.hidden = !rack;
    if (rack) {
      const label = `查看${rack.short}`;
      if (rackPrompt.lastElementChild.textContent !== label) rackPrompt.lastElementChild.textContent = label;
    }
    this.setText('hud-timer', formatTime(game.remainingTime));
    this.setClass('hud-timer', 'urgent', game.remainingTime <= 15);
    this.setText('hud-delivered', String(game.deliveredCount));
    this.setClass('hud-combo-wrap', 'hidden', game.combo < 2);
    this.setText('hud-combo', `×${game.combo}`);
    const hearts = '❤️'.repeat(game.reputation) + '🖤'.repeat(Math.max(0, config.rush.maxReputation - game.reputation));
    this.setText('hud-rep', hearts);
    this.setText('hud-cash', String(game.wallet + game.shiftCash));

    const stPct = Math.round(game.stamina);
    if (this._cache.stPct !== stPct) {
      this._cache.stPct = stPct;
      this.$('stamina-fill').style.width = `${stPct}%`;
    }
    this.renderPhone(game);
    this.renderCarry(game);
    this.renderFocusCallout(game, focus);
  }

  showSettlement(game) {
    const r = game.result;
    this.setPhoneOpen(false);
    this.$('settle-eyebrow').textContent = `SHIFT #${game.shiftIndex + 1} · ${runnerTitle(game.wallet, game.shiftIndex + 1)}`;
    this.$('settle-title').textContent = r.reason === 'reputation'
      ? '💔 宿舍风评归零，被表白墙挂墙社死！'
      : r.grade === 'SSS'
        ? '👑 梅园防盗传奇！午高峰神级封神！'
        : r.survived
          ? '🎉 午高峰班次收工！全寝吃上热乎饭！'
          : '😅 一单都没送到，全寝喝西北风…';
    this.$('settle-sub').textContent = `送达 ${r.deliveredCount} 单 · 抓获外卖贼 ${r.thievesCaught} 人 · 赶走大橘 ${r.catShooed} 次 · 历史最高 ${r.bestScore} 分`;
    this.$('settle-grade').textContent = r.grade;
    this.$('settle-score').textContent = `${r.score} 分`;
    this.$('st-delivered').textContent = `${r.deliveredCount} 单`;
    this.$('st-thieves').textContent = `${r.thievesCaught} 人`;
    this.$('st-combo').textContent = `×${r.maxCombo}`;
    this.$('st-cash').textContent = `+¥${r.shiftCash}`;
    this.renderShop(game);
    this.$('settlement').classList.add('visible');
  }

  renderShop(game) {
    this.$('shop-wallet').textContent = `¥${game.wallet}`;
    const grid = this.$('shop-grid');
    grid.innerHTML = UPGRADES.map((u) => {
      const owned = game.hasUpgrade(u.id);
      const canBuy = !owned && game.wallet >= u.cost;
      return `
        <button class="shop-item ${owned ? 'owned' : ''} ${canBuy ? 'can-buy' : ''}" type="button" data-upgrade="${u.id}" ${owned || !canBuy ? 'disabled' : ''}>
          <span class="si-icon">${u.icon}</span>
          <span class="si-copy">
            <b>${u.name}</b>
            <small>${u.desc}</small>
          </span>
          <em class="si-price">${owned ? '已装备' : `¥${u.cost}`}</em>
        </button>
      `;
    }).join('');
    grid.querySelectorAll('.shop-item').forEach((btn) => {
      btn.addEventListener('click', () => {
        if (this.actions.buyUpgrade?.(btn.dataset.upgrade)) {
          this.renderShop(game);
        }
      });
    });
  }

  hideSettlement() {
    this.$('settlement').classList.remove('visible');
  }

  setHelp(visible) {
    this.$('help-modal').classList.toggle('visible', visible);
    this.actions.help?.(visible);
  }

  setCursorLocked(locked) {
    const button = this.$('cursor-btn');
    button.setAttribute('aria-pressed', String(locked));
    button.title = locked ? '释放鼠标指针（H / Esc）' : '锁定鼠标指针（H）';
  }

  setSound(enabled) {
    this.$('sound-btn').innerHTML = enabled ? icons.sound : icons.mute;
  }
}
