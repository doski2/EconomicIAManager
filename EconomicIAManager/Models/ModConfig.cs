using System;
using System.IO;

namespace EconomicIAManager.Models
{
    public class ModConfig
    {
        public bool Enabled = true;
        public float RefreshInterval = 5f;
        public string JsonFileName = "hospital_state.json";
        public bool EnableDebugLogs = false;
        public int MaxHistoryEntries = 50;
        public float AbandonWarningThreshold = 6.0f;
        public string DashboardUrl = "http://localhost:5000";

        public static ModConfig Load(string path)
        {
            ModConfig config = new ModConfig();
            if (!File.Exists(path)) return config;

            try
            {
                string json = File.ReadAllText(path);
                config.Enabled               = ExtractBool  (json, "Enabled",               true);
                config.RefreshInterval       = ExtractFloat (json, "RefreshInterval",        5f);
                config.JsonFileName          = ExtractString(json, "JsonFileName",           "hospital_state.json");
                config.EnableDebugLogs       = ExtractBool  (json, "EnableDebugLogs",        false);
                config.MaxHistoryEntries     = ExtractInt   (json, "MaxHistoryEntries",      50);
                config.AbandonWarningThreshold = ExtractFloat(json, "AbandonWarningThreshold", 6.0f);
                config.DashboardUrl          = ExtractString(json, "DashboardUrl",           "http://localhost:5000");
            }
            catch (Exception e)
            {
                // Log would require a BepInEx dependency here; silently use defaults
                _ = e;
            }
            return config;
        }

        private static float ExtractFloat(string json, string key, float def)
        {
            try {
                int keyIdx = json.IndexOf("\"" + key + "\"");
                if (keyIdx == -1) return def;
                int start = json.IndexOf(":", keyIdx) + 1;
                int end   = json.FindEnd(start);
                string val = json.Substring(start, end - start).Trim().Replace(",", "");
                return float.Parse(val, System.Globalization.CultureInfo.InvariantCulture);
            } catch { return def; }
        }

        private static int ExtractInt(string json, string key, int def)
        {
            try {
                int keyIdx = json.IndexOf("\"" + key + "\"");
                if (keyIdx == -1) return def;
                int start = json.IndexOf(":", keyIdx) + 1;
                int end   = json.FindEnd(start);
                string val = json.Substring(start, end - start).Trim().Replace(",", "");
                return int.Parse(val);
            } catch { return def; }
        }

        private static bool ExtractBool(string json, string key, bool def)
        {
            try {
                int keyIdx = json.IndexOf("\"" + key + "\"");
                if (keyIdx == -1) return def;
                int start = json.IndexOf(":", keyIdx) + 1;
                int end   = json.FindEnd(start);
                string val = json.Substring(start, end - start).Trim().ToLower().Replace(",", "");
                return val.Contains("true");
            } catch { return def; }
        }

        private static string ExtractString(string json, string key, string def)
        {
            try {
                int keyIdx = json.IndexOf("\"" + key + "\"");
                if (keyIdx == -1) return def;
                int start = json.IndexOf("\"", json.IndexOf(":", keyIdx)) + 1;
                int end   = json.IndexOf("\"", start);
                return json.Substring(start, end - start);
            } catch { return def; }
        }

        // Minimal JSON string escaping for Save output
        private static string EscapeJsonString(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        public void Save(string path)
        {
            try
            {
                string json = "{\r\n" +
                    "  \"Enabled\": "                 + Enabled.ToString().ToLower()                                                    + ",\r\n" +
                    "  \"RefreshInterval\": "         + RefreshInterval.ToString(System.Globalization.CultureInfo.InvariantCulture)      + ",\r\n" +
                    "  \"JsonFileName\": \""          + EscapeJsonString(JsonFileName)                                                   + "\",\r\n" +
                    "  \"EnableDebugLogs\": "         + EnableDebugLogs.ToString().ToLower()                                             + ",\r\n" +
                    "  \"MaxHistoryEntries\": "       + MaxHistoryEntries                                                                + ",\r\n" +
                    "  \"AbandonWarningThreshold\": " + AbandonWarningThreshold.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\r\n" +
                    "  \"DashboardUrl\": \""          + EscapeJsonString(DashboardUrl)                                                   + "\"\r\n" +
                    "}";
                File.WriteAllText(path, json);
            }
            catch { }
        }
    }

    internal static class JsonExtensions
    {
        public static int FindEnd(this string json, int start)
        {
            int comma   = json.IndexOf(',', start);
            int bracket = json.IndexOf('}', start);
            if (comma   == -1) return bracket;
            if (bracket == -1) return comma;
            return Math.Min(comma, bracket);
        }
    }
}
