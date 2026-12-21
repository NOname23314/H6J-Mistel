# H6J-Mistel

适用于 Nuclear Option 0.35（Unity 6）。旧版游戏请使用 v0.3.35。

《Nuclear Option》单人娱乐向 Mod：用历史上的「槲寄生（Mistel）」组合机方案，把一架完整的 **轰-6J** 驮在 **KR-67 Ifrit** 机背上。用轰-6J 的起落架起飞、操纵组合体，按下武器发射键触发**爆炸螺栓**完成分离——轰-6J 随即变成一枚核巡航导弹，同时保留轰-6J 自己的外形、碰撞体、气动、发动机和损伤系统。

> English documentation: [README.md](README.md)

![KR-67 驮着轰-6J](docs/images/mounted.png)

## 功能

- **仅 KR-67 可用的 Mistel 配装** —— 开启后武器槽位只保留一个 `Explosive Bolts（爆炸螺栓）`。
- **完整的挂载物理** —— 挂载期间把轰-6J 的质量、阻力、翼面积和双发推力加到 KR-67 上；地面支撑和滑跑由轰-6J 的起落架承担。
- **正常机库出生** —— 不强制跑道出生。组合体先与机库碰撞隔离，机尾越过设定距离（默认 80 米）且不再重叠后恢复全部碰撞。
- **原版操控** —— 挂载期间 `G` 键转发给轰-6J 起落架，`Q/E` 控制前轮转向，原版武器发射键触发分离。
- **分离为真正的导弹单位** —— 轰-6J 会生成游戏原生 **ALND-4** 巡航导弹（`INS / Opt.` 导引头、掠地飞行、引信、核战斗部）。制导与爆炸全部走游戏原版 `Missile` 逻辑；轰-6J 提供自己的模型、44 个碰撞体、质量、分布式升力面气动和约 155 kN 涡喷推力。
- **默认 500 kt 当量**，可通过 `YieldKt` 配置（1–10000）。
- **损伤系统** —— 左翼、右翼、尾翼、机鼻、机身五个损伤区，支持变形、部件脱落和真实的气动影响；撞击与中弹会先损伤机体，而不是直接消失。
- **F10 数据面板** —— 显示每架分离体的目标、速度（ktn）、离地高度（ft）、目标距离（nm）、攻角、操纵量、结构完整性和五区损伤。
- **单文件发布** —— 模型、贴图、动画和资源包全部内嵌在 `H6JMistel.dll` 中，需单独安装 Blueprinter。

![分离后的轰-6J](docs/images/released.png)

## 依赖

- **Nuclear Option**（Steam、Windows、Mono 版）—— 仅支持单人；Mod 在非单人主机环境下会自动关闭。
- **BepInEx 5**（x64，实测 5.4.23.5）。BepInEx 自带 Harmony，本 Mod 依赖它。
- **Blueprinter 2.2.1**。启动前单独安装到 BepInEx/plugins，只保留一份。编译默认引用 Blueprinter_2.2.1.dll，可用 `-p:BlueprinterPath="DLL 完整路径"` 指定其他位置。

## 安装（玩家）

1. 为 Nuclear Option 安装 BepInEx 5，先启动一次游戏让 BepInEx 生成目录。
2. 从 [Releases](https://github.com/NOname23314/H6J-Mistel/releases/latest) 下载最新的 `H6JMistel.dll`。
3. 把 `H6JMistel.dll` 复制到：

   ```
   <Nuclear Option>\BepInEx\plugins\H6JMistel.dll
   ```

   （放子目录也可以。如果你之前用过需要单独 `mistel3a` 文件的旧版本，可以直接把 `mistel3a` 删掉——0.35 已全部内嵌。）
4. 启动游戏。`BepInEx\LogOutput.log` 中应出现：

   ```
   Loading [H6J Mistel 0.35.2]
   ...
   [Info   :H6J Mistel] Blueprinter Mistel 0.35.2 ready
   ```

## 使用

1. 开始一个**单人**任务，打开机库配装界面。
2. 选择 **KR-67 Ifrit**，左下角会出现按钮：
   - `KR-67 | Select Mistel`：点击一次切换为组合体配装，武器列表变为只有一个 **`Explosive Bolts`** 武器站。
3. 正常出生、滑行。轰-6J 在下，由它的起落架支撑；KR-67 起落架处于收起状态。
   - `G` 收放轰-6J 起落架。
   - `Q/E`（偏航输入）在地面控制前轮转向。
   - 滑出机库：机尾越过设定距离（默认 80 米）后恢复碰撞。
4. 起飞。组合体手感偏重，使用正常的俯仰/滚转/偏航操作。
5. **用原版武器发射键发射 `Explosive Bolts`**。KR-67 丢掉支架并恢复为普通 KR-67（保留分离底座）；轰-6J 变成 **ALND-4 (500kt)** 巡航导弹，飞向当前目标列表中的第一个单位。
6. 随时按 **F10** 开关分离体数据面板。

### 按键

| 按键 | 作用 |
|---|---|
| `G` | 起落架（挂载期间转发给轰-6J） |
| `Q` / `E` | 偏航 / 前轮转向 |
| 原版武器发射键 | 发射爆炸螺栓，完成分离 |
| `F10` | 开关分离体数据面板 |
| `Alt+L` / `Alt+T` | 回退模式专用（找不到 ALND-4 定义时）：下降滑停 / 再次起飞巡航 |

### 注意

- **不要在低空或自己的基地附近发射。** 分离体是一枚已解除保险的核导弹：撞地，或在距目标 600 米内命中会直接引爆（默认 500 kt）。
- 没有选定目标时，分离体会朝机头方向巡航，硬撞后引爆。
- 分离后的轰-6J 体积很大（机长 33 米、翼展 34 米），碰撞体是完整的轰-6J 碰撞集，包含全部机翼和尾翼。

## 配置

首次启动后生成配置文件：

```
BepInEx\config\nomod.h6j.mistel.cfg
```

| 段 | 键 | 默认 | 含义 |
|---|---|---|---|
| `Display` | `ShowFlight` | `true` | 显示挂载态轰-6J 的燃油/发动机 HUD |
| `Loadout` | `Enabled` | `true` | Mod 总开关 |
| `Loadout` | `Mistel` | `false` | 下次本地 KR-67 机库出生是否启用 Mistel 配装（由游戏内按钮切换） |
| `Hangar` | `ClearanceMetres` | `80` | 出生后需要滑出的距离，超过后恢复碰撞 |
| `Payload` | `MassKg` | `34100` | 轰-6J 挂载/分离后的质量 |
| `Payload` | `WingArea` | `129.37` | 轰-6J 翼面积（m²） |
| `Payload` | `DragArea` | `5.03` | 挂载轰-6J 的附加阻力面积 |
| `Payload` | `YieldKt` | `500` | 分离体战斗部当量（kt，范围 1–10000） |

## 玩法说明

- **目标选择**：分离体使用原版 ALND-4 的导引头和掠地逻辑。分离时取当前目标列表的第一个单位；发射前请用原版雷达/目标系统锁定目标。
- **损伤**：分离后的轰-6J 与挂载态共用同一套五区损伤骨架，会承受撞击、子弹、破片和爆炸伤害。机翼受损减少该侧升力，尾翼被毁会失去俯仰/偏航稳定性，结构被打穿则失去推力和操纵。部件会作为带刚体的残片脱落。
- **引爆条件**：距目标 600 米内、离海面/地面 20 米以内，或结构完整性降到 25% 时引爆。其他位置的撞击只损伤机体。
- **与母机的碰撞**：分离瞬间会暂时忽略与 KR-67 的碰撞，约 2 秒后两者分开时自动恢复。
- **仅限单人**：多人/多玩家主机环境会主动禁用本 Mod。

## 已知限制

- 针对当前 Steam 版 Nuclear Option 开发。游戏更新若改动 `Assembly-CSharp`，Harmony 补丁或 API 可能失效。
- 分离体使用原版 ALND-4 单位定义并把名字改成 `ALND-4 (<当量>kt)`；其雷达/单位分类仍是游戏原版的导弹分类。
- 不会自动索敌——发射前需要选好目标。
- 不支持多人。
- 仓库内的 `docs/handover.md`、`docs/flight_handover.md`、`docs/phase3c.md` 是开发中途的历史记录，可能有旧版本信息；以本 README 和源码为准。

## 从源码构建

### 前置

- .NET SDK 9（见 `global.json`）和 Nuclear Option 0.35 游戏程序集。
- 已安装 Nuclear Option，并在游戏目录中装好 BepInEx 5（工程只引用 `Assembly-CSharp.dll`、`Mirage.dll`、Unity 模块和 BepInEx 核心 DLL，不会复制或分发游戏文件）。
- 可选：Unity **2022.3.62f2**，用于从 `unity3a/` 重新打包 AssetBundle。

### 编译插件

```powershell
dotnet build flight-test/H6JMistel.csproj -c Release -p:GameRoot="D:\Program Files (x86)\steam\steamapps\common\Nuclear Option"
```

输出：`flight-test/bin/Release/H6JMistel.dll`（约 16 MB，因为资源包和视觉帧数据作为嵌入资源编入 DLL）。

把它复制进 `BepInEx\plugins\` 即可测试。

### 可选：重新打包资源包

Unity 工程在 `unity3a/`。Unity 2022.3.62f2 安装在默认路径时，完整流程脚本为：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build_flight_test.ps1
```

脚本会把共享运行时代码复制进 Unity 工程，在批处理模式下运行 `PilotCheck` 回归，然后编译 DLL；加 `-Deploy` 会把结果部署到游戏的 `BepInEx\plugins\H6JNukeMissile\`。脚本中的 `$game` 和 Unity 路径是原开发机路径，使用前请改成你的安装位置。

手动重新打包：用 Unity 2022.3.62f2 打开 `unity3a/`，运行编辑器方法 `Pack.Run`。产物为 `bundle/mistel3a`，`.csproj` 会将其嵌入 DLL。

### 仓库结构

```
flight-test/        当前插件源码（编译入口：flight-test/H6JMistel.csproj）
  Plugin.cs         BepInEx 入口、配置、F10 面板、Harmony 补丁
  Mounted.cs        KR-67/轰-6J 组合体：配装、出生、物理、分离
  H6JMissileBody.cs 分离体：物理、起落架/碰撞接管、损伤绑定
  H6JAero.cs        分布式升力面气动
  H6JDamageProxy.cs IDamageable 代理，让来袭火力能打到机体损伤系统
  FlightModel.cs    喷气推力与挂载飞行模型
  FreeFlight.cs     找不到 ALND-4 时的回退飞行
src/                当前插件编译用到的共享代码
  AirframeRig.cs    操纵面、五区损伤、部件脱落
  VisualDamage.cs   外观变形/损伤处理
  Bolt.cs           自定义爆炸螺栓武器
  MountedGear.cs    挂载态起落架、转向和悬挂
  CarrierGuard.cs   出生时的碰撞保护
  ExitGate.cs       出库净空判断
  DamageRegion.cs   损伤绑定辅助
  （这里的 Plugin.cs、Mounted.cs、FreeFlight.cs、FlightModel.cs、H6JMistel.csproj 属于旧的
    0.3.16 分支，当前构建不使用）
unity3a/            Unity 工程：资源包打包和离线编辑器自检
assets/             模型、FBX、贴图和视觉帧数据
bundle/             打包好的 AssetBundle（嵌入 DLL）
docs/               开发记录和截图
tools/              构建、Blender 和验证脚本
```

`assets/` 只保留当前构建使用的最终资源集；旧版 Blender 迭代和预览渲染图不在仓库中。

## 致谢

- Mod、代码与轰-6J 模型整合：**NOname23314**
- Nuclear Option 及其原版单位（KR-67 Ifrit、ALND-4）归 **Shockfront Studios** 所有
- 基于 BepInEx 5 与 Harmony 构建

## 许可

源码使用 MIT 许可证——见 [LICENSE](LICENSE)。随 Mod 分发的 3D 模型与贴图仅用于 Nuclear Option 中的本 Mod，相关权利归原作者所有。
