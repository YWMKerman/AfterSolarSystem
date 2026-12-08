# ASS 资源分布修订（2026-12-07）

本配置采用当前 ASS 的未来太阳系设定（太阳约 61.5 亿岁），不是今天的太阳系。

## 游戏如何决定资源

M700、原版资源面板使用 `ResourceMap`。它读取整个 GameData 中的资源配置，而不只读取本文件夹。CRP 提供的 `GLOBAL_RESOURCE` 会为没有专用规则的天体生成资源。地形模版不是资源匹配键：`PlanetName` 必须匹配运行时 `bodyName`，例如 `_Venus`、`PlanetNine`。

优先级为 `BIOME_RESOURCE > PLANETARY_RESOURCE > GLOBAL_RESOURCE`。同级重复规则会合并较高值，不能靠在文件末尾追加零节点来可靠清除旧正值。本次直接替换原有的 23 份资源文件，并为新资源新增文件；每个相同层级的资源键只有一条规则。

- `ResourceType = 0`：地壳可提取资源；`Water` 也可以是融化水冰、加工含水物所得的水，不等于那里存在地下液态水。
- `ResourceType = 1`：表面海洋/湖泊资源。必须写独立 `PLANETARY_RESOURCE`，不是 `Ocean { water = 0 }`。原版不能按不同湖区的实际 biome 指定不同海洋配方。
- `ResourceType = 2`：大气采集资源。它可以表示气体被采集后的储存产物，不能仅凭罐内密度判断大气的物态。
- `ResourceType = 3`：空间资源。本次没有改动这类规则。

## 表面与海洋

46 颗 ASS 天体均对当前 CRP/原版的表面、海洋和大气全局默认规则给出明确覆盖。气态巨行星和太阳没有可开采的固体地表或表面海洋。没有表面海洋的冰世界不因可能存在地下海洋而获得 Type1 资源。

| 天体 | 海洋资源方案 |
|---|---|
| Earth、_Venus、Io | `ASS_MoltenRock`（熔融岩石）100，Water/Karbonite 0 |
| Mars | Water 96.5、Salt 3.5 |
| Titan | LqdMethane 28、Ethane 70、LqdNitrogen 2；Water/Karbonite 0 |
| Triton | LqdNitrogen 100；Water/Karbonite 0 |

**上述海洋数值是名义游戏配方，不是已测得的质量/摩尔百分比，也没有运行相平衡模型。** 土卫六选用升温后相对富乙烷的残湖假设；实际不同湖泊的成分可以不同。火星的盐分也是建模选择，并非未来火星盐度的观测结论。原版资源系统不耦合各物质，合计 100 只是配置约定。

六颗有海洋的天体保留 `IntakeLqd = 100`，其含义是“能摄取这种液体”的通用入口，不能把它与化学成分相加。它不是另一份水。

Earth、_Venus、Io 的可采 Water、Hydrates、Gypsum 均禁用。高温岩石仍可有硅酸盐、含铁矿物、铝质矿物和微量金属矿；高温不意味着岩石自动转变为煤或碳矿。地球、金星的大气二氧化碳保留。深部岩浆可能溶解水，这不构成本配置中普通浅层钻头能开采的水矿。

土卫六、海卫一及其他冰质天体仍可从固态水冰中提取 Water。土星内侧卫星按残冰/碎屑覆盖处理，不假设冰已完全消失。30 条群系规则反映现有简介和科研文本支持的局部差别，例如火星湿地、土卫五裂隙露冰、冥王星水冰山地与含氮冰原。

全部表面丰度区间是**供游戏使用的可采性估计**，不是已知矿床品位或整体地壳化学分析。`Rock`、`Silicates`、`Ore`、`Minerals` 等类别存在重叠，不能相加求总量；`Dirt` 表示松散物料，不自动代表有机土壤。稀土、独居石、锂辉石等微量分布是保守的游戏建模，不代表已证实这些天体有可经济开采的矿床。

原版 `Ore` 及其 ISRU 配方继续保留。`Karbonite` 的随机自然分布移除；作者原先明确安排的 `Karborundum` 矿藏作为虚构游戏资源保留，它不等于碳，也不属于科学化学配方。

## 大气同步与名称

15 颗有明确大气成分注释的天体严格对应当前天体 CFG 的配方，均合计 100。没有用当今太阳系比例覆盖作者设定。主要纠正了：

- Jupiter He：10.02 → 1.20；Mars Ar：1.93 → 0.66。
- Titan：N2 95.4、CH4 4.4、C2H6 0.2；移除旧 CO2 12.3 和 Ar 0.6。
- Earth、Callisto：移除不在现行配方中的旧氩等条目；Ganymede NH3：0.09 → 0.01。
- Muna 改回作者的 CO 0.8，移除旧水蒸气；补 Triton/Pluto 的 CO 等缺失组分。
- 没有大气的 _Eris 不再保留旧的采气规则。

修复 `Venus`、`Planet_Nine`、`Jupite` 等旧资源名称错误。CRP 的中文误译通过 ASS 自己的显示键覆盖：`Nitrogen` 显示“氮气”，`LqdNitrogen` 仍显示“液态氮”；`Water` 显示“水”，避免误导为所有地表资源都是液水。资源内部 ID 和原有储存属性不变。

## 自定义熔融岩石

`00_ResourceDefinitions.cfg` 定义 `ASS_MoltenRock`。1 单位约定为 1 L，`density = 0.0026` 吨/单位，即名义密度 2600 kg/m³。此参数仅用于储存资源的质量；不会改变海洋密度、浮力、视觉、温度、损坏或冷却凝固行为。三颗熔岩天体的具体成分也不因此被认为完全相同。

原版资源列表可识别新增资源；实际采集、储存仍需支持它的部件。现有安装只有采 Ore 的原版钻头，没有被这次变更破坏的甲烷/氮海洋采集链。本次没有新增采集器或擅改原版燃料配方。

## 生效与边界

完全退出并重启 KSP，GameDatabase/ModuleManager 才会读入新配置。旧存档的资源种子与已扫描状态可以保留，无需删除存档、重新开档或删除 Kopernicus 地形 `.bin`。现有进程内不会自动热加载这些修改。

配置已完成离线解析、有效天体/群系/资源名、重复项、全局回退覆盖及目标案例检查；尚需重启后的游戏画面确认，离线检查不等于实际运行验收。

既存物理边界：Triton 的参考温压约 62.71 K、5.086 kPa，低于纯氮三相点约 63.15 K、12.53 kPa。此次按作者已有液氮湖意图指定资源，但没有借机修改大气/温度；这套温压仍需单独处理，才能让纯液氮湖在热力学上自洽。当前 _Venus 的熔岩海也是作者设定，不应仅凭其参考温度认定所有硅酸盐已熔化。

## 物质判断参考

- [NASA：土卫六的烃湖和水冰外壳](https://science.nasa.gov/saturn/moons/titan/facts/)
- [NASA：金星玄武岩与大气反应](https://ntrs.nasa.gov/citations/20240000684)
- [USGS：岩浆中溶解的挥发物](https://www.usgs.gov/programs/VHP/volcanic-gases-and-water-include-chemical-signatures-magma)
- [NIST：氮的相变数据](https://webbook.nist.gov/cgi/cbook.cgi?ID=C7727379&Mask=D)
- [NIST：水的热力学数据](https://nvlpubs.nist.gov/nistpubs/Legacy/IR/nistir5078.pdf)

这些资料支持物质/相态判断，不是未来天体具体资源丰度的测量来源。完整本机审计、作者配方、群系文本依据、生成程序、安装清单与原文件备份保存在本次 Codex 工作目录 `work/resource-revision-20261207/`。
