# MushTown Boss 实现路线图与调研索引

- **制定日期**：2026-12-23
- **范围原则**：
  1. **只做 Weekly、Monthly 与 Gollux（特例保留）**，不做纯 Daily Boss（2026-12-20 拍板）。
  2. **明确不做 Hard Hilla**（装备掉落与 Chaos Pink Bean 重叠，过渡价值低，2026-12-23 拍板）。
  3. **排序目标**：优先通过 Boss 掉落与币店补齐新建角色仍为空白的装备槽（脸、眼、腰、耳环、肩、口袋、吊坠 ×2、戒指 ×4），再完成防具/武器与副手升级，最后向中后期高阶 Boss 推进。
  4. **Boss 公共基建**（实例、入场、MobGage 血条、死亡次数、时限、掉落规则）以 Chaos Zakum 为首发样板打通，后续 Boss 复用。

---

## 一、第一阶段排期顺序与设计文档目录

| 顺位 | Boss（目标难度） | 周期 | 核心装备产出 / 补齐空槽 | 调研与设计文档 | 当前状态 |
|---:|---|---|---|---|---|
| 1 | **Chaos Zakum** | Weekly | **脸饰**（Condensed Power Crystal）、**眼饰**（Aquatic Letter Eye）、**腰带**（Enraged Belt）、披风/头盔 | [2026-12-22-zakum.md](file:///C:/Users/zec_i/Documents/git/MushTown/plans/2026-12-22-zakum.md) | 施工中（剩余 12 票） |
| 2 | **Gollux（Hard）** | Daily（特例） | **戒指 ×4、吊坠 ×2**（Lucia 币店）、**耳环、腰带**（Cracked / Solid / Reinforced 套装 + Gollux Coin + 套装效果） | [2026-12-23-gollux.md](file:///C:/Users/zec_i/Documents/git/MushTown/plans/2026-12-23-gollux.md) | 已建票（`T-20261223102905..10`，排在现金道具之后） |
| 3 | **Chaos Root Abyss 四王**（Von Bon / Pierre / Crimson Queen / Vellum） | Weekly | **150 级 CRA 帽 / 上衣 / 下衣 + Fafnir 武器**（替换初始 140 Pensalir，套服拆上衣+下衣多 1 强化槽） | `plans/YYYY-MM-DD-cra.md`（待建） | 未开始 |
| 4 | **Chaos Pink Bean** | Weekly | **口袋**（Pink Bean's Cup）、**耳环**（Dea Sidus）、腰带（Golden Clover）、高阶眼饰（Black Bean Mark） | `plans/YYYY-MM-DD-pink-bean.md`（待建） | 未开始 |
| 5 | **Chaos Papulatus** | Weekly | **高阶眼饰**（Papulatus Mark，145 级） | `plans/YYYY-MM-DD-papulatus.md`（待建） | 未开始 |
| 6 | **Princess No** | Weekly | **戒指**（Kanna's Treasure）、**140 级毕业副手** | `plans/YYYY-MM-DD-princess-no.md`（待建） | 未开始 |
| 7 | **Hard Magnus** | Weekly | **肩饰**（Royal Black Metal Shoulder）、徽章（Crystal Ventus）、150 级 Tyrant 披风/鞋/腰 | `plans/YYYY-MM-DD-magnus.md`（待建） | 未开始 |

> **明确跳过**：Hard Hilla（不做）、Easy/Normal Zakum（不做）、其余纯 Daily Boss（Balrog、Von Leon、Horntail、Arkarium 等）。

---

## 二、初始装备槽补齐进度总览

新建角色默认装备见 [GameData.cs](file:///C:/Users/zec_i/Documents/git/MushTown/MushTown.Shared/Data/GameData.cs#L639-L644)（已满：帽、套服、手、鞋、披风、武器、副手、纹章、勋章、徽章、心脏、3 图腾）。

| 原空槽位 | 补齐来源 Boss | 对应装备 |
|---|---|---|
| 脸饰 (`Af`) | #1 Chaos Zakum | Condensed Power Crystal (`1012478`) |
| 眼饰 (`Ay`) | #1 Chaos Zakum → #4 CPB / #5 CPop | Aquatic Letter Eye (`1022231`) → Black Bean Mark / Papulatus Mark |
| 腰带 (`Be`) | #1 Chaos Zakum → #2 Hard Gollux | Enraged Belt (`1132296`) → Reinforced/Superior Gollux Belt |
| 耳环 (`Ae`) | #2 Hard Gollux / #4 CPB | Reinforced Gollux Earrings (`1032222`) / Dea Sidus Earring |
| 吊坠 ×2 (`Pe`) | #2 Hard Gollux（币店） | Solid / Reinforced / Superior Gollux Pendant (`1122265..267`) |
| 戒指 ×4 (`Ri`) | #2 Hard Gollux（币店） + #6 PNo | Cracked/Solid/Reinforced/Superior Gollux Ring (`1113072..075`) + Kanna's Treasure |
| 口袋 (`Po`) | #4 Chaos Pink Bean | Pink Bean's Cup |
| 肩饰 (`Sh`) | #7 Hard Magnus | Royal Black Metal Shoulder |
| 防具/武器升级 | #3 Chaos Root Abyss 四王 | CRA 帽/上衣/下衣 + Fafnir 武器 |
| 副手升级 | #6 Princess No | Princess No 140 级副手 |

---

## 三、后续梯队参考（待第一阶段完成后排期）

全量 39 个 Boss 家族的 WZ 扫描原始资料见 [boss-roadmap.md](file:///C:/Users/zec_i/Documents/git/MushTown/.dsh/research/boss-roadmap.md)。第一阶段 7 组 Boss 完成后，可按周本/月本顺延推进：
- **T2 周本**：Cygnus (Normal) → Lotus (Normal/Hard) → Damien (Normal/Hard) → Akechi Mitsuhide
- **T3 神秘河周本/月本**：Guardian Angel Slime → Lucid → Will → Gloom → Verus Hilla → Darknell → Black Mage (Monthly) → Chosen Seren
- **T4 格兰蒂斯周本**：Kalos → First Adversary → Kaling → Malefic Star → Limbo → Baldrix → Jupiter
