using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireWing.World
{
    /// <summary>
    /// A FireWing map (.fwmap) is plain JSON, not a Unity scene. That is deliberate:
    /// maps authored in FWEditor can be shipped to a dedicated server, downloaded by a
    /// client and hot-reloaded without an asset bundle or a rebuild, which is what makes
    /// community servers possible.
    /// </summary>
    [Serializable]
    public class MapDefinition
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string mapId = "untitled";
        public string displayName = "Untitled Map";
        public string author = "";
        public string description = "";

        public EnvironmentSettings environment = new EnvironmentSettings();
        public List<PlacedObject> objects = new List<PlacedObject>();
        public List<SpawnPoint> spawns = new List<SpawnPoint>();
        public TerrainSettings terrain = new TerrainSettings();

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static MapDefinition FromJson(string json)
        {
            var map = JsonUtility.FromJson<MapDefinition>(json);
            if (map == null) throw new ArgumentException("Not a valid .fwmap document.");
            map.Sanitize();
            return map;
        }

        public void Sanitize()
        {
            objects ??= new List<PlacedObject>();
            spawns ??= new List<SpawnPoint>();
            environment ??= new EnvironmentSettings();
            terrain ??= new TerrainSettings();

            if (string.IsNullOrWhiteSpace(mapId)) mapId = "untitled";
            if (spawns.Count == 0)
                spawns.Add(new SpawnPoint { position = new Vector3(0f, 2f, 0f) });
        }
    }

    [Serializable]
    public class EnvironmentSettings
    {
        public Color skyTop = new Color(0.36f, 0.60f, 0.92f);
        public Color skyHorizon = new Color(0.86f, 0.90f, 0.98f);
        public Color ambient = new Color(0.18f, 0.19f, 0.24f);

        /// <summary>Key-light direction in degrees (pitch, yaw).</summary>
        public Vector2 sunAngles = new Vector2(48f, 135f);
        public Color sunColor = new Color(1f, 0.96f, 0.88f);
        public float sunIntensity = 1.15f;

        public float fogDensity = 0.006f;
        public Color fogColor = new Color(0.80f, 0.87f, 0.96f);
    }

    [Serializable]
    public class TerrainSettings
    {
        public bool enabled = true;
        public int resolution = 257;
        public float size = 512f;
        public float maxHeight = 60f;
        /// <summary>Base64 of a 16-bit heightmap, resolution*resolution samples.</summary>
        public string heightmapBase64 = "";
    }

    [Serializable]
    public class PlacedObject
    {
        /// <summary>Asset library id resolved through the map's prefab catalog.</summary>
        public string assetId;
        public string name;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale = Vector3.one;
        public bool isStatic = true;
        /// <summary>Free-form gameplay tag consumed by mode scripts (e.g. "objective_a").</summary>
        public string gameplayTag = "";
    }

    [Serializable]
    public class SpawnPoint
    {
        public Vector3 position;
        public float yaw;
        /// <summary>Team id, or -1 for a free-for-all spawn.</summary>
        public int team = -1;
    }
}
