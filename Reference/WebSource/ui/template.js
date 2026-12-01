import { DEFAULT_DIFFICULTY, DIFFICULTIES } from '../config.js';
import { icons } from './icons.js';

export const gameTemplate = `
  <div id="game-shell">
    <div id="scene-container" aria-label="午高峰校园外卖修罗场 3D 场景"></div>
    <div class="scene-shade"></div>
    <button id="rack-prompt" type="button" hidden><kbd>E</kbd><span></span></button>
    <button id="skip-opening-btn" class="skip-opening-btn" type="button">跳过动画 ${icons.arrow}</button>

    <header class="topbar">
      <div class="brand">
        <span class="brand-mark">${icons.bowl}</span>
        <span><strong>觅食大学</strong><small>午高峰修罗场</small></span>
      </div>

      <div class="rush-hud-pill game-ui" id="rush-hud-pill">
        <span class="hud-chip timer-chip">${icons.clock}<b id="hud-timer">01:30</b></span>
        <span class="hud-sep"></span>
        <span class="hud-chip">📦 <b id="hud-delivered">0</b>单</span>
        <span class="hud-sep"></span>
        <span class="hud-chip combo-chip hidden" id="hud-combo-wrap">🔥 <b id="hud-combo">×1</b></span>
        <span class="hud-chip rep-chip" id="hud-rep">❤️❤️❤️</span>
        <span class="hud-sep"></span>
        <span class="hud-chip cash-chip">¥<b id="hud-cash">0</b></span>
      </div>

      <div class="top-actions">
        <button id="help-btn" class="icon-btn" type="button" aria-label="玩法说明">${icons.help}</button>
        <button id="cursor-btn" class="icon-btn game-ui" type="button" aria-label="锁定鼠标指针" aria-pressed="false" aria-keyshortcuts="H" title="锁定鼠标指针（H）">${icons.cursor}</button>
        <button id="sound-btn" class="icon-btn" type="button" aria-label="开关声音">${icons.sound}</button>
      </div>
    </header>

    <aside class="key-hints game-ui" aria-label="键鼠操作提示">
      <span><kbd>WASD</kbd> 移动</span>
      <span><kbd>Shift</kbd> 冲刺</span>
      <span><kbd>E</kbd> 交互</span>
      <span><kbd>空格</kbd> 跳跃</span>
      <span><kbd>Q</kbd> 放回外卖</span>
      <span><kbd>Tab</kbd> 查看手机</span>
      <span><kbd>H</kbd> 锁定 / 释放鼠标</span>
      <span><kbd>Esc</kbd> 释放鼠标</span>
      <span><kbd>鼠标</kbd> 转动视角</span>
      <span><kbd>左键</kbd> 抓贼</span>
    </aside>

    <section id="intro" class="intro-screen">
      <div class="intro-copy">
        <div class="eyebrow"><span></span> 午高峰外卖修罗场 · 观察解谜 × 现场抓贼</div>
        <h1>90 秒外卖保卫战，<br/><em>认准外卖，送回宿舍！</em></h1>
        <p>看宿舍群的催单消息，在梅园楼下找到外卖，再送回绿色交餐窗口。</p>
        <fieldset class="difficulty-select" aria-describedby="difficulty-description">
          <legend>游戏难度</legend>
          <div class="difficulty-options">
            ${Object.entries(DIFFICULTIES).map(([id, rules]) => `
              <label>
                <input type="radio" name="rush-difficulty" value="${id}" ${id === DEFAULT_DIFFICULTY ? 'checked' : ''} />
                <span>${rules.label}</span>
              </label>
            `).join('')}
          </div>
          <p id="difficulty-description" aria-live="polite">${DIFFICULTIES[DEFAULT_DIFFICULTY].description}</p>
        </fieldset>
        <button id="start-btn" class="primary-btn" type="button">开启午高峰班次 ${icons.arrow}</button>

      </div>
      <div class="intro-message">
        <div class="message-top"><span class="app-icon">${icons.message}</span><div><b>梅园 6 栋 404 催单群</b><small>午高峰</small></div></div>
        <p>义父！下楼帮我带份外卖！</p>
        <span>走到货架前按 <b>E</b> 取外卖，挂好后送进绿色交餐区。</span>
      </div>
    </section>

    <div id="game-ui" class="game-ui">
      <div class="crosshair" id="crosshair" aria-hidden="true"></div>

      <div id="act-banner" class="act-banner" aria-live="polite">
        <b id="act-title">突发阵雨！</b>
        <small id="act-sub">雨水打湿小票，注意辨认袋色与贴纸</small>
      </div>

      <div id="drama-toast" class="drama-toast" role="status"></div>

      <button id="open-phone-btn" class="phone-launcher" type="button" aria-controls="phone-overlay" aria-expanded="false">
        <span class="phone-launcher-icon" aria-hidden="true"></span><b>手机</b><kbd>Tab</kbd>
      </button>

      <!-- 右下角：手中已拎外卖状态 + 体力细条 -->
      <aside class="carry-dock" id="carry-dock">
        <div class="carry-head"><span>手中外卖</span><b id="carry-count">0 / 2</b></div>
        <div id="carry-slots" class="carry-slots"></div>
        <div id="carry-tip" class="carry-tip">转身冲回背后绿色交餐窗自动送达</div>
        <div class="stamina-line"><i id="stamina-fill"></i></div>
      </aside>

      <!-- 3D 世界投影准星悬浮标签（外卖小票 / 抓贼喝止） -->
      <div id="aim-callout" class="aim-callout" aria-live="polite">
        <div id="aim-bag-view">
          <div class="aim-top"><span id="aim-platform" class="aim-platform">小黄袋</span><em id="aim-sticker">橙贴</em></div>
          <div class="aim-tail">尾号 <b id="aim-tail-num">7319</b></div>
          <div class="aim-food" id="aim-food-text">番茄肥牛拌饭 · 不要香菜</div>
          <div class="aim-act"><i class="kcap">E</i><b id="aim-bag-act">靠近货架取餐</b></div>
        </div>
        <div id="aim-entity-view" class="hidden">
          <div class="aim-entity-badge" id="aim-entity-tag">路人 / 嫌疑人</div>
          <div class="aim-entity-desc" id="aim-entity-desc">观察动作：普通刷手机 vs 鬼祟东张西望</div>
          <div class="aim-act"><i class="kcap danger">左键</i><b id="aim-entity-act">当场喝止抓贼！</b></div>
        </div>
      </div>

      <!-- 模拟手机（保留经典的摇一摇开屏广告与反诈小课堂笑点） -->
      <aside class="phone-overlay hidden" id="phone-overlay" aria-label="手机">
        <div class="phone-device">
          <div class="phone-screen" id="phone-screen">
            <div class="phone-statusbar">
              <span>12:08</span>
              <button id="close-phone-btn" class="phone-close-pill" type="button">收起 Tab</button>
            </div>
            <div class="phone-home" id="phone-home">
              <div class="phone-apps" aria-label="手机桌面">
                <button class="phone-app" data-phone-app="chat" type="button"><span aria-hidden="true">${icons.message}</span>宿舍群聊</button>
                <button class="phone-app" data-phone-app="yellow" type="button"><span aria-hidden="true">${icons.bag}</span>小黄外卖</button>
                <button class="phone-app" data-phone-app="blue" type="button"><span aria-hidden="true">${icons.bag}</span>小蓝外卖</button>
              </div>
            </div>
            <div class="phone-page hidden" id="phone-page">
              <header class="phone-app-header">
                <button id="phone-home-btn" class="phone-close-pill" type="button">${icons.home} 桌面</button>
                <h2 id="phone-app-title"></h2>
              </header>
              <div class="phone-body" id="phone-body"></div>
            </div>
            <section class="ad-screen" id="ad-screen" data-mode="ad" aria-hidden="true">
              <div class="ad-media">
                <img class="ad-poster" id="ad-poster" alt="开屏广告" />
                <img class="ad-poster ad-classroom" id="ad-classroom" alt="反诈小课堂" />
                <button class="ad-close" id="ad-close" type="button" aria-label="跳过广告">跳过 ✕</button>
                <button class="ad-exit" id="ad-exit" type="button">✕ 退出反诈课堂</button>
              </div>
            </section>
          </div>
        </div>
      </aside>

      <div class="mobile-controls">
        <div class="dpad">
          <button data-key="KeyW">▲</button>
          <button data-key="KeyA">◀</button>
          <button data-key="KeyS">▼</button>
          <button data-key="KeyD">▶</button>
        </div>
        <button id="mobile-drop" class="action-btn sub-btn" type="button">放<small>Q</small></button>
        <button id="mobile-action" class="action-btn" type="button">抓<small>E</small></button>
      </div>
    </div>

    <!-- 班次结算 + 黑市跑腿升级商店（真正的局外货币消耗闭环！） -->
    <section id="settlement" class="modal-overlay">
      <div class="settlement-card">
        <div class="settle-header">
          <div>
            <span class="eyebrow-mini" id="settle-eyebrow">SHIFT COMPLETE · 午高峰班次结算</span>
            <h2 id="settle-title">午高峰圆满收工！</h2>
            <p id="settle-sub"></p>
          </div>
          <div class="grade-seal"><b id="settle-grade">S</b><small id="settle-score">1850</small></div>
        </div>

        <div class="settle-metrics">
          <div><span>📦 正确送达</span><b id="st-delivered">0 单</b></div>
          <div><span>🕵️ 现场抓贼</span><b id="st-thieves">0 人</b></div>
          <div><span>🔥 最高连击</span><b id="st-combo">×0</b></div>
          <div><span>💰 本班入账</span><b id="st-cash" class="cash-gain">+¥0</b></div>
        </div>

        <div class="shop-section">
          <div class="shop-head">
            <b>🛒 梅园跑腿黑市（永久生效）</b>
            <span>当前钱包：<strong id="shop-wallet">¥0</strong></span>
          </div>
          <div id="shop-grid" class="shop-grid"></div>
        </div>

        <button id="next-shift-btn" class="primary-btn" type="button">开启下一班午高峰 ${icons.arrow}</button>
      </div>
    </section>

    <section id="help-modal" class="modal-overlay">
      <div class="help-card">
        <button id="close-help" class="icon-btn" type="button" aria-label="关闭帮助">${icons.close}</button>
        <span class="eyebrow-mini">HOW TO PLAY · 玩法指南</span>
        <h2>90 秒午高峰修罗场</h2>
        <div class="help-grid">
          <div><span>01</span><b>看群聊秒筛真外卖</b><p>按 <b>Tab</b> 打开手机，点「宿舍群聊」查看催单。遇到只给线索的室友，到对应的外卖应用确认尾号和架位。靠近货架按 <b>E</b>，选一只手并把两个提手分别挂好，再送到绿色交餐窗。</p></div>
          <div><span>02</span><b>识破异常现场抓贼</b><p>戴黑帽墨镜、弓背高频左右张望、径直摸向目标袋的是<b>外卖小偷</b>！对准后点 <b>左键</b> 吹哨当场抓包赚 ¥10；误冤枉普通低头看手机的同学会扣 ❤️ 风评！</p></div>
          <div><span>03</span><b>攒钱买黑市神装</b><p>每班次结束后，用赚到的跑腿费购买<b>疾风鞋、鹰眼镜、宿管大喇叭、冻干猫粮罐头（收编大橘当保安自动咬跑小偷！）</b>，彻底称霸梅园！</p></div>
        </div>
        <button id="got-it-btn" class="primary-btn" type="button">开干！${icons.check}</button>
      </div>
    </section>
  </div>
`;
