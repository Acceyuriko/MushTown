# 神秘河怪物调研与接入建议

2026-12-28，GMS WZ 271。配套 [逐怪清单](arcane-river-mobs.csv)。这份调查以升级和收集道具为目标。保留剧情、活动与 Boss 证据，不从同名或编号相邻推断开放条件。只做资料核查，未运行客户端。

## 一、开放范围和核对方法

**练级主体为 240 张图、135 个常规怪 ID、7,517 条原始刷点。** 按用途分为 231 张一般练级图和 9 张隐藏练级图。按种类分为 168 张单怪、71 张双怪、1 张三怪。另有 24 种防挂机飞怪、24 个配套控制体、3 只野外 Boss、1 种由普通怪死亡生成的怪、1 种由 Arma 召唤的怪和 2 种石人分裂体。后几组没有自己的普通刷点。不要把这些数字相加当在场数。

1. 用 Exporter 的 WzRoot 读取 Map 分类，在 `Map/Map4/<id>.img` 查 info、life、foothold。用 LoadBase 开 packs 读取 `Mob/<id>.img` 和 `Skill/MobSkill`。用 String 分类 `Mob.img/<id>/name` 取名。地图名和用途与 [地图清单](arcane-river-maps.csv) 互查。
2. 扫描 450 开头的 499 张图。以 `life/*/type=m` 取静态怪。只按 EXP 正值筛选会拿到 246 张。再查世界地图、`individualHuntField`、AFKmob、Wiki 及入口。三项 WZ 证据都指向同一批 240 张。它们均有 individualHuntField=1、明确的飞怪配对和世界地图记录。不能把任何一项单独当作所有版本的准入条件。
3. 用 `Etc/MobLocation.img/<mobId>/<序号>` 反查。450 范围 155 个静态 ID 的地图集合与 life 全部相符，另有三个只列位置的野外 Boss。这个索引只列地图，不能补坐标、上限或刷新周期。防挂机与死亡生成还要查 `info/AFKmob`、`info/revive`、攻击召唤和入场脚本。
4. [Wiki 总览](https://maplestorywiki.net/w/Arcane_River) 与下表地区页定位怪物页。通过 MediaWiki API 取条目原文，按 Mob 模板注释 ID 定位具体版本，对 level、HP、EXP、pdr、mdr 五项逐项核对。135 个常规 ID 中，132 个 ID 和五项都对上。其余三个的名称和五项相符，但页面注释 ID 不符。24 个飞怪均按 ID 对上五项。版本号和页面名见 CSV，可用 `https://maplestorywiki.net/index.php?oldid=<wiki_rev>` 复查。
5. 统计均按实际 ID。地面灯笼、飞行灯笼、无敌等待体同名。强化怪可能借普通怪的图。不得按名称或美术 ID 去重。WZ 数值和 Wiki 描述分开保留。

## 二、各区练级数据

地图数仅计上述 240 张。ARC 取各图 `info/barrierArc`。等级是怪物等级。HP、EXP 均为单只原始值，不含服务器倍率、角色等级差和其他加成。每行范围为该区最小至最大值。

|地区|图号前缀|图|怪 ID|刷点|等级|ARC|HP|EXP|
|---|---|---:|---:|---:|---|---|---|---|
|[消逝的旅途](https://maplestorywiki.net/w/Vanishing_Journey)|450001|25|12|600|200–209|30–80|44,640,000–100,894,560|98,708–207,204|
|[逆转城](https://maplestorywiki.net/w/Reverse_City)|450014|21|14|593|205–213|40–100|51,973,800–129,519,600|112,662–265,808|
|[啾啾岛](https://maplestorywiki.net/w/Chu_Chu_Island)|450002|20|16|592|210–219|100–160|119,599,200–150,754,800|248,003–303,394|
|[嚼嚼岛](https://maplestorywiki.net/w/Yum_Yum_Island)|450015|21|12|567|215–220|130–190|136,530,000–187,966,240|278,138–309,470|
|[拉契尔恩](https://maplestorywiki.net/w/Lachelein)|450003|18|13|607|220–228|190–240|187,966,240–226,241,600|309,470–363,430|
|[阿尔卡娜](https://maplestorywiki.net/w/Arcana)|450005|26|11|787|230–240|280–360|258,998,400–318,873,600|393,361–470,824|
|[莫拉斯](https://maplestorywiki.net/w/Morass)|450006|17|13|610|236–245|400–520|294,096,000–439,566,000|439,402–518,511|
|[埃斯佩拉](https://maplestorywiki.net/w/Esfera)|450007|15|10|520|240–249|560–640|318,873,600–473,680,000|470,824–553,217|
|[塞拉斯](https://maplestorywiki.net/w/Sellas)|450016|21|7|682|245–251|600–670|439,566,000–540,540,000|518,511–594,040|
|[月桥](https://maplestorywiki.net/w/Moonbridge)|450009|18|6|649|250–254|670–730|530,750,000–570,438,000|584,807–622,041|
|[苦痛迷宫](https://maplestorywiki.net/w/Labyrinth_of_Suffering)|450011|19|13|672|255–259|760–820|581,026,600–622,956,400|631,458–670,940|
|[黎曼](https://maplestorywiki.net/w/Limina)|450012|19|8|638|260–264|850–1000|633,547,200–1,355,525,600|680,638–865,496|

**三处 Wiki 编号问题。** [Hyades](https://maplestorywiki.net/w/Hyades) 的 Sellas 注释为 862103，实际 8642103。图 450016110、120、130 共 99 点。[Aranea](https://maplestorywiki.net/w/Aranea) 的 Esfera 注释为 8644504，实际 8644505。8644504 是 Aranya。450007120 两种同时出现，分别 16 和 14 点。[Burst Glare](https://maplestorywiki.net/w/Burst_Glare) 注释为 8644618，实际 8644619。8644618 是 Crushing Glare。相邻版本数值相同，应用 String、life 与 MobLocation 确认身份。

## 三、刷点、复活和限量

- 全部 499 张图都有 life 根节点，其中一部分为空或只有 NPC。450 范围共 7,829 条 m，按用途分为常规 7,517、旧隐藏 164、六张特殊场景 120、准备室木桩 28。常规逐点都有 fh 和 cy，mobTime=0、hide=0、limitedname 为空。同图同 x、cy 未查到重复。mobTime=0 只说明没有每点特定时长。没有证据支持即时无限刷怪。
- [Weathered Land of Happiness](https://maplestorywiki.net/w/Weathered_Land_of_Happiness) 450001010 共 22 个 Happy Erda 点。life/0 为 x=764、y=−448、cy=−413、fh=50、rx0=699、rx1=1495。落脚用 x、cy 配合 foothold，不能直接用 y。Wiki 还列飞行 Lantern Erda，走另一套生成规则。450011540 的三个地面 ID 为 8644706/7/8，分别 13/12/12 个点。
- `info/mobRate` 是浮点字段。450005430 有 24 个点，mobRate=1.8499999，另有 MR=1.8、ratemob=1.45。不能凭名字把三个数相乘。未在 450 的图根、info 和普通 life 记录查到确定并发上限或限量组。Etc/AdjustMobPosition 也未命中这些 864 系列 ID。没有取得官方服务器刷怪表。未据第三方服推定原版并发数、波次或野外 Boss 间隔。
- 450009321 没有地图名。虽有 `summon_ARCflyingmob`，却没有静态怪或 AFK 配对。不要从 450009320 复制。450001218 反过来用专用 `enter_450001218`，有 15 个 8641007 点和完整飞怪配对。筛脚本名会漏图。
- 现状为 `ExportMap.LifePoints/SpreadLife` 每个普通点扩成同平台三点，Boss 单点。全部成功时首图会从 22 变成 66，240 图合计会尝试 22,551 个普通位置。过窄平台会让导出返回失败。`MobWorld.EnterMap` 首次激活时遍历全部导出点。重进同一房间不会重建。普通死亡计时 2000 毫秒，Boss 默认 300000 毫秒。这是项目规则。
- 建议保留原始点和当前扩点结果两份计数。沿用项目密度时逐图核对三点能否落地。记录无法展开的原始索引，禁止静默丢怪。按地图实例、原始点与扩点序号去重。限量怪需单独跟踪存活、已排复活、生成来源。原版限量不明时单列待核，不给分裂体、召唤物或脚本对象套普通扩点和独立复活。individualHuntField=1 提示原版有个人狩猎规则，现有共享房间如何分配同一击杀的 EXP 和掉落需单独验收。

## 四、普通怪的行动、碰撞与攻击

常规 135 个 ID 全有 firstAttack=1、bodyAttack=1，PDRate=MDRate=10。speed 在 −30 到 20 之间。按现有 `100+speed` 规则是 70–120 像素/秒。追击距离 300 是项目给 Happy Erda 的值。WZ 的 firstAttack 未给普通怪统一距离。不可把形似飞行的动画当成飞行 AI。按 link 找真实动作后，135 个都有 stand、move、hit1、die1、attack1 和站立首帧 lt/rb。22 个有 regen，6 个有 dieF。均未发现普通主动技能槽 `info/skill/*/skill`。

|首个攻击槽|ID 数|WZ 示例与建议|
|---|---:|---|
|type=0|112|[Happy Erda](https://maplestorywiki.net/w/Happy_Erda) 8641000 站立框 (−39,−107)..(48,0)。attack1 有独立范围，attackAfter=840。动作开始后再按朝向判定。不要用站立框代替主动攻击框|
|type=2|11|例 8641002。attack1/info 有 ball、hit 和 range。7 个给 bulletSpeed=300。8644403、8644404、8644412、8644709 没给该字段，弹速待查。magic、range/sp、range/r 逐条读|
|type=7|12|逆转城 8641053–8641057、8641066–70，嚼嚼岛 8642055、8642065。8641053 发射点 (−23,−44)，局部框 (−225,−26)..(20,19)，rotateMinAngle=15、rotateMaxAngle=30、rotateMinDistance=50。attackAfter 和 effectAfter 都是 720。实际角度算法待核|

**第二个攻击槽。** 8642012–15 和 8644007 另有 type=2。以 8642013 为例，近攻和远攻都是 960 毫秒。远攻 sp=(−1,−31)、r=1000、bulletSpeed=400。8644007 远攻 sp=(−108,−52)、r=300、bulletSpeed=300、magic=1。8643007 另有 type=0，槽 0/1 的 attackRatio 为 95/5，第二招 1200 毫秒、disease=123、level=4。对应 `Skill/MobSkill/123.img/level/4` 的 time=3、prop=100、interval=60。不要把 attackRatio 当抽招概率，其他怪有 100/100 甚至单槽 300。各槽的选择规则待核。

**资源和行为要分开。** 12 个常规 ID 有 link。8641066–71 指向 8641053–58。8642060–65 指向 8642050–55。例 8641066 借用 8641053 的动作和 attack1/info，自己是 210 级、HP 119,599,200、EXP 248,003。原图怪仅 206 级、HP 53,487,000、EXP 115,470。若按图源复制数值会直接改变升级速度。8644404 的 elemAttr=S3 要保留。黎曼 8645011、8645022、8645023、8645070–72 有 specialDieAction=1 和 dieF，死亡动作切换不能多触发一次奖励。

## 五、飞怪、召唤和野外 Boss

### 5.1 防挂机配对

每张练级图的 `info/AFKmob/flyingMob` 和 `invincibleMob` 指定一对。24 对全部双向 revive。飞怪有 fly、firstAttack=1、flySpeed=30、bodyAttack=1、fixedBodyAttackDamageR=10、bodyDisease=134、bodyDiseaseLevel=10，接触需考虑 ignoreDarksightBodyAttack。普通练级怪不应共用这套固定伤害。21 个飞怪的 firstAttackRange 是 (−2500,−2000)..(2500,1500)，塞拉斯三个为 (−2000,−1500)..(2000,1500)。

- [Lantern Erda](https://maplestorywiki.net/w/Lantern_Erda) 的飞怪 8641016 使用 fly 首帧框 (−43,−81)..(41,−3)。`Skill/MobSkill/134.img/level/10` 的 info 明写 AFK Prevention Mob，time=10、interval=2、prop=100、x=1、hp=80、count=5。技能具体限制、无敌交互和时间单位仍需实测。不可凭 hp=80 再附加一次 80% 伤害。
- 8641016 的 revive 指向 8641017。后者 invincible=1、HP 1、EXP 0、removeAfter=300，再指回 8641016。建议每个生成单位维护一组状态，死亡后只安排一次等待。首次生成时间、等待是否为 300 秒、个人或共享、离图是否续计未由客户端字段证明。避免每次进图都新增一对。
- 8641007 死亡另生地面 8641008，9 张图 450001210–218 每图 15 个父点。子体使用 move，type=2、magic=1、attackAfter=1200、r=400、bulletSpeed=300。该链不接无敌等待体。子体独立参与实际击杀结算，不形成自己的周期刷点。

### 5.2 位置索引里的三只野外 Boss

|目标|地图证据|WZ 和 Wiki 对照|
|---|---|---|
|[Arma](https://maplestorywiki.net/w/Arma) 8641011|450001230，ARC 60，另有 35 个 8641012 点|Lv209，HP 504,472,800，EXP 1,036,020，双防 10。两次 type=3 分别延时 960、2560 毫秒。第一招 fixDamR=50，第二招 disease=123:3。skill1 延后 1800 毫秒调用 201:192|
|[Giant Golem](https://maplestorywiki.net/w/Giant_Golem) 8644814|450011430、440、450，ARC 760|Lv256，HP 17,737,830,000，EXP 9,614,567。type=3，650 毫秒，有 areaWarning。Wiki 写双防 10，本机 PDRate=MDRate=30。保留 WZ 30，另标冲突。死亡分裂见下|
|[Blackheart Negative](https://maplestorywiki.net/w/Blackheart_Negative) 8644719|450011520、540，ARC 790。450011600、610、650，ARC 820|Lv259，HP 18,688,692,000，EXP 10,064,093，双防 30。type=0，900 毫秒。没有石人的 revive 链|

- `Skill/MobSkill/201.img/level/192` 的 0–9 都为 8641009，hp=80、limit=100、summonEffect=77。这里是十条召唤记录，不能把 limit 当一次召 100 只或全图限量。8641009 的 EXP 为 0。它与 8641012、8641015、8641029 同名，分别核算来源。
- 8644814 → 两个 [8644815](https://maplestorywiki.net/w/Broken_Golem) → 每个再生五个 [8644816](https://maplestorywiki.net/w/Fragmented_Golem)。HP 依次为 17,737,830,000、8,868,915,000、591,261,000。不能去重 revive。完整一轮有 1+2+10 个实体。三种都有 boss=1、partyBonusMob=1，原始 EXP 依次为 9,614,567、4,807,283、640,971。不能把子体当成独立五分钟 Boss 刷点。
- 位置索引不含首刷时间、坐标、触发条件、同场上限或重生间隔。推荐把这三种交给地图独立生成逻辑。先核触发再开放，避免误按普通 life 三倍刷新。

### 5.3 精英和脚本来源

[Wiki 精英系统](https://maplestorywiki.net/w/Elite_Monsters) 说明精英在持续击杀后出现，参考当前怪物提升属性。第 5、10、15 次会出现 Elite Champion，高等级地区第 20 次可出现 Elite Boss。这里没有固定精英刷点证据。把击杀计数、存活精英和结束条件放在房间或对应个人狩猎实例，保留来源怪。不能把名字带 Strong、Potent、Powerful、Boss 的常规怪都算精英。精英具体倍率、击杀门槛和各地区例外待查。

`Etc/BossParty.img/*/recordInfo/clear/mobID` 提供 14 个通关记录 ID。19 露西德、23 威尔、24 真希拉、25 黑魔法师、26 至暗魔晶、27 亲卫队长。它们的入口和 ID 在 CSV 的 boss_entry。入口不是战斗刷点。8880518、8880548 名为 Genesis Crux，不能当第一阶段本体。剧情、Boss 实体与附属攻击对象只凭 WZ 相邻号段无法还原生成表。CSV 保留候选供脚本反查，不能按怪物总表全量投放。Boss 占位 HP、服务器真实异常效果、分身击杀与奖励容器需要按具体战斗核对。

## 六、剧情、外围与旧隐藏图

|图号|静态记录|处理|
|---|---|---|
|450001400、450001500|前图 8641022–25 共 14 点，后图 8641029 共 16 点。均 EXP=0|Nina 调查场景，脚本 arcane1MO_1、arcane1MO_2_2。保留独立任务逻辑|
|450012310、320、400、410|8645040 共 51 点，8645051 有 22 点，8645053 有 15 点。400 另有 8645057、58 各 1 点。全是 EXP=0|8645040 是剧情 Ascendion。其余四个有 allyMob=1。Belle 和 Brighton 的 mobTime=−1。不要给友军套敌对 AI|
|450020000–900、450021000–300 的 14 张准备室|每张 2 个 9834610，mobTime=−1，1UserDamageFake=1、revive 指回自己|木桩不产生有效敌人击杀。不能仅靠 boss=1 或 bodyAttack=1 判敌|
|450002300–302、450003360/460/560|8642017–22 和 8643014–16，共 164 点|[啾啾岛](https://maplestorywiki.net/w/Chu_Chu_Island#Trivia) 与 [拉契尔恩](https://maplestorywiki.net/w/Lachelein#Trivia) 均记载 Beyond / Override 移除这些旧图。只保留索引。消逝的旅途 450001260–262 改为 ARC 80，仍属练级图|

**旧图异常不能套通用参数。** 450003560 有 27 个 8643016。该怪 `Mob/8643016.img/info` 实测 level=229、maxHP=506876800、exp=402466、PDRate=930、MDRate=103837，acc 也为 930。[Wiki Red-eyed Gargoyle](https://maplestorywiki.net/index.php?oldid=551598) 的 8643011 普通和 8643017 飞怪均为双防 10，未列 8643016。不能用同名数值覆盖。现有导出直接除 100，Def 会是 9.3，超过 `ServerAssets.Mob` 允许的 5，会报 bad stats。开启额外字段时 MDef 也会到 1038.37。旧图单独归档，不改全局读表限制。

**外围交叉核验。** 将地图表逐行按 map_id 和 mob_id_counts 反向合并。地图表中标为“边界或同名排除”的不进入神秘河刷怪表。其余包括 940 剧情与迷宫、954 怪物公园、921 和 993 副本及活动候选。外围有相同刷怪组合或美术也不能当常规练级图。角色所在图、任务状态、生成来源和阵营共同决定当前实例是否属于神秘河战斗。仅有世界图标记的 450002022 没有本机地图 img，不凭空填刷点。

## 七、升级、神秘球和节点石

**本次目标。** 神秘河所有实际敌怪都有 Nodestone 掉落机会。不能按等级、EXP 是否为正、是否精英、飞行、召唤或 Boss 直接排除。黎曼八种常规怪全部 260–264 级，均应覆盖。7–9 岛同时有自选券，复用现有碎片兑换装备窗口，自由选择 1–6 岛球。节点石与球或券分别结算。球和券按来源地区取其一。机会不等于必掉，概率方案见 [神秘河总调研](2026-12-28-arcane-river.md)。

- 1–6 岛球对应 1712001–1712006。本方案按 [Erda Rat](https://maplestorywiki.net/index.php?oldid=547416)、[Monkeyrog](https://maplestorywiki.net/index.php?oldid=549479)、[Veritate](https://maplestorywiki.net/index.php?oldid=551674) 物品清单，将逆转城归 1 岛、嚼嚼岛归 2 岛、塞拉斯归 6 岛。支线归属取自 Wiki。后三岛按项目要求统一改发券。[Ancestion](https://maplestorywiki.net/index.php?oldid=551718) 的资料页也列节点石和自选券。
- 135 个常规 ID 在 12 区之间无交叉。全游戏 life 反查发现 8642000、8642001、8642005 还在河外 180000108（Ellinia）出现。不能只靠 mobId 发神秘河道具。也不能用 `map/1000` 唯一识别所有实例。特殊图按本场战斗的归属地区记录，分裂与召唤继承来源，换图或延迟结算不能拿玩家当前地图重算。
- 有效击杀与删除实体分开。脚本撤走、替身切阶段、无敌控制体计时结束、木桩重置、友军死亡都不等于击杀敌怪。实际击杀的周常、剧情、精英、Boss 和生成子体保留资格。核对具体战斗的独立结算点。若通过奖励箱代发，则本体与箱子合计只结算一次。未确定身份的对象在 CSV 写“若为神秘河敌人则是”，不作排除清单。
- **当前项目** `drops/8641000.json` 内 2439869 的 Chance 为 0.00054631。135 种常规怪仅这一种有独立掉落表。`ServerAssets.LoadDropTable` 缺文件就会失败。把通用节点石接入后，防止 Happy Erda 同时走旧条目和新规则。`drops/symbols/arcane.json` 当前只列 450001、002、003、005、006、007。`SymbolDrops.Roll` 只看地图前缀，不含三支线和券。
- `MobWorld` 已把 dropFactor 交给掉落表和球。保留 `DropTable.Copies` 整数部分必出、余数再摇一次的逻辑。经验倍率只影响经验。刷点扩三倍和掉率各自单独验证，避免重复扩大。

## 八、实现顺序和验收

1. **导出覆盖。** 对照 `MushTown.Exporter/Export/ExportMob.cs` 的 Mobs 表和 `ExportMap.cs` 的 life 校验。现有 135 种里只登记 8641000。未知 m 会阻断整张地图导出。先按地图用途区分普通、剧情和控制实体，再建立实际引用闭包。普通怪、飞怪、父子链和相关掉落表一起检查。地图只取 `type=m` 还不够。当前 m 分支没有独立处理 hide、mobTime 和限量名，特殊图要先分类。
2. **美术与数值。** 常规导出在 `Export.cs` 没开 includeMeta。仅打开开关仍有缺口。`FillMobMeta` 取本体攻击槽后在本体 img 找 attackN，借图怪要用实际图源补动作参数。8644410、8644412、8644617 的 attack1 下有非数字子节点 hit。当前帧循环会报 non-frame child。把命中特效与数字帧分开。核 135 种动作、碰撞框、朝向、link 和各 attackAfter。将 8643016 送入归档校验，不能阻塞正常地图。
3. **移动与接触。** `MushTown.Shared/Sim/Mob.cs` 已能按平台游走、接近玩家、处理飞行和触碰。地面追击垂直阈值为 150，飞怪走直线。`MobData.Flies` 按 fly 动作识别。`ServerAssets.Mob` 传入 TouchBox、BodyAttack、Flies 等，但没有把防挂机状态和固定比例接触伤害都传入常规路径。保留 `ExportMap` 的 BarrierArc，与 `DamageChain.MapMultiplier`、`MobTouch.ArcaneForce` 联查。固定伤害是否套 ARC 要按技能实测。
4. **攻击和复活。** 在怪物对象上处理动作与攻击计时，在房间内管理生成和死亡。先测 8641000 近攻和 8642013 双槽，再测 8641066 旋转、8643007 状态、8644412 弹道。服务器决定命中。同步攻击开始、朝向和结果。用 8641007 → 8641008 检验普通复活与子体独立，用 8641016 ↔ 8641017 检验等待体不递归爆发。绑定、死亡、离图后不得残留未发射攻击。
5. **密度与联机。** 逐图统计原点、成功扩点、活体和待复活数。首图校验 22 个原点。450011540 验证三怪比例。两人同房先后进出、同一帧击杀、重进及新房间各测一轮。现有共享实例不能因第二人进入重复建怪。狭窄平台、斜坡、断层和地图边缘检查落点。迷宫石人验证一只大体最多生成两只中体和十只碎片，不单独反复复活。
6. **升级与收集。** 以 450001010 的 8641000、450012450 的 8645072 验证基础 EXP 98,708 和 865,496。用固定随机源分别覆盖不掉、必掉、多件和余数。对照 259 与 260 级、零经验敌人、普通与召唤同名怪、180000108 河外复用和无敌体。六区及三支线核球 ID。后三岛逐一测试券和节点石可同次出现。兑换六球、取消、背包满、重复请求、重登后数量一致。未进行实机测试。

## 九、清单读法与未核实项

[arcane-river-mobs.csv](arcane-river-mobs.csv) 共 809 个 ID，每个 ID 一行。404 行有地图关联。与地图清单核对了 599 张有静态怪的图、1,374 对地图和怪物 ID、349 个静态 ID、17,949 个点。核对范围不含地图表明确排除的同名和边界场景。按地图逐怪比对，数量差异为零。列按以下方式解释。

|列|读法|
|---|---|
|mob_id、name、role、region、region_source|本机名称、用途和归属。关联图按地图表中文地区。无具体关联的候选按数据段给检索方向，不表明实际启用|
|map_ids、map_arc、life_n、life_counts|关联图集合与各图 ARC。包含 AFK、MobLocation 与父体来源时，关联图可能没有自己的点。静态数量只看 life_counts 的 图号=点数。地图间用分号分隔|
|life_points、mobTime、hidden_n、limitedname|450 主范围保留原点。每张图按 图号=序号,x,cy,fh,rx0,rx1,f 记录，同图多点用竖线。外围只记点数，逐点回查 WZ。mobTime 为原始取值集合|
|mob_location、other_life_maps、parent、boss_entry|位置索引、调查边界外复用、生成父 ID、BossParty 入口。召唤和死亡生成按父体地图反查。野外 Boss 不虚构坐标|
|level 到 link、art_id、idle、idle_box、actions|info 原始属性，缺值留空。客户端占位 HP 不代表 Boss 真实血量。art_id 为动作图源。idle_box 为默认动作第 0 帧 lt..rb，未解析到该框时留空|
|attacks、fx、skills、revive、special、export_review|攻击槽>动作和参数。fx 记录 attackN/info 的子节点名。技能写 槽>技能:等级@动作+延时，问号为未给值。revive 保留重复 ID。special 为关键字段。export_review 标出帧循环需复查的额外节点|
|drop_table、nodestone_target、symbol_target|当前是否有独立掉落文件、目标资格、目标地区奖励。只在神秘河实际敌怪的有效死亡生效。归档行没有当前入口|
|wiki、wiki_rev、wiki_check|Wiki 页和修订号。五项相同比对等级、HP、EXP、物防率、魔防率。有条目待核可能含可变数据、缺项或冲突。未逐一查全部 Boss 战脚本|

核心数据来自 450 区静态刷点、AFK 配对、位置索引和可追踪父子。外围另含地图表保留的特殊图。为便于查脚本，再收录 8641000–8645072、8880140–199、8880300–599、8950113–121 与 8950123–127 中的相关 WZ 资源候选。候选号段不能证明当前仍能遇到这些怪。没有把整份清单计成开放种类。未核实项包括原服刷怪总量与周期、个人狩猎实例、部分攻击和飞怪时序、特殊场景的真实阵营与独立奖励点、精英生成条件和掉率。未导出正式资源或修改产品代码。
