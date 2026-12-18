# PulseBar

Windows desktop and taskbar monitoring for desktops and laptops.

![Dial strip](docs/taskbar.png)

The cyan ring tracks CPU temperature and the violet ring shows GPU usage. The second row displays processor and GPU power, disk temperature and download speed. The other two top-row readings are memory usage and upload speed.

[Download the x64 release](https://github.com/thisshy/PulseBar/releases/latest), install the .NET 8 Desktop Runtime, extract the full archive and open PulseBar.exe. Hardware monitoring may require administrator access and PawnIO.

A new installation uses native readings by default. Enable the optional integrated GPU fallback only when needed on a supported device. A leading ≈ identifies an estimate. Package power can already include integrated GPU consumption. Do not add the two values.

In Display, drag cards to swap positions or click a card to replace it. Select the GPU, disk and adapter in Sensors. In Style, choose the dial strip, memory units, popup size and taskbar alignment. Save with Ctrl+S.

Hover to see uptime and nine numeric readings. The two-row strip retains the colors when reordered. Paired CPU temperature and power or GPU usage and power keep their dials. Keep settings and history files when upgrading.

[中文](README.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)
