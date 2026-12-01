import { config } from './config.js';

function rackWorldPoint(game) {
  const rack = config.interaction.zones.flatMap((zone) => zone.racks)
    .find((item) => item.id === game.day.order.rackId);
  return { x: rack.x, z: rack.z + rack.face * 0.9 };
}

// 梯度放手：D1 strong（步骤卡+3D 标记）、D2 hint（细提示条）、D3 brief（不显示）
export function tutorialStep(game, view) {
  const plan = game.tutorialDay;
  if (!plan || plan.guided === 'brief') return null;
  if (game.phase !== 'playing') return null;
  const door = config.interaction.doorPoint;
  const rack = rackWorldPoint(game);
  const zone = config.interaction.zones.find((item) => item.racks.some((entry) => entry.id === game.day.order.rackId));
  if (!game.doorUnlocked) {
    if (view.nearDoor) return { text: '扫码开闸', key: 'E', action: 'interact', sub: '教学日扫码必定通过', target: door };
    return { text: '前往一楼闸机', key: 'WASD', action: 'move', sub: '走到地面光圈处验证门禁', target: door };
  }
  if (!game.isOutside) {
    return {
      text: '离开宿舍',
      key: 'WASD',
      action: 'move',
      sub: plan.guided === 'strong' ? '穿过前方开着的闸机，跟着黄色光柱走' : '穿过闸机走出大楼',
      target: { x: door.x, z: door.z - 2.6 },
    };
  }
  if (!game.heldBag) {
    if (view.nearRack >= 0) {
      const onTargetRack = view.nearRack === zone.zoneBase + plan.rack;
      return {
        text: onTargetRack ? '查看小票' : '查看当前货架',
        key: 'E',
        action: 'interact',
        sub: onTargetRack
          ? (plan.guided === 'strong' ? '架上只有你那一袋，拿起它带回宿舍' : '对照左下角手机尾号，逐袋核对小票')
          : `提示：${game.day.order.hint}`,
        target: rack,
      };
    }
    if (view.nearGate) {
      return {
        text: view.zone === 'outside' ? '返回校内' : '穿过东门',
        key: 'E',
        action: 'interact',
        sub: '也可直接步行穿过东门',
        target: rack,
      };
    }
    return {
      text: zone.area === 'outside' ? '去校门口外卖架' : `去${zone.short}的外卖架`,
      key: 'WASD',
      action: 'move',
      sub: plan.guided === 'strong' ? '计时已开启 · 跟着黄色光柱找货架' : game.day.order.hint,
      target: rack,
    };
  }
  if (view.nearDoor) {
    return { text: '回宿舍结算', key: 'E', action: 'interact', sub: '停表并核对这袋外卖', target: door };
  }
  return { text: '带外卖回宿舍', key: 'WASD', action: 'move', sub: '回一楼门口按 E 结算 · 拿错可回寝补救', target: door };
}
