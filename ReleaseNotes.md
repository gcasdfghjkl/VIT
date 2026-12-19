## Vale Intel Tool 2.9.2 · 正式版

> [!IMPORTANT]
> **使用前请完整阅读 [《VIT 使用前风险须知》（2.9.2 原文）](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)。** 原文含中文正文与未翻译的英文 Author’s Ramblings，本页与 README 仅为关键摘要，不能替代原文。发布 ZIP 根目录附带同版 `risk-notice.md`；全新安装首次启动的教程会展示全文，**关于** 和 **本次更新** 也可点「风险须知」查看。

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品，也未获 CCP 许可或背书。本地名单监控与彩色频道识别都会自动读屏和 OCR，可能导致账号被临时限制甚至永久封禁。** 关闭本地预警（灰度）只停用本地名单监控，不消除彩色频道 OCR 的账号风险，也不代表其他功能符合游戏规则。CCP 明确禁止在不切换客户端的情况下叠加读取其他 EVE 客户端信息，请勿把多个客户端或角色的日志汇总为实时情报。使用前请查阅 [EVE Online EULA](https://support.eveonline.com/hc/en-us/articles/8413329735580-EVE-Online-End-User-License-Agreement) 和 [CCP 第三方政策（Third Party Policies）](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies)；如无法接受，请勿启用自动读屏、OCR 或频道情报，或停止使用相关功能。
>
> **本地预警（灰度）对新安装默认关闭。** 全新安装首次启动的教程只要求一次 5 秒风险确认，独立于灰度开关，确认教程不会开启本地预警，也不能替代未确认者首次开启灰度的两次确认。未确认过本地风险者首次开启灰度，须连续完成两次账号风险确认，每次等满 5 秒后手动确认；取消任一次都保持关闭。即使通过两次确认也只是解锁开关，仍须手动点「开始监控」。**旧版已完成本地风险确认的用户升级时沿用原有本地监控状态和设置，不再重复提示，升级也不会重做教程。**
>
> **频道情报会自动外发角色名与角色 ID。** 明确只报一名角色的危险报点，即使舰型普通、没有隐投线索、未手动标记或本地预警（灰度）关闭，也会自动排队把该角色名提交 ESI 核对身份，再按角色 ID 查询 zKillboard，无须点击或另行授权；能唯一识别的疑似隐投角色及手动标记且有报点的角色同样核验。原始聊天日志只在本机读取，但角色名和角色 ID 会离开本机。其他联网：按设置获取战报、在后台检查并下载 GitHub 正式版更新（经用户确认后才替换 `VIT.exe`）、同步跳桥并更新作者跳桥清单、访问已配置的订阅来源；在 **特别关注** 中手动添加数字角色 ID 时，仅该次添加会把该 ID 提交 ESI 解析成角色名；点击「分析名单」才会把角色名提交给第三方 LocalThreat；「读取 DScan」默认关闭，开启后访问 dscan.info 或 dscan.icu 会向对应网站暴露你的 IP 与所读取的扫描 ID；手动点击 BR 主站或备用入口会访问 br.evetools.org 或 warbeacon.net。不想自动外发时请勿启用频道情报。
>
> **隐私与本地数据**：选区截图只在内存中处理，不保存或上传；没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。复制预警、复制名单、复制 ID、复制路线等主动操作会覆盖系统剪贴板；Ctrl+Alt+L 仅读取一次当前剪贴板。**请不要分享配置文件。** 配置可能包含路径、角色名与标记、特别关注名单、自动或手动加入的投子清单、星系、框选坐标、订阅地址、跳桥设置和授权信息；跳桥授权的刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。完整细则以须知原文为准。
>
> **请勿下载任何他人/群提供/分享给你的VIT版本，仅使用 [GitHub Release](https://github.com/gcasdfghjkl/VIT/releases) 和反馈群 1134050509 提供的最新版本。**

### 本次更新

| 项目 | 2.9.2 的变化 |
| --- | --- |
| 多人报点中的穿梭机 | 例如 `Vex Marlow Shuttle, PilotTwo nv`，只给 Vex Marlow 的名字加灰底。PilotTwo 舰型不明，整张气泡照常按威胁等级配色，不再降为低优先级。若无法确定谁在驾驶穿梭机，则不标灰。 |
| 风险须知全文 | 全新安装首次启动的教程展示《VIT 使用前风险须知》全文，包括中文正文及未翻译的英文 Author’s Ramblings 原文，不删改、不翻译；仍须等满 5 秒并手动确认，直接关闭教程会退出。已确认过的旧版用户升级不会重做该教程。 |
| 风险须知入口 | **关于** 和 **本次更新**（含更新后首次启动的提示）均新增「风险须知」按钮，可打开同一份完整原文；**关于** 仍可重开教程、查看本次更新。 |
| 风险须知随包附带 | 发布 ZIP 根目录新增 `risk-notice.md`；README 与本页顶部醒目链接到 GitHub 上 v2.9.2 对应版本的完整原文。 |
| 保持不变 | 单人气泡中确认的穿梭机仍为低优先级；隐投多人同报仍只给具体有隐投记录的角色行紫底，气泡本体保持普通或其他原有优先配色，纯区域联判不为其他角色行染色。既有功能、判据、声音档位、距离计算及升级与确认规则沿用 2.9.1。 |

本地预警（灰度）对新安装默认关闭；自动读屏与 OCR 的账号风险不因本次规则调整或关闭灰度而降低。完整风险、原文示例与边界见 [VIT 使用前风险须知](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[README](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/README.md) 与 [HELP](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/HELP.md)。

### 升级提示

- **2.8.0.9 及更早版本可直接手动安装 2.9.2**：下载完整 ZIP 并核对 SHA-256，退出旧版并备份自行修改过的 `JumpBridges.txt`，完整解压到独立目录后运行 `VIT.exe`。需要 Windows 10 / 11 x64、.NET Framework 4.8 和 Windows 英语 OCR；程序未签名。新版 ZIP 包含 `VIT.exe`、`JumpBridges.txt`、`risk-notice.md`、`QuickStart.txt`、`FEEDBACK.txt`、`README.md` 和内嵌同版手册的 `HELP.md`。
- 安装 2.9.0 或更新版本后，后续新正式版会在每次启动时后台检查并自动下载、核验；用户点击确认后替换 `VIT.exe`、保留旧版备份并重启。更新不会覆盖设置和个人 `JumpBridges.txt`。检查、下载、校验或安装失败时，可在 **关于** 重试或加入反馈群 **1134050509** 求助，也可直接前往 [GitHub Releases](https://github.com/gcasdfghjkl/VIT/releases) 手动下载完整 ZIP。
- 升级会沿用旧版配置与选区。**旧版已完成本地风险确认的用户沿用原有本地监控状态与设置，不再重复提示**；安装更新后的首次启动会弹出一次本次更新提示，可在 **关于 → 本次更新** 重看，提示中也可点「风险须知」重读完整原文；**仅全新安装**首次运行先显示一次启动教程，展示完整风险须知全文并须等满 5 秒手动确认。首次启动教程、**关于** 和更新页（**本次更新**）均提示欢迎加入反馈群 **1134050509**，分享使用感受、反馈 BUG。
- **请勿下载任何他人/群提供/分享给你的VIT版本，仅使用Github Release和反馈群提供的最新版本。**

### 下载与反馈

- [下载 Windows x64 正式版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.9.2/VIT-2.9.2-win-x64.zip)
- [查看发布页与校验文件](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.9.2) · [反馈问题](https://github.com/gcasdfghjkl/VIT/issues)
- ZIP SHA-256：`534423DD77DFE4E0405649C693F375D8C37D552F86677061F7F5A4C91EDC83C1`
- 欢迎加入反馈群 1134050509，分享使用感受、反馈 BUG。反馈请注明版本 2.9.2、复现步骤与相关设置；请勿附上配置、令牌、原始日志、真实扫描链接或私人聊天记录。提交前请阅读 [《VIT 使用前风险须知》](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/.agents/collab/risk-notice.md)、[README](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/README.md) 与离线 [使用手册](https://github.com/gcasdfghjkl/VIT/blob/v2.9.2/HELP.md) 的风险和隐私说明。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)

**自愿支持**：**关于** 和更新弹窗提示原文：「请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology」。完全自愿。
