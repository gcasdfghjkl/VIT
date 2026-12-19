# VIT 使用前风险须知

**VIT 不是 CCP 官方产品，也没有获得 CCP 的授权或认可。** 使用 VIT 的风险由你自己承担；使用过程中，你可能被临时限制或永久封禁账号。如果你无法接受这些风险，请不要启用自动读屏、OCR 或频道情报功能，或者直接停止使用 VIT。

## 这些功能存在规则风险

- **本地名单监控（灰度）**：VIT 会截取你框选的游戏画面，识别本地成员名单、颜色和人数，并自动发出提醒。虽然 VIT 不修改客户端，也不自动操作角色，但 VIT 有可能被认定为代替玩家持续监视本地名单，从而获得不公平优势。新安装默认关闭，但并不表示开启后就一定安全。
- **彩色频道识别**：VIT 会用 OCR 读取可见的聊天内容，并增强对聊天内容的分析。该功能独立于本地名单监控；即使关闭本地预警，彩色识别仍会继续运行，相关账号风险也不会因此消除。
- **频道日志分析**：VIT 会读取游戏在本机生成的 Chatlogs 纯文本聊天日志。频道日志不属于游戏内部缓存，因此读取频道日志本身不属于 CCP 明确禁止的“抓取 EVE 缓存”。但 VIT 自动实时解析日志、发出预警、标记地图和显示桌面提醒，仍属于第三方软件处理游戏信息；这类处理并未获得官方明确许可。
- **多开情报汇总**：VIT 会读取日志目录中匹配的日志文件。如果同一台电脑上有多个 EVE 客户端或角色写入日志，这些日志可能被合并分析。CCP 已明确把以下做法列为违规：使用其他 EVE 客户端的信息叠加到当前客户端，从而不必切换窗口就获得多实例的实时情报。即使只使用单个客户端，OCR 与自动日志分析仍然有风险，但应避免把多个客户端或多个角色的情报汇总到一个界面。

## 关于 VIT 的技术边界

当前版本不会读取或修改游戏内存，不会注入客户端，不会抓取游戏缓存，也不会自动执行按键、点击或其他游戏操作；截图与 OCR 画面只在本机内存中处理，不保存，也不上传。

这些设计降低了一些特定技术风险，但并不代表 CCP 允许使用 VIT，也不能消除一种风险：自动读屏或自动情报可能带来不公平优势。

## 数据与隐私

### 1. 本地截图、聊天记录和剪贴板

- **截图与 OCR**：对选区的截图和彩色 OCR 画面都只在内存中处理，不保存、不上传。但 VIT 识别出的角色名、报点等信息，可能写入本地事件记录、提示文件或设置文件。
- **原始聊天日志**：VIT 默认从 Windows 文档目录下的 `EVE\logs\Chatlogs` 读取日志，日志目录可以修改。原始日志由 VIT 在本机读取，但 VIT 可能自动发送日志中的角色名和角色 ID，详见下文。
- **剪贴板**：点击“复制预警”“复制名单”“复制 ID”“复制路线”等操作，会主动覆盖系统剪贴板。VIT 不持续监听剪贴板；按 `Ctrl+Alt+L` 时会读取一次当前剪贴板，并把其中的名单提交给 ESI。若剪贴板里有无关的私人文本，请勿使用该快捷键。
- **本地配置**：配置保存在 `%LOCALAPPDATA%\LocalWatch\settings.json`，可能包含本地路径、日志目录、框选坐标、星系、角色标记、特别关注名单、自动或手动加入的“投子”名单、屏蔽规则和订阅地址。即使你没有完成 ESI 授权，这些内容也可能泄露你的个人部署设置和游戏内情报。**请不要分享配置文件**。

### 2. 启用频道情报后的自动外发

开启频道情报后，以下操作会自动把数据发送到本机之外，不需要你点击按钮：

- 当危险报点明确只报出一名角色时，**即使没有任何隐投线索，即使本地预警（灰度）关闭**，VIT 仍可能自动把该角色名提交给 EVE ESI 核对身份，然后用角色 ID 查询 zKillboard。
- 自动关注的疑似角色，以及你手动标记、且有人报出相关信息的角色，也可能触发同样的身份核验。
- 原始聊天正文留在本机，但**角色名、角色 ID 及与请求相关的数据会离开本机**，被发送给 ESI 和 zKillboard。

如果你不希望频道中的角色名被程序自动提交，请不要启用频道情报。关闭本地预警并不等于关闭这些自动核验。

### 3. 需要你主动点击或开启后才发生的联网操作

- **角色查询**：手动输入或粘贴名单并查询时，角色名会提交给 EVE ESI，以取得角色 ID 等资料；查询结果可再用于打开 zKillboard。
- **特别关注**：直接添加完整角色名时，这个添加操作只在本地进行，不会因此把角色名外发；手动输入数字角色 ID 时，这个 ID 会被提交给 ESI，用于一次性把 ID 解析为角色名。
- **分析名单 / LocalThreat**：点击「分析名单」或「LocalThreat ↗」后，VIT 会通过 ESI 获取角色 ID，并把匹配的角色名提交给第三方 LocalThreat，生成可分享的报告。一次最多 50 人。报告可能被长期保存或被他人查看，**停止分析或关闭 VIT 都无法撤回已提交的数据**。
- **读取 DScan（默认关闭）**：只有开启该项功能后，VIT 才会读取所选频道关联的 dscan.info 或 dscan.icu 公开扫描页面。访问会向对应网站暴露你的 IP 和所读取的扫描 ID；VIT 只读取公开扫描数据，不会上传聊天正文或成员名单，也不会替你上传扫描。
- **打开外部链接**：点击气泡中的角色名、zKillboard、战报主站或备用入口时，会用浏览器打开对应第三方网站，并向对方网站提供相关角色名、ID、请求信息及你的网络信息。

### 4. 后台联网

即使不启用频道情报，VIT 仍会为正常功能访问网络，例如：

- 从 zKillboard R2Z2 获取战报，并通过 ESI 补充舰船、联盟及角色信息；
- 检查并下载 GitHub 正式版更新；
- 获取作者维护的跳桥清单，以及你配置的联盟在线线路表。
- 如果你配置了外部线路表订阅地址，该来源会收到你的请求；该地址保存在本地配置中，请不要在地址中写入密码、令牌、内网地址等敏感信息。

### 5. ESI 授权和第三方站点

- 跳桥数据授权使用 CCP 的 ESI OAuth，可能在本机保存角色名、角色 ID 和 Client ID；刷新令牌由当前 Windows 用户的 DPAPI 加密。该加密不能替代 Windows 账户安全措施，**不要在共享电脑上授权**。
- LocalThreat、zKillboard、DScan 网站、战报站点等都有自己的隐私政策。你提交的名单或报告可能被公开、被索引或长期保存，VIT 无法保证这些内容可以被删除。
- 反馈问题时，请先移除角色名、配置、授权信息、订阅地址、日志目录、私人聊天记录和原始截图等内容。

## 警报不等于事实

VIT 的提示来自 OCR、文字规则、历史 zKillboard 标签及有限的上下文，可能出现误读、漏报、过期或错配。任何警报都不证明角色一定在场、属于敌对、正在隐投或构成威胁。请始终以游戏内侦察和人工判断为准，不要仅凭 VIT 的提示举报、攻击或执行其他游戏操作。

## 怎样降低风险

1. **风险最低的用法**：只使用星图、公开战报、公开数据和手动查询，不启用自动读屏或频道情报。
2. **使用 OCR 或频道情报时**：只使用单个客户端，不合并多开账号的日志；由你自己做决定，不让程序代替你操作。
3. **管理数据外发**：不启用频道情报，即可避免因监听报点而触发的自动 ESI/zKillboard 查询；不要随意点击分析名单或提交包含敏感角色的报告；不要分享配置、日志或令牌。
4. **不确定时不要开启**：长期使用而未被处理，并不代表官方允许；CCP 保留随时处罚不公平优势行为的权利。需要确定性时，应向 CCP Support 提交具体用途进行询问。

相关政策以 [EVE Online EULA](https://support.eveonline.com/hc/en-us/articles/8413329735580-EVE-Online-End-User-License-Agreement) 和 [CCP Third Party Policies](https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies) 为准。本文是关于功能与规则风险的使用提示，不是法律意见。

### Author’s Ramblings

The following is just my own irresponsible rambling. None of it is an official position or endorsement, and none of it is meant as a dig at anyone in particular.

CCP—or Fenris Creations, as it’s now called—still seems stuck in 2016 when it comes to drawing the line on third-party software. Yet EVE is a game that lives and dies by intelligence. By my own reckoning, 95% of the intelligence-sharing in EVE actually happens outside EVE itself: voice comms, chat apps, ancient Jabber, every kind of alert tool under the sun. The intelligence these tools provide is always uncertain, inaccurate, and anything but transparent. O-Preview, for one, looks to me like exactly the kind of tool the EULA explicitly rules out. Team Security [already spelled this out back on 24 February 2016](https://www.eveonline.com/news/view/overlays-isk-buyer-amnesty-and-account-security): putting other EVE clients’ overviews over your active client—getting real-time intel from multiple instances without switching windows—is against the rules. So is using an overlay to activate modules on another client without switching to it. Their reasoning was that this changes how the game is played and gives players an unfair advantage.

After all these years, though, input-broadcast multiboxing—in PvP and even in PvE—seems to have only increased. I won’t name the alliance everyone’s heard about, the one supposedly running twenty or thirty accounts at once to farm flashpoints in Pochven. Has CCP ever actually done anything about them—in any consistent or transparent way? Hah. I’m not vouching for VIT’s safety, and I’m not promising that using it won’t get you banned. But from what ordinary players can see, CCP’s enforcement of its third-party software rules amounts to pretty much nothing. It reminds me of a joke about *Star Citizen*: a GM checks for cheaters by going invisible, standing next to them, and watching—only to get spotted through their wallhack.

At the end of the day, the lesson is the same for every tool: **Your account, Your risk, Your call. If you can live with it, use it. If you can’t, don’t.**
