# 工程细则

`AGENTS.md` 只留约定与边界，这份放技术细节。改识别、界面、数据或测试前先读对应小节。

## 识别路线与语言

- 语言分开做，**日语优先**。每语言一个 `IChatLogParser` 实现加一份物名表，新增语言不动 UI、存储与统计。
- `ITextSource`（截图 + OCR / 剪贴板 / 后续游戏内直读）与 `IChatLogParser` 必须分开，因为初版之后要做「直接读游戏文本」。
- 物名是封闭小集合，识别只需在词表内找最像的一条；OCR 不必完美，靠词表纠错与人工确认兜底。
- 日文行格式（真实样本核实）：`[HH:MM] 角色名は ▶ 物名×Nを入手した。`，HQ 物品在物名与 `×N` 之间多一个 `◉`。数量与物名同行、无空格分隔。
- **聊天框直读的真实格式**（内存读取实测）：没有 `▶` 标记，`×` 更接近半角；另有「〜の景品として、…を入手しました。」这类无主语行，因此解析必须要求 `<角色名>は` 分隔符。
- Sharlayan 使用要点：`ChatLogFirstRunReadsBacklog = true` 才能拿到缓冲历史；连上后不要额外 `GetChatLog()` 预热（会白白消耗缓冲，第一版就栽在这里读到 0 行）；首次读取需轮询（约 500 ms 内才就绪）。
- **HQ 在聊天框里是物名后缀 `[HQ]`**（截图渲染才是 `◉`）。不认它会连带出三个症状：物名带后缀匹配不上词表、单价归零、行默认不勾选，界面看着像「什么都没读到」。2026-10-27 实测踩过。
- 掉落表 44 条，按沉船航线的掉落并集收：8 件沉船首饰、宝石与矿石（聊天框直读才会见到）、海産油脂、インゴット 等。词表漏一条就会显示「未命中」。
- **读取器每次调用都返回整段累计历史**（实测同进程连读两次行数相同），调用方必须去重。键是「艇名 + 原始行」，不是「同一句话出现过几次」。
- 聊天缓冲是**固定 1000 条环形表**，首读带回缓冲历史，因此「先收完艇再开程序」能补读，除非被 1000 条新聊天挤掉。
- 自动监听写成同步命令 + 后台循环：`async` 命令执行期间按钮会被禁用，「停止监听」会点不动。

## OCR 与预处理

- 日志窗口没有底板，文字压在 3D 场景上，实测背景亮度跨 8–180：**必须按行带自适应二值化，不得用全局阈值**。
- **OCR 是 Tesseract 5 + 随包分发的 `tessdata_fast` 日文模型**（`src/FFXIVSubmarineLedger.Desktop/Data/tessdata/jpn.traineddata`，2.4 MB）。不得改成依赖系统语言包的方案（`Windows.Media.Ocr` 就是因此被否的）。`tessdata_best` 是备选升级旋钮，14 MB、耗时翻倍、词间插空格，只在当前模型确实不够时才换。
- **行定位的抗亮背景规则（2026-11-22 加）**：行投影数的是「亮度 ≥ 200 且上下 2 px 内有深色描边」的像素——日志字是白字带黑描边，成片的亮背景（地板、招牌）周围没深色。整块日志压在亮色场景上时，裸亮度会把相邻几行粘成一条 89 px 高带子，再被行高上限整块丢掉（实测因此丢了整行收益）。所以**过高的带子不直接丢**：在带内按描边重新分带，切出来的行左右边界也按描边收紧（否则亮背景块被裁进去，Otsu 阈值被拉偏，整行读成乱码）。正常高度的带子照旧按裸亮度定左右边界——全部改成描边会把裁剪边界挪动几个像素，Tesseract 跟着翻字，老样本（756 × 798）上已实测变差。
- 预处理：裁行带留 2 px → 双线性放大 3 倍 → **每行单独 Otsu** → 反相成白底黑字。判文字用严格大于阈值，用 `>=` 会把背景算成文字、整行变黑。
- 已知固定误读：`▶`→`5`/`5p`/`pg`/`p`，`×`→`X`/`※`/`メ`/`ぶ` 或直接吞掉，`◉`→`6ぐ`/`で`，`潜水艦`→`替水艦`/`深水艦`。这些字符不在物名里，先剥噪声再匹配词表。
- 实测（756 × 798 样本、26 行）：26/26 行读出内容，入手行物名 14/14、数量 14/14 正确，合计 779,378 vs 真值 779,434（差 56，全是两条被吞掉 HQ 标记的エメラルド）。
- 实测（1197 × 877 样本、26 行文本，日志下半压在亮色地板上）：收益行 16/16 入账，物名 16/16、数量 16/16、HQ 6/6 正确，合计 227,110，与按真值逐行手算一致。修之前是 15 行（最后一行被粘成高带子整块丢掉）、3 行未命中词表、3 行未标明艇。

## 解析与匹配

- 行模板不认固定符号，只认结构：以「を入手」结尾、末尾是数字、数字前是噪声字符（`×`/`X`/`※`/`メ`/`ぶ` 等）、再前面是「は」加链接标记。实现在 `Infrastructure/Parsing/JapaneseLogLineParser.cs`。
- **链接标记不逐一列举**：日文物名一律以假名或汉字起头，所以「角色名は」之后直接跳到第一个假名/汉字（`▶` 被读成 `5`/`5p`/`pg` 这类随机串，列举追不上）。整串都被削空时保留原样，让它以「未命中」露出来，不能当成解析失败悄悄丢掉。
- **潜艇行只认「水艦「」+「」の探索完了」**：日志底部那几行压在亮色场景上、带半透明，OCR 常把第一个字读错（实测 `替`、`深`），而「水艦「…」の探索完了」这个组合在日志里只属于这一行，少认一个字不影响唯一性。
- 词表匹配用编辑距离，上限 `min(2, 物名长度/4)`；距离相同时按卖店价降序，默认取贵的。实现在 `ItemMatcher`。
- **歧义必须显式标出，不能静默取第一个**。真实案例：OCR 把「高級首飾り」读成「高級括飾り」，到「首飾り」与「耳飾り」距离都是 1。
- **HQ 不可靠**：`◉` 经常被 OCR 吞掉，而 HQ 直接影响单价。确认界面必须提供可切换的 HQ 开关，不能只靠识别；物名不能 HQ 时开关置灰。
- 确认界面每行可取消勾选（不入账）、改数量、切 HQ、在歧义时选候选、给词表外物名手填单价、改艇归属。合计实时重算。艇归属下拉里是**角色名下所有艇 + 未标明**，不是只列本批出现过的——艇名读歪或两艘串在一起时，得能改回去。
- **层级是 角色 → 艇 → 记录**（2026-10-27 加的）。归属凭据是聊天框里的「潜水艦「X」の探索完了」行，它出现在收益行**之后**，所以要先攒入手行、遇「探索完了」再整批结算给那艘艇。一次读取里有几艘艇就写几笔记录。没等到归属的行 `SubmarineName` 留空，统计里是「未标明艇」。
- **归属必须在整段有序聊天缓冲上算**，不能只拿「本轮新增的行」去解析——那样常常拿不到后面那行「探索完了」，归属会算错（实测把 Cranberry 的一笔记成了 Blackberry）。正确流程：整段扫描 → 完整条目表 → 用「艇名 + 原始行」作键去重 → 只落新条目；未等到「探索完了」的条目不结算。同名道具分属两艘艇时不能被并成一条。确认界面每行有艇归属下拉，人可纠正。
- **艇名要先对回已有的艇，再落库**（2026-11-23 加）：OCR 把艇名读歪一个字就会凭空造出一艘艇。实测一次截图把 Blackberry 读成 Blackberrvy、Blueberry 读成 Blug5erry、Strawberry 读成 Strawberrv，一落库就多了三艘各一条记录的艇，按艇统计从此对不上。做法是 `Application/Records/SubmarineNameMatcher` 的两档阈值（都按名字长度缩）：唯一一艘落在「可以直接改写」那一档才改写；落在只宽一档的「给候选」范围里的一律改成未标明并把人叫过来选，既不猜也不新建；两档都不沾的才当新艇。8 字以下的艇名不自动改写——「Sub1」「Sub2」这种编号命名差一个字就是另一艘。识别完与落库前各刷一次角色名下的艇名，界面上的解析过期也不会造艇。
- **角色按行归属，没有默认角色**（2026-11-28 改，之前是「默认角色/没默认取第一个」）。`JapaneseLogLineParser.TryTakeActorPrefix` 拆出「<角色名>は」里的角色名（`ActorNameLimit = 40`，顺带削掉敬称「さん」），`RecognizedLoot.CharacterName` 带着它一路走到确认行。`OwnershipResolver` 把读到的角色名对回已登记的角色，落库时按「**角色 + 艇**」分组，一个组合一笔记录——多角色同一天收艇各记各的。
- **对不上就停下，不猜也不新建**：`NameMatcher` 两档阈值（唯一一个落在 `AutoDistance = 2` 内才自动改写；再宽一档只给候选），角色名读歪一个字（`Tilna` → `Tiina`）会改写并标出来，像但不是唯一/没登记过/同名不同服的都置空等人在行内选。有任一行没选角色就不许入账（`CanSave`），因为静默算到别人头上比不入账更糟。
- **比对前抹空格、统一小写**（`NameMatcher.NormalizeKey`）：整行在解析入口就削了空白（OCR 常在字间插空），角色名会变成 `TiinaBranford`；玩家手填也不会照抄游戏里的写法，`tiina branford` / `TIINA BRANFORD` 都很正常。按大小写敏感去比，前者只是「读歪一个字」要反复提示，后者会被当成没见过的名字——整批收益认不出角色，艇还会被当成新的再建一艘。角色页查重（角色名、艇名）用同一个口径，`RosterEditor` 不会让 `Blackberry` 和 `blackberry` 同时存在。
- 合并键是「`ItemId` + 品质」，词表外物名用物名当键（否则不同未知物因 `ItemId` 都是 0 会被并成一条）。数量为 0 的行丢弃。
- **一次收艇的多笔记录一次提交**（`ILootRecordRepository.AddRangeAsync`，单个事务）：按「角色 + 艇」拆出来的几笔要么全进、要么一笔都不进。逐笔提交时中途失败会留下半批——用户看到「写账失败」，账上却已经有几笔，之后对不上的时候最难查。失败提示也写明「本次没有写入任何记录」。回归测试 `PersistenceSmokeTests.WritingSeveralRecordsAtOnceIsAllOrNothing`（用两条同 ID 记录制造第二笔必失败，先红后绿验证过）。
- 写完清场（清图、清行）。记录可在统计页看与删。
- 识别结果必须人工确认后才落库。

## 计价

- 潜艇产出全部卖店，不查市场价、不联网取价、无价格缓存。
- 卖店价 = XIVAPI v2 `Item` 表的 `PriceLow`（不是 `PriceMid`，那是 NPC 售价）。日文名按 `language=ja` 取。
- **HQ 卖店价 = `ceil(NQ × 1.1)`**，整数写法 `(nq * 11 + 9) / 10`。价格表只存 NQ 价，HQ 现算。取整方向已用五个道具的 NQ/HQ 双价验证过（见 `PLAN.md` 6.5.1），不是四舍五入。
- `CanBeHq` 为假的物名，OCR 若读出 `◉` 一律按误识处理，价格按 NQ。

## 金额显示

- **金额用 long，不用 int**：每天四艇约 360 万 Gil、一年 3.6 亿，int 上限 21.4 亿，六年左右溢出（统计页抛 OverflowException，已用 30 亿数据复现过）。
- **主显示是概数「141.8 万 Gil」（最多一位小数，截断），副行小字才是精确值**，别反过来。
- 门槛满一亿才换「亿」，整数截断所以不会出现「10000 万」。换单位门槛正好一亿（没满仍是「万」），小数位截断不四舍五入，否则 9999.99 万会变成「10000 万」。
- 已铺到四张卡、三种占比行、记录行、趋势纵轴、记账页汇总。容量上一年约 1.2 MB、十年约 11 MB。

## 界面与交互

- **操作反馈走浮层，不占布局**：六个页面的状态消息统一由 `Controls/ToastHost` 显示——页面底部居中、4 秒淡出、不挡鼠标。原来每个页面都有一行内联状态文字，出现时会把下面的内容整体推下去。浮层直接订阅 `DataContext` 的 `PropertyChanged`（属性名 `StatusMessage`），**不绑文字**：ViewModel 连续两次赋同一段文字时，Avalonia 的 `StyledProperty` 会因值相等跳过更新，只有走事件才能让「连拖两次」「连存两次」每次都重新弹出。各 ViewModel 的 `StatusMessage` 因此也改成手写属性，每次赋值都 `OnPropertyChanged`，不用 `[ObservableProperty]`（生成 setter 同样会跳过相等的值）。主窗口侧栏底部平时留空：原「当前状态」卡（载入 N 个角色 / 无角色提示）已删，只在启动检查发现新版本时显示一行更新提示（`MainWindowViewModel.UpdateNotice` / `HasUpdateNotice`）。
- **界面主题有「默认」（原版白底灰边蓝强调，默认）与「暖纸账本 + 浅松绿」两套**（2026-12-27 换肤后补主题切换并改默认；所有顶层卡片统一用 `CardBrush`，`CardSoftBrush` 只用于卡片内部嵌套块、chip 与拖放区，避免同页出现两种卡片底色）：`App.axaml` 固定 `RequestedThemeVariant="Light"`，初始 `FluentTheme` 调色板 `Accent=#3C7A5E`，并合并 `Styles/LedgerTheme.axaml`（暖纸画刷：`PaperBrush` `#F8F5EE`、`SideBrush` `#F8F5EE`（与页面底同色，靠右侧 1px 分隔线区分）、`CardBrush` `#FCFAF4`、`CardSoftBrush` `#F4EFE4`、`HairlineBrush` `#DED5C4`、`FieldBrush` `#FFFDF8`、`FieldBorderBrush` `#D6CCB9`、`InkBrush` `#211F1B`、`MutedBrush` `#7A7263`、`AccentBrush` `#3C7A5E`、`AccentSoftBrush` `#E4EEE7`）与 `Styles/LedgerStyles.axaml`（`Border.card` 圆角 4、纸面按钮、`Button.accent` 绿底）。视图里主题画刷一律 `{DynamicResource XxxBrush}`，别写回半透明灰 `#40808080` / 蓝 `#5B8DEF`；正文与数字统一用系统无衬线（窗口根设一次 `FontFamily`）；2026-12-27 试过 Georgia 衬线数字，用户反馈辨识度低，已改回无衬线。`LedgerStyles.axaml` / `LedgerTheme.axaml` 按采纳稿 A「纸面描边」把常用控件全部收口（2026-12-27 全面实装）：普通按钮 12 号字、28 高、padding `12,0`、圆角 3、米白底 `#FFFDF8` + 1px `#D6CCB9` 边，悬停 `#F4EFE4`、按下 `#E7E0D0`，禁用浅边 `#E6DFD2` + 灰字 `#A79E8C`（不再整体降透明度）；`Button.accent` 松绿实心白字，`Button.danger` 浅红底 `#F3E0DC` + 深红边字，`Button.link` 透明底绿字，`Button.icon` 28×28 纸面方钮（`.danger` 红褐色图标）。字段统一 28 高、12 号字、圆角 3：`TextBox` 聚焦绿边 + 2px 浅绿外圈（`BoxShadow 0 0 0 2 #E4EEE7`）、校验失败红褐边、禁用浅边灰字；`ComboBox` 的 Fluent 资源与弹层（`ComboBoxDropDownBackground` 等）改成纸面底/米边/圆角 4，选中项浅绿底深绿字；`CheckBox` 换成自定 ControlTheme（16×16 圆角 3，选中松绿实心加白勾）；`NumericUpDown` 换成 `LedgerNumericUpDownTheme`（外层 28 高纸面框，内层 TextBox 26 高，右侧两个 24×26 透明小按钮用 10×10 的加减几何，悬停浅米、按下略深），修掉 Fluent 默认 32 高 ButtonSpinner 在 28 框里被裁切的问题；`CalendarDatePicker` 换成 `LedgerCalendarDatePickerTheme`（纸面字段 + 右侧小下拉箭头，弹层是纸面 Border + 自定 `CalendarItem` / `CalendarDayButton` 主题：头部月份加 28×28 方形 ‹ › 按钮，日格 33×26 圆角 3，选中实心松绿、今天绿框、相邻月灰字），修掉 Fluent 默认日历按钮内容在 28 高字段里显示成一个小点的问题。`Button.seg`、导航按钮（30 高）之外不再各调高度；`FlyoutPresenter` 也是纸面底。`App.axaml` 的 `ColorPaletteResources` 把整套 Fluent Light 调色板换成暖纸色（`RegionColor`、`AltHigh`、`BaseHigh`、`Chrome*`、`ListLow/Medium` 等），下拉弹层、日历、菜单、悬停和选中不再有系统灰与蓝色。

**主题切换（默认原版配色 / 暖纸账本，2026-12-27）**：`AppSettings.UiTheme` 存 `Classic`（默认，界面选项名「默认」）或 `Paper`（「暖纸账本」），设置页「主题配色」下拉首项为「默认」，调用 `SettingsService.SetUiThemeAsync` 并即时生效。`App.Initialize` 加载 XAML 后先调用 `ThemeManager.Apply(UiTheme.Classic)` 以原版配色铺底并捕获暖纸原值；`App.OnFrameworkInitializationCompleted` 在读到设置后再调用 `ThemeManager.Apply(startupSettings.UiTheme)`，所以缺省是原版且首次显示不闪暖纸。`Services/ThemeManager` 是唯一配色入口：① 把两组画刷（基础画刷 + `TextControl*` / `ComboBox*` / `CalendarView*` / `CaptionButton*` 等 Fluent 资源画刷）以新 `SolidColorBrush` 写入 `Application.Current.Resources`，首次应用前先从 XAML 当前值捕获暖纸色以便切回；② 改写 `FluentTheme.Palettes[ThemeVariant.Light]` 的整套 `ColorPaletteResources`（`RegionColor`、`AltHigh`、`BaseHigh`、`Chrome*`、`ListLow/Medium` 等；非 `Accent` 属性不主动发通知，最后写 `Accent` 触发 `ResourcesChanged`）；③ 替换 `FocusRingShadow` / `PopupShadow` 两个 `BoxShadows` 资源。**凡主题相关画刷引用必须用 `DynamicResource`**（`StaticResource` 在切换后仍是旧对象）；`BoxShadow` 因是值类型也走 `DynamicResource` 资源，不要写死绿色外圈 `#E4EEE7`。代码自绘控件（`TrendChart`、`ToastHost`、角色页拖拽幽灵/勾选框）用 `ThemeManager.GetBrush(key)` 取当前画刷，并在 `OnAttachedToVisualTree` / `OnDetachedFromVisualTree` 订阅/退订 `ThemeManager.ThemeChanged` 后重绘（`TrendChart`）或重设画刷（`ToastHost`）。原版配色：纸面/卡片 `#FFFFFF` / `#FAFAFA`、边线 `#DFDFDF`、墨色 `#000000`、灰字 `#666666`、强调色 `#0078D4`（悬停 `#106EBE`、按下 `#005A9E`、浅底 `#E6F2FC`）、危险色 `#E05555`、警告 `#C08030`；Fluent 调色板取 Avalonia 默认 Light 值（`AltLow=#33FFFFFF` 等半透明值，不再用暖纸的实色近似）。新增主题测试 `ThemeSwitchTests`（在 `LocalizationCollection` 中串行）：验证画刷/调色板切换与恢复、已加载视图（设置页卡片背景）随 `DynamicResource` 即时重绘、选中下拉时持久化 `UiTheme`、首项为「默认」、`TextBox` 聚焦外圈 `FocusRingShadow` 跟随主题。
- **主题的两个坑**：①测试用的 `TestApplication` 不是真正的 `App`，必须同样合并 `LedgerTheme.axaml`（`ResourceInclude`，含暖纸初始画刷与 `FocusRingShadow` / `PopupShadow`）与 `LedgerStyles.axaml`（`StyleInclude`），否则视图里的 `DynamicResource` 找不到画刷、控件也没有纸面样式；URI 用程序集名 `avares://FFXIVSubmarineLedger/`（csproj 的 `AssemblyName`）而不是工程名，`Styles\**` 还要在 csproj 里显式列为 `AvaloniaResource`。②按钮换色要同时写 `Button` 自身属性（Background / BorderBrush / CornerRadius / Foreground）和 `/template/ ContentPresenter#PART_ContentPresenter`；只写模板层对普通按钮不起作用，Fluent 默认外观优先。`StatisticsPageView` 的分段按钮用 `Button.seg` + `Classes.active`，不用 `RadioButton` / `ToggleButton`。
- **窗口标题栏是窗口内容顶部的 `Views/TitleBar` 控件**：Windows 10 系统标题栏不能设任意颜色，两个窗口仍设 `ExtendClientAreaToDecorationsHint="True"` + `ExtendClientAreaTitleBarHeightHint="36"`，保留 Avalonia 12 托管装饰的边框、阴影、缩放热区和拖动区域，但自带的标题文字与按钮层（`PART_TitleTextPanel`、`PART_OverlayPanel`、`PART_PopoverFullScreenButton`）由 `Views/WindowChrome.Apply` 隐藏，标题栏改画在内容顶部 36 高的一行：图标、12 号灰字标题、右侧 42×36 的最小化 / 最大化（还原）/ 关闭按钮（悬停浅米底，关闭悬停深红底白字）。图标用 10×10 的矢量 `Path`（1px 线宽、坐标落在半像素边界上保持锐利）：最小化 `M 0,5.5 L 10,5.5`、最大化 10×10 方框、还原两个叠框、关闭两条 45° 斜线；标题栏底线用叠加的 1px `Border` 画在底部，不占布局高度，按钮满 36 高让图标居中对齐整数像素。拖动与双击最大化由根 `Grid`（`Background="{StaticResource PaperBrush}"`）的 `PointerPressed` 处理，空白区域才能命中；处理器先用 `IsInsideButton` 沿视觉父链排除按钮，否则按钮点击会冒泡成拖动。之前事件挂在没有背景的内层 `Grid`，只有文字/图标所在的局部能命中，空白处点不动、双击无效（2026-12-27 修，`ShellLayoutTests.TitleBarBlankAreaIsHitTestableAndButtonsStillClick` 钉住空白区可命中且最大化按钮仍能点击）。之前用 `Segoe MDL2 Assets` 的字符（`E921` / `E922` / `E8BB`）画图标，字号 10 加 35 高按钮让线条粗细不匀、位置偏半像素，明显不如 Windows Terminal 的图标锐利（2026-12-27 改）。Avalonia 12 删了 `ExtendClientAreaChromeHints`，写它会报 `Unable to resolve suitable regular or attached property ExtendClientAreaChromeHints`；`ColorPaletteResources` 没有 `ChromeMediumHigh` 属性。踩过的坑：托管装饰自带的标题栏按钮依赖 `CaptionButtonForeground` / `CaptionButtonBackground` / `CaptionButtonBorderBrush` 资源，应用里没定义时字形为空白、按钮占位但看不见；且全局 `Button` 样式会把它们的 36 高改成 28。现在不再用那套按钮。
- 界面骨架：左侧 220 px 侧栏（内边距 14，品牌名 14 号、副标题 11 号，导航项 36 高、14 号字、圆角 4、项间距 2）+ 「页头/内容」；导航按 `Classes.nav="True"` 加 `Classes.active` 绑定当前页，选中项与分段按钮一致用实心松绿 `AccentBrush` 底 + 白字 `AccentInkBrush`（悬停 `AccentHoverBrush`、按下 `AccentPressedBrush`），页面切换靠父 `Panel` 的 `IsVisible`，不用单独的导航控件；判断子页当前是否可见要用 `IsEffectivelyVisible`。标题栏底部 1px 分隔线用 `BorderThickness="0,0,0,1"`，不要用 `Height="1"`：显式高度在 125% 缩放下会被布局取整成 2 个物理像素。
- **收益统计页**（按原型 11 返工后的样子）：顶部工具行（期望 / 实际分段按钮 + 统计范围文字，右侧日期范围按钮 + 导出 CSV）→ 4 张 KPI 卡 → 走势卡（标题行带「最近 N 天」小字 + 按日 / 按月，柱状图）→ 「占比」一张卡三个页签（角色 / 按艇 / 道具）。占比每个行只有名字 / 条 / 金额三列（不再显示次数与精确值副行）。角色 1 对 4 艘艇，并排两张占比卡高度对不齐，所以收进一张卡由 `StatisticsPageViewModel.ShareView` 切换（默认角色，`ShowCharacterShare` 等三个命令，切换不重算数据）。之前独立的「角色占比 / 按艇占比 / 道具占比」三张卡已合并，旧标题 key 删除。
- **明细在「收艇记录」页，不在统计页**。**角色/艇筛选固定在标题栏**（`MainWindow` 那块，绑 `ActiveFilter`），收艇记录页与收益统计页各持一份 `RecordFilter`，样式一致、互不影响。日期范围按钮 2026-12-27 从标题栏移到各页面的工具行（`Views/RangeFilterButton`，绑定页面自己的 `Filter`），标题栏只剩角色/艇两个下拉；`ShellLayoutTests` 仍断言标题栏里两个筛选 ComboBox。`ShellLayoutTests` 会断言筛选在标题栏、其他页没有筛选、导航顺序是「收艇记账 → 收益统计 → 收艇记录 → 角色管理 → 设置」（统计在明细之上）。
- **两页各自加载数据**：`LedgerPageViewModel` 与 `StatisticsPageViewModel` 都从仓储自己读，不共享筛选结果——用户要求筛选互不牵连。
- **收艇记录页每行的排版**：左起日期 → 两行块（上行艇名加粗、下行「角色 @ 服务器」）→ 物品明细 → 右端金额两行 → 删除按钮。角色行必须放得下完整名字，别用固定窄列（`LedgerLayoutTests` 会量宽度断言）。
- **改界面别靠开窗口截图**（会打断用户）：①`dotnet test --filter XamlGridColumnTests` 静态检查 `Grid.Column`/`Grid.Row` 是否超出 Grid 的列数——写错列号 Avalonia 不报错、控件会压到别的东西上（「已入账记录」的金额压到删除按钮就是这么来的）；②`PROBE_OUT=<png> dotnet test --filter RenderProbe` 用 headless + Skia 把统计页渲染成 PNG 自己看。
- **窗口位置**：`MainWindow.EnsureOnScreen()` 会把跑到屏幕外的窗口拉回主屏中央（拔显示器、改分辨率或缩放后可能发生）。
- **界面品牌**：侧栏写英文产品名 `FFXIV Submarine Ledger` + 一行本地化副标题（中文「潜艇收益统计」/ 日文「潜水艦収益集計」）；窗口标题也是这个英文名。

## 启动、诊断与外部干扰

- **建表必须在组合根里、读设置之前**（2026-11-28 修）：界面语言在开窗前就要定下来，所以要读设置；而设置存在 `settings` 表里。建表如果排在组合根构造之后，全新安装必然在第一次启动就报 `no such table: settings`（v0.1.0–v0.1.2 三个版本都是这样，开发机上因为库早就建好了所以看不出来）。现在 `ApplicationComposition` 构造的第一件事就是 `database.Initialize()`，`App.axaml.cs` 里不再重复调。回归测试在 `Desktop.Tests/FreshInstallTests`：空目录能装配、同一目录能装配两次。
- **启动顺序、单实例与诊断**：先在后台创建 `ApplicationComposition`、读取设置并套用主题，建好 `MainWindow` 与 `MainWindowViewModel`，等 `InitializeAsync` 把首屏数据加载完，才开始显示主窗口（`App.CreateAndShowMainWindowAsync`，通过 `Dispatcher.UIThread.Post` 启动；期间 `desktop.ShutdownMode = OnExplicitShutdown` 保持循环存活）。这样用户第一眼看到的就是加载完成后的界面，不出现空白框或「正在加载…」阶段。显示前先用 `WindowReveal.Hide` 给顶层 HWND 设置 `DwmSetWindowAttribute(DWMWA_CLOAK=13, 1)`，在 `Show()` 之前把窗口从 DWM 合成隐藏，避免 `Show()` 到隐藏生效之间的白框竞态；`Show()` 后用 `TopLevel.RequestAnimationFrame` 等两次渲染回调（第一次落在首轮渲染调度，第二次在其后渲染节拍，确保首帧已提交给合成器，最多等 2 秒超时兜底），再设置 `DWMWA_CLOAK=0` 显形。全程不改 `WS_EX_LAYERED`、不切换窗口样式、不调用 `SetWindowPos(SWP_FRAMECHANGED)`，也不会触发 DWM 重合成；窗口句柄用 `TryGetPlatformHandle` 经 `GetAncestor(..., GA_ROOT=2)` 取顶层 HWND。窗口真正可见后（未 cloak，或 cloak 解除成功）才置 `Program.MainWindowVisible` 并发起启动检查更新，避免慢网络在启动后突然插入侧栏提示；cloak 解除失败会间隔重试一次并记录日志，看门狗按 `MainWindowVisible` 判断窗口是否真正出现。`MainWindow.OnOpened` 里隐藏托管装饰部件与屏幕位置修正都在 cloak 期间完成，布局稳定后才显形。数据库被旧进程占用等慢启动期间窗口尚未出现，由 20 秒看门狗在 `startup.log` 写出原因并弹消息框，致命启动错误同样弹系统消息框而不是静默退出。有单实例互斥，第二个进程把已有窗口叫到前台后退出。启动路径每一步都写 `%LocalAppData%\FFXIVSubmarineLedger\logs\startup.log`（含 pid）。SQLite `DefaultTimeout=5`，库被锁时快点报错，不干等。
- **软件渲染开关**：`--software-render` 或环境变量 `FFXIVSUB_SOFTWARE_RENDER=1`。显卡驱动初始化挂住时用它绕过。
- **MacType 会弄死这个程序**：MacType 钩 GDI/DirectWrite，Avalonia 的字体与渲染初始化正好走那条路，被挂钩后卡死在平台初始化（`AppBuilder 已构建` 之后、`App.Initialize` 之前），表现是「进程在跑、窗口不出来」。**改 exe 名字后必须把新名字加进 MacType 的排除列表**——2026-10-28 从 FFXIVSubLedger.exe 改名成 FFXIVSubmarineLedger.exe 后，旧排除规则失效，用户就撞上了。排查时先看 `logs/startup.log` 停在哪一步，卡在 `AppBuilder 已构建 → App.Initialize` 之间基本就是这类外部字体/渲染钩子。
- **命名**：项目名、仓库、解决方案、程序集、可执行文件、数据目录全部是 `FFXIVSubmarineLedger`（早期叫 `FFXIVSubLedger`，2026-10-28 统一改名）。旧数据目录 `%LocalAppData%\FFXIVSubLedger` 在首次启动时整体搬到新目录，两个都在就都不动。
- **别在 artifacts/publish 里直接跑 exe**：那是打包中转目录，`tools/publish.ps1` 每次都整个删掉重建，在里面运行会撞上文件被替换。给人用的目录是解压出来的 `artifacts/run`（或 zip 解压到任意位置）。

## 数据库与备份

- 数据库在 `%LocalAppData%\FFXIVSubmarineLedger\subledger.db`。
- 老库升级：`Initialize()` 会用 `pragma_table_info` 检查缺列并 `ALTER TABLE ADD COLUMN`，不要求用户重建库。备份格式已升到 `Version` 2（含艇），导入只认当前版本。
- `submarines.is_counted` 走的是同一条加列路径，旧库默认 1。`BackupSubmarine.IsCounted` 可空，旧备份缺这个字段按计入处理。
- **备份（设置页）**：导出是明文本 JSON（当前 `Version` 2 = 导出时间 + 角色 + 部队 + 艇 + 记录 + 明细）；导入是**整体替换**，单事务删空再写入，导入前自动存 `<数据目录>/backups/before-import-<时间>.json`。版本不认识就拒绝，不猜迁。导入前还会逐条用 `CharacterProfile.Normalized` 校验角色的可选资料（房区白名单、区号、号地/号室范围），非法就整份拒绝且不交给存储层；旧备份缺省的可选字段按空值处理。设置表暂不在备份里（补时要升版本号）。
- 统计口径在 `Application/Records/LootStatistics`：日均 = 总收益 ÷ 自然日跨度（含首尾），不剔除无记录日；另有按道具与按角色的占比。
- **每艘艇可以退出统计**（`Submarine.IsCounted`，角色页艇胶囊里的勾选框）：关掉的艇，它的记录不进任何总数、占比与趋势，收艇记录页和导出照旧全量。艇还在练级时带回的东西值不了几个钱，混进来会把日均和期望压低；等它能正常产出再打开，不追溯、不改任何一条记录。`SubmarineId` 为空的记录不受影响——日志没写艇名，跟用户主动关掉不是一回事。过滤在 `StatisticsPageViewModel.Scope` 里做，开关变化经 `SubmarinesCountedChanged` 让统计页重算。
- **月均、年均有两套口径，界面右上角切换**（v0.1.19）：
  - **期望**（默认，`AveragePerMonthExpected` / `AveragePerYearExpected`）：按当前速度外推，等于日均 × 30.44 或 × 365。分母是折算月数/年数，不完整的月按覆盖天数占该月天数的比例计（`FractionalMonths` / `FractionalYears`）。把只有 4 天的 10 月当成整月会把期望压低三倍，这是这套口径存在的原因。月均门槛是满一个自然月，年均门槛是**满 45 天**（`MinDaysForYearEstimate`），不再等一整年。
  - **实际**（`AveragePerMonthActual` / `AveragePerYearActual`）：只统计完整落在区间内的自然月/年，分子也只取那些月份/年份自己的收益（`CompleteMonths` / `CompleteYears`）。没有任何完整月/年时为 null，卡片显示「—」加原因。
  - 切换只换显示，不重算：`StatisticsPageViewModel` 缓存最后一次 `LootStatisticsSnapshot`，两套值算统计时一次算好。趋势图（`Desktop/Controls/TrendChart`）是自绘的柱状图，不引图表库，空档补 0，日/月可切（2026-12-27 由折线面积图改成竖柱，与原型一致）。CSV 导出带 UTF-8 BOM（不带则 Excel 读中日文乱码）。

## 角色管理与艇改名

- **角色卡一屏看完**：角色名、服务器、名下每艘艇的名字**横排**成小胶囊，摆在同一张卡里。缺省不写「还没有潜水艇」这类空话，没有艇就什么都不显示——中文界面也不用「潜水艦」这个日文词（2026-11-28 用户指出）。
- **新建时就能填艇名**：添加区固定 4 个位置（游戏上限 4 艘），占位写「艇名 N（可留空）」。空着的跳过，填了就在建角色的同时把这艘登记下来——不用等第一次收艇才让名字从日志里冒出来。
- **编辑态至少 4 个位置**：已有的艇按顺序占前几个（带当前名字），不足 4 个时补空位。空位填了名字保存时新建，空位继续空着就跳过。艇超过 4 艘时全部列出来——不能因为「游戏上限 4 艘」就把多出来的藏起来，那样用户既看不到也删不掉。
- **趋势图是自绘的，交互也得自己画**（`TrendChart`）：控件本身没有 tooltip，只有坐标轴上的最大值。`OnPointerMoved` → `IndexAt(x)` 换算到最近的点 → 画虚线、圆点、一个写着「日期 + `GilFormat.Full` 精确金额」的小框（顶边翻转、左右夹紧）。`HoverAt(x)` 是给渲染探针用的同一入口，看图和真实操作走一条路。
- **艇顺序靠自绘拖拽**：系统拖放（`DragDrop.DoDragDropAsync`）在本窗口内拖动时不画任何预览，用户按住胶囊没有任何反馈，以为没生效。现在改为在 `DragLayer`（覆盖在 ScrollViewer 之上的 Canvas）上画幽灵：按下即 `Pointer.Capture`，超过 4px 后画一个与胶囊同尺寸的 `Border`（背景与文字前景取自源胶囊，深色主题下也读得清），源胶囊降到 0.35，目标位置画 2px 蓝线，松手按左右半区决定插到目标之前还是之后，幽灵 140ms 淡出。幽灵不用 `RenderTargetBitmap` 截图：Avalonia 12 在 `Bounds` 非零或 Dpi 非 96 时截出的内容会错位，把相邻胶囊的文字画进来。命中判定用 `Classes="chip"` 定位外层 `Border`，不能用「DataContext 是艇」判断，否则会命中胶囊内部的文字或勾选框。`PointerCaptureLost` 要调 `EndDrag`，否则捕获丢失后残留的 `_dropTarget` 会在下一次普通松手时被写进库。`MoveSubmarineAsync` 的 `after` 参数要处理「源在目标之前时移除会改变目标索引」，不能直接 `Move(from, to)`。headless 测试里 `MouseMove` 不携带按键状态，所以拖动结束只认 `PointerReleased` 与 `PointerUpdateKind.LeftButtonReleased`。
- **`CalendarDatePicker.SelectedDate` 是 `DateTime?`**，不是 `DatePicker` 的 `DateTimeOffset?`（v0.1.15 踩过）：绑错类型界面上直接出现 `InvalidCastException` 红字。`RecordFilter.RangeStart/RangeEnd` 因此用 `DateTime?`。`RecordFilterTests.CalendarPickerWritesStraightIntoTheFilter` 盯住这条绑定。
- **日期筛选的入口是图标按钮**：`Classes="icon"` + `Classes.active="{Binding HasRange}"`，选中态是淡蓝底 + 蓝边；当前区间放在 `ToolTip.Tip="{Binding RangeLabel}"`，按钮上不再写字。
- **`RecordFilter` 每次筛选变化只发一次 `Changed`**：改角色时 `OnSelectedCharacterChanged` 走 `RebuildSubmarines(notifyChanged: true)`，重建潜艇列表期间用 `_suppressChanged` 压住 `SelectedSubmarine` 的变更，重建后若潜艇选中项变了或调用方要求通知，就发一次；`Reset` 整个重建过程压住通知，最后统一发一次。之前改角色传了 `notifyChanged: false`，选回「全部角色」时不发 `Changed`，页面数字不刷新（2026-12-27 修）。`RecordFilterTests.CharacterAndSubmarinePicksNotifyIncludingBackToAll` 钉住角色 → 艇 → 全部角色 → 另一个角色的通知次数与筛选结果。
- **日期范围筛选在 `RecordFilter`**（v0.1.14）：`RangeStart` / `RangeEnd`（`DateTimeOffset?`，空 = 不限），`Apply` 里按 `record.Date` 比较，只给一头就那一头不限，两头反了按区间理解（先交换再比）。界面是页面工具行的 `Views/RangeFilterButton`（按钮 + `Flyout`，两个 `CalendarDatePicker`），按钮上显示 `2026-11-01 ~ 2026-11-29` 或「全部日期」；`RangeLabel` 依赖 `Loc`，`MainWindowViewModel.Relocalize` 要调 `Filter.Relocalize()`。
- **筛选与趋势窗口是叠加的**：先按角色/艇/日期筛出 `_filtered`，趋势再在它上面套最近 90 天 / 24 个月。别把窗口挪到筛选之前，否则「选了这三个月却只看到最后 90 天」会变成「只看到全库最后 90 天」。
- **标题栏塞不下就把最小宽度调大**：`MainWindow` 的 `MinWidth` 从 960 提到 1040（多一个筛选按钮后 960 会把页面标题挤掉字）。改标题栏前先渲染一张 1040 宽的整窗图看。
- **趋势图有窗口，别处没有**（v0.1.13）：`LootTrend.Compute(..., maxPoints)` 只截最后 N 个点（每日 90、每月 24，常量在 `StatisticsPageViewModel`），起点跟着后移、终点仍是最晚一笔。**只影响趋势图**：总计、日均月均年均、角色/艇/道具占比、CSV 导出都走 `_filtered` 原始记录。图上必须写清这一段（`stats.trendWindowDay` / `stats.trendWindowMonth`），否则看起来像数据丢了。
- **趋势范围没有上限**（历史背景，窗口引入前的状态）：`LootTrend.Compute` 只按筛选后的记录取「最早到最晚」，中间补 0，没有天数/月份截断，也没有时间筛选器。数据跨两年就是 730 个日点，点距会小于 1 像素，`IndexAt` 仍然按最近点报值。真要限制得先想清楚「总计」和「趋势」的口径要不要一起变。
- **备份必须跳过 `.update-backup` 残留**（v0.1.11）：v0.1.5 的备份 bug 会在安装目录**内部**造出一层层 `.update-backup`，有的嵌套几百层。备份时若把它整棵复制过去，目标路径更长，直接撞 260 字符上限 → `The path ... is too long`，更新失败。`DirectoryMirror.Copy(..., skipDirectoryNames: [BackupSuffix])` 整棵跳过（改成逐层遍历，遇到就不进去），更新成功后用 `\?\` 长路径前缀删掉残留。
- **报错文案要截断**：超长路径能占满整屏，提示里只留首尾各 200 字符并标出总长度；完整内容在 `update.log` 里。
- **`--cleanup-update` 那个进程就是新版本本体**：它写 `started.txt` 之后**必须继续进 UI**，不能 `return true`（那样等于「更新完程序自己关掉」）。写确认是同步的（更新器靠它判断成败，且 .NET host 起不来时这行根本不会执行），等更新器退出与删暂存目录放后台线程，主线程立刻开界面。v0.1.10 修。
- **`AppContext.BaseDirectory` 末尾带分隔符**：拿它拼路径必须 `Path.TrimEndingDirectorySeparator`。`安装目录 + ".update-backup"` 会得到「安装目录\.update-backup」，备份时边复制边枚举自己，永远复制不完——v0.1.5 → v0.1.8 的自动更新就是这么卡死的，更新器进程一直挂着、用户看不到任何提示。备份路径统一走 `WindowsDirectoryUpdate.BackupPathFor`。
- **暂存目录只上溯一层**（`StagingDirectoryFor`）：解压目录是 `<staging>\package`，父目录才是 `<staging>`。多上溯一层就是整个 `%LocalAppData%\FFXIVSubmarineLedger\updates`，`--cleanup-update` 会把别的暂存一起删掉。
- **更新失败必须让人看见**：更新器是主程序退出之后才跑的，静默失败等于「点了安装，程序凭空消失」。失败分支先 `Process.Start` 原来的版本，再弹原生 `MessageBoxW`，附原因和日志路径。
- **目录复制禁止目标在源内部**：`DirectoryMirror.Copy` 直接抛 `InvalidOperationException`，别让它卡在枚举上。
- **显示顺序由玩家拖出来**：`submarines.sort_order`（老库靠 `EnsureColumn` 补列），读取 `ORDER BY sort_order, name`，新登记的艇排在最末（`MAX(sort_order) + 1`）。展示态的艇卡片可直接拖，落点在另一张卡片上就插到那一格，**松手立刻写库**（`SaveOrderAsync`），不依赖「保存」按钮——日志里没有「第几艘」，顺序只能由用户定。编辑态不接拖动：那里每个位置都是输入框，拖动会抢走选文字的操作。
- **Avalonia 12 的拖放 API 换了一套**：`DataObject` / `DragDrop.DoDragDrop` 都没了，现在是 `DataTransfer` + `DataTransferItem.Create(DataFormat.CreateInProcessFormat<T>(...), value)` + `DragDrop.DoDragDropAsync(PointerPressedEventArgs, IDataTransfer, ...)`；`DragEventArgs.Data` 改成 `DataTransfer`，`DragOver`/`Drop` 是附加事件，XAML 里挂不上，只能 `AddHandler(DragDrop.DropEvent, ...)`。
- **改名必须整批提交**（`ISubmarineRepository.RenameAsync`）：两艘互换、三艘轮换时逐条 `UPDATE` 会撞 `UNIQUE (character_id, name)`——第一条就把名字写成另一艘还占着的，SQLite 当场报 19。做法是一个事务里先把所有要改的艇挪到临时名（`__tmp-<guid>`），再统一写最终名。回归测试 `PersistenceSmokeTests.RenamingTwoSubmarinesSwapsTheirNamesInOneTransaction`（改成逐条写会挂，验证过）。
- **清空已有艇的名字 = 删除这艘艇**：占位文案对已有艇写「清空即删除这艘艇」，跟空位的「可留空」区分开。删之前先数这艘艇下的记录，有记录就拒绝并说明数量——直接删会留下指向不存在艇的孤儿记录，统计里就永远对不上了。
- **收艇不再凭空建艇**：只有「这个角色名下一艘艇都没有」时才按日志里的名字建。已经有艇但名字对不上，记录标成未归属让用户手选，或者去角色页改名。以前名字对不上就新建，玩家自己填的名字和游戏默认名（`Submarine-1` 之类）各一套，一个角色底下长出 8 艘艇。判定在 `SubmarineRegistration.ShouldCreate`。
- **点「编辑」整张卡一起改**：角色名、服务器、每艘艇的名字同时变成输入框，保存时走 `RosterEditor.SaveAsync` **一次性校验、一次性写入**。分两次存最容易存半张：改到第三艘撞名报错时，前两艘已经写进去了，剩下那艘没人管。所以先把所有名字检查完，再动第一个字节：
  - 角色名非空、同名同服不重复（否则归属解析会「分不清是哪一位」）；
  - **卡内艇名互不重复**（两艘同名艇会让之后的归属再也分不清），空位不算错；
  - **已有艇被清空名字要报错**，不当成「不改」悄悄放过；
  - 艇必须确实属于这个角色（列表放旧了也不能拿别的角色的艇来改名）。
- **艇名横排没有标签**：位置就在角色下面，靠上下文认，不额外写词。
- **改名改的是同一行，ID 不变**：历史记录还挂在同一艘艇上；游戏里改过名之后在这里同步一次，之后日志里出现新名字还是同一艘，不会分裂成两艘新艇。
- **新建角色与首批艇放在一个事务**：`RosterEditor.AddAsync` 调 `ISubmarineRepository.AddRosterAsync(Character, submarines)`，`SqliteSubmarineRepository.AddRosterAsync` 在同一事务里插入角色行与按顺序编号的艇；中途失败整体回滚，不留下半个角色。`PersistenceSmokeTests.RosterEditorAddRollsBackCharacterWhenSubmarineInsertFails` 用触发器制造艇插入失败验证角色也被回滚。
- 角色页**只有 Ctrl+V 没有粘贴按钮**（用户要求）：添加区那两个输入框里接管并拆「名字@服务器」，改角色名/艇名的输入框里放过让 TextBox 自己粘。
- 角色的可选资料（部队名与简写、房屋名、房屋位置、公寓名、公寓房区、公寓位置）存在 `characters` 表自己的 10 列：`free_company_name`、`free_company_tag`、`house_name`、`house_district`（`HouseDistricts` 的 mist / lavender / goblet / shirogane / empyreum）、`house_ward`（1–30）、`house_plot`（1–60）、`apartment_name`、`apartment_district`（同一白名单）、`apartment_ward`（1–30）、`apartment_room`（1–90），数值列 0 表示未填。`FreeCompany` 实体是记录归属用的，和这份展示资料无关，别混用。`CharacterProfile.Normalized` 校验两套房区白名单和数值范围（公寓非法时用 `validation.apartmentPositionInvalid`）；备份 JSON 的 `BackupCharacter` 加同样的 10 个可选字段（公寓与简写字段可空），旧备份缺省按空导入，导入时同样逐条 `Normalized` 校验。编辑与添加界面里角色资料折叠条的已填数量由 `ProfileCountLabel` 按编辑字段计算并随输入通知刷新。
- 角色资料只在**添加与编辑**两态默认收起：底部整行折叠条「角色资料（选填）　部队 · 房屋 · 公寓」，点击才展开。展开后是「部队 / 房屋 / 公寓」三行标签对齐，部队行是部队名文本框 + 固定宽 150px 简写文本框（存原始文字，展示时自动补 `«»`），房屋与公寓行依次为名称文本框 + 房区下拉 + 区号下拉 + 号地下拉（房屋 1–60、公寓 1–90），公寓的列宽与房屋行一致、公寓名文本框占满剩余宽度。**角色展示态不折叠**：按采纳方案 B（`design/variants/char-fc-B.html`），展示态把资料拆成部队 / 房屋 / 公寓三行，每行左侧 11 号灰色小标签与右侧 12 号灰色值同列对齐（标签列宽 44、与值列间距 8）；只显示已填写的行并向上收拢，房屋行显示「房屋名 · 房区 区号 号地」，公寓行显示「公寓名 · 房区 区号 号室」；部队行把简写接在部队名后显示为「部队名 «简写»」（同字号灰色、间距 4，仅填简写时只显示 «简写»）；没填不显示资料区，也不出现「角色资料/展开资料」折叠条。展示网格用三列 `Auto,*,Auto`、`ColumnSpacing="28"`、三行 `Auto,Auto,Auto`、`RowSpacing="4"`，名字/服务器占第一列，资料三行占自适应宽度的第二列并跨三行堆叠（每行 `MinHeight="20"`），动作按钮放最后一列跨三行；资料值开启 `TextTrimming="CharacterEllipsis"` 与 `ToolTip.Tip` 显示完整内容。服务器名前加官方 Lodestone 的 Home World 图标（`FFXIV Lodestone` webfont 的 `home-world` 字形 `U+EA05`，从 SVG 字形提取成矢量路径，未解析游戏 DAT、不附带字体文件）：显示为 14×12、`MutedBrush` 填色加同色描边 `StrokeThickness="1.118"`、`StrokeJoin="Round"`，外圈加粗、门形横向收窄到 75%。`CharacterRowViewModel` 的 `ProfileFreeCompany`（合并部队名与简写）/ `ProfileHouse` / `ProfileApartment` 与对应 `HasProfile*` 供绑定，`DetailsLabel` 保留给旧断言；`SaveLabel` / `DeleteLabel` 随确认状态通知，`Relocalize()` 补齐 `ToggleLabel` / `SaveLabel` / `DeleteLabel` 与潜艇 `CountedName`，`CharacterManagerViewModel.Relocalize()` 也刷新添加区潜艇槽占位。实现按采纳原型 A（底部折叠条，仅添加/编辑），`CharacterManagerView` 在 `BeginEdit` / `CancelEdit` / 添加提交时重置 `IsProfileExpanded` / `IsAddProfileExpanded`；`CharacterProfileTests` 覆盖模型、选项范围、三行拆分、同名部队与房屋分开、仅填公寓、简写与部队名拼接、仅填简写与确认文案/数量通知；`CharacterProfileLayoutTests` 用 headless 视觉树检查添加/编辑收起时无可选下拉、展开后出现 6 个下拉与简写输入框，展示态直接出现三行标签资料与服务器图标且不随编辑保留。原型源在 `design/variants/char-{A,B,C}.html` 与 `prototypes/01-角色资料/`（B、C 已弃用），展示态三行标签与服务器图标原型在 `design/variants/char-fc-{A,B,C}.html` 与 `prototypes/02-部队名位置/`（采纳 B），部队简写原型在 `design/variants/char-fc-tag2-A.html` 与 `prototypes/03-部队简写/A2-部队名后简写.html`（已采纳）。
- **页面级 Ctrl+V 钩子**：记录页的抓图挂在 `TopLevel` 的 `KeyDown` Tunnel 上，离开视觉树时移除。三条规则缺一条就会吞掉全程序输入框的 Ctrl+V：可见性用 `IsEffectivelyVisible`（页面藏在父 `Panel` 里时子页自己的 `IsVisible` 仍是 true）；判断焦点用 `FocusManager.GetFocusedElement()`（`e.Source` 在 tunnel 阶段可能是页面而不是命中的控件）；只处理焦点不在 `TextBox` / `NumericUpDown` 的情况，修饰键写 `== KeyModifiers.Control`（`HasFlag` 会把 Ctrl+Shift+V 一起接住）。

## 自动更新

- **产物名**：`FFXIVSubmarineLedger-<版本>.zip` + `.zip.sha256`。自动更新按 tag 的版本号拼这个名字找资产（`UpdatePackage.ArchiveName`），发布脚本必须用同一个格式。
- **校验文件格式**：`<64 位十六进制>  <文件名>`（sha256sum 标准格式）。解析时不认「第一个词就是哈希」，而是找文件里第一个 64 位十六进制——早期发布脚本写成 `SHA-256  <哈希>  <文件名>`，取第一个词会把算法名当哈希，v0.1.5 的自动更新因此全废。发布后跑 `tools/verify-release.ps1` 兜这一层。
- **三层校验**：下载时流式算 SHA-256 跟 `.sha256` 比对；解压前逐条拒绝绝对路径、`..`、重复条目、超大文件；解压后确认 `FFXIVSubmarineLedger.exe` 和 `FFXIVSubmarineLedger.dll` 都在。少一层都可能把半截包写进程序目录。
- **自替换**：Windows 不让覆盖正在运行的 EXE，所以解压出来的新版本自己当更新器（`Program.Main` 最前面的 `--apply-update` 分支，早于 UI、单实例锁和日志初始化）。它等主进程退出 → 备份整个目录到 `<安装目录>.update-backup` → 整份覆盖 → 启动新版本。
- **成功判定靠确认文件**：新版本在 `--cleanup-update` 分支第一件事就是写 `started.txt`。**不要退回到只看进程存活**——.NET host 起不来时会弹错误框把进程挂住，看起来「活着」，其实界面根本没出来，会把坏更新判成成功、顺手删掉备份。确认文件出现后还要再看 5 秒内没退出。
- **回滚**：覆盖失败、或新版本没写确认文件 / 起来就退，都用备份整份盖回去再启动旧版本；备份在回滚时**故意保留**，方便人工检查，下次更新会先删掉重建。
- **只覆盖不删除**：目标目录里多出来的文件（用户自己放的、旧版本残留）留着，避免更新顺手删掉不该删的东西。
- **复制带重试**：杀毒软件刚扫完的文件会短暂占着句柄，单个文件最多重试 10 次（每次 200ms），一次失败就整批回滚太冤。
- **端到端验证过两次**：拿 Debug 输出当新旧版本，一次成功（标记文件变成新版、用户文件保留、备份清掉）；一次把新版本的 `deps.json` 改坏（成功回滚、标记文件回到旧版、旧版本被重新拉起、退出码 1）。日志写在暂存目录的 `update.log`。

## 更新检查

- 只打 `api.github.com/.../releases/latest` 查版本号，不下载不安装。仓库没发过正式版时 GitHub 回 404，按「已是最新」处理（别当成错误弹给用户）。失败分 网络 / HTTP / 响应读不懂 三类，各给一句人话。
- 代理三种模式（系统/不用/自定义），只用于更新检查；记账全程不联网。**自定义代理是分开填协议、地址、端口的**（不要退回让用户写 URL）：协议只有 http/socks4/socks4a/socks5——`SocketsHttpHandler` 不认 `https://`，写了要到发请求时才炸；换协议自动补默认端口（HTTP 8080、SOCKS 1080）；误填按类型分别提示。旧版存的一整串 `ProxyUrl` 在读设置时自动拆分（`MigrateLegacyProxyUrl`），别删。代理设置不再单独占一张设置卡片：入口是「更新」卡片右侧的 `Button.link`「代理设置…」（`OnProxySettingsClick`），点击打开次级窗口 `Views/ProxySettingsWindow`（620 宽、居中于所有者、`ShowInTaskbar=False`，顶部代理模式下拉 + 协议/地址/端口一行，「完成」按钮保存并关闭）；「启动时检查」复选框也放在「更新」卡片里。`ProxyFormLayoutTests.UpdateCardOwnsAutoCheckAndProxyEntryInsteadOfAProxyCard` 断言设置页不再有代理/协议下拉，且代理入口、启动时检查、检查更新按钮同属更新卡片；`SettingsPageViewModel.SaveUpdateOptions()` 返回 `bool`，校验失败时保留窗口并显示提示。

## 调试模式

- 设置页开关打开后把从聊天框读到的原文追加到 `<数据目录>\chatlog\chatlog-<时间>.txt`，给其它语言客户端留适配入口（解析器只认日文行结构，换语言得先拿真实样本）。
- 去重按「同一行出现的次数」算——读取器每次返回整段累计历史，按条数写会被同一批历史灌满。
- 开关存 `AppSettings.DumpChatLog`，启动时读一次；写文件失败就自动关掉，不打断收艇。实现在 `Desktop/Services/ChatLogDump`。

## 图标流水线

- **图标是用户给的金色浮雕潜艇纪念币**，源图 `tools/icon-source.png`（1254×1254、纯黑背景），由 `tools/make_icon.py` 抠底 + 重采样打包，别手改 `.ico`。自制矢量版（金币浮雕潜艇）在提交 `165650a`，要换回来从那里取。
- 七条不能省的：①**按连通区域抠底，不套圆形遮罩**——这枚币边缘各角度半径 472–490，套遮罩要么切一块要么留黑边，做法是从四边出发把「暗且连通到边界」的像素标成背景，币面凹陷再暗也留着；②**重采样走预乘 alpha**，否则透明处的黑渗进边缘成脏边；③**面积平均不用双线性**——1254→16 是 78 倍缩小，双线性只采 4 个点，细节全丢还起锯齿；④**币缘必须修成正圆**——源图边缘各角度半径 471–492 摆动，缩到 19 px 是一圈毛刺；取平均半径做正圆，圆内原透明处用同方向「边界往里 2 px」的暗边色补（取最小半径做遮罩也能圆，但削掉 3.5% 直径且各角度颜色不一致）；⑤**按尺寸补对比**——源图浮雕是细纹理，高通标准差仅 27/255，16 px 不补亮度标准差只有 25、补到 34；⑥**压高光**——币缘有接近纯白的高光 `#FEFDE2`，缩到 19 px 成白斑；⑦**先拉对比再压高光**，顺序反了等于白压（对比度会把 0.87 拉回 255）。
- 另有：先裁到包围盒再居中、边距按像素算（不裁会偏小且不居中，16 px 看得出来）；`--sheet` 出对照图、`--preview` 打 ASCII 预览。`ShellLayoutTests.WindowIconLoads` 守着窗口图标能加载（路径写错 Avalonia 建窗口就抛异常，表现成「双击没反应」）。

## 手动添加与道具图标

- **手动添加是补录通道**（`ManualAddViewModel` + `ManualAddView`），入口在收艇记录页按钮行末尾。选角色后按 `SortOrder` 列出该角色名下的艇，每艘填了道具的艇生成一条记录（`SubmarineId` 直接取自选中的艇，不经识别），一次保存整批提交，与识别路径同一套 `LootRecordFactory`。
- **图标不进仓库**：道具图标是游戏素材，仓库只放 `Data/item-icons.json`（`itemId → ui/icon/xxx/xxxxxx`，由 XIVAPI `sheet/Item` 查得）。`ItemIconCache` 首次使用时从 `https://v2.xivapi.com/api/asset?path=..._hr1.tex&format=png` 下载，落在 `%LocalAppData%\FFXIVSubmarineLedger\icons\<itemId>.png`，之后离线可用；下载失败只让那一行没有图标，不阻塞选择与保存。
- **出网走同一套代理解析**：`ItemIconCache` 拿的是组合根里的 `BuildClient`，和检查更新一致，国内直连不通时不用另外配一次代理。
- **图标必须和名字一起显示**：只靠名字核对容易选错道具，这是加图标的原因。下拉项与已选行共用同一个 `DataTemplate`（`ManualItemChoice.Icon` + `DisplayName`），换模板要两边一起看。

## 多语言

- 语言资源在 `src/FFXIVSubmarineLedger.Application/Localization/language-*.json`，嵌入式资源，每个文件自带 `language.tag` / `language.name`。加语言只加文件，设置页下拉由 `Loc.Available` 生成，键集合有测试守着。
- **文件名不能带点号分段的语言名**（`strings.ja.json`）：MSBuild 会当成附属程序集的文化，只生成卫星程序集，主程序里读不到（踩过一次，排查了半天）。
- 道具名在 `Data/items.json` 的 `names` 键值里按 ItemId 绑定，落库只存规范名，显示按 ItemId 换语言。金额单位写 `Gil`。
- Avalonia 12 的绑定引擎**不认索引器通知**（`PropertyChanged("Item[]")`，连属性名为空的全量通知也不行），所以文案不能绑索引器路径，必须绑普通属性——这个坑用无头测试 `LocalizationBindingTests` 钉住了（`tests/FFXIVSubmarineLedger.Desktop.Tests`，xunit v3 + Avalonia.Headless）。
- 换语言时 XAML 文案靠 `LocalizedText`（每处一个，普通属性通知）刷新；**代码拼出来的文字**（角色行徽标、确认文案、折叠摘要、筛选下拉「全部角色」、确认行「未标明艇」、状态行、掉落表那行）必须各自实现 `Relocalize()`，由 `MainWindowViewModel` 统一调用——漏了就是「切到日语还有中文」。设置页 `Relocalize()` 通过 `RelocalizeOptions()` 重建主题、代理模式、协议选项并重新选中当前值（主题与代理/协议不因切语言写回设置）；启动更新提示 `UpdateNotice` 在切语言时按已发现的版本重新拼接。
- **切语言的测试要串行**：`Loc` 是进程级单例，xUnit 默认并行跑测试类，两个类同时改语言会互相踩、断言随机失败（踩过）。会改语言的测试类都挂 `[Collection(LocalizationCollection.Name)]`，该集合 `DisableParallelization = true`。

## 掉落表与素材

- 掉落表：`src/FFXIVSubmarineLedger.Infrastructure/Data/items.json`（44 条，每条 `itemId` + `names` 的 `ja`/`zh-Hans` + `shopPriceNq` + `canBeHq`，日文名与价格取自 XIVAPI v2 的 `language=ja`）。v0.4 那套按 `IconId` 查词表的模型与表已删，不再双轨。
- 真实日志截图含角色名与潜水艦名，放 `dev/samples/`，已在 `.gitignore` 里，**不入库**。
- 识别算法的测试用合成图覆盖规则，真实样本只做人工核对（样本不入库，不能进自动化测试）。量日志截图版式用 `python tools/measure_log_lines.py <图片>`，纯标准库，不装 Pillow 与 numpy。
