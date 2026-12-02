# 觅食大学：午高峰外卖修罗场

Unity 6000.3.29f1 / URP 17.3.0 的 Windows 第一人称校园取餐游戏。以交接文档和最新 Web 源码为规则依据，使用当前宿舍的程序化倒角几何、柔和配色、木质家具与 URP 材质精度。

原宿舍工程 `../Dormitory/` 及其运行包独立保留。新游戏使用四人宿舍副本作为开场，五位发单人按已确认方案组成跨寝好友群：老王、阿哲、胖虎、卷王班长、隔壁学弟。

## 试玩

双击 `启动觅食大学.cmd` 或打开 `Builds/Windows/ForagingUniversity.exe` 运行正式版。

自由第三人称测试包在 `Builds/CharacterShadowV6/`。分享任一版本时请保留整个目录，其中包含 EXE、DLL 和数据目录。

开始前选择简单、普通、离谱或逆天。13 秒开场在班次起点提示订单与取餐位置，可用空格或按钮跳过。控制交给玩家后才开始 90 秒计时。

| 按键 | 功能 |
| --- | --- |
| WASD / 方向键 | 移动；货架模式中调整观察角度 |
| 鼠标 | 第一人称环顾；鼠标释放后点击手机和货架界面 |
| Shift / 空格 | 冲刺 / 跳跃 |
| E | 进入附近货架、退出货架，或喝止准星附近的目标 |
| 鼠标左键 | 点击货架物件或手指，游玩时喝止目标 |
| Q | 放回最后拿起的一袋外卖 |
| Tab | 打开 / 收起手机 |
| H | 切换鼠标锁定 |
| Esc | 退出货架、关闭手机/帮助/广告，或释放鼠标 |
| F11 | 切换全屏 |

## 一单的完整流程

1. Tab 打开手机，进入跨寝好友群。完整消息直接给取餐信息；线索消息需要在指定的小黄/小蓝应用里按发单人、菜品查单。
2. 核对尾号、架位、袋色、贴纸和备注。A 为左蓝架，B 为中黄架，C 为右橙架。牛皮纸线索订单也归入指定的可查询应用。
3. 靠近正确货架按 E。选择左/右手，选择外卖，分别给提手 A、B 选择手指。可以同指，或相距不超过两指。
4. 两个提手挂齐才拿到外卖，最多两袋。可重挂、换手、放回，也可取消未完成挂载。右侧压力条展示各手指的实际分担重量。
5. 退出货架，走到身后宿舍绿色区域，自动交餐。送对加分、发跑腿费并加 8 秒；错送扣风评并中断连击。

## 保留的规则

| 系统 | 实现 |
| --- | --- |
| 班次 | 初始 90 秒，3 点风评；风评归零提前结束；到时至少送达一单才过关 |
| 四档查单 | 简单 0 人；普通按原数组随机 0–2 人；离谱 3 人；逆天 4 人，每班次重新分配 |
| 升阶 | 非简单档在有效计时第 30 秒阵雨、第 60 秒开放双单 |
| 订单 | 独立尾号、形似干扰袋、袋色、贴纸、备注、污损小票、按发单人轮换 |
| 交付 | 基础 220 分、¥6、+8 秒；连击每级 +25%，最高 2.5 倍；第三阶段另有得分与跑腿费倍率 |
| 小偷 | 靠近目标、左右张望、停留伸手、偷餐逃离；抓获基础 260 分、¥10、+5 秒 |
| 路人 | 低头看手机核单；误认扣风评，每人只惩罚一次 |
| 大橘 | 按难度与时间间隔从侧面出现，靠近目标并叼餐；喝止 +150 分、¥5 |
| 永久升级 | 鞋 ¥18、鹰眼 ¥24、喇叭 ¥28、猫粮 ¥36，效果与原规则对应 |
| 保安猫 | 装备猫粮后在有小偷的难度中巡逻、追赶并自动抓贼 |
| 移动 | 原步行/冲刺速度、加减速、跳跃、36/s 体力消耗、32/s 恢复、22 点恢复阈值 |
| 广告 | 非简单档每次打开手机后首次进入外卖应用有 35% 概率弹出，立即可跳过、4 秒自动结束；误按 WASD 可进入反诈课堂 |
| 存档 | 本地保存钱包、班次、历史最高分和永久升级；新 Unity 存档与旧浏览器存档独立 |

手机与货架中继续计时；帮助、广告和反诈课堂暂停有效计时。压力显示不影响移动数值。

袋体用实际质量刚体、独立的两个手指根部锚点和双弹簧约束实现惯性；有角阻尼、世界碰撞和袋间碰撞。第一人称镜头固定在角色的双眼之间。手臂和持物跟随角色骨架，低头时可以看到衣服、双腿和脚。货架模式保留站位，用 WASD 或方向键转头。它是 Unity 物理的重实现，求解器不会与原 Web 逐帧一致。

## 场景与精度

四人宿舍、走廊、楼梯间、大厅、梅园庭院、三色棚架、宿舍交餐口、绿化、座椅、自行车、公告栏与简化教学楼。四人宿舍沿用此前 913 个程序化物件；校园新增约 550 个室外与通道网格，采用相同的倒角、配色和材质尺度。

URP Lit、ACES、轻度 Bloom、MSAA/SMAA、SSAO、软阴影、已烘焙 GI、阴影遮罩、反射探针与光照探针。当前主角由 `Assets/CharacterRemaster/GeneratedV21/` 提供，穿鼠尾草绿圆领上衣、浅卡其直筒裤和灰蓝拼色运动鞋。第一人称眼位沿用 V20。

本轮是 PC 键鼠版；原 Web 的移动端触控布局未移植。手机界面和广告卡片按新场景风格重绘，未逐像素复制旧 HTML/CSS。

## 工程、来源与检查

- 当前主场景：`Assets/CharacterRemaster/Scenes/ForagingHero.unity`。
- 模型、数值与状态：`Assets/Game/Scripts/RushModel.cs`。
- 玩法与交互：`RushRuntime.cs`，中文界面 `RushUI.cs`。
- 手模与双提手物理：`RushCarry.cs`；场上行为：`RushActors.cs`。
- 校园生成、烘焙、构建：`Assets/Game/Editor/CampusBuilder.cs`。
- 原交接文档及只读源码快照：`Reference/`。
- 规则断言：`Assets/Game/Editor/RushVerification.cs`；结果 `Verification/rules.txt`。
- 原生端到端检查：`RushNativeVerification.cs`，结果 `Verification/native-verification.json`。
- 原宿舍内容校验：`Verification/dorm-preservation.json`，使用 `python Tools/preserve_dorm.py --check` 验证。

在 Unity Hub 中添加本目录即可编辑。工作区编辑器位置为 `../tools/Unity-6000.3.29f1/Editor/Unity.exe`。

```powershell
# 规则检查
.\Tools\run_unity.ps1 -Method RushVerification.Verify -LogName rules.log
# 重新生成并烘焙（仅修改本工程，不修改原宿舍）
.\Tools\run_unity.ps1 -Method CampusBuilder.Prepare -LogName prepare.log
# 保留现有场景及烘焙，构建 Windows 版
.\Tools\run_unity.ps1 -Method CampusBuilder.Build -LogName build.log
```

## 当前交付与维护

- 自由第三人称仅在 Unity 编辑器和独立测试包中启用。进入班次后按 V 切换，鼠标转向，I/K 前后、J/L 左右、U/O 上下，右 Shift 加速，Home 回到角色身后。WASD 仍然移动角色。
- 测试包用 OptionalViewBuild.Build 构建到 Builds/ThirdPersonReview/。测试结束后，删除 Assets/OptionalThirdPerson/ 和该测试包即可移除此功能。

- 当前影子比例的实拍见 Verification/HeadShadowV6/01-current.png。
- V19 与 V20 的部分资源用于重新生成新版角色。项目源码由 Assets、Packages、ProjectSettings 及其元数据组成。
