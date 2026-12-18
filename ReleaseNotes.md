## Vale Intel Tool 2.8.0.3 · 正式版

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。本地名单监控与彩色频道识别的自动读屏、OCR 都可能导致账号受限或封禁。** 关闭本地预警（灰度）只停用本地名单监控，不会消除彩色频道的 OCR 风险，也不代表其他辅助功能符合游戏规则。使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿开启任何屏幕监控。
>
> **本地预警（灰度）对新安装默认关闭。** 全新安装的启动教程仅有一次 5 秒风险确认，独立于灰度开关，确认教程不会开启本地预警。未确认过本地风险者首次开启灰度，须连续完成两次账号风险确认，每次等满 5 秒后手动确认；取消任一次都保持关闭。即使通过两次确认也只是解锁开关，仍须手动点「开始监控」。**旧版已完成本地风险确认的用户升级时沿用原有本地监控状态和设置，不再重复提示。**
>
> **频道危险报点会自动核验角色。** 明确只报一名角色的危险报点，即使没有隐投线索、即使本地预警（灰度）关闭，也会自动排队把该角色名提交 ESI 核对身份，再按角色 ID 查询 zKillboard；无须点击或另行授权。原始聊天日志只在本机读取，但角色名和角色 ID 会离开本机。不想外发时请勿启用频道情报。手动「分析名单」才会把角色名提交给第三方 LocalThreat；程序还会联网获取战报、检查更新、按设置同步跳桥并更新作者跳桥清单。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。**请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标、投子清单和订阅地址；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

| 项目 | 2.8.0.3 的变化 |
| --- | --- |
| 隐投提示文案 | 「确认 BLOPS」「确认 CYNO」「确认 BLOPS+CYNO」「确认隐投」统一改为 **有隐投记录**。只由三跳联判成立、没有走历史标签路径的气泡保留 **有隐投记录 · 联判**。 |
| 历史参考说明 | BLOPS / CYNO 是 zKillboard 的历史标签，仅作历史参考，不代表此次正在隐投。气泡标签旁与 **有隐投记录** 试听旁新增小问号，悬停可看对 zKB BLOPS 历史标签的解释。 |
| 联判与 zKB | 说明三跳联判并非 zKillboard 命中，不依赖历史标签查询结果。**判定规则、门槛、时长、计数、回退记忆、声音与触发时机均不变。** |

[zKillboard 官方说明](https://github.com/zkillboard/zkillboard/blob/master/information/faq.md#character-labels)：BLOPS 指该角色过去 90 天内曾驾驶黑隐特勤战列舰作为攻击方出现在战报中。

### 升级提示

- 更新前退出旧版并备份自行修改过的 `JumpBridges.txt`。下载完整 ZIP 并核对 SHA-256，完整解压到独立目录，保留同目录的 `JumpBridges.txt` 后运行 `VIT.exe`。需要 Windows 10 / 11 x64、.NET Framework 4.8 和 Windows 英语 OCR；程序未签名。新版 ZIP 包含 `VIT.exe`、`JumpBridges.txt`、`QuickStart.txt`、`FEEDBACK.txt`、`README.md` 和内嵌同版手册的 `HELP.md`。
- 升级会沿用旧版配置与选区。**旧版已完成本地风险确认的用户沿用原有本地监控状态与设置，不再重复提示**；原有已启用选区、校准和 **启动时监控** 等偏好继续保留。未确认过本地风险者仍须先阅读风险并自行开启灰度，首次开启要完成两次各 5 秒的确认；旧版已勾选的 **启动时监控** 仅在灰度开启时生效。安装更新后的首次启动会弹出一次本次更新提示，可在 **关于 → 本次更新** 重看；**仅全新安装**首次运行先显示一次 5 秒风险确认的启动教程。
- 旧版自动更新器可能不识别四段版本号；如无法自动更新或校验失败，请直接前往 [GitHub Releases](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.8.0.3) 手动下载完整 ZIP，不要使用不完整的更新包。

### 下载与反馈

- [下载 Windows x64 正式版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.8.0.3/VIT-2.8.0.3-win-x64.zip) · [查看发布页与校验文件](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.8.0.3) · [反馈问题](https://github.com/gcasdfghjkl/VIT/issues)
- ZIP SHA-256：`AE22A4F18F0DB9DD9AF842DEABF8BC57D9976F3F3721F2558C8D5533B72AC520`
- 构建、测试与安装包校验：通过 2,018 项检查及 XAML 渲染，已校验发行包。
- 反馈请注明版本 2.8.0.3、复现步骤与相关设置；请勿附上配置、令牌、原始日志、真实扫描链接或私人聊天记录。提交前请阅读 [README](https://github.com/gcasdfghjkl/VIT/blob/v2.8.0.3/README.md) 与离线 [使用手册](https://github.com/gcasdfghjkl/VIT/blob/v2.8.0.3/HELP.md) 的风险和隐私说明。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)

**自愿支持**：**关于** 和更新弹窗提示原文：「请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology」。完全自愿。
