# H6J-Mistel 飞行与资产技术交接 · v0.3.23

**接手第一步**　先重启游戏验证 0.3.23。磁盘上的插件与 Release 构建产物一致，最近一次 BepInEx 日志仍是 0.3.22。尚不能据此宣布实机起飞问题已解决。

本篇补充 [原交接文档](handover.md)，范围为挂载组合体的手动飞行、外观资产、地面物理、验证和版本恢复。此次没有改动分离后的行为。速度用 ktn，距离和高度用 ft，升降率用 ft/min。源码与 Unity 坐标仍按米、秒、千克计算。

## 找到实际运行的代码

根目录为 E:\NOmod\H6J逆天导弹项目。先读 AGENTS.md。当前工程入口是 flight-test/H6JMistel.csproj，目标 net472。Unity 2022.3.62f2，BepInEx 5，Harmony。游戏程序集按引用使用，不随插件复制。

| 文件 | 维护内容 |
|---|---|
| flight-test/Plugin.cs | 版本号、配置、单人模式检查和 KR-67 配装界面 |
| flight-test/Mounted.cs | 挂载期输入、质量、滑跑、起落架指令和离地记录 |
| flight-test/FlightModel.cs | MountedStep 负责组合体推力、增升、阻尼和舵效调度 |
| src/AirframeRig.cs | 舵面枢轴、实际偏角、作用力、损伤和部件断离 |
| src/MountedGear.cs | 轮组接地、转向、刹车、悬挂和小车连杆 |
| src/CarrierGuard.cs、src/ExitGate.cs | 保护母机部件惯量，检查出库距离与碰撞净空 |
| unity3a/Assets/Editor/PilotCheck.cs | 两档质量的起飞、推拉方向、松杆和损伤回归测试 |

flight-test 通过项目文件直接编译上述共享 src 文件。src 中另有同名的 Mounted.cs、FlightModel.cs 和 Plugin.cs，修改这些同名文件不会更新当前测试版。Unity 工程中的脚本副本在构建时会被覆盖。

## 资产与地面接触

- 原始 E:\NOmod\H6J-Mistel.blend 只读。用 assets/Assembly.blend 检查组合体，COL_ 代理网格用线框显示。KR-67 在上，轰-6J 在下，下机相对上机根节点的 Unity 偏移为 (0, -5.30, -3.00) 米。
- assets 下的 H6J.fbx、MountedReference.fbx、PylonSeparated.fbx 和 textures 分别提供机体、组合参考、支架底座与贴图。GearDeploy.fbx 和 GearRetract.fbx 各约两秒。第 1、121 帧为收起态，第 61 帧为展开态。
- H6J_Colliders.fbx 为源代理。打包时细分为 39 个箱体和 5 个轮组球体，其中主翼左右各 6 个实体箱。不要按源文件的对象数量判断运行时碰撞是否完整。
- 保护期间轮组靠射线悬挂支撑，主翼仍与地面接触。机库净空按最后端判断，距离默认约 262 ft。若保护持续过久，比较日志 Clear of hangar 的行程和 rear，并检查重叠检测。不要直接缩短保护距离掩盖问题。
- 空载主轮小车前低后高，接地转平。急刹时观察前轮和机鼻是否下沉。原涂装保留，重损部件可断离。

## 本轮修复和依据

原有舵面动画和作用力均存在。错误出在 SurfaceForces 对升降舵额外反向，放轮时抬头辅助会放大该错误。本版移除该反向，并让低速抬头辅助只在拉杆时生效。保留原有可视偏角。默认下机 34,100 kg 已含燃油，翼面积 129.37 平方米。均为当前模组设定，不能用作真实机型性能数据。

在约 159 ktn 的隔离测试中，放轮拉杆半秒的机头仰角由 −5.05° 改为 +5.02°，推杆半秒为 −2.59°。轮组展开比例从 100% 到 0% 每隔 25% 验证一次，两个方向均通过。升降舵完全损坏时应失去对应辅助力矩。

| 组合体总重 | 离地地速 | 滑跑 | 时间 |
|---|---:|---:|---:|
| 50,550 kg | 162.8 ktn | 2,079 ft | 15.2 s |
| 58,340 kg | 175.0 ktn | 2,909 ft | 19.4 s |

以上来自 unity3a/pilot.log 中 updated=True 的记录。跑道为平面，母机推力与基础升力为简化输入，测试未载入完整游戏飞控。updated=False 是无舵面对象的对照分支，不能当作 0.3.22 的实测值。

## 复测顺序

1. 重启后确认 BepInEx/LogOutput.log 出现 Loading [H6J Mistel 0.3.23]。配置文件为 BepInEx/config/nomod.h6j.mistel.cfg。Loadout 下的 Enabled 控制启动，Display 下的 ShowFlight 控制显示。
2. 同机场、相同载油和飞控设置，先核对 Loaded mass。直线滑跑并保持放轮，轻拉、回中，观察机头角度变化。Pilot rotation 每约半秒记录杆量、仰角、角速度和接地状态。若输入方向与预期相反，保留日志并记录轴反转和飞行辅助设置。
3. 正常起飞，检查 Flight test liftoff 的地速、滑跑和耗时。离地判定要求连续脱离接地约 0.3 秒。收轮时确认俯仰方向不翻转，松杆后角速度衰减。记录实际结果，不用模拟值替代。
4. 单独复测 Q/E 转向、前轮急刹、组合体出库和落地。若只在机库保护期间异常，同时保存 Hangar isolation、KR nose offset 和 Clear of hangar 日志。

## 构建、部署和回滚

在项目根目录的 PowerShell 中执行。首行只测试和构建。需要发布时退出游戏后执行第二行。

```powershell
./tools/build_flight_test.ps1
./tools/build_flight_test.ps1 -Deploy
```

脚本调用 PilotCheck.Run，检查两种质量的回归结果，再编译 Release。部署前要求已安装资源包与构建包哈希相同，只替换 DLL。资源包不匹配时先核查来源。旧的 build_phase3a.ps1 使用不同工程入口。

游戏根目录为 D:\Program Files (x86)\steam\steamapps\common\Nuclear Option。插件目录为 BepInEx/plugins/H6JNukeMissile/。本次 Release 为 0 警告、0 错误，已核对以下 SHA-256。

| 文件 | SHA-256 |
|---|---|
| v0.3.23 H6JMistel.dll | 701B29344E752EBCD695C2CF5CC70075C79DD4AD76A522EA5F3B4C185EC5B7B6 |
| 共用 mistel3a | 50DEA07E8060D3085E1FD00E26A1EEE867189963B474FB5AE2ECC0EC79BE261C |
| v0.3.22 备份 DLL | 917919F9ACD9963632386A1231A09B45C6FFE3C09FADE2A37E52CAF2871B4B36 |

如需回滚，退出游戏，将当前 DLL 另存到项目内新的备份目录。核对 flight-test/backup-20261214-143742/H6JMistel.dll 与上表旧版哈希一致，确认资源包未变化后，用备份替换插件目录的同名 DLL。重启后检查版本日志。不要覆盖游戏 Managed 目录。
