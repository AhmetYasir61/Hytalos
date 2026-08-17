using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireWing.Character
{
    public enum BodyArchetype
    {
        Feminine = 0,
        Masculine = 1,
        Androgynous = 2
    }

    /// <summary>
    /// One named blendshape driver exposed in the character creator. The
    /// <see cref="blendShapeName"/> must exist on the base mesh; unknown names are
    /// skipped with a warning rather than throwing, so a partially-authored base mesh
    /// still loads.
    /// </summary>
    [Serializable]
    public class MorphValue
    {
        public string blendShapeName;
        [Range(0f, 100f)] public float weight;

        public MorphValue() { }
        public MorphValue(string name, float weight)
        {
            blendShapeName = name;
            this.weight = weight;
        }
    }

    [Serializable]
    public class OutfitSlot
    {
        /// <summary>Slot id: head, hair, torso, legs, feet, hands, accessory_a, accessory_b.</summary>
        public string slot;
        /// <summary>Asset library id, e.g. "kenney.casual_jacket_01". Empty = nothing equipped.</summary>
        public string assetId;
        public Color tint = Color.white;
    }

    /// <summary>
    /// The complete, serializable description of a player character. This is the save
    /// format (JSON) shared by the client, the editor's Character Studio and the
    /// backend, so a character authored in FWEditor round-trips into the game unchanged.
    /// </summary>
    [Serializable]
    public class CharacterDefinition
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string displayName = "New Character";
        public BodyArchetype archetype = BodyArchetype.Feminine;

        /// <summary>Asset id of the base mesh this character is built on.</summary>
        public string baseMeshId = "firewing.base_female_a";

        [Range(0.85f, 1.15f)] public float height = 1.0f;

        public List<MorphValue> morphs = new List<MorphValue>();
        public List<OutfitSlot> outfit = new List<OutfitSlot>();

        public Color skinTone = new Color(0.98f, 0.87f, 0.80f);
        public Color hairColor = new Color(0.18f, 0.16f, 0.22f);
        public Color eyeColor = new Color(0.30f, 0.55f, 0.85f);

        /// <summary>
        /// Which locked base layer (swimsuit) design the player picked. The layer itself
        /// is always present — only its appearance is a choice. See
        /// <see cref="LockedBaseLayer"/> for why this cannot be turned off.
        /// </summary>
        public string baseLayerStyleId = "firewing.baselayer.classic";

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static CharacterDefinition FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return CreateDefault();

            var def = JsonUtility.FromJson<CharacterDefinition>(json);
            if (def == null) return CreateDefault();
            if (def.version > CurrentVersion)
                Debug.LogWarning($"[FireWing] Character was authored by a newer client (v{def.version}); some fields may be ignored.");
            def.Sanitize();
            return def;
        }

        public static CharacterDefinition CreateDefault()
        {
            var def = new CharacterDefinition();
            def.outfit.Add(new OutfitSlot { slot = "hair", assetId = "firewing.hair_short_a" });
            def.Sanitize();
            return def;
        }

        /// <summary>Clamps every value into a legal range. Always call this on data
        /// that crossed a trust boundary (disk, network, editor field).</summary>
        public void Sanitize()
        {
            if (string.IsNullOrWhiteSpace(displayName)) displayName = "New Character";
            if (displayName.Length > 24) displayName = displayName.Substring(0, 24);
            if (string.IsNullOrWhiteSpace(baseMeshId)) baseMeshId = "firewing.base_female_a";
            if (string.IsNullOrWhiteSpace(baseLayerStyleId)) baseLayerStyleId = "firewing.baselayer.classic";

            height = Mathf.Clamp(height, 0.85f, 1.15f);
            morphs ??= new List<MorphValue>();
            outfit ??= new List<OutfitSlot>();

            foreach (var m in morphs)
                m.weight = Mathf.Clamp(m.weight, 0f, 100f);
        }

        public CharacterDefinition Clone() => FromJson(ToJson());
    }
}
