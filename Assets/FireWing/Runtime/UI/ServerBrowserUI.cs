using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FireWing.Net;

namespace FireWing.UI
{
    /// <summary>
    /// In-game server browser, built in code with UI Toolkit so it needs no prefab and
    /// stays diffable in git. Attach next to a UIDocument with an empty root.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ServerBrowserUI : MonoBehaviour
    {
        [SerializeField] MasterServerClient m_Client;

        ListView m_List;
        Label m_Status;
        TextField m_Search;
        readonly List<ServerListing> m_Filtered = new List<ServerListing>();

        public System.Action<ServerListing> OnConnectRequested;

        void OnEnable()
        {
            if (m_Client == null) m_Client = GetComponent<MasterServerClient>()
                                             ?? gameObject.AddComponent<MasterServerClient>();

            m_Client.OnServersReceived += HandleServers;
            m_Client.OnError += HandleError;

            Build();
            m_Client.Refresh();
        }

        void OnDisable()
        {
            if (m_Client == null) return;
            m_Client.OnServersReceived -= HandleServers;
            m_Client.OnError -= HandleError;
        }

        void Build()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 24;
            root.style.paddingTop = 20;

            var title = new Label("Server Browser");
            title.style.fontSize = 26;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 10;
            root.Add(title);

            var bar = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };

            m_Search = new TextField { style = { flexGrow = 1 } };
            m_Search.RegisterValueChangedCallback(_ => ApplyFilter());
            bar.Add(m_Search);

            var refresh = new Button(() => m_Client.Refresh(m_Search.value)) { text = "Refresh" };
            bar.Add(refresh);

            var direct = new Button(ShowDirectConnect) { text = "Direct Connect" };
            bar.Add(direct);

            root.Add(bar);

            m_List = new ListView
            {
                fixedItemHeight = 54,
                style = { flexGrow = 1 },
                selectionType = SelectionType.Single,
                makeItem = MakeRow,
                bindItem = BindRow,
                itemsSource = m_Filtered
            };
            m_List.itemsChosen += items =>
            {
                foreach (var item in items)
                    if (item is ServerListing listing) OnConnectRequested?.Invoke(listing);
            };
            root.Add(m_List);

            m_Status = new Label("Loading servers…") { style = { opacity = 0.6f, marginTop = 6 } };
            root.Add(m_Status);
        }

        static VisualElement MakeRow()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };

            var left = new VisualElement { style = { flexGrow = 1 } };
            left.Add(new Label { name = "name", style = { unityFontStyleAndWeight = FontStyle.Bold } });
            left.Add(new Label { name = "detail", style = { fontSize = 11, opacity = 0.65f } });
            row.Add(left);

            row.Add(new Label { name = "players", style = { width = 70, unityTextAlign = TextAnchor.MiddleRight } });
            row.Add(new Label { name = "ping", style = { width = 60, unityTextAlign = TextAnchor.MiddleRight } });
            return row;
        }

        void BindRow(VisualElement element, int index)
        {
            var s = m_Filtered[index];
            element.Q<Label>("name").text = (s.passworded ? "🔒 " : "") + s.name;
            element.Q<Label>("detail").text = $"{s.gameMode} · {s.mapName} · {s.region}";
            element.Q<Label>("players").text = $"{s.players}/{s.maxPlayers}";
            element.Q<Label>("ping").text = s.pingMs >= 0 ? $"{s.pingMs} ms" : "—";
        }

        void HandleServers(List<ServerListing> servers)
        {
            ApplyFilter();
            m_Status.text = servers.Count == 0
                ? "No servers online right now."
                : $"{servers.Count} server(s) online.";
        }

        void HandleError(string message) => m_Status.text = message;

        void ApplyFilter()
        {
            string q = m_Search?.value?.Trim();
            m_Filtered.Clear();

            foreach (var s in m_Client.Servers)
            {
                if (string.IsNullOrEmpty(q)
                    || (s.name?.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    || (s.mapName?.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    || (s.gameMode?.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    m_Filtered.Add(s);
            }

            m_List.RefreshItems();
        }

        void ShowDirectConnect()
        {
            // Direct connect bypasses the directory entirely, so a private server that
            // never heartbeats is still reachable by anyone who has the address.
            var field = new TextField("Address") { value = "127.0.0.1:30120" };
            var popup = new VisualElement
            {
                style =
                {
                    position = Position.Absolute, left = 40, right = 40, top = 120,
                    paddingLeft = 16, paddingRight = 16, paddingTop = 16, paddingBottom = 16,
                    backgroundColor = new Color(0.10f, 0.10f, 0.13f, 0.98f)
                }
            };
            popup.Add(field);

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 8 } };
            row.Add(new Button(() => popup.RemoveFromHierarchy()) { text = "Cancel" });
            row.Add(new Button(() =>
            {
                OnConnectRequested?.Invoke(new ServerListing { name = field.value, address = field.value });
                popup.RemoveFromHierarchy();
            })
            { text = "Connect" });
            popup.Add(row);

            GetComponent<UIDocument>().rootVisualElement.Add(popup);
        }
    }
}
