# VIT 新一代现代极简 UI 视觉与空间布局规范 (UI Style & Layout Guide)

> **供 `feature-dev` / UI 重构（GPT 6.3 Astra）直接执行**
> 目标：彻底摒弃上一版「深蓝绿塑料底色 + 层层套框 + 按钮顶部伪高光」的陈旧工业软件既视感，同时打破「厚顶栏 + 左三块固定盒子 + 双排工具栏 + 厚底栏」的旧布局，升级为 **Linear / Raycast / Vercel 风格的纯粹无彩色极简现代桌面工具**。

---

## 1. 严禁再犯的陈旧视觉反模式 (Anti-Patterns to Eliminate)
1. **禁止深蓝绿/青绿塑料底色**：淘汰 `#0E1827`、`#101C2B`、`#123329`、`#18293E` 等带明显蓝绿倾向的面板背景色。
2. **禁止拟物伪高光与厚重渐变**：移除所有按钮模板中的顶部白色半透明高光层（`Sheen`）、重度上下线性渐变底板和浮夸的外发光边框。
3. **禁止「盒子套盒子」(Box-in-Box)**：外层已经是面板时，内部列表、状态行、分段栏优先使用**留白、字重对比或极细 `1px` 分割线**，不要每包一层就加一个带边框和圆角的 `Border`。
4. **禁止标题栏滥用装饰性绿色小竖条**：去掉每个模块标题左侧千篇一律的绿色小竖条 `|` 与花哨胶囊堆砌。

---

## 2. 现代无彩色碳黑/锌灰阶设计系统 (Neutral Carbon / Zinc Palette)

可参考 `check/proposal-a-metro.png` 与 `check/proposal-b-islands.png` 已验证的纯净碳黑极简质感：

### 2.1 基础表面色阶 (Surfaces & Borders)
- **底层主画布 (`Canvas / Map Stage`)**：`#09090B`（纯净深碳黑，无蓝绿偏色）
- **一级面板 / 侧栏 / 悬浮岛 (`Surface-1`)**：`#111114`（扁平纯色，拒绝渐变）
- **二级交互控件 / 输入槽 / 胶囊底 (`Surface-2`)**：`#18181C`（悬停态 `#222228`，按下态 `#27272F`）
- **分割线与微弱描边 (`Hairline`)**：`#222228`（常规 `1px` 细线），焦点/激活描边 `#3F3F46`

### 2.2 字体层级与高可读对比度 (Typography)
- **字体栈**：中文与常规 UI 使用 `Microsoft YaHei UI` / `Segoe UI`；星系代码、跳数、时间戳、ID 与英文预警统一使用等宽/半粗体 `Consolas, Segoe UI Semibold`，开启数字对齐与高清晰度渲染。
- **一级主信息 (`Text-Primary`)**：`#FAFAFA`（星系名、角色名、核心数值、预警正文）
- **二级辅助信息 (`Text-Secondary`)**：`#A1A1AA`（常规按钮文字、联盟/舰船副列、说明文案）
- **三级弱提示 (`Text-Muted`)**：`#71717A`（时间戳、快捷键提示、空状态说明）

### 2.3 克制的高锐度语义色 (Semantic Accents — 仅用于真实状态点缀)
- **主强调 / 6 LY 泰坦伞 / 当前定位 (`Cyan`)**：`#38BDF8`（浅字 `#7DD3FC`，极暗底点缀 `#0C2536`）
- **黑隐 6–8 LY / 跳桥 / 隐投关注 (`Violet`)**：`#A78BFA`（浅字 `#DDD6FE`，极暗底点缀 `#1E1633`）
- **就绪 / 安全解除 (`Emerald`)**：`#10B981`（浅字 `#6EE7B7`）
- **中距警报 / 高价值舰型 (`Amber`)**：`#F59E0B`（浅字 `#FCD34D`）
- **本地敌对 / 10+ 集结 / 危险删除 (`Rose`)**：`#F43F5E`（浅字 `#FDA4AF`）

### 2.4 现代扁平控件模型 (Modern Control Primitives)
- **按钮 (`Button`)**：高度 `28–32px`，圆角 `5px`，扁平 `#18181C` 底 + `1px #27272A` 细边（或无边框幽灵态 `Transparent` → 悬停 `#1C1C22`）；**主行动按钮 (`Primary`)** 采用高对比极简纯白/冰青实心（如 `#F4F4F5` 底配 `#09090B` 深黑粗体字，或 `#0EA5E9` 纯净扁平色块，零 `Sheen` 伪高光）。
- **分段切换器 (`Segmented Control`)**：`#111114` 凹槽内嵌 `2px` 内边距，激活项 `#232329` 扁平胶囊 + `#FAFAFA` 字，未激活项透明底 + `#71717A` 字。
- **输入框 (`TextBox`)**：扁平 `#0D0D10` 底 + `1px #24242B` 边，聚焦时边框平滑变为 `#38BDF8`（无多余外框嵌套）。
- **列表行 (`ListBoxItem`)**：取消沉重的行间实线框，采用 `24–28px` 紧凑行高、整行圆角 `4px` 悬停底色 `#18181D`，左侧仅在选中时显示 `2px` 细指示点。

---

## 3. 空间布局重构方案（彻底改变旧三栏套盒结构）

在重构 `Main.xaml`（及必要的 `Workspace.cs` / `App.cs` 布局逻辑）时，必须改变原有的死板切块，推荐采用 **「左侧 `42px` 极窄图标轨 + 精简无框态势流 + 右侧超大无界星图（内嵌悬浮顶/底 HUD 胶囊）」**：

1. **取消厚重的独立全宽顶栏与全宽底栏**：
   - 将窗口顶部和底部的纵向空间**彻底释放给星图画布**（星图直通窗口顶边、右边与底边！）。
2. **最左侧 `42px` 垂直活动轨 (Activity Rail)**：
   - 集中收纳所有低频配置入口图标（① 本地监控选区管理、② 屏幕彩色日志选区校准、③ 角色批量查询 `Drawer`、④ 跳桥数据源、⑤ 声音与跳数规则 `OptionsBar`、⑥ 响铃记录浮窗 / 静音 / 置顶 / 帮助）。
   - 平时这些低频按钮**完全不出现在主视野里**，点击对应图标才滑出紧邻侧轨的紧凑抽屉/浮层（Popover）。
3. **精简无框实时态势栏（仅保留真正需要秒级盯盘的实时信息）**：
   - 上半区：**本地威胁监控**（多星系分组切换 + 非友善名单 + **内联的一键复制英文预警槽**，省去横跨全屏的厚重底栏；当无敌对时预警槽可保持极简折叠态，有敌对时高对比高亮）。
   - 下半区：**统一情报时间流**（通过干净的顶部扁平分段标签切换 `频道 & 彩色日志情报` / `zKillboard 实时战报` / `系统记录`，或支持上下双流无框分割，消除三个厚边框卡片的割裂感）。
4. **星图区域悬浮 HUD 胶囊 (Floating Map Overlays)**：
   - 星图左上角悬浮紧凑半透明深碳胶囊：`当前定位星系 (MyStar)` + `星域切换 (Region)` + `快速搜索框 (SystemSearch)`；
   - 星图右上角悬浮分段视图胶囊：`4-H 伞范围`（内联 `DOTLAN 分岛` / `重点标注` / `气泡` 快捷开关）| `DOTLAN` | `2D` | `周边` | `全宇宙` + 缩放；
   - 星图底部边缘轻量悬浮路线条（`RouteLine` + `CopyRoute`）与精简图例/悬停读数（`Hover` + `Watchlist`）。

---

## 4. XAML ↔ C# 契约与测试同步守则（供 GPT 6.3 Astra）

1. **契约核对**：所有具名控件清单登记在 `.agents/collab/CONTRACTS.md`（注意已新增 `UmbrellaIslands` 按钮用于切换 4-H 伞方案 B 分岛视图）。
2. **`Sample.xaml` 像素禁区**：`Sample.xaml` 内部 `<Border Background="#141B27" ...><StackPanel Name="WithHeader">...</StackPanel></Border>` 是 `Tests.cs` 离线 OCR 与声望色标像素回归测试的基准靶标，**绝对不可改动其内部尺寸、字体与 `#141B27` 底色**（仅可改窗口外框视觉）。
3. **布局重构时的 C# 同步点**（Astra 拥有 `Workspace.cs`、`App.cs`、`Tactical.cs`、`Navigation.cs`、`Tests.cs` 的完整修改权限）：
   - `Workspace.cs` 中的 `ApplySizes()` / `SizeRoster()` / `SetUpWorkspace()` 通过索引读取 `Modules.ColumnDefinitions` 与 `Modules.RowDefinitions`；若调整了 `Main.xaml` 的主网格行列结构（例如改为单合并时间流或引入 `42px` 图标侧轨），**请同步更新 `Workspace.cs` 的行列尺寸计算与 `Tests.cs:123-131`、`Tests.cs:836-843` 中的布局断言**；
   - `App.cs`（`Toggle`、`Mute`）、`Tactical.cs`（`Intelligence`/`Records`）、`Navigation.cs`（`MapMode`、`TitanRange`/`BlopsRange`、`UpdateUmbrellaButton`）中存在动态赋值按钮 `Background` / `Foreground` 的硬编码十六进制色值，换用全新无彩色碳黑主题时请一并同步这些 C# 动态高亮色值，确保交互态视觉 100% 统一；
   - 每次完工前必须通过：`powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test`。
