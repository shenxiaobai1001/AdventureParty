# 武器内容管线（Weapon Pipeline）

> **给 AI / 换机开发者：** 本文说明武器从「资源包整理 → 运行时数据」的完整链路。  
> **最后更新：** 2027-01-01（文档重整理；武器数据仍以 2026-09 生成为准）  
> **配套：** `README.md`、`DevHandoff.md`、`EquipmentPipeline.md`、`CombatSystemOverview.md`、`Data/Weapons/README_CategoryFolders.md`

---

## 0. 一句话

**本地**用 `Assets/Game/Content/Weapons/{类型}/{名字+等级}/` 整理全部武器视觉；**运行时**以 `WeaponItems.csv` + `Data/Weapons/Items/{Category}/*.asset` + `Prefabs/Weapons/World/*_World.prefab` 为准。  
当前已批量生成约 **408** 条（等级+类型+长度），**攻击/防御/穿甲/切割/钝器/词条/名称文案仍为 0 或占位**，等阵营设计后再倒推填表。

---

## 1. 已完成事项（做到哪了）

### 1.1 资源盘点与 Content 整理（本地，不进 Git）

| 来源包 | 路径（本地） | 已整理进 Content 的内容 |
| --- | --- | --- |
| Synty Polygon* | `Assets/Synty/Polygon…` | Hero / Kingdom / Dungeon / DarkFantasy / Goblin / Vikings / Generic 武器 |
| Daniel Mistage | `Assets/Synty/Daniel Mistage/Stylized Fantasy Armory` | 武器/盾 + 部分道具 + 附件 |
| PurePoly | `Assets/Synty/PurePoly/Free Fantasy RPG Weapons` | 武器 + 少量道具 |
| 人工分拣 | `Assets/Game/Content/Weapons` | 按类型文件夹 + 后缀 `+1…+4` 标等级；匕首独立；武术为 `Wushu` |

**等级后缀约定（已定稿）：**

| 后缀 | 枚举 `WeaponGrade` | 中文 |
| --- | --- | --- |
| `+1` | `Crude` | 粗制 |
| `+2` | `Common` | 普通 |
| `+3` | `Fine` | 精良 |
| `+4` | `Ancient` | 上古 |

文件夹示例：`Content/Weapons/Dagger/Hero_SM_Wep_Dagger_01+1/`  
无后缀的条目生成时**默认普通(+2)**并打 Warning（刀、炸弹、指虎等仍有若干未标）。

**Content 不进 Git 的原因：** 内含 Synty/商包网格拷贝（约上百 MB），与 `Assets/Synty/` 同属本地商包层。换机需本地导入 Synty/Mistage/PurePoly 后，按本文恢复整理或直接使用已提交的 CSV/Data。

### 1.2 分类与武艺枚举（已定稿）

`WeaponCategory` / `WeaponProficiencyType`（关键变更）：

| Category | Proficiency | 动画姿态要点 |
| --- | --- | --- |
| `Dagger`(=6) | `Dagger` | 单持 → `OneHandSingle`；双持双刃 → `DualBlades`（Ninja） |
| `Martial`(=14) | `MartialArts` | 始终 `MartialArts`（Karate）；专用挂点 |
| `Misc`(=16) | `Throwing` | 工具/炸弹等 |
| 其余剑锤斧枪… | 同名武艺 | 见 `CombatMoveStanceResolver` |

旧 `ObsoleteDagger` 已废弃，短刃不再并进 Sword。

Content 文件夹名 `Wushu` → 生成时映射为 `Martial`。

### 1.3 数据字段（SO + CSV）

`SyntyWeaponItemData` / `WeaponItemRow` / `WeaponItems.csv` 已含：

| 字段 | 状态 | 说明 |
| --- | --- | --- |
| `grade` | ✅ 已填 | 1–4 |
| `category` / `pack` / `proficiencyType` | ✅ 已填 | 类型文件夹权威 |
| `weaponLength` / `meleeEngageRange` | ✅ 已测 | 网格包围盒 → 交战距离覆盖 |
| `attack` / `defense` | ⚠ 结构有，数值 0 | 伤害公式已读；待阵营填表 |
| `armorPenetration` | ⚠ 0 | 命中后忽略部分防御；设计上偏远程 |
| `cutChance` / `bluntChance` | ⚠ 仅字段 | 流血 / 僵直概率；**尚无状态系统结算** |
| `specialAffixId/Name/Description` | ⚠ 空 | 词条结构预留 |
| `name` / `description` / `price` | ⚠ 占位 | 名=文件夹基名；描述/价值后填 |

### 1.4 生成器与菜单

| 菜单 | 作用 |
| --- | --- |
| `Game/Weapon/From Content/Generate All` | 扫 Content → 写 CSV → 重建 ItemData + World 预制体 |
| `Game/Weapon/From Content/1…` / `2…` | 分步 |
| CLI | `-executeMethod GenerateWeaponAssetsFromContent.GenerateAllFromCommandLine` |

实现：`Assets/Game/Scripts/Editor/GenerateWeaponAssetsFromContent.cs`  
旧 Hero/Kingdom-only `GenerateWeaponAssets` 的「Generate All」已转调 Content 管线。

### 1.5 装备 / 动画挂钩（已接线）

- `HeroWeaponVisual`：`Socket_WeaponHand_Martial_R` / `_L`（指虎/拳套）
- `CombatMoveStanceResolver`：Martial → MartialArts；双匕首 → DualBlades
- `WeaponProficiencyMapper`：`IsEdged` 含 Sword+Dagger；Martial/Misc 手规则
- `MeleeAttackController.ComputeDamage`：`base + weapon.attack + 力量…`，防御侧加装备 `defense`，`armorPenetration` 削减减伤
- 武艺配置 CSV 已加 **匕首** 行：`WeaponProficiencyConfig.csv` / Gain / LevelEffects

### 1.6 当前仓库内运行时规模（约）

- `WeaponItems.csv`：~408 行  
- `Data/Weapons/Items/{Category}`：~407 `.asset`（一对 Mistage 手枪曾同 stem，生成器已加去重后缀）  
- `Prefabs/Weapons/World`：对应 World 拾取预制体  

---

## 2. 接下来做什么（建议顺序）

| 优先级 | 任务 | 依赖 / 说明 |
| --- | --- | --- |
| **P0** | **穿戴装备 / 道具体系** | 装备见 `EquipmentPipeline.md`；道具见 `ItemAndContentCatalog.md`；**数值精调仍暂缓** |
| **P0** | **武器属性面板 UI** | Kenshi 风格参考即可；字段用现有 SO；**不要**做偷窃/室内惩罚等截图里的 Kenshi 专属项 |
| **P1** | **补全 Content 缺 `+等级` 的文件夹** 后重跑 Generate | 否则默认普通 |
| **P1** | **阵营设计 → 倒推填** attack/defense/pen/cut/blunt/price/描述/词条 | 用户明确计划：装备统计完 → 阵营 → 再填武器数 |
| **P2** | 流血 / 僵直状态机，接上 `cutChance` / `bluntChance` | 现无 Bleed/Stun 玩法系统 |
| **P2** | `UIStatePanel` 增加 **Dagger** 节点（脚本映射已有，Hierarchy 可能缺子物体） | 否则面板看不到匕首熟练度 |
| **P2** | 武器图标：`WeaponIconStudio` F6 批渲 → `Game/Weapon/3. Rebind…` | 多数新武器 icon 可能缺 PNG |
| **P3** | Controller 运行时加载（去掉纯 AssetDatabase） | 进包/他机 |
| **暂缓** | 近战数值精调、远程完善、武器相克 | 见 `.cursor/rules/combat-deferred-until-equip.mdc` |

---

## 3. 缺什么资源 / 本地准备

### 3.1 必有（各机本地，不进 Git）

| 资源 | 路径 | 用途 |
| --- | --- | --- |
| Synty 各 Polygon 包 | `Assets/Synty/Polygon*` | 武器/角色网格；CSV 的 `syntyPrefab` 指向此处 |
| Daniel Mistage Armory | `Assets/Synty/Daniel Mistage/…` | Mistage 武器 |
| PurePoly Free Fantasy RPG Weapons | `Assets/Synty/PurePoly/…` | PurePoly 武器 |
| ExplosiveLLC Warrior 动画 | `Assets/Newanimaton/…` | DualBlades/MartialArts 等 Controller |
| Content 整理树（可选重建） | `Assets/Game/Content/Weapons` | 仅当要**重新扫表**时需要；日常改数值改 CSV/SO 即可 |

### 3.2 仓库已有、无需再找

- 运行时武器 SO / World 预制体 / `WeaponItems.csv`  
- 战斗脚本、武艺 CSV、文档  

### 3.3 尚未制作 / 缺失的游戏内容

| 缺口 | 说明 |
| --- | --- |
| 武器中文名、描述、价格 | 未做 |
| 攻击/防御/穿甲/切割/钝器数值 | 全 0 |
| 特殊词条内容与结算 | 仅字段 |
| 武器图标 PNG | 大量新 ID 可能未渲 |
| 流血、僵直效果 | 无系统 |
| 道具属性面板 Prefab/UI | 未做 |
| 装备（甲）完整穿戴与负重进战斗 | 装备数据有部分，体系未闭环 |
| 阵营数据 | 未开始 |
| UI 匕首武艺节点 | 可能缺 Hierarchy |
| 远程射击完善 | 已知问题，暂缓 |

### 3.4 Mistage 色板说明（易踩坑）

Mistage `BASIC MATERIAL` 的贴图是**调色板 UV**，不是「材质球调色就能换配色」。黑盾看起来黑白是因为 UV 点在灰色格；换色用现成 `IronShieldPurple/Red` 变体，或改 UV/色板。详见对话记录；非漏开开关。

---

## 4. 关键代码路径

| 用途 | 路径 |
| --- | --- |
| Content→CSV/SO 生成器 | `Scripts/Editor/GenerateWeaponAssetsFromContent.cs` |
| 等级枚举 | `Scripts/Weapons/WeaponGrade.cs` |
| 类型枚举 | `Scripts/Weapons/WeaponCategory.cs` |
| 武艺枚举 | `Scripts/Combat/WeaponProficiencyType.cs` |
| 手规则 / 双持刃判定 | `Scripts/Combat/WeaponProficiencyMapper.cs` |
| 姿态解析 | `Scripts/Combat/CombatMoveSlotConfigData.cs` → `CombatMoveStanceResolver` |
| 武器 SO | `Scripts/Weapons/SyntyWeaponItemData.cs` |
| CSV 行 | `Scripts/Data/WeaponItemData.cs` |
| 伤害读武器攻防 | `Scripts/Combat/MeleeAttackController.cs` |
| 武术挂点 | `Scripts/Character/HeroWeaponVisual.cs` |
| 配置表 | `Resources_moved/Config/WeaponItems.csv` 等 |

---

## 5. 换机最小步骤

1. `git pull`  
2. 本地导入 `Assets/Synty/` + `Assets/Newanimaton/`（及 Mistage/PurePoly 若要改源网格）  
3. Unity 打开等编译  
4. **不必**先有 Content：运行时用已提交的 CSV/Data 即可  
5. 若要增删武器并重扫：恢复/重建 `Content/Weapons` 结构后跑 `From Content/Generate All`  
6. 读本文 + `DevHandoff.md` 再动手  

---

## 6. 维护约定

- 改武器**数值/文案**：优先改 `WeaponItems.csv` 再 `Game/Weapon/4. Refresh ItemData From CSV`（或改 SO 后记得回写策略，避免下次扫 Content 冲掉——**扫 Content 会重建 CSV**，阵营填表后勿盲目全量 Generate，应做「保留数值的合并」或只手改 CSV）。  
- 全量 `From Content/Generate All` 会按 Content **重建** CSV（攻击等仍写 0）。**填完数值后禁止无脑全量覆盖**，除非先备份 CSV。  
- 阶段性收工：更新本文 §1–§3 与 `DevHandoff.md` §1，再提交推送。
