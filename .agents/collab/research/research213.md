# VIT 2.11.3 四项用户反馈研究与落地同步简报（research213）

- **范围**：只读核查 `D:\ValeIntelTool`（已同步核对 `feature213` 在核心 C# / `CONTRACTS.md` / 单元测试中的实际落地，以及 `ui213` 尚未提交的 `Main.xaml` 现状）；未修改任何生产代码。
- **结论用途**：供 `lead` 集成验收、`ui213` 落地 `Main.xaml`、`docs213` 同步 2.11.3 用户文档与发布说明。

---

## 1. 频道报告行布局错位（现状与 `ui213` 待落地项）

### 1.1 当前实现（`Main.xaml` 尚未改动，仍为 2.11.2 现状）
- **XAML 模板**：`Main.xaml:601-627`（`ListBox Name="ChannelLog"`，`ItemContainerStyle="{StaticResource Compact}"` 定义于 `Main.xaml:238-246`，`Padding="3,0"`）。
  - 行容器为 6 列 `Grid`（`Height="25"`，`TextElement.FontSize="12"`，行内隐式 `TextBlock` 样式设置 `VerticalAlignment="Center"`、`LineHeight="18"`、`LineStackingStrategy="BlockLineHeight"`、`TextTrimming="CharacterEllipsis"`）。
  - 6 列定义（`Main.xaml:612`）：
    1. Col 0 `Width="37"`：`{Binding ShortTime}`（`Consolas` 11px，`Dim`）
    2. Col 1 `Width="55"`：频道徽标 `Border`（`Height="19"`，左色条 `BorderBrush="{Binding SourceTint}"`，`Margin="0,0,5,0"`）内 `{Binding SourceTag}`（`Microsoft YaHei UI` 11px SemiBold）
    3. Col 2 `Width="67"`：`{Binding Place}`（`Foreground="{Binding Tint}"`，SemiBold，`Margin="0,0,3,0"`）
    4. Col 3 `Width="54"`：`{Binding RegionLabel}`（`Foreground="{Binding RegionInk}"`，`Microsoft YaHei UI`，`Margin="0,0,5,0"`）
    5. Col 4 `Width="*"`：`{Binding Brief}`（统一 `Foreground="{DynamicResource TextBrush}"`，`Margin="0,0,4,0"`）
    6. Col 5 `Width="Auto"`：`zKB ↗` 按钮（仅 `IsKillMessage == True` 时 `Visible`，`Main.xaml:620-624`）
- **数据拼接**：`Chat.cs:126` `Signal.Brief` 将 `已失效 · `、`[增] `、`DScan ... · `、`Summary`（`ChannelIntel.cs:434-442` `BuildSummary`）以及 `Tactical.cs:485-501` 前置的 `小队 · ` / `跳桥可能被堵 · ` 拼为单一字符串。

### 1.2 错位与配色根因
1. **角色 / 船型 / 状态压平在单列 `Brief`**：统一使用 `TextBrush`，无独立分色；前缀长度不定导致相邻行角色名和船型起点错位。
2. **固定窄列挤压与基线偏移**：侧栏默认 `408px`（最小 `356px`，`Workspace.cs:15,50`），前四列固定占 `213px`；`Place`（67px）遇带 `*` 星系名或中文名易截断，`RegionLabel`（54px）对 4 字星域偏紧；混用 `Consolas` / 默认字体 / `YaHei` 与 `BlockLineHeight` 产生 1–2px 垂直基线错落。
3. **过期行降暗不完整**：`IsExpired == true` 仅降暗 `Place`（`Chat.cs:135`），未同步降暗 `RegionLabel` 与 `Brief`。

### 1.3 契约约束
- 保留 `ChannelLog`、`NoLog`、`Compact` 等全部既有 `Name` / `x:Key`（`.agents/collab/CONTRACTS.md`），不破坏 `Signal.Brief` / `Signal.Summary` 字符串语义。

---

## 2. 隐投自动核验默认策略及设置入口（`feature213` 已落地核心逻辑，待 `ui213` 补 XAML）

### 2.1 落地配置与绑定
- **配置字段**：`Monitor.cs:78` `Settings.AutoCovertReview`（`bool`，**默认 `false`**；旧版本升级反序列化也默认关闭，见 `tests\LedgerTests.cs:44`）。
- **契约与 UI 绑定**：
  - `.agents/collab/CONTRACTS.md:3` 已登记提案：在 `Main.xaml` 的 `OptionsBar` 新增 `CheckBox Name="AutoCovertReview"`，绑定 `Settings.AutoCovertReview`（默认关闭），点击后持久化并调用 `Tactical.UpdateOverlay()`。
  - `App.cs:427-429` 已完成代码后置绑定：`Main.Get<CheckBox>("AutoCovertReview")`。
  - **注意**：`Main.xaml` 中尚未加入 `AutoCovertReview` 控件（需 `ui213` 落地，否则运行时 `FindName` 会缺控件）。

### 2.2 自动核验触发条件与跳过场景（`PilotLinks.cs:14-39`、`CovertRules.cs:53-64`）
`Tactical.CanAutoReview(bool enabled, string name, CovertRecord record, DateTime now)` 要求**同时满足以下 5 项**，任一不满足即自动跳过：
1. **开关已开启**：`Settings.AutoCovertReview == true`（默认关闭时全部跳过，且 `CovertLedger.cs:29` `ReviewStatus` 不再显示假「排队核验」）。
2. **记录仍活跃**：`record.ActiveAt(now)` 为真（未过期、未击毁、未取消标记、未离开本地）。
3. **本次目击带现场船型**：`record.HullTicks == record.SeenTicks`（**仅靠 30 分钟船型记忆不会触发自动核验**，`tests\LedgerTests.cs:27`）。
4. **船型属于隐投/高危侦察拦截类**：`CovertRules.ReviewHull(record.Hull)` 为真（`CovertRules.cs:53-64`，包括掘金者、黑隐、隐轰、战略巡洋、强力/战斗侦察、轻拦、重拦、截击、隐身特勤、偷运舰及 `protectedHulls`；**普通船型跳过**，`tests\LedgerTests.cs:28`）。
5. **本机已有已知角色 ID**：`record.PilotId > 0 || Lookup.KnownId(name) > 0`（台账已有 ID 或命中 72 小时本机 ID 记忆；**未知新角色名永不自动外发 ESI/zKB**，`tests\LedgerTests.cs:25`）。

### 2.3 手动核验兜底（`PilotLinks.cs:19-25`、`CovertLedger.cs:235-236`）
- 隐投台账菜单新增「手动核验」项，调用 `Tactical.RequestReview(name, r)`（设置 `ManualReview = true`）。
- 即使 `AutoCovertReview` 关闭或目标为未知新 ID，用户仍可对活跃目击手动发起单次核验（`tests\LedgerTests.cs:23`）；核验队列 `Candidates()`（`PilotLinks.cs:26-33`）优先处理 `ManualReview`，其次按 `Priority`、`CheckUntil`、`SeenTicks` 排序。

---

## 3. 离开本地或清空本地时前序预警 ID 的生命周期（`feature213` 已落地）

### 3.1 触发词扩展（`ChannelIntel.cs:35`）
- `departure` 现包含：`clr`、`clear`、`cleared`、`left local`、`local empty`、`已清`、`清空`、`已走`、`离开本地`、`离开了本地`。

### 3.2 `EndSighting` 触发条件与清理范围（`CovertLedger.cs:131-171`）
`Tactical.ObservePilots()` 按时间顺序统一回放危险报点、`安全` 与 `PartialDeparture`：
- **触发场景**：
  1. **整星系清空 / 离开本地**（`e.Kind == "安全" && e.DuPilot == null`）：对该星系中所有 `r.SystemId == e.At.Id && r.SeenTicks <= e.Time.Ticks` 的活跃记录调用 `EndSighting`。
  2. **单人离开 `DU`**（`e.DuPilot != null`，含单人 `DU` 转 `安全` 及多人中部分离开 `PartialDeparture` / `去向不明`）：对该 `DuPilot` 在该星系的本次目击调用 `EndSighting`。
- **清理范围**：
  1. **解绑本次活跃态并作废在途核验**：用 `r.Snapshot()` 替换字典中的 `CovertRecord` 对象（使 `StillTracking` 的 `current == record` 校验立即失效，阻断在途 ESI/zKB 写回），置 `State = "已离开"`、`UntilTicks = Math.Min(r.UntilTicks, departure.Time.Ticks)`、`PilotId = 0`，并调用 `ResetReview()` 清除排队/核验状态，同时清空 `Priority`、`AutoReviewEligible`、`Firepower`、`BeforePair`、`PairSeenTicks` 及内存回滚快照 `beforeSightings`。
  2. **清理自动前序身份，保留手动标记**：若 `!r.Manual`，清零 `r.Rank = 0`、`r.Source = ""`；若为手动标记（`Manual == true`），保留手动 `Rank` 与 `Source`（`tests\LedgerTests.cs:57-60`）。
  3. **同步撤销自动踢桶人标记**：若 `config.AutoBuckets[name] <= departure.Time.Ticks`，调用 `RemoveAutoBucket(name)` 并推进 `r.BucketDismissedTicks`。
  4. **保留历史证据**：保留 `Trail`（历史轨迹）、`DeathTicks`/`KillId` 及历史诱导计数，不删除用户手动标签或收藏（同批次离开后再次现身可重新记为新目击，且回放幂等，`tests\LedgerTests.cs:61-68`）。
- **注（仍可留意的小边界）**：`BucketAlerts.PreviousBucketPilot`（`BucketAlerts.cs:52-67`）回溯历史踢桶人时仍未在 `Kind == "安全"` 处截断；`LogBook.Update` 的 `knownPilots`（`Chat.cs:385-390`）仍保留会话内历史名。

---

## 4. 白字 `ESS link!` / `5:30 left` 被当作玩家 ID 的过滤（`feature213` 已落地）

### 4.1 典型误判例子与原根因
- **例 1**：`T-ZWA1* ESS link! 5:30 left` — 旧版仅剥离 `ESS` 与 `5:30`，`link` 不在 `hardDelimWords`/`softWords` 中，切掉 `!` 后被当作玩家 ID `link`；若在彩色增强下发生 `LinkInk.Unknown` 回退或琥珀色光晕溢色（`gold("ESS link! 5:30 left")`），或曾被误学进 `knownPilots`，旧版会直接放行进入 `Targets` / `AmberPilots`。
- **例 2**：独立倒计时或带 URL 片段（如 `5:30 left`、`5m30s left`、`T-ZWA1* Vex Marlow example.org/pilot/BadName nv`）— 旧版未在通用清洗和彩色切词中过滤系统词/时间词/URL 路径片段，可能把 `remaining`、`5m30s` 或琥珀色 URL 片段当作角色名。

### 4.2 落地修复路径
- **`ChannelIntel.cs:37-39`**：
  - 新增 `systemWords` 正则：过滤 `ess`、`link`/`linked`/`linking`、`left`、`remaining`、`countdown`、`timer`、`system`、`channel`、`motd`、`isk`、`http`/`https`、`www`、`url`、`showinfo`、`dscan`、`zkillboard`、`\d+(?:min(?:s|utes?)?|m|s|sec(?:s|onds?)?)` 及 `\d+\s*[:：]\s*\d+`。
  - 新增 `Address` 正则：匹配协议/常见域名 URL 及其路径。
  - `IsReportCue(word)` 纳入 `systemWords.IsMatch(word) || Address.IsMatch(word)`。
- **`ChannelIntel.cs:1022`**：纯文本提取清洗阶段增加 `cleaned = systemWords.Replace(Address.Replace(cleaned, "|"), "|");`。
- **`ScreenLog.cs:173,179,185,197,216,227`**：
  - 在彩色增强分词循环中整体屏蔽 `Address` 区间，防止琥珀色 URL 片段变成角色 ID。
  - `Classify()` 在 `known` 快速命中和逐词切分两处均检查 `ChannelIntel.IsReportCue(...)`，即使 `ESS link! 5:30 left` 出现琥珀色溢色或已存在于历史 `known` 集合中，也不会成为角色 ID。
- **注（微调观察）**：`ScreenLog.cs:26` `linkBreak` 仍未含 `!`/`！`，但因 `words`（`ScreenLog.cs:34`）不匹配 `!` 且 `IsReportCue` 拦截了 `ESS`/`link`/`left`/`5:30`，`ESS link! 5:30 left` 已被完整过滤（已覆盖于 `tests\OCRTests.cs:126-137`）。

---

## 5. 测试覆盖与门禁建议

- **已由 `feature213` 补齐的测试**：
  - `tests\LedgerTests.cs:22-30,44,57-68`：覆盖 `AutoCovertReview` 默认关闭、手动单次 `RequestReview`、未知 ID / 记忆船型 / 普通船型跳过自动核验、`Settings.Parse` 往返与升级默认关闭、`本地清空` 解绑活跃 ID 保留手动标记、`DU` 作废在途核验且回放安全。
  - `tests\OCRTests.cs:126-137`：覆盖纯文本 `T-ZWA1* ESS link! 5:30 left`、彩色白字、琥珀色溢色 + 历史污染 `known`、以及琥珀色 URL 路径片段过滤。
- **待 `ui213` 补齐后的门禁验证**：
  - `Main.xaml` 新增 `CheckBox Name="AutoCovertReview"`（匹配 `App.cs:427` 与 `CONTRACTS.md:3`）及 `ChannelLog` 排版修复后，按 `AGENTS.md` 第 1 节运行受影响模块门禁：`Covert`、`OCR`、`Intel`、`Workspace`、`Integration`（及 `Welcome` 如有文案联动）。
