# 日常清单 · DailyPaperList

一张贴在 Windows 屏幕边缘的小清单。鼠标移过去就能看，移开自动收起。适合记录游戏日常、课程作业和临时购物清单。

**[下载 Windows 版 ZIP](https://github.com/ShaShu12138/DailyPaperList/releases/latest/download/DailyPaperList-Windows.zip)**　·　[单文件 EXE](https://github.com/ShaShu12138/DailyPaperList/releases/latest/download/DailyPaperList.exe)　·　[使用说明](使用说明.md)　·　[版本记录](https://github.com/ShaShu12138/DailyPaperList/releases)

<p align="center"><img src="docs/checklist.png" alt="日常清单的示例待办和每日进度" width="320"></p>

## 第一次使用

1. 在 Windows 10 或 11 上解压 ZIP，双击 **日常清单.exe**。也可以直接下载单文件版。程序使用 .NET Framework 4.8，无需另装 .NET SDK。
2. 鼠标移到屏幕边缘的小标签，输入第一件事，按回车。点「单次」可以选择「每天」、指定日期、提醒时间和重要标记。
3. 点小圆圈打勾，拖动文字排序。把插画拖到屏幕顶部或左右两边可以换停靠位置。点图钉可以常驻。

截图使用演示数据。第一次运行从空清单开始。程序尚未做代码签名。

## 今天可以从早上六点开始

顶部日期在午夜更新。清单默认早上六点刷新，可在「…」里改成任何整点。比如凌晨两点勾掉睡前的日常，再记下睡醒后要买的鸡蛋。早上六点，日常重新开始，买鸡蛋出现在新一天。

![清晨、白天、黄昏与星夜，小苗随完成进度开花](docs/day-cycle.png)

- 收起后显示剩余数量，全部完成时有短暂的彩带庆祝。
- 单次事项没做完会保留，每日顺序跨天生效，单次顺序按日期保存。
- 支持最近两项重要事项倒计时、定时提醒、托盘隐藏和可选的登录启动。清单不会占用 Alt+Tab。

## 数据和升级

程序离线运行，不需要账号。提醒需要程序处于运行状态。点「×」会隐藏到托盘，彻底退出请在「…」中选「退出」。

数据保存在 `%LOCALAPPDATA%\DailyPaperList`。通过菜单中的「打开数据文件夹」可以找到 `checklist.json` 和备份。升级时退出程序后替换原来的 EXE，原有记录会保留。请勿在反馈问题时公开个人清单文件。

## 从源码构建

在安装了 .NET SDK、.NET Framework 4.8 和 PowerShell 7 的 64 位 Windows 电脑上，进入项目根目录执行以下命令。

```powershell
pwsh -NoProfile -File .\build.ps1
$test = Start-Process -FilePath '.\日常清单.exe' -ArgumentList '--test' -Wait -PassThru
if ($test.ExitCode) { throw '自测失败，请查看 failure.txt' }
Get-Content .\checks\results.txt
```

自测用临时示例清单生成测试结果和预览图，不读取个人待办。
