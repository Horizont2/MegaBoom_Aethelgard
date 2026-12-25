using UnityEngine;

// Hangs an item on a bone of this character, found by the bone's name, at start.
//
// A scene can only parent an object to a bone of a model instance through that
// bone's file id, which belongs to one particular model: swap the model and the
// link is gone. The name ("chest", "handslot.r") survives any model on the same
// rig, so items that used to ride on the old NPC models' bones (the hunter's
// carry basket) are attached here instead.
//
// The placement is given relative to this character's root, not to the bone,
// so it does not depend on how the bone's axes happen to point: the item is put
// there in the bind pose, then handed to the bone keeping where it is.
public class AttachToBone : MonoBehaviour
{
    public Transform item;
    public string boneName = "chest";
    [Tooltip("Position relative to this object (the character root), in its local units.")]
    public Vector3 localPosition;
    public Vector3 localEuler;
    public Vector3 localScale = Vector3.one;

    private void Start()
    {
        if (item == null) return;
        Transform bone = Find(transform, boneName);
        item.SetParent(transform, false);
        item.localPosition = localPosition;
        item.localRotation = Quaternion.Euler(localEuler);
        item.localScale = localScale;
        if (bone != null) item.SetParent(bone, true);
    }

    private static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = Find(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}
