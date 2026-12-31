# AGENTS.md — TorchlightBuild_sg 开发规则与设计约定

> 本文件写给后续接手本仓库的 AI 与开发者。动手前请先读完本文件；
> 凡涉及**词条、标签过滤、数值聚合、计算公式**的实现，一律以本文件的规则为准。
> 规则若有变更，必须同步更新本文件、代码注释与单元测试。
> 任务入口：后续做任务只需阅读 `待办任务.md`（待办任务 + 执行规则）；已完成任务归档在 `已完成任务.md`，无需阅读。

---

## 1. 项目定位

- **是什么**：游戏《火炬之光：无限》的 BD 模拟器（Windows 桌面端），用来计算角色的**生存**与**伤害**。
- **技术栈**：C# / .NET 8。`TorchlightBuild.Core` 为纯 .NET 类库（模型与计算，不依赖 UI）；`TorchlightBuild.App` 为 WPF（`net8.0-windows`），纯 MVVM，**不引入任何第三方 MVVM 包**；单元测试用 xUnit。
- **语言**：所有面向用户的文本、注释、文档使用**简体中文**；代码标识符用英文。
- **界面目标用户（硬性规则，2026-12-27 用户确认）**：成品只要求玩过《火炬之光：无限》的玩家能理解。直接使用游戏内术语、图标、分类与惯例（如“神格石板 / 传奇中型天赋 / 神之谱系 / 洗练”），**不要为了“没玩过游戏的人也能看懂”而添加新手教程、白话解释、额外教学布局或降低信息密度**；UI 复杂度与信息组织以懂游戏的玩家为准。

- **英雄特性检视约定（2026-12-28 用户确认）**：用户发出 `检视XXX英雄特性` 时，表示需要先检查该英雄特性的当前实现、完整理解其运作机制并给出一份可量化的实现方案。流程：先查 tlidb 对应英雄页 / 相关机制页 / `heroes.json` 与现有代码；把每个节点拆成可计算公式、边界条件与未决问题；能自行查证的先查证，仍无法确定的再询问用户；方案需覆盖该英雄专属的追忆复苏词缀；实现后必须补测试、更新文档并同步记录。**“最近”在本规则库中统一指 4 秒内**（`SeethingSilhouetteTraitCalculator.RecentWindowSeconds = 4.0`）。
- **Bilibili 视频检索辅助规则（2026-12-28 用户确认，纳入英雄特性检索底层算法）**：当解读 tlidb / 编年史后仍**无法完全理解**英雄特性运作逻辑时，可访问 `bilibili.com`，用英雄简称（如 `枪2`、`狂2`、`月1`、`时空2`）为关键词、**按时间排序**搜索相关介绍视频，从结果中选择**播放量相对最高的不超过 5 个**视频，尝试解读其内容以辅助理解。该手段只是编年史的辅助：如果已经能完全理解，或只是缺少某些核心规则需要确认，仍应**直接询问用户**，不得为了凑视频而浪费算力。

### 1.1 标准验证 BD 模板：`计算模板/全T2月1.json`（2026-12-29 用户确认，硬性规则）

> 用户要求：「把计算模板里的全T2月1.json 写到核心MD规则里，后续各类新功能验证和计划可用这个模板」。

- **定位**：`计算模板/全T2月1.json` 是本仓库**标准基准 BD 模板**（已纳入 git 版本控制，`formatVersion: 1`，通过 `BuildDataTransfer` 导出格式）。后续各类**新功能验证、机制回归检查、未生效词条排查、改动影响面评估与开发计划制定**，默认以该模板作为基准 BD，不要只在空的默认 `BuildState` 上做验证。
- **模板内容速览**（详细数值以 JSON 文件本身为准）：
  - 英雄：神谕者·希雅「众神之伟智」（`heroId = Wisdom_of_The_Gods`，俗称月1），Lv.95，已选特性 `1100031 / 1100032 / 1100033`；含追忆与 0 号槽基础特性追忆配置。
  - 装备：9 件入库、10 个槽位穿戴齐全（全 T2 打造词缀）。
  - 技能：主技能 0 号位 **五彩魔矢**（`Chromatic_Shot`，Lv.20，辅助：法术集中 / 散射 / 憎恨 / 多重纠缠 / 法术纠缠）；1 号秘源释放、2 号疾速幻影、3 号瞄准、4 号胆怯；被动 4 组光环（精准投射 / 法术增幅 / 能量壁垒 / 冰霜领域，均挂节流 + 光环增幅）。
  - 天赋：4 个天赋板槽位已选好并加点。
  - 神格石板 / 契灵：已放置多块神格石板（含部分已选词缀）与 3 只契灵（Starcatcher / Dreamweaver / Iron_Lion，升阶 3）；异度棱镜为空（`prisms: []`）。
  - 配置项默认勾选状态：聚能祝福 **已勾选 5 层**、坚韧祝福已勾选 4 层、灵动祝福已勾选 4 层、**神赐已开启且本次消耗聚能 5 层**（满层聚能 → 众神之伟智 / 无暇预言相关效果默认能触发）；伤害幸运 / 特别幸运未勾选；怪物冰结已勾选、麻痹未勾选（层数 10）、护甲 27273、抗性 30%；近身作战已勾选。
- **加载方式**（仓库根目录相对路径 `计算模板/全T2月1.json`）：
  - **Core 测试 / 计算脚本**（不依赖 UI）：`BuildDataTransfer.ImportJson(state, File.ReadAllText(jsonPath))`。单元测试运行目录在 `bin/...` 下，需向上定位仓库根目录或使用绝对路径；导入后按正常链路触发 `AffixStatCalculator` / `DpsCalculator` 等计算。
  - **App / ViewModel 层验证（含真实 WPF 窗口冒烟）**：`MainViewModel.ImportFromJson(File.ReadAllText(jsonPath))`（内部调用 `BuildDataTransfer.Import`，并自动 `ReloadFromState` 刷新角色 / 装备 / 技能 / 天赋 / 神格 / 契灵各 VM 与恢复计算页激活态；若单独用 `BuildDataTransfer.ImportJson` 改 `BuildState`，需自行调用对应 VM 的 `ReloadFromState`）。
- **使用纪律**：
  - 验证或规划新功能前，先导入模板跑出**改动前基线**（核心 DPS、关键生存指标、相关属性行与词缀明细），改动后用同一模板跑改动后结果对比差异，并解释每个差异来源；涉及特定分支（如幸运、麻痹、非主技能、棱镜、不同英雄特性）时可在导入后的 `BuildState` 内存副本上调整参数再测。
  - 模板数值随公式迭代会变化，**不要把某次历史 DPS 当成永久固定常数写死断言**；写单元测试断言时优先断言相对关系、区间或显式设定配置后的值。
  - **未经用户明确要求，不得覆盖或手改 `计算模板/全T2月1.json`**；试验用变体请另存到 `tools/.cache/` 等 gitignored 临时目录。若模板数据引用的技能 / 词缀 ID 未来失效，`BuildDataTransfer` 会跳过并记入 `BuildImportSummary.Warnings`，验证时应检查警告列表不为非预期项。

## 2. 目录结构

> **本机工作位置（2026-12-27 起）**：所有 TorchlightBuild 相关内容以后只在本机 `D:\Game\GameMaker` 下操作和处理，不再向桌面输出，也不使用旧的 `C:\Users\admin\apps\torchlightBuild_sg` 工作副本。
> - 程序：`D:\Game\GameMaker\TorchlightBuild.App.exe`
> - 源码：`D:\Game\GameMaker\源码\TorchlightBuild_sg`
> - 分类页面 / 工作档案 / 界面预览：`D:\Game\GameMaker\分类`
> - 构建与发布记录：`D:\Game\GameMaker\构建`

```
torchlightBuild_sg/
├─ AGENTS.md                         # 本文件（开发规则，最高优先级）
├─ README.md
├─ 计算模板/全T2月1.json               # 标准验证 BD 模板（见 1.1 节，新功能验证与计划默认基线）
├─ TorchlightBuild.sln
├─ docs/                          # 工作档案分类页（分类.md）与每日档案（工作档案/YYYY-MM-DD.md）
├─ src/
│  ├─ TorchlightBuild.Core/          # 核心：模型 + 计算（无 UI 依赖）
│  │  ├─ BuildState.cs               # 角色可调输入（INotifyPropertyChanged）
│  │  ├─ GameConstants.cs            # 基础常数表（规则见第 6 节）
│  │  ├─ StatKeys.cs                 # 属性键常量（“同名”判定依据）
│  │  ├─ Results.cs                  # BuildResult / SurvivalResult / DamageResult
│  │  ├─ Calculation/                # BuildCalculator / SurvivalCalculator / DamageCalculator / 公式与怪物表
│  │  ├─ Affix/                      # ★ 词条库（见第 5 节）
│  │  ├─ Memories/                   # ★ 追忆（见第 8 节）
│  │  ├─ Items/BuildAffixList.cs     # 计算页词缀总览收集器
│  │  ├─ Items/AffixCatalog.cs       # 词缀库页词缀总览 + 搜索（见 8.5）
│  │  ├─ Heroes/                     # ★ 英雄与英雄特性（见第 7 节；SageTraitRules.cs = 药香师数值与计算规则，见 7.12）
│  │  ├─ Talents/                    # ★ 天赋板与天赋树（6「……之神」+ 24 进阶板；TalentTree / TalentAllocation 见 7.7）+ 天赋词缀库 TalentAffixDefinition / TalentAffixLibrary
│  │  ├─ Skills/                     # ★ 技能库（主动 214 / 辅助 468 / 被动 55）+ SkillLoadout + SkillSupportRules（辅助兼容，见第 10 节）
│  │  ├─ Equipment/                  # ★ 装备物品库（基础装备 + 基础词条，见第 11 节）与装备词缀库（打造词缀库：前缀 / 后缀全 T 阶 + 基础词缀 + 侵蚀基底，见第 12 节）
│  │  ├─ Divinities/                 # ★ 神格：DivinitySlateDatabase / 24 格棋盘 / 6 类非传奇 / 7 传奇 / 190 核心 / 复制结算；NetherKingDivinity* 词缀库与 3 孔位装载（见 7.11）
│  │  ├─ Prisms/                     # ★ 异度棱镜 / 逆像：范围形状、词缀 / 特殊核心、3 孔位实例、装载与校准、天赋板规则上下文（见 7.8）
│  │  ├─ PactSpirits/                # ★ 契灵与命运：PactSpiritDefinition / Database / Loadout / PactContractNodeDefinition；DestinyDefinition / Database / DestinyRules（见 7.10）
│  │  └─ Data/heroes.json, memories.json, talents.json, skills.json, equipments.json, equipment_affixes.json, nether_kings_divinity.json, divinity_slates.json, ethereal_prism.json, pactspirits.json, destinies.json, memory_revival.json  # 内嵌资源（tlidb 抓取）
│  └─ TorchlightBuild.App/           # WPF 界面
│     ├─ MainWindow.xaml             # 顶栏（品牌 + Tab）+ 内容区 + 状态栏
│     ├─ Themes/                     # Colors / Art（矢量图标 / 魔纹底 / 光效）/ Controls / Templates
│     ├─ Services/AssetImages.cs     # 头像 / 特性图标 / 追忆图标 / 天赋板头像 / 天赋节点与核心图标 / 技能图标（pack URI 资源，带缓存）
│     ├─ Assets/Heroes/              # 英雄头像 PNG + Traits/ 特性图标 PNG（脚本生成）
│     ├─ Assets/Memories/            # 追忆图标 PNG（脚本生成）
│     ├─ Assets/Talents/             # 天赋板头像 PNG（30 张）+ Nodes/ 节点图标（121 张）+ Core/ 核心天赋图标（132 张），脚本生成
│     ├─ Assets/Skills/              # 技能图标 PNG（脚本生成，695 张）
│     ├─ Assets/Prisms/              # 异度棱镜 / 逆像图标 PNG（25 张，脚本生成）
│     ├─ Assets/Pactspirits/         # 契灵图标 PNG（116×192，脚本生成；当前 179 张，2 个 CDN 缺图）
│     ├─ Assets/Destinies/           # 命运图标 PNG（128×128，脚本生成）
│     ├─ Assets/DivinitySlates/      # 神格石板图标 PNG（36 张底材形状 + 7 张传奇石板，脚本生成）
│     ├─ ViewModels/                 # MainViewModel、各页签 VM
│     └─ Views/                      # CharacterView / EquipmentView / SkillView / TalentView / DivinitySlatesView / PactSpiritView / AffixLibraryView / CalculatorView / PlaceholderView
├─ tools/fetch_tlidb_heroes.py       # 抓取 tlidb 英雄数据 → heroes.json + PNG 图标
├─ tools/fetch_tlidb_memories.py     # 抓取 tlidb 追忆数据 → memories.json + PNG 图标
├─ tools/fetch_tlidb_talents.py      # 抓取 tlidb 天赋板数据 → talents.json + 天赋板头像 PNG
├─ tools/fetch_tlidb_talent_trees.py # 解析 tlidb 天赋板详情页 SVG 天赋树 → talents.json(tree) + 节点 / 核心图标 PNG（支持 --offline）
├─ tools/fetch_tlidb_skills.py       # 抓取 tlidb 技能数据 → skills.json（主动 / 辅助 / 被动，见第 10 节）
├─ tools/fetch_tlidb_skill_icons.py  # 下载 skills.json 里的 iconUrl → Assets/Skills/*.png（64px 量化 PNG）
├─ tools/fetch_tlidb_equipments.py   # 抓取 tlidb Craft 页 → equipments.json（38 种装备类型的基础装备 + 基础词条，见第 11 节）
├─ tools/fetch_tlidb_equipment_affixes.py # 抓取 tlidb 38 个装备详情页「打造」页签 → equipment_affixes.json（装备词缀库，见第 12 节）
├─ tools/fetch_tlidb_nether_kings_divinity.py # 抓取 tlidb 冥王的神格页 → nether_kings_divinity.json + Assets/Divinities/*.png
├─ tools/fetch_tlidb_divinity_slates.py # 抓取 tlidb 神格石板页 / 6 类详情 / 7 传奇详情 → divinity_slates.json + Assets/DivinitySlates/*.png
├─ tools/fetch_tlidb_ethereal_prism.py # 抓取 tlidb 异度棱镜 / 范围页 / 校准帮助手册 / 22 个特殊核心页 → ethereal_prism.json + Assets/Prisms/*.png
├─ tools/fetch_tlidb_pactspirits.py # 抓取 tlidb 契灵列表与 114 条战斗契灵详情 → pactspirits.json + Assets/Pactspirits/*.png（支持 --offline）
├─ tools/fetch_tlidb_destinies.py # 抓取 tlidb 命运列表与帮助手册 → destinies.json + Assets/Destinies/*.png（支持 --offline）
└─ tests/TorchlightBuild.Core.Tests/ # xUnit 测试（公式 + 词条库 + 英雄特性 + 追忆 + 词缀总览 + 天赋板 + 天赋树与加点 + 技能库 + 装备物品库 + 装备词缀库 + 冥王神格 + 异度棱镜 + 契灵 / 命运）
```

## 3. 构建 / 运行 / 测试

```bash
dotnet build TorchlightBuild.sln
dotnet test  tests/TorchlightBuild.Core.Tests/TorchlightBuild.Core.Tests.csproj
dotnet run --project src/TorchlightBuild.App
```

提交前必须 `dotnet build` 零错误、`dotnet test` 全部通过。改动只需**本地 `git commit`**，不需要每次修改后都推送到 GitHub（除非用户明确要求）。

打包：在 `D:\Game\GameMaker\源码\TorchlightBuild_sg` 下执行 `dotnet publish src/TorchlightBuild.App/TorchlightBuild.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o "D:\Game\GameMaker\构建\publish"`，然后把 `D:\Game\GameMaker\构建\publish\TorchlightBuild.App.exe` 复制覆盖为 `D:\Game\GameMaker\TorchlightBuild.App.exe`（固定名，不再向桌面输出）。如需留档，可在 `D:\Game\GameMaker\构建\历史版本\` 另存带时间戳的副本。

## 4. 界面约定

- 页面分为多个 Tab，在**顶部**切换，顺序固定为：
  **角色、装备、技能、天赋、神格、契灵、追随者、配置项**（靠左，`LeftTabs` 末尾为「配置项」key=`config`、图标 `Icon.Config`），以及**固定在顶栏右侧的「词缀库」「计算」**（词缀库在计算左侧）。
- Tab 列表在 `MainViewModel` 中组装；「词缀库」是 `AffixLibraryTab`、「计算」是 `CalculatorTab`，一起绑定到顶栏右侧的 RadioButton（顺序：词缀库、计算）。
- 新增页签的步骤：写 ViewModel（仍为占位状态的页签继承 `PlaceholderTabViewModel`）→ 写/复用 View → 在 `Themes/Templates.xaml` 注册 `DataTemplate` → 在 `MainViewModel` 的 `LeftTabs` 里加一行。
- 各页签当前状态：

| 页签 | 视图 | 状态 |
| --- | --- | --- |
| 角色 | `CharacterView` | 上排 2 : 3 —— 左角色大图（点击更换角色；选择英雄特性弹窗上下铺满）+ 等级，右追忆选择（槽位 0 为追忆复苏开启的基础特性追忆槽；1/2/3 = 本源的追忆 / 守己的追忆 / 奋进的追忆，稀有度 / 等级 / 5 个词条位，追忆属性整合在卡内，见第 8 节）；下排整行 = 统一英雄特性（左节点图 + 右当前特性详情；已移除左栏「已选择的特性」）；启动默认英雄特性每组选第一个，追忆默认至臻 50 级 |
| 装备 | `EquipmentView` | 三栏布局（各占约 1/3）：**左侧「已装备」**为 10 张深蓝圆角卡片（武器1 / 武器2 / 头盔 / 胸甲 / 手套 / 鞋子 / 项链 / 戒指1 / 戒指2 / 腰带），左槽位标签 + 右下拉框，下拉项与选中态显示装备图标、品质色名称与品质/类型副标题；**中间「装备库」**卡片显示装备图标、名称、品质/类型/物品等级、词缀摘要与「词缀 / 装备 / 移除」按钮；**右侧「装备打造」**三个入口（新增打造装备 / 新增传奇装备 / 新增渴瘾装备）打开对应弹窗，卡片均带图标。图标已从编年史导入：具体基底 627 条 / 去重 253 个、传奇 338 条 / 去重 314 个、渴瘾肢体 10 条 / 去重 7 个，存于 `Assets/Equipment/Bases|Legendary|Vorax`（保持源图比例，界面统一等比显示），抓取脚本 `tools/fetch_tlidb_equipment_icons.py`。数据在 `Core/Equipment/EquipmentLoadout.cs`，物品来源 `EquipmentDatabase`（装备物品库 38 件 / 785 条基础词条，见第 11 节）；装备词缀库见第 12 节；页面级规则/数据来源说明已收敛，规则保留在 Core 与文档中 |
| 技能 | `SkillView` | 技能装配（游戏技能页样式）：**主动技能 5 组（列头耗能 0 / 10 / 15 / 50 / 100）+ 被动技能 4 组（列头耗能 10 / 10 / 15 / 50 / 100）**；**同一行技能为一组，组内不能重复使用相同的辅助技能**（选择弹窗里本组已用的辅助技能置灰 +「本组已用」角标、点击无效）；右上角能量徽章 = 已用 / 上限（上限 = 430 + 角色等级，已用 = 已装配辅助技能按所在槽位耗能累加）；左侧六边形（主动蓝 / 被动红）点击选主动 / 被动技能，右侧 5 × 9 个辅助技能槽点击选辅助技能（弹窗卡片 + 名称 / 标签搜索 +「清空该槽」）；装配写入 `SkillLoadout`（类型校验 + 同组去重 + 能量统计）；主技能与辅助技能等级可调（主动 1 ~ 21、被动 / 辅助 1 ~ 40，默认 Lv.20）；所选主动技能与挂载辅助按实际等级（面板等级 + 词缀「技能等级」加成，见第 17 节）读取文本与伤害倍率参与计算页；被动栏的激发 / 光环技能效果行进入词缀列表（光环效果见第 19 节）；节点解锁阈值（0 / 10 / 15 / 50 / 100）仍按参考截图固定为样式状态（见 7.6） |
| 天赋 | `TalentView` | 天赋板选择 + **真实天赋树与加点**（参照 tlidb 天赋板详情页）：左侧「总览 + 已用 / 总天赋点 + 4 个天赋板槽位」；右侧按槽位状态显示 —— **未选择**：按所属之神分 6 列的选择界面（**1 ~ 4 号槽位样式一致**：1 号槽位每列只有该「……之神」1 张卡、只能选 6 块「……之神」；2 ~ 4 号槽位每列 4 块进阶板、共 24 块，排除新神 / 冥王）；**已选定**：真实天赋树（7 列 × 5 行节点 + 连线 + 12 / 24 核心天赋，左键加点、右键减点、点击核心天赋选择 / 取消，共享总池 = 等级 − 1 + 16；未加点节点 / 未选中核心天赋置灰，节点角标始终显示 已投入/可点次数，未投入为 0/3、0/1）；「重选」回到选择界面并清空该槽位加点，「清空」仅重置该槽位加点。**异度棱镜 / 逆像**：左侧摘要 + 配置弹窗（从 24 件异度棱镜 / 1 件逆像选择、基础词缀与特殊核心效果、当前天赋板 7 × 5 安装位置、3 个随机词缀孔位校准 / 水平仪刷新 / 还原、词缀图鉴、规则）；宿主节点以「镜」标记、棱镜范围以矩形覆盖层显示、逆像映射目标以「映」标记；传奇词缀可增加范围内对应类型天赋加点上限 / 无视前置，逆像映射目标无前置需求。已加点天赋节点 / 核心天赋经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；尚未统一迁移到 `AffixLibrary` 可聚合词条，逆像映射后的实际数值与淬亮孔位未模拟（见 7.7、7.9） |
| 神格 | `DivinitySlatesView` | 单页 **神格摆放**：528 × 528 DIP 的 24 格【新神的造像】棋盘；右侧「大类（非传奇 / 传奇 / 冥王）→ 对应天赋 / 传奇种类 / 冥王类型 → 形状」联动下拉 + 当前选择详情（选定形状后预览图标按该朝向 / 角度旋转；左右镜像型 L2 / Z2 等使用各自原图标）；点击已放置石板打开操作弹窗（已选词条 / 复制方向 / 复制结果、移除、编辑词条；审判可切换缺格）；星星蛾火 1 个四方向槽、寰空神隙 1 个左右方向槽、蛾火燎原 0 槽；已放置石板可按住拖动换位（重叠 / 越界退回原位并提示）；词条编辑按 5 / 4 / 2 / 4 / 3 槽位 + 新神只进核心槽 +「神格生效上限」校验；右上「已装备词条」下拉按分类展开全部石板词条与复制结算；传奇按 `EffectCap` 限同名数量，冥王每名角色 1 枚。原神格分类 / 冥王神格独立页面已删除，底层数据 / 词缀来源保留（见 7.11） |
| 契灵 | `PactSpiritView` | 三列对称契约盘卡片整合战斗契灵与命运：每槽位一张卡片，选择契灵后自动点亮专属契约盘 10 个真实节点（外环 1 / 中环 3 / 内环 6，tlidb 图标与效果）；小型命运只替换内环节点，中型命运（含天命 / 双生天命）只替换中环节点，外环永久生效；卡片内置未定宿命槽位 + 固定 5 个额外槽位（最多 3 个中型、不占资格）；顶部汇总区内置「已生效增益」下拉框（三类整合、默认收起明细）；掉落契灵页签只读 69 条数据（见 7.10） |
| 追随者 | `PlaceholderView` | 占位面板 |
| 配置项 | `ConfigView` | 配置状态与怪物状态：左卡「**状态**」（聚能 / 坚韧 / 灵动祝福压缩为一行三个选项：勾选 + 名称 + 层数输入 + 「上限 N 层」；勾选后读取词缀列表的「+N X 祝福层数上限」调整上限并默认取最大值）+ **「神赐」区块**（勾选 `EnableDivineGift` 默认常驻；「本次消耗聚能祝福」层数默认取聚能祝福上限并随上限跟随，见 7.4）+ **伤害幸运 / 伤害特别幸运**（roll 2 / 3 次取高折算期望；由特性 / 词缀 / 当前技能授予时自动锁定勾选，见第 15 节），右卡「怪物属性」（怪物护甲默认 27273、怪物抗性默认 30%，压缩为一行；「怪物被冰结」勾选行，默认不勾选，勾选后冰结增伤仅作用于冰霜元素；「怪物被麻痹」勾选行 + 麻痹层数 0 ~ 10 层手动填写，默认 10 层，见第 16 节）；直接写入共享 `BuildState` 并实时作用于计算页 |
| 词缀库（置右，计算左侧） | `AffixLibraryView` | **只读展示词缀库中登记的全部词缀**（7 个来源共 5659 条：追忆 234 + 通用 13 + 天赋 1014 + 装备 2534 + 高塔序列 111 + 传奇装备 1670（固定 1437 + 随机词缀候选 233）+ 追忆复苏 83，见 8.5），支持关键词搜索（名称 / 来源 / 效果 / 档位 / 标签 / ID，空格分隔多词）；**点击任意词条整行展开 / 收起，显示每个档位的数值 / 天赋点效果 / 高塔序列信息 / 传奇装备两档**（由好到差）；不参与计算 |
| 计算（置右） | `CalculatorView` | 左侧「词缀列表」按来源页签（角色 / 装备 / 天赋 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜）→ 实际物品 → 物品上的词条三级展开（`BuildAffixListBuilder`）；右侧：技能选择（显示实际等级 = 面板 + 词缀加成；选择狂人1 时爆裂默认并入该下拉，不再单独列特殊技能）、技能模式（仅投射物技能显示）、计算模式（直击 / 持续已接入；召唤物为占位）、是否显示无关属性；指标分组：核心（秒伤、承伤、移动速度、技能范围）/ 生存（12 项）/ 击中（输出行、速度、暴击、爆裂、穿透等）/ 持续（21 行已接入持续伤体系，详见第 51 节）/ 召唤物（空分组占位）/ 其他（光环效果、魔力封印补偿、技能效果持续时间、冷却回复速度、神赐冷却回复速度、投射物数量、冰结效果 / 冰结值、麻痹效果）；任意指标可点开明细（四卡 + 逐元素表 + 词缀来源贡献）；右上角「导出 / 导入」BD 配置（JSON） |

### 4.1 视觉主题（暗蓝 / 青绿 / 暖金）

- 设计参考：《火炬之光：无限》的深海军蓝场景、青绿魔法光、暖金金属与石刻/符文装饰。整体不新增位图资源，全部由 WPF 矢量、渐变、DrawingBrush 与少量 DropShadowEffect 构成；现有英雄 / 追忆 / 天赋 / 技能 / 装备 / 神格 / 棱镜图标保持不变。
- 调色板集中在 `Themes/Colors.xaml`：`Color.Background #070B12`、`Surface #0D1724`、`SurfaceElevated #142236`、`Border #26384D`、`BorderStrong #3B526B`、`Accent #F3B457`、`AccentBright #FFD58A`、`AccentDeep #B77A28`、`Teal #37C6C8`、`TextPrimary #F3EFE6`、`TextSecondary #B9C3D6`、`TextMuted #79879E`。新增 `Brush.CardSurface`（深蓝纵向渐变）、`Brush.CardBorder`（顶部暖金 → 两侧冷蓝的纵向渐变描边）、`Brush.ContentBackdrop`、`Brush.GlowGold/GlowTeal/GlowBlue`、`Brush.TitleGold`、`Brush.BrandGradient`、`Brush.AccentLine`、`Brush.TabSelected`、`Font.Display`（Georgia → Bahnschrift → Microsoft YaHei UI，用于品牌 / 页标题）。
- `Themes/Art.xaml`：矢量 Tab 图标 `Icon.Character / Equipment / Skill / Talent / Divinity / PactSpirit / Follower / Library / Calculator`、`Icon.Diamond`、96×96 平铺魔纹 `Brush.LatticePattern`（低对比度菱形）、`Effect.GoldGlow` / `Effect.TitleGlow`、`OrnamentDiamondStyle` / `GoldRuleStyle`。所有图标为 16×16 视口 Geometry，随 Tab 前景色变色。
- `Themes/Controls.xaml`：`TabButtonStyle` 改为带圆角细边、金色下划线、底部菱形指示与图标模板 `MainTabContentTemplate`；`CardStyle` 改为 5px 圆角 + `CardSurface` + `CardBorder`；`PageTitleStyle` 使用 `Brush.TitleGold` + 标题柔光；新增 `GameButtonStyle`、全局细窄深蓝滚动条（金色悬停滑块）与深蓝金边 ToolTip 隐式样式。`SkillView.xaml` 内保留一份本地 ToolTip 样式，用于技能等级/属性悬浮窗，配色与新主题一致。
- `MainWindow.xaml`：TL 菱形徽章（旋转金框 + 深蓝内芯 + 金色 TL）、Georgia 品牌标题、带图标的左右 Tab、顶部背景环境光与魔纹、顶部 / 状态栏金色收边、右侧「词缀库 / 计算」分隔线；内容区以 `ContentBackdrop` + 三枚低透明度光团 + 魔纹为底，透明底页面（角色 / 装备 / 神格 / 词缀库 / 计算 / 占位）直接透出，自带背景的页面（技能 / 天赋）保留自身渐变并加金色收边。Tab 已设置 `AutomationProperties.Name`，保留原有可访问性。
- 页面级改动：角色页角色图渐变与角标改为新配色；装备页 `EquipPanelStyle`、下拉框 / 弹出层改为深蓝金边、空库增加金色菱形；技能页外框、顶部金线与 ToolTip 配色；天赋页外框 / 顶部金线，异度棱镜弹窗整体替换为深蓝面板；神格页原有页头装饰线随单页棋盘改版移除，仅保留卡片标题；词缀库与计算页页头增加钻石 + 金线 + 青绿点装饰；追随者占位页改为符文圆徽、四角金线、菱形项目符号与深蓝面板；契灵页使用同一主题的契约板布局与弹窗。
- **约束**：后续新增装饰优先复用 `Art.xaml` / `Controls.xaml` 的矢量与渐变资源；不要在仓库加入大尺寸背景图或重复的位图图标；文字必须保持浅色 + 足够对比度；页面标题 / 全局卡片优先使用共享样式，避免回到逐页硬编码的纯色面板。
- **图片适配**：从编年史 / 游戏抓取的图片默认使用 `Stretch="Uniform"`（等比适应）；`Themes/Controls.xaml` 为 `Image` 增加隐式样式默认 `Uniform`。圆形头像、技能槽等需要裁切填满的场景显式使用 `UniformToFill`；`AssetImages.ToBrush` 与 `TalentViewModel` 的 `ImageBrush` 统一 `UniformToFill`（保持等比裁切，不拉伸）。已自查源图尺寸：Heroes 256（落地 192/384）、Traits 256、Skills 256、Talents 110×110、Nodes 120×120、Core 256×256、Prisms 256×256、Destiny 256×256（落地 128×128）均为正方形；**非正方形原图有三类：冥王神格 112×160、追忆图标 112×160（均为 7:10）、契灵图标 232×384（落地 116×192，约 29:48）**。神格位置框已按 7:10 改为 70×100（已安装）与 98×140（类型卡）；追忆槽位改为 35×50、追忆编辑弹窗标题图标改为 30×43；契灵槽位 / 中央槽位 / 选择弹窗大图分别约为 58×96 / 40×66 / 116×192，`Image` 全部 `Uniform`；命运图标为 128×128 方图。`tools/fetch_tlidb_*.py` 的图片保存函数不再强制 `resize((size, size))`，改为等比缩放到最大边 / 目标框；追忆脚本已按 112×160 重新导出 3 张图标，契灵脚本按 116×192 输出、命运脚本按 128×128 输出，避免再次出现拉伸。
- **契灵页签**：`PactSpiritViewModel`（原 `PetViewModel`）、页签 Key `pact-spirit`、标题「契灵」、角标「契」，由 `MainViewModel` 组装、`Themes/Templates.xaml` 映射 `PactSpiritView`；导航图标资源 `Art.xaml` 的 `Icon.PactSpirit`（原 `Icon.Pet`）。Core 的 `StatKeys.PetDamage`、`AffixTags.Pet`、「宠物伤害」等旧数据标签暂保留「宠物」字样以兼容现有词条与测试，后续导入真实契灵数据时统一迁移。契灵页已接入 `Pactspirits` / `destinies` 数据、三列对称契约盘卡片、命运与未定宿命；完整规则见 7.10。

## 5. 词条库设计（核心规则，必须遵守）

### 5.1 一切数值由词条构成

- 整个模拟器的数值计算由**词条**构成：**追忆、装备、天赋、神格、天命、宠物**等所有物品都由一组词条组成。
- **所有导入的词条都必须进入词条库 `AffixLibrary`**（唯一入口：`Add` / `Import`）。`id` 全局唯一；批量 `Import` 先整体校验再写入，任一条不合法则整批不落库。
- 界面给物品设置词条时，**必须**用 `AffixLibrary.FindEligible(容器标签)` 按标签过滤，不允许绕过标签规则直接取全部词条。

### 5.2 两种词条：普通词条同名相加，额外词条相乘

| 类型 | `AffixKind` | 数值类型 | 聚合方式 |
| --- | --- | --- | --- |
| 普通词条 | `Normal` | `Flat` 固定值 | 同一属性键的数值**相加** → `StatTotal.FlatBonus` |
| 普通词条 | `Normal` | `Percent` 百分比（单位：百分点） | 同一属性键的百分点**相加** → `StatTotal.IncreasedPercentSum` |
| 额外词条 | `Extra` | 只能是 `Percent`（构造时强制校验） | 同一属性键每个额外词条贡献 `(1 + 数值%)`，彼此**相乘** → `StatTotal.ExtraMultiplier` |

- **“同名”的判定依据是归属属性键 `Stat`**（不是显示名）。属性键相同即视为同名，无论显示名或来源是否不同。
- 最终值公式（`StatTotal.Apply`）：

```
最终值 = (基础值 + FlatBonus) × (1 + IncreasedPercentSum / 100) × ExtraMultiplier
其中 ExtraMultiplier = Π (1 + 额外词条数值 / 100)
```

- 属性键常量在 `StatKeys`；导入词条出现新属性时，在 `StatKeys` 追加常量即可（聚合逻辑不需要改）。
- 实现入口：`AffixAggregator.Aggregate(IEnumerable<RolledAffix>) → AffixTotals`；`AffixTotals.Apply(stat, baseValue)` 得到最终值。

### 5.3 数值波动与 t 阶

- 词条数值是有波动的：每个词条在**每个 t 阶**都定义一个闭区间 `[Min, Max]`（`AffixRange`）。
- 当前共 **5 个 t 阶**，品质由高到低：**`t0+` > `t0` > `t1` > `t2` > `t3`**（枚举 `AffixTier`，显示名用 `DisplayName()`）。
- 强制校验：`AffixDefinition` 构造时必须为 5 档**全部**提供区间（缺档、多档直接抛 `ArgumentException`）；区间必须有限且 `Min ≤ Max`。
- 词条实例 `RolledAffix` = 定义 + t 阶 + 落点数值；数值必须落在该 t 阶区间内，否则抛 `ArgumentOutOfRangeException`。
- 掷值方式：`definition.Roll(tier, Random)` 随机落点；`definition.RollAt(tier, 0~1)` 按比例落点（0 = 下限，1 = 上限，便于测试与“品质滑条”）。
- 约定：高阶的区间不得低于低阶（由种子数据测试保证；导入的新词条也应满足）。
- t 阶枚举目前固定 5 档；如需新增档位，改 `AffixTier` + `AffixTiers.All`，并同步全部测试与种子数据。

### 5.4 标签体系与过滤规则

标签（`AffixTags`）分为两组（`AffixTagGroup`），一个词条**可以同时拥有多个标签（可跨组）**：

| 分组 | 标签 |
| --- | --- |
| `Source` 来源 | `追忆` `装备` `天赋` `神格` `天命` `宠物` |
| `EquipmentSlot` 装备位置 | `匕首` `法杖` `长杖` `单手剑` `单手斧` `单手锤` `双手剑` `双手斧` `双手锤` `弓` `盾`（起始示例集，可扩展） |

- 标签必须先在 `AffixTags` 注册（新位置用 `AffixTags.Register(AffixTagGroup.EquipmentSlot, "新位置")`）；词条定义若使用未注册标签会在构造时报错。
- **匹配规则（`AffixDefinition.IsEligibleFor(容器标签)`）**：按分组逐组判断——
  - 若词条在该分组声明了标签 **且** 容器在该分组也声明了标签 → 两组标签**必须有交集**；
  - 任一方在该分组没有声明标签 → 该分组**不构成限制**（通用词条不写位置标签即可通用于全部位置）。
- 示例（容器 = 法杖，标签 `{装备, 法杖}`）：

| 词条标签 | 能否放入法杖 | 原因 |
| --- | --- | --- |
| `{装备}` | ✅ | 通用装备词条，未声明位置，不受位置分组限制 |
| `{装备, 法杖}` | ✅ | 来源命中“装备”，位置命中“法杖” |
| `{装备, 匕首}` | ❌ | 位置分组无交集 |
| `{追忆}` | ❌ | 来源分组无交集 |
| `{追忆, 法杖}` | ❌ | 来源分组无交集（但可放入容器 `{追忆}`） |

- 查询接口（`AffixLibrary`）：`FindEligible(容器标签)`（界面过滤入口）、`FindByTag`、`FindByStat`、`FindByKind`、`Find(id)`。

### 5.5 代码位置

| 文件（`src/TorchlightBuild.Core/Affix/`） | 职责 |
| --- | --- |
| `AffixTier.cs` | `AffixTier` 5 档枚举 + `AffixTiers.All` / `DisplayName()` |
| `AffixKind.cs` | `AffixKind`（Normal/Extra）、`AffixValueType`（Flat/Percent） |
| `AffixRange.cs` | 数值区间 `[Min, Max]`，校验、`Roll(Random)`、`RollAt(ratio)` |
| `AffixTags.cs` | `AffixTagGroup` + 标签注册表 `AffixTags` |
| `AffixDefinition.cs` | 词条定义（含 5 档区间）+ 校验 + `IsEligibleFor` 标签匹配 |
| `RolledAffix.cs` | 词条实例（定义 + t 阶 + 落点值） |
| `AffixTotals.cs` | `StatTotal` / `AffixTotals` 聚合结果与 `Apply` 公式 |
| `AffixAggregator.cs` | 聚合器：普通相加、额外相乘 |
| `AffixLibrary.cs` | 词条库：`Add` / `Import` / `Find*` / `FindEligible` |
| `AffixSeedData.cs` | 内置示例词条（占位数值，非游戏真实数值） |
| `../StatKeys.cs` | 属性键常量（“同名”判定依据） |

### 5.6 种子数据

- `AffixSeedData.CreateDefinitions()` 提供 13 条**示例**词条，覆盖全部 6 个来源标签、匕首 / 法杖两个位置标签，以及普通 / 额外两种类型；`AffixLibrary.CreateWithSeedData()` 构造带种子数据的库。
- 这些数值是**占位示例**，不是游戏真实数值；接入真实数据时整体替换，或构造空库后用 `Import` 导入（保持 5 档结构）。

## 6. 基础数值与公式（生存 / 伤害 / 机动）

> 规则来源：游戏帮助手册 / tlidb 编年史（生命、护盾、护甲、闪避、抵抗、返还、暴击、力量/敏捷/智慧、移动速度页）。
> 实现位于 `src/TorchlightBuild.Core/Calculation/`；常数集中在 `GameConstants`，改常数必须同步更新本节与测试。
> 单位约定：`BuildState` 中带 `Percent` 的输入一律是“百分点”（75 表示 75%），计算层内部换算为小数。

### 6.1 输入（`BuildState`）

| 分组 | 字段 | 说明 |
| --- | --- | --- |
| 角色 | `Level` / `Strength` / `Dexterity` / `Intelligence` | 等级 1 起；三维只参与「关联属性加伤」（不再提供生命 / 护盾） |
| 技能 | `DamageKind` / `SkillAttributes` / `SkillBaseDamage` / `BaseSpeed` | 点伤类型（攻击/法术/持续点伤）、主属性（可多选）、基础点伤、基础速度 |
| 技能 | `IncreasedDamagePercent` / `MoreDamagePercent` / `SpeedIncreasedPercent` | 增伤（加算）、更多伤害（独立乘区）、速度提高 |
| 暴击 | `BaseCritValue` / `AddedCritValue` / `CritValueIncreasedPercent` / `CritDamagePercent` | 基础暴击值默认 500、固定加成、暴击值提高%、暴击伤害默认 150% |
| 机动 | `MovementSpeedIncreasedPercent` | 移动速度提高 |
| 防御 | `Armor` / `Evasion` / 四系 `*ResistancePercent` / `ResistanceCapBonusPercent` | 护甲（初始 0）、额外闪避值（等级自带 +2/级）、四系抗性、抗性上限提高 |
| 资源 | `LifeFlatBonus` / `LifeIncreasedPercent` / `EnergyShieldFlatBonus` / `EnergyShieldIncreasedPercent` | 额外生命 / 护盾、生命 / 护盾提高% |
| 环境 | `EnemyLevel` | 护甲公式与怪物命中查表用（默认 90） |

**天赋点（写死）**：`TalentPoints = 等级 − 1 + 16`（1 级 16、90 级 105；等级下限 1），实现为 `GameConstants.TalentPointsForLevel(int)` 与 `BuildState.TalentPoints`，等级变化时同步发出 `PropertyChanged(nameof(TalentPoints))`。4 个天赋板槽位共享该总池（`BuildState.Talents` = `TalentLoadout`），每加 1 点消耗 1 点；等级下降时天赋页按全局加点顺序 LIFO 撤回超出点数的加点。天赋点本身不直接参与生存 / 伤害计算；已加点天赋节点的效果经计算页词缀列表（「天赋」来源）参与计算。

> 界面输入现状：角色页「角色等级」可编辑；技能页可装配主动 / 被动 / 辅助技能并调整主技能与辅助技能等级（见 7.6）；点伤类型 / 关联属性 / 基础数值等旧字段仍保留在 `BuildState` 与 `SkillViewModel` 中，但不再由界面手动编辑，伤害改为按所选技能数据与实际等级读取。力量 / 敏捷 / 智慧已不在角色页手动编辑，改由追忆等词条的属性加成经 `AffixTotals` 提供（`BuildState.Strength/Dexterity/Intelligence` 字段仍保留供计算）。
> 物品 / 词条接入后由 `AffixTotals` 汇总填入同一批字段，计算层不变。

### 6.2 伤害（`DamageCalculator`）

**三类点伤**

| 类型 `DamageKind` | 基础点伤 | 基础暴击值 | 基础速度 | 暴击 | 速度结算 |
| --- | --- | --- | --- | --- | --- |
| 攻击 `Attack` | 武器基础点伤 | 武器基础暴击值 | 武器基础攻速 | ✅ | 乘攻击速度 |
| 法术 `Spell` | 技能基础点伤 | 技能基础暴击值（默认 500） | 技能基础施法速度 | ✅ | 乘施法速度 |
| 持续点伤 `DamageOverTime` | 每秒基础持续点伤 | — | — | ❌ 不暴击 | ❌ 不乘速度 |

**公式**
1. 属性乘区 = `1 + 0.5% × Σ(技能主属性点数)`；主属性 = `SkillAttributes` 勾选的属性，多主属性**先叠加点数再计算**；未勾选时为 1（来源：力量/敏捷/智慧页「每 1 点额外增加 0.5% 主属性包含该属性的技能的伤害」）。
2. 暴击前伤害 = `基础点伤 × 属性乘区 × (1 + 增伤% / 100) × (1 + 更多伤害% / 100)`。
3. 最终暴击值 = `(基础暴击值 + 固定暴击值加成) × (1 + 暴击值提高% / 100)`；实际暴击率 = `clamp(最终暴击值 / 10000, 0, 1)`（100 暴击值 = 1% 暴击率，500 → 5%；等价口述公式「基础暴击率 + 暴击值提高 / 10000」）。
4. 暴击伤害 = `max(暴击伤害% / 100, 1)`，默认 150%（1.5 倍）；暴击期望乘区 = `1 + 暴击率 × (暴击伤害 − 1)`。
5. 攻击 / 法术：速度 = `基础速度 × (1 + 速度提高% / 100)`；输出间隔 = `1 ÷ 速度`；期望单次命中 = `暴击前伤害 × 暴击期望乘区`；预期 DPS = `期望单次命中 × 速度`。
6. 持续点伤：暴击率 = 0、暴击期望乘区 = 1、速度 = 0；`ExpectedHit` 语义为「每秒伤害 = 暴击前伤害」，预期 DPS = 该值。
7. 移动速度 = `6.5 × (1 + 移动速度提高% / 100)` 米/秒（`BuildCalculator.MovementSpeed`，结果在 `BuildResult.Character.MovementSpeed`）。

边界：负的增伤 / 更多伤害 / 速度提高 / 基础点伤 / 基础速度按 0 处理；暴击值提高下限 −100%；暴击率上限 100%。

**计算页「基础点伤」5 行（`BasicFlatDamageCalculator`）**
- 「输出」分组顶部新增 5 行（`DetailStatKind.BasePhysicalDamage / BaseFireDamage / BaseColdDamage / BaseLightningDamage / BaseErosionDamage`）：`基础物理点伤`、`基础火焰点伤`、`基础冰霜点伤`、`基础闪电点伤`、`基础腐蚀点伤`；**某元素基础点伤计算结果为 0 时该行不显示**（勾选「显示无关属性」也不强制显示 0 点伤行，不进入 `CalcAffixStatRow` 的 24 行集合）。
- 计算只取**当前所选主动技能**（`CalculatorViewModel.SelectedSkill`，手动下拉切换技能时即时重算）：标签含「攻击」为攻击技能，否则按法术技能处理；未选择技能时 5 行全为 0 隐藏。
- **法术技能**：`基础点伤 = 技能面板基础点伤 + 法术附加点伤 × 技能面板伤害倍率`。面板基础点伤取 `skill.TextAt(level)` 首条 `造成 min-max (法术)X伤害` 固定数值击中区间（均值 `(min+max)/2`，忽略持续伤害与 `N% 基础伤害` 文本）归入对应元素；法术附加点伤 = 词缀列表中非局部、非召唤的「法术附加」+「攻击和法术附加」区间均值合计（天赋按徽标 `n/m 点` 投入点数放大）；伤害倍率优先 `DamageSummaryAt(level)`，回退 `Stat("伤害倍率")`，再缺省 100%。
- **攻击技能**：`基础点伤 =（武器基础伤害 + 攻击附加点伤）× 技能面板伤害倍率`。武器优先 `Weapon1Slot`（分类为单手/双手），武器1为空回退 `Weapon2Slot`；武器基础伤害 =（`weapon.Base.InherentAffixes` 物理区间均值 + 武器局部 `该装备附加` 物理均值）× `max(0, 1 + 局部该装备物理伤害%合计/100)` + 武器局部非物理附加均值（传奇武器同样取 `Base` 固有 + `LegendaryAffixLines` 局部行）；攻击附加点伤 = 「攻击附加」+「攻击和法术附加」均值合计（不含「该装备」局部、`基础点燃` 异常点伤与召唤物/魔灵/智械分句）。
- **输出伤害转化**：只统计词缀列表中**不含「受到」**的 `X% A伤害转化为 B伤害`（及 `全部…转化`，区间取均值，乘天赋投入点数）与**当前技能描述自身的转换**（`该技能 N% …` / `该技能全部…`）。带「受到」的属于怪物对你的承伤转换，绝不计入；排除召唤物/魔灵/智械/宠物/哨卫、`被辅助技能` 归属（技能描述自身除外）、`无法转化` 与同元素转换。同一源元素转化比例相加，`S > 100%` 时所有目标按比例缩放（未转化剩余 `max(0, 1-S)`），**只转换一次不连锁**。`BuildAffixList` 中独行者光环等「传奇词缀」不受影响。
- **转换后双加成**：转换后的点伤同时享受来源元素与目标元素普通伤害加成；明细第 4 卡副文本与公式说明列出流入份额及两类增伤（普通元素增伤排除 `受到`、`转化`、`持续` 与 `额外`），并给出加成后参考伤害 `Σ 份额 × (1 + (来源增伤% + 目标增伤% 或 本元素增伤%)/100)`。行显示值仍为未乘增伤的基础点伤。
- 明细弹窗沿用四卡（面板/武器基础 → 附加点伤均值 → 伤害倍率与转换前后 → 最终基础点伤）与来源列表（含技能描述/武器局部非词缀列表来源行 `BasicFlatSourceRow`、附加点伤、相关转化与元素增伤词缀）。

**计算页「双倍几率」与「额外伤害加成」（`AffixStatCalculator`）**
- 「输出」分组在「额外伤害加成」下方新增「双倍几率」行（`CalcAffixStatRow.DoubleDamageChance`），显示 `min(100%, 词缀百分点合计)%`。
- 匹配词缀文本：`+N% 几率造成双倍伤害`（含 `+(a-b)%` 区间取上限并乘天赋点数）与 `+N% 双倍伤害几率`；排除召唤物/魔灵/智械分句，以及带「上限」的转化分句与「四倍」溢出换算分句。
- **独立乘区与上限**：双倍几率本身是概率（百分点相加、最大 100%），其伤害独立乘区 = `1 + 双倍几率% ÷ 100`（最高 ×2）。
- **计入额外伤害加成**：`额外伤害加成` = `[Π(1 + 各额外伤害词缀%/100) × (1 + 有效双倍几率%/100) − 1] × 100%`；双倍几率以汇总项进入额外伤害加成明细（徽标「双倍几率」），折算增益最大 **+100%**；额外伤害正则排除标签含「双倍伤害」的词缀以免重复计入；`CoreOutput` 不变。


### 6.3 生存（`SurvivalCalculator`）

**生命与护盾**
- 最大生命 = `(50 + 13 × (等级 − 1) + 额外生命) × (1 + 生命提高% / 100)`；1 级 50，90 级 1207。
- 最大护盾 = `额外护盾 × (1 + 护盾提高% / 100)`；玩家初始无护盾。
  - **计算页护盾专项口径（`ShieldCalculator`）**：最终护盾 = `基础值合计 × (1 + 普通百分比合计/100) × 额外乘区`；基础值合计 = 基础 0 + 全局固定护盾 + 各装备自身护盾（每件装备「该装备护盾」固定与%局部结算，不进全局百分比）；`防御值%` 固定计入普通百分比；带「额外」的护盾百分比（`ShieldAffixKind.Extra`）计入独立额外乘区，明细第三卡「额外合计」显示净增益（紫色「额外」徽标），不再混入百分比合计。
  - **「额外」百分比统一判定（`ExtraKeywordMatcher`，生命/魔力/护盾/属性/`AffixStatCalculator` 共用）**：① 数字/区间前紧接「额外」（`额外 +20% …` / `对生命造成额外 (46-51)% 伤害` / `被辅助技能额外 16.5% 伤害`）；② % 后标签以「额外」开头（施法速度正则支持 `+8% 额外施法速度`）；③ 同一分句内 `额外 +A% X、+B% Y` 的后续并列项共享「额外」（跨逗号/分号/冒号/斜杠不共享）。2026-12-27 起 `额外 +N% 防御值` 与其他「额外」一样进独立额外乘区（护甲 / 闪避 / 护盾共用，原「防御值始终进普通百分比」的例外已取消，见第 14 节）。`CombinePoolContributions` 同步保留 Extra 分类。
- 护盾是防御属性，**受击时先于生命结算**；有效生命池 = 最大生命 + 最大护盾。
- 护盾充能：未受伤害 **2 秒**后开始（不含受伤缓冲）；每秒充能 **20% 最大护盾**；最大护盾为 0 或已满时不能充能。当前只输出延迟与每秒充能量，不模拟计时。
- 返还：击中时立即返还已损失生命 / 护盾的一部分；生命返还与护盾返还上限均为 **30%**（`LifeRegainCap = 最大生命 × 30%`、`ShieldRegainCap = 最大护盾 × 30%`），间隔 **0.5 秒**且两者独立；不模拟实际回收量（取决于击中伤害）。
- **每秒回复三行**：计算页「生存」分组在生命 / 护盾 / 魔力之后新增「每秒生命回复」「每秒魔力回复」「每秒护盾回复」，公式、词缀范围、常数与验证见第 46 节（`RecoveryCalculator`）。

**护甲**
- 作用于击中、间接和反射伤害（当前 EHP 只按击中归类）；玩家初始 0，下限 0。
- 玩家护甲减伤率 = `护甲 / (0.9 × 护甲 + 3000 + 300 × Min(敌人等级, 90))`。
- 对非物理伤害，护甲减伤率只生效 **60%**：`Min(原始减伤率 × 60%, 80%)`。
- 护甲减伤上限 **80%**（物理与非物理分别封顶）。
- 怪物护甲减伤率 = `怪物护甲 / (0.9 × 怪物护甲 + 30000)`，怪物护甲 0 ~ 27273。
- **占位假设**：tlidb 未公开逐级怪物护甲表，`EnemyTable.ArmorAt(level)` 按 1 级 0 → 90 级 27273 线性插值，待真实数据校准。
- **计算页「护甲」行显示**：`护甲值（物理减伤%/非物理减伤%）`（如 `80000（80%/65%）`），减伤按 `ArmorFormula.PlayerReduction(最终护甲, _state.EnemyLevel)` 计算，非物理先乘 `ArmorNonPhysicalEffectiveness`（60%）后物理与非物理均封顶 `ArmorDamageReductionCap`（80%）；仅覆盖行 `ValueText`（不改 `ResultValue` 与明细四卡），Tooltip 说明括号含义与敌人等级。

**抗性**
- 四系：火焰、冰冷、闪电、腐蚀；玩家基础 0。
- 基础上限 **60%**，可由「抗性上限提高」提升，最高 **90%**；有效抗性 = `Min(抗性, 上限)`；负抗性不封底（按原值，伤害放大）。

**闪避**
- 针对击中；被闪避的击中不造成伤害及后续效果；对怪物造成的击中不会被闪避。
- 闪避值 = `2 × (等级 − 1) + 额外闪避值`，下限 0；1 级 0。
- 闪避率 = `1 − (敌人命中 × 1.15) / (敌人命中 + 0.5 × 闪避值^0.75)`，上限 **75%**。
- 对法术伤害，闪避值额外降低 **40%**（用 `闪避值 × 0.6` 代入同一公式）。
- 敌人命中值：按 tlidb Monster 表的等级查表（1 级 130、6 级 180、…、90 级 680；分段常数，见 `EnemyTable.HitBreakpoints`），上限 680。
- **计算页「闪避」行显示**：`闪避值（攻击闪避率%/对法术闪避率%）`（如 `5000（45.2%/32.1%）`），以该行最终闪避值 `ResultValue` 代入 `EvasionFormula.Chance`（法术侧用 `闪避值 × (1 − EvasionSpellPenalty)`），敌人命中取 `EnemyTable.HitRatingAt(_state.EnemyLevel)`；仅覆盖行 `ValueText` 与 Tooltip，明细四卡与 `ResultValue` 不变。

**等效生命（EHP）**
- 物理击中 = `生命池 / ((1 − 攻击闪避率) × (1 − 护甲物理减伤))`。
- 元素法术 = `生命池 / ((1 − 法术闪避率) × (1 − 护甲非物理减伤) × (1 − 四系平均有效抗性))`。
- 持续伤害 = `生命池 / (1 − 四系平均有效抗性)`（持续伤害不吃闪避与护甲）。

**承伤（一次性致死伤害 = 十类一击致死线平均值，`SurvivalValueCalculator`）**

> 计算页「核心」分组原「生存」行已删除，改为 **「承伤」** 行（位于「秒伤」之后）：显示 **一次性受到多少伤害时角色会死亡** = `AverageLethalDamage =（X1 + … + X10）÷ 10`，其中每类伤害（十类 = 物理 / 火焰 / 冰霜 / 闪电 / 腐蚀 × 击中 / 持续，**含 5 类持续伤害**）的一击致死线 `X_T = 有效生命池（最终生命 + 最终护盾）÷ 该类承伤系数 D_T`（即 `SurvivalDamageTypeResult.EffectiveLifePool`：怪物一次性造成 X_T 点该类型（减伤前）伤害时承受 X_T × D_T = 有效生命池，角色死亡）；任一类完全免疫（D_T ≤ 0，X_T = +∞）时平均值记为 +∞（界面显示 `∞`）；数值四舍五入取整、越大越耐打。点击查看「承伤 · 一次性致死伤害明细」（四卡：有效生命池 / 平均承伤系数 / 平均减伤率 / 承伤（一次性致死伤害），含两行五列小方块列出十类伤害各自的一击致死线 X_T）。`SurvivalValueResult.AverageDamageTakenPercent`（受到怪物十类伤害的平均值 =（D1 + … + D10）÷ 10 × 100%）与 `SurvivalValuePercent`（等效平均减伤率 = 100% − 该值）仍保留在结果中。敌人等级固定按最大 **90** 计；防御值只影响护甲 / 闪避 / 护盾数值，不直接进入减伤公式。

**通用中间量**
- 护甲原始减伤率：`R_护甲 = A / (0.9 × A + 3000 + 300 × Min(敌人等级, 90)) = A / (0.9A + 30000)`（`A` = 最终护甲值，已含防御值%加成）。
- 物理护甲减伤：`P_物 = Min(80%, R_护甲)`；非物理护甲减伤：`P_非物 = Min(80%, 60% × R_护甲)`（先乘 60% 再封顶 80%）。
- 抗性减伤：抗性多少就是减伤多少，最高 **90%**，`R_抗(t) = Min(90%, t抗性词缀合计)`（负抗性不封底按实际放大承伤；此处取抗性词缀合计 `ValueTotal`，不套四抗行的 60% 默认上限）。
- 三类减伤各自独立乘算，同类多条词缀也相乘（取负向承伤词缀，百分点乘天赋投入点数）：
  - `M_减伤 = Π(1 − r_i)`：标签严格为「受到的伤害」的负向词缀（不含击中/持续/类型限定）；
  - `M_击中 = Π(1 − r_j)`：标签为「受到的击中伤害 / 受到击中伤害」的负向词缀；
  - `M_持续 = Π(1 − r_k)`：标签为「受到的持续伤害」的负向词缀。

**单位伤害基础结算系数 `K(t, form)`**（t = 物理/火焰/冰霜/闪电/腐蚀，form = 击中/持续）

| 形式 | t = 物理 | t = 非物理（火/冰/电/腐蚀） |
| --- | --- | --- |
| 击中 | `(1 − P_物) × M_减伤 × M_击中` | `(1 − P_非物) × (1 − R_抗(t)/100) × M_减伤 × M_击中` |
| 持续 | `M_减伤 × M_持续` | `(1 − R_抗(t)/100) × M_减伤 × M_持续` |

**承伤转换规则**（词缀形如 `X% 受到的 A 伤害转化为 B 伤害`）
1. 只统计带「受到」二字的承伤转换词缀；不带「受到」的属于输出转换、「该技能…」属于技能输出转换，均不计入生存值。
2. 源展开与形式保留：源不带击中/持续限定时同时作用于该类型的击中与持续；「物理和元素」源展开为物理 + 火焰 + 冰霜 + 闪电，「元素」= 火/冰/电（不含物理/腐蚀），并列类型（如「冰冷和闪电」）按列表展开；转换只换元素类型，**保留原击中/持续形式**（减伤乘区也仍按原形式取 `M_击中` 或 `M_持续`）。目标为「随机元素伤害」时该部分均分给火焰/冰霜/闪电各 `1/3`。
3. 比例相加与缩放：同一源元素类型的所有转换比例**直接相加**得 `S`；`S ≤ 100%` 时未转换比例 `p0 = 1 − S`，`S > 100%` 时所有目标比例乘以 `1/S` 等比缩放、`p0 = 0`。
4. 只转换一次，不连锁：只对原始十类伤害各做一次分流，分流到目标类型后的部分不再触发目标类型的转换词缀。

**十类承伤与生存值**
- 对十类中每一类 `T = (t_A, form_A)`，其承伤系数 `D_T = p0 × K(t_A, form_A) + Σ [ p_i × K(U_i, form_A) ]`。
- 平均承伤系数 `D_平均 = (D1 + … + D10) / 10`；**核心「承伤」行 = 十类一击致死线的平均值 = `(X1 + … + X10) ÷ 10`**，其中 `X_T = 有效生命池 ÷ D_T`（`SurvivalValueResult.AverageLethalDamage`，`Types.Average(t => t.EffectiveLifePool)`；任一类 D_T ≤ 0 → X_T = +∞ → 承伤 = +∞）；`AverageDamageTakenPercent = D_平均 × 100%`（受到怪物十类伤害的平均值）与 `SurvivalValuePercent = (1 − D_平均) × 100%`（等效平均减伤率，数学上等价于十类减伤率的算术平均）保留在结果中但不再作为行显示。
- 承伤明细弹窗四卡：`有效生命池`（最终生命 + 最终护盾）/ `平均承伤系数`（`D_平均`）/ `平均减伤率`（`SurvivalValuePercent`，副文案注明击中 / 持续平均减伤）/ `承伤（一次性致死伤害）`（`AverageLethalDamage`，四舍五入取整，`+∞` 显示 `∞`）；四卡下方用 **两行五列小方块**（`UniformGrid Columns=5 Rows=2`，第一行 5 类击中、第二行 5 类持续，`SurvivalEhpTiles` / `SurvivalEhpTileViewModel`）展示十类伤害各自的**一击致死线 X_T**，**方块内只显示类型名称与致死伤害数值**（不显示减伤率/公式，悬停 ToolTip 可见结算详情）；下方列表只列关联的护甲、四抗、三类减伤与承伤转换词缀来源（不再重复列十类伤害行）。非承伤明细打开时 `SurvivalEhpTiles` 清空、方块区隐藏（`HasSurvivalEhpTiles`）。
- **每类伤害有效生命池**（`SurvivalDamageTypeResult.EffectiveLifePool`，`Calculate` 第 4 参传入 `有效生命池 = 最终生命 + 最终护盾`）：`EHP_T = 有效生命池 ÷ D_T`（`D_T` 已含承伤转换分流后的实际承伤，故对原始类型 T 的伤害直接除以 `D_T` 即该类型下的等效生命池）；`D_T ≤ 0` 时记为 `+∞`（界面显示 `∞`），其余四舍五入取整显示。

> 尚未纳入：格挡幸运 / 额外格挡伤害、几率避免伤害、受伤缓冲、屏障、临时生命、冰结与麻痹之外的异常状态等；护甲减伤穿透与抗性 / 元素穿透已接入。

### 6.4 代码位置

| 文件 | 职责 |
| --- | --- |
| `GameConstants.cs` | 全部基础常数（生命 50/13、护盾 2 秒/20%、护甲公式系数与上限、暴击 500/150、抗性 60/90、闪避公式系数、返还 30%/0.5 秒等） |
| `Calculation/DamageKind.cs` / `GameAttribute.cs` | 点伤类型枚举 / 主属性 `[Flags]` 枚举与显示名 |
| `Calculation/EnemyTable.cs` | 怪物命中值分段表 + 怪物护甲（占位线性） |
| `Calculation/CombatFormulas.cs` | `ArmorFormula`（玩家 / 怪物）、`EvasionFormula` |
| `Calculation/DamageCalculator.cs` | 三类点伤、属性、暴击、速度 |
| `Calculation/SurvivalCalculator.cs` | 生命 / 护盾 / 护甲 / 抗性 / 闪避 / 充能 / 返还 / EHP |
| `Calculation/BuildCalculator.cs` | 汇总入口 + 移动速度 |
| `Results.cs` | `BuildResult` / `SurvivalResult` / `DamageResult` / `CharacterResult` |
| `BuildState.cs` | 全部可调输入（含语义注释） |

## 7. 英雄与英雄特性（角色页）

> 各英雄特性的当前实现状态见 [英雄特性实现进度](docs/工作档案/英雄特性实现进度.md)；计算 / 复核前先查进度表，避免重复工作。

> 界面规则：**角色页上排 2 : 3 —— 左角色选择 + 大图 + 等级，右追忆选择（含追忆属性）；下排整行 = 所有英雄统一的英雄特性（左节点图 + 右当前特性详情）**。英雄特性面板格式统一，但 `IsTree` 机制与选点规则保持不变。
> 数据与规则若要调整，必须同步更新本节、Core 代码注释与 `HeroTraitSelectionTests` / `HeroDatabaseTests`。

### 7.1 数据来源与刷新

- 数据来自 [tlidb.com/cn/Hero](https://tlidb.com/cn/Hero) 及 28 个英雄特性详情页（站方注明为测试期数据，可能随版本变动）。
- 抓取脚本：`tools/fetch_tlidb_heroes.py`（仅用标准库 + Pillow + curl；带磁盘缓存 `tools/.cache/`，已 gitignore）。
  - 产出 `src/TorchlightBuild.Core/Data/heroes.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.heroes.json`）；
  - 产出 `src/TorchlightBuild.App/Assets/Heroes/<slug>.png`（192×192 量化 PNG 头像；站方 CDN 拒绝的头像回退用基础特性图标）与 `Assets/Heroes/Traits/<traitId>.png`（112×112 特性图标）。
  - 刷新：`python tools/fetch_tlidb_heroes.py` → `dotnet test` → 检查种子数据测试是否仍通过。
- `heroes.json` 字段：`id`（页面 slug）、`name`（角色名）、`traitName`（流派名）、`description`、`recommendedSkill`、`portrait`、`isTree`、`treeViewBox`、`treeEdges`（`[父id, 子id]`）、`traits[]`（`id / name / requiredLevel / icon / x / y / r / tiers[{level, lines[]}]`）。
- 数据细节：
  - 每个特性带 1~N 档 `tiers` 文本（**不要写死 5 档**：创想鬼才的分支特性数据到 6 档，基础特性仍为 5 档）；
  - 以 `〔仅服务端〕` 开头的行是 tlidb 标注的 `server_affix`，原样保留展示；
  - 树状英雄的节点带坐标（与 `treeViewBox` 同一坐标系）与半径，连线来自页面 SVG。

### 7.2 模型（`src/TorchlightBuild.Core/Heroes/`）

| 文件 | 职责 |
| --- | --- |
| `Hero.cs` | 一个英雄：角色名 + 特性流派 + 全部特性 + 树边 + `ChoiceGroups`（按需求等级分组，不含基础特性）+ 特性 ↔ 追忆映射（`MemoryKindForRequiredLevel` / `MemoryKindForTrait`：45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进，基础特性为 null） |
| `HeroTrait.cs` | 特性：`RequiredLevel`、`IsBase`（需求等级 ≤ 1）、`Tiers`、`MaxTier`、`TierAt(rank)` / `LinesAt(rank)`（取 ≤ rank 的最高档，低于最低档取最低档） |
| `HeroTraitTier.cs` | 一个特性等级的文字行 |
| `HeroTreeEdge.cs` | `HeroTreeEdge`（父→子）+ `HeroTraitGroup`（互斥组，`IsForced` = 唯一候选） |
| `HeroDatabase.cs` | 内嵌 JSON 加载（`Default`）、`FromJson`、`Find(id)`、`TreeHeroes` |
| `HeroTraitSnapshot.cs` | 供后台计算线程使用的不可变英雄 / 特性 / 怒气 / 暴气快照（`BuildState.CaptureHeroTraitSnapshot`） |
| `AngerTraitCalculator.cs` | 狂人1·怒火 6 个特性节点的数值规则；输出每点怒气增伤 / 移速 / 暴击值、暴气双倍、爆裂倍率、范围 / 冷却等派生值与贡献明细 |
| `HeroTraitSelection.cs` | **规则核心**：`Select` / `Deselect` / `Toggle` / `SelectDefaults` / `SetCharacterLevel` / `RefreshMemories` / `Reset` / `GetState` / `ActiveTraits` / `PointsUsed` / `PointsTotal`（= 携带追忆数）/ `CarriedMemoryCount` / `ActivatedCount` / `ChoiceCount`；构造时可传 `isMemoryCarried`（默认三个追忆都携带） |

`HeroTraitState`：`Base` 默认激活（需求等级 1）、`Selected` 已点亮、`Available` 可选、`LevelLocked` 等级不足、`PrerequisiteLocked` 前置未点亮、`PointsExhausted` 特性点用完（树状）、`MemoryLocked` 未携带对应追忆、该需求等级组未激活（非树状）。

### 7.3 选择规则（必须遵守）

特性分两种（**机制一律以 `Hero.IsTree` 判断**，不要按角色名硬编码）：树状特性与非树状特性。基础特性（需求等级 1）在任何英雄上都是**默认激活**、不占特性点。

- **树状特性（`IsTree == true`，数据里共 3 个）**：
  - 汐语 赛琳娜 · 与深海共舞（`Dance_of_the_Deep`）、时空见证者 尤加 · 最终之人（`The_Ultimate_One`）、神谕者 希雅 · 众神之伟智（`Wisdom_of_The_Gods`）；注意赛琳娜另有普通机制英雄「与海潮同歌」（`Sing_with_the_Tide`）。
  - **特性天赋点 = 携带的追忆数量**：每携带一个追忆（1 本源的追忆 / 2 守己的追忆 / 3 奋进的追忆）特性天赋点 +1（`HeroTraitSelection.PointsTotal = CarriedMemoryCount`，最多 3 点；`MemoryLoadout.IsCarried` / `CarriedCount` → `BuildState.IsMemoryCarried` / `CarriedMemoryCount`，三个开放槽位当前固定各携带 1 件 → 3 点）。
  - 根节点（需求等级 1）默认激活；其余每个节点消耗 1 点；点亮前要求**所有父节点**（`TreeEdges` 的 parent）已生效；
  - 取消节点会**级联取消其所有已点亮后代**（`Deselect` / `Toggle`）；
  - `GetState` 判定顺序：`Base → Selected → LevelLocked → PrerequisiteLocked → PointsExhausted → Available`；
  - 携带追忆减少导致点数不足时，`RefreshMemories()` 从**最深的叶子节点**开始裁剪已选节点（前置链保持完整）；
  - 节点能否点亮只看角色等级 / 前置 / 特性点；对应追忆**不限制选点**，只决定该节点的特性等级（见下）。
- **非树状特性（`IsTree == false`，25 个）**：
  - **分四个互斥选择**：需求等级 1 / 45 / 60 / 75，**每种只能选择一个**（同需求等级组内互斥：`Select` 组内新特性直接替换该组已选项，不额外扣点；`Deselect` 可取消多候选组的选择）；
  - 需求等级 1 的基础特性**默认激活**（`HeroTraitState.Base`，不占点、不可取消）；
  - 其余三组**由对应追忆激活**：45 级组 ↔ 本源的追忆、60 级组 ↔ 守己的追忆、75 级组 ↔ 奋进的追忆（`Hero.MemoryKindForTrait`）。未携带对应追忆时组内特性为 `MemoryLocked`、不可选（`IsGroupActivated`）；追忆携带状态变化后调用 `RefreshMemories()` 清理失效已选项并补选唯一候选组；
  - 组内只有 1 个候选（`HeroTraitGroup.IsForced`）且该组已激活（追忆已携带）、角色等级足够时**自动选中且不可取消**（`Reset` / `SetCharacterLevel` / `RefreshMemories` 会补选）；
  - 角色等级 < 需求等级时不可选（`LevelLocked`）；**不再有全局「3 点」限制**；`PointsTotal` 仍等于携带追忆数（= 最多可激活的组数），界面按「已激活（基础 + 各组已选）/ 4」计数（`ActivatedCount` / `ChoiceCount`）。
- **默认选择（`SelectDefaults`，`CharacterViewModel.LoadHero` 载入英雄时调用）**：普通英雄每个尚未选择的需求等级组（45 / 60 / 75）自动选中该组**第一个可激活**的特性（「英雄特性默认选择第一个」；等级 / 追忆不满足的组跳过）；树状英雄基础特性默认激活后，按特性定义顺序依次点亮第一个可点亮节点直到特性点用完。
- **角色等级**：`BuildState.Level` 是唯一等级来源；**范围限定 1 ~ 100，超出（或输入非数字）重置为 90**（`BuildState.MinCharacterLevel / MaxCharacterLevel / DefaultCharacterLevel`；输入框经 `CharacterViewModel.LevelText` 校验并回写显示；setter 内同样做范围校验）；等级变化时界面调用 `selection.SetCharacterLevel(level)`，自动清理失效选择（树状连带后代）并补选唯一候选组。
- **特性等级（由对应追忆决定，界面不再手动选择；树状与非树状同一套映射）**：按需求等级对应 —— **45 级特性 ↔ 本源的追忆、60 级特性 ↔ 守己的追忆、75 级特性 ↔ 奋进的追忆**（`Hero.MemoryKindForRequiredLevel` / `MemoryKindForTrait`）；**每个追忆只影响对应那一档特性**（本源的追忆只影响 45 级特性、守己的追忆只影响 60 级特性、奋进的追忆只影响 75 级特性；树状英雄即 45 / 60 / 75 级节点）。基础特性不对应 1 / 2 / 3 号追忆；其等级由追忆复苏开启的基础特性追忆（0 号槽）决定（未启用时为 1 级），达到 5 级触发基础特性的「人造月亮」额外效果。每个特性的等级 = **基础 1 级 + 对应追忆提供的加成**：强化到 30 级 +1、50 级再 +1（`MemoryRules.TraitLevelBonusFromLevel`），再加上该追忆词条「英雄特性等级」固定值（`MemoryState.TraitLevelFlat`，如固有词条 +2）；单个追忆总加成 `MemoryState.TraitLevelBonus`，特性等级 `1 + MemorySummary.TraitLevelBonusFor(kind)`（`MemoryLoadout.TraitLevelFor` / `BuildState.TraitLevelForMemory`；未携带对应追忆时加成为 0），界面按该特性 `MaxTier` 截断（`CharacterViewModel.TraitRankFor`）。特性等级只影响显示哪一档 `tiers` 文本，不影响选点。

### 7.4 与 BuildState / 计算页的衔接

- **英雄特性数值接入（2026-12-27，狂人1·怒火为第一个）**：
  - `BuildAffixLine.IncludeInCalculation` 默认 true；英雄特性文本行设为 false。生命 / 护盾 / 魔力 / 抗性 / 基础点伤 / 通用词缀 / 祝福 / 生存等所有通用词缀解析循环都会跳过特性文本，避免把怒火规则重新当成普通词缀解析。
  - `BuildState` 新增 `Rage`（0 ~ 100，默认 100）、`IsBerserk`（默认 true）、`CaptureHeroTraitSnapshot()`；`BuildState.TraitRankFor` 的基础特性等级改为 `1 + Memories.BaseTraitLevelBonus`（上限为该特性 `MaxTier`）。`CharacterViewModel.LoadHero` 继续用 `HeroTraitSelection` 选择器；界面在选点 / 取消 / 换英雄 / 改等级 / 追忆编辑后调用 `State.NotifyHeroTraitsChanged()`。
  - `AngerTraitCalculator` 计算怒火：每点怒气额外 +0.22% 伤害 / +0.1% 移速（暴气 2 倍）、怒不可遏每点怒气 +0.3–1.1% 暴击值、顾此失彼非爆裂 -80% / 爆裂 +66–110%、尽情挥发攻速加成 70–110% 作用于爆裂冷却、暴怒原罪爆裂范围 +200% 与每 +2% 技能范围 +1% 爆裂伤害（上限 40–90%）、义愤填膺怒气回充与爆裂消耗、基础特性按角色等级每级 +2.9–3.7% 爆裂伤害、人造月亮每 10 怒 +1.5% 爆裂冷却回复。怒火特性文本不再参与通用解析，数值通过 `AngerTraitCalculator.BuildContributions` 并入对应计算行。
  - `SpecialSkillDefinition` / `SpecialSkillDatabase` / `BurstSkillCalculator`：爆裂作为特殊技能（不占技能栏位），基础等级 20；340% 武器伤害、3 米范围、双持取两把武器平均；标签 攻击 / 近战 / 物理 / 触发 / 范围 / 力量 / 敏捷；每 +1 技能等级额外 +10% 伤害（叠乘）；`SkillLevelResolver` 汇总「全部技能等级」、主动 / 被动 / 辅助类型与匹配标签的「XX技能等级」；超过 20 级部分按 21~30 级每级 ×1.10、31 级起每级 ×1.08 叠乘（沿用同一技能等级体系）。计算页不再单列「特殊技能」下拉：选择狂人1（`SpecialSkillDatabase.ForHero("Anger")`）时爆裂默认并入「选择技能」选项（`CalculatorSkillOptionViewModel.SpecialSkill`，行号 -1、面板等级 20）；选中后输出区增加爆裂技能等级 / 单次期望伤害 / 冷却 / 触发频率 / 范围加成 / DPS / 怒气收支行，主「秒伤」按爆裂 DPS（单次期望伤害 × 触发频率）显示，数值可点击查看特性 / 技能来源（见第 22 节）。
  - `MemoryLoadout.BaseTraitMemory`：追忆复苏后的 0 号基础特性追忆槽（**仅当三个英雄追忆之一带有「基础特性新增基础特性槽位」复苏词缀时显示并启用**，`MemoryLoadout.HasBaseTraitSlotRevivalAffix` / `SyncBaseTraitMemory`；无该词缀时自动关闭，基础特性 1 级）。该槽可为 Origin 追忆，基础词条与随机词条数值按 `MemoryRules.ArtificialMoonValueScale = 0.4` 缩放，固有词条不缩放；其 `TraitLevelBonus` 计入基础特性等级（至臻 50 级 +2 + 固有「英雄特性等级 +2」= +4 → 基础特性 Lv.5，触发人造月亮）。追忆属性汇总 / BD 导出导入均包含该槽。
  - **尚未接入**：爆裂术变体（英雄的多谋）、守己 / 奋进的人造月亮「特殊追忆槽位」、完整怒气时间轴 / 暴气持续时间模拟、爆裂档位硬编码、怪物护甲与抗性减伤后的爆裂最终伤害（当前爆裂 DPS 为快照期望值）。
  - 测试：`HeroTraitParsingTests`（特性文本不落入通用解析）、`AngerTraitTests`（怒火 6 节点数值、暴气 2 倍、怒气收支、第四追忆基础特性 Lv5、人造月亮、爆裂 340% / 双持平均 / 技能等级叠乘 / BD 导出导入）、`BuildDataTransferTests` 等；当前全量 894 项。
- `BuildState` 新增：`SelectedHeroId`、`HeroTraits`（`HeroTraitSelection?`），以及按追忆查询携带状态 / 特性等级的 `IsMemoryCarried(kind)` / `CarriedMemoryCount` / `MemoryTraitLevelBonusFor(kind)` / `TraitLevelForMemory(kind)`（已移除手动 `HeroTraitRank`）；配置相关新增 `IsDivineGiftEnabled`（默认 `true`，神赐默认常驻）与 `DivineGiftConsumedFocusStacks`（本次神赐消耗聚能祝福层数，下限 0），均变更时发出 `ConfigurationPropertyName`。`CharacterViewModel.LoadHero` 用 `new HeroTraitSelection(hero, level, state.IsMemoryCarried)` 创建选择器后立即调用 `_selection.SelectDefaults()`；界面在选点 / 取消 / 换英雄 / 改等级后调用 `State.NotifyHeroTraitsChanged()`，追忆编辑后调用 `selection.RefreshMemories()`。
- **英雄特性已开始接入计算**（2026-12-27，详见第 14 节）：新增 `HeroTraitSnapshot`（捕获当前生效特性 / 等级 / 传奇中型天赋数 / 神赐配置）与 `HeroTraitEffectBuilder` / `HeroTraitEffects` 专属解析，`BuildAffixListBuilder` 的「角色 · 特性」分组（`IsHeroTraitGroup`）在所有通用词缀解析中跳过（不再被通用正则误算），特性贡献经 `AffixStatCalculator.MergeTraitContributions` 与 `CalculatorComputation.Compute` 注入护甲 / 闪避 / 护盾 / 额外伤害 / 伤害加成 / 技能范围 / 技能效果持续时间 / 神赐冷却回复速度 / 双倍几率等行。当前已实现流派：**神谕者 希雅 · 众神之伟智**（1100001 ~ 1100033）；狂人 雷恩 · 怒火（310001 ~ 310032）、狂人 雷恩 · 怒影（320001 ~ 320032）、圣枪 卡里诺 · 荣光游侠（600001 ~ 600032）、圣枪 卡里诺 · 至暗掠影（610001 ~ 610032）、圣枪 卡里诺 · 战火狂徒（620001 ~ 620032）、猫眼 艾瑞卡 · 疾风追猎（700001 ~ 700032）与时空见证者 尤加 · 时空流逝（1310001 ~ 1310032）也已接入，其余 19 个英雄的特性仍未折算。
- **狂人2·怒影**（`Seething_Silhouette`，2026-12-28）：新增 `SeethingSilhouetteTraitCalculator` / `SeethingSpiritCalculator` 与 `HeroTraitSnapshot` 扩展字段（已损生命、暴气持续秒数、最近 4 秒获得怒气；复苏词缀 id 从 `MemoryLoadout.RevivedMemory` 采集）。
  - 基础：有效怒气 = 暴气时 2 × 当前怒气；每 5 点有效怒气 +1% 攻击速度（按满 5 点取整）；Lv.5 人造月亮每 5 点有效怒气 +1% 双倍伤害几率；暴气 +20% 移速、+45% 技能范围、额外 +10~34% 伤害；怒气收支按当前快照估算。
  - 45/60/75：献身仪典（缴械、灵体始终存在、灵体额外 +20~40%）、盛怒之下（灵体持续 1/1.5/2 秒、-30% 灵体攻速、无自然耗怒、近战耗怒减半、玩家额外 +40~68%）、歇斯底里（已损生命攻击伤害、受击/耗血回怒）、孕育挥发（灵体施法回怒、双倍伤害翻倍、0.03 秒间隔）、分裂之形（最大生命额外 -15~+5%、每 40 最大生命怒气获取、返还无需击中标记）、斗气化形（最近 4 秒每 25 怒气 +5% 伤害最多 4~8 层、5 秒后解除缴械与 +40% 怒气获取）。
  - **愠怒之灵完全继承玩家本体**：以当前主技能 `DpsResult` 为基础，复制本体的属性 / 武器 / 技能 / 辅助 / 技能等级 / 暴击 / 双倍几率；再应用来源专属乘区（献身灵体增伤、盛怒灵体攻速与覆盖率、玩家自身增伤 / 缴械）。玩家本体、灵体与合计 DPS 均输出为独立行（`SeethingPlayerDps` / `SeethingSpiritDps` / `SeethingTotalDps`），另有覆盖率、灵体攻速与怒气收支行；`CalculatorComputationResult.Seething` 返回结果。
  - 专属追忆复苏：`MemoryLoadout` / `MemoryRevivalDatabase` 的 83 条追忆复苏词缀系统中，狂人·怒影的两条英雄专属词缀 `500200400 目击星坠的荒原`（灵体改为远程攻击投射物技能、+15 怒气/次、+1 投射物 / +1 弹射 / +1 穿透 / +11% 尺寸 / 33% 返回）与 `500200300 先古憎恶`（灵体每次施法消耗 30% 当前生命、触发歇斯底里回怒、2 秒内灵体攻击使玩家受击伤害额外 +3%/次，最多 30%）进入 Seething 计算。三个英雄追忆中最多一件装配且最多生效一条，由追忆编辑弹窗选择；`HeroTraitSnapshot.SelectedRevivalAffixId` 从 `Memories.RevivedMemory?.RevivalAffix?.Id` 采集，BD 导出 / 导入同步 `MemorySlotSnapshot.RevivalAffixId`。其中 `先古憎恶` 的护盾 / 生命返还间隔加成当前仅记录规则，尚未做返还间隔数值模拟；星坠荒原的弹射 / 穿透 / 返回为多目标效果，单目标 DPS 当前仅通过 +1 投射物与攻击频率计入，其余效果在明细中列示。
  - 界面：角色页怒影增加已损生命、暴气已持续、最近 4 秒获得怒气；专属追忆复苏词缀由追忆编辑弹窗选择；计算页显示基础秒伤、怒影玩家 / 灵体 / 合计秒伤、覆盖率与怒气收支；爆裂默认并入选择技能（仅狂人1）。`HeroImplementation` 已标记 `Seething_Silhouette` 为已完成。
  - 测试：`SeethingSilhouetteTraitTests.cs`（基础双倍怒气、Lv5 人造月亮、献身 / 盛怒、歇斯底里、孕育挥发、分裂之形、斗气化形、星坠荒原、先古憎恶、星坠荒原 + 盛怒、已损生命 DPS 与 BD 导出导入）；`HeroTraitParsingTests` 增加怒影文本不落入通用解析的断言；`HeroImplementationTests` 更新为七特性已完成；当前全量 894 项。

### 7.5 角色页界面约定

- 整体：角色页根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 520`），页面铺满视口、不产生外层滚动；列宽 `1* / 16 / 2*`、行高 `2* / 14 / 3*`。上排左角色卡、右追忆卡；下排英雄特性卡 `Grid.ColumnSpan=3` 横跨整行。
- **上排左侧：角色选择 + 大图 + 等级**（单张卡片，图片区 `*` 拉伸、信息区 `Auto`）：
  - 角色大图：整张图片即「更换角色」按钮（`HeroImageButtonStyle`，点击执行 `OpenHeroPickerCommand`；悬停时蒙一层暗色；左上角「更换角色 ▾」提示胶囊、右上机制角标、底部渐变上的角色名与特性名；头像 `Uniform`，`MaxWidth = 280`，底部留 42 给名称渐变，不再设 `MinHeight`）。**无左右切换按钮**；
  - 底部信息：英雄描述（单行截断 `TextTrimming=CharacterEllipsis`，悬停 ToolTip 看全文）、角色等级输入框（绑定 `CharacterViewModel.LevelText` → 写入 `BuildState.Level`）。**已删除「推荐核心技能」字样与数值**。力量 / 敏捷 / 智慧不在界面编辑（`BuildState` 字段保留供计算层使用）。
- **追忆与追忆属性**（上排右侧卡片）：标题 +「槽位 0 – 3」/「槽位 1 – 3」角标 + 右上「追忆复苏」按钮；4 个槽位固定横向等分（`MemorySlotViewModel`，`CharacterViewModel.MemorySlots`）—— 槽位 0 为「基础特性追忆」，平时以 `Visibility.Hidden` 隐藏但预留位置，带有「基础特性新增基础特性槽位」词缀时显示并可编辑（基础 / 随机词缀数值按 `ArtificialMoonValueScale = 0.4` 缩放）；槽位 1 / 2 / 3 分别显示 本源的追忆 / 守己的追忆 / 奋进的追忆 的图标、名称与两行状态（默认「至臻 · 50 级」「对应特性 +2」）；**槽位底色 / 边框 / 文字随追忆稀有度变化**。下方「追忆属性」来自原左栏，已合并进此卡：标题 + 数量角标（`MemoryAttributeCountText`）+ `WrapPanel` 胶囊列表（`MemoryAttributes`，`MemoryAttributeListBuilder.Build`，按属性键 + 数值类型同名相加，无词条时显示「尚未装配任何追忆词条」）+ 可见滚动；空出左栏空间全部交给英雄特性。
- **选择英雄特性弹窗**（`IsHeroPickerOpen` 控制显隐的居中全页遮罩，`Grid.RowSpan=3`，角色页 `Panel.ZIndex = 70`）：弹窗框 `Border` `VerticalAlignment=Stretch`、`Margin=0,16`，**占满页面上下**（不再限制 800×620 / MaxHeight=620，列表 `ScrollViewer` 去掉 `MaxHeight=500`）；标题居中「选择英雄特性」+ 右上角 `×`；搜索框（`HeroQuery`，`TextChanged` 推给 VM，不使用 `Text` 双向绑定，避免中文输入法组合被打断）+ 右侧统计；主体按角色行分组（`HeroRows` / `FilteredHeroRows`，`HeroPickRowViewModel`），每行最多 3 张卡片（`HeroOptionViewModel`，方形头像 + 简称序号如「枪 II」「冰 I」+ 金色特性流派名）；当前特性绿色边框 + ✓；无匹配提示 `HasNoHeroMatch`；点卡片切换角色并关闭弹窗（`OnHeroOptionSelected`）。**选定后自动关闭，未选定点击遮罩不关闭（仍由 `CloseHeroPickerCommand` / × 关闭）。**
- **英雄特性卡片**（下排整行，所有英雄统一为「左节点图 + 右当前特性详情」）：头部 = 标题 + `PointsText` 徽标（树状「特性点 已用 / 携带追忆数」；非树状「已激活 X / 4」）+ `MechanicHint`；详情按当前查看特性（`_focusedTrait`）计算，界面显示 `TreeDetail.RequiredText / LevelText / StateText / Lines`；右栏 `380` 宽，下方 `TraitInteractionHint` 说明当前机制操作。内容区不再区分两套模板：**底图 = 蓝色渐变（`#1F2F5A → #182446 → #111931`）+ 以基础特性节点为恒星的星系星图**；旧的三列中央徽章与固定左侧星图已移除；连线与节点统一使用树状英雄的 `TreeEdges` / `TreeNodes`（连线 3px，选中路径 `Brush.Accent`；节点使用 `TreeTraitButtonStyle`，圆形图标、基础特性金色边框、节点选中 ✓、锁定压暗）。
  - **星系底图（所有英雄）**：`BuildTraitBackdrop` 在 `BuildTree` / `BuildGroups` 末尾按基础特性节点中心与直径重建 `TraitBackdropEllipses` / `TraitBackdropDots` / `TraitBackdropStars`：三层椭圆星轨（170×150 / -26°、250×176 / -24°、350×250 / -18°）、两条大弧线（880×520 / -10°、1040×620 / -6°）、紫 / 蓝 / 金径向光晕；星点与金色星芒按画布归一化位置铺满（避免与画布尺寸绑定）；全部元素 `IsHitTestVisible = False`，位于连线与节点之后，仅作装饰，不影响点击与文字可读性。
  - **树状英雄（`IsTree == true`，3 个）**：`BuildTree` 按 `treeViewBox` 与节点坐标生成画布（`TreeCanvasWidth = 760`，高度按比例），节点半径来自数据、按 Viewbox 等比缩放；点击已点亮节点=取消（级联取消后代），点击可选节点=点亮（消耗 1 点，特性点 = 每携带一个追忆 +1），点击灰色/锁定节点=只查看详情并说明原因；详情状态文本与等级构成按树状规则显示。原有 `HeroTraitSelection` 选择逻辑未改。
  - **非树状英雄（`IsTree == false`，25 个，含「宾2」创想鬼才）**：`BuildGroups` 生成统一节点图，设计画布 `1020 × 540`：底部中心为基础特性根节点（直径 112）；三个需求等级组 45 / 60 / 75 的分支标签（`TraitColumnViewModel`，`GroupLabel` 90 × 44，显示「45级 / 本源」「60级 / 守己」「75级 / 奋进」，`HasSelection` 高亮）位于 y=300、x=180/510/840；候选节点按组人数在以标签为圆心、半径 135 的扇形上分布（`ChoiceFanAngles`，1 人 90°，2 → 50/130°，3 → 40/90/140°，4 → 30/70/110/150°，5 → 20/55/90/125/160°；候选直径 76），根→组标签、组标签→候选均画 `TreeEdges`，`IsEdgeActive` 按同组是否有选中项 / 该候选是否选中高亮。**点击逻辑仍走 `HeroTraitSelection`：同组互斥、点击同组其他特性替换、已激活可取消、唯一候选自动生效且不可取消、基础特性不可选；宾2（创想鬼才）的 3 / 5 / 5 候选组按需求等级完整保留，不改变其四组四选一流程。** 点击节点会把 `_focusedTrait` 设为该特性并在右侧显示详情；非树状详情 `RequiredText` 附带「本源 / 守己 / 奋进追忆 · N 选 1（或唯一候选）」，状态文本按组内选中情况说明替换 / 取消 / 追忆未携带。旧 `TraitColumns` 仍作为组标签数据源保留（候选 `TraitOptions` / `TraitLinks` 不再渲染）。
  - **右侧详情**：`TreeDetail` 复用树状详情 VM（图标、名称、`RequiredText`、`LevelText`、`StateText`、当前特性等级效果行）；非树状状态文案按模式区分，不改变选点判定。`TraitNodeViewModel.IsTreeHero` 用于节点 Tooltip 的状态说明（仅文案，不影响规则）。
  - **画布缩放**：树状仍按 `TreeCanvasDefaultWidth = 760` / viewBox 比例；非树状固定设计画布 `1020 × 540`；界面统一用 `Viewbox`（`Stretch = Uniform`）等比缩放完整显示，不滚动。
- 28 个英雄由 `HeroDatabase.Default.Heroes` 驱动，界面不硬编码英雄名单。

### 7.6 技能页界面约定

- 参照游戏技能页重做（用户提供截图）并美化样式；已接入技能库（第 10 节）：点击槽位打开技能选择弹窗，选定结果存入 `SkillLoadout`。**主技能与辅助技能等级可调**（主动主技能 1 ~ 21、被动主技能 1 ~ 40、辅助 1 ~ 40，默认 Lv.20，按 `SkillRules.MaxLevel` 截断）；计算页按「实际等级 = 面板等级 + 词缀技能等级加成」（第 17 节）读取所选主动技能及挂载辅助的文本与伤害倍率，技能数值与等级已参与伤害 / 生存计算；被动栏的激发 / 光环技能效果行进入词缀列表（光环技能按实际光环效果放大，第 19 节）。节点解锁阈值（0 / 10 / 15 / 50 / 100）仍按参考截图固定为样式状态，未与能量 / 等级联动。
- **分组与去重规则**：**同一行技能为一组**（主动 5 组 + 被动 4 组），**一组技能中不能出现相同的辅助技能**。`SkillLoadout.SetSupport` 在同组其他槽位已放入同一辅助技能时抛 `ArgumentException`（同一槽位重复设置同一技能不算冲突；不同行 / 主动与被动行之间允许重复）；`SkillLoadout.IsSupportInRow(isPassive, row, supportId, exceptSlot)` 供界面判断。选择弹窗打开某个辅助槽时，本组其他槽位已用的辅助技能卡片置灰并显示「本组已用」角标（`SkillPickerItemViewModel.IsUnavailable`），点击无效，ToolTip 说明不可重复。
- **辅助标签筛选（大前提）**：主技能存在时，选择辅助技能弹窗只列出 `SkillSupportRules.CanSupport(主技能, 辅助)` 为真的辅助（TLI 实测 `supportNeeds` OR 组 / 组内 AND + `supportExcludes`；华贵 / 崇高专属辅助以 `boundSkillId` 绑定唯一目标技能）；标签胶囊计数与“共 N 个技能”基于筛后集合。切换主技能时 `SkillLoadout.SetSkill` 清除本行不再兼容的辅助，`SkillViewModel.SyncRowSupportsFromLoadout` 同步辅助槽 UI 与能量；清空主技能仍清空整行。若本行尚无主技能，弹窗先显示全部辅助，选定主技能后再按规则清理不兼容项。
- **能量规则**：右上角能量徽章显示 `已用/上限`（`SkillViewModel.EnergyText`，如 `0/520`）。**上限 = 430 + 角色等级**（`GameConstants.BaseSkillEnergy = 430`、`GameConstants.SkillEnergyCapacityForLevel(level)`，等级低于 1 按 1 处理；90 级 520、100 级 530）；**已用能量 = 已装配的辅助技能按所在槽位累加**（`SkillLoadout.EnergyUsed`、`SkillLoadout.SupportEnergyCost(isPassive, slot)` / `SupportEnergyCosts(isPassive)`）：主动行辅助槽 `0 / 10 / 15 / 50 / 100`，被动行辅助槽 `10 / 10 / 15 / 50 / 100`；空槽不计，放入 / 替换 / 清空辅助技能及角色等级变化（`BuildState.Level`）时刷新。能量徽章 ToolTip（`EnergyToolTip`）列出两套耗能表与当前计算式，徽章右侧小字 `EnergyCapacityHint` 如「上限 = 430 + 等级 90」。
- 根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 630`），整页一张圆角卡片（`CornerRadius = 14`，边框 `#283A50`）：深蓝 → 紫红纵向渐变；左上蓝 / 左下红 / 右上淡金径向光晕（`IsHitTestVisible = False`）；最上层是技能选择弹窗遮罩（`Panel.ZIndex = 70`）。
- 结构：
  - 顶部栏（高 42）：左侧双色饰条（蓝 → 紫 → 红，`TitleAccentFill`）+ 标题「技能装配」+ 副标题「同一行技能为一组，组内不能重复使用相同的辅助技能」；右侧能量徽章（金色闪电圆底 +「能量」+ `EnergyText`（Bahnschrift 数字 19 粗体金色）+ 分隔线 + `EnergyCapacityHint`；蓝底金边圆角 13，ToolTip = `EnergyToolTip`）。
  - 两块面板高 `5*` 与 `4*`（中间间距 4）：主动面板（蓝色调，圆角 12，标题「主动技能」+「5 组」胶囊 + 列头耗能胶囊 `ActiveColumnHeaders`）与被动面板（红色调，标题「被动技能」+「4 组」胶囊 + 列头 `PassiveColumnHeaders`）。列头胶囊（`ActiveHeaderPillStyle` / `PassiveHeaderPillStyle`，高 21、圆角 10.5、金色小闪电 + 白字）ToolTip「该列辅助槽耗能 N」。
  - 列宽：`212`（组号 28 + 主技能六边形 72 + 技能名）+ 5 × `*`（辅助技能槽列）；面板标题行与行模板共用相同列宽。
  - 组卡片（`SkillRowTemplate`）：每行一张圆角 9 卡片（`Margin = 0,1`，主动 `ActiveCardFill` 蓝底 `#2E5E8FAA` 边 / 被动 `PassiveCardFill` 红底 `#309E5B66` 边，由 `DataTemplate.Triggers` 按 `IsPassive` 切换）+ 组号（`SkillSlotRowViewModel.RowNumberText`：01 ~ 05 / 01 ~ 04，主动蓝字 `#7FD3F2` / 被动红字 `#E89797`）+ 主技能按钮（`SkillPlusButtonStyle`：主动蓝色加号 / 被动红色加号 / 已选技能三套 Canvas，按 `IsPassive`、`HasSkill`、`ShowSkillFallback` 用 `DataTrigger` / `MultiDataTrigger` 切换；六边形 50 × 56；已选后中央 34 × 34 技能图标，缺失图标用技能名首字占位）+ 技能名（`SelectedSkillName`，12px SemiBold 浅白，换行最多两行）+ 贯穿横线（`Height = 2`，从六边形中心 x = 64 向右渐隐，主动 `ActiveRowLine` 蓝 / 被动 `PassiveRowLine` 红）+ 5 个辅助技能槽（`UniformGrid` 等分列）。
- 辅助技能槽节点（`SkillNodeViewModel`，`SkillNodeTemplate`）：**样式与主技能同配色但小一号**，使用专用 `SkillSupportButtonStyle`（外层 `Grid` 40 × 45 内放 `Viewbox` 等比缩放同一套 50 × 56 六边形画布 → 实际六边形 40 × 44.8、内部图标 34 × 0.8 ≈ 27，主技能保持 `SkillPlusButtonStyle` 50 × 56 不变；主动蓝 `ActivePlusFill` / `#5AC9FF` / `GlowBluePlus`、被动红 `PassivePlusFill` / `#FF5A5A` / `GlowRedPlus`；空槽加号、已选显示图标 + 浅色描边、缺失图标首字占位）；**无锁定图标、青色解锁星点与高亮外框**（`IsHighlighted` 仅作状态记录）。`SkillNodeViewModel` 提供模板绑定别名 `IsPassive` / `HasSkill` / `SkillBrush` / `ShowSkillFallback` / `SkillFallbackText`。
  - 左键点击任意辅助技能槽位：打开「选择辅助技能」弹窗，**实际落点 `ResolveSupportTargetNode` = 从被点击槽位向左（列号 0..clicked.Column，能耗不高于被点槽位）找最左侧的空辅助槽；左侧（含自身）无空槽才落到被点击槽位本身**（`_pickerTargetNode`，打开弹窗时即计算并同步高亮，`IsUnavailable` 的 `exceptSlot`、`IsCurrent`、落点写入、`HasPickerSelection` 与弹窗「清空该槽」均以该实际落点槽位为准）。
  - **右键快速清空**：主技能六边形按钮与辅助技能槽按钮分别挂 `PreviewMouseRightButtonUp`（`OnMainSkillSlotRightClick` / `OnSupportSlotRightClick`，处理后 `e.Handled = true`）→ 调 `SkillViewModel.ClearMainSkillSlot(row)` / `ClearSupportSlot(node)`。
- 选择弹窗（`SkillView.xaml` 内 `Panel.ZIndex = 70` 的遮罩 + 居中卡片，宽 `880`、`MaxHeight = 700`，与角色页英雄弹窗同风格）：
  - 标题栏居中显示 `PickerTitle`（选择主动技能 / 选择被动技能 / 选择辅助技能）+ 右上角关闭；选择辅助技能时标题下显示 `PickerHintText`「已按当前主动 / 被动技能『X』筛选可用辅助技能；同一行不能重复辅助技能；左侧有空的低耗能槽位时自动优先填入最左侧空槽」（未选主技能时提示选择后筛选；`HasPickerHint` 控制显示）；
  - 搜索框 `PickerQueryBox` 按名称或标签过滤（空格或全角空格分隔多关键词需全部命中，不区分大小写；命中名称或任意标签）；**不使用双向 Text 绑定**，改为 `TextChanged` 推送（`SkillView.xaml.cs` `OnPickerQueryTextChanged`），打开弹窗时清空（遵守中文输入法硬性规则）；搜索框右侧「清空该槽」按钮仅在当前槽位已有技能时显示（`HasPickerSelection`），再右侧为统计文案（`PickerSummaryText`：无筛选时 `共 N 个技能`，有搜索词或已选标签时 `匹配 N / 总数 个技能`）；
  - **标签筛选栏**（搜索框下方 `PickerTags`）：按当前弹窗大类（主动 / 辅助 / 被动）经 `SkillSearch.NativeTagCounts` 生成**原生标签**（排除类型标签「主动 / 辅助 / 被动」，按该类技能数降序、同名按字典序排列，`SkillTagCount(Tag, Count)`）；胶囊为 `ToggleButton`（`SkillTagPillStyle`），`IsChecked` 双向绑定 `SkillPickerTagViewModel.IsSelected`，点击切换选中（深蓝 `#1E4C78` 底 + `#5CC8F0` 边白字），再次点击取消；**多个标签之间为 AND（需同时带全部已选标签），并与搜索框关键词叠加过滤**（`SkillSearch.Matches`，标签精确 `HasTag`、关键词模糊包含匹配名称或标签）；「清除标签」按钮（`ClearPickerTagsCommand`）仅在 `HasSelectedPickerTags` 时显示；标签容器 `ScrollViewer` 高上限 92（约 3 行），弹窗 `MaxHeight = 700`；
  - 技能卡片（`SkillPickerItemStyle`，268 × 68，`WrapPanel` 每行 3 张）：44 × 44 图标（缺失图标用首字占位）+ 名称 + 原生标签（去类型标签，最多 4 个，金色小字）+ 当前已选技能的绿色边框与右上角 ✓（`IsCurrent`）+ 本组已用辅助技能的暗底暗边、内容透明度 0.55 与右上角「本组已用」金色角标（`IsUnavailable`，`UnavailableBadgeText`）；空结果时显示「没有匹配的技能，换个关键词试试。」；
  - 点击可用卡片：写入 `SkillLoadout`（辅助技能写入实际落点 `target.Column`）并刷新槽位与能量、关闭弹窗；点击不可用卡片无效（`OnPickerItemSelected` 先判断 `IsUnavailable`，`SetSupport` 内部也会拒绝同组重复）；
  - **主技能清空 vs 切换规则**（Core 层 `SkillLoadout.SetSkill(isPassive, row, skillId)` 同样保证）：`skillId` 非 null（左键选择 / **直接切换主技能**）→ **保留该行已装配的辅助技能**；`skillId` 为 **null（清空主动 / 被动主技能，含右键快捷清空与弹窗「清空该槽」）→ 连带清空该行全部 5 个辅助技能槽并刷新能量**。辅助技能清空（右键辅助槽或辅助弹窗「清空该槽」）只清对应槽位。
- 数据（`SkillViewModel`）：`ActiveSkillRows`（5 组）/ `PassiveSkillRows`（4 组，`SkillSlotRowViewModel`）+ `ActiveColumnHeaders`（0 / 10 / 15 / 50 / 100）/ `PassiveColumnHeaders`（10 / 10 / 15 / 50 / 100）+ 能量属性 `EnergyUsed` / `EnergyCapacity` / `EnergyText` / `EnergyCapacityHint` / `EnergyToolTip`；节点底层状态行分布按参考截图写死 —— 主动 5 行：`U U F F F`、`U F F P P`、`U F F P P`、`U F F F F`、`U U F F F`；被动 4 行：`F F F P P`、`F F F P P`、`F F F F P`、`F F F P P`（U=Unlocked、F=LockedFrame、P=LockedPlain；高亮单独用 `IsHighlighted`，初始主动第 3 行第 2 列）。技能数据库首次打开弹窗时才加载（`SkillDatabase.Default` 懒加载）。
- 原「主技能占位配置」表单（点伤类型、关联属性、基础数值、规则说明）已从界面移除，但 `SkillViewModel` 的原成员与 `BuildState` 字段保留未删。

### 7.7 天赋页界面约定

- 数据来源：[tlidb.com/cn/Talent](https://tlidb.com/cn/Talent)「Profession」列表（30 块天赋板，**排除「新神」「冥王」**）与 30 个天赋板详情页内嵌 SVG 天赋树；抓取脚本 `tools/fetch_tlidb_talents.py`（带缓存 `tools/.cache/`）→ 产出 `src/TorchlightBuild.Core/Data/talents.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.talents.json`）与 `src/TorchlightBuild.App/Assets/Talents/talent_*.png`（30 张 110×110 头像）。天赋树由 `tools/fetch_tlidb_talent_trees.py` 解析同一批缓存页面（`tools/.cache/talent_trees/`，支持 `--offline` 约 2 秒）后写入每块板的 `tree` 字段（`nodes` / `edges` / `coreTalents`），并下载生成 `App/Assets/Talents/Nodes/*.png`（121 张去重节点图标，64px 黑色字形）与 `App/Assets/Talents/Core/*.png`（132 张核心天赋图标，96px）；解析时校验 viewBox、列坐标、节点类型 / 最大点数 / 门槛、前置唯一且在更左列、核心天赋分组（基础板 6 个 = 12 点×3 + 24 点×3；进阶板 4 个 = 24 点×4）。刷新：`python tools/fetch_tlidb_talents.py` → `python tools/fetch_tlidb_talent_trees.py` → `dotnet test`。
- **选择规则（`Core/Talents/TalentRules` / `TalentDatabase`，必须遵守）**：玩家共有 **4 个天赋板槽位**（`SlotCount = 4`）；**1 号槽位只能选择 6 块「……之神」基础天赋板**（巨力之神 / 狩猎之神 / 知识之神 / 征战之神 / 欺诈之神 / 机械之神）；**2 ~ 4 号槽位只能从 24 块进阶天赋板中选择**（`GodSlot = 1`、`AdvancedPerGod = 4`；每块「……之神」对应 4 块进阶板 —— 传承 / 侍者，进阶板沿用所属之神的主题色）。`TalentDatabase.BoardsForSlot(int slotNumber)`（槽位 1 ~ 4，越界抛 `ArgumentOutOfRangeException`）是唯一取候选池的入口；`Gods`（6）/ `AdvancedBoards`（24）/ `ChildrenOf(godId)`（4）。`TalentViewModel.OnBoardSelected` 同时校验「1 号槽位只能选基础板、其余槽位只能选进阶板」，不匹配则忽略。
- **数据模型（`Core/Talents/`）**：
  - `TalentBoard`（`Id` = tlidb slug、`Name`、`IsGod`、`GodId` / `GodName`、`Theme`（might / hunting / knowledge / war / deception / machines）、`Relation`（传承 / 侍者）、`Summary`、`PrimaryAttribute`、`Tags`、`Flavor`、`Avatar`、`Tree`、`Children`）；`TalentDatabase`（`Default` / `FromJson` / `Find` / `BoardsForSlot` / `ChildrenOf`）。
  - `TalentTree`（`Nodes` / `Edges` / `CoreNodes` / `CoreThresholds` / `FindNode` / `FindCore` / `CoreGroup(threshold)` / `DependentsOf(nodeId)`）；`TalentTreeNode`（`Id` 形如 `n-列-行`、`Name`、`Kind`（Small / Medium / Legendary）、`MaxPoints`（3 / 1）、`Column` 0~6、`Row` 0~4、`RequiredPoints` = `Column × 3`、`Icon`、`Description`、`PrerequisiteId`（小型天赋为 `null`，中 / 传奇必有一个且在更左列））；`TalentCoreNode`（`Id` 形如 `c-12-0`、`Name`、`RequiredPoints` 12 / 24、`Order` 组内序号 0 起、`Icon`、`Description`）；`TalentTreeEdge(PrerequisiteId, NodeId)`；`TalentTreeRules`（7 列 × 5 行、每列门槛 0 / 3 / 6 / 9 / 12 / 15 / 18、核心天赋每组 3 ~ 4 个、类型名 小型天赋 / 中型天赋 / 传奇中型天赋）。构造 `TalentTree` 时校验 id 唯一、前置存在且在更左列、给定连线与前置关系一致、核心组 3 ~ 4 个且序号连续。
  - 加点状态：`TalentBoardAllocation`（单块板：`Spent` 本板已投入点数、`PointsOf(nodeId)`、`IsPrerequisiteActive(node)`、`SelectedCoreFor(threshold)`、`IsCoreSelected(coreId)`、`CanAllocate(nodeId, remainingPoints)` 返回 `TalentAllocateBlock { None, Maxed, NoPoints, BoardPoints, Prerequisite }`、`TryAllocate`、`CanDeallocate(nodeId, out reason)`、`TryDeallocate`、`TrySelectCore`、`TryDeselectCore`、`Reset`）；`TalentLoadout`（4 槽位：`GetSlot` / `SetBoard` / `ClearBoard` / `ResetSlot` / `TotalSpent` / `Remaining(totalPoints)` / `TryAllocate(slot, nodeId, totalPoints)` / `TryDeallocate(slot, nodeId)` / `TrySelectCore` / `TryDeselectCore` / `TrimToTotal(totalPoints)` / `ResetAll`；内部 `_history` 记录全局加点顺序）。`BuildState.Talents` 暴露该 `TalentLoadout`，`BuildState.NotifyTalentsChanged()` 通知刷新。
- **天赋树规则（必须遵守）**：
  - 天赋点：4 块板共享总池 = `等级 − 1 + 16`（`BuildState.TalentPoints`）；每给节点加 1 点消耗 1 点；核心天赋**不消耗**天赋点。
  - 节点可加点 ⇔ 未加满（`MaxPoints`）+ 剩余总点数 > 0 + 本板已投入点数 ≥ 节点 `RequiredPoints`（列门槛 0 / 3 / 6 / 9 / 12 / 15 / 18）+ 前置条件满足：**中型天赋必须前置小型天赋加满（3/3，`RequiredPrerequisitePoints`）才可点**（未点满时返回 `TalentAllocateBlock.Prerequisite`，ToolTip「需先点满前置小型天赋（N/3）才可以点中型天赋」）；传奇中型天赋与前置至少 1 点（小型天赋无前置，视为满足）。
  - 减点合法性：减点后剩余点数若低于任一已加点后续节点的前置需求（中型天赋要求前置保持满点、其余要求保持 ≥ 1 点，减到 0 时同理），必须先取消依赖它的后续天赋；减点后本板点数不能跌破其他仍投入点数的节点的门槛；节点减点后仍有剩余点数时也不能跌破它自己的列门槛（减到 0 时只需校验其他节点）。
  - 核心天赋：本板已投入点数达到门槛（基础板 12 / 24；进阶板仅 24）后可任选该组 1 个，同组互斥（直接替换），可随时切换 / 取消；本板点数因减点跌破门槛时自动清空该组选择。门槛标签：基础板 12 点组 3 个、24 点组 3 个；进阶板 24 点组 4 个。
  - 等级下降：`TalentViewModel` 监听 `BuildState.TalentPoints` 调 `TalentLoadout.TrimToTotal`，按全局加点顺序 LIFO 撤回最近投入的点数（核心天赋随门槛不足自动清空），保证状态始终合法。
- **页面状态**：左侧「总览 + 4 个天赋板槽位」；右侧按当前槽位状态二选一（`ShowPicker` / `ShowBoardTree`）：
  - **空槽位 → 选择界面（1 ~ 4 号槽位样式一致）**：顶部说明 `PickerHeaderText`（1 号槽位「为 1 号天赋板选择「……之神」天赋板（只能从 6 块「……之神」中选择）」；2 ~ 4 号槽位「为 N 号天赋板选择进阶天赋板」）；下方 6 列（`PickerColumns`，`TalentPickerColumnViewModel`，按所属之神分组，列头 = 神头像 + 主题亮色神名）—— **1 号槽位每列只有该「……之神」1 张卡**（`GodBoards`，卡片副标题 `CardSubtitle` =「基础天赋板 · 主要属性」）；**2 ~ 4 号槽位每列 4 张进阶板卡片**（`TalentAdvancedCardStyle`，78 高：圆形徽记头像 + 名称 + 流派标签 + 传承 / 侍者），悬停主题亮色描边；点击装入当前槽位；底部同一条提示「选择任意一个天赋板」（已移除旧版旗幡界面 `TalentBannerButtonStyle`）；
  - **已选槽位 → 该天赋板的真实天赋树**：顶部为当前天赋板头像（`ActiveAvatarBrush`，也是背景虚化立绘）+「{天赋板名} · 当前天赋板已加 N 点天赋」（`AddedPointsText`）+「重选」（`ReselectCommand`：清空当前槽位天赋板与加点，回到选择界面）+「清空」（`ClearCommand`：仅重置当前天赋板加点、保留天赋板）+ 右侧操作提示「左键节点加点（+1）· 右键节点减 1 点 · 点击顶部核心天赋选择 / 取消」；下方 `Viewbox` 等比缩放 `Canvas 960 × 628`（布局常量 `TalentLayout`）：顶部 0 / 3 / 6 / 9 / 12 / 15 / 18 刻度（`TrackLabels` 白圆点 + 黑数字 30×30，x = 128 + 128 × 列号，y = 124）+ 当前板点数进度光带（`TrackMarkerLeft`）；核心天赋：基础板 12 点组（中心 x = 138 / 488，3 个，间距 74）与 24 点组（中心 x = 488 / 838，3 个），进阶板仅 24 点组 4 个（中心 x = 488，间距 74），图标 64px、顶部 y = 30、门槛金色标签在上方（y = 6，`CoreLabels`）；节点 7 列 × 5 行（圆心 x = 128 + 128 × 列号、y = 180 + 96 × 行，节点直径 64，图标为黑色字形 PNG）；连线 `Line` 端点距节点圆心 32（灰 `#7F8949`，两端都已投点时金色 `#FFE9A3` + 发光）。节点按钮（`TalentNodeButtonStyle`）：左键 `AddCommand` 加 1 点、`MouseBinding RightClick` → `RemoveCommand` 减 1 点；**没有投入点数的节点置灰**（灰色圆盘 `GrayFill #4A5261` / 描边 `GrayStroke #7C8698`、图标 `IconOpacity = 0.55`、`NodeOpacity` 可加 0.85 / 不可加 0.55）；已投点按类型着色（小型白 / 中型蓝紫 `#9393E0` 边 `#3939ED` / 传奇中型金 `#E6D371` 边金）并显示外光环（`AllocatedRing`）；右下角黑暗底金字角标 `BadgeText` **始终显示「已投入 / 可点次数」**（未投入为 `0/3`、`0/1`，已投入 `1/3`、`3/3`）；悬停环写在按钮 `ControlTemplate` 内（`IsMouseOver` 触发器），不使用跨模板 `RelativeSource` 绑定。核心天赋按钮（`TalentCoreButtonStyle`）：达门槛可点选、同组替换、再点一次取消；**未选中的核心天赋一律置灰**（`DisplayIcon` 未选中时取灰度图 `AssetImages.TalentCoreIconGray`，`IconOpacity` 达标未选 0.8 / 未达标 0.45），选中后显示金色 `CoreSelectedRing` + 彩色原图；点击核心天赋经 `TrySelectCore` / `TryDeselectCore` 写入当前槽位。每次加点 / 减点 / 选核心后 `TalentViewModel.RebuildTree()` 重建全部节点 / 连线 / 核心与刻度进度。
- 左侧总览条：「总览」+ 金黄色 `TalentPointsText`（「天赋点 已用/总」，如「天赋点 24/105」，ToolTip 说明公式 等级 − 1 + 16）；4 个槽位（`TalentSlotViewModel`，`TalentSlotButtonStyle`）：未选择时居中显示「+」；已选择时显示该天赋板圆形头像（`Board.AvatarBrush`）+ 名称，边框 / 底色取主题色；当前槽位选中态 = 白色 1.8 描边 + 蓝白外发光（`TalentBoardGlow`）。点击槽位切换高亮：空槽位显示对应选择界面，已选槽位显示其天赋树。（旧版「新神的造像」占位按钮已删除。）
- 主题配色（`TalentThemePalette`，App 端，按 `Theme` 键取）：巨力 金 `#E3A83F` / 狩猎 绿 `#78BE45` / 知识 蓝 `#4E90EA` / 征战 红 `#D64C3E` / 欺诈 紫 `#B65CDD` / 机械 青 `#3FB4C6`，各带亮色与深色。
- 根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 560`），整页一张圆角背景卡（`CornerRadius = 14`，深蓝渐变 `#111C30 → #0B1424 → #080E18`）；右侧叠加蓝色径向辉光与（已选后）虚化的天赋板头像立绘（`Opacity = 0.16`，`BlurEffect Radius = 58`，`IsHitTestVisible = False`）。
- **天赋词缀库（`Core/Talents/TalentAffixDefinition.cs`、`TalentAffixLibrary.cs`）**：把 30 块天赋板的全部天赋点（天赋树节点 882 = 小型 395 / 中型 285 / 传奇中型 202，核心天赋 132）的效果文本派生为天赋词缀（不另存数据文件，直接来自 `talents.json` 的 `tree.nodes` / `tree.coreTalents` 的 `description`），挂在 `TalentDatabase.Affixes`（`TalentAffixLibrary.Default`）上：
  - 每个天赋点一条词缀：`Id` = `talent.{天赋板id}.{节点id}`（如 `talent.God_of_Might.n-2-0`、`talent.God_of_Might.c-12-0`）；`BoardId` / `BoardName` / `BoardIsGod`、`NodeId`、`Name`（节点为通用名 小型天赋 / 中型天赋 / 传奇中型天赋，核心天赋为专名如「淘汰」）、`Kind`（`TalentAffixKind`：Small / Medium / Legendary / Core，`TalentAffixKinds.DisplayName()` = 小型天赋 / 中型天赋 / 传奇中型天赋 / 核心天赋）、`RequiredPoints`（节点 = 列门槛 0 / 3 / … / 18；核心 = 12 / 24）、`MaxPoints`（节点 3 / 1；核心固定 1）、`Text`（description 原文，多行 `\n`）、`Lines`、`EffectLines`（去掉整行括号包裹的备注行「（神格生效上限：1）」后的效果词条行；全库 242 个天赋点带该备注行）、`Tags` = `{ 天赋, 天赋板名, 类型名 }`、`Category` = `{天赋板名} · {类型名}`、`IsExtra`（文本含「额外 +N / 额外 N%」写法，排除「额外造成 1 层」「额外诅咒」等普通用法；全库 141 条）。
  - 顺序：天赋板顺序（6 块「……之神」→ 24 块进阶板）→ 板内先天赋树节点（按列、行）→ 核心天赋（按门槛、组内序号）；没有效果文本（`description` 为空）的节点不产生词缀。
  - 查询：`TalentAffixLibrary.Default` / `FromBoards(boards)` / `All` / `Count` / `Find(id)` / `ByBoard(boardId)` / `ByKind(kind)`。
- **接入现状**：已加点天赋节点与核心天赋的效果文本经计算页「天赋」来源进入词缀列表（文本解析链路参与计算）；尚未折算为 `AffixLibrary` 可聚合词条（未映射到 `StatKeys` / `AffixKind`）；天赋词缀库已接入「词缀库」页（见 8.5）。

### 7.8 装备页界面约定

- 视图 `Views/EquipmentView.xaml`（`Templates.xaml` 映射 `EquipmentViewModel`），根 `Grid` 高度绑定外层 `ScrollViewer.ViewportHeight`（`MinHeight = 620`），三栏列宽 `*` / 14 间距 / `*` / 14 间距 / `*`（各占约 1/3），每栏一张圆角卡片（`EquipPanelStyle`，背景 `#141923`、边框 `#2A3344`）。
- **左侧 1/3「已装备」**：10 张圆角行卡（`UniformGrid Rows="10" Columns="1"` 平分高度），每张卡内为槽位标签 pill + `ComboBox`；下拉框与下拉项使用 `EquipGearSlotComboBoxStyle`：22×32 装备图标（`Stretch=Uniform` 保持源图比例）、品质色名称、副标题「未装备」或「品质 · 类型」。槽位标签独立显示（武器1 / 武器2 / 头盔 / 胸甲 / 手套 / 鞋子 / 项链 / 戒指1 / 戒指2 / 腰带），选中项仍写入 `EquipmentLoadout`（`Equip` / `Unequip`），刷新时 `_isRefreshing` 防重入；页面不再显示穿戴规则说明。选项 = 「无」+ 当前槽位已装备实例 + 装备库中分类兼容该槽位的实例。
- **中间 1/3「装备库」**：`LibraryItems` 卡片（40×57 装备图标 + 名称 / 品质 / 类型 / 物品等级胶囊 + 实例序号 + 基础 / 前缀 / 后缀词缀摘要），底部按钮「移除」（`Loadout.Remove`）、「词缀」（`OpenAffixEditor` 打开词缀编辑弹窗）与「装备」（`Loadout.EquipAuto`：优先第一个兼容空槽，满则替换第一个兼容槽）；空库仅显示「装备库为空」，不显示操作说明。
- **右侧 1/3「装备打造」**：三个大按钮「新增打造装备」（基底 / 类型选择弹窗，卡片带图标）、「新增传奇装备」（传奇装备卡片带图标，选择后进入词缀阶级弹窗）与「新增渴瘾装备」（肢体卡片带图标）；`AddStatusText` 仅在发生操作反馈时显示，初始为空。弹窗内不再堆叠流程 / 保存规则等长段文字。
- **装备库卡片展开 / 收起**：每张卡片默认展开，头部左侧的箭头按钮（`LibraryExpandToggleStyle`，`ToggleExpandCommand` 切换 `IsExpanded` / `IsCollapsed`，箭头随 `IsExpanded` 旋转 90°）可单独收起。**收起后卡片只保留一行**：箭头 + 装备名称 + 四个功能按钮（「移除」、打造装备「词缀」/ 传奇装备「词缀阶级」、「备注」、金色「装备」）；分类胶囊、实例序号、词缀阶级胶囊、`前缀/后缀` 胶囊、词缀摘要与底部按钮行全部隐藏（`Visibility` 绑定 `IsExpanded`）。装备库标题行右侧按钮 `LibraryExpandAllText`（有任一展开时显示「全部收起」，全部收起时显示「全部展开」）/ `ToggleExpandAllLibraryCommand` 一键切换全部卡片。收起状态按 `InstanceId` 记在 `EquipmentViewModel._libraryCollapsed`，`RefreshAll`（装备 / 移除 / 卸下等）后保持；从装备库移除该实例时清掉记录。
- **装备备注名**：`EquipmentInstance` 新增 `RemarkName` / `HasRemarkName` / `SetRemarkName(string?)`（去首尾空白，空串 / `null` 清除；最多 `MaxRemarkNameLength = 20` 字符，超长或含换行 / 控制字符抛 `ArgumentException`）、`DefaultDisplayName`（原名，不含备注）；`DisplayName` **优先返回备注名**，未设置时返回 `DefaultDisplayName`。因此装备库卡片名称、已装备槽位下拉文本与 ToolTip、状态栏提示、词缀编辑 / 词缀阶级弹窗标题、词缀总览分组标题（`BuildAffixListBuilder` 的 `{槽位} · {DisplayName}`，武器局部词缀匹配同样以该名为准）与计算明细的来源都优先显示备注名，并在 ToolTip / 弹窗标题里附「原名：…」提示。备注名在 `CreateCopy` / `CopyCraftFrom`（保存草稿）中保留；导出 / 导入快照的 `EquipmentItemSnapshot.RemarkName` 同步保存，导入时非法备注名忽略并给出警告。编辑入口在装备库卡片的「词缀 / 词缀阶级」按钮右侧新增「备注」按钮（`OpenRemarkDialogCommand`，展开 / 收起卡片均可点击），点击后弹出备注名弹窗（`IsRemarkDialogOpen` / `RemarkDialogTitle` / `RemarkDialogOriginalNameText` / `RemarkDialogInput` / `MaxRemarkLength` / `RemarkDialogErrorText` / `ShowClearRemarkDialog`，输入框 MaxLength 20、打开自动聚焦、回车保存、Esc / 取消关闭、「清除」直接恢复原名）；保存后走 `RefreshAll` 并保留各卡片展开 / 收起状态；设置了备注名的卡片在名称旁显示 `原：{原名}`（仅展开时）。收起卡片仍只显示备注名（无备注时为原名）与四个功能按钮。
- **装备词缀库接入（`EquipmentAffixDatabase` / `equipment_affixes.json`，38 类装备词缀库）**：每件装备实例（`EquipmentInstance`）固定为 **基础词缀 1 条（装备底子自带 `BaseAffix`，默认取该装备 `AffixSet.BaseAffixes[0]`，可 `SetBaseAffix` 更换为该池内其他基础词缀）+ 3 个前缀槽（`Prefixes` 长度恒 3）+ 3 个后缀槽（`Suffixes` 长度恒 3）**；`SetPrefix(i, affix, tierLabel?)` / `SetSuffix` / `ClearPrefix` / `ClearSuffix` / `SetPrefixTier` / `SetSuffixTier` 均校验词缀必须属于该装备自身词缀库（`AffixSet`）且类别匹配（前缀不能放后缀、不能跨装备类型词缀池、槽位下标 0~2），`EquipmentAffixChoice` 保存所选词缀族 `Affix` 与当前 T 阶 `Tier`；实例在装备库与已装备槽位间移动时词缀保留。装备词缀暂未折算为 `AffixLibrary` 词条（顶部「词缀库」页签仍只展示追忆词缀 + 通用词条库）。
- **词缀编辑弹窗**（`EquipmentView` 根外层 `Grid` 上 `Panel.ZIndex = 70` 的遮罩层，`EquipmentViewModel.IsAffixEditorOpen` / `AffixEditor` / `CloseAffixEditorCommand`；VM 在 `EquipmentAffixEditorViewModel.cs`）：
  - 触发：右侧点「+ 新增」（`Loadout.Add` 后立即 `OpenAffixEditor` 自动打开）或中间卡片点「词缀」。
  - **槽位视图**（`ShowSlotsPanel`）：顶部基础词缀条（当前文本 + T 阶徽标 +「更换基础词缀」），下方左右两列「前缀 N/3」「后缀 N/3」各 3 张槽位卡（`EquipmentAffixSlotEditorRowViewModel`：已填显示词缀文本与 **T 阶下拉框**（黑底白字复用 `EquipSlotComboBoxStyle`，`DisplayText` 如 `T1 · Lv.86`，切换即 `SetPrefixTier`/`SetSuffixTier`）+「更换」+「清空」；空槽显示提示 +「+ 添加前缀/后缀」）。
  - **词缀选择视图**（`IsPickerOpen`）：标题 `PickerTitle` +「返回槽位」；打造词缀显示词缀库筛选胶囊（全部 / 初阶 / 进阶 / 至臻，`LibraryFilters`）+ 搜索框（`OnAffixPickerSearchTextChanged` 经 `TextChanged` 调 `SetSearchQuery`，不绑定 Text，支持空格分隔多关键词匹配模板或各 T 阶文本，搜索词在本次编辑会话内保留避免重开不同步）；词缀卡显示词缀库标签与 T 阶数（`MetaText`），点「选择」写入目标槽位并返回槽位视图；**新选前缀 / 后缀默认使用 T1 词缀**（Core `EquipmentAffixDefinition.DefaultTier`：前缀 / 后缀取 `FindTier("1")`，无 T1 时回退 `BestTier`；基础词缀取唯一档；`EquipmentLoadout.SetPrefix` / `SetSuffix` 不传 `tierLabel` 时也用 `DefaultTier`）。选择卡片展示默认档位数值主行（`DefaultTierBadgeText` + `DefaultTierText` + `DefaultTierMetaText` 蓝框卡）+ 模板行 `TemplateLineText` + **全部 T 阶数值明细**（`TierLines`：`EquipmentAffixTierLineViewModel` 显示 `TierLabel`、`Lv` 与完整 `Text` 数值，默认 T1 行绿色高亮），不再只显示 `#` 模板或截断预览，卡片外层不再挂 ToolTip 以免遮挡数值。
- **传奇装备逐条词缀阶级与 roll 值**（装备库传奇卡「词缀阶级」或加入装备库后自动打开弹窗 `IsLegendaryAffixTierDialogOpen` / `LegendaryEntryTierRows`）：每条真实词缀除 T1 普通 / T0 侵蚀下拉框外，当前档位含波动区间时显示 **roll 值下拉框组**（复用 `EquipmentAffixRollFieldViewModel` 与 `EquipRollComboBoxStyle`，每个波动区间一项 `LabelText`（如 `19-27%`）+ 下拉框，`RollFields` / `HasRollFields`，白字深底）；默认满值（Max），选 roll 即时调用 `EquipmentInstance.SetLegendaryEntryRoll(entryIndex, rangeIndex, value)`（钳制并吸附到可选 roll 值列表）写回并刷新主文本 `Text`（`LegendaryAffixTier.TextForValues` 把 `(min-max)` 替换为所选 roll，兼容 `(3.0-4.0)` 小数与 `(-20--10)` 负区间）；切换 T1/T0 档位时该词条 roll 重置为新档位满值；带候选词缀池的占位词条按所选候选显示档位与 roll 下拉框（当前 47 行占位文本全部带候选），仅无候选的纯占位文本无 roll 下拉框。实例以 `_legendaryEntryRollValues` 与 `_legendaryEntryTiers` 平行存储，提供 `LegendaryEntryRollValuesAt` / `SetLegendaryEntryRollValues`，`CreateCopy` / `CopyCraftFrom` 深拷贝保留；`LegendaryAffixLines` 输出按 roll 渲染后的具体数值文本，装备库摘要 / ToolTip、计算页词缀列表与数值计算同步使用所选 roll；BD 导出导入通过 `EquipmentItemSnapshot.LegendaryEntryRolls` 持久化（导入先恢复档位再恢复 roll，旧文件无该字段默认满值）。
- **传奇装备占位文本候选词缀（全库 47 行占位文本，每行均带候选池）**：
  - **抓取**（`tools/fetch_tlidb_legendary_equipment.py`）：38 个装备类型页只给出卡片上的固定词缀与占位文本；对 24 件含占位文本的传奇装备再抓取各自详情页（如 `https://tlidb.com/cn/Pentagram_Astrolabe`，缓存在 `tools/.cache/equip/legendary_detail/<slug>.html`）。详情页底部橙色标题（`card-header` style 含 `#ffc130`）的候选卡片：普通卡片为 T1 候选池，标题以「已侵蚀」结尾的为 T0 候选池；两两配对后按卡片标题（占位文本）挂到对应占位 entry 的 `choices`（`[{ id, t1, t0 }, ...]`，`id` = `legendary.{装备 id}.{T1 modifierId}`，两档字段同固定词缀：`modifierId` / `template` / `text` / `ranges`）。同标题多组按出现顺序与占位行一一配对（如森罗行迹 3 行 `2 / 3 / 5` 条），组数少于占位行数时共享第一组（如幻造奇美拉 3 行共享 65 条、泛泛倾心 4 行共享 29 条、伪神之蜕 4 行共享 6 条）；悼神两池 `6` 与 `24` 条共享其中 6 条（同一 `id` 内容必须一致）。全库 24 件装备 / 47 行占位文本 / 35 组候选池 → 去重 **233 条候选传奇词缀**（466 个 modifierId，与固定词缀的 id / modifierId 互不重叠）。脚本 `validate_choice_affixes` 校验同 id 内容一致与 modifierId 不冲突，并在 JSON 顶层写入 `choiceAffixCount`。
  - **数据模型**：`LegendaryEquipmentEntry.ChoiceOptions` / `HasChoiceOptions`（占位行 `IsPlaceholder` 仍为 true，`Placeholder` 保留原文）；`LegendaryEquipmentDefinition.ChoiceAffixes` / `ChoiceAffixCount`（按占位行顺序去重，多行共享只算一次）；`LegendaryEquipmentDatabase.AllChoiceAffixes` / `ChoiceAffixCount`。候选词缀**不进入 `Affixes` / `AffixCount` / `PlaceholderCount`**（不参与缝合传奇词缀槽），但和固定词缀一起登记到 `FindAffix` / `FindAffixByModifierId` 查询表；`FromJson` 中相同 `id` 的候选词缀跨行 / 跨池复用同一 `LegendaryAffixDefinition` 实例，内容不一致抛 `InvalidDataException`；候选构造校验 `ItemId` 等于所属装备 id。
  - **词缀库**：`AffixCatalogBuilder.Build` 在固定传奇词缀（1437 条）之后追加全部候选（233 条，原下标 5343；删除 13 条通用占位词条后现为下标 5330，与 `AllChoiceAffixes` 同序）；候选条目标签 = `[传奇装备, 装备类型名, 装备名, 随机词缀, ...所属占位文本（多个去重）]`，`Category` = 「装备类型 · 装备名」，两档 `T0 侵蚀 / T1 普通`，效果取 T0；词缀库「传奇装备」来源合计 **1670 条**。
  - **实例与界面**：占位文本行默认可选候选（`EquipmentLoadout` 的 `_legendaryEntryChoices`，默认下标 0；纯占位行无候选时保持 `-1`）；`LegendaryEntryChoiceIndexAt` / `LegendaryEntryChoiceModifierIdAt`（返回 T1 modifierId）/ `SetLegendaryEntryChoice`（切候选后数值 roll 重置为该候选当前档位满值），占位行同样支持 T1/T0 切换与数值 roll 下拉框（`LegendaryAffixLines` 输出所选候选按档位与 roll 渲染后的文本，`BuildAffixList` 中作为「传奇词缀」而非「占位文本」列出）；复制 / `CopyCraftFrom` 深拷贝保留；BD 导出导入通过 `EquipmentItemSnapshot.LegendaryEntryChoiceIds`（存 T1 modifierId，导入顺序：档位 → 候选 → 数值 roll，旧文件无该字段默认第一个候选）。装备页逐条档位弹窗的候选下拉标签为「候选」（宽 300，ToolTip 显示候选全文；`LegendaryEntryTierRows`）；传奇卡片摘要显示「共 N 个词条位（固定词缀 X 条 · 候选词缀 Y 条）」与「固定词缀 X 条 · 候选词缀 Y 条 · T1 / T0 可选」；装备库 / 词缀库计数自动包含候选。独行者之靴的 `<你拥有随机 20 级精密增伤光环>` 4 种精密光环（`56440311/21/31/41`）是其中一组候选，行为与其它候选一致。
- **装备图标**：`EquipmentBaseDefinition.IconFileName` / `LegendaryEquipmentDefinition.IconFileName` / `VoraxLimbDefinition.IconFileName` 由 `IconFileNaming.ToPngFileName(IconUrl)` 推导；`AssetImages.EquipmentBaseIcon` / `LegendaryEquipmentIcon` / `VoraxLimbIcon` / `EquipmentIcon(instance)` 从 `Assets/Equipment/Bases|Legendary|Vorax` 加载并缓存。所有图标保留原始宽高比，界面以 `Stretch="Uniform"` 等比缩放，不拉伸；全部 627 条基底、338 条传奇、10 条渴瘾肢体数据的 iconUrl 均已下载覆盖，见 `EquipmentIconMetadataTests`。
- **界面文案收敛约定**：面向火炬之光玩家，不把编年史抓取来源、设计规则、操作教程以长段文字铺在页面上；这类内容保留在 Core、README / AGENTS 与 tooltip。只保留装备名 / 词缀 / 数值 / 品质 / 状态 / 按钮等玩家选择与识别所需信息。
- 所有按钮 / 下拉项均为深底浅字（不出现黑底黑字）；Core 规则测试见 `EquipmentLoadoutTests`（含 3 项实例词缀槽位测试）。

### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（25 张 256px PNG）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132、传奇机制 42、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 保留安装位置 / 换物品清空词缀、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismCalibration.RollOptions(pool, random, count = 3, excludeId?)`：按权重无放回抽 3 个不同词缀；池内不足时回退整池。
- **校准与养成规则（UI 模拟，不扣材料库存）**：第 1 孔位范围（池 7，棱镜校尺-稀有，棱镜水平仪 I）、第 2 孔位稀有附加（池 132，棱镜校尺-稀有，水平仪 II）、第 3 孔位传奇机制（池 42，棱镜校尺-传奇，水平仪 III）。每次校准生成 3 个备选（`PrismCalibration.OptionCount`），点击一个写入；每次打开校准时可用水平仪刷新 1 次（`_calibrationRerollUsed`）；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials`。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中时无视前置；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)`；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：若某已加点天赋板在新规则下不合法则 `ResetSlot` 并提示；范围覆盖层 `PrismOverlays`、宿主节点「镜」、逆像映射目标「映」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：24 件棱镜 / 1 件逆像选择列表、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、校准 3 选 1 / 刷新 1 次 / 取消、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（数据库计数、形状锚点、物品 / 特殊核心映射、词缀池结构、校准、装载、范围上下文、额外加点、无视前置、逆像映射目标、状态通知）；契灵 / 命运测试见 `PactSpiritTests.cs` / `DestinyTests.cs`；合计 894 项测试。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；顶部「词缀库」页未收录棱镜 / 逆像词缀；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。

### 7.10 契灵 / 命运（契灵页）

- **数据来源 / 文件**：
  - `tools/fetch_tlidb_pactspirits.py` 从 [tlidb.com/cn/Pactspirit](https://tlidb.com/cn/Pactspirit) 列表页与 114 个战斗契灵详情页生成 `Core/Data/pactspirits.json`（内嵌资源 `TorchlightBuild.Core.Data.pactspirits.json`）、`App/Assets/Pactspirits/*.png` 与 `App/Assets/ContractNodes/*.png`。共 183 条 = 战斗 114（攻击 39 / 法术 18 / 召唤 15 / 生存 15 / 持续 12 / 火冰电腐蚀 / 灵药各 3）+ 掉落 69；稀有度各 61。战斗契灵详情页解析出 16 个契约盘节点（10 个增益：内环 6 / 中环 3 / 外环 1；1 个未定宿命槽位；5 个未定宿命解锁的命运槽位），节点图标 166 张（64×64）。掉落契灵只做数据录入，2 条未命名掉落契灵保留原页面缺名状态，2 个 CDN 403 图标使用占位。
  - `tools/fetch_tlidb_destinies.py` 从 [tlidb.com/cn/Destiny](https://tlidb.com/cn/Destiny) 并参考帮助手册 `Destiny_Type` / `Undetermined_Fate` 生成 `Core/Data/destinies.json` 与 `App/Assets/Destinies/*.png`。共 193 条 = 小型宿命 51 / 中型宿命 42 / 天命 46 / 双生天命 53 / 未定宿命 1；每个条目保留类别、效果行、安装 / 移除说明和图标。
  - 参考帮助手册：`Pactspirit`、`Drop_Pactspirit`、`Regular_Pactspirit_Setting`、`Destiny_Type`、`Undetermined_Fate`；SS7 官方说明：可同时结契 3 个掉落契灵 + 3 个战斗契灵；命运可替换已加点天赋点原本效果。
- **Core 模型（`Core/PactSpirits/`）**：
  - `PactSpiritDefinition` / `PactSpiritDatabase`：183 条、战斗 114、掉落 69，字段含类型、稀有度、图标、概述、`enhancementName` / `enhancementModifiers`、`ascensionRewards`、tlidb 来源、`enhancementId/level`、`ContractNodes` 及派生 `GainNodes` / `InnerNodes` / `MiddleNodes` / `OuterNode` / `FateSlots` / `UndeterminedFateSlot`；不再保留点数或契约点字段。
  - `PactContractNodeDefinition` / `PactContractNodeKind`：节点序号、等级、类型（Inner / Middle / Outer / FateSlot / UndeterminedFateSlot）、环名、名称、效果行、图标、dataId 与搜索文本；提供 `IsInnerNode` / `IsMiddleNode` / `IsOuterNode`。
  - `PactSpiritSlot` / `PactSpiritLoadout`：最多 3 个战斗槽位；槽位持有 `PactSpirit`、`NodeDestinies`（键为增益节点 Index；小型→内环、中型→中环，外环不可存）、`UndeterminedFate` 与固定 5 个 `ExtraFateSlots`；`ExtraMediumFateCount` / `ExtraFateSlotTotalCount` 用于界面计数。`SetBattle` 更换 / 清空契灵会清除该槽位全部命运。安装 / 移除方法：`InstallNodeDestiny` / `RemoveNodeDestiny` / `InstallUndeterminedFate` / `RemoveUndeterminedFate` / `InstallExtraDestiny` / `RemoveExtraDestiny` / `ClearDestinies`。`InstallUndeterminedFate` 只接收槽位与命运，不再接收数量；安装后固定得到 5 个额外槽位。
  - `DestinyDefinition` / `DestinyDatabase` / `DestinyCategory` / `DestinySlotGroup` / `DestinyRules`：小型资格 9、中型资格 4（天命与双生天命按中型计入）；`MaxExtraFateSlots = 5`、`MaxExtraMediumFates = 3`；未定宿命每战斗槽位 1（共 3）。小型命运只能进内环，中型命运（含天命 / 双生天命）只能进中环；外环永久生效不可替换。未定扩展槽位可装小型或中型，其中每个契灵最多 3 个中型；这些槽位不占小型 / 中型资格。双生天命在节点与扩展槽位中的总计数 ≥ 2 才激活。
- **规则（必须保持）**：
  - 选择战斗契灵后自动点亮其专属契约盘的 10 个增益节点；不维护点数预算，不提供手工节点名称 / 效果编辑。
  - 小型命运只能替换内环节点；中型命运（含天命 / 双生天命）只能替换中环节点；外环节点永久生效，不能被命运替换。
  - 安装命运只替换所安装内环 / 中环节点的效果；该契灵的外环节点、其它节点、基础属性（进攻强化 / 升阶奖励）与背景效果全部保留。卸载命运后该节点恢复原效果。
  - 安装资格：小型 9、中型 4；天命 / 双生天命计入中型资格；未定宿命槽位与扩展槽位不占小型 / 中型资格。替换节点上已有命运时先扣除旧命运资格，再检查新命运资格（替换同资格命运净数量不变）。
  - 每个战斗契灵 1 个未定宿命槽位（共 3 个），只能安装未定宿命；安装后固定预留 5 个额外命运槽位（界面在安装前也显示 5 个未解锁占位）。5 个槽位中最多 3 个可安装中型命运（含天命 / 双生天命），其余可安装小型命运；不再让用户选择数量或槽位类型。
  - 移除未定宿命会同时移除其 5 个扩展槽位上的全部命运；节点弹窗必须提示。
  - 双生天命需同时安装 2 个相同条目才激活，计数包含内环 / 中环节点与额外槽位；不足 2 个时界面显示「未激活」。
  - 安装 / 移除 / 更换契灵、命运后，卡片节点图标与副标签、顶部汇总、资格计数、增益下拉摘要与当前明细必须同步刷新；更换 / 清空战斗契灵会清除该槽位全部命运。
  - 增益明细区域默认收起（`IsGainDetailsExpanded = false`），下拉框本身始终占用一行；页脚规则与数据来源默认收起。这样在默认窗口/未最大化时顶部汇总、增益下拉与三张卡片仍然可见，无需为了查看增益类别或窗口内容而先最大化。
- **布局选择（必须保持）**：
  - 用户已明确：无需复刻游戏内三叶连线画布，解锁顺序也不影响本模拟器（默认点亮全部节点）。因此采用**三列等宽对称卡片**，每张卡片代表一个战斗契灵槽位，内部按「外环 / 中环 / 内环」分组并用固定 3 列排布内环节点（2 列×3 行数据顺序重排为 3 列×2 行，同一列上下为同类型节点）。
  - 每个契灵的未定宿命区位于其卡片内部（对应的「大框」）：未定宿命槽位 + 5 个固定扩展槽位，安装前显示未解锁占位。不要重新引入 Canvas、几何坐标、白色连线或 120° 旋转布局。
  - 卡片必须等宽、顶部对齐、内部留白一致，不互相挤压；所有节点按钮保持原来的圆形图标与 `Uniform` 图片比例。
- **UI（`Views/PactSpiritView.xaml` / `PactSpiritViewModel`）**：
  - 子页签只剩「契约板」「掉落契灵」。战斗契灵与命运已整合进契约板页，不再有独立「战斗契灵」「命运」页面，也不再保留「当前槽位」侧栏。
  - 顶部汇总卡显示切换说明、全局安装资格与汇总；下方三列卡片：头部为契灵头像 / 槽位 / 名称 / 稀有度类型 / 已安装命运数与「更换契灵」「清空」；空槽位显示「选择战斗契灵」大按钮。
  - 已选卡片：外环区（1 个，永久生效）、中环区（3 个，可替换中型天命）、内环区（6 个，可替换小型天命，3 列 × 2 行按同列配对）、未定宿命区（未定宿命槽位 + 槽位 1~5）。节点按钮直接显示真实图标；被命运替换时显示命运图标，下方副标签显示「对应命运名称」；未定宿命未安装时 5 个扩展槽位显示锁形占位与「未解锁」。
  - 节点弹窗：外环只显示效果与永久生效提示；内环节点显示「安装 / 更换小型命运」，中环节点显示「安装 / 更换中型命运」；已安装命运显示可移除；未定宿命槽位显示未定宿命图标 / 名称 / 效果与安装 / 移除按钮。未定宿命扩展槽位弹窗显示「安装命运 / 更换命运」，并提示额外槽位不占资格、最多 3 个中型。
  - 命运选择弹窗按目标动态筛选：内环节点只显示小型命运（全部 51 / 小型 51）；中环节点只显示中型范围（全部 141 = 中型 42 + 天命 46 + 双生天命 53）；额外槽位显示全部 192 条可安装命运（未定宿命通过槽位安装）。弹窗标题/提示说明当前替换类型；安装失败（如资格已满、额外槽位中型已满）在弹窗内显示原因。
  - 战斗契灵弹窗：名称 / 类型与稀有度多选标签 / 卡片列表 / 详情 + 「装备到此槽位」。类型与稀有度各一行独立标签，同组与跨组均支持多选、多个标签与搜索框关键词取交集；「全部」清空该组选择。掉落契灵页签稀有度标签也支持多选。图片、图标与文字保持原比例 / 完整可见，**搜索框与筛选标签必须分行布局，禁止使用 Margin 偏移把标签压到搜索框上**（2026-12-27 已修复一次该问题）。
  - 搜索框（战斗 / 命运 / 掉落）直接双向绑定 VM 的 Query，不再使用 code-behind 的 TextChanged 事件；打开新目标命运弹窗时清空 Query 并重建该目标的筛选胶囊。
  - 列表任意条目必须支持鼠标点击切换选中并刷新详情；`PactCatalogRowStyle` 的 `ListBoxItem` 必须保持 `Focusable=True`（只关闭 `FocusVisualStyle`），若设为 `False`，WPF 会把鼠标点击吞掉，表现为只能保留默认第一项（2026-12-27 已修复）。
  - 顶部汇总卡片的「已生效增益」区：一个 `ComboBox` 选择 **契灵增益 / 契约盘节点 / 命运增益**（选项显示当前摘要），右侧「展开明细 / 收起明细」按钮控制当前类的列表区域；列表使用 `PactGainGroupTemplate`，固定高度约 150 DIP 内滚动。默认收起明细以压缩页面高度。三类列表内容：**契灵增益**=基础 + 外环（「基础 + 外环永久生效」）、**契约盘节点**=内环 / 中环（被替换节点仍列原效果但标「已被「…」替换」并灰显）、**命运增益**=全部已安装命运（双生未激活标「未激活」；额外槽位 / 未定宿命标「生效（不占资格）」）。页面底部「规则与数据来源」按钮默认收起规则文本与来源。
  - 新增/调整样式：`PactGainComboBoxStyle` / `PactGainComboItemStyle` 为深蓝金边下拉框（显示 `SelectedItem.DisplayText`，下拉项带 Title + Summary）；`PactGainCategoryOptionViewModel` 保存三类选项及各自主摘要。
  - 图片：契灵原图 232×384 → 落地 116×192，命运原图 256×256 → 落地 128×128，节点图标 64×64；界面 `Image` 全部 `Uniform`；脚本不再强制正方形 resize。
- **测试**：`PactSpiritTests.cs`（183 / 114 / 69、类型 / 稀有度计数、已知条目与节点、三条战斗槽、全部战斗契灵 16 个真实节点 / 166 图标、内环 6 / 中环 3 / 外环 1 分组、掉落契灵无契约盘）；`DestinyTests.cs`（193 / 51 / 42 / 46 / 53 / 1、已知条目、小型→内环 / 中型→中环 / 外环不可替换、空槽与掉落契灵校验、小型 9 / 中型 4（含天命、双生天命）上限与已满替换、双生天命全局激活、未定宿命固定 5 槽位 / 中环外环不可装 / 扩展槽位最多 3 个中型且不占资格 / 小型可占满 5 槽 / 移除连带清除、更换 / 清空契灵清除命运）；`DivinitySlateTests.cs`（6 类 × 6 形状、930 条非传奇天赋与 135 条神格生效上限、27 条新神核心、190 核心 / 141 条上限、新神 36 条只进核心槽、7 传奇效果 / 图标 / 上限 / 形状、3 冥王、24 格棋盘与旋转 / 越界 / 重叠 / 移除）；合计 894 项。
- **接入现状**：已生效的契灵基础 / 强化 / 升华 / 外环 / 契约盘节点经计算页「契灵」来源、命运经「宿命」来源进入词缀列表（文本解析链路参与计算）；尚未折算为 `AffixLibrary` 可聚合词条；徽章 / 技能升级等尚未实现。

### 7.11 神格石板与冥王神格（神格页）

- **数据来源**：`tools/fetch_tlidb_divinity_slates.py` 从 tlidb `Divinity_Slate`（`ManualRule` / `烙印神格石板` / `Item#36` / `非传奇神格石板#1236` / `传奇神格石板#163` / `传奇装备#7`）、6 个非传奇类型详情页、7 个传奇石板详情页抓取；读取现有 `talents.json` 的核心 requiredPoints、`ethereal_prism.json` 特殊核心名；产出 `Core/Data/divinity_slates.json` + `App/Assets/DivinitySlates/*.png`。本轮按用户确认把 tlidb 非传奇面板中 27 条「中型天赋」（group 新神）改归核心专属：非传奇面板 930 条（不含新神）、核心 190 条（9 条新神核心 + 27 条改归，共 36 条新神核心）、`extraTalents` 27 条（皆 core）；总池 930 + 190 + 116 = 1236 不变。`coreLevel`：12 → 一级 18、24 → 二级 114、22 条棱镜特殊核心按二级（二级共 136）、新神 36 条 null。
- **规则（必须保持）**：
  - 基础：神格石板在【天赋-新神的造像】中装备；放棋盘黑格生效，占格由形状决定，必须完整在棋盘内且不重叠。非传奇全域 / 魔方大量掉落，传奇（除蛾火燎原之刻）仅魔方掉落，冥王仅守夜掉落。
  - 非传奇：6 类，每类 6 种四格形状 `L1..Z2`；天赋池六类合计小 395 / 中 285 / 传奇中型 250，共 930；135 条传奇中型带 Cap 1。新神 27 条**不属于**非传奇池，任何小型 / 中型 / 传奇中型槽都不能出现新神天赋。
  - 传奇：7 种，`EffectCap` 3 / 3 / 3 / 未标 / 1 / 未标 / 1；形状：星星蛾火 1 格、群星辉陨 2 格直线、神性一角 3 格折角、**寰空神隙 6 格直线**、神之谱系 7 格、众星归所 8 格、蛾火燎原之刻 1 格；核心只出现在「神之谱系」。
  - 槽位（`DivinitySlateAffixRules`）：非传奇 5 槽（按六神池）；群星辉陨 4（小 / 小 / 小或中 / 中）；神性一角 2（传奇中型）；神之谱系 4（小或中 / 小或中 / 中或一级核心 / 二级核心）；冥王 3（冥王天赋点）；**星星蛾火 1 个复制方向槽**（上 / 下 / 左 / 右）；**寰空神隙 1 个复制方向槽**（左 / 右，`CopyDirectionOptions` 限制）；**蛾火燎原之刻 / 众星归所 0 个手动槽**。
  - 新神核心（36 条）只能在神之谱系一级 / 二级核心槽：非核心槽拒绝 core；一级槽允许 CoreLevel 1 与 null，二级槽允许 CoreLevel 2 与 null。
  - 冥王：审判 / 侵染 / 放逐 3 种直接上棋盘；每名角色 1 枚，3 个可编辑孔位（116 条）；审判固定占 (1,1)/(1,4)/(4,1)/(4,4) 四个标记位置中的三个，默认缺左下，点击石板可切换缺格；侵染 3 格直线、放逐 3 格斜线，可旋转。
  - 复制规则（`DivinityCopyResolver`）：星星蛾火按选中方向复制相邻石板最后一条已选天赋；蛾火燎原自动复制所有相邻（8 向）石板的最后一条已选天赋；寰空神隙按选中左 / 右方向复制该侧相邻石板的中型 / 传奇中型 / 至臻冥王（无方向不复制）；众星归所复制相邻石板的中型天赋（不含传奇中型）。核心天赋不可复制（星星 / 蛾火最后一条若是核心则本次不复制；寰空 / 众星按种类过滤时排除 core）。复制出的词条仍按跨棋盘 Cap 计数：额度已满时保留复制条目（`IsCopied=true`）但 `IsEffective=false`，原因「神格生效上限为 N（已复制，但效果无效）」。当前基于各石板手动已选词条结算，不做二次递归复制。
  - 棋盘：`DivinityBoardLayout` 6×6 去四角，行 2 / 4 / 6 / 6 / 4 / 2（24 格）。
- **Core 模型（`Core/Divinities/`）**：
  - `DivinitySlateDatabase`：`Rules` / `Shapes`（6）/ `NonLegendaryTypes`（6）/ `NonLegendaryTalents`（930）/ `ExtraTalents`（27，皆 core）/ `CoreTalents`（190）/ `LegendarySlates`（7）/ `NetherKingTypes`（3）/ `NetherKingAffixCount`（116）/ 计数；`ExtraTalents` 通过 `BuildTalent(dto, Core)` 构建。
  - `DivinitySlateTalentDefinition`：`Kind` / `Text`（保留换行）/ `Cap` / `CoreLevel` / board / group / category / `IsExtra`；`DivinityLegendarySlateDefinition`：效果、图标、`Shape`、`EffectCap`、flavor。
  - `DivinitySlateShape` / `DivinitySlateShapeRotations` / `DivinityBoardLayout` / `DivinitySlateBoard`（`TryPlace`、`TryReplaceShape`、`CanMove`、`TryMove`、移除 / 清空 / 占用查询）；`DivinitySlateShape.RotationDegrees` 从 `_r1/_r2/_r3` 返回 90 / 180 / 270，供选择区预览图旋转。
  - `DivinityNetherSlateShapes`（审判标记位置 / 四选三 / 固定锚点 (1,1) / 默认缺左下；侵染 / 放逐图标旋转）。
  - `DivinitySlateAffixRules`（5 / 4 / 2 / 4 / 3 / 1 四向复制槽 / 1 左右复制槽 / 0 手动槽）。
  - `DivinityCopyDirection`（Up / Down / Left / Right，稳定 id 与文本；寰空神隙用 `LeftRight` 与 `SpaceRiftEffectText`）；`DivinityAffixReference`（词条 / 核心 / 冥王 / 方向统一引用）；`DivinityCopyResolver`（输入棋盘 + 各石板引用列表，返回手动 / 复制 / 是否生效 / 来源）。
  - `NetherKingDivinity*` 保留；词缀 `Cap` 从文本解析（7 条）。
- **UI**：
  - `DivinitySlatesViewModel` + `DivinitySlatesView` 是唯一入口；`DivinityHubViewModel` / `DivinityLibraryViewModel` / 旧 `DivinityViewModel` 与其 View 已删除，底层数据 / 词缀来源保留。
  - 左 528 × 528 棋盘 + 状态；右侧顶部新增「已装备词条」ComboBox（全部 / 非传奇 / 传奇 / 冥王）与「展开明细 / 收起明细」按钮。展开面板**替换右侧选择区**（不增加页面高度），显示提示与本轮所有已装备石板分组：标题 / 图标 / 形状、手动词条（含复制方向槽）与复制词条、来源、Cap 与无效状态；所有棋盘 / 词条 / 审判位置变化都会刷新。
  - 操作弹窗：原效果 / 描述、生效上限；本轮新增「已选词条」列表（含复制方向槽、手动词条、复制结果与「已复制但无效（上限 N）」）；有手动槽显示编辑，审判显示缺格按钮，复制类 0 槽只移除。
  - 词条编辑弹窗：候选按规则过滤；星星蛾火只有 4 个方向候选；搜索 / 清空 / 上限拦截；候选来自 930 非传奇、190 核心、116 冥王。
  - 新神 36 条只在核心候选池出现（神之谱系第 3 / 4 槽）；非传奇 / 传奇中型候选不再出现新神条目。
  - 复制结算当前不写 `BuildState` / 计算页；`NetherKingDivinityLoadout` 未与棋盘同步；冥王每名角色 1 枚。
- **测试**：`DivinitySlateTests.cs` 覆盖：6 类 / 6 形状 / 930 非传奇（395 / 285 / 250）/ Extra 27 core / 190 核心（新神 36、141 cap1、49 null、18/136/36 层级）、新神非核心槽拒绝、传奇效果 / 上限 / 形状、规则文本、24 格布局、放置 / 移除 / 大形状、冥王标记 / 缺左下 / 侵染两向 / 放逐两向 / 上限 7、槽位规则（含星星蛾火 1 方向、蛾火燎原等 0 槽、新神只进核心）、`TryReplaceShape`、形状选项预览角度（0 / 90 / 180 / 270 与 `_r1/_r2/_r3`）；新增复制结算测试（星星蛾火按方向 / 无方向；蛾火燎原全相邻 + 核心不可复制 + cap1 传奇中型复制无效；寰空神隙按选中左 / 右方向过滤 + 核心排除 + cap1 无效）；合计 894 项测试。

### 7.12 药香师｜赛琪特性数值与计算规则（计算页）

> 数值来源：[tlidb.com/cn/Licorice_Note](https://tlidb.com/cn/Licorice_Note)（已内嵌于 `Data/heroes.json` 的 1~5 级文本）；规则以用户确认为准。实现见 `Core/Heroes/SageTraitRules.cs`（`SageTraitSnapshot` / `SageTraitCalculator.CalculateFromSnapshot` / `BuildContributions`）、`Core/Calculation/HeroTraitEffects.cs`、`Core/Calculation/SurvivalValueCalculator.cs`、`App/ViewModels/SageTraitPanelViewModel.cs`、`App/Views/CalculatorView.xaml`；测试见 `SageTraitRulesTests.cs`、`SageTraitCalculationTests.cs`。

- **生效前置**：基础特性「甘草前调」（`1800001`）需技能页**第 2 主动技能栏位**（行号 1）配置带「灵药」标签的主动技能，否则该特性与全部药香药材不生效；
- **药材互斥**：伤害药材（锐叶草 / 双棘花 / 弥散孢子）、防御药材（韧苔 / 幽灵花蕊 / 变色藤）、辛味通窍盐功能药材（荚果壳 / 剑兰叶片 / 风滚草种籽）、复调甘草酊特殊药材（妖精的眼泪 / 雷龙的鳞片 / 石像鬼的犄角）**各选一项、同类互斥**；`SageTraitLoadout` 以四个单值枚举强制互斥；
- **灵药技能效果加成分流**：
  - 加成来源：甘草前调 Lv.5「人造月亮」+12%、野心家香氛 Lv.1~5 +18%~+30%（**一般视为常驻**）、不凋花蜜露（最大生命 / 最大魔力加成的 100%~180%，上限 +30%~+70%）、其他来源手动补充；
  - **受加成**：甘草前调的伤害药材与防御药材效果；
  - **不受加成**：辛味通窍盐功能药材的充能进度、复调甘草酊及其三种特殊药材效果；
- **辛味通窍盐**（`1800011`，45 级）：随机预备间隔 8/7/6/5/4 秒，激发 / 诅咒技能加成 200%~320%（上限分别 +40%~+160% / +30%~+110%）；**仅作用于该特性随机预备的那一个技能**，安装多个带「激发 / 诅咒」标签技能时同一时间仅 1 个受加成；
- **60 级互斥**：「长生不老药」（`1800021`）与「野心家香氛」（`1800022`）互斥，由 `HeroTraitSelection` 同需求等级组互斥保证；
- **接入核心计算**（`SageTraitSnapshot` 随 `HeroTraitSnapshot.Capture` 采集，由 `HeroTraitEffectBuilder` 合并进 `HeroTraitEffects`，与 UI 面板共用 `SageTraitCalculator.CalculateCore` 同一套数值）：
  - **核心输出 / 额外伤害加成**：甘草前调 · 锐叶草（暴击时额外伤害，受灵药技能效果加成）、弥散孢子（敌人额外受到的伤害，按单层计；受灵药技能效果加成）、长生不老药（按临时生命 / 魔力每 5% 一档折算，有上限）、复调甘草酊 · 妖精的眼泪（按最大护盾每 400 折算，有上限；不受灵药技能效果影响）、雷龙的鳞片（Lv.2 起额外增伤；不受灵药技能效果影响）；
  - **生存 - 减伤 / 生存值**：甘草前调 · 韧苔（按「存在任意召唤物」勾选开关生效，计算值受灵药技能效果加成且封顶 -60%，经 `HeroTraitEffects.DamageReduction` 同时进入「减伤」行与 `SurvivalValueCalculator` 的通用承伤乘区）；
  - **机制型不折算进静态行**：双棘花（收割两次概率）、幽灵花蕊 / 变色藤（承伤转化）、辛味通窍盐（随机预备技能）、石像鬼的犄角（格挡几率与反噬）、野心家香氛 / 不凋花蜜露（仅作为灵药技能效果加成来源参与药材数值缩放）；
  - 面板提供「存在召唤物」「临时生命 / 魔力 %」「最大护盾」三项派生输入与「已计入计算」摘要，改动即触发计算页刷新。
- **追忆复苏**：追忆复苏词条实际绑定已装备英雄追忆，不属于可直接获得的属性；基础特性槽位规则适用于所有英雄（见第 8 节）。

### 7.13 圣枪｜卡里诺「荣光游侠」（枪1）特性数值与计算规则（计算页）

> 数据来源：[tlidb.com/cn/Ranger_of_Glory](https://tlidb.com/cn/Ranger_of_Glory)、[Magic_Shot](https://tlidb.com/cn/Magic_Shot)、[Special_Ammo](https://tlidb.com/tw/Special_Ammo)；规则以用户确认为准。实现见 `Core/Heroes/RangerOfGloryTraitCalculator.cs`、`Core/Calculation/RangerOfGloryCalculator.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`；测试见 `RangerOfGloryTraitTests.cs`、`HeroTraitParsingTests.cs`。

- **基础特性「荣光游侠」（600001）**：投射物技能消耗弹药；每次消耗弹药额外 +35/42/49/56/63% 投射物伤害；+6 初始弹匣容量（用户确认基础为 0，实际总容量 **6 发**）；基础装填 0.6 秒；装填过程中无法使用投射物技能；攻击速度或施法速度加成的最大值的 150% 作用于装填速度；装填过程中 +45% 移动速度；总是尝试自动装填，装填可以打断。Lv.5 人造月亮：+20% 几率装填特殊弹药、+20% 魔术射击持续时间。
- **45 级「弹药专家」（600011）**：+2 特殊弹药槽位；+30% 几率装填特殊弹药；消耗特殊弹药时额外 +15/23/31/39/47% 该次投射物技能伤害；消耗特殊弹药时 50% 几率获得魔术射击，持续 4 秒，间隔 8 秒。
- **魔术射击**：期间每次使用 / 触发投射物技能消耗 3 枚弹药（枪1 的 60 级「倾泻」改为消耗弹匣全部弹药）；装填立即完成；若消耗多枚特殊弹药，技能获得对应辅助技能效果。当前计算只展开英雄特性自身数值与「皇家军火库」；特殊弹药辅助技能效果仍属于现有辅助技能体系，不在此处重复展开。
- **60 级二选一**：倾泻（600021，魔术射击期间消耗全部弹匣；每消耗一枚特殊弹药额外 +5/8/11/14/17% 伤害）；裂风扳机（600022，攻击 / 施法速度增加或减少的 15/19/23/27/31% 作用于特殊弹药装填几率；特殊弹药按槽位顺序装填）。
- **75 级二选一**：永不停歇（600031，魔术射击期间每消耗一枚特殊弹药延长 0.04/0.05/0.06/0.08/0.1 秒）；有备无患（600032，+1 特殊弹药槽位，该槽位允许安装投射物专属华贵 / 崇高辅助；消耗特殊弹药时额外 +15/20/25/30/35% 该次投射物技能伤害）。
- **专属追忆复苏「皇家军火库」（500202800）**：每激活一个华贵辅助 +50% 投射物速度（上限 +150%）；每激活一个崇高辅助额外 +10% 投射物伤害（上限 +30%）。统计范围为**全部技能栏已装配**的华贵 / 崇高辅助（主动 + 被动全部辅助槽；用户确认原则上是全部）；只对投射物技能生效。
- **量化模型**：
  - 基础/特性最终 DPS = 本体基础秒伤 × 弹药基础额外伤害 ×（特殊弹药 45/75 额外伤害 × 60 倾泻额外伤害）× 皇家军火库额外伤害 × 有效射击覆盖率；非投射物技能不生成专项行。
  - 特殊弹药装填几率 = 45 级 30% + 基础 Lv.5 人造月亮 20% + 裂风扳机（攻击 / 施法速度加成 × 15~31%），按每枚弹药独立概率、上限 100%。
  - 装填时间 = 0.6 ÷（1 + 所选技能速度加成 × 150%）；普通射击按「弹匣 6 发 ÷ 攻速 + 装填时间」计算有效射击比例；魔术射击期间装填立即完成。
  - 魔术射击期望覆盖率：消耗特殊弹药 50% 触发、间隔 8 秒、基础持续 4 秒（Lv.5 人造月亮 +20%）；永不停歇按每枚特殊弹药延长；若有效持续时间 ≥ 8 秒或延长速率 ≥ 1 秒/秒则按 100% 覆盖，否则按 `有效持续时间 ÷ (8 + 期望等待)` 估算。当前为期望模型，不模拟逐次触发时间轴。
  - 45 与 75 的特殊弹药额外伤害来自两个不同特性，分别叠乘；同一特性内每枚特殊弹药也分别叠乘（用户确认）。倾泻按魔术射击期间每枚特殊弹药分别叠乘。
  - 有效射击覆盖率 =（1 − 魔术射击覆盖率）× 普通射击可射击比例 + 魔术射击覆盖率；每发特殊弹药期望按普通 / 魔术射击的射击次数加权。
  - 计算页输出：`枪1·最终秒伤`、`枪1·特性倍率`、`特殊弹药装填几率`、`魔术射击覆盖率`、`装填时间`、`有效射击覆盖率`、`每发特殊弹药期望`、`追忆复苏·皇家军火库`；主行在枪1投射物技能生效时标为「基础秒伤」。
- **已知边界**：特殊弹药槽内的辅助技能效果未单独展开（沿用现有辅助体系）；魔术射击采用期望覆盖率而非逐次时间轴；未模拟装填被打断 / 手动装填操作；未模拟弹匣内每发弹药的具体排列（按每枚独立概率与槽位顺序规则折算期望）。

### 7.14 圣枪｜卡里诺「至暗掠影」（枪2）特性数值与计算规则（2026-12-28）

> 数据来源：[tlidb.com/cn/Lethal_Flash](https://tlidb.com/cn/Lethal_Flash)、[Deflection](https://tlidb.com/cn/Deflection)、[Fortitude](https://tlidb.com/tw/Fortitude) 与 2026-12-28 用户确认。实现见 `Core/Heroes/LethalFlashTraitCalculator.cs`、`Core/Calculation/LethalFlashCalculator.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`；配置项「角色状态」见 `BuildState.DeflectionStacks` / `FortitudeStacks`、`ConfigViewModel`、`ConfigView.xaml`；测试见 `LethalFlashTraitTests.cs`、`HeroTraitParsingTests.cs`。

- **基础特性「至暗掠影」（610001）**：投射物技能消耗弹药；+12 初始弹匣容量（用户确认总容量 **12 发**）；总是自动装填，装填 0.6 秒 / 每次 2 发；装填过程中可释放投射物技能但会打断装填；消耗弹药时额外 +50/57/65/73/82% 伤害；+2 投射物数量。Lv.5 人造月亮：核心技能被 **1 级散射辅助**（+2 投射物数量、额外 +7.4% 伤害，见 `SkillDatabase` 散射 Lv.1）。
- **45 级二选一**：
  - 衔尾恶蛇（610011）：投射物达到最大飞行距离后返回自身，再飞 75% 距离，可再次击中路径敌人；投射物伤害额外 -40/37.5/35/32.5/30%。按用户确认，**单体按去程 + 回程各命中一次**（2 次命中），两次都受该额外伤害惩罚。
  - 绝境迫近（610012）：投射物射程 -70%；远程攻击直射投射物额外 +46/53/60/69/77% 伤害（仅 `攻击 + 远程 + 直射 + 投射物` 标签技能）；释放投射物技能时获得 1 层强硬。
- **60 级「掠影弹匣」（610021）**：每 1% 投射物速度 +2/2.5/3/3.5/4% 装填速度；每 70% 投射物速度 +1 装填数量；消耗弹药时额外 +5/10/16/21/27% 伤害。投射物速度由 `AffixStatCalculator.CalculateProjectileSpeedPercent(list)` 从词缀列表解析（普通与额外乘区合并为净增益），当前不新增通用行，只在枪2专项行中显示。
- **75 级二选一**：
  - 掷地无声（610031）：投射物可向地面弹射，不能对已击中的敌人再次弹射；额外 +28/34/40/47/55% 投射物伤害；弹射后飞行距离固定 9 米；+1 弹射次数。单体不重复命中，因此 DPS 只计额外伤害与弹射次数展示。
  - 向影而生（610032）：拥有偏斜时额外 +32/38/44/50/56% 投射物伤害；没有偏斜时额外 -24/28/31/34/37% 受到的伤害。
- **专属追忆复苏「潜入夜色」（500202900）**：+2 偏斜上限；受击时不再消耗偏斜，但偏斜只持续 3 秒；拥有偏斜时额外 +20% 投射物伤害。当前按配置项输入当前偏斜层数判定，不模拟 3 秒逐次时间轴；`DeflectionMaxStacks` 仅作为展示（4 + 2）。
- **配置项「角色状态」**（2026-12-28 用户确认，不放在角色页）：在配置项左卡新增「偏斜 / 强硬」手动当前层数输入，供所有英雄的防御与枪2特性使用：
  - 偏斜：每层使受到的击中伤害额外 -6%，基础层数上限 4、最大上限 10；受击消耗全部层数；`DeflectionStacks` 0 ~ 10。
  - 强硬：每层使受到的击中伤害额外 -5%，持续 10 秒；基础上限 3 层（装备 / 天赋可提高）；`FortitudeStacks` 0 ~ 20。
  - `HeroTraitSnapshot` 捕获两值；`HeroTraitEffects.DamageReduction` 合并二者减伤；BD 导出导入写入 `CharacterSnapshot`。
- **自动装填循环模型**：装填时间 = 0.6 ÷（1 + 掠影弹匣装填速度%）；每次装填数量 = 2 + floor(max(0, 投射物速度%) ÷ 70)（需点选掠影弹匣）。若攻击间隔 ≥ 装填时间，有效射击覆盖率 = 100%；否则弹匣打空后按「装填时间 + 该批弹药射击时间」循环，有效射击覆盖率 = 装填数量 ÷（装填数量 + 装填时间 × 攻速）。不设手动装填；不模拟初始 12 发首轮弹匣与射击打断装填的逐次时间轴，按长期稳态计算。
- **最终倍率**：本体基础秒伤 × 消耗弹药额外伤害 × 掠影弹匣额外伤害 × 衔尾恶蛇（2 次命中 × 每次惩罚）或绝境迫近 × 掷地无声或向影而生 × 潜入夜色 × Lv.5 散射 × 有效射击覆盖率；非投射物技能不生成专项行。
- **输出行**：`枪2·最终秒伤`、`枪2·特性倍率`、`装填时间`、`每次装填数量`、`有效射击覆盖率`、`投射物速度`、`偏斜·强硬防御`、`追忆复苏·潜入夜色`；主行在枪2投射物技能生效时标为「基础秒伤」。投射物数量 +2（Lv.5 散射再 +2）进入通用「投射物数量」行并影响技能模式「所有投射物」。
- **已知边界**：特殊弹药辅助与逐次装填打断时间轴未展开；强硬 / 偏斜层数由配置项手动输入；Lv.5 散射按独立虚拟辅助处理（未检测是否已在技能上挂载同名散射辅助）；地面弹射仅计额外伤害与弹射次数，不模拟多目标弹射链。

### 7.15 圣枪｜卡里诺「战火狂徒」（枪3）特性数值、温度循环与格挡生存（2026-12-28）

> 数据来源：[tlidb.com/cn/Zealot_of_War](https://tlidb.com/cn/Zealot_of_War)、[Block](https://tlidb.com/cn/Block)、[Burning_Red](https://tlidb.com/cn/Burning_Red)、[Overheated](https://tlidb.com/cn/Overheated)、当前赛季 TapTap 枪3实测贴（33 / 36 层升温）与 2026-12-28 用户确认。Bilibili 公开视频页/API 仅用于读取公开标题、发布时间、播放量等元数据（搜索页验证码未绕过，未登录账号）；当前赛季机制以编年史和当前 TapTap 实测为准。实现见 `Core/Heroes/ZealotOfWarTraitCalculator.cs`、`Core/Calculation/ZealotOfWarCalculator.cs`、`BlockStats.cs`、`HeroTraitSnapshot`、`CalculatorComputation`、`CalculatorViewModel`、`ConfigViewModel`、`ConfigView.xaml`；测试见 `ZealotOfWarTraitTests.cs`、`HeroTraitParsingTests.cs`、`HeroImplementationTests.cs`。

- **基础特性「战火狂徒」（620001）**：投射物技能消耗弹药；+6 初始弹匣容量；基础装填 0.8 秒；+2 投射物数量；每有 +1 投射物数量或 +1 分裂数量，+3 弹匣容量（技能本身及其所连辅助提供的数量 / 分裂不计入）；额外 +20/26/32/38/38% 伤害；Lv.5 人造月亮 +50% 升温效果。弹匣容量 = `6 + 3 ×（2 基础 + 词缀列表非技能来源的投射物数量 + 分裂数量）`，默认 12 发。
- **45 级「焚尽荣光」（620011）**：允许空弹射击；有弹药时每消耗 1 发获得 1 层升温；空弹射击期间释放投射物技能获得过热；每层升温额外 +1.6/2/2.3/2.6/3% 投射物技能伤害与 0.1 投射物最大偏转角；过热持续 10 秒强制装填；装填结束失去所有升温与过热。升温满层按当前弹匣容量计（当前赛季 33 / 36 层实测与弹匣容量推导一致）。
- **60 级二选一**：
  - 止战之息（620021）：初始不再直接装填弹药、立即满层升温；进入过热后一直维持、不再强制装填；额外 +0/5/10/16/21% 伤害。实现对止战之息假设满层升温 + 持续过热、有效射击 100%；过热期间额外 +4% 受到伤害（编年史 Overheated）计入减伤贡献。
  - 极端温差（620022）：升温满层后不再过热、改为进入红温；红温持续 10 秒，期间不再获得过热也不装填，升温效果 ×2（编年史 Burning_Red + 当前实测），结束后立即装填；击败劲敌延长 3/4/5/5/5 秒并回复 3% 最大生命和护盾；额外 +0/5/5/10/16% 伤害。当前不模拟击败劲敌延长与回复。
- **75 级二选一**：
  - 狂战无止（620031）：每有 +1% 击退距离，额外 +0.2/0.3/0.4/0.5/0.6% 伤害、-0.1 投射物最大偏转角，最多 100 层；击退距离从装备 / 天赋 / 神格 / 追忆等词缀列表解析（`AffixStatCalculator.CalculateKnockbackDistancePercent`）。
  - 战火永燃（620032）：升温额外效果：每层升温 +0.4% 攻击和施法速度；额外 +0/5/10/16/21% 伤害。攻击速度加成当前作为 DPS 线性因子，不缩短温度循环周期。
- **专属追忆复苏「自缚枷锁」（500203000）**：停止移动后额外 +30% 升温效果，持续 8 秒；停止移动后 +20% 攻击和法术格挡率、+20% 格挡比例上限，持续 8 秒；移动时 -60% 元素抗性和腐蚀抗性上限。配置项「角色状态」新增「停止移动」复选框（`BuildState.IsStationary`，写入 BD 导出导入 / 快照）；格挡率、格挡比例上限已进入 `BlockCalculator`；移动时 -60% 元素和腐蚀抗性上限已并入抗性上限计算。
- **温度循环模型（自动长期期望）**：
  - 止战之息：满层升温等价有效层数 = 弹匣容量 × 升温效果倍率（Lv.5 人造月亮 ×1.5、自缚枷锁静止 ×1.3 叠乘），无红温、无装填停顿，有效射击 100%。
  - 极端温差：循环 = 弹匣打空时间（弹匣容量 ÷ 基础攻速）+ 红温 10 秒 + 装填 0.8 秒；红温覆盖 = 10 ÷ 周期；升温阶段取平均半层、红温阶段满层且升温效果 ×2，按时间加权得到有效升温层数；有效射击 =（打空 + 红温）÷ 周期。不模拟初始弹匣缺失、逐发时间轴、战火永燃对周期的加速、击败劲敌延长。
  - 未点 60 级时按满层过热 10 秒 + 0.8 秒强制装填估算。
  - 最终倍率 = 角色基础秒伤 ×（1 + 基础额外伤害%）×（1 + 60 额外伤害%）×（1 + 45 每层升温伤害% × 有效升温层数）×（1 + 75 战火永燃每层攻速% × 有效升温层数）×（1 + 75 额外伤害%）×（1 + 狂战无止击退伤害%）× 有效射击覆盖率；非投射物技能不产生枪3专项行。
- **输出行**：`枪3·最终秒伤`、`枪3·特性倍率`、`弹匣容量`、`升温与红温`、`有效射击覆盖率`、`击退距离与狂战无止`、`追忆复苏·自缚枷锁`；枪3投射物生效时主行改名「基础秒伤」。
- **格挡生存（编年史 Block）**：
  - 初始格挡率 0%，攻击 / 法术格挡率分别独立判定、各自上限 100%；初始格挡比例 30%，默认上限 60%，最高 80%。
  - 计算页「生存」新增「格挡」行：显示攻击 / 法术格挡率、格挡比例 / 上限；攻击格挡率 / 法术格挡率 / 攻击和法术格挡率 / 格挡比例 / 格挡比例上限均从词缀列表及当前可用追忆复苏词缀解析；条件「停止移动后」按配置项角色状态判定。
  - 格挡对「承伤」的近似：物理击中按攻击格挡期望 `1 - 攻击格挡率 × 格挡比例`，元素 / 冰 / 电 / 腐击中按法术格挡期望 `1 - 法术格挡率 × 格挡比例`，持续伤害不受格挡影响；不区分带攻击标签的元素击中，额外格挡伤害未收录。
- **已知边界**：枪3 温度循环使用长期时间加权近似，未模拟逐次装填打断、初始弹匣、击败劲敌延长与回复；战火永燃攻速不反向缩短周期；自缚枷锁的移动抗性上限 -60% 已并入抗性上限；格挡额外格挡伤害未建模；过热 +4% 承伤作为减伤贡献（负值）进入承伤计算。

### 7.16 猫眼｜艾瑞卡「疾风追猎」（猫1）与通用连续攻击底层（2026-12-28）

> 数据来源：[tlidb.com/cn/Wind_Stalker](https://tlidb.com/cn/Wind_Stalker)、[Multistrike](https://tlidb.com/cn/Multistrike)、[Multistrike_Count](https://tlidb.com/cn/Multistrike_Count)、[Stalker](https://tlidb.com/cn/Stalker)、[Mark](https://tlidb.com/cn/Mark)、[Hunting_Instinct](https://tlidb.com/cn/Hunting_Instinct)、[Cats_Night_Safari](https://tlidb.com/cn/Cats_Night_Safari) 与 2026-12-01 TapTap 连续攻击实测贴。实现见 `Core/Calculation/MultistrikeCalculator.cs`、`Core/Skills/GrantedSupportResolver.cs`、`Core/Heroes/WindStalkerTraitCalculator.cs`、`Core/Calculation/WindStalkerCalculator.cs`；UI 见 `CalculatorViewModel` 的通用「连续攻击」行与猫1专项行；测试见 `MultistrikeTests.cs`、`WindStalkerTraitTests.cs`、`HeroTraitParsingTests.cs`、`HeroImplementationTests.cs`。

- **连续攻击基础规则（所有英雄 / 攻击技能 / 辅助 / 词缀通用，2026-12-28 用户确认）**：
  - 连续攻击几率初始 0；超过 100% 的部分每 100% 必定额外再攻击一次，不足 100% 按几率追加一次；平均每轮攻击次数 = `1 + 几率/100`；连续攻击中不会再次触发连续攻击；正常消耗技能资源，资源不足 / 移动 / 使用其他非瞬时技能会中断；位移、引导、哨卫释放的技能无法连续攻击。
  - **最大连续攻击计数** = `ceil(几率/100) + 1 + 最大计数上限加成`；初始计数默认 1，按初始计数加成夹到最大计数；计数按初始计数 → 最大计数循环（初始计数=最大时固定最大计数）。
  - **连续攻击伤害递增**：第 N 次攻击按 `1 + 有效递增% × (N-1) / 100` 计算；有效递增 = 基础连续攻击伤害递增 ×（1 + 连续攻击伤害额外递增%）。
  - **连续攻击时默认 +20% 攻击速度**；另解析「连续攻击时，±X% 攻击速度」。
  - **自带辅助规则**：英雄特性 / 装备 / 传奇装备文本中“自带 / 被 N 级的 XX 辅助”视为已占用同名辅助；玩家不能同时手动连接同名辅助，手动同名辅助无效，不重复叠加（`GrantedSupportResolver` 统一解析，后续打造 / 传奇词缀同入口）。猫1「嬉戏」自带 10 级连续攻击辅助：+110% 几率、伤害递增 27%；手动再挂连续攻击辅助无效。
  - 通用计算行「连续攻击」显示几率、最大计数、平均每轮攻击次数、伤害倍率与明细来源；连续攻击期望已折入基础秒伤（攻击速度 +20% 与额外攻击次数 / 计数伤害递增）。
- **猫1 基础特性「疾风追猎」（700001）**：+26% 移动速度；每移动 1 米获得一层追猎；追猎持续期间连续攻击计数不会中断；额外 +0/5/10/15/20% 攻击伤害；Lv.5 人造月亮：追猎持续期间标记 +8 米内所有敌人、+30% 标记效果。追猎：每层连续攻击时额外 +13% 伤害，持续 4 秒，初始上限 3 层；猫眼视界达到最大连续攻击计数时最多 +3 层上限。**自动按满层估算**（基础上限 3；点猫眼视界按满层 6 层；用户确认实战基本可保持满层）。
- **45 级二选一**：游兴（700011）：移动速度增加或减少的 20/24/28/32/36% 同时作用于额外攻击伤害，最多 +30/36/42/48/54%；嬉戏（700012）：核心技能被 10 级连续攻击辅助，额外 +2/6/12/18/24% 攻击速度。
- **60 级二选一**：猫眼视界（700021）：达到最大连续攻击计数时 +1 追猎层数上限（最多 +3），额外 -4/2/8/14/20% 伤害；猫爪无影（700022）：达到最大连续攻击计数后 4 秒内连续攻击伤害额外递增 +27/34/41/48/55%。（自动按达到最大计数估算）
- **75 级二选一**：猫爪连弹（700031）：达到最大连续攻击计数时获得一层追猎；每有 3 层追猎 +1 初始连续攻击计数；额外 -18/-12/-6/0/+6% 伤害；猫猫俯冲（700032）：连续攻击时每有 +1% 移动速度，0.24/0.27/0.3/0.33/0.36% 概率使该次攻击造成相当于最大连续攻击计数的伤害。自动按满层追猎换算初始计数；猫猫俯冲按几率 ×（最大计数伤害因子 − 平均计数伤害因子）折算期望 DPS。
- **人造月亮标记（Lv.5）**：标记目标闪避 -20%、受到暴击伤害 +10%；+30% 标记效果后 -26% / +13%。用户确认计入 DPS：当前按目标受到暴击伤害 +13% 对暴击期望折算；敌方闪避 -26% 当前无命中 / 敌方闪避模型，仅显示。
- **专属追忆复苏「猫咪的彻夜游猎」（500203100）**：对劲敌造成伤害时获得一层游兴，间隔 1 秒；拥有 5 层游兴时获得狩猎本能：+1 连续攻击初始计数与最大计数上限，达到最大连续攻击计数的攻击额外 +15% 攻击伤害，持续 30 秒；狩猎本能期间无法获得游兴。自动按 5 秒启动（5 层 × 1 秒间隔）+ 30 秒持续循环，覆盖率 30 / 35 = 85.71%；狩猎本能期间 / 非期间两套连续攻击结果按覆盖率加权。
- **输出行**：通用「连续攻击」+ 猫1专项 `猫1·最终秒伤`、`猫1·特性倍率`、`追猎`、`游兴 / 嬉戏`、`60 级特性`、`75 级特性`、`追忆复苏·猫咪的彻夜游猎`；猫1 攻击技能生效时主行改名「基础秒伤」。
- **已知边界**：追猎 / 游兴 / 狩猎本能按长期自动期望（不模拟逐米移动、4 秒追猎衰减、切换目标）；猫猫俯冲按期望折算；标记的敌方闪避减益未并入命中；未实现猫猫灵影 / 哨卫连续攻击等其它英雄特性；连续攻击资源消耗与中断时间轴未展开；游兴按 5 秒启动估算（非 4 秒）。

### 7.17 英雄独立算法区与英雄独立变量配置（2026-12-28）

- **计算页布局（2026-12-28 用户确认）**：左侧计算树只保留常规 / 通用计算（核心、生存、击中、持续、召唤物、其他，以及通用「连续攻击」）；右侧「词缀列表」上方新增「英雄独立算法」卡片，只显示当前选定英雄的专项行，随英雄切换自动刷新；没有专项行的英雄不显示该卡片。
  - 当前接入：狂人1 爆裂行、狂人2 怒影行、枪1 荣光游侠行、枪2 至暗掠影行、枪3 战火狂徒行、猫1 疾风追猎行、月1 神赐冷却回复速度行；药香师保留既有独立面板。
  - `CalculatorViewModel.HeroAlgorithmStats` / `HasHeroAlgorithm` / `HeroAlgorithmTitle` 提供右侧数据；右侧卡片复用 `CalcStatLeafTemplate`，行明细仍走统一 `DetailStatKind` / `LinkedCalcRowMap`。
- **配置项·英雄独立变量**：配置项右列新增「英雄独立变量」卡片，按当前所选英雄只显示该英雄的独立变量，后续新英雄按同一入口扩展；没有独立变量的英雄显示提示。
  - 月1「众神之伟智」：原「神赐」区块从通用状态区迁入此卡片，显示「神赐生效」勾选框与「本次消耗聚能祝福」输入框；`BuildState.IsDivineGiftEnabled` / `DivineGiftConsumedFocusStacks` 继续共用。
  - 枪3「战火狂徒」：新增「手动热量」勾选框与「有效升温层数」输入（`BuildState.UseManualHeat` / `ManualHeatStacks`，0 ~ 200，写入 BD 导出导入与 `HeroTraitSnapshot`）；勾选后覆盖自动温度循环的有效升温层数参与 45 / 75 级升温伤害与战火永燃攻速，不改变温度循环 / 红温覆盖率；未勾选保持自动温度循环。
  - 猫1 追猎 / 游兴等目前按用户确认的自动满层与长期循环计算，暂不提供手动变量；后续若需要按同一英雄独立变量卡片扩展。
- **验证**：新增枪3 手动热量测试；当前全量 **894 项测试通过**。

## 8. 追忆（角色页）

> 数据来源：[tlidb.com/cn/Hero_Memories](https://tlidb.com/cn/Hero_Memories)（英雄追忆 / 基础属性 / 固有词缀 / 随机词缀）。刷新：`python tools/fetch_tlidb_memories.py`（带缓存 `tools/.cache/`）→ 产出 `Core/Data/memories.json`（内嵌资源）与 `App/Assets/Memories/memory_*.png`。**复苏词条不纳入**。
> 规则调整必须同步本节、Core 注释与 `MemoryTests` / `BuildAffixListTests`。

### 8.1 槽位与追忆种类

- 追忆槽位 0 ~ 3：槽位 0 为「基础特性新增基础特性槽位」复苏词缀解锁的基础特性追忆槽（**无该词缀时不显示，基础特性默认 1 级**；有该词缀时显示并可放入对应英雄追忆，基础 / 随机词缀数值按 `ArtificialMoonValueScale = 0.4` 缩放，基础特性等级随该槽追忆变化）；槽位 1 / 2 / 3 分别固定为 **本源的追忆**（Origin）/ **守己的追忆**（Discipline）/ **奋进的追忆**（Progress），一个槽位只能装对应的那一件追忆。
- 每个追忆固定 5 个词条位：**基础 1 + 固有 2 + 随机 2**。

### 8.2 稀有度与等级

- 稀有度只保留三档与颜色：**稀有（紫）/ 卓越（金）/ 至臻（红）**（普通、魔法已删除，`MemoryRarity` 不含 Common / Magic；`MemoryRarities.All` 只列出这三档）。
- **追忆等级与稀有度绑定且不可修改**：稀有 30 级、卓越 40 级、至臻 50 级（`MemoryRarities.MaxLevel`）；`MemoryState` 构造默认稀有 30 级，**角色页启动默认装配为至臻 50 级**（`MemoryDefaults.DefaultRarity = MemoryRarity.Pinnacle` / `DefaultLevel = 50`）。`MemoryState.Level => Rarity.MaxLevel()` 为只读派生属性，**没有 `SetLevel`**，`Level` 也没有 setter；`SetRarity` 只切换稀有度并自动同步等级与基础词条档位。编辑弹窗没有等级输入框，只读显示「30 级 / 40 级 / 50 级」。
- **特性等级**：追忆等级 30 级时该追忆提供的特性等级 +1、50 级再 +1（`MemoryRules.TraitLevelBonusFromLevel`，单件最多 +2；即稀有 / 卓越 +1、至臻 +2）；追忆词条「英雄特性等级」为固定值（如固有 +2，`MemoryState.TraitLevelFlat`），计入同一追忆。单个追忆总加成 `MemoryState.TraitLevelBonus = TraitLevelBonusFromLevel + TraitLevelFlat`。**特性等级按对应追忆计算：基础 1 级 + 对应追忆加成**，对应关系（按需求等级，树状与非树状通用）45 级特性 ↔ 本源、60 级 ↔ 守己、75 级 ↔ 奋进（`Hero.MemoryKindForRequiredLevel`；`MemorySummary.TraitLevelBonusFor(kind)` / `TraitLevelFor(kind)`；`BuildState.MemoryTraitLevelBonusFor(kind)` / `TraitLevelForMemory(kind)`，未携带时加成为 0），词条固定值只作用于所在追忆对应的特性；界面按特性 `MaxTier` 截断。槽位卡状态显示「稀有度 · N 级」「对应特性 +N」（总加成），编辑弹窗显示「对应特性等级 +N（追忆等级 30/40/50 级 +a、词条 +b）」，词缀总览副标题显示「稀有度（颜色）· N 级 · 特性等级 +X」。

### 8.3 词条与数值

- 词缀池来自 tlidb 原始数据：基础词条 5 条 / 固有词条 37 条 / 随机词条 36 条（每件追忆）；每条词缀带标签 `{ 追忆, 追忆名, 词条位 }`（词条位 = 基础词条 / 固有词条 / 随机词条），界面候选列表用 `MemoryDefinition.Eligible(slot)`（即按标签过滤，匹配规则同 5.4）。
- 基础词条（基础属性）为**三档，随追忆稀有度取值**（`MemoryAffixDefinition.ValueForRarity` / `TierIndexForRarity`，`MemoryRules.BaseTierIndexForRarity`；数据档位顺序由好到差 = 至臻 → 卓越 → 稀有）；界面档位徽标直接显示 `稀有 / 卓越 / 至臻`（`MemoryState.BaseAffixTierLabel`）。三档数值表（稀有 / 卓越 / 至臻）：
  - 本源的追忆：力量 / 敏捷 / 智慧 `70 / 90 / 110`；伤害 `84% / 108% / 132%`；召唤物伤害 `84% / 108% / 132%`；
  - 守己的追忆：最大生命 `257 / 330 / 403`；最大魔力 `140 / 180 / 220`；最大护盾 `408 / 525 / 642`；护甲值 `3700 / 4320 / 5280`；闪避值 `3700 / 4320 / 5280`；
  - 奋进的追忆：召唤物攻击速度 `28% / 36% / 44%`；召唤物施法速度 `28% / 36% / 44%`；攻击速度 `28% / 36% / 44%`；施法速度 `28% / 36% / 44%`；移动速度 `19% / 25% / 30%`。
- 固有词条档位 T1 ~ T3，随机词条档位 T0 ~ T3；界面选择时默认取最好档（下标 0）与满值品质（`ratio = 1`）。
- **同类型互斥**：同一追忆的 2 条固有词缀与 2 条随机词缀（共 4 个词条位）不会出现两条相同类型（同名或同属性键）词缀，如「冰冷伤害」出现在随机 1 后随机 2 不可再选；基础词条（1 条）不参与该互斥。核心层为 `MemoryState.IsSameAffixType` / `FindAffixOccupiedSlotLabel` / `IsAffixSelectedElsewhere`，`SetInherent` / `SetRandom` 冲突时抛异常，`BuildDataTransfer` 导入时跳过重复项并记录警告；界面候选按装备页样式显示「已选于{槽位}」红色徽标并禁用点击（见第 41 节）。
- **roll 值**：区间型档位（`tier.HasRange`，如 `+(2-4)% 火焰抗性上限`）可在 `tier.RollValues()` 中选择具体数值 —— 整数区间逐整数列举（2 / 3 / 4），非整数区间 10 等分；固定值（下限 = 上限）与纯文本词缀没有 roll 选择。`tier.RatioForValue(value)` 换算 `ratio`，`MemoryState.SetAffixRoll(slot, index, ratio)` 写回且只改数值 / 展示文本不改档位；`MemoryAffixRef.DisplayText = tier.TextForValue(Value)` 把区间替换为所选值（如 `+3% 火焰抗性上限`，负区间 `(-60--40)%` → `-50%`）；原始区间文本仍保留在 `MemoryAffixRef.Text`（词缀库页用）。界面：编辑弹窗每个词条位在 `HasRoll` 时显示 roll 下拉框（`MemoryAffixSlotViewModel.RollOptions` / `SelectedRoll`），默认上限。
- `BuildState.Memories` 默认即「三个槽位各一件稀有 30 级追忆」（`MemoryState` 构造默认 `MemoryRarity.Rare`、30 级；因此默认汇总 `TraitLevelFromMemoryLevel = 3`）；应用启动时由 `CharacterViewModel` 调用 `MemoryDefaults.Apply` 把三个开放槽位设为默认 **至臻 50 级**并为没有基础词条的槽位装上各自第一条基础属性（基础词条取至臻档）。修改追忆后调用 `BuildState.NotifyMemoriesChanged()`。
- 追忆汇总 `MemoryCalculator.Summarize` 已被 `DamageCalculator` / `SurvivalCalculator` 读取，但「计算」页当前**只展示词缀列表，不展示也不计算实际输出与生存**。
- **两个独立可选栏（不占用原本 5 个词条位，见 8.7）**：每件追忆在角色页编辑弹窗的词条位下方额外显示两条可选栏：①「追忆复苏词缀」（最多 1 条，来自 `MemoryRevivalDatabase`，仅作用于英雄追忆；**三个英雄追忆中仅一件可装配带复苏词缀的英雄追忆**，由 `MemoryLoadout.SetRevivalAffix` / `CanSetRevivalAffix` 保证，另一槽位已装时该栏禁用，基础特性追忆槽不可装配；带「英雄特性限定」的候选按当前英雄与基础特性过滤（`MemoryRevivalRules.IsUsableBy`，比较时忽略空白与间隔号：`狂人·雷恩` 与 `狂人 雷恩` 视为同一英雄），仅对应英雄可用；切换英雄与导入配置后自动移除不适用于当前英雄的已选复苏词缀）；②「稀有 / 至臻 +20% 基础属性加成」（`MemoryRules.BaseAttributeBonusPercent = 20` / `CanHaveBaseAttributeBonus`，仅稀有、至臻有概率获得，卓越不可选且切换稀有度时自动清除）。两者写入 `MemoryState.RevivalAffix` / `HasBaseAttributeBonus20`，**不计入 `AllAffixes` / `HasAnyAffix`**（不占原本 5 个词条位），也不被 `ClearAffixes()` 清除；其中 +20% 基础属性加成（`BaseAttributeBonusScale`，开启 ×1.2）**直接计入本件追忆基础（基底）词条的数值、展示文本与 `MemoryCalculator.Summarize` / `MemoryAttributeListBuilder` / `BuildAffixList`**，并与 0 号槽复苏倍率相乘叠加，复苏词缀本身不直接改变数值汇总；单元测试见 `MemoryOptionalSlotsTests`。

### 8.4 计算页词缀列表（三级展开）

- `BuildAffixListBuilder.Build(BuildState)` 收集各页签当前生效的全部词缀（含追忆未选择空位），按三级层次组织：
  1. **来源页签**（`BuildAffixList.Tabs` → `BuildAffixTab`，`TabLabel` 如「角色」「装备」；按物品出现顺序用 `GroupBy(SourceTab)` 归并）；
  2. **实际物品**（`BuildAffixTab.Groups` → `BuildAffixGroup`，如「追忆 1 · 本源的追忆」）；
  3. **物品上的词条**（`BuildAffixGroup.Lines` → `BuildAffixLine`；追忆为 5 个词条位：基础 / 固有 1 / 固有 2 / 随机 1 / 随机 2，含未选择空位）。
- 当前共接入 8 个一级来源页签：**角色**（英雄特性 + 追忆 1/2/3）、**装备**（10 槽已穿戴装备）、**天赋**（4 槽天赋板已加点节点 + 核心天赋）、**技能**（激发 / 光环技能效果行）、**神格**（24 格棋盘已放置石板的生效词条含复制结算 + 传奇石板自带效果；状态在 `BuildState.DivinitySlates`，由 `DivinitySlatesViewModel` 共享）、**契灵**（战斗契灵基础 / 强化 / 升华 / 外环 / 未被命运替换的契约盘节点；状态在 `BuildState.PactSpiritLoadout`）、**宿命**（契灵契约盘已安装并生效的命运）、**异度棱镜**（已安装异度棱镜 / 逆像的基础效果与校准词缀；状态在 `BuildState.Prisms`）。「追随者」仍为占位面板，不列出。
- **英雄特性**（`BuildAffixListBuilder.BuildTraitGroup`，排在追忆之前）：把当前生效的特性（`HeroTraitSelection.ActiveTraits` = 基础特性 + 已点亮 / 已选中的特性）逐个做成一条词条——`SourceBadge = "特性"`、`ItemTitle = "英雄特性 · {英雄名}"`、副标题「树状特性 / 四选一特性 · 基础特性 + 已点亮 N 个 · 生效 M 个」、`AccentHex = #F6D58E`；每条词条 `SlotLabel` = 「基础」或「45 级 / 60 级 / 75 级」，`TierBadge = "Lv.{特性等级}"`（等级由 `BuildState.TraitRankFor(trait)` 计算：基础 1 级 + 对应追忆加成，不超过最高档），`Name = 特性名`，`Text = Trait.LinesAt(rank)` 按行拼接。未选择英雄（`HeroTraits == null`）或没有生效特性时不生成该分组；特性文本行 `IncludeInCalculation = false`，不落入通用词缀解析，由专属计算（怒火 / 众神之伟智 / 药香师）单独处理。
- **技能组文本按实际等级取**：`BuildSkillGroups` 以不含技能组的词缀列表为 basis，经 `SkillLevelResolver` 解析技能等级来源后按实际等级生成激发 / 光环技能效果行（过滤 `：` 标题、失去效果说明与脏消耗行），随后插回天赋之后、神格之前的原位置。
- `CalculatorViewModel` 订阅各页数据源变化后置脏，**仅当选中「计算」页时**才重建并计算（后台纯快照 `CalculatorComputation.Compute`，结果回 UI 线程一次性应用）；重建后保留页签与物品的展开 / 折叠状态（按 `TabLabel` 与 `(TabLabel, ItemTitle)` 记忆），所有节点默认展开。
- 界面（`CalculatorView`）：左侧两层嵌套的自定义 `Expander`（`AffixTabExpanderStyle` / `AffixItemExpanderStyle`，箭头折叠朝右、展开转向下）——第一级显示「页签 + 页签名 + 该页签统计」，第二级显示稀有度色条 + 物品名 + 副标题 + 词缀数，第三级为词条行（来源徽标 / 档位徽标 / 说明）；右侧为技能选择（实际等级；狂人1 时含爆裂）、计算模式与指标分组，任意指标可点开明细弹窗（四卡 + 逐元素表 + 词缀来源贡献）；各计算机制口径见第 14 ~ 19 节与 README。
- 后续页签接入物品模型时，在 `BuildAffixListBuilder` 为每个物品追加一个 `BuildAffixGroup`（`SourceTab` 填对应页签名）即可，一级页签分组与 UI 自动展开；`CalculatorViewModel.OnStateChanged` 同步订阅新增的 `BuildState` 变化通知。
- **药香师特性面板**（见 7.12）：「计算」页右栏在选中 `Licorice_Note` 时显示「药香师 · 甘草前调特性计算」卡片，提供四类药材互斥下拉框、其他灵药技能效果 / 最大魔力提高 / 存在召唤物 / 临时生命魔力 % / 最大护盾输入、生效前置状态、灵药技能效果加成来源、「已计入计算」摘要与逐特性 / 逐药材数值明细；由 `SageTraitPanelViewModel` 订阅 `BuildState.SageTraits` 与 `BuildState` 变化实时刷新。

### 8.5 词缀库页（全部已记录词缀 + 搜索）

- 顶栏右侧「词缀库」页签（位于「计算」左侧）**只读展示** `AffixCatalogBuilder.Build()` 汇总的全部词缀（**6 个真实来源共 5646 条**），**不参与计算**；**不收录无来源的通用占位词条**（`AffixSeedData` 13 条示例词条仅保留作单元测试夹具，不再进入词缀库页）：
  - 追忆词缀库（`MemoryDatabase.Default.Affixes`，234 条）：按追忆 本源 → 守己 → 奋进、词条位 基础 → 固有 → 随机排列；
  - 天赋词缀库（`TalentAffixLibrary.Default` = `TalentDatabase.Default.Affixes`，1014 条，见 7.7）：按天赋板顺序 → 板内天赋树节点（按列、行）→ 核心天赋排列；
  - 装备词缀库（`EquipmentAffixDatabase.Default`，2534 条，见第 12 节）：按 38 种装备类型顺序 → 前缀 → 后缀 → 基础词缀 → 侵蚀基底；`Category` = 「装备 · 装备类型」，类型标签 = 初阶 / 进阶 / 至臻前缀或后缀 / 基础词缀 / 侵蚀基底；
  - 高塔序列词缀库（`TowerSequenceAffixDatabase.Default`，111 条）：按序列顺序（中阶 → 高阶）→ 序列内页面顺序；展开面板标题为「序列信息」（序列 / 芯片 / 适用武器）；
  - 传奇装备库（`LegendaryEquipmentDatabase.Default`，1670 条 = 固定词缀 1437 + 占位文本候选词缀 233）：先按固定词缀顺序（38 种装备类型顺序 → 传奇装备卡片顺序 → 词缀顺序），再按装备顺序追加各装备占位文本行的候选词缀（同装备内按候选池首次出现顺序去重）；`Category` = 「装备类型 · 传奇装备名」，两档 `T0 侵蚀 / T1 普通`（T0 最好）；候选词缀标签额外带 `随机词缀` 与该候选所属占位文本（如 `[传奇装备, 项链, 五芒星盘, 随机词缀, <随机一条攻击或法术物理点伤>]`）；多行共享同一占位文本的装备（幻造奇美拉 / 泛泛倾心 / 伪神之蜕等）只列一次候选；
  - 追忆复苏词缀库（`MemoryRevivalDatabase.Default`，83 条，见 8.7）：按 tlidb 页面顺序追加在最后，**只作用于英雄追忆**，且**三个英雄追忆中仅一件可以装上带复苏词缀的英雄追忆、最多只生效一条**（`MemoryRevivalRules` / `MemoryLoadout.SetRevivalAffix`）；其中带「英雄特性限定」的词条**仅限对应英雄及基础特性生效并使用**。
- 每条词缀的展示字段（`AffixCatalogEntry`）：来源类别（如「本源的追忆 · 固有词条」「装备 · 法杖」「巨力之神 · 小型天赋」「特殊随机词缀 · 药香师·赛琪|甘草前调」「传奇装备 · 匕首 · 乱影」）、词缀名（额外词条带「额外」标记）、效果（追忆词缀取最好档文本 `TextAt(0)`；天赋词缀取完整效果文本，多行用 `\n`；装备 / 高塔序列 / 传奇装备取最好档或原始文本；追忆复苏词缀取去掉 `[名称]` 后的完整原文）、档位（追忆「40 档（1 最好）」、天赋「上限 3 点 / 上限 1 点」「12 点核心 / 24 点核心」、装备「N 档（T0+ 最好）」或「单档」、高塔序列「序列」、传奇装备「2 档（T0 侵蚀最好）」、追忆复苏 `T0 ~ T3`）；悬停提示 ID / 词缀库 / 类型 / 标签 / 档位。
- **档位数值展开**：每条 `AffixCatalogEntry.Tiers`（`AffixCatalogTier(Label, Text)`，由好到差）—— 追忆词缀：基础 3 档 `至臻 / 卓越 / 稀有`（如 `+110 力量`）、固有 `T1~T3`（单档为 `T1`）、随机 `T0~T3`；天赋词缀：该天赋点去掉整行备注「（神格生效上限：1）」后的 `EffectLines`（单条标「效果」、多条标「词条 1 / 词条 2 …」）；装备词缀：该词缀全部 T 阶（`T0+`、`T0`~`T7` 或基础 / 侵蚀基底的 `T0`~`T2`）；高塔序列：「序列信息」面板；传奇装备：`T0 侵蚀 / T1 普通`；追忆复苏词缀：`EffectLines` 逐行 + 末尾一条「生效规则」（`MemoryRevivalRules.RuleNoteFor`：通用为「仅作用于英雄追忆，最多只生效一条」，英雄限定词条追加「仅限{英雄|基础特性}生效并使用」，标签含「仅限对应英雄及基础特性生效并使用」）。界面每行包装为 `AffixLibraryRowViewModel`（`Rows`、`IsExpanded`、`ToggleCommand`、`Tiers`、`PanelTitle`），点击整行（无边框 `Button`，悬停高亮，左侧 `▸` 箭头展开时转为 `▾`）在行下方展开 `#131722` 面板，逐档显示标签胶囊 + 文本；面板标题（`AffixCatalogEntry.TierPanelTitle`）默认「档位数值（由好到差）」、天赋词缀与追忆复苏词缀为「效果词条」（`AffixCatalogBuilder.TalentTierPanelTitle`）、高塔序列为「序列信息」；搜索条件变化时行重新生成（展开状态重置）。
- 搜索：`AffixCatalogBuilder.Filter(entries, query)`，不区分大小写；空格分隔多个关键词时要求**全部命中**；命中范围 = 名称 / ID / 词缀库 / 来源 / 类型 / 效果 / 档位 / 标签；关键词为空（或全空白）返回全部。可按词缀库名（如「传奇装备」「高塔序列」「天赋词缀」「追忆复苏」）、类型名（如「核心天赋」）、天赋板名、核心天赋名或效果文本命中；追忆复苏词缀可按「追忆复苏」「英雄追忆」「最多只生效一条」「仅限对应英雄及基础特性生效并使用」「药香师·赛琪」或 modifier-id 命中。
- 后续词缀导入追忆词缀库 `MemoryAffixLibrary` 或新增真实来源词缀库时在 `AffixCatalogBuilder` 追加来源即可，UI 不改（天赋 / 装备 / 高塔序列 / 传奇装备 / 追忆复苏均按此追加，追忆复苏为第 6 个来源）；**明确禁止把无来源的 `AffixSeedData` 示例词条作为词缀库来源**。
- 界面：`AffixLibraryViewModel`（`Query` 变化即过滤，`Entries` / `SummaryText`（`共 N 条词缀（追忆 234 · 天赋 1014 · 装备 2534 · 高塔序列 111 · 传奇装备 1670 · 追忆复苏 83）`；有关键词时显示 `共 N 条 · 匹配 M 条`）/ `IsEmpty` / `EmptyHint`）+ `AffixLibraryView`（页头 + 统计 + 搜索框 + 词缀表，列：来源 / 词缀 / 效果 / 档位）；页头注明追忆复苏词条只作用于英雄追忆、三个英雄追忆中仅一件可装配且最多只生效一条，英雄限定词条仅限对应英雄及基础特性生效并使用。

### 8.6 代码位置

| 文件 | 职责 |
| --- | --- |
| `Memories/MemoryEnums.cs` | `MemoryKind` / `MemoryRarity`（仅 Rare / Excellent / Pinnacle）/ `MemoryAffixSlot`、`MemoryRules`（数量、上限、特性加成、等级→档位映射）、显示名与颜色、`MemoryRarities.MaxLevel`（稀有 30 / 卓越 40 / 至臻 50） |
| `Memories/MemoryAffixDefinition.cs`、`MemoryAffixTier.cs` | 追忆词缀定义（档位、`Eligible` 标签过滤、`TextAt` / `ValueAt` / `ValueForLevel`、roll：`RollValues` / `RatioForValue` / `TextForValue`） |
| `Memories/MemoryDefinition.cs`、`MemoryDatabase.cs` | 一件追忆（图标 + 三个词缀池）；内嵌 `Data/memories.json` 加载 |
| `Memories/MemoryState.cs`、`MemoryLoadout.cs`、`MemoryDefaults.cs` | 单件追忆的稀有度 / 只读等级（`Level => Rarity.MaxLevel()`，不可修改）/ 已选词条 / roll（`SetAffixRoll`）/ 两个独立可选栏（`RevivalAffix`、`HasBaseAttributeBonus20`，不占原本词条；`BaseAttributeBonusScale` ×1.2 直接计入基底词条数值与展示）；三槽位集合与「仅一件可装配复苏词缀」（`RevivedMemory` / `CanSetRevivalAffix` / `SetRevivalAffix`）、基础特性槽位解锁条件（`BaseTraitSlotRevivalSource` / `HasBaseTraitSlotRevivalAffix` / `SyncBaseTraitMemory`）；默认装配（至臻 50 级） |
| `Memories/MemoryAffixRef.cs`、`MemoryCalculator.cs` | 已选词缀（档位 + 品质比例）与汇总 |
| `Memories/MemoryRevivalAffixDefinition.cs`、`MemoryRevivalDatabase.cs` | 追忆复苏词缀定义与数据库（`MemoryRevivalRules`：只作用于英雄追忆、最多生效 1 条、角色最多安装 1 枚已复苏英雄追忆；`HeroLimitation` / `IsHeroSpecific` / `RuleNoteFor` / `IsUsableBy`：英雄限定词条仅限对应英雄及基础特性生效并使用） |
| `Items/BuildAffixList.cs` | 计算页词缀总览收集器 `BuildAffixListBuilder` |
| `Items/AffixCatalog.cs` | 词缀库页词缀总览 `AffixCatalogBuilder`（`Build` / `Filter`；六个真实来源：追忆 + 天赋 + 装备 + 高塔序列 + 传奇装备 + 追忆复苏，不含无来源通用示例词条） |
| `Talents/TalentAffixDefinition.cs`、`TalentAffixLibrary.cs` | 天赋词缀库：`TalentAffixKind` / `TalentAffixKinds`、`TalentAffixDefinition`（一个天赋点一条词缀）、`TalentAffixLibrary`（`Default` / `FromBoards` / `Find` / `ByBoard` / `ByKind`） |
| `App/ViewModels/AffixLibraryViewModel.cs`、`AffixLibraryRowViewModel.cs`、`App/Views/AffixLibraryView.xaml` | 词缀库页（搜索过滤 + 只读列表 + 点击行展开各档位数值） |
| `App/ViewModels/MemorySlotViewModel.cs`、`MemoryViewModels.cs` | 槽位卡、追忆编辑弹窗 VM、词缀选择器、roll 下拉选项 |
| `App/ViewModels/HeroPickViewModels.cs` | 选择英雄特性弹窗的行分组 `HeroPickRowViewModel` 与角色简称 / 特性官方顺序表 `HeroPickCatalog` |

### 8.7 追忆复苏词缀库（Memory_Revival，只展示不参与计算）

> 数据来源：[tlidb.com/cn/Memory_Revival](https://tlidb.com/cn/Memory_Revival)（追忆复苏 Affix /83 + 追忆复苏 + 追忆复苏 - 帮助手册）。刷新：`python tools/fetch_tlidb_memory_revival.py`（缓存 `tools/.cache/equip/memory_revival.html`）→ 产出 `Core/Data/memory_revival.json`（内嵌资源）。**规则调整必须同步本节与脚本 `NOTE`。**

- **作用范围与上限（必须遵守）**：83 条追忆复苏词条**只会作用于英雄追忆，最多只生效一条**（`MemoryRevivalRules.TargetScope` / `MaxActiveAffixes = 1`；与帮助手册「角色最多安装一枚已复苏的英雄追忆」一致）；**三个英雄追忆（本源 / 守己 / 奋进）中仅一件可以装上带复苏词缀的英雄追忆**（`MemoryLoadout.RevivedMemory` / `CanSetRevivalAffix` / `SetRevivalAffix`，装配时自动清空其他槽位的复苏词缀；角色页编辑弹窗「复苏」栏在其他槽位已装时禁用）；其中 **37 条带「英雄特性限定：{英雄}|{基础特性}」的词条，仅限对应英雄及基础特性生效并使用**（`MemoryRevivalRules.IsUsableBy` / `RuleNoteFor`，其余 46 条无英雄限定）；名称比较忽略空白与间隔号（词缀写作 `狂人·雷恩`、英雄数据写作 `狂人 雷恩`），基础特性按 `Hero.TraitName` 比较（如「最终之人」）；切换英雄（`CharacterViewModel.LoadHero`）与导入配置（`BuildDataTransfer.Import`）时由 `MemoryLoadout.RemoveUnusableRevivalAffixes` 移除不适用于当前英雄的已选复苏词缀（导入时写入警告）；`HeroTraitSnapshot.SelectedRevivalAffixId` 仅输出对当前英雄可用的复苏词缀；37 条限定覆盖全部 28 个英雄形态（每个形态 1~3 条专属词缀）；同一英雄/基础特性下除这 2 条药香师专属词条外，其余 35 条不可用。已全部加入词缀库页（第 7 个来源「追忆复苏」，见 8.5），每条的标签与展开面板均注明对应规则，只读展示、不参与数值计算。
- **角色页独立可选栏（不占用原本词条，见 8.3）**：每件追忆的编辑弹窗新增「复苏」与「基础+」两个独立可选栏 —— 复苏栏从 83 条中按当前英雄/基础特性过滤候选、单条选择（三个英雄追忆中仅一件可装配，最多生效一条）；基础+栏用于稀有 / 至臻追忆有概率获得的 `+20% 基础属性加成`（卓越不可选，切换为卓越时自动清除）。两者均不计入原本 5 个词条位；其中「+20% 基础属性加成」直接按 ×1.2 计入本件追忆基础（基底）词条的数值、展示文本与汇总计算（与 0 号槽复苏减免叠加，见第 44 节），复苏词缀则仅作绑定状态、不直接改变数值汇总。
- **归属规则（必须遵守）**：追忆复苏词条虽然在 tlidb 上属于英雄特性相关内容，但实际绑定**已装备的英雄追忆**，因此**不属于可直接获得的属性**；属性来源判定、可直接获得属性汇总与词缀入库时，不得将其计为英雄特性直接提供的属性。
- **数量与分类**：共 **83 条** = **复苏词缀 36 条**（10 组 T1~T3 三档 + 3 组基础特性槽位 T1/T2 两档）+ **特殊随机词缀 47 条**（37 条带「英雄特性限定」的英雄专属词缀 + 10 条无英雄限定）。每条含 `id`（modifier-id）、`tier`、`type`、`source`、`lines`（逐行原文）。
- **复苏词缀 36 条**（组 → 三档数值）：全属性（`-20/-15/-10%` + `+(98–100)/(72–75)/(47–50)`）、召唤物伤害（每秒失去 `50/30/15` 生命与 `80/50/30` 护盾，生命或护盾 ≥50% 时额外 `+(24–25)/(18–20)/(13–15)%`）、核心攻击技能攻速与满层双倍伤害（+2%/+2%/+1% 攻速，第 4/6/6 次）、折磨收割回复与已损回复、每智慧法术暴击值（上限 `+(205–210)/(148–160)/(96–110)%`）、闪电伤害麻痹层数与麻痹效果、对冰结敌人暴击值、周围每敌人加剧效果（上限 +120%/+90%/+60%）、创伤状态护甲减伤穿透、腐蚀伤害加成转恶化伤害；以及 6 条「基础特性新增基础特性槽位」（本源 / 奋进 / 守己 × 卓越及以下 `-60–-55%`、稀有及以下 `-35–-30%`）。
- **特殊随机词缀 47 条**：10 条无英雄限定（3 条「人造月亮：本源/守己/奋进」基础特性新增特殊追忆槽位、至臻及以下、属性减少 60%、基础特性最高级获额外词缀；「第二意志的乱絮」；4 条「过激进化论」；「反作用力之虹」；「夜幕将至」）+ 37 条英雄专属（按「英雄特性限定：{英雄}|{基础特性}」标注）。**药香师｜赛琪｜甘草前调专属 2 条**：`[万灵药的副作用]`（药香瓶附加未选择的药材效果、已选药材及其效果不再生效、-50% 灵药技能效果）与 `[基础药理学抄本]`（额外 +80% 基础药香瓶附加的药材效果）。
- **基础特性槽位显示条件（适用于所有英雄）**：仅当常规三个英雄追忆（本源 / 守己 / 奋进）中带有「基础特性新增基础特性槽位」复苏词缀（6 条：`500101600` / `500101601` 本源、`500101700` / `500101701` 奋进、`500101800` / `500101801` 守己；不含「人造月亮」的「基础特性新增特殊追忆槽位」）时，才显示 0 号基础特性槽位与「追忆复苏」按钮并新增可放入词条对应英雄追忆的位置，基础特性等级随该追忆的特性等级变化；三个追忆都没有该词缀时**不显示**，基础特性默认 1 级。实现：`MemoryLoadout.BaseTraitSlotRevivalSource` / `HasBaseTraitSlotRevivalAffix` / `CanEnableBaseTraitMemory` / `SyncBaseTraitMemory`；角色页在编辑追忆（`CharacterViewModel.OnMemoryEdited`）、切换槽位与导入配置（`ReloadFromState`）时同步：**装上该词缀即自动启用 0 号槽（直接可点击放入 / 编辑追忆，无需额外点击「追忆复苏」按钮），失去该词缀即自动关闭并清空 0 号槽**；「追忆复苏」按钮作为手动开关保留（显隐仍由词缀决定）；槽位卡可见性由 `MemorySlotViewModel.IsVisible` / `Visibility` 控制：槽位区**固定 4 列**（`UniformGrid Columns="4"`），0 号槽平时以 `Visibility.Hidden` 隐藏但仍预留按钮位置，解锁时其余三个按钮不发生位移或宽度收缩。
- **0 号槽严格对应词缀描述**：`MemoryLoadout.MaxRarityForBaseTraitSlotAffix` / `BaseTraitSlotKindFor` / `ValueScaleForBaseTraitSlotAffix` 解析词缀档位与文本 —— **T1（卓越及以下品质）**仅可选「稀有 / 卓越」（隐藏「至臻」），基础与随机词缀数值 ×`0.4`（-60–-55%）；**T2（稀有及以下品质）**仅可选「稀有」（隐藏「卓越 / 至臻」），数值 ×`0.65`（-35–-30%）；追忆种类按词缀内的「本源 / 守己 / 奋进」切换（槽位卡定义、图标与编辑弹窗同步）。切换或失去词缀时 `SetBaseTraitMemoryEnabled` 自动钳制稀有度、重建对应种类并更新数值倍率；编辑弹窗稀有度选项按 `AllowedRarityHint` 显示上限说明并隐藏超出档位的按钮，同时禁止点选。
- **帮助手册规则**：追忆复苏随主线解锁，在主城【皎洁月弦·辛西娅】处复苏；分新月（初生）、弦月（盈亏、初生）、满月（盈亏、曜升、初生及初生：月相）；盈亏提升基础属性数值、曜升提升固有词缀等阶、初生额外添加一条复苏词缀（定向材料「月相」有概率定向添加）；各模块成功概率互不影响；可再次复苏并从初始状态重新随机，可选择保留复苏前或复苏后结果；有复苏次数上限，消耗随次数增加且达上限后不再增加；选择保留原结果同样消耗材料与次数；**角色最多安装一枚已复苏的英雄追忆**；满月复苏使用定向材料且未获得复苏词缀（月相）时，追忆变为绑定状态。

## 9. 开发约定

- **整合开发分支**：`0.1.0相关改动`（已合并 `origin/main` 与线上 `feature/ethereal-prism`、`feature/nether-kings-divinity`、`feature/ui-art-refresh`）；后续开发统一在此分支进行，不再直接在 `main` / 旧 feature 分支上提交；开始新任务前先 `git fetch` 并确认是否同步 `origin/main`，合并前运行完整构建与测试。
- 不新增 NuGet 包（xUnit 测试包除外）；不引入 MVVM / DI 框架；`TorchlightBuild.Core` 不得引用 WPF。
- 数值计算只写在 `Core`，界面只做绑定与展示；新增计算必须配单元测试。
- 修改词条规则、公式、系数、种子数据 → 同步更新 `AGENTS.md` 与本文件提到的测试；`dotnet test` 通过后再提交。
- 不得把示例 / 占位数值表述为游戏真实数值；不确定的数据要明确标注“占位 / 待校准”。
- **新功能验证与计划默认基线模板**：使用 `计算模板/全T2月1.json`（导入方式与纪律见 **1.1 节**），先跑改动前基线再对比改动后结果。
- **界面字体颜色（硬性规则）**：界面基底为黑色，任何文字都必须使用白色 / 浅色字体（`Brush.TextPrimary` = `#ECEFF6` 或 `#FFFFFF`），**禁止默认黑色字体**。尤其是「词缀选择的 roll 值」—— 下拉框选中值（`RollComboBoxStyle` 模板里的 `TextBlock`）与下拉项（`ComboBox.ItemTemplate` 里的 `TextBlock`）都必须显式写 `Foreground="#FFFFFF"`（不要依赖继承，`ContentPresenter` / 自定义 `DataTemplate` 内的 `TextBlock` 不写 `Foreground` 会落到默认黑字，在黑色基底上看不见）。新增任何控件模板 / 下拉框 / 列表项时同样遵守。
- **中文输入法（硬性规则）**：需要中文输入的搜索框 / 文本框**禁止用 `Text="{Binding ..., UpdateSourceTrigger=PropertyChanged}"` 双向绑定做实时过滤**（WPF + 微软拼音在输入法组合期间会被绑定回写打断，表现无法输入中文或丢字）。统一做法：`TextBox` 不绑 `Text`，在 code-behind 的 `TextChanged` 里把文本推给 ViewModel（如 `CharacterView.HeroQueryBox` → `HeroQuery`），输入法组合交给 `TextBox` 原生处理，只在字符提交后触发过滤。

## 10. 技能库（主动 / 辅助 / 被动）

> 数据来源：[tlidb.com/cn/Active_Skill](https://tlidb.com/cn/Active_Skill)、[Support_Skill](https://tlidb.com/cn/Support_Skill)、[Passive_Skill](https://tlidb.com/cn/Passive_Skill)、[Magnificent_Support_Skill](https://tlidb.com/cn/Magnificent_Support_Skill)、[Noble_Support_Skill](https://tlidb.com/cn/Noble_Support_Skill) 的列表页与全部技能详情页；辅助兼容规则补充自 [TLI Companion](https://tlicompanion.com/data) 实测的 `skill-stones` / `supports` 表（底层为 tli-dps-calc 数据）。
> 抓取脚本：`tools/fetch_tlidb_skills.py`（带缓存 `tools/.cache/skills/`，支持 `--offline`）→ `skills.json`；`tools/fetch_tli_skill_compat.py` 写入 `gameTags` / `supportNeeds` / `supportExcludes` / `boundSkillId`（缓存 `tools/.cache/tli_skill_compat/`，支持 `--offline`）；`tools/fetch_tlidb_skill_icons.py` 下载 695 张图标。刷新顺序：tlidb 技能 → TLI 兼容 → 图标 → `dotnet test`。
> 规则调整必须同步本节、Core 代码注释与 `SkillDatabaseTests` / `SkillSupportRulesTests` / `SkillLoadoutTests`。

### 10.1 三个技能库与数量

| 技能库 | `SkillKind` | 类型标签 | 数量 | 收录等级 | tlidb 列表页 |
| --- | --- | --- | --- | --- | --- |
| 主动技能库 `SkillDatabase.ActiveSkills` | `Active` | `主动` | 214 | 1 ~ 21 | Active_Skill |
| 辅助技能库 `SkillDatabase.SupportSkills` | `Support` | `辅助` | 468 = 普通 155 + 华贵 148 + 崇高 165 | 1 ~ 40 | Support_Skill + Magnificent_Support_Skill + Noble_Support_Skill |
| 被动技能库 `SkillDatabase.PassiveSkills` | `Passive` | `被动` | 55 | 1 ~ 40 | Passive_Skill |

- `SkillDatabase.AllSkills` = 主动 → 辅助 → 被动（各自保持 tlidb 列表页顺序；华贵 / 崇高附加在普通辅助之后），共 **737 个**；`id`（tlidb slug，如 `Leap_Attack` / `Multiple_Projectiles` / `Fearless` / `Focused_Shot_Aspire_Magnificent`）全局唯一。
- **等级范围**：主动技能收录 **1 ~ 21 级**（`SkillRules.ActiveMaxLevel = 21`；页面 22 ~ 40 级不收录）；辅助 / 被动收录 **1 ~ 40 级**（`SupportMaxLevel = 40`、`PassiveMaxLevel = 40`）。
- **固定描述技能**：页面没有可用等级成长表的技能不提供逐级数值，`levels` 为空数组（`HasLevels == false`）——主动 11 个（`Defensive_Buffer`、`Charging_Warcry`、`Summon_Grim_Phantom`、`Thundercloud_Surge`、`Gold_Rush`、`Withering_Payback`、`Vendetta`、`Endless_Vendetta`、`Stasis_Vault`、`Supreme_Descent`、`Selves_of_All_Realms`）、普通辅助 3 个（`Cost_Conversion`、`Resilient`、`Thrive_in_Adversity`）、华贵 / 崇高专属辅助 313 个（页面「成长 /3」为 Tier / name 档位表，不映射 1 ~ 40 级）、被动 0 个；说明保存在 `simpleText` / `detailsText`。
- `SupportType`：`Normal` 155 / `Magnificent` 148 / `Noble` 165；专属辅助均无等级成长。

### 10.2 标签与辅助兼容规则（必须遵守）

- 每个技能的 `Tags` = **页面列表页的原生标签**（保持页面顺序、去重）+ **类型标签**（主动 / 辅助 / 被动；`SkillRules.ActiveTag` / `SupportTag` / `PassiveTag`）；每个技能必须恰好带一次自己的类型标签。全部技能合并后仍是 46 种页面标签。
- 查询：`HasTag` / `FindByTag`（主动 → 辅助 → 被动顺序；`FindByTag("主动")` = 214、`FindByTag("辅助")` = 468、`FindByTag("被动")` = 55、`FindByTag("法术")` = 147、`FindByTag("召唤")` = 31、`FindByTag("投射物")` = 63、`FindByTag("光环")` = 48）。
- **兼容字段（TLI 实测）**：`GameTags` 是主动 / 被动技能的游戏数值标签；`SupportNeeds` 是辅助可连接的需求标签组（OR 组、组内全部标签 AND）；`SupportExcludes` 是排除组（任一组全部命中即不可辅助）。
- **可辅助判定（`SkillSupportRules.CanSupport`）**：目标必须为主动 / 被动、辅助必须为 `Support`；先判断 `BoundSkillId`（非空时只允许该唯一目标技能）；否则若 `SupportNeeds` 与目标 `GameTags` 均有数据，要求至少命中一个 needs 组且不命中任何 excludes 组；数据缺失时回退为「辅助页面原生标签（去掉类型标签）全部出现在目标 Tags 中」。
- **华贵 / 崇高专属辅助**：`supportType` 记录来源；名称前缀（「：」前）能对应唯一主动 / 被动技能时写入 `boundSkillId`（当前 305 个），例如 `Focused_Shot_Aspire_Magnificent` → `Focused_Shot`、`Summon_Thunder_Magus_Lightning_Ward_Magnificent` → 被动 `Summon_Thunder_Magus`；另 8 个「智械 / 模组化」专属辅助没有单个技能前缀，继续使用 TLI needs 规则。
- **未强制规则**：华贵 / 崇高的第 3 / 第 5 固定辅助栏位限制（TLI `permittedSlots`）与 `addsTags` / `removesTags` 暂未参与装配；技能页当前所有辅助槽仍按能量列显示。

### 10.3 数据结构（`Core/Skills/`）

- `Skill`（`Skill.cs`）：`Id`、`Name`、`Kind`、`KindTag`、`MaxLevel`、`Tags`、`IconUrl`、`SimpleText`、`DetailsText`、`Stats`、`PrimaryAttributes`、`Levels`、`HasLevels`、`WeaponRestriction`、`MinionSkills`；新增 `SupportType`、`IsMagnificentSupport` / `IsNobleSupport` / `IsSpecialSupport`、`GameTags`、`SupportNeeds`、`SupportExcludes`、`BoundSkillId` / `HasBoundSkill`。
- `Stats` / `Levels` 结构不变；`Levels` 对专属辅助为空；`TextAt(level)` 对固定描述技能回退到 `DetailsText` / `SimpleText`。
- `SkillSupportRules`：集中实现 `CanSupport(target, support)`（needs OR-of-AND、excludes、boundSkillId、标签回退）。
- `SkillLoadout`：主动 5 行 + 被动 4 行、每行 1 主技能 + 5 辅助槽；`SetSupport` 除类型 / 同组去重外，在主技能存在且不兼容时抛 `ArgumentException`；`SetSkill` 切换非空主技能时保留兼容辅助、清理不兼容辅助；`SetSkill(null)` 清空本行辅助；`SetSupport` 不强制第 3 / 第 5 槽位限制。
- `SkillDatabase`：`Default` / `FromJson` / `Find` / `ByKind` / `FindByTag`；来源新增 `MagnificentSupportSource` / `NobleSupportSource`；加载时写入 `SupportType` / `GameTags` / `SupportNeeds` / `SupportExcludes` / `BoundSkillId`。
- 图标：`Skill.IconFileName` 取 `IconUrl` 末段换 `.png`，`tools/fetch_tlidb_skill_icons.py` 生成 695 张 64px PNG 到 `App/Assets/Skills/`。
- **能量**：主动行辅助槽 `0 / 10 / 15 / 50 / 100`，被动行 `10 / 10 / 15 / 50 / 100`；上限 = 430 + 角色等级。
- **测试**：`SkillDatabaseTests`（214 / 468 / 55、普通/华贵/崇高计数、737 总数、固定描述 316 个辅助、标签计数、来源）、`SkillSupportRulesTests`（需求/排除组、专属绑定、loadout 拒绝与切换清理）、`SkillLoadoutTests`（类型、同组去重、能量、兼容切换）、`SkillSearchTests` 等；合计 **894 项**。

## 11. 装备物品库（基础装备与基础词条）

> 数据来源：[tlidb.com/cn/Craft](https://tlidb.com/cn/Craft) 的「词缀」页签主表（列 = 词缀效果 / 来源 / 类型）。
> 刷新：`python tools/fetch_tlidb_equipments.py`（带缓存 `tools/.cache/Craft.html`，支持 `--offline`）→ 产出 `Core/Data/equipments.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.equipments.json`，约 223 KB）。
> 规则调整必须同步本节、Core 注释与 `EquipmentDatabaseTests`。

### 11.1 收录范围

- 本次只构建 **38 种装备类型** 的基础装备（11 个分类，顺序固定）：
  - 单手（10）：爪 / 匕首 / 单手剑 / 单手锤 / 单手斧 / 法杖 / 灵杖 / 魔杖 / 手杖 / 手枪；
  - 双手（9）：双手剑 / 双手锤 / 双手斧 / 锡杖 / 武杖 / 弓 / 弩 / 火枪 / 火炮；
  - 头部（3）：力量头部 / 敏捷头部 / 智慧头部；胸甲（3）：力量胸甲 / 敏捷胸甲 / 智慧胸甲；
  - 手套（3）：力量手套 / 敏捷手套 / 智慧手套；鞋子（3）：力量鞋子 / 敏捷鞋子 / 智慧鞋子；
  - 盾牌（3）：力量盾牌 / 敏捷盾牌 / 智慧盾牌；
  - 项链 / 戒指 / 灵戒 / 腰带（各 1）。
- 只读取 Craft 页主表中 **类型 = 基础词缀** 的行（「读取物品的基础词条，形成基础装备」）：每个装备类型形成一件「基础装备」= 装备类型 + 该类型全部基础词条（保持页面顺序）。
- **不收录**：侵蚀基底、初阶 / 进阶 / 至臻前后缀、传奇装备词缀（如「飞鸟」「混乱终焉」等）、序列词缀，以及追忆 / 神格 / 魂烛 / 追随者等其他表；通用词条库（`AffixSeedData`，占位示例）与追忆词缀库（`memories.json`）保持原样。

### 11.2 数据结构（`Core/Equipment/`）

| 文件 | 职责 |
| --- | --- |
| `EquipmentCategory.cs` | `EquipmentCategory` 11 个分类枚举 + `EquipmentCategories`（`All` / `DisplayName` / `TryParse`） |
| `EquipmentAffixRange.cs` | 基础词条的一个数值项：`Min` / `Max` / `Percent`、`HasRange`、`ValueAt(ratio)`、`FormatNumber` |
| `EquipmentBaseAffix.cs` | 一条基础词条：`Id`（`equipment.{装备id}.base.{modifierId}`）、`ModifierId`（tlidb `data-modifier-id`）、`Tier`（0 / 1 / 2，`TierLabel` = T0 / T1 / T2）、`Text` / `Lines`、`Ranges`、`HasNumeric` / `HasRange` |
| `EquipmentDefinition.cs` | 一件基础装备：`Id`（英文名小写连字符，如 `claw` / `str-helmet`）、`Name`、`EnglishName`、`Category`、`BaseAffixes`、`FindBaseAffix(modifierId)` |
| `EquipmentDatabase.cs` | 读取内嵌 `Data/equipments.json`：`Default` / `FromJson` / `LoadEmbedded`、`Equipments` / `Categories` / `AllBaseAffixes`、`Find` / `FindByName` / `ByCategory` / `FindBaseAffix` / `FindBaseAffixByModifierId` |
| `EquipmentLoadout.cs` | 装备页三栏数据：`EquipmentInstance`（`InstanceId` + `Definition`、备注名 `RemarkName` / `HasRemarkName` / `SetRemarkName`、`DefaultDisplayName` 原名、`DisplayName` 优先备注名）与 `EquipmentLoadout`（`SlotCount = 10`、`SlotNames`、`CategoriesForSlot` / `IsCategoryAllowed` 部位兼容、`Library` 装备库、`Add` / `Remove` / `ClearLibrary`、`GetEquipped` / `EquippedCount` / `CandidatesForSlot`、`Equip`（同槽原装备退回装备库）/ `EquipAuto`（优先空槽再替换）/ `Unequip`） |

- 共 **38 件基础装备、785 条基础词条**（与 tlidb Craft 页主表各类型的「基础词缀」行数一致）：爪 20 / 匕首 20 / 单手剑 20 / 单手锤 20 / 单手斧 20 / 法杖 19 / 灵杖 18 / 魔杖 18 / 手杖 19 / 手枪 19 / 双手剑 23 / 双手锤 24 / 双手斧 23 / 锡杖 21 / 武杖 23 / 弓 23 / 弩 22 / 火枪 22 / 火炮 23 / 力量头部 22 / 敏捷头部 24 / 智慧头部 21 / 力量胸甲 20 / 敏捷胸甲 22 / 智慧胸甲 20 / 力量手套 18 / 敏捷手套 21 / 智慧手套 18 / 力量鞋子 18 / 敏捷鞋子 21 / 智慧鞋子 18 / 力量盾牌 17 / 敏捷盾牌 17 / 智慧盾牌 17 / 项链 25 / 戒指 28 / 灵戒 24 / 腰带 17。
- 英文名与装备 id 取自 tlidb 英文站 Craft 页（按 modifier-id 集合与中文页一一对应）：爪 = Claw、法杖 = Wand、灵杖 = Rod、魔杖 = Scepter、手杖 = Cane、锡杖 = Tin Staff、武杖 = Cudgel、火炮 = Fire Cannon、力量头部 = STR Helmet、灵戒 = Spirit Ring 等。
- **档位**：tlidb 原始档位 `tier0 / tier1 / tier2` → `Tier` 0 / 1 / 2（`TierLabel` = T0 / T1 / T2；全库分布 tier0 188 · tier1 193 · tier2 404）。基础词条每条只出现一次，不是同一词条的多个档位区间（与 `AffixDefinition` 的 5 个 t 阶不同）。
- **文本**：`Text` 为纯文本（去标签、保留 `<e>` 链接文字、`<br/>` → `\n`、`&ndash;` 统一为 ASCII `-`），`Lines` 为按行拆分结果；全库 56 条多行词条（如双手剑「暴击幸运\n(-50--40)% 暴击值」）。
- **数值项**：每个 `<span class="text-mod">` 解析为一个 `EquipmentAffixRange`：`+(20-24)%` → `Min` 20 / `Max` 24 / `Percent` true；`+(54-74)` → `Min` 54 / `Max` 74 / `Percent` false；`(-50--40)%` → 负区间；固定值（`+1`、`10`、`+100%`）`Min = Max`、`HasRange` false；`Percent` = 该 text-mod 之后紧跟 `%`。全库 923 个数值项（其中 457 个百分比、726 个波动区间）；29 条纯文本词条（如「免疫冰结」）`Ranges` 为空。
- **接入现状**：基础装备（38 件 / 785 条基础词条）已用于装备页「新增打造装备」的基底选择并进入装备实例与计算页「装备」来源词缀列表（文本解析链路参与计算）；基础词缀已进入「词缀库」页（装备词缀 2534 条，见 8.5）。**尚未完成**：基础词条尚未映射到 `StatKeys` / `AffixKind` / `AffixValueType`（未折算为 `AffixLibrary` 可聚合词条）；侵蚀基底与装备赋能尚未在装备页完整接入 / 折算待后续。

## 12. 装备词缀库（打造词缀库：前缀 / 后缀全 T 阶 + 基础词缀 + 侵蚀基底）

> 数据来源：[tlidb.com/cn/STR_Shield#力量盾牌打造](https://tlidb.com/cn/STR_Shield#力量盾牌打造) 这类 **装备类型详情页「打造」页签**（38 个装备类型页，清单与 `fetch_tlidb_equipments.CATEGORIES` 共用；页面 slug = 英文名把空格换成下划线，如 `STR_Shield`）。
> 刷新：`python tools/fetch_tlidb_equipment_affixes.py`（缓存 `tools/.cache/equip/<slug>.html`，支持 `--offline`）→ 产出 `Core/Data/equipment_affixes.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.equipment_affixes.json`，约 3.8 MB）。
> 规则调整必须同步本节、Core 注释与 `EquipmentAffixDatabaseTests`。

### 12.1 数据来源与收录范围

- 每个装备类型详情页的「打造」页签包含四类词缀：
  - **前缀 / 后缀**（两张表，列 = T / Modifier / Lv / Wt / Library）：每条词缀是一个 **T 阶阶梯**（T0+ → T0 → T1 … T7；页面默认只显示 T1，勾选 **Show All** 才显示全部 T 阶——HTML 中全部行都在，脚本直接读取全部 `data-tier` 行）；`Library` 列 = **词缀库**：初阶词缀 / 进阶词缀 / 至臻词缀。
  - **基础词缀**（卡片）：单档基础词缀（档位取 tier class：T0 / T1 / T2），没有词缀库与 Lv / Wt；与第 11 节 `equipments.json` 的 `baseAffixes` 完全一致（同 id / modifierId / tier / text / ranges）。
  - **侵蚀基底**（卡片）：单档侵蚀基底词缀（T0），没有词缀库与 Lv / Wt。
- 38 个装备类型 × 四类词缀 = **2534 条词缀、10868 个 T 阶**：
  - 前缀 713 条（5049 阶）· 后缀 684 条（4682 阶）· 基础词缀 785 条（785 阶）· 侵蚀基底 352 条（352 阶）；
  - 按词缀库：初阶词缀 520 条（4351 阶）· 进阶词缀 455 条（3336 阶）· 至臻词缀 422 条（2044 阶）；
  - T 阶分布（前缀 / 后缀）：T0+ 1396 · T0 1396 · T1 1389 · T2 1286 · T3 1044 · T4 868 · T5 804 · T6 803 · T7 745；词缀族档位数分布：9 档 744 · 8 档 59 · 6 档 65 · 5 档 177 · 4 档 241 · 3 档 103 · 2 档 7 · 1 档 1。
- **不收录**：传奇装备 / 已侵蚀传奇装备页签、装备赋能（能量核心）表；基础词缀与侵蚀基底只在各自卡片中收录一次。

### 12.2 词缀族（一个词缀 = 若干 T 阶）的归并规则

tlidb 打造页的两张表把同一词缀的各个 T 阶按顺序逐行列出（T 阶不重复），但 `modifierId` 编号不总是规整（例如 0+ 档的编号前段与 T0~T3 不同、低 T 阶文本会少一行「额外 +X% 伤害」）。脚本按**页面顺序**把相邻行归并成词缀族：

- 下一行 **T 阶未在当前族出现**，且（**文本模板相同** 或 **modifierId 前段相同**（`modifierId[:-2]`，tlidb 编号末 2 位为 T 阶编码：80 = 0+、00 = 0、01~07 = 1~7））→ 并入当前族；
- 否则另起一族（例如同一模板在页面上重复列出两组时，T 阶会重新从 0+ 开始）。
- 校验：族内 T 阶必须严格由好到差、不重复；同一族的 `Library` 必须一致（否则抛错）。

特殊情形（均有测试）：
- `0+` 与 `T0~T3` 的 `modifierId` 前段不同（如匕首 后缀「护盾返还」：0+ = `140081780`，0~3 = `140080904`~`140080907`）→ 按模板相同并入同一族；
- 低 T 阶文本少了「额外 +X% 伤害」一行（如戒指 至臻前缀「坚韧祝福层数上限」：T0+ / T0 带额外伤害、T1 不带）→ 按 `modifierId` 前段相同并入同一族；
- 只有 T0+ / T0 两档、没有 T1 的词缀（如戒指 后缀「对冰封的敌人额外 #% 伤害」）；
- 只有 T0 ~ T7、没有 T0+ 的词缀（力量手套 初阶前缀「最大魔力」`140722900`~`140722907`）；
- tlidb 页面上同模板重复列出的 7 组词缀族（力量 / 敏捷 / 智慧胸甲 初阶后缀「生命返还与护盾返还」、敏捷手套 初阶前缀「最大魔力」、力量 / 敏捷 / 智慧鞋子 进阶后缀「攻击与施法速度 / 召唤物攻击与施法速度」）→ 按页面原样保留为两条，id 用各自首档 modifierId 区分（其中一条没有 T1，所以 Craft 页只列了另一条）。

### 12.3 数据结构（`Core/Equipment/`）

| 文件 | 职责 |
| --- | --- |
| `EquipmentAffixEnums.cs` | `EquipmentAffixCategory`（Prefix / Suffix / Base / CorrosionBase）+ `EquipmentAffixCategories`（`All` / `DisplayName` / `IsCraftable` / `TryParse`）；`EquipmentAffixLibraryKind`（Basic / Advanced / Pinnacle）+ `EquipmentAffixLibraryKinds`（`All` / `DisplayName` / `TryParse`） |
| `EquipmentAffixTier.cs` | 一个 T 阶：`Tier`（`0+`、`0`~`7`；基础词缀 / 侵蚀基底为 `0`~`2`）、`TierLabel`（`T0+` 等）、`ModifierId`、`Text` / `Lines`、`Ranges`（复用 `EquipmentAffixRange`）、`Level`（Lv）、`Weight`（Wt）、`HasNumeric` / `HasRange` |
| `EquipmentAffixDefinition.cs` | 一条词缀（词缀族）：`Id`、`Category`、`Library`（`EquipmentAffixLibraryKind?`，前缀 / 后缀非空、基础词缀 / 侵蚀基底为 `null`）、`Template`、`Tiers`（由好到差）、`BestTier` / `TierAt` / `FindTier` |
| `EquipmentAffixSet.cs` | 一个装备类型的词缀库：`Id` / `Name` / `Category` / `Slug` / `SourceUrl`、`Prefixes` / `Suffixes` / `BaseAffixes` / `CorrosionBaseAffixes` / `AllAffixes`（前缀 → 后缀 → 基础词缀 → 侵蚀基底）、`ByCategory` / `ByLibrary` / `PoolOf(category, library)` |
| `EquipmentAffixDatabase.cs` | 读取内嵌 `Data/equipment_affixes.json`：`Default` / `FromJson` / `LoadEmbedded`、`Equipments` / `AllAffixes` / `Find` / `FindByName` / `FindAffix` / `FindByModifierId` / `ByCategory` / `ByLibrary` |

- **id 约定**：词缀 id = `equipment.{装备id}.{prefix|suffix|base|corrosion}.{首档 modifierId}`（基础词缀与第 11 节 `equipments.json` 的基础词条 id 相同）；`modifierId` 全库唯一（10868 个）。
- **字段**：`template` 把文本里的数值项替换为 `#`（百分比保留 `%`）、`<br/>` 换成 ` / `，取最好档（首行）的文本，如 `# 最大生命`、`#% 攻击与施法速度 / #% 召唤物攻击与施法速度`；`text` 为纯文本（`<br/>` → `\n`、`–` 统一为 ASCII `-`）；`ranges` 与第 11 节同口径（`min` / `max` / `percent`，固定值 min = max）。
- 全库 13367 个数值项（百分比 7945 个、波动区间 11393 个）；纯文本 T 阶 53 条（基础词缀 29 · 侵蚀基底 22 · 前缀 1「拥有战意」· 后缀 1「可以获得纽带」）。
- **Lv / Wt**：前缀 / 后缀每个 T 阶带 tlidb 的 Lv（1 ~ 100，3 条「加剧效果」至臻后缀 T0+ 为 1000）与 Wt（0 ~ 6250；T0+ 恒为 0）；基础词缀 / 侵蚀基底没有该列，`level = weight = 0`。
- **校验**：`FromJson` 校验装备 id / 名称 / 分类、词缀 id / 模板 / 词缀库（前缀 / 后缀必须为已知词缀库；基础词缀 / 侵蚀基底不得带词缀库）、T 阶标签不重复、modifierId / text 非空、数值项 min ≤ max、level / weight 非负；装备 id / 名称、词缀 id、modifierId 重复抛 `ArgumentException`。
- **与第 11 节的关系**：基础词缀与 `EquipmentDatabase` 的 `BaseAffixes` 逐条一致（同 id / modifierId / tier / text / ranges）；装备 id / 名称 / 分类 / 顺序与 `EquipmentDatabase.Equipments` 一致。
- **接入现状**：词缀库 2534 条（前缀 713 / 后缀 684 全 T 阶 + 基础词缀 785 + 侵蚀基底 352）已进入「词缀库」页（装备词缀来源，见 8.5）；装备页打造弹窗支持选择前缀 / 后缀（默认 T1，可按词缀库筛选 / 搜索 / 查看全部 T 阶，选择档位与 roll）并写入装备实例，装备词条进入计算页「装备」来源词缀列表（文本解析链路参与计算）；传奇装备词缀 1670 条（固定 1437 + 占位文本候选 233）单独收录于「词缀库」传奇装备来源并进入计算页（T1 普通 / T0 侵蚀两档）。**尚未完成**：词缀尚未映射到 `StatKeys` / `AffixKind`（未折算为 `AffixLibrary` 可聚合词条）；侵蚀基底与装备赋能尚未接入装备页打造 / 未收录。

## 13. 路线图

> 2026-12-27 与 README 路线图及实际代码同步：已完成项已勾选并清理旧注释，未完成项为当前真实待办。

- [x] 整体 UI / 美术重制（暗蓝 / 青绿 / 暖金主题、矢量 Tab 图标、魔纹背景、金边面板、统一页头、全局滚动条 / ToolTip、占位页重绘）
- [x] 角色页布局与英雄特性数据接入（28 个英雄；四选一 / 树状两套规则与界面；追忆 1 / 2 / 3 与追忆复苏基础特性槽）
- [x] 基础数值与公式：生命 / 护盾 / 护甲 / 抗性 / 闪避 / 减伤 / 等效生命 / 充能 / 返还 + 三类点伤 / 属性 / 暴击 / 速度 / 移动速度；怪物护甲 / 抗性减伤与护甲 / 抗性 / 元素穿透
- [x] 计算页：三级展开词缀列表（8 个来源：角色 / 装备 / 天赋 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜）+ 技能选择（实际等级；狂人1 时含爆裂）/ 技能模式 / 计算模式（直击 / 持续）/ 无关属性开关 + 核心 / 生存 / 击中 / 持续 / 其他指标与四卡明细（持续 21 行已接入，召唤物分组仍为占位）
- [x] 词缀库页签（顶栏右侧，计算左侧）：只读展示 6 个真实来源共 5646 条（追忆 234 + 天赋 1014 + 装备 2534 + 高塔序列 111 + 传奇装备 1670 + 追忆复苏 83），支持关键词搜索与逐词条档位展开；无来源的 13 条通用占位示例词条已从词缀库删除
- [x] 技能库 / 技能页：主动 214 / 辅助 468 / 被动 55；主动 5 组 + 被动 4 组、每组 5 个辅助槽；同组去重、辅助兼容筛选、能量上限 430 + 角色等级；主技能与辅助技能等级可调（默认 Lv.20）
- [x] 技能数值与技能等级接入计算页 / 伤害计算：按实际等级（面板 + 词缀等级，第 17 节）读取技能与辅助文本、点伤 / 倍率；被动激发 / 光环技能效果行进入词缀列表（第 19 节）
- [x] 天赋页：4 槽位真实天赋树（30 块板）、加点 / 减点 / 核心天赋规则、异度棱镜 / 逆像（24 + 1）配置与范围规则；已加点节点 / 核心天赋与棱镜词缀进入计算页词缀列表
- [x] 装备：三栏装备页；627 个具体基底（含固有词条）与 38 类基础装备（785 条基础词条）；打造词缀库 2534 条（前缀 713 / 后缀 684 全 T 阶 + 基础 785 + 侵蚀基底 352）；338 件传奇装备（T1 / T0 + roll）；10 个渴瘾肢体与缝合传奇；高塔序列 111 条；文本解析链路进入计算页
- [x] 神格（24 格棋盘 / 传奇 / 冥王 / 复制结算 / 生效上限）、契灵 / 命运（三槽契约盘 / 未定宿命 / 双生天命）、配置项（祝福 / 神赐 / 怪物 / 伤害幸运与特别幸运 / 麻痹）、BD 导出 / 导入
- [x] 英雄特性计算：已完成「狂人 雷恩 · 怒火」（`Anger`）、「圣枪 卡里诺 · 荣光游侠」（`Ranger_of_Glory`）、「圣枪 卡里诺 · 至暗掠影」（`Lethal_Flash`）、「圣枪 卡里诺 · 战火狂徒」（`Zealot_of_War`）、「狂人 雷恩 · 怒影」（`Seething_Silhouette`）与「神谕者 希雅 · 众神之伟智」（`Wisdom_of_The_Gods`）；选择英雄特性弹窗按 `HeroImplementation.ImplementedHeroIds` 显示「已完成 / 未实现」徽标（第 20 节）
- [x] 新增计算机制：伤害幸运 / 特别幸运 / 暴击幸运、冰结、麻痹（第 16 节）、技能等级额外增伤（第 17 节）、影袭幻影（第 18 节）、光环效果放大光环技能（第 19 节）、投射物霰弹、爆裂（狂人1 时并入选择技能，第 22 节）
- [ ] 其余 19 个英雄特性的数值计算（完成后在 `HeroImplementation.ImplementedHeroIds` 登记，弹窗自动改为「已完成」）
- [ ] 追随者页签从占位面板变为可用界面（选物品、按标签过滤选词条、选 t 阶、掷值）
- [ ] 计算模式「召唤物」分组与占位行（召唤物空分组；持续模式已于 2026-12-30 接入持续伤体系，见第 51 节）
- [ ] 技能页节点解锁阈值（0 / 10 / 15 / 50 / 100）与可用性 / 能量联动（当前按参考截图固定为样式状态）
- [ ] 尚未建模的条件 / 特殊机制：独行者之靴「拥有 20 级精密 XX 光环」不生成效果行、条件型光环效果与暴虐叠层；异度棱镜条件幻影伤害、乱影匕首攻速触发、冥王「放逐：影袭」、冲锋战吼、幽灵蜂范围；召唤物 DPS（技能等级超 20 级因子已备好未消费）、掉落技能自带等级按词缀等价近似；爆裂术变体（多谋）、追忆复苏其余 82 条复苏词缀与守己 / 奋进人造月亮槽、完整怒气时间轴 / 暴气持续时间、爆裂最终伤害未过怪物护甲 / 抗性；格挡幸运 / 额外格挡伤害、几率避免伤害、受伤缓冲、屏障、临时生命、冰结与麻痹之外的异常状态、契灵徽章 / 技能升级
- [ ] 模型迁移：装备 / 天赋 / 神格 / 契灵等词缀统一折算为 `RolledAffix` / `AffixLibrary` 聚合词条（`StatKeys` / `AffixKind`），用 `AffixTotals.Apply` 替换文本解析与 `BuildState` 直接输入；`AffixSeedData` 13 条示例词条已退出词缀库页，仅保留作单元测试夹具
- [ ] 校准：怪物护甲逐级表（当前 1 级 0 → 90 级 27273 线性插值占位）、各技能逐技能公式（含持续 / 召唤物）；逆像映射后的实际数值与淬亮孔位

## 计算页性能优化与后台快照计算规则（2026-12-27）

- **正则与切句缓存（Core `AffixStatCalculator`）**：全部匹配正则必须为 `static readonly`（禁止在循环/匹配器函数内 `new Regex(..., RegexOptions.Compiled)`）；`Calculate` 先通过 `MaterializeSegments` 一次切句并预计算点数倍率得到 `SegmentItem[]` 供全部 24 行复用；各匹配器配字面量预筛（`Has...Text`）；「双倍伤害几率」只扫描一次并共享给双倍几率行与额外伤害加成行；累计按 Flat/Percent/Extra 同序累加保证浮点结果一致。
- **roll 文本与展示缓存**：`EquipmentAffixTier`（构造时 `BuildRollSpans` 预定位各波动括号区间跨度，`TextForValues` 单次 `StringBuilder` 拼接替换，保持原逐区间首个匹配与 `Ranges` 下标语义）、`MemoryAffixTier`（预计算 `_rangeSpans` 与兜底 `_fallbackMinIndex`）不再在渲染时编译正则；`EquipmentAffixChoice.DisplayText`、`MemoryAffixRef.DisplayText`（实例不可变）缓存结果；`EquipmentInstance.LegendaryAffixLines` 按实例缓存并在改档位/候选/roll/`CopyCraftFrom` 时失效。
- **纯快照后台计算**：`CalculatorViewModel` 在 UI 线程只采集不可变输入（`BuildAffixListBuilder.Build`、等级/力智敏/敌人等级、`Skill` 只读引用、`AttackWeaponSnapshot.Capture`），后台线程执行 `CalculatorComputation.Compute`（纯函数组合 `BasicFlatDamageCalculator`/`Life`/`Shield`/`Mana`/`Resistance`/`AffixStatCalculator`/`SurvivalValueCalculator` 的无状态重载，Core 不引用 WPF），完成后回 UI 线程一次性应用；后台任务绝不直接读写 `BuildState` / `EquipmentInstance` 等可变集合。
- **去抖与版本作废**：切到计算页延迟 30ms、页内状态变更去抖 120ms；每次 `ScheduleRefresh` 递增 `_refreshVersion` 并 `Cancel` 旧 `CancellationTokenSource`（旧 CTS 在 `finally` 中 `Dispose`，禁止在 catch/finally 访问可能已 dispose 的 `cts.Token`）；仅当 `version == _refreshVersion && !cts.IsCancellationRequested && _isTabActive` 时应用结果（`finally` 中收起 Loading 也须校验 `version == _refreshVersion`）。切离页签立即 `CancelPendingRefresh()`、收起 Loading 并关弹窗；非计算页 `OnStateChanged` 只记脏不计算。
- **不触发多余重算 / 防循环（必须保持）**：
  - `IsShowingIrrelevantStats` 仅做输出列表显示过滤（`UpdateOutputGroupVisibility`），不重算数值，且复用「核心/生存/输出」分组实例（`UpdateItems` 原地更新）并保留右树展开状态。
  - 切换 `SelectedSkill` 立即更新行可见性并在后台刷新「基础点伤」与「每秒施法速度」（修复切技能不更新每秒施法速度的问题），不弹全屏 Loading。
  - **ComboBox 循环防护**：`ApplyComputationResult` 在 `SkillOptions` 内容（SkillId/RowIndex/Level）未变时不得重赋 `SkillOptions`，并把选中项映射回原列表中的已有实例（仅引用变化时才触发 `OnPropertyChanged(nameof(SelectedSkill))`）；`SelectedSkill` setter 忽略非空选项下的瞬态 `null` 回写。否则 TwoWay `SelectedItem` 会因 ItemsSource 实例替换不断回写 null/新项，造成每 ~40ms 一次的自维持重算循环与 Loading 不灭。
- **明细与画刷**：`OpenDetail` 未打开时依赖 `IsDetailOpen` setter 单次刷新（禁止重复调两次 `RefreshDetailContent`）；非生存值明细及时清空 `SurvivalEhpTiles`；明细来源列表使用自带虚拟化的 `ListBox`（`VirtualizingPanel.IsVirtualizing="True"`、`VirtualizationMode="Standard"`、透明容器模板、`AutomationProperties.Name="词缀明细来源列表"`），不要包在无限高度的非虚拟化 `ItemsControl` 里；**每条词缀来源压缩为一行**（`CalculatorView.xaml` 的 `ListBox.ItemTemplate`：来源 · 槽位（`SourceText` + `SlotText`，左）→ 词缀文本（`Text`，星号列、`TextWrapping="NoWrap"` + `TextTrimming="CharacterEllipsis"` 超长省略，悬停 ToolTip 看全文）→ 类型徽标（`KindLabel`）→ 数值（`ContributionText`，右）），所有明细弹窗共用该模板；颜色画刷统一走冻结缓存 `SharedBrushCache`。
- **纯函数重载与测试**：`AffixStatCalculator.Calculate(BuildAffixList, strength, intelligence, dexterity, skill, level)` 与 `BasicFlatDamageCalculator.Calculate(list, skill, level, AttackWeaponSnapshot?)` 供后台与测试复用；回归测试见 `tests/TorchlightBuild.Core.Tests/CalculatorOptimizationTests.cs`（与旧正则参考实现全库档位逐一比对、缓存失效、纯重载与原重载等价），当前全量测试合计 894 项（Debug / Release 均通过）。

## 配置项页签与祝福 / 怪物减伤计算规则（2026-12-27）

- **页签与界面**：`LeftTabs` 末尾 `CreateTab("config", "配置项", new ConfigViewModel(_state))`；`Themes/Templates.xaml` 注册 `ConfigViewModel → ConfigView`；`Controls.xaml` `MainTabContentTemplate` 按 `Key="config"` 切换 `Icon.Config`（滑杆图标定义在 `Art.xaml`）。两栏列宽 `1.25* : 20 : 1*`：**左卡「状态」**（原「自身祝福」改名）——三种祝福压缩为**一行三个选项**（`Grid` 三等分列，每列一行 `CheckBox` + 名称 + `TextBox`（`ConfigNumberBoxStyle` 宽 46）+ 「层」，下方小字 `FocusCapText` / `TenacityCapText` / `AgilityCapText`「上限 N 层」），其下为一行生效汇总 `EffectSummaryText`（已勾选祝福各自效果，用 ` · ` 连接；未勾选时说明保持原样汇总）与规则说明；**右卡「怪物属性」**——怪物护甲与怪物抗性压缩为**一行**（`怪物护甲 [84] 减伤 50%   怪物抗性 [54] % 四系共用`，简述 `MonsterArmorShortText` / `MonsterResistanceShortText`，完整说明 `MonsterArmorSummaryText` / `MonsterResistanceSummaryText` 放 ToolTip 与下方提示行），其下新增「怪物被冰结」勾选行（`IsMonsterFrostbitten`，`MonsterFrostbittenSummaryText` 说明生效口径），再下方为默认值说明与计算口径提示。深底主题复用 `CardStyle`、`InputBoxStyle`、`Brush.PanelInset` 等。
- **祝福层数上限读取词缀列表（`ConfigViewModel`）**：上限 = `BlessingSegmentEvaluator.ComputeCaps(BuildAffixListBuilder.Build(_state))`（基础 4 层 + 词缀列表「+N X 祝福层数上限」（含「+N 所有/全部祝福层数上限」三类同加）合计 × 天赋点数；词缀列表即计算页右栏的 `BuildAffixList`，含已装备装备 / 天赋 / 追忆 / 技能等），再经 `HeroTraitEffectBuilder.AdjustBlessingCaps` 按「公正预言」修正（见第 14 节）。**勾选祝福时**重新读取词缀列表计算上限，并把层数**默认设为最大值（上限）**（写入 `BuildState.XBlessingStacks`）；**手动输入超过上限时立即收敛到上限并回写文本**；层数等于上限时记为「自动」，词缀列表变化（`ConfigViewModel` 订阅 `BuildState` 的 `Memories` / `HeroTraits` / `Equipment` / `Talents` / `Skills` 变更）重新计算上限：自动状态的祝福跟随新上限，手动调低的层数保持不变、仅在上限变低时收敛到上限。`CalculatorComputation.Compute` 内聚能祝福只要勾选即强制取 `EffectiveCaps.Focus`（经 `AdjustBlessingCaps` 修正后的最大层数）参与增伤与满层判定，不依赖快照里可能过期的 `FocusBlessingStacks`；`MaterializeSegments` 同时跳过 `IncludeInCalculation=false` 的行。上限与提示（`FocusStacksToolTip` 等：`0 ~ 上限 N 层；上限 = 基础 4 层 + 词缀合计 ±M`）随上限刷新；`FormatInputTexts()` 在输入框失焦时把非法 / 空文本恢复为标准值。
- **「神赐」区块（`ConfigView` 左卡「状态」内，三种祝福下方 / 生效汇总上方）**：`CheckBox IsChecked="{Binding EnableDivineGift}"`（默认勾选 = 神赐常驻，不按冷却折算覆盖率，仅以 `IsDivineGiftEnabled` 开关是否生效）+「本次消耗聚能祝福」输入框（`DivineGiftStacksText` → `BuildState.DivineGiftConsumedFocusStacks`，默认取聚能祝福上限并随上限跟随 `_divineAuto`，手动输入不超过上限、超过则收敛回写，上限变化时自动态或超限时跟随）+ `DivineGiftCapText`（「默认取聚能祝福上限 N 层」）+ `DivineGiftSummaryText`（未启用 / 常驻生效 + 消耗层数 + 是否达到满层 + 说明轮回 / 告别按消耗层数叠层）。数值口径见第 14 节。
- **BuildState 配置属性与标脏**：`IsFocusBlessingEnabled` / `FocusBlessingStacks`、`IsTenacityBlessingEnabled` / `TenacityBlessingStacks`、`IsAgilityBlessingEnabled` / `AgilityBlessingStacks`（默认全未勾选、层数 0，层数下限 0），`IsDivineGiftEnabled`（默认 `true`）/ `DivineGiftConsumedFocusStacks`（默认 0，下限 0），`IsDamageLuckyEnabled` / `IsDamageSuperLuckyEnabled`（伤害幸运 / 伤害特别幸运，默认 `false`，见第 15 节），`MonsterArmor`（默认 `GameConstants.DefaultMonsterArmor = 27273`，负数归 0、NaN/∞ 回退默认）、`MonsterResistancePercent`（默认 `DefaultMonsterResistancePercent = 30`，允许负值，NaN/∞ 回退默认）、`IsMonsterFrostbitten`（默认 `false`，勾选后启用冰结增伤）、`IsMonsterParalyzed`（默认 `false`，勾选后启用麻痹增伤）、`MonsterParalysisStacks`（默认 `GameConstants.DefaultParalysisStacks = 10`，setter 夹在 1–10 层）。任一变更除自身 `PropertyChanged` 外额外发出聚合 `BuildState.ConfigurationPropertyName`（`"Configuration"`）。
- **必须同步 `CalculatorViewModel.OnStateChanged` 白名单**：计算页标脏按 `PropertyName` 白名单过滤（`Memories`/`HeroTraits`/`Equipment`/`Talents`/`Level`/`Skills`/`ConfigurationPropertyName`）；今后给 `BuildState` 新增影响计算的独立属性时，要么走聚合通知并把常量加入该白名单，要么把属性名加入白名单，否则在配置页修改后不会标脏重算。
- **输入框不跳变**：配置数字框（层数、护甲、抗性）不用 `LevelText` 式「非数字立即重置默认值」；用独立 `...Text` 属性解析合法值即时写 `BuildState`，空串/非法中间态只保留文本，LostFocus 调 `ConfigViewModel.FormatInputTexts()` 恢复标准文本。
- **三种祝福官方机制（勾选读取语义）**：基础上限均 4 层（`BaseBlessingMaxStacks`）。勾选该祝福 = 读取所填层数 N：① 注入基础效果——聚能每层额外 +5% 伤害（`ExtraDamageBonus` 与 `CoreOutput` 各一条 `Kind=Extra` 合成贡献，不同祝福作为不同额外来源独立相乘）；坚韧每层 -4% 受到的伤害（叠乘），折算 `(1 - 0.96^N)*100` 百分点作为 `Kind=Reduction` 贡献并入减伤 `Π(1-r)`，同时在 `SurvivalValueCalculator` 平均承伤系数上乘 `0.96^N`（带来源贡献，来源「配置项 · 自身祝福」）；灵动每层 +4% 攻击和施法速度（普通 `Percent` 加至 `CastSpeedBonus`/`CastsPerSecond`）与额外 +2% 伤害（`Extra`）。② 同时把 `BlessingSnapshot` 交给 `BlessingSegmentEvaluator` 判定该祝福相关条件分段。未勾选 = 不注入基础效果，相关条件词缀保持原有直接汇总口径（向后兼容，默认全关与传 `null` 结果逐行一致）。
- **BlessingSegmentEvaluator 条件分段口径**（仅处理已勾选祝福）：上限 `cap = max(0, 4 + 词缀「+N X祝福层数上限」合计 × 天赋点数)`（排除召唤物/魔灵）；「每有/每/每拥有 1 层 X 祝福」按 `min(stacks, 最多叠加/上限 N 次)` 放大（分段 `StackScale`，在 `CreateContribution` 与基础伤害均值/双倍几率 rawSum 中乘上，UI 明细仍显示 `Multiplier` 天赋点数避免「×N点」歧义；0 层跳过；`每有 1 层 X 祝福上限` 用 `(?!上限)` 排除不误放大）；「至少 N 层 / 拥有 / 具有 X 祝福」在 `stacks < N`（拥有按 1）时跳过；「达到上限 / 层数达到上限 / 处于上限」要求 `cap > 0 && stacks >= cap`。
- **怪物减伤与穿透（`MonsterMitigationCalculator`）**：原始物理护甲减伤 `min(80%, A/(0.9A+30000))`，非物理 `min(80%, 0.6×原始)`；护甲减伤穿透直接从减伤百分点扣除且**可扣至负值**（放大承伤），非物理先乘 60% 再扣穿透；物理承伤因子 `max(0, 1 - 穿透后物理减伤/100)`，非物理 `max(0, (1-穿透后非物理减伤/100)×(1-穿透后抗性/100))`。抗性穿透从对应四系抗性中扣除（允许负抗性），支持元素和腐蚀 / 元素 / 单元素（带不带「抗性」）穿透、倒序「伤害穿透 N% 元素抗性」、「元素穿透」等复合标签；词缀区间取上限 × 天赋点数，排除召唤物/魔灵/智械/宠物分句（共享穿透同时计入对应各系）。
- **冰结效果 / 冰结值与冰结增伤（`FrostbiteSnapshot` + `CalcAffixStatRow.FrostbiteEffect` / `FrostbiteValue`）**：口径按帮助手册——被冰结的敌人基础拥有 10 点冰结值，每 1 点冰结值额外 +1% 受到冰冷伤害；冰结值通过「+N 冰结值上限」词缀增加，最大上限默认 120（超过 100 点触发冰封），词缀列表存在「冰结值可以突破最大上限，最高 200 点」时上限提高到 200（`GameConstants.BaseFrostbiteValue / DefaultFrostbiteValueCap / BreakthroughFrostbiteValueCap / FreezeThresholdFrostbiteValue`）。「其他」新增两行：`FrostbiteEffect` 复用通用百分比行 = `(100% + 普通提高%) × Π(1 + 额外%)`，行值 = 实际 − 100%（净增益），排除周围友军 / 条件 / 冰封等归属文本；`FrostbiteValue` = `min(10 + 通用「+N 冰结值上限」合计, 上限)`，**行值直接显示最终冰结值**，区间取上限、天赋按点数放大，排除「每有…最多叠加」「每 +1 冰结值上限」换算与召唤物归属文本，四卡给出基础 10 / 词缀合计 / 上限（含突破来源）/ 最终值（已封顶或 > 100 冰封会在结果副文本标注）。冰结增伤 = `冰结值 ÷ 100 × 实际冰结效果`（实际冰结效果 = 100% + `FrostbiteEffect` 行净增益），作为**独立额外增伤乘区** `1 + 增伤% ÷ 100`，仅作用于冰霜元素（`BasicFlatElements.Cold`）；`CalculatorComputation.Compute` 读取两行结果构造 `FrostbiteSnapshot` 传入 `DpsCalculator.Calculate`（`IsMonsterFrostbitten` 未勾选时冰结值按 0、乘区恒 ×1），与霰弹有效命中倍率相乘叠加；冰结增伤只在秒伤行 ToolTip、秒伤明细结果副文本、逐元素冰霜行 ToolTip、公式提示与来源列表中体现，不新增展示行。
- **计算页输出组两行常显指标**：「怪物护甲减伤」（`物理% / 非物理%`，色 `#D6A85A`）与「怪物抗性（穿透后）」（穿透后抗性均值，色 `#C478F2`）走 `DetailStatKind.MonsterArmorReduction` / `MonsterResistance` + `MonsterMitigationResult`（不占 `CalcAffixStatRow` 24 行枚举），不受「显示无关属性」开关影响；点击查看四卡明细与穿透来源（共享穿透来源列表按 key 去重）；5 行基础点伤明细 `DetailFormulaHint` 末尾追加对怪承伤参考。
- **后台快照与兼容性**：`CalculatorComputationInput` 末尾新增可选 `Blessings`（`BlessingSnapshot.Capture(state)`）/`MonsterArmor`/`MonsterResistancePercent`，`AffixStatCalculator.Calculate` 与 `SurvivalValueCalculator.Calculate` 的祝福参数均为可选默认 `null`，后台 `Compute` 纯函数内完成祝福与怪物结算。
- **离屏 WPF 验证经验**：不要对未 `Show()` 的 `MainWindow` 做 Measure/Arrange 后渲染（模板/ItemsControl 容器不展开会截出空白且 `ActualWidth=0`）；改为直接 `new ConfigView { DataContext = ... }` / `new CalculatorView { DataContext = ... }` 放进带尺寸与 `Brush.Background` 背景的 `ScrollViewer`（让明细弹窗 ViewportHeight 绑定生效）做 Measure/Arrange/Render。主流程用同步方法 + `Pump(ms)`（`DispatcherFrame` 用 `DispatcherPriority.Input` 结束，避免无限动画导致 Background 优先级饥饿），不要在 `async await` 续体里再嵌套 `DispatcherFrame`（会递归泵帧卡死）；WinExe 无控制台时不要设 `Console.OutputEncoding`，结果写 `result.log` 并配 45s 看门狗。临时工程放在仓库外 `_tmp` 并把 App `Assets` 的 png/ico 作为 `<Resource Link="assets\...">` 链入（否则 `pack://application:,,,/Assets/AppIcon.ico` 找不到资源）。
- 测试：`tests/TorchlightBuild.Core.Tests/ConfigurationTabTests.cs`，合并后当前全量测试 **894 项**（Debug / Release 均通过）。
- **选择技能右侧「计算模式」下拉（仅样式）**：在计算页「选择技能」卡片内改为左右两列（左 `*` 选择技能，右 `172` 计算模式，左间距 10），复用 `CalcSkillComboBoxStyle`；选项 `CalcModeOptions` = 直击 / 持续 / 召唤物（`CalcModeOption(DisplayName)` 记录并重写 `ToString()`，以兼容样式模板里的 `SelectedItem.DisplayName`），`SelectedCalcMode` 默认「直击」**只改 VM 本地字段并通知 UI，不写 `BuildState`、不置 `_isDirty`、不调 `ScheduleRefresh`**；切到「持续」时仅额外更新核心分组中「持续秒伤」行的可见性（第 51 节）。所选技能描述含「每秒造成 X 持续 Y 伤害」时自动默认切换为「持续」模式（`ApplyDefaultCalcModeForSkill`）。
- **计算页左侧六个平级分类**：`CalculatorViewModel.CalculationGroups` 顺序固定为 **核心 / 生存 / 击中 / 持续 / 召唤物 / 其他**（原「输出」分组更名为「击中」）。核心（4 项，依次为 秒伤 / 承伤 / 移动速度 / 技能范围）、生存（12 项）在构造时固定；核心「移动速度」行与明细结果卡显示为「移动速度百分比（X.X米/秒）」（`CalculatorViewModel.FormatMoveSpeedDisplay`，如 `100%（6.5米/秒）`；百分比 = 最终速度 ÷ 基础 6.5 米/秒 × 100%，最多两位小数；米/秒保留 1 位小数）；击中分组 `_hitGroup` 在构造末尾（`_otherOutputStats` 等字段初始化之后）以 `BuildHitItems()` 创建，`UpdateOutputGroupVisibility` 只调 `_hitGroup.UpdateItems(...)` 原地更新子项，分组顺序与折叠状态保持不变。**持续** 21 行已接入持续伤体系（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续点伤、创伤 / 点燃 / 凋零点伤、持续点伤、每秒加剧值、加剧效果、额外加剧效果、加剧额外增伤、基础每秒收割时间、收割时间、收割冷却速度、收割系数、创伤 / 点燃 / 凋零层数上限、地面蓄能速度；详见第 51 节），**核心** 分组在「持续」模式下额外显示「持续秒伤」行；**召唤物** 暂为空（展开显示 `CalculatorStatGroupViewModel.EmptyHint`）；**其他** 9 行已全部接入计算并通过 `LinkedStat` / `LinkedCalcRowMap` 打开四卡明细（光环效果 / 魔力封印补偿 / 技能效果持续时间 / 冷却回复速度 / 神赐冷却回复速度 / 投射物数量 / 冰结效果 / 冰结值 / 麻痹效果，对应 `CalcAffixStatRow` 新增 9 个枚举，总数 27 → 36）：其中「神赐冷却回复速度」（`CalcAffixStatRow.DivineGiftCooldownRecoverySpeed`，2026-12-27 新增，来自英雄特性「轮回预言」额外 +50% 与「公正预言」额外 -25% ~ -5%，神赐默认常驻、不按冷却折算覆盖率）同属 `(100% + 普通提高%) × Π(1 + 额外%)` 型行（行值 = 实际 − 100%，无普通词缀时为额外乘区净增益，可为负）；其余 4 个通用行 = `(100% + 通用普通提高%) × Π(1 + 额外% ÷ 100)`，数据中声明「上限为 N%」时封顶，**行值 = 实际效果 − 100%**（如 +50% 与额外 +50% → 实际 225%，行值 `125%`）；投射物数量 = `clamp(技能基础投射物数量 + 通用「+N 投射物数量」词缀合计, 技能基础数量, 上限)`，**行值 = 实际数量 − 技能基础数量**，技能基础数量 = 技能描述「基础发射 / 基础分叉出 / 连续发射 / 基础向 N 个目标发射投射物」解析值（未解析到或未选技能按 1）+ 技能自身无条件「该技能 +N 投射物数量」（条件 / 每点 / 上限行不计入；如箭雨 +14 → 15、五彩魔矢 +2 → 3），上限取词缀/技能文本「投射物数量上限为 N」「投射物数量固定为 N」以及「不受投射物数量加成影响 / 投射物数量不会增加」（此时按技能基础数量封顶）的最小值；`StatAffixResult.ActualValue` 保存封顶后的实际投射物数量，供霰弹 / 怒影等下游直接读取（不再用 基础 + 行值 重算，避免封顶 / 固定值失真）。五行仅匹配通用标签（正则前后不得紧邻汉字，排除专属光环 / 封印补偿 / 地面 / 战吼 / 位移 / 召唤物归属与条件、几率文本），区间取上限并乘天赋点数。占位行仍由 `PlaceholderStat(name, accentHex)` 创建，当前仅用于「召唤物」空分组。
- **核心「秒伤」行（原「输出」行改名）**：公式 `秒伤 = Σ 各元素 [ 基础点伤 × 速度 ×（1 + 普通增伤% ÷ 100）× 额外乘区 × 承伤系数 × 冰结增伤（仅冰霜，勾选配置项「怪物被冰结」时生效）× 暴击期望 ]`（`DpsCalculator.Calculate`，纯函数，结果挂在 `CalculatorComputationResult.Dps`）。逐元素口径：① 基础点伤 = `BasicFlatElementResult.FinalValue`（只累加 > 0 的元素），元素专项普通增伤（如「+30% 火焰伤害」「+25% 物理伤害」，`ElementIncreasePercent` / `BonusAppliedReferenceValue`，转化时来源 + 目标元素双加成）已乘入对应元素；② 速度：攻击技能 = `AttackSpeed` 行（每秒攻击速度，武器基础攻速）、法术技能 = `CastsPerSecond` 行（每秒施法速度，技能面板施法速度）；③ 普通增伤% = 通用「伤害」普通%（`DamageBonus` 行）+ 技能类型普通增伤合计（`AttackDamage` / `SpellDamage` 行的 `FlatTotal`，不含额外词缀）+ 所选技能标签匹配的普通标签伤害（`CollectTaggedNormalDamageContributions`，如投射物伤害）+ 当前主技能辅助的普通伤害提高；主属性额外伤害乘区 = 按技能「力量 / 敏捷 / 智慧」标签累加对应 `stats` 属性行 `ResultValue`（基础输入 + 词缀行值）× 0.5% 形成的独立额外乘区，乘入 `extraFactor` 并作为「主属性点转化」贡献展示（魔力封印补偿、异常伤害、穿透/弹射次数均不计入击中 DPS）；④ 额外乘区 = `AffixStatCalculator.ComputeExtraDamageByElement` 按技能类型与元素筛选后的「额外 …伤害」词缀 × 双倍几率独立乘区（`ExtraDamageFilterResult`：通用「伤害 / 击中伤害」全部适用；「攻击伤害」仅攻击技能、「法术伤害」仅法术技能；「物理 / 火焰 / 冰冷（冰霜）/ 闪电 / 腐蚀伤害」仅对应元素；「元素伤害」火 / 冰 / 电；「近战 / 投射物 / 范围 / 引导 / 直射…」等标签类按所选技能标签 `HasTag` 判断；持续 / 点燃 / 凋零 / 创伤 / 恶化 / 异常与召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物归属不适用；其余无法识别的标签保守不计入；已勾选祝福的通用额外伤害作用于全部元素）；⑤ 承伤系数 = `MonsterMitigationResult.DamageTakenFactors[i]`（物理 = 1 − 穿透后物理护甲减伤%；非物理 =（1 − 穿透后非物理护甲减伤%）×（1 − 穿透后该系抗性%））；⑥ 暴击期望 = `1 + 暴击率 ×（暴击伤害% ÷ 100 − 1）`，攻击技能取 `AttackCritChance` / `AttackCritDamage`，法术技能取 `SpellCritChance` / `SpellCritDamage`。行值：已选择技能时用 `DpsCalculator.FormatDps` 格式化（小于 10 万显示带千分位的整数，如 `12,345`；10 万（100,000）及以上显示 `X.XX万`，如 `12.35万`；1 亿（10⁸）及以上显示 `X.XX亿`，如 `1.23亿`；1 万亿（10¹²）及以上显示 `X.XX万亿`，如 `1.23万亿`；万 / 亿 / 万亿均四舍五入保留两位小数，进位到 10000.00 时自动改用更大单位，如 99,999,999 → `1.00亿`；非正数 / NaN 显示 `0`，+∞ 显示 `∞`），未选择技能显示 `--`；秒伤明细的结果卡、逐元素表与 ToolTip 以及 `FormulaHint` 中的秒伤数值同样使用该格式；点击行打开明细弹窗：四卡 = 基础点伤合计 / 速度 / 普通增伤乘区 / 秒伤（**秒伤明细四卡只显示指标名与数值，不再显示卡下说明副文案**：`DetailBaseFormulaText` / `DetailFlatSubText` / `DetailPercentSubText` / `DetailResultSubText` 在 `ApplyDpsDetail` 中置空，其它指标明细仍沿用原副文案），下方逐元素表（`DpsElementRows`：元素 / 基础点伤 / 元素增伤 / 额外乘区 / 承伤系数 / 秒伤，ToolTip 给出完整连乘式），来源列表汇总普通增伤、元素专项增伤、额外乘区、双倍几率、速度、暴击、穿透词缀与配置项怪物护甲 / 抗性（勾选「怪物被冰结」时追加冰结增伤条目与冰结值 / 冰结效果词缀来源）。秒伤明细顶部公式提示 `DetailFormulaHint` 只保留一行总式（不拼 `dps.FormulaHint` 的长篇规则与数值；爆裂分支也只写「爆裂 DPS = 爆裂单次期望伤害 × 触发频率」），下方来源列表只写来源（物品 / 槽位 + 词缀原文或简短来源说明 + 右侧贡献值），不再在描述列写冰结 / 麻痹 / 技能等级 / 影袭的计算公式（2026-12-28 用户要求）。
- **「技能模式」与霰弹衰减（`SkillShotProfile` / `SkillShotProfileResolver`）**：计算页「选择技能」与「计算模式」之间新增第三列「技能模式」（`SkillModeOptions` = 1 个投射物 / 所有投射物，默认 1 个投射物），仅投射物技能（`HasTag("投射物")`）可见（`IsProjectileSkill` + `BoolToVisibility`），切换触发 `ScheduleRefresh`；切到非投射物技能时重置默认。`CalculatorComputationInput` 新增 `SkillHitMode` 与 `SelectedSkillSupports`（当前主动技能行 5 个辅助技能与等级，仅用于霰弹解析，不并入全局词缀总览）；投射物数量直接取 `stats[CalcAffixStatRow.ProjectileCount].ActualValue`（= 技能基础发射 + 技能自身「该技能 +N 投射物数量」+ 通用「+N 投射物数量」词缀，按上限 / 固定值 / 不受加成影响封顶；多次击中次数默认 1，不单独解析多次击中文本）。衰减口径：同一次释放下第 1 个投射物 100% 伤害，第 2、3、4… 个投射物各造成 `(100 − 衰减系数)%`（固定比例，不逐次累乘）；所选技能或辅助技能明确声明「霰弹效应衰减系数为 N%」「拥有霰弹效应，系数为 N%」时按声明值，否则投射物技能默认衰减 70%（后续每发 30% 伤害）；辅助「±N% 霰弹效应中后续效果的基础伤害系数」按百分点调整衰减。`SkillHitMode.AllProjectiles` 时 `DpsCalculator.Calculate` 将逐元素单投射物秒伤乘 `EffectiveHitFactor = 1 + (投射物数量 − 1) × 后续伤害比例`，`OneProjectile` 保持原公式；实际投射物数量为 1 时两种模式结果相同，公式提示会注明「当前实际投射物数量为 1，所有投射物模式与 1 个投射物结果相同」；秒伤明细标题、结果卡副文本、逐元素 ToolTip、公式提示与来源列表展示霰弹信息（不新增计算行）。
- 测试：`tests/TorchlightBuild.Core.Tests/SkillShotProfileTests.cs`（明确衰减、默认 70%、单投射物、非投射物、秒伤倍率联动、投射物数量行联动、技能自身投射物加成联动）、`tests/TorchlightBuild.Core.Tests/OtherCalculationRowsTests.cs`（投射物数量：技能自身「该技能 +N 投射物数量」并入基础、实际值封顶 / 固定 / 不受加成影响）、`tests/TorchlightBuild.Core.Tests/FrostbiteCalculationTests.cs`（最终冰结值、默认 120 / 突破 200 封顶、条件与归属排除、冰结效果净增益、`FrostbiteSnapshot` 公式、开关下仅冰霜元素乘冰结增伤、与霰弹倍率叠加），当前全量测试 **894 项**（Debug 通过；含第 14 节英雄特性 11 项）。
- **秒伤新增三行（`CalcAffixStatRow` 24 → 27 行）**：`AttackSpeed` 每秒攻击速度 = 武器基础攻击速度（所选武器固有「N 攻击速度」，武器1 为空取武器2）×（1 + 武器局部「该装备攻击速度」% ÷ 100，只作用于所选武器）×（1 + 全局「攻击速度」「攻击与施法速度」普通提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100），未装备武器基础按 0 计（`BaseValueText` 为纯数字，供 `DpsCalculator` 读取基础攻速）；`AttackCritChance` 攻击暴击率 = `clamp((武器固有「N 暴击值」+ 固定攻击 / 通用暴击值) ×（1 + 攻击 / 通用暴击值提高%）× 额外 ÷ 100, 0, 100)%`（装备固有「N 暴击值」行不计入固定值，避免与武器基础暴击值重复）；`AttackCritDamage` 攻击暴击伤害 =（150% + 攻击 / 通用暴击伤害百分点）× Π（1 + 额外暴击伤害%），排除「减免」与法术专属暴击伤害。`AffixStatCalculator.Calculate` 新增可选参数 `AttackWeaponSnapshot? weapon`（`BuildState` 重载自动取 `SelectAttackWeapon`；`CalculatorComputation` 传入 `input.Weapon`），灵动祝福的「攻击和施法速度」同时计入 `AttackSpeed`。`SpellCritChance` 同样跳过装备固有「N 暴击值」行（武器暴击值只属于攻击暴击）。**击中分组可见性**：`每秒攻击速度`、`攻击暴击率`、`攻击暴击伤害` 仅在攻击技能（或未选技能 / 勾选显示无关属性）时显示；`法术暴击率`、`法术暴击伤害` 仅在法术技能（或未选技能 / 勾选显示无关属性）时显示；`SkillSelectionHint` 说明当前隐藏了哪类暴击行。
- 测试：`tests/TorchlightBuild.Core.Tests/DpsCalculatorTests.cs`（秒伤主公式、攻击 / 法术技能、元素专项增伤与转化、逐元素承伤、额外伤害筛选、双倍几率、新增三行），当前全量测试 **894 项**（Debug 通过）。

---

<!-- 本地补充规则与合并说明（不提交） -->

## 右上角导出 / 导入 BD 配置（2026-12-27）

- `MainWindow.xaml` 品牌行右上角（版本徽章左侧）放「导出」（`PrimaryButtonStyle`）与「导入」（`GameButtonStyle`）按钮，绑定 `MainViewModel.ExportCommand` / `ImportCommand`。
- 导出/导入范围：角色（英雄、等级、特性选择、3 槽追忆稀有度/词条/档位/roll 品质）、装备（装备库全部打造/传奇/渴瘾实例、T 阶与 roll 值、传奇逐条档位、渴瘾缝合传奇与缝合词缀、装备备注名 `RemarkName`、10 个已穿戴槽位含同一把单手武器双持）、技能（9 行主技能与等级 + 5×9 辅助与等级）、天赋（4 槽天赋板、节点加点、核心天赋）。神格、契灵、追随者不在导出范围。
- Core `BuildDataTransfer`（`BuildDataSnapshot` JSON，`formatVersion = 1`，缩进 + 中文不转义）：`Parse` 先校验 JSON 与版本（失败抛 `ArgumentException`，不修改现有数据）；`Import` **原地清空**这四类数据（`Equipment.ClearLibrary()`、技能行主/辅清空、特性新 `HeroTraitSelection` 不套用默认、追忆 `ClearAffixes` 并重置稀有度、`Talents.ResetAll()` + 卸下已安装棱镜）后写回**同一批 Loadout 实例**并触发全部 `Notify...Changed`。
- 导入 UI 流程：先 `Parse` 校验 → `MessageBox` YesNo 确认「将清空原有数据」→ `MainViewModel` 导入期间暂停计算页自动重算（`SetTabActive(false)`），应用后依次调用角色/装备/技能/天赋 VM 的 `ReloadFromState()`（原地同步界面、不覆盖导入值），再按 `CalculatorTab.IsSelected` 恢复计算页激活状态（若当时在计算页则只重算一次；不在计算页则保持零计算直到切回）。

## 计算页性能优化：仅选中「计算」页签时计算词缀（2026-12-27）

- `CalculatorViewModel` 不再在构造时执行全量计算，新增 `_isTabActive` / `_isDirty` 与 `SetTabActive(bool)`、`CalculationCount`（诊断计数）。
- `MainViewModel` 订阅 `CalculatorTab.PropertyChanged`（`IsSelected`）调用 `SetTabActive`：切到「计算」页时先检查 `_isDirty`（对外只读 `HasPendingChanges`）；**有变动**则立即置 `IsLoading = true` 弹出 `CalculatorView` 的 `LoadingOverlay` 遮罩（文案「正在计算其他页面的变更，请稍候…」），经 `Task.Delay(80)` 让出 UI 线程让遮罩先渲染后再执行一次 `Rebuild()`，完成后清脏并隐藏 Loading；**无变动**则直接切换、不弹 Loading 也不重算。
- 切离计算页（包括 Loading 等待期间切离）会递增 `_refreshVersion` 取消尚未开始的后台重算并立即收起 Loading、关闭明细弹窗，下次切回再算；Loading 等待期间的 `OnStateChanged` 只置 `_isDirty = true` 不重复触发 `Rebuild()`。
- `LoadingOverlay`（`Panel.ZIndex="80"`）高度与纵向平移绑定外层 `ScrollViewer` 的 `ViewportHeight` / `VerticalOffset`，始终贴合当前可视视口居中，避免长页面下弹到屏幕外。

## 合并分支补充说明（冥王神格 / 异度棱镜 / 暗蓝金主题）

- **暗蓝金 UI 主题**（`feature/ui-art-refresh`）：新增 `Themes/Art.xaml`（矢量图标 `Icon.*` / 魔纹底 / 光效画刷），重制 `Colors.xaml` / `Controls.xaml` 与 `MainWindow.xaml`；各 View 已换用新画刷与圆角（如 `Brush.HeaderSurface` / `Brush.BorderStrong`），并已核对全部 StaticResource 键存在。
- **冥王神格页**（`DivinityView` / `DivinityViewModel`，Core `Divinities/NetherKingDivinity*`）：左侧已安装神格与移除，右侧「新增冥王神格」选审判 / 侵染 / 放逐三种之一，孔位词缀来自 `nether_kings_divinity.json` 116 条词缀库；每名角色最多 1 枚、完整神格 3 孔；神格词缀暂未折算进计算页。
- **异度棱镜 / 逆像**（`TalentView` 内入口 + `PrismConfigViewModel`，Core `Prisms/*`）：24 件棱镜 + 逆像、7 种范围形状、3 个随机词缀孔位校准（3 选 1 / 水平仪刷新 / 还原）、词缀图鉴、22 个特殊核心效果与传奇词缀加点/无视前置规则；数据在 `ethereal_prism.json`，暂未折算进计算页。

### 4.1 视觉主题（暗蓝 / 青绿 / 暖金）

- 设计参考：《火炬之光：无限》的深海军蓝场景、青绿魔法光、暖金金属与石刻/符文装饰。整体不新增位图资源，全部由 WPF 矢量、渐变、DrawingBrush 与少量 DropShadowEffect 构成；现有英雄 / 追忆 / 天赋 / 技能 / 装备 / 神格 / 棱镜图标保持不变。
- 调色板集中在 `Themes/Colors.xaml`：`Color.Background #070B12`、`Surface #0D1724`、`SurfaceElevated #142236`、`Border #26384D`、`BorderStrong #3B526B`、`Accent #F3B457`、`AccentBright #FFD58A`、`AccentDeep #B77A28`、`Teal #37C6C8`、`TextPrimary #F3EFE6`、`TextSecondary #B9C3D6`、`TextMuted #79879E`。新增 `Brush.CardSurface`（深蓝纵向渐变）、`Brush.CardBorder`（顶部暖金 → 两侧冷蓝的纵向渐变描边）、`Brush.ContentBackdrop`、`Brush.GlowGold/GlowTeal/GlowBlue`、`Brush.TitleGold`、`Brush.BrandGradient`、`Brush.AccentLine`、`Brush.TabSelected`、`Font.Display`（Georgia → Bahnschrift → Microsoft YaHei UI，用于品牌 / 页标题）。
- `Themes/Art.xaml`：矢量 Tab 图标 `Icon.Character / Equipment / Skill / Talent / Divinity / Pet / Follower / Library / Calculator`、`Icon.Diamond`、96×96 平铺魔纹 `Brush.LatticePattern`（低对比度菱形）、`Effect.GoldGlow` / `Effect.TitleGlow`、`OrnamentDiamondStyle` / `GoldRuleStyle`。所有图标为 16×16 视口 Geometry，随 Tab 前景色变色。
- `Themes/Controls.xaml`：`TabButtonStyle` 改为带圆角细边、金色下划线、底部菱形指示与图标模板 `MainTabContentTemplate`；`CardStyle` 改为 5px 圆角 + `CardSurface` + `CardBorder`；`PageTitleStyle` 使用 `Brush.TitleGold` + 标题柔光；新增 `GameButtonStyle`、全局细窄深蓝滚动条（金色悬停滑块）与深蓝金边 ToolTip 隐式样式。`SkillView.xaml` 内保留一份本地 ToolTip 样式，用于技能等级/属性悬浮窗，配色与新主题一致。
- `MainWindow.xaml`：TL 菱形徽章（旋转金框 + 深蓝内芯 + 金色 TL）、Georgia 品牌标题、带图标的左右 Tab、顶部背景环境光与魔纹、顶部 / 状态栏金色收边、右侧「词缀库 / 计算」分隔线；内容区以 `ContentBackdrop` + 三枚低透明度光团 + 魔纹为底，透明底页面（角色 / 装备 / 神格 / 词缀库 / 计算 / 占位）直接透出，自带背景的页面（技能 / 天赋）保留自身渐变并加金色收边。Tab 已设置 `AutomationProperties.Name`，保留原有可访问性。
- 页面级改动：角色页角色图渐变与角标改为新配色；装备页 `EquipPanelStyle`、下拉框 / 弹出层改为深蓝金边、空库增加金色菱形；技能页外框、顶部金线与 ToolTip 配色；天赋页外框 / 顶部金线，异度棱镜弹窗整体替换为深蓝面板；神格页标题改用 `PageTitleStyle` + 页头装饰线、面板 / 空态改为金色铭文环；词缀库与计算页页头增加钻石 + 金线 + 青绿点装饰；宠物 / 追随者占位页改为符文圆徽、四角金线、菱形项目符号与深蓝面板。
- **约束**：后续新增装饰优先复用 `Art.xaml` / `Controls.xaml` 的矢量与渐变资源；不要在仓库加入大尺寸背景图或重复的位图图标；文字必须保持浅色 + 足够对比度；页面标题 / 全局卡片优先使用共享样式，避免回到逐页硬编码的纯色面板。



### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（25 张 256px PNG）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132、传奇机制 42、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 保留安装位置 / 换物品清空词缀、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismCalibration.RollOptions(pool, random, count = 3, excludeId?)`：按权重无放回抽 3 个不同词缀；池内不足时回退整池。
- **校准与养成规则（UI 模拟，不扣材料库存）**：第 1 孔位范围（池 7，棱镜校尺-稀有，棱镜水平仪 I）、第 2 孔位稀有附加（池 132，棱镜校尺-稀有，水平仪 II）、第 3 孔位传奇机制（池 42，棱镜校尺-传奇，水平仪 III）。每次校准生成 3 个备选（`PrismCalibration.OptionCount`），点击一个写入；每次打开校准时可用水平仪刷新 1 次（`_calibrationRerollUsed`）；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials`。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中时无视前置；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)`；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：若某已加点天赋板在新规则下不合法则 `ResetSlot` 并提示；范围覆盖层 `PrismOverlays`、宿主节点「镜」、逆像映射目标「映」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：24 件棱镜 / 1 件逆像选择列表、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、校准 3 选 1 / 刷新 1 次 / 取消、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（数据库计数、形状锚点、物品 / 特殊核心映射、词缀池结构、校准、装载、范围上下文、额外加点、无视前置、逆像映射目标、状态通知）；合计 474 项测试。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；顶部「词缀库」页未收录棱镜 / 逆像词缀；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。

## 合并分支补充说明（冥王神格 / 异度棱镜 / 暗蓝金主题）

- **暗蓝金 UI 主题**（`feature/ui-art-refresh`）：新增 `Themes/Art.xaml`（矢量图标 `Icon.*` / 魔纹底 / 光效画刷），重制 `Colors.xaml` / `Controls.xaml` 与 `MainWindow.xaml`；各 View 已换用新画刷与圆角（如 `Brush.HeaderSurface` / `Brush.BorderStrong`），并已核对全部 StaticResource 键存在。
- **冥王神格页**（`DivinityView` / `DivinityViewModel`，Core `Divinities/NetherKingDivinity*`）：左侧已安装神格与移除，右侧「新增冥王神格」选审判 / 侵染 / 放逐三种之一，孔位词缀来自 `nether_kings_divinity.json` 116 条词缀库；每名角色最多 1 枚、完整神格 3 孔；神格词缀暂未折算进计算页。
- **异度棱镜 / 逆像**（`TalentView` 内入口 + `PrismConfigViewModel`，Core `Prisms/*`）：24 件棱镜 + 逆像、7 种范围形状、3 个随机词缀孔位校准（3 选 1 / 水平仪刷新 / 还原）、词缀图鉴、22 个特殊核心效果与传奇词缀加点/无视前置规则；数据在 `ethereal_prism.json`，暂未折算进计算页。

### 4.1 视觉主题（暗蓝 / 青绿 / 暖金）

- 设计参考：《火炬之光：无限》的深海军蓝场景、青绿魔法光、暖金金属与石刻/符文装饰。整体不新增位图资源，全部由 WPF 矢量、渐变、DrawingBrush 与少量 DropShadowEffect 构成；现有英雄 / 追忆 / 天赋 / 技能 / 装备 / 神格 / 棱镜图标保持不变。
- 调色板集中在 `Themes/Colors.xaml`：`Color.Background #070B12`、`Surface #0D1724`、`SurfaceElevated #142236`、`Border #26384D`、`BorderStrong #3B526B`、`Accent #F3B457`、`AccentBright #FFD58A`、`AccentDeep #B77A28`、`Teal #37C6C8`、`TextPrimary #F3EFE6`、`TextSecondary #B9C3D6`、`TextMuted #79879E`。新增 `Brush.CardSurface`（深蓝纵向渐变）、`Brush.CardBorder`（顶部暖金 → 两侧冷蓝的纵向渐变描边）、`Brush.ContentBackdrop`、`Brush.GlowGold/GlowTeal/GlowBlue`、`Brush.TitleGold`、`Brush.BrandGradient`、`Brush.AccentLine`、`Brush.TabSelected`、`Font.Display`（Georgia → Bahnschrift → Microsoft YaHei UI，用于品牌 / 页标题）。
- `Themes/Art.xaml`：矢量 Tab 图标 `Icon.Character / Equipment / Skill / Talent / Divinity / Pet / Follower / Library / Calculator`、`Icon.Diamond`、96×96 平铺魔纹 `Brush.LatticePattern`（低对比度菱形）、`Effect.GoldGlow` / `Effect.TitleGlow`、`OrnamentDiamondStyle` / `GoldRuleStyle`。所有图标为 16×16 视口 Geometry，随 Tab 前景色变色。
- `Themes/Controls.xaml`：`TabButtonStyle` 改为带圆角细边、金色下划线、底部菱形指示与图标模板 `MainTabContentTemplate`；`CardStyle` 改为 5px 圆角 + `CardSurface` + `CardBorder`；`PageTitleStyle` 使用 `Brush.TitleGold` + 标题柔光；新增 `GameButtonStyle`、全局细窄深蓝滚动条（金色悬停滑块）与深蓝金边 ToolTip 隐式样式。`SkillView.xaml` 内保留一份本地 ToolTip 样式，用于技能等级/属性悬浮窗，配色与新主题一致。
- `MainWindow.xaml`：TL 菱形徽章（旋转金框 + 深蓝内芯 + 金色 TL）、Georgia 品牌标题、带图标的左右 Tab、顶部背景环境光与魔纹、顶部 / 状态栏金色收边、右侧「词缀库 / 计算」分隔线；内容区以 `ContentBackdrop` + 三枚低透明度光团 + 魔纹为底，透明底页面（角色 / 装备 / 神格 / 词缀库 / 计算 / 占位）直接透出，自带背景的页面（技能 / 天赋）保留自身渐变并加金色收边。Tab 已设置 `AutomationProperties.Name`，保留原有可访问性。
- 页面级改动：角色页角色图渐变与角标改为新配色；装备页 `EquipPanelStyle`、下拉框 / 弹出层改为深蓝金边、空库增加金色菱形；技能页外框、顶部金线与 ToolTip 配色；天赋页外框 / 顶部金线，异度棱镜弹窗整体替换为深蓝面板；神格页标题改用 `PageTitleStyle` + 页头装饰线、面板 / 空态改为金色铭文环；词缀库与计算页页头增加钻石 + 金线 + 青绿点装饰；契灵 / 追随者占位页改为符文圆徽、四角金线、菱形项目符号与深蓝面板。
- **约束**：后续新增装饰优先复用 `Art.xaml` / `Controls.xaml` 的矢量与渐变资源；不要在仓库加入大尺寸背景图或重复的位图图标；文字必须保持浅色 + 足够对比度；页面标题 / 全局卡片优先使用共享样式，避免回到逐页硬编码的纯色面板。



### 7.9 异度棱镜 / 逆像（天赋页）

- 数据来源：[tlidb.com/cn/Ethereal_Prism](https://tlidb.com/cn/Ethereal_Prism)、范围页、校准帮助手册与 22 个特殊核心页，由 `tools/fetch_tlidb_ethereal_prism.py`（带缓存 `tools/.cache/equip/`，支持 `--offline`）生成 `src/TorchlightBuild.Core/Data/ethereal_prism.json`（内嵌资源，逻辑名 `TorchlightBuild.Core.Data.ethereal_prism.json`）与 `src/TorchlightBuild.App/Assets/Prisms/*.png`（25 张 256px PNG）。页面共 31 件物品 = 25 件棱镜（24 件异度棱镜 + 1 件逆像）+ 6 件校准 / 还原材料（不当作棱镜）。
- **数据规模**：范围词缀 7（均权重 3，对应 7 种矩形范围）、稀有附加效果 132、传奇机制 42、基础词缀 33（核心替换 22 / 核心附加 10 / 随机词缀加成 1）、异化核心词缀 66（22 个核心 × 3 种负面效果）、特殊核心效果 22、规则 9。页面 393 条原始词缀行按效果文本去重为词缀池并保留权重 / modifierIds；10 条核心附加基础词缀未挂到任何已列物品，仍保留在基础词缀池供图鉴查阅。
- **Core 模型（`Core/Prisms/`）**：
  - `PrismRangeShape`：`Width` / `Height` / `AnchorRow` / `AnchorColumn`（1 起），`OriginColumn` / `OriginRow`、`Contains`、`CellsInBoard`；`PrismRangeShape.Default` 为 1×1。7 种形状：2×2 锚点(1,1)、3×3(2,2)、3×4(2,2)、4×3(2,2)、2×4(2,1)、4×2(1,2)、7×1(1,4)（行,列）；宽 / 高按 tlidb 矩形列数、行数。
  - `PrismDefinition`：`Id` / `Name` / `ShortName` / `Kind`（Normal / Special / Inverse）/ `Icon` / `BaseAffixId` / `BaseAffixKind` / `BaseEffectText` / `BaseEffectLines` / `Description` / `CoreName` / `CoreEffectText` / `FullBaseEffectText`；`IsInverse`、`HasCoreReplacement`。
  - `PrismAffixDefinition`：`Kind`（Range / Rare / Legendary / Base / AlteredCore）、`Text` / `Lines` / `Weight` / `ModifierIds`、`Shape`、`TargetKind`、`EffectText`、`ExtraPointBonuses`（`PrismExtraPointBonus`）、`IgnorePrerequisiteKinds`、`RequiresTwoLegendaryInRange`、`PenaltyText`、`CoreName`、`CoreEffectText`、`BaseKind`；`GrantsExtraPointsTo` / `IgnoresPrerequisiteFor` / `IsCompatibleWith(slot)`。
  - `PrismInstance`：物品定义 + 3 个随机词缀孔位（`AffixSlots`，`SetAffix` 校验孔位类别，范围词缀决定 `RangeShape`）+ 安装位置（`BoardSlotNumber` 1~4、`NodeId`、`PrismColumn` 0~6、`PrismRow` 0~4）；`Covers`、`IsHostNode`、`Install` / `Uninstall` / `ClearAffixes`、`CreateCopy`。
  - `PrismLoadout`：角色携带的异度棱镜与逆像各最多 1 件（`EtherealPrism` / `InverseImage`、`Select` 保留安装位置 / 换物品清空词缀、`SetAffix` / `ClearAffix` / `ClearAffixes`、`Install` / `Uninstall` / `Remove`、`InstalledOnBoard`、`UninstallFromBoard`、`ContextForBoard(slot, tree?)`）。
  - `PrismBoardContext`：`Instances`、`IsHostNode`、`CoveringInstances`、`BonusMaxPoints`、`IgnoresPrerequisite`、`IsMirrorTarget` / `IsMirrorTargetOf`、`EffectLinesFor`、`MirrorColumn`（`6 − column`）。
  - `PrismCalibration.RollOptions(pool, random, count = 3, excludeId?)`：按权重无放回抽 3 个不同词缀；池内不足时回退整池。
- **校准与养成规则（UI 模拟，不扣材料库存）**：第 1 孔位范围（池 7，棱镜校尺-稀有，棱镜水平仪 I）、第 2 孔位稀有附加（池 132，棱镜校尺-稀有，水平仪 II）、第 3 孔位传奇机制（池 42，棱镜校尺-传奇，水平仪 III）。每次校准生成 3 个备选（`PrismCalibration.OptionCount`），点击一个写入；每次打开校准时可用水平仪刷新 1 次（`_calibrationRerollUsed`）；「还原全部词缀」清空 3 个孔位（模拟棱镜修复仪）。页面 6 件材料 `PrismDatabase.Materials`。
- **天赋加点联动（必须保持）**：
  - `TalentBoardAllocation.CanAllocate(nodeId, remainingPoints, prism?)` / `TryAllocate` 用 `EffectiveMaxPoints(node, prism)` 判别加满：基础 `MaxPoints` + 范围内传奇词缀「额外加点 N 次」之和；`IsPrerequisiteActive(node, prism)` 在传奇词缀 / 逆像映射目标命中时无视前置；`CanDeallocate` / `TryDeallocate` 支持 prism（依赖节点被无视时可减前置）；`ValidateWithPrism(prism)` 校验当前加点仍合法。
  - `TalentLoadout.TryAllocate(slot, nodeId, totalPoints, prism?)` / `TryDeallocate(..., prism?)` / `IsValidWithPrism(slot, prism?)`；`BuildState.Prisms`（`PrismLoadout`）+ `NotifyPrismsChanged()`。
  - `TalentViewModel` 每次加点 / 减点 / 重建树取 `ContextForBoard(slot, tree)`；安装 / 移除 / 校准后回调 `OnPrismConfigurationChanged`：若某已加点天赋板在新规则下不合法则 `ResetSlot` 并提示；范围覆盖层 `PrismOverlays`、宿主节点「镜」、逆像映射目标「映」。
  - **逆像范围**：映射目标以 `IsMirrorTarget` 按几何镜像（列 6−列）与源位置是否存在节点判断；映射目标无视前置，并在 ToolTip 说明「无前置需求；映射后的基础效果 -100%」。本工具暂不模拟逆像映射后的天赋数值，逆像的「随机 1~3 个词缀栏被淬亮」与映射后效果未做数值模拟，仅按规则 / 说明展示。
- **UI**：`Assets/Prisms` 图标由 `AssetImages.PrismIcon` 加载。`TalentView` 左侧 4 个槽位下方新增异度棱镜 / 逆像摘要卡（图标 / 名称 / 状态 +「配置」）；主树 `Canvas` 在连线与节点之间叠 `PrismOverlays` 矩形覆盖层；弹窗 `PrismConfigViewModel`（`Views/TalentView.xaml` 内 `Panel.ZIndex=100`）包含：24 件棱镜 / 1 件逆像选择列表、所选物品基础词缀 / 特殊核心 / 安装说明、当前天赋板 7×5 安装网格（宿主「镜」、范围色、逆像目标「映」、可访问名称）、卸下 / 移除、3 个词缀槽位（校准 / 移除）、校准 3 选 1 / 刷新 1 次 / 取消、还原全部词缀、6 类**词缀图鉴**（完整范围 / 稀有 / 传奇 / 基础 / 异化核心 / 特殊核心）与规则 / 来源。界面遵循深底浅字；节点 / 棱镜选项 / 校准候选 / 安装格均带 `AutomationProperties.Name`，节点额外带 `AutomationId`。
- **测试**：`tests/TorchlightBuild.Core.Tests/EtherealPrismTests.cs`（数据库计数、形状锚点、物品 / 特殊核心映射、词缀池结构、校准、装载、范围上下文、额外加点、无视前置、逆像映射目标、状态通知）；合计 474 项测试。
- **接入现状**：天赋节点效果经「天赋」、异度棱镜 / 逆像基础效果与校准词缀经「异度棱镜」进入计算页词缀列表（文本解析链路）；顶部「词缀库」页未收录棱镜 / 逆像词缀；尚未折算为 `AffixLibrary` 可聚合词条；逆像镜像只做到目标 / 前置规则，不模拟映射后的实际数值与淬亮孔位。

## 词缀明细四块汇总、防御值% 与该装备护盾局部结算（2026-12-27）

- 护甲 / 闪避明细弹窗上方四块固定为 `基础值合计`（基础 + 固定词缀之和）→ `百分比合计`（普通百分比相加）→ `额外合计`（额外词缀独立相乘的净增益%）→ `最终护甲值` / `最终闪避值`（`CalcFlatPercentRow` 的 `unifiedSummaryCards: true`，数值字段 `FlatTotal`/`PercentTotal`/`ExtraFactor`/`ResultValue` 口径不变）；护盾明细同样改为这四块（第四块 `最终护盾`，第三块额外合计暂为 `0%`）。
- `防御值%`（正则标签严格匹配 `防御值` 且不紧跟汉字，不含「从胸甲/盾牌获得的防御值」）的**普通百分比**仍是 **护甲、护盾、闪避共用的普通百分比提高**，分别与各自的 `护甲值%`、`最大护盾%`、`闪避值%` 加算；**前缀带「额外」的 `额外 +N% 防御值` 自 2026-12-27 起按额外乘区结算**（护甲 / 闪避经 `AffixStatCalculator.CalcFlatPercentRow`、护盾经 `ShieldCalculator.isExtra`，均不再强制普通；`CalcFlatPercentRow` 已删除防御值强制 `isExtra=false` 的分支，见第 14 节）。
- 装备上的「该装备护盾」在 `ShieldCalculator` 中**按 `BuildAffixGroup`（单件装备分组）局部结算**：同组内 `+N 该装备护盾` 固定值之和为该装备基础值，乘以该组 `+% 该装备护盾` 得单件装备护盾并累加为 `ShieldCalculationResult.EquipmentShieldTotal`；`该装备护盾%` **不进入全局 `PercentTotal`（百分比合计）**。`基础值合计 = BaseShield(0) + FlatTotal(全局固定) + EquipmentShieldTotal`，再乘全局 `百分比合计`。明细列表中局部词缀徽标显示 `装备基础值` / `该装备%`（`ShieldAffixContribution.CustomLabel`）。

## 生命/魔力/护甲/闪避/移速明细统一四块与生命魔力额外乘区（2026-12-27）
- `LifeCalculator` / `ManaCalculator` 新增 `LifeAffixKind.Extra` / `ManaAffixKind.Extra`：凡紧跟「额外」后的 `+N% 最大生命 / 最大魔力`（含复合词缀）归入 `Extra` 独立乘区 `ExtraFactor = Π(1 + value/100)`，不再计入普通 `PercentTotal`。`MaxLife` / `MaxMana` = `(Base + Flat) * (1 + Pct/100) * ExtraFactor`。结果记录新增 `ExtraFactor`（默认 1）、`BaseSum`（Base + Flat）、`ExtraGainPercent`（(ExtraFactor-1)*100）；贡献项 `KindLabel` 对 Extra 显示「额外」、徽标紫色 `#C478F2`。
- 明细弹窗四卡统一为：卡1 `基础值合计`（BaseSum）、卡2 `百分比合计`（PercentTotal%）、卡3 `额外合计`（ExtraGainPercent% 净增益，无额外词缀为 0%）、卡4 `最终生命` / `最终魔力`。护盾卡3 副文案仍保留原描述；`CalculatorViewModel.ExtraSummarySubText` / `FormatExtraGain` 供生命魔力复用。
- 移动速度 `CalcFlatPercentRow` 开启 `unifiedSummaryCards: true, resultLabelOverride: "最终移动速度"`，卡1 值为基础 6.5（`Num(baseValue+flat)`），副文案通过 `summaryBaseFormula: "基础移动速度 6.5 米/秒"`、`summaryPercentSubText: "普通移动速度提高% 相加"` 定制（避免误写「含防御值%」）。原测试中断言移速 `BaseLabel="基础移动速度"`、`BaseValueText="0%（6.5米）"` 已同步更新。
- 测试 554 全过（新增 1 个生命魔力额外独立相乘测试，更新 3 个原将「额外」当普通百分比的断言）。

## 激发技能词缀清洗与额外伤害加成扩展（2026-12-27）
- `BuildAffixList.BuildSkillGroups` 新增 `IsSkillAffixEffectLine` 过滤：除跳过 `：`/`:` 结尾标题外，剔除「失去该…」失去效果条件说明，以及抓取模板错位的脏消耗行（正则 `CorruptedSkillCostPattern` = `(?:每秒)?消耗\s+(?![\d(+.-])[^，\n]*，`；全库仅魔力沸腾命中，其原第2行 `每秒消耗 技能持续时，额外 X% 法术伤害 魔力` 被错误替换了占位符）。魔力沸腾词缀列表现仅 1 条效果行（`技能持续时，额外 X% 法术伤害`）。不改 `Skill.TextAt` 原文。
- `AffixStatCalculator` 的 `ExtraDamageBonus`（额外伤害加成）从仅匹配通用 `伤害` 扩展为 `BuildExtraDamageBonusRegex`（label `[\u4e00-\u9fff]*伤害`）+ `MatchExtraDamageBonus`：包含带「额外」前缀的通用及法术/攻击/腐蚀/元素/投射物等类型伤害（支持无 `+` 号的 `额外 16.65% 法术伤害`，`TryGetSignedValue` 已按 `clauseBefore` 以「额外」结尾识别），排除「暴击伤害」及当前分句内含「召唤物/魔灵」（用 `ClauseAround` 同时覆盖数字前与标签内的召唤物字样）。`DamageBonus`（伤害加成）与 `CoreOutput` 仍只统计通用「伤害」未改动。

## 14. 英雄特性计算：众神之伟智（神谕者 希雅，2026-12-27）

### 14.1 架构与接入点

- **专属解析层（不写死档位数值，全部从当前特性等级文本解析）**：
  - `Core/Heroes/HeroTraitSnapshot.cs`：`HeroTraitSnapshot.Capture(BuildState)` → `HeroTitle`、`ActiveTraits`（`ActiveHeroTrait(Trait, Rank)`，rank 取 `state.TraitRankFor(trait)`）、`LegendaryTalentCount`（1 ~ 4 号天赋板槽位中 `TalentNodeKind.Legendary` 且已投点 > 0 的节点数）、`IsDivineGiftEnabled`、`DivineGiftConsumedFocusStacks`；`state.HeroTraits is null` 时返回 `null`。
  - `Core/Calculation/HeroTraitEffects.cs`：`HeroTraitEffectBuilder.Build(snapshot, affixList | rawCaps, blessings)` → 不可变 `HeroTraitEffects`（`EffectiveCaps`、`GenericExtraDamage`、`ExtraDamageOnly`、`DoubleChance`、`DefenseValueExtra`、`SkillRangePercent`、`SkillEffectDurationPercent`、`DivineGiftCooldownRecoveryExtra`、`HasQuadConversion` / `CreateQuadConversionContribution(rawDoubleChanceSum)`）。贡献来源统一记为 `SourceTab="角色"`、`SourceBadge="特性"`、`SourceSlot="基础" / "{RequiredLevel} 级"`、`TierText="Lv.{Rank}"`、`AffixName=特性名`，`CustomLabel` ∈ 神赐 / 祝福 / 传奇中型天赋 / 伤害幸运 / 最大伤害 / 防御值 / 四倍伤害 / 特性。
- **特性分组跳过通用解析**：`BuildAffixListBuilder.IsHeroTraitGroup(group)`（`SourceTab=="角色" && SourceBadge=="特性"`）在 `MaterializeSegments`、`ShieldCalculator`、`LifeCalculator`、`ManaCalculator`、`ResistanceCalculator`、`BasicFlatDamageCalculator`、`MonsterMitigationCalculator` 中直接 `continue`；特性文本不再被通用词缀正则误算（旧口径下默认特性会被算成常驻额外伤害 +20% / +3% / +6%）。
- **贡献注入**：`AffixStatCalculator.Calculate(..., HeroTraitEffects? traitEffects = null)` 经 `MergeTraitContributions` 并入合成贡献表：`CoreOutput ← GenericExtraDamage`；`ExtraDamageBonus ← GenericExtraDamage + ExtraDamageOnly + 四倍溢出贡献`；`Armor ← DefenseValueExtra`；`Evasion ← DefenseValueExtra`；`SkillRange ← SkillRangePercent`（普通百分比）；`SkillEffectDuration ← SkillEffectDurationPercent`（普通百分比，「其他」行）；`DivineGiftCooldownRecoverySpeed ← DivineGiftCooldownRecoveryExtra`（额外乘区，「其他」行）；`DoubleChance ← DoubleChance`（并计入 `doubleRawSum` 用于双倍上限与四倍溢出判定）。`CalculateRow` 增 `bool quadConversion`；`CalcOtherPercentRow` 增 `additional` 与可空 `capRegex`。`ShieldCalculator.Calculate(level, list, traitEffects)` 把 `DefenseValueExtra` 作为 `ShieldAffixKind.Extra` 加入；`DpsCalculator.Calculate(..., traitEffects)` 与 `ComputeExtraDamageByElement(..., traitEffects)` 把 `GenericExtraDamage + ExtraDamageOnly + 四倍贡献` 加入全部元素额外乘区。
- **后台计算**：`CalculatorComputationInput` 新增 `HeroTraitSnapshot? HeroTraits`；`CalculatorComputation.Compute` 开头 `HeroTraitEffectBuilder.Build(input.HeroTraits, list, input.Blessings)` 并传入 `ShieldCalculator` / `AffixStatCalculator` / `DpsCalculator`。`CalculatorViewModel` 构造 `CalculatorComputationInput` 时传 `HeroTraitSnapshot.Capture(_state)`。

### 14.2 逐节点口径（当前特性等级 = rank，取 ≤ rank 最高档文本）

| 节点 | 条件与折算 |
| --- | --- |
| `1100001` 众神之伟智（根，基础特性） | 神赐启用 且 `caps.Focus > 0` 且 **实际消耗层数 ≥ 有效聚能上限**（满层）→ 文本「额外 +N% 伤害」进 `GenericExtraDamage`（Lv.1 = +20%，最高 Lv.5 = +52%）；**无暇预言**生效时该神赐增益可额外多叠 1 层（每层数值与根节点当前档位一致，`N × (1 + extraStack)`，同源叠层相加后作为单一额外乘区，如 Lv.1 + 无暇 = 额外 +40%、×1.4；Lv.5 + 无暇 = 额外 +104%、×2.04）。实际消耗层数 = `min(snapshot.DivineGiftConsumedFocusStacks, 当前聚能祝福层数)`：聚能祝福未勾选按 0 层计（`BlessingSnapshot` 为 `null` 的调用沿用配置消耗层数）；因此聚能祝福未勾选或层数低于上限时不满层，不触发。文本含「技能范围」（人造月亮 Lv.5）→ 神赐启用且实际消耗 > 0 时每层 +10% 技能范围 × `min(实际消耗, 5 + 额外叠层)` 进 `SkillRangePercent`（普通百分比；行值 = 100% × (1 + 合计%)）。 |
| `1100011` 真知预言 | 每分配 1 个传奇中型天赋额外 +3% 伤害，上限 8 / 11 / 14 / 17 / 20 个（按档位文本解析 `上限 N 个`）；`min(LegendaryTalentCount, 上限) × 每层%` 进 `GenericExtraDamage`。 |
| `1100012` 启示预言 | 仅当聚能 / 坚韧 / 灵动三祝福**均勾选且层数 ≥ 1** 时取「同时拥有」行「额外 +N% 伤害」进 `GenericExtraDamage`；`〔仅服务端〕` 行（Lv.1）不产生数值。 |
| `1100021` 公正预言 | ① 祝福上限转移：`AdjustBlessingCaps` 令聚能上限 = 基础 4 + `max(三种祝福的上限加成)`（坚韧 / 灵动上限加成的最大值同步给聚能；`ConfigViewModel.RefreshCaps` 与 `MaterializeSegments` 的 `caps` 均使用修正后的 `EffectiveCaps`，满层判定也用它）；② 「额外 -N% 神赐冷却回复速度」（Lv.1 -25% ~ Lv.5 -5%）进 `DivineGiftCooldownRecoveryExtra`（额外乘区）。 |
| `1100022` 庇护预言 | 坚韧与聚能**均勾选**且 `TenacityStacks == FocusStacks ≥ 1` → 每层坚韧额外 +N% 防御值（Lv.1 2% / Lv.2 2.6% / Lv.3 3.3% / Lv.4 4% / Lv.5 5%）× 层数 → `DefenseValueExtra`。**额外防御值等价拆分为 额外护甲 / 额外护盾 / 额外闪避**：同时进入 `Armor`、`Evasion`（`AffixStatCalculator` Extra 乘区）与 `ShieldCalculator` Extra 乘区（三处独立相乘）。 |
| `1100023` 惩戒预言 | 灵动与聚能**均勾选**且 `AgilityStacks == FocusStacks ≥ 1` → ① 伤害幸运：授予幸运状态（`HeroTraitEffects.GrantsDamageLucky = true` + `DamageLuckySource`，由 `DamageLuckResolver` 按 roll 2 次取高期望统一作用于基础点伤，不再直接折算额外伤害乘区）；② 每层灵动额外 +N% 最大伤害（Lv.1 1% / 1.8% / 2.7% / 3.8% / 5%）× 层数，进 `ExtraDamageOnly`（仅额外伤害乘区与秒伤全元素额外乘区，不进通用 `CoreOutput` / `DamageBonus`）。配置页「伤害幸运」因该来源锁定勾选（见第 15 节）。 |
| `1100031` 轮回预言 | 额外 +50% 神赐冷却回复速度 → `DivineGiftCooldownRecoveryExtra`（与公正预言叠乘）；神赐启用且实际消耗 > 0 时，每消耗一层聚能额外 +N% 伤害（Lv.1 5% / Lv.2 6.5% / Lv.3 8% / Lv.4 9.5% / Lv.5 11%，最多叠加 5 层 + 额外叠层）× `min(实际消耗, 上限)` → `GenericExtraDamage`（实际消耗 = `min(神赐配置消耗, 当前聚能祝福层数)`，未勾选聚能祝福按 0 层）。 |
| `1100032` 告别预言 | 神赐启用且实际消耗 > 0 时，每消耗一层聚能 +N% 双倍伤害几率（Lv.1 4% ~ Lv.5 8%，最多叠加 8 次 + 额外叠层）× `min(实际消耗, 上限)` → `DoubleChance`。含「溢出 / 四倍」文本时启用四倍溢出：`doubleRawSum`（装备等双倍合计 + 特性双倍合计）> 100% 时溢出 `o = raw − 100` → 生成额外乘区贡献 `+o%`（相对双倍上限 ×2 的期望：溢出部分由 ×2 变 ×4，期望乘区 `1 + o/100`），`CustomLabel="四倍伤害"`；未溢出或未持有则不生成。`CalcDoubleDamageChance` 的溢出说明同步。 |
| `1100033` 无暇预言 | 「额外叠加一次」→ `extraStack = 1`：① 给轮回 / 告别 / 人造月亮的叠层上限各 +1；② 根节点「满层神赐额外 +N% 伤害」多叠 1 层（每层数值与众神之伟智基础特性当前档位一致，`N × (1 + extraStack)` 作为单一额外乘区，见根节点行）；「±N% 技能效果持续时间」→ `SkillEffectDurationPercent`（普通百分比，「其他」行）。 |

### 14.3 配置项 · 神赐

- 神赐**默认常驻**（`IsDivineGiftEnabled` 默认 `true`）：不按冷却时间折算覆盖率，只决定上述「神赐启用」条件是否成立；关闭时根节点满层伤害、人造月亮、轮回 / 告别叠层伤害与双倍几率不生效，但公正预言冷却惩罚、轮回 +50% 冷却、无暇持续时间仍生效。
- 「本次消耗聚能祝福」层数默认取（修正后的）聚能祝福上限并随上限自动跟随；手动可调低，超过上限立即收敛回写。**特性计算读取实际消耗层数 = `min(神赐配置消耗, 当前聚能祝福层数)`**：聚能祝福未勾选或层数低于上限时按当前层数计（未勾选按 0 层），根节点满层与轮回 / 告别 / 人造月亮叠层均据此计算（`DivineGiftSummaryText` 同步展示截断说明）。
- 「神赐冷却回复速度」新增计算行（「其他」分组，「冷却回复速度」之后）：`CalcAffixStatRow.DivineGiftCooldownRecoverySpeed`、`DetailStatKind.DivineGiftCooldownRecoverySpeed`、`LinkedCalcRowMap` 与「其他」分组链接行（Tooltip 说明来源）；口径为 `(100% + 普通) × Π(1 + 额外%)`，行值 = 实际 − 100%（可为负）。

### 14.4 测试

- `tests/TorchlightBuild.Core.Tests/HeroTraitEffectsTests.cs`（12 项）：神赐默认值与配置通知；默认特性不再泄漏进通用正则；根节点满层条件；真知预言传奇天赋计数与档位封顶；启示预言三祝福条件与服务端行忽略；公正预言上限转移与冷却惩罚；庇护预言层数相等条件与防御值三分拆（护甲 / 闪避 / 护盾）；惩戒预言层数相等条件、授予伤害幸运（`GrantsDamageLucky`、锁定勾选、roll 2 次）与最大伤害额外（额外乘区不再含伤害幸运折算）；轮回 / 告别按消耗叠层、无暇叠层 +1 与持续时间、神赐关闭行为；告别双倍溢出四倍期望（含无告别 / 未溢出对照）；根节点 Lv.5 人造月亮技能范围与无暇 +1；根节点满层额外增伤在无暇预言下多叠 1 层（Lv.1 40% / ×1.4、Lv.5 104% / ×2.04，未满层或关闭神赐不触发）。
- `AffixStatCalculatorTests.ReturnsAllNonSpecialRows_WithEmptyContributionsWhenListEmpty`（非 Special 行数动态统计，当前 39 行）；`ShieldCalculatorTests.ExtraShieldPercent_MultipliesIndependently_NotInPercentTotal` 已按「额外 +15% 防御值进额外乘区」更新。全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 15. 伤害幸运 / 伤害特别幸运 / 暴击幸运（2026-12-27）

### 15.1 口径

- **期望公式（均匀分布，roll k 次取最高）**：`DamageLuckResolver.ExpectedMax(lo, hi, k) = lo + (hi − lo) × k / (k + 1)`；k = 1 即均值、k = 2（伤害幸运）= 下限 + 2/3 × 区间、k = 3（伤害特别幸运）= 下限 + 3/4 × 区间（等价于额外乘区 ×4/3、×3/2 的均匀分布假设；常量 `GameConstants.DamageLuckyRollCount = 2`、`DamageSuperLuckyRollCount = 3`、`CritLuckyRollCount = 2`）。
- **启用方式**：配置项 `BuildState.IsDamageLuckyEnabled`（伤害幸运）/ `IsDamageSuperLuckyEnabled`（伤害特别幸运），默认均 `false`；勾选后**所有基础点伤区间不再取均值**，改按对应元素 roll 次数的 `ExpectedMax` 计算。特别幸运覆盖幸运（roll 3 次）；元素限定的幸运（如「闪电伤害幸运」「对被点燃敌人，闪电伤害幸运」「火焰伤害幸运」）只作用于对应元素。
- **作用位置**：`BasicFlatDamageCalculator` 面板基础点伤（技能面板 `造成 lo-hi 法术X伤害`）、武器固有物理区间、武器局部「该装备附加 lo-hi 点X伤害」、全局「攻击/法术/攻击和法术附加 lo-hi 点X伤害」；明细来源行与 `BuildFormulaHint` 标注「N 次幸运期望」/「均值」。
- **暴击幸运**：`DamageLuckState.CritLucky` 生效时，`AffixStatCalculator.CalcSpellCritChance` / `CalcAttackCritChance` 把基础暴击率 p（百分点）按 `DamageLuckResolver.ApplyCritLuckyPercent(p) = (1 − (1 − p/100)²) × 100` 折算后作为最终暴击率，并参与秒伤暴击期望与 `DpsCalculator` 公式提示；「暴击幸运」不锁定伤害幸运。
- **条件型特别幸运**：「拥有伤害幸运时，…使击中伤害非常幸运」在已拥有伤害幸运（配置项勾选伤害幸运 / 特别幸运，或任意外部幸运来源）时生效为全元素 roll 3 次，并锁定「伤害特别幸运」。
- **识别规则（`DamageLuckResolver`）**：扫描 `BuildAffixList` 全部非特性分组（装备 / 天赋 / 记忆 / 神格 / 契灵 / 宿命 / 棱镜 / 技能激发光环等，按 `\n` 拆行）+ 英雄特性（`HeroTraitEffects.GrantsDamageLucky` / `GrantsDamageSuperLucky`，跳过特性分组避免通用正则误读）+ 当前所选主动技能及其挂载辅助技能文本（`BuildState.SelectedCalculatorSkillId/Row`，由 `CalculatorViewModel` 写入并通过 `BuildState.SelectedCalculatorSkillPropertyName` 通知配置页）。
  - 含「伤害幸运」→ roll 2；含「非常幸运 / 特别幸运 / 超级幸运」→ roll 3；含「拥有伤害幸运」的特别幸运句 → 条件型；「暴击幸运」按 `/ ， ；` 分句，仅召唤物 / 魔灵归属句跳过（复合行「暴击幸运 / 召唤物暴击幸运 / …」自身仍生效）；「格挡幸运」不建模。
  - 排除：「受到…」「影响」（如「也会影响被辅助技能…」「受伤害幸运影响」）、「随机触发…」、「友军…」、纯召唤物归属（含「召唤物」且不含「你与」）。
  - 配置项勾选不视为外部来源，不触发锁定（避免自己锁定自己）。
- **配置页锁定勾选（`ConfigViewModel` + `ConfigView` 左卡新增「伤害幸运 / 伤害特别幸运」区块，位于神赐下方）**：
  - `EnableDamageLuck` = `BuildState.IsDamageLuckyEnabled || DamageLuckLocked`；`EnableDamageSuperLucky` 同理；`CanEditDamageLuck` / `CanEditDamageSuperLucky` 绑定 `CheckBox.IsEnabled`（锁定后不可取消，setter 也会拦截并通知 UI 回写）。
  - 锁定来源：伤害幸运 = 任一外部伤害幸运来源（特性赐予 / 限定或全局伤害幸运词缀文本 / 当前技能或辅助技能文本）；特别幸运 = 任一直接特别幸运来源，或条件型特别幸运在当前已拥有伤害幸运（外部来源或手动勾选伤害幸运）时生效。
  - `RefreshLuckLock` 解析时把配置项按 `false` 处理（只看外部来源），并传入 `BlessingSnapshot.Capture(_state)`（使惩戒预言按灵动 / 聚能层数条件授予伤害幸运时能锁定）；订阅 `Memories / HeroTraits / Equipment / Talents / Skills` 变更（`RefreshCaps` 后调用）与 `SelectedCalculatorSkillPropertyName`、`ConfigurationPropertyName`（仅当伤害幸运开关或三种祝福勾选 / 层数变化时重算，避免每次输入都重建词缀列表）；ToolTip 与摘要列出来源文本。
- **工具提示**：`DamageLuckState.DescribeRolls()` 输出「物理 1 次 / 火焰 2 次 / …」；基础点伤 `BuildFormulaHint`、秒伤 `DpsResult.FormulaHint` 命中幸运时追加 roll 次数与折算说明。

### 15.2 测试

- `tests/TorchlightBuild.Core.Tests/DamageLuckTests.cs`（10 项）：期望与暴击幸运公式；配置项驱动基础点伤改为 roll 2 / roll 3 期望（面板 + 附加点伤 + 来源行文案 + 公式提示）；元素限定幸运；特别幸运覆盖普通幸运与纯召唤物忽略；条件型特别幸运（仅挂词缀未生效 / 外部幸运生效 / 手动幸运生效 / 手动特别幸运 roll 3）；暴击幸运折算与复合行分句；武器基础与攻击附加点伤幸运期望；排除文本；`CalculatorComputation` 端到端传入配置项；`BuildState` 配置开关默认值与通知。
- `HeroTraitEffectsTests.Punishment_EqualityCondition_GrantsDamageLuckyAndAddsMaxDamageExtra` 已按「惩戒预言授予幸运状态、不再直接折算额外乘区」更新；当前全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 16. 麻痹机制（2026-12-27）

### 16.1 口径

- **状态与配置**：怪物被麻痹（`BuildState.IsMonsterParalyzed`，默认 `false`）+ 麻痹层数（`BuildState.MonsterParalysisStacks`，默认 10，setter 夹在 1–10 层）。静态计算取当前层数快照，不模拟「闪电击中概率施加麻痹」「单次击中造成最大护盾与生命之和的 10% 伤害补 1 层」「默认 2 秒逐层独立计时」等战斗时间轴过程。
- **数值**：每层使敌人受到的闪电伤害额外 `+5% × 实际麻痹效果 ÷ 100`（基础每层 5%，常量 `GameConstants.ParalysisExtraLightningDamagePercentPerStack = 5`、`MaxParalysisStacks = 10`、`DefaultParalysisStacks = 10`、`ParalysisDurationSeconds = 2`）；总增伤 = 每层 × 层数（线性相加，上限 10 层）；`ParalysisSnapshot.Build(isActive, stacks, effectPercent)` 输出 `Stacks / EffectPercent / PerStackPercent / ExtraDamagePercent / Factor = 1 + ExtraDamagePercent ÷ 100`，未勾选或 0 层时 `Factor = 1`。
- **麻痹效果词缀**：新增计算行 `CalcAffixStatRow.ParalysisEffect`（「其他」分组），复用 `CalcOtherPercentRow`：`实际麻痹效果 = (100% + 通用麻痹效果普通提高%) × Π(1 + 额外麻痹效果% ÷ 100)`，行值 = 实际 − 100%（净增益）；仅匹配通用「麻痹效果」文本（区间取上限 × 天赋点数），排除受击 / 条件 / 技能专属 / 范围光环文本（如「受到麻痹效果」「如果最近消耗过灵动祝福」「闪电伤害暴击时」「猫猫灵影 / 艾瑞卡」「范围内」「每有…移动速度」「基础效果转换为」）。
- **作用位置**：`DpsCalculator.Calculate` 新增可选参数 `ParalysisSnapshot? paralysis`，逐元素循环对闪电元素（`BasicFlatElements.Lightning`）乘 `ParalysisFactor = paralysis.Factor`（与冰结增伤、额外乘区、承伤系数、暴击期望相乘），其他元素 `×1`；`DpsElementResult.ParalysisFactor = 1`、`DpsResult.Paralysis` 记录快照。`CalculatorComputationInput` 末尾新增 `IsMonsterParalyzed` / `MonsterParalysisStacks`，`Compute` 以 `100 + stats[ParalysisEffect].ResultValue` 构造快照并传入 `DpsCalculator`（形成 `× 麻痹增伤（仅闪电）`）。公式提示、秒伤行 ToolTip、秒伤明细结果副文本 / 逐元素 ToolTip / 来源列表（「配置项 · 麻痹增伤」+ 麻痹效果词缀）均展示层数、每层数值与乘区。
- **配置页**（右卡「怪物属性」，「怪物被冰结」下方新增「怪物被麻痹」块）：`CheckBox IsMonsterParalyzed` + 层数输入 `MonsterParalysisStacksText`（宽 46，未勾选禁用；默认 10，输入低于 1 或超过 10 立即收敛回写，失焦调用 `FormatInputTexts()` 恢复）+ 「/ 10 层（上限）」+ 摘要 `MonsterParalysisSummaryText`（层数 × 每层 = 额外闪电视作增伤与乘区，含实际麻痹效果）；`ConfigViewModel.RefreshParalysisEffect()` 在词缀列表变化时缓存 `CalcAffixStatRow.ParalysisEffect` 净增益。

### 16.2 测试

- `tests/TorchlightBuild.Core.Tests/ParalysisTests.cs`（5 项）：`ParalysisSnapshot` 公式 / 10 层封顶 / 未勾选 ×1；`ParalysisEffect` 行净增益与额外乘区、区间取上限；条件 / 技能 / 范围 / 受击文本排除；端到端 `CalculatorComputation`（物理 + 闪电双元素）仅闪电乘麻痹因子、层数缩放、总秒伤增量、快照与公式提示；`BuildState` 默认值 / 层数夹取 / 配置通知。
- `AffixStatCalculatorTests.ReturnsAllNonSpecialRows_WithEmptyContributionsWhenListEmpty` 已改为动态统计非 Special 行数（新增投射物速度/穿透/弹射后不再硬编码 36）；全量测试 **894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 17. 技能等级额外增伤（2026-12-27）

### 17.1 口径

- **技能等级来源**：实际等级 = 技能页所选面板等级（`SkillLoadout`：默认 20；主动收录 1–21、辅助 / 被动 1–40）+ 词缀列表（装备 / 天赋 / 追忆 / 技能 / 神格 / 契灵 / 宿命 / 异度棱镜；跳过英雄特性组）中匹配该技能的「+N XX技能等级」合计（保留正负号，区间取上限，天赋节点按 `TierBadge`「N/M 点」放大 N 倍）；实际等级夹在 1 ~ `GameConstants.MaxEffectiveSkillLevel = 100`。
- **识别规则**（`Core/Calculation/SkillLevelBonus.cs`）：整段（按 `\n` 与「 / 」拆分）匹配 `+N 类别技能等级`、`+(a-b) 类别技能等级`、`(-a--b) 类别技能等级`；带条件 / 说明前缀的词缀行（「每 +1 法术技能等级，…」「没有护盾时，-5 光环技能等级」「如果最近…」「满魔时，每封印…」等）不匹配整行；「对应元素的技能等级」等未知类别忽略。
- **类别匹配**（`SkillLevelResolver.Matches`）：`全部` 匹配所有技能；`主动 / 被动 / 辅助` 按 `Skill.Kind`；`攻击 / 法术 / 火焰 / 冰冷 / 闪电 / 物理 / 腐蚀 / 投射物 / 近战 / 激发 / 贯注 / 防护 / 位移 / 持续 / 射线 / 地面 / 光环 / 魔灵 / 智械 / 召唤` 按技能 `Tags`；`核心` = 主动技能且位于主动第 1 栏（`isCoreSkill`，官方「核心技能」定义，见 29 节；不再按魔灵基础/强化/终极标签判定）；`召唤召唤物的` = 非辅助且带「召唤」标签或 `MinionSkills` 非空；`攻击投射物 / 法术投射物 / 直射投射物` = 对应标签 +「投射物」组合。
- **数据取值**：`DataLevel = clamp(实际等级, 1, Skill.MaxLevel)`。基础伤害与词缀效果按数据等级取（主动收录 1–21 级，21 级伤害倍率与 20 级相同 → 超过 20 级基础伤害与召唤物基础伤害不再变化）；`CalculatorComputation.Compute` 计算一次 `SkillLevelResolver.CollectSources(list)` 后，把选中的主动技能与挂载辅助技能分别 `Resolve` 出实际等级，传给 `BasicFlatDamageCalculator` / `AffixStatCalculator` / `SkillShotProfileResolver` / `DamageLuckResolver`（`TextAt` 内部夹到收录上限）。`BuildAffixListBuilder.BuildSkillGroups` 按实际等级取激发 / 光环技能文本（技能组在其余分组构建完成后插入到天赋之后、神格之前）。
- **额外增伤**：实际等级超过 20 时逐级叠乘：21–30 级每级 ×1.10，31 级及以上每级 ×1.08；`SkillLevelResolver.ExtraDamageFactorFor(level) = 1.10^min(max(level−20, 0), 10) × 1.08^max(level−30, 0)`（常量 `GameConstants.SkillLevelBaseCap = 20`、`SkillLevelTier1Max = 30`、`SkillLevelTier1ExtraPerLevel = 0.10`、`SkillLevelTier2ExtraPerLevel = 0.08`）。独立乘区作用于当前所选技能的全部元素秒伤（`DpsCalculator` 新增可选参数 `skillLevels`，逐元素乘 `skillLevelFactor`），代表该技能及其召唤的召唤物同享（召唤物 DPS 计算仍为占位）。
- **接入与展示**：`DpsResult.SkillLevel` 保存 `SkillLevelSnapshot`（`SkillName / BaseLevel / BonusLevel / EffectiveLevel / DataLevel / Tier1Levels / Tier2Levels / ExtraDamageFactor / Sources`，`Describe()` 输出等级与叠乘说明），`DpsCalculator` 公式提示追加「技能等级：实际 Lv.X（面板 Lv.A + 词缀 N 级）…」。`DamageLuckResolver.CollectExtraTextLines(state, list)` 按实际等级取技能与辅助文本。计算页技能下拉显示「实际 Lv.X = 面板 Lv.A + N 级」；秒伤行 ToolTip、秒伤明细结果副文本、逐元素 ToolTip 显示额外增伤倍率；来源列表新增技能等级加成来源与「实际等级与额外增伤」汇总条目。
- **未建模**：「掉落技能」自带的额外等级按词缀加成等价处理；召唤物 DPS 计算仍占位（额外增伤说明中注明召唤物同享）。

### 17.2 测试

- `tests/TorchlightBuild.Core.Tests/SkillLevelBonusTests.cs`（6 项）：额外增伤公式逐级叠乘（21 / 25 / 30 / 31 / 35 与两段级数）；技能标签匹配、区间取上限、来源累加（跃击 31 级、烈焰挥舞 29 级、狂猛 23 级）；天赋点数放大与条件文本 / 未知类别排除、复合词缀辅助等级；负加成与等级夹取（1 ~ 100）；端到端 `CalculatorComputation`（五彩魔矢面板 20 + 词缀 +5 → 25 级：数据按 21 级取、基础点伤与 21 级一致、秒伤 ×1.10^5、公式提示）；被动光环「狂猛」按实际等级取 25 级文本。
- 全量测试 **713→733→739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 18. 影袭 · 幻影（2026-12-27）

### 18.1 口径

- **影袭技能**：`Skill.HasTag("影袭")` 的主动技能：双重突刺、碎冰刺击、凋零刺击、雷光刺击。非影袭技能不适用幻影（词缀列表中的幻影词缀不计入）。
- **本体与幻影**（用户确认）：影袭技能释放时本体正常造成 1 次完整伤害；每个幻影各攻击索敌范围内一个敌人 1 次，使用与玩家相同的攻击技能、伤害与玩家一样。初始幻影数量恒为 0（`GameConstants.PhantomInitialCount`），仅由词缀 / 辅助 / 技能自身增加。
- **同目标衰减**：多个幻影同时击中同一敌人时，第 1 个幻影 100%，其余每个额外 −70%（×0.30；`GameConstants.PhantomSameTargetPenaltyPercent = 70`、`GameConstants.PhantomSubsequentDamageFactor = 0.30`；固定比例、不逐次累乘；本体不参与衰减）。单目标总倍率 = `1 + D × E`：D = 幻影伤害倍率，E = 同目标等效幻影命中次数（固定 N 个时 N≥1 → `1 + 0.30 × (N−1)`，N=0 → 0）。多目标分散无衰减，当前单目标 DPS 按同目标衰减计。
- **额外幻影伤害**：`D = Π(1 + 额外幻影伤害% ÷ 100)`（含负值，如 −5% → ×0.95），独立乘区，仅作用于幻影部分、不影响本体；现有通用额外伤害筛选已把「幻影」排除，不会重复计入。
- **概率来源按期望值折算**：`使用影袭技能时，有 33% 几率 +3 / +4 幻影数量`（传说项链·渎影）按期望计入；固定幻影为 0 时对「触发 / 未触发」分布求 `E[g(N)]`（如仅 33% +3：期望数量 0.99、等效命中 `0.33 × (1+0.30×2) = 0.528`、总倍率 ×1.528），固定 N≥1 时退化为线性 `g(N + Σp·k)`。
- **凋零刺击满层**（用户确认默认按满 5 层）：技能文本「最多叠加5层」「每层增益使该技能额外 +3% 腐蚀伤害（叠乘）」「增益层数达到上限时，+1 幻影数量」→ 固定 +1 幻影数量；腐蚀伤害额外乘以 `1.03^5 = 1.1593`（仅腐蚀元素，`DpsElementResult.SelfBuffFactor`）。
- **文本识别**（`Core/Calculation/PhantomProfile.cs`）：
  - 词缀列表（跳过英雄特性分组；按 `\n` 与「 / 」拆段）：整行 `+N 幻影数量`（固定相加，天赋点数按 TierBadge「N/M 点」放大）；整行 `使用影袭技能时，有 P% 几率 +N 幻影数量`（概率期望）；整行 `额外 ±X% 幻影伤害`（区间取上限）。
  - 已挂载辅助技能文本：整行 `被辅助技能 +N 幻影数量`（惑影重重，全等级 +2）。
  - 所选技能自身文本：满层增益行与每层增益行。
  - 带前缀的条件行（`范围内的所有传奇中型天赋还获得：额外 +6% / 10.5% 幻影伤害`）、条件型 `增益层数达到上限时，+1 幻影数量`（作为词缀列表行时）、`幻影击中敌人时，X% 几率 +Y% 攻击速度`、`±X% 幻影索敌范围`、`影袭技能范围` 等不计入。
- **本轮先不建模**：异度棱镜「范围内的所有传奇中型天赋还获得：额外 +6% / 10.5% 幻影伤害」、乱影匕首「幻影击中敌人时几率 +攻击速度」、冥王神格「放逐：影袭」（释放攻击位移技能后额外 +5% 影袭技能伤害 / 触发 2 次核心影袭技能）、冲锋战吼「每影响一个敌人影袭技能额外 +4.95% 伤害」、双生天命幽灵蜂的索敌 / 技能范围（范围不影响单目标 DPS）、破碎日环占位文本。
- **接入**：`CalculatorComputation.Compute` 解析一次 `PhantomSnapshot`（`IsPhantomSkill / DeterministicPhantomCount / ExpectedProcPhantomCount / ExpectedPhantomCount / EffectivePhantomHits / PhantomDamagePercent / PhantomDamageFactor / SingleTargetFactor / Sources / SelfBuffStacks / SelfBuffCorrosionExtraPercentPerStack / SelfBuffCorrosionFactor`），传给 `DpsCalculator.Calculate`（逐元素 `× SingleTargetFactor`，腐蚀元素额外 `× SelfBuffCorrosionFactor`），`DpsResult.Phantom` 回传，`DpsElementResult.PhantomFactor / SelfBuffFactor` 记录；公式提示、秒伤行 ToolTip、明细结果副文本、逐元素 ToolTip 与来源列表（各「影袭 · 幻影」来源行、影袭幻影倍率汇总行、凋零刺击满层增益行；非影袭技能不展示）均已接入。未新增计算行。

### 18.2 测试

- `tests/TorchlightBuild.Core.Tests/PhantomTests.cs`（6 项）：0 幻影仅本体与非影袭技能返回 `None`；固定数量相加（含多行装备词缀、双空格、负额外伤害、条件 / 范围 / 攻速行排除）与同目标衰减（N=4 → E=1.9，D=1.33 → ×3.527）；概率期望（仅 33% +3 → 0.528 等效命中、固定 2 + 33% +4 → g(3.32)）；辅助惑影重重 +2 与凋零刺击满 5 层（+1 幻影、×1.03^5 腐蚀）；端到端 `CalculatorComputation`（雷光刺击 +2 幻影 / +40% 幻影伤害 → 倍率 2.82、非影袭跃击不变、公式提示）；凋零刺击满层仅腐蚀元素吃 ×1.03^5、全部元素吃幻影 ×2。
- 全量测试 **733→739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 19. 光环效果对光环技能的加成（2026-12-27）

### 19.1 口径

- **检查结论**：此前「光环效果」只作为「其他」分组的一行展示（`CalcAffixStatRow.AuraEffect`），没有被任何计算消费——技能页携带的被动光环技能效果行按技能原文原样进入词缀列表，**不享受光环效果加成**。本轮已接入。
- **通用光环效果**：`实际通用光环效果 = (100% + 通用普通提高% 合计) × Π(1 + 额外光环效果% ÷ 100)`（行值 = 实际 − 100；`AffixStatCalculator.CalculateAuraEffect` 为同一口径的轻量解析，不叠加祝福 / 特性）。专属「X% 技能名光环效果」仍不计入该行（保持原口径）。
- **专属光环效果**：`X% 技能名光环效果`（如 `+(20-30)% 暴虐光环效果`、`+120% 狂猛光环效果`、`+(120-140)% 腐蚀增幅光环效果`）按普通提高并入同名光环技能：区间取上限、天赋节点按 TierBadge「N/M 点」放大、跳过含「不受 / 该技能 / 被辅助技能 / 几率 / 上限 / 每 / 时，/ 否则」的行；仅匹配完整技能名（「狂猛」不作用于「精密 狂猛」）。
- **每个光环技能的实际光环效果**：`实际 = (100 + 通用普通 + 该技能专属普通) × 通用额外乘区 = 通用实际 + 专属普通 × 通用额外乘区`；倍数 = 实际 ÷ 100。例：通用 `+50% 光环效果` + `额外 +50% 光环效果`（通用实际 225%）+ 专属 `+120% 狂猛光环效果` → 狂猛 (100+50+120)×1.5 = 405%（×4.05），疾速仍 225%（×2.25）。
- **效果数值放大**：仅技能页携带的被动光环技能生效；按倍数放大效果行中的百分比数值与带效果标签的固定值（生命 / 魔力每秒自然回复、每秒施加加剧值、最大护盾、护甲值、闪避值），保留原符号与最多两位小数（四舍五入 AwayFromZero）。含「光环效果」或「不受光环效果影响」的行原样保留（如 `+25% 召唤物侵略性（不受光环效果影响）`、`每层增益使该技能额外 2.5% 光环效果…`）；条件参数（`10 米`、`8 个`、`4 秒`、`40 次`、`5 层`）不放大。放大后的文本写回 `BuildAffixLine.Text`，后续全部计算（Dps / 属性 / 来源明细 / 右侧词缀总览）自动按放大后的数值生效；**激发技能不享受光环效果**。
- **展示**：光环技能分组副标题追加 `· 实际光环效果 103%（效果数值 ×1.03）`；词缀总览与来源明细显示放大后的效果数值。
- **接入**（`Core/Calculation/AuraEffectBonus.cs`）：`AuraEffectModifier`、`AuraEffectBonus.CollectSpecific / SumForSkill / ResolveActualPercent / ResolveFactor / ScaleText`；`AffixStatCalculator.CalculateAuraEffect`；`BuildAffixListBuilder.BuildSkillGroups` 以「不含技能组的词缀列表」为 basis 读取通用与专属光环效果，逐个光环技能计算实际光环效果并缩放效果行。未新增计算行。
- **未建模（已知边界）**：
  - 辅助技能「光环增幅 / 无私 / 自私 / 多则能成 / 律己 / 全神贯注 / 遇强则强 / 人多势众」的 `被辅助技能 ±X% 光环效果` 已接入：`SupportDamageResolver.ResolveAuraSupportEffect` 只读取挂在该光环槽位的辅助，普通并入 `specificPercent`、额外独立乘区放大该光环自身（见 29 节；条件型光环辅助如多则能成 / 遇强则强 / 人多势众当前按词面数值直接计入，不做层数/敌我条件折算）；
  - 传奇「独行者之靴」的 `你拥有 20 级精密 XX 光环` 不生成光环技能效果行（未解析为技能），不享受；
  - 条件性光环效果行（`周围至少有 1 个敌人时， +30% 光环效果`、`每 +1% 魔力封印补偿, +1% 光环效果`、`被 (3-4) 个或以上的光环影响时，+(38-45)% 光环效果` 等）沿用原口径不计入通用 / 专属光环效果；
  - 暴虐「每层增益使该技能额外 2.5% 光环效果」为叠层条件且数据标注不受光环效果影响，不建模。

### 19.2 测试

- `tests/TorchlightBuild.Core.Tests/AuraEffectBonusTests.cs`（4 项）：`ScaleText` 缩放百分比 / 固定值并保留条件参数与空格、跳过「不受光环效果影响 / 光环效果」行、系数 1 不改写；`CollectSpecific` 收集专属词缀（区间上限、天赋点数放大、负值、跳过通用与条件、仅匹配完整技能名）且通用行仍只统计通用词缀；`ResolveActualPercent`（通用 +50% 与额外 +50% → 225%；再叠加专属 +120% → (100+50+120)×1.5 = 405%）；端到端 `BuildAffixListBuilder`（宿命 +3% 光环效果 → 武器增幅 / 激进号令 `+35%` 变 `+36.05%`、`+25% 召唤物侵略性（不受光环效果影响）` 原样、副标题含 `实际光环效果 103%` 与 `×1.03`、额外伤害加成词缀贡献 36.05）。
- 全量测试 **739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 20. 英雄特性实现状态标记（2026-12-27）

### 20.1 口径

- 需求：选择英雄特性弹窗里，给所有特性打上实现状态标记——目前「狂人 雷恩 · 怒火」（`Anger`，狂人1）、「圣枪 卡里诺 · 荣光游侠」（`Ranger_of_Glory`，枪1）、「圣枪 卡里诺 · 至暗掠影」（`Lethal_Flash`，枪2）、「圣枪 卡里诺 · 战火狂徒」（`Zealot_of_War`，枪3）、「猫眼 艾瑞卡 · 疾风追猎」（`Wind_Stalker`，猫1）、「狂人 雷恩 · 怒影」（`Seething_Silhouette`，狂人2）与「神谕者 希雅 · 众神之伟智」（`Wisdom_of_The_Gods`）标记为「已完成」，其余 22 个英雄特性全部标记为「未实现」。
- 判定集中在新文件 `Core/Heroes/HeroImplementation.cs`：`ImplementedHeroIds`（`IReadOnlySet<string>`，精确 Ordinal 匹配）= `Anger`、`Lethal_Flash`、`Ranger_of_Glory`、`Seething_Silhouette`、`Wind_Stalker`、`Wisdom_of_The_Gods`、`Zealot_of_War`；`IsImplemented(string? heroId)`（null / 空 / 未知 id 均 false，区分大小写）、`IsImplemented(Hero)`、`LabelFor(Hero)`（`已完成` / `未实现`）。后续某英雄特性做完计算，把 id 加入集合即可自动变为「已完成」，无需改界面。
- 界面：`HeroOptionViewModel` 新增 `IsImplemented` / `ImplementationLabel`；选择英雄特性弹窗卡片标题（如「狂 1」「月 I」）右侧加状态小徽标——已完成为绿色（`Brush.Success` + 深绿底 `#153326`），未实现为灰色（`Brush.TextMuted` + 灰底 `#1C2635`）；卡片 ToolTip 追加 `· {已完成 / 未实现}`。当前选中的 ✔ 角标不变，与状态徽标互不影响。
- 仅在选择英雄特性处体现；角色页特性详情、节点图、计算等其它区域不做标记。

### 20.2 测试

- `tests/TorchlightBuild.Core.Tests/HeroImplementationTests.cs`（3 项，2026-12-30 时空流逝登记后同步）：已实现集合恰为 `Anger`、`Lethal_Flash`、`Ranger_of_Glory`、`Seething_Silhouette`、`Spacetime_Elapse`、`Wind_Stalker`、`Wisdom_of_The_Gods` 与 `Zealot_of_War`（排序后）且都存在、八者标签为「已完成」；其余 20 个英雄全部「未实现」；null / 空 / 未知 id / 大小写不同（`anger`）均为未实现。
- 全量测试 **739→743→894 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 21. 「每有 1 层祝福」类条件词缀统一结算（2026-12-27）

### 21.1 口径

- 需求：`每有 1 层聚能祝福，额外 +(13–14)% 冰冷伤害` 这类「每有 1 层 X 祝福，获得词缀效果」的词缀，必须按所勾选祝福的**当前层数**放大；此前只有 `AffixStatCalculator` 走 `BlessingSegmentEvaluator`（`MaterializeSegments` 的 `StackScale`），基础点伤、抗性、穿透等自行遍历词缀文本的解析器完全未接入条件与层数放大。
- 统一入口：`BlessingSegmentEvaluator.ResolveCaps(BuildAffixList, BlessingSnapshot?, HeroTraitEffects? = null)` —— 勾选任意祝福时返回有效层数上限（优先 `traitEffects.EffectiveCaps`，否则 `ComputeCaps(list)`），未勾选任何祝福时返回 `null`（不做条件过滤与层数放大，原文本常驻计一次）。各解析器对每个换行分段调用 `TryEvaluate(segment, blessings, caps, out stackScale)`：返回 `false` 整段跳过（0 层 / 阈值不满足 / 未达上限条件），返回 `true` 时数值 × `stackScale`（「每有 / 每拥有 1 层 X 祝福」= `min(当前层数, 上限 N 层/次)`；「每 1 层」「每有1层」去空格写法同样匹配）。
- 接入范围：
  - `AffixStatCalculator`（原有）：通用 / 攻击 / 法术 / 元素**额外**伤害、法术 / 攻击暴击伤害、暴击值（百分比）、双倍伤害几率、护甲 / 闪避 / 力量等属性、技能范围、技能效果持续时间、冰结 / 麻痹效果、投射物数量等全部走 `MaterializeSegments` 的行。
  - `BasicFlatDamageCalculator`（本次新增 `blessings` / `traitEffects` 可选参数，状态重载与 `CalculatorComputation` / `BurstSkillCalculator` 传入）：`攻击和法术附加 X - Y 火焰伤害` 等附加点伤（均值 × 层数）、`+(15-20)% 火焰伤害，最多叠加 6 层` 等元素普通增伤（× `min(层数, 上限)`）、`+(4-6)% 元素伤害` 普通增伤（作用于火 / 冰 / 电）、输出伤害转化比例（× 层数）。
  - `ResistanceCalculator.Calculate(int level, BuildAffixList, BlessingSnapshot? = null)`：`每有 1 层坚韧祝福， 1.5% 元素抗性和腐蚀抗性，最多叠加 18 层` 等抗性 / 抗性上限词缀 × 层数（带 `最多叠加 N 层` 截断）；`CalculatorComputation` 传 `input.Blessings`。
  - `MonsterMitigationCalculator.Calculate(BuildAffixList, armor, resistance, BlessingSnapshot? = null)`：`每有 1 层灵动祝福，伤害穿透 1% 元素抗性` 等穿透词缀 × 层数；`CalculatorComputation` 传 `input.Blessings`。
- `BasicFlatDamageCalculator` 同时补齐两处文本格式：① 附加点伤 `点` 字可省略（`攻击和法术附加 (7-8) - (9-10) 火焰伤害` → 端点均值 `(7.5 + 9.5) / 2 = 8.5`）；② `元素普通伤害加成` 支持 `元素伤害` 标签（非「额外」，作用于火 / 冰 / 电；`额外 …% 元素伤害` 仍只走额外乘区）。
- 未勾选对应祝福时行为不变：`每有 1 层 X 祝福` 词缀按原文本常驻计 1 次（既有口径与测试保留）。
- 仍未建模的同类词缀（机制本身未支持，非层数放大问题）：生命自然回复速度 / 每秒自然回复生命、点燃几率、每秒施加加剧值、冰冻状态持续时间与抗击退等控制时长、`每有 1 层 X 祝福` 的承伤转化（`受到` 转换不计入输出）。

### 21.2 测试

- `tests/TorchlightBuild.Core.Tests/BlessingPerStackAffixTests.cs`（6 项）：用户示例 `每有 1 层聚能祝福，额外 +(13-14)% 冰冷伤害` 5 层 → 冰冷额外 ×1.70（含聚能基础 ×1.25）、0 层跳过、未勾选原样 +14%；附加点伤 `(7-8) - (9-10)` 5 层 → 8.5 × 5 = 42.5 且 0 层 / 未勾选行为；`+(15-20)% 火焰伤害，最多叠加 6 层` 5 层 / 10 层截断 6 层 / 0 层，`+(4-6)% 元素伤害` 3 层 → 火冰电各 +15%；抗性 `1.5% 元素抗性和腐蚀抗性，最多叠加 18 层` 4 层 +6 / 30 层截断 +27 / 0 层 / 未勾选 +1.5；`伤害穿透 1% 元素抗性` 4 层 → 火冰电各穿透 4%、0 层 0、未勾选 1%；`每有1层灵动祝福， -24% 暴击值，最多叠加 4 次` 5 层截断 −96%。
- 全量测试 **894 项**（Debug / Release 全部通过，`dotnet build` 0 警告 0 错误）。

## 22. 计算页：爆裂并入「选择技能」（仅狂人1，2026-12-28）

### 22.1 口径与实现

- 需求：计算页不再单独列「特殊技能」下拉；选择英雄特性为狂人1（狂人 雷恩 · 怒火，`SpecialSkillDatabase.BurstHeroId = "Anger"`）时，爆裂默认出现在「选择技能」下拉选项里。
- `SpecialSkillDatabase.ForHero(heroId)`：仅 `Anger` 返回 `[Burst]`，其他英雄 / null 返回空；`CalculatorSkillOptionViewModel` 新增 `SpecialSkill` / `IsSpecialSkill`，特殊技能行号固定 `-1`（不占技能栏位）、面板等级 20、类型「特殊技能」，显示格式 `爆裂（特殊技能 · Lv.20 · 怒火）` / 带等级加成时 `实际 Lv.X = 面板 Lv.20 + N · 怒火`。
- `CalculatorViewModel.ResolveSkillSelection` 在主动技能列表后追加 `ForHero(heroId)` 选项；`RunRefreshAsync` 将选中爆裂映射为 `SpecialSkillDefinition.ToSkillView()` + `SelectedSkillLevel = 20`，向 `CalculatorComputation` 传入 `SelectedSkill = 爆裂视图` 与 `SpecialSkill = Burst`；普通技能仍按原逻辑。选中爆裂时不再读取技能栏辅助（行号 -1）。
- 输出：选中爆裂时主「秒伤」显示 **爆裂 DPS = 单次期望伤害 × 触发频率**（`BurstSkillCalculator` 结果），ToolTip / 明细四卡改按爆裂口径展示（爆裂基础伤害 / 触发频率 / 单次伤害乘区 / 秒伤）并列出爆裂等级 / 伤害 / 冷却 / 范围 / 怒气来源；击中分组追加爆裂技能等级 / 单次期望伤害 / 冷却 / 触发频率 / DPS / 范围 / 怒气收支行。`BurstSkillCalculator` 在选中爆裂时以爆裂自身（攻击标签）作为主技能判定，攻击速度来自武器，仅在暴气状态下由攻击命中触发。
- 清理：删除 `CalculatorViewModel.SpecialSkillOptions` / `SelectedSpecialSkill`、`CalculatorSpecialSkillOptionViewModel` 与 `CalculatorView.xaml` 的「特殊技能」列；移除 `BuildState.SelectedSpecialSkillId` 及其 BD 导出 / 导入字段（旧配置 JSON 中多余字段由反序列化忽略）。
- 界面：`CalculatorView` 技能区列宽由 `* / 170 / Auto / 172` 改为 `* / Auto / 172`，选择技能提示补充「选择狂人1（怒火）时爆裂会默认出现在此下拉中」。

### 22.2 测试

- `AngerTraitTests.Burst_AvailableInSkillSelection_OnlyForAngerHero`：`SpecialSkillDatabase.ForHero("Anger")` 返回爆裂，默认英雄 / null 为空。
- `AngerTraitTests.CalculatorComputation_BurstSelectedAsSkill_ComputesBurstWithSkillLevelBonus`：以爆裂作为 `SelectedSkill` 传入完整计算（狂人1 + +5 攻击技能等级），`result.Burst.SkillLevel = 25`、技能等级乘区 ×1.10^5、单次期望 / 触发频率 / DPS > 0、`BurstSkillLevel` 行 = 25。
- `BuildDataTransfer_RoundTrips_AngerRage_AndFourthMemory` 去掉已删除的特殊技能字段断言。
- 全量测试 **894 项**；合并远端（追忆复苏 / 药香师特性等）后全量 **894 项**（Debug / Release 全部通过，`dotnet build` 0 警告 0 错误）。

## 全局 ToolTip 悬浮延迟（2026-12-28）

- 全应用 ToolTip 默认弹出延迟由 WPF 默认 **1000ms** 改为 **500ms**：`App` 构造函数中 `ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(App.ToolTipInitialShowDelayMs))`（`App.ToolTipInitialShowDelayMs = 500`），对所有未显式设置的「挂 ToolTip 的元素」生效。
- `ToolTipService.InitialShowDelay` 由 `PopupControlService.BeginShowToolTip → GetInitialShowDelay(owner)` 按**挂着 ToolTip 的元素**读取，在 `ToolTip` 样式里设置附加属性无效：`SkillView.xaml` 本地 ToolTip 样式里原先的 `InitialShowDelay=250` / `ShowDuration=60000` 两个无效 setter 已删除（技能页提示现走全局 500ms）。天赋页显式写在元素上的 `InitialShowDelay`（180 / 200 / 250ms）仍优先于全局默认值。
- 其余默认值不变：`BetweenShowDelay = 100ms`（上一个提示收起后 100ms 内移到另一带提示控件立即显示）、`ShowDuration = int.MaxValue`（鼠标不移开一直显示）。

## 23. 传奇装备「随机一条词缀」候选池抓取、入词缀库与可选（2026-12-28）

### 23.1 口径与实现

- **需求**：传奇卡片上的「随机一条 XX 词缀」「<随机…>」等占位文本不是真实词缀，真实候选在各传奇装备的 tlidb 详情页（如 `https://tlidb.com/cn/Pentagram_Astrolabe`）底部橙色标题的候选卡片中；要求脚本抓取这些候选词条并进入词缀库，同时让传奇装备上的占位行可以选择这些词条（不再是只读占位文本）。
- **抓取**（`tools/fetch_tlidb_legendary_equipment.py`）：24 件含占位文本的传奇装备详情页（离线缓存 `tools/.cache/equip/legendary_detail/<slug>.html`）解析 `DETAIL_CARD_RE` 卡片，只取 `card-header` 属性含 `#ffc130` 的候选卡片；标题以「已侵蚀」结尾为 T0 池、否则为 T1 池，`parse_detail_choice_groups` 解析 `tierParent` 下每个直接子条目为一条候选，普通 / 侵蚀两两配对并要求组数、标题、条数一致；`attach_placeholder_choices` 按标题与占位行配对（多组按序一一配对，组少则共享第一组）写入 `choices`；`validate_choice_affixes` 校验同 `id` 定义一致、候选 modifierId 不与固定词缀 / 其它候选冲突。`--offline` 重生成 `src/TorchlightBuild.Core/Data/legendary_equipment.json`：47 行占位文本全部带 `choices`，去重后 233 条候选 / 466 个 modifierId，顶层 `choiceAffixCount = 233`。
- **数据模型**：`LegendaryEquipmentEntry.ChoiceOptions` / `HasChoiceOptions`；`LegendaryEquipmentDefinition.ChoiceAffixes` / `ChoiceAffixCount`（首次出现顺序去重）；`LegendaryEquipmentDatabase.AllChoiceAffixes` / `ChoiceAffixCount`；固定与候选词缀统一登记查询表（`FindAffix` / `FindAffixByModifierId`）；`FromJson` 的 `choiceCache` 让相同 `id` 候选复用同一实例，内容不一致报错；`SameTier` 比较 modifierId / template / text / ranges。
- **词缀库**：`AffixCatalogBuilder` 新增 `LegendaryChoicePoolTag = "随机词缀"` 与 `FromLegendaryChoiceAffix`，固定传奇词缀之后追加全部候选（233 条，下标 5343 起）；候选条目 `Tags = [传奇装备, 装备类型, 装备名, 随机词缀, ...所属占位文本]`、`Category` = 「类型 · 装备名」、`EffectText` = T0 文本、两档 `T0 侵蚀 / T1 普通`。词缀库总数 5426 → **5659**（传奇装备 1437 → **1670**；后续删除 13 条通用占位示例词条后现为 **5646**，候选起点 5330）。
- **装备页与数据流**：占位行候选可经 `SetLegendaryEntryChoice` 选择，支持 T1/T0 与数值 roll，`LegendaryEntryChoiceModifierIdAt` 返回 T1 modifierId；BD 导出导入沿用 `legendaryEntryChoiceIds`；`EquipmentView.xaml` 逐条档位弹窗候选下拉标签「光环」→「候选」、宽 235 → 300、加 ToolTip 与自定义 `ItemTemplate`（`CharacterEllipsis`）；`EquipmentViewModel` 摘要 / 计数文案把「候选光环」改为通用「候选词缀」，`LegendaryAffixTierSummaryText` 显示「共 N 个词条位（固定词缀 X 条 · 候选词缀 Y 条）· 当前档位…」。
- **数据注意**：五芒星盘第 3 / 4 组占位文本与候选用词在 tlidb 原始页面互换（「冰冷点伤」占位下 T1 / T0 文本写「闪电伤害」，「闪电点伤」占位下写「冰冷伤害」），按页面原文保留、不做猜测修正。

### 23.2 测试

- `AffixCatalogTests` 更新总数 / 段落 / 字段 / 关键词过滤断言：总 5659 条、传奇 1670（固定 1437 + 候选 233）；候选段自下标 5343 起与 `AllChoiceAffixes` 同序，首条 `legendary.throat-slasher.51270731`、末条 `legendary.pantheons-elegy.55534361`；五芒星盘 10 条、幻造奇美拉 65 条（同 Category 合计 68 = 3 固定 + 65 候选）；额外标记固定 220 + 候选 46 = 266；关键词「传奇装备 魔灵之源」11 条、「随机一条传奇词缀」65 条、「巨力之神」33 条（含候选悼言）等。
- `LegendaryEquipmentDatabaseTests`：新增候选总数 / 去重 / 与固定词缀互不重叠断言、每条占位行 `HasChoiceOptions` 与逐候选两档 / 查询断言；五芒星盘 5 行各 2 候选、幻造奇美拉 3 行共享 65 条（同一实例）、森罗行迹 3 行 2 / 3 / 5 条去重 10、泛泛倾心 4 行共享 29、伪神之蜕 4 行共享 6、悼神 6 与 24 条池共享 6 条、我即是真理 5、前人未抵之境 10；新增 `FromJson_ParsesChoiceOptions_AndSharesIdenticalChoices`、`FromJson_RejectsInvalidChoice`（6 组非法候选数据）、`FromJson_RejectsConflictingChoiceDefinitions_AndModifierIdCollisions`。
- `EquipmentLoadoutTests`：`Legendary_Placeholder_Has_No_Roll_And_SetRollValues_Normalizes_Input` 改用带纯占位行的自定义定义验证无候选占位不可 roll / 切档（现有 47 行占位均已带候选）；`LoneWalkers_RandomPrecisionAura_Options_Are_Selectable_As_Roll` 末尾改为验证无候选占位与固定词缀不可选候选；新增 `Pentagram_Placeholder_ChoiceOptions_Are_Selectable_As_Roll`（5 行独立候选、默认 T1 满值、切候选、roll / 非法参数、切 T0 保留候选重置 roll、侵蚀下切候选、副本独立、达摩束带占位位于固定词缀之间仍可选候选并 roll）。
- 全量测试 **816 项**（Debug 全部通过，`dotnet build` 0 警告 0 错误）。

## 24. 追忆复苏英雄特性限定匹配修复（2026-12-28）

- **问题**：追忆复苏 37 条英雄限定词缀的规则已存在，但实际不可用：
  1. 词缀限定写作「狂人·雷恩|怒火」（间隔号），英雄数据 `Hero.Name` 为「狂人 雷恩」（空格），`MemoryRevivalRules.IsUsableBy` 严格比较全部失配，启用过滤后 37 条会被全部过滤掉；
  2. `MemoryEditor.SetHeroContext` 只在 `ReloadFromState`（导入配置）调用，初始加载与切换英雄的 `LoadHero` 未调用，`_heroName` 常为空，复苏词缀下拉会列出全部 83 条（含其他英雄专属词条）。
- **修复**：
  - `MemoryRevivalRules.IsUsableBy` 比较前归一化名称（去掉空白与 `· / • / ・ / ‧`）；基础特性按 `Hero.TraitName` 比较（「最终之人」即 `TraitName`，基础特性节点名是「我即最终之人」）。
  - `CharacterViewModel.LoadHero` 在切换英雄后调用 `MemoryEditor.SetHeroContext(...)`，并调用 `MemoryLoadout.RemoveUnusableRevivalAffixes(hero.Name, hero.TraitName)` 移除不适用于新英雄的已选复苏词缀（有移除时刷新槽位 / 编辑器并通知计算）。
  - `MemoryLoadout.CanSetRevivalAffix` 增加可选 `heroName / baseTraitName` 参数（传入时校验可用性）；新增 `RemoveUnusableRevivalAffixes`（返回被移除的词缀）。
  - `HeroTraitSnapshot.FromState` 的 `SelectedRevivalAffixId` 仅在所选复苏词缀对当前英雄可用时输出（防止不匹配词缀进入怒影等专属计算）。
  - `BuildDataTransfer.Import` 在恢复追忆后调用 `RemoveUnusableRevivalAffixes`，移除的词缀写入导入警告。
  - `MemoryEditorViewModel.Refresh` 在残留不适用词缀时徽标显示「不适用当前英雄」并提示不生效；候选列表按当前英雄 / 基础特性过滤。
- **测试**：`MemoryOptionalSlotsTests` 新增 `HeroLimitedRevivalAffixes_MatchRealHeroNames`（37 条限定覆盖全部 28 个真实英雄形态、间隔号 / 空格等价）、`SwitchingHero_RemovesRevivalAffixThatOnlyWorksForOtherHero`、`HeroTraitSnapshot_OnlyExposesRevivalAffixUsableByCurrentHero`、`ImportJson_RemovesRevivalAffixNotUsableByImportedHero`；全量 **816 项**（Debug / Release 通过），`dotnet build` 0 警告 0 错误。

## 25. 词缀库未实现词缀清单文档（2026-12-28）

- **文件**：仓库根目录 `未实现词缀清单.md`（与 `README.md` 同级，`README.md` 功能现状 / 词缀库行 / 待办段已加入链接与说明）。
- **口径**：以词缀库 `AffixCatalogBuilder.Build()` 的 5659 条条目为全集，逐条单独放入 `BuildAffixList` 运行 `CalculatorComputation.Compute`（对比除 `AffixList` 外的完整结果 JSON）及 `SkillLevelResolver.Resolve` / `BlessingSegmentEvaluator.ComputeCaps`，累计 63 组计算上下文（2026-12-28 首次清单时为两轮 50 组）（多技能标签 / 局部武器 / 双持 / 祝福 / 幸运 / 冻伤 / 麻痹 / 怪物护甲抗性 / 特殊技能爆裂 / 怒火怒影荣光游侠药香师众神之伟智特性快照等）均无任何变化才判为「未参与」。按整条判定（多行词缀任一行生效即算参与）。
- **结果**（2026-12-28 词条未生效修复后 63 组上下文重测，详见第 29 节与 `未实现词缀清单.md`）：未参与 **1863 条**（参与 3796 条，较旧清单 2091 净减少 228 条未参与项、0 条回退）：追忆 96/234、通用词条 3/13（`AffixLibrary.CreateWithSeedData` 种子演示数据）、天赋 320/1014、装备 715/2534（局部「该装备」词缀需在武器快照 `LocalLines` 中测试）、高塔序列 50/111（文本部分可解析但未接入自动词缀列表）、传奇装备 632/1670（固定 515/1437 + 随机候选 117/233）、追忆复苏 47/83（含 19 条英雄限定；其余英雄限定已通过专属开关或部分文本参与）。
- **已排除的特殊实现复苏词条**：6 条「基础特性新增基础特性槽位」（`memory_revival.500101600/601/700/701/800/801`，经 `MemoryLoadout.BaseTraitSlotRevivalSource` 解锁 0 号槽；槽位数值缩放固定 `ArtificialMoonValueScale = 0.4` 未按词条区间 roll）；「先古憎恶」「目击星坠的荒原」「皇家军火库」3 条经 `HeroTraitSnapshot.SelectedRevivalAffixId` 进入专属计算（已用与单测一致的完整特性快照验证开启前后 `Compute` 输出不同）。
- 本次仅新增/修改文档，未改代码与测试（全量测试仍为 816 项）。
- **后续（T-01，2026-12-30）**：本节为历史记录；生成脚本已固化到 `tools/affix_audit/`，`未实现词缀清单.md` 与三分类总表 `docs/词缀库/词缀实现状态.md` 改由 `gen_affix_status.py` 同源生成，当前计数与口径见第 52 节。

## 26. 追忆复苏选择器合并同类 T 阶与可选 roll 值（2026-12-28）

- **需求**：追忆复苏词缀选择时参考装备词缀选择（`EquipmentAffixPickOptionViewModel`），把同类词条的不同 T 阶合并成一张候选卡，卡内选 T 阶并可选 roll 值。
- **分组口径（Core）**：
  - `MemoryRevivalAffixGroup`（`Core/Memories/MemoryRevivalAffixGroup.cs`）：「复苏词缀」按 `Type + "|" + id[..^1]`（modifier-id 去末位前缀）归族；「特殊随机词缀」各只有 T0 单档，按 `Type + "|" + id` 各自成组。不能按「数字替换为 # 的模板文本」分组——部分非区间固定数跨档不同（如麻痹 5 层 vs 1 层、腐蚀恶化 20% vs 15%/10%）会把同族拆散。
  - `MemoryRevivalDatabase.Groups` 共 **60 组** = 复苏词缀 13 组（10 组 T1~T3 + 本源/奋进/守己「基础特性新增基础特性槽位」3 组 T1~T2，三者因 id 前缀不同互不混并）+ 特殊随机词缀 47 组；组内按 `Tier` 升序（由好到差），第 0 档默认选中；`GroupsForHero(heroName, baseTraitName)` 按英雄限定过滤组（同组各档 HeroLimitation 一致）。
  - 词缀库（`AffixCatalog`）仍按 83 条原始定义收录，不受影响。
- **区间解析与 roll 渲染（Core）**：
  - `MemoryRevivalAffixDefinition` 新增 `Ranges`（正则 `\(...\)` 支持 en-dash `–`、`-`、`~`，含负数区间如 `(-60–-55)`，解析为 `EquipmentAffixRange` 并按括号后是否紧跟 `%` 标记 `Percent`）、`DefaultRollValues()`、`NormalizeRollValues(rollValues)`（对齐区间数、越界钳制到 [Min,Max]、非有限数/缺位取上限）、`EffectTextForRolls(rollValues)`（把整段 `(min–max)` 替换为所选数值，保留外部 `+` / `%`，未传默认满值）。注意原有 `MemoryAffixTier` 的区间正则只认 `[-~]` 不认 en-dash，故未直接复用其解析。
- **状态与导入导出（Core）**：
  - `MemoryState.RevivalAffix` 仍存词缀库中对应 T 阶的规范定义（`Id` 为该档 modifierId，`EffectText` 保留原始区间文本，因此 `SelectedRevivalAffixId` 专属开关、`BaseTraitSlotRevivalSource` 槽位解锁逻辑不变）；新增 `RevivalAffixRollValues`（对齐 `Ranges`）、`RevivalAffixEffectText`（按 roll 渲染）、`SetRevivalAffix(definition, rollValues = null)`（默认满值）与 `SetRevivalAffixRoll(rangeIndex, value)`；清空时同步清空 roll 值。
  - `MemoryLoadout.SetRevivalAffix` 增加可选 `rollValues` 参数（传空词缀清槽逻辑不变）；`MemorySlotSnapshot` 新增 `RevivalRollValues`（`List<double>?`），`BuildDataTransfer` 导出/导入保留 roll 值，旧配置无该字段时默认满值。
  - 0 号槽数值缩放口径见第 40 节：已由固定 `ArtificialMoonValueScale = 0.4` 改为随「基础特性新增基础特性槽位」词缀 roll 区间变化（默认满值 -55% → ×0.45）；复苏词缀进入 `BuildAffixList` / 计算的现有范围不变。
- **界面与 ViewModel（App）**：
  - 新增 `RevivalAffixPickOptionViewModel`（含 `RevivalAffixTierOption` 复用 `MemoryTierOptionViewModel`、roll 项 `RevivalAffixRollFieldViewModel` + `MemoryRollOptionViewModel`）：多档显示 T 阶下拉（`Label` = `T1 · 单行效果文本`，下拉项 `TextWrapping="Wrap"` 展示全文），单档特殊随机显示括号名 `Name`；波动区间右侧各出一个 roll 下拉（默认满值，切 T 阶时按原区间品质比例 `RatioForValue`/`ValueAt` 映射到新档，注意必须在更新 `_selectedTierOption` 前先取旧档区间计算比例）；下方 `SelectedTierText` 实时预览 roll 后效果，`MetaText` 显示档位数 / 英雄限定；「选择」按钮按当前 T 阶 + roll 值入槽。重开选择器时若某组包含当前已选 `Id`，自动回填该档位与当前 roll 值。
  - `MemoryEditorViewModel.PickerCandidates` 改为 `IReadOnlyList<object>`：`CharacterView.xaml` 的 `ItemsControl` 去掉单一 `ItemTemplate`，改在 `ItemsControl.Resources` 放两个按 `DataType` 区分的 `DataTemplate`（`MemoryPickerCandidateViewModel` 原单行按钮模板、`RevivalAffixPickOptionViewModel` 族卡片模板）。选择器弹层宽 520→670、MaxHeight 360→520（父弹窗宽 700）；新增 `RevivalTierComboBoxStyle`（闭合单行省略，弹层项换行）。已选行 `RevivalAffixDetail` 改用 `memory.RevivalAffixEffectText`（roll 后文本），徽标仍显示 T 阶 / 英雄限定。
- **测试**：新增 `MemoryRevivalTierMergeRollTests` 8 项（60 组构成与 83 条全覆盖、槽位三族不混并与英雄限定保留、`GroupsForHero` 英雄过滤与名称归一化、en-dash / 负数 / 多区间 roll 渲染与钳制、`MemoryState` roll 存取与清空、`SelectedRevivalAffixId` 与槽位解锁不受影响、BD 导入导出保留档位与 roll 且旧 JSON 默认满值）。全量 **835 项**（Debug / Release 通过），`dotnet build` 0 警告 0 错误。

## 27. 计算页四系抗性行显示上限溢出量（2026-12-28）

- **口径**：溢出量 = `max(0, BaseValue + ValueTotal − Cap)`（`ValueTotal` 为词缀抗性合计，`Cap` 为当前抗性上限 `clamp(60 + 抗性上限合计, 0, 90)`，溢出部分不生效）；仅在严格溢出时显示（界面阈值 `> 1e-6` 避免浮点尾差）。
- **Core**：`ResistanceItemResult` 新增只读计算属性 `OverflowValue`（非位置参数，不改动构造签名）。
- **App（`CalculatorViewModel`）**：四行 `ValueText` 溢出时为 `{Effective}% / {Cap}%（溢出 +{Overflow}%）`，未溢出保持 `{Effective}% / {Cap}%`；溢出时 `ToolTipText` 改为显示未封顶合计 / 当前上限 / 已溢出量说明，明细弹窗 `DetailResultSubText` 同步显示「未封顶合计 X%，已溢出上限 +Y%（溢出部分不生效）」；新增 `_resistanceTipNames` 保存各系提示名称。
- **测试**：`ResistanceCalculatorTests` 新增 3 项（低于/等于上限为 0、默认与提高后上限的溢出及负向词缀抵消、四系独立计算），全量 **857 项**（合并远端 854 项基线后，Debug / Release 通过），全解 Release 编译 0 警告 0 错误。

## 28. 神格形状改为弹窗图形卡片选择（2026-12-28）

- **需求**：神格 tab 选择神格形状时不再使用下拉选项，改为弹框展示实际形状来选择。
- **入口与弹窗（App）**：
  - `DivinitySlatesView.xaml` 右侧「形状」ComboBox 替换为 `OpenShapePickerCommand` 按钮（`DivinityShapePickerButton`），按钮内显示当前形状的旋转图标缩略、`SelectedShape.DisplayText` 与「选择图形 ▾」。
  - 根 Grid 末尾新增覆盖层弹窗（`IsShapePickerOpen`，`Panel.ZIndex=20`，避免被操作弹窗/词条弹窗遮挡），标题为「选择神格形状 · {大类}」，副标题含当前子类型与候选数；`WrapPanel` 排布 200×196 形状卡片（`DivShapeCardButtonStyle`，鼠标悬停金边、`IsSelected` 时亮金边高亮并显示「当前」徽标），右上角「关闭」按钮。
  - 每张卡片内容：① `104×104` Canvas 上的格子轮廓示意图（`DivinityShapePreviewTileViewModel`：`Left/Top/Size/Fill/Stroke/DashArray`，通过 `ItemsControl.ItemContainerStyle` 给 `ContentPresenter` 设 `Canvas.Left/Top`，避免默认容器包裹导致定位失效；色块填充取边框色 62% 与深色混合提亮）；② 固定 38×38 容器内的旋转石板图标（`Width=28 Height=38`，旋转后不压文字）；③ 格数与旋转角度、包围盒范围文本。**点击卡片立即执行 `SelectedShape = card.Option`、关闭弹窗并刷新右侧详情与棋盘预览**（沿用本应用词缀候选单击即选惯例）。
- **示意图细节（Core 几何未改）**：`DivinityShapeOptionCardViewModel` 按 `shape.Cells` 包围盒（`RowCount × ColumnCount`）居中排布方块，步长 `min(28, 100/maxSide)` 使 1 格、6 格直线到 8 格异形比例一致；审判（`IsJudgmentShape`）额外把第 4 个未占用的 `JudgmentMarkedCells` 相对位置画成紫色虚线空框（3 实格 + 1 虚格），直观看出「四选三缺哪一角」。非传奇图标按 `_r` 前缀匹配基础 `DivinitySlateBaseShape.Icon`（或 `type.Icon`），传奇/冥王用各自石板图标。
- **交互守卫**：弹窗打开时 `BeginSlateDrag` 返回 false；`ClearBoard` 同时关闭形状弹窗；`ShapeOptions` 与 `SelectedShape` 保留（级联重建、默认审判「缺左下」、详情与放置逻辑不变）。单测仍 857 项（改动均在 App 层），已通过 STA 临时宿主渲染冒烟与截图核验。

## 29. 未生效词条修复：核心技能槽位、辅助增伤、诅咒承伤、投射物与配置持久化（2026-12-28）

依据桌面报告《全T2月1-未生效词条检查报告.md》对模板「全T2月1」（神谕者·希雅众神之伟智、主技能五彩魔矢、第 5 槽胆怯、4 光环挂节流+光环增幅，修复前 DPS `378,571.03`）逐项修复，口径均经用户确认：

- **核心技能槽位判定（`SkillLevelResolver.Matches/Resolve`）**：新增可选参数 `bool isCoreSkill = false`；「核心」= `isCoreSkill && skill.Kind == SkillKind.Active`（官方 Wiki《技能栏位》：第 1 个技能栏装备的主技能为核心技能），不再使用魔灵「基础技能/强化技能/终极技能」标签。调用点按主动第 1 栏（`SelectedSkillRowIndex == 0` / `row == 0`）传入：`CalculatorComputation`、`BuildAffixList.BuildSkillGroups`、`CalculatorViewModel` 技能选项。
- **辅助增伤与投射物数量（`SupportDamageResolver.cs`，新增）**：作用域隔离——只解析**当前选中主技能**挂载的辅助（等级经 `SkillLevelResolver.Resolve` 得有效等级，含 `+4 辅助技能等级` 等），`TextAt(effectiveLevel)` 读取数值；不写入全局 `BuildAffixList`，避免污染其他技能行或被光环效果二次放大。
  - 跳过空行/冒号结尾/`无法辅助`/`该技能只能`/`被辅助技能以`（形态说明）/`失去该` 行；条件行含「对被诅咒」需 `hasCurseSource`、含「近处」需 `isNearEnemy`。
  - `被辅助技能 … % 伤害`（标签如法术/投射物等）经 `ExtraDamageLabelApplies` 判定适用元素，排除暴击伤害/双倍伤害/召唤物/魔灵/持续/受到；`ExtraKeywordMatcher.IsExtra` 分额外（各辅助独立 `Π(1+v/100)` 乘区，按 5 元素数组 `ElementExtraFactors` 传给 DpsCalculator 与 `extra.Factors` 相乘）与普通（累加 `ElementNormalPercents` 并入普通增伤乘区）。
  - `被辅助技能 +N 投射物数量`（排除穿透/分裂/上限/固定/不受）汇总为 `ProjectileCountBonus` 与贡献，由 `AffixStatCalculator.Calculate(supportProjectileCountBonus, supportProjectileContributions)` 并入 `ProjectileCount` 行统一受上限/固定/不受加成约束（不影响枪3弹匣与光环放大）。**投射物数量行显示值 = 实际投射物总数**（技能描述基础发射数 + 技能自身无条件「该技能 +N 投射物数量」+ 辅助技能「被辅助技能 +N 投射物数量」+ 通用词缀，按上限封顶），不再扣减技能基础数量；`CalculatorComputation` 的 `actualProjectiles` 取该行 `ActualValue`（回退时直接用 `ResultValue`）。
- **光环辅助效果（`SupportDamageResolver.ResolveAuraSupportEffect`）**：仅对被动光环槽位，汇总该槽辅助文本中 `被辅助技能 …% 光环效果`（含 Lv.21+ 无加号写法），含「额外」二字乘入 `ExtraFactor`，否则累加 `NormalPercent`；`BuildAffixList.BuildSkillGroups` 对该光环以 `(100+通用普通+专属普通+supportNormal)×通用额外×supportExtra` 计算实际光环效果并缩放本行效果文本，副标题追加「含光环辅助效果」。光环辅助自身不会作为独立分组出现在词缀列表。
- **诅咒判定、诅咒技能入列表与承伤（`CurseDamageResolver.cs`，新增）**：
  - 「敌人已被诅咒」`ResolveHasCurseSource(list, hasActiveCurseSkill)`：① 主动 5 栏装配带「诅咒」标签技能（`CalculatorViewModel.HasActiveCurseSkillInRows()` → `CalculatorComputationInput.HasActiveCurseSkill`）；或 ② 词缀列表存在 `SourceBadge == "诅咒"` 分组（诅咒技能效果行已入列表）或文本匹配「施加…诅咒 / 触发…诅咒」（排除「对被诅咒」「受到诅咒」「无法/免疫/抵抗」）。
  - `BuildAffixList.BuildSkillGroups` 改为 3 个 pass：0 激发主动（徽标「激发」）、1 光环被动（徽标「光环」）、2 诅咒主动（徽标「诅咒」，主题色 `CurseAccentHex = #C478F2`），等级同样走 `SkillLevelResolver`（诅咒技能不享受光环效果放大）。非激发非诅咒主动技能仍不列入。
  - `CurseDamageResolver.ResolveCurseTaken`：仅在 `hasCurseSource` 时解析诅咒分组内 `被诅咒的敌人/目标…额外 ±X%…`（如胆怯）作为**独立承伤乘区** `Π(1+v/100)`（贡献 `CustomLabel="诅咒承伤"`，进 DpsCalculator 穿透/承伤来源列表与 `takenFactor` 相乘；不做持续时间/冷却覆盖率折减）。幽怨等「对被诅咒…额外伤害」辅助与词缀在同一 `hasCurseSource` 下生效。
- **普通标签增伤与投射物暴击作用域（`AffixStatCalculator` / `DpsCalculator`）**：
  - `CollectTaggedNormalDamageContributions` 补充非额外 `% …伤害` 中标签与 `selectedSkill.HasTag(tag)` 匹配的普通伤害（如 `投射物伤害`），排除 9 个基础标签（`NonTaggedNormalDamageLabels`）及持续/召唤/受到/暴击等；门控「近处」/「对被诅咒」/转化/穿透；计入 `genericPct`。
  - 暴击四函数新增 `Skill? selectedSkill = null`：仅当 `IsProjectileSkillOfKind(selectedSkill, isAttack)`（带「投射物」标签且攻击/法术类型匹配）时把 `投射物暴击值`/`投射物暴击伤害` 分别并入法术或攻击暴击行，避免两行同时虚增。
- **近处作战开关（配置项）**：`BuildState.IsNearEnemyCombat`（默认 `true`）→ `ConfigViewModel` 与 `ConfigView.xaml`「近处作战」CheckBox（位于「停止移动」下方）；传入 `CalculatorComputationInput.IsNearEnemyCombat` → 控制天赋「对近处的敌人 +60% 投射物伤害」等近处词缀与辅助。
- **投射物速度 / 穿透 / 弹射面板行与狂风转换**：
  - `CalcAffixStatRow` 末尾新增 `ProjectileSpeed`、`ProjectilePenetration`、`ProjectileBounce`（「其他」分组投射物数量之后，`LinkedStat` / `LinkedCalcRowMap` / `DetailStatKind` 已同步，全量测试用非 Special 行动态计数）；`MatcherRegexFor` 补三行正则。
  - 投射物速度行 `ResultValue` = 净增益 `(100+普通合计)×额外乘区 − 100`；穿透/弹射为 Flat 次数展示行，**不折算单体多次命中 DPS**。
  - **狂风**（神射手核心天赋，`CalculatorComputation.ResolveGaleExtraFactor`）：投射物技能时汇总 `对投射物速度加成的 60%` 比例 `ratio`，以 **`AffixStatCalculator.CalculateGaleProjectileSpeedPercent` 解析的角色本身普通投射物速度百分点**（含装备 / 天赋 / 追忆 / 契灵与光环提供的速度，如「精准投射」+11.25%；**排除「额外投射物速度」与挂载辅助技能带来的投射物速度**，并按 `StackScale × Mult` 计入天赋点数）× `ratio/100` 作为投射物额外伤害（`1 + extraPercent/100`，贡献 `CustomLabel = "狂风（角色速度×N%）"`）乘入各元素额外乘区；非投射物技能不生效。面板「投射物速度」行仍展示含额外乘区的净增益，但不作为狂风输入。
- **配置随 BD JSON 导入导出（`BuildDataTransfer`）**：`BuildDataSnapshot` 根级新增可空 `ConfigurationSnapshot? Configuration`（16 个可空字段 `bool?/int?/double?`，含近处作战、三祝福开关、聚能/灵动/坚韧层数、神赐开关与消耗层数、伤害幸运/特别幸运、冰结/麻痹开关与摘要等；不含已在 `CharacterSnapshot` 的停止移动/偏斜等）。`Capture` 填充；`Import` 在第 6 步 `Notify*Changed()` 之前调 `ApplyConfigurationSnapshot` 逐字段 `HasValue` 恢复（旧 JSON `Configuration` 为 null 时不改现有配置，也不会被后续 `RefreshCaps` 覆盖）。`ConfigViewModel.OnStateChanged` 的 `ConfigurationPropertyName` 分支末尾调用 `FormatInputTexts()` 并通知所有配置显示属性（含 `IsNearEnemyCombat`），且构造函数仅在 `DivineGiftConsumedFocusStacks <= 0` 时置为满层并开启自动，否则保留导入的非满层值。
- **本次暂缓（未建模）**：奇幻莫测/法术纠缠的完整形态与多目标吸附模拟（辅助词面无条件额外伤害已计入；纠缠数量上限/激活纠缠与「每有 1 个激活纠缠」放大已建模，见第 34 节）、迅法幻身残影爆炸、蓝耗与魔力封印模型（因此节流魔力封印补偿与独辟蹊径魔力倍率仍只展示/不计 DPS；独辟蹊径 `+4 辅助技能等级` 已通过有效等级生效）、穿透/弹射对单体 DPS 的多次命中折算。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AffixScopeFixTests.cs`（14 个 `[Fact]`：核心仅第 1 栏、投射物普通伤害与 3/3 放大及非投射物不吃、近处开关、投射物暴击作用域、辅助随等级与 +4 辅助等级提升、散射投射物数量与封顶、幽怨诅咒门控、光环增幅只放大本行光环、诅咒来源判定、胆怯入列表与承伤、速度/穿透/弹射汇总、狂风转换、配置 JSON 往返与旧 JSON 保留、真实模板 `计算模板/全T2月1.json` 回归）；`SkillLevelBonusTests` 核心槽断言更新；`BuildAffixListTests` 非激发改非激发非诅咒、光环辅助断言更新为放大后 `+38.5%`。全量 **894 项**（Debug / Release 全部通过）。

## 30. 主属性转额外伤害、聚能满层计算与宠物/神格/棱镜快照（2026-12-28）

用户在「全T2月1」复核后拍板的 8 条口径中，2/3/4/5 为确认现状（魔力封印补偿只显示、异常伤害不计击中 DPS、穿透/弹射只显示、烈焰充能火额外伤害不加纯物理五彩魔矢 DPS），其余落实如下：

- **主属性点转额外伤害（`DpsCalculator.Calculate`）**：读取 `stats` 中 `Strength / Intelligence / Dexterity` 三行 `ResultValue`（基础属性输入 + 词缀合计后的最终属性值），只累加所选技能标签含 `力量` / `敏捷` / `智慧` 的属性点，按每点 `GameConstants.DamageBonusPerAttributePoint`（0.5%）计算额外伤害乘区 `attributeExtraFactor = 1 + 0.005 × 主属性点合计`，独立乘入各元素 `extraFactor`，并加入元素 `ExtraContributions` 与「主属性点转化」合成贡献（`Kind=Extra, CustomLabel="主属性额外"`），`FormulaHint` 同步说明。此前主 DPS 漏乘属性乘区（仅旧 `DamageCalculator` 与 `BurstSkillCalculator` 有），修复后属性词缀真正提升主技能 DPS（全T2月1 默认配置 DPS 由约 `5414.76 万` 升至约 `1.62 亿`）。
- **聚能祝福默认按最大层数（`CalculatorComputation.Compute` / `ComputeCaps` / `ConfigViewModel`）**：`Compute` 先算 `rawCaps = ComputeCaps(list)` 与 `effectiveCaps = AdjustBlessingCaps(rawCaps, input.HeroTraits)`，勾选聚能时以 `blessings with { FocusStacks = max(0, effectiveCaps.Focus) }` 覆盖快照层数，并统一传给 `HeroTraitEffectBuilder.Build(snapshot, rawCaps, blessings)`、基础点伤、抗性、护盾、生存、附加行、`DpsCalculator` 等全部下游（局部变量 `blessings` 替换原 `input.Blessings`）。`ConfigViewModel._focusAuto` 初始默认 `true`。`CapAffixPattern` 支持 `+N 所有/全部祝福层数上限`（三种祝福同时加）。
- **宠物（契灵）词条去重与升阶替换（`BuildPactSpiritGroups` / `PactSpiritSlot.AscensionRank`）**：删除无数值的类别摘要 `Overview` 行；外环节点与 `EnhancementModifiers`（进攻强化）为同一效果不再重复计入；`AscensionRank`（`int`，0~3，默认 3 满阶）控制升阶奖励——`rank>=1` 用 `AscensionRewards[0]` 替换基础外环文本（如 `+5%`→`+7%`，`rank=0` 用 `OuterNode` 基础版），`rank>=2` 追加 `AscensionRewards[1]`，`rank>=3` 追加 `AscensionRewards[2]`。内环 6 / 中环 3 未被命运替换节点与已安装命运（`SourceTab=契灵` / `宿命`）照旧进入 `BuildAffixList` 并参与计算。`AffixStatCalculator.MaterializeSegments` 增加 `!line.IncludeInCalculation` 过滤，与专项计算器一致。
- **BD JSON 补齐神格棋盘、契灵/宿命、异度棱镜导入导出（`BuildDataTransfer`）**：此前快照只导出装备/技能/天赋板/配置，导致导入后神格石板丢失（例如石板上的聚能祝福层数上限只剩天赋板 1 条）、契灵与棱镜丢失。现新增 3 个可空根字段（`null` = 旧模板或缺字段，不改动现有对应数据；非 `null` 含空列表 = 清空后恢复）：
  - `List<DivinityPlacedSlateSnapshot>? DivinitySlates`：石板类型/名称/图标、`ShapeId/ShapeName/ShapeCells`（`DivinitySlateShape` 公开构造支持旋转形状完整还原，优先 `DivinitySlateDatabase.FindShape`）、锚点、EffectLines/Cap/CategoryId 与全部 `Selections`（`DivinityAffixReference` 构造器改为 `internal`，按存档字段原样重建）。Import 经 `Board.TryPlace` 放置后用旧→新 `InstanceId` 映射 `SetSelection` 恢复，避免新实例序号变化丢选择。
  - `List<PactSpiritSlotSnapshot>? PactSpirits`：槽位号、`PactSpiritId`、`AscensionRank`、未定宿命、节点命运（`NodeIndex + DestinyId`）与扩展槽位命运（0 基 `ExtraIndex + DestinyId`）。恢复顺序：`Clear()` → `SetBattle` → `InstallUndeterminedFate`（先建 5 扩展槽）→ `InstallNodeDestiny` → `InstallExtraDestiny`。
  - `List<PrismInstanceSnapshot>? Prisms`：`IsInverse / DefinitionId / IsInstalled / BoardSlotNumber / NodeId / Column / Row / AffixIds`；恢复在天赋导入之后，先 `Remove` 清旧实例再 `Select`、按 `(PrismAffixSlot)i` 写校准词缀、`Install` 回原位，失败记 warning。三类均补发对应 `Notify*Changed()`。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AttributeAndLoadoutFixTests.cs`（11 个 `[Fact]`：主属性额外倍率与非主属性排除、魔力封印/异常伤害不计 DPS、穿透弹射只显示、火额外对纯物理与火法术差异验证、聚能默认满层与 3 条上限 = 7、所有祝福上限、辅助 5 乘区精确 2.623725 与诅咒门控及 +2 投射物、宠物去重/升阶档位/DPS 增益、宠物与三类宿命 JSON 往返保 DPS、3 块石板聚能上限往返保持 7 及棱镜往返）；`ConfigurationTabTests` 聚能预期更新为满 4 层 20%。全量 **894 项**（Debug / Release 全部通过）。

## 31. 词缀列表补全神格/契灵与导出全部生效词条 Excel（2026-12-28）

- **词缀列表补全神格 / 契灵**：
  - `BuildAffixListBuilder.BuildDivinityGroups` / `BuildPactSpiritGroups` 不再因已放置石板未选词条（`lines.Count == 0`）或契灵无词条而跳过该分组；空组补 `IsEmpty=true` 占位行（`未选择`），副标题展示「已生效 N 条」，保证计算页右侧词缀列表始终能看到神格、契灵页签及对应石板/契灵卡片。
  - `DivinitySlatesViewModel` 新增 `ReloadFromState()`：按 `Board.Placements` 与 `_state.DivinitySlates.GetSelections` 重建私有 `_affixSelections` 缓存（经 `ChoiceFromReference` 支持普通/核心/额外天赋、冥王词缀、复制方向），关闭残留弹窗并刷新棋盘。`BuildAffixResolution()` 只把 VM 已管理的石板缓存写回 state，避免未在神格页编辑过的石板（如刚导入恢复的）被空缓存覆盖为 `null`。
  - `PactSpiritViewModel` 新增 `ReloadFromState()`（复用 `RefreshAfterLoadoutChanged`）；`MainViewModel.ImportSnapshot` 在 `finally` 中补调神格、契灵两个 VM 的 `ReloadFromState()`（二者均不订阅 `_state.PropertyChanged`），保证导入 BD JSON 后神格、契灵页面与词缀列表同步刷新。
- **导出所有生效词条为 Excel（计算页右侧词缀列表右上角「导出 Excel」按钮，`ExportEffectiveAffixesCommand`）**：
  - 弹出 `SaveFileDialog`（默认桌面，文件名 `生效词条_yyyyMMdd_HHmmss.xlsx`），调用 `EffectiveAffixExporter.WriteToFile(_state, path, SelectedSkillMode.DisplayName)`，完成后弹窗提示全部/选择/默认词条数量与保存路径。
  - 工作簿共 4 张表：`全部词条`、`选择的词条`、`默认词条`（11 列：序号、词条类别、来源页签、来源标签、物品 / 来源、位置说明、词缀槽位、档位 / 等级、词条名称、词条内容、通用词缀解析），以及 `配置与技能选择`（导出时间、英雄/等级/三围基础输入、主技能与输出模式、石板/契灵/棱镜概况、祝福与怪物配置、主动/被动技能栏与辅助槽搭配等）。
  - 词条口径：跳过 `IsEmpty` 与空白文本并按键去重。默认词条 = 装备固有/基础/传奇固定词缀、追忆固有词缀、英雄基础特性、传奇石板自带效果（`石板效果`）、契灵契约盘默认节点与升阶奖励、棱镜基础效果；选择词条 = 天赋加点与核心天赋、装备前缀/后缀、追忆基础与随机词缀、已点亮特性、激发/光环/诅咒技能效果、主技能与辅助技能效果、神格所选/复制词缀、已安装宿命、棱镜校准词缀。辅助技能效果只作用于当前主技能、不在全局 `BuildAffixList` 中，导出时额外按当前主技能行解析实际等级后追加主技能自身（含「该技能」行）与 5 个辅助槽效果。
  - **零依赖 `.xlsx` 写入（`Core/Export/SimpleXlsxWriter.cs`）**：不引第三方 NuGet，直接用 `ZipArchive` 写 OpenXML 包部件（`[Content_Types].xml`、rels、`docProps`、`xl/workbook.xml`、`xl/_rels/workbook.xml.rels`、`xl/styles.xml`、`xl/worksheets/sheetN.xml`）。单元格统一用 `t="inlineStr"` 内联字符串，支持 XML 转义、控制字符剔除与超长截断、工作表名清洗去重、表头加粗浅蓝底与自动筛选、首行冻结、正文自动换行细边框与自适应列宽。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/EffectiveAffixExportTests.cs`（3 个 `[Fact]` + 1 个 `[Theory]` 2 组数据，共 5 个测试用例：未选词条石板仍显示神格组、默认/选择词条分类口径、含神格/契灵/宿命/技能词条导出工作簿且 Zip 部件均可 XML 解析、内联字符串特殊字符往返与控制字符清洗）。全量 **894 项**（Debug / Release 全部通过）。

## 32. 导出全部词条（含不生效词条）与生效状态标注（2026-12-28）

- 用户调整导出需求：「导出所有词条；不生效的也要导出」。`EffectiveAffixExporter` 在原先 `BuildAffixList` 非空词条基础上，补充导出本次模拟中已配置但未生效、先前被过滤掉的词条，并用「生效状态」（`生效` / `不生效`）与「生效说明 / 不生效原因」两列标明，可在 Excel 按状态筛选。
- **主表列扩展为 13 列**：`序号、词条类别、生效状态、来源页签、来源标签、物品 / 来源、位置说明、词缀槽位、档位 / 等级、词条名称、词条内容、通用词缀解析、生效说明 / 不生效原因`。工作表仍保持 4 张：`全部词条`、`选择的词条`、`默认词条`（均含生效与不生效行）、`配置与技能选择`（补充全部/生效/不生效/选择/默认五类词条统计）。
- **补充的不生效词条来源（仅本次模拟已配置范围，不导出全游戏未选词缀库）**：
  - 英雄特性：`HeroTraits.Hero.Traits` 中未激活分支，原因取 `HeroTraitSelection.GetState`（互斥未选中/未点亮、角色等级不足、前置未点亮、特性点不足、未携带对应追忆）。
  - 天赋：已选天赋板（`Talents.GetSlot(1..4)` 非空）中 `PointsOf == 0` 的节点（`0/上限 点`）与未选中核心天赋。
  - 神格：复制结算 `Manual/Copied` 中 `!effect.IsEffective`（超神格生效上限等，`effect.IneffectiveReason` 原样写入）；石板复制方向选择作为「复制方向」行导出并注明非属性加成；旧版独立冥王神格实例 `state.Divinities.Installed` 的非空孔位词缀（未接入石板棋盘词缀池）。
  - 契灵：被命运替换的原内/中环节点（原因注明替换它的命运名）；未达到升阶档位未解锁的升阶奖励；`rank >= 1` 时被一阶升阶奖励替换的基础外环节点（升阶替换不重复叠加）。这三类归「默认词条」。
  - 宿命：`InstalledDestinies` 中 `!installed.IsActive` 的命运（双生天命只装 1 个时，原因注明需 2 个同名与当前已装数量）。
  - 异度棱镜 / 逆像：已 `Select` 但 `!IsInstalled` 的棱镜，其 `FullBaseEffectText` 基础效果与全部已校准词缀（分别归默认/选择）。
  - 技能与辅助：当前计算主技能自身全部效果行与其 5 个辅助标 `生效`；其他主动/被动栏中未进 `BuildAffixList` 的非激发/非光环/非诅咒技能自身效果标 `不生效`（原因：非当前主技能 / 非光环被动）；所有非主技能行挂载的辅助槽效果也全部导出并标 `不生效`（辅助只作用于所属技能，不对当前主技能生效）。
- **交互与统计**：`EffectiveAffixExportSummary` 扩展 `EffectiveCount` / `IneffectiveCount`（带默认值兼容旧构造）；`CalculatorViewModel` 默认文件名改为 `全部词条_yyyyMMdd_HHmmss.xlsx`，完成弹窗展示总数、生效/不生效数与选择/默认数；按钮 ToolTip 同步说明含不生效词条。
- **测试**：`EffectiveAffixExportTests` 新增 `ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns`（覆盖未点亮特性、0 点天赋与未选核心、被替换契灵节点、未解锁升阶奖励、未激活双生命运、未安装棱镜基础与校准、非主技能及其辅助不生效、选择/默认表均含不生效行、统计自洽）。全量 **894 项**（Debug / Release 全部通过）。

## 33. 计算页法术伤害 / 攻击伤害等非额外伤害合并进「伤害加成」（2026-12-28）

- 用户要求：「计算页中，法术伤害，攻击伤害这类非额外伤害统一合并到伤害加成中」。
- **UI 展示调整（`CalculatorViewModel` / `CalculatorView.xaml`）**：「击中」分组不再单独显示「法术伤害」「攻击伤害」两行（移除 `_spellDamageStat` / `_attackDamageStat` 字段及 `DetailStatKind.SpellDamage` / `AttackDamage` 与 `LinkedCalcRowMap` 映射），只保留一个「伤害加成」行。无论是否勾选「显示无关属性」都不再单独出现这两行；攻击/法术的暴击与攻速行仍按技能类型与无关属性开关正常显隐。技能选择下拉框、「显示无关属性」开关与 `SkillSelectionHint` 的提示文案同步更新。
- **合并行口径（Core 纯函数 `AffixStatCalculator.BuildMergedNormalDamageBonusRow`）**：
  - `伤害加成 = 通用「伤害」非额外%（原 DamageBonus 行） + 法术伤害非额外%（SpellDamage 的 Percent 贡献 / FlatTotal） + 攻击伤害非额外%（AttackDamage 的 Percent 贡献 / FlatTotal） + 匹配当前所选技能标签的普通伤害非额外%（`CollectTaggedNormalDamageContributions`，如投射物伤害 / 近战伤害）`，全部百分点直接相加，并按贡献键去重。
  - 不含带「额外」的伤害词缀（仍归「额外伤害加成」行）；元素专项普通增伤（如火焰/冰冷/物理伤害加成）与 DpsCalculator 一致仍在基础点伤加成后点伤中结算，不并入本行。未选主技能时仍合并通用 + 法术 + 攻击普通伤害，仅不含技能标签专属普通增伤。
  - 点击「伤害加成」行的明细弹窗复用该合并 `StatAffixResult`（4 卡：基础 0% / 词缀条数 / 普通增伤合计 / 总伤害加成，来源列表只列 Percent 贡献来源，不写额外公式），行 Tooltip 注明合并口径与当前合计值。
- **DPS 计算不变**：`CalcAffixStatRow.DamageBonus`、`SpellDamage`、`AttackDamage` 原始行语义及 `DpsCalculator` 普通增伤公式均未修改，秒伤数值不受本次展示合并影响。
- **测试**：新增 `MergedDamageBonusTests.cs` 2 个 `[Fact]`（合并通用+法术+攻击+匹配投射物标签普通增伤且排除额外与元素专项/未匹配标签、原始行口径不变；未选技能时合并通用+法术+攻击普通增伤）。全量 **894 项**（Debug / Release 全部通过）。

## 34. 额外伤害加成并入辅助词条与纠缠数量建模（2026-12-28）

- 用户反馈：「额外伤害加成没有计算辅助技能，如法术集中，散射，纠缠词条和纠缠数量」。此前辅助额外伤害只在 DPS 中叠乘（`SupportDamageResolver.ElementExtraFactors`），未显示到计算页「额外伤害加成」行；「纠缠聚势」等按激活纠缠加成的词条只按 1 个计，纠缠数量上限也未建模。
- **辅助额外词条并入「额外伤害加成」行（仅展示，不影响 DPS）**：
  - `AffixStatCalculator.Calculate` 末尾新增可选参数 `SupportDamageResult? supportDamage = null`；`CalculatorComputation.Compute` 把已按实际等级解析的 `supportDamage` 传入。
  - 私有 `MergeSupportExtraDamage` 把 `ElementExtraContributions` 中所有 `Extra` 贡献按 `(ItemTitle, Text, TotalValue)` 去重后并入 `synthetic[CalcAffixStatRow.ExtraDamageBonus]`（作为 `additional` 传入 `CalcExtraDamageBonusRow` 参与 `ProductFactor` 叠乘）；行 `FormulaHint` 在有辅助贡献时追加辅助说明，明细来源 `ItemTitle` 为 `辅助 · 法术集中` / `辅助 · 散射` / `辅助 · 法术纠缠` 等。
  - **不会重复计入 DPS**：`DpsCalculator` 不读取 `ExtraDamageBonus` 行（额外乘区来自 `ComputeExtraDamageByElement` + `supportDamage.ElementExtraFactors`）。行标签适用性沿用 `SupportDamageResolver` 中的 `ExtraDamageLabelApplies`（按当前主技能过滤，如法术集中的「法术伤害」不对纯攻击技能计入）。
- **纠缠数量模型（`TangleResolver` + `TangleSnapshot`，Core/Calculation/TangleResolver.cs）**：
  - 官方规则：纠缠基础数量上限为 2、最大数量上限为 4；基础对单附着 1 个，「你可以对敌人附着 N 个额外纠缠」增加对单可附着数，未吸附到敌人的纠缠视为未激活。按满纠缠（已创建至可附着上限）模拟。
  - 公式（**已被第 44 节 2026-12-29 用户新口径取代**）：~~`激活纠缠数 ActiveCount = min(Cap, 对单可附着数)`~~ → 现行口径为 `对单可附着数 = 1 + Σ额外附着`，`激活纠缠数 ActiveCount = 对单可附着数`（`Cap = clamp(2 + CapBonus, 0, 4)` 仅作展示，不影响伤害）。
  - 排除「召唤物/魔灵」归属与「每拥有 / 每有 / 等同于」条件分句（避免把「每拥有 +1 哨卫数量上限，+1 纠缠数量上限」误作固定 +1；哨卫转换按词缀中实际「+N 哨卫数量上限」净增量 × 转换倍率另算）；词缀 `TierBadge` 形如 `N/M 点` 时按投入点数放大。
  - 计算页「其他」分组新增「纠缠数量」行（`CalcAffixStatRow.TangleCount` 枚举末尾、`DetailStatKind.TangleCount`、`LinkedCalcRowMap` 同步），行值显示 `ActiveCount`；4 卡内容按第 44 节新口径展示（基础怪物附身 1、额外附着合计、怪物可附身数量、激活纠缠数量，数量上限仅参考）。
- **「每有 1 个激活纠缠，…」按激活纠缠数放大**：
  - `MaterializeSegments` 中对 `TangleResolver.IsPerActiveTangleSegment(segment)` 的分段乘上 `StackScale = ActiveCount`（`ActiveCount <= 0` 跳过），与祝福 `StackScale` 同链路；因此装备/天赋词缀（如恶意缠绵「每有 1 个激活纠缠，+(150-180) 法术暴击值，暴击时额外 +(18-23)% 伤害」）在「额外伤害加成」「法术暴击率」以及 DPS 的 `ComputeExtraDamageByElement` 与暴击期望中同步按激活纠缠数放大（同来源数值先相加为一个乘区，与祝福层数放大口径一致）。
  - `SupportDamageResolver.Resolve` 新增可选参数 `int activeTangleCount = 1`（默认 1 保持旧调用行为）：含「每有 1 个激活纠缠」的辅助行数值乘 `activeTangleCount` 后作为一个独立乘区计入（纠缠聚势不再只算 1 层），贡献 `TierBadge` 显示 `Lv.X · N 个纠缠`。`CalculatorComputation` 传入 `tangle.ActiveCount`，保证 DPS 与「额外伤害加成」行数值一致。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SupportTangleExtraDamageTests.cs` 3 个 `[Fact]`（法术集中/散射/法术纠缠/多重纠缠并入额外伤害加成行 124.25% 且 DPS 仍为 ×2.2425 不重复计算；纠缠上限封顶 4、额外附着与激活数计算、每激活纠缠词缀暴击值与额外伤害同步放大、哨卫转换不误判；纠缠聚势按 3 个激活纠缠放大为 30% 且同时进 DPS 辅助贡献与额外伤害加成行）。全量 **894 项**（Debug / Release 全部通过）。

## 35. 神格页「已装备词条 · 展开明细」卡片内直接编辑神格（2026-12-28）

- 用户要求：「神格tab调整，可以在展开的神格词条明细里对神格进行编辑」。
- 在神格页左侧「已装备词条」点击「展开明细 ▾」后，展开面板顶部显示 `AffixSummaryHintText` 操作提示；每块石板卡片（`DivAffixSummaryGroupTemplate`）右上角新增「编辑词条 ▾ / 收起编辑 ▴」与「移除」按钮，卡片下方在绑定 `IsEditorOpen` 的内联编辑区中直接编辑，无需回到棋盘找石板点击弹窗。
- **内联编辑能力（与原棋盘点击弹窗能力对齐并增强）**：
  - 槽位芯片横排切换（显示槽位 Label 与当前已选摘要，高亮当前槽位），切换后下方候选列表即时刷新；当前槽位支持搜索过滤（`SearchText` 只在本分组 VM 内重算 `Candidates`，不触发 `RefreshAffixSummary`，输入框不丢焦点）与「清空槽位」（只清当前槽位并同步 `_state.DivinitySlates.SetSelection`）。
  - 候选列表点击词条按钮即安装到当前槽位（复用与弹窗一致的候选源 `BuildCandidatesForRule`：普通/核心/冥王天赋、复制方向规则，按主技能/规则过滤与搜索；安装前同样做 `CountChoice` + `Cap` 神格生效上限校验，超限时在卡片 `Message` 红字提示且不写入）。安装后通过 `RefreshBoardCells` 同步刷新上方只读词条明细（含复制与上限状态）与棋盘，并向 `BuildState.DivinitySlates` 即时持久化与触发 `NotifyDivinitySlatesChanged()`（计算页与秒伤同步刷新）。
  - 内联编辑区内保留「大窗口编辑」按钮（复用抽取出的 `OpenAffixEditorForPlacement` 打开原 1020px 侧边槽位大弹窗），方便习惯大窗口搜索的用户。
  - 审判石板卡片下方直接显示「缺左上 / 缺右上 / 缺左下 / 缺右下」按钮（`BuildJudgmentOptionsForPlacement` + `SetSummaryJudgmentMissingIndex`），点击即调整审判缺口位置。
  - 没有可编辑槽位的纯效果石板隐藏「编辑词条」按钮，但仍可直接「移除」。
- **状态保留（`DivinityEquippedSlateGroupViewModel` 改为 `ObservableObject`）**：`DivinityEquippedSlateGroupViewModel` 持有 `PlacementId`、`Slots`、`ActiveSlot`、`IsEditorOpen`、`SearchText`、`Candidates`、`Message`、`JudgmentOptions` 与命令回调；`RefreshAffixSummary()` 重建分组 VM 前按 `PlacementId` 快照旧卡片的 `IsEditorOpen / ActiveSlot.Index / SearchText / Message`，重建后恢复，保证安装/清空词条后内联编辑器不收起、搜索词不丢。`ReloadFromState()` 清空 `_affixSummaryGroups` 旧状态后重建。
- 验证：App 编译 0 警告 0 错误；临时驱动脚本（`tools/.cache/`，未入库）实测非传奇石板放置 → 展开明细卡片内联编辑器 → 安装候选（state 同步且编辑器保持展开）→ 搜索过滤不重建卡片 VM → 清空指定槽位不影响其他槽位且同步 state → 移除石板清理棋盘与 state，全部通过；Core 全量 **894 项**测试不受影响。

## 36. 修复展开神格词条明细时 XamlParseException 崩溃（2026-12-28）

- 现象：导入模板后切换到神格页（或展开明细渲染卡片时）程序直接崩溃退出。Windows 事件日志 `.NET Runtime` 捕获到未处理异常 `System.Windows.Markup.XamlParseException`：`无法找到名为“DivSummarySlotChipStyle”的资源`。
- 根因：WPF `StaticResource` 在模板实例化时按资源字典声明顺序查找本层资源（只找声明在它之前的本地 key）。第 35 节把 `DivSummarySlotChipStyle`（以及 `DivAffixPickButtonStyle`、`DivJudgmentOptionButtonStyle`）放在 `DivAffixSummaryGroupTemplate` **之后**，编译 BAML 不报错，运行到 Measure/Arrange 展开 DataTemplate 时才抛异常。
- 修复：将 `DivAffixPickItemStyle`、`DivAffixPickButtonStyle`、`DivSlotListItemStyle`、`DivSummarySlotChipStyle`、`DivJudgmentOptionButtonStyle` 五个本地样式统一前移到 `DivAffixSummaryGroupTemplate` 之前（`InputBoxStyle`、`Brush.TextMuted` 来自 App 级 `Themes/*.xaml` 合并字典，不受本地顺序限制）。全库扫描其余 DataTemplate 本地引用无同类问题。
- 验证：用真实 WPF `Window` + `DivinitySlatesView` + App 主题合并字典对 `DivAffixSummaryGroupTemplate` 做 `Show()` / `UpdateLayout()` / Dispatcher Render 渲染冒烟（非传奇石板与审判石板均 `IsEditorOpen=true`），确认不再抛异常；全量 **894 项**测试通过，桌面单文件 exe 已更新。

## 37. 神格展开明细「编辑词条」改为弹出词条编辑弹窗（2026-12-28）

- 用户调整：「神格页展开详情的编辑词条功能，要和左侧神格盘中的一样都是弹出框后编辑」。第 35 节的卡片内联编辑器（槽位芯片、搜索框、内嵌候选列表）整体移除。
- 卡片（`DivAffixSummaryGroupTemplate`）右上角保留「编辑词条」按钮（绑定 `EditAffixesCommand`），点击直接调用 `OpenAffixEditorForPlacement(placement)` 打开与左侧棋盘「编辑词条」完全一致的 1020px 词条编辑弹窗（`IsAffixEditorOpen`：左侧槽位列表 + 搜索 + 右侧候选列表，支持清空槽位、点击候选安装、`Cap` 上限校验与实时同步 state / 计算页）。「移除」按钮与审判石板缺口位置按钮保留在卡片上。
- `DivinityEquippedSlateGroupViewModel` 简化为纯展示卡片 VM（`Title/Subtitle/Icon/Lines/EmptyText/CanEditAffixes/EditAffixesCommand/RemovePlacementCommand/JudgmentOptions`），不再持有内联编辑状态；清理不再使用的 `DivSummarySlotChipStyle` 与 `InstallSummaryAffix` / `ClearSummarySlot`；`RefreshAffixSummary()` 无需再保留内联编辑快照。`BuildCandidatesForRule` 继续供弹窗候选列表复用。
- 验证：真实 WPF `Window` 挂载 `DivinitySlatesView`（含 App 主题合并字典）→ `IsAffixSummaryExpanded=true` 渲染卡片 → 执行 `EditAffixesCommand` 断言 `IsAffixEditorOpen=true` 且 `IsActionModalOpen=false` → 在弹窗内执行 `InstallAffixCommand` 安装候选并刷新布局渲染，全部通过；全量 **894 项**测试通过，桌面单文件 exe 已更新。

## 38. 主窗口默认启动最大化（2026-12-28）

- `MainWindow.xaml` 增加 `WindowState="Maximized"`：程序打开即最大化铺满桌面工作区，保留系统标题栏（最小化/最大化/关闭按钮）与任务栏。原 `Width="1340" Height="840"` 作为还原尺寸保留（取消最大化后恢复 1340×840 居中）。

## 39. 词条导出排除未加点天赋与未点亮特性（2026-12-28）

- 用户要求：「导出词缀列表的时候，不需要导出未加点，未点亮的天赋和特性」。
- `EffectiveAffixExporter` 移除 `AppendUnselectedHeroTraits` / `AppendUnselectedTalents`（及 `DescribeTraitState` 辅助方法）调用与实现：不再把 `HeroTraitSelection` 未点亮的互斥/等级不足/追忆未满足等特性分支、已选天赋板中 `PointsOf == 0` 的未加点节点以及未选中的核心天赋作为「不生效」行写入工作簿。
- 天赋板中的已加点节点、核心天赋与已点亮英雄特性仍照常经 `BuildAffixList` 导出；其他不生效词条（契灵被替换节点与未解锁升阶奖励、未激活双生命运、未安装棱镜基础与校准、非主技能与其他技能辅助、神格超上限无效词条与复制方向、旧版独立冥王词缀）继续导出并标 `不生效`。
- 同步更新「配置与技能选择」表统计说明与计算页「导出 Excel」按钮 ToolTip。`EffectiveAffixExportTests.ExportWorkbook_IncludesIneffectiveEntries_WithStatusAndReasonColumns`更新断言：给天赋板 1 个小型节点加点后断言已加点节点在导出中，而 0 点节点、未选核心天赋、未点亮特性分支均不在导出中，其他不生效来源断言保留。全量 **894 项**测试通过。

## 40. 0 号槽 ROLL 值按词缀区间选择并直接作用于显示与计算（2026-12-28）

- **需求**：0 号基础特性追忆槽的数值受「基础特性新增基础特性槽位」复苏词缀 roll 值影响，区间已在词缀文本中（T1 本源/奋进/守己 `(-60–-55)%`，T2 `(-35–-30)%`）；需添加 ROLL 值选项，直接参考装备页词缀编辑功能设计，作用于 0 号槽英雄追忆属性显示与计算。
- **Core**：
  - `MemoryLoadout.RollRangeIndexForBaseTraitSlotAffix` / `RollRangeForBaseTraitSlotAffix` 从 `MemoryRevivalAffixDefinition.Ranges` 解析负数百分比区间（`EquipmentAffixRange`），`BaseTraitSlotRollRangeIndex` / `BaseTraitSlotRollRange` / `BaseTraitSlotRollValue` 暴露当前档位、区间与 roll 值；人造月亮「基础特性新增特殊追忆槽位」为固定 -60%，无区间，不显示 roll 下拉。
  - `ValueScaleForBaseTraitSlotAffix(affix, rollValues)` 按 `MemoryRules.ValueScaleFromRollPercent(roll)`（= `1 + roll/100`）换算数值倍率：T1 -60→×0.40、-55→×0.45；T2 -35→×0.65、-30→×0.70；默认取区间上限满值（与装备页及复苏选择器默认满值一致）。无区间时兼容 legacy 直接启用（T1 0.4 / T2 0.65）。
  - `SetBaseTraitSlotRollValue` 写入对应区间下标的 `RevivalAffixRollValues` 并同步 `BaseTraitMemory.BaseAndRandomValueScale`（保留已装配词条与各自 roll）；`MemoryState.EffectiveAffixValue` / `BaseAffixText` / `EffectiveAffixDisplayText` 与 `MemoryCalculator` / `MemoryAttributeListBuilder` / `BuildAffixListBuilder` 均使用该倍率，故 roll 直接同步 0 号槽显示（含词条行、属性汇总、导出副标题）与计算。
  - `MemoryRules` 新增 `BaseTraitSlotT1DefaultValueScale = 0.45` / `BaseTraitSlotT2DefaultValueScale = 0.70`，原 `BaseTraitSlotT1ValueScale = 0.4` / `T2ValueScale = 0.65` 表示区间下限档。
- **App（参考装备页词缀编辑）**：
  - `CharacterViewModel.BaseTraitSlotRollFields` 复用 `RevivalAffixRollFieldViewModel`（与 `EquipmentAffixRollFieldViewModel` 同构：区间标签 `-60--55%` + `range.RollValues()` 全部整数 roll 下拉 + 默认满值 ToolTip），在「追忆选择」标题行与 0 号槽编辑弹窗内各放一处 `ItemsControl`；`BaseTraitSlotRollHint` 显示区间、当前 roll、实际倍率与减少百分比。
  - 切换 roll 时写入 `SetBaseTraitSlotRollValue` → `NotifyMemoriesChanged()`（触发计算页重算）→ 刷新槽位卡、属性汇总、编辑弹窗与提示；按 `source.Kind:affix.Id:min:max` 缓存字段实例，词缀/区间未变时仅回填下拉值并用 `_suppressBaseTraitSlotRollCallback` 防止回调递归。
- **测试**：`MemoryOptionalSlotsTests` 更新默认满值断言并新增 `BaseTraitSlotRoll_RangeOptionsAndDefaultFollowAffixTier`、`BaseTraitSlotRoll_DirectlyScalesSlot0DisplayAndCalculation`、`BuildDataTransfer_RoundTripsBaseTraitSlotRoll`；`MemoryRollTests` 新增 `TextForScaledValue_ScalesFixedAndRangeValues_LeavesTextOnlyUnchanged`。全量 **899 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。

## 41. 计算明细底部来源列表按同类合并展示并支持点击展开（2026-12-28）

- 用户要求：「计算明细调整，同类词缀合并展示，可点击展开明细；比如说普通增伤合并成一个最终数值作为一行，然后可以点击展开查看」。
- **UI（`CalculatorView.xaml`）**：词缀影响明细弹窗底部原来的平铺来源列表 `DetailContributions` 改为绑定合并分组列表 `DetailContributionGroups`：
  - 每组默认收起为一行汇总卡片：左侧箭头（`▸` / `▾`）+ 类别名（如「普通增伤」「额外乘区」「固定值」「百分比」等）+ 来源条数 +「点击展开明细 / 点击收起明细」提示；右侧带「同类合并」徽标与合并后的最终数值 `SummaryValueText`（与类别同色加粗大字体）。点击整行按钮执行 `ToggleCommand` 原地展开/收起（不重建 VM，滚动位置与展开状态稳定）。
  - 展开后下方显示该类别的具体来源词条行（来源 · 槽位 / 档位 | 词缀原文 | 类别徽标 | 单条数值），与原有行样式一致。
- **分组与合并数值口径（`CalculatorViewModel` + 新增 `DetailContributionGroupViewModel : ObservableObject`）**：
  - `SetDetailContributions` 按 `KindLabel`（`StatAffixContribution.KindLabel` 或秒伤里指定的 CustomLabel，如普通增伤、元素增伤、额外乘区、双倍几率、速度、穿透、暴击等）保持首次出现顺序分组；「伤害加成」明细传入 `groupLabelOverride: "普通增伤"`，使该页所有普通增伤合并为一行「普通增伤」。
  - 合并数值计算：`AffixContributionDetailViewModel` 记录 `NumericTotalValue`、`ValueUnit`、`HasNumericTotal`（`FromStatAffix/FromLife/FromMana/FromShield/FromResistance` 为真，`ForSurvivalRow` 配置/汇总行默认无单一可加数值）、`IsMultiplicativeValue`（`Extra` 或 CustomLabel 为「额外乘区」）。全为数值项且为额外乘区类时汇总为参考乘区积 `×Π(1+v/100)`；其余数值项按合计百分点（或固定值数值）显示 `+N%` / `+N`（元素增伤注明百分点合计、各元素分别加成）；配置/汇总类多行组显示 `N 项`（单条组显示该条数值文本）。
  - **展开状态生命周期**：重新打开弹窗（`IsDetailOpen` false→true）或切换到另一条属性的明细时清空 `_detailContributionGroups` 快照，默认全部收起；弹窗保持打开期间后台重算刷新（`RefreshDetailContent`）时按 `GroupKey` 保留已展开的分组。
- **验证与测试**：真实 WPF `Window` 挂载 `CalculatorView` 实测：装备 2 条伤害普通增伤后「伤害加成」合并为 1 行「普通增伤」（2 条来源、合计 +144%、默认收起），点击展开渲染正常；弹窗内刷新保持展开、重开弹窗重置收起；「秒伤」明细同样合并为「普通增伤」与「承伤」分组行。全量 **899 项**（含远端追忆可选槽位与 0 号槽 ROLL 测试）测试通过，桌面单文件 exe 已更新。


## 42. 修复词缀明细弹窗展开大分组后滚动条功能异常（2026-12-29）

- **现象**：计算页「额外伤害加成」词缀影响明细弹窗展开「额外」分组后，滚动条异常（滚轮 / LineDown 直接整组跳走、PageDown 几乎不动、滚到底也看不到分组下方的来源词条）。
- **根因**：底部合并分组列表使用 `ListBox`，WPF `ListBox` 默认 `ScrollViewer.CanContentScroll="True"`（按项滚动）且开启虚拟化。折叠时每个分组行高度相近；展开「额外」等含十几~几十条来源的大组后，**单个 ListBoxItem 高度达数千像素**，而按项滚动的 `ExtentHeight / ViewportHeight` 以“组数（条目索引）”为单位计算（实测 4 个分组时 ExtentH=4、ViewportH=1、ScrollableH=3，`VerticalOffset` 只能取 0/1/2/3 整数项索引），无法在一个超高条目内部做像素级滚动，导致滚轮按组跳、PageDown 失效、底部内容不可达。
- **修复（`CalculatorView.xaml`）**：将底部合并分组列表由 `ListBox`（虚拟化 + ItemContainerStyle）改为 **`ScrollViewer`（`VerticalScrollBarVisibility="Auto"`、`HorizontalScrollBarVisibility="Disabled"`）+ `ItemsControl`**（保留 `AutomationProperties.Name="词缀明细合并分组列表"` 与 `DetailContributionGroups` 绑定、原分组卡片与展开行模板不变），纯像素滚动且高度按真实像素计算，分组卡片总数量级（几十到几百行）一次性布局开销很小。
- **验证**（按 1.1 节标准模板 `计算模板/全T2月1.json`，真实 WPF `Window` 挂载 `CalculatorView` 实测）：
  - 修复前：展开「额外」后 `CanContentScroll=True`，`ExtentH=4 / ViewportH=1`，`LineDown×3` 后 `VerticalOffset=1.00`，`PageDown` 后仍为 `1.00`，`ScrollToBottom` 后仍为 `1.00`（无法向下查看展开组内部）。
  - 修复后：`CanContentScroll=False`，`ExtentH=801.1 / ViewportH=385.2 / ScrollableH=415.9`（单位均为像素），`LineDown×3` 平滑移动 `48px`，`PageDown` 翻页到 `415.9`，任意偏移与 `ScrollToBottom` 均准确到位。全量 **899 项**测试通过，桌面单文件 exe 已更新。

## 43. 英雄追忆 2 固有 + 2 随机词缀不可同类型（2026-12-29）

- **需求**：英雄追忆的 2 条随机词缀与 2 条固有词缀不会出现两条相同类型词缀（如「冰冷伤害」出现在随机 1 后，随机 2 不会出现）；参考装备页词缀编辑功能设计。
- **Core**：`MemoryState.IsSameAffixType` 按显示名或归属属性键判定同类型；`FindAffixOccupiedSlotLabel(definition, slot, index)` 在 2 固有 + 2 随机共 4 个槽位内查找除当前槽位自身外的占用标签（「固有 1 / 固有 2 / 随机 1 / 随机 2」），基础词条不参与；`IsAffixSelectedElsewhere` 供 UI 二次校验；`SetInherent` / `SetRandom` 装配同类型词缀时抛 `InvalidOperationException`，同槽位重选 / 换档不受限。`BuildDataTransfer.ApplyMemoryArray` 导入时检测占用冲突并写入警告后跳过，避免旧存档携带重复词缀。
- **App**：`MemoryPickerCandidateViewModel` 新增 `OccupiedSlotLabel` / `IsDuplicateBlocked` / `CanPick` / `OccupiedBadgeText`（与装备页 `EquipmentAffixCandidateViewModel` 同构），选择命令在禁用时为空操作；`MemoryEditorViewModel.OpenPicker` 传入当前追忆其他槽位占用标签，`OnCandidatePicked` 二次校验；`CharacterView.xaml` 的 `MemoryPickerItemStyle` 增加 `IsEnabled=False` 置暗样式，候选模板新增「已选于{槽位}」红色徽标，选择器标题注明「固有 / 随机不重复同类词缀」。
- **测试**：`MemoryTests` 新增 `InherentAndRandomAffixes_CannotRepeatSameType`、`BuildDataTransfer_Import_DropsDuplicateMemoryAffixTypes`；WPF 冒烟验证候选徽标 / 禁用与视图布局渲染。全量 **901 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。

## 44. 纠缠体系增伤与「法术纠缠 → 纠缠技能」核心规则（2026-12-29）

> 用户要求（原文）：「计算明细中目前缺少纠缠体系的增伤，纠缠体系增伤规则如下，这些规则要写到核心里：被法术纠缠辅助的技能视为纠缠技能，他能适配所有“纠缠”增伤，同时他计算伤害的时候要计算怪物附加的纠缠数量，默认怪物附身1，点出奇幻莫测后再+1. 同时激活纠缠数量等于怪物可附身的纠缠数量。 纠缠数量上限不影响伤害」。
> 本节为纠缠伤害计算的最高优先级口径，覆盖第 34 节中 `ActiveCount = min(Cap, 对单可附着数)` 的旧公式。
> **2026-12-29 追加口径（覆盖本节 44.2 中「上限不影响伤害」与「未纳入纠缠同调」的旧表述）**：① 默认 1 个附身纠缠、核心天赋「奇幻莫测」点亮后 2 个，纠缠技能伤害按敌人最大附身数量乘算（点奇幻莫测后翻倍）；② 拥有「纠缠同调」时除「额外 +25% 法术伤害」外，再按（纠缠数量上限 − 可附身纠缠数量）× 40% 额外增伤（默认上限 2、可附身 1 → +40%）。

### 44.1 纠缠技能判定与「纠缠」标签适配

- **判定**：辅助技能「法术纠缠」（id `Spell_Tangle`，`TangleResolver.SpellTangleSupportId`）辅助的主动技能视为**纠缠技能**（`TangleResolver.IsTangleSkill(skill, resolvedSupports)`；若技能自带「纠缠」标签也算）。`CalculatorComputation.Compute` 对当前所选主技能与其挂载辅助（`resolvedSupports`）计算一次 `isTangleSkill` 并透传到 `AffixStatCalculator.Calculate`、`DpsCalculator.Calculate`、`SupportDamageResolver.Resolve`；`CalculatorViewModel.BuildMergedDamageBonusResult` 按当前所选行辅助槽（`_state.Skills.GetSupport`）计算 `isTangleSkill` 供「伤害加成」合并行展示。
- **适配所有「纠缠」增伤**（`isTangleSkill = true` 时把「纠缠」视为技能已拥有的标签）：
  - **「纠缠伤害」普通增伤**（如神格小型天赋 `+9% 纠缠伤害 / +5% 纠缠持续时间`）：`CollectTaggedNormalDamageContributions(..., isTangleSkill)` 匹配标签 `纠缠` → 计入普通增伤池（`DpsCalculator` 的 `genericPct` 与 `genericContribs`，以及计算页「伤害加成」合并行与明细）。非纠缠技能不匹配「纠缠伤害」。
  - **「额外 …纠缠伤害」额外增伤**（若存在）：`ExtraDamageLabelApplies(label, skill, isAttack, out elements, isTangleSkill)` 在标签提取 `tag == "纠缠"` 且 `isTangleSkill` 时适用（全部元素）；`ExtraDamageLabelApplies` 原有中文标签排除项（受到 / 持续 / 召唤物等）保持不变。
  - **「纠缠伤害加深」**：见 44.2。
- **每有 1 个激活纠缠放大**：`MaterializeSegments` 对「每有 1 个激活纠缠，…」分段乘 `StackScale = ActiveCount`，`SupportDamageResolver` 对「纠缠聚势」等含「每有 1 个激活纠缠」的辅助按 `activeTangleCount`（= `tangle.ActiveCount`）放大，二者均使用本节新 `ActiveCount`。

### 44.2 怪物附身、激活纠缠数量与纠缠伤害加深

- **怪物附身与激活纠缠数量（`TangleResolver`）**：
  - 基础怪物附身 `BaseAttachPerEnemy = 1`（默认对单怪物附身 1 个纠缠）。
  - `ExtraAttachBonus` = Σ「你可以对敌人附着 N 个额外纠缠」（如知识之神 12 点核心天赋「奇幻莫测」`+1`、项链至臻前缀「你可以对敌人附着 1 个额外纠缠」`+1`；保留召唤物/魔灵与条件分句排除）。
  - 怪物可附身纠缠数量（对单可附着数）`AttachLimitPerEnemy = max(0, 1 + ExtraAttachBonus)`。默认 1，点出奇幻莫测后为 2（标准模板 `全T2月1.json` 已点奇幻莫测 → 激活纠缠数量 = 2）。
  - **激活纠缠数量 `ActiveCount = AttachLimitPerEnemy`**（等于敌人最大附身数量），**不按纠缠数量上限 `Cap` 截断**。
  - **纠缠技能伤害按敌人最大附身数量乘算**（`DpsCalculator.Calculate(..., isTangleSkill, tangleAttachCount: tangle.AttachLimitPerEnemy)`）：默认附身 1 → ×1，核心天赋「奇幻莫测」/ 项链前缀等额外附着 +1 后附身 2 → 纠缠技能整体伤害 ×2；非纠缠技能不受该乘算影响。「每有 1 个激活纠缠，…」类词缀与辅助仍按 `ActiveCount` 独立放大，与附身乘算叠乘。
  - **纠缠同调机制（`TangleResolver.HasTangleHarmony` / `ResolveHarmonyContribution`）**：词缀列表含「拥有纠缠同调」（知识之神核心天赋「似曾相识」/ 同名神格石板核心）时，除该行自带的「额外 +25% 法术伤害」外，再按 **`(纠缠数量上限 Cap − 敌人最大可附身数量 AttachLimitPerEnemy) × 40%`** 提供独立额外伤害乘区（`1 + percent/100`），同时计入面板「额外伤害加成」行与秒伤明细（贡献 `CustomLabel = "纠缠同调"`）。基础 `Cap = 2`、可附身 1 → 额外 +40%；点出奇幻莫测后可附身 2 → +0%；上限 +2（Cap = 4）、可附身 1 → +120%。`Cap = clamp(2 + CapBonus, 0, 4)`（含哨卫上限转换），仅决定同调剩余空位，不改变附身数量。
  - 「其他 · 纠缠数量」行值 = `ActiveCount`，4 卡为：基础怪物附身 1 / 额外附着合计 / 怪物可附身数量 / 激活纠缠数量（附同调上限说明）。
- **纠缠伤害加深（`+#% 纠缠伤害加深`）——独立乘区**：
  - 来源：法杖 / 锡杖至臻后缀（T2 如 `+(40-50)%`、`+(80-100)% 纠缠伤害加深`）、项链至臻前缀第二行（`你可以对敌人附着 1 个额外纠缠\n+(20-25)% 纠缠伤害加深`）、传奇装备「旧怨」等。通用伤害正则因负向前瞻不含「伤害加深」，故由专用正则 `TangleDeepenRegex` 解析（区间取上限、天赋按点数放大、排除召唤物/魔灵；走 `MaterializeSegments` 支持「每有 1 个激活纠缠」叠乘）。
  - 适用与计算：仅对**纠缠技能**生效（非纠缠技能不享受）。各来源加深百分点**相加**后作为一个独立乘区 `deepenFactor = max(0, 1 + Σ加深% ÷ 100)`，**只乘一次**，不逐条相乘，也不并入普通增伤池。
  - **DPS**：`ComputeExtraDamageByElement(..., isTangleSkill)` 在 `isTangleSkill` 时把加深汇总为单条 `Extra` 汇总贡献（`ItemTitle = "纠缠伤害加深"`）加入各元素乘区列表，`DpsCalculator` 各元素 `extraFactor` 自动乘入该独立乘区一次，并计入秒伤明细来源。
  - **计算明细（「额外伤害加成」行与弹窗）**：`AffixStatCalculator.Calculate(..., isTangleSkill)` 把 `tangleDeepenSources`（`isTangleSkill` 时的全部加深来源）传给 `CalcExtraDamageBonusRow`：行乘区 = 纯额外词缀乘积 `extraFactor` × 双倍几率 `doubleFactor` × `deepenFactor`；`deepenSources` 以 `Kind = Percent` + `CustomLabel = "纠缠伤害加深"` 逐条放进明细 `Contributions`，使明细弹窗出现独立的 **「纠缠伤害加深」合并分组**（组头显示加深合计 `+N%`），点击展开可查看每一条来源装备/天赋，滚动正常。

### 44.3 测试与验证

- 新增 `tests/TorchlightBuild.Core.Tests/TangleSystemDamageTests.cs` **5 个 `[Fact]`**：法术纠缠赋予纠缠技能身份并适配 `+9% 纠缠伤害`（进普通池与合并行、DPS 按普通池放大）；默认激活 1、奇幻莫测后 2、数量上限 0~4 均不改变激活数与 DPS、每激活纠缠词缀按新激活数放大；纠缠伤害加深作为单乘区（×1.70 而非逐条乘积）仅对纠缠技能进额外行与 DPS（DPS 比值严格 1.70）且不进普通池；`ExtraDamageLabelApplies` 纠缠标签判断；项链双行前缀（额外附着 + 加深）同时解析且多条额外附着叠加正确。
- 全量 **906 项**测试通过（合并远端追忆改动后 901 + 本节新增 5），Release 构建 0 警告 0 错误；按标准模板 `计算模板/全T2月1.json` 验证模板默认含法术纠缠（激活纠缠 = 2）且注入 T2 纠缠加深词缀后额外伤害加成明细出现可展开的「纠缠伤害加深」分组、DPS 同步放大。桌面单文件 exe 已更新。
- **2026-12-29 追加验证（覆盖上文「上限不影响伤害」旧断言）**：`TangleSystemDamageTests` 新增 `TangleSkillDamage_MultipliesByEnemyMaxAttachCount_FantasticFableDoublesDamage` 与 `TangleHarmony_GrantsFortyPercentPerUnusedAttachSlot_IndependentMultiplier`；`AffixScopeFixTests` 新增 `GaleTalent_ExcludesExtraAndSupportSpeed_ButKeepsAuraSpeed` 并更新投射物数量行显示断言（`OtherCalculationRowsTests` 同步），全量 **909 项**测试通过。按标准模板 `计算模板/全T2月1.json` 改动前后基线对比：投射物数量行 **4 → 7**（技能基础 3 + 散射辅助 2 + 契灵 2）、投射物速度 +268.25% 与狂风 ×2.61 **不变**（模板无额外 / 辅助投射物速度，光环「精准投射」+11.25% 计入）、纠缠附身数量 ×1 → ×2 → 秒伤 **4.89亿 → 9.77亿**（模板未点「似曾相识」，同调不生效）。Release 构建 0 警告 0 错误，桌面单文件 exe 已更新。


## 45. 秒伤明细弹窗合并分组口径调整（2026-12-29）

> 用户要求（原文）：「秒伤-计算明细 调整，双倍几率和等级合并到额外乘区中，百分比改为暴击，合并行显示增伤；承伤和穿透合并，显示对怪物额外；冰洁增伤和冰结值合并；施法速度和额外施法速度合并，显示最终速度」。

- 仅调整「秒伤」明细弹窗（`CalculatorViewModel.ApplyDpsDetail`）底部同类合并分组的归属与组头右侧汇总值（`SummaryValueText` / `SummaryHint`），不改任何 DPS 数值与上方四卡/逐元素表。爆裂（特殊技能）分支 `ApplyBurstDpsDetail` 保持原样。
- **合并规则**：
  1. **额外乘区**：原「额外乘区」（`dps.ExtraContributions`）+ 原「双倍几率」（`DoubleDamageChance` 行 `Contributions`）+ 原「技能等级」（各等级来源与等级加成汇总行）统一使用 `CustomLabel / kindLabel = "额外乘区"` 合并为一组；组头汇总显示含双倍几率乘区与技能等级额外增伤后的参考乘积 `×Π(1+额外%/100) × 双倍几率乘区 × 技能等级额外增伤系数`（提示注明各元素按实际适用乘区结算）。
  2. **暴击**（原「百分比」组）：`dps.CritContributions` 的 `CustomLabel` 统一改为 `"暴击"`（原 `CustomLabel` 为空导致回退成「百分比」标签）；组头汇总不再把暴击值%与暴击伤害%直接相加，改为显示**暴击增伤** `+(CritExpectation − 1) × 100%`（提示中给出暴击率 / 暴击伤害 / 暴击期望倍率）。
  3. **对怪物额外**（原「承伤」+「穿透」）：`dps.PenetrationContributions` 与怪物护甲、怪物抗性配置行统一用 `kindLabel = "对怪物额外"` 合并；组头汇总显示 `对怪承伤 ×N`（各元素承伤系数一致时取该值，不一致时显示 `×min~max` 区间），提示中列出各元素具体承伤系数。
  4. **冰结增伤**（原「冰结增伤」+「冰结值」，并纳入冰结效果来源）：仅在怪物被冰结（`Frostbite.IsActive`）时显示；冰结值行与冰结效果行的词缀贡献均用 `CustomLabel = "冰结增伤"` 并入，组头汇总显示冰结增伤乘区 `×Factor`（提示给出冰结值、实际冰结效果与额外%公式）。
  5. **速度组**（`dps.SpeedKind`：法术为「施法速度」、攻击为「攻击速度」）：普通速度%与额外速度词缀均归入该组（`CustomLabel = dps.SpeedKind`），组头汇总改为显示**最终速度** `dps.Speed 次/秒`（提示给出基础速度 ×(1+普通提高%)×额外乘区 = 最终速度）。
- **通用支撑**：`SetDetailContributions` 与 `DetailContributionGroupViewModel` 新增可选参数 `groupSummaryOverrides`（按组名覆盖 `SummaryValueText` 与 `SummaryHint`），未传入时完全走原有自动合计/参考积逻辑，不影响其他属性明细弹窗。
- **验证**：导入标准模板 `计算模板/全T2月1.json` 实测打开「秒伤」明细，分组由 11 个收敛为 7 个：`普通增伤 +810.5%`、`元素增伤 +214%`、`额外乘区 ×997.529（28 条）`、`施法速度 5.59 次/秒`、`暴击 +125.43%`、`对怪物额外 对怪承伤 ×0.806`、`冰结增伤 ×1.81`；全量测试通过，桌面单文件 exe 已更新。


## 46. 生命 / 魔力 / 护盾每秒回复机制（2026-12-30）

> 用户要求（原文）：「生命,魔力,护盾回复机制实现 / 增加计算页, 生存菜单下增加每秒生命回复,每秒魔力回复,每秒护盾回复 三行 / 需要注意的是主要影响词条是 每秒基础回复,每秒百分比回复,自然恢复回复速度,返还,灵药技能回复 / 还返机制说明, 返还最大值为30%封顶, 基础为0% 默认间隔0.5秒 返还的时候已损失护盾和生命按照最大生命和护盾的80%来计算」。

### 46.1 三行公式（最高优先级口径）

- **每秒生命回复**（`CalcAffixStatRow.LifeRegenPerSecond`）：
  `所有每秒自然回复（固定值） + 所有每秒自然回复百分比 × 生命最大值 + min(生命返还合计, 30%) × 生命最大值 × 80% × (1 ÷ 生命返还间隔) + 灵药技能每秒生命回复`。
  - 「生命自然回复速度」按用户给定公式**不乘入**生命回复总值，仅在明细贡献里标注「生命自然回复速度（当前口径未乘入）」供核对。
  - 基础生命自然回复为 0、生命返还基础 0%。
- **每秒魔力回复**（`CalcAffixStatRow.ManaRegenPerSecond`）：
  `(角色基础魔力回复速度 + 所有每秒自然回复魔力词条) × (1 + 魔力自然回复速度) × 额外魔力自然回复速度乘区 + 灵药技能每秒魔力回复`。
  - 角色基础魔力回复速度经 tlidb 帮助手册确认为 **`7 魔力/秒 + 1.75% 最大魔力/秒`**（`GameConstants.BaseManaRegenPerSecond` / `BaseManaRegenPercentPerSecond`），在明细四卡「角色基础魔力回复」展示。
  - 「所有每秒自然回复魔力词条」同时计入固定值（`每秒自然回复 N 魔力`、`N 魔力每秒自然回复`）与百分比（`每秒自然回复 N% 魔力`，按最大魔力折算），再加上「额外 +N% 魔力自然回复速度」独立乘区；灵药技能每秒魔力回复**不乘**回复速度乘区。
- **每秒护盾回复**（`CalcAffixStatRow.ShieldRegenPerSecond`）：
  `20% 基础护盾充能 × (1 + 护盾充能速度) × 额外护盾充能速度乘区 ÷ 护盾充能间隔缩短系数 + min(护盾返还合计, 30%) × 护盾最大值 × 80% × (1 ÷ 护盾返还间隔)`。
  - 基础护盾充能 = `20% × 最大护盾`（`GameConstants.ShieldRechargePercentPerSecond`，未受伤 2 秒后开始）；最大护盾为 0 时无法充能。
  - 「额外 +N% 护盾充能速度」独立相乘；「额外 -N% 护盾充能间隔」按 `间隔 ÷ 0.5` 缩短比例提高每秒充能，不作用于护盾返还间隔。

### 46.2 常数、口径与词缀范围（`RecoveryCalculator` / `GameConstants`）

- 常数：`RegainCapRatio = 0.30`（返还封顶 30%）、`RegainIntervalSeconds = 0.5`（基础返还间隔，生命与护盾独立）、`RegainLostPoolRatio = 0.80`（已损失生命 / 护盾按最大值的 80% 估算）、`MinRegainIntervalSeconds = 0.05`（下限防止除零）、`AncientHatredLifeRegainIntervalReductionCapPercent = 65.0`。
- 走 `AffixStatCalculator.MaterializeSegments` 预处理（天赋点数 `Mult`、祝福层数 `StackScale` 与条件开关由 `BlessingSegmentEvaluator` 统一判定），再按 `/` 拆分并列子段分别解析：
  - 自然回复：`每秒自然回复 N 生命 / N% 生命 / N 魔力 / N% 魔力 / 最大生命和最大魔力`、`N 生命或魔力每秒自然回复`（光环写法）；放行无条件行与「拥有聚能祝福时，每秒自然回复…」「每有 1 层坚韧祝福，每秒自然回复…」，速率层只做开关放行，避免祝福层数二次放大。
  - 返还：`+(23-25)% 生命返还`、`+(23-25)% 护盾返还`、`+(16-17)% 生命返还与护盾返还`；排除「返还间隔 / 返还量 / 转换为持续回复」机制描述、召唤物与条件行。
  - 返还间隔：`额外 -N% 返还间隔`（生命与护盾均生效）、`额外 -N% 生命返还间隔`、`额外 -N% 护盾返还间隔`，各来源相乘。怒影专属追忆复苏「先古憎恶」把护盾返还间隔的额外加成同步作用于生命返还间隔，减益封顶 -65%。
  - 自然回复 / 充能速度：`生命自然回复速度`（仅展示）、`魔力自然回复速度`（普通相加、额外独立乘区）、`护盾充能速度`（普通相加、额外独立乘区）；额外 `护盾充能间隔` 只影响充能部分。
  - 灵药技能回复：从计算页主动技能栏采集同时带「灵药」与「回复」标签的技能（`CalculatorViewModel.RunRefreshAsync` → `ElixirRegenSkillSnapshot`），经 `CalculatorComputation.Compute` 用 `SkillLevelResolver.Resolve` 解析有效等级与文本后交给 `RecoveryCalculator`；匹配「在 N 秒内回复 X 生命 / X% 最大生命 / X 魔力 / X% 最大魔力」折算为每秒。药香师（`SageTraitCalculator.ElixirEffectBonusPercent`）时按灵药技能效果系数缩放。
- 条件排除：移动时、受到持续伤害时、击败时、召唤物 / 魔灵等归属或触发类文本不计入；祝福条件行按配置项开关与层数生效。
- 结果接入：`CalcAffixStatRow` 新增三项并列入 `AffixStatCalculator.IsSpecialStatRow`，由 `RecoveryCalculator.Calculate` 构造 `StatAffixResult`，经 `CalculatorComputation.Compute` 合并进 `StatResults`；`CalculatorViewModel` 的生存分组在「生命 / 护盾 / 魔力」之后、「护甲」之前插入三行，`LinkedStat` / `LinkedCalcRowMap` / `DetailStatKind` 同步，点击可复用现有四卡 + 词缀来源明细弹窗。

### 46.3 测试与标准模板验证

- 新增 `tests/TorchlightBuild.Core.Tests/RecoveryCalculatorTests.cs` **8 个 `[Fact]`**：空词缀游戏基础值；自然回复固定 / 百分比 / 光环 / 天赋点数；条件与召唤物排除且祝福条件生效；返还 30% 封顶 + 80% 已损池 + 默认 / 修改间隔；护盾充能速度与充能间隔乘算；灵药技能按时长折算与药香师加成；标准模板三行有限值与祝福来源；**`CalculatorComputation.Compute` 全链路 `StatResults` 三行集成断言**。
- 标准模板 `计算模板/全T2月1.json` 改动前基线不受影响，改动后通过 `CalculatorComputation.Compute` 验证：最大生命 1959 / 最大魔力 510 / 最大护盾 6289 → `每秒生命回复 0`、`每秒魔力回复 17.965`（`7 + 1.75%×510 + 聚能祝福 0.4%×510`）、`每秒护盾回复 1257.8`（`20%×6289`）。
- 真实 WPF `Window` 挂载 `CalculatorView` + `MainViewModel.ImportFromJson` 加载标准模板冒烟：生存分组按「生命 / 护盾 / 魔力 → 每秒生命回复 0/秒 → 每秒魔力回复 17.97/秒 → 每秒护盾回复 1257.8/秒 → 护甲」显示，点击「每秒魔力回复」打开明细弹窗（标题「每秒魔力回复 · 词缀影响明细」，四卡 `角色基础魔力回复 15.93` / `每秒自然回复魔力词条 2.04` / `魔力自然回复速度乘区 ×1` / `每秒魔力回复 17.97/秒`，含聚能祝福 1 条来源），窗口渲染无异常。
- 全量 **917 项**测试通过（本功能前 909 → 新增 7 项单测 + 1 项集成测试），Debug / Release `dotnet build TorchlightBuild.sln` 均 0 警告 0 错误；按第 3 节命令发布压缩单文件 `TorchlightBuild.App.exe`（`artifacts/publish`）。


## 47. 淘汰机制理论收益折算（2026-12-30）

> 用户要求（原文）：「淘汰机制实现, 淘汰机制的计算为直接把淘汰词条的理论收益加入额外增伤中 例如淘汰生命低于 18%的目标 则计算为 100/(100-18)-1=0.2195121951; 计算淘汰增加21.9%额外伤害」

- **核心公式**（`EliminationCalculator.GainPercentForThreshold`）：淘汰生命低于 `N%` 的敌人 → 理论额外增伤百分点 = `[100 / (100 − N) − 1] × 100`；`N = 18` → `+21.9512195122%`（展示为 `+21.95%`），`N ≤ 0` 或 `N ≥ 100` 返回 0。
- **词缀识别**（`EliminationCalculator.EliminationThresholdRegex`）：匹配「淘汰 … 生命(值)?低于 N% 的敌人」，兼容「攻击击中时 / 造成伤害时 / 击中时 / 暴击可以 / 如果最近格挡过 / 造成持续伤害时」等触发前缀与「淘汰 12 米内生命值低于 15%」等范围修饰；括号区间 `(min-max)%` 按全库口径取上限（如 `(5-7)%` 取 7%）；无生命阈值的「有 N% 概率淘汰 10 米内非劲敌」「淘汰劲敌时，失去…」不匹配。
- **排除范围**：整句含「召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物」等非自身伤害归属时不计入（如「智械召唤物造成伤害时，淘汰生命值低于 (18-22)% 的敌人」）。复用 `AffixStatCalculator.MaterializeSegments`（天赋点数 `Mult`、祝福层数 `StackScale` 与条件判定同口径）。
- **接入**：每条淘汰收益作为 `StatAffixContributionKind.Extra`、`CustomLabel = "淘汰增伤"` 的独立额外乘区，注入 `AffixStatCalculator.Calculate` 的「额外伤害加成」与「输出」行（并附公式提示），以及 `ComputeExtraDamageByElement` 的全部 5 元素额外乘区（秒伤同步放大）。多条淘汰按独立乘区相乘，不取最大值。
- **验证**：新增 `tests/TorchlightBuild.Core.Tests/EliminationCalculatorTests.cs` **8 个 `[Fact]`**：理论公式、核心天赋 / 装备区间 / 击中写法解析、召唤物与无阈值机制排除、天赋点数与祝福层数放大、额外伤害加成与输出行、多来源相乘、按元素额外乘区与标准模板 `CalculatorComputation.Compute` 全链路 DPS 比值严格等于 `1 + 21.9512%`。全量 **925 项**测试通过，Debug / Release 构建 0 警告 0 错误。


## 48. +20% 基础属性加成直接计入英雄追忆基底词条（2026-12-29）

- **需求**：稀有 / 至臻英雄追忆概率获得的「+20% 基础属性加成」不再只是可选栏状态，直接加入该追忆基底词条（基础属性词条）的计算与显示。
- **Core**：`MemoryState.BaseAttributeBonusScale` = `HasBaseAttributeBonus20 ? 1.2 : 1.0`；`ValueScaleFor(Base)` = `BaseAndRandomValueScale * BaseAttributeBonusScale`（与 0 号槽复苏减免相乘叠加），固有词条仍 ×1.0、随机词条仍仅受 `BaseAndRandomValueScale` 影响；`BaseAffixValue` / `BaseAffixText` 统一走 `EffectiveAffixValue` / `EffectiveAffixDisplayText`，使角色页基底词条行、左侧「追忆属性」汇总、`MemoryCalculator.Summarize`、`MemoryAttributeListBuilder`、`BuildAffixList` 全部联动。`BuildAffixList.BuildMemoryGroup` 副标题追加「· 基础属性 +20%」。`BuildDataTransfer` 的 `MemorySlotSnapshot` 新增 `BaseAttributeBonus20` 并支持导出 / 导入往返（卓越品质携带该标记时忽略并写入警告）。
- **App**：`MemoryEditorViewModel.BaseAttributeBonusText` 与角色页底部说明明确「已直接 ×1.2 计入本件追忆基底词条数值与计算」；切换「基础+」通过 `OnMemoryEdited` 触发 `_state.NotifyMemoriesChanged()` 刷新计算页与汇总。
- **测试**：`MemoryOptionalSlotsTests` 更新 `OptionalSlots_DoNotConsumeOriginalAffixSlotsOrSummary` 断言，新增 `BaseAttributeBonus20_DirectlyScalesBaseAffixDisplayAndCalculation`、`BuildDataTransfer_RoundTripsBaseAttributeBonus20`；WPF 冒烟验证编辑弹窗基础词条 `+110 力量 → +132 力量` 与左侧「追忆属性」汇总同步。合并后全量 **908 项**测试通过，App Release 编译 0 警告 0 错误，桌面单文件 exe 已更新。


## 49. 法术迸发机制（2026-12-30）

> 用户要求（原文）：「迸发基础为0层, 只有通过"法术迸发上限"词缀来获得迸发层数, 配置页增加每秒迸发触发次数配置,用户可以自己填写迸发频率,最小填写0.5,最大填写30 / 迸发增伤计算规则为 每秒迸发触发次数 * 迸发层数 * 迸发专有增伤乘区 / 例如 迸发每秒触发5次, 迸发层数为6 迸发额外增伤合计为 146% 那么迸发的增伤计算为 5*6*(1+1.46),迸发增伤为额外增伤 / 计算tab中, 击中菜单下增加 法术迸发充能速度行; 计算所有法术迸发充能速度合计, 该行不参与伤害计算,实际法术迸发频率直接使用配置页中的配置」

- **核心公式**（`SpellBurstCalculator`）：迸发基础 0 层，层数仅由「法术迸发上限 +N / #」与「+N 法术迸发上限」词缀合计获得；迸发专有增伤乘区 = `1 + Σ「法术迸发释放的(被辅助)技能额外 N% 击中伤害」÷ 100`；迸发增伤百分点 = `每秒触发次数 × 迸发层数 × 专有增伤乘区 × 100`（示例 `5 × 6 × 2.46 = 73.8 → +7380% 额外增伤`），作为单条独立 `Extra` 贡献（`CustomLabel = "迸发增伤"`）注入「额外伤害加成」「输出」与秒伤 5 元素额外乘区。
- **词缀口径**：区间取上限、天赋点数与祝福层数复用 `MaterializeSegments`；组合词缀按 `/` 拆子段分别解析；排除召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物 / 地面蓄能等归属及条件、触发、减半、「每 +X% 法术迸发充能速度，…最多…」等静态不可判定条款。迸发专有增伤条款从通用「额外伤害加成」与 `ComputeExtraDamageByElement` 中剔除，避免与迸发增伤重复计算。
- **配置与显示**：`GameConstants` 新增 `Min/Max/DefaultSpellBurstTriggersPerSecond = 0.5 / 30 / 0.5`；`BuildState.SpellBurstTriggersPerSecond` 钳制并发 `ConfigurationPropertyName`；`BuildDataTransfer.ConfigurationSnapshot` 同步导出导入。配置页「角色状态」增加「每秒迸发触发次数」输入框（0.5~30，失焦恢复）；计算页「击中」分组新增 `CalcAffixStatRow.SpellBurstChargeSpeed`「法术迸发充能速度」行与明细，仅合计所有充能速度百分点、不参与伤害计算，实际触发频率始终取配置页输入。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SpellBurstCalculatorTests.cs` **11 项 `[Fact]`**；全量 **938/938** 测试通过，Debug / Release 构建 0 警告 0 错误。按 2026-12-30 新流程不编译 EXE、不提交 git。


## 50. 编年史 13 类状态、状态效果词缀与通用占位词条清理（2026-12-30）

> 用户要求（原文）：「实现:法术激进,攻击激进,刚猛,瘫痪,软弱,火焰渗透,闪电渗透,冰冷渗透,邪祟,折磨,战意,迷踪,屏障. 根据wiki中的说明实现这些状态; 计算这些的时候需要同时实现类似 "+(85-100)% 攻击激进效果" 和 "+2% 控制类状态效果" 词缀对状态的提高, 如果存在多层状态,则默认满层. 并在配置页中增加配置 / 配置项中增加怪物拥有 "瘫痪,软弱,火焰渗透,闪电渗透,冰冷渗透",角色拥有"法术激进,攻击激进,刚猛,邪祟,折磨" 配置 / 词缀库中的通用词条来自哪里, 如果没有正确的来源(特性,装备,天赋,契灵,神格) 删除这些通用词条」

- **13 类状态口径**（`Core/Calculation/StatusEffectResolver.cs` + `GameConstants`，来自 tlidb 帮助手册 / 状态页；多层 / 多值状态默认满层：折磨 3 层、战意 100 点、迷踪 100 点）：
  - 角色输出：法术激进（施法速度与法术伤害额外 +7%，位移冷却回复 +7%）、攻击激进（攻击速度与攻击伤害额外 +5%，移动速度 +10%）、刚猛（额外 +10% 物理伤害且物理无法转化，受到伤害额外 -3%）、邪祟（额外 +7% 腐蚀伤害，凋零与恶化持续时间 +7%）、折磨（每层 +5% 持续伤害，满 3 层 = +15%，仅持续伤害技能）、战意（每点 +2% 暴击值，满 100 点 = +200% 暴击值）；
  - 角色防御：迷踪（每点 +0.25% 几率避免伤害，满 100 点 = 25%，折算承伤 ×0.75）、屏障（获得最大生命与最大护盾之和 20% 防御罩，吸收击中伤害 50%，仅击中承伤 ×0.5）；
  - 怪物承伤：瘫痪（受到伤害 +15%，控制类状态）、软弱（受到法术伤害 +15%，仅法术技能）、火焰 / 闪电 / 冰冷渗透（受到对应元素伤害 +13%，并分别降低技能范围 8% / 攻击速度 5% / 移动速度 5%）。
- **状态效果词缀**：正则识别「法术激进效果 / 攻击激进效果 / 刚猛效果 / 瘫痪效果 / 施加的瘫痪效果 / 软弱效果 / 三渗透效果 / 邪祟效果 / 折磨效果 / 战意效果 / 迷踪效果 / 控制类状态效果 / 控制状态效果 / 屏障吸收量 / 屏障吸收比例」，实际效果 = `(100% + 普通提高合计) × Π(1 + 额外效果% ÷ 100)`，区间取上限并乘天赋点数；`+(85-100)% 攻击激进效果` → 效果 ×2（攻击伤害/速度 +10%）、`+2% 控制类状态效果` → 瘫痪 +15% → +15.3%、`+40% 火焰渗透效果` → +13% → +18.2%。排除召唤物 / 魔灵 / 智械 / 幻影 / 哨卫 / 宠物 / 敌人 / 受到 / 如果 / 最近 / 每 / 几率 / 上限 / 固定为 / 该技能 / 被辅助技能 / 暴击时 / 范围内 / 最多 / 基础效果等条件、归属与触发文本。正则必须带 `(?<pct>%)` 命名组才能复用 `AffixStatCalculator.MatchGenericOtherStat`。
- **接入计算与配置**：`StatusConfig`（13 个 bool 开关）/ `StatusSnapshot` / `StatusDamageProfile` 纳入 `CalculatorComputationInput.Statuses` 与结果 `Statuses`；角色状态进入 `DpsCalculator`（速度、暴击值、元素额外乘区、怪物承伤）与 `SurvivalValueCalculator`（刚猛 / 迷踪全承伤、屏障击中承伤）；`BuildState` / `BuildDataTransfer.ConfigurationSnapshot` 同步 13 个开关并支持 BD 导出导入。`ConfigView` / `ConfigViewModel` 左卡「角色状态」新增角色状态组（含满层说明），右卡「怪物属性」新增怪物状态组；配置变更触发计算页刷新。
- **词缀库通用占位词条清理**：查明词缀库页原 13 条「通用词条」来自 `AffixSeedData.CreateDefinitions()`（骨架阶段占位示例，注释明确「所有数值都是占位示例，不是游戏真实数值」，无特性 / 装备 / 天赋 / 契灵 / 神格来源）。已从 `AffixCatalogBuilder.Build()` 完全移除该来源及 `GeneralLibraryLabel` / `FromGeneralAffix`，`AffixLibraryViewModel` 摘要去掉「通用」计数；词缀库页现为 **6 个真实来源共 5646 条**（追忆 234 + 天赋 1014 + 装备 2534 + 高塔序列 111 + 传奇装备 1670 + 追忆复苏 83）。`AffixSeedData` 类仅保留作单元测试夹具，不得重新接入词缀库页。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/StatusEffectTests.cs` **7 项 `[Fact]`**（覆盖 13 类 wiki 基础数值、满层、状态效果词缀公式与排除项、秒伤 / 生存联动；其中首轮运行捕获并修复了 `StatusEffectResolver` 正则缺失 `pct` 组导致所有状态效果词缀失效的缺陷）；更新 `AffixCatalogTests` 为 6 来源 5646 条并断言 13 条种子词条不出现在词缀库页。全量 **944/944** 测试通过，0 警告 0 错误。


## 51. 持续伤技能体系：持续模式、持续点伤、加剧、收割与地面蓄能（2026-12-30）

> 用户要求（原文）：「持续伤技能实现,烈焰之经等技能词缀中有 "每秒造成XXX持续火焰伤害"的技能 ,默认技能模式使用持续模式 … 持续伤词缀计算. 实现每秒加剧值,加剧效果,收割时间,收割冷却速度的计算; 第一步先将这些数值计算增加到计算tab的持续菜单下,同步修正未实现词缀清单中词缀的实现状态 … 增加持续秒伤行 持续秒伤行在核心菜单下,只有技能模式选择持续模式才会显示 … 增加地面蓄能速度行」

- **持续技能与默认模式**：`DotDamageCalculator.IsDotSkill(skill, level)` 以当前有效等级文本是否匹配「每秒造成 X 持续（物理|火焰|冰冷|冰霜|闪电|腐蚀）伤害」判定；`CalculatorViewModel` 选择此类技能（如烈焰之径）时经 `ApplyDefaultCalcModeForSkill` 自动把「计算模式」切换为「持续」；用户手动切回「直击」不会被反复覆盖。`CalculatorViewModel.SelectedCalcMode` 切换时仅更新核心分组：`_dotDpsStat`「持续秒伤」行仅在「持续」模式显示。
- **持续菜单 24 行**（`CalculatorView` 持续分组，全部 `LinkedStat` 可点开四卡明细，`DetailStatKind.ContinuousDps` 对应核心「持续秒伤」）：
  - 五系技能持续点伤：物理 / 火焰 / 冰霜 / 闪电 / 腐蚀持续点伤——仅取所选技能描述「每秒造成 X 持续 Y 伤害」中的秒伤数值（不叠加其他来源；烈焰之径 Lv.20 = 932），其他技能为 0。
  - 异常点伤：创伤 / 点燃 / 凋零点伤 =（「附加 X - Y 基础 Z 伤害」区间均值 + 武器一基础点伤 ×「获得附加点伤 A% - B% 的基础 Z 伤害」区间均值百分比）× 对应层数上限。武器一基础点伤 = `BasicFlatDamageCalculator.ComputeWeaponBaseFlat`（固有物理与「该装备附加」局部物理 ×(1 +「该装备物理%」)+ 局部非物理，五系之和）；示例 150-150 物理、+90% 该装备物理、该装备附加 100-120 火焰 → 285 + 110 = 395 基础点伤；`获得附加点伤 100%-120% 的基础凋零伤害` → 395 × 110% = 434.5。
  - 层数上限：点燃默认 1（「+N 点燃上限」增加）、凋零默认 30、创伤默认 1（「+N 创伤上限」增加）；异常点伤默认乘对应层数上限。「额外造成 N 层点燃」是独立词缀，不增加上限、不影响点伤。`持续点伤` 行 = 五系技能持续点伤 + 创伤点伤 + 点燃点伤 + 凋零点伤。
  - 加剧：`每秒加剧值` = min(100, Σ「+X 每秒施加加剧值」+「每 +N% 加剧效果，+M 每秒施加加剧值」按 `floor(加剧效果普通提高% ÷ N) × M` 折算，负号支持减量)；`加剧效果`/`额外加剧效果` 复用 `(100% + 普通合计) × Π(1 + 额外%)` 口径（行值 = 实际 − 100%）；`加剧额外增伤` 倍率 = `1 + 每秒加剧值 ÷ 100 × (1 + 普通加剧效果%) × Π(1 + 额外加剧效果%)`（每点加剧值 +1% 额外持续伤害）。
  - 收割：`基础每秒收割时间` = Σ 词缀「造成持续伤害时，收割 X 秒（持续 / 创伤 / 凋零 / 点燃）伤害」的 X（区间取均值，如 `(0.28-0.3)` → 0.29）；`收割时间` = 普通 / 额外「收割时间」按通用公式；`收割冷却速度` 匹配「收割回复速度 / 收割冷却回复速度 / 收割冷却速度」；`收割系数 = 基础每秒收割时间 × (1 + 收割时间) × (1 + 收割冷却速度)`。
  - `地面蓄能速度` = 通用「地面蓄能回复速度」按 `(100% + 普通%) × Π(1 + 额外%)`（行值 = 实际 − 100%）。
  - **持续伤害专属词缀 3 行**（`DotDamageBonus` 持续伤害加成 / `DotElementDamageBonus` 元素持续伤害加成 / `DotExtraDamageBonus` 额外持续伤害加成，2026-12-30 T-08）：仅 `DamageCalcMode.Dot` 模式收集与生效，直击 / 召唤模式下三行保持 0% / ×1 且不改变角色秒伤。`DotDamageCalculator.CollectDotDamageAffixes` 在 `SplitClauses` 逐句（跳过条件上下文分句）上用 `DotDamageBonusRegex` 匹配 `[+-]?数字% + (可选 物理|火焰|冰冷|冰霜|闪电|腐蚀|元素) + 持续伤害`：
    - 普通 `+N% 持续伤害` → `DotDamageBonus`（与通用普通增伤百分点直接相加，不单独相乘；区间取上限、天赋按 `n/m 点` 投入点数放大）；
    - 元素限定 `+N% 火焰持续伤害` 等 → `DotElementDamageBonus`（仅作用于对应元素持续池；冰霜→冰冷归一化，元素→火焰/冰冷/闪电；元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀））；
    - `额外 +N% 持续伤害` → `DotExtraDamageBonus` 独立乘区 `Π max(0, 1 + 值% ÷ 100)`（如 `额外 -99%` → ×0.01），与通用额外伤害乘区（`ExtraDamageBonus.ExtraFactor`）相乘；`MatchExtraDamageBonus` 已排除标签含「持续」的额外词缀，不再进入通用额外伤害加成行。
    - 排除：受到伤害 / 敌人 / 召唤物·魔灵·智械·哨卫·幻影·宠物归属（如 `+18% 火焰持续伤害\n+18% 召唤物火焰伤害` 只取前一行）、条件分句（`若 / 每 / 当…时 / 拥有…时`，如「拥有迷踪时，额外 +30% 持续伤害」「迷踪获得额外效果：每 1 点迷踪值，+2% 持续伤害」）、范围（`范围内的所有…天赋还获得：+6% 持续伤害`）、占位 `#%`、描述 / 触发文本（每秒造成 X 持续 Y 伤害、持续 X 秒、扩散 / 随机变化、`对最大伤害加成与额外加成的 90% 同样于持续伤害` 等）。
- **持续秒伤**（核心分组「持续秒伤」行，仅持续模式显示）= `Σ_元素 元素持续池 × (1 + (通用/标签普通增伤 + 持续伤害加成 + 该元素持续伤害加成) ÷ 100) × 通用额外伤害乘区 × 额外持续伤害乘区 × 收割系数 × 加剧额外增伤`；元素持续池 = 该元素技能持续点伤 + 归属异常点伤（创伤→物理、点燃→火焰、凋零→腐蚀）；通用普通增伤取合并行 `BuildMergedNormalDamageBonusRow` 的 `PercentTotal`（2026-12-30 修正：原误读 `FlatTotal`（固定值字段恒为 0）导致通用「+N% 伤害」从未作用于持续秒伤；`DotDamageCalculatorTests.ContinuousDps_MatchesSpecifiedFormula` 相应改读 `PercentTotal` 并断言 40），通用额外伤害乘区取 `ExtraDamageBonus.ExtraFactor`（无额外词缀时为 ×1），额外持续伤害乘区取 `DotExtraDamageBonus.ExtraFactor`。
- **条件子句上下文**：`DotDamageCalculator.SplitClauses` 逐行按逗号 / 分号切分并携带「条件上下文」；前置分句为条件（`…时 / …后`、含 若 / 如果 / 每 / 当 / 周围 / 范围 / 生命健康 / 最近 / 触发 / 期间 / 至少 / 敌人）时，后续分句不计入（如「生命健康时，+8 每秒施加加剧值」「对麻痹的敌人，+1 点燃上限」「每有 1 层坚韧祝福，+10 每秒施加加剧值」「周围 10 米内敌人加剧值达到上限时，收割其具有的 X 秒持续伤害」）；「造成持续伤害时 / 造成创伤时 / 造成点燃时 / 造成凋零时 / 造成异常状态时」为允许的通用触发；属性条件「当力量大于敏捷时」等按实际属性判定。`每 +N% 加剧效果，+M 每秒施加加剧值` 在切分前按整行匹配并从直接累计文本中剥离，避免 `+M` 被重复计入。
- **接入**：`CalculatorComputation.Calculate` 新增 `DotCalculationResult? Dot`（`CalcAffixStatRow` 新增 `Dot*` / `GroundChargeRecoverySpeed` / `ContinuousDps` 等行）；`CalculatorViewModel` 构造「持续」分组 21 行、`_dotDpsStat` 并接入 `DetailStatKind` 枚举与明细映射；`ApplyComputationResult` 刷新各行值与 `ContinuousDps` 提示。`Unimplemented` 清单分析器新增持续伤上下文（`p2-dot-skill` / `p2-dot-status-all`）与全状态上下文（`p2-status-all-chromatic`）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/DotDamageCalculatorTests.cs` **8 项 `[Fact]`**（技能文本五系持续点伤、直接异常点伤与层数乘算、武器基础点伤转换例、加剧行与封顶 / 每 X% 折算、收割行与系数、持续秒伤公式、地面蓄能、条件词缀排除）；首轮运行捕获并修复了「每 +N% 加剧效果，+M 每秒施加加剧值」折算失效与条件子句丢失上下文两处缺陷。全量 **952/952** 测试通过，0 警告 0 错误。
- **T-08 持续伤害词缀接入（2026-12-30）**：`AffixStatCalculator` 新增 `DotDamageBonus` / `DotElementDamageBonus` / `DotExtraDamageBonus` 三行并纳入 `IsSpecialStatRow`；`CalculatorViewModel` 同步 `DetailStatKind`、`LinkedCalcRowMap` 与持续分组 `LinkedStat`（21 → 24 行）；`CalculatorComputation.Compute` 把 `input.CalcMode` 传入 `DotDamageCalculator.Calculate(..., calcMode)` 实现模式隔离；`MatchExtraDamageBonus` 排除标签含「持续」的额外词缀。数据全量扫描（`Data/*.json` 中「持续伤害」1437 处 / 880 唯一）：增伤形态 = 普通 `+N% 持续伤害`（含区间 `(162-183)%`、无符号 `10.5%`、`额外 36.5%` 等）、元素限定仅 `+9% / +18% 火焰持续伤害`（与 `+9% 召唤物火焰伤害` 同行的混合行）、额外 `额外 ±N% 持续伤害`（含光环技能 `额外 +16%~+45% 持续伤害`、`额外 -99%`）；其余为防御侧 `受到持续伤害`、收割 / 每秒伤害描述、条件 / 范围 / 占位 `#%` 文本。新增 `tests/TorchlightBuild.Core.Tests/DotAffixModeTests.cs` **21 项**（普通 +30% ×1.3 且直击模式行值 0 / 持续秒伤回基线、额外独立乘区与通用额外相乘、`+20% 伤害 + +30% 持续伤害 = +50%` 加算非相乘、火焰限定只作用火焰池 / 冰冷限定对烈焰之径无效 / 冰霜→冰冷归一化 / 混合行、条件·归属·描述文本排除 17 条样例、14 条真实词缀文本形态分类、区间取上限 + 天赋 3/3 点 + `额外 -99%` ×0.01 + 多条额外独立相乘、直击跃击与召唤火焰之灵秒伤不变）。全量 **1036/1036** 测试通过，0 警告 0 错误。

## 52. 词缀库三分类文档与「无需实现」机制（T-01，2026-12-30）

- **文件与生成链路（受版本控制，已固化）**：
  - `tools/affix_audit/AffixAudit.csproj` / `Program.cs`：词缀库参与检测分析器。`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release [输出路径]`；共 **66 组**计算上下文（在旧 63 组基础上新增 `CalcMode = Summon` 的召唤物专项：召唤机械警卫、召唤火焰之灵、召唤火焰之灵全状态），逐条把词缀放入列表后与空词缀基线的 `CalculatorComputation.Compute` / `SkillLevelResolver.Resolve` / `BlessingSegmentEvaluator.ComputeCaps` 序列化结果对比，任一上下文有差异即 `Participated = true`；6 条「基础特性新增基础特性槽位」固定 `special-slot-unlock` 特殊实现。默认输出 `tools/affix_audit/out/current_report.json`（UTF-8 无 BOM，输出目录 `out/` 已 gitignore，可随时重跑复现）及同名 `.meta.json`（上下数组数 / 总数 / 未实现数 / 生成时间）。
  - `tools/affix_audit/gen_affix_status.py`：唯一生成器。读取 `out/current_report.json` + `docs/词缀库/无需实现.json` + `tools/affix_audit/category_map.json` + `templates/unimplemented_intro.md` / `unimplemented_appendix.md`，生成两份同源文档：
    - `docs/词缀库/词缀实现状态.md`：总览（已实现 / 未实现 / 无需实现计数、占比、`sum == 5646` 校验）、按来源库分布表、`## 已实现` / `## 未实现` / `## 无需实现` 三节（表格列 `id | source | name | text | status | note`；已实现 note 为首次参与的上下文名或特殊实现标记，无需实现 note 为豁免原因）。
    - `未实现词缀清单.md`（仓库根目录）：只列「未实现」类，保留判定口径 / 总体统计 / 机制类别分布 / 逐库清单 / 附录。
  - 重跑顺序：`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release` → `python tools/affix_audit/gen_affix_status.py`。旧 `tools/.cache/analyze_unimplemented` 与 `tools/.cache/gen_unimplemented_report.py` 被 `.gitignore` 忽略，不再是口径来源。
- **分类优先级**：无需实现（人工豁免）> 未实现（分析器判定未参与）> 已实现（至少 1 组上下文参与）。即使某条已参与，豁免后也归「无需实现」并从 `未实现词缀清单.md` 移出。
- **人工豁免唯一入口**：`docs/词缀库/无需实现.json`（JSON 数组，字段 `id` 必填、`name?`、`reason` 必填、`added_at` 必填 `YYYY-MM-DD`）。用户指定「无需实现」时只追加该文件再重跑生成器；禁止手改两份生成文档。生成器校验：id 重复报错、id 不存在于分析器报告报错、缺 reason / added_at 报错，均以退出码 1 终止。
- **当前计数（2026-12-30，66 组上下文）**：共 **5646** 条 = 已实现 **4314**（76.4%）+ 未实现 **1332**（23.6%）+ 无需实现 **0**。按库未实现：追忆词缀 36 / 天赋词缀 188 / 装备词缀 473 / 高塔序列 40 / 传奇装备 552 / 追忆复苏 43。
- **相对 T-01 前基线（63 组上下文，未实现 1462 条，25.9%）**：净减 130 条。其中 133 条旧未实现词缀因 T-02~T-08 接入计算而参与（召唤物词缀经召唤模式上下文、`XX技能暴击伤害` 经标签暴击、`持续伤害` 经 T-08）；3 条原被通用「额外伤害」正则误判参与的持续条件词缀回归未实现（`talent.Goddess_of_Deception.c-24-0` 潜移默化、`talent.Psychic.c-24-0` 疾徐、`legendary.valeries-night-stroll.55440731`），因 T-08 要求通用额外伤害正则排除「持续」标签，这三条本身是条件词缀、不进入持续模式常驻增伤。
- **`category_map.json`**：原 1462 条未实现词缀的「主要机制类别」映射 + 上述 3 条补充（共 1465 条）；新增未实现词缀若不在映射中会按关键词回退并打印提示。

## 53. 计算模式白名单：直击 / 持续 / 召唤物（T-02，2026-12-30）

- **枚举与规则**：`src/TorchlightBuild.Core/Calculation/SkillCalcModeRules.cs` —— `DamageCalcMode { Hit = 0, Dot = 1, Summon = 2 }`；`DotOnlySkillIds` 精确 9 个（`Shadow_Swamp` 暗影之沼、`Path_of_Flames` 烈焰之径、`Mind_Control` 摄念夺识、`Flame_Jet` 烈焰释放、`Frost_Terra` 寒霜地面、`Wilting_Beam` 枯萎射线、`Black_Hole` 黑洞、`Voltaic_Ripple` 电光涟漪、`Thornfield` 荆棘之域）；`SummonOnlySkillIds` 精确 8 个（`Summon_Machine_Guard`、`Summon_Spider_Tank`、`Summon_Grim_Phantom`、`Summon_Fire_Magus`、`Summon_Thunder_Magus`、`Summon_Frost_Magus`、`Summon_Rock_Magus`、`Summon_Erosion_Magus`）。API：`AllowedModes(Skill?)`（持续专属 → `[Dot]`；召唤专属 → `[Summon]`；其余含 null / 未知技能 → `[Hit, Dot]`）、`DefaultMode`（Dot / Summon / Hit）、`IsAllowed`、`IsDotOnly`、`IsSummonOnly`。**禁止按技能 tag / 描述文本推断模式**（如 `Summon_Machine_Guard` 带「持续」tag 仍只能选「召唤物」）。
- **Core 透传**：`CalculatorComputationInput.CalcMode`（默认 `Hit`）；`CalculatorComputationResult.CalcMode` 回显；`BuildState.SelectedCalculatorSkillIsPassive` 记录所选为被动召唤技能（`DamageLuck` 等按主动 / 被动行取值）；`DotDamageCalculator` / `SummonDamageCalculator` 均按 `CalcMode` 门控（持续专属词缀仅 `Dot`，召唤物计算仅 `Summon`）。
- **ViewModel / UI**：`CalculatorViewModel` 的 `AvailableCalcModes` / `CalcModeOptions` 随所选技能变化（`SkillCalcModeRules.AllowedModes`）；切换技能时若当前模式不合法回退 `DefaultMode`；手动选择非法值直接丢弃；`SelectedCalcMode` 变更写入计算输入并 `ScheduleRefresh`；`UpdateOutputGroupVisibility` 改用枚举比较；`_dotDpsStat` 仅 `Dot` 显示；持续分组 24 行、召唤物分组 9 行仅在各自模式出数，其余模式置 `--`。
- **技能下拉**：`ResolveSkillSelection` 在原有主动槽基础上，追加被动技能栏中属于召唤白名单的技能（5 个 `kind = Passive` 的魔灵技能，`isPassive: true`、种类徽标「被动」）；其他被动技能不进入下拉。等级按 `SkillLevelResolver.Resolve`（含 `+N 召唤技能等级` / 标签等级词缀）显示。
- **测试**：`tests/TorchlightBuild.Core.Tests/SkillCalcModeRulesTests.cs`（21 项：9 持续 / 8 召唤 ID 白名单与默认模式、`Summon_Machine_Guard` 仅 Summon、普通技能 `[Hit, Dot]` / 默认 Hit、null 与未知技能、白名单 ID 与 `skills.json` 名称一致、`Computation_EchoesSelectedCalcMode`）；WPF 冒烟记录见 T-09。

## 54. 召唤物数据与召唤物伤害计算（T-03 / T-04 / T-05，2026-12-30）

- **数据来源与抓取**：`tools/fetch_tlidb_summon_minions.py` 读取 `https://tlidb.com/cn/{SkillId}#Minion`（8 个召唤技能页 + 25 个召唤物技能子页），产出 `src/TorchlightBuild.Core/Data/summon_minions.json`（内嵌资源）。2026-12-30 抓取；每条含 `name` / `sourceUrl` / `fetchedAt` / `damageTypes` / `tags` / `maxCount` / `critValue` / `critDamage` / `levels`（1 ~ 60 级 hp / damage / armour 表，60 级表来自 Minion 页签）/ `minionSkills`（id / name / tags / castSpeed / attackSpeed / damageMultiplier / cooldown，如烈焰挥舞 110% · 1.25）。缺失字段为 null，不填猜测值。
- **加载模型**：`src/TorchlightBuild.Core/Summons/SummonMinionDatabase.cs` —— `SummonMinionDatabase.Default`（单例）、`SummonMinionDefinition`（`LevelAt(level)` 夹取、`DamageAt(level)`、`PrimarySkill = MinionSkills[0]`）。
- **召唤物模式判定**：`SummonDamageCalculator.Calculate(...)` 仅在 `SkillCalcModeRules.IsSummonOnly(selectedSkill.Id)` 且 Minion 数据存在时返回结果；`CalculatorComputation.Compute` 仅在 `CalcMode == Summon` 时调用并将 9 个召唤行并入 `StatResults`、结果记录 `Summon`；Hit / Dot 模式或非召唤技能 `Summon == null`、召唤行不生效。
- **计算公式（最小闭环，AGENTS 口径）**：
  - `召唤物基础点伤 = summon_minions.json 中该技能等级对应的 damage 值`（不读角色武器 / 角色技能面板；等级夹到 1 ~ 60）；
  - `主技能倍率 = PrimarySkill.DamageMultiplier`（缺省 100%）；`基础速度 = PrimarySkill.CastSpeed ?? AttackSpeed ?? 1.0`；
  - `普通伤害系数 = 1 + 召唤物伤害提高% / 100`；`额外伤害系数 = Π max(0, 1 + 各额外召唤物伤害% / 100)`；
  - `暴击值 = (Minion 暴击值 + 固定暴击值词缀) × (1 + 百分比暴击值提高%) × 额外暴击值乘区`，`暴击率 = clamp(暴击值 / 100, 0, 100)%`；`暴击伤害% = Minion 暴击伤害（默认 150%）+ 词缀暴击伤害%`；`暴击期望 = 1 + 暴击率 × (暴击伤害% / 100 − 1)`；
  - `数量 = max(1, 技能最大召唤数 MaxCount + 词缀「+N 召唤物数量上限」合计)`；
  - `单召唤物秒伤 = 基础点伤 × 主技能倍率% × 速度 × 普通伤害系数 × 额外伤害系数 × 暴击期望`；`召唤物秒伤 = 单召唤物秒伤 × 数量`。
  - **未建模（不臆造）**：页面未提供的乘区、召唤物自身独立技能循环 / 冷却、多个召唤物技能分别输出、召唤物攻速与施法速度的区分（统一取 CastSpeed 优先）。
- **9 个召唤行**（`CalcAffixStatRow`，全部在 `IsSpecialStatRow`）：`SummonBaseFlat` 召唤物基础点伤、`SummonSkillMultiplier` 召唤物技能倍率、`SummonSpeed` 召唤物速度、`SummonDamageBonus` 召唤物伤害加成、`SummonExtraDamageBonus` 额外召唤物伤害加成、`SummonCritChance` 召唤物暴击率、`SummonCritDamage` 召唤物暴击伤害、`SummonCount` 召唤物数量、`SummonDps` 召唤物秒伤。VM `DetailStatKind` / `LinkedCalcRowMap` / 召唤物分组 `LinkedStat` 同步 9 行。
- **词缀路由口径**：
  - 含「召唤物」分句只由 `SummonDamageCalculator` 收集：召唤物伤害%（含元素 / 物理限定，按 Minion `damageTypes` 匹配）、额外召唤物伤害%、召唤物攻击 / 施法速度%、召唤物暴击值、召唤物暴击伤害%、召唤物数量上限；条件分句（`若 / 每 / 当 / 周围 / 范围 / 至少 / 敌人…`）与排除关键字（`受到 / 转移 / 免疫 / 无法 / 持续 / 持续时间 / 技能范围 / 最大生命 / 生命 / 回复 / 抗性 / 穿透 / 移动速度 / 复活 / 冷却 / 范围`）不计入。
  - 角色侧 `AffixStatCalculator` 的 `IsExcludedClause(..., "召唤物")` / `ExtraDamageLabelApplies` / `CollectTaggedNormalDamageContributions` 排除保持不变（魔灵 / 智械 / 哨卫 / 幻影 / 宠物归属也不扩大）；直击 / 持续模式下召唤物词缀对所有角色输出行均为 0 / 不出现。
- **测试**：`SummonMinionDatabaseTests.cs`（4 项：8 个 ID 齐全、60 级表、`Summon_Fire_Magus` Lv20 = damage 300 / hp 4500 / crit 500 / 150% / maxCount 1 / 烈焰挥舞 1.25·110%、`LevelAt` 夹取）、`SummonDamageCalculatorTests.cs`（7 项：FireMagus 基线 DPS、词缀缩放、元素限定、数量、不影响角色直击 / 持续、仅召唤模式且召唤技能产出、条件词缀不计入 + `SummonAffixes_DoNotAffectCharacterHitDps` / `ConditionalSummonAffix_IsNotCounted` / `SummonResult_OnlyProducedInSummonModeWithSummonSkill`）。

## 55. `+N 英雄特性等级` 与标签限定 `XX技能暴击伤害`（T-06 / T-07，2026-12-30）

- **`+N 英雄特性等级`**：核查 `Data/*.json` 与 `AffixCatalogBuilder.Build()`（5646 条）确认词缀库仅追忆固有 3 条（`memory.origin/discipline/progress.inherent.trait-level`，文本均为 `+2 英雄特性等级`）；`heroes.json` 仅有 1 条 `〔仅服务端〕+1 非基础英雄特性等级`（服务端专用，不参与客户端计算）。已由 `MemoryState.TraitLevelFlat` → `MemoryState.TraitLevelBonus = TraitLevelBonusFromLevel(30/50 级各 +1) + TraitLevelFlat` → `BuildState.TraitRankFor`（45↔本源、60↔守己、75↔奋进；基础特性走 `BaseTraitLevelBonus`；clamp 到 `trait.MaxTier`）完整覆盖，**不新增通用词缀解析**（避免重复 +2）；`BuildAffixListBuilder` 特性分组与计算快照同源。
- **标签暴击伤害**：`AffixStatCalculator` 新增 `TaggedCritDamagePattern`（`[+-]?(N)% X技能暴击伤害`）、`TaggedCritDamageCharacterTags`（物理 / 火焰 / 冰冷 / 闪电 / 腐蚀；数据中无「冰霜」写法但代码做 冰霜→冰冷 归一化）、`TaggedCritDamageApplies`（只看 `Skill.HasTag`，**与技能实际造成伤害类型无关**）、`IsConditionalClauseBefore`（条件分句不计入）。命中后并入所选技能攻击 / 法术类型对应的 `AttackCritDamage` / `SpellCritDamage` 行（不新增 stat 行）；带「额外」前缀的变体进额外暴击伤害乘区；归属类标签（哨卫 / 魔灵 / 智械等）不进入角色暴击伤害；区间取上限、天赋 `n/m 点` 放大沿用通用规则。
- **测试**：`HeroTraitLevelAffixTests.cs`（6 项：本源 +2 只作用 45 特性、守己 / 奋进各自独立、30/50 叠加 +4 → rank 5 且 clamp 到 `MaxTier`、基础特性追忆只作用基础特性、追忆词条不进入 `AffixStatCalculator` 行、词缀库来源守卫仅 3 条追忆固有）；`TaggedCritDamageTests.cs`（25 项：物理攻击 / 法术分发表、五系标签 × 攻 / 法真实技能、灰烬之锤物理转火焰与闪电流星证明与造成伤害无关、冰霜归一化、与通用 / 攻击暴击伤害叠加、区间上限 65 + 天赋 3/3 点 ×3、额外乘区、4 种条件句不计入、哨卫归属不进角色暴击、未选技能 / 不匹配 0、真实追忆随机词缀集成、持续 / 召唤模式不变）。

## 56. 测试与验收基线（2026-12-30 T-01~T-09 收尾）

- `dotnet build TorchlightBuild.sln -v:minimal`：0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal`：**1036/1036** 通过（基线 952 + `SkillCalcModeRulesTests` 21 + `SummonMinionDatabaseTests` 4 + `SummonDamageCalculatorTests` 7 + `HeroTraitLevelAffixTests` 6 + `TaggedCritDamageTests` 25 + `DotAffixModeTests` 21 = 1036）。
- 词缀库三分类生成验收：重跑分析器 + 生成器可复现（66 组上下文 → 4314 / 1332 / 0 = 5646）；`无需实现.json` 临时加 1 条后重跑可正确移入「无需实现」且总数不变（已验后还原）；不存在 / 重复 id 报错退出。
- WPF 冒烟与 VM 级验证见 `已完成任务.md` T-09.4 done_evidence。


## 57. 时空流逝 英雄特性实现（`Spacetime_Elapse`，2026-12-30）

- **确认口径（用户逐条确认）**：
  - 基础公式：`（扭曲时空 X% 记录伤害1 + 扭曲时空 X% 记录伤害2）×（1 + 技能效果持续时间）× 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间）= 特性增伤 M`，最终 `持续秒伤 ×（1 + M）`（M 为额外增伤，如 0.6 表示 +60%），仅对持续伤害有效。**2026-12-30 补充确认**：时空乱流基础持续 2 秒，公式须计入这 2 秒（在乱流项上 ×2），所有 ±% 乱流持续时间均以 2 秒为基数折算。记录伤害1 = 记录的持续伤害；记录伤害2 = 记录的收割 / 额外结算伤害。X% 取基础特性等级 30/35/40/45/50%，「时空加速 · 记录伤害提高」与「时空停滞 · 记录伤害提高」的百分比**直接加到 X% 上**（不在 X% 之外再乘）。「技能效果持续时间」直接使用现有「其他 · 技能效果持续时间」行（`CalcAffixStatRow.SkillEffectDuration.ResultValue`，不含扭曲时空 / 时空乱流自身持续时间）；扭曲时空自身持续时间不单独计入；时空乱流持续时间只进「时空乱流持续时间 = 2 秒 ×（1 + 额外%）」一项（不与技能效果持续时间重复计算）。45 / 60 / 75 节点与专属追忆复苏一并接入；时空加速层数、时空剧变覆盖率默认满层 / 100% 常驻，不提供配置项。
  - 总乘区：`spacetimeFactor =（1 + M）×（1 + 时空剧变 %）×（1 + 时空切割折磨 %）`；其中 `M =（X% × share1 + X% × share2）× sedFactor × turbulenceFactor`（`sedFactor = 1 + 技能效果持续时间% ÷ 100`，取「其他 · 技能效果持续时间」行 `ResultValue`；`turbulenceFactor` 见下）；因 `share1 + share2 = 1`，`M` 等价于 `X% ×（1 + 技能效果持续时间）× 2（时空乱流基础 2 秒）×（1 + 时空乱流额外持续时间）`。
  - 记录伤害 1 / 2 拆分：`share1 = clamp(1 ÷ 收割系数, 0, 1)`（不收割时 100%，收割系数 ≥ 1 时即 `1/收割系数`）；`share2 = 1 − share1`；行 `ResultSubText` 会显示实际占比与 `share1 + share2 = 1` 的拆分口径。
- **档位表**（`SpacetimeElapseTraitCalculator`，按特性 Rank 1~5，超过封顶 5 档）：
  - 基础 `1310001` 记录比例：30 / 35 / 40 / 45 / 50%；Rank ≥ 5 自带「人造月亮」：时空乱流额外持续时间 +25%。
  - 45 级 `1310011` 时空加速：每层记录伤害提高 5 / 6.5 / 8 / 9.5 / 11%，按 `AccelerateMaxStacks = 5` 层满层常驻 → +25 / 32.5 / 40 / 47.5 / 55%。
  - 45 级 `1310012` 时空剧变：独立乘区因子 `1 + 30 / 37 / 44 / 51 / 58%`（额外 +30~58% 增伤，不并入 X%），按 100% 覆盖率常驻。
  - 60 级 `1310021` 时空切割：满 3 层折磨时，每层 +5% 持续伤害 → `GameConstants.TormentDotDamagePerStackPercent × TormentMaxStacks × 折磨实际效果倍率`（基础 15%，`+80% 折磨效果` 时 27%），**不走配置项「角色 · 折磨」**，直接作为特性乘区 `(1 + 折磨%)`；同时向 `CalcAffixStatRow.DamageReduction` 注入减伤 `-10 / -14 / -18 / -21 / -24%`（`CustomLabel: 时空切割减伤`，见 `SpacetimeElapseTraitCalculator.BuildContributions` → `HeroTraitEffects`）。
  - 75 级 `1310031` 时空停滞：记录伤害提高 `+60 / 70 / 80 / 90 / 100%` 直接加到 X%；时空乱流额外持续时间 `-40 / -43 / -46 / -49 / -50%`（乘区因子 `max(0, 1 - N%)`）。
  - 75 级 `1310032` 时空膨胀：时空乱流额外持续时间 `+50 / 62 / 74 / 86 / 98%`（与时空停滞同组互斥，实际只能选一）。
  - 专属追忆复苏：`500201000`「致另一个时空的我」= 对扭曲时空中的敌人造成伤害时收割 1 秒持续伤害（同一目标 2 秒回复间隔）→ 平均每秒 `+0.5` 秒收割（`OtherWorldReapSecondsPerSecond = 0.5`，仅持续模式并入 `baseReapSeconds`，向 `DotBaseReapSecondsPerSecond` 加一条 `Flat` 贡献）；`500201100`「私人宇宙」= 时空乱流额外持续时间 `+40%`（`PrivateUniverseDurationPercent = 40`，乘入 `turbulenceFactor`）。
  - 乱流持续时间总因子：`turbulenceFactor = 2（TurbulenceBaseDurationSeconds，时空乱流基础 2 秒）×（1 + 私人宇宙 40%）×（1 + 人造月亮 25%）×（1 + 时空膨胀 N% 或 时空停滞 -N%）`（`normalDurationPercent` / `extraDurationFactor` 两个中间量，基础 2 秒为最外层乘区）。
- **代码接入**：
  - 新增 `src/TorchlightBuild.Core/Heroes/SpacetimeElapseTraitCalculator.cs`：常量 id、档位表、`TurbulenceBaseDurationSeconds = 2.0`、`SpacetimeElapseValues`（`IsActive` / 各 Rank / 两个复苏标记 / `BaseRecordPercent` / `AccelerateRecordPercent` / `StagnationRecordPercent` / `RecordPercent` / `TurbulenceDurationFactor`（含基础 2 秒）/ `UpheavalDotExtraPercent` / `CutDamageReductionPercent` / `OtherWorldReapSecondsPerSecond` / `TormentDotExtraPercent` / `Inactive`）、`Evaluate(HeroTraitSnapshot?, double tormentEffectFactor = 1.0)`、`BuildContributions`。`HeroTraitSnapshot.IsSpacetimeElapse` 判定英雄。
  - `HeroTraitEffects`：`snapshot.IsSpacetimeElapse` 时调用 `BuildContributions` 把时空切割减伤并入 `reduction`。
  - `CalcAffixStatRow` 新增 `SpacetimeElapseBonus`（`IsSpecialStatRow` 成员）；`CalculatorViewModel` 同步 `DetailStatKind.SpacetimeElapseBonus`、`LinkedCalcRowMap`、持续分组 `_dotStats` 第 25 行「时空流逝·特性增伤」（Tooltip 声明公式；持续秒伤 Tooltip 追加 `×（1 + 时空流逝·特性增伤）`）。
  - `DotDamageCalculator.Calculate(..., DamageCalcMode calcMode = DamageCalcMode.Dot, SpacetimeElapseValues? spacetime = null)`：持续模式且 `spacetime.IsActive` 时并入 `OtherWorldReapSecondsPerSecond` 到 `baseReapSeconds`；`continuousDps = weightedFlat × extraDamageFactor × reapCoefficient × aggravationExtraFactor × spacetimeFactor`；`BuildContinuousDpsRow` 追加 `；时空流逝·特性增伤 ×{factor}（仅持续模式）`；新增 `BuildSpacetimeElapseBonusRow`（`ValueText = Signed(net)%`、`ResultValue = net = (factor − 1) × 100`、`PercentTotal = net`、`ExtraFactor = factor`，非持续 / 非时空流逝 / 未生效时 `--`、`0`、`×1` 并提示）。
  - `CalculatorComputation.Compute`：调用 `DotDamageCalculator.Calculate` 前以 `SpacetimeElapseTraitCalculator.Evaluate(input.HeroTraits, statusSnapshot.Factor(StatusSnapshot.Torment))` 构建 `spacetime` 并透传 `calcMode: input.CalcMode`。
  - `HeroImplementation.ImplementedHeroIds` 追加 `"Spacetime_Elapse"`（已实现 8 个）。
- **边界 / 未建模**：时空加速层数、时空剧变覆盖率按满层 / 常驻（无配置项）；扭曲时空 / 时空乱流持续时间未建独立时间轴，只以 `TurbulenceDurationFactor`（含基础 2 秒）汇总；记录伤害 1 / 2 按收割占比拆分（等价于 `share1 + share2 = 1`），不逐次模拟收割时间轴；直击 / 召唤模式下该行显示 `--`、乘区 ×1；其他英雄该行恒为 `--`。
- **测试与验收**：新增 `tests/TorchlightBuild.Core.Tests/SpacetimeElapseTraitTests.cs` **12 项**（基础 Lv.1 `30% × 2 秒 = +60%` → 745.6 且仅持续模式生效、`TurbulenceBaseDuration_IsTwoSeconds_AndMultipliesRecordBonus`（基础 2 秒常量 / 乱流因子 ×2 / 私人宇宙 → 2.8 秒）、Lv1~5 档位含人造月亮与封顶（Lv5 `50% × 2 × 1.25 = 125%`）、技能效果持续时间行相乘（+30% → +78%）、人造月亮 / 时空膨胀加乱流（×2.25 / ×3.475）、时空停滞减乱流且加记录比例（×2.875）、时空加速 + 时空剧变独立乘区（×2.7 / ×2.528）、时空切割满 3 层折磨 15% 与减伤 −24% 及 `+80% 折磨效果` → ×2.032、追忆复苏 500201000 +0.5 秒收割 / 500201100 +40% 乱流（×1.84）、收割 2 秒时记录占比 50%/50%、非时空流逝英雄占位、`Evaluate` 口径与 `null → Inactive`）；`HeroImplementationTests` 同步（8 个已实现 / 其余 20 未实现）。全量 `dotnet build TorchlightBuild.sln -v:minimal` 0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal --no-build` **1048/1048** 通过（1036 + 12）。WPF 冒烟（`tools/.cache/t10_smoke`）：非时空流逝英雄持续分组 25 行且该行 `--`、英雄卡片「已完成」、切时空流逝后默认点亮 `1310001 / 1310011 / 1310021 / 1310031`（Rank 1 / 2 / 2 / 2）、烈焰之径持续模式下该行 `+188.71%`（X=132.5、乱流 ×1.14 = 2 × 0.57、折磨 +15%，与 `Evaluate` 独立重算一致）、切回直击模式该行回退 `--`、`CalculatorView` 渲染正常。

## 58. 部位限定防御词缀与局部防御结算（T-10 / R9，2026-12-30）

- **口径（A1~A4）**：
  - **A1**「防御值」= 护甲 / 闪避 / 护盾三系；「护甲值 / 闪避值 / 护盾值」只作用对应一系。
  - **A2**「从指定部位装备获得的护甲 / 闪避 / 护盾 / 防御值」等价于该部位装备的「该装备 +N%」（普通百分点，同局部池加算）：`护甲 / 闪避` 的「该装备 +N%」也改为分组局部结算，不再进入全局百分比 / 全局额外乘区。局部公式：`装备局部贡献 = 装备防御基础值 ×（1 + 局部普通% ÷ 100）× Π（1 + 局部额外% ÷ 100）`；最终 `=（基础 0 + 全局固定 + Σ装备局部贡献）×（1 + 全局普通% ÷ 100）× 全局额外乘区`。装备防御基础值 = 该装备 `+N 该装备护甲值 / 闪避值 / 护盾` 固定值（固有词条或同组固定词缀）。
  - **A3**「额外 …从部位获得」走局部额外乘区，同名 / 同类多条乘算；不进入全局 `ExtraFactor`。
  - **A4**「从所有防具获得」含盾牌（头部 / 胸甲 / 手套 / 鞋子 / 腰带 / 盾牌），排除项链 / 戒指 / 武器；「从武器获得」「从盾牌获得」按分组 `Category`（退回 `SourceBadge` 槽名；盾牌在 武器1 / 武器2 均可命中、武器不含盾牌）判定；区间取上限、天赋按 `TierBadge` 点数放大。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/SlotDefenseAffixes.cs`（`DefenseChannel` / `ScopedDefenseBonus` / `ScopedDefensePattern` / `Collect` / `IsTarget` / `IsShield`）；`BuildAffixGroup` 新增 `Category`（`BuildEquipmentGroup` 写入 `item.Definition.Category`）；`AffixStatCalculator.CalcDefenseRow` 统一护甲 / 闪避 / 护盾（含 `ShieldCalculator`）局部 + 全局累计并产出四卡明细（`装备基础值 / 该装备% / 该装备额外% / 从X获得` 自定义标签）；`ShieldCalculator.ShieldAffixContribution` 新增 `IsLocal`，局部贡献不再进入 `flatTotal / percentTotal / extraFactor`。
- **边界**：局部百分比 / 局部额外只放大本装备基础值；无对应部位装备时该词缀不生效（仍按普通贡献 0 计不显示）；`从所有防具获得` 不放大武器 / 首饰。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/SlotDefenseAffixTests.cs` **13 项**（胸甲防御值 +40% → 护甲 280 / 闪避 140 / 护盾 70；与「+100% 该装备护甲值」相加 → 480；头盔局部不影响其他部位；盾牌护盾 / 防御值叠加；额外区间取上限 + 两条乘算且全局 `ExtraFactor == 1`；无装备不生效；所有防具 6 件 ×1.35 且排除项链 / 戒指 / 非盾武器；盾牌在 武器1 / 武器2 理论命中；区间上限 + `2/3 点` 天赋；戒指词缀命中 戒指1 / 戒指2）；`ShieldCalculatorTests.ScopedDefenseFromSpecificSlot_IsLocalToTargetSlot_NotGlobalPercent` 按新口径改写。

## 59. 专属「X% AA光环效果」精密优先（T-11 / R10，2026-12-30）

- **口径（A5 / A6）**：`X% AA光环效果` 只对已装备的同名光环技能生效（`AA` 或 `精密 AA`）；两者同时装备时**只对 `精密 AA` 生效（精密优先）**；只装 `AA` 时只对 `AA` 生效；都未装备不生效。文本自身写「精密 XX光环效果」的形态与追忆复苏 `500204100~500204400`「魔灵之源 → 光环效果」不做（保持未实现，不写 `无需实现.json`）。
- **代码**：`AuraEffectBonus` 新增 `MatchesSkillName(modifier, skillName, equippedAuraNames)`（精密优先判定；`equippedAuraNames == null` 退回旧精确匹配）与 `SumForSkill(modifiers, skillName, equippedAuraNames)`；`BuildAffixList.BuildSkillGroups` 构造已装备光环名集合（被动行 `GetSkill` 含「光环」tag 的技能名，主动战吼等不在内）并传入。`MaxShield / ShieldCalculator / AffixStatCalculator` 的 `X% AA光环效果` 仍走 `AuraEffectBonus` 同一解析。
- **测试**：`AuraEffectBonusTests` 新增 3 项（`SumForSkill_WithEquippedAuraNames_PrefersPrecise_AndOnlyAffectsEquippedAura`、`Build_SpecificAuraEffect_WithBothNormalAndPreciseEquipped_OnlyScalesPreciseAura`、`Build_SpecificAuraEffect_WithOnlyNormalAura_ScalesNormalAura`；传奇「腐殖恩泽」T1 `+(120-140)% 腐蚀增幅光环效果` → 上限 140 → 实际效果 240%，同时装备普通 / 精密「腐蚀增幅」只放大精密行）。

## 60. 点燃 / 创伤 / 凋零概率三行（T-13 / R12，2026-12-30）

- **口径（A10 / A11 / A13 / A14）**：
  - 匹配词缀库全部概率词缀：专属 `+N% 点燃 / 创伤 / 凋零几率` + 通用 `+N% 几率造成伤害型异常状态 / 攻击造成伤害型异常状态的几率`（异常 / 伤害异常等价三项，一项通用同时加到三行）；区间取上限、天赋按 `TierBadge` 点数放大；普通百分点加算、**可超 100%（不封顶）**，基础为 0。
  - 排除：`避免 / 免疫 / 扩散 / 双倍 / 异常状态持续时间 / 换算型 / 额外层数 / 必定施加 / 触发类 / 兴奋屏障`；条件型 `对未点燃的敌人 +40% 点燃几率`（`talent.Warlord.n-6-3`）已按用户要求改列为无需实现词缀，不再计入概率合计（见第 63 节）。
  - 分句以「召唤物」开头（匹配前文本含「召唤物」）→ 召唤物侧，与角色侧**互不混算**；召唤物专属行只加对应一系，通用行加三行。
  - 显示：**所有模式显示**（直击 / 持续 = 角色侧合计；召唤物模式 = 仅召唤物侧合计，**不叠加角色概率**，A14）；三行 `ValueText` 形如 `140%`、`0%`。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/AilmentChanceCalculator.cs`（`AilmentChanceKind` / `AilmentChanceValue` / `AilmentChanceProfile` / `AilmentChanceResult.ForMode`）；`DotDamageCalculator.Calculate` 末尾写入 `CalcAffixStatRow.IgniteChance / BleedChance / WitherChance` 三行（四卡明细：基础概率 0% / 专属词缀 / 异常通用词缀 / 最终概率，`FormulaHint` 声明口径与排除项），经 `dot.Rows` 合并进 `StatResults`；`AffixStatCalculator.IsSpecialStatRow` 加入三行；`CalculatorViewModel` 同步 `DetailStatKind`、`LinkedCalcRowMap` 与持续分组（25 → **28 行**，新增「点燃概率 / 创伤概率 / 凋零概率」）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/AilmentChanceTests.cs` **8 项**（专属 + 通用加算超 100% → `140%`；`+(12-15)% 攻击造成伤害型异常状态的几率` 取 15 且三行同加；区间 + 天赋 `2/3 点`；`对未点燃的敌人 +40% 点燃几率` 计入；7 条易误收文本为 0；召唤物条款只进召唤物侧、同行混合 3% / 6% 二选一；三行三模式均显示；召唤物可超 100%）。

## 61. 「核心 / 主动 / 被动技能被 N 级 XX 辅助」词缀（T-12 / R11，2026-12-30）

- **口径（A7 / A8 / A9）**：
  - 「核心技能」= 技能页主动第 1 行（`RowIndex == 0 && !IsPassive`）；「破击技能 / 战吼技能」按 `Skill.Tags` 含 `破击` / `战吼` 匹配；「前两个被动技能栏 / 后两个被动技能栏 / 所有被动技能栏」= 被动行 0~1 / 2~3 / 0~3。
  - 备注：词缀库无「主动技能被」「被动技能被」字样（只有「被动技能栏被」）。
  - **A8** 条件型与轮换型都做：`如果只装备了一个戒指，则核心技能被 N 级 … 辅助` → 装备页 `戒指1` / `戒指2` 槽恰好 1 件装备时生效（0 / 2 不生效）；`间隔 10 秒，轮流获得以下效果：A；B` → 按组数占比折算，每组覆盖率 = 1 ÷ 组数（2 组各 50%），该组各辅助数值效果 × 覆盖率（期望值），明细标注「轮换 50% 覆盖率」；`每隔 0.6 秒，触发一次核心主动技能` 不属于授予辅助，不做。
  - **A9** 同名辅助直接比较等级取高者：词缀授予与技能页辅助同 `support.Id` 时保留等级高者，不重复叠加。
  - 其他：`A 和 B` 拆两条（如「致盲和疾风投射」）；区间取上限；`精密 XX` 原名匹配；「高阶元素冲击」后缀匹配「元素冲击」。
- **有效辅助视图**：新增 `src/TorchlightBuild.Core/Skills/GrantedSupportAffixResolver.cs`（`GrantedSupportGrant` / `GrantedSupportTargetKind` / `Resolve(BuildAffixList)`（跳过「技能」页签；英雄特性分组行 `IncludeInCalculation == false` 仍纳入；戒指枚数按装备分组 `Category` 或 `SourceBadge` 判定）/ `ResolveTexts`）与 `src/TorchlightBuild.Core/Skills/EffectiveSupportResolver.cs`（`EffectiveSupport(Support, Level, Coverage, IsGranted, SourceText)` / `ResolveForSkill` / `ResolveForPassiveRow` / `ToSupportLevels` / `AppliesTo`）。`CalculatorComputation.Compute` 在技能页辅助经 `SkillLevelResolver` 解析后合并授予辅助得到 `effectiveSupports` 并分发给：`MultistrikeCalculator`（新增 `EffectiveSupport` 重载；旧 `(Skill,int)` 重载保留并按 A9 合并，不再沿用「同名手动一律无效」）、`SupportDamageResolver.Resolve`（新增 `EffectiveSupport` 重载：数值 × 覆盖率、投射物数量 × 覆盖率，明细标题「词缀授予 · XX」、徽标含「轮换 50% 覆盖率」）、`DamageLuck` 幸运文本、`TangleResolver.IsTangleSkill`、`PhantomResolver`、`SkillShotProfileResolver`、`SeethingSpiritCalculator`。`SupportDamageResolver.ResolveAuraSupportEffect` 新增 `EffectiveSupport` 重载；`BuildAffixList.BuildSkillGroups` 在构建技能分组前解析授予辅助，对每个被动行按 `ResolveForPassiveRow` 合并后放大该光环行的实际光环效果（如「后两个被动技能栏被 (31-40) 级精密 全神贯注辅助」）。
- **边界**：不写回 `SkillLoadout`、不占辅助槽、不影响能量 / 校验 / UI / 导出（`EffectiveAffixExporter` 仍只导出技能页配置）；`CalculatorViewModel.BuildMergedDamageBonusResult` 的纠缠技能判定改读有效辅助视图；高塔序列（`TowerSequenceAffixDatabase`）尚未进入 `BuildAffixList`，其 16 条「…被…辅助」词缀暂无法经词缀列表解析（需先接入高塔序列分组）。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/GrantedSupportAffixTests.cs` **11 项**（目标范围 / 区间上限 / A 和 B / 精密名 / 忽略 `每隔 0.6 秒`；轮换 50% 覆盖率与叠加拆分；0 / 1 / 2 枚戒指条件（含仅槽位名识别）；核心 = 主动第 1 行与破击 / 战吼按 tag；同名取高 10 vs 20 → 20、30 vs 20 → 30 且不叠加；不写回技能页 / 能量不变、秒伤与额外伤害 / 投射物数量变化；轮换辅助数值 ×0.5 与常驻对照；授予法术纠缠 → 纠缠技能；被动栏前两个 / 后两个行隔离与光环效果放大；传奇「无首之冕」`Build` 集成；猫1 特性旧路径回归）；`MultistrikeTests.GrantedSupport_LevelTen_StillWorks_AndManualHigherLevelWins` 按 A9 更新（无手动辅助 110%，手动 Lv20 覆盖授予 Lv10 → 120%）。

## 62. R9~R12 收尾基线（T-14，2026-12-30）

- 词缀审计重跑（`dotnet run --project tools/affix_audit/AffixAudit.csproj -c Release` + `python tools/affix_audit/gen_affix_status.py`）：已实现 **4384** / 未实现 **1262** / 无需实现 **0**（合计 5646）；较基线 4314 / 1332 / 0 **+70 / −70**（追忆 198/36、天赋 839/175、装备 2091/443、高塔 78/33、传奇 1137/533、追忆复苏 41/42）。
- 全量 `dotnet build TorchlightBuild.sln -v:minimal` 0 警告 0 错误；`dotnet test TorchlightBuild.sln -v:minimal --no-build` **1089/1089** 通过（1078 + T-12 新增 11）。
- WPF 冒烟（`tools/.cache/t12_smoke` / `t10_smoke` 更新）：持续分组 25 → 28 行、三行全模式显示且 >100% 正常；部位防御词缀 → 护甲 / 闪避 / 护盾变化；专属光环效果 → 光环行放大；授予辅助 → 技能秒伤 / 辅助效果变化；`CalculatorView` 渲染正常（详见 `docs/工作档案/2026-12-30.md`）。

## 63. 战吼三行 / 元素持续伤害适配 / 召唤物火焰伤害适配 / 无需实现词缀（R13~R15，2026-12-30）


- **战吼三行（计算页「其他」分组）**：新增 `WarcryCooldownRecoverySpeed`（战吼技能冷却回复速度）、`WarcryEffect`（战吼技能的效果）、`WarcryMinEnemyCount`（战吼至少影响的敌人数量）。
  - 冷却 / 效果：`实际 = (100% + Σ 普通「+N% 战吼技能冷却回复速度 / 效果」) × Π(1 + 额外% ÷ 100)`，行值显示净增益（实际 − 100%）；区间取上限、天赋按 `TierBadge` 点数放大；`每释放一个不同的战吼…持续 N 秒（叠乘）` 按词面计入。
  - 至少影响敌人数：`Σ「+N 战吼至少影响的敌人数量」` 固定加值（区间取上限、天赋按点数放大）；影响上限默认 **8**，词缀列表包含核心天赋「大象无形」（`战吼技能的影响上限变为 2 倍`）时上限翻倍为 **16**；合计超过上限时不截断，`ValueText` 显示 `N（上限 X） 已超过上限`，明细说明超出值。
- **元素持续伤害适配**：`DotElementDamageBonus` 行按当前持续秒伤的元素持续池适配：`行值 = Σ（元素持续池 × 该元素持续伤害加成）÷ Σ 元素持续池`；不存在对应元素池的元素加成在行内显示 0%，仍不影响持续秒伤（如火焰持续技能带「+50% 冰冷持续伤害」）。持续秒伤公式仍按各元素池分别乘算。
- **召唤物火焰伤害适配**：`SummonDamageCalculator` 补充前缀写法 `召唤物 +N% 火焰伤害` / `召唤物额外 +N% 火焰伤害` 与「召唤物附加 X - Y 点<类型>伤害」直接点伤；仅当召唤物自身伤害类型（`summon_minions.json` 的 `damageTypes`）匹配时计入对应召唤物的召唤物伤害提高 / 基础点伤，再进入该召唤物秒伤；非匹配元素召唤物不受影响。
- **无需实现词缀（`docs/词缀库/无需实现.json`）**：`talent.Warlord.n-6-3`（对未点燃的敌人 +40% 点燃几率）、`talent.Warlord.n-5-2`（对被点燃的敌人造成火焰伤害时，造成火焰渗透）、`talent.Warlord.n-6-4`（额外造成 1 层点燃）；`AilmentChanceCalculator` 同步排除 `未点燃的敌人` 条件句。
- **测试**：新增 `WarcryAffixTests.cs`（5 项）；`SummonDamageCalculatorTests.cs` 增补前缀元素伤害 / 附加点伤 2 项；`DotAffixModeTests.cs` 增补元素持续伤害行适配断言；`AilmentChanceTests.cs` 条件句改为排除断言。全量 **1095/1095** 通过。
- **词缀审计（2026-12-30 重跑）**：已实现 **4408** / 未实现 **1235** / 无需实现 **3**（合计 5646）；未实现由 1262 降至 1235（净 −27：战吼 11 条 + 召唤物前缀 / 附加点伤等 16 条）；三份文档同源重生成。

## 64. 负面状态免疫十二行与 `+2 英雄特性等级` 核验（T-16，2026-12-30）

- **`+2 英雄特性等级`**：已由 T-06 / `MemoryState.TraitLevelFlat → BuildState.TraitRankFor` 实现（追忆固有词条只对追忆对应特性加等级：本源 ↔ 45 / 守己 ↔ 60 / 奋进 ↔ 75；基础特性只吃 0 号追忆）；本轮复核 `HeroTraitLevelAffixTests` 全部通过，未重复新增通用解析。审计侧已把 3 条 `memory.{origin|discipline|progress}.inherent.trait-level` 按「特殊实现：追忆绑定特性等级」登记（它们靠追忆槽位绑定生效，不是文本注入 BuildAffixList 的通用词缀），从「未实现」清单移入「已实现」。
- **免疫分组（计算页新增顶级分类「免疫」，共 13 行）**：冰结、冰封、瘫痪、击退、虚弱、减速、嘲讽、致盲、点燃、麻痹、凋零、创伤、诅咒。
  - 诅咒行：`免疫诅咒` → 完全免疫；`(-60--40)% 受到诅咒效果` / `-95% 受到诅咒效果` → 按最大降幅计入百分比（如 60% / 95%），多条合计 ≥ 100% → 显示「免疫」；`+N% 诅咒效果`（增强你施加的诅咒）与敌人受到诅咒不计入。
  - 分类口径：元素异常 = 点燃 / 冰结 / 冰封 / 麻痹；控制类状态 = 冰结 / 冰封 / 瘫痪 / 击退 / 虚弱 / 减速 / 嘲讽 / 致盲；「免疫异常状态」= 元素异常 + 凋零 + 创伤；「免疫负面状态」= 全部 12 项。
  - 解析：`免疫X / 免疫X伤害` → 对应项完全免疫；`免疫元素异常状态` / `免疫控制类状态` / `免疫异常状态` / `免疫负面状态` → 对应组全部免疫；`+(a-b)% 几率避免元素异常状态`（区间取上限、天赋按 `TierBadge` 点数放大）→ 元素异常四项百分比避免；`每有 1% 有效腐蚀抗性，+1% 几率避免元素异常状态` → 按当前有效腐蚀抗性（`ResistanceCalculator` 的 `Erosion.EffectiveValue`）折算为百分比避免。
  - 显示：完全免疫或百分比避免合计 ≥ 100% → 行值显示「免疫」；否则显示百分比数值（如 `26%`）；无来源显示 `0%`。
  - 归属 / 条件：召唤物 / 魔灵 / 敌人归属不计入角色（「你和召唤物免疫…」按角色计入）；条件型免疫（拥有护盾 / 战意 / 祝福满层 / 引导溢出等）按词面计入并在公式提示说明；本免疫仅作展示，**不计入生存与秒伤**。
- **代码**：新增 `src/TorchlightBuild.Core/Calculation/ImmunityCalculator.cs`（`NegativeStatusKind` / `ImmunityStatusValue` / `ImmunityResult` / `Calculate` / `BuildRows`）；`AffixStatCalculator` 新增 12 个 `CalcAffixStatRow` 并列入 `IsSpecialStatRow`；`CalculatorComputation.Compute` 在 `ResistanceCalculator` 后调用并合并行到 `StatResults`；`CalculatorViewModel` 新增 `DetailStatKind` 12 项、`LinkedCalcRowMap` 映射与「免疫」顶级分组。
- **测试**：新增 `tests/TorchlightBuild.Core.Tests/ImmunityCalculatorTests.cs`（7 项）：完全免疫与通用分组、百分比合计 / 区间上限 / 天赋点数 / 100% 显示「免疫」、召唤物与敌人归属排除及「你和召唤物」计入、有效腐蚀抗性折算、诅咒行（免疫诅咒 / 受到诅咒效果 / 最大降幅 / 100% 显示免疫 / 不计入施加诅咒）、13 行名称与默认 0%、不影响 DPS / 生存值。全量 **1102/1102** 通过。
- **词缀审计（80 组上下文：新增纽带 / 资源 / 恢复 / 灵药 / 真实之焰 / 诅咒 / 狂风 / 护甲等核心天赋专项）**：已实现 **4700** / 未实现 **830** / 无需实现 **116**（合计 5646）。
- **生存新增两行（T-27）**：`受伤缓冲`（Σ「+N% 受伤缓冲」，排除敌人受伤缓冲与最近条件词缀）与 `几率避免伤害`（Σ「+N% 几率避免伤害」+ 迷踪 25% × 迷踪效果，上限 100%）；几率避免伤害计入承伤 / EHP 避免伤害乘区；全量 **1142/1142**。
- **哨卫技能暴击（T-26）**：`+N% 哨卫技能暴击值` 与 `+N% 哨卫技能暴击伤害` 仅当所选技能带「哨卫」标签时计入对应攻击 / 法术暴击率与暴击伤害；非哨卫技能不计入；全量 **1139/1139**。
- **核心天赋批量实现（T-25，2026-12-30 用户逐条确认）**：已实现潜移默化、灰烬装甲、火上浇油、真实之焰、生命通道、逃脱大师（仅 +1 偏斜层数）、合力、聚气凝神、养精蓄锐、近在眉睫（满 5 层）、疾徐（默认敌人加剧满）、在劫难逃（仅诅咒来源）、卑劣（按配置页怪物点燃 / 创伤 / 凋零计数）、结界、对症下药、赋能（仅魔灵）、纽带全量机制（配置页纽带 / 纽带层数；初始上限 3 层，每层 +40% 召唤物伤害 / +10% 速度；含领主 / 侵略如火等纽带词缀）、炙手可热（默认满 10 层）、狂风（补审计上下文）；同构武装本次跳过，众志成城移入无需实现；配置页新增怪物被点燃 / 创伤 / 凋零、最近消耗魔力、已封印魔力 / 生命、纽带 / 纽带层数。
- **计算页补充行与异常伤害（T-24）**：其他新增击退距离 / 破击蓄能回复速度 / 斩击几率 / 诅咒效果 / 灵药每秒充能进度；生存新增伤害优先抵扣魔力；召唤物新增每秒统御值 / 强化技能使用几率 / 魔灵终极技能冷却回复速度 / 魔灵终极技能伤害 / 魔灵终极技能异常伤害；异常伤害（普通 / 额外 / 加深）仅作用于创伤 / 点燃 / 凋零三类异常持续池；「每 6 点智慧，+1 点魔力」按当前智慧折算固定魔力；召唤物生命自然回复速度与「+1 一次能够放置的哨卫数量」移入无需实现；全量 **1123/1123**。
- **哨卫技能词缀（T-23）**：技能标签含「哨卫」时计入「哨卫伤害」（普通增伤池 / 额外乘区）与「哨卫技能释放频率」（速度行）；哨卫速度由释放频率控制，不直接吃攻击/施法速度；拥有核心天赋「同频共振」时攻击哨卫计入攻击速度、法术哨卫计入施法速度（并含其额外 +25% 哨卫伤害）；哨卫技能不激活法术迸发、不乘连续攻击倍率；全量 **1115/1115**。
- **其他新增两行（T-22）**：计算页「其他」分组新增 `恶兆累计效率`（(100% + 普通提高) × 额外乘区，行值净增益）、`恶化几率`（百分点合计、区间取上限、天赋点数放大、不封顶）；排除额外层数 / 恶化伤害 / 恶化持续时间等文本；全量 **1111/1111**。
- **纠缠伤害（T-21）**：纠缠技能判定唯一为「技能被法术纠缠（Spell_Tangle）辅助」（`TangleResolver.IsTangleSkill` 不再按技能 tag 判定）；`+N% 纠缠伤害` 进入普通增伤池、`+N% 纠缠伤害加深` 进入独立乘区，仅对纠缠技能生效；审计新增 `p1-tangle-supported` 上下文后 `talent.Goddess_of_Knowledge.n-3-3`、`equipment.wand.suffix.140322780`、`equipment.tin-staff.suffix.140121780` 转入已实现。
- **其他新增两行（T-20）**：计算页「其他」分组新增 `魔灵之源效果`、`贯注速度`：统计对应词缀合计（区间取上限、天赋按点数放大、额外乘区独立相乘），并计入当前所选技能有效辅助（技能页辅助 ∪ 词缀授予辅助）中的「被辅助技能 +N% 提供的魔灵之源效果」（魔灵之友 / 精密 超能共生 / 精密 魔灵之友等）与「被辅助技能 +N% 贯注速度」（贯注强化等），按辅助有效等级与轮换覆盖率折算；全量 **1106/1106**。
- **已实现未移除排查（T-19）**：新增 3 组部位专项上下文（胸甲 / 头盔 / 盾牌目标装备 + 基础防御值）后，8 条部位限定防御词缀（`从胸甲 / 从头盔 / 从盾牌 / 从所有防具获得…`，含 3 条盾牌后缀与高塔序列）从「未实现」移入「已实现」；另将依赖 `BuildAffixListBuilder` 才能观测的 5 条专属光环效果（4 条腰带腐蚀 + 腐殖恩泽）与 2 条被动光环行授予辅助（无首之冕）按特殊实现登记。
- **无需实现追加（T-17）**：用户指定 28 条负面状态 / 触发类词缀移入无需实现（天赋 22 条 + 装备腐蚀手套 6 条：无法被打断、格挡回复、保留 1 点生命、获得战意 / 迷踪 / 坚韧 / 攻击激进 / 强硬 / 灵动、位移速度转换、返还延伸、麻痹施加 / 闪电渗透、法术迸发 / 纠缠触发护盾充能与聚能、施加软弱、低护盾充能等）。
- **无需实现追加（T-18）**：用户指定 26 组词缀文本 + 所有「获得…祝福」词缀移入无需实现，共新增 **79** 条（未实现 71 条 + 已实现 8 条；其中「获得…祝福」39 条，含祝福层数由配置页控制口径）；`无需实现.json` 共 **110** 条。剩余相关未实现：`免疫诅咒`（2 条，不在本次 12 项列表）、`魔灵免疫元素伤害`（召唤物伤害免疫）、`memory_revival.500204500`（溢出避免元素异常转换机制）。

### 最终之人 · 追迹冰矢（局部支持）

- 仅主动第 0 行 Homing_Frost_Bolt 与 The_Ultimate_One 组合激活发条核心。计算快照跳过第二辅助槽，保留存档。该组合按挂满纠缠估算，附身倍率仍由公共秒伤链乘一次。
- 每 +2 投射物生成 1 支额外冰矢，最多 3 支。凝聚时间按施法速度的 55% 折算。未发射每支额外 4%，最多 6 支。诸我之我按覆盖率每支增加 36% 冰结效果，最多 216%，仅改变冰冷承伤。
- 天穹追踪期间施法速度减半，弹射最多增加 2 次召还，穿透至多 4 次且只增加回程伤害。FrostBoltConditions 可指定覆盖率、命中比例和库存。计算假设与回归样例见 HomingFrostBoltTests。只覆盖此组合，不登记全英雄已完成。
- D 档神射手的朦胧占用前置节点。导入先恢复棱镜，再按界面相同的板上下文加点。棱镜替代的直接前置无需投入点数，仍检查列门槛、可用点数及其他前置。

### R234 扩展模板往返

- 通过 TemplateRoundTripTests 直接导入 A、B、C 原档。tlfExtras 只作兼容数据，导入后同步更新 bindings 与 inputs.gearDetails 的装备键，清除已删除实例，普通档不继承扩展。
- 只为存档实际加点、原树为空、有逆像来源且在范围内的位置创建角色局部节点。保留前置、点数与卸下逆像校验，禁止改写共享天赋库。映射空位暂不赋予原节点属性。
