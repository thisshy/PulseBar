<p align="center"><img src="docs/icon.png" width="88" alt="PulseBar"></p>

<h1 align="center">PulseBar</h1>
<p align="center">Windows 桌面与任务栏硬件监控</p>
<p align="center"><a href="https://github.com/thisshy/PulseBar/releases/latest">下载 Windows x64 版</a> · <a href="README.en.md">English</a> · <a href="THIRD-PARTY-NOTICES.md">第三方许可</a></p>

<p align="center"><img src="docs/taskbar.png" width="640" alt="深色仪表环主题，双行显示八项数据"></p>

PulseBar 把处理器温度、显卡负载、功耗、内存、磁盘温度和实时网速放进 Windows 任务栏。工作时可以直接看读数，排查性能问题时可以打开历史曲线，回看负载和温度的变化。

## 看懂仪表环

| 区域 | 上排 | 下排 |
| --- | --- | --- |
| 蓝色处理器 | CPU 温度，圆环按 0–100 °C 显示 | 处理器封装功耗 |
| 紫色显卡 | GPU 使用率，圆环按 0–100% 显示 | 显卡功耗 |
| 绿色存储 | 已用内存 | 磁盘温度 |
| 橙色网络 | 上传速率 | 下载速率 |

<p align="center"><img src="docs/desktop.png" width="640" alt="直接读取显卡功耗的桌面示例"></p>

以上为渲染示例。默认八项在任务栏高度为 80 像素时面板宽 640 像素，其他高度按比例缩放。拖动卡片后保留双行配色。CPU 温度与功耗、GPU 使用率与功耗上下配对时显示圆环，拆开后分别标注读数。单行或竖向任务栏使用通用布局。

## 设置与悬停详情

<p align="center"><img src="docs/settings.png" width="560" alt="深色监控卡片设置界面">　<img src="docs/popup.png" width="196" alt="纯数值悬停浮窗"></p>

- **任务栏**　直接勾选需要的监控项，再次单击即可取消。默认八项，数量随选择变化，每两项一列，最后一项可独占一列。清空时隐藏任务栏面板，可从托盘重新开启。按 Ctrl+F 可搜索。
- **浮窗**　独立勾选内容，支持复制当前任务栏的选择、恢复默认、全选和清空。
- **排列**　将卡片拖到另一张上交换位置。任务栏和浮窗分别排序。
- **传感器**　选择显卡、磁盘、网卡、CPU 风扇、水泵、机箱风扇和主板温度来源。核显补充读取只影响当前设备。
- **常规**　设置刷新间隔和开机启动，切换仪表环、内存单位、悬停详情和任务栏对齐方向。浮窗提供 85%、100%、115% 三档大小。

点击「保存」或按 Ctrl+S 后，按钮短暂显示「已保存」。当前页面、搜索和筛选保持不变，可继续修改。取消或关闭只会丢弃最后一次保存后的改动。移到任务栏面板上停留约 0.4 秒，浮窗默认显示开机时长和九项实时数值。超过 12 行读数时自动分两列。缺少读数时显示横线。电池、风扇、水泵等项目取决于设备实际提供的传感器。

<p align="center"><img src="docs/order.png" width="630" alt="任务栏排列"></p>

## 开始使用

1. 安装 Windows x64 版 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)，将发布包完整解压到固定目录。
2. 运行 `PulseBar.exe`。部分硬件传感器需要管理员权限及 PawnIO 驱动。
3. 右键任务栏面板或托盘图标，选择设置、监控历史、流量统计或退出。设置中可单独开关核显补充读取。

**台式机和笔记本默认使用标准硬件传感器。** 如果温度和功耗都能正常显示，保持默认设置即可。部分集成显卡可在「设置 → 传感器」中开启“核显补充读取”。程序优先使用硬件库返回的有效读数，仅在读数缺失且适配器匹配时使用补充数据。

在固件明确提供风扇转速的设备上，标准读数缺失时还可读取系统风扇 1 和 2。两个编号代表固件通道，不能据此判断风扇对应的芯片。具体实现参考 [Lenovo 风扇读数接口](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/lenovo/wmi-other.c) 和 [Windows 图形引擎频率接口](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/ns-d3dkmthk-_d3dkmt_node_perfdata)。

任务栏功耗只显示数值与 W。悬停详情中功耗旁的 **≈** 表示估算值。集成显卡和 CPU 可能共用供电，封装功耗通常已包含核显，两个瓦数不能直接相加。无可用读数时仪表环显示横线。

## 资源占用与记录

监控历史保留七天，沿用原来的 JSON 文件格式。分钟记录在内存中紧凑存放，保存时分段写入临时文件，完成后保留上一版备份并替换原文件。帧率检测只在第一次使用时初始化，Windows 性能计数器根据硬件和 SMB 流量设置分别加载。

## 升级与配置

本项目由 [thisshy/PulseBar](https://github.com/thisshy/PulseBar) 的 `main` 分支维护。程序不自动检查外部软件更新。升级前退出程序，保留 `settings.json`、`HardwareHistory.json`、`TrafficHistory.json`和自定义主题。每台设备独立保存配置，发布包不会携带个人数据。

## 开发

使用 Windows、.NET SDK 和 PowerShell。在仓库根目录运行以下命令。

```powershell
dotnet run --project tests/PulseBar.Checks.csproj -c Release -- ./bin/checks
dotnet publish PulseBar.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o ./bin/release
```

- [任务栏仪表绘制](src/UI/DialStrip.cs)
- [指标读取和传感器选择](src/System/HardwareServices/HardwareValueProvider.cs)
- [界面与默认配置测试](tests/Program.cs)
- [第三方软件和许可声明](THIRD-PARTY-NOTICES.md)
