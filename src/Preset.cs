using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Avalonia.Threading;
using Blast.Logics;
using Blast.Logics.ViewModels;
using Blast.Logics.Settings.MainSettingPages;
using Blast.UI.Core.Themes;

namespace Hyperglass;

// Register the preset in the running app. Only a new installation changes
// selection. Fluent Search owns settings persistence and later theme choices.
internal static class Preset
{
    const string Data = """
{
  "Id": "d292521b-0669-4891-8b73-a4398d67ee27",
  "Name": "Hyperglass",
  "Description": "Dark acrylic over the live desktop, with a refracted edge when the Hyperglass plugin is active.",
  "SupportsDarkTheme": true,
  "SupportsLightTheme": false,
  "AllowColorChange": true,
  "ThumbnailImageBase64": null,
  "Appearance": {
    "AccentColorType": "Manual",
    "UseAccentBackground": false,
    "UseWallpaperBackground": false,
    "WallpaperImageBase64": "",
    "UseAccentWindowBorder": false,
    "ThemeColor": "#ff8ddcff",
    "WindowOpacity": 0.2,
    "WindowEffect": "AcrylicBlur",
    "SelectedTheme": "Dark",
    "SearchBarSize": 52,
    "CornerRadius": 22,
    "UseCustomSearchIcon": false,
    "SearchBarWatermarkMode": "DateAndTime",
    "CustomSearchWatermark": "Search anything"
  }
}
""";
    internal static void Initialize()
    {
        if (!Guard.Live) return;
        Directory.CreateDirectory(Guard.Folder);
        TryLoad(0);
    }

    static void TryLoad(int retry)
    {
        try
        {
            var model = AppearanceViewModelFactory.Instance;
            if (model?.FluentSearchThemes == null || model.FluentSearchThemes.Count == 0)
            {
                if (retry < 50)
                    DispatcherTimer.RunOnce(() => TryLoad(retry+1), TimeSpan.FromMilliseconds(100));
                return;
            }
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Register(model,Path.Combine(roaming,"Blast","Themes"),Guard.Folder);
        }
        catch { Guard.State("Preset registration unavailable"); }
    }

    internal static void Register(AppearanceViewModel model,string directory,string config)
    {
        var descriptor = JsonSerializer.Deserialize(Data, FluentSearchThemeDescriptorJsonContext.Default.FluentSearchThemeDescriptor);
        var list = model.FluentSearchThemes;
        var item = list.FirstOrDefault(t=>string.Equals(t.Id,descriptor.Id,StringComparison.OrdinalIgnoreCase));
        string applied = Path.Combine(config,"preset-applied.txt");
        bool first = !File.Exists(applied);
        if (item==null)
        {
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory,"Hyperglass.json");
            if (File.Exists(file))
            {
                var saved = JsonSerializer.Deserialize(File.ReadAllText(file),FluentSearchThemeDescriptorJsonContext.Default.FluentSearchThemeDescriptor);
                if (saved==null || !string.Equals(saved.Id,descriptor.Id,StringComparison.OrdinalIgnoreCase))return;
                descriptor=saved;
            }
            else
            {
                if(!first)return; // Respect deletion of a previously installed preset.
                using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(false))) writer.Write(Data);
            }
            item = new UserDefinedTheme(descriptor){ FilePath=file };
            list.Add(item);
        }
        if(!first)return;
        if(model.SelectedFluentSearchTheme!=item)model.SelectedFluentSearchTheme=item;
        if(model.SelectedFluentSearchTheme==item) File.WriteAllText(applied,"1");
    }
    internal static bool? Active()
    {
        try{
            var current=AppearanceViewModelFactory.Instance?.SelectedFluentSearchTheme;
            if(current!=null)return string.Equals(current.Id,GlassWindow.ThemeId,StringComparison.OrdinalIgnoreCase);
        }catch{}
        return null;
    }
}