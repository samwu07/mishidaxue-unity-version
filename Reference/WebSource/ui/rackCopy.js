import { config } from '../config.js';

const racksOf = (area) => config.interaction.zones.filter((zone) => zone.area === area).flatMap((zone) => zone.racks);

export const rackNames = (area) => racksOf(area).map((rack) => rack.name).join('、');
export const rackNumbers = (area) => racksOf(area)
  .map((rack) => rack.name.replace(/[^\d]+/g, ''))
  .filter(Boolean)
  .join('/');

// 小地图与玩家标记共用同一投影，架子位置变化后针脚仍与 3D 场景一致
export const mapPoint = (x, z) => ({
  left: Math.min(93, Math.max(7, 50 + x * 1.85)),
  top: Math.min(92, Math.max(4, (z + 56) / 84.5 * 100)),
});
