export class SoundEffects {
  constructor() {
    this.enabled = true;
    this.context = null;
  }

  unlock() {
    if (!this.context) this.context = new AudioContext();
    if (this.context.state === 'suspended') this.context.resume().catch(() => {});
  }

  play(frequency = 540, duration = 0.09, type = 'sine', volume = 0.06) {
    if (!this.enabled || !this.context) return;
    const osc = this.context.createOscillator();
    const gain = this.context.createGain();
    const now = this.context.currentTime;
    osc.type = type;
    osc.frequency.setValueAtTime(frequency, now);
    gain.gain.setValueAtTime(volume, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + duration);
    osc.connect(gain).connect(this.context.destination);
    osc.start(now);
    osc.stop(now + duration);
  }

  grab() {
    this.play(520, 0.06, 'triangle', 0.075);
    window.setTimeout(() => this.play(740, 0.08, 'triangle', 0.07), 45);
  }

  deliver(combo = 1) {
    const base = 523 * Math.min(1.6, 1 + (combo - 1) * 0.12);
    this.play(base, 0.08, 'triangle', 0.085);
    window.setTimeout(() => this.play(base * 1.25, 0.09, 'triangle', 0.085), 65);
    window.setTimeout(() => this.play(base * 1.5, 0.16, 'triangle', 0.095), 130);
  }

  whistle() {
    // 抓贼警哨：极具爽感的双颤音哨声
    if (!this.enabled || !this.context) return;
    const now = this.context.currentTime;
    const osc = this.context.createOscillator();
    const gain = this.context.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(2100, now);
    osc.frequency.setValueAtTime(2650, now + 0.07);
    osc.frequency.setValueAtTime(2200, now + 0.14);
    osc.frequency.setValueAtTime(2800, now + 0.21);
    gain.gain.setValueAtTime(0.09, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.32);
    osc.connect(gain).connect(this.context.destination);
    osc.start(now);
    osc.stop(now + 0.34);
  }

  wrong() {
    // 喜剧感翻车低音双滑音
    if (!this.enabled || !this.context) return;
    const now = this.context.currentTime;
    const osc = this.context.createOscillator();
    const gain = this.context.createGain();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(230, now);
    osc.frequency.linearRampToValueAtTime(145, now + 0.28);
    gain.gain.setValueAtTime(0.09, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.3);
    osc.connect(gain).connect(this.context.destination);
    osc.start(now);
    osc.stop(now + 0.32);
  }

  schoolBell() {
    // 下课铃声（Act 3 终极修罗场高潮触发）
    [659, 523, 587, 392].forEach((f, idx) => {
      window.setTimeout(() => this.play(f, 0.22, 'sine', 0.08), idx * 170);
    });
  }

  jump() {
    if (!this.enabled || !this.context) return;
    const now = this.context.currentTime;
    const osc = this.context.createOscillator();
    const gain = this.context.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(290, now);
    osc.frequency.exponentialRampToValueAtTime(560, now + 0.11);
    gain.gain.setValueAtTime(0.06, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.12);
    osc.connect(gain).connect(this.context.destination);
    osc.start(now);
    osc.stop(now + 0.12);
  }

  honk() {
    this.play(660, 0.06, 'square', 0.032);
    window.setTimeout(() => this.play(660, 0.08, 'square', 0.032), 85);
  }

  meow() {
    if (!this.enabled || !this.context) return;
    const now = this.context.currentTime;
    const osc = this.context.createOscillator();
    const gain = this.context.createGain();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(540, now);
    osc.frequency.linearRampToValueAtTime(920, now + 0.1);
    osc.frequency.exponentialRampToValueAtTime(430, now + 0.3);
    gain.gain.setValueAtTime(0.075, now);
    gain.gain.exponentialRampToValueAtTime(0.001, now + 0.32);
    osc.connect(gain).connect(this.context.destination);
    osc.start(now);
    osc.stop(now + 0.32);
  }

  buy() {
    this.play(784, 0.07, 'triangle', 0.08);
    window.setTimeout(() => this.play(1046, 0.12, 'triangle', 0.09), 65);
  }

  toggle() {
    this.enabled = !this.enabled;
    if (this.enabled) this.play(620);
    return this.enabled;
  }
}
