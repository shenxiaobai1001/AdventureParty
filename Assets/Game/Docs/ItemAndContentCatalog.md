# 道具与 Content 浏览目录

> **给 AI / 换机开发者：** `Assets/Game/Content/` 是从商包**复制**出来的整理树，方便人工翻，**不是**运行时权威。  
> **最后更新：** 2027-01-01  
> Content **不进 Git**。换机后若目录不在，用菜单重建（需本地已导入对应商包）。

---

## 0. 一句话

Content 里已经扫过全项目的武器、装备浏览件、以及药水/书/食物/贵重物。  
**武器**后来又被人工按类型 + `+1…+4` 重排，并生成了运行时 CSV。  
**装备**有运行时套装表，但 Content 侧还没做品级整理。  
**道具**只有 Content 浏览拷贝，**没有** `ItemItems.csv` / 运行时 SO / 使用效果。

---

## 1. 怎么重建

菜单：`Game/Content/Rebuild Catalog (Full Project)`  
脚本：`Assets/Game/Scripts/Editor/BuildGameContentCatalog.cs`  
CLI：`-executeMethod BuildGameContentCatalog.RebuildFromCommandLine`

注意：

- 会删掉并重写 `Content/Weapons|Equipment|Items`。武器若已人工加品级后缀，**重建会打回生成器的类型分类**，品级后缀会丢。重建前先备份 `Content/Weapons`。
- 生成器会尽量保留 `Content/武器等级/`（若该文件夹还在）。本机 2027-01-01 **已无**该文件夹。
- 不移动 `Assets/Synty/**` 源文件。

---

## 2. 本机 Content 现状（2027-01-01）

`_CatalogIndex.txt` 是**过期摘要**（仍写 Total Weapons 412）。以文件夹实数为准。

### 2.1 Weapons（人工整理后）

`Content/Weapons/{类型}/{包_预制体名+等级}/`

| 类型文件夹 | 件数 |
| --- | --- |
| Sword | 44 |
| GreatSword | 14 |
| Dagger | 23 |
| Hammer | 41 |
| GreatHammer | 19 |
| Axe | 38 |
| GreatAxe | 17 |
| Spear | 38 |
| Staff | 33 |
| Shield | 103 |
| Bow | 10 |
| Crossbow | 1 |
| LongGun | 3 |
| ShortGun | 4 |
| Wushu | 2 |
| Misc | 18 |
| **合计** | **408**（与 `WeaponItems.csv` 行数一致） |

等级后缀见 `WeaponPipeline.md`。运行时生成：`Game/Weapon/From Content/Generate All`。  
**填过武器数值之后不要无备份全量 Generate**（会把攻防写回 0）。

### 2.2 Equipment

见 `EquipmentPipeline.md` §1.4。约：套装槽 734 + 部件 720 + 各包附件。未做品级。

### 2.3 Items（仅浏览）

`Content/Items/{Potions|Books|Food|Valuables}/{包_预制体}/`

| 类型 | 件数（本机） |
| --- | --- |
| Books | 35 |
| Food | 69 |
| Potions | 66 |
| Valuables | 51 |
| **合计** | **221** |

收录规则（生成器）：各包 `Items/` + `Props/` 里名称像药水/瓶、书/卷轴、食物、钱币宝石钥匙等；排除箱子、家具、火把、武器架等场景物。  
这是**启发式**，可能漏收或误收，人工整理道具时应再过一遍。

---

## 3. 道具：还没做的运行时

| 项 | 状态 |
| --- | --- |
| 道具 CSV / ScriptableObject | 无 |
| 使用 / 消耗 / 堆叠规则 | 背包框架在（UInventoryGrid），游戏道具内容未接 |
| 道具进战斗（投掷食物等） | 无 |
| 道具属性面板 | 无 |
| Content → 运行时生成器 | 无（武器有 `GenerateWeaponAssetsFromContent`，道具没有对等物） |

建议顺序：先定哪些 Content/Items 真正进游戏 → 再做 CSV/SO → 再做使用与 UI。不要把 221 个浏览件直接当正式道具表。

---

## 4. 本地依赖

重建 Content 需要：

- `Assets/Synty/Polygon*`（含 DarkFantasy、Dungeon、Goblin、Vikings、Generic、Hero、Kingdom）
- `Assets/Synty/Daniel Mistage/`
- `Assets/Synty/PurePoly/`

缺哪个包，对应条目就不会出现。运行时武器/装备不依赖 Content，但 CSV 里的 `syntyPrefab` 路径仍指向 Synty，缺包则网格丢失。

---

## 5. 缺口清单（道具相关）

- 道具正式名单与分类（在 221 浏览件之上筛选）
- 运行时数据与拾取
- 使用效果（治疗、食物等）
- 与负重、商店价值挂钩
- 属性面板
