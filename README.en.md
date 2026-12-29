<p align="center">
  <img src="docs/readme/hero-en.png" width="100%" alt="PulseBar · Windows taskbar monitor. The top row shows CPU temperature, GPU usage, memory and upload speed. Below are CPU power, GPU power, disk temperature and download speed.">
</p>

<p align="center">
  <a href="https://github.com/thisshy/PulseBar/releases/download/v1.9.4/PulseBar-v1.9.4-windows-x64.zip"><img src="docs/readme/download-en.png" height="38" alt="Download PulseBar v1.9.4 for Windows x64 (ZIP)"></a>
  <a href="https://github.com/thisshy/PulseBar/releases"><img src="docs/readme/releases-en.png" height="38" alt="Releases"></a>
  <a href="README.md"><img src="docs/readme/language-en.png" height="38" alt="简体中文"></a>
</p>

**PulseBar** puts live hardware readings in the Windows taskbar. The default layout fits eight readings into two rows. Hover for more detail, or pick from **32 metrics** and arrange the taskbar and popup independently.

<p align="center">
  <a href="#appearance-and-motion">Appearance and motion</a> · <a href="#readings-and-settings">Readings</a> · <a href="#build-from-source">Build from source</a>
</p>

## Get started

1. Install the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) for **Windows x64** if needed.
2. Download the ZIP ending in `windows-x64.zip` from the [latest release](https://github.com/thisshy/PulseBar/releases/latest). Extract the entire archive to a permanent folder you can write to.
3. Run `PulseBar.exe` and approve the administrator prompt. On startup, PulseBar checks for the PawnIO driver. Follow any installation or restart prompts.

Right-click the readings or the tray icon and open **Settings**. Press <kbd>Ctrl</kbd> + <kbd>F</kbd> to find a metric. Press <kbd>Ctrl</kbd> + <kbd>S</kbd> to save without leaving the current tab.

## Choose what stays in view

Want to know when your fans spin up? Keep CPU temperature and power in the taskbar, then add fan speed and CPU frequency to the popup. Hover for about 0.4 seconds to compare them.

<p align="center">
  <img src="docs/readme/views-en.png" width="100%" alt="Taskbar settings with 32 selectable metrics on the left. A hover popup with sample uptime, clock speed, temperature, power and network readings on the right.">
</p>

- **Taskbar text size** in General lets you preview 80% to 150% in 5% steps. In the minimal layout, labels and readings share the same font size even when you rearrange them. Save applies the new size to this device without changing the popup. Select Reset and save to return to 100%.
- **Popup groups** keep CPU readings together and GPU readings together, including VRAM. Reorder items within a group or drag between groups to swap entire blocks. Each group stays in one column.
- **Order** lets you drag one tile onto another to swap them. Each column holds two readings. An odd item gets its own column. The default layout uses 288 pixels of width on a 40-pixel taskbar.
- **Sensors** lets you select a GPU, disk, network adapter or fan source. If you have several drives or network connections, pick the one you want to follow.
- **Monitor History** shows up to seven days of temperature, load, clock speed, power and frame rate. Open **Traffic History** from the same right-click menu for upload and download totals.

<details>
<summary><b>All 32 metrics</b></summary>

| Category | Metrics |
| --- | --- |
| CPU | Usage, temperature, clock speed, power, voltage, fan speed, pump speed |
| GPU | Usage, temperature, clock speed, power, fan speed, VRAM usage |
| Hardware | Memory usage, frame rate, motherboard temperature, case fan speed |
| Disk & network | Disk temperature, reads, writes, upload speed, download speed, data sent today, data received today |
| Battery | Charge level, power, voltage, current |
| System | Hostname, time, uptime, local IP address |

Availability depends on the hardware, drivers and firmware. Labels can change with the selected sensor.

</details>

## Appearance and motion

Use the sun or moon in the top-right corner of Settings to preview a theme. **Save** keeps it and **Cancel** restores the last saved theme. The taskbar and popup each remember their own search and filter while Settings is open.

<p align="center">
  <img src="docs/readme/light-en.png" width="100%" alt="PulseBar settings and hover details in the light theme">
</p>

- **Motion** follows your actions. The taskbar opens from the center. A checkmark springs into place or dissolves as you select or remove a metric. Dragging a tile previews the swap. For a still interface, turn off **General → Interface motion**.
- **Keyboard controls** let you change pages with <kbd>Ctrl</kbd> + <kbd>Tab</kbd> and move between tiles with the arrow keys. In Order, press <kbd>Alt</kbd> and an arrow key to swap tiles.

<details>
<summary><b>Explore the history chart</b></summary>

Hover for readings at a specific time. Click a legend entry to hide or show a series, or select a table row to highlight it. Choose one hour, 24 hours or seven days, then export to CSV. The screenshot uses sample data.

![Hardware trends, peaks and hover readings](docs/readme/history-en.png)

</details>

## Readings and settings

<details>
<summary><b>What do the dash and ≈ mean?</b></summary>

A dash (**—**) means a reading is unavailable. Check your drivers and the device selected in **Sensors**.

PulseBar uses standard sensors by default. If GPU readings are missing on a compatible Ryzen 7 8845H and Radeon 780M system, try **Sensors → Integrated GPU fallback**. The setting applies to this computer only.

The popup marks estimated power with **≈**. The taskbar shows only the number and unit. CPU package power usually includes the integrated GPU, so adding the two values can double-count that power.

</details>

<details>
<summary><b>What are Fan 1 and Fan 2?</b></summary>

On supported Lenovo systems, PulseBar can read fan speeds from firmware when standard readings are missing. The numbers identify firmware channels. They do not tell you which side or chip a fan cools. See the [fan reader](src/System/HardwareServices/FirmwareFans.cs).

</details>

<details>
<summary><b>How do I keep my layout when upgrading?</b></summary>

Exit PulseBar from the tray menu before extracting a new release into the same folder. Back up any custom themes and these files first.

| File | Contents |
| --- | --- |
| `settings.json` | Metric selection, layout and sensor preferences |
| `HardwareHistory.json` | Hardware history |
| `TrafficHistory.json` | Network traffic history |

When moving to another PC, check the network adapter, disk and fan selections again.

</details>

## Build from source

On Windows x64, install the [.NET SDK](https://dotnet.microsoft.com/download/dotnet) (8 or newer) and the .NET 8 Desktop Runtime. Open PowerShell in the repository root.

```powershell
dotnet run --project tests/PulseBar.Checks.csproj -c Release -- ./bin/checks
dotnet publish PulseBar.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o ./bin/publish
```

The first command runs the checks and renders UI previews. Replace the final `./bin/checks` with `--interface ./bin/views` for both themes and languages, or `--benchmark` to measure interactions. The second command creates a runnable build in `bin/publish`. Distribute the entire folder.

[Taskbar renderer](src/UI/DialStrip.cs) · [Metrics](src/Core/MetricCatalog.cs) · [Sensor readings](src/System/HardwareServices/HardwareValueProvider.cs) · [Tests](tests/Program.cs)

## Feedback and license

[Open an issue](https://github.com/thisshy/PulseBar/issues/new) with your PulseBar version, Windows version, relevant hardware and steps to reproduce the problem. Hide hostnames and local IP addresses in screenshots.

PulseBar is available under the [MIT License](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.md) for component credits, sources and licenses.
