# ASS_BodyFix 1.5.1

包含显示、相机、KSC 地形恢复、发射设施、EVE 地图云层和恒星辐射／视觉光照功能；1.5.0 增加四处原版隐藏发射台的火星迁移与解锁，仍只使用一个 `ASS_BodyFix.dll`。
原有显示、相机和 KSC 地形恢复逻辑保持原样。

## 四处隐藏发射台的定位兼容修订（1.5.1）

2026-12-08 实机日志显示：六面火星高度图已经载入，但从 Glacier Lake 发射时，`PQS.StartSphere → PQSCity2.OnPostSetup → Orientate → LaunchSite.SetSpawnPointsLatLonAlt` 抛出空引用。FlightDriver 中止飞行，返回航天中心时同样失败，表现为只剩天空、地形未初始化。用户关闭四处隐藏设施后，使用 Dessert Launch Site 正常，进一步把问题缩小到新增设施路径。

1.5.0 将附属建筑的内联 LaunchSite 记录置为 null，未在后续定位时维护原生“非发射设施、空出生点数组”的语义。1.5.1 改为独立、未注册、含初始化空数组的记录，并仅在本插件拥有的四个建筑群上于原生 Orientate 前维护该约束。真实火箭发射台的出生点不被清空，也不跳过原生定位。

旧日志未记录具体出错 City2，不能唯一证明哪个对象或调用者产生了非法记录。因此这版同时添加了对象级诊断：异常发生时记录 City2、所属角色、LaunchSite、spawnPoints 和缓存 Transform，原样保留原异常，不用全局吞异常掩盖失败。它是针对已发现不安全状态的修订，仍需要完整重启并重新启用四处设施后实际发射验证。

本次保留用户的 `ASS_BODYFIX_STOCK_SITES` 中 `enabled = False` 设置，不修改地形纹理、发射台坐标、甜品设施或存档。要复测时，可将该根节点的 enabled 改回 true，完整重启后从冰川湖试发射，并检查返回航天中心是否正常。原生调用链已加入测试，18 组、9,526 项断言通过；这些测试不替代实机结果。

## 原版隐藏火箭发射台（1.5.0）

完整重启 KSP 后，在火箭装配大楼（VAB）的发射场选择菜单中使用四处设施。它们是 KSP 1.12 原版设施，不依赖 Making History，也不再要求先靠近地点发现。保留原版名称与本土化，不改存档的探索记录。

| 发射台 | 火星位置 | 纬度 | 经度 | 参考海拔 |
|---|---|---:|---:|---:|
| Glacier Lake／冰川湖 | 用户指定的南极高原坐标 | −84.599320 | −21.000200 | 4399.322 m |
| Cove | 克律塞海湾西岸 | 18.173547 | −54.510851 | 65.055 m |
| Mahi Mahi | 埃律西昂外海岛屿 | 10.632265 | 160.240735 | 105.591 m |
| Crater Lake | 古瑟夫陨石坑湖南岸 | −15.456112 | 175.645409 | 63.792 m |

纬度北正、经度东正。后三处按当前六面高度图与原生地形噪声选在距水约 2–3 km 的陆地，300 m 范围内高差均小于 3.2 m。冰川湖保留用户坐标，该点位于陡峭南极高原，当前附近并无湖泊；配置用半径 400 m 的平整区与延伸至 800 m 的缓坡过渡，使完整设施落在海拔 4399.322 m 的平台内。无需修改高度图或清理天体缓存。

全部设置位于 `Config/10_LAUNCH_SITES_FIX.cfg`。`ASS_BODYFIX_STOCK_SITES` 中每个 `SITE` 指定内部 `name`、`latitude`、`longitude`、真北为 0／正东为 90 的 `heading`、初始化参考值 `groundAltitude`。平台与地点的位置分开配置；移动冰川湖时还需同步上方的 `ASS_GlacierLake_Flatten` 节点。插件以实际 PQS 表面定位，参考海拔不替代实际地形查询。

设置仅在完整启动时生效。`enabled=false` 或移除对应 SITE 可阻止下次启动时迁移；不支持在运行中移除已注册的设施。若完全关闭冰川湖，还可同时将它的 FlattenArea 的 enabled 设为 false。

插件只在 Mars 为母星、明确启用配置且原生定义匹配时运行。主发射台从玩家已安装的 stock prefab 克隆，附属设施沿用原版资源加载流程；发行包不包含游戏模型、材质或纹理。原生移动支架、碰撞体、出生点、LOD 与发射定位流程保留。成功绑定到 Mars 后才关闭发现要求。每栋附属建筑按基础支撑脚重新贴地并小埋 0.35 m，消除原 Kerbin 山坡高度造成的悬空。

使用独立 Harmony 标识 `AfterSolarSystem.ASS_BodyFix.StockSites`。日志 `Mars hidden stock launch-site hooks installed` 表示钩子安装，`Prepared Mars stock site ...` 表示模型克隆准备完成；这些日志不能代替实际发射验证。配置错误或资源冲突时会给出 `Mars stock sites:` 警告。

14 组主机测试、9,473 项断言通过；真实游戏引用编译成功。对比 1.4.0 的原有 176 个方法完整 IL 均不变，新增 30 个方法且没有新增程序集依赖。实际 Unity 碰撞、画面和各地点发射仍需重启后检查。测试见 `StockTests/README.md`，静态审查见 `StockSiteAudit/`。

## 自动视觉光照（1.4.0）

在 `Config/11_StellarRadiation.cfg` 的 `STAR` 节点中：

```cfg
STAR
{
    name = Sun
    effectiveTemperature = 5640.81
    autolightSunluminance = 1
    visualExposureExponent = 0.25
}
```

`name` 匹配天体内部名称。`autolightSunluminance` 是 ASS_BodyFix 扩展参数，不是原生 Kopernicus Light 参数；0 或省略关闭，1 为默认视觉倍率，正数可调整明暗。`visualExposureExponent` 为 (0,1]，省略使用 0.25；设置 1 使用线性照度比例，仍受最大强度 8 的显示限制。编辑 CFG 后完整重启 KSP。未开启此功能的其他恒星保留原视觉配置。关闭后采用太阳模板或其他 CFG 提供的曲线，不会自动恢复本次已移除的旧 ASS 手写曲线；需要完整回退时使用备份。

复用现有有效温度并读取实际 CelestialBody.Radius。半径与有效温度通过黑体光谱和 CIE 人眼视见响应得到相对可见光照度 q，以 R=695700000 m、Teff=5772 K 的参考太阳在 1 AU 处为 q=1。距离使用恒星中心距离，星内以光球半径为下限。现有热模型仍独立使用 Stefan–Boltzmann 总辐射光度；视觉选项不会修改温度、热通量、太阳能板归一化或行星气候参数。

用户选择了曝光压缩：显示目标为 `autolightSunluminance * q^visualExposureExponent`。0.25 是保留外太阳系可见度的显示映射，不是实际照度的衰减指数，也不是全画面相机曝光模拟。最终 Unity 灯光强度还会补偿光色归一化引入的明度差异，按现有渲染设置选取对应标量，之后限制到 8。不会修改全局 Gamma/Linear、lightsUseLinearIntensity 或其他灯光设置。

三个照明曲线和原生耀斑 brightnessCurve 自动生成。Local/IVA 使用米，Scaled 使用运行时缩放比例；耀斑横轴为原 sunAU/距离，保留已有 sunAU 和自定义耀斑纹理。耀斑强度是独立的光学显示约定，不等同于实测恒星表面辐亮度。太阳表面材质、ambient 补光、EVE/scatterer/TUFX 的其他效果不自动改写。

光色用黑体谱积分转成 sRGB：当前 5640.81 K 约为 RGB(255,240,230)，呈微暖白色。配置里也写有该颜色作为启动前回退。光谱积分使用 Wyman、Sloan、Shirley（2013）的 CIE 解析近似，缓存校准结果，不携带外部 CIE 数据表，数学实现和归因见 `Source/StellarVisualMath.cs`。它近似黑体恒星光谱，未模拟实际恒星吸收线。

每帧只在 Kopernicus 原来的 LateUpdate 开头同步所需参数；半径、shifter 或场景缩放改变后才重新生成曲线。Kopernicus 原有的地平线渐暗、givesOffLight、场景开关及耀斑遮挡流程继续执行。视觉功能使用独立 Harmony 标识；视觉专用参数或视觉 API 不兼容时只撤销视觉补丁，不撤销既有热修复。若共同使用的 name、effectiveTemperature、enabled 或 STAR 列表本身损坏，热加载器也会独立拒绝这份配置。

**ScaledSpace 限制：** Kopernicus 的缩放空间使用一个作用于整幅地图的平行光，强度由观察位置决定。此功能不会使地图中各颗行星同时拥有按各自日心距离计算的独立光源。不同 shader、显示器、后处理和大气散射也会影响最终像素，因此不能把 Unity intensity 称为绝对 lux。

原 `Config/04_KopernicusSettings.cfg` 中四条手写太阳曲线已移除。自定义耀斑、sunAU、物理 luminosity 回退值迁至太阳自身 CFG；FINAL 节点仅保留原太阳表面材质。

数学与运行时专项验证见 `MathTests/README.md`、`RuntimeTests/README.md`；编译和主机测试不代替 Windows/macOS 中的游戏画面验证。

## 恒星辐射与自动光度（1.3.0）

原版与已检查的 Kopernicus 把距恒星表面的距离代入辐射反平方公式。新补丁使用恒星中心距离，并在进入光球时以光球半径为下限，移除表面高度趋零造成的辐射奇点。这个边界仅使外部辐射模型有限，不是恒星内部的温度或能量输运模拟。

`Config/11_StellarRadiation.cfg` 的 `STAR` 节点使用天体内部名称 `name` 和以 K 为单位的 `effectiveTemperature`。运行时读取实际 `CelestialBody.Radius`，计算 `L = 4*pi*R^2*sigma*Teff^4`，其中 `sigma = 5.670374419e-8 W/(m² K⁴)`。不从 RGB 颜色或大气曲线猜测有效温度；没有 STAR 条目的恒星保持原有光度，只修正距离。关闭 `enabled` 并完全重启可禁用本功能。

太阳配置采用 `Teff = 5640.81 K`、当前半径 `1046402370 m`，得到 `L = 7.899232854873548e26 W`，约现实太阳的 `2.06354` 倍。Kopernicus 的 `Light/luminosity` 是母星半长轴位置的辐射通量，单位 W/m²，不是总瓦数或太阳光度倍数。当前母星火星的半长轴为 `228331230049.41 m`，对应 `luminosity = 1205.71432194556`。该回退值已由原来的 10000 校准为上述结果，1.4.0 将其从 `04_KopernicusSettings.cfg` 移至 `ASSKopernicus/_Sun/00_Sun.cfg`；运行时热模块会在半径、有效温度或母星基准改变后重新换算。

1.3.0 的热修复保留了灯光强度曲线、颜色、耀斑参数、`sunAU`、大气温度/压力曲线、`solarInsolation` 及 `radiationFactor`；1.4.0 可另行启用下述自动视觉光照。太阳光度校准会改变受到的恒星辐射；它不会自动重建所有行星的大气气候模型。保留原版日照遮挡及大气吸收计算。

已覆盖原版 `FlightIntegrator.CalculateSunBodyFlux`、Kopernicus 的 `Flux` 与 `CalculateFluxAt`。解析热模型读取上游 `solarFlux`，无需另外重写热积分器。后者同时供 Kopernicus 太阳能板使用，因此也要修复几何距离；太阳能板原有的 `1360 / SolarLuminosityAtHome` 额定输出归一化保持不变，不能把太阳板电量变化等同于热通量变化。

按配置轨道计算，水星近日点中心距约3624万公里，直射通量由约420.886 kW/m²降到47.859 kW/m²。这不是航天器温度预测；零件的吸收率、发射率、朝向、导热及大气激波仍参与计算。

**验证须完全退出并重启 KSP，使用新载具或异常加热发生前的存档。** 已经被加热至千万/亿K的零件仍保留原有温度；补丁不擅自重写存档或重置零件温度。不要用那台残留异常热量的飞船来判断新辐射模型是否生效。

## EVE 地图云层与极光

本机这版 EVE R5 内置地图鼠标拨云：近距离查看天体时，用鼠标射线交点驱散附近云层，让地形显露。全球云层和同样使用 Clouds2D 的极光会出现明显的环状孔洞。此行为与普通飞行的体积云渲染分开。

本机 EVE 尚无后来加入的 `mapViewCloudFade` 原生开关。1.2.1 使用可选 Harmony 前缀，将原生 `SetMapViewPartingShaderProperties(Material, int, Vector3)` 的拨云开关固定为 0，保留原方法执行，同时清除云层和缩放空间阴影材质中的拨云状态。没有修改 EVE DLL、云纹理、覆盖率、极光配置或飞行体积云。

- 默认启用关闭功能：`Config/12_EVEMapClouds.cfg` 中 `disableMapCloudParting = true`。
- 如需恢复 EVE 原版拨云，改为 `false` 并完全重启 KSP。
- 先检查体积云版特有的 `CloudsRaymarchedVolume` 与 `RaymarchedCloudsQualityManager`，两者必须与 `Clouds2D` 属于同一程序集；仅有普通 EVE 或旧式粒子体积云时直接跳过。纹理包文件夹的有无不作为版本依据。
- 体积云版的拨云方法签名也必须完全匹配；否则跳过并记录日志，不阻止 ASS 其他功能加载。更新 EVE 后若已有原生 `mapViewCloudFade`，可以优先使用 EVE 自身设置。
- 不对 EVE 添加编译时依赖，不需要额外一个功能 DLL。
- 运行中的 KSP 不能热加载更新后的 DLL，须完全退出并重新启动。

日志成功标记：`[ASS_BodyFix] EVE map cloud parting disabled; cloud and scaled-shadow materials retain full coverage.`

作者发布说明：[True volumetric clouds release 5](https://www.patreon.com/blackrack/posts/true-volumetric-139879553)，2026-08-15 加入鼠标拨云，2026-08-16 更改行为并加入原生关闭开关。`.version` 的 3.2.1.0 不能单独判断具体构建日期；这里已核对实际安装程序集的方法和字段。

## 使用小岛机场

重启 KSP，进入飞机机库（SPH），在发射按钮旁的发射场选择菜单中选择“小岛机场”。飞机在原版机场自带的停机坪出生点生成，随后可滑行至跑道。

- 机场 City 锚点：北纬 25.91098361°、西经 64.06579869°。
- 跑道轴航向：56.13° / 236.13°；停机坪出生点保留原版自身姿态，不强制修改飞机朝向。
- 保留 `Config/10_LAUNCH_SITES_FIX.cfg`，它负责机场模型、方向和地基。该配置随发行包一起提供。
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
- 可编辑 `Config/10_LAUNCH_SITES_FIX.cfg` 中的机场锚点和平台高度，修改后重启。`enabled = false` 停用迁移；没有该配置时使用上述默认位置。
- 仅当已安装 Making History、ASS 母星为 Mars、原生设施及出生点完成绑定时，额外启用这两个发射场。沙盒、科研、生涯模式都可选，不修改存档难度。任务与场景模式继续遵循游戏规则。
- 模型从玩家自己的 DLC 资源包加载；本补丁不包含 DLC 模型或纹理，也不改写其资源包。

在游戏启动的 Instantly 阶段安装定向钩子，在原生 `SetupLaunchSites` 协程开始前纠正母星，在实例绑定前修改 City2 与 FlattenArea 的位置。游戏继续执行自己的资源加载、整地初始化、地形准备和设施定位；附属建筑及其昼夜灯光同步迁移。若已选中的实例不能安全定位，则阻止该实例注册，避免发布错误坐标的发射点。

## 包含的功能

- 天体信息面板：半径小于 1500 米时显示米；温度改为摄氏度，标题改为“温度”；气压按 Pa / kPa / atm 显示；海平面重力使用 m/s²。
- 小天体相机近裁剪修正：追踪站、飞行地图与普通飞行中的远景相机。
- EVE 地图云层：关闭地图鼠标拨云，保留完整云层与极光。
- 恒星辐射：按中心距离衰减，移除光球边界奇点；为显式指定有效温度的恒星自动计算热光度。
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

同一个程序集内包含九个 KSPAddon 类型：

- `ASSBodyFix.Loader`：主菜单启动一次，安装信息面板 Harmony 补丁。
- `ASSBodyFix.MapCameraFix`：主菜单启动一次，管理相机修正及恢复。
- `AfterSolarSystem.KSCTerrainRecovery.KSCTerrainRecovery`：按场景创建，保留跨场景的存档记录与取消逻辑。
- `ASSBodyFix.IslandAirfieldLoader`：主菜单启动一次，安装机场发射点注册检查。
- `ASSBodyFix.DesertLaunchSitesLoader`：Instantly 阶段启动一次，在原生设施初始化前安装迁移钩子。
- `ASSBodyFix.StockLaunchSitesLoader`：Instantly 阶段启动一次，安装四处隐藏火箭发射台的迁移、绑定与基础贴地钩子。
- `ASSBodyFix.EVEMapCloudFix`：主菜单启动一次，在当前 EVE 接口匹配时安装地图拨云关闭补丁。

- `ASSBodyFix.StellarRadiationLoader`：主菜单启动一次，验证并安装恒星辐射兼容钩子；配置或接口验证失败时撤销本功能的钩子。

- `ASSBodyFix.StellarVisualLightingLoader`：主菜单独立读取视觉设置并安装自动光照前缀，与热修复采用不同的 Harmony owner。

日志前缀仍保留 `[ASS_BodyFix]` 和 `[ASS_KSCTerrainRecovery]`，便于对照旧日志；后者不代表仍需独立 DLL。
`completed=1 meaning=RebuildSphereReturned` 只表示调用返回，不能证明最终画面已经恢复。

机场注册成功会记录 `[ASS_BodyFix] Island airfield registered: body=Mars site=Island_Airfield ...`，再次检查有效绑定会记录 `Island airfield ready`。KSP 初始化较早阶段的原版 `Launchsite is not setup` 仍可能出现；应结合之后的兼容补丁日志判断注册结果。

沙漠钩子安装会记录 `Mars DLC launch-site hooks installed`，实例迁移记录 `Relocated Desert_Airfield to Mars ... platform=594 m` 和 `Relocated Desert_Launch_Site to Mars ...`。它们证明相应代码已执行，不替代进入游戏后的画面和发射验证。

## 从源码构建

需要 .NET SDK，以及本机 KSP 1.12 / Harmony 程序集。1.3.0 为校验原生射线距离接口，另引用 KSP 自带的 UnityEngine.PhysicsModule；发行包不携带游戏程序集。生成的 DLL 使用 KSP 自带的 .NET Framework / Unity 引用和 AnyCPU，不要求游戏玩家安装 .NET 8，不分发任何游戏程序集。

在本项目目录运行：

```sh
python3 Source/build.py --ksp-root "/path/to/Kerbal Space Program" --output "/path/to/build/ASS_BodyFix.dll"
dotnet run --project Tests/Tests.csproj -p:KspRoot="/path/to/Kerbal Space Program"
dotnet run --project RecoveryTests/Tests.csproj
dotnet run --project AirfieldTests/AirfieldTests.csproj
dotnet run --project DesertTests/DesertTests.csproj
dotnet run --project StockTests/StockTests.csproj
dotnet run --project EVEMapTests/EVEMapTests.csproj
dotnet run --project StellarLoaderTests/StellarLoaderTests.csproj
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
- 1.2.0 的原有 438 项检查结果与测试源码保留；1.2.1 新增 15 组 EVE 针对性模拟通过，覆盖版本识别、精确签名、配置、安装幂等、失败清理，以及云材质与阴影同步清除拨云状态。
- 1.3.0 已对照已安装的 1.2.1：全部 86 个既有方法 IL 保持不变，新增依赖仅为 KSP 自带的 UnityEngine.PhysicsModule。
- 恒星功能的专项验证和限制见 `StellarTests/README.md`；加载器另有9项事务与撤销模拟。实际KSP内的热通量和温度仍需重启后验证。

已在运行游戏中观察确认鼠标换位导致云层破口换位。补丁验证为主机端与程序集验证；安装后的云层、机场实际发射与恒星加热仍需重启游戏后检查。

