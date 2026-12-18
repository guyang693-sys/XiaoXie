# 参与贡献

感谢你愿意改进小歇。提交 Issue 或 Pull Request 前，请先阅读以下约定。

## 许可证

- 本项目采用 **GPL-3.0-only**，完整条款见 `LICENSE`。
- 提交贡献即表示你确认自己有权提交相关代码或素材，并同意按 GPL-3.0-only 随项目发布。
- 新增源文件时，请在文件头加入 `SPDX-License-Identifier: GPL-3.0-only`。
- 不要提交版权不明的视频、图片、字体、图标或其他第三方素材。

## 开发环境

- Windows 10 或 Windows 11。
- .NET Framework 4.8。项目直接使用系统自带的 C# 5 编译器，不依赖 .NET SDK 或 NuGet。
- PowerShell 7 或 Windows PowerShell 5.1。
- Python 3 与 Pillow 只在重新生成图标时需要，构建脚本会优先使用仓库中已附带的 `xiaoxie.ico`。

## 本地构建与测试

```powershell
cd source
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

运行内置自测：

```powershell
$process = Start-Process -FilePath .\dist\XiaoXie.exe -ArgumentList '--self-test', '.\self-test.txt' -Wait -PassThru
Get-Content .\self-test.txt
if ($process.ExitCode -ne 0) { throw 'Self-test failed.' }
```

当前基线为 **47 项通过、0 项失败**。新增逻辑时，请同步增加内置自测，不要通过删除检查来让测试变绿。

## 代码约定

- 编译器仅支持 C# 5，避免使用字符串插值、空条件运算符、模式匹配等较新语法。
- 保持单一原生可执行文件与低依赖，不引入 Node、Electron、Python 运行时到发布包。
- 界面文案使用简体中文，主窗口布局保持 1040 x 870 客户区下的完整显示。
- 提醒卡必须保持非激活显示，不能抢占当前输入焦点；增加卡片交互时同时验证 5 秒自动收起与倒计时不中断。
- 网络边界保持克制：在线视频只打开原页面，不在应用内抓取、下载或绕过平台限制。
- 新增提醒或本地文件操作时，要考虑暂停、空闲、跨午夜、异常路径和退出时的状态保存。

## Pull Request

- 一个 PR 尽量只解决一个问题，并说明动机、实现方式和验证结果。
- UI 改动请附截图，并说明 Windows 版本与显示缩放。
- 提交前确认 `git diff --check` 无输出，且没有包含 `source/dist`、个人设置、本地视频、令牌或私人路径。
