using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireWing.Character
{
    /// <summary>
    /// Maps asset-library ids (see tools/asset-library/manifest.json) to imported
    /// prefabs. Authored in the editor via FWEditor > Asset Library, which fills this
    /// in automatically after an import.
    /// </summary>
    [CreateAssetMenu(menuName = "FireWing/Character Asset Catalog", fileName = "CharacterAssetCatalog")]
    public class CharacterAssetCatalog : ScriptableObject
    {
        /// <summary>Blendshape every base mesh must expose. At weight 100 it collapses
        /// the triangles hidden under the locked base layer.</summary>
        public const string CoveredGeometryBlendShape = "FW_CoveredMask";

        public const string FallbackBaseLayerId = "firewing.baselayer.classic";

        [Serializable]
        public struct Entry
        {
            public string assetId;
            public GameObject prefab;
        }

        [Header("Unclothed base bodies (never rendered without a base layer)")]
        public List<Entry> baseMeshes = new List<Entry>();

        [Header("Locked base layers — style choices only, never removable")]
        public List<Entry> baseLayers = new List<Entry>();

        [Header("Hair, clothing and accessories")]
        public List<Entry> outfits = new List<Entry>();

        public GameObject ResolveBaseMesh(string id) => Resolve(baseMeshes, id);
        public GameObject ResolveBaseLayer(string id) => Resolve(baseLayers, id);
        public GameObject ResolveOutfit(string id) => Resolve(outfits, id);

        static GameObject Resolve(List<Entry> entries, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var e in entries)
                if (e.assetId == id) return e.prefab;
            return null;
        }

        /// <summary>All ids valid for a given outfit slot, for populating creator UI.</summary>
        public IEnumerable<string> OutfitIds()
        {
            foreach (var e in outfits) yield return e.assetId;
        }
    }
}
