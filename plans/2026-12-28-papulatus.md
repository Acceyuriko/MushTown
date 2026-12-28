# 混沌帕普拉图斯（Chaos Papulatus）调研与实现计划

2026-12-28。仅混沌难度。全程在同一张战斗图。**房间机关独立于本体。** 拆掉第一阶段的时钟机器人后，吊爪、激光和未结束的闹铃仍会影响玩家。回血轮盘会暂停部分机关。

## 一、范围与证据

- 本机 GMS WZ 271。地图根 `Map/Map/Map2/<ID>.img`，怪物根 `Mob/<ID>.img`。A1 对应 `info/attack` 的 action=1 和 `attack1/info`，S1 对应 `info/skill` 的 action=1。号/等级写法如 241/7，对应 `Skill/MobSkill/241.img/level/7`。attackAfter、skillAfter、cooltime 和机关时序单位为毫秒，技能 interval、time 单位为秒。
- [Wiki · Papulatus，版本 552339](https://maplestorywiki.net/index.php?title=Papulatus&oldid=552339) 的 Battle Overview、All Phases、Phase 1、Phase 2 和 Chaos 三张数据表。HP 跨版本单列。WZ 有明确字段时优先用本机值。
- 录像甲 [A Simple Chaos Papulatus Guide](https://www.youtube.com/watch?v=6L6p5Ug67LA)，5 秒间隔看画面。录像乙 [Reboot Kinesis struggle solo](https://www.youtube.com/watch?v=WLvQ9bRP7_k)，10 秒间隔看画面。下表为回看区间。甲为剪辑，开头显示 29 分钟以上，和当前混沌 Wiki 的 20 分钟有版本差异。不可根据画面倒推伤害或冷却。
- 用 MushTown.Exporter 执行 `catdump Etc BossParty.img/22/2 6`、`catdump Etc BossPapulatus.img 7`、`catdump Map Map/Map2/220080300.img 5`、`dump Mob/8500021.img 6`、`dump Skill/MobSkill/241.img 6` 可复查核心数据。

## 二、从大厅到退场

| 进度 | WZ 对应 | 规则与画面 |
|---|---|---|
| 资格 | `Etc/BossParty.img/22/2`，difficulty=3、levelMin=190、reqItem=4031179，QuestDemand 有 3470、544/papulatus 及职业例外。clear/dateType=1、maxCnt=1、mobID=8500022 | Wiki 190+、1–6 人、每周一次。甲 00:15–00:45 等级与前置。 |
| 钟楼大厅 | 220080000。Tombstone 2041024，in00 (-295,-632) 脚本 Populatus00。2208001–003 三个 ludigate。out00、out01 分别 BPReturn_papul1、BPReturn_papul2 | 乙 [00:00–00:20](https://youtu.be/WLvQ9bRP7_k?t=0) 在大钟门前交互，进入战斗图。项目返回门应回进入前地图。 |
| 战场 | 220080300 的 difficulty=chaos、fieldType=171、fieldScript=papulatus、onFirstUserEnter=papulatusStart、onUserEnter=populatusChaosEnter。Bgm07/WhereverYouAre。sp (-931,137)，地面 y=179，平台 y=-11、-8、15、22、26、46、66 | 甲 00:50–01:05、乙 00:20–00:40。Wiki 20 分钟、每人 5 命。WZ 常态用药间隔 5 秒。 |
| 召唤 | 战场 reactor/boss 是 2201004，位置 (281,59)。`Reactor/2201004.img/0/event/0` 的 type=100、物品 4031179、数量 1、lt=(-9,-114)、rb=(71,-39)、state=1 | 甲 [00:50–01:05](https://youtu.be/6L6p5Ug67LA?t=50) 右侧碎片和中央发光球。Wiki 进场给 Piece of Cracked Dimension，扔到缺口。球受伤或 6 秒后开战。用反应堆相对判定区，不是进图即刷机器人。 |
| 复活、离场 | ReviveCurFieldOfNoTransferPoint=(-930,137)、保护 2000 ms。returnMap 与 forcedReturn 为 220080000。Machine Apparatus 2041025 在 (-643,4)。move00–05 是 pt=1 定位点。timeGate00 是轮盘交互门 | Wiki 全员次数耗尽或超时结束。甲 [04:20–04:30](https://youtu.be/6L6p5Ug67LA?t=260)、乙 11:35–11:50，最终掉落就在战场。没有独立奖励房证据。退出 NPC 的具体选项未拍清。 |

## 三、HP、阶段与怪物 ID

| 阶段 | WZ 271 | Wiki · Chaos |
|---|---|---|
| 时间球 8500020 | link=8500000，maxHP=539,925，revive→8500021 | 539,925 |
| 机器人 8500021 | maxHP=2,100,000,000，finalmaxHP 字符串 504,000,000,000，revive→8500022，EXP=0 | 259,686,000,000 |
| 飞行本体 8500022 | maxHP 和 finalmaxHP 与机器人完全相同。EXP=1,234,200，speed=60，explosiveReward=1 | 86,562,000,000 |

两阶段 Lv190，物防率和魔防率都是 250%。Wiki 合计 **346,248,000,000**，比例 3:1。WZ 两处同值 5040 亿无法区分阶段，缺少字段语义来证明两段各有 5040 亿。Wiki 的旧分身治疗说明又按 1260 亿算。建议将 Wiki 表的两段 HP 作为独立版本基准，保留 WZ 原值，不叠加，不把 21 亿视为实际血量。未能证明哪组是 271 的服务器值。

## 四、Wiki、录像、WZ 对照

### 4.1 两阶段共用的场地效果

| Wiki · All Phases | 录像 | WZ 与处理 |
|---|---|---|
| Tongs，吊爪抓住后不能攻击，仍会受伤 | 甲 [01:10–01:30](https://youtu.be/6L6p5Ug67LA?t=70) 右侧平台和吊爪，乙 01:00–01:30 可见不同高度 | `Etc/BossPapulatus.img/ticktockCrane`，241/8 为 Plier device。移动中的钳口也有判定。避开钳口的横向范围，不能只判断落地瞬间。 |
| Crossing Lasers，人体挡光，交叉时钟摆砸下 | 甲 [01:25–01:50](https://youtu.be/6L6p5Ug67LA?t=85) 蓝光被挡、碰撞闪光。乙 02:20–02:40 红蓝线同时出现 | `ticktockLaser` 和 8500015（link=8500006）S1→176/41 Papulatus Laser Explosion。光束本身无伤，先裁至第一个阻挡者，再验是否相交。爆炸 x=999999、count=30，范围 (-2000,-800) 至 (2000,800)，有 hit 和 screen。交叉前挡住其一，爆炸可用无敌。 |
| Alarm，闹铃期间定身可打、扣血、发条雨 | 乙 [02:40–03:10](https://youtu.be/WLvQ9bRP7_k?t=160)、05:00–05:30、10:50–11:35，紫色钟面和橙色发条。甲 04:10–04:20 也有此画面 | 地图 info/alarm 为 120、time=30、setObtacleAtom=8500020。241/6 的 subTime=1000、fixDamR=10、consumeItemCoolTime=6。每秒扣 10% HP，30 秒后恢复 5 秒药冷。P1 S3/4、P2 S5/6 标 onlyOtherSkill。机器人 skill3 的 repeatFrameTime=30000。Wiki 另说明落物命中扣 10% 并晕，转阶段保留剩余时间。落物和定时扣血是两次独立判定。 |

**吊爪实测参数。** 取 `220080300.img/5/obj/*/tags` 对应 `Etc/BossPapulatus.img/ticktockCrane/info/0..5`。以下省略 ticktockCrane 前缀。钳口 lt=(-54,35)、rb=(64,125)、tweezerBase=(0,50)。抓住 2000 ms，释放 700 ms。

| 标签 | 顶点 x,y | moveBoundY | 顶停 / 下降 / 底停 / 上升（ms） |
|---|---|---:|---|
| E0 | 930,-423 | 270 | 3000 / 900 / 800 / 1200 |
| E1 | -743,-423 | 360 | 4000 / 800 / 1000 / 600 |
| E2 | 247,-424 | 215 | 8000 / 800 / 1000 / 600 |
| E3 | -461,-424 | 210 | 10000 / 900 / 800 / 1200 |
| 0 | -272,-424 | 300 | 15000 / 900 / 600 / 1200 |
| 1 | 83,-424 | 360 | 12000 / 900 / 1000 / 1200 |

**四组激光。** 读 `ticktockLaser/objInfo`、`pairInfo`。局部框 (92,-12) 至 (913,6)，绕各自的地图物件旋转。表内每束依次给出标签后缀、坐标、初始角度和每秒角度变化。取 WZ 有符号速度，Wiki 的“左顺右逆”不覆盖每一组。

| 组 | type 0 | type 1 | 时长 |
|---|---|---|---:|
| 0 | E0_0 (-560,146) 60° / +35 | E0_1 (627,141) 270° / -10 | 10 秒 |
| 1 | E2_0 (-603,1) 130° / -20 | E2_1 (361,73) 130° / +30 | 24 秒 |
| 2 | E0_0 (-560,146) 0° / +30 | E0_1 (627,141) 300° / -10 | 24 秒 |
| 3 | 0 (-423,-165) 0° / +100 | 1 (707,63) 300° / -10 | 10 秒 |

`phaseInfo` 的键 21、22、23、25 分别给出 pair 2、-1、-1、-1，cooltime 15000、12000、10000、7000 ms。另有 2、3、5 和 12、13、15。尚不能仅凭编号断定具体血线和 -1 的抽签算法。地图另有 E1_0、E1_1，但上述八个 objInfo 没有引用。不要把全部激光同时激活。另一个 ticktockLaser_ROD 分支不能直接混入混沌房。

### 4.2 第一阶段

| Wiki · Phase 1 | 录像 | WZ、预警与规避 |
|---|---|---|
| Smash，机械臂砸地 | 乙 01:25–01:45 机器人靠近玩家。挥击有伤害字遮挡 | 8500021 A2，attackAfter=900，范围 (-360,-132) 至 (205,7)，knockback=1。移出手臂范围。 |
| Alarm Clocks，蓝钟向上爆炸 | 甲 [01:50–02:20](https://youtu.be/6L6p5Ug67LA?t=110) 先出蓝钟再出现光柱 | A1，起列 -3，7 取 4，单列 (-100,-500) 至 (100,1)，attackAfter=1560、randDelayAttack=2000、fixDamR=70、clearAreaWarningOnBind=1。横移避开列，上平台也可能被打。 |
| Crack in Time，地面致死裂缝 | 甲 [02:20–02:40](https://youtu.be/6L6p5Ug67LA?t=140) 顶部警告、青色裂缝，乙 00:40、04:30 同形状 | S5→201/236 间隔 60 秒，固定在 (-562,156)、(-9,145)、(662,157) 召 3 个 8500014。它链接 8500009，fixedBodyAttackDamageR=100，removeAfter=10，另有 131/29，范围 (-250,-115) 至 (250,10)、time=5。机器人 bindRemoveMob 指向它。看到警告上平台。 |
| Curse，两个倒计时不同步时受控 | 甲 [02:40–03:10](https://youtu.be/6L6p5Ug67LA?t=160) 玩家和 Boss 头顶数字、归零提示。乙 01:10–01:30、04:30–04:50 可见状态 | S1→241/2，HP 40–85%，Seal，玩家 10–20，time=30、interval=60。241/1，HP≤39%，Stun，玩家 15–40，time=60、interval=75。两者 skillAfter=720、x=30。241/3 是前置图标。Wiki 写先晕后封，和本机 info 相反。优先本机标签。 |
| Time Travel，睡眠回血轮盘 | 甲 [03:15–03:45](https://youtu.be/6L6p5Ug67LA?t=195) 和乙 [05:50–07:00](https://youtu.be/WLvQ9bRP7_k?t=350)、08:20–09:20。中央开盘，左侧紫门，格子逐个变灰 | S2→241/7，HP≤20%，castingTime=60、interval=120、script=papulatus_Mission1、x=11、y=57、summonOnce=1，动作 sleep、wakeup。Wiki 睡眠无敌并取消激光和闹铃，优先消 100% 格。乙同战两次开盘，不能把 summonOnce 直接理解为整局只用一次。 |

**双计时。** 241/1、2 固定召 5 只 8500007 和 2 只 8500008，分别链接 4230113、4230115。fixedPos 列出 (-446,-33)、(-556,93)、(662,157)、(-377,160)、(325,-41)、(721,95)、(995,18)。击杀掉 2437606（×2）、2437607（÷2），`Item/Consume/0243.img/02437606,02437607/spec/runOnPickup=1`。调自己的时间接近 Boss。Wiki 规定先归零时按剩余时间差施加控制，不能普通净化，死亡移除。视频只足以确认时间差玩法，未读清两段状态图标。

**回血盘。** `Etc/BossPapulatus.img/heal_Mission/hp` 四档为 0%、1%、10%、100%。chaos 的 hp_min=0、hp_max=3、setCount 为 0→1、1→3、3→3。数值之和为 7，不能直接拿它当六格固定分配。地图的 crack1–6 分别对应 2208005–010，2208005 的 info 明示成功时关闭裂缝。2208011 是门图，实际按上入口为 timeGate00，pt=14、(-185,52)、脚本 papulatusBlock。

1. Low/High Darkstar 8500003、004 在地图 life 有 6、5 个位置，HP 各 1,619,775，selfDestruction 为 action=3、hp=5000。A1 在 900 ms，框 (-65,-100) 至 (65,0)。Wiki 记载轮盘期间靠它们掉时间球，地图静态记录不能证明整场都可掉球。
2. `String/Consume.img/2437659..664` 为 Time Travel Item 1–6。Wiki 给出低星 10、30、50 分钟，高星 2、4、9 小时。拾取后顺时针转动，再到紫门按上封格。物品 spec 指向 consume_对应编号，已核 659 与 664 的 runOnPickup=1。
3. 全封或 60 秒到期后苏醒，按剩余格的**最大值**回血，不求和。Wiki 正文提到分针，甲 03:20 字幕指时针。视频未能确定指针跨格的精确取整规则。

### 4.3 第二阶段

| Wiki · Phase 2 | 录像 | WZ 与处理 |
|---|---|---|
| 机器人爆开，小型本体飞行，发条弹 | 甲 03:45–04:00，乙 [09:40–10:20](https://youtu.be/WLvQ9bRP7_k?t=580) 机器人消失，本体飞行 | 8500022/fly，A1，attackAfter=990，发射点 (-75,-31)、半径 500、bulletSpeed=300、bulletCount=6，fixDamR=30、fixDamRType=1。Wiki 公式为（30% HP − 玩家防御）×0.55，不能当纯 30% 固伤。 |
| Otherworld Papulatus，分身与吸收 | 甲 [03:55–04:10](https://youtu.be/6L6p5Ug67LA?t=235) 标出 Mirror Image，乙 10:00–10:30 多个飞行单位。未清晰记录回血数值 | S1→201/234，延迟 1200、间隔 60，在 (-400,-100)、(-9,-150)、(200,-100)、(400,5) 召 4 个 8500013。HP 13,498,125，link=8500005，A1 990，半径 400、弹速 300、fixDamR=10、类型 1。S2→105/18，onlyFsm=1，延迟 960，hp=95、间隔 60、x=420000000、y=10，范围 (-800,-800) 至 (800,50)。先清分身防止吸收。 |
| Bomb，限时输出与强制传送 | 乙 10:20–10:50 可见本体战和玩家身上的圆形标记，没拍清成功、失败两种结果 | S4→241/11，延迟 630、间隔 60、time=5、fixDamR=80、x=21000000。S3→241/4 Forced Teleport，onlyFsm=1，preSkillIndex=3、preSkillCount=1。Wiki 说明输出不足时炸伤并随机传送。Etc/BossPapulatus.img/systemMsg/0、1 有成败提示。不要独立随机施放 S3。 |

## 五、资源与导出

`Map/Obj/papulatus.img` 有 bossField/clock、structure、tile、acc，ticktockCrane/top 和 ticktockLaser/clock。动态中段、钳口、光束和交叉效果还要查 `Etc/BossPapulatus.img/ticktockCrane/middle,tweezer` 和 `ticktockLaser/type,overlapEffect`。只导地图会漏掉动态部分。保留 241/11 的 loop、num、end、hit，241/4 的 special，241/3 的图标，及 176/41 的 screen。241/5 名为 Reversal of Time (Damage Dispersal)，两只混沌本体没有直接引用，不能凭名字加新招。

`Effect/BasicEff.img/ObtacleAtom` 未找到名为 8500020 的直接子节点。setObtacleAtom 是配置引用，不能直接当发条贴图编号。复用 `ExportCraEffects.cs` 时仍需核对具体落物图与受击框。

## 六、掉落与套装

[Grandis · Chaos](https://db.grandis-story.com/boss/papulatus/chaos) 写明 8500022 掉落，页面 117 行，专属 31 行。以下为关键原始概率。Wiki 的 Chaos: Phase 2 同样列出眼饰和灵魂碎片。

| 物品 | ID | 原始概率 |
|---|---|---:|
| Papulatus Mark | 1022277 | 3% |
| 灵魂碎片 | 2437478 | 80% |
| 周能量结晶 | 4001928 | 100% |
| Hard Cube / Solid Cube | 2710029 / 2710030 | 100% / 50% |

[结晶 Wiki，GMS v273](https://maplestorywiki.net/w/Intense_Power_Crystal) 单人基础 26,450,000，Heroic 五倍 **132,250,000**。按项目规则只有结晶每人一颗，不吃倍率。眼饰在 `Etc/SetItemInfo.img/462/ItemID/4`，与 Black Bean Mark 同槽。3/5 件每档全属性 +10、双攻 +5、HP/MP +5%。7 件全属性 +10、双攻 +10、双防 +80、无视防御 +10%。9 件全属性 +15、双攻 +10、双防 +100、Boss 伤害 +10%。选项见 ItemOption.img/060023、060024 的 level/13。

## 七、系统复用和缺口

房间复用 `MushTown.Server/World/BossFight.cs`，怪物攻击和技能引用查 `ExportMob.cs`，地图、套装查 `ExportMap.cs`、`ExportSet.cs`。轮盘、激光和吊爪按房间组件管理，时间差、炸弹和被抓状态按玩家管理。服务器决定命中、时间和回血，客户端按同一数据画预警和状态。不能把激光只做成地图动画，也不能让本体换阶段时重置所有计时。

## 八、建议验证顺序（未建工单）

1. 验证准入、错误位置投放、正确投放、击球和自动开战、阶段切换、退出与结算。
2. 验证六个吊爪、四组激光，尤其是两人同时挡线、被抓时仍受伤、闹铃跨阶段。
3. 验证蓝钟与裂隙同时出现、双计时相同及错开、死亡清除、轮盘全封与超时只回最高格。
4. 验证飞行弹与分身弹的差异、分身被击杀或吸收、炸弹成功与失败、最后击杀才发奖励。

## 九、冲突与未核实

- Wiki 的 85% 晕、39% 封与 WZ 241/1、2 的文字标签相反，后者还给出 75 秒冷却。以本机字段记录，待同版本图标核验。
- Wiki 说分身每只回 20%（252 亿）、炸弹门槛 12.6 亿。对应 WZ 原值为 105/18 的 x=4.2 亿、241/11 的 x=2100 万。原值与实战值分别相差 60 倍，无法单凭这一点认定存在统一倍率。更不能和新 HP 百分比混用。
- 服务器真实血量、激光各阶段选择、轮盘抽取概率与指针、吊爪对队友同时抓取、闹铃落物资源号、退出交互仍缺充分证据。录像画面未证明这些数值。
