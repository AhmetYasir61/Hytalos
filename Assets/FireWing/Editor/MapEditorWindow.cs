using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FireWing.World;

namespace FireWing.EditorTools
{
    /// <summary>
    /// Map Editor — .fwmap authoring with a Scene-view placement tool.
    ///
    /// The Blender/C4D half of FWEditör: sculpt terrain and scatter objects directly in
    /// the Scene view, then export to the pipeline-independent .fwmap JSON that servers
    /// and clients both load at runtime.
    /// </summary>
    public class MapEditorWindow : EditorWindow
    {
        enum Tool { Select, Place, Sculpt, Spawn }

        [MenuItem("FWEditor/Map Editor", priority = 11)]
        public static void Open()
        {
            var w = GetWindow<MapEditorWindow>();
            w.titleContent = new GUIContent("Map Editor");
            w.minSize = new Vector2(320, 520);
            w.Show();
        }

        MapPrefabCatalog m_Catalog;
        MapDefinition m_Map = new MapDefinition();
        Tool m_Tool = Tool.Select;
        string m_SelectedAssetId = "";
        string m_CategoryFilter = "";
        Vector2 m_Scroll;
        Vector2 m_PaletteScroll;

        float m_BrushRadius = 12f;
        float m_BrushStrength = 0.35f;

        void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            m_Map.Sanitize();
        }

        void OnDisable() => SceneView.duringSceneGui -= OnSceneGUI;

        // ------------------------------------------------------------------ window UI

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);

            EditorGUILayout.LabelField("Map", EditorStyles.boldLabel);
            m_Map.mapId = EditorGUILayout.TextField("Id", m_Map.mapId);
            m_Map.displayName = EditorGUILayout.TextField("Display Name", m_Map.displayName);
            m_Map.author = EditorGUILayout.TextField("Author", m_Map.author);

            EditorGUILayout.Space(6);
            m_Catalog = (MapPrefabCatalog)EditorGUILayout.ObjectField(
                "Prefab Catalog", m_Catalog, typeof(MapPrefabCatalog), false);

            EditorGUILayout.Space(8);
            m_Tool = (Tool)GUILayout.Toolbar((int)m_Tool, new[] { "Select", "Place", "Sculpt", "Spawn" });

            EditorGUILayout.Space(6);
            switch (m_Tool)
            {
                case Tool.Place: DrawPalette(); break;
                case Tool.Sculpt: DrawSculptSettings(); break;
                case Tool.Spawn:
                    EditorGUILayout.HelpBox("Ctrl+Click in the Scene view to drop a spawn point. " +
                                            "The camera's yaw is captured as the spawn facing.", MessageType.Info);
                    break;
                default:
                    EditorGUILayout.HelpBox("Ctrl+Click a placed object in the Scene view to select it.", MessageType.Info);
                    break;
            }

            EditorGUILayout.Space(10);
            DrawEnvironment();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField($"Objects: {m_Map.objects.Count}   Spawns: {m_Map.spawns.Count}");

            EditorGUILayout.Space(6);
            DrawIO();

            EditorGUILayout.EndScrollView();
        }

        void DrawPalette()
        {
            if (m_Catalog == null)
            {
                EditorGUILayout.HelpBox("Assign a Map Prefab Catalog to place objects.", MessageType.Warning);
                return;
            }

            var categories = new List<string> { "" };
            categories.AddRange(m_Catalog.Categories());

            int current = Mathf.Max(0, categories.IndexOf(m_CategoryFilter));
            int picked = EditorGUILayout.Popup("Category", current,
                categories.ConvertAll(c => string.IsNullOrEmpty(c) ? "All" : c).ToArray());
            m_CategoryFilter = categories[picked];

            m_PaletteScroll = EditorGUILayout.BeginScrollView(m_PaletteScroll, GUILayout.Height(180));
            foreach (var entry in m_Catalog.ByCategory(m_CategoryFilter))
            {
                bool selected = entry.assetId == m_SelectedAssetId;
                if (GUILayout.Toggle(selected, entry.assetId, EditorStyles.miniButton) && !selected)
                    m_SelectedAssetId = entry.assetId;
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.HelpBox("Ctrl+Click in the Scene view to place the selected asset on the surface under the cursor.",
                MessageType.Info);
        }

        void DrawSculptSettings()
        {
            m_Map.terrain.enabled = EditorGUILayout.Toggle("Terrain Enabled", m_Map.terrain.enabled);
            m_Map.terrain.size = EditorGUILayout.FloatField("Size (m)", m_Map.terrain.size);
            m_Map.terrain.maxHeight = EditorGUILayout.FloatField("Max Height (m)", m_Map.terrain.maxHeight);
            m_BrushRadius = EditorGUILayout.Slider("Brush Radius", m_BrushRadius, 1f, 80f);
            m_BrushStrength = EditorGUILayout.Slider("Brush Strength", m_BrushStrength, 0.01f, 1f);

            EditorGUILayout.HelpBox("Ctrl+Click raises terrain, Ctrl+Shift+Click lowers it. " +
                                    "Requires a Terrain in the scene — use Capture From Scene to store the result.",
                MessageType.Info);

            if (GUILayout.Button("Capture Terrain From Scene"))
                CaptureTerrain();
        }

        void DrawEnvironment()
        {
            EditorGUILayout.LabelField("Environment", EditorStyles.boldLabel);
            var env = m_Map.environment;
            env.sunAngles = EditorGUILayout.Vector2Field("Sun Angles (pitch, yaw)", env.sunAngles);
            env.sunColor = EditorGUILayout.ColorField("Sun Color", env.sunColor);
            env.sunIntensity = EditorGUILayout.Slider("Sun Intensity", env.sunIntensity, 0f, 4f);
            env.ambient = EditorGUILayout.ColorField("Ambient", env.ambient);
            env.fogColor = EditorGUILayout.ColorField("Fog Color", env.fogColor);
            env.fogDensity = EditorGUILayout.Slider("Fog Density", env.fogDensity, 0f, 0.05f);
        }

        void DrawIO()
        {
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("New"))
            {
                m_Map = new MapDefinition();
                m_Map.Sanitize();
            }

            if (GUILayout.Button("Open…"))
            {
                string path = EditorUtility.OpenFilePanel("Open map", "", "fwmap,json");
                if (!string.IsNullOrEmpty(path))
                {
                    m_Map = MapLoader.ReadFile(path);
                    Debug.Log($"[FWEditor] Loaded map '{m_Map.displayName}' from {path}");
                }
            }

            if (GUILayout.Button("Save…"))
            {
                string path = EditorUtility.SaveFilePanel("Save map", "", $"{m_Map.mapId}.fwmap", "fwmap");
                if (!string.IsNullOrEmpty(path))
                {
                    MapLoader.WriteFile(path, m_Map);
                    Debug.Log($"[FWEditor] Saved map to {path}");
                }
            }

            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Preview In Scene"))
                PreviewInScene();
        }

        void PreviewInScene()
        {
            var loader = FindFirstObjectByType<MapLoader>();
            if (loader == null)
            {
                var go = new GameObject("MapLoader");
                loader = go.AddComponent<MapLoader>();
                Undo.RegisterCreatedObjectUndo(go, "Create MapLoader");
            }
            loader.Load(m_Map);
        }

        void CaptureTerrain()
        {
            var terrain = FindFirstObjectByType<Terrain>();
            if (terrain == null)
            {
                EditorUtility.DisplayDialog("Map Editor", "No Terrain found in the scene.", "OK");
                return;
            }

            var data = terrain.terrainData;
            int res = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, res, res);

            m_Map.terrain.enabled = true;
            m_Map.terrain.resolution = res;
            m_Map.terrain.size = data.size.x;
            m_Map.terrain.maxHeight = data.size.y;
            m_Map.terrain.heightmapBase64 = MapLoader.EncodeHeightmap(heights);

            Debug.Log($"[FWEditor] Captured {res}×{res} heightmap into the map.");
        }

        // ------------------------------------------------------------------ scene view

        void OnSceneGUI(SceneView view)
        {
            var e = Event.current;

            if (m_Tool == Tool.Sculpt && e.control)
                DrawBrushGizmo(view);

            DrawSpawnGizmos();

            if (e.type != EventType.MouseDown || e.button != 0 || !e.control) return;

            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 5000f)) return;

            switch (m_Tool)
            {
                case Tool.Place: PlaceObject(hit); break;
                case Tool.Spawn: PlaceSpawn(hit, view); break;
                case Tool.Sculpt: Sculpt(hit, e.shift); break;
            }

            e.Use();
            Repaint();
        }

        void PlaceObject(RaycastHit hit)
        {
            if (string.IsNullOrEmpty(m_SelectedAssetId))
            {
                Debug.LogWarning("[FWEditor] Pick an asset in the palette first.");
                return;
            }

            var placed = new PlacedObject
            {
                assetId = m_SelectedAssetId,
                name = $"{m_SelectedAssetId}_{m_Map.objects.Count:000}",
                position = hit.point,
                // Align to the surface normal so props sit on slopes correctly, with a
                // random yaw so scattered nature does not look tiled.
                rotation = (Quaternion.FromToRotation(Vector3.up, hit.normal)
                            * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)).eulerAngles,
                scale = Vector3.one
            };
            m_Map.objects.Add(placed);

            if (m_Catalog != null)
            {
                var prefab = m_Catalog.Resolve(m_SelectedAssetId);
                if (prefab != null)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.name = placed.name;
                    go.transform.SetPositionAndRotation(placed.position, Quaternion.Euler(placed.rotation));
                    Undo.RegisterCreatedObjectUndo(go, "Place Map Object");
                }
            }
        }

        void PlaceSpawn(RaycastHit hit, SceneView view)
        {
            m_Map.spawns.Add(new SpawnPoint
            {
                position = hit.point + Vector3.up * 0.1f,
                yaw = view.camera.transform.eulerAngles.y
            });
        }

        void Sculpt(RaycastHit hit, bool lower)
        {
            var terrain = hit.collider.GetComponent<Terrain>();
            if (terrain == null) return;

            var data = terrain.terrainData;
            int res = data.heightmapResolution;

            // Terrain-local coords -> heightmap sample coords.
            Vector3 local = hit.point - terrain.transform.position;
            float nx = local.x / data.size.x;
            float nz = local.z / data.size.z;

            int radius = Mathf.Max(1, Mathf.RoundToInt(m_BrushRadius / data.size.x * res));
            int cx = Mathf.RoundToInt(nx * (res - 1));
            int cz = Mathf.RoundToInt(nz * (res - 1));

            int x0 = Mathf.Clamp(cx - radius, 0, res - 1);
            int z0 = Mathf.Clamp(cz - radius, 0, res - 1);
            int w = Mathf.Clamp(cx + radius, 0, res - 1) - x0 + 1;
            int h = Mathf.Clamp(cz + radius, 0, res - 1) - z0 + 1;
            if (w <= 0 || h <= 0) return;

            float[,] heights = data.GetHeights(x0, z0, w, h);
            float delta = (lower ? -1f : 1f) * m_BrushStrength * 0.01f;

            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x0 + x) - cx;
                    float dz = (z0 + z) - cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz) / radius;
                    if (d > 1f) continue;

                    // Smoothstep falloff keeps the brush from leaving hard rims.
                    float falloff = 1f - (d * d * (3f - 2f * d));
                    heights[z, x] = Mathf.Clamp01(heights[z, x] + delta * falloff);
                }
            }

            Undo.RegisterCompleteObjectUndo(data, "Sculpt Terrain");
            data.SetHeights(x0, z0, heights);
        }

        void DrawBrushGizmo(SceneView view)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 5000f)) return;

            Handles.color = new Color(1f, 0.55f, 0.2f, 0.9f);
            Handles.DrawWireDisc(hit.point, hit.normal, m_BrushRadius);
            view.Repaint();
        }

        void DrawSpawnGizmos()
        {
            Handles.color = new Color(0.3f, 0.9f, 0.5f, 0.9f);
            foreach (var spawn in m_Map.spawns)
            {
                Handles.DrawWireDisc(spawn.position, Vector3.up, 0.5f);
                Handles.ArrowHandleCap(0, spawn.position,
                    Quaternion.Euler(0f, spawn.yaw, 0f), 1.2f, EventType.Repaint);
            }
        }
    }
}
