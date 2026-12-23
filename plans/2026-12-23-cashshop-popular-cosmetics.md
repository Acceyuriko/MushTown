# 现金商店热门外观扩充计划（透明装、套装、脸发、伤害皮肤）

- **制定日期**：2026-12-23
- **数据来源**：全部 Item ID、Cosmetic ID、DamageSkin ID 与套装构成均在客户端 **WZ 271**（`E:\game\maplestory\appdata\Data`）实测核对，避免猜测或无效 ID。
- **目标**：在现有现金商店（[2026-12-03-cashshop.md](file:///C:/Users/zec_i/Documents/git/MushTown/plans/2026-12-03-cashshop.md)）基础上，按用户 2026-12-23 拍板口径（**1 美元 / 1,000 NX = 10M Meso；男女款全上架；备选全部纳入，尽量做多**），新增：
  1. **全套透明现金装备**（10 件，覆盖全部可见纸娃娃槽位）
  2. **11 套热门现金装备**（10 套 Master Label 经典大师套 + 1 套女仆执事套，含男女全款，约 75 件单品）
  3. **14 套热门发型 + 12 套热门脸型**（与现有 11+11 不重复）
  4. **11 套热门伤害皮肤**（8 套 Unit 单位皮肤 + 3 套经典高人气皮肤，与现有 4 套不重复）

---

## 零、已拍板定价与上架规则（用户 2026-12-23 定）

- **汇率基准**：**$1 USD（1,000 NX）= 10,000,000 Meso（10M）**，参考 GMS 官方 NX 标价换算：

| 类别 | GMS NX 参考 | 定版 Meso 价格 |
|---|---|---:|
| 通用透明武器 (`1702585`) | ~10,000 NX ($10) | **100,000,000** (100M) |
| 透明帽 / 透明披风 / 透明盾 | ~4,000 NX ($4) | **40,000,000** (40M) |
| 透明手套 / 鞋 / 脸饰 / 眼饰 / 耳环 / 下装 | ~3,500 NX ($3.5) | **35,000,000** (35M) |
| 热门套装 — 武器 / 披风 | ~5,000 NX ($5) | **50,000,000** (50M) |
| 热门套装 — 套服 (`MaPn`) | ~4,500 NX ($4.5) | **45,000,000** (45M) |
| 热门套装 — 帽子 (`Cp`) | ~3,500 NX ($3.5) | **35,000,000** (35M) |
| 热门套装 — 鞋子 / 手套 (`So`/`Gv`) | ~3,000 NX ($3) | **30,000,000** (30M) |
| 热门发型 / 脸型（Royal Coupon） | 3,300 NX ($3.3) | **33,000,000** (33M) |
| Unit 单位伤害皮肤 | ~5,000 NX ($5) | **50,000,000** (50M) |
| 普通 / 经典伤害皮肤（透明 / 键盘侠 / 梦都） | ~3,500 NX ($3.5) | **35,000,000** (35M) |

- **男女款**：全部上架（本项目无性别限制，均可自由穿戴）。
- **备选清单**：全部纳入正式上架范围，尽量做多。

---

## 一、全套透明现金装备（10 件，WZ 271 实测）

透明装是 GMS 玩家最刚需的现金外观，用来隐藏属性装（如头盔、披风、手套、脸/眼饰、武器）同时保留装备属性。

| 槽位（`EquipSlots`） | Item ID | WZ 名称 | 现金商店建议子页签 | 备注 |
|---|---:|---|---|---|
| `Cp` 帽 | `1002186` | Transparent Hat | Fashion / Hats | 隐藏头盔（必装，露出 Royal 发型） |
| `Af` 脸饰 | `1012057` | Transparent Face Accessory | Fashion / Accessories | 隐藏 Zakum Condensed Power Crystal |
| `Ay` 眼饰 | `1022048` | Transparent Eye Accessory | Fashion / Accessories | 隐藏 Aquatic Letter Eye / Papulatus Mark |
| `Ae` 耳环 | `1032024` | Transparent Earrings | Fashion / Accessories | 隐藏 Gollux / Dea Sidus 耳环 |
| `Gv` 手套 | `1082102` | Transparent Gloves | Fashion / Gloves | 隐藏手套 |
| `So` 鞋子 | `1072153` | Transparent Shoes | Fashion / Shoes | 隐藏鞋子 |
| `Sr` 披风 | `1102039` | Transparent Cape | Fashion / Capes | 隐藏披风 |
| `Si` 副手盾 | `1092067` | Transparent Shield | Fashion / Weapons | 隐藏法师盾牌（火毒法师刚需） |
| `Wp` 武器 | `1702585` | Universal Transparent Weapon | Fashion / Weapons | 通用透明武器皮肤，适配全武器类型 |
| `Pn` 下装（可选） | `1060115` | Transparent Bottom | Fashion / Outfits | 透明裤子（保留备选） |

- **技术核对要点**：穿戴透明现金装时，纸娃娃渲染应以 Cash 槽优先，跳过该槽位底层属性装的绘制（确保真正隐身，不把底层装备画出来）。

---

## 二、11 套热门现金装备（WZ `Etc/SetItemInfo.img` 实测，男女款全上架）

挑选 GMS / KMS 玩家呼声最高的 **10 套 Master Label（大师标签）经典套装** + **1 套经典 Maid & Butler**（含原备选 Master Destiny，合计 11 套、约 75 件单品）。同槽位男女双 ID 全部上架。

| # | 套装名（Set ID） | 风格 | 帽 (`Cp`, 35M) | 套服 (`MaPn`, 45M) | 鞋 (`So`, 30M) | 披风 (`Sr`, 50M) / 手套 (`Gv`, 30M) | 武器 (`Wp`, 50M) |
|---:|---|---|---|---|---|---|---|
| 1 | **Master Fairy Set** (`311`, M1) | 经典精灵 | `1003955` | `1050299` / `1051366` | `1072860` | 手套 `1082555` | `1702456` |
| 2 | **Maid & Butler Set** (`319`) | 女仆 / 执事 | `1003971` / `1003972` | `1050302` / `1051369` | `1072868` | 披风 `1102621` | `1702464` |
| 3 | **Timemaster Set** (`572`, M6) | 复古时钟（超人气） | `1004591` / `1004592` | `1050385` / `1051455` | `1070071` / `1071088` | 披风 `1102858` | `1702624` |
| 4 | **Master Flora Set** (`602`, M7) | 森系花神 | `1004777` | `1050427` / `1051495` | `1070080` / `1071097` | 披风 `1102932` | `1702689` |
| 5 | **Master Crimson Set** (`680`, M8) | 绯红哥特 | `1005037` / `1005038` | `1050472` / `1051539` | `1070091` / `1071108` | 披风 `1103053` | `1702786` |
| 6 | **Master Stellar Set** (`723`, M9) | 星辰银河 | `1005209` / `1005210` | `1050497` / `1051565` | `1070100` / `1071117` | 披风 `1103126` / `1103127` | `1702856` |
| 7 | **Master Shadow Set** (`758`, M10) | 暗影黑系（超人气） | `1005356` | `1050520` / `1051589` | `1070111` / `1071127` | 披风 `1103187` | `1702919` |
| 8 | **Master Star Messenger Set** (`784`, M11) | 星使白金 | `1005495` | `1050542` / `1051613` | `1073425` | 披风 `1103241` | `1702976` |
| 9 | **Master Maze Set** (`815`, M12) | 迷宫古典 | `1005619` | `1050566` / `1051638` | `1073484` | 披风 `1103301` | `1703043` |
| 10 | **Master Destiny Set** (`845`, M13) | 命运圣洁 | `1005835` | `1050594` / `1051668` | `1070120` / `1071136` | 披风 `1103357` | `1703115` |
| 11 | **Master Nightmare Set** (`898`, M14) | 暗黑梦魇 | `1006027` / `1006011` | `1050640` / `1051713` | `1070144` / `1071160` | 披风 `1103459` | `1703217` |

---

## 三、14 套热门新发型 & 12 套热门新脸型（WZ 271 实测，统一定价 33M）

全部选自 `Item/Cash/0515.img` 已有合法券节点（`spec/cosmetic` 已逐条核实），且**与当前 [cashshop.json](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Exporter/Export/lists/cashshop.json) 已有的 11 发型 / 11 脸型完全不重复**（备选已全部转正上架）。

### 3.1 新增 14 套发型（`Beauty / Hair`，33M / 套）
| # | 券 ItemId | Cosmetic ID | WZ 发型名 |
|---:|---:|---:|---|
| 1 | `5157001` | `35660` | Ruya Hair |
| 2 | `5157002` | `37520` | Black Purty Parted Hair |
| 3 | `5157006` | `38460` | Black Twinny Hair |
| 4 | `5157014` | `45000` | Ciel Hair |
| 5 | `5157016` | `47270` | Elodie Hair |
| 6 | `5157024` | `48730` | Glimmering Ripple Hair |
| 7 | `5157030` | `60200` | Ramun Hair |
| 8 | `5157032` | `61190` | Rariel Hair |
| 9 | `5157036` | `60590` | Aren Hair |
| 10 | `5157040` | `60900` | Celone Hair |
| 11 | `5157044` | `63340` | Little Star Hair |
| 12 | `5157048` | `65160` | Neptune Hair |
| 13 | `5157050` | `65380` | Angelo Hair |
| 14 | `5157052` | `67420` | Angela Hair |

### 3.2 新增 12 套脸型（`Beauty / Face`，33M / 套）
| # | 券 ItemId | Cosmetic ID | WZ 脸型名 |
|---:|---:|---:|---|
| 1 | `5158000` | `20040` | Piercing Gaze (M) |
| 2 | `5158002` | `21038` | Piercing Gaze (F) |
| 3 | `5158003` | `21052` | Starling Face |
| 4 | `5158004` | `20050` | Confused Look (M) |
| 5 | `5158006` | `21048` | Confused Look (F) |
| 6 | `5158007` | `24013` | Crescent Eye Face |
| 7 | `5158009` | `24086` | Heartless Face |
| 8 | `5158011` | `24083` | Vacant Face |
| 9 | `5158020` | `50037` | Sullen Face (M) |
| 10 | `5158022` | `53094` | What Face |
| 11 | `5158025` | `23087` | Phantom Face |
| 12 | `5158030` | `51051` | Sullen Face (F) |

---

## 四、11 套热门伤害皮肤（WZ 271 实测，Unit 50M / 经典 35M）

与当前 [damageskins.json](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Exporter/Export/lists/damageskins.json) 已有 4 套（`1332 / 1354 / 1426 / 1606`）不重复。全部 11 套（含原备选 Lachelein）一并上架。

| # | Skin ID (`Etc/DamageSkin.img`) | 券 ItemId (`Item/Consume`) | WZ 名称 | 价格 | 特点 |
|---:|---:|---:|---|---:|---|
| 1 | `208` | `2438871` | **Basic Damage Skin (Unit)** | 50M | 最经典原版字体单位化，长期人气第一 |
| 2 | `115` | `2435516` | **Invisible Damage Skin** | 35M | 纯透明，高难 Boss 躲技能必备 |
| 3 | `11` | `2438170` | **Keyboard Warrior Damage Skin** | 35M | 键盘按键风，历史经典人气王 |
| 4 | `286` | `2632815` | **Aurora Damage Skin (Unit)** | 50M | 极光渐变单位版 |
| 5 | `307` | `2634267` | **Starlight Damage Skin (Unit)** | 50M | 星光璀璨单位版 |
| 6 | `276` | `2631892` | **Crystal Gold Damage Skin (Unit)** | 50M | 水晶金高贵风单位版 |
| 7 | `280` | `2632348` | **Cotton Candy Damage Skin (Unit)** | 50M | 粉蓝棉花糖单位版 |
| 8 | `294` | `2633305` | **Blooming Forest Damage Skin (Unit)** | 50M | 森系花朵单位版 |
| 9 | `301` | `2633994` | **Party Quest Damage Skin (Unit)** | 50M | 经典组队任务怀旧风单位版 |
| 10 | `277` | `2632123` | **Awake Damage Skin (Unit)** | 50M | 觉醒水墨风单位版 |
| 11 | `129` | `2438258` | **Lachelein Damage Skin** | 35M | 梦都拉契尔恩经典款 |

- **导出兼容性说明**：[ExportDamageSkin.cs](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Exporter/Export/ExportDamageSkin.cs#L61-L82) 已完整支持 `NoCustom`（Unit 单位皮肤）；唯一需在实操时核对的是 `Invisible Damage Skin (115)` 的 `NoRed0`/`effect3` 是否为 1×1 透明图或省略节点（若缺节点需允许空图不报错）。

---

## 五、技术缺口与施工要点

1. **纸娃娃槽位覆盖范围**：目前 [GameData.cs](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Shared/Data/GameData.cs#L697-L704) 的 `BeginnerImgs` 只包含 `Wp / Ma / MaPn / Pn / So`，而透明装与 11 套热门时装会用到 `Cp`（帽）、`Sr`（披风）、`Gv`（手套）、`Si`（盾）、`Af/Ay/Ae`（脸眼耳饰）。开工时需核实客户端纸娃娃绘制是否已全部支持这些槽位的 Cash 覆盖，缺哪个槽位就顺手补齐。
2. **伤害皮肤价格配置**：[ExportDamageSkin.cs](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Exporter/Export/ExportDamageSkin.cs#L25) 当前硬编码了 `DamageSkinPrice = 5000`，上架新皮肤时改为读 `cashshop.json` 的 `Price`（Unit 50M / 经典 35M）。

---

## 六、拆票建议（按 6–8h 一票）

1. **票 C1（6h）— 11 套热门伤害皮肤 + 14 发型 + 12 脸型上架**：
   - 更新 `damageskins.json`、`hairs.json`、`faces.json`、`cashshop.json`（按 1 美元 = 10M Meso 定价）；
   - 核对 `Invisible (115)` 等皮肤导出兼容性；重跑导出并在现金商店 + 战斗场景摆拍验收。
2. **票 C2（6–8h）— 全套透明现金装备上架与隐身覆盖规则**：
   - 导出 10 件透明现金装并挂到 `Fashion` 对应子页签（武器 100M / 帽披风盾 40M / 其余 35M）；
   - 补齐透明装对底层属性装的隐藏覆盖逻辑（含帽/披风/手套/鞋/武器/盾/脸眼耳饰），摆拍对照穿前/穿后效果。
3. **票 C3（6–8h）— 热门现金套装上架（上：#1 ~ #5 套，含男女全款）**：
   - 导出 Master Fairy / Maid & Butler / Timemaster / Master Flora / Master Crimson 五套（武器/披风 50M、套服 45M、帽 35M、鞋/手 30M），接入 `Fashion` 子页签并逐套摆拍验收。
4. **票 C4（6–8h）— 热门现金套装上架（下：#6 ~ #11 套，含男女全款）**：
   - 导出 Master Stellar / Master Shadow / Master Star Messenger / Master Maze / Master Destiny / Master Nightmare 六套，逐套摆拍验收。
