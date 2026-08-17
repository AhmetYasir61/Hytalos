using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using FireWing.Core;

namespace FireWing.Net
{
    [Serializable]
    public class ServerListing
    {
        public string id;
        public string name;
        public string address;      // host:port players connect to
        public string mapId;
        public string mapName;
        public string gameMode;
        public int players;
        public int maxPlayers;
        public string region;
        public bool passworded;
        public bool official;
        public string version;
        public int pingMs = -1;     // filled client-side
        public string[] tags;
    }

    [Serializable]
    public class ServerListResponse
    {
        public ServerListing[] servers;
        public int total;
    }

    /// <summary>
    /// Reads the public server directory. The directory is populated entirely by servers
    /// heartbeating in (see <see cref="ServerHeartbeat"/> and web/master-server), so
    /// community-hosted servers appear automatically with no manual listing step —
    /// the FiveM model.
    /// </summary>
    public class MasterServerClient : MonoBehaviour
    {
        public event Action<List<ServerListing>> OnServersReceived;
        public event Action<string> OnError;

        readonly List<ServerListing> m_Servers = new List<ServerListing>();
        public IReadOnlyList<ServerListing> Servers => m_Servers;

        public bool IsRefreshing { get; private set; }

        public void Refresh(string query = null, string region = null)
        {
            if (IsRefreshing) return;
            StartCoroutine(RefreshRoutine(query, region));
        }

        IEnumerator RefreshRoutine(string query, string region)
        {
            IsRefreshing = true;

            string url = $"{FWConfig.Current.masterServerUrl}/api/servers";
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(query)) parts.Add("q=" + UnityWebRequest.EscapeURL(query));
            if (!string.IsNullOrWhiteSpace(region)) parts.Add("region=" + UnityWebRequest.EscapeURL(region));
            if (parts.Count > 0) url += "?" + string.Join("&", parts);

            using var req = UnityWebRequest.Get(url);
            req.timeout = 12;
            yield return req.SendWebRequest();

            IsRefreshing = false;

            if (req.result != UnityWebRequest.Result.Success)
            {
                string msg = $"Server list unavailable: {req.error}";
                Debug.LogWarning("[FireWing] " + msg);
                OnError?.Invoke(msg);
                yield break;
            }

            ServerListResponse response;
            try
            {
                response = JsonUtility.FromJson<ServerListResponse>(req.downloadHandler.text);
            }
            catch (Exception e)
            {
                OnError?.Invoke($"Malformed server list: {e.Message}");
                yield break;
            }

            m_Servers.Clear();
            if (response?.servers != null) m_Servers.AddRange(response.servers);
            OnServersReceived?.Invoke(m_Servers);
        }

        /// <summary>
        /// Resolves a direct-connect string ("play.example.com:30120") against the
        /// directory so the player still gets map/mode metadata for unlisted servers.
        /// </summary>
        public IEnumerator QueryDirect(string address, Action<ServerListing> onResult)
        {
            string url = $"{FWConfig.Current.masterServerUrl}/api/servers/lookup?address="
                         + UnityWebRequest.EscapeURL(address);

            using var req = UnityWebRequest.Get(url);
            req.timeout = 8;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                // Unknown to the directory is not an error — allow the direct connect.
                onResult?.Invoke(new ServerListing { name = address, address = address });
                yield break;
            }

            onResult?.Invoke(JsonUtility.FromJson<ServerListing>(req.downloadHandler.text));
        }
    }
}
