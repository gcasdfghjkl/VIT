## Vale Intel Tool 2.7.1.3 · 正式版

> [!WARNING]
> **账号风险：本工具不是 CCP 官方产品。自动读屏和 OCR 预警可能导致账号受限或封禁。** 使用前请查阅 [EVE EULA](https://www.eveonline.com/eula) 和 [CCP 第三方开发政策](https://developers.eveonline.com/license-agreement)。如有疑虑，请勿使用。
>
> **首次使用本地监控须完成两次账号风险确认。** 每次都要等满 5 秒再手动确认。取消任一步都不会启动本地监控，升级后已有选区同样适用。
>
> 选区截图只在内存中处理，不保存或上传。没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。角色查询与频道关注核验会向 ESI、zKillboard 提交相关角色名或 ID；「分析名单」会将角色名发送至第三方 LocalThreat，生成可分享的报告。确认后程序还会联网获取战报、检查更新、按设置同步跳桥并更新作者跳桥清单。
>
> **「读取 DScan」默认关闭。** 开启后，程序才会访问所选情报频道关联到的 [dscan.info](https://dscan.info/) 或 [dscan.icu](https://dscan.icu/) 公开扫描页面；访问会向对应网站暴露你的 IP 和所读取的扫描 ID。程序只读取对应网站上的公开扫描数据，不上传聊天正文或名单，也不会替你上传扫描。
>
> **请不要分享配置文件。** 配置可能包含路径、角色、星系、框选坐标和订阅地址。本版已停用 ESI 定位；跳桥授权可能保存角色名、角色 ID 和 Client ID，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。

### 本次更新

| 功能 | 2.7.1.3 的变化 |
| --- | --- |
| 彩色频道识别 | 新增黄色角色名与白色正文中的 `went FH-…` 去向线索，辅助关联频道里的角色与移动方向。识别结果仍受字体、配色、滚动和 OCR 影响，不能证明实际移动或当前所在地。 |
| 隐投历史标签 | 修复 zKB 将 CYNO 次数单独返回时的漏判。分别读取 **BLOPS** 和 **CYNO**，不重复累计诱导子类。历史标签不代表本次隐投或正在开诱导。 |
| 跳桥提示 | 支持 `ansi` / `ansiblex` 跳桥线索。报点星系有已知跳桥且提到轻拦时，提示 **跳桥可能被堵**；有桥即可判断，不要求勾选 **使用跳桥** 或开启跳桥导航。该提示只是可能风险，不代表跳桥已确认堵塞或所有桥都受影响，通过前请在游戏内核实。 |

### 升级提示

- 更新前退出旧版并备份自行修改过的 `JumpBridges.txt`，将 ZIP 完整解压到独立目录，保留同目录的 `JumpBridges.txt` 后运行 `VIT.exe`。需要 Windows 10 / 11 x64、.NET Framework 4.8 和 Windows 英语 OCR；程序未签名，请先核对 SHA-256。
- 旧版更新器不识别四段版本号；如无法自动更新，请直接前往 [GitHub Releases](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.7.1.3) 手动下载完整 ZIP。更新后首次启动的本次更新提示可在 **关于 → 本次更新** 重看；全新安装仍先显示原教程。

### 下载与反馈

- [下载 Windows x64 正式版](https://github.com/gcasdfghjkl/VIT/releases/download/v2.7.1.3/VIT-2.7.1.3-win-x64.zip) · [查看发布页与校验文件](https://github.com/gcasdfghjkl/VIT/releases/tag/v2.7.1.3) · [反馈问题](https://github.com/gcasdfghjkl/VIT/issues)
- ZIP SHA-256：`E3177DB63825995396DC6AD4421239D48261E593B95023F6493AEC87E6A2F62F`
- 反馈请注明复现步骤、版本与相关设置；请勿附上配置、令牌、原始日志、真实扫描链接或私人聊天记录。

作者：冬玥喵（EVE 游戏 ID：`black meow cat`） · 灵感鸣谢：[SMT](https://github.com/Slazanger/SMT)

**自愿支持**：**关于** 和更新弹窗提示原文：「请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology」。完全自愿。
