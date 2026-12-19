using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace HyperglassDistribution
{
    internal sealed class Package
    {
        internal const string Dll = "Hyperglass.Fluent.Plugin.dll";
        internal const string Helper = "HyperglassStart.exe";
        internal const string Preset = "Hyperglass.json";
        internal const string Manifest = "pluginsInfo.json";
        internal const string Rate = "refresh-hz.txt";
        internal const string Receipt = "hyperglass-public-1.11.txt";
        internal const string ThemeId = "d292521b-0669-4891-8b73-a4398d67ee27";
        internal readonly string theme, plugin, config, receipt;
        internal readonly Dictionary<string, string> hashes = new Dictionary<string, string>{
            {Preset, "4A10F76EE89698F2EBB0C4E2BCD173FE84C6DBA0B8EB7056918A3FA3A6CD4A67"},
            {Dll, "E3D885BEBC78488B0E783D4B0E9E97E4B9B6579582A10467FB81487AB1ED20CD"},
            {Manifest, "C7C437DFBB719A6A146BED0015469E1F7C09D106A793DD211AAD9B725010088B"},
            {Helper, "FDD210DC913D09B526B9E583677D88F4CAD1A1DA1AA0444A8304054C737BC43C"}
        };

        internal Package(string roaming, string local)
        {
            theme = Path.Combine(roaming, @"Blast\Themes", Preset);
            plugin = Path.Combine(roaming, @"Blast\FluentSearchPlugins\Hyperglass1.11.0.0");
            config = Path.Combine(local, @"FluentSearchProjects\Hyperglass\Release-1.11");
            receipt = Path.Combine(config, Receipt);
        }
        internal bool Installed { get { return File.Exists(receipt); } }
        internal string Target(string name)
        {
            if (name == Preset) return theme;
            return Path.Combine(name == Dll || name == Manifest ? plugin : config, name);
        }
        static string Hash(string file)
        {
            using (var fileStream = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(fileStream)).Replace("-", "");
        }

        internal void Install(bool live)
        {
            if (Installed || Directory.Exists(plugin) || Directory.Exists(config))
                throw new IOException("Another Hyperglass installation exists. No existing installation will be overwritten.");
            string parent = Path.GetDirectoryName(plugin);
            if (Directory.Exists(parent))
                foreach (var folder in Directory.GetDirectories(parent,"Hyperglass*"))
                    if (File.Exists(Path.Combine(folder,Dll))) throw new IOException("An existing Hyperglass plugin was found. Your installation was left intact.");
            string themes = Path.GetDirectoryName(theme);
            bool keep = false;
            if (Directory.Exists(themes))
            {
                foreach (var existing in Directory.GetFiles(themes, "*.json"))
                {
                    if (Hash(existing) == hashes[Preset]) keep = true;
                    else if (String.Equals(existing, theme, StringComparison.OrdinalIgnoreCase) ||
                             File.ReadAllText(existing).IndexOf(ThemeId, StringComparison.OrdinalIgnoreCase) >= 0)
                        throw new IOException("A different Hyperglass preset already exists. Back it up and remove it in Fluent Search before continuing.");
                }
            }
            var payload = new Dictionary<string,byte[]>();
            foreach (var pair in hashes)
            {
                using(var resource = typeof(Package).Assembly.GetManifestResourceStream(pair.Key))
                using(var data = new MemoryStream())
                using(var sha = SHA256.Create())
                {
                    if(resource == null) throw new IOException("Missing installer resource " + pair.Key);
                    resource.CopyTo(data);
                    byte[] bytes = data.ToArray();
                    if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=pair.Value)
                        throw new IOException("Package verification failed. Download a new copy.");
                    payload.Add(pair.Key,bytes);
                }
            }
            var added = new List<string>();
            try
            {
                Directory.CreateDirectory(themes);
                Directory.CreateDirectory(config);
                Directory.CreateDirectory(plugin);
                foreach (string name in hashes.Keys)
                {
                    if (name == Preset && keep) continue;
                    string target = Target(name);
                    using (var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        added.Add(target);
                        output.Write(payload[name],0,payload[name].Length);
                    }
                    if (Hash(target) != hashes[name]) throw new IOException("File verification failed.");
                }
                WriteNew(Target(Rate), live ? "30" : "0", added);
                WriteNew(receipt, keep ? "keep-theme" : "installed-theme", added);
            }
            catch
            {
                foreach (string path in added) try { File.Delete(path); } catch { }
                EmptyDirectory(plugin);
                EmptyDirectory(config);
                throw;
            }
        }
        static void WriteNew(string file, string value, List<string> added)
        {
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
            {
                added.Add(file);
                using (var writer = new StreamWriter(stream)) writer.Write(value);
            }
        }
        static void EmptyDirectory(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, false); }
            catch (IOException) { }
        }
        internal void SetLive(bool live)
        {
            if (!Installed) throw new IOException("Install Hyperglass first.");
            File.WriteAllText(Target(Rate), live ? "30" : "0");
        }
        internal string Remove()
        {
            if (!Installed) throw new IOException("No matching installation was found.");
            string ownership = File.ReadAllText(receipt);
            if (ownership != "installed-theme" && ownership != "keep-theme")
                throw new IOException("Installation record changed. No files were removed.");
            var retained = new List<string>();
            foreach (var pair in hashes)
            {
                if (pair.Key == Preset && ownership == "keep-theme") continue;
                string path = Target(pair.Key);
                if (!File.Exists(path)) continue;
                if (Hash(path) == pair.Value) File.Delete(path);
                else retained.Add(pair.Key);
            }
            foreach (var name in new[]{Rate,"renderer.status","picker.status","first-render.pending","preset-applied.txt",Receipt})
                File.Delete(Target(name));
            EmptyDirectory(plugin);
            EmptyDirectory(config);
            return retained.Count == 0 ? "Hyperglass removed." :
                "Modified files were kept. Review these files before reinstalling.\n" + String.Join(", ", retained);
        }
    }
}