using UnityEngine;

// Procedural life for a character in conversation: the head turns toward the
// other person (sharing the turn with the neck), with small gaze shifts; the
// speaker nods into each line and sways a little through the chest. Applied on
// top of whatever the Animator plays, in LateUpdate, on humanoid rigs; on any
// other rig it quietly does nothing.
public class ConversationBody : MonoBehaviour
{
    public Transform lookAt;
    public bool speaking;

    private Animator _anim;
    private Transform _head, _neck, _chest;
    private Quaternion _headBase, _neckBase, _chestBase;
    private Quaternion _headOut, _neckOut, _chestOut;
    private bool _wrote;
    private float _w;
    private bool _ending;
    private float _nodT = -1f;
    private float _seed;

    public static ConversationBody On(Transform who, Transform lookAt, bool speaking)
    {
        if (who == null) return null;
        var b = who.GetComponent<ConversationBody>();
        if (b == null) b = who.gameObject.AddComponent<ConversationBody>();
        b.lookAt = lookAt;
        b.speaking = speaking;
        b._ending = false;
        return b;
    }

    public void Nod() => _nodT = 0f;
    public void Release() => _ending = true;

    private void Start()
    {
        _seed = Random.value * 10f;
        _anim = GetComponentInChildren<Animator>();
        if (_anim != null && _anim.isHuman)
        {
            _head = _anim.GetBoneTransform(HumanBodyBones.Head);
            _neck = _anim.GetBoneTransform(HumanBodyBones.Neck);
            _chest = _anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_chest == null) _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        _w = Mathf.MoveTowards(_w, _ending ? 0f : 1f, dt * 2.2f);
        if (_ending && _w <= 0f) { Destroy(this); return; }
        if (_head == null || lookAt == null) return;

        // The offsets go on top of this frame's animated pose. If nothing
        // re-posed a bone since our last write (animator culled, paused, or
        // that bone simply not animated) start again from the pose we
        // offset, or the turn would pile up frame after frame.
        _headBase = Base(_head, _headOut, _headBase);
        if (_neck != null) _neckBase = Base(_neck, _neckOut, _neckBase);
        if (_chest != null) _chestBase = Base(_chest, _chestOut, _chestBase);

        float t = Time.time;
        Vector3 up = Vector3.up;
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) return;
        fwd.Normalize();
        Vector3 rightAxis = Vector3.Cross(up, fwd);

        Vector3 eye = lookAt.position + up * 1.55f;
        Vector3 to = eye - _head.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        float yaw = flat.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(fwd, flat.normalized, up) : 0f;
        float pitch = Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;   // + = up

        yaw = Mathf.Clamp(yaw + Mathf.Sin(t * 0.7f + _seed) * 3f, -60f, 60f);
        pitch = Mathf.Clamp(pitch + Mathf.Sin(t * 0.53f + _seed) * 2f, -25f, 25f);

        float nod = 0f;
        if (_nodT >= 0f)
        {
            _nodT += dt;
            float k = Mathf.Clamp01(_nodT / 0.5f);
            nod = Mathf.Sin(k * Mathf.PI) * 8f;   // + = down
            if (k >= 1f) _nodT = -1f;
        }

        float w = _w;
        // Neck takes ~40% of the turn, the head the rest — one stiff joint
        // doing all of it reads as an owl.
        Quaternion neckQ = Quaternion.AngleAxis(yaw * 0.4f * w, up) * Quaternion.AngleAxis(-pitch * 0.4f * w, rightAxis);
        Quaternion headQ = Quaternion.AngleAxis(yaw * 0.6f * w, up) * Quaternion.AngleAxis((-pitch * 0.6f + nod) * w, rightAxis);
        if (speaking && _chest != null)
        {
            float sway = Mathf.Sin(t * 1.3f + _seed) * 2.5f * w;
            float lean = Mathf.Sin(t * 0.9f + _seed * 0.5f) * 1.5f * w;
            _chest.rotation = Quaternion.AngleAxis(sway, up) * Quaternion.AngleAxis(lean, rightAxis) * _chest.rotation;
            _chestOut = _chest.localRotation;
        }
        else if (_chest != null) _chestOut = _chest.localRotation;
        // Parent before child: the neck turn carries the head with it.
        if (_neck != null) { _neck.rotation = neckQ * _neck.rotation; _neckOut = _neck.localRotation; }
        _head.rotation = headQ * _head.rotation;
        _headOut = _head.localRotation;
        _wrote = true;
    }

    private Quaternion Base(Transform bone, Quaternion lastOut, Quaternion lastBase)
    {
        if (_wrote && Mathf.Abs(Quaternion.Dot(bone.localRotation, lastOut)) > 0.999999f)
        {
            bone.localRotation = lastBase;   // not re-posed: undo our offset first
            return lastBase;
        }
        return bone.localRotation;           // freshly animated this frame
    }
}
