using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CrosshairDot;

/// <summary>Tiny key=value settings file (no external dependencies, works on .NET Framework).</summary>
internal static class SettingsStore
{
    private static int Int(string v, int fallback) =>
        int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : fallback;

    public static UserSettings? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var s = new UserSettings();
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string key = raw.Substring(0, eq).Trim();
                string val = raw.Substring(eq + 1).Trim();

                switch (key)
                {
                    case "Style": if (Enum.TryParse(val, out ReticleStyle st)) s.Style = st; break;
                    case "Size": s.Size = Int(val, s.Size); break;
                    case "Thickness": s.Thickness = Int(val, s.Thickness); break;
                    case "Gap": s.Gap = Int(val, s.Gap); break;
                    case "Opacity": s.Opacity = Int(val, s.Opacity); break;
                    case "ColorArgb": s.ColorArgb = Int(val, s.ColorArgb); break;
                    case "HasSelection": if (bool.TryParse(val, out bool has)) s.HasSelection = has; break;
                    case "CustomScale": s.CustomScale = Int(val, s.CustomScale); break;
                    case "CustomGrid": s.CustomGrid = val; break;
                    case "ThemeName": s.ThemeName = val; break;
                    case "CloseToTray": if (bool.TryParse(val, out bool tray)) s.CloseToTray = tray; break;
                    case "AnimatedBackground": if (bool.TryParse(val, out bool anim)) s.AnimatedBackground = anim; break;
                    case "DiscordRpcEnabled": if (bool.TryParse(val, out bool rpc)) s.DiscordRpcEnabled = rpc; break;
                    case "DiscordAppId": s.DiscordAppId = val; break;
                    case "Favorites":
                        s.Favorites = val.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(Uri.UnescapeDataString).ToList();
                        break;
                    case "PerPreset":
                        foreach (string entry in val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] f = entry.Split('=');
                            string[] nums = f.Length > 1 ? f[1].Split(',') : new string[0];
                            if (f.Length != 2 || nums.Length != 3) continue;
                            s.PerPreset[Uri.UnescapeDataString(f[0])] = new StyleParams
                            {
                                Size = Int(nums[0], 9),
                                Thickness = Int(nums[1], 2),
                                Gap = Int(nums[2], 5)
                            };
                        }
                        break;
                    case "Profiles":
                        foreach (string entry in val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] f = entry.Split(',');
                            if (f.Length < 9) continue;
                            s.Profiles.Add(new ReticleProfile
                            {
                                Name = Uri.UnescapeDataString(f[0]),
                                Style = Enum.TryParse(f[1], out ReticleStyle profileStyle) ? profileStyle : ReticleStyle.CrossDot,
                                Size = Int(f[2], 9),
                                Thickness = Int(f[3], 2),
                                Gap = Int(f[4], 5),
                                Opacity = Int(f[5], 100),
                                ColorArgb = Int(f[6], -1),
                                CustomScale = Int(f[7], 2),
                                CustomGrid = f[8]
                            });
                        }
                        break;
                    case "CustomColors":
                        s.CustomColors = val.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => Int(x, 0)).ToList();
                        break;
                    default:
                        if (key.StartsWith("PerStyle.", StringComparison.Ordinal) &&
                            Enum.TryParse(key.Substring(9), out ReticleStyle ps))
                        {
                            string[] parts = val.Split(',');
                            if (parts.Length == 3)
                                s.PerStyle[ps] = new StyleParams
                                {
                                    Size = Int(parts[0], 9),
                                    Thickness = Int(parts[1], 2),
                                    Gap = Int(parts[2], 5)
                                };
                        }
                        break;
                }
            }
            return s;
        }
        catch { return null; }
    }

    /// <summary>Reads the main values from the old JSON settings file (no JSON library needed).</summary>
    public static UserSettings? LoadLegacyJson(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string text = File.ReadAllText(path, Encoding.UTF8);
            int Find(string name, int fallback)
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, "\"" + name + "\"\\s*:\\s*(-?\\d+)");
                return m.Success ? Int(m.Groups[1].Value, fallback) : fallback;
            }
            var s = new UserSettings();
            s.Style = (ReticleStyle)Find("Style", (int)ReticleStyle.CrossDot);
            s.Size = Find("Size", s.Size);
            s.Thickness = Find("Thickness", s.Thickness);
            s.Gap = Find("Gap", s.Gap);
            s.Opacity = Find("Opacity", s.Opacity);
            s.ColorArgb = Find("ColorArgb", s.ColorArgb);
            return s;
        }
        catch { return null; }
    }

    public static void Save(string path, UserSettings s)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var lines = new List<string>
            {
                "Style=" + s.Style,
                "Size=" + s.Size,
                "Thickness=" + s.Thickness,
                "Gap=" + s.Gap,
                "Opacity=" + s.Opacity,
                "ColorArgb=" + s.ColorArgb,
                "CustomScale=" + s.CustomScale,
                "CustomGrid=" + s.CustomGrid,
                "ThemeName=" + s.ThemeName,
                "CloseToTray=" + (s.CloseToTray ? "true" : "false"),
                "AnimatedBackground=" + (s.AnimatedBackground ? "true" : "false"),
                "DiscordRpcEnabled=" + (s.DiscordRpcEnabled ? "true" : "false"),
                "DiscordAppId=" + s.DiscordAppId,
                "Favorites=" + string.Join(",", s.Favorites.Select(Uri.EscapeDataString)),
                "PerPreset=" + string.Join(";", s.PerPreset.Select(kv =>
                    Uri.EscapeDataString(kv.Key) + "=" + kv.Value.Size + "," + kv.Value.Thickness + "," + kv.Value.Gap)),
                "Profiles=" + string.Join(";", s.Profiles.Select(p =>
                    Uri.EscapeDataString(p.Name) + "," + p.Style + "," + p.Size + "," + p.Thickness + "," +
                    p.Gap + "," + p.Opacity + "," + p.ColorArgb + "," + p.CustomScale + "," + p.CustomGrid)),
                "CustomColors=" + string.Join(",", s.CustomColors.Select(c => c.ToString(CultureInfo.InvariantCulture)))
            };
            if (s.HasSelection.HasValue) lines.Add("HasSelection=" + (s.HasSelection.Value ? "true" : "false"));
            foreach (var kv in s.PerStyle)
                lines.Add("PerStyle." + kv.Key + "=" + kv.Value.Size + "," + kv.Value.Thickness + "," + kv.Value.Gap);

            string temp = path + ".tmp";
            File.WriteAllLines(temp, lines, new UTF8Encoding(false));
            File.Copy(temp, path, true);
            File.Delete(temp);
        }
        catch { }
    }
}
