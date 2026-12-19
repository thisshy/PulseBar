# PulseBar

Windows desktop and taskbar monitoring for desktops and laptops.

![Dial strip](docs/taskbar.png)

The cyan ring tracks CPU temperature and the violet ring shows GPU usage. The second row displays processor and GPU power, disk temperature and download speed. The other two top-row readings are memory usage and upload speed.

[Download the x64 release](https://github.com/thisshy/PulseBar/releases/latest), install the .NET 8 Desktop Runtime, extract the full archive and open PulseBar.exe. Hardware monitoring may require administrator access and PawnIO.

A new installation uses native readings by default. Enable the optional integrated GPU fallback only when needed on a supported device. The taskbar shows plain wattage. A leading ≈ in hover details identifies an estimate. Package power can already include integrated GPU consumption. Do not add the two values.

Check any combination of metrics on the Taskbar and Popup tabs. The two-row strip resizes as you select items. An empty list hides that view. Use Order to rearrange either list. Use Ctrl+F to search. Select the GPU, disk, network adapter, fans, pump and motherboard temperature in Sensors. In General, choose the dial strip, memory units, popup size and taskbar alignment. Save with Ctrl+S or the Save button. The current tab, filter and search stay open. Cancel discards only changes made since the last save.

The popup defaults to uptime and nine readings. Choose any of the 32 items on the Popup tab independently of the taskbar. Large selections use two columns. A dash indicates missing data. The two-row strip retains the colors when reordered. Paired CPU temperature and power or GPU usage and power keep their dials. Keep settings and history files when upgrading.

[中文](README.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)
