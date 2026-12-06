# ASS_BodyFix 1.2.0

在合并版 1.1.0 的基础上，恢复火星小岛机场发射功能，并迁移、启用《Making History》的 Dessert Airfield 与配套火箭发射台，仍只使用一个 `ASS_BodyFix.dll`。
原有显示、相机和 KSC 地形恢复逻辑保持原样。

## 使用小岛机场

重启 KSP，进入飞机机库（SPH），在发射按钮旁的发射场选择菜单中选择“小岛机场”。飞机在原版机场自带的停机坪出生点生成，随后可滑行至跑道。

- 机场 City 锚点：北纬 25.91098361°、西经 64.06579869°。
- 跑道轴航向：56.13° / 236.13°；停机坪出生点保留原版自身姿态，不强制修改飞机朝向。
- 保留 `Config/10_MarsIslandAirfield.cfg`，它负责机场模型、方向和地基。该配置随发行包一起提供。
- 只在 ASS 的母星为 Mars，且原版 IslandAirfield City / SpawnPoint 都存在时启用。
- 将这个设施登记为 `stock` 类别，使沙盒、科研与生涯模式均可选择；不更改全局难度、其他发射点或存档探索记录。
- 不需要额外安装 Kerbal Konstructs，也不需要为该功能增加另一个 DLL。

## 机场兼容的实现范围

在主菜单首次尝试注册，并在原版生成机库发射场列表之前幂等检查。复用原生机场模型和 `SpawnPoint` Transform，创建新的 LaunchSite / SpawnPoint 运行时数据，避免沿用错误母星或坐标缓存。

全部绑定验证通过后才加入原版活动列表；注册前填入出生点地图坐标，避免新对象默认的零坐标用于地图标记。重复进入机库或切换存档不会重复添加。若有同名冲突、模型或出生点缺失，会记录原因并跳过，不删除机场模型。

飞机高度和姿态由 KSP 原有发射流程处理。插件不调用整套发射场重建，不移动浮动原点，也不为机场注册触发 PQS 地形重建。旧的 KSC 地形恢复模块仍按自身条件独立运行。

## Making History 沙漠设施

重启后，在飞机机库（SPH）的发射场列表选择 Dessert Airfield，在火箭装配大楼（VAB）选择 Dessert Launch Site；名称使用原版游戏的本土化标签。

- 机场锚点：南纬 41.75°、东经 99.2°；平台海拔 594 米。
- 火箭发射台与地面附属设施：约南纬 41.75710888°、东经 99.22130297°，距机场锚点约 1026 米。保留设施之间的原版米制距离。
- 保留原版真实跑道方向（约 0.96° / 180.96°）和各模型自身的比例、碰撞体、出生点与贴地偏移。
- 整地中心在机场锚点以南约 419 米。原版 `PQSMod_FlattenArea` 内圈 2000 米、外圈 4500 米；内圈平整到 594 米，外圈平滑衔接自然地形。整座设施位于内圈。
- 可编辑 `Config/11_MarsDesertLaunchSites.cfg` 中的机场锚点和平台高度，修改后重启。`enabled = false` 停用迁移；没有该配置时使用上述默认位置。
- 仅当已安装 Making History、ASS 母星为 Mars、原生设施及出生点完成绑定时，额外启用这两个发射场。沙盒、科研、生涯模式都可选，不修改存档难度。任务与场景模式继续遵循游戏规则。
- 模型从玩家自己的 DLC 资源包加载；本补丁不包含 DLC 模型或纹理，也不改写其资源包。

在游戏启动的 Instantly 阶段安装定向钩子，在原生 `SetupLaunchSites` 协程开始前纠正母星，在实例绑定前修改 City2 与 FlattenArea 的位置。游戏继续执行自己的资源加载、整地初始化、地形准备和设施定位；附属建筑及其昼夜灯光同步迁移。若已选中的实例不能安全定位，则阻止该实例注册，避免发布错误坐标的发射点。

## 包含的功能

- 天体信息面板：半径小于 1500 米时显示米；温度改为摄氏度，标题改为“温度”；气压按 Pa / kPa / atm 显示；海平面重力使用 m/s²。
- 小天体相机近裁剪修正：追踪站、飞行地图与普通飞行中的远景相机。
- 火星小岛机场：恢复 SPH 发射场列表登记、母星绑定与原生出生点。
- 火星沙漠设施：迁移并启用 Making History 原生机场、火箭发射台、附属建筑与整地平台。
- 跨存档火星 KSC 地形恢复：记录本进程最近进入 KSC 或飞行界面的存档名；进入另一个存档的 KSC 时，先等待 45 秒，再要求同一 PQS 和目标连续就绪 5 秒，最早约 50 秒重建一次火星地形。150 秒内未就绪就放弃。
- 初次进入存档、同一存档从飞行返回 KSC、飞行场景中均不会执行该恢复。离开场景、禁用组件、存档改变或异常都会取消，不重复尝试。

KSC 恢复调用现有的 `PQS.RebuildSphere()`，不是对地形加载根因的修复，也不检测画面是否已经恢复。触发条件满足时，即使地形已显示正常，仍会按原版补丁逻辑执行一次重建，可能短暂停顿。合并没有更改原有等待时间、地形参数、天体数据或存档。

## 安装与依赖

1. 退出 KSP 后，把包内 `GameData/AfterSolarSystem` 合并到对应目录。
2. **移除旧的 `ASS_KSCTerrainRecovery.dll`**，包括任何子目录中的副本；旧版 `ASS_BodyFix.dll` 用新版替换。否则两个地形恢复组件会分别执行。备份应放在 `GameData` 目录外。
3. 保留已有的 `GameData/000_Harmony/0Harmony.dll`。使用公共 Harmony 依赖，不修改或内置它。
4. 保留 ASS 自带的 `Localization/en-us.cfg` 和 `Localization/zh-cn.cfg`，其中已有 `#ASS_BodyFix_SeaLevelGravity` 标签；本次不另装重复的本土化文件。
5. 重启 KSP。已运行的游戏进程不会自动切换为新 DLL。

主 DLL：`GameData/AfterSolarSystem/ASS_BodyFix.dll`。
源码、构建器和测试：`GameData/AfterSolarSystem/_Source/ASS_BodyFix/`。
只需这一份功能 DLL；不再分发独立的 `ASS_KSCTerrainRecovery.dll`。

## 加载入口与日志

同一个程序集内包含五个 KSPAddon 类型：

- `ASSBodyFix.Loader`：主菜单启动一次，安装信息面板 Harmony 补丁。
- `ASSBodyFix.MapCameraFix`：主菜单启动一次，管理相机修正及恢复。
- `AfterSolarSystem.KSCTerrainRecovery.KSCTerrainRecovery`：按场景创建，保留跨场景的存档记录与取消逻辑。
- `ASSBodyFix.IslandAirfieldLoader`：主菜单启动一次，安装机场发射点注册检查。
- `ASSBodyFix.DesertLaunchSitesLoader`：Instantly 阶段启动一次，在原生设施初始化前安装迁移钩子。

日志前缀仍保留 `[ASS_BodyFix]` 和 `[ASS_KSCTerrainRecovery]`，便于对照旧日志；后者不代表仍需独立 DLL。
`completed=1 meaning=RebuildSphereReturned` 只表示调用返回，不能证明最终画面已经恢复。

机场注册成功会记录 `[ASS_BodyFix] Island airfield registered: body=Mars site=Island_Airfield ...`，再次检查有效绑定会记录 `Island airfield ready`。KSP 初始化较早阶段的原版 `Launchsite is not setup` 仍可能出现；应结合之后的兼容补丁日志判断注册结果。

沙漠钩子安装会记录 `Mars DLC launch-site hooks installed`，实例迁移记录 `Relocated Desert_Airfield to Mars ... platform=594 m` 和 `Relocated Desert_Launch_Site to Mars ...`。它们证明相应代码已执行，不替代进入游戏后的画面和发射验证。

## 从源码构建

需要 .NET SDK，以及本机 KSP 1.12 / Harmony 程序集。生成的 DLL 使用 KSP 自带的 .NET Framework / Unity 引用和 AnyCPU，不要求游戏玩家安装 .NET 8，不分发任何游戏程序集。

在本项目目录运行：

```sh
python3 Source/build.py --ksp-root "/path/to/Kerbal Space Program" --output "/path/to/build/ASS_BodyFix.dll"
dotnet run --project Tests/Tests.csproj -p:KspRoot="/path/to/Kerbal Space Program"
dotnet run --project RecoveryTests/Tests.csproj
dotnet run --project AirfieldTests/AirfieldTests.csproj
dotnet run --project DesertTests/DesertTests.csproj
```

输出文件名必须为 `ASS_BodyFix.dll`。构建器不自动安装或删除旧 DLL。
各套测试使用不同的 KSP/Unity 替身，故保留为独立测试项目。

## 验证范围

- 以本机 KSP / Unity / Harmony 真实引用编译成功，警告视为错误。
- 信息面板与相机原有 356 项检查通过。
- 地形恢复原有 12 项生命周期模拟通过，覆盖时序、场景取消、跨存档、异常、界面就绪及地图导出抑制。
- 小岛机场注册新增 34 项模拟通过，覆盖重复调用、依赖就绪、对象替换、失败重试、地图坐标和模式兼容。
- 沙漠设施新增 36 项模拟通过，覆盖原生资源筛选、米制布局与航向、整地平台、昼夜灯光、DLC/游戏模式筛选、失败隔离、重复注册及机库列表。
- 真实资源核对了原生出生点及其下方碰撞面；出生点位于停机坪地面上方约 0.237 米。任意尺寸飞机的碰撞与滑行空间仍需游戏中检查。
- 沙漠原生飞机出生点高于跑道碰撞面约 0.034 米，火箭出生点高于发射台碰撞面约 0.340 米。实际载具离地高度继续由 KSP 调整。
- 程序集入口与引用检查通过；原有全部 51 个方法的 IL 保持不变。

以上为主机端与程序集验证，本次机场兼容尚未进行游戏内重启和发射测试。
