# H6J-Mistel 项目交接文档

最后更新：2026-12-14 14:45（Asia/Shanghai）
当前版本：**0.3.24**（`flight-test` 线），已编译并部署到游戏
代码位置：`E:\NOmod\H6J逆天导弹项目`

---

## 0. 一句话现状

《Nuclear Option》单人娱乐 Mod：KR-67（`Multirole1`）机背用槲寄生式支架 + 一枚「爆炸螺栓」驮着轰-6J 滑跑起飞；按下武器发射键后分离，**分离体变成游戏原版 ALND-4（20kt）核巡航导弹**，外观、碰撞箱、质量、升力面和涡喷推力都换回轰-6J，制导/掠地/引信/核爆仍由原版 `Missile` 逻辑驱动。

代码能编译、能部署；0.3.19 之前的版本已在实机跑通出生、滑跑、起飞（395.9 km/h / 773 m）、收轮、分离、坠地（见 `LogOutput.log`）。**0.3.23（起飞低头修复）与 0.3.24（分离体换轰-6J 机体）尚未实机验证。**

---

## 1. 环境与绝对路径

| 项目 | 路径 |
|---|---|
| 工程根目录 | `E:\NOmod\H6J逆天导弹项目` |
| 原始模型（只读） | `E:\NOmod`（`H6J-Mistel.blend`、`H6J_900.blend`、`H6_source.blend`） |
| 游戏根目录 | `D:\Program Files (x86)\steam\steamapps\common\Nuclear Option` |
| 游戏程序集 | `...\NuclearOption_Data\Managed\Assembly-CSharp.dll` |
| 插件部署目录 | `...\BepInEx\plugins\H6JNukeMissile\`（只有 `H6JMistel.dll` + `mistel3a`） |
| 插件配置 | `...\BepInEx\config\nomod.h6j.mistel.cfg` |
| 游戏日志 | `...\BepInEx\LogOutput.log` |
| Unity 编辑器 | `E:\Unity\2022.3.62f2\Editor\Unity.exe`（batchmode 打包/自检） |

运行环境：Unity `2022.3.62f2`（Mono）、BepInEx 5、Harmony、`net472`。

**本机 shell 限制**：`pwsh` 未安装；系统策略禁止直接运行 `.ps1`。所有脚本必须用
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File <脚本> -Deploy`。

---

## 2. 玩家侧行为

| 环节 | 行为 |
|---|---|
| 配装 | 配装界面左下角出现 `Mistel [1] 爆炸螺栓 (Explosive Bolts)`，只对 KR-67 生效；默认关闭，点击开关后生效 |
| 出生 | 正常机库出生（不走强制跑道）。轰-6J 在下、KR-67 在上，KR-67 起落架收起，由轰-6J 轮组接地 |
| 出库 | 出库期间整个组合体与机库建筑碰撞隔离，轮组用射线悬挂支撑；机尾越过出生点 80 m 且无重叠后恢复全部碰撞 |
| 滑行 | `G` 键收放：挂载期转发给轰-6J（动画 + 轮组碰撞）；`Q/E`（`ControlInputs.yaw`）驱动前轮转向 |
| 分离 | 原版武器发射键 → 爆炸螺栓 → 母机只留分离底座、恢复 KR-67 原版状态；分离体生成 ALND-4 导弹，但物理上是轰-6J（碰撞箱/质量/气动/推力） |
| 独立态（回退分支） | 找不到 ALND-4 定义时用插件自带的 `FreeFlight`：`Alt+L` 降落滑停、`Alt+T` 再次起飞 |

**注意**：分离体是上了引信的 ALND-4，**在地面/机库附近发射会直接 20kt 核爆自己**；没有锁定目标时按原版逻辑朝机头方向直飞。

---

## 3. 目录结构与职责

```
H6J逆天导弹项目/
├─ AGENTS.md              项目纪律（见第 13 节）
├─ PLAN.md                方案与阶段规划（会随需求更新）
├─ docs/
│  ├─ handover.md         本文件
│  └─ phase3c.md          0.3.19~0.3.22 的变更记录
├─ .decomp/               反编译的 Assembly-CSharp 参考代码（见第 7 节）
├─ src/                   C# 源码「旧线」（0.3.16），部分文件被新线复用
├─ flight-test/           C# 源码「新线」（0.3.22），当前唯一在维护的线
├─ unity3a/               Unity 工程：打 AssetBundle + 离线自检
├─ assets/                Blender/FBX/贴图（Assembly.blend、H6J.fbx、GearDeploy/Retract.fbx…）
├─ bundle/mistel3a        AssetBundle 产物（14.26 MB，随 DLL 一起部署）
├─ tools/                 Blender 脚本、构建部署脚本
└─ flight-test/backup-*   每次部署前自动备份的旧 DLL
```

### 3.1 `src/` vs `flight-test/` 的关系（重要）

- `flight-test/H6JMistel.csproj` 编译：`flight-test/*.cs` + `../src/{AirframeRig,Bolt,CarrierGuard,DamageRegion,ExitGate,MountedGear}.cs`。
- `src/H6JMistel.csproj` 是旧线（0.3.16），**输出路径直接指向游戏插件目录**。单独 build 它会把已部署的新版覆盖成 0.3.16。
  → **除了 `tools/build_flight_test.ps1 -Deploy`，不要单独 build `src/`。**

### 3.2 源码类职责

| 文件 | 职责 |
|---|---|
| `Plugin.cs` | BepInEx 入口、配置项、AssetBundle 加载（`Mistel` / `H6JFree` / `Separated`）、全部 Harmony 补丁 |
| `Mounted.cs` | 核心：机库出生定位、挂载质量/阻力/气动、出库碰撞隔离、地面转向/悬挂/刹车、武器站注册、**分离 `Release()`** |
| `MountedGear.cs` | 挂载期起落架状态机（转发 `Aircraft.SetGear` → 轰-6J 动画 + 轮组碰撞） |
| `FreeFlight.cs` | 回退分支的独立飞行体（涡喷、气动、起落架、悬挂、损伤） |
| `FlightModel.cs` | 双发涡喷 + 挂载期操纵力矩的共享物理参数 |
| `AirframeRig.cs` | 舵面铰链/变形/分区损伤/部件脱落 |
| `Bolt.cs` | 自定义 `Weapon` 子类：发射即调用 `Mounted.Release()` |
| `CarrierGuard.cs` | 出生时对母机碰撞体做保护/恢复 |
| `ExitGate.cs` | 出库距离判定（尾端越过门槛 + 无重叠） |
| `DamageRegion.cs` | 分区损伤绑定 |

### 3.3 Harmony 补丁一览（`Plugin.cs`）

| 补丁目标 | 作用 |
|---|---|
| `LoadoutSelector.AssignAircraft` | 配装界面：显示 Mistel 按钮、预览模型、隐藏原挂载 |
| `Spawner.SpawnAircraft` | 修正出生高度（把机库默认抬升换成 8.623833 m） |
| `Aircraft.set_NetworkspawningHangar` | 识别「这是本 Mod 的机库出生」并挂 `Mounted` |
| `Aircraft.SpawnedInPosition` | 地面出生时把 `radarAlt` 归零 |
| `Unit.InitializeUnit` | 初始化时 `Mounted.Install()` |
| `WeaponManager.OrganizeWeaponStations` / `InitializeWeaponManager` | 注册并补注册「爆炸螺栓」武器站 |
| `Aircraft.SetGear(bool)` | 挂载期把收放指令转发给轰-6J |
| `PilotPlayerState.PlayerControls`（Transpiler） | 让原版 `G` 键读到轰-6J 的起落架状态 |

---

## 4. 构建与部署

### 4.1 唯一正确的命令

```powershell
Set-Location 'E:\NOmod\H6J逆天导弹项目'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build_flight_test.ps1 -Deploy
```

脚本做四件事：
1. 把 `flight-test/{FlightModel,FreeFlight}.cs`、`src/{MountedGear,AirframeRig}.cs` 复制进 `unity3a/Assets/`；
2. 跑 Unity batchmode `PilotCheck.Run`，要求日志出现 **两次** `PILOT neutral and disabled elevator OK`，否则中止；
3. `dotnet build flight-test/H6JMistel.csproj -c Release`；
4. 校验 `flight-test/bin/Release/mistel3a` 与已安装资源包哈希一致 → 备份旧 DLL 到 `flight-test/backup-<时间戳>` → `File.Replace` 原子部署 → 哈希复核。

不带 `-Deploy` 只编译不部署。

### 4.2 重新生成资源包（改模型/贴图时才需要）

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build_phase3a.ps1
```
它复制 FBX/贴图 → Unity `Pack.Run` 打包校验 → 用旧线 `src/` 编译并部署。
**注意**：这条脚本走的是旧线（0.3.16），跑完需要再用 4.1 重新部署新线。
Blender 侧脚本是 `tools/blender_setup.py` + `tools/verify.py`，产物写到 `assets/`。

### 4.3 部署产物核对（当前）

| 文件 | 大小 | 哈希 |
|---|---|---|
| `H6JMistel.dll` | 82,432 B | `917919F9ACD9…871B4B36`（0.3.22） |
| `mistel3a` | 14,265,021 B | `50DEA07E8060…` |

`mistel3a` 内含三个预制体：`Mistel`（39 Box + 5 Sphere 碰撞体，含起落架动画）、`H6JFree`（44 个碰撞体）、`Separated`（分离后底座）。

---

## 5. 已核实的游戏 API（不要凭猜，改代码前先看 `.decomp/`）

`.decomp/` 下是用 `ilspycmd` 从 `Assembly-CSharp.dll` 反编译出来的**参考实现**（不是工程的一部分，不参与编译）。

| 需求 | 真实 API |
|---|---|
| 判断母机 | `Aircraft.definition.jsonKey == "Multirole1"`（KR-67 Ifrit） |
| 生成导弹（本 Mod 的核心） | `Spawner.SpawnMissile(MissileDefinition missile, Vector3 launchPosition, Quaternion rotation, Vector3 velocity, Unit target, Unit owner)`，`[Server]`，返回 `Missile`；内部做了 `Instantiate` + 速度 + `NetworkHQ` + `ownerID` + `SetTarget` + `startPosition/startRotation` + `ServerObjectManager.Spawn` |
| 取玩家目标 | `aircraft.weaponManager.GetTargetList()` → `List<Unit>` |
| 导弹信息 | `Missile.definition.unitName`、`Missile.GetYield()`（当量）、`Missile.GetSeekerType()`、`Missile.SetTarget(Unit)` |
| 起落架 | `Aircraft.SetGear(bool)`、`Aircraft.gearState`、`LandingGear.GearState` |
| 地面转向输入 | `ControlInputs.yaw`（`PilotPlayerState.PlayerControls`） |
| 单位定义 | `UnitDefinition`：`jsonKey` / `unitName` / `unitPrefab` / `spawnOffset` / `mass` |
| 导弹定义 | `MissileDefinition : UnitDefinition`，`GetMass()` 取 `unitPrefab` 上 `Missile` 的质量 |

### 5.1 ALND-4 在游戏里的真实数据

- 显示名 **`ALND-4 (20kt)`**，预制体 **`CruiseMissile20kt`**，挂架 `CruiseMissile20kt_internalx2`（每架 2 发）。
- 定义资产就在 `NuclearOption_Data\resources.assets` 里（可用 `Resources.LoadAll<MissileDefinition>("")` 找到）。
- 本 Mod 取它的方式：`unitName == "ALND-4 (20kt)"` → `Spawner.SpawnMissile(...)`，然后把 `H6JFree` 模型挂上去当蒙皮。

### 5.2 出生链路（不改原版）

`Spawner.CmdRequestSpawnAircraft → TrySpawnAircraft → Airbase.TrySpawnAircraft → Hangar.TrySpawnAircraft → Hangar.SpawnAircraft → Spawner.SpawnAircraft`，`Hangar` 读 `spawnTransform`。

---

## 6. 关键数值与坐标

| 项 | 数值 |
|---|---|
| KR-67 根节点离地（机库出生） | `8.623833 m` |
| 轰-6J 根节点离地 | `3.323833 m` |
| 轰-6J 相对 KR-67（Unity） | `(0, -5.30, -3.00)` m |
| 分离后底座 | `Separated` 预制体，替换挂架锚点 |
| 轰-6J 翼面积 | `129.37 m²` |
| 轰-6J 空重 / 满油 | `26,100 kg` / `34,100 kg`（左右油箱各 4,000 kg） |
| 双发最大推力 | `4 × 45,000 × 129.37 / 150 ≈ 155.2 kN` |
| 巡航参考速度 | `250 m/s` |
| 附加阻力面积 | `5.03` |
| 出库门槛 | `80 m`（可配置） |

### 配置项（`BepInEx/config/nomod.h6j.mistel.cfg`）

| 键 | 默认 | 含义 |
|---|---|---|
| `Display/ShowFlight` | `true` | 飞行 HUD（转速/燃油/状态） |
| `Loadout/Enabled` | `true` | Mod 总开关 |
| `Loadout/Mistel` | `false` | 下次本地 KR-67 配装是否启用爆炸螺栓 |
| `Hangar/ClearanceMetres` | `80` | 出库恢复碰撞的水平距离 |
| `Payload/MassKg` | `34100` | 轰-6J 挂载质量 |
| `Payload/WingArea` | `129.37` | 挂载期翼面积 |
| `Payload/DragArea` | `5.03` | 挂载期附加阻力 |

> 配置文件里还有个 `[Flight] PracticeCircuit`，是 0.3.16 练习航线留下的历史键，当前代码不再绑定。

---

## 7. 版本历史

| 版本 | 内容 |
|---|---|
| 0.3.3 | 修：出生 KR-67 碰撞、起落架无法收放（改 Hook `SetGear`）、地面无法转向（`ControlInputs.yaw`）、挂架/武器栏消失 |
| 0.3.4 | 分区损伤、7 个舵面动画、分离后母机质量归 1 的修复 |
| 0.3.5 | 碰撞体 17 → 44、升降舵反向、撞地弹跳、出生散架加固 |
| 0.3.6 | 主关节强度 ×6、修复出生质量被重置（36,000 → 1,900）、加悬挂弹簧、加刹车 |
| 0.3.7 | 悬挂压缩动画、按「尾端 80 m」判定出库 |
| 0.3.8 | 组合体与机库碰撞彻底隔离（轮组改射线悬挂）、小车俯仰动画 |
| 0.3.9 | Q/E 导致雷达罩错位：禁用母机原生前轮转向、加关节位移诊断 |
| 0.3.10 | 双发、油箱、三轴操纵力矩、连杆双端解算 |
| 0.3.11 | 雷达罩独立约束、修复「先软后硬」、损伤改为变形而非消失 |
| 0.3.12 | 左右机翼各 6 个碰撞箱常开、出库期只屏蔽出生建筑 |
| 0.3.13 | 急刹点头陷地：前起落架渐进限位 + 射线延长 |
| 0.3.14 | 坠毁不再弹起、机翼/机鼻/尾部可物理脱落、取消损伤变色 |
| 0.3.15 | 配置开关 + 飞行状态 HUD |
| 0.3.16 | 练习航线 / 航点巡航 |
| 0.3.17 | 飞行性能：低速附加升力、滚转/俯仰增强、高速降舵效、三轴阻尼、襟翼 |
| 0.3.18 | 分离后外观替换为 AShM-300（**已删除**） |
| 0.3.19 | `flight-test` 新线：统一 `FlightModel` + `AirframeRig`，离线起飞/舵效自检 |
| 0.3.20 | 彻底删除 AShM-300 替换（源码、测试、构建脚本、文档） |
| 0.3.21 | 分离后生成原版 ALND-4 导弹单位 + 轰-6J 蒙皮，FreeFlight 降级为回退 |
| 0.3.22 | 增加分离诊断日志（定义数量、当量、导引头类型） |
| 0.3.23 | 组合体起飞：`AirframeRig` 去掉升降舵载荷的额外反向、低速抬头只在拉杆时生效；PilotCheck 增加俯仰符号与配平回归（GPT 完成） |
| 0.3.24 | 分离体改用轰-6J 机体：39 个机体碰撞箱、34,100 kg、129.37 m² 升力面、155 kN 涡喷推力；ALND-4 只保留制导/掠地/引信/核爆 |
| 0.3.25 | 修分离体不制导（`Missile.torque` 是 `float` 被误读成 `Vector3`，每帧抛异常中断力矩）；爆炸螺栓补 `WeaponInfo` 导弹数据，HUD 不再恒显示 OUT OF RANGE |
| 0.3.26 | 分离体巡航高度抬到 150 m（原版掠海高度是给 6 m 导弹定的）；加 25~90 m 前向撞击射线与海面判定，撞到就引爆 |
| 0.3.27 | 分离体按轰炸机手感调参（限速 ~420 ktn、俯仰 12°/s、滚转 35°/s、角速率阻尼）；挂 `AirframeRig` 让副翼/升降舵/方向舵跟着制导输入偏转；碰撞体改为启用整组 44 个 |
| 0.3.28 | 分离体接损伤系统：`AirframeRig` 五区损伤/变形/断件，撞击与中弹先损伤而不是直接消失；分区损伤联动气动（掉翼→升力与滚转、尾损→操纵效能、鼻/身损→阻力），只有靠近目标/贴地/结构崩坏才引爆 |
| 0.3.29 | 分离体数据面板：**F10 开关**，显示每架分离体的目标/速度/离地高度/距离/攻角/操纵量/结构值和五区损伤；日志改为 10 秒一条 |
| 0.3.30 | 修分离体打不动：分离时对母机的 `IgnoreCollision` 改为脱离 2 秒后自动恢复；给 44 个蒙皮碰撞体挂 `H6JDamageProxy`，子弹/破片/冲击波伤害现在能进入五区损伤模型 |
| 0.3.31 | 分离体当量改为 500 kt（`Payload/YieldKt` 可配），反射写 `Missile.blastYield` |
| 0.3.32 | 分离体单位名同步显示为 `ALND-4 (500kt)` |
| 0.3.33 | 损伤真正影响飞行：尾翼丢失→操纵权限 0 + 俯仰发散；结构归零（掉件）→ 推力/操纵全失、升力衰减、滚转失稳 |
| 0.3.34 | 分离体改分布式气动：左/右翼（各 64.7 m²）、左右平尾、垂尾五个升力面各自求局部攻角（含机体旋转）、升力、诱导阻力与失速，力作用在各自压心；损伤按面积缩放 |

> 0.3.19 之前的历史来自 Codex 会话记录：主会话 `C:\Users\Administrator\.codex\sessions\2026\12\13\rollout-2026-12-13T18-03-56-01a26edb-eb1d-7e71-9d27-64f18d4398ac.jsonl`，另有 12/14 两个小会话。
> 早期文档 `docs/architecture_research.md`、`docs/phase2_assets.md`、`docs/phase3a.md`、`docs/phase3b.md` 已被删除，本文件是当前唯一的技术汇总。

---

## 8. 已知问题与未验证项

| # | 问题 | 影响 | 建议 |
|---|---|---|---|
| 1 | **ALND-4 查找未实机验证** | 若 `Resources` 里没读到定义，会回退成 FreeFlight | 看日志 `ALND-4 lookup:`；为 0 就改走 Addressables 或按预制体名反查 |
| 2 | 分离体尺寸变大后的副作用 | 0.3.24 起用 33 m 机体、17 m 半翼展和 39 个碰撞箱，贴地飞行更容易提前触地引爆，转弯半径也变大 | 需要实测；必要时降低巡航高度或只保留机身/机翼中部碰撞箱 |
| 3 | 地面分离自爆 | 分离即上引信，20kt 核爆落在自己基地 | 可加「离地高度/离开机库」门限后才允许发射 |
| 4 | 无锁定直飞 | 没有目标时朝机头方向飞，撞地即爆 | 可选择强制要求锁定 |
| 5 | 气动仍是简化模型 | 无分布式失速、损伤后不对称升力、尾翼独立气动；组合体起飞速度偏高（实测离地 395.9 km/h / 773 m） | 若要真实手感需重做 `FlightModel` |
| 6 | 起落架动画仍有原始模型的局部穿插 | 原模型收起态本身就顶在一起 | 保留原姿态可接受 |
| 7 | 旧线 `src/H6JMistel.csproj` 直写游戏目录 | 误 build 会把部署版本降级成 0.3.16 | 建议把 `OutputPath` 改到 `src/bin` |
| 8 | 工程没有 git | 无法回滚 | 建议 `git init` 后把 `obj/bin/Library` 加进 `.gitignore` |

---

## 9. 日志与调试手册

关键日志（`BepInEx\LogOutput.log`，前缀 `[Info :H6J Mistel]`）：

| 日志 | 含义 |
|---|---|
| `Mistel manual flight test 0.3.22 ready` | 插件加载版本 |
| `Loaded mass root=… supported=…` | 挂载质量分配 |
| `KR-67: 5 wheels and 12 wing boxes active, 27 other boxes + upper suppressed` | 出生碰撞隔离 |
| `Hangar isolation: N shapes, 5 ray-supported wheels` | 机库形状数量 |
| `HUD 爆炸螺栓 (Explosive Bolts) [1] active=True` | 武器站注册成功 |
| `Clear of hangar at X m, rear=Y m. KR + H6J restored` | 出库恢复碰撞 |
| `Flight test liftoff: … ktn run=… ft elapsed=… s` | 起飞性能（单位为 ktn/ft） |
| `ALND-4 lookup: N definitions, prefab=CruiseMissile20kt` | 导弹定义查找结果 |
| `Mistel released as ALND-4 (20kt) yield=20000 seeker=…` | 分离成功转成原版导弹 |
| `H6J missile body: 39 hull boxes, mass=34100 kg, thrust=155244 N` | 分离体换装轰-6J 机体 |
| `H6J missile: N ktn alt=… ft alpha=… deg target=…` | 分离体每 2 秒的飞行状态 |
| `ALND-4 launch failed: …` / `ALND-4 missile unavailable` | 走了回退分支 |

常见现象 → 判断：

- **分离后没反应**：先看 `HUD … active=True` 和 `ALND-4 launch failed`。
- **分离后是普通飞机**：说明走了回退，看 `ALND-4 lookup` 的数量。
- **出生卡在机库/散架**：看 `Hangar isolation` 与 `Clear of hangar` 的距离，必要时调大 `ClearanceMetres`。
- **起落架按 G 没反应**：看 `Gear toggle native state reads patched: N`，N 应为非 0。

---

## 10. 下一步建议（按优先级）

1. 实机分离一次，确认 `ALND-4 lookup` 与 `Mistel released as … yield=20000`；若回退，改用 Addressables 加载定义。
2. 决定分离体的定位：只要核巡航导弹，还是保留「能自己飞、能降落」的飞机（两者目前是二选一）。
3. 给发射加安全门限（离地高度 / 已出库）避免地面自爆。
4. 把 `src/H6JMistel.csproj` 的输出路径改掉，统一只保留 `flight-test` 一条线。
5. `git init` + `.gitignore`，把这次会话的版本演进固化下来。
6. 若要修气动：`FlightModel.MountedStep` 是唯一的挂载期气动入口，先补分布翼面（内/外翼、平尾、垂尾）再调参。

---

## 11. 变更纪律（摘自 `AGENTS.md`）

1. 所有代码/脚本/文档只写在 `E:\NOmod\H6J逆天导弹项目` 内；`E:\NOmod` 下的原始模型只读。
2. 严禁修改游戏本体文件；产物只输出到 `BepInEx\plugins\H6JNukeMissile\`。
3. 写 C# 前必须先查 `Assembly-CSharp.dll` 真实签名（用 `.decomp/` 或 `ilspycmd`），不要猜 API。
4. `.csproj` 引用游戏 DLL 必须 `<Private>false</Private>`，禁止把游戏 DLL 复制到输出目录。
5. 按阶段推进，每阶段给出验证结果再进入下一阶段。

## 追加交接 0.3.23 · 组合体俯仰修正

本次仅调整挂载态。以 flight-test 工程为准，已部署，上一版 DLL 备份位于 flight-test/backup-20261214-143742。分离后的逻辑与参数未修改。

- src/AirframeRig.cs 去掉升降舵载荷的额外反向。flight-test/FlightModel.cs 只在拉杆时提供低速抬头辅助。副翼、方向舵和升降舵的可视动画方向保持原样。
- unity3a/Assets/Editor/PilotCheck.cs 用原版俯仰符号测试机头实际仰角。放轮、约 159 ktn 下拉杆半秒，旧版 -5.05°，新版 +5.02°。收轮过渡五档、松杆及失效检查通过。简化母机模型下，50,550 kg 离地 162.8 ktn、2,079 ft，58,340 kg 离地 175.0 ktn、2,909 ft。模拟结果仍需实机验证。
- 实机验证请保持放轮，记录正常拉杆后的机头反应。LogOutput.log 中 Pilot rotation 记录输入、仰角、角速度和轮组接地，Flight test liftoff 记录离地地速和滑跑距离。收轮时检查是否出现反向力矩。

详见 [v0.3.23 飞行与资产技术交接](flight_handover.md)，含复测顺序、构建入口和回滚校验。

## 追加交接 0.3.24 · 分离体换成轰-6J 机体

分离后仍然是原版 ALND-4 导弹单位（导引头、掠地、引信、20 kt 核爆都不动），但**飞行物理换成轰-6J**：碰撞箱、质量、升力面和涡喷推力。上一版 DLL 备份在 `flight-test/backup-20261214-144457`，部署哈希 `FC105EC7EFAFDDC8D231E0AB77EDFEABCD0AF2F3FBA57961545474AC4758E685`。

### 做法

1. `flight-test/H6JMissileBody.cs`（新文件）：挂到分离出来的导弹实体上。
   - 关闭导弹自身的碰撞体，启用蒙皮上 **39 个 BoxCollider**（5 个轮组球体保持关闭）。
   - `rb.mass = Payload/MassKg`（34,100 kg），重心归零、重算惯量，每帧校正一次质量（原版 `StartMissile` 会回写预制体质量）。
   - 每物理帧自己算升力/阻力：`CL = 2π·α`（过 15° 软失速，钳在 ±1.6），`CD = 0.03 + CL²/(π·AR·e)`，`S = 129.37 m²`，空气密度取原版 `Missile.airDensity`。
   - 沿机头加 **155,244 N** 涡喷推力（`FlightModel.Thrust`）。
   - 俯仰/偏航/滚转力矩仍用原版 `Missile.inputs × torque`（缩放 0.8），保留原版 `maxTurnRate`/`gLimit` 限制。
   - ⚠️ **`Missile.torque` 是 `float`（角加速度），不是 `Vector3`**：力矩要算 `inputs * torque`。0.3.24 曾把反射值强转成 `Vector3`，每帧抛 `InvalidCastException`，表现为推力/升力正常但**操纵力矩从未施加**、分离体直线飞行。
2. 两个 Harmony 补丁（`flight-test/Plugin.cs`）：`Missile.ApplyAero`（原版小翼面气动）与 `Missile.MotorThrust`（原版火箭发动机）在检测到 `H6JMissileBody` 时跳过；其他导弹不受影响。
3. 制导链路完全没碰：`OpticalSeekerCruiseMissile` 照常设 `aimPoint`，`Missile.Steering` 照常产生 `inputs`，`DetectCollisions`/`Warhead` 照常引爆。

### 复测要点

1. 分离后看 `H6J missile body: 39 hull boxes, mass=34100 kg, thrust=155244 N`。
2. 每 2 秒一行 `H6J missile: N ktn alt=… ft alpha=… deg target=…`：海平面满推力下速度应收敛在约 460~510 ktn（推力 155 kN 与阻力平衡），高度维持在原版掠地高度附近，`alpha` 平时应在个位数度。
3. 若速度掉到 100 ktn 以下或高度持续下沉，说明升力/推力配比不对，先调 `H6JMissileBody.Lift` 的斜率或推力系数。
4. 若分离后立刻核爆，优先怀疑大碰撞箱贴地触发引信（降低巡航高度阈值或减少碰撞箱）。
