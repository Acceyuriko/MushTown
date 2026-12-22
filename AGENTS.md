# MushTown 项目约定

只写全局约定（~/.dsh/AGENTS.md）之外、本项目特有的规则。
大头细节在 `.dsh/memory.md`，完整计划在 `plans/`，动手前先读。

## 架构设计
- 仿照 Unity 的 **Object-Component** 实现，编写和审查时需注意，代码**必须符合 Unity 架构要求**，不得有散乱的全局代码。
- 每个技能一个主文件，放 `MushTown.Shared/Skills/<职业>/`，用 `[Skill(id, 职业, Page=, Slot=)]` 登记（自动发现，没有总表）；技能页由注册表给出（`JobSkills.Pages`），不要再在别处写技能列表。该技能的导出说明、摆拍说明、「未核实」项写在这个文件的头注释里，不写进 `Program.cs` 头注释（那里只留通用规则）。加技能先加这个文件。

## 伤害计算
- 判定规则：**没有明说「最终伤害」的伤害加成，一律算「伤害」，进 damage 桶（`extraDmgPct`，加算）。只有明说「最终伤害」的，才是独立乘区（`extraFinalPct`）。**
- 例：法师 Link「Empirical Knowledge」每层 +5% 伤害就是加在 damage 上；它每层 +5% 无视防御是单独的每击 IED（`extraIedPct`）。

## 工作节奏

- 按 6 到 8 小时工作量切块：一个 ticket 6 到 8 小时；超过 8 小时就拆，不足 6 小时的改动不单独做，攒到同一批。范围以 `plans/` 里的周表为准。
- 每个 ticket 结束必须达到验收标准（能跑、能看）；达不到就把下一个题砍半挪过来，不许烂尾。
- **一个 ticket 做完就停下等用户验收**，不要顺手做下一个。
- **每个 ticket 先走 review-loop，收敛后才能提交；提交后再呈递验收。**
- 每个 ticket 一个 git commit；债不跨 ticket。
- 开发的验收和调试截图放 `logs/<ticket 编号>/`，每个 ticket 一个文件夹（便于查找和清理）。

## 红线

- `assets/` `data/` `logs/` 永远不进 git（游戏素材是 Nexon 版权，仓库只放工具和文档）。
- 单 exe 双身份（本机开房 / 加入主机）：Server 是被客户端托管的类库，不写 Console 输出、不碰 UI，日志走回调写滚动文件。
- `WzComparerR2/` 是 git 子模块，锁定 commit；要改解析器先 fork，不要就地大改。
- 客户端**内部固定按 1366×768 渲染**（GameWidth/GameHeight），再整幅按比例放大到无边框全屏；不是扩大相机范围。窗口尺寸变化要跟着当前屏幕重新适配。`--shot` 存的图不经过放大，永远是 1366×768（任何屏幕都一样），文件像素 = 游戏像素；按扩展名存格式：`.jpg`/`.jpeg` 是 JPEG（验收图用它；细节多的整屏图约 500~600 KB，比 png 小两倍多），`.png` 是无损 PNG（要逐像素证据时用），别的扩展名报错。
- 界面的定位数字、盒子尺寸、字号都放 `layouts/*.json`（菜单/选角/选职业/创建角色/HUD 各一个），不要写死在代码里；Debug 版存盘即热重载，Release 版只在启动时读一次。

## 项目技能

- 项目技能放在 `.agents/skills/`（`crop`、`wz-find`），进 git。Claude Code 只扫描 `.claude/skills/`，所以要让 Claude 识别，需要在本机建一条目录符号链接 `.claude/skills` → `.agents/skills`（整个目录一条，不是每个技能一条）。`.claude/` 在 `.gitignore` 里，链接不进 git，每台机器自己建一次，建好后重开会话，技能列表里会出现 `crop`、`wz-find`。
- Windows 建链接要开发者模式或管理员，在仓库根目录用 PowerShell：

```powershell
New-Item -ItemType Directory -Path .claude -Force
New-Item -ItemType SymbolicLink -Path .claude\skills -Target ..\.agents\skills
```

## 常用命令

命令都在仓库根目录下运行（`assets/`、`logs/` 等相对路径都按当前目录解析）。

```sh
dotnet build MushTown.sln                                  # 全量编译
pwsh scripts/test.ps1                                      # 编译并跑全部测试（省内存：两个测试工程先后跑、完整启动的测试类各占一个进程、不留编译进程）
dotnet test MushTown.sln                                   # 跑单元测试（两个工程可能同时跑，客户端测试一个进程占几 GB）
dotnet format MushTown.sln --exclude WzComparerR2          # 格式化（必须带排除：sln 含锁定的子模块工程）
dotnet run --project MushTown.Exporter -- smoke [Data路径]   # WzLib 冒烟测试
dotnet run --project MushTown.Exporter -- dump [路径] [深度]  # 看 Base 树的节点结构（缺路径=整棵树）
dotnet run --project MushTown.Exporter -- catdump <分类> <路径> [深度]  # 看分类 wz 的节点
dotnet run --project MushTown.Exporter -- cat <分类> <路径>  # 打印长字符串节点全文
dotnet run --project MushTown.Exporter -- raw <分类> <路径> <输出>  # 保存 raw 节点字节
dotnet run --project MushTown.Exporter -- spine <skel 文件> [bone]  # 看 .skel 的骨骼、槽位、时间轴
dotnet run --project MushTown.Exporter -- spinebake [id|all]  # 烘焙职业 Spine 到 assets/spine/（缺 id=全烘焙）
dotnet run --project MushTown.Exporter -- export [Data路径] [输出目录]  # 导出 assets/；拉到哪些改动后必须重跑哪条导出命令，看 `MushTown.Exporter/Core/Program.cs` 顶部的注释；某个技能的导出说明（导出哪些节点、何时重跑）在它自己的文件头 `MushTown.Shared/Skills/<职业>/<技能>.cs`
dotnet run --project MushTown.Exporter -- vcore [输出目录]  # 只导出 V Matrix 节点表 assets/vmatrix.json（规则在 `MushTown.Shared/Data/VMatrix.cs`）
dotnet run --project MushTown.Exporter -- sound [输出目录]  # 只导出声音（音效 + 每张图的 bgm + 登录曲）；何时重跑见上面那条的注释
dotnet run --project MushTown.Exporter -- panel <inventory|equip|stat|skill|passive|quest|map|keys|menu|quickmenu|chat|shop|buff|guide|party|cashshop|death|damageskin|vmatrix|arc|petset|boss> [输出目录]  # 只导出一个面板的美术（vmatrix = V Matrix 窗口美术 + 节点图标，arc = ARC 装备窗口美术 + 神秘球图标，petset = 三个宠物套装的 Buff 图标 + 套名）；何时重跑、passive 的特例见同一处注释
dotnet run --project MushTown.Exporter -- find <节点名> [分类]  # 按名字定位 WZ 节点（带分类就在该分类里找，名字可以只写一部分）
dotnet run --project MushTown.Exporter -- questscan <npcid> [<npcid>...]  # 列出起止于这些 NPC 的任务
dotnet run --project MushTown.Exporter -- pick item <分类目录> <前缀>  # 列出该目录下的 img id + 名字 + 动作
dotnet run --project MushTown.Exporter -- pick hair <输出png> <id,id,...>  # 每个发型一张的对照图（选默认发型用）
dotnet run --project MushTown.Client                        # 打开游戏窗口（存档菜单）
dotnet run --project MushTown.Client -- --host               # 开房（无存档直跳）
dotnet run --project MushTown.Client -- --join <ip>           # 加入主机
dotnet run --project MushTown.Client -- --shot logs/x.jpg [--screen <名字>] [选项]  # 截图后退出（验收用），默认无头；选项、摆拍说明、加删选项要同步的文件，看 `MushTown.Client/Core/Program.cs` 顶部注释和 usage；某个技能的摆拍说明（`--flyms` 取多少看到什么）在它自己的文件头 `MushTown.Shared/Skills/<职业>/<技能>.cs`
git clone --recurse-submodules <仓库>                       # 克隆要带子模块
```
