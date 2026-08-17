using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using FireWing.Core;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Signs FWEditör in to FireWing.pro and publishes maps to the public workshop.
    ///
    /// Editor code cannot use MonoBehaviour coroutines, so requests are pumped from
    /// EditorApplication.update instead.
    /// </summary>
    public class FWPublishWindow : EditorWindow
    {
        [MenuItem("FWEditor/Publish & Account", priority = 50)]
        public static void Open()
        {
            var w = GetWindow<FWPublishWindow>();
            w.titleContent = new GUIContent("FireWing Account");
            w.minSize = new Vector2(360, 340);
            w.Show();
        }

        [Serializable] class LoginRequest { public string identifier; public string password; }
        [Serializable] class Profile { public string username; public bool editorAccess; }
        [Serializable] class AuthResponse { public string token; public Profile profile; public string error; }

        // Tokens live in memory for the editor session only — never written to the
        // project, so they cannot be committed by accident.
        static string s_Token;
        static Profile s_Profile;

        string m_Identifier = "";
        string m_Password = "";
        string m_Status = "";
        string m_MapPath = "";
        bool m_Busy;

        void OnGUI()
        {
            EditorGUILayout.LabelField("FireWing.pro", EditorStyles.boldLabel);

            if (s_Profile == null) DrawSignIn();
            else DrawSignedIn();

            if (!string.IsNullOrEmpty(m_Status))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(m_Status, MessageType.None);
            }
        }

        void DrawSignIn()
        {
            EditorGUILayout.HelpBox(
                "Sign in with your FireWing.pro account to publish maps. " +
                "No account yet? Create one on the website.", MessageType.Info);

            m_Identifier = EditorGUILayout.TextField("Username or Email", m_Identifier);
            m_Password = EditorGUILayout.PasswordField("Password", m_Password);

            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(m_Busy || string.IsNullOrWhiteSpace(m_Identifier)))
            {
                if (GUILayout.Button(m_Busy ? "Signing in…" : "Sign In", GUILayout.Height(28)))
                    SignIn();
            }

            if (GUILayout.Button("Create Account on FireWing.pro"))
                Application.OpenURL(FWConfig.Current.websiteUrl + "/register");
        }

        void DrawSignedIn()
        {
            EditorGUILayout.LabelField("Signed in as", s_Profile.username);

            if (!s_Profile.editorAccess)
            {
                EditorGUILayout.HelpBox(
                    "This account has not accepted the editor terms yet. Publishing is disabled " +
                    "until you accept them on the website.", MessageType.Warning);
                if (GUILayout.Button("Open Editor Terms"))
                    Application.OpenURL(FWConfig.Current.websiteUrl + "/editor/terms");
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Publish Map", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            m_MapPath = EditorGUILayout.TextField(".fwmap", m_MapPath);
            if (GUILayout.Button("…", GUILayout.Width(28)))
            {
                string picked = EditorUtility.OpenFilePanel("Select map", "", "fwmap");
                if (!string.IsNullOrEmpty(picked)) m_MapPath = picked;
            }
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(m_Busy || !s_Profile.editorAccess || !File.Exists(m_MapPath)))
            {
                if (GUILayout.Button(m_Busy ? "Publishing…" : "Publish", GUILayout.Height(28)))
                    PublishMap();
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("Sign Out"))
            {
                s_Token = null;
                s_Profile = null;
                m_Status = "Signed out.";
            }
        }

        void SignIn()
        {
            string body = JsonUtility.ToJson(new LoginRequest { identifier = m_Identifier, password = m_Password });
            var req = MakeRequest("/api/auth/login", body, authenticated: false);

            m_Busy = true;
            m_Status = "";
            Send(req, () =>
            {
                m_Busy = false;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    m_Status = $"Sign-in failed: {req.error}";
                    req.Dispose();
                    return;
                }

                var response = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
                req.Dispose();

                if (response == null || string.IsNullOrEmpty(response.token))
                {
                    m_Status = response?.error ?? "Sign-in failed.";
                    return;
                }

                s_Token = response.token;
                s_Profile = response.profile;
                m_Password = "";
                m_Status = $"Signed in as {s_Profile.username}.";
                Repaint();
            });
        }

        void PublishMap()
        {
            string json;
            try { json = File.ReadAllText(m_MapPath); }
            catch (Exception e) { m_Status = $"Could not read map: {e.Message}"; return; }

            var req = MakeRequest("/api/workshop/maps", json, authenticated: true);

            m_Busy = true;
            m_Status = "";
            Send(req, () =>
            {
                m_Busy = false;
                m_Status = req.result == UnityWebRequest.Result.Success
                    ? "Map published."
                    : $"Publish failed: {req.responseCode} {req.error}";
                req.Dispose();
                Repaint();
            });
        }

        static UnityWebRequest MakeRequest(string path, string body, bool authenticated)
        {
            var req = new UnityWebRequest(FWConfig.Current.masterServerUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 20
            };
            req.SetRequestHeader("Content-Type", "application/json");
            if (authenticated && !string.IsNullOrEmpty(s_Token))
                req.SetRequestHeader("Authorization", "Bearer " + s_Token);
            return req;
        }

        /// <summary>Editor-safe replacement for yield return req.SendWebRequest().</summary>
        static void Send(UnityWebRequest req, Action onDone)
        {
            var operation = req.SendWebRequest();
            void Pump()
            {
                if (!operation.isDone) return;
                EditorApplication.update -= Pump;
                onDone();
            }
            EditorApplication.update += Pump;
        }
    }
}
