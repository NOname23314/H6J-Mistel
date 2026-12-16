## Phase 3C 现状（2026-12-14）

### 0.3.22：分离后变为 ALND-4 导弹单位

爆炸螺栓释放后不再生成插件自己的飞行体，而是调用原版 `Spawner.SpawnMissile(MissileDefinition, 位置, 姿态, 速度, 目标, 母机)` 生成一具真正的 **ALND-4（20kt）** 巡航导弹单位，然后把轰-6J 模型作为蒙皮挂到导弹实体上（导弹自身渲染件关闭）。

- 制导、寻的、引信、20kt 核爆与伤害结算全部由原版 `Missile` / `Warhead` 逻辑处理，插件不写任何导引或爆炸算法。
- 目标取玩家当前锁定列表的第一个单位；无锁定时按原版逻辑朝机头方向飞。
- 轰-6J 蒙皮关闭全部碰撞体，不参与物理；实体仍用 ALND-4 自己的刚体、质量与碰撞体。
- 找不到 ALND-4 定义（例如 `Resources` 未加载）或 `SpawnMissile` 失败时，自动回退到 0.3.19 的独立 `FreeFlight` 飞行，并在日志记录原因。

日志关键字：`ALND-4 lookup:`（定义数量与预制体名）、`Mistel released as ... yield=... seeker=...`、`ALND-4 launch failed:`。

### 0.3.19 起：移除分离后的 AShM-300 替换

分离后不再把轰-6J 换成 AShM-300 外观或导弹单位。爆炸螺栓分离后只生成一具独立的轰-6J（`FreeFlight`），保留自身模型、舵面、起落架与飞行物理。

已删除的产物：

- `flight-test/ReleaseAppearance.cs`
- `unity3a/Assets/ReleaseAppearance.cs`
- `unity3a/Assets/Editor/AppearanceTest.cs`
- `unity3a/appearance.log`
- `Mounted.Release()` 中的 AShM-300 外观切换调用
- `src/Mounted.cs` 中实例化 `Missile` 预制体、设置目标并调用 `StartMissile` 的整段旧分支

`tools/build_flight_test.ps1` 不再拷贝 `ReleaseAppearance.cs`，日志中也不会再出现 `Release appearance: AShM-300`。

### 保留内容

- 配置开关与飞行状态 HUD（0.3.15）
- 练习航线 / 航点巡航（0.3.16）
- 飞行性能调整（0.3.17）
- 统一 `FlightModel` 与 `AirframeRig`（0.3.19 飞行测试线）
