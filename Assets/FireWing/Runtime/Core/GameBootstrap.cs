using System.IO;
using UnityEngine;
using FireWing.Net;
using FireWing.World;

namespace FireWing.Core
{
    /// <summary>
    /// Single entry point for every FireWing process. The same scene boots the client,
    /// a listen server and a headless dedicated server; the mode is chosen by command
    /// line so one build can do all three.
    ///
    ///   FireWing.exe                          -> client, main menu
    ///   FireWing.exe -server -map arena.fwmap -> dedicated host
    ///   FireWing.exe -connect host:30120      -> straight into a server
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public enum Mode { Client, DedicatedServer }

        [SerializeField] MapLoader m_MapLoader;
        [SerializeField] FWAccount m_Account;
        [SerializeField] ServerHeartbeat m_Heartbeat;
        [SerializeField] string m_DefaultMap = "Maps/sakura_district.fwmap";

        public Mode CurrentMode { get; private set; }

        void Awake()
        {
            Application.targetFrameRate = -1;
            CurrentMode = HasFlag("-server") ? Mode.DedicatedServer : Mode.Client;

            Debug.Log($"[FireWing] Booting in {CurrentMode} mode. " +
                      $"Master server: {FWConfig.Current.masterServerUrl}");

            if (CurrentMode == Mode.DedicatedServer) BootServer();
            else BootClient();
        }

        void BootServer()
        {
            // A headless host has no reason to render or to run at display rate.
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            string mapPath = GetArg("-map") ?? m_DefaultMap;
            LoadMap(mapPath);

            if (m_Heartbeat != null)
            {
                m_Heartbeat.MapIdProvider = () => m_MapLoader?.Loaded?.mapId ?? "unknown";
                m_Heartbeat.MapNameProvider = () => m_MapLoader?.Loaded?.displayName ?? "Unknown";
                m_Heartbeat.enabled = true;
            }
        }

        void BootClient()
        {
            if (m_Account != null) m_Account.TryRestoreSession();
            if (m_Heartbeat != null) m_Heartbeat.enabled = false;

            string connect = GetArg("-connect");
            if (!string.IsNullOrEmpty(connect))
            {
                Debug.Log($"[FireWing] Direct connect requested: {connect}");
                // Networking transport lands here; for now the map loads locally so the
                // sample game is playable offline.
            }

            LoadMap(GetArg("-map") ?? m_DefaultMap);
        }

        void LoadMap(string relativeOrAbsolutePath)
        {
            if (m_MapLoader == null)
            {
                Debug.LogError("[FireWing] GameBootstrap has no MapLoader assigned.");
                return;
            }

            string path = Path.IsPathRooted(relativeOrAbsolutePath)
                ? relativeOrAbsolutePath
                : Path.Combine(Application.streamingAssetsPath, relativeOrAbsolutePath);

            if (!File.Exists(path))
            {
                Debug.LogWarning($"[FireWing] Map '{path}' not found; loading an empty map.");
                m_MapLoader.Load(new MapDefinition());
                return;
            }

            m_MapLoader.LoadFromFile(path);
            Debug.Log($"[FireWing] Loaded map '{m_MapLoader.Loaded.displayName}'.");
        }

        static bool HasFlag(string flag)
        {
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg == flag) return true;
            return false;
        }

        static string GetArg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
