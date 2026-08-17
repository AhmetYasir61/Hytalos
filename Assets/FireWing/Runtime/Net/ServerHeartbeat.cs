using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using FireWing.Core;

namespace FireWing.Net
{
    [Serializable]
    class HeartbeatPayload
    {
        public string name;
        public string port;
        public string mapId;
        public string mapName;
        public string gameMode;
        public int players;
        public int maxPlayers;
        public string region;
        public bool passworded;
        public string version;
        public string[] tags;
    }

    /// <summary>
    /// Runs on the dedicated server (.serv host). Announces the server to the master
    /// directory every <c>heartbeatIntervalSeconds</c>; the directory expires listings
    /// that stop heartbeating, so a crashed or closed server disappears on its own.
    ///
    /// The server never sends its own IP — the master server records the source address
    /// of the request, which stops anyone from listing a server they do not run.
    /// </summary>
    public class ServerHeartbeat : MonoBehaviour
    {
        [SerializeField] string m_ServerName = "FireWing Server";
        [SerializeField] int m_Port = 30120;
        [SerializeField] string m_GameMode = "deathmatch";
        [SerializeField] string m_Region = "eu";
        [SerializeField] int m_MaxPlayers = 32;
        [SerializeField] bool m_Passworded;
        [SerializeField] string[] m_Tags = { "anime", "fps" };

        [Tooltip("Token issued at firewing.pro when the server owner registers a host. " +
                 "Required for a listing to be accepted.")]
        [SerializeField] string m_ServerToken = "";

        public Func<int> PlayerCountProvider;
        public Func<string> MapIdProvider;
        public Func<string> MapNameProvider;

        public bool Listed { get; private set; }
        public string LastError { get; private set; }

        void OnEnable() => StartCoroutine(HeartbeatLoop());

        void OnDisable()
        {
            // Best-effort delist so the server vanishes immediately on a clean shutdown.
            if (Listed) StartCoroutine(Delist());
        }

        IEnumerator HeartbeatLoop()
        {
            if (string.IsNullOrWhiteSpace(m_ServerToken))
            {
                LastError = "No server token configured; this server will not be listed publicly.";
                Debug.LogWarning("[FireWing] " + LastError);
                yield break;
            }

            var wait = new WaitForSeconds(Mathf.Max(10, FWConfig.Current.heartbeatIntervalSeconds));

            while (enabled)
            {
                yield return SendHeartbeat();
                yield return wait;
            }
        }

        IEnumerator SendHeartbeat()
        {
            var payload = new HeartbeatPayload
            {
                name = m_ServerName,
                port = m_Port.ToString(),
                mapId = MapIdProvider?.Invoke() ?? "unknown",
                mapName = MapNameProvider?.Invoke() ?? "Unknown",
                gameMode = m_GameMode,
                players = PlayerCountProvider?.Invoke() ?? 0,
                maxPlayers = m_MaxPlayers,
                region = m_Region,
                passworded = m_Passworded,
                version = Application.version,
                tags = m_Tags
            };

            string url = $"{FWConfig.Current.masterServerUrl}/api/servers/heartbeat";
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));

            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + m_ServerToken);
            req.timeout = 10;

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                if (!Listed) Debug.Log("[FireWing] Server listed on the public directory.");
                Listed = true;
                LastError = null;
            }
            else
            {
                Listed = false;
                LastError = $"{req.responseCode} {req.error}";
                Debug.LogWarning($"[FireWing] Heartbeat failed: {LastError}");
            }
        }

        IEnumerator Delist()
        {
            string url = $"{FWConfig.Current.masterServerUrl}/api/servers/delist";
            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Authorization", "Bearer " + m_ServerToken);
            req.timeout = 5;
            yield return req.SendWebRequest();
            Listed = false;
        }
    }
}
