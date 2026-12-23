# MushTownGame 客户端组件化设计

工单 T-20261212002850。源码基线 `e6241d8`。本票交付设计，实施等用户验收。

## 1. 迁移范围

保留 `MushTownGame : Game` 作为 MonoGame 入口。它继续决定这一帧走菜单、普通世界、现金商店还是截图。各组件负责自己的状态和操作，由入口在原来的时点调用。客户端仍可在同一进程托管服务端。世界和 UI 沿用各自的对象树。画面继续以 1366×768 渲染。

当前有 66 个 C# 文件声明 `partial class MushTownGame`。旧调研的 44 个已过时。S2 已拆出 `UpdateInput`、`UpdateHudFrame`、`UpdateWorld` 和 `PumpNet`。它还拆出了 `LayoutReloader` 和只读验图的 `MapLoader`。R9 已有 `SkillView` 和 `ClientSkills`，默认走普通技能视图。R10 已有 `ShotOptions` 和 `ShotStep`。保留这些入口。按职责迁移，窗口已有的组件继续使用。[技能视图](../MushTown.Client/Skills/SkillView.cs) · [截图选项](../MushTown.Client/Game/ShotOptions.cs)

## 2. 从启动到退出

| 阶段 | 当前文件和方法 | 创建、使用与释放 |
| --- | --- | --- |
| 启动 | `Core/Program.cs`，`Game/MushTownGame.cs` 构造器和 `Initialize` | `Program` 解析参数，用 `using` 持有一个 Game。构造器创建窗口，配置 Z 顺序、贴图缓存模式与随机源，挂玩家、相机和声音节点，注册世界事件、布局监听和退出回调。初始化先读任务和 NPC 数据，再读地图。物品定义先于依赖它的现金商店、任务、掉落和商店检查。之后读技能、地图和角色素材目录，落出生点并贴相机。 |
| 选择入口 | `MushTownGame.Initialize`，`Screens/Menu.cs` 的 `InitializeMenu`，`Game/GameShotScreen.cs` 的 `InitializeShotScreen` | 实机菜单读取存档，进入 `Saves`。`--host/--join` 在初始化中调用 `StartNet`，直达 `Game`，没有菜单进度和存档角色。截图使用临时演示存档，按参数选画面。 |
| 图形准备 | `MushTownGame.LoadContent`，`Game/GameAssets.cs` 的 `LoadMenuContent` | 游戏创建 SpriteBatch 和场景、模糊、角色淡化目标。实机创建透明兜底和 `AssetLoader`。直达游戏先用 `LoadWorldAssets` 同步备好 `EntryTextures`，再排其它技能图。接着加载菜单和死亡画面资源。游戏截图在这些步骤之后布置怪物、面板和角色名牌。 |
| 菜单进图 | `Screens/MenuChars.cs` 的 `UpdateChars`，`Game/GameSession.cs` 的 `StartGame`、`StartNet` | 点击或 Enter 选择角色，先按该角色同步任务和落位，清远端对象及名称。开房先创建并启动 `GameServer`，成功后才创建 `NetClient` 并连接 `127.0.0.1`。加入者直接创建客户端并连接所选主机。有角色时依次发 Build、名字、外观、任务同步。连接阶段失败由 `StartGame` 清连接和主机引用。选角输入捕获原来允许捕获的 IO、数据与权限错误，回选角并显示错误。缺文件继续走原报错。成功后先载加载背景首帧，排余帧，再建进图批次并进入 `Loading`。 |
| 进图完成 | `Screens/MenuLoading.cs` 的 `UpdateLoading`，`GameSession.FinishEnterGame` | 批次已上传且累计 400 ms 才完成。依次清上次图的表现、重置战斗和受伤、采当前键位边沿、重置传送门状态、刷新属性并限制 HP/MP。然后清待进模式，移除并释放缓存中的加载背景，逐路径调用 `Forget`。最后进 `Game`、建 HUD 场景、换 BGM、排其它技能图。 |
| 换图 | `MushTownGame.LoadMapData`、`EnterMap`、`SwitchMap`、`TravelTo`，`World/MapLoader.cs` | `MapLoader.Load` 先读并校验。通过后才换当前地图、脚下地图、排序层和出生点，移除旧地图节点，建新传送门、NPC 和气泡。`EnterMap` 在读图前取消 Rope Lift，读图后同步载地图和 NPC 贴图、换 BGM、清远端、刷新本机怪物或清旧表现，再通知世界地图。地图画面黑场计数设为 10，NPC 气泡立即隐藏。跨图传送门先走 `EnterMap`，再落到目标传送门。同图传送门直接落位、重置传送门边沿并贴相机。世界地图 `TravelTo` 始终走 `EnterMap` 后落出生点。地图贴图跨图缓存。 |
| 回选角 | `Panels/HudMenu.cs`，`GameSession.ToChars` | 有存档时先保存当前角色。写盘失败可显示错误并继续。释放 NetClient 和 GameServer 后清引用，再清远端、队伍、本机世界、表现和 NPC 对话。关闭窗口，退回手中预览，清宏、缓存和战斗状态，重置相机。采 Enter、Back 边沿并挡住触发退出的 Esc。最后重建 `Chars`、切菜单场景和登录 BGM。无存档的退出游戏菜单走 `Exit`。 |
| 退出 | 构造器的 `Exiting` 回调、`GameSession.SaveChara` 和 `UnloadContent`、`Program` | 退出回调先 `SaveChara`，再停加载器、释放连接和主机。存档只在实机、有存档且处于 `Game` 时写。先归还手持预览，再写地图和坐标。`UnloadContent` 处理性能日志、`UiText`、白像素、透明兜底及光标贴图，最后调用基类。`Program` 的 `using` 结束 Game 实例。 |
| 托管主机运行中出错 | `GameServer.TickLoop`，`GameSession.StartNet` 注册的 `onFatal` | 正常取消不触发 fatal。TickLoop 遇到其它异常会结束，并调用客户端回调。客户端先 `CrashFile.Write(ex)`，再 `Environment.Exit(1)`。这是直接终止进程的路径，不能用正常退出回调的保存和释放顺序替代。 |

`Exiting` 的保存当前没有本地异常兜底，和 `ToChars` 不同。CLI 直达的启动失败走 `Program` 的错误日志及退出码 1。组件迁移应保留菜单连接失败、CLI 启动失败和运行中 fatal 各自的出口。回选角释放本次联机会话，保留进程内贴图缓存。组件树的 `RemoveChild` 只解除关系，释放资源仍须走原调用点。[Game 入口与地图](../MushTown.Client/Game/MushTownGame.cs) · [会话](../MushTown.Client/Game/GameSession.cs) · [服务端循环](../MushTown.Server/Net/GameServer.cs) · [对象树](../MushTown.Shared/Core/Tree.cs)

`LoadAudio` 读音量设置并把普通音效载入 Game 缓存。`BgmPlayer` 保留当前曲目，换歌时释放旧实例和音效。`StopEnhanceLoops` 释放强化演出的循环音效。源码中的 `TextureCache` 和 `LayoutReloader` 没有总释放入口。`UnloadContent` 没有逐一释放三张固定绘制目标、SpriteBatch 和全部音频。本文只记录源码中执行的释放。声音节点及原有回调继续使用。[音效](../MushTown.Client/Core/Audio.cs) · [背景音乐](../MushTown.Client/Core/BgmPlayer.cs)

## 3. 一帧的调用顺序

### Update 与早退

1. `Update` 先 `PerfUpdateStart`、`PerfPump`，首个实机画面之后延迟启动 BGM。截图模式调用一次 `base.Update` 后返回。实机继续同步光标、裁剪文字缓存和推进 Debug 布局热重载。
2. 菜单和 Loading 在 `UpdateMenu` 更新。然后同步光标状态和调用 `base.Update`。即使该次 Loading 切到了 `Game`，下一帧才跑普通游戏更新。
3. 游戏路径先 `RefreshStats`，再 `UpdateInput`。强化演出锁已生效时，先消费物理边沿和滚轮，交出标为 `Blocked` 的输入。其余情况先查 Esc 的按下边沿。条件是商店和丢弃数量框都未开，聊天和世界地图搜索都未聚焦。满足时调用 `CloseEscLayer` 并返回 `false`。即使无层可关，也跳过普通轮询、HUD、世界和 `PumpNet`，随后调用 `base.Update`。若关到现金商店，关闭回调里的 `LeaveCashShop` 仍可在早退前立即发 State，前提是实机且已连接。普通输入的键位、数量框、搜索和聊天继续走各自入口。
4. `UpdateHudFrame` 处理 HUD 输入、点击、拖动、面板键、道具和 Talk，更新黑场计数与气泡。点击在本帧开启强化演出时，立即清 hover 和角色输入。Space 打开的对话允许角色走远后关闭。键位窗的草稿在保存前不会替换生效键位。
5. HUD 后写 `_timeMs`。现金商店若已打开，走 `UpdateCashShop` 后返回。它收外观、聊天、队伍和任务等消息，丢地图事件。断线后准备本机世界，以 `withPlayer: false` 推进。然后更新 UI 树、预览并调用一次 `base.Update`。进商店发送 CashShop 并收起持有物及特定效果，离店发送当前位置的 State。这条路径跳过普通 `UpdateWorld`。
6. 普通 `UpdateWorld` 先推进 Fighter、召唤、开关技能、受伤、死亡和恢复。然后同步属性、限制 HP/MP 并检查队伍 HP。处理角色方向、普攻、拾取、按 ID 排序的施法、宏、Mana Wave、动作脚本和姿势，再写 `PlayerInput`。`TreeUpdate.UpdateObject(_world, dt)` 中，玩家的 `AirMovement` 先于 `Mover`。树后依次 `UpdateRopeLift`、`EndCastPoseIfCovered`、写 `_bubble.Active = _air.Floating && _air.ShowBubble`，再更新 UI 树。然后收尾强化演出、生成抵达特效并回收怪物、掉落和效果。最后处理传送或坠落后的落位、动作帧与相机。
7. `PumpNet` 在移动和换图后发送 State。先清外观消息并应用远端 State，再排社交及任务消息。任务先于可能触发升级同步的怪物伤害。后续按怪物、移动、受伤、掉落、施法表现、世界事件顺序应用。断线时清远端和队伍，再建立本机世界。回到 `UpdateWorld` 后依次 `SpawnFloatEnds`、有玩家的 `TickLocalWorld`、`SyncCharaPlate`。最后由 `Update` 调一次 `base.Update`。

[Update](../MushTown.Client/Game/MushTownGame.cs) · [输入](../MushTown.Client/Core/Input.cs) · [HUD](../MushTown.Client/Panels/HudBar.cs) · [现金商店](../MushTown.Client/Game/GameCashShop.cs) · [网络应用](../MushTown.Client/Game/GamePeers.cs)

### Draw 和 `--shot`

- `Draw` 先绑定固定尺寸的 `_scene`。按黑场、世界、Loading、菜单分支画底层。现金商店用黑底。游戏 HUD 仍走后面的 `SyncLayers`、菜单模糊和 `DrawHud`。黑场计数覆盖的是地图画面，NPC 气泡另行隐藏。实机一般在绘制时取当前鼠标，强化锁下读已记的鼠标位置。最后解绑目标，将整幅画面按比例显示。窗口变化由 `OnClientSizeChanged` 更新 back buffer。
- 默认截图走 `Program` 的 `RunHidden`，循环 `RunOneFrame`。验收命令不用 `--show`。`InitializeShotScreen` 选演示存档和画面，`GameShot.cs`、`GameShotDemo.cs` 和 `ShotStep` 负责指定姿势或手动推进。截图绘制仍走原 `Draw` 和 HUD 分支，按需独立摆放 hover 和按下状态。最后用独立 1366×768 目标保存，按扩展名写 PNG 或 JPEG，设置 `_shotDone` 再退出。
- 截图画面能验画法。普通输入、网络消费、存档、热重载、实际后台上传和黑场倒计时要用第 7 节的补充检查。

[程序入口](../MushTown.Client/Core/Program.cs) · [Draw](../MushTown.Client/Game/MushTownGame.cs) · [截图屏幕](../MushTown.Client/Game/GameShotScreen.cs) · [截图摆拍](../MushTown.Client/Game/GameShot.cs)

## 4. 贴图的线程与寿命

| 边界 | 保留的顺序 |
| --- | --- |
| 排队 | `GameRender.SubmitTexture` 先看缓存。主线程的 `AssetLoader.Submit` 按路径去重。8 个后台线程开 PNG 并解码 RGBA，限槽保证最多 8 项占槽，包括解码中和待上传。后台只产像素或错误。 |
| 上传 | 主线程的 `Pump` 创建 GPU 贴图、`SetData`、写缓存、更新批次及统计，最后归还槽。收到后台解码错误时，先归还槽，再抛出含图片路径的错误。`Texture2D` 构造或 `SetData` 抛出时，当前代码直接传播异常，后续归还槽和带路径报错都未执行。`PerfPump` 在帧开头重置统计。Loading 的预算不限，实机普通帧用 `max(2, 16 - 上帧扣除上传的忙时 - 5)` ms。按需等待的 `LoadFramesNow` 也在主线程泵上传，计入同一帧。 |
| 批次 | `EntryTextures` 枚举玩家全部动作外观、当前地图/NPC/传送门/小地图和已绑技能及依赖。菜单先载背景首帧、排余帧，然后 `BeginBatch` 排入场集合。进度只数集合中缺少且已上传的项。直达用 `LoadFramesNow` 等同一集合。换图同步准备新地图和 NPC。临时要画的技能可通过 `EnsureSkillFramesLoaded` 等帧。 |
| 读取 | 实机缺图时返回透明兜底。无头截图的缓存访问可同步 `LoadTextureFile`，没有实机用的 `AssetLoader` 或透明兜底。`LoadTexture` 和 `SubmitTexture` 在截图里早退。 |
| 释放 | `FinishEnterGame` 先移除已缓存背景、释放贴图，再 `Forget` 同一路径。进图批次完成不保证所有背景余帧已上传。`Forget` 清去重标记，旧请求仍可能晚到。`Stop` 置停止标记并关闭请求队列，没有等待工作线程。保留这些边界；是否另做完整停机由用户决定。 |

[提交入口](../MushTown.Client/Game/GameRender.cs) · [加载器](../MushTown.Client/Game/AssetLoader.cs) · [缓存](../MushTown.Client/Game/TextureCache.cs) · [上传预算](../MushTown.Client/Game/GamePerf.cs)

## 5. 提议的对象树和状态边界

```text
MushTownGame : Game
  流程根 GameObject
    加载组件        背景组、累计时间、动画帧、进度
    资源组件        贴图缓存、后台加载器、兜底、批次
    联机组件        NetClient、托管 GameServer、收发
    角色会话组件    存档、选角、本次入场和离场
    世界组件        地图、传送、本机世界、图内对象的管理
    战斗组件        Fighter、受伤、技能锁和施法状态
    HUD 帧组件      输入处理后的窗口动作、焦点和层顺序
    绘制组件        绘制目标、SpriteBatch、输出尺寸
  _world            玩家、相机、声音、地图家具、怪物和表现
  SceneManager      切换菜单 Scene 和 HUD Scene，各自保留现有窗口
```

流程根挂现有 `Component`。它由 Game 显式调用，不加入世界或 UI 的自动更新。世界和 UI 继续用各自的遍历位置。组件或子节点的插入顺序保持。修改子节点列表留在遍历前后。现有 `Scene` 的 Z 大先命中，同 Z 后加先命中，子节点顺序和模态规则都保留。Shared 对象树和服务端 `Phase` 保持原入口。[树更新](../MushTown.Shared/Core/Tree.cs) · [Scene](../MushTown.Client/Core/Scene.cs)

| 状态 | 单一持有者和调用方式 |
| --- | --- |
| 屏幕与角色 | Game 保留 `_screen` 和帧调度。角色会话持有 `SaveStore`、当前存档/槽位和 `_pendingMode`。UI、战斗读同一个 `CharaSlot` 引用。会话请求切屏，Game 在现有结束点提交。 |
| 换图黑场 | `_loadBeat` 作为跨阶段状态，全程由 Game 持有。C5 的 `EnterMap` 设置为 10 后立即隐藏 NPC 气泡。C8 的 `UpdateHudFrame` 每次仍在 `UpdateHudInput` 后递减一次，并用计数是否为 0 同步气泡。`StartGame` 在切到 Loading 前清零。摆拍的 `--travel`、Hop 和 Revive 在原处清零。C9 的 Draw 读取该值来选底层画面，不修改它。C5、C8、C9 都用同一处状态。 |
| 地图与玩家 | 世界组件管理当前 `MapData`、排序层、出生点、传送门、NPC、本机世界和图内对象。地图仍是数据，`Mover.Map` 指向当前同一份数据。玩家现有移动组件仍在世界树更新。断线接管要先于同帧的本机世界推进。 |
| 战斗与输入 | `InputController` 持有按键边沿和生效绑定。HUD 将本帧角色输入传给世界阶段。战斗组件持有战斗时钟、Fighter、受伤、死亡、宏执行、脚本和姿势状态，在树更新前准备输入，在原位置处理收尾。技能注册、`SkillView` 和既有战斗组件继续用。 |
| 网络与 HUD | 联机组件持有连接和收发队列。主线程按既定次序应用事件，继续使用现有世界事件路由。HUD 持有窗口协调、焦点、模态和层顺序。窗口仍用现有 `UiWindow`。打开窗口、切场景和申请存档按当前调用点发生。 |
| 图形与加载 | 资源组件持有唯一贴图缓存、加载器和兜底。掌握地图、角色、技能的一方仍负责枚举入场清单。加载组件只接收时间和批次计数。绘制组件持有图形设备上创建的场景目标，继续传 `UiGfx` 给绘制组件。 |

跨图传送门在世界阶段触发，排在 HUD 递减之后，因此首次绘制读到 10。世界地图确认按钮在 HUD 内触发旅行，本帧收尾递减后绘制读到 9。Esc 早退时没有 HUD 递减。C5 和 C8 按这三个时点复验。[世界地图确认](../MushTown.Client/Panels/HudWorldMap.cs) · [HUD 帧阶段](../MushTown.Client/Panels/HudBar.cs)

新组件需要多少数据就传多少。用现有的角色引用、地图 ID、帧输入和窄回调接线。原来由 Game 传给窗口的入口可先保留转发，等该窗口的调用点迁完再收口。依赖作用到某一票时才加，先保持帧内直接调用。

## 6. 实施顺序和验收

每票 6～8 小时，总估时 66.5 小时。下表的功能验收加上第 7 节共同命令一起执行。后续票只基于已验收的提交开工。

| 票 | 工时与依赖 | 范围和验收 |
| --- | --- | --- |
| C1 加载组件 | 7 小时，设计验收后 | 提取 Loading 状态和完成判断。测试 399/400 ms、空/未完成/完成批次、重复进图，并对比默认及动画加载 PNG。详见下节。 |
| C2 资源组件 | 7.5 小时，C1 | 收口 `GameRender`、`GameAssets`、`GameSession` 和 `GamePerf` 的贴图调用。跑 `TextureCacheTests`。用临时小 PNG 和无头 `RunOneFrame` 初始化测试图形宿主。同一线程 Pump。验去重、上传后计进度、清缓存及 Forget 后可重排。用坏 PNG 核对解码错误的路径和归还槽。保留 GPU 异常的原出口。另测兜底、按需等待、上传预算及截图懒加载。 |
| C3 联机会话 | 7.5 小时，C1 | 提取客户端连接和托管服务端启停、消息读取和发送。保留主机先启动、客户端后连接，以及 fatal 底层出口。跑 `NetTests`、`Loopback`。局部测试验证连接、断线接管及商店的社交与地图队列。整帧发 State 和回角色的验证从 C4 的真实会话入口补齐。 |
| C4 角色会话 | 7.5 小时，C2、C3 | 收口 `StartGame`、`FinishEnterGame`、`ToChars` 和 `SaveChara` 的状态。落实第 7 节的非截图无头宿主和临时数据目录。验证菜单进图、CLI 直达、选角 Enter 触发失败并可重试、回选角、退出以及截图不写盘。对比 `saves`、`chars`、`loading`、`hud`。 |
| C5 地图和图内状态 | 7.5 小时，C4 | 迁移地图数据提交、换图路径、图内节点和本机世界的管理。跑 `WorldTests`。在非截图会话喂固定按键，测同图和跨图传送门、世界地图旅行以及落位后同帧 State。核对坏地图未替换现有地图和共用黑场计数。对比 `game_travel`、`screen_minimap_travel`。 |
| C6 玩家战斗准备 | 8 小时，C5 | 提取战斗时钟、攻击及施法准备。树更新、Rope Lift、回收、姿势收尾、相机和网络先留原处。跑 `MacroTests`、`ShotStepTests` 和 `ServerSkillTests`，验证固定帧下锁时钟、攻击、按 ID 施法和宏各只走一次。对比 `steps_ifrit_hop` 和受影响技能图。 |
| C7 姿势与世界帧收尾 | 6.5 小时，C6 | 把读写动作脚本、姿势、动画帧和抵达表现的职责接到 C6 的组件。明确树后 `UpdateRopeLift → EndCastPoseIfCovered → 气泡状态 → UI 树` 的顺序。效果回收、换图和相机先于发 State。跑 `ActionScriptTests`、`WorldTests`。 |
| C8 HUD 和输入阶段 | 7.5 小时，C4、C7 | 收口 `Input.cs`、`HudBar.cs` 和窗口协调。跑 `InputTests`、`SceneTests` 和 `SettingsWindowTests`。固定输入检查有层和无层 Esc、关闭现金商店时回调里的 State、键位切换、强化锁、模态、点击和 Talk。黑场仍在 HUD 递减。对比设置、现金商店、装备和菜单。 |
| C9 绘制和收口 | 7.5 小时，C2、C5、C8 | 聚合 `Draw` 分支、目标、缩放和截图输出。绘制只读共用黑场计数。收口已无调用的转发。无头对比菜单、Loading、商店、换图、技能和 HUD。按第 7 节直跑 JPEG 和坏扩展名，另测不同 back buffer 尺寸与游戏坐标的换算。 |

测试筛选示例 `dotnet test MushTown.Client.Tests --filter FullyQualifiedName~TextureCacheTests`，服务端示例 `dotnet test MushTown.Tests --filter 'FullyQualifiedName~NetTests|FullyQualifiedName~Loopback'`。同一固定端口的测试分开跑。开发若估计超过 8 小时，先按可独立验收的状态或调用边界拆票。每票保留此前调用入口，产物格式不跨票迁移。

### 随票迁移现有测试入口

`TestGame.Get/Set` 按私有字段名访问 Game，`Call` 按方法名调用。还有测试直接使用反射。迁出成员的票负责迁移测试调用方，保留原输入和业务断言。优先调用现有生产入口，或由测试夹具从真实组件持有者取得状态。生产代码无需留一份旧字段或仅为反射准备转发。开工时对该票实际搬动的成员再查一次 `TestGame` 和直接反射调用方，然后跑下表对应测试及全量门禁。

| 票 | 当前反射调用方 | 随票迁移与保留的验证 |
| --- | --- | --- |
| C2 | `LentoShopTests` 向 `_textures` 加一张 NPC 的试验贴图。 | 从资源组件取得同一个 TextureCache。保留点 NPC 后打开商店或对话的测试。 |
| C3 | `WorldRatesWindowTests` 装 `_net/_server` 并调用 `PumpNet`。`DropWiringTests` 直接装 `_net`。`EventRouterTests` 读 `_events/NetEvents`。 | 夹具接入新的网络持有者，再从生产入口取消息。保留房主写盘、加入者只读、断线接管、掉落收发和协议覆盖。路由字段跟实际归属走。若本票保留应用路由在 Game，其反射引用也留到迁出它的票处理。 |
| C4 | `TestGame.Loaded` 写 `_save/_slot`。`DropWiringTests` 和 `EquipTraceClientTests` 另有直接写入。`WorldRatesWindowTests`、`SettingsWindowTests` 指向临时 `_settingsPath`。 | 夹具给角色会话装入同一份存档和槽位。临时设置目录走该票的数据入口。保留既有测试的小场景，也保留设置和装备操作断言。完整会话单独走第 7 节。 |
| C5 | `WorldRatesWindowTests` 读 `_localWorld`、设置 `_mapId`，`InnerAbilityGameTests` 和 `DropWiringTests`、`EquipTraceClientTests` 也设地图。`LentoShopTests` 向 `_npcArts` 加 NPC。 | 通过世界组件准备相同地图和 NPC，保留断线恢复倍率、技能有本机裁判、掉落与商店行为的断言。 |
| C6 | `EventRouterTests` 和 `InnerAbilityGameTests` 取 `_fighter`，后者也反射调用 `TryPayWzSkill`、`CastTimedBuff`、`ToggleSkill`。 | 通过战斗组件或仍在原处的施法入口检查相同路径。保留冷却扣减到底为 0，以及原有主动、Buff、开关技能的冷却断言。 |
| C8 | `EnhanceFullWindowTests`、`LentoShopTests`、`EquipTraceTransferTests` 反射建立 `FrameInput`；设置与装备测试读 UI 场景或窗口状态。 | 迁入同一生产帧入口的固定输入，或从新 HUD 持有者取得需验证的状态。保留强化时输入拦截、黑场递减、NPC 点选和装备操作的原断言。 |

[TestGame](../MushTown.Client.Tests/TestGame.cs) · [商店](../MushTown.Client.Tests/LentoShopTests.cs) · [倍率](../MushTown.Client.Tests/WorldRatesWindowTests.cs) · [掉落](../MushTown.Client.Tests/DropWiringTests.cs) · [装备](../MushTown.Client.Tests/EquipTraceClientTests.cs) · [路由](../MushTown.Client.Tests/EventRouterTests.cs) · [内在能力](../MushTown.Client.Tests/InnerAbilityGameTests.cs)

### C1 首票的文件和回退

- `Screens/MenuLoading.cs` 增加一个加载组件。它持有背景组表、当前组、累计时间、动画帧和进度。拟把计算放在组件，`DrawLoading` 本票仍留在 Game 并读组件状态。保留 400 ms、空批次 100%、背景动画循环和原尺寸。Game 的 `UpdateLoading` 清 hover，传 `dtMs` 与 `BatchDone/BatchTotal`。就绪时从原位置调用 `FinishEnterGame`。
- `Game/MushTownGame.cs` 在构造阶段挂组件。初始化仍在原位置读取组表。确认 `Screens/Menu.cs` 的 `UpdateMenu` 仍只在 Loading 分支调用更新。切到 Game 的调用点仍在 `FinishEnterGame`。
- `Game/GameSession.cs` 让 `StartGame` 选组并重置加载状态。它继续加载首帧、提交背景余帧，准备并提交真实进图批次。`_pendingMode` 留在会话。`FinishEnterGame` 在原位置释放纹理、Forget，并清组件当前组。此票不移动网络和贴图的所有权。
- `Game/GameShotScreen.cs` 给组件指定摆拍组和帧。保留文件名中较长组名优先、`_f<n>` 的上界、进度 53%。摆拍只赋值，正常时间和批次仍由实机入口推进。
- 拟新增 `MushTown.Client.Tests/LoadingScreenTests.cs`。用小组表、固定时间和批次计数检查真实完成规则。先在现有调用点用小的纯计算入口锁定规则，再迁入组件，用同一组断言确认。用 `399+1` ms、上传数未达总数、空批次、末帧回绕、下一次入场清状态、摆拍覆写等输入。用最小完成回调核对一次就绪后的调用；实际会话的资源与网络断言放 C4。测试不要求启动图形设备。

C1 估时为核对基线 1.5 小时、迁移 2.5 小时、无头测试与图片对照 1.5 小时、审查和修订 1.5 小时。验收可直接跑 `dotnet test MushTown.Client.Tests --filter FullyQualifiedName~LoadingScreenTests`。C1 保持存档、协议、布局、命令和资产格式，同一提交可单独回退。已落地的后续票若依赖 C1，要先回退依赖者。

## 7. 共同门禁和黄金 tick 的替代方案

旧服务端黄金 tick 已由 `c25550b` 按 2026-12-01 的决定删除。删除项是 `MushTown.Tests/FirePoisonGoldenTickTests.cs` 和 `MushTown.Tests/Golden/fire-poison-tick.txt`。当前没有旧命令可跑。提议用**固定输入下的阶段顺序和结果断言**作为客户端重构的替代门禁。它需要本票验收。

**阶段验证**。每票先锁定要迁的现有调用点和结果，再让同一断言跟着它迁移。用固定 `GameTime`、`KeyboardState`、`MouseState`、临时存档和本地网络。优先直接调用现有方法。缺观察点时只加该票需要的窄入口，让生产入口也走同一个方法。网络测试按实际业务事件同步，避免用固定睡眠等待。记录事件顺序、次数和离散状态。时钟预算测试给定上一帧忙时，避免比对墙钟。截图里看不到的路径按下面补齐。

| 场景 | 固定输入与断言 |
| --- | --- |
| C1 Loading | 固定 `dtMs` 和批次计数。断言尚未满 400 ms 或批次未上传完时不请求进图，恰好满足时请求完成。验证进度、动画帧、下次入场重置。截图另见下一段。 |
| C2 实际加载 | 由无头小图形宿主调用生产 `AssetLoader`。固定一张临时图片，检查等待上传时批次仍未完成，主线程 Pump 后完成，释放后可重排。图形设备不可用时明确记录该门禁未验收。 |
| C3–C5 会话、网络和换图 | 局部逻辑用现有 TestGame 和 Loopback。真实写盘、入场、退出和整帧 State 由下文的非截图宿主验证。坏地图读失败后仍指向原地图。跨图传送门令正常帧发送新图和落脚点。 |
| C6–C8 普通帧、Esc、现金商店 | 普通帧核对 HUD 在移动和攻击前，世界树和技能时钟各推进一次，移动后才发出 State。有层或无层的 Esc 都跳过轮询、HUD、世界和 `PumpNet`；关已连接的现金商店时，另验关闭回调立即发一次 State。商店保持打开的帧照常收社交、丢地图事件，本机世界只推进一次且不带玩家。开启强化演出的点击会拦住同帧角色输入。 |
| C9 截图与绘制 | 验证截图路径只作摆拍、绘制和保存，不进入普通 Update，出图分辨率固定 1366×768。另测等比例放大与鼠标坐标换算。 |

### 两种无头测试入口

**局部逻辑继续用 `TestGame.Loaded`。** 它用非空的截图路径，只载部分数据表和空角色素材。`SaveChara` 会早退，`StartGame` 缺少实机加载器，换临时存档也不会改变这两点。已有的 `DisconnectedGuestReloadsLocalRatesWithoutChangingVolume` 只直接驱动 `PumpNet` 的独立断线分支，可作为 C3 的样例。[现有断线测试](../MushTown.Client.Tests/WorldRatesWindowTests.cs)

**C4 增加非截图测试宿主。** 建议在 `MushTown.Client.Tests` 新增 `LiveSessionTests`，用一个只供测试的 `MushTownGame` 子类。实现步骤如下。

1. 用 `new ShotOptions()`，让 `Path` 为 null。菜单组以不开房、不加入构造，直达组再单独传 host 或 join。C4 给内部构造入口一个临时数据目录，`InitializeMenu` 和 `LoadAudio` 从那里取 `saves.json` 与 `settings.json`。正常入口继续用素材旁的 `data/`。测试先用 `SaveStore.Save` 写一名角色、地图和坐标，再由生产 `SaveStore.Load` 打开。测试选本机已导出的有效地图，角色按实际档案内容加载。宿主串行构造，沿用现有测试在构造前清空 `UiWindow.List` 的做法。托管服务端仍从素材旁读取倍率，本票的会话测试不触发服务端倍率写入。
2. 子类保留基类 `Initialize`、`LoadContent`。只调用一次继承的 `RunOneFrame` 建立真实 GraphicsDevice、back buffer 和 `AssetLoader`。测试子类覆盖自动进入的 `Update`、`Draw`，在这一步不采系统键鼠或推进游戏。随后由测试直接驱动目标入口。整个过程不用 `Game.Run`、`--show` 或截图模式。
3. 菜单入场用实际 `StartGame` 选中临时存档的角色，连接本机服务。在 Game 主线程观察它建立的真实批次。`UpdateLoading` 可按给定毫秒数单步调用。先不 Pump，确认未上传的批次不能完成。再调用生产 `PerfPump`，按 `BatchDone/BatchTotal` 等待上传，设超时。固定累计时间到 400 ms，再走实际 `FinishEnterGame`。空批次和精确边界由 C1 的固定计数单测补齐。测试不写假批次结果来跳过加载。
4. 要验整帧，C4 从真实 `Update` 抽出一个共享的内部帧入口，传 `GameTime` 和读取键鼠的函数。正常入口传 `Keyboard.GetState`、`Mouse.GetState`，测试传固定值。菜单的 `UpdateMenu`、游戏的 `UpdateInput`、`FinishEnterGame` 与 `ToChars` 的边沿采样仍在现有时点调用读函数。帧入口保留 `PerfPump`、早退、HUD、世界和网络的原顺序。C5 在真实跨图传送门落脚区先给空按键，再给 Up 的按下边沿。让传送门和落位由正常帧完成，从本地对端收到的 State 核对同帧的新地图和坐标。
5. 选角失败另测。从非截图宿主进入 `EnterChars(null)`，选中临时存档中的角色，保持确认弹窗关闭。测试先用 `TcpListener(IPAddress.Any, Net.Port)` 设置 `ExclusiveAddressUse = true` 并启动，持有游戏开房使用的 TCP 端口。送一次无按键帧，再通过第 4 步的入口送 Enter 按下边沿。走 `UpdateMenu → UpdateChars → StartGame`，真实的 `GameServer.Start` 绑定失败，由 `StartNet` 转成 `IOException`。断言 `UpdateChars` 返回后仍在 `Chars`，选角场景已重建，场景里的错误文字绑定能读到端口被占用的提示，连接与主机均为空。停止测试监听，再送释放和新按下的 Enter，断言同一角色能进入 `Loading` 并完成加载。用 `finally` 收尾测试监听和会话。直调 `StartGame` 的第 3 步用于成功场景；选角恢复以本步骤为准。CLI 启动失败和缺文件分别检查原有报错出口，不当成选角可恢复失败。
6. 退回选角调用生产 `ToChars`，用 `SaveStore.Load` 重新读临时文件，检查地图和坐标。正常退出可把现有 `Exiting` 处理提成有名的方法。测试调用这一同一处理入口，检查它保存并释放连接，随后由 `using` 清理宿主。测试不把直接 `Dispose` 当作已触发 `Exiting` 的证据。运行中 fatal 若做执行验证，单开子进程执行同一个回调，核对崩溃文件和退出码 1，不在测试进程调用 `Environment.Exit`。

这些是实施时拟增的入口。C4 验收可执行 `dotnet test MushTown.Client.Tests --filter FullyQualifiedName~LiveSessionTests`，C5、C8 复用宿主扩展各自的固定帧用例。带真实主机的测试串行使用 `Net.Port`，用 `finally` 释放本地连接。素材或图形设备缺失时，记录该门禁未验收。继续用 `--shot` 单独验 Draw。[Game 入口](../MushTown.Client/Game/MushTownGame.cs) · [会话](../MushTown.Client/Game/GameSession.cs) · [菜单入口](../MushTown.Client/Screens/Menu.cs)

### 构建和图片对照

旧版和新版各在自己的干净 checkout 构建。Game 的 `FindAssetsDir` 从每个 exe 的 `AppContext.BaseDirectory` 向上找第一个 `assets`。布局读它旁边的 `layouts`。当前工作目录不能改变这个查找结果。在有同一份素材和布局的仓库根目录，先建 `logs/<票号>/` 并放入本票的 `shots.txt`。把两份完整客户端构建目录分别复制到票日志下的新目录。保留 exe 同级的 DLL、运行时配置和其它运行文件。运行前从两份 exe 目录实际向上查找，确认第一个 `assets` 与它旁边的 `layouts` 都指向这份仓库。发现更近的目录或素材缺少时，先纠正路径再采图。

```powershell
dotnet build MushTown.sln
dotnet test MushTown.sln
dotnet format MushTown.sln --exclude WzComparerR2 --verify-no-changes
git diff --check

$ErrorActionPreference = 'Stop'
$ticketLog = (Resolve-Path 'logs/<票号>').Path
$oldBuild = '<旧版 checkout 的 MushTown.Client/bin/Debug/net10.0-windows>'
$newBuild = '<新版 checkout 的 MushTown.Client/bin/Debug/net10.0-windows>'
$stage = Join-Path $ticketLog ('client-bins-' + [Guid]::NewGuid())
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item -LiteralPath $oldBuild -Destination (Join-Path $stage 'before') -Recurse
Copy-Item -LiteralPath $newBuild -Destination (Join-Path $stage 'after') -Recurse
$oldExe = Join-Path $stage 'before/MushTown.Client.exe'
$newExe = Join-Path $stage 'after/MushTown.Client.exe'
$assets = (Resolve-Path 'assets').Path
$layouts = (Resolve-Path 'layouts').Path
foreach ($exe in $oldExe, $newExe) {
    $dir = (Get-Item -LiteralPath $exe).Directory
    while ($dir -and !(Test-Path -LiteralPath (Join-Path $dir.FullName 'assets') -PathType Container)) {
        $dir = $dir.Parent
    }
    if (!$dir -or (Join-Path $dir.FullName 'assets') -ne $assets -or
        (Join-Path $dir.FullName 'layouts') -ne $layouts) {
        throw "素材或布局路径不符：$exe"
    }
    "$exe -> $assets ; $layouts"
}

python scripts/shot-batch.py -j 1 "$ticketLog/shots.txt" $oldExe "$ticketLog/before"
python scripts/shot-batch.py -j 1 "$ticketLog/shots.txt" $newExe "$ticketLog/after"
python scripts/shot-compare.py "$ticketLog/before" "$ticketLog/after"
```

保留改动前的产物，先用同一个旧版跑两次确认图片稳定。两次分别存目录，运行同一个对比脚本。旧新版对照使用相同参数。把命令、素材路径、退出码和对照留在票日志。查看 `times.txt`，成功画面要求退出 0 且存在 1366×768 PNG。对不稳定的摆拍改用固定输入。对比脚本会同时比较 RGBA 和文件字节，报告要标清两种差异。

C1 的 `shots.txt` 各写一行 `loading --screen loading` 与 `loading_2512_1_f8 --screen loading`。该动画组本机有 16 帧。其它机器先看 `assets/ui/loadbg/sets.json`，可换成实际存在的动画组，同组前后对照保持同名同帧。两脚本用 Python。对比脚本还用 Pillow。现有 `scripts/shot-suite.txt` 有地图和技能的参数，可按每票范围选用。[素材搜索](../MushTown.Client/Game/MushTownGame.cs) · [批量截图](../scripts/shot-batch.py) · [对比脚本](../scripts/shot-compare.py) · [截图用例](../scripts/shot-suite.txt) · [TestGame](../MushTown.Client.Tests/TestGame.cs)

C9 用新目录直接运行两个 exe，保留无头默认设置。批处理只出 PNG。

```powershell
foreach ($exe in $oldExe, $newExe) {
    $out = Join-Path $ticketLog ('formats-' + [Guid]::NewGuid())
    New-Item -ItemType Directory -Path $out | Out-Null
    foreach ($extension in 'jpg', 'jpeg') {
        $jpeg = Join-Path $out "loading.$extension"
        $shotArgs = @('--shot', ('"{0}"' -f $jpeg), '--screen', 'loading')
        $jpegLog = Join-Path $out "$extension.log"
        $process = Start-Process -FilePath $exe -ArgumentList $shotArgs -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $jpegLog
        if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $jpeg -PathType Leaf)) {
            throw "JPEG 摆拍失败：$exe"
        }
        python -c "from PIL import Image; import sys; im = Image.open(sys.argv[1]); im.load(); assert im.format == 'JPEG' and im.size == (1366, 768)" $jpeg
        if ($LASTEXITCODE -ne 0) { throw "JPEG 格式或尺寸不符：$jpeg" }
    }
    $bad = Join-Path $out 'loading.bmp'
    $badLog = Join-Path $out 'bmp.log'
    $shotArgs = @('--shot', ('"{0}"' -f $bad), '--screen', 'loading')
    $process = Start-Process -FilePath $exe -ArgumentList $shotArgs -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $badLog
    if ($process.ExitCode -ne 1 -or (Test-Path -LiteralPath $bad) -or
        !(Select-String -LiteralPath $badLog -SimpleMatch 'usage: MushTown.Client' -Quiet)) {
        throw "错误扩展名行为不符：$exe"
    }
}
```

预期 `.jpg` 和 `.jpeg` 退出 0，生成可读取的 1366×768 JPEG。`.bmp` 在 `Program` 参数检查时退出 1，显示用法且不生成文件。[扩展名校验](../MushTown.Client/Core/Program.cs)

## 8. 待用户决定

| 决定 | 提议 |
| --- | --- |
| 组件调度 | 同意用 Game 显式调用流程根中的组件，还是合并成自动遍历。建议显式调用，保留现有 Update、现金商店、截图早退和两棵树的顺序。 |
| 黄金 tick 替代门禁 | 同意用固定输入、阶段顺序和结果断言。建议只提交短断言，原始记录放各票日志。若要提交可读的参考序列，需要确定要存哪些帧和谁维护。 |
| 停机与重复实例 | 组件化本轮先按原入口释放。若要覆盖全部缓存、监听、后台线程退出或同进程多 Game，建议另开票，单独定失败和取消测试。 |
| 窗口边界 | 建议沿用 `UiWindow.List` 当前的单实例环境、`SceneManager` 和 Shared 树。窗口实例隔离和大规模换目录以后再决定。 |
| 实施顺序 | 先做 C1。建议按表拆分战斗准备和姿势收尾，单独验收，再动 HUD 和最终绘制。 |

## 9. 风险与依据

- **错误地推进两次。** 新组件若也挂入世界树，又被 Game 调一次，会增加时钟或重复回收。用帧级次数断言盖住普通世界、商店和 Esc 分支。
- **切换顺序改变。** 发 State 太早会发旧图，先处理伤害会盖掉任务同步。同一帧从不同入口切屏也会吃掉输入。用 C3–C5 和 C8 的顺序断言检查。
- **资源线程或寿命改变。** `Forget` 保留旧排队项。`Stop` 不等线程，可能仍有工作。GPU 上传异常也可能让槽尚未归还。C2 保持原错误出口，专门验缓存、解码报错及重复入场。全面停机由用户另定。
- **证据断层。** 同一张 PNG 稳定只说明该摆拍可对比。帧输入、网络、存档、异步资源要走各自的补充验证。C1 和 C2 的验收分别覆盖完成规则和真实加载。

原架构决定见 T-20261129211810。已完成的前置是 S2（T-20261129214156）、R9（T-20261129214146）、R10（T-20261129214147）。它们分别提供帧分段、技能视图与摆拍入口。本文以 `e6241d8` 的源码为准。设计依据是旧架构调研 `.dsh/research/skill-component-design.md` 第 8、9、10.3 节，以及法正初稿 `.dsh/research/client-component-design.md`。
