using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using FireWing.Core;

namespace FireWing.Net
{
    [Serializable]
    public class FWProfile
    {
        public string userId;
        public string username;
        public string email;
        public bool editorAccess;   // granted after accepting the editor terms on the site
        public string avatarUrl;
    }

    [Serializable]
    class AuthResponse
    {
        public string token;
        public string refreshToken;
        public long expiresAt;      // unix seconds
        public FWProfile profile;
        public string error;
    }

    // JsonUtility only serializes [Serializable] classes — anonymous types come out
    // empty — so every request body needs a concrete type.
    [Serializable] class LoginRequest { public string identifier; public string password; }
    [Serializable] class RegisterRequest { public string username; public string email; public string password; }
    [Serializable] class RefreshRequest { public string refreshToken; }

    [Serializable]
    class StoredSession
    {
        public string refreshToken;
        public string username;
    }

    /// <summary>
    /// Account session shared by the game client, the launcher and FWEditor. Sign-in and
    /// sign-up both live here so the same flow backs the in-game menu and the launcher.
    ///
    /// Only the refresh token is persisted, and it is stored under the user profile
    /// directory rather than in PlayerPrefs (which is world-readable on Windows).
    /// The short-lived access token is kept in memory only.
    /// </summary>
    public class FWAccount : MonoBehaviour
    {
        public static FWAccount Instance { get; private set; }

        public FWProfile Profile { get; private set; }
        public bool IsSignedIn => Profile != null && !string.IsNullOrEmpty(m_AccessToken);

        public event Action<FWProfile> OnSignedIn;
        public event Action OnSignedOut;
        public event Action<string> OnAuthError;

        string m_AccessToken;
        long m_ExpiresAt;

        static string SessionPath =>
            Path.Combine(Application.persistentDataPath, "session.json");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void SignIn(string usernameOrEmail, string password) =>
            StartCoroutine(Post("/api/auth/login",
                new LoginRequest { identifier = usernameOrEmail, password = password }));

        public void Register(string username, string email, string password) =>
            StartCoroutine(Post("/api/auth/register",
                new RegisterRequest { username = username, email = email, password = password }));

        /// <summary>Attempts a silent sign-in with the stored refresh token.</summary>
        public void TryRestoreSession()
        {
            var stored = ReadStoredSession();
            if (stored == null || string.IsNullOrEmpty(stored.refreshToken)) return;
            StartCoroutine(Post("/api/auth/refresh",
                new RefreshRequest { refreshToken = stored.refreshToken }, silent: true));
        }

        public void SignOut()
        {
            m_AccessToken = null;
            Profile = null;
            m_ExpiresAt = 0;
            try { if (File.Exists(SessionPath)) File.Delete(SessionPath); }
            catch (Exception e) { Debug.LogWarning($"[FireWing] Could not clear session: {e.Message}"); }
            OnSignedOut?.Invoke();
        }

        /// <summary>Access token for authenticated calls, or null when signed out or expired.</summary>
        public string GetAccessToken()
        {
            if (string.IsNullOrEmpty(m_AccessToken)) return null;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= m_ExpiresAt)
            {
                TryRestoreSession();
                return null;
            }
            return m_AccessToken;
        }

        IEnumerator Post(string path, object payload, bool silent = false)
        {
            string url = FWConfig.Current.masterServerUrl + path;
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));

            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;

            yield return req.SendWebRequest();

            AuthResponse response = null;
            if (!string.IsNullOrEmpty(req.downloadHandler.text))
            {
                try { response = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text); }
                catch { /* fall through to the generic error below */ }
            }

            if (req.result != UnityWebRequest.Result.Success || response == null || string.IsNullOrEmpty(response.token))
            {
                string message = response?.error ?? req.error ?? "Unknown authentication error.";
                if (!silent) OnAuthError?.Invoke(message);
                yield break;
            }

            m_AccessToken = response.token;
            m_ExpiresAt = response.expiresAt;
            Profile = response.profile;

            WriteStoredSession(new StoredSession
            {
                refreshToken = response.refreshToken,
                username = response.profile?.username
            });

            OnSignedIn?.Invoke(Profile);
        }

        static StoredSession ReadStoredSession()
        {
            try
            {
                if (!File.Exists(SessionPath)) return null;
                return JsonUtility.FromJson<StoredSession>(File.ReadAllText(SessionPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FireWing] Could not read stored session: {e.Message}");
                return null;
            }
        }

        static void WriteStoredSession(StoredSession session)
        {
            try
            {
                File.WriteAllText(SessionPath, JsonUtility.ToJson(session));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FireWing] Could not persist session: {e.Message}");
            }
        }
    }
}
