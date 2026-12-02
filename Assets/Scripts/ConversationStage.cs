using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// Stages a quest conversation instead of leaving two characters standing still
// while text appears under them.
//
// ==== WHAT WAS WRONG ====
//
// Every quest dialogue was text and nothing else. The NPC snapped round to face
// the player, then both stood motionless, the camera stayed wherever the player
// had left it — often looking at the side of someone's head or the ground — and
// the only thing that changed on screen was the subtitle. Players read that as
// the game having frozen around them.
//
// ==== WHAT HAPPENS NOW ====
//
//   * The camera eases into an over-the-shoulder shot on the speaker and drifts
//     in very slightly while they talk, then hands back to the gameplay camera
//     where it was before.
//   * Letterbox bars slide in and the gameplay HUD steps aside, so standing
//     still reads as a scene rather than a hang. The subtitles stay on top.
//   * The player turns to the speaker; both look at each other with their
//     heads, the speaker nods into each new line and moves a little while
//     talking (ConversationBody — procedural, since there are no talk clips).
//   * Nothing traps the player: any movement input, or walking away, ends the
//     staging at once and the dialogue's own rules take over.
//
// Dialogue code calls Begin(speaker) / Line() / End(); everything else here is
// self-contained and survives scene loads (it cleans up after itself).
public class ConversationStage : MonoBehaviour
{
    [Header("Shot")]
    public float shotDistance = 2.4f;
    public float shoulderOffset = 0.8f;
    public float eyeHeight = 1.6f;
    [Tooltip("How much closer the camera creeps over a long conversation.")]
    public float pushIn = 0.08f;
    public float blendSeconds = 0.9f;

    [Header("Letterbox")]
    [Range(0f, 0.2f)] public float barFraction = 0.09f;

    [Header("Leaving")]
    public float breakDistance = 6f;

    private static ConversationStage s_inst;
    public static bool IsActive => s_inst != null && s_inst._active;

    private bool _active;
    private Transform _player, _speaker;
    private CameraFollow _follow;
    private CameraCollision _collision;
    private Transform _cam;
    private Quaternion _startRot;
    private Vector3 _camVel;
    private float _t;
    private bool _hidHud;
    private ConversationBody _playerBody, _speakerBody;

    private static readonly RaycastHit[] s_hits = new RaycastHit[12];

    private RectTransform _barTop, _barBottom;
    private Canvas _barCanvas;
    private float _bar;   // 0..1

    // ---------------- API ----------------

    public static void Begin(Transform speaker)
    {
        if (speaker == null) return;
        if (s_inst == null) s_inst = new GameObject("[ConversationStage]").AddComponent<ConversationStage>();
        s_inst.StartStage(speaker);
    }

    // A new line is starting: the speaker nods into it.
    public static void Line()
    {
        if (s_inst != null && s_inst._active && s_inst._speakerBody != null) s_inst._speakerBody.Nod();
    }

    public static void End()
    {
        if (s_inst != null) s_inst.StopStage();
    }

    // ---------------- lifecycle ----------------

    private void StartStage(Transform speaker)
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        _player = p.transform;
        _speaker = speaker;

        if (!_active)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            _cam = cam.transform;
            _follow = cam.GetComponent<CameraFollow>();
            _collision = cam.GetComponent<CameraCollision>();
            _startRot = _cam.rotation;
            if (_follow != null) _follow.isCinematicMode = true;
            if (_collision != null) _collision.isCinematicMode = true;
            _camVel = Vector3.zero;
            _t = 0f;

            if (GlobalHUD.Instance != null) { GlobalHUD.Instance.SetGameplayPanelsActive(false); _hidHud = true; }
            EnsureBars();
        }

        AttachBodies();
        _active = true;
    }

    private void StopStage()
    {
        if (!_active) return;
        _active = false;

        if (_playerBody != null) _playerBody.Release();
        if (_speakerBody != null) _speakerBody.Release();
        _playerBody = _speakerBody = null;

        // Hand the camera back to where the player had it, blending from the
        // shot rather than cutting.
        if (_follow != null)
        {
            Vector3 e = _startRot.eulerAngles;
            float pitch = e.x > 180f ? e.x - 360f : e.x;
            _follow.SyncRotation(e.y, pitch);
            _follow.BeginHandoffBlend(0.8f);
            _follow.isCinematicMode = false;
        }
        if (_collision != null) _collision.isCinematicMode = false;

        if (_hidHud && GlobalHUD.Instance != null) GlobalHUD.Instance.SetGameplayPanelsActive(true);
        _hidHud = false;
    }

    private void OnDestroy()
    {
        if (_active) StopStage();
        if (s_inst == this) s_inst = null;
    }

    private void AttachBodies()
    {
        _playerBody = ConversationBody.On(_player, _speaker, speaking: false);
        _speakerBody = ConversationBody.On(_speaker, _player, speaking: true);
    }

    // ---------------- per frame ----------------

    private void LateUpdate()
    {
        AnimateBars();
        if (!_active) return;
        if (_player == null || _speaker == null || _cam == null) { StopStage(); return; }
        // Paused: the dialogue's own timers stop, so the shot holds too.
        if (Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        _t += dt;

        // Any intent to move — or drifting apart — ends the staging. The
        // dialogue itself carries on under its own rules. A short grace at the
        // start lets go of a movement key still held from walking up.
        bool moving = Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f;
        Vector3 apart = _speaker.position - _player.position; apart.y = 0f;
        if ((moving && _t > 0.35f) || apart.sqrMagnitude > breakDistance * breakDistance) { StopStage(); return; }

        // The player turns to whoever is talking.
        if (apart.sqrMagnitude > 0.04f)
            _player.rotation = Quaternion.RotateTowards(_player.rotation, Quaternion.LookRotation(apart.normalized, Vector3.up), 200f * dt);

        // Over-the-shoulder two-shot on the speaker.
        Vector3 pHead = _player.position + Vector3.up * eyeHeight;
        Vector3 sHead = _speaker.position + Vector3.up * eyeHeight;
        Vector3 dir = apart.sqrMagnitude > 0.04f ? apart.normalized : _player.forward;
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

        float creep = 1f - pushIn * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / 8f));
        Vector3 drift = right * Mathf.Sin(_t * 0.35f) * 0.05f + Vector3.up * Mathf.Sin(_t * 0.27f) * 0.03f;
        Vector3 want = pHead - dir * (shotDistance * creep) + right * shoulderOffset + Vector3.up * 0.15f + drift;

        // Keep the lens out of walls.
        Vector3 toShot = want - pHead;
        float reach = toShot.magnitude;
        int n = Physics.SphereCastNonAlloc(pHead, 0.22f, toShot / Mathf.Max(0.0001f, reach), s_hits, reach, NPCGait.GROUND_MASK, QueryTriggerInteraction.Ignore);
        float nearest = reach;
        for (int i = 0; i < n; i++)
        {
            var h = s_hits[i];
            if (h.collider == null || h.distance <= 0f) continue;
            Transform ht = h.collider.transform;
            if (ht.IsChildOf(_player) || ht.IsChildOf(_speaker)) continue;
            if (h.distance < nearest) nearest = h.distance;
        }
        if (nearest < reach) want = pHead + toShot / reach * Mathf.Max(0.6f, nearest - 0.1f);

        _cam.position = Vector3.SmoothDamp(_cam.position, want, ref _camVel, blendSeconds * 0.45f, Mathf.Infinity, dt);
        Vector3 look = Vector3.Lerp(pHead, sHead, 0.72f) + Vector3.down * 0.05f;
        Quaternion wantRot = Quaternion.LookRotation(look - _cam.position, Vector3.up);
        _cam.rotation = Quaternion.Slerp(_cam.rotation, wantRot, 1f - Mathf.Exp(-5f * dt));
    }

    // ---------------- letterbox ----------------

    private void EnsureBars()
    {
        if (_barCanvas != null) return;
        var go = new GameObject("ConversationBars", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(transform, false);
        _barCanvas = go.GetComponent<Canvas>();
        _barCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _barCanvas.sortingOrder = -10;   // under the HUD, so subtitles stay on top
        _barTop = MakeBar("Top", new Vector2(0f, 1f));
        _barBottom = MakeBar("Bottom", new Vector2(0f, 0f));
    }

    private RectTransform MakeBar(string n, Vector2 edge)
    {
        var go = new GameObject(n, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_barCanvas.transform, false);
        rt.anchorMin = new Vector2(0f, edge.y); rt.anchorMax = new Vector2(1f, edge.y);
        rt.pivot = new Vector2(0.5f, edge.y);
        rt.sizeDelta = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        return rt;
    }

    private void AnimateBars()
    {
        if (_barCanvas == null) return;
        _bar = Mathf.MoveTowards(_bar, _active ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);
        float eased = _bar * _bar * (3f - 2f * _bar);
        float h = Screen.height * barFraction * eased / Mathf.Max(0.01f, _barCanvas.scaleFactor);
        _barTop.sizeDelta = new Vector2(0f, h);
        _barBottom.sizeDelta = new Vector2(0f, h);
        bool show = eased > 0.001f;
        if (_barCanvas.enabled != show) _barCanvas.enabled = show;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        // A conversation never outlives its scene.
        SceneManager.sceneUnloaded += _ => { if (s_inst != null) s_inst.StopStage(); };
    }
}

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
