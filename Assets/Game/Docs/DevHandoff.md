# 开发交接备忘（Dev Handoff）

> **给另一台电脑上的 Cursor / 自己：** 先读 [`README.md`](README.md)，再读本文，再按任务打开管线文档。  
> **文档快照：** 2027-01-01  
> **代码最后功能提交：** 2026-09-09（武器全量管线）  
> **分支：** `main`

---

## 1. 一句话现状

**近战 AI 主干可收口：** 拔刀 → 交战 → CombatBrain + CombatSim。近战武艺动画已验收；属性/武艺持久化可用。

**武器内容已整理并进运行时：** 约 408 把，类型 + 等级 + 长度已填；攻防/穿甲/切割/钝器/词条/中文名仍空，等阵营倒推。匕首、武术分类与挂点已接。

**穿戴装备：** Fantasy Hero 120 套可生成、进背包、穿到模块英雄身上；**没有**装备战斗数值、品级整理、负重进战斗。其它包附件只在本地 Content 浏览树。

**道具：** 仅本地 `Content/Items` 浏览（药水/书/食物/贵重物约 221），无运行时表。

**战斗数值精调、远程完善 → 仍等完整装备/道具体系后再做。**

下一刀优先：

1. **整理并闭环穿戴装备**（清单/品级约定 → 数据字段 → 穿戴与负重）  
2. **道具正式名单与运行时**（从 Content 筛选，不要 221 件全进游戏）  
3. **武器/装备属性面板 UI**  
4. 阵营设计后再填武器与装备数值  

武器细读 [`WeaponPipeline.md`](WeaponPipeline.md)；装备细读 [`EquipmentPipeline.md`](EquipmentPipeline.md)；道具/Content 细读 [`ItemAndContentCatalog.md`](ItemAndContentCatalog.md)。

---

## 2. 已完成（按时间，仍有效）

### 2.1 装备数据与穿模（更早，2026 上半年）

- 模块部件目录、120 套 `EquipmentSets.csv`、物品 CSV/SO、世界拾取、Icon Studio 图标  
- 肩甲并入 Body；角色面板六格换装驱动 `ModularHeroVisual`  
- 这是「能穿上看见」，不是完整护甲结算。见 `EquipmentPipeline.md`

### 2.2 战斗主干（2026-07）

- 装备 UI / 持久化、姿态 Controller、近战扫掠、CombatSim/Brain、耐力与拉开  
- 详见下文「战斗耐力」「战斗 AI」与 `CombatSystemOverview.md`

### 2.3 武器全量整理与数据管线（2026-08 → 09）

- 本地 `Content/Weapons` 按类型整理，后缀 `+1…+4` = 粗制…上古  
- `Dagger`、`Martial`（Content 文件夹 `Wushu`）、`Misc`  
- `Game/Weapon/From Content/Generate All` → CSV + SO + World  
- 伤害公式已读武器 attack/defense 与 armorPenetration；cut/blunt 仅字段  
- Content / Synty / Content 浏览树不进 Git  

### 2.4 2026-09-09 之后

无新的玩法提交。2027-01-01 只重整理文档（本快照）。

### 2.5 本地商包（不进 Git）

| 路径 | 说明 |
| --- | --- |
| `Assets/Synty/` | Polygon 全包 + Mistage + PurePoly |
| `Assets/Newanimaton/` | Warrior Mecanim |
| `Assets/Game/Content/` | 武器/装备/道具浏览拷贝 |

本机 2027-01-01 上述三处都在。`Content/武器等级/` 已不在（武器改用后缀）。

---

## 战斗耐力（Fight Endurance）

- 组件：`CombatEndurance` + 头顶 `CombatEnduranceBar`（仅交战/战斗姿态可见）
- 当前基准：`baseMax≈33`、`baseRegen≈14`
- 攻击/闪避/翻滚/突进/格挡吸收消耗；持武移动加速回复
- **回耐节奏**：下次轻击会把耐力耗到 **≤25%** 时拉开，**等 ≥50%** 后回战
- **拉开方式**：武术/单手/远程且不负重 → 闪避；双手/负重 → 步行后退（负重尚未接穿戴总和）
- **距离门**：`CombatWeaponReach`；武器 `meleeEngageRangeOverride` 已按网格长度预填
- 菜单：`Game/Combat/Create Or Open Weapon Reach Config`；`Load Full-Cover Sim Queue On Selected`

## 战斗 AI 决策（属性已接通）

来招：`CombatDecisionMath` → Brain（察觉 → 防/闪 → 碾压/完美防 → 进攻欲望 → 暴击）。  
播速：`CombatAnimSpeed`。详见 `CombatSystemOverview.md` §5。

---

## 3. 接下来建议顺序

### 3.1 明确暂缓

| 暂缓项 | 原因 |
| --- | --- |
| 近战数值精调、扫掠 tip、武器相克 | 缺完整穿戴装备/道具（见 `combat-deferred-until-equip.mdc`） |
| 远程武艺/射击完善 | 已知问题，不阻塞 |

### 3.2 当前可推进

| 优先级 | 任务 | 说明 |
| --- | --- | --- |
| **P0** | **穿戴装备整理与体系** | 先清单/是否品级，再字段与负重；读 `EquipmentPipeline.md` |
| **P0** | **道具筛选与运行时** | Content 221 件是浏览集；读 `ItemAndContentCatalog.md` |
| **P0** | **武器/装备属性面板** | 武器字段已在 SO；装备 SO 还缺战斗字段 |
| P1 | 清理遗留 `set_*_Shoulder` 资产 | 81 个，CSV 已不含 Shoulder 行 |
| P1 | 阵营 → 倒推武器/装备数值 | 用户计划：装备统计完再做阵营 |
| P2 | 流血/僵直；匕首 UI 节点；武器图标 | |
| P3 | Controller 运行时加载；手动键覆盖 AI | |

填完武器数值后，禁止无备份执行 `From Content/Generate All`。

---

## 4. 另一台电脑怎么接

1. `git pull`  
2. 本地准备：`Assets/Synty/` + `Assets/Newanimaton/`  
3. Unity 打开，等编译  
4. Cursor 丢：`Docs/README.md` + `DevHandoff.md`  
5. 运行时武器/装备不依赖 Content；只有重扫或人工再整理才需要 Content  

快速自测：

1. 队友换装：六格装备应改变模块外观  
2. 拔刀近战；可试双匕首 / Martial 武器  
3. NPC + `CombatSimOpponent` → 右键攻击  
4. `Data/Weapons/Items/Dagger`、`Martial` 的 grade；`EquipmentItems.csv` 约 653 行  

---

## 5. 相关路径速查

| 用途 | 路径 |
| --- | --- |
| 文档索引 | `Assets/Game/Docs/README.md` |
| 本备忘 | `Assets/Game/Docs/DevHandoff.md` |
| 武器管线 | `Assets/Game/Docs/WeaponPipeline.md` |
| 装备管线 | `Assets/Game/Docs/EquipmentPipeline.md` |
| 道具与 Content | `Assets/Game/Docs/ItemAndContentCatalog.md` |
| 战斗总览 | `Assets/Game/Docs/CombatSystemOverview.md` |
| 武器 CSV | `Assets/Game/Resources_moved/Config/WeaponItems.csv` |
| 装备套装/物品 CSV | `EquipmentSets.csv` / `EquipmentItems.csv` |
| 暂缓规则 | `.cursor/rules/combat-deferred-until-equip.mdc` |

---

## 6. 维护约定

换机器或阶段性收工：先改 `README.md` 快照、本文 §1–§3、对应管线文档，再提交推送。
