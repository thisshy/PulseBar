# PulseBar

Windows desktop and taskbar monitoring for desktops and laptops.

![Two-row taskbar](docs/taskbar.png)

The CPU and GPU columns show temperature and utilization, respectively, with power in watts directly below each reading. Both rows use the same font size. The remaining columns show memory usage, disk temperature and network speeds.

[Download the x64 release](https://github.com/thisshy/PulseBar/releases/latest), install the .NET 8 Desktop Runtime, extract the full archive and open PulseBar.exe. Hardware monitoring may require administrator access and PawnIO.

A new installation uses native readings by default. Enable the optional integrated GPU fallback only when needed on a supported device. The taskbar shows plain wattage. A leading ≈ in hover details identifies an estimate. Package power can already include integrated GPU consumption. Do not add the two values.

Check any combination of metrics on the Taskbar and Popup tabs. The two-row strip resizes as you select items. An empty list hides that view. Use Order to rearrange either list. Use Ctrl+F to search. Select the GPU, disk, network adapter, fans, pump and motherboard temperature in Sensors. In General, choose the minimal two-row layout, memory units, popup size and taskbar alignment. Save with Ctrl+S or the Save button. The current tab, filter and search stay open. Cancel discards only changes made since the last save.

The popup defaults to uptime and nine readings. Choose any of the 32 items on the Popup tab independently of the taskbar. Large selections use two columns. A dash indicates missing data. The two-row strip retains the colors when reordered. Paired CPU and GPU readings use one label per column. Keep settings and history files when upgrading.

[中文](README.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)
