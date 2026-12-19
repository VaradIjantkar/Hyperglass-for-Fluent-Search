# Hyperglass for Fluent Search

A glass launcher for Windows 11. The search field stays in place as results slide open beneath it. Choose live refraction or Windows blur.

[![Download Hyperglass 1.11 for Windows x64](media/download.svg)](https://github.com/VaradIjantkar/Hyperglass-for-Fluent-Search/releases/download/v1.11.0/Hyperglass-Setup-1.11.exe)

**Windows 11 x64** · Tested against Fluent Search **1.5.0.9** (desktop installer) · [Release notes and checksums](https://github.com/VaradIjantkar/Hyperglass-for-Fluent-Search/releases/tag/v1.11.0)

![A fixed search field expands into three sample results while ribbons of light move behind the refracted glass](media/hyperglass.gif)

*Illustration using the Hyperglass renderer with synthetic artwork and sample results. The launcher interface is simulated.*

## Install

1. Quit Fluent Search from the system tray. If you leave it running, restart it once after installation.
2. Open **Hyperglass-Setup-1.11.exe** and choose **Install with live glass** or **Install with Windows blur**. The installer is unsigned.
3. Open Fluent Search with your usual shortcut. Hyperglass selects itself on first use. No separate theme import is needed.

Setup installs into your Windows account and leaves your existing shortcuts intact. It refuses to overwrite a conflicting installation. The Microsoft Store edition and other versions of Fluent Search have not been verified.

## Choose an effect

| Mode | What happens behind the launcher |
| --- | --- |
| Windows blur | Windows supplies the backdrop. Hyperglass does not sample your screen. |
| Live glass | The renderer reads the area behind the visible launcher up to 30 times a second, then blurs and refracts the pixels locally. |

Live glass can read sensitive content behind the launcher. Frames stay in memory, are released on dismissal and are never saved or transmitted by the plugin. The launcher itself may disappear from screenshots or screen sharing. Choose Windows blur if you prefer to avoid screen sampling. Run Setup again to switch modes.

## Customize or remove

Editing appearance settings can make Fluent Search switch to **Custom**, which stops the renderer. To restore it, go to **Settings → Personalization → Themes** and choose **Hyperglass**. You can select a different theme at any time.

To uninstall the standalone package, select **Classic**, quit Fluent Search and run the installer again. Choose **Uninstall**. If you imported an identical theme before installation, Setup leaves it in place.

## Source and compatibility

This is an independent community project. [Build and distribution notes](BUILD.md) explain the separate plugin catalog package. Install only one distribution. The plugin ZIP defaults to Windows blur.

- [Desktop sampling](src/Sample.cs) and [frame lifecycle](src/Backdrop.cs)
- [Refraction model](src/Lens.cs) and [window transitions](src/Glass.cs)
- [Theme registration](src/Preset.cs), [installer](src/Package.cs) and [startup helper](src/HyperglassStart.cs)

For a bug report, include your Windows build, Fluent Search version, display scale and selected effect. Remove private content from any attachments.
