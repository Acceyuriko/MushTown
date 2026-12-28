# Princess No（浓姬，普通）综合调研与实现计划

调研日期为 2026-12-28。范围为 GMS 周本。**新版从广场到准备区，再进五楼打浓姬。打完在五楼捡掉落。** 前四层旧关卡和剧情浓姬不进这条路线。浓姬有 5 个本体招式。五个卦印分别控制四名援军和全图樱花。

证据按项目约定使用。本机 GMS WZ 271 查字段和素材，MapleStory Wiki 补规则及复核 HP，实战画面查流程、位置与动作。下文时间是视频播放位置，数值不从视频倒推。

- [A · GMS Heroic CW2，2025-11-15，Thunder Breaker 单人通关](https://www.youtube.com/watch?v=lXFxG4Gr4O4)。从大厅到离场。核对进入、死亡、解除卦印和战利品。
- [B · 新枫之谷，2025-10-19，改版后浓姬技能展示](https://www.youtube.com/watch?v=bxAfyixGD7M)。台服画面较清楚，能看到四将、鳗鱼、全图樱花。仅用来核对共通动作。
- [Wiki 主条目，Battle Overview](https://maplestorywiki.net/w/Princess_No#Battle_Overview) 及 [Normal 数据](https://maplestorywiki.net/w/Princess_No#Normal)。下文英文招式名对应 Battle Overview 同名条目。
- WZ 路径从分类根算。地图简称 `M(id)` 指 `Map/Map/Map8/<id>.img`。怪物简称 `B(id)` 指 `Mob/<id>.img`。Mob 和 Skill 的结构在 Packs 中，用已加载 Packs 的 Exporter `dump` 读取。

**2026-12-28 项目决定**（PNO-1，T-20261228165257）。准备区保留 10 分钟。仅五楼作战，跳过前四层，包括旧金鱼关。五楼青卦召出的金鱼 9450004 保留，攻击按 20%。本体按 Wiki **5,000 亿 HP**。保留浓姬椅 3010864，跳过未接入的效果券 2432758。下文数据库表展示原始来源，不能当作全部要实现的清单。

## 一、选型依据

[Boss 路线图](2026-12-23-boss-roadmap.md) 中的周本第 6 组。普通难度提供 140 级副手、戒指、腰带和肩饰。即使跳过 Magnus，也能由此补肩饰。与 [CRA](2026-12-27-cra.md) 一样有碎片兑换，浓姬的碎片用于选副手。剧情版和旧版奖箱不计入周本。

## 二、地图、入口、出口和房间规则

|顺序|WZ 271|Wiki 与画面|
|---|---|---|
|传送到广场| `Etc/BossParty.img/18/0` 的 `difficulty=1, enterFieldID=811000999`。M(811000999) 的出生点为 (-958,44)，`life/0` 菖蒲 Ayame 9130100 在 (73,-160)，脚本 `2014sengoku_enter`。左门 `out00` 在 (-1066,61)，`pt=7, script=BPReturn_nohime`。|[广场](https://maplestorywiki.net/w/Hieizan_Temple_Plaza) 和 [Ayame](https://maplestorywiki.net/w/Ayame#Hieizan_Temple_Plaza) 说明对话进准备区。[A 00:23–00:27](https://youtu.be/lXFxG4Gr4O4?t=23) 见广场、浓姬入场面板和转场。项目沿用原门回进场前地图。|
|同景准备区|M(811002000) 的 `fieldType=421, onUserEnter=g_reset`。两只稻草人 9834610，菖蒲换成 9270325，脚本 `ptBossIn`。左门 `ptBossOut`，返回和强制返回均是 811000999。|[Ayame · Princess No Waiting Map](https://maplestorywiki.net/w/Ayame#Princess_No_Waiting_Map) 指向五楼。[A 00:28–00:31](https://youtu.be/lXFxG4Gr4O4?t=28) 出现稻草人、09:59 倒计时和确认框。约 10 分钟是画面旁证，未找到准备时间字段。|
|五楼开战|M(811000500) 的 `fieldType=93, fieldScript=JPnohime5, onFirstUserEnter=enter_811000500`。出生点 (-594,-235)，静态 `life` 仅有门 NPC，`reactor` 为空。清除目标取 `BossParty/18/0/recordInfo/clear/mobID/0=9450022`。|[Temple 5th Floor](https://maplestorywiki.net/w/Temple_5th_Floor) 和 [A 00:32–00:35](https://youtu.be/lXFxG4Gr4O4?t=32) 见玩家从左门进场，浓姬已在场内，战斗倒计时重置。没有先打旧版鱼、士兵或四将的过程。|
|死亡与失败|M(811000500)/info 的 `consumeItemCoolTime=5, reviveCurField=1, ReviveCurFieldOfNoTransfer=1`，复活点 (-594,-235)，保护 2000 ms。|Wiki 主条目规定 1–6 人、30 分钟、每人 5 命、药水间隔 5 秒。全员耗尽即失败，超时结束。A [00:54](https://youtu.be/lXFxG4Gr4O4?t=54) 有复活框，B [01:42–01:47](https://youtu.be/bxAfyixGD7M?t=102) 见死亡后从左侧返回。两段均未演示整队失败。|
|击杀、拾取、退出|M(811000500) 的 `life/0` 为 9401486 Door，脚本 `out00_100`，位置 (-600,-229)。左门 `pt_nohimeOut` 为类型 11，位置 (-602,-201)，`returnMap=forcedReturn=811000999`。|[Gate · Princess No Exit](https://maplestorywiki.net/w/Gate#Princess_No_Exit) 写明可点击退出，击杀后也能按上。[A 03:03–03:12](https://youtu.be/lXFxG4Gr4O4?t=183) 原地掉落、CLEAR、拾取、走左门、回到广场台阶。B [02:35](https://youtu.be/bxAfyixGD7M?t=155) 同图 CLEAR。未见独立奖励房。|

原版 `levelMin=180`，`QuestDamand_Sub/503167` 存有 `Sengoku2=clear` 和 `Except/101` 分支，`recordInfo/clear` 为 `dateType=1, maxCnt=1`。Wiki 写每周通关一次。项目已定入场不检查等级、前置、道具或次数，沿用无限次。

### 战斗场地

- 五楼 `VRLeft/Right=-685/675, VRTop/Bottom=-951/-70`，隐藏小地图、禁椅子、无绳梯。背景为 `JPSengoku2014_in/out/out2`。主地面 `foothold/4/0` 的 1、2 两段在 y=-205，x 从 -687 到 -4 再到 677。
- `4/obj/2..6` 的 `dynamic=1`，以名字 NH0 至 NH4 关联卦印，用 `SN0` 关联实体平台。下表给出各段坐标。平台显示和可站立应同时变化。[A 01:18–01:25](https://youtu.be/lXFxG4Gr4O4?t=78) 可见平台出现、上跳、读条及平台消失。卦印始终可见，镜头随玩家升高才看到正上方黑卦。
- `4/obj/7..11` 另有 `sealObj, poisonObj, dieObj`，`Map/Obj/JPsengoku2014.img/nohime` 有对应素材。新版不能只凭旧对象名推定有封印或中毒伤害。实际效果见第四节。

## 三、HP、阶段与触发

|对象|本机字段|Wiki 复核与使用建议|
|---|---|---|
|普通浓姬 9450022| `info/maxHP=2,000,000,000`，另有字符串 `finalmaxHP=200,000,000,000`。180 级，双防 100%，物攻和魔攻各 52,000，`bodyAttack=0`，`elemAttr=P2H2F2I2S2L2D2`，经验 90,000,000。|Wiki Normal 同 ID 写 **500,000,000,000**。若只读 `finalmaxHP` 会得到 **2,000 亿**。项目明确采用 Wiki 的 **5,000 亿**。两段录像只有百分比条，无法证明服务端绝对 HP。旧总表只列的 20 亿不适合当本体血量。|
|援军与鳗鱼| `B(id)/info/maxHP`。9450004、9450010、9450014、9450053 各 20 亿，9450020 为 21 亿。|与第四节链接的各怪 Normal 条目相符。援军短时出现，不以打死它们作为过关条件。|

整场一个本体。正常状态下选普通招式，另有两个会互相重叠的卦印触发条件。WZ `Etc/BossNohime.img` 下有以下数据。

1. **定时触发**。基于 `EightTrigrams/Info`，每 40 秒尝试激活一枚。目标闪烁，平台出现。玩家在对应范围按住 NPC 对话或采集键 3 秒，须在 12 秒内完成。字段为 `ActivateInterval=40000, KeyDownAbleTime=12000, KeyDownHoldTime=3000`。A [01:20–01:25](https://youtu.be/lXFxG4Gr4O4?t=80) 右上读条后恢复青色。若失败，召 3 只鳗鱼，`ActiveTime=120000`。Wiki 写 120 秒含最初的 12 秒，不能再加一段 12 秒。
2. **血量触发**。读 `Nohime/HPRate/{2,1,0}=70,50,30`。每次降到对应百分比，强制开启一枚非黑卦，`ActiveTimeByHP=60000`。排除黑卦和随机选取来自 Wiki 的 Forced Trigram Activation。A [01:04–01:09](https://youtu.be/lXFxG4Gr4O4?t=64) 可见右下卦变紫，B [02:13–02:18](https://youtu.be/bxAfyixGD7M?t=133) 可见多枚紫卦与闪烁的黑卦并存。单人画面不能验证随机权重。
3. `WeatherMessage` 的 `Type=452, Duration=2000`，`Message/0..2` 有三条提示。各卦按 `Inactive → Stopable → Active` 区分正常、可制止、已激活，拼写保留 WZ 原文。解除成功回到正常。是否允许多人接力、重复选择已活跃卦，见第九节。

## 四、Wiki、视频、WZ 全招式对应

### 本体

`B(9450022)/info/patternSys` 指向 `category=8000, difficulty=0`。参数根为 `Mob/BossPattern/PatternSystem.img/8000`。其 `Common/startCooltime/0/cooltime=3000`，`globalCooltime/0/cooltime=4000`。下表编号接在 `00/` 后。读 `SkillData/{cooltimeMS,attackDelay,fixDamR,range/0}`，再核对 `Info/action` 和 `Condition`。时间均为毫秒，伤害均按玩家最大 HP 百分比。范围为原始 lt 至 rb，相对招式原点，朝向变化须镜像。投影和当前人物受击框重叠才计命中。

|编号与 Wiki 名|WZ 数值及动作|画面与躲法|
|---|---|---|
|000 Flamethrower| `skill1`，冷却 3000，延迟 1400，10%，范围 (-500,-300) 到 (0,0)，x=250、y=2800。Wiki 写每 0.25 秒一击，持续 1.5 秒，最多 6 击。|[B 00:49–00:52](https://youtu.be/bxAfyixGD7M?t=49) 红色蝶形蓄力、红卦、持续向左喷火。[A 01:06](https://youtu.be/lXFxG4Gr4O4?t=66) 向右喷火。绕背或离开前方。|
|001 Water Strike| `skill2`，冷却 3000，延迟 1400，20%，范围 (-400,-300) 到 (300,-40)，x=400、y=2600。Wiki 写最多 3 击。|[B 01:22–01:24](https://youtu.be/bxAfyixGD7M?t=82) 蓝卦后多束蓝光横扫。框跨过本体，紧贴背后仍可能受击，应离开整块范围。|
|002 Purple Explosions| `skill3`，冷却 8000，延迟 1300，40%，每个标记 (-210,-350) 到 (210,50)，x=1500、y=3、z=2430。`seSound/1..3` 的 End 分别延迟 1500、3000、4500。|[B 00:45–00:50](https://youtu.be/bxAfyixGD7M?t=45) 紫色蓄力、玩家脚下紫圈、连续爆发。[A 01:09–01:14](https://youtu.be/lXFxG4Gr4O4?t=69) 也见地面圈。Wiki 写连续 3 次，需持续移出新圈。音效时间不能直接作判伤时间。|
|003 Teleport Attack| `skill4 → skillAfter4`，初始冷却 12000，冷却 15000，延迟 750，100%，范围 (-1000,-20) 到 (1000,0)。|[B 01:26–01:28](https://youtu.be/bxAfyixGD7M?t=86) 右侧消失，左边玩家附近现身，地面粉白冲击。[B 01:51–01:53](https://youtu.be/bxAfyixGD7M?t=111) 左侧消失，右边落地。匹配 `skillAfter4/13`。Wiki 写随机选玩家，跳离 20 像素高的地面带。|
|004 Sakura Shower| `skill5`，冷却 60000，延迟 3000，200%，范围 (-2000,-1000) 到 (2000,1000)，x=2000、y=4000、q=100，`priority=1`。|[B 02:14–02:25](https://youtu.be/bxAfyixGD7M?t=134) 黑卦闪亮、全屏樱花和死亡框。Wiki 写仅黑卦激活后可用，施放中浓姬每次只受 1 点伤害。优先解除顶端黑卦，正常走位无法离开全屏范围。|

000、001、003 均有 `needTargetInAttackRange=1`。不要把其他招式自动套入同一条件。WZ 没有直接给出所有 x/y/z/q 的语义。多段次数由 Wiki 复核。Wiki 说明普通回避与常规减伤不能挡百分比伤害。

### 五枚卦印、动态平台和援军

以下按场地从左到右排列。**WZ 编号顺序与 Wiki 的 First 至 Fifth 不同。** 节点为 `Etc/BossNohime.img/EightTrigrams/<编号>`。互动范围为绝对坐标 LT 到 RB。平台数据来自五楼 `4/obj/*/SN0` 对应的 `foothold/4`。

|Wiki 方位|WZ 编号、Pos 与互动框|平台名、地面编号和边界|激活结果|
|---|---|---|---|
|First，9 点粉色|1，(-519,-405)，(-614,-595) 到 (-424,-405)|NH1，3，x=-674…-354，y=-389|Renka|
|Second，10 点青色|0，(-405,-580)，(-500,-770) 到 (-310,-580)|NH0，6，x=-583…-263，y=-569|Mikagami|
|Third，12 点黑色|4，(0,-700)，(-95,-890) 到 (95,-700)|NH4，5，x=-260…266，y=-682|允许 004，无 Summon 子节点|
|Fourth，2 点青色|2，(405,-580)，(310,-770) 到 (500,-580)|NH2，7，x=262…582，y=-571|Oura Shogun|
|Fifth，3 点粉色|3，(519,-405)，(424,-595) 到 (614,-405)|NH3，4，x=347…667，y=-390|Miroku|

四名援军分别读 `Summon/MobID` 和 `Summon/Cooltime=12000`。各自 `B(id)/info/removeAfter=5`，攻击冷却 10000 ms。应区分卦印每 12 秒召一次与单只怪的攻击冷却。伤害、异常读 `info/attack/0`，攻击延迟、命中框读 `attack1/info/attackAfter, range`。异常持续时间读 `Skill/MobSkill/<编号>.img/level/<等级>/time`。

|召唤物及 Wiki|WZ 参数|实战对应和应对|
|---|---|---|
|[Renka](https://maplestorywiki.net/w/Renka) 9450010|未给固定召唤点。延迟 1350，范围 (-350,-190) 到 (-130,33)，50%，122/27 虚弱 4 秒。|[B 00:46–00:48](https://youtu.be/bxAfyixGD7M?t=46) 右侧粉色斜斩、白发剑士落地。离开落点，命中后暂时不能跳。|
|[Mikagami](https://maplestorywiki.net/w/Mikagami) 9450004|左、右 (-600,-300) 或 (600,-300)。延迟 1050，`type=2, sp=(-129,-44), r=2000, bulletSpeed=500`，123/57 眩晕 3 秒。**攻击字段 fixDamR=20**。|[A 03:01–03:02](https://youtu.be/lXFxG4Gr4O4?t=181) 右边粉鱼吐紫球，[B 02:08–02:10](https://youtu.be/bxAfyixGD7M?t=128) 从左出现。离开弹道。Wiki 主条写 50%，但怪物 `info/fixedDamage=50` 是鱼自身受击字段，不能当玩家受到 50% 的依据。暂按 WZ 20%。|
|[Oura Shogun](https://maplestorywiki.net/w/Oura_Shogun) 9450014|固定 (0,-300)，延迟 2600，范围 (-500,-400) 到 (500,33)，70%。|[B 01:27–01:30](https://youtu.be/bxAfyixGD7M?t=87) 中间出现白发武将，跳起后下砸，雷光沿地面展开。向两边离开中央大框。|
|[Miroku](https://maplestorywiki.net/w/Miroku) 9450020|左右同金鱼，延迟 1050，范围 (-420,-117) 到 (-54,11)，20%，123/113 眩晕 4 秒，`ignoreResist=1`。|[A 01:07–01:10](https://youtu.be/lXFxG4Gr4O4?t=67) 左门旁可见蓝杖黑影，对应 `stand/0`。挥杖前离开面前窄带。技能被玩家特效挡住，完整挥杖与眩晕未独立验证。|
|[Princess No’s Summon](https://maplestorywiki.net/w/Princess_No%27s_Summon) 9450053|定时封印失败，`Info/PenaltyMobTemplateID=9450053, PenaltyMobCount=3`。飞行、接触无伤，15 秒移除，冷却 3000，延迟 450，范围 (-200,-92) 到 (-98,-18)，10%。|[B 01:40–01:47](https://youtu.be/bxAfyixGD7M?t=100) 左上青卦亮起后，有三只蓝鳗聚向玩家。可拉开距离或击杀。贴图跨怪引用 `Mob/_Canvas/9450011.img/attack1/1`，战斗 ID 仍是 9450053。|

### 平台、交互框和读条的实际关系

同一枚卦有三组坐标。五楼图 `4/obj` 给画图位置，`foothold` 给站立位置，`EightTrigrams` 给交互范围。以下为本机直接读数和差值，单位为游戏像素。地图 y 向下增加。

|卦印|图层 4 的对象号、绘制锚点|实体地面完整路径|平台 y 减互动框底边 y|
|---|---|---|---:|
|NH1 左下|2，(-514,-346)|`foothold/4/4/3`|16|
|NH0 左上|5，(-423,-526)|`foothold/4/10/6`|11|
|NH4 正上|4，(3,-639)|`foothold/4/17/5`|18|
|NH2 右上|6，(422,-528)|`foothold/4/9/7`|9|
|NH3 右下|3，(507,-348)|`foothold/4/3/4`|15|

五个对象 `z=9`，顶部用 `nohime/tile/4`，其余用 `nohime/tile/1`。**五处人物脚底均低于范围底边。** 以 NH2 为例，角色站在 (405,-571)，脚底比 RB 的 -580 低 9 像素。仅将脚底点代入范围会拒绝合法位置。按项目判定规则，应拿当前姿势的人物框与绝对互动框求交。不能把站上平台任意位置等同于已进入范围。以 NH4 为例，平台长 526，互动框宽 190，两个端点距中心都在 250 以上。

- **成功实例**。[A 01:17–01:26](https://youtu.be/lXFxG4Gr4O4?t=77)，每 0.5 秒取帧。约 01:17.5 右上 NH2 闪白，横幅和平台同时可见。01:18–01:20 浓姬仍放紫阵，玩家由左侧升至顶部。01:21.5–01:24 黄条在右上增长，右下 NH3 同时保持紫色。约 01:24.5–01:25.5 右上恢复青色、横板收起、玩家下落。**可见事实**为只解除目标卦，其他已激活卦没有一起清除。读条期间本体也没有停手。
- **错过解除实例**。[B 01:29–01:47](https://youtu.be/bxAfyixGD7M?t=89)，左上 NH0 闪白，玩家却停在右上，右下已有紫卦。约 01:40–01:43，场上同时出现 Oura 在中央落雷、紫阵爆发和死亡框，左侧出现三条蓝鳗，右边出现金鱼。01:46 前后仍可见蓝鳗。此段可确认援军、鳗鱼与本体攻击能并存，无法仅凭录像判定致死一击来自谁。
- **黑卦实例**。[B 02:11–02:27](https://youtu.be/bxAfyixGD7M?t=131)，约 02:13–02:16 顶部黑卦闪白，角色由右上移向顶部，地面仍有粉色劈砍。02:16–02:20 紫阵连续生成，玩家离开又返回。02:21 中央落雷，02:22 左右平台收起。02:23–02:25 全屏花瓣与死亡框，02:26 已能看到下一次红卦蓄力。没有足够证据断定移动、受到攻击、打开面板中哪一个单独打断了读条。
- **排除旧版**。[2023 年视频 05:40–07:33](https://youtu.be/yWOPDTudk88?t=340) 先过数层小怪，进五楼后还有囚禁与半血转位。这些旧画面与 A 的直接入场、B 的现行卦印组合不符，不据此恢复旧关卡。

### 各招式从预警到收尾

读数起点按各自节点，不能将攻击延迟、音效延迟和整段动画长度相加。下表的帧时长只证明素材播放时长。实战有剪辑和掉帧。

|招式|可查时间线|重叠时的判断|
|---|---|---|
|000 红蝶|[B 00:49–00:53](https://youtu.be/bxAfyixGD7M?t=49) 先见红色环，再见左向火柱和残焰。WZ 动作前 16 帧各 90 ms，余 28 帧各 60 ms。首击延迟 1400 ms。按 Wiki 6 击和间隔 250 ms 推算，首击起算的候选时点为 1400、1650、1900、2150、2400、2650 ms。|候选时点是推算值。每击重新核对角色位置。画面还有火焰不能证明持续扣血至 3120 ms。|
|001 蓝蝶|[B 01:21–01:25](https://youtu.be/bxAfyixGD7M?t=81) 蓝环扩大、多道横向水束，水束消失后还有粉色剑光。若按 x=400 为间隔，三次候选为 1400、1800、2200 ms。|蓝招和 Renka 是两个来源。后续粉白斩击不能并作第 4 束水。|
|002 紫蝶|[B 00:45–00:50](https://youtu.be/bxAfyixGD7M?t=45) 先在左侧铺圈，再在靠中间的位置爆发。WZ `002/pre` 长 12×120=1440 ms，`002/attack` 长 11×60=660 ms。三次 End 间隔 1500 ms。|本体动作 2820 ms 已结束时，第三次 End 尚未到。地面预警和爆发应单独追踪。尚未确认选点瞬间与各自碰撞生效的精确偏移。|
|003 瞬移|[B 01:25–01:30](https://youtu.be/bxAfyixGD7M?t=85) 右侧淡出、左侧闪现、出现地面白紫冲击，随后中央武将才落雷。前段 900 ms，后段 1170 ms。后段帧索引 13（从 0 起）从 810 ms 处开始，可查 `skillAfter4/13`。|WZ 的 attackDelay=750、音效 Attack1=800 和后段视觉帧不相同。尚不能锁定 750 ms 从前段还是后段开始计。跳过地面攻击不代表躲过武将的大范围攻击。|
|004 樱花|[B 02:22–02:27](https://youtu.be/bxAfyixGD7M?t=142) 可见落花、全图受击后仍有飘落残帧。`skill5` 为 3600 ms，附加效果参数为 +1000 ms，`004/screen` 为 24×90=2160 ms，攻击延迟 3000 ms。|若 screen 对应该附加效果，候选显示区间为 +1000 至 +3160 ms，尚缺引用证明。不能把每片花当作独立弹道。|

四将的起算点是各自进入 `attack1`，并非卦刚亮时。Renka 的 19 帧合计 2850 ms，第 1350 ms 出伤。Oura 的 26 帧合计 3900 ms，第 2600 ms 出伤。Miroku 的 16 帧合计 2400 ms，第 1050 ms 出伤。金鱼在 +1050 ms 出弹，接触玩家还需飞行，不能在发射帧按整条射线结算。蓝鳗 `attack1/info/hit/4` 另指向 `Mob/_Canvas/8210005.img/attack1/info/hit/4`，命中特效为 5×150 ms。这些时长均不延长召唤物存活期。

## 五、资源与 Exporter 支持核查

- 导出范围覆盖广场 811000999、准备区 811002000 和五楼 811000500。按五楼的 `dynamic, name, SN0` 保留平台关联，不能把五段地面永远设为可站立。
- `ExportMob.cs` 已优先读 `finalmaxHP`，再走 `ResolveMaxHp`。本体 `hpTagColor=1, hpTagBgcolor=5`。头像 `UI/UIWindow2.img/MobGage/Mob/9450022` 指向 `UI/_Canvas/UIBoss.img/BossList/18/Icon/normal/0`。四将也有自身字段，不能接管浓姬主血条。
- `B(9450022)` 的 `skill1, skill2, skill3, skill4, skillAfter4, skill5` 分别有 44、44、39、10、17、24 帧。逐帧 delay 求和为 3120、3120、2820、900、1170、3600 ms。动作长度与命中延迟要分开处理。还保留 `sleep, wakeup, attack1, attack6`。本次在 8000/00 只查到五条出招映射，没有证据把后两者加作新招。
- `Mob/BossPattern/BossNohime.img/8000/000..004` 各有 hit，002 另有 pre、attack，004 有 screen。004 的 `Info/effect/effect` 写 `path=effect, startTime=1000, fixedPos=1, offset=(0,330)`。路径名与 screen 有别，导出后需对照 B 02:23–02:25，不可默认为同一图。
- `Sound/MobPattern.img/8000/000..004` 逐招有 Attack1，002 多 End，003 多 Pre，003 的 Attack1 延迟 800。另有 `Sound/Mob.img/9450022/Die`。大厅 BGM 取 `BgmJp3/Hieijan`，战斗取 `BgmJp3/Hieijan_nohime`，均在 `Sound/BgmJp3.img` 查到。Wiki 五楼写 Hieijan，按本机地图引用区分。只核查节点，不以视频确认听感。

**卦印帧字段核查**。五组各有三态，每态 8 帧。Inactive 的 0–3 号卦每帧 150 ms，4 号每帧 120 ms。Stopable 的前 3 帧写成 `dealy=120`，后 5 帧未列明确时长。Active 的前 6 帧为 `delay=100`，后 2 帧未列明确时长。不要把播放帧数用于推导交互倒计时。Active 帧内的局部 lt/rb 也不替代上级绝对 LT/RB。

## 六、掉落、结晶、兑换和套装

[Grandis 数据库 Normal 页](https://db.grandis-story.com/boss/princess-no/normal) 的目标是 9450022，页面标记数据版本 2026.0926.1746.0。以下为该页 18 条专属记录的基础掉率。与 Wiki Normal 清单对照，数据库用于项目掉率，不能视为官方服务端公布值。

|基础概率|物品 ID 与每次数量|
|---|---|
|100%|超级药水 2022176 ×35、荣誉勋章 2433103 ×1、魅惑碎片 2630594 ×5–8、咒语痕迹 4001832 ×160、周结晶 4001928 ×1|
|各 50%|Hard Cube 2710029、Solid Cube 2710030，各 1–3|
|各 30%|潜能卷 2049401、扭曲时间 4021031，各 1|
|各 10%|高级潜能卷 2049400、灵魂附魔器 2590006、Mystical Cube 2710028，各 1|
|各 5%|Kanna’s Treasure 1113155、Ayame’s Treasure 1132275、Hayato’s Treasure 1152171，各 1|
|3%|浓姬效果券 2432758 ×1|
|各 1%|浓姬怪怪卡 2870761、浓姬椅子 3010864，各 1|

数据库页面另有通用掉落、伤害贡献条件和独立分配标记。Wiki 也列传奇怪怪卡和碎片个人加共享掉落。项目已定仅结晶每人一个，其他共享，掉率交给 `DropTable.Roll → Copies`。不要额外加未列概率的传奇卡或重复投一份碎片。

- [Intense Power Crystal · GMS v273](https://maplestorywiki.net/w/Intense_Power_Crystal#Intense_Power_Crystal_Value_Table) 列普通浓姬 16,200,000，Heroic ×5 为 **81,000,000**。沿用项目结晶分价及倍率豁免。Wiki 版本晚于本机 271。
- [Captivating Fragment](https://maplestorywiki.net/w/Captivating_Fragment) 和主条目 Trivia 均为收集 **15 片双击选一件 140 级副手**。`Item/Consume/0263.img/02630594` 有 `notConsume=1, notSale=1, slotMax=1000`，`spec/script=consume_2630594, npc=9010000`。确认兑换时一次扣 15。法师例子为 `Character/Weapon/01352236.img` 火毒 Flaming Book、01352246 冰雷 Damp Book、01352256 主教 Golden Book。三者 `islot=Si, reqJob=2, reqLevel=140`，智力和运气各 +14，魔攻 +9。戒指直接掉落，不通过碎片换。
- [Sengoku Treasure Set](https://maplestorywiki.net/w/Sengoku_Treasure_Set) 与 `Etc/SetItemInfo.img/473` 一致。戒指 `Character/Ring/01113155.img` 全属性 +5、双攻 +1、HP/MP +200，`onlyEquip=1`。腰带 `Character/Accessory/01132275.img` 全属性 +10、双攻 +1、HP/MP +200。肩饰同目录 01152171，全属性 +11、双攻 +7。
- 套装 2 件加全属性 2、双攻 3、双防 20、伤害 3%。3 件再加全属性 8、双攻 12、双防 80、伤害 6%。`Item/ItemOption.img/032070/level/1,4` 的 `incDAMr` 分别是 3 和 6。穿齐合计 **伤害 +9%**，进普通伤害加算。虽然 `completeCount=4`，ItemID 只有三件，Effect 也只有 2 和 3，未见第四档。

## 七、现有系统复用与需要补齐的功能

- 入场面板参考 `MushTown.Client/Panels/HudBossEnter.cs`。服务端复用 `BossRoomState`、`BossFight` 的房间与本体记账。新增准备区与五楼之间的切换，准备倒计时不挤占开战时间。
- 导出时同时读取 `BossNohime` 和 `PatternSystem/8000`。浓姬战斗组件管理五招冷却与血量节点，卦印组件管理每枚状态、期限、交互与召唤。服务器判断命中和读条，客户端按同一状态显示提示、进度、平台与特效。复用现有百分比攻击、飞行怪、异常和动态平台能力时，先核对判定范围与多段伤害。
- 兑换与掉落参考 `MushTown.Tests/CraEconomyTests.cs`。碎片 2630594、三件饰品、职业副手、套装 473 需接入对应物品和套装数据。验证满包或取消不扣材料，结晶不被掉率放大。

## 八、实现建议

下表保留调研时的工作量初估，开发以 PNO-1 至 PNO-5 已定范围为准。

|建议顺序|估时|可验证的结果|
|---|---|---|
|广场、准备区、五楼与出口|6–8 小时|两次菖蒲交互、准备倒计时、五楼血条、死亡复活、双向离场|
|浓姬本体动作、音效和前四招|7–8 小时|比对 A、B 的红蓝紫招式、地面判定、传送前后与多段命中|
|卦印显示、五块平台与解除交互|6–8 小时|每枚平台位置、进度、取消、成功与超时在多人端一致|
|阈值、四将、鳗鱼与黑卦樱花|7–8 小时|分别触发 70%、50%、30%，展示失败惩罚、不同状态和全屏攻击，结束后清场|
|掉落、兑换与套装|6–8 小时|原地拾取、15 片选择副手、三件装加成与多人结晶分价|

### 可重复验收场景

1. **入场**。在准备区停留一分钟，再进入五楼。预期准备倒计时作废，五楼从 30 分钟开始。检查加载期间未先受伤、准备区稻草人未跟入、首个本体的最大 HP 为 500,000,000,000。
2. **逐卦验证**。保持本体高于 70%，依次观察五种目标。站在触发框外的平台端点，再站到 Pos.x 对应的地面中心。比较长按不足 3 秒与持续满 3 秒。验收时分别记录平台可站立、提示、读条、目标颜色和平台收回。NH4 的成功对照组不应新增樱花许可。
3. **定时失败**。在没有其他卦激活时放任一枚非黑卦超过 12 秒。预期出现 3 只蓝鳗和相应援军。记录蓝鳗 15 秒与援军 5 秒移除，检查同一援军消失后下一轮仍能按 12 秒冷却出现。按 Wiki 检查卦状态到期从最初尝试起算 120 秒。
4. **血线强开**。按 5,000 亿，70%、50%、30% 分别为 3,500、2,500、1,500 亿。每次从阈值上方降至阈值，随后停手观察，排除定时触发的影响。强开只选非黑卦，持续 60 秒。保持在同一血线以下反复小额伤害，不应每击重新触发该血线。
5. **重叠与收场**。在一枚强开卦仍有效时解除另一枚定时卦，核对前者继续生效。分别在读条、蓝鳗存活、樱花蓄力时结束战斗或离开。检查不会跨房继续扣血、生成援军或保留平台碰撞。再开房观察计时、卦印与已触发血线是否重置。
6. **掉落与兑换**。对比 14 片、15 片、背包满、主动取消。仅成功确认时扣 15 片并产生一件对应副手。核查浓姬椅可拾取且可在允许坐椅的地图使用，五楼仍禁坐椅。

这些是验收设计。本次没有启动游戏或运行验收。

## 九、未核实与差异

1. **HP**。本机 2,000 亿与 Wiki 5,000 亿冲突。已交叉检查同 ID、等级、双防和经验。资料未解释差异原因。项目按 Wiki 的 5,000 亿验收，线上版本差异的来源仍未确认。
2. **金鱼伤害**。本机 `fixDamR=20` 与 Wiki 主条的 50% 冲突。独立怪物页另列 `fixedDamage=50`。按攻击字段取 20%，实战素材无法单独分离这次扣血。
3. **交互和选招**。两份录像均为单人。多人同时读条、中断继承、一次跨多条血线、已激活卦再次被选中、强制激活是否额外召鳗鱼均未证实。未见随机权重、准备超时处理、五楼初始精确刷怪坐标及 004 只受 1 点伤害的服务端计算式。不能从名字补规则。
4. **原版旧数据**。另有 M(811000100、200、300、400) 和剧情怪 9450040。Wiki 的 Ayame 入口链和视频 A 均直接到五楼。旧楼层、旧箱子、`attack1/attack6` 和旧物件不作为已证实的新机制。胜利后视频可见约五分钟的拾取倒计时，未核到对应 WZ 字段。
5. **证据留存**。本机 `.dsh/research/pno/SOURCE.txt` 记载两段无声视频路径和抽帧位置。对应帧有 `entry.jpg`、`exit.jpg`、`gfine.jpg`、`fine.jpg`、`b85.jpg`、`a67.jpg` 等。WZ 文字记录为同目录 `boss`、`ps`、`pattern`、`map500` 等。素材不入库。未启动游戏或修改产品代码。
