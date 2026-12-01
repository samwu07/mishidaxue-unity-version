import { config } from './config.js';

function randInt(max) {
  return Math.floor(Math.random() * max);
}

function pick(list) {
  return list[randInt(list.length)];
}

function shuffle(list) {
  const arr = [...list];
  for (let i = arr.length - 1; i > 0; i--) {
    const j = randInt(i + 1);
    [arr[i], arr[j]] = [arr[j], arr[i]];
  }
  return arr;
}

export const PLATFORMS = [
  { id: 'yellow', name: '小黄外卖', short: '小黄袋', bagColor: 0xffd24c, pillBg: '#fff3c4', pillFg: '#8c5d05' },
  { id: 'blue', name: '小蓝外卖', short: '小蓝袋', bagColor: 0x5caeff, pillBg: '#dceeff', pillFg: '#1455a6' },
  { id: 'kraft', name: '食堂牛皮纸', short: '牛皮纸袋', bagColor: 0xedd2a4, pillBg: '#f6ead4', pillFg: '#744b19' },
];

export const STICKERS = [
  { label: '橙色封口贴', short: '橙贴', color: 0xe87b48 },
  { label: '绿色封口贴', short: '绿贴', color: 0x5da363 },
  { label: '红色封口贴', short: '红贴', color: 0xd94b4b },
  { label: '紫色封口贴', short: '紫贴', color: 0x8662c7 },
  { label: '天蓝封口贴', short: '蓝贴', color: 0x3b8ec2 },
];

export const NOTES = [
  '不要香菜',
  '加双倍变态辣',
  '去冰三分糖',
  '多给两双筷子',
  '米饭和菜分开装',
  '千万别放葱花',
];

export const FOODS = [
  { shop: '老王炸鸡', food: '脆皮香辣炸鸡桶' },
  { shop: '小巷食堂', food: '番茄肥牛拌饭' },
  { shop: '川味冒菜', food: '红油冒烤鸭' },
  { shop: '深海咖啡', food: '冰厚乳拿铁' },
  { shop: '饱饱汉堡', food: '双层芝士牛肉堡' },
  { shop: '清真拉面', food: '大碗红烧牛肉面' },
  { shop: '快乐水铺', food: '暴打柠檬茶' },
  { shop: '烤肉拌饭', food: '黑椒脆皮鸡拌饭' },
];

export const ROOMMATES = [
  { name: '老王 (2床)', avatar: '王', color: '#e77c50', praise: '义父牛逼！汤还是滚烫的！' },
  { name: '阿哲 (3床)', avatar: '哲', color: '#4c86c6', praise: '救命之恩，下把排位我包 C！' },
  { name: '胖虎 (4床)', avatar: '虎', color: '#5d9b6b', praise: '太稳了哥，分你两块鸡腿！' },
  { name: '卷王班长', avatar: '班', color: '#8a62bf', praise: '效率拉满，综测给你加德育分！' },
  { name: '隔壁学弟', avatar: '弟', color: '#d4942a', praise: '学长太帅了！下次还找你带！' },
];

export function createShiftRoommates(clueCounts) {
  const clueCount = pick(clueCounts);
  return shuffle(ROOMMATES).map((roommate, i) => ({
    roommate,
    needPhone: i < clueCount,
  }));
}

export function makeUniqueTail(usedSet) {
  let tail = '';
  do {
    tail = shuffle(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']).slice(0, 4).join('');
  } while (usedSet.has(tail));
  usedSet.add(tail);
  return tail;
}

export function makeTwinTail(baseTail, usedSet) {
  // 交换后两位构造形似尾号（如 7319 -> 7391），直觉又刺激
  const swapped = `${baseTail[0]}${baseTail[1]}${baseTail[3]}${baseTail[2]}`;
  if (swapped !== baseTail && !usedSet.has(swapped)) {
    usedSet.add(swapped);
    return swapped;
  }
  const digits = shuffle(['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']);
  for (const d of digits) {
    const cand = `${baseTail.slice(0, 3)}${d}`;
    if (!usedSet.has(cand)) {
      usedSet.add(cand);
      return cand;
    }
  }
  return makeUniqueTail(usedSet);
}

let bagSeq = 1;

export function createBagEntity({
  rackIndex,
  slotIndex,
  tail,
  platform,
  sticker,
  note,
  foodItem,
  smudgeMode = 'none', // none | partial | heavy
  orderId = null,
}) {
  let displayTail = tail;
  if (smudgeMode === 'partial') displayTail = `${tail.slice(0, 2)}**`;
  else if (smudgeMode === 'heavy') displayTail = `${tail[0]}**${tail[3]}`;
  return {
    id: `bag-${bagSeq++}`,
    rackIndex,
    slotIndex,
    tail,
    displayTail,
    smudgeMode,
    platform: platform.id,
    platformLabel: platform.short,
    bagColor: platform.bagColor,
    sticker: sticker.label,
    stickerShort: sticker.short,
    stickerColor: sticker.color,
    note,
    shop: foodItem.shop,
    food: foodItem.food,
    orderId, // 若非空则对应某条活跃室友催单
    weight: 0.45 + (Number(tail) % 9) * 0.09,
    dimensions: [
      48 + (Number(tail) % 5) * 2,
      45 + (Number(tail) % 4) * 3,
      20 + (Number(tail) % 3) * 2,
    ],
    handles: [{ id: 'front', loadShare: 0.5 }, { id: 'back', loadShare: 0.5 }],
    grip: null,
    status: 'rack', // rack | held | stolen | delivered | takenByNpc
  };
}

export function createFillerBag(rackIndex, slotIndex, usedTails) {
  return createBagEntity({
    rackIndex,
    slotIndex,
    tail: makeUniqueTail(usedTails),
    platform: pick(PLATFORMS),
    sticker: pick(STICKERS),
    note: pick(NOTES),
    foodItem: pick(FOODS),
    smudgeMode: Math.random() < 0.25 ? 'partial' : 'none',
    orderId: null,
  });
}

let orderSeq = 1;

/**
 * 生成室友催单和货架外卖。群聊提示由游戏难度决定，小票污损由班次进度和天气决定。
 */
export function createRoommateOrder({
  difficulty = 0,
  roommate = pick(ROOMMATES),
  needPhone = false,
  includeTwin = true,
  rackIndex,
  slotIndex,
  usedTails,
  eagleEye = false,
  isRain = false,
}) {
  const id = `ord-${orderSeq++}`;
  const platform = pick(PLATFORMS);
  const sticker = pick(STICKERS);
  const note = pick(NOTES);
  const foodItem = pick(FOODS);
  const tail = makeUniqueTail(usedTails);
  const rackMeta = config.arena.racks[rackIndex];

  // 决定小票污损程度与线索展示方式
  const useSmudge = difficulty >= 1 || isRain;
  // 牛皮纸是包装。需要查单时，把订单归入一个能从群聊找到的应用。
  const app = needPhone && platform.id === 'kraft' ? pick(PLATFORMS.slice(0, 2)) : platform;
  const smudgeMode = !useSmudge ? 'none' : (eagleEye ? 'none' : 'partial');

  const targetBag = createBagEntity({
    rackIndex,
    slotIndex,
    tail,
    platform,
    sticker,
    note,
    foodItem,
    smudgeMode,
    orderId: id,
  });

  const chatLine = needPhone
    ? `帮我带一下${foodItem.food}！我在「${app.name}」下的单，取餐信息在订单里。`
    : `帮拿我的${foodItem.food}，放【${rackMeta.short}】的${platform.short}，尾号 ${tail}！`;

  // 同时返回一个同架「形似干扰袋」模板，制造真正的 1.5 秒核对张力
  const twinBagSpec = includeTwin ? {
    tail: makeTwinTail(tail, usedTails),
    // 雨天干扰袋故意同尾号前缀但不同袋色、贴纸和备注。
    platform: isRain ? pick(PLATFORMS.filter((p) => p.id !== platform.id)) : platform,
    sticker: pick(STICKERS.filter((s) => s.label !== sticker.label)),
    note: pick(NOTES.filter((n) => n !== note)),
    foodItem,
    smudgeMode: useSmudge && !eagleEye ? 'partial' : 'none',
  } : null;

  return {
    order: {
      id,
      roommate,
      rackIndex,
      rackShort: rackMeta.short,
      tail,
      needPhone,
      platform: platform.id,
      phoneApp: app.id,
      platformLabel: platform.short,
      pillBg: platform.pillBg,
      pillFg: platform.pillFg,
      sticker: sticker.label,
      stickerShort: sticker.short,
      note,
      shop: foodItem.shop,
      food: foodItem.food,
      chatLine,
      bagId: targetBag.id,
      createdAt: 0,
    },
    targetBag,
    twinBagSpec,
  };
}
