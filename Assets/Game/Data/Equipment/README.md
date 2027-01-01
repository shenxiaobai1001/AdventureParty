# 装备数据文件夹

运行时权威：

- 套装：`Assets/Game/Resources_moved/Config/EquipmentSets.csv`（120）
- 物品：`Assets/Game/Resources_moved/Config/EquipmentItems.csv`（约 653）
- SO：`Assets/Game/Data/Equipment/Items/set_{套装}_{槽}.asset`
- 世界件：`Assets/Game/Prefabs/Equipment/World/`

槽位：Head / Body（含肩） / Forearm / Hips / Leg / Back。  
`Shoulder` 为遗留；`Items/` 里可能仍有 `set_*_Shoulder.asset`。

生成：`Game/Character/Generate Synty Equipment Catalog + Sets`，然后 `Game/Equipment/Generate All`。

完整说明：`Assets/Game/Docs/EquipmentPipeline.md`。
