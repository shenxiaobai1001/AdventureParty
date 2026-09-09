# 武器物品文件夹 = WeaponCategory（武器=武艺）

把武器 `.asset` 放进对应类型文件夹。投掷无独立物品文件夹（Misc 走投掷武艺）。武术武器文件夹为 **Martial**（Content 整理侧叫 `Wushu`）。

| 文件夹 | 含义 | 占手 / 姿态 |
| --- | --- | --- |
| Sword | 单手剑 | 单手 → OneHandSingle |
| GreatSword | 巨剑 | 双手 |
| Hammer | 单手锤 | 单手 |
| GreatHammer | 重锤 | 双手 |
| Axe | 单手斧（重、非开刃） | 单手 |
| GreatAxe | 巨斧 | 双手 |
| **Dagger** | **匕首**（已独立，不再并进 Sword） | 单持 OneHandSingle；双持 DualBlades(Ninja) |
| Spear | 长枪 | 双手 |
| Staff | 法杖 | 右手+锁左手 |
| Shield | 盾 | 仅左手 |
| Bow | 弓 | 双手（左持弓） |
| Crossbow | 弩 | 双手 |
| LongGun | 长火枪 | 双手 |
| ShortGun | 短火枪 | 单手 |
| **Martial** | **指虎/拳套等** | 武术挂点 + MartialArts(Karate) |
| **Misc** | 工具/炸弹等 | 多按单手；武艺默认 Throwing |

等级：见 SO/`WeaponItems.csv` 的 `grade`（1 粗制 … 4 上古）。Content 侧用文件夹名后缀 `+1…+4`。

法杖场景预制体：`Assets/Game/Prefabs/Weapons/Scene/Staff/`（若有）

UI 节点（`UIStatePanel`）：Sword / Greatsword / Hammer / HeavyHammer / Axe / HeavyAxe / LongHandled / Wand / Bow / Bolt / Longgun / Shortgun / Shield / Throw / Wushu / **Dagger**（脚本已映射；Hierarchy 若无 Dagger 子节点需补）

完整管线：`Assets/Game/Docs/WeaponPipeline.md`
