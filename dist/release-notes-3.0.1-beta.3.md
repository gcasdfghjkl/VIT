## Vale Intel Tool 3.0.1-beta.3 · 测试版（GitHub Pre-release）

> [!IMPORTANT]
> **这是手动下载的测试版，不替换 2.12.3 正式版。** 自动更新只接收正式版。请从[本版发布页](https://github.com/gcasdfghjkl/VIT/releases/tag/v3.0.1-beta.3)下载完整 ZIP，核对同名 `.sha256` 后再解压。使用前请备份配置并保留正式版。

> [!WARNING]
> **账号风险照旧且必须先读完整须知。** VIT 不是 CCP 官方产品，也未获 CCP 许可或背书。本地名单监控与彩色频道识别的自动读屏、OCR 仍可能导致账号被临时限制甚至永久封禁。关闭本地名单预警只停用本地名单监控，不消除彩色频道 OCR 的账号风险。「隐投预警」独立面板的总开关「自动隐投核验」默认关闭，此时后台队列不会自动向 ESI／zKillboard 核验，也不会应用在途核验结果；手动核验、阵亡核验、手动角色查询与手动标记等独立功能照旧，仍可能联网。请先阅读 [《VIT 使用前风险须知》（2.9.2 定稿原文）](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[EVE Online EULA](https://support.eveonline.com/hc/en-us/articles/8413329735580-EVE-Online-End-User-License-Agreement) 与 [CCP 第三方政策](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)。

### 本次更新（相对 3.0.1-beta.2）

- **星图工具栏**：修复星图下方工具栏按钮和文字偏小的问题。原先上下留白使「选择星域」按钮在工具栏内从 26 缩到 18 个逻辑像素；现在恢复到 26。工具栏总高度、按钮顺序和操作方式不变。
- **最小窗口**：新增 1000×640 布局测试，检查工具栏行高、按钮高度以及按钮在工具栏内的实际缩放比例。窗口整体仍会随可用空间缩放。
- **兼容性**：保留 beta.2 的主题、字体与设置抽屉，不改变预警、识别、隐私或联网行为。
- **核验提示**：身份标签、证据计数与核验结果仅供参考，不代表实际意图、在场或安全。
- **验证**：定向测试通过：Workspace 76 项、Welcome 77 项，共 153 项。未运行全量测试。
- **ZIP SHA-256**：`52F6E0A0F532E64922E73A8D601382DD2AF6714D7D8FB5EF53B4583DE305AD27`
