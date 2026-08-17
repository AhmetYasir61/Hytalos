using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FireWing.World
{
    /// <summary>
    /// Instantiates a <see cref="MapDefinition"/> into the active scene. Used identically
    /// by the client (loading a downloaded map), the dedicated server (headless, for
    /// collision only) and FWEditor's map editor.
    /// </summary>
    public class MapLoader : MonoBehaviour
    {
        [SerializeField] MapPrefabCatalog m_Catalog;
        [SerializeField] FireWing.Rendering.FWSunDriver m_SunDriver;

        GameObject m_Root;
        MapDefinition m_Loaded;

        public MapDefinition Loaded => m_Loaded;
        public IReadOnlyList<SpawnPoint> Spawns => m_Loaded?.spawns ?? (IReadOnlyList<SpawnPoint>)Array.Empty<SpawnPoint>();

        public static MapDefinition ReadFile(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Map not found: {path}", path);
            return MapDefinition.FromJson(File.ReadAllText(path));
        }

        public static void WriteFile(string path, MapDefinition map)
        {
            map.Sanitize();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, map.ToJson());
        }

        public void LoadFromFile(string path) => Load(ReadFile(path));

        public void Load(MapDefinition map)
        {
            Unload();

            m_Loaded = map ?? throw new ArgumentNullException(nameof(map));
            m_Loaded.Sanitize();

            m_Root = new GameObject($"Map:{m_Loaded.mapId}");
            m_Root.transform.SetParent(transform, false);

            ApplyEnvironment(m_Loaded.environment);
            if (m_Loaded.terrain.enabled) BuildTerrain(m_Loaded.terrain);
            SpawnObjects(m_Loaded.objects);
        }

        public void Unload()
        {
            if (m_Root == null) return;
            if (Application.isPlaying) Destroy(m_Root);
            else DestroyImmediate(m_Root);
            m_Root = null;
            m_Loaded = null;
        }

        void ApplyEnvironment(EnvironmentSettings env)
        {
            RenderSettings.ambientLight = env.ambient;
            RenderSettings.fog = env.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = env.fogDensity;
            RenderSettings.fogColor = env.fogColor;

            if (m_SunDriver != null)
            {
                m_SunDriver.transform.rotation = Quaternion.Euler(env.sunAngles.x, env.sunAngles.y, 0f);
            }
        }

        void BuildTerrain(TerrainSettings settings)
        {
            var data = new TerrainData
            {
                heightmapResolution = settings.resolution,
                size = new Vector3(settings.size, settings.maxHeight, settings.size)
            };

            float[,] heights = DecodeHeightmap(settings);
            if (heights != null) data.SetHeights(0, 0, heights);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(m_Root.transform, false);
            go.transform.localPosition = new Vector3(-settings.size * 0.5f, 0f, -settings.size * 0.5f);
        }

        static float[,] DecodeHeightmap(TerrainSettings settings)
        {
            int res = settings.resolution;

            if (string.IsNullOrEmpty(settings.heightmapBase64))
                return new float[res, res]; // flat ground

            byte[] raw;
            try
            {
                raw = Convert.FromBase64String(settings.heightmapBase64);
            }
            catch (FormatException e)
            {
                Debug.LogError($"[FireWing] Heightmap is not valid base64: {e.Message}. Using flat terrain.");
                return new float[res, res];
            }

            int expected = res * res * 2;
            if (raw.Length != expected)
            {
                Debug.LogError($"[FireWing] Heightmap size mismatch: got {raw.Length} bytes, expected {expected} " +
                               $"for resolution {res}. Using flat terrain.");
                return new float[res, res];
            }

            var heights = new float[res, res];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    int i = (y * res + x) * 2;
                    ushort v = (ushort)(raw[i] | (raw[i + 1] << 8));
                    heights[y, x] = v / 65535f;
                }
            }
            return heights;
        }

        /// <summary>Encodes a Unity heightmap array back into the .fwmap wire format.</summary>
        public static string EncodeHeightmap(float[,] heights)
        {
            int res = heights.GetLength(0);
            var raw = new byte[res * res * 2];
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    ushort v = (ushort)(Mathf.Clamp01(heights[y, x]) * 65535f);
                    int i = (y * res + x) * 2;
                    raw[i] = (byte)(v & 0xFF);
                    raw[i + 1] = (byte)(v >> 8);
                }
            }
            return Convert.ToBase64String(raw);
        }

        void SpawnObjects(List<PlacedObject> objects)
        {
            if (m_Catalog == null)
            {
                Debug.LogWarning("[FireWing] MapLoader has no MapPrefabCatalog; placed objects skipped.");
                return;
            }

            foreach (var obj in objects)
            {
                var prefab = m_Catalog.Resolve(obj.assetId);
                if (prefab == null)
                {
                    Debug.LogWarning($"[FireWing] Map references unknown asset '{obj.assetId}'; skipped.");
                    continue;
                }

                var go = Instantiate(prefab, m_Root.transform);
                go.name = string.IsNullOrEmpty(obj.name) ? obj.assetId : obj.name;
                go.transform.localPosition = obj.position;
                go.transform.localRotation = Quaternion.Euler(obj.rotation);
                go.transform.localScale = obj.scale;
                if (!string.IsNullOrEmpty(obj.gameplayTag))
                    go.AddComponent<GameplayTag>().value = obj.gameplayTag;
            }
        }

        public SpawnPoint PickSpawn(int team = -1)
        {
            var list = m_Loaded?.spawns;
            if (list == null || list.Count == 0)
                return new SpawnPoint { position = new Vector3(0f, 2f, 0f) };

            var candidates = new List<SpawnPoint>();
            foreach (var s in list)
                if (team < 0 || s.team == team || s.team < 0) candidates.Add(s);

            if (candidates.Count == 0) candidates = list;
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
    }

    /// <summary>Runtime marker so game modes can find map-authored objects by tag.</summary>
    public class GameplayTag : MonoBehaviour
    {
        public string value;
    }
}
