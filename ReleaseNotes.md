## Vale Intel Tool 2.10.7 · 正式版

> [!IMPORTANT]
> **使用前请完整阅读 [《VIT 使用前风险须知》（2.9.2 定稿原文）](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)。** 原文含中文正文与未翻译的英文 Author’s Ramblings，本页与 README 仅为关键摘要，不能替代原文。发布 ZIP 根目录附带同版 `risk-notice.md`；全新安装首次启动的教程会展示全文，**关于** 和 **本次更新** 也可点「风险须知」查看。**2.10.7 不改写定稿原文，沿用 2.10.1 起披露的数据处理、本地保存与可能外发范围。**

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品，也未获 CCP 许可或背书。本地名单监控与彩色频道识别都会自动读屏和 OCR，可能导致账号被临时限制甚至永久封禁。** 关闭本地预警（灰度）只停用本地名单监控，不消除彩色频道 OCR 的账号风险，也不代表其他功能符合游戏规则。CCP 明确禁止在不切换客户端的情况下叠加读取其他 EVE 客户端信息，请勿把多个客户端或角色的日志汇总为实时情报。使用前请查阅 [EVE Online EULA](https://support.eveonline.com/hc/en-us/articles/8413329735580-EVE-Online-End-User-License-Agreement) 和 [CCP 第三方政策（Third Party Policies）](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)；如无法接受，请勿启用自动读屏、OCR 或频道情报，或停止使用相关功能。
>
> **本地预警（灰度）对新安装默认关闭。** 全新安装首次启动仍需阅读完整风险须知，等满 5 秒并手动确认教程；这不等于启用本地预警，也不能替代未确认者首次开启灰度的两次确认。未确认过本地风险者首次开启灰度，须连续完成两次账号风险确认，每次等满 5 秒后手动确认；取消任一次都保持关闭。即使通过确认也只是解锁开关，仍须手动点「开始监控」。旧版已完成本地风险确认的用户升级时沿用原设置与状态，不再重复提示，升级也不会重做教程。
>
> **频道情报会自动外发角色名、角色 ID 与有关战报 ID。** 明确只报一名角色的危险报点，即使舰型普通、没有隐投线索、未手动标记或本地预警（灰度）关闭，也会自动把角色名提交 ESI 核对身份，再按角色 ID 查询 zKillboard。隐投身份/证据核验可能额外按角色 ID 查询 zKillboard，包括最近损失等公开证据。阵亡核验中，频道里带数字 KM ID 的链接会将该击毁邮件（KM）/战报 ID 提交 zKillboard，由 zKillboard 按 ID 直接取得完整战报，通常无需再向 ESI 重复查询；仅所取记录不完整但带哈希时，或游戏内链接本身带有效哈希时，才把该哈希提交 CCP ESI 核验。程序不会因此上传完整聊天正文、截图或本地名单，但角色名、角色 ID、KM/战报 ID 或链接中的哈希等查询数据会离开本机。核验未命中、失败或没有标签都不等于安全。**多人报点中识别到的目标名也可能逐人提交 ESI／zKillboard。**
>
> **其他联网照旧。** 按设置获取战报、在后台检查并下载 GitHub 正式版更新（经用户确认后才替换 `VIT.exe`）、按配置同步跳桥并更新作者跳桥清单、访问已配置的订阅来源；在 **特别关注** 手动添加数字角色 ID 时，仅该次添加会把该 ID 提交 ESI 解析成角色名；点击「分析名单」才会把名单提交给第三方 LocalThreat；「读取 DScan」默认关闭，开启后访问 dscan.info 或 dscan.icu 会暴露 IP 与所读取的扫描 ID；手动打开 BR 主站或备用入口会访问 br.evetools.org 或 warbeacon.net。不想自动外发时请勿启用频道情报。
>
> **隐私与本地数据。** 选区截图与 OCR 只在内存中处理，不保存或上传截图或原始聊天日志；没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。复制预警、名单、ID、路线等主动操作会覆盖系统剪贴板；Ctrl+Alt+L 仅读取一次当前剪贴板。**隐投关注名单、身份/标记及最后目击记录仅在本机持久化，跨重启保留，不上传或云同步**；可含角色名、数字 ID、星域/星系、报点与击毁时间、舰型、状态、击毁地点和 KM 链接，不存原始聊天或截图。**请不要分享配置文件、数据文件或日志。** 配置还可能含路径、特别关注名单、订阅地址和跳桥授权信息；跳桥刷新令牌由当前 Windows 用户的 DPAPI 加密保存。完整风险底线以须知原文为准。
>
> **请勿下载任何他人/群提供/分享给你的VIT版本，仅使用 [GitHub Release](https://github.com/gcasdfghjkl/VIT/releases) 和反馈群 1134050509 提供的最新版本。**

### 本次更新

> **使用增强频道识别时，请禁用游戏频道的「浅色背景」。**

- **恢复角色名右侧紧凑分段条**：频道情报气泡的「投子」「单浪」「小队」「无威胁」「踢桶人」「捕鲸者」六项恢复显示在角色名右侧的紧凑分段条，行高为 20/34 像素；六项仍可独立多选，可同时开启任意多个，再次点击只取消该标签，不影响其他标签。2.10.6 的 4-H 伞图（含 6 光年和 8 光年标记）、标签语义、标记管理与隐投 V6 规则继续沿用，详见 README 与 HELP。
- **核验状态短标记**：气泡中的核验状态改为短标记，悬停角色名可查看完整核验状态；右下角「角色标记」→「近期目击」仍保留完整核验状态显示。本次不更改证据、判定、计时或缓存规则。
- **保留的边界**：本地预警（灰度）对新安装默认关闭；账号风险不因界面调整或关闭灰度而降低。手动或自动标签、核验结果与捕鲸者提示都只是线索，不代表实际意图、在场或实际能力，也不保证安全。

本地预警（灰度）对新安装默认关闭；账号风险不因本次功能变化或关闭灰度而降低。完整风险原文、边界与示例见 [VIT 使用前风险须知（2.9.2 定稿）](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[README](https://github.com/gcasdfghjkl/VIT/blob/v2.10.7/README.md) 与 [HELP](https://github.com/gcasdfghjkl/VIT/blob/v2.10.7/HELP.md)。

### 升级提示

- **2.8.0.9 及更早版本可直接手动安装 2.10.7**：下载完整 ZIP 并核对发布页同名 `.sha256`，退出旧版并备份自行修改过的 `JumpBridges.txt`，完整解压到独立目录后运行 `VIT.exe`。需要 Windows 10 / 11 x64、.NET Framework 4.8 和 Windows 英语 OCR；程序未签名。发布 ZIP 包含 `VIT.exe`、`JumpBridges.txt`、`risk-notice.md`、`QuickStart.txt`、`FEEDBACK.txt`、`README.md` 和内嵌同版手册的 `HELP.md`。
- 2.10.1 及更新版本会按三级来源在每次启动时后台检查并自动下载、核验，仍需你确认才替换 `VIT.exe` 并重启；也可在顶栏合并按钮或 **关于** 手动检查与重试。失败可加入反馈群 **1134050509** 求助，或到 [GitHub Releases](https://github.com/gcasdfghjkl/VIT/releases) 手动下载完整 ZIP 并核对 `.sha256`。更新不会覆盖设置和个人 `JumpBridges.txt`。
- 升级沿用旧版配置、选区与本地监控状态；仅全新安装首次运行显示启动教程并展示完整风险须知全文，安装更新后首次启动的本次更新提示可在 **关于 → 本次更新** 重看，**关于** 与 **本次更新** 均可点「风险须知」。旧版已完成风险确认者升级不再重复提示。
- **请勿下载任何他人/群提供/分享给你的VIT版本，仅使用Github Release和反馈群提供的最新版本。**

### 下载与反馈

- [下载 VIT 2.10.7 Windows x64 正式版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.10.7/VIT-2.10.7-win-x64.zip)
- [查看 v2.10.7 发布页与校验文件](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.10.7) · [反馈问题](https://github.com/gcasdfghjkl/VIT/issues)
- 欢迎加入反馈群 1134050509，分享使用感受、反馈 BUG。反馈请注明版本 2.10.7、复现步骤与相关设置；请勿附上配置、数据文件、令牌、原始聊天日志、真实扫描链接或私人信息。表单见 [FEEDBACK.txt](https://github.com/gcasdfghjkl/VIT/blob/v2.10.7/FEEDBACK.txt)。提交前请阅读 [《VIT 使用前风险须知》](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[README](https://github.com/gcasdfghjkl/VIT/blob/v2.10.7/README.md) 与离线 [使用手册](https://github.com/gcasdfghjkl/VIT/blob/v2.10.7/HELP.md) 的风险和隐私说明。

升级请从 GitHub Release 下载完整 ZIP，并核对发布页同名 `.sha256` 文件中的校验值；若旧版未提示更新，可直接手动下载完整 ZIP。若本页链接尚打不开，表示该正式版尚未发布，请勿在非官方来源寻找安装包。
