# 穿戴装备管线（Equipment Pipeline）

> **给 AI / 换机开发者：** 武器已经按类型+等级整理完。本文说明**穿戴装备**做到哪、权威数据在哪、还缺什么。  
> **最后更新：** 2027-01-01  
> **配套：** `DevHandoff.md`、`ItemAndContentCatalog.md`、`WeaponPipeline.md`

---

## 0. 一句话

Fantasy Hero **模块套装**已经能生成物品、进背包、穿到角色网格上。  
这还不是完整的「甲胄体系」：没有装备等级/防御数值，没有负重进战斗，其它资源包的附件没有接到英雄穿戴，Content 浏览树也还没按品级人工分拣（武器那种 `+1…+4`）。

---

## 1. 已完成

### 1.1 部位与套装（进 Git）

`SyntyEquipmentSlot`（`Scripts/Character/SyntyEquipmentSlots.cs`）：

| 槽 | 含义 | 说明 |
| --- | --- | --- |
| Head | 头 | 头盔附件 / 头饰 |
| Body | 身 | 躯干 + 上臂 + **肩甲**（肩已并入 Body） |
| Shoulder | 遗留枚举 | 旧 id `setId*100+3`；部件现归 Body，生成器槽顺序已不含 Shoulder |
| Forearm | 前臂 | 小臂 + 手 |
| Hips | 髋 | 髋 + 髋附件 |
| Leg | 腿 | 腿 + 膝附件 |
| Back | 背 | 披风 / 背附件 |

来源：

- 部件清单：`Game/Character/Generate Synty Equipment Catalog + Sets`  
  → `Data/Equipment/SyntyPartCatalog.txt` / `.asset`、`EquipmentSetDatabase.asset`
- 套装表：`Resources_moved/Config/EquipmentSets.csv`（**120** 套，现名仍是 `Preset_N`）
- 物品表：`Resources_moved/Config/EquipmentItems.csv`（**653** 行；空槽不生成，所以少于 120×6）

生成菜单：

| 菜单 | 作用 |
| --- | --- |
| `Game/Character/Generate Synty Equipment Catalog + Sets` | 扫模块部件 + Preset → 套装 CSV |
| `Game/Equipment/1. Generate EquipmentItems.csv From Sets` | 套装 → 物品行 |
| `Game/Equipment/2. Generate ItemData + World Prefabs` | SO + 地上拾取预制体 |
| `Game/Equipment/Generate All (CSV + Assets)` | 上面 1+2 |

实现：`Scripts/Editor/GenerateSyntyEquipmentData.cs`、`GenerateEquipmentAssets.cs`。

### 1.2 运行时规模（仓库内，2027-01-01 计数）

| 路径 | 数量 | 备注 |
| --- | --- | --- |
| `Data/Equipment/Items/*.asset` | **734** | 含 **81** 个遗留 `set_XXX_Shoulder`；CSV 已不再生成 Shoulder 行 |
| `Prefabs/Equipment/World/*.prefab` | **734** | 同样可能含旧 Shoulder 世界件 |
| `EquipmentItems.csv` | **653** | 当前权威物品表 |
| `EquipmentSets.csv` | **120** | 套装部件组合 |
| 图标 PNG | `Art/Icons` 下约有装备/武器图标（合计约 958 张，未按装备单独清点） | Icon Studio 批渲过装备图标 |

`SyntyEquipmentItemData` 现有字段：`equipmentItemId`、`setId`、`equipmentSlot`、`parts`、`worldPickupPrefab`，以及基类的名称/描述/重量/图标。  
**没有** grade、defense、armor、特殊词条。描述目前等于名称。

### 1.3 穿上身（已接线，仅 Fantasy Hero 模块）

- 活体英雄是 `PolygonFantasyHeroCharacters` 模块预制体；`ModularHeroVisual` 按 `Chr_*` 部件名显隐。
- 角色面板六个装备格：Helmet / Body / Forearm / Hips / Legs / Back。
- `EquipmentInventoryBridge`：背包格 → `HeroEquipmentProfile` → 英雄外观。
- 地上拾取：`EquipmentWorldPickup` / `EquipmentPickupInteractor`。
- 展示人偶：`EquipmentDisplayAssembler`。

**其它角色包**（DarkFantasy / Goblin / Kingdom / Vikings 等）多数是整模，附件是另一套命名，**没有**接到 `ModularHeroVisual`。

### 1.4 本地浏览目录（不进 Git）

本机若仍有 `Assets/Game/Content/Equipment/`（2027-01-01 仍在），结构是：

| 子目录 | 约数 | 内容 |
| --- | --- | --- |
| `FantasyHero_Sets/` | 734 | 套装槽位拷贝（生成目录时含当时的肩甲拆分） |
| `FantasyHero_Parts/` | 720 | `Chr_*` 静态模块件，按槽分子文件夹 |
| `DarkFantasy_Attachments/` | 28 | 暗黑奇幻附件 |
| `Goblin_Attachments/` | 50 | 哥布林 `Chr_Attach` |
| `Kingdom_Attachments/` | 10 | 王国角色附件 |
| `Kingdom_WeaponModular/` | 72 | 王国模块化武器零件（当时归进装备浏览，不是穿戴甲） |
| `Mistage_Attachments/` | 7 | 猫耳/尾、恶魔角/尾、喷气背包 |

重建：`Game/Content/Rebuild Catalog (Full Project)`（`BuildGameContentCatalog.cs`）。这是**拷贝**，不改 Synty 源路径。

装备**没有**像武器那样人工改成 `名字+1…+4` 品级文件夹。`Content/武器等级/` 现已不在本机（武器改用品级后缀）。

---

## 2. 接下来做什么

用户计划：武器整理完 → **整理穿戴装备** → 统计装备后再设计阵营 → 再倒推武器/装备数值。

| 优先级 | 任务 | 说明 |
| --- | --- | --- |
| **P0** | 人工整理穿戴装备清单 | 建议以 `Content/Equipment` 或 CSV 为底：哪些算可穿戴甲、哪些是外观/附件、是否要品级。**尚未做完这件事。** |
| **P0** | 定装备数据字段 | 至少：名称、等级、防御、重量、价值、描述、词条。现 SO 只有名/重/部件。 |
| **P0** | 穿戴影响战斗 | 负重、防御进 `MeleeAttackController` / 耐力拉开策略。文档里「负重双手改步行后退」仍是预留。 |
| P1 | 清理遗留 Shoulder 资产 | 81 个 `set_*_Shoulder` SO/世界预制体；确认无引用后再归档，避免和 Body 重复 |
| P1 | 其它包附件要不要进英雄 | DarkFantasy/Goblin/Mistage 附件目前只在 Content 里。若英雄仍是 Fantasy Hero 模块，这些不能直接套 `Chr_*` |
| P1 | 装备属性面板 | 与武器面板同一套展示需求；现 `ItemInspectUI` 只有名/描述/价格 |
| P2 | 套装中文名 | `EquipmentSets.csv` 仍是 `Preset_N` |
| P2 | 装备图标是否覆盖 653 件 | 需要时用 Icon Studio 对缺图项补渲 |

**不要**在装备数值填好之前，全量重跑 `Generate All` 覆盖已手改的 CSV——当前 CSV 还没有战斗数字，但以后会有。

---

## 3. 缺什么

### 3.1 各机本地（不进 Git）

| 资源 | 路径 | 用途 |
| --- | --- | --- |
| Fantasy Hero 模块部件 | `Assets/Synty/PolygonFantasyHeroCharacters/` | 套装 `Chr_*` 与英雄网格 |
| 其它包附件源 | DarkFantasy / Goblin / Kingdom / Mistage | 仅当要重建 Content 或做附件穿戴 |
| Content 浏览树 | `Assets/Game/Content/Equipment/` | 人工整理用；丢了可 Rebuild Catalog |

### 3.2 尚未制作的玩法内容

| 缺口 | 说明 |
| --- | --- |
| 装备品级整理 | 武器已用 `+1…+4`；装备没有 |
| 装备战斗数值 | 无 defense / 减伤 / 负重惩罚字段 |
| 负重进战斗与移速 | 体质「力量→负重」有设计，未接到穿戴总和 |
| 非 Hero 角色穿甲 | 无 |
| 装备词条 | 无 |
| 完整甲胄体系文档以外的验收 | 能穿上看见，不能当 RPG 护甲结算 |

---

## 4. 关键代码

| 用途 | 路径 |
| --- | --- |
| 槽位枚举 / 部件分类 | `Scripts/Character/SyntyEquipmentSlots.cs` |
| 装备 SO | `Scripts/Equipment/SyntyEquipmentItemData.cs` |
| CSV 行 | `Scripts/Data/EquipmentItemData.cs` |
| 背包↔外观 | `Scripts/Equipment/EquipmentInventoryBridge.cs` |
| 模块显隐 | `Scripts/Character/ModularHeroVisual.cs` |
| 套装生成 | `Scripts/Editor/GenerateSyntyEquipmentData.cs` |
| 物品/世界件生成 | `Scripts/Editor/GenerateEquipmentAssets.cs` |
| Content 重建 | `Scripts/Editor/BuildGameContentCatalog.cs` |

---

## 5. 换机

1. `git pull` 后运行时装备用仓库内 CSV/SO/World 即可，**不必**先有 Content。  
2. 要重新扫模块套装：本地必须有 `PolygonFantasyHeroCharacters`。  
3. 要人工再整理：Rebuild Catalog 或从备份恢复 `Content/Equipment`。  
4. 动手前读本文 + `DevHandoff.md`。
