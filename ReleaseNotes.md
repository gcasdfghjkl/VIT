## Vale Intel Tool 2.6.0-beta.3 · 星图与战报细节修订

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新并按设置同步跳桥。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

本次测试版对 4-H 专图、联合图方位和战报默认视图做细节修订，延续 2.6.0 测试版的星图双视图与离线排版。星图排版仍仅依据 CCP SDE 的星门连接与空间坐标生成，不使用他人布局。

| 视图 | 本版变化 |
| --- | --- |
| 4-H 环形分层（距离环） | 隐藏常驻星门连线，悬停只显示直连出口。保留 6 光年内、6–8 光年和外围一跳三层，**去掉 3 光年虚线参考圈**。低安星系用双圈，颜色跟随所在距离环（内圈蓝色、外圈紫色、外围灰色）。 |
| 单星域拓扑 | 参考三维坐标的 X/-Z 投影，按实际三维门距加权，减少短门被拉长的情况。 |
| 三神裔星系 | 专图中缩为较小的红底三角徽记，不可点击或跳入。 |
| 4-H 星门分岛 | 沿用上一版四区布局；分岛与官方 2D 直接原地切换，不再单独提供「星门拓扑」按钮。官方 2D 中特布特在左侧、低安及其他周边在左下。 |
| 血 / 特 / 维 | 规整星门拓扑参考三维方位：血脉左上、特纳右上、维纳尔下方。与官方 2D 的原地切换保留。 |
| 斐 / 德 / 黑 | 规整星门拓扑参考三维方位：斐德在左、德克廉右上、黑渊右下。与官方 2D 的原地切换保留。 |
| 战报 | 启动和返回 4-H 时选中「静/特/对」核心分页（静寂谷、特布特、对舞之域，实时刷新）。 |
| 星图交互 | 切换星图的按钮不再显示红色未读圆点；「周边」的缩放幅度比上一版略小，可看到更多邻近星系；星座按真实星座 ID 归属，悬停时以浅光提示。 |

[4-H 距离环](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.3/docs/umbrella.png) · [4-H 星门分岛](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.3/docs/islands.png) · [分岛官方 2D](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.3/docs/islands-2d.png) · [四个出口示意图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.3/docs/4h-routes.png)

官方 2D 视图按各图、各卡片区域分别适配宽度和高度，星系密集处请放大查看。图上间距不表示实际光年数；三维距离、星门和跳桥寻路算法不变。**分岛图隐藏的星系不代表安全。**

更新检查继续区分测试版和正式版，正式版仍为 2.5.3。旧版客户端仍可能提示此测试版；只使用正式版请以 GitHub 的 **Latest** 标记为准。

### 下载与反馈

- [下载 Windows x64 测试版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.6.0-beta.3/VIT-2.6.0-beta.3-win-x64.zip) · [查看星图预览与 2D 对比](https://github.com/gcasdfghjkl/VIT/tree/v2.6.0-beta.3/docs) · [最新正式版](https://github.com/gcasdfghjkl/VIT/releases/latest)
- ZIP SHA-256：`D52E0667BF0EC7A87D7F113B2833A33F2ACDBCD3FDE4821B58F0C805DB9D3F0B`
- Windows 10/11 x64，.NET Framework 4.8，Windows 英语 OCR。程序未签名。核对校验值后完整解压到独立目录，备份个人跳桥表再运行 `VIT.exe`。
- 请在 [Issues](https://github.com/gcasdfghjkl/VIT/issues) 反馈星系名、视图、缩放和复现步骤，不要附上配置、令牌或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)
