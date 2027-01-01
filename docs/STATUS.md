# 进度

## 当前主线

v0.3.1 已发布（2026-12-28）：角色资料支持部队简写，角色卡片资料改为带标签三行展示并为服务器加 Home World 图标，更新状态文案去掉重复版本与句末句号。v0.3.0 界面整体改版，新增原版与暖纸两套配色和角色资料，统计页与代理设置重新整理，修复启动白框闪烁与筛选刷新。v0.2.1 修输入框 Ctrl+V 被吞、服务器框粘贴覆盖角色名。v0.2.0 每艘艇可退出统计、艇顺序拖动跟手、状态提示改浮层。v0.1.20 界面说明精简、记入账按钮改强调色。v0.1.19 月均年均分成期望与实际两套口径。v0.1.18 新增手动添加记录，识别漏了可手工补录。v0.1.17 加了月均年均可信口径，v0.1.16 收了全库审查的数据安全项。识别、计价、备份、自动更新与多语言都可日常用。技术方案与后续事项在 `PLAN.md`（第 11 节是下一步），工程细则在 `ENGINEERING.md`，发布流程在 `../RELEASE.md`。

近期工作重心：v0.3.1 已发布并进入日常维护；手动添加功能收尾（识别漏数据时的补录通道），以及等真实收艇样本反馈补词表。发布说明已按新标准重建（见 STATUS-029）。

## STATUS-064：界面评审修改原型三版（2026-12-28）

- 基于 unslop-dashboard 评审的 10 项问题，并行产出三套修改方向并放入同一看板分组 `prototypes/04-界面评审方案/`：A 收敛修补（保留现有结构与 7 张设置卡，只修边距、对比度、主次、重复标题与图标）、B 任务分组（截图记账保留唯一主入口，手动添加独立，设置合并 4 组，潜艇空行折叠）、C 紧凑数据优先（表格化结果与金额加粗右对齐，紧凑行高，设置压缩为 4 张卡）。
- 每版在同一张 1200 宽评审板内包含 4 个区块：收艇记账主窗口、收艇记录与角色管理、设置与代理设置、手动添加记录窗口；沿用默认白灰蓝配色与现有控件体系。
- 设计源 `design/variants/review-minimal-{A,B,C}.html` 三版 `design.mjs validate` 均 0 errors / 0 warnings；导出到 `prototypes/04-界面评审方案/` 并渲染截图检查（A 1200×1784、B 1200×1632、C 1200×1392），看板 5181 已识别新分组。
- 本轮只出原型，不改应用源码；等用户选定方向或组合后再实施。

## STATUS-063：v0.3.1 发布（2026-12-28）

- 版本号 0.3.0 → 0.3.1，发布说明 `docs/release-notes/v0.3.1.md`（新功能两条、改进两条、兼容与验证）。
- 合并 review：补 `RosterEditorTests.ChangingOnlyTheFreeCompanyTagStillSaves`，README 角色页截图 `docs/ui-characters.png` 更新为含部队简写「拂晓 «oops!»」的当前界面；构建 0 警告 0 错误，测试 Domain 233、Desktop 109 全过，RenderProbe 通过。
- 产物 `FFXIVSubmarineLedger-0.3.1.zip` 61,915,865 字节（约 59 MB），SHA-256 `4b1bcc7f7d55571dd05f304e5c0cca282065da6ed66d1216823620082897695a`，源码提交 `33544b0`，tag `v0.3.1`（指向补源码提交后的 `635a98f`）。
- 发布门禁：`check_style.py docs/release-notes/` 25 篇 0 issue；`verify_release_notes.py --tag v0.3.1` 通过；`tools/verify-release.ps1` 通过；Release 上传 zip 与 `.zip.sha256` 两个资产，无显示标签，校验值一致。

## STATUS-062：角色资料新增部队简写（2026-12-28）

- 按采纳原型 A2 实现：`Character` / `CharacterProfile` 新增 `FreeCompanyTag`（存原始文字，展示时自动补 `«»`）；SQLite `characters` 表新增 `free_company_tag` 列并由 `EnsureColumn` 给旧库补列，备份 `BackupCharacter`、`SqliteBackupStore`、`BackupService` 与 `RosterEditor` 的增改校验同步贯通。
- 展示态部队行显示「部队名 «简写»」（同字号灰色、间距 4；仅填简写时只显示 «简写»，未填不显示）；添加与编辑的部队行拆成部队名文本框 + 固定宽 150px 简写输入框，日文补齐 `characters.freeCompanyTagPlaceholder`；仅填简写也算已填一项部队资料。
- 测试：Domain 232、Desktop 109 全过（新增旧表补列、备份往返、仅简写展示、简写输入框可见断言）；RenderProbe 核对角色页；测试版重新打包到 `artifacts/ui-test`。

## STATUS-061：部队简写原型改放部队名后（2026-12-28）

- 按反馈调整原型：新增 `design/variants/char-fc-tag2-A.html` 与 `prototypes/03-部队简写/A2-部队名后简写.html`，展示态把 `«oops!»` 从角色名旁移到「部队」行部队名后（`Berry Paradise «oops!»`，同字号灰色，间距 4），未填简写时不显示；添加/编辑的部队名与固定宽 150px 简写输入框保持不变。
- 看板 5181 已刷新，等确认后再改数据模型、SQLite、备份与界面。

## STATUS-060：部队简写原型三版（2026-12-28）

- 原型：新增 `design/variants/char-fc-tag-{A,B,C}.html` 与 `prototypes/03-部队简写/` 三版（A 同色同号 / B 灰字同号 / C 灰字小号），展示态在角色名后按游戏格式加 `«简写»`（未填不显示），添加与编辑的「部队」行拆成部队名与 150px 固定宽简写输入框。
- 三版 `design.mjs validate` 均 0 errors / 0 warnings，看板 5181 已刷新（分组「03-部队简写」），等用户选稿后再改数据模型、SQLite、备份与界面。

## STATUS-059：更新状态去掉重复版本与句末句号（2026-12-28）

- 设置页「已是最新版本」状态改为简洁单行文案：`settings.upToDate` 简中去掉 `（{0}）` 与句号，改为「已是最新版本」；日文同步改为「最新です」。`SettingsPageViewModel.ShowResult` 的 `UpToDate` 分支由 `Loc.Format` 改为 `Loc.Get`，不再传入当前版本。
- 新增 `UpdateStatusTextTests`（串行本地化集合）验证中/日文检查更新后状态分别为「已是最新版本」「最新です」，不含版本号与句末句号。测试：Domain 231、Desktop 108 全过。

## STATUS-058：角色展示态三行标签与服务器 Home World 图标（2026-12-28）

- 采纳看板方案 B（`prototypes/02-部队名位置/B-三行标签.html`）：展示态不再把部队名与房屋拼在同一行，改为部队 / 房屋 / 公寓三行，每行左侧小号灰标签（本地化 `characters.profileFreeCompany` / `profileHouse` / `profileApartment`，标签列宽 44、间距 8）与右侧值同列对齐；只显示已填行，空资料不显示，动作按钮跨三行。`CharacterRowViewModel` 以 `ProfileFreeCompany` / `ProfileHouse` / `ProfileApartment` 与对应 `HasProfile*` 替换 `ProfileLine1/2`。
- 服务器名前新增官方 Lodestone Home World 图标：取 `FFXIV Lodestone` webfont 的 `home-world`（`U+EA05`）SVG 字形转成 Avalonia `Path` 矢量路径，未解析游戏 DAT；实际按原型定稿 14×12、`MutedBrush` 填色加同色描边 `1.118`，外圈加粗、门形横向收窄 75%。
- 测试：Domain 231、Desktop 107 全过（新增同名部队/房屋分行断言、展示态三行标签与图标可见断言、编辑态隐藏断言）；RenderProbe 核对角色页，README 角色页截图同步。

## STATUS-057：v0.3.0 发布（2026-12-27）

- 版本号 0.2.1 → 0.3.0，发布说明 `docs/release-notes/v0.3.0.md`（新功能两条、改进四条、问题修复四条、兼容与验证、构建信息四项）。
- 产物 `FFXIVSubmarineLedger-0.3.0.zip` 61,914,422 字节（约 59 MB），SHA-256 `ea4222908f032c87897981957f7a386d9c6d3f87b1d9abf7d2826c6c48d06901`，源码提交 `fb5b793`，tag `v0.3.0`（指向补源码提交后的 `208dc47`）。
- 发布门禁：`check_style.py docs/release-notes/` 24 篇 0 issue（同次修正 v0.1.9、v0.1.16 两处长句）；`verify_release_notes.py --tag v0.3.0` 通过；`tools/verify-release.ps1` 通过；Release 上传 zip 与 `.zip.sha256` 两个资产，无显示标签，校验值一致。

## STATUS-056：发布前全量评审修复（2026-12-27）

- 补回角色页确认按钮与潜艇无障碍名刷新：`CharacterRowViewModel` 的 `IsPendingDelete` / `IsPendingSaveConfirm` 通知 `DeleteLabel` / `SaveLabel`，`Relocalize()` 补 `ToggleLabel` / `SaveLabel` / `DeleteLabel` 与每艘潜艇 `CountedName`，`CharacterManagerViewModel.Relocalize()` 刷新添加区潜艇槽占位。
- 角色资料展示态网格由四列改三列 `Auto,*,Auto`，资料两行占星号列并开启略缩与完整提示；编辑折叠条摘要绑定 `ProfileCountLabel`，按当前编辑字段计算已填项数量。
- 设置页切语言时重建 `ThemeOptions`、`ProxyOptions`、`ProtocolOptions`，原地保留主题、代理模式和协议选择且不触发保存；`MainWindowViewModel` 切语言时重算启动更新提示。
- 备份导入在交给存储前逐条用 `CharacterProfile.Normalized` 校验角色资料，非法房区或越界区号/号数整份拒绝，旧备份缺省字段仍按空值接受。
- 新建角色与首批艇改为单事务：`RosterEditor.AddAsync` 调 `ISubmarineRepository.AddRosterAsync`，`SqliteSubmarineRepository` 同事务插入角色与按顺序编号的艇；实库触发器测试验证艇插入失败时角色回滚。
- 启动显形失败处理：cloak 解除失败且确已 cloak 时重试一次；未 cloak 或解除成功才置 `Program.MainWindowVisible` 并发起启动更新检查，失败单独写日志。
- 测试：Domain 231、Desktop 106 全过（补备份非法资料/旧备份、设置页切语言保留选择、新增事务回滚与顺序、确认文案通知断言）；README 界面截图按当前默认配色重出为收艇记账 / 角色管理 / 收益统计三张，移除旧网格识别预览图。

## STATUS-055：DWM cloak 修启动闪烁，首帧后再显形（2026-12-27）

- 三路启动 review 结论：`Show()` 后才加 `WS_EX_LAYERED`/alpha 0 存在白框竞态；`Reveal` 移除分层样式并 `SWP_FRAMECHANGED` 会触发一次 DWM 重合成；固定 300ms 与真实首帧无关；`OnOpened` 修改装饰/位置以及启动更新检查的迟来侧栏提示也会带来可见变化。
- `WindowReveal` 改为 DWM cloak：`Show()` 前对顶层 HWND 设 `DWMWA_CLOAK=1`，`Show()` 后用 `TopLevel.RequestAnimationFrame` 等两次渲染回调（2 秒超时兜底），再设 `DWMWA_CLOAK=0` 显形；不再切换 `WS_EX_LAYERED`、不调 `SetWindowPos(SWP_FRAMECHANGED)`，失败时写日志。`App.CreateAndShowMainWindowAsync` 在显示前 cloak，等待首帧后才显形并记录日志；显形成功后才置 `Program.MainWindowVisible`。启动更新检查改为 `MainWindowViewModel.StartStartupUpdateCheck()`，在显形后发起。
- 验证：Domain 227、Desktop 104 全过；测试版重新打包到 `artifacts/ui-test`，普通硬件渲染与 `--software-render` 实机抓帧均为 cloaked 期间屏幕保持原桌面、取消 cloak 后第一帧即完整界面，无白框或半成品帧；`startup.log` 显示 cloak True、首帧已呈现且显形 True。

## STATUS-054：角色展示态资料改为两行右列对齐并落库界面（2026-12-27）

- 按用户反馈修正展示态：`CharacterRowViewModel` 新增 `ProfileLine1`（部队 · 房屋名 · 房区 区号 号地，缺部队/房屋时公寓上移）、`ProfileLine2`（公寓名 · 房区 区号 号室）与 `HasProfileLine1/2`；`DetailsLabel` 保留兼容旧断言。
- `CharacterManagerView` 展示态改为四列两行网格（`Auto,Auto,*,Auto`、列间距 28、行间距 4）：名字/服务器在左列，资料两行在第二列与名字/服务器逐行对齐，第一行离名字列固定 28px，第二行与第一行左对齐；无资料不显示；动作按钮放末列跨两行。展示态不再渲染资料折叠条与只读资料面板；添加和编辑仍使用底部折叠条，编辑进入/取消时重置收起。
- 原型 `design/variants/char-A.html` 与 `prototypes/01-角色资料/A-底部折叠条.html` 同步按「第一行固定离名字间距、第二行对齐第一行」更新并导出，validate 0 errors / 0 warnings，看板刷新可见。
- 测试：Domain 227、Desktop 104 全过（新增仅填公寓上移、空资料两行空、headless 展示两行直显且编辑态隐藏等断言）。

## STATUS-053：修正角色展示态原型（不折叠）、修启动空框与加载跳动（2026-12-27）

- 角色展示态修正原型：用户指出角色资料折叠只针对新增与编辑，展示态不应出现折叠条；已填资料沿用改动前形式（`DetailsLabel` 用 ` · ` 拼接在名字右侧一行），未填不显示资料区。`design/variants/char-A.html` 重排为 ① 添加收起 ② 添加展开 ③ 展示已填直接显示 ④ 展示未填不显示资料区 ⑤ 编辑收起，画布改 1200×1280（validate 0 errors / 0 warnings），导出覆盖 `prototypes/01-角色资料/A-底部折叠条.html`，看板 5181 刷新可见；待用户确认后再改 `CharacterManagerView`。
- 启动空白框与跳动：抓帧确认旧流程经历「空白框 → 正在加载… → 正常界面」三个阶段。改为 `App` 先后台创建数据库/设置/主题，再建主窗口与 `MainWindowViewModel` 并等 `InitializeAsync` 首屏数据加载完，最后才显示窗口；`WindowReveal` 在 `Show()` 后对顶层 HWND 加 `WS_EX_LAYERED` + alpha 0 并等 `DispatcherPriority.Loaded` 后 300ms 再移除分层样式，隐藏 Win32 首帧白框，首屏直接出完整界面。
- 测试：编译 0 警告；Domain 227、Desktop 103 全过；测试版重新打包到 `artifacts/ui-test` 并抓帧/分层状态验证。

## STATUS-052：公寓地址改三列位置字段、角色资料默认收起、侧栏放大、代理移入更新卡片对话框（2026-12-27）

- 公寓与房屋统一：公寓字段拆成公寓名 + 公寓房区 + 公寓区号（1–30）+ 公寓号室（1–90），编辑/添加行与房屋行四列对齐、公寓名文本框与房屋名同宽。实体、SQLite 列与 `EnsureColumn` 迁移、备份 JSON 字段、`CharacterProfile.Normalized` 校验同步补齐。
- 角色资料三态默认收起：添加区与角色卡底部是「角色资料（选填）　部队 · 房屋 · 公寓」折叠条，展示态带已填摘要；点击展开后添加/编辑按 部队 / 房屋 / 公寓 三行对齐，展示态三行用 ` · ` 拼接。采纳看板原型 A；`characterManagerView` 在新增提交、进入编辑、取消编辑时重置展开状态。
- 侧栏按旧版尺寸调回并统一：宽 200 → 220、内边距 12 → 14，品牌名 13 → 14 号、副标题 10 → 11 号，导航项 30 → 36 高、10 → 12 左右内边距、13 → 14 号字、圆角 3 → 4、项间距 1 → 2。
- 代理设置从独立卡片移入「更新」卡片：卡片右侧「代理设置…」链接打开 `Views/ProxySettingsWindow`（620 宽次级窗口，模式 + 协议/地址/端口一行 + 「完成」），「启动时检查」复选框留在更新卡片；设置页不再有代理/协议下拉。
- 测试：Domain 227、Desktop 103 全过（新增公寓校验与布局、折叠态视觉树、更新卡片归属断言）；更新原型源与四份导出稿的公寓行后 `design.mjs validate` 三稿 0 errors / 0 warnings。

## STATUS-051：原版配色改默认并命名「默认」；清理旧原型并出角色资料折叠三稿（2026-12-27）

- 原版配色设为默认：`AppSettings.UiTheme` 缺省改为 `Classic`，设置页下拉选项顺序改为「默认」在首、「暖纸账本」在后；简中 `settings.themeClassic` 改「默认」、日文改「デフォルト」。`App.Initialize` 加载 XAML 后先 `ThemeManager.Apply(Classic)` 铺底并捕获暖纸原值，读取设置后再套用存值，缺省启动不经过暖纸底色。Domain 往返测试补充缺省值与原版/暖纸持久化；主题测试断言首项为「默认」及标签。
- 清理旧原型：删除 `prototypes/` 下旧分组与 `.html-canvas`、`design/archive/`、旧 `design/variants/` 和 `design/design.html`。新设计源 `design/variants/char-{A,B,C}.html`（validate 0 errors / 0 warnings），导出到 `prototypes/01-角色资料/`：A 底部折叠条、B 标题旁按钮、C 分组小卡片；canvas 1680 高，覆盖添加 / 展示 / 编辑态的默认收起与展开。
- 需求原型同时纳入公寓非必填字段（公寓名、公寓房区、公寓地址），并让角色资料在添加、展示、编辑三态默认收起、点展开才显示；看板已重启在 5181 端口，等用户选稿与批注后再做数据模型、折叠交互与界面实现。
- 文档 PLAN / ENGINEERING / STATUS 同步；测试 Domain 227、Desktop 100；测试版重新打包到 `artifacts/ui-test` 并冒烟启动。

## STATUS-050：新增「原版配色」主题设置与运行时切换（2026-12-27）

- 需求：保留一套原版白底灰边蓝强调色，只换配色不改控件与布局；设置页新增「主题配色」下拉（暖纸账本 / 原版配色），默认暖纸，选完立即生效并写入 `AppSettings.UiTheme`（旧设置缺字段按暖纸）。
- 新增 `Services/ThemeManager`：切换基础画刷、Fluent 资源画刷、`ColorPaletteResources` 与 `FocusRingShadow` / `PopupShadow`；首次应用前捕获暖纸色用于切回。启动时在 `App` 读取设置后应用。
- 全局把 XAML 里所有 `{StaticResource XxxBrush}`（283 处）改成 `{DynamicResource XxxBrush}`；`TrendChart`、`ToastHost`、角色页拖拽幽灵/勾选框改走 `ThemeManager.GetBrush`，`TrendChart` / `ToastHost` 订阅 `ThemeChanged` 重绘。原版配色：纸面 `#FFFFFF`、卡片 `#FAFAFA`、边线 `#DFDFDF`、墨色 `#000000`、强调 `#0078D4`、危险 `#E05555`、警告 `#C08030`。
- 设置页「显示语言」下新增「主题配色」卡片；中/日文案补齐 `settings.theme*`。新增 `ThemeSwitchTests`（3 项，串行）验证运行时切换、已加载视图重绘、持久化与聚焦外圈；Domain `SettingsRoundTripThroughSqlite` 补主题往返。
- 文档 PLAN / ENGINEERING / STATUS 同步；测试 Domain 227、Desktop 100；测试版打包到 `artifacts/ui-test` 并冒烟启动。

## STATUS-049：侧栏选中态统一 + 标题栏分隔线 1px（2026-12-27）

- 侧边栏选中项由浅绿底绿字改为实心松绿 `AccentBrush` 底 + 白字 `AccentInkBrush`，悬停 `AccentHoverBrush`、按下 `AccentPressedBrush`，与统计页「期望/实际」「按日/按月」「角色/按艇/道具」等分段按钮的选中态一致。
- 标题栏底部 1px 分隔线原先用 `Height="1"` 的 Border，125% 缩放下被布局取整成 2 个物理像素，看起来比页头边线粗；改用 `BorderThickness="0,0,0,1"`，PrintWindow 实测为 1px。
- 文档 ENGINEERING 同步；测试 Domain 227、Desktop 97；测试版重新打包到 `artifacts/ui-test`。

## STATUS-048：统一卡片与侧边栏背景（2026-12-27）

- 设置页前三个卡片 `CardBrush`、后四个 `CardSoftBrush`，同页出现两种卡片底色；收艇记录页的归属提示、待入账列表、OCR 结果，以及角色页/账本页空态卡片同样混用。全部顶层卡片统一为 `CardBrush`，`CardSoftBrush` 只保留在卡片内嵌套块（预览、行摘要、chip、停用徽章）与拖放区。
- 侧边栏 `SideBrush` 从 `#F1ECE1` 改成 `#F8F5EE`，与页面底色一致，仅靠右侧 1px `HairlineBrush` 分隔线区分。
- 文档 ENGINEERING 同步；测试 Domain 227、Desktop 97；测试版重新打包到 `artifacts/ui-test`。

## STATUS-047：全面实装控件稿 A「纸面描边」，修标题栏空白区不能拖动（2026-12-27）

- 标题栏：用户确认矢量图标后，反馈空白处不能拖动窗口、双击最大化只在标题文字上有效。根因是 `PointerPressed` 挂在没有背景的内层 `Grid`，只有文字/图标能命中；改成挂在外层带 `PaperBrush` 背景的 `Grid`，并沿视觉父链排除按钮后再拖动/双击。新增 `ShellLayoutTests.TitleBarBlankAreaIsHitTestableAndButtonsStillClick`。
- 控件按采纳稿 A 全面实装：普通按钮 padding `12,0`、禁用改浅边灰字（不再整体降透明）；新增全局 `Button.danger`（浅红底红边字）、`Button.link`（透明底绿字，用于手动添加「添加道具」）、`Button.icon`（28×28 纸面方钮，`.danger` 红褐图标，用于删除行）；账本删除按钮改 `danger`，账本行加 `Border.row` 悬停浅米。
- `CheckBox` 换成自定 16×16 圆角 3 松绿方块主题；`NumericUpDown` 换成 28 高纸面模板 + 右侧 24×26 加减小按钮（修 Fluent 默认 32 高 ButtonSpinner 被裁切）；`CalendarDatePicker` 换成纸面字段 + 小下拉箭头 + 自定日历弹层（`CalendarItem` 头部 28×28 方形 ‹ › 按钮、日格 33×26、选中松绿、今天绿框、相邻月灰字）；`ComboBox` 调色板/弹层/选项 hover 与选中统一纸色浅绿；`TextBox` 补禁用与校验失败状态；Toast 文字改 `#F8F5EE`。
- 渲染探针与测试：Domain 227、Desktop 97 全过；测试版打包到 `artifacts/ui-test` 并冒烟启动。

## STATUS-046：标题栏图标改 10×10 矢量几何，四版三按钮原型（2026-12-27）

- 用户反馈标题栏按钮难看，根因在图标：原用 `Segoe MDL2 Assets` 字符（`E921` / `E922` / `E8BB`），字号 10 加奇数高 35 按钮导致线条不匀、偏半像素。改为与 Windows Terminal / Win11 一致的 10×10 矢量 `Path`（1px 线宽、Flat 端点、Miter 拐角、像素对齐），按钮满 36 高，标题栏底线改成叠加 1px `Border` 不占高度；最大化后切还原叠框路径。
- 新增原型组 `prototypes/04-标题栏按钮/` 四版，仅比较最小化 / 最大化 / 关闭：A Win11 原生扁平（46×36 无圆角方钮，悬停 `#EDE6D8`，关闭 `#C42B1C`）、B macOS 交通灯（12px 红黄绿圆点在左，悬停显符号）、C 圆角浮块（32×28 圆角 7、间距 4，关闭 `#A84A3F`）、D 纸面细钮（30×26 圆角 5 常驻 1px 米色描边）。四版图标都换成 SVG 矢量数据（10×10，1px 线宽），不再用字符。
- 看板 http://127.0.0.1:5181 的 `04-标题栏按钮` 分组；待用户选定按钮样式后再落到 `Views/TitleBar`。
- 测试：Domain 227、Desktop 96；测试版重新打包到 `artifacts/ui-test` 并冒烟启动。

## STATUS-045：控件原型补标题栏、按采纳稿 A 收口、修标题栏按钮不可见（2026-12-27）

- 原型：`prototypes/03-常用控件/` 三版（A 纸面描边 / B 账线扁平 / C 柔纸圆角）都补上 36 高标题栏（图标 + 标题 + 最小化 / 最大化 / 关闭），按钮卡片加标题栏按钮的默认 / 悬停 / 按下 / 关闭悬停状态；看板反馈采纳 A、弃用 B、保留 C。
- 标题栏按钮不可见的根因：Avalonia 12 托管装饰的按钮依赖应用里未定义的 `CaptionButtonForeground` / `CaptionButtonBackground` / `CaptionButtonBorderBrush`，字形为空；全局 `Button` 样式还把按钮高度从 36 改成 28。改为保留托管装饰的边框、阴影、缩放热区与拖动区域，隐藏自带的标题文字与按钮层（`WindowChrome.Apply`），在内容顶部放自写的 `Views/TitleBar`（42×35 按钮，悬停浅米底，关闭悬停深红白字）。
- 按采纳稿 A 同步细节：`TextBox` 聚焦绿边加浅绿外圈、禁用按钮 0.45 透明、Toast 改墨色实底圆角 4、侧栏更新提示改浅绿底 `#E4EEE7` 配 `#B9D3C4` 边与 `#2F6650` 字。
- 测试：Domain 227、Desktop 96 全过；测试版重新打包到 `artifacts/ui-test`。

## STATUS-044：修筛选回「全部」不刷新、隐藏全屏按钮、常用控件三版原型（2026-12-27）

- 筛选 BUG：`RecordFilter` 改角色时用 `notifyChanged: false` 重建潜艇列表，`Changed` 一次都不发，选回「全部角色」数据不刷新；改为重建完按需发一次。`RecordFilterTests` 加用例覆盖 角色 → 艇 → 全部角色 → 另一个角色 的通知次数与结果。
- 标题栏全屏按钮：Fluent 自绘模板自带的 `PART_FullScreenButton` / `PART_PopoverFullScreenButton` 在窗口打开后隐藏（`Views/WindowChrome.cs`），最小化 / 最大化 / 关闭保留。
- 常用控件原型：`design/variants/controls-{A,B,C}.html` 导出到 `prototypes/03-常用控件/`（A 纸面描边、B 账线扁平、C 柔纸圆角），三版覆盖按钮、输入框、下拉、分段与页签、复选框、日期弹层与日历、列表行、提示条与 Toast；看板 5181 等用户批注。
- 测试：Domain 227、Desktop 96 全过；测试版重新打包到 `artifacts/ui-test`。

## STATUS-043：统一控件尺寸、暖纸化与自绘标题栏（2026-12-27）

- 调色板换成整套 Fluent Light 暖纸色（`RegionColor`、`AltHigh`、`BaseHigh`、`Chrome*`、`ListLow/Medium` 等），日期选择弹层、日历、下拉、菜单的底/边/悬停/选中都不再是系统灰与蓝色；`FlyoutPresenter` 也改纸面。
- 按钮与字段统一 28 高（普通按钮、`Button.seg`、四个字段控件）；导航项 30 高；分段按钮「按日 / 按月」改成与「期望 / 实际」同款 `seg` 样式，当前项绿底白字（新增 `StatisticsPageViewModel.IsDaily`，有测试断言切换）。
- 标题栏：Windows 10 系统标题栏不能设置颜色，两个窗口改用 Avalonia 12 内建自绘装饰（`ExtendClientAreaToDecorationsHint` + 36 高提示），标题栏随窗口纸面颜色、按钮随调色板。
- 测试：Domain 227、Desktop 95 全过。

## STATUS-042：按原型 11 返工界面细节（2026-12-27）

- 上一版（`bfe85a3`）只换了配色，控件仍是 Fluent 默认外观，与原型差得远，用户打回重做。
- 控件：`LedgerStyles.axaml` 把 TextBox / ComboBox / NumericUpDown / CalendarDatePicker 统一成 30 高、12 号字、圆角 3、米白 `#FFFDF8` 细边字段；普通按钮 12 号字、28 高、padding 10,4；窗口根设 `FontFamily` 为系统无衬线。
- 去掉 Georgia 衬线数字（用户反馈辨识度低）：KPI 与占比金额改回无衬线 SemiBold。
- 统计页：日期范围从顶栏移到内容工具行（新增 `Views/RangeFilterButton`，收艇记录页同步加上；顶栏只剩角色/艇两个下拉 + 刷新）；「最近 90 天」并入走势卡标题行；占比行去掉次数列与精确值副行（名字 / 条 / 金额 三列）；`TrendChart` 折线面积图改柱状图（圆角 2 竖柱、柱中心定位、hover 读数不变）。
- 测试：Domain 227、Desktop 94 全过；RenderProbe 出图核对。

## STATUS-041：界面换暖纸账本主题，统计页占比并成页签（2026-12-27）

- 原型 → 看板：`design/variants/paper-*.html`（4 配色 + 3 布局 + 4 占比稿）导出到 `prototypes/02-界面风格/`，用户选定暖纸账本（配色 4 浅松绿）+ 卡片布局，占比三稿里选「页签切换」（11 稿）。`design/archive/` 收旧 01-角色信息原型与首轮 theme 三稿；看板 `feedback.md` 保留在 `prototypes/.html-canvas/`。
- 主题：`Styles/LedgerTheme.axaml`（暖纸 `#F8F5EE` / 侧栏 `#F1ECE1` / 卡片 `#FCFAF4` / 线 `#DED5C4` / 墨 `#211F1B` / 灰 `#7A7263` / 松绿 `#3C7A5E`）+ `Styles/LedgerStyles.axaml`（card、纸面按钮、accent 按钮）；`App.axaml` 固定浅色、Fluent 调色板 Accent 改松绿；各视图硬编码半透明灰与蓝换成资源，`TrendChart`/`ToastHost` 颜色同步；侧栏 220 → 200，圆角 10 → 4。
- 删侧栏「当前状态」卡：载入角色的提示去掉（zh/ja 删 `main.statusHeading`、`status.ready`、`status.loadedCharacters`），只在启动检查发现新版本时显示 `UpdateNotice`（`HasUpdateNotice` 控制底部提示）；`status.noCharacterHint` 记录页仍在用，保留。
- 统计页：工具行（期望/实际分段按钮 + 统计范围 + 导出 CSV，旧 RadioButton 换成 `Button.seg`）+ 4 张 KPI 卡（数字 Georgia）+ 走势卡 + 「占比」一卡三页签（角色/按艇/道具，`ShareView` + 3 条命令），合并原三张占比卡；zh/ja 各加 `stats.shareHeading`、`stats.tabCharacter`、`stats.tabSubmarine`、`stats.tabItem`，删 `stats.submarineShare`、`stats.itemShare` 与旧角色占比标题 key。
- 测试基建：`TestAppBuilder` 的 `TestApplication` 合并 `LedgerTheme` / `LedgerStyles` 与同款 Accent 调色板（否则 `StaticResource` 抛 `KeyNotFoundException`）；`RenderProbe` 整窗截图前置 `IsLoading=false`；csproj 显式 `AvaloniaResource Include="Styles\**"`。
- 测试：Domain 227 不变，Desktop 92 → 94（`StatisticsShareTabTests` 2 条：页签只亮一个且数据不丢、期望/实际按钮切换）。

## STATUS-040：启动闪烁与角色可选资料（2026-12-27）

- 启动闪烁：窗口在数据库打开前就显示，`DataContext` 为空时五个页面 `Panel` 的 `IsVisible` 取默认 true 叠在一起闪现。修：`MainWindowViewModel` 加 `IsLoading`（默认 true）/`IsReady`，`MainWindow` 主内容绑 `IsVisible=IsReady`（`FallbackValue=False`），数据就绪前显示「正在加载…」遮罩（`main.loading`）；`InitializeAsync` 的 `finally` 里置 `IsLoading=false`。`ShellLayoutTests` 加一条断言遮罩与主内容切换。
- 角色可选资料：部队名、房屋名、房屋位置（房区 + 第 1–30 区 + 第 1–60 号地），全非必填。存 `characters` 表 5 列（`EnsureColumn` 迁移），`CharacterProfile` 校验，`RosterEditor.AddAsync`/`SaveAsync` 都接收资料；添加区与编辑态都是一行五列（`HouseProfileOptions` 共享选项），显示态把有值项用 `·` 连起来放在名字右侧同一行（不带标识），空则隐藏。备份 `BackupCharacter` 加 5 个可选字段，旧备份缺省按空导入。`HouseDistricts` 常量；zh/ja 各加 11 个 key。
- 摆放方案走 html-canvas 看板：`design/variants/A|B|C.html` 导出到 `prototypes/01-角色信息/`，用户采纳 C（B 保留、A 弃用），C 复制为 `design/design.html`。
- 测试：Domain 223 → 227（RosterEditor 资料保存与非法值、备份往返含旧备份缺省），Desktop 85 → 92（CharacterProfileTests 6 条、ShellLayout 遮罩 1 条；`OtherPagesHaveNoFilter` 改为只看标题栏内的筛选框）。

## STATUS-039：v0.2.1 发布（2026-12-10）

- 版本号 0.2.0 → 0.2.1，发布说明 `docs/release-notes/v0.2.1.md`（问题修复四条、构建信息四项）。
- 包 247 文件 / 58.8 MB，SHA-256 `5fc124ff5020c76c9da5e5f4d8cc2719da8a048acbd6672f728b8e14563c53ac`，源码提交 `3b6a230`，tag `v0.2.1`。
- `tools/verify-release.ps1` 自检通过。Domain 223、Desktop 85。
- 注：`gh release create` 带大资产时 HTTP 408 超时，先建空 release 再 `gh release upload` 分开传成功。

## STATUS-038：Ctrl+V 修复与三路 review（2026-12-10）

- 根因：`RecordsPageView` 在 `TopLevel` 上挂 Ctrl+V 钩子抓图，可见性判断用 `IsVisible`，子页藏在父 `Panel` 里时恒为 true，导致任何页面、任何输入框的 Ctrl+V 都被吞掉。
- 修：`RecordsPageView` 改 `IsEffectivelyVisible`、焦点在 `TextBox`/`NumericUpDown` 时放行、修饰键改 `== KeyModifiers.Control`、先确认 ViewModel 再设 `Handled`；`CharacterManagerView` 焦点判断改 `FocusManager.GetFocusedElement()`，只对非添加区 `TextBox` 放行，焦点在按钮或空处仍走添加区粘贴；`PasteAsync` 带目标字段，含 `@` 才拆两栏，否则只写焦点所在栏。
- 三路 review（代码、测试文档、uiux）发现的阻塞两项均修：焦点在按钮/空处 Ctrl+V 无响应、服务器框粘贴覆盖角色名。应修：`ENGINEERING.md` 补页面级 Ctrl+V 钩子三条规则，记录页「读取剪贴板」按钮补 tooltip 复用 `records.guidePasteText`。
- `PasteShortcutTests` 6 条：隐藏记录页不吞、可见记录页放行文本框、可见记录页非文本焦点接管、角色页艇名框放行、添加区角色名框接管、角色页按钮焦点接管；探测挂在事件源 Tunnel 上，不依赖 handler 注册顺序。
- Desktop 81 → 85，Domain 223 不变。

## STATUS-037：v0.2.0 发布（2026-12-10）

- 版本号 0.1.20 → 0.2.0，发布说明 `docs/release-notes/v0.2.0.md`（新功能三条、问题修复六条、构建信息四项）。
- 包 247 文件 / 58.8 MB，SHA-256 `8bf987bfa28ba457b3783924beb3c1a365287948fcf541df01c803f8fceee4d2`，源码提交 `c850918`，tag `v0.2.0`。
- `tools/verify-release.ps1` 自检通过。Domain 223、Desktop 79。

## STATUS-036：v0.1.20 之后三路 review（2026-12-10）

- 三路并行：reviewer 审代码正确性、reviewer 审测试与文档、uiux 审界面交互与文案。
- **阻塞三项已修**：`FindCard` 按「DataContext 是艇」会命中胶囊内的文字或勾选框，蓝线和左右半场算错，改为只认 `Classes="chip"` 的外层 Border；`PointerCaptureLost` 不清理会让残留的 `_dropTarget` 在下一次普通松手时写库，补 `EndDrag` 和左键判断；幽灵底色写死 `#F0F0F0` 在深色主题下白字看不见，改为从源胶囊取背景与前景。
- 应修已修：勾选写库失败回滚并提示（`SaveSubmarineCountedAsync` 抛异常由 `SubmarineRowViewModel` 捕获）；`RecordsPageViewModel` 停止监听不再自赋值导致重复弹窗；`v0.1.20.md` 的 `待填` 补成 `1543c06`；日文 `readChatTip` 恢复提权条件；Toast 时长按字数计算、补 `LiveSetting`、手动添加页浮层抬到底栏之上；勾选框命中区 24、ToolTip 移到整块胶囊、可访问名带艇名（新增 `characters.countedName`，删掉无引用的 `characters.counted`）；拖拽测试补断言 `SaveOrderAsync` 入参并把 `window.Close()` 放进 `finally`；清三处过时注释与 `ENGINEERING.md` 的旧描述。
- 未修留档：全艇关闭且无未归属记录时统计页仍显示「还没有记录」空态（用户确认不加说明）；六个 `HasStatus` 已无引用，暂留；拖拽只有指针路径，键盘替代记为待办；统计测试断言偏弱、`StatusMessageTests` 复用共享 `Sample`。
- Domain 223、Desktop 79。

## STATUS-035：状态提示改浮层，拖拽幽灵改矢量（2026-12-10）

- 六个页面的内联状态行全部删除，换成 `Controls/ToastHost` 浮层：页面底部居中、4 秒淡出、不占文档流。主窗口侧栏底部状态卡保留（应用级状态）。
- 连续同一操作不弹第二次：根因有两层，ViewModel 的 `[ObservableProperty]` setter 跳过相等值，Avalonia 的 `StyledProperty` 绑定也跳过相等值。两层都改掉——六处 `StatusMessage` 改手写属性，`ToastHost` 直接订阅 `DataContext.PropertyChanged`，XAML 不再绑文字。
- 拖拽幽灵两次修复：先 150% DPI 的 `RenderTargetBitmap`（Avalonia #20693，Dpi 非 96 时 PushTransform 被放大），再 1:1 像素（Avalonia 12 的 `Render(visual)` 对非零 Bounds 仍错位）。最终放弃截图，幽灵用 Border 矢量重建（胶囊底色、名字、勾选框状态），任何 DPI 下都清晰。
- 新增 `StatusMessageTests` 两条：连续赋同一段文字通知两次；浮层淡出后同消息重新点亮。Domain 223、Desktop 79。

## STATUS-034：练级中的艇可退出统计（2026-12-10）

- 需求：潜艇位置逐级解锁，早期艇已经开始赚，后面几艘还在练级，带回的低价值收益会把日均和期望压低。
- 做法：`Submarine.IsCounted`，角色页艇胶囊里加勾选框，关掉的艇记录不进统计，其余一律不动。收艇记录页与 CSV 导出保持全量。
- 口径提醒：关掉之后分子变小、分母（自然日跨度）不变，日均会下降，这个数字就是满级那几艘的真实水平。统计页没有加提示文字。
- 写测试时揪出一个真缺陷：`FindByNameAsync` 的 SELECT 没带 `is_counted`，从这条路径拿到的艇一律报 `true`，导入备份后会把已关闭的艇重新算进去。
- 新增 `StatisticsSubmarineScopeTests` 三条（关掉一艘、全关、全开），`PersistenceSmokeTests` 加一条备份往返。Domain 223、Desktop 73。
- 同一轮把艇顺序拖动改成自绘：系统拖放没有跟手预览，按住胶囊看不出在拖。现在幽灵跟手、目标位置有蓝线、松手淡出；`MoveSubmarineAsync` 补 `after` 参数处理索引位移。新增 `SubmarineOrderTests` 四条（三条索引、一条 headless 真实拖拽）。Desktop 77。
- 用户确认：关掉的艇不在别处加说明文字，开关本身就是全部提示。

## STATUS-033：三条说明改写成单句（2026-12-10）

- 压缩文案不是留下前半句。`settings.proxyHint`、`records.readChatTip`、`records.watchTip` 上一轮是砍词之后剩下的两个短句，各带句号读起来是碎片，这次重写成一整句。`records.lineHint` 是现状加下一步的两段式，按规范保留。
- **v0.1.20 的包里这三条仍是旧文案**：修正 `99f2f00` 只进了 main，没有重新打包。下次发版自然带上，看到版本号与源码不一致时不必追查。

## STATUS-032：文案改动的独立审查与收尾（2026-12-09）

- 用 `reviewer` 独立审 7642de1..HEAD 八个提交，报 1 阻塞、5 应修。
- **阻塞**：`ShowOwnershipBanner` 加在整条横幅的 `IsVisible` 上，把同层的 `StatusMessage` 一起藏了。剪贴板无图、OCR 缺失、监听中断这些反馈全部看不见，表现成「点了没反应」。状态行移到横幅外，与收艇记录、统计、设置三页一致。
- 应修：角色全部停用时判据仍按「有角色」走，要求选一个下拉里不存在的角色，改为 `BuildCharacterRefs().Count == 0`；`Relocalize()` 补通知 `TrendWindowLabel`；`manual.noCharacters` / `noSubmarines` 指向「角色管理」并对齐日文；`updateHint` / `proxyHint` 改回完整句。
- `CanSave` 补上艇归属判断：识别出的艇名不属于该角色名下任何艇时按钮即灰，不再亮着等人点下去才报错。判断走 `Characters.Rows` 而不是 `_ownership`，避免用可能过期的解析结果。
- 新增 `RecordsOwnershipStateTests` 五条，覆盖横幅四态与按钮联动。踩坑：`Sample.Character` 是共享可变对象，别的测试会改名，断言不能读它。
- 清掉 8 个没人引用的 key，两套语言各 280 条。日期筛选图标按钮补 `AutomationProperties.Name`。

## STATUS-031：界面文案按 ui-copy 判据减一轮（2026-12-09）

- 用户按五个页面的截图提了 16 条文案意见，按 `E:/Dev/Skills/ui-copy/SKILL.md` 处理：删 12 个 key，压 5 个。
- 删：`main.footer`、五个 `page.*.subtitle`、`records.dropHint`、`records.footer`、`settings.dataHint`、`settings.languageHint`。
- 压：`characters.addHint`、`settings.backupHint`（保留「导入会整体替换当前数据」）、`debugHint`、`updateHint`（只留「装完自动重启」）、`proxyHint`。
- 配套删掉 `PageSubtitle` 与 `TrendWindowLabel` 两个属性、`NotifyPropertyChangedFor` 引用，以及 XAML 里对应的 TextBlock 与页脚 Border。`MainWindow` 根 Grid 的 `RowDefinitions` 从 `*,Auto` 改回 `*`，侧栏不再 `RowSpan="2"`。
- 中英两套语言 key 一致（288 条）。`audit_ui_copy.py --lang zh src/` 说明类只剩空状态、tooltip 与必要提示。
- `stats.trendWindowDay` / `Month` 先按清单删了，用户随即要求留一个短标注。现在只写「最近 90 天」「最近 24 个月」，去掉了原先后半句「其余数字仍是全部记录」。

## STATUS-030：构建信息改成四项列表（2026-12-05）

- 技能标准更新：构建信息不用表格，改为列表；必写产物 SHA-256、签名证书、源码提交，其余字段默认不写。依据是 ComebackGooglePinyinInput v2.1.11 发布时表格在手机上横向挤压、行间多一层换行就渲染成竖线文本。
- 本项目取四项：产物 SHA-256、源码提交、运行时、支持系统。版本号在标题里不单列，架构已含在支持系统里；包未签名，所以没有签名证书一行。
- 源码提交从标签名换成真实 SHA（如 `ec82512`），出问题时能直接定位。
- 20 页重新发布，门禁 20/20 通过；AGENTS.md 与技能同步。

## STATUS-029：发布说明与 README 按新标准重建（2026-12-03）

- 定下术语：GitHub Release 页面正文是简述，`docs/release-notes/v<版本>.md` 存完整内容，两者不同步。
- 20 个已发布 Release 全部改成「简述 + 该版本文档链接 + 构建信息表」，用 `verify_release_notes.py --tag` 逐个校验通过。
- 20 份文档补上「实现细节」与「实现提交」两节：机制描述从正文搬到细节，提交区间取自 `git log`（只列代码与测试提交）。
- 措辞按门面文体修：去口语（装完了、悄悄弄坏、认错字）、加粗标签不再单独收句号、v0.1.13 与 v0.1.17 的「改动」拆成「新功能」。
- README 同轮改完：「当前状态」改为「功能」，去掉会过时的状态判断；界面节实现细节移入 `ENGINEERING.md`。
- 线上正文备份在 `work/release-backup/`，是回滚的唯一依据；产物未动，每版仍是 zip + sha256。

## STATUS-028：月均年均分成「期望」和「实际」两套口径（2026-12-01）

- 用户发现月均 541.6 万偏低：35 天数据跨 10、11、12 三个月，旧算法把只有 4 天的 10 月和 1 天的 12 月各算成整月，分摊到 3 个月。
- 用户先要求改成按天折算，又问年均为何偏低（我误把总收益固定住算满一年，实际应是日均 × 365），最后定下两套口径都保留、加切换：
  - **期望**（默认）：`AveragePerMonthExpected` / `AveragePerYearExpected`，日均外推，不完整月按天数比例计（`FractionalMonths` / `FractionalYears`）。月均门槛满一个自然月，**年均门槛改为满 45 天**（`MinDaysForYearEstimate`）。
  - **实际**：`AveragePerMonthActual` / `AveragePerYearActual`，只统计完整自然月/年及其自身收益（`CompleteMonths` / `CompleteYears`）。
- 界面：统计页卡片行右上角「期望｜实际」单选，标题随模式变（月均期望 ↔ 月均）。切换只换显示，`StatisticsPageViewModel` 缓存快照，不重算。
- 测试：`LootStatisticsTests` 重写平均值部分（11 条），新增 `StatisticsAverageModeTests` 两条。
- 用户数据下：期望月均 1399.3 万、年均期望「—（不满 45 天）」；实际月均 1327.6 万（只有 11 月完整）、实际年均「—」。

## STATUS-027：全仓库注释检查（2026-12-01）

- 按项目规范（默认不写、必须写时只用英文、只写为什么）扫了 `src` / `tests` / `tools` 的 `.cs` / `.axaml` / `.ps1` / `.py`。
- 中文注释从 39 文件 213 行清到 0：复述「是什么」的删除，解释坑因的改英文 `remarks`。
- 修正一处重复 XML `summary`（`NameMatcher` 两个 summary 叠在 `Matches` 上）。
- 剩余英文注释 150 文件 1733 行，抽查为交互语义与踩坑原因，未做进一步删减。

## STATUS-026：手动添加记录（2026-12-01）

- **背景**：有用户反馈收艇记录漏了，暂时无法定位原因，加一条手工补录通道。
- **入口**：收艇记录页按钮行末尾「手动添加」。
- **流程**：选角色 → 按 `SortOrder` 列出名下艇（游戏上限 4 艘）→ 每艘下可加道具行（道具、数量、HQ、小计）→ 每艘填了道具的艇记一笔，整批提交。
- **与识别路径一致**：同样走 `LootRecordFactory.Build`，`SubmarineId` 直接取选中的艇，不经过归属解析。
- **校验**：日期不能晚于今天；空着点保存不关窗；角色没有艇时给出提示而不是空白面板。
- **保存后刷新**：`RecordsPageViewModel.RecordsChanged` → `MainWindowViewModel` 重载 Ledger 与 Statistics。
- **道具图标**：`ItemIconCache` 首次从 XIVAPI 下载并缓存到 `%LocalAppData%\FFXIVSubmarineLedger\icons\`，之后离线可用；走组合根的 `BuildClient`，沿用设置页代理；失败只缺图标。映射表 `Data/item-icons.json` 入库，图标素材不入库。抽了 `IItemIconSource` 接口，测试用空实现不联网。
- **测试**：`ManualAddTests` 三条（两艘各一笔、只填一艘只落一笔、空着保存不关窗），Desktop 63 条全过。
- **未做**（用户未确认）：词表外道具自填、记录「未标明艇」、补录标记。

## STATUS-025：月均年均门槛 + 发布说明全面整理（2026-12-01）

- **月均/年均显示门槛**：用户要求不满一个月不算月均、不满一年不算年均，按自然年自然月计算。
  - `LootStatisticsSnapshot.AveragePerMonth` / `AveragePerYear` 改 `double?`；判定 `last >= first.AddMonths(1)` / `AddYears(1)`，分母仍是含首尾的自然月/年数。
  - 界面 `StatisticsPageViewModel.ApplyFilter`：无值时主值 `—`、副行「不足一个月 / 不足一年」（新键 `stats.underOneMonth`、`stats.underOneYear`，中/日）。
  - 测试新增 `Compute_ShowsMonthlyAverageAfterOneFullMonth`、`Compute_ShowsYearlyAverageAfterOneFullYear`、`Compute_HidesYearlyAverageJustShortOfAYear`，并改断言「同月内月年均均为 null」。Domain 220 + Desktop 60。
  - 注意既有口径含首尾月：2025-11-20 到 2026-11-20 算 13 个自然月、2 个自然年。
- **发布说明整理**：用户指出历史 release note 废话多、口吻不严谨。重写 v0.1.0 ~ v0.1.17 共 18 份：删掉开发对话与待办（v0.1.13「下一步（等你确认）」、v0.1.12 讨论段）、去掉自我辩证与「我按…接的」这类口吻、清掉分号与多余破折号、加粗只留必要提示。
  - 用技能脚本 `check_typography.py` / `check_clauses.py` / `check_style.py` 验收，均 0 issue。
  - 已用 `gh release edit --notes-file` 把 17 个历史 Release 正文同步为整理后的版本。
- 发布：v0.1.16、v0.1.17 两个 Release 均构建、打包、校验通过（`tools/verify-release.ps1` 自检通过）。

## STATUS-024：全仓库注释整改（2026-11-30）

- 按注释新规（默认不写、必须只用英文、只写为什么、顺手清理）扫全仓库 142 个文件、1704 行注释：
  - Domain：13 个文件整体重写为英文注释
  - Platform.Windows：SingleInstance / StartupDiagnostics / DirectoryMirror / SharlayanChatReader / WindowsDirectoryUpdate 全译英
  - Infrastructure：解析器（JapaneseLogLineParser / LootScanner / ItemMatcher / LootAccumulator）、仓储、词表全译英
  - Application：更新链路、归属、统计、本地化全译英
  - Desktop：全部 ViewModel、Services、Controls、Views、Program 译英
  - tests：Domain.Tests + Desktop.Tests 译英；DirectoryMirrorTests 改断英文报错文案
- 唯一保留的中文是测试断言的界面文案（语言资源本身），不是注释。
- 代码零改动，0 警告，Domain 217 + Desktop 60 全过。工具脚本在 work/（flexcmt.py 缩进自适应替换器，zh_comments.py 中文注释扫描），已入 .gitignore 的 work 目录不保留。

## STATUS-023d：三个产品决策落地（分支 fix/review-decisions，2026-11-29）

- 用户拍板审查「疑问」节：看门狗是疏漏、删艇要确认、艇归属要阻断。全部落地并合并进 main：
  - **看门狗只认自己的窗口**：`Program.MainWindowVisible` 标记（MainWindow.OnOpened 设置），不再按标题 FindWindowW——双实例并存时会把旧实例的窗口当成自己的。锁被占且旧实例卡死时不再「再起一个实例」对着同一个库跑，改为弹框报出占用 PID 让用户手动结束。
  - **删艇保存两步确认**：编辑态清空已有艇名字时，第一遍保存按钮变红色「确认保存」、状态栏报出删几艘，第二遍才写库。取消/重进编辑会清掉确认态。测试 `RosterSaveConfirmTests` 三条。
  - **艇归属阻断入账**：日志认出艇名但对不上号（角色名下已有艇却没有这个名字）时阻断保存并提示；**一艘艇都没有时不拦**（第一次收艇按日志建艇）。判定放在归属刷新之后。测试 `SaveBlockingTests` 两条——探针先暴露了误判：未解归属时 `SubmarineName` 会回退原文而非 null，按「名字不在名下」判定才对。
- Domain 217 + Desktop 60，0 警告。审查全部条目至此处理完毕。

## STATUS-023c：审查剩余项清理（分支 fix/review-followups，2026-11-29）

- 一次清完审查第 6-16 条，全部合并进 main：
  - 词表外道具带 HQ 标记；`ScanDetailed` 暴露「压下几行等归属」，监听摘要可见（上游停止回放历史时能第一时间发现漏记）
  - 更新安装失败删暂存目录；更新器等父进程退出时核对进程名防 PID 复用误判
  - `ReadNewLines` 支持取消令牌（停止监听半秒内生效）；Dispose 调 `SharlayanMemoryManager.RemoveHandler(pid)`（签名用反射探针确认，探针已删）
  - `CharacterService` 查重统一走 `NameMatcher.Matches`
  - 备份 unit_price 读 long；导入校验补艇/部队归属
  - `LocalizationKeyTests` 覆盖 C# 侧 `Loc.Get/Format`（Application 源码拷到输出目录扫字面量，假键红验证过）
  - `RecordFilter` 换角色只发一次 Changed；fire-and-forget 的 `LoadAsync` 接住异常摆到状态栏（账本页加了 StatusMessage 显示区）
- Domain 217 + Desktop 55，0 警告。审查「疑问」节剩三条产品决策，记录在报告里待用户拍板。

## STATUS-023b：审查第 3/4/5 条（分支 fix/roster-transaction，2026-11-29）

- **RosterEditor 整卡事务**（第 3 条）：`ISubmarineRepository.SaveRosterAsync`——角色行 + 删 + 改名（先挪临时名）+ 建，单事务，任何一步炸了整体回滚；`SaveAsync` 改走它。测试：主键冲突全回滚（含角色名）、真库整卡保存。fake 里也按真事务语义模拟回滚，「存半张」的回归才真的能被抓。
- **ListAsync 单次 JOIN**（第 4 条）：一条 `LEFT JOIN loot_items` 读全部记录，不再先查 id 再逐条展开（N+1）；查询挪到线程池（`Task.Run`），await 它的调用方不再挡 UI 线程。**写完先数列再写索引**——第一版索引错一位，四个测试当场抓出来。
- **设置容错**（第 5 条）：`SqliteSettingsStore.LoadAsync` 捕获 `JsonException` 退回默认值，下次保存覆盖坏行；账本不连坐。测试：写入非 JSON 后 LoadAsync 返回默认。
- 已合并进 main。审查余下：第 6 条（监听重放假设）、7（暂存目录泄漏）、8（停止监听延迟）为中等，11-16 轻微，未动。
- Domain 217 + Desktop 54，0 警告。

## STATUS-023a：数据安全两连修（分支 fix/data-safety，2026-11-29）

- 依全库代码审查（docs/review-2026-11-29.md）修最重的两条，分支已验收合并进 main。
- **备份往返丢艇序**：`SqliteBackupStore` 导出读 `sort_order`、导入写回；`BackupSubmarine` 加可空 `SortOrder`（v2 备份没有该字段按 -1 兜底）。测试 `BackupRoundTripKeepsTheSubmarineOrder`（双库模拟换设备恢复），并临时改坏导入验证过测试能抓回归。
- **删角色无确认无级联**：`SqliteCharacterRepository.DeleteAsync` 收进单事务按序删 loot_records → submarines → free_companies → characters；界面改两步确认（第一下按钮变「确认删除」并高亮，状态栏报出会带走的记录数与艇数，第二下才真删），删除失败显示在状态栏。测试：`PersistenceSmokeTests.DeletingACharacterTakesEverythingWithIt`、`CharacterDeleteTests` 两条。
- 教训：**`git checkout <file>` 回滚临时改动时会把同文件的真修复一起带走**——中间出过一次，靠重新打 patch 恢复；临时改动用别的手段（如加环境变量开关）更安全。
- Domain 214 + Desktop 54，0 警告。审查报告里的第 3 条（RosterEditor 事务）与第 4 条（N+1/假异步）留待下一轮。

## STATUS-023：日期筛选的绑定类型与图标按钮（2026-11-29）

- 用户打开日期范围时界面报 `System.InvalidCastException: Could not convert '2026.11.01 00:00:00' (System.DateTime) to System.Nullable`1[System.DateTimeOffset]`。
- 根因：Avalonia 的 `CalendarDatePicker.SelectedDate` 是 `DateTime?`（`DatePicker` 才是 `DateTimeOffset?`），`RecordFilter` 按后者接的，绑定转换当场失败。
- 修：`RangeStart` / `RangeEnd` 改 `DateTime?`，`Apply` 用 `DateOnly.FromDateTime(value)`；新增 `RecordFilterTests.CalendarPickerWritesStraightIntoTheFilter`（代码创建 `CalendarDatePicker`、绑定、赋值、断言筛选收到值）。
- 用户随后要求把「全部日期」文字按钮换成日历图标、筛选生效时高亮：`Button.icon` 样式 + `Classes.active="{Binding HasRange}"`，`RangeLabel` 挪到 `ToolTip.Tip`。整窗渲染确认普通态/高亮态，高亮时数据也跟着筛（1229.6 万 / 29 天）。
- Domain 212 + Desktop 52。

## STATUS-022：日期范围筛选（2026-11-29）

- 用户确认两件事：不选日期 = 全部；选了日期后趋势仍在范围内遵守 90 天 / 24 个月窗口。
- 实现：`RecordFilter` 加 `RangeStart` / `RangeEnd` + `Apply` 里的日期比较（单边不限、反向自动交换）+ `ClearRangeCommand` + `RangeLabel`；界面在标题栏角色/艇后面加一个按钮，`Flyout` 里两个 `CalendarDatePicker`，按钮显示当前区间。
- 影响面：`_filtered` 变了，收艇记录列表、统计页全部数字、CSV 导出一起跟着变；趋势图在 `_filtered` 上再套窗口。
- 顺手：`MainWindow.MinWidth` 960 → 1040（多一个按钮后 960 会把「收益统计」挤成「收益统」），整窗渲染确认 1040 下标题、副标题、四个筛选控件都在。
- 测试：`RecordFilterTests` 五条（无范围、区间内、单边、反向、清除）。Domain 212 + Desktop 51。

## STATUS-021：趋势图只画最近一段（2026-11-29）

- 用户要求：趋势图加窗口限制，但**只影响趋势图**，别处的数值仍是全部记录。
- 实现：`LootTrend.Compute` 加 `maxPoints`（0 = 全部），只截最后 N 个点，起点后移、终点不变；`StatisticsPageViewModel` 里每日 90 天、每月 24 个月；`TrendWindowLabel` 在标题下写「只画最近 90 天，其余数字仍是全部记录」，随按日/按月切换。
- 测试：`LootTrendTests.Compute_KeepsOnlyTheMostRecentPointsWhenAsked`（40 天数据取 5 天窗口 → 起点 1/16、终点 1/20）、`Compute_KeepsEverythingWhenTheWindowIsLargerThanTheSeries`。Domain 212。
- 渲染探针确认标题下小字排版正常。
- 下一步（待用户确认）：日历起止日期筛选，会同时影响总计与趋势。

## STATUS-020：趋势图加悬停读数（2026-11-29）

- 用户反馈：每日/每月收益趋势鼠标放上去看不到具体数值，只能看到坐标轴上的最大值；并问设计上最多多少天/多少个月。
- 事实：`TrendChart` 是自绘 `Control`，只画网格、面积、折线和首尾日期，没有任何指针交互。`LootTrend.Compute` 取筛选后记录的「最早..最晚」逐日/逐月补 0，**没有上限**，统计页也只有角色/艇筛选，没有时间范围。
- 修：`TrendChart` 加 `OnPointerMoved`/`OnPointerExited`，`IndexAt(x)` 换算最近点，悬停时画竖向虚线 + 圆点 + 深色小框，内容是「日期 + `GilFormat.Full` 精确金额」（如 `11-05  950,000 Gil`）；框贴点上方，顶到边翻到下方，左右夹在绘图区内。`HoverAt` 与真实指针共用一条路，渲染探针可用。
- 渲染验证：`PROBE_OUT` 出图确认提示框位置与样式；`TrendChartTests` 三条（最近点、单点、空序列）。
- 待用户决定：数据跨度变长（比如超过一年）后是否要给趋势图加窗口上限，那会牵动「总计」与「趋势」的口径。

## STATUS-019：升级报「路径太长」（2026-11-29）

- 用户（截图）升级失败，弹窗原因是一整屏 `...\FFXIVSubmarineLedger-0.1.5.update-backup\.update-backup\.update-backup\...` + `The path ... is too long`。
- 根因：那条路径是 **v0.1.5 备份 bug 留下的残留**（旧版把备份塞进安装目录内部，边复制边枚举自己，造出几百层）。新版本备份时 `Copy(install, backup)` 把这棵残留整棵复制过去，目标路径再长一截，超过 260 字符上限 → 失败。
- 本机 `LongPathsEnabled` 是开的，同样的 460 字符场景能跑过，所以复现不了报错；改成直接验证语义（备份里不含残留）＋端到端跑带 24 层残留的安装目录。
- 修：`DirectoryMirror.Copy` 加 `skipDirectoryNames`，整棵跳过且**不进入**（顺带从「先枚举全部」改成逐层递归）；`DirectoryMirror.Delete` 走 `\?\` 长路径前缀；更新成功后 `DropStaleBackupLeftover` 清掉安装目录内的残留（失败只记日志）；`ReportFailure` 的原因截断到首尾各 200 字符。
- 测试：`BackupSkipsStaleBackupFolders`、`DeletesDirectoriesDeeperThanTheLegacyLimit`；端到端带 24 层残留（路径 460 字符）跑完整更新，退出码 0、残留被清理、主程序可用。Domain 210 + Desktop 43。

## STATUS-018：更新装完不会自己重新打开（2026-11-29）

- 用户反馈：更新成功了，但程序自动关闭后不再启动，让人以为出了问题。
- 根因：`--cleanup-update` 分支在 `TryRun` 里做完清理就 `return true`，`Program.Main` 直接返回——这个进程就是更新后的新版本，等于「更新完自己关掉」。清理里还有 `WaitForExit(更新器, 60s)`，同步等的话界面要空等半分钟。
- 修：`CleanupInBackground` 同步写 `started.txt`（更新器判定成败靠它，且必须早于 UI 初始化），等更新器退出与删暂存丢后台线程，`TryRun` 返回 false 让主流程继续进 UI。
- 验证：`DirectoryMirrorTests.CleanupModeWritesTheMarkerAndContinuesIntoTheUi`（断言返回 false + marker 已写）；端到端跑完整更新后查 `startup.log`，新进程（参数含 `--cleanup-update`）走完 `AppBuilder → App.Initialize → 主窗口已建 → 窗口已显示 → 数据库就绪`。Domain 210 + Desktop 41。
- 注意：端到端时本机已有一个实例在跑，新版本走到单实例锁后被让位退出；真机更新时旧实例已退出，不受影响。
- **用户实测通过**（v0.1.9 → v0.1.10）：更新后旧窗口关闭、新版本窗口自动弹出，设置页显示版本为最新。自动更新链路（下载 → 校验 → 备份 → 替换 → 启动 → 清理）至此端到端跑通。

## STATUS-017：自动更新装不上的两个路径 bug（2026-11-29）

- 用户反馈：v0.1.5 点「下载并安装」，结束后打开还是 v0.1.5。
- 取证：`%LocalAppData%\FFXIVSubmarineLedger\updates\<guid>\update.log` 停在「备份 C:\...\FFXIVSubmarineLedger\ -> C:\...\FFXIVSubmarineLedger\.update-backup」，更新器进程（pid 78108）一直没退出，安装目录里多出一个空的 `.update-backup` 目录树。
- 根因一：`AppContext.BaseDirectory` 末尾带分隔符 → `install + ".update-backup"` 变成安装目录内部的子目录 → `DirectoryMirror.Copy(install, backup)` 边复制边枚举自己，卡死。改为 `BackupPathFor`（`Path.TrimEndingDirectorySeparator`），备份落在安装目录旁边。
- 根因二（端到端复现时才发现）：`--cleanup-update` 算暂存目录时 `GetDirectoryName` 套了两层，实际删的是 `updates` 目录本身，会连带清掉别的暂存。抽出 `StagingDirectoryFor`，只上溯一层。
- 顺带：更新失败改为「重新打开原版本 + 原生 MessageBox 提示原因与日志路径」，之前是静默失败。
- 验证：`DirectoryMirrorTests` 加三条（backup 路径两种写法、暂存只上溯一层、目标在源内抛错）；端到端脚本故意用带尾斜杠的安装路径跑完整更新，退出码 0、安装目录 244 个文件完整、用户自放的文件保留、暂存目录正确清理。Domain 210 + Desktop 40。
- 现场清理：停掉卡住的更新器 pid 78108，删掉安装目录里的空 `.update-backup` 与残留暂存。

## STATUS-016：艇的顺序可以拖动调整（2026-11-29）

- 用户想让艇按自己的收艇顺序排，先试着在角色页把名字对调（撞唯一索引，见 STATUS-015），最后改成要一个拖动排序。
- 数据层：`submarines` 加 `sort_order`（`EnsureColumn` 迁移，老数据全 0 就按名字排，跟升级前一样）；读取 `ORDER BY sort_order, name`；新登记的艇 `MAX(sort_order) + 1` 排末尾。
- 界面：展示态卡片可拖（`DataFormat.CreateInProcessFormat` 传对象引用），落在另一张卡片上就插到那一格，松手立刻 `SaveOrderAsync`，状态栏提示「顺序已保存」。编辑态不接拖动，避免抢走输入框选文字的操作。
- Avalonia 12 的拖放 API 与 11 不同（`DataTransfer` + `DoDragDropAsync` + 附加事件），照新 API 重写了一遍。
- 测试：`PersistenceSmokeTests.KeepsTheManualSubmarineOrder`（登记顺序 → 重排 → 读取顺序）。渲染探针确认角色页布局未受影响。Domain 210 + Desktop 35 全过。

## STATUS-015：两艘艇互换名字不再报唯一约束（2026-11-29）

- 用户想把艇的顺序调换，在角色页把名字对调保存，弹出「程序启动失败。SQLite Error 19: UNIQUE constraint failed: submarines.character_id, submarines.name」。
- 原因：`RosterEditor` 逐条 `UpdateAsync`，第一条就把 A 改成 B 的名字，而 B 还占着这个名字，唯一索引立即拒绝；异常又没被角色页捕获，冒到 `Program.Main` 的兜底，弹成了「程序启动失败」。
- 修法：新增 `ISubmarineRepository.RenameAsync`，一个事务里先把待改的艇挪到临时名（`__tmp-<guid>`）再统一写最终名，互换/轮换都能过。角色页保存改成攒一批一次提交。
- 顺带：角色页保存捕获非校验异常，显示「保存失败：…」而不是弹启动失败；全局兜底文案改成「程序出错了，需要重新打开」。
- 测试：`PersistenceSmokeTests.RenamingTwoSubmarinesSwapsTheirNamesInOneTransaction`（改回逐条写会挂）、`RosterEditorTests.SwappingTwoSubmarineNamesGoesThroughAsOneBatch`。Domain 209 + Desktop 35 全过。

## STATUS-014：能删掉多余的艇、不再凭空建艇（2026-11-29）

- 用户反馈：先在角色页填了 4 个艇名，自动收艇时日志里是游戏默认名（`Submarine-1`..`Submarine-4`），对不上就新建了 4 艘，一个角色底下变成 8 艘。想删掉自己填的那 4 个，清空名字却报「艇名不能空着」——那条校验把清空当误操作拒绝了。
- 修法一：**已有艇清空名字就是删除**。占位文案改成「清空即删除这艘艇」，删之前数一下记录，有记录就拒绝（`validation.submarineHasRecords`，带数量），避免留下孤儿记录。仓储加 `ISubmarineRepository.DeleteAsync` 与 `ILootRecordRepository.CountBySubmarineAsync`。
- 修法二：**收艇不再凭空建艇**。只有角色名下一艘艇都没有时才建（`SubmarineRegistration.ShouldCreate`）；已有艇但名字对不上，记录标未归属，让用户手选或去角色页改名。
- 测试：`RosterEditorTests.ClearingAnExistingNameRemovesThatSubmarine`、`RefusesToRemoveASubmarineThatStillHasRecords`、`BlankNameCountsAsRemoval`，`SubmarineRegistrationTests` 2 条。Domain 206 + Desktop 35 全过。

## STATUS-013：自动更新（2026-11-29）

- 用户反馈「检查更新就真的只是能检查」，希望像 FFXIVConfigManager 一样能自己装。参考了那个项目的 `WindowsSelfUpdate`：它换的是单文件 exe，我们自包含多文件，改成整目录替换。
- 流程：解析 Release 里的 `FFXIVSubmarineLedger-<版本>.zip` + `.sha256` → 下载并流式校验 → 解压到 `%LocalAppData%\FFXIVSubmarineLedger\updates\<guid>` → 新版本自己当更新器 → 主程序退出 → 备份 + 整份覆盖 → 启动新版本 → 5 秒后确认成功，失败则整份回滚。
- 关键坑：**成功判定不能只看进程存活**。验证时把新版本 `deps.json` 改坏，.NET host 弹错误框把进程挂住，第一版判定逻辑把它当成了成功。改成新版本在 `Main` 里写 `started.txt`、更新器等这个文件，再重测才正确回滚。
- 端到端跑过两次（成功 / 回滚），新增 `UpdatePackageTests`（7 条：校验不一致、缺主程序、路径越界、绝对路径、资产解析）与 `DirectoryMirrorTests`（4 条：覆盖保留目标独有文件、不覆盖时抛、删只读目录）。Domain 202 + Desktop 35 全过。
- 产物名沿用 `FFXIVSubmarineLedger-<版本>.zip`：一开始改成了不带版本号的固定名，与发布规范（产物名带版本号）冲突，又改回来。自动更新按 tag 版本拼名字找资产。

## STATUS-012：一次收艇的多笔记录改成一次提交（2026-11-28）

- 起因：查「潜水舰能否同名」时发现落库是逐笔 `AddAsync`，一次保存拆成几笔时中途失败会留下半批，而提示只说「写账失败」。这跟同名无关，先修掉。
- 改法：`ILootRecordRepository` 加 `AddRangeAsync`，SQLite 实现用单个事务循环插入；`RecordsPageViewModel.SaveAsync` 先建艇、再把所有记录一次性提交。`records.saveFailed` 文案补上「本次没有写入任何记录」。
- 测试：`PersistenceSmokeTests.WritingSeveralRecordsAtOnceIsAllOrNothing`（两条同 ID 记录，第二笔必失败 → 断言库里一条都没有）。**先把它改成逐笔提交跑了一遍确认会挂**，再恢复。Domain 195 + Desktop 31 全过。
- 潜水舰同名（`UNIQUE (character_id, name)`）暂不动：公开资料查不到权威说法，等玩家自己的艇回来后实测再决定。

## STATUS-011：名字匹配不再区分大小写（2026-11-28）

- 用户问「角色首字母没大写会有匹配问题吗」，查下来确实有：`NameMatcher.Normalize` 只抹空格、比较走 `StringComparison.Ordinal`。手填 `tiina branford` 与游戏里的 `Tiina Branford` 差一个字，只能靠模糊匹配置信度捡回来并每次提示「读成…」；填成全大写就差 13 个字，直接判成「没见过的名字」——整批收益认不出角色，艇也会被当成新的再建一艘。
- 修法：比对键 `NameMatcher.NormalizeKey` = 去空格 + `ToLowerInvariant`，`Guess` 的精确判定与编辑距离都走它（返回的仍是库里那个原始大小写）。`RosterEditor` 的角色重名、艇名去重也用它，`Blackberry` 与 `blackberry` / `Black berry` 不能共存。另加一条防御：界面传了不完整的艇列表时，新填的名字不能撞上没出现在卡上的已有艇。
- 测试：`NameMatcherTests.LetterCaseAndSpacingDoNotMakeANewName`（4 组，先红后绿）、`RosterEditorTests.TreatsLetterCaseAndSpacesAsTheSameName`、`TreatsLetterCaseAsTheSameCharacter`。Domain 194 + Desktop 31 全过。

## STATUS-010：发布 v0.1.4（2026-11-28）

- 版本号 `Directory.Build.props` → `0.1.4`，发布说明 `docs/release-notes/v0.1.4.md`（新功能 5 条、问题修复 2 条，25 行，含 `blob/v0.1.4/` 链接）。
- 产物 `artifacts/FFXIVSubmarineLedger-0.1.4.zip`，61,823,127 B，SHA-256 `385cb3d0…9925`；zip + sha256 两个附件，无 label，标题只有版本号。
- 打标签前把 zip 解压到 `artifacts/run` 启动了两次：窗口标题出来、`startup.log` 到「数据库就绪」、进程按 PID 关掉。
- 线上逐项核对：`/releases/latest` = `v0.1.4`、资产名与大小对得上、下载实算 SHA-256 与校验文件、本地产物、发布说明三处一致、正文与本地文件逐字符相同（只多一个 gh 自动加的结尾空行）。

## STATUS-009：按行归属角色，去掉默认角色；角色页可粘贴、可编辑、可给艇改名（2026-11-28）

- **默认角色整条撤掉**（用户提出）：收艇日志本身就写着是谁得的，再让人指定一遍既多余又容易配错——配错了整批收益会记到别人头上。改动面：`Character.IsDefault`、`CharacterService.SetDefaultAsync`（及停用/删除时的转移逻辑）、`AppSettings.DefaultCharacterId` / `LastSelectedCharacterId`、备份里的 `IsDefault`、角色页的默认标记，全部删除；DB 的 `is_default` 列留着不动（SQLite 删列要重建表，不值得），代码不再读写。
- **多角色各记各的**（用户提问的确认）：`JapaneseLogLineParser` 现在把「<角色名>は」里的角色名带出来（`LootLine.ActorName` → `RecognizedLoot.CharacterName`），落库按「角色 + 艇」分组，一组一笔记录。`LootRecordFactory` 不变。
- **归属解析抽成 `OwnershipResolver`**（Application）：角色名与艇名都过 `NameMatcher` 的两档阈值（原来的 `SubmarineNameMatcher` 泛化成 `Application/Names/NameMatcher`）。角色名读歪一个字会改写并标出来；没登记过、同名不同服、分不清的一律置空，行内下拉让人选；**有任一行没选角色就不许入账**。
- **角色页**：`Ctrl + V` 粘贴（`角色名@服务器` 自动拆两个字段；添加区那两个框里也接管，改角色名/艇名的输入框里留给 TextBox 自己粘）。**没加粘贴按钮**（用户要求只留快捷键）。名下艇名**横排**摆在卡片里（原先折叠成「潜水艦 N 艘」——中文界面用了日文词，用户指出后取消），点「编辑」时角色名、服务器、每艘艇名一起变成输入框，由 `RosterEditor.SaveAsync` **一次性校验、一次性写入**：任一名字不合法就整张卡退回去，一个字节都不写。艇改名 ID 不变，历史记录不分裂。
- **新角色也能先填艇名**（用户反馈「新建角色不能填潜艇、新角色编辑也没有」）：添加区与编辑态都固定 4 个位置，占位「艇名 N（可留空）」；空位跳过，填了就在保存时新建，已有艇被清空名字则报错。`RosterSubmarine.Id` 为空即「新填」，`RosterEditor` 先校验全部再一次写入。
- 新增测试：`OwnershipResolverTests`（8）、`SubmarineServiceTests`（4）、`CharacterPasteTests`（6）、解析器的角色名用例（4）、`NameMatcherTests` 改名沿用。Domain 184 + Desktop 31 全过；`RenderProbe` 加了角色页，重新渲染核对了记账页的「角色 + 艇」双下拉与摘要。

## STATUS-008：发布 v0.1.3（全新安装起不来）

- 用户 2026-11-28 反馈：装完第一次启动就弹「no such table: settings」，反复重启都一样。
- 根因：`ApplicationComposition` 构造里读设置定界面语言（要查 `settings` 表），而建表排在它后面——空库上必然失败。开发机库早就建好，所以 v0.1.0 起的三个版本一直没露出来。
- 改法：组合根构造的第一件事就是 `database.Initialize()`（幂等），启动流程里重复的调用去掉；新增 `Desktop.Tests/FreshInstallTests` 两条用例（空目录可装配、同目录可装配两次）。**已验证去掉修法后这两条必挂。**
- 影响面：全新安装的用户；已有库的老用户不受影响。之前启动失败留下的空库会被自动建表，不用手动删。

## STATUS-007：发布 v0.1.2（艇名误读不再造艇）

- 版本号 0.1.1 → 0.1.2，只修缺陷；产物 `FFXIVSubmarineLedger-0.1.2.zip` + `.sha256`。
- 发布前 `dotnet build` / `dotnet test` 全绿（Domain 171 + Desktop 23），无头渲染确认确认行的艇下拉与提示排得下。
- 用户库里的三艘空壳艇已在发布前手动归并（见 STATUS-006），备份 `subledger.db.bak-20261123095537`。

## STATUS-006：艇名读歪会造出新艇

- 用户 2026-11-23 发现：前一天那张截图的艇名被读歪后按字面新建了三艘艇——Blackberry 读成 Blackberrvy、Blueberry 读成 Blug5erry、Strawberry 读成 Strawberrv，按艇占比里多了三个各 1 次的名。
- 原因：归属只做精确查名，查不到就 `AddAsync` 新建；确认行里也没有改归属的入口（文档写了但界面里没有）。
- 改法：新增 `SubmarineNameMatcher`（两档阈值，8 字以下不自动改写），识别完与落库前各刷一次角色名下艇名；确认行补上艇归属下拉（角色名下所有艇 + 未标明）与一行提示。分清不了的置未标明交给人选，不猜也不新建。
- 同一份 DB 里的历史脏数据要手动并回去（12 条记录 + 3 艘空艇），代码修不了已落库的记录。

## STATUS-005：发布 v0.1.1，顺手修掉高危依赖漏洞

- `SQLitePCLRaw` 2.1.11 带 CVE-2025-6965（GHSA-2m69-gcr7-jv3q，高），NuGet 审计把 NU1903 当错误，`dotnet build` 整条命令直接失败（改动前就失败，与识别修复无关）。
- 改法：`Microsoft.Data.Sqlite` 10.0.0 → 10.0.15，`SQLitePCLRaw` 跟着到 2.1.13。不要用 `-p:NuGetAudit=false` 绕，下个人拉下来又卡一次。
- 版本号 0.1.0 → 0.1.1（只修缺陷，不改可见能力），产物 `FFXIVSubmarineLedger-0.1.1.zip` + `.sha256`。
- 发布前实测：`dotnet build` / `dotnet test` 全绿（Domain 162 + Desktop 23），解压出来的包用 `--dump-ocr` 跑用户那张图 16/16 行入账、合计 227,110。

## STATUS-004：修亮背景下的整行丢失与噪声未命中

- 用户提供的 1197 × 877 截图（日志下半压在亮色地板上）：只出 15 行、3 行未命中词表、3 行未标明艇。
- 两个根因：① 亮背景把底部三行粘成一条 89 px 高带子，被行高上限整块丢掉（最后一行收益直接不见了）；② `▶` 读成 `5`/`5p`、`×` 读成 `メ`/`ぶ`，噪声字符剥不干净，物名匹配不上词表。
- 改法：过高的带子按描边在带内重分（不连正常带子一起改，老样本输出零变化）；链接标记按「日文物名以假名/汉字起头」直接跳，不再逐个列；潜艇行只认「水艦「」（底部行第一个字常被读错）。
- 同一张图现在 16/16 行入账，合计 227,110 与手算一致。新增 7 个用例，Domain 162 + Desktop 23 全过。

## STATUS-003：设置页加调试模式

- 打开后把聊天框读到的原文导出成 txt，给其它语言客户端留适配入口。
- 去重按同一行出现的次数算，避免被整段累计历史灌满。

## 归档索引

暂无。条目超过 30 条或 500 行时把已完结的整批切到 `docs/archive/`。

## STATUS-002：图标定为用户的纪念币方案

- 源图是用户提供的金色浮雕潜艇纪念币，工具链在 `tools/make_icon.py`。
- 抠底、正圆化、补对比、压高光四件事的细节与顺序见 `ENGINEERING.md` 的「图标流水线」。

## STATUS-001：正式发布 v0.1.0

- 首个正式版发布，zip + sha256 两个附件，自包含目录包约 54 MB。
- 应用内更新检查从此不再回 404。
- 产物命名与发布说明按 `release-notes-standard` 对齐，后续版本照此续。
