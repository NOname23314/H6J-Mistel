# Nuclear Option Mod 项目规划：H6J-Mistel 组合体

## 2026-12-13 最终方案

已从 `AircraftDefinition` 核实 KR-67 Ifrit 的 `jsonKey` 为 `Multirole1`。仅 KR-67 启用此配装。中线只显示一个 `Explosive Bolts`（爆炸螺栓）槽位。该配装初生与复活沿用原版机库出生流程，取消强制跑道选点。其他配装保持原样。

1. Mistel 挂载态为轰-6J 在下、KR-67 在上。轰-6J 展开起落架承担地面支撑和滑跑，KR-67 收轮。由轰-6J 机背中线支架连接 KR-67 腹部，启用挂载碰撞、质量、阻力和额外 `AeroPart` 翼面。核对游戏自动计入的质量与阻力，避免重复。
2. 分离当帧母机仅留底座，撤销挂载碰撞、质量、阻力与附加翼面。以原单机状态为恢复验收基准。
3. 分离态在挂载世界位姿生成，继承母机运动。分离后生成原版 **ALND-4（20kt）巡航导弹单位**，制导、掠地、引信与核爆炸全部走 `Missile` 原生逻辑；飞行物理换成轰-6J（外观、39 个碰撞箱、34,100 kg、129.37 m² 升力面、155 kN 涡喷推力）。失败时回退到独立 `FreeFlight` 飞行。

本机 `Assembly-CSharp.dll` 的玩家请求路径为 `Spawner.CmdRequestSpawnAircraft → Spawner.TrySpawnAircraft → Airbase.TrySpawnAircraft → Hangar.TrySpawnAircraft → Hangar.SpawnAircraft → Spawner.SpawnAircraft`。`Hangar` 读取 `spawnTransform`。不改原版机库选点。

机库地面基准为轰-6J 最低轮底。水平姿态下 KR-67 根高 8.623833 米，轰-6J 根相对 KR-67 为 Unity `(0, -5.30, -3.00)` 米。出生时保留下机轮地接触，暂缓非轮组碰撞并隔离组合体与机库建筑；离出生点水平距离达到可配置门槛（默认 80 米）且整机脱离建筑后恢复正常碰撞，保持母子机自碰撞隔离。

## 1. 项目概述
为《Nuclear Option》（Unity Mono 游戏）开发一个单人娱乐向自定义载机组合 Mod：
- **核心实体**：一架带涡喷发动机、可收放起落架的轰-6J 组合体子机（3D 模型位于 `E:\NOmod`）。
- **挂载要求**：仅 KR-67（`Multirole1`）可在机身中线通过专用支架（Pylon）挂载该子机。
- **飞行与起降**：具备涡喷动力，推重比与气动特性按轰-6J 高亚音速巡航定位缩放；具备正常起飞/着陆所需的起落架物理与收放动画。
- **分离后行为**：分离后轰-6J 变为原版 ALND-4（20kt）核巡航导弹单位，外观仍为轰-6J。

## 2. 本地环境与路径
- **项目工作目录**：`E:\NOmod\H6J逆天导弹项目`
- **模型资产目录**：`E:\NOmod`
- **游戏根目录**：`D:\Program Files (x86)\steam\steamapps\common\Nuclear Option`
- **游戏核心程序集**：`D:\Program Files (x86)\steam\steamapps\common\Nuclear Option\NuclearOption_Data\Managed\Assembly-CSharp.dll`
- **BepInEx 插件输出目录**：`D:\Program Files (x86)\steam\steamapps\common\Nuclear Option\BepInEx\plugins\H6JNukeMissile\`
- **运行框架**：BepInEx 5（C# / Harmony）

## Phase 1：底层 API 调研与技术定型（已完成）
- 已完成 `E:\NOmod` 资产盘点与 `Assembly-CSharp.dll` 类名调研，结论记录于 `docs/architecture_research.md`。

## Phase 2：3D 模型、支架与 Blender 起落架动画准备（已完成）
- 已完成 `Assembly.blend`、六根斜撑三角支架、`GearDeploy`/`GearRetract` 动画与 17 个 `COL_` 碰撞代理导出，结论记录于 `docs/phase2_assets.md`。

## Phase 3：核心插件开发（进行中）
1. **Phase 3A（已完成）**：工程初始化、`mistel3a` AssetBundle 打包、KR-67 单槽位 `Explosive Bolts` 注册、80 米出库恢复碰撞。
2. **Phase 3B（已完成）**：爆炸螺栓分离、`PylonSeparated` 底座恢复、独立轰-6J 涡喷飞行与 `LandingGear` 起降。
3. **Phase 3C（收尾整合）**：接入航点巡航，通过 `BepInEx.Configuration.ConfigEntry` 管理显示与运行开关。

## Phase 4：编译、部署与游戏内验收
1. 执行 `dotnet build src/H6JMistel.csproj -c Release` 确保 0 错误并部署至 `BepInEx\plugins\H6JNukeMissile\`。
2. 实机检查：仅 KR-67 显示该配装、出库不卡机库、起落架收放与转向正常、分离后子机运行正常。
