# Hyperglass 1.11 for Fluent Search

Independent Windows x64 release. Built for the desktop edition of Fluent Search 1.5.0.9 on Windows 11. Other versions and the Microsoft Store edition have not been verified.

## Install

Download just Hyperglass-Setup-1.11.exe. Open it and choose Install with live glass or Install with Windows blur. No ZIP extraction, administrator access or preset import is required. This build is unsigned.

If Fluent Search is closed, Setup launches it. If it is running, quit it from the tray and reopen it for the new plugin to load. Hyperglass selects itself on first use only. Changing certain appearance settings can switch Fluent Search to Custom. Reselect Hyperglass under Personalization to enable the renderer again.

Live glass uses local screen sampling behind the visible launcher at up to 30 Hz, including any sensitive contents in that area. Frames stay in memory and are released on dismissal. While sampling, the launcher may be omitted from screenshots or screen sharing. Windows blur does not sample the screen.

Run the same installer again to change the mode. To remove, switch to Classic, quit Fluent Search and choose Uninstall in the installer. Preexisting copies of the same theme file are preserved. Setup refuses to overwrite a different Hyperglass preset or existing plugin.

## Distribution

The standalone installer includes the theme, renderer and a startup helper. It does not change existing Windows shortcuts or start any new background service. The alternative catalog archive contains just the plugin, which carries the preset and registers it through Fluent Search. Do not install both. The catalog build defaults to Windows blur, with local screen sampling off. Live mode can be enabled by setting refresh-hz.txt to 30 under %LOCALAPPDATA%\FluentSearchProjects\Hyperglass\Release-1.11. Set it to 0 to disable it. The catalog build leaves the imported theme in place after plugin removal.

The two distribution files are independent of this source archive. No official store listing is implied. Public distribution via the plugin catalog requires a versioned download URL, a plugins-manifest.json entry and acceptance by maintainers.

## Source

The plugin project uses .NET 11 and references the user's installed Fluent Search assemblies. No Fluent Search libraries are distributed. Compile HyperglassStart.cs as an x64 Windows executable using the .NET Framework compiler. The installer is compiled from Setup.cs and Package.cs as an x64 Windows executable with the four payload files embedded as resources under their exact filenames. The preset JSON is also included as a constant in Preset.cs. When rebuilding, update the SHA-256 values in Package.cs to match the binaries and metadata you have built. The installer verifies all four payloads before installing.
