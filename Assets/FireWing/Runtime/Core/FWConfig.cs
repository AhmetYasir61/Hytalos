using System;
using System.IO;
using UnityEngine;

namespace FireWing.Core
{
    /// <summary>
    /// Global, JSON-backed configuration for every FireWing surface (client, editor,
    /// dedicated server). Written to the persistent data path so a player can point the
    /// build at a self-hosted master server without a rebuild.
    /// </summary>
    [Serializable]
    public class FWConfig
    {
        /// <summary>Root of the public web/API stack. Overridable for self-hosting.</summary>
        public string masterServerUrl = "https://api.firewing.pro";

        /// <summary>Public website, used for "create account" / "download editor" deep links.</summary>
        public string websiteUrl = "https://firewing.pro";

        /// <summary>CDN base for the free asset library manifest + payloads.</summary>
        public string assetLibraryUrl = "https://cdn.firewing.pro/assets";

        /// <summary>Seconds between heartbeats a dedicated server sends to the master list.</summary>
        public int heartbeatIntervalSeconds = 30;

        /// <summary>Seconds without a heartbeat before the master server drops a listing.</summary>
        public int serverTimeoutSeconds = 90;

        public bool verboseLogging;

        const string FileName = "firewing.config.json";

        static FWConfig s_instance;

        public static FWConfig Current
        {
            get
            {
                if (s_instance == null) s_instance = Load();
                return s_instance;
            }
        }

        public static string ConfigPath =>
            Path.Combine(Application.persistentDataPath, FileName);

        public static FWConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                    return JsonUtility.FromJson<FWConfig>(File.ReadAllText(ConfigPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FireWing] Could not read {ConfigPath}: {e.Message}. Using defaults.");
            }

            var fresh = new FWConfig();
            fresh.Save();
            return fresh;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(ConfigPath, JsonUtility.ToJson(this, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FireWing] Could not write {ConfigPath}: {e.Message}");
            }
        }
    }
}
