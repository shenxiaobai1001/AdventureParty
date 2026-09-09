# 开发交接备忘（Dev Handoff）

> **给另一台电脑上的 Cursor / 自己：** 先读本文，再读文末「相关文档」。  
> **最后更新：** 2026-09-09  
> **分支：** `main`

---

## 1. 一句话现状

**近战 AI 主干可收口：** 装备拔刀 → 交战 → CombatBrain + CombatSim。近战武艺招式动画已验收；属性/武艺持久化可用。  
**武器内容管线已打通：** 全项目武器按类型+等级整理后，批量生成 ~408 条运行时数据（等级/类型/长度已填；攻防等数值仍为 0，等阵营倒推）。  
**匕首 / 武术武器** 已独立分类与挂点；双匕首走 DualBlades(Ninja)，武术武器走 MartialArts。

**战斗数值精调、远程完善 → 仍等完整装备/道具体系后再做。**

下一刀优先：

1. **装备 / 道具体系**（甲胄、背包、负重进战斗）  
2. **武器属性面板 UI**（数据字段已在 SO，面板未做）  
3. 阵营设计后填武器 attack/defense/词条等  

武器细节权威文档：`WeaponPipeline.md`。

---

## 2. 近期做了什么（摘要）

### 2.1 战斗主干（2026-07，仍有效）

- 装备 UI / 持久化、姿态 Controller 切换、近战扫掠出伤、CombatSim/Brain、耐力与拉开策略  
- 详见下文「战斗耐力」「战斗 AI」与 `CombatSystemOverview.md`

### 2.2 武器全量整理与数据管线（2026-08 → 09）

- 扫描 Synty 全包 + Daniel Mistage + PurePoly；本地 `Content/Weapons` 按类型整理，后缀 `+1…+4` = 粗制…上古  
- 正式 **`Dagger`**、**`Martial`**（Content 文件夹名 `Wushu`）、**`Misc`**  
- `GenerateWeaponAssetsFromContent`：`Game/Weapon/From Content/Generate All`  
- CSV/SO 扩展：grade、attack、defense、armorPen、cut/blunt、weaponLength、词条占位  
- 伤害公式已读武器攻防与穿甲；切割/钝器仅字段，尚无流血/僵直系统  
- **Content 目录不进 Git**（商包拷贝）；运行时以 CSV + `Data/Weapons` 为准  

### 2.3 本地商包（不进 Git）

| 路径 | 说明 |
| --- | --- |
| `Assets/Synty/` | Polygon / Mistage / PurePoly 等，`.gitignore` |
| `Assets/Newanimaton/` | Warrior Mecanim |
| `Assets/Game/Content/` | 整理用浏览拷贝，`.gitignore` |

---

## 战斗耐力（Fight Endurance）

- 组件：`CombatEndurance` + 头顶 `CombatEnduranceBar`（仅交战/战斗姿态可见）
- 当前基准：`baseMax≈33`、`baseRegen≈14`
- 攻击/闪避/翻滚/突进/格挡吸收消耗；持武移动加速回复
- **回耐节奏**：下次轻击会把耐力耗到 **≤25%** 时拉开，**等 ≥50%** 后回战并允许打一轮
- **拉开方式**：武术/单手/远程且不负重 → 闪避；双手/负重 → 步行后退（`CombatDisengagePolicy`）
- **距离门**：`CombatWeaponReach`；单武器可用 `meleeEngageRangeOverride`（生成器已按网格长度预填）
- 菜单：`Game/Combat/Create Or Open Weapon Reach Config`；`Load Full-Cover Sim Queue On Selected`

## 战斗 AI 决策（属性已接通）

来招链路：`CombatDecisionMath` → Brain（察觉 → 防/闪 → 碾压/完美防 → 进攻欲望 → 暴击）。  
播速：`CombatAnimSpeed`（力量/灵巧/韧性）。详见 `CombatSystemOverview.md` §5。

---

## 3. 接下来建议顺序

### 3.1 明确暂缓

| 暂缓项 | 原因 |
| --- | --- |
| 近战数值精调、扫掠 tip、武器相克 | 缺完整装备/道具，调了易作废（见 `.cursor/rules/combat-deferred-until-equip.mdc`） |
| 远程武艺/射击完善 | 已知问题，不阻塞 |

### 3.2 当前可推进

| 优先级 | 任务 | 说明 |
| --- | --- | --- |
| **P0** | **装备 / 道具体系** | 穿戴甲胄、背包、负重；解锁后续数值验收 |
| **P0** | **武器属性面板** | 读 `SyntyWeaponItemData`；参考 Kenshi 布局即可，勿照搬偷窃/室内惩罚 |
| P1 | 补 Content 缺等级后缀 → 慎重点名重扫 | 全量 Generate 会冲掉已填数值，见 `WeaponPipeline.md` §6 |
| P1 | 阵营 → 倒推武器数值/词条/描述 | 用户计划路径 |
| P2 | 流血/僵直接 cut/blunt；匕首 UI 节点；武器图标批渲 | |
| P3 | Controller 运行时加载；手动键覆盖 AI | |

---

## 4. 另一台电脑怎么接

1. `git pull`  
2. 本地准备：`Assets/Synty/` + `Assets/Newanimaton/`（要改源网格再加 Mistage/PurePoly）  
3. Unity 打开工程，等编译  
4. Cursor 优先丢：`DevHandoff.md` + `WeaponPipeline.md`  
5. 运行时武器**不依赖** Content；只有要重新从整理树生成时才需要本地 Content  

快速自测：

1. Teammate 拔刀近战；可试双匕首 / 武术 Martial 武器  
2. NPC + `CombatSimOpponent` → 右键攻击  
3. 检查 `Data/Weapons/Items/Dagger` 与 `Martial` 下 SO 的 grade  

---

## 5. 相关路径速查

| 用途 | 路径 |
| --- | --- |
| 本备忘 | `Assets/Game/Docs/DevHandoff.md` |
| **武器管线（细）** | `Assets/Game/Docs/WeaponPipeline.md` |
| 战斗总览 | `Assets/Game/Docs/CombatSystemOverview.md` |
| 扫掠出伤 | `Assets/Game/Docs/MeleeSweepHitDetection.md` |
| Sim/Brain 缺口 | `Assets/Game/Docs/CombatSimAndBrainGaps.md` |
| 招式表 | `Assets/Game/Docs/CombatMoveTemplates.md` |
| 武器 CSV | `Assets/Game/Resources_moved/Config/WeaponItems.csv` |
| 武器 SO | `Assets/Game/Data/Weapons/Items/` |
| 战斗脚本 | `Assets/Game/Scripts/Combat/` |
| 暂缓规则 | `.cursor/rules/combat-deferred-until-equip.mdc` |

---

## 6. 维护约定

换机器或阶段性收工时，**先改本文件 §1–§3 与 `WeaponPipeline.md`**，再提交推送，避免下一台只靠聊天记录猜进度。
