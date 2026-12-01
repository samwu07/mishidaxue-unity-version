# 独立取餐 Demo：第一阶段交付

移动修复（2026-12-01）：首版 PickupMotor 错误读取了本工程没有配置的 Horizontal/Vertical 轴，导致正常 Update 输入路径中断。已改为与主游戏一致的 WASD/方向键直接轮询，保留 Shift 冲刺与原碰撞逻辑。构建增加 VerifyInputConfiguration，校验 Demo 请求的所有命名轴确实存在。早期原生测试通过直接调用 Step 验证位移，漏掉了键盘读取层；该早期结果不能作为键盘可用性的证据。

本次按需求的分阶段流程交付第一阶段；完整双手取餐 Demo 尚未完成。Windows 游戏初始菜单点击「独立取餐 Demo」即可直接进入。无需开场、宿舍、手机或订单。

## 开始前检查

- 引擎：ProjectSettings/ProjectVersion.txt 确认为 Unity 6000.3.29f1；Packages/manifest.json 使用 URP 17.3.0。
- 原玩家：RushRuntime，CharacterController、旧 Input Manager，移动、货架、订单流程混在 partial 类中。新模式单独实现控制与生命周期。
- 主角与手部：CharacterRemaster 有 HeroAuthor、OrganicMesh、HeroHandRig、HeroBodyRig，五指共十五关节、五个挂点。初查时只见源码；本轮后续检查发现已生成 Generated～GeneratedV7、Resources/HeroResources.asset（sage-campus-07）及 ForagingHero.unity。保留这些当前人物资源；第二阶段先检查其实际手部质量，再复用合格的五指骨骼资源。本阶段不加载手臂。
- 旧袋体：Art.BagModel；旧取餐通过新建袋体/ghost 副本展示，旧 RushCarry 还忽略玩家碰撞，不直接移植这些行为。
- 物理：内置 PhysX，原持物采用 Rigidbody + 双 SpringJoint；本阶段仅静态袋体/货架碰撞与 CharacterController，尚无动态持物。
- 主菜单：RushUI.MenuUI 的 IMGUI。保留难度、开始、退出、钱包信息，新增相同样式的 Demo 按钮。

## 已交付与操作

- 独立 PickupDemo.unity 场景；单场景切换自动卸载原正式玩法，独立初始化。
- 校园生活驿站：奶油墙面、鼠尾草绿墙裙、木质层板、圆角货架、窗、顶梁、吊灯、长椅、绿植、公告板、地面导向。
- 六个柔和曲面袋模型、十二个分别命名和引用的立体提手、提手根部加固带、小票、尾号和 A-01～A-06 位号。袋底贴合层板。
- WASD 移动、鼠标平滑环顾、Shift 冲刺、自然起伏。视线高度 1.67 m，控制器半径 0.3 m，墙体/货架阻挡移动。
- 靠近 A 架，距离小于 2.65 m 按 E 进入观察。自由鼠标悬停高亮、射线点击真实袋体查看信息；E/Esc 退出观察。未使用列表替代货架。
- Esc 释放鼠标；点击场景恢复。返回主菜单按钮始终可用。F3 显示状态调试，F11 全屏。
- 退出卸载 Demo 玩家、袋体、碰撞体、灯光与 UI；清理鼠标状态、输入轴与运行时 UI 纹理。原主菜单重新初始化。

## 文件清单与职责

新增：

- Assets/PickupDemo/Runtime/PickupMotor.cs：独立第一人称控制器。
- Assets/PickupDemo/Runtime/PickupBagView.cs：独立袋体身份、两个提手引用、选中反馈。
- Assets/PickupDemo/Runtime/PickupDemoNavigation.cs：记住实际入口场景，退出返回该菜单，兼容人物重制版。
- Assets/PickupDemo/Runtime/PickupDemoController.cs：模式生命周期、货架观察、实物选择、UI。
- Assets/PickupDemo/Runtime/PickupNativeVerification.cs：仅通过 -verifyPickup 参数启用的实际 Windows 玩家检查及帧缓冲采集。正常游玩不创建。
- Assets/PickupDemo/Editor/PickupDemoBuilder.cs：场景、模型及资源生成与构建入口。
- Assets/PickupDemo/Scenes/PickupDemo.unity：独立场景。
- Assets/PickupDemo/Generated/：持久化网格、材质、灯光 VolumeProfile；具体路径见项目根目录 Verification/pickup-phase1-assets.txt。
- Assets/PickupDemo/PHASE1-DELIVERY.md：本交付说明。
- Tools/verify_pickup_phase1.ps1：可复现的原生检查与 MP4 编码命令。

修改：

- Assets/Game/Scripts/RushUI.cs：新增入口、微调面板高度容纳按钮。
- Assets/Game/Scripts/RushRuntime.cs：销毁时释放菜单纹理及音频片段，避免反复进出积累。
- Assets/Game/Editor/CampusBuilder.cs：保留现有启用场景与顺序，附加旧主场景与 Demo。
- ProjectSettings/EditorBuildSettings.asset：保留当前人物重制 ForagingHero 启动场景，包含旧主场景与独立 Demo。
- Builds/Windows/：更新可运行构建；保持 exe 与数据目录整体分发。

## 实际运行验收及证据

原生 Windows 游戏运行在 NVIDIA GeForce RTX 4070 Laptop GPU；19 项检查覆盖原主菜单、独立场景隔离、六袋十二提手、袋底层板支撑、距离门槛、移动、观察鼠标切换、实物射线选择、冲刺撞货架、撞墙、退出清理及重复进入。

- Recordings/PickupDemoPhase1/verification.json：机器可读结果。
- Recordings/PickupDemoPhase1/stage1-30.png：初始菜单。
- Recordings/PickupDemoPhase1/stage1-80.png：第一人称驿站。
- Recordings/PickupDemoPhase1/stage1-145.png：走近货架。
- Recordings/PickupDemoPhase1/stage1-235.png：货架观察与实际袋体选择。
- Recordings/PickupDemoPhase1/stage1-365.png：货架前移动碰撞检查。
- Recordings/PickupDemoPhase1/stage1-490.png：返回主菜单。
- Recordings/PickupDemo-Phase1.mp4：26 秒、1280×720、24 fps，无音轨，实际游戏帧缓冲录制；由自动操作驱动，只覆盖第一阶段。本视频不是双手挂载的完整最终验收录屏。
- pickup-build.log：Windows 编译/构建及原有规则检查。
- Recordings/pickup-phase1-player.log：原生检查日志。

复现：在项目根目录执行 `./Tools/verify_pickup_phase1.ps1`；带 `-Build` 可先生成场景并构建。采集时保持游戏可见，避免最小化导致停止渲染。编辑器菜单 Foraging/Pickup Demo/Build phase one 也可构建。

## 已知限制与后续阶段

- 第一阶段没有手部、手指挂载、重挂、取消半完成挂载、Q 放回、动态悬挂惯性或双袋碰撞；UI 明确标注挂载尚未开放，持物数量保持 0/2。
- 观察采用固定安全机位；本阶段不提供观察模式内的自由漫游/旋转。
- 六袋共享一种曲面轮廓；当前使用圆截面线渲染提手，第二阶段应结合手指接触位置再调整截面及路径。
- 灯光为实时柔和填充与环境光，没有新增烘焙 GI；最终美术仍需随手部取餐视角再验收。
- 原生自动测试直接调用同一移动、观察及射线选择入口，不能替代人对鼠标手感的评估；另做菜单按钮实际点击、场景进入和返回检查。
- 保留原正式玩法逻辑；当前检查没有覆盖完整正式班次人工通关。

下一阶段先完成一袋的真实伸手、分别挂载两提手、关节弯曲和完整条件判断，再进入悬挂、惯性、双袋与碰撞阶段。最终需求中的十三项完整取餐证据留待这些阶段实现后提交。
