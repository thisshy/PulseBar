<p align="center">
  <img src="docs/readme/hero-zh.png" width="100%" alt="PulseBar · Windows 任务栏硬件监控。上排为 CPU 温度、GPU 使用率、内存和上传速度，下排为 CPU 功耗、GPU 功耗、磁盘温度和下载速度。">
</p>

<p align="center">
  <a href="https://github.com/thisshy/PulseBar/releases/download/v1.9.5/PulseBar-v1.9.5-windows-x64.zip"><img src="docs/readme/download-zh.png" height="38" alt="下载 PulseBar v1.9.5 · Windows x64 压缩包"></a>
  <a href="https://github.com/thisshy/PulseBar/releases"><img src="docs/readme/releases-zh.png" height="38" alt="版本记录"></a>
  <a href="README.en.md"><img src="docs/readme/language-zh.png" height="38" alt="English"></a>
</p>

**PulseBar** 把常看的硬件读数放进 Windows 任务栏。默认两行显示八项数据，鼠标悬停就能看更多。你可以从 **32 项指标**中任选，给任务栏和浮窗分别排好顺序。

<p align="center">
  <a href="#外观与动效">外观与动效</a>　·　<a href="#读数与设置">读数说明</a>　·　<a href="#从源码构建">从源码构建</a>
</p>

## 快速开始

1. 安装 [.NET 8 桌面运行时](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)，选择 **.NET Desktop Runtime → Windows x64**。已安装可以跳过。
2. 从 [最新版本](https://github.com/thisshy/PulseBar/releases/latest) 下载 `windows-x64.zip` 结尾的压缩包，完整解压到固定、可写的文件夹。
3. 运行 `PulseBar.exe`，允许管理员权限。首次启动会检查 PawnIO 驱动，按提示安装或重启即可。

右键任务栏读数或托盘图标，打开 **设置面板**。按 <kbd>Ctrl</kbd> + <kbd>F</kbd> 搜索指标，按 <kbd>Ctrl</kbd> + <kbd>S</kbd> 保存后可以留在当前页继续调整。

## 常看的放在任务栏，偶尔看的放进浮窗

想知道风扇什么时候加速？把 CPU 温度和功耗留在任务栏，风扇转速和 CPU 频率放进浮窗。鼠标停留约 0.4 秒，就能对照这几项读数。

<p align="center">
  <img src="docs/readme/views-zh.png" width="100%" alt="左侧是可按类别筛选的 32 项监控设置，右侧是悬停浮窗，显示开机时长、频率、温度、功耗和网速等示例读数。">
</p>

- **批量选择**　按类别或关键词筛选后，「全选结果」和「清空结果」只作用于当前结果。按 <kbd>Esc</kbd> 先清搜索词，再清分类。恢复到「全部」后就能操作全部 32 项。
- **任务栏字号**　在「常规」中点 − 或 +，预览 80% 到 150% 的字号，每次调整 5%。极简双行布局里的标签和主数值使用同一字号，交换位置后大小不变。保存后在本机生效，浮窗大小独立设置。点「还原」再保存即可恢复 100%。
- **浮窗分组**　CPU 和 GPU 各自成组，显存占用跟随 GPU。组内可调整顺序，跨组拖动会交换整组位置。双栏浮窗会把每组读数放在同一列。
- **排列预览**　极简双行模式下，拖动卡片即可预览新的排列。每列两项，奇数项时最后一项独占一列。超过八项可点「预览」查看全部，按 <kbd>Esc</kbd> 返回排列。新选的指标在保存并读到数据前可能显示横线。
- **选对设备**　在「传感器」里指定显卡、磁盘、网卡和风扇来源。多块硬盘或多个网络连接时，可以只看关心的那一个。
- **回看变化**　右键打开「监控历史」，查看最近七天的温度、负载、频率、功耗和帧率趋势。上传下载总量在「历史流量统计」里。

<details>
<summary><b>查看任务栏预览和筛选示例</b></summary>

下图使用示例数据。排列页会沿用当前的字号和内存单位，预览跟随最近一次采样刷新。

![任务栏每列两项的排列预览](docs/readme/order-zh.png)

切到 GPU 分类，可以同时看到已选总数和当前结果中的已选数。

![按 GPU 筛选监控项](docs/readme/filter-zh.png)

</details>

<details>
<summary><b>查看全部 32 项指标</b></summary>

| 类别 | 可选指标 |
| --- | --- |
| CPU | 使用率、温度、频率、功耗、电压、风扇、水泵 |
| GPU | 使用率、温度、频率、功耗、风扇、显存占用 |
| 硬件 | 内存占用、实时帧率、主板温度、机箱风扇 |
| 磁盘与网络 | 磁盘温度、读取、写入、上传速度、下载速度、今日上传、今日下载 |
| 电池 | 电量、功耗、电压、电流 |
| 系统 | 主机名、系统时间、开机时长、内网 IP |

指标能否读到取决于设备、驱动和固件。名称会随传感器来源变化。

</details>

## 外观与动效

点击设置右上角的太阳或月亮，预览另一套配色。点「保存」记住选择，点「取消」回到上一次保存的主题。切换「任务栏」和「浮窗」时，各自的搜索词与分类会保留到设置窗口关闭。

<p align="center">
  <img src="docs/readme/light-zh.png" width="100%" alt="浅色主题下的 PulseBar 设置与悬停浮窗">
</p>

- **跟随操作的动效**　任务栏从中间展开，勾选时轻轻回弹，取消时对勾化成微粒。将卡片拖向另一项，可以先看交换目标再松手。喜欢静态界面，可以关闭「常规 → 界面动效」。
- **键盘操作**　<kbd>Ctrl</kbd> + <kbd>Tab</kbd> 切换页面，方向键移动焦点。在排列页按 <kbd>Alt</kbd> + 方向键交换卡片。

<details>
<summary><b>查看监控历史和图表交互</b></summary>

只在浮窗里启用的指标，只要属于历史支持的类别，也会开始记录。没有采样的时段会留出空白，鼠标移入时不会借用相邻时间的读数。温度图的虚线标出参考温度。

移动鼠标查看对应时间的读数，点击图例可隐藏或恢复一条曲线。选择下方表格中的指标可高亮曲线，切换到 1 小时、24 小时或 7 天后可导出 CSV。下图使用示例数据。

![PulseBar 监控历史、峰值和悬停读数](docs/readme/history-zh.png)

</details>

## 读数与设置

<details>
<summary><b>读数显示横线，或者功耗前有 ≈，是什么意思？</b></summary>

**—** 表示当前拿不到有效读数。先检查驱动和「传感器」中选择的设备。

默认使用标准传感器。部分搭载 Ryzen 7 8845H 和 Radeon 780M 的设备缺少核显读数时，可在「传感器」中开启「核显补充读取」。这个开关只影响当前设备。

浮窗中的 **≈** 表示估算值，任务栏只显示数字和单位。CPU 封装功耗通常已经包含核显消耗，不能直接把两项相加。

</details>

<details>
<summary><b>系统风扇 1 和 2 分别对应哪里？</b></summary>

打开「传感器 → 风扇与温度」查看状态。**0 RPM** 表示传感器返回了零值，「暂无读数」表示当前没拿到有效数值，「未启用」表示该项没有参与监测。

在部分联想设备上，常规风扇读数缺失时，PulseBar 会读取固件提供的转速。编号代表固件通道，不能据此判定左右位置或对应的芯片。详见[风扇读取实现](src/System/HardwareServices/FirmwareFans.cs)。

</details>

<details>
<summary><b>怎么升级并保留原来的布局？</b></summary>

先从托盘菜单退出 PulseBar，再把新版本解压到原目录。升级或换机前备份以下文件和自定义主题。

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 显示项目、排列和设备选择 |
| `HardwareHistory.json` | 硬件读数历史 |
| `TrafficHistory.json` | 网络流量记录 |

主文件损坏时，PulseBar 会尝试加载同名的 `.bak` 备份，恢复后第一次保存会保留这份备份。换机后请重新核对网卡、磁盘和风扇来源。

</details>

## 从源码构建

在 Windows x64 上安装 [.NET SDK](https://dotnet.microsoft.com/download/dotnet)（8 或更高版本）和 .NET 8 桌面运行时，在仓库根目录打开 PowerShell。

```powershell
dotnet run --project tests/PulseBar.Checks.csproj -c Release -- ./bin/checks
dotnet publish PulseBar.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o ./bin/publish
```

第一条命令运行检查并生成界面预览。将末尾的 `./bin/checks` 换成 `--interface ./bin/views` 可以检查两种主题和两种语言，换成 `--benchmark` 可以测试交互耗时。第二条命令把可运行的文件发布到 `bin/publish`。分发时请保留整个目录。

[任务栏绘制](src/UI/DialStrip.cs) · [指标定义](src/Core/MetricCatalog.cs) · [传感器读取](src/System/HardwareServices/HardwareValueProvider.cs) · [测试用例](tests/Program.cs)

## 反馈与许可

遇到问题可以[提交 Issue](https://github.com/thisshy/PulseBar/issues/new)。请附上 PulseBar 版本、Windows 版本、相关硬件和复现步骤，截图时遮住主机名和内网 IP。

PulseBar 采用 [MIT 许可证](LICENSE)。第三方代码和组件的版权、来源与许可见[第三方声明](THIRD-PARTY-NOTICES.md)。
