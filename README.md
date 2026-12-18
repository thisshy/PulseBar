# LiteMonitor 780M 个人版

本仓库由 thisshy 独立维护。后续定制以本仓库的 `main` 分支为准。应用不访问原项目的更新服务，菜单中的“检查更新”显示本机版本和维护信息。

## 笔记本监控

当前定制针对 Ryzen 7 8845H 搭配 Radeon 780M 的笔记本。沿用原有的指标键、两行布局、字号和用户配置。

- **GPU** 显示 SMU 的 GFX 温度。读不到时尝试使用 Windows WDDM 的温度读数。
- **GPWR** 前的 **≈** 表示估算瓦数。当前固件未公开独立的核显瓦数。程序取同一次采样的共享供电功率，减去八个 CPU 核的功率之和，将负差值截为零，取最近三次的中位数。短时负载、轻载和共享供电开销都会影响估算精度。历史记录中的 GPU.Power 同样按估算值理解。
- **CPWR** 是整个处理器封装的功耗，已经包含核显，不能和 GPWR 相加。
- 采样依赖现有 PawnIO 和 LibreHardwareMonitorLib 0.9.6。仅对版本为 `0x004C0009` 的 2816 字节 SMU 表使用这套偏移。Windows 接口的功耗百分比不作为瓦数。

维护入口在 [Radeon780M.cs](src/System/HardwareServices/Radeon780M.cs)。更换硬件、BIOS 或硬件库后先核对表版本、字段与 CPU 负载和核显负载的独立响应，再启用对应读数。定制版不会调整 CPU 或 GPU 的频率、电压或功耗限制。

## 构建与更新

Windows x64 需 .NET 8 Desktop Runtime，构建需要 .NET SDK。用 PowerShell 在仓库目录执行以下命令。

```powershell
dotnet publish LiteMonitor.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o ./bin/personal
```

已有安装可先退出应用并备份程序和配置，再从本仓库的 Release 包中替换 `LiteMonitor.exe`。保留原有资源、配置、自启任务与历史文件。管理员模式运行以读取传感器。配置、历史、日志和本机备份均不入库。

## 来源

基于 Diorser / LiteMonitor v1.3.6，原始提交 `6a1b8d337db027f027f98b683a76f6263d626dc3`。原项目声明使用 MIT License。保留[原作者说明](README.original.md)及原始版权信息。
