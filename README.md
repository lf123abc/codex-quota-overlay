# Codex 额度悬浮监视器

一个仅在本机运行的 Windows 轻量白色圆角悬浮卡片，显示当前 ChatGPT 账号的 Codex 一周额度。

## 安装

1. 解压发布包。
2. 双击 `install.cmd`。
3. 安装程序会复制单文件应用到 `%LOCALAPPDATA%\CodexQuotaOverlay`，并为当前 Windows 用户启用登录自启动；不需要管理员权限。
4. ChatGPT 正在运行时，悬浮块会自动出现；ChatGPT 退出后自动隐藏，托盘监视器继续低占用运行。

如果只想临时运行，可以直接双击 `CodexQuotaOverlay.exe`，不会修改启动项。

## 悬浮块

- 默认是 144×136 白色圆角卡片，只显示本周剩余百分比、进度条、重置倒计时和数据状态。
- 鼠标悬停 250 毫秒后展开为 344×344 详情卡片，移出 350 毫秒后收起；点击小卡片可固定展开，按 `Esc` 收起。
- 1.1.3 使用柔和分层表面、额度与详情分区、状态和套餐胶囊、统一圆角按钮，并保持白色主题的高对比度文字。
- 未锁定位置时，可从紧凑卡片的文字、进度条或空白区域拖动；展开后可从标题、套餐或账号区域拖动。拖动不会误触发展开。
- 详情显示完整账号、套餐类型、本周剩余额度、精确重置时间、倒计时、剩余重置次数、数据更新时间和状态。
- 界面中的英文只保留首字母大写，例如 `Codex`、`Plus`、`Pro` 和 `Chatgpt`；邮箱大小写保持原样。
- 托盘或悬浮块菜单支持显示/隐藏、锁定位置、透明度、提醒阈值、立即刷新、复制状态和退出。
- 默认在剩余 20%、10%、5% 时提醒，同一额度重置窗口内不会重复提醒。
- 绿色表示剩余大于 20%，橙色表示 10–20%，红色表示低于 10%；文字同时标注状态，不只依赖颜色。

## 额度与账号

程序通过当前 ChatGPT 安装所提供的 `codex app-server` 稳定接口读取：

- `account/read`：当前账号和套餐；
- `account/rateLimits/read`：当前额度窗口和剩余重置次数；
- `account/updated`、`account/rateLimits/updated`：账号或额度更新通知。

每轮刷新先确认当前账号，再读取该账号额度。检测到 `auth.json` 文件变化或账号更新通知时，会立即清除旧额度并显示“正在读取”，重启连接后读取新账号；请求 ID、刷新代次和连接实例会过滤旧响应。程序每 60 秒主动刷新一次，也保留手动刷新。

读取超过 15 秒仍未完成时，程序显示接口错误、断开异常连接并在 10 秒后重试。同一账号临时失败时，可保留最后有效数据并标为“上次数据”；账号切换后不会回退到无法确认账号归属的历史会话日志。

只显示一周额度。短周期窗口不会替代一周额度；“剩余重置”只显示接口返回的可用次数，字段缺失或无效时显示“—”。

## 隐私

- 不读取或解析 `%USERPROFILE%\.codex\auth.json` 的内容，只监听文件是否变化。
- 不读取、保存或显示访问令牌。
- 完整邮箱只在内存中的展开详情显示；复制状态使用掩码邮箱。
- 不保存账号、邮箱或 app-server 原始响应，不上传统计数据。
- 只从 ChatGPT 对当前用户同步的 Codex 运行时目录选择候选文件，并校验其签名者与 ChatGPT 安装包一致。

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

版本：1.1.4
