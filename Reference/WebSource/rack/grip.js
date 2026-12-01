export const HANDS = { left: '左手', right: '右手' };
export const FINGERS = ['拇指', '食指', '中指', '无名指', '小指'];

export function fingerPressure(bags, hand) {
  const pressure = Array(FINGERS.length).fill(0);
  for (const { bag, grip } of bags) {
    if (grip.hand !== hand) continue;
    grip.fingers.forEach((finger, handle) => {
      if (finger === null) return;
      pressure[finger] += bag.weight * bag.handles[handle].loadShare;
    });
  }
  return pressure;
}

export function beginGrip(bag, hand) {
  const existing = bag.grip?.hand === hand;
  return { hand, fingers: existing ? [...bag.grip.fingers] : [null, null] };
}

export function isComplete(grip) {
  return grip.fingers.every(finger => finger !== null);
}

export function canAttachFinger(grip, handle, finger) {
  const otherFinger = grip.fingers[1 - handle];
  return Number.isInteger(finger) && finger >= 0 && finger < FINGERS.length
    && (otherFinger === null || Math.abs(finger - otherFinger) <= 2);
}
