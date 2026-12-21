## Vale Intel Tool 3.0.1-beta.2 · 测试版（GitHub Pre-release）

> [!IMPORTANT]
> **本版目标为 GitHub Pre-release（预发布）；这是手动下载的测试版，不会成为 Latest，也不替换 2.12.3 正式版。** 发布页应把本版标为 Pre-release；自动更新只接受正式版，`latest` 与更新清单仍指向 2.12.3。**全量门禁 `build.ps1 -Test -Staged` 共 2,947 项检查通过，XAML 渲染验证通过。** 发布包 SHA-256：`928F672080EDD3505A5493D07A9A308E9D76D21F174E9C37A637011B80BB2567`。本版尚未发布。发布后请到[本版发布页](https://github.com/gcasdfghjkl/VIT/releases/tag/v3.0.1-beta.2)手动下载完整 ZIP，并核对同名 `.sha256`；本版 ZIP 内是 `BETA.txt`，不是 `QuickStart.txt`。测试版可能不稳定，请自留 2.12.3 正式版与配置备份。

> [!WARNING]
> **账号风险照旧且必须先读完整须知。** VIT 不是 CCP 官方产品，也未获 CCP 许可或背书。本地名单监控与彩色频道识别的自动读屏、OCR 仍可能导致账号被临时限制甚至永久封禁。关闭本地名单预警只停用本地名单监控，不消除彩色频道 OCR 的账号风险。「隐投预警」独立面板的总开关「自动隐投核验」默认关闭，此时后台队列不会自动向 ESI／zKillboard 核验，也不会应用在途核验结果；手动核验、阵亡核验、手动角色查询与手动标记等独立功能照旧，仍可能联网。请先阅读 [《VIT 使用前风险须知》（2.9.2 定稿原文）](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[EVE Online EULA](https://support.eveonline.com/hc/en-us/articles/8413329735580-EVE-Online-End-User-License-Agreement) 与 [CCP 第三方政策](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)。

### 本次更新

- **全软件 UI 视觉重绘**：主窗口、辅助窗口与动态绘制统一到语义色令牌；新增 Midnight Cyan（默认）、Carbon Amber、Arctic Blue、Deep Space Violet、High Contrast 五套主题，并保留原有主题。信息仍按原有功能分区呈现。
- **设置入口移至底部设置抽屉**：设置按声音与试听、频道预警、本地监测、提示与联网分组，抽屉内容可内部滚动；最小窗口尺寸下也能滚动到外观与联网控件。新增 Workspace 回归测试覆盖受限高度滚动。主题与字体切换即时应用并在本机保存。
- **原有导航与边界保留**：六个星图切换仍在第一排，「战术态势」在第二排；保留原频道筛选，以及设置、Risk（风险须知）与 Privacy（隐私与数据）的边界。
- **Tactical 异步陈旧帧防护**：异步返回的陈旧帧不再覆盖当前情报。较早发起、较晚返回的结果不会替代当前正在显示的情报。
- **告警语义色与测试更新**：桌面隐投与霍尔吉森告警使用 Covert 语义色，本地进人与激增保留 Danger 语义色。测试按当前主题令牌验证告警类型、星图同屏事件与普通提示色。
- **日志时间切换保留**：日志时间仍可在 UTC 与本地时间之间切换。
- **风险与边界**：完整风险须知、账号风险与安全提示、新安装默认关闭与首次开启的两次确认规则、本地预警与隐藏规则、只读公开 ESI 等既有边界照旧。所有身份标签、证据计数与核验结果都只是线索，不代表实际意图、在场或安全。
- **验证状态**：`build.ps1 -Test -Staged` 全量门禁 2,947 项检查与 XAML 渲染验证通过。`PackBeta.ps1 -Staged` 已校验包内文件和 SHA-256。线上发布尚未执行。
