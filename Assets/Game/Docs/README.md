# AdventureParty 开发文档索引

> **给 AI / 换机开发者：** 先读本页，再按任务打开对应文档。  
> **快照日期：** 2027-01-01  
> **代码最后一次功能提交：** 2026-09-09（`e31ca7e6`，武器管线 + 全量运行时武器）  
> **2026-09-09 之后到本快照：** 仓库无新的玩法提交。文档按当前代码与本地 Content 现状重整理。

---

## 1. 读哪份

| 顺序 | 文档 | 何时读 |
| --- | --- | --- |
| 1 | [`DevHandoff.md`](DevHandoff.md) | **每次开工**。现状、下一步、暂缓项、换机步骤 |
| 2 | 按任务 | 见下表 |
| 3 | 规则 | `.cursor/rules/combat-deferred-until-equip.mdc`、`.cursor/rules/weapon-pipeline-handoff.mdc` |

| 任务 | 文档 |
| --- | --- |
| 武器整理 / 重生 CSV / 等级 / 匕首武术 | [`WeaponPipeline.md`](WeaponPipeline.md) |
| 穿戴装备（套装、部位、穿模、缺口） | [`EquipmentPipeline.md`](EquipmentPipeline.md) |
| 道具浏览目录 / Content 全项目拷贝 | [`ItemAndContentCatalog.md`](ItemAndContentCatalog.md) |
| 战斗四层属性、伤害决策 | [`CombatSystemOverview.md`](CombatSystemOverview.md) |
| 动画姿态与招式槽 | [`CombatMoveTemplates.md`](CombatMoveTemplates.md) |
| 近战扫掠出伤 | [`MeleeSweepHitDetection.md`](MeleeSweepHitDetection.md) |
| Sim / Brain 未做项 | [`CombatSimAndBrainGaps.md`](CombatSimAndBrainGaps.md) |
| 武器类型文件夹 | [`../Data/Weapons/README_CategoryFolders.md`](../Data/Weapons/README_CategoryFolders.md) |

---

## 2. 一句话现状（2027-01-01）

近战 AI 主干可玩。全项目武器已整理并生成约 408 条运行时数据（等级/类型/长度已填，攻防等仍为 0）。  
Fantasy Hero **套装装备数据**已有（120 套、CSV 653 件、可穿到模块角色身上），但**还没有**：装备战斗数值、负重进战斗、其它包附件接入英雄、道具运行时表、属性面板。

下一刀：**穿戴装备 / 道具体系**（再做武器属性面板、再按阵营填武器数）。战斗数值精调与远程完善继续暂缓。

---

## 3. 权威数据在哪

| 内容 | 运行时（进 Git） | 浏览整理（本地，gitignore） |
| --- | --- | --- |
| 武器 | `Resources_moved/Config/WeaponItems.csv` + `Data/Weapons/Items/` + `Prefabs/Weapons/World/` | `Content/Weapons/` |
| 装备 | `EquipmentSets.csv` + `EquipmentItems.csv` + `Data/Equipment/Items/` + `Prefabs/Equipment/World/` | `Content/Equipment/` |
| 道具 | **尚无**运行时 CSV/SO | `Content/Items/`（药水/书/食物/贵重物） |

`Assets/Synty/`、`Assets/Newanimaton/`、`Assets/Game/Content/` 都不进 Git。

---

## 4. 维护

阶段性收工或换机前：更新 `DevHandoff.md` §1–§3、对应管线文档、本页快照日期，再提交推送。不要只靠聊天记录。
