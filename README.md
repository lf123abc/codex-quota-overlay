# Codex 额度悬浮监视器

一个仅在本机运行的 Windows 白色圆角方形悬浮块，显示 Codex 剩余额度、重置倒计时和数据更新时间。

## 安装

1. 解压发布包。
2. 双击 `install.cmd`。
3. 安装程序会复制单文件应用到 `%LOCALAPPDATA%\CodexQuotaOverlay`，并为当前 Windows 用户启用登录自启动；不需要管理员权限。
4. Codex 正在运行时，圆角方形悬浮块会自动出现；Codex 退出后自动隐藏，托盘监视器继续低占用运行。

如果只想临时运行，可以直接双击 `CodexQuotaOverlay.exe`，不会修改启动项。

## 使用

- 拖动圆角方形悬浮块可改变位置；右键打开设置菜单。
- 托盘或悬浮块菜单支持显示/隐藏、锁定位置、透明度、提醒阈值、立即重新读取、复制状态、暂停启停联动和退出。
- 默认在剩余 20%、10%、5% 时提醒，同一额度重置窗口内不会重复提醒。
- 绿色表示剩余大于 20%，橙色表示 10–20%，红色表示低于 10%；文字同时标注状态，不只依赖颜色。

## 数据与隐私

- 程序只读取 `%USERPROFILE%\.codex\sessions\**\rollout-*.jsonl` 中的 `payload.rate_limits`。
- 不读取 `auth.json`，不访问网络，不拦截请求，也不上传数据。
- 百分比在 Codex 收到新的服务端额度事件后更新；事件写入本地日志后，程序约 0.1 秒开始读取，并在写入稳定后自动补读；倒计时每秒刷新。
- 除实时文件监听外，程序每 1 分钟完整重新读取一次，防止 Windows 文件通知偶尔遗漏。
- 数据超过 10 分钟会标注“上次数据”。重置时间已过但没有新事件时显示“等待 Codex 刷新”，不会自行显示 100%。
- 跨设备或其他共享额度入口产生的消耗，需要等下一次本机 Codex 服务端事件才会反映。

## 卸载

双击 `uninstall.cmd`。卸载会关闭已安装实例、删除程序并移除登录自启动，默认保留 `settings.json`。

如需连设置一起删除，在 PowerShell 中运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1 -RemoveSettings
```

## 从源码验证

项目使用 Windows 自带的 .NET Framework C# 编译器，不依赖 NuGet：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

版本：1.1.1
