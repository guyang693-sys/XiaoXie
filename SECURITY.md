# 安全政策

## 支持的版本

安全修复优先进入最新 Release。当前公开维护版本为 **v1.1.x**。

## 设计边界

- 小歇默认不发起网络请求，不包含账号、遥测、广告或自动更新器。
- 设置文件位于 `%APPDATA%\XiaoXie\settings.ini`。
- 屏幕设置位于 `%APPDATA%\XiaoXie\screen.ini`。
- 本地视频副本位于 `%APPDATA%\XiaoXie\videos`。
- 开机启动仅写入当前用户的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，不请求管理员权限。
- 屏幕亮度通过 Windows 的 DDC/CI 或 WMI 接口直接作用于本机显示器，不经过网络；夜间覆盖层为点击穿透、无激活的本地窗口。

## 报告问题

如果你发现以下问题，请不要先发公开 Issue：

- 可导致任意文件删除、覆盖或路径越界的本地视频导入逻辑。
- 令牌、私人路径或用户数据泄露。
- 绕过“仅打开原页面、不在应用内下载第三方视频”的边界。
- 发布包、构建脚本或 GitHub Actions 的供应链风险。

请通过仓库的 **GitHub Security Advisory** 私下报告，并尽量提供：

- 受影响版本与 Windows 版本。
- 复现步骤或最小验证样例。
- 可能影响的范围与建议修复方向。

不要在公开 Issue、截图或日志中粘贴访问令牌、密码、私人目录或个人信息。
