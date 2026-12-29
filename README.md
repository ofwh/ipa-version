# iPa Version

Fiddler Classic 插件，用于查询 iOS 应用历史版本，并在 iTunes 发送下载请求前修改 XML plist 中的版本 ID。

![ScreenShot](./assets/screenshot.png)


## 安装

从 [最新 Release](https://github.com/ofwh/ipa-version-plugin/releases/latest) 下载一份 DLL。

Fiddler Classic 选 `iPa Version 4.plugin.dll`

旧版 Fiddler 2 选 `iPa Version 2.plugin.dll`（需 .NET Framework 3.5）。

关闭 Fiddler，将 DLL 放入“文档”下的 `Fiddler2\Scripts`，移除旧版插件后重启。

## 使用

确保 iTunes 流量经过 Fiddler，且能解密 HTTPS。打开 **iPa Version**，点击“添加”，搜索应用或直接输入数字 App ID，查询后双击目标版本即可保存。然后在iTunes下载或者更新应用，则会自动替换（是否有版本处理，可以查看 Fiddler 中的 Log）
