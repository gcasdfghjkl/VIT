## Vale Intel Tool 2.6.0-beta.4 · 4-H 分岛重排与星图标注修订

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新并按设置同步跳桥。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

本次测试版重排 4-H 星门分岛、简化 4-H 专图切换，并调整星图标注与战报星域徽标。星图排版仍仅依据 CCP SDE 的星门连接与空间坐标离线生成，不使用他人布局。

| 视图 / 功能 | 本版变化 |
| --- | --- |
| 4-H 专图切换 | 只保留 **环形分层（距离环）** 与 **星门分岛** 两种视图；4-H 不再提供独立的官方 2D 视图或切换入口。星域图与两张联合图的规整星门拓扑 / 官方 2D 切换不变。 |
| 4-H 星门分岛 | 四区重排：**特布特及周边（30）左上、低安及其他周边（13）左下、静寂谷（97）右侧、对舞之域（12）右下**，共 152 个星系；区块大小按各区块星系数调整。仍隐藏安等 ≥ 0.45、波赫文及 J7HZ-F 的星系。 |
| 斐 / 德 / 黑 | 优化斐德密集区的星系名标注避让，减少与其他标注、星点和预警的相互遮挡。 |
| 重点高亮 | 原「重点标注」复选框更名为 **重点高亮**。勾选后为路线、当前位置、集结点、选中、预警、击毁与悬停相邻等关键名字加描边，不再因此隐藏普通星系名。 |
| 星图字号 | 星系名字号随放大而增大，并设有上限，避免过度放大时标注遮满星图。 |
| zKB 战报 | 列表每行星域徽标缩为单字：**谷 / 特 / 对 / 血 / 纳 / 维 / 斐 / 德 / 黑**（依次对应静寂谷、特布特、对舞之域、血脉、特纳、维纳尔、斐德、德克廉、黑渊）；分页名称与默认核心分页不变。 |

[4-H 距离环](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.4/docs/umbrella.png) · [4-H 星门分岛](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.4/docs/islands.png) · [四个出口示意图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.4/docs/4h-routes.png)

4-H 分岛图隐藏的星系不代表安全。图上间距不表示实际光年数；三维距离、星门和跳桥寻路算法不变。官方 2D 视图仅用于星域图与联合图，按各卡片区域分别适配宽度和高度，星系密集处请放大查看。

更新检查继续区分测试版和正式版，正式版仍为 2.5.3。旧版客户端仍可能提示此测试版；只使用正式版请以 GitHub 的 **Latest** 标记为准。

### 下载与反馈

- [下载 Windows x64 测试版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.6.0-beta.4/VIT-2.6.0-beta.4-win-x64.zip) · [查看星图预览](https://github.com/gcasdfghjkl/VIT/tree/v2.6.0-beta.4/docs) · [最新正式版](https://github.com/gcasdfghjkl/VIT/releases/latest)
- ZIP SHA-256：`29CBDE373F21CBA31A392D0893159C95AFB94385C16FAB0870A21E62FCE84D10`
- Windows 10/11 x64，.NET Framework 4.8，Windows 英语 OCR。程序未签名。核对校验值后完整解压到独立目录，备份个人跳桥表再运行 `VIT.exe`。
- 请在 [Issues](https://github.com/gcasdfghjkl/VIT/issues) 反馈星系名、视图、缩放和复现步骤，不要附上配置、令牌或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)
