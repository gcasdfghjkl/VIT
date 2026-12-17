## Vale Intel Tool 2.6.1-beta.2 · 星图疏排与常显星门修订

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新并按设置同步跳桥。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

本次测试版在六个并列星图的基础上修订专图排版：西部联合图两种布局中的斐德改为独立疏排星门示意；静寂谷全图扩大静寂谷、压缩对舞之域，低安不再专框；4-H 伞环形恢复星门常显与悬停高亮。六个并列星图、双布局切换与全宇宙内的「周边」按钮均保持不变。

| 视图 / 功能 | 本版变化 |
| --- | --- |
| 斐德 / 德克廉 / 黑渊全图 | **斐德在星门拓扑与 2D 布局两种模式下均采用独立疏排的星门示意，不严格按官方坐标**，缓解西部密集区的标注拥挤；仍可在两种布局间切换。所在星域图与血脉 / 特纳 / 维纳尔全图的官方 2D 不变。 |
| 静寂谷 / 特布特 / 对舞之域全图 | 扩大静寂谷区域、压缩对舞之域区域：左上 **特布特（54 个星系）**、中部 **静寂谷（118 个星系）**、右侧 **对舞之域（84 个星系）**，三域共 256 个星系。 |
| 附近 11 个低安星系 | 按各自星门就近分散显示，不再使用专用框、圆圈或特殊连线；低安星系仍按原有标记与颜色区分。 |
| 4-H 伞环形 | 恢复星门连线常显，悬停星系时高亮其直连星门；距离环分层、低安双圈与跳桥紫色虚线不变。 |

图上间距不表示实际光年数；分区异形、疏排与低安就近摆放仅用于阅读，不改变三维距离、星门和跳桥寻路算法。星图排版仍由 VIT 依据 CCP SDE 星门连接与空间坐标离线生成，不使用他人布局。

[4-H 伞环形](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.2/docs/umbrella.png) · [静寂谷 / 特布特 / 对舞之域全图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.2/docs/islands.png) · [斐德 / 德克廉 / 黑渊全图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.2/docs/west.png)

更新检查继续区分测试版和正式版，正式版仍为 2.5.3；只使用正式版请以 GitHub 的 **Latest** 标记为准。

### 下载与反馈

- [下载 Windows x64 测试版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.6.1-beta.2/VIT-2.6.1-beta.2-win-x64.zip) · [查看星图预览](https://github.com/gcasdfghjkl/VIT/tree/v2.6.1-beta.2/docs) · [最新正式版](https://github.com/gcasdfghjkl/VIT/releases/latest)
- ZIP SHA-256：`3B57C3422395F5224BC9C689C2BE01609945882FFE1F33E7A0CD9AC790917CD8`
- Windows 10/11 x64，.NET Framework 4.8，Windows 英语 OCR。程序未签名。核对校验值后完整解压到独立目录，备份个人跳桥表再运行 `VIT.exe`。
- 请在 [Issues](https://github.com/gcasdfghjkl/VIT/issues) 反馈星系名、视图、缩放和复现步骤，不要附上配置、令牌或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)
