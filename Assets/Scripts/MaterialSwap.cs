using System.Collections.Generic;
using UnityEngine;

// Puts other materials on everything under this object when it wakes up.
//
// The Throne Room (Location_Castle) is built from ~1900 instances of the
// Stylized Medieval Kingdom pack. Its materials are shared with the Ritual
// Monolith POI and the reliquary, so they are not edited; the castle swaps
// each of them for a pale copy (Assets/Art/ThroneRoom/Pale) at runtime instead.
// One pass over the renderers, once, when the location is spawned.
public class MaterialSwap : MonoBehaviour
{
    [System.Serializable]
    public struct Pair { public Material from; public Material to; }
    public Pair[] pairs;
    // Materials embedded in the models (no .mat asset to point at) are matched by name.
    [System.Serializable]
    public struct NamePair { public string name; public Material to; }
    public NamePair[] byName;

    private void Awake()
    {
        var map = new Dictionary<Material, Material>();
        if (pairs != null)
            foreach (var p in pairs)
                if (p.from != null && p.to != null) map[p.from] = p.to;
        var names = new Dictionary<string, Material>();
        if (byName != null)
            foreach (var n in byName)
                if (!string.IsNullOrEmpty(n.name) && n.to != null) names[n.name] = n.to;
        if (map.Count == 0 && names.Count == 0) return;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (map.TryGetValue(mats[i], out var to) || names.TryGetValue(mats[i].name, out to)) { mats[i] = to; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }
}
