using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireWing.World
{
    /// <summary>
    /// Asset-library id -> prefab table for everything a map can place. Populated by
    /// FWEditor's Asset Library window after an import.
    /// </summary>
    [CreateAssetMenu(menuName = "FireWing/Map Prefab Catalog", fileName = "MapPrefabCatalog")]
    public class MapPrefabCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string assetId;
            public string category;   // nature, architecture, props, fx
            public GameObject prefab;
            public Texture2D thumbnail;
        }

        public List<Entry> entries = new List<Entry>();

        Dictionary<string, GameObject> m_Lookup;

        public GameObject Resolve(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return null;

            if (m_Lookup == null || m_Lookup.Count != entries.Count)
            {
                m_Lookup = new Dictionary<string, GameObject>(entries.Count);
                foreach (var e in entries)
                    if (!string.IsNullOrEmpty(e.assetId)) m_Lookup[e.assetId] = e.prefab;
            }

            return m_Lookup.TryGetValue(assetId, out var prefab) ? prefab : null;
        }

        public IEnumerable<Entry> ByCategory(string category)
        {
            foreach (var e in entries)
                if (string.IsNullOrEmpty(category) || e.category == category) yield return e;
        }

        public IEnumerable<string> Categories()
        {
            var seen = new HashSet<string>();
            foreach (var e in entries)
                if (!string.IsNullOrEmpty(e.category) && seen.Add(e.category)) yield return e.category;
        }
    }
}
