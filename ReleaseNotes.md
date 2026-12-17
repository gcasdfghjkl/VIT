## Vale Intel Tool 2.6.1-beta.3 · 桌面滑条、乐子提醒与音效更新

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新并按设置同步跳桥。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

左侧齿轮 → **声音与预警设置** → **试听进人 / 试听乐子**。桌面滑条默认开启，静音时仍显示；乐子提醒需手动开启。 [查看滑条示例](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.3/docs/edge-preview.png)

本次测试版集中改进预警的可见度与声音：声音与预警设置新增可选的桌面滑条与乐子提醒；隐投核验补充 BLOPS / CYNO 历史标签；整套提示音重新编排；静寂谷 / 特布特 / 对舞之域、血脉 / 特纳 / 维纳尔、斐德 / 德克廉 / 黑渊三张全图的星门拓扑重新排布。六个并列星图、双布局切换与全宇宙内的「周边」按钮保持不变。

| 功能 | 本版变化 |
| --- | --- |
| 桌面滑条（声音与预警设置，**默认开启**） | 新提醒在屏幕右下角自下而上叠放显示，滑条不拦截鼠标点击。常规提醒显示 3 秒后收起；本地进人及短时激增显示 6 秒并延长闪烁；提醒较多时较早的普通滑条先折叠。可在 **声音与预警设置** 中关闭。 |
| 乐子提醒 ≥10B（声音与预警设置，**默认关闭**） | 复用同一条 zKillboard 实时战报流：任意星系单条损失金额达到 **100 亿 ISK（≥10B ISK）** 即触发，不受星域过滤影响。只处理最近 30 分钟的战报，可能延迟或遗漏；风险警报可打断乐子音效。 |
| BLOPS 或 CYNO 历史标签 | 隐投关注的身份核验除 BLOPS 外也识别 CYNO 的 zKillboard 历史活动标签并显示。标签只说明历史记录，不代表此刻正在开诱导，也不作为在场证据。无标签或查询失败时仍显示「疑似隐投」。 |
| 全套音效更新 | 重新编排按距离的普通预警与补充提醒、疑似与确认隐投、霍尔吉森、解除警报、本地进人与大量进人激增的提示音。 |
| 星门拓扑重排 | 静寂谷 / 特布特 / 对舞之域全图，以及血脉 / 特纳 / 维纳尔全图、斐德 / 德克廉 / 黑渊全图的星门拓扑重新排布，按 1440×870 示意图坐标统计，星门直线交叉合计从 159 处减少到 80 处。北部、西部两张全图仍可在星门拓扑与 2D 布局间切换。 |

图上间距不表示实际光年数；星门拓扑、疏排与低安就近摆放仅用于阅读，不改变三维距离、星门和跳桥寻路算法。星图排版仍由 VIT 依据 CCP SDE 星门连接与空间坐标离线生成，不使用他人布局。

[4-H 伞环形](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.3/docs/umbrella.png) · [静寂谷 / 特布特 / 对舞之域全图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.3/docs/islands.png) · [血脉 / 特纳 / 维纳尔全图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.3/docs/north.png) · [斐德 / 德克廉 / 黑渊全图](https://github.com/gcasdfghjkl/VIT/blob/v2.6.1-beta.3/docs/west.png)

更新检查继续区分测试版和正式版，正式版仍为 2.5.3；只使用正式版请以 GitHub 的 **Latest** 标记为准。

### 下载与反馈

- [下载 Windows x64 测试版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.6.1-beta.3/VIT-2.6.1-beta.3-win-x64.zip) · [查看星图预览](https://github.com/gcasdfghjkl/VIT/tree/v2.6.1-beta.3/docs) · [最新正式版](https://github.com/gcasdfghjkl/VIT/releases/latest)
- ZIP SHA-256：`4725245FDCF37F86977879CA7096B33D3EECF42B19B6E6E5E1C45FC9EA02291B`
- Windows 10/11 x64，.NET Framework 4.8，Windows 英语 OCR。程序未签名。核对校验值后完整解压到独立目录，备份个人跳桥表再运行 `VIT.exe`。
- 请在 [Issues](https://github.com/gcasdfghjkl/VIT/issues) 反馈滑条、提醒、音效、隐投标签与星图布局问题，并注明复现步骤；不要附上配置、令牌或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)
