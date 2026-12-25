using UnityEngine;

// Puts every child on this object's layer when it wakes up.
//
// A model instance can only carry a layer for its children as per-child
// overrides, and those point at the old model's objects: the camp NPCs had
// 46 such overrides each (layer 14, NPC) and lose them all when the model is
// swapped. The camera occlusion, the minimap and the NPC collision rules all
// read the layer, so it is set here once instead.
[DefaultExecutionOrder(-100)]
public class MatchLayerInChildren : MonoBehaviour
{
    [Tooltip("Leave children whose layer was set on purpose (e.g. a MinimapOnly icon) alone.")]
    public bool keepNonDefault = true;

    private void Awake()
    {
        int layer = gameObject.layer;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform) continue;
            if (keepNonDefault && t.gameObject.layer != 0) continue;
            t.gameObject.layer = layer;
        }
    }
}
