# DeskTask 桌面待办

DeskTask 是一个 Windows 桌面待办便笺，使用 WPF 和 SQLite 编写。任务数据保存在本机，可通过 JSON 文件在不同设备间迁移。

## 下载与安装

- [下载 Windows x64 安装程序](https://github.com/ww-hope/To-do-list/releases/download/v1.0.4/DeskTask-Setup.exe)
- 运行安装程序，按提示完成安装。安装时可以勾选“登录 Windows 后自动启动”。
- 手动打开或开机自动启动时都会显示待办窗口，不占用任务栏；图标显示在系统托盘。双击托盘图标可打开窗口，右键托盘图标可导入、导出任务或退出程序。

## 功能

- 输入任务后按 Enter 添加；鼠标滚轮可滚动任务列表。
- 勾选普通任务后，它会从当前列表移走；可在右上角三点菜单的“历史记录”中查看或恢复。
- 每条任务可设置计划日期、可选截止时间、定时提醒和循环周期。时间通过下拉菜单选择，也可以留空。
- 循环周期支持每天、每周、每月和每年。完成循环任务后，会自动排到下一周期。
- 定时提醒通过弹窗显示，默认停留 30 秒。
- 支持将窗口透明度调至 5%、锁定窗口，以及从窗口四边和四角缩放。
- 窗口移动或缩放后会记住位置和尺寸，下次启动时恢复；任务只有设置了截止时间且超过截止时间后才显示“已逾期”。
- 按 Win+D 显示桌面时待办面板保持在桌面；托盘菜单的“显示待办面板”可恢复并激活窗口。
- 任务可导出为 `.desktask.json` 文件，再导入另一台设备。导入会追加任务并跳过完全重复项，包含完成状态、提醒和循环规则。

## 数据位置

任务数据库保存在：

```text
%LOCALAPPDATA%\DeskTask\desktask.db
```

## 从源码构建

构建环境：Windows x64、.NET 10 SDK、Inno Setup 6。

发布自包含应用：

```powershell
dotnet publish DeskTask\DeskTask.csproj -c Release -r win-x64 --self-contained true -o Installer\Payload
```

生成安装程序：

```powershell
ISCC Installer\DeskTask.iss
```

安装脚本会生成 Windows 安装程序，并提供可选的当前用户开机启动项。
