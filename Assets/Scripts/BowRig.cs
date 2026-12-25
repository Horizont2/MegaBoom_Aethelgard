using UnityEngine;

// ==== A BOW THAT IS DRAWN ====
//
// Two faults the KayKit bow had on our characters: the long bow cut through the
// body in every walk, and the string never moved — the drawing hand pulled back
// past a rigid line.
//
//  - Holster: out of the shooting states the bow hangs on the back (backBow);
//    in them it is in the hand (handBow). With alwaysInHand (the enemy archer,
//    whose run already carries the bow) only the hand bow is ever shown.
//  - String: drawn here, not modelled. Two tips on the hand bow, and a middle
//    point that rests between them and follows the drawing hand once the hand
//    has come to it in a shooting state, until it lets go (moves far away,
//    or the state ends).
//
// Everything is found by name when left empty, so the component can go onto a
// prefab without wiring: tips "BowTip_Top"/"BowTip_Bottom" under the hand bow,
// the hand "handslot.r" (KayKit Rig_Medium).
public class BowRig : MonoBehaviour
{
    public Animator animator;
    public GameObject handBow;
    public GameObject backBow;
    public Transform tipTop, tipBottom;
    public Transform drawHand;
    [Tooltip("Animator states (base layer) in which the bow is in the hand and the drawing hand can take the string.")]
    public string[] drawStates = { "Work" };
    [Tooltip("States in which the bow stays in the hand with the string at rest (the release).")]
    public string[] holdStates = { "WorkRelease" };
    public bool alwaysInHand;
    [Tooltip("How close the hand must come to the resting string to take it.")]
    public float grabRadius = 0.18f;
    [Tooltip("The string lets go beyond this pull (a release that flies past).")]
    public float maxPull = 0.75f;
    public float width = 0.012f;
    public Color color = new Color(0.86f, 0.82f, 0.72f);

    private LineRenderer _line;
    private bool _grabbed;
    private int[] _draw, _hold;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (handBow == null) handBow = FindDeep(transform, "HandBow")?.gameObject;
        if (backBow == null) backBow = FindDeep(transform, "BackBow")?.gameObject;
        var root = handBow != null ? handBow.transform : transform;
        if (tipTop == null) tipTop = FindDeep(root, "BowTip_Top");
        if (tipBottom == null) tipBottom = FindDeep(root, "BowTip_Bottom");
        if (drawHand == null) drawHand = FindDeep(transform, "handslot.r") ?? FindDeep(transform, "hand.r");
        _draw = Hashes(drawStates);
        _hold = Hashes(holdStates);

        if (tipTop != null && tipBottom != null)
        {
            var go = new GameObject("[BowString]");
            go.transform.SetParent(transform, false);
            _line = go.AddComponent<LineRenderer>();
            _line.positionCount = 3;
            _line.useWorldSpace = true;
            _line.widthMultiplier = width;
            _line.numCapVertices = 0;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (sh != null) { _line.material = new Material(sh); _line.material.color = color; }
            _line.startColor = _line.endColor = color;
        }
    }

    private static int[] Hashes(string[] names)
    {
        if (names == null) return new int[0];
        var h = new int[names.Length];
        for (int i = 0; i < names.Length; i++) h[i] = Animator.StringToHash("Base Layer." + names[i]);
        return h;
    }

    // Current state only for the string (it lets go as the clip blends out),
    // current or next for the bow (it is in the hand before the draw starts).
    private bool In(int[] set, bool orNext)
    {
        if (animator == null || !animator.isActiveAndEnabled || set.Length == 0) return false;
        int cur = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
        int next = orNext && animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).fullPathHash : 0;
        for (int i = 0; i < set.Length; i++)
            if (cur == set[i] || next == set[i]) return true;
        return false;
    }

    private void LateUpdate()
    {
        bool draw = In(_draw, false);
        bool inHand = alwaysInHand || draw || In(_draw, true) || In(_hold, true);
        if (handBow != null && handBow.activeSelf != inHand) handBow.SetActive(inHand);
        if (backBow != null && backBow.activeSelf == inHand) backBow.SetActive(!inHand);

        if (_line == null) return;
        bool shown = inHand && tipTop.gameObject.activeInHierarchy;
        _line.enabled = shown;
        if (!shown) { _grabbed = false; return; }

        Vector3 a = tipTop.position, b = tipBottom.position, rest = (a + b) * 0.5f;
        Vector3 mid = rest;
        if (draw && drawHand != null)
        {
            float d = Vector3.Distance(drawHand.position, rest);
            if (!_grabbed && d < grabRadius) _grabbed = true;
            if (_grabbed && d > maxPull) _grabbed = false;
            if (_grabbed) mid = drawHand.position;
        }
        else _grabbed = false;
        _line.SetPosition(0, a);
        _line.SetPosition(1, mid);
        _line.SetPosition(2, b);
    }

    private static Transform FindDeep(Transform t, string name)
    {
        if (t == null) return null;
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindDeep(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}
