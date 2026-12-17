## Vale Intel Tool 2.6.0-beta.2 · 星图双视图测试版

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新并按设置同步跳桥。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

本版把双视图原地切换扩展到更多星图：单星域、4-H 星门分岛和两张联合图都能在 **规整星门拓扑** 与 **官方 2D** 之间切换。星图排版仅依据 CCP SDE 的星门连接与空间坐标离线生成，不使用他人布局。

| 视图 | 本版变化 |
| --- | --- |
| 星域图 | 星门拓扑使用规整的行列，给岔路留出空位。可切换到官方 2D 对照方位。 |
| 4-H 星门分岛 | 152 个星系的四区视图，可在规整星门拓扑与官方 2D 间原地切换。 |
| 血 / 特 / 维 | 257 个星系的联合图，可在规整星门拓扑与官方 2D 间原地切换。 |
| 斐 / 德 / 黑 | 180 个星系的联合图，可在规整星门拓扑与官方 2D 间原地切换。 |
| 4-H 环形分层（距离环） | 拉开 4-HWWF 的四个出口，突出 WBR5-R 汇合处，保留 6 光年内、6–8 光年和外围一跳三层。 |

[查看四个出口示意图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.2/docs/4h-routes.png) · [静寂谷双视图对比](https://github.com/gcasdfghjkl/VIT/blob/v2.6.0-beta.2/docs/vale-compare.png)

官方 2D 视图按各图、各卡片区域分别适配宽度和高度，星系密集处请放大查看。图上间距不表示实际光年数；三维距离、星门和跳桥寻路算法不变。**分岛图隐藏的星系不代表安全。**

更新检查继续区分测试版和正式版，正式版仍为 2.5.3。旧版客户端仍可能提示此测试版；只使用正式版请以 GitHub 的 **Latest** 标记为准。

### 下载与反馈

- [下载 Windows x64 测试版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.6.0-beta.2/VIT-2.6.0-beta.2-win-x64.zip) · [查看星图预览与 2D 对比](https://github.com/gcasdfghjkl/VIT/tree/v2.6.0-beta.2/docs) · [最新正式版](https://github.com/gcasdfghjkl/VIT/releases/latest)
- ZIP SHA-256：`0F779F7EB2CC30C35D1CD85C4556B238F5C885F2420FA346C5E1ABD807728F4A`
- Windows 10/11 x64，.NET Framework 4.8，Windows 英语 OCR。程序未签名。核对校验值后完整解压到独立目录，备份个人跳桥表再运行 `VIT.exe`。
- 请在 [Issues](https://github.com/gcasdfghjkl/VIT/issues) 反馈星系名、视图、缩放和复现步骤，不要附上配置、令牌或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)
