using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A camp building that looks lived in, more so with every level.
//
// Upgrading a building changed its numbers and nothing you could see: a
// level-five barracks looked exactly like the one just built. A real camp
// shows its age in what piles up around a building — stores by the door,
// firewood along a wall, a bench, tools, and once it matters, banners.
//
//   level 1  the bare building, as built
//   level 2  stores by one front corner, firewood along a side
//   level 3  stores by the other corner, a bench along the other side
//   level 4  a banner on the front wall either side of the door, and a
//            brighter door light
//   level 5  shields on both side walls, more stores and firewood round the
//            back, a tool by the wall
//
// Every prop is from the same RPGPP pack as the buildings
// (Resources/BuildingDressingSet). Places are worked out from the building
// itself: its footprint from its own meshes, and its front from where its
// interaction trigger is, which is where the yard and the door are. A place
// that is already taken — a fence, a pile of produce, another building — is
// skipped rather than built into. The layout is seeded by the building's id,
// so it is the same every time the camp loads.
public class BuildingDressing : MonoBehaviour
{
    public static void Apply(CampBuilding building, int level, bool animate)
    {
        if (building == null || building.realModel == null) return;
        var d = building.GetComponent<BuildingDressing>();
        if (d == null) d = building.gameObject.AddComponent<BuildingDressing>();
        d.ApplyLevel(building, level, animate);
    }

    private CampBuilding _b;
    private BuildingDressingSet _set;
    private Transform _root;
    private readonly HashSet<int> _placedTiers = new HashSet<int>();
    private System.Random _rng;

    // The building's own frame: x to its right, z out of its front.
    private bool _frameOk;
    private Vector3 _origin;
    private Quaternion _rot;
    private Vector3 _center;      // footprint centre, frame space
    private float _hw, _hd;       // half width (x) and half depth (z)
    private float _baseY;         // world height of the building's base

    private void ApplyLevel(CampBuilding b, int level, bool animate)
    {
        _b = b;
        if (_set == null) _set = BuildingDressingSet.Load();
        if (_set == null) return;
        if (_root == null)
        {
            var go = new GameObject("[Dressing]");
            go.transform.SetParent(transform, false);
            _root = go.transform;
        }
        if (!_frameOk && !ComputeFrame()) return;
        if (_rng == null) _rng = new System.Random(StableHash(b.buildingID));

        // A level that went down (a reset) starts over.
        int highest = 0;
        foreach (int t in _placedTiers) highest = Mathf.Max(highest, t);
        if (level < highest)
        {
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
            _placedTiers.Clear();
            _rng = new System.Random(StableHash(b.buildingID));
        }

        var spawned = new List<Transform>();
        // A model that carries its own upgrades (BuildingTiers) already has its
        // barrels, signs and banners in its tiers: only the door lamp is added.
        bool ownTiers = BuildingTiers.Of(b) != null;
        for (int tier = 2; tier <= level && !ownTiers; tier++)
        {
            if (_placedTiers.Contains(tier)) continue;
            _placedTiers.Add(tier);
            PlaceTier(tier, spawned);
        }
        EnsureHearth(level);
        if (animate && spawned.Count > 0) StartCoroutine(PopIn(spawned));
    }

    // ---- after dark ---------------------------------------------------------
    //
    // Every built building gets a lantern on its doorstep that follows the camp
    // clock (CampHearth). Placed without the layout's random stream, so the
    // props above land where they always have.

    private CampHearth _hearth;

    private void EnsureHearth(int level)
    {
        float intensity = _set.doorLightIntensity *
            (_set.doorLightFromLevel > 0 && level >= _set.doorLightFromLevel ? 1.25f : 0.85f);
        if (_hearth != null) { _hearth.SetIntensity(intensity); return; }
        if (level < 1) return;

        Transform lantern = null;
        if (_set.doorLantern != null)
        {
            // Beside the door, not in it: try one side, then the other.
            float side = Mathf.Min(1.15f, _hw * 0.45f);
            lantern = PlaceLantern(new Vector2(side, _hd + 0.55f));
            if (lantern == null) lantern = PlaceLantern(new Vector2(-side, _hd + 0.55f));
        }

        _hearth = CampHearth.Create(_root, lantern, _set.lanternFlame, _set.lanternGlassHeight,
                                    _set.doorLightColor, _set.doorLightRange, intensity);
        if (BuildingTiers.Of(_b) != null) _hearth.AddWindows(_b.realModel);
    }

    // ==== A DOOR LAMP HANGS BY THE DOOR ====
    //
    // The lantern used to stand on the ground beside the door with its light
    // inside it, 19 cm off the grass: the light lit a bright disc on the ground
    // under a lantern that itself stayed dark (its glass is opaque), so the glow
    // looked like it lay under the lamp rather than came from it. It now hangs
    // on the front wall at head height, beside the door, where a door lamp
    // belongs; the standing placement is only the fallback when no wall is hit.
    private const float LanternHangHeight = 1.75f;

    private Transform HangLantern(float along)
    {
        if (_b.realModel == null) return null;
        // Between the door and the banners (those hang at 45% of the width).
        along = Mathf.Sign(along) * Mathf.Clamp(_hw * 0.3f, 0.75f, 1.0f);
        bool probe = _b.realModel.GetComponentInChildren<Collider>() == null;
        if (probe) BeginWallProbe();
        try { return HangLanternAt(along); }
        finally { if (probe) EndWallProbe(); }
    }

    private Transform HangLanternAt(float along)
    {
        Vector3 start = new Vector3(_center.x + along, 0f, _center.z + _hd + 3f);
        Vector3 wStart = _origin + _rot * start;
        wStart.y = _baseY + LanternHangHeight + 0.25f;
        Vector3 wDir = _rot * Vector3.back;

        RaycastHit best = default; float bestD = float.MaxValue; bool found = false;
        foreach (var h in Physics.RaycastAll(wStart, wDir, 3f + _hd * 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!h.collider.transform.IsChildOf(_b.realModel.transform)) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h; found = true; }
        }
        if (!found || Mathf.Abs(best.normal.y) > 0.35f) return null;

        Vector3 n = best.normal; n.y = 0f; n.Normalize();
        var go = Instantiate(_set.doorLantern, best.point + n * 0.22f, Quaternion.LookRotation(n, Vector3.up), _root);
        go.name = "DoorLantern";
        Bounds b = default; bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any) go.transform.position += Vector3.up * (_baseY + LanternHangHeight - b.min.y);
        return go.transform;
    }

    private Transform PlaceLantern(Vector2 at)
    {
        Transform hung = HangLantern(at.x);
        if (hung != null) return hung;

        Vector3 local = new Vector3(_center.x + at.x, 0f, _center.z + at.y);
        Vector3 world = _origin + _rot * local;
        if (!GroundAt(world, out Vector3 ground)) return null;
        if (!IsFree(ground)) return null;

        var go = Instantiate(_set.doorLantern, ground, _rot * Quaternion.Euler(0f, 20f, 0f), _root);
        go.name = "DoorLantern";
        Bounds b = default; bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any) go.transform.position += Vector3.up * (ground.y - b.min.y - 0.01f);
        return go.transform;
    }

    private void PlaceTier(int tier, List<Transform> outList)
    {
        float hw = _hw, hd = _hd;
        switch (tier)
        {
            case 2:
                Put(Pick(_set.barrels), new Vector2(-hw * 0.82f, hd + 0.9f), 0f, outList, true);
                Put(Pick(_set.crates), new Vector2(-hw * 0.82f + 1.0f, hd + 1.05f), 15f, outList, true);
                Put(Pick(_set.logs), new Vector2(-(hw + 0.95f), hd * 0.1f), 90f, outList, true);
                break;
            case 3:
                Put(Pick(_set.sacks), new Vector2(hw * 0.82f, hd + 0.9f), 0f, outList, true);
                Put(Pick(_set.baskets), new Vector2(hw * 0.82f - 0.95f, hd + 1.0f), 0f, outList, false);
                Put(Pick(_set.benches), new Vector2(hw + 0.85f, hd * 0.1f), 90f, outList, true);
                break;
            case 4:
                BeginWallProbe();
                MountOnWall(Pick(_set.banners), Side.Front, -0.45f, BannerHeight(), outList);
                MountOnWall(Pick(_set.banners), Side.Front, 0.45f, BannerHeight(), outList);
                EndWallProbe();
                break;
            case 5:
                BeginWallProbe();
                MountOnWall(Pick(_set.shields), Side.Left, 0.1f, ShieldHeight(), outList);
                MountOnWall(Pick(_set.shields), Side.Right, 0.1f, ShieldHeight(), outList);
                EndWallProbe();
                Put(Pick(_set.crates), new Vector2(-hw * 0.65f, -(hd + 0.95f)), 180f, outList, true);
                Put(Pick(_set.barrels), new Vector2(-hw * 0.65f + 0.9f, -(hd + 1.0f)), 180f, outList, true);
                Put(Pick(_set.logs), new Vector2(hw * 0.6f, -(hd + 0.95f)), 0f, outList, true);
                Put(Pick(_set.tools), new Vector2(-(hw + 0.3f), -hd * 0.45f), 90f, outList, false, leanToWall: true);
                break;
        }
    }

    private GameObject Pick(GameObject[] list)
    {
        if (list == null || list.Length == 0) return null;
        return list[_rng.Next(list.Length)];
    }

    // Sets a prop down at a place in the building's frame (x right, z front),
    // turned by yaw relative to the building, if the place is free.
    private void Put(GameObject prefab, Vector2 at, float yaw, List<Transform> outList, bool solid, bool leanToWall = false)
    {
        // Rolled before anything can skip the place, so a slot that happens
        // to be blocked one session does not reshuffle every prop after it.
        float jitter = (float)(_rng.NextDouble() * 24.0 - 12.0);
        if (prefab == null) return;
        Vector3 local = new Vector3(_center.x + at.x, 0f, _center.z + at.y);
        Vector3 world = _origin + _rot * local;
        if (!GroundAt(world, out Vector3 ground)) return;
        if (!IsFree(ground)) return;

        Quaternion rot = _rot * Quaternion.Euler(0f, yaw + jitter, 0f);
        if (leanToWall) rot = rot * Quaternion.Euler(0f, 0f, 12f);

        var go = Instantiate(prefab, ground, rot, _root);
        // Sit it on the ground by its mesh, not its pivot.
        Bounds b = default; bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any) go.transform.position += Vector3.up * (ground.y - b.min.y - 0.02f);
        if (solid)
        {
            RegionEventSites.AddMeshBoxes(go);
            // Camp NPCs walk the baked NavMesh, and agents steer only round
            // other agents and NavMesh obstacles, never round colliders: the
            // barrels, crates and benches set out here at runtime were walked
            // straight through. Each solid box carves its own hole in the mesh.
            foreach (var box in go.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger || box.GetComponent<UnityEngine.AI.NavMeshObstacle>() != null) continue;
                var ob = box.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                ob.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                ob.center = box.center;
                ob.size = box.size;
                ob.carving = true;
                ob.carveOnlyStationary = true;
            }
        }
        outList.Add(go.transform);
    }

    // ---- on the walls -------------------------------------------------------
    //
    // The building models carry no colliders, so for the length of a mounting
    // the model gets temporary mesh colliders: a ray from outside then finds
    // the real wall, wherever the porch, eaves or beams put it, and the prop
    // is hung flat against it facing out.

    private enum Side { Front, Left, Right }
    private readonly List<MeshCollider> _probe = new List<MeshCollider>();
    private float _height;

    private void BeginWallProbe()
    {
        foreach (var mf in _b.realModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            _probe.Add(mc);
        }
        Physics.SyncTransforms();
    }

    private void EndWallProbe()
    {
        foreach (var mc in _probe) if (mc != null) Destroy(mc);
        _probe.Clear();
    }

    private float BannerHeight() => Mathf.Clamp(_height * 0.5f, 2.0f, 3.2f);
    private float ShieldHeight() => Mathf.Clamp(_height * 0.36f, 1.5f, 2.4f);

    // along: -1..1 across the wall's width. height: above the building's base.
    private void MountOnWall(GameObject prefab, Side side, float along, float height, List<Transform> outList)
    {
        if (prefab == null || _probe.Count == 0 && _b.realModel.GetComponentInChildren<Collider>() == null) return;
        Vector3 start, dir;
        switch (side)
        {
            case Side.Left:
                start = new Vector3(_center.x - _hw - 3f, 0f, _center.z + along * _hd);
                dir = Vector3.right; break;
            case Side.Right:
                start = new Vector3(_center.x + _hw + 3f, 0f, _center.z + along * _hd);
                dir = Vector3.left; break;
            default:
                start = new Vector3(_center.x + along * _hw, 0f, _center.z + _hd + 3f);
                dir = Vector3.back; break;
        }
        Vector3 wStart = _origin + _rot * start;
        wStart.y = _baseY + height;
        Vector3 wDir = _rot * dir;

        RaycastHit best = default; float bestD = float.MaxValue; bool found = false;
        foreach (var h in Physics.RaycastAll(wStart, wDir, 3f + Mathf.Max(_hw, _hd) * 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (_b.realModel == null || !h.collider.transform.IsChildOf(_b.realModel.transform)) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h; found = true; }
        }
        // Only a wall: something that faces out sideways, not a roof slope.
        if (!found || Mathf.Abs(best.normal.y) > 0.35f) return;

        Vector3 n = best.normal; n.y = 0f; n.Normalize();
        var go = Instantiate(prefab, best.point + n * 0.06f, Quaternion.LookRotation(n, Vector3.up), _root);
        outList.Add(go.transform);
    }

    // ---- where things are ---------------------------------------------------

    private bool ComputeFrame()
    {
        Transform model = _b.realModel.transform;
        _origin = model.position;
        _rot = Quaternion.Euler(0f, model.eulerAngles.y, 0f);
        Quaternion inv = Quaternion.Inverse(_rot);

        bool any = false;
        Vector3 min = Vector3.zero, max = Vector3.zero;
        bool modelOn = _b.realModel.activeInHierarchy;
        foreach (var mf in _b.realModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            // Only what is drawn: not a switched-off old mesh, a collision mesh,
            // or a tier that is not built yet.
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled || BuildingTiers.IsCollisionMesh(mf.transform)) continue;
            if (modelOn && !mf.gameObject.activeInHierarchy) continue;
            Bounds lb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 w = mf.transform.TransformPoint(c);
                Vector3 f = inv * (w - _origin);
                if (!any) { min = max = f; any = true; }
                else { min = Vector3.Min(min, f); max = Vector3.Max(max, f); }
            }
        }
        if (!any) return false;

        _center = (min + max) * 0.5f;
        _hw = (max.x - min.x) * 0.5f;
        _hd = (max.z - min.z) * 0.5f;
        _baseY = _origin.y + min.y;
        _height = max.y - min.y;

        // Which side is the front: the one the interaction trigger leans
        // towards. The trigger covers the yard in front of the door.
        var trigger = FindTrigger();
        if (trigger != null)
        {
            Vector3 t = inv * (trigger.bounds.center - _origin) - _center;
            float nx = _hw > 0.01f ? t.x / _hw : 0f;
            float nz = _hd > 0.01f ? t.z / _hd : 0f;
            if (Mathf.Abs(nx) > Mathf.Abs(nz) && Mathf.Abs(nx) > 0.05f)
            {
                // Front is along x: turn the frame a quarter so z is the front.
                float turn = nx > 0f ? 90f : -90f;
                _rot = _rot * Quaternion.Euler(0f, turn, 0f);
                // Re-express the footprint in the turned frame.
                _center = Quaternion.Euler(0f, -turn, 0f) * _center;
                float tmp = _hw; _hw = _hd; _hd = tmp;
            }
            else if (nz < -0.05f)
            {
                _rot = _rot * Quaternion.Euler(0f, 180f, 0f);
                _center = Quaternion.Euler(0f, 180f, 0f) * _center;
            }
        }

        _frameOk = true;
        return true;
    }

    private Collider FindTrigger()
    {
        foreach (var c in _b.GetComponents<Collider>())
            if (c != null && c.enabled && c.isTrigger) return c;
        return null;
    }

    private bool GroundAt(Vector3 world, out Vector3 ground)
    {
        ground = world;
        var hits = Physics.RaycastAll(world + Vector3.up * 6f, Vector3.down, 16f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        foreach (var h in hits)
        {
            if (IsOwn(h.collider.transform)) continue;   // the building itself
            if (h.distance < best) { best = h.distance; ground = h.point; found = true; }
        }
        // Not on a roof, not down a bank.
        return found && Mathf.Abs(ground.y - _baseY) < 1.4f;
    }

    // Player, PlayerPhysics, Damageable, NPC.
    private const int CharacterLayers = (1 << 6) | (1 << 8) | (1 << 9) | (1 << 14);

    private bool IsFree(Vector3 ground)
    {
        var cols = Physics.OverlapSphere(ground + Vector3.up * 0.7f, 0.55f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var c in cols)
        {
            if (c is TerrainCollider) continue;
            if (IsOwn(c.transform)) continue;
            // People walk about; a villager standing on the spot at load time
            // must not cost the building its barrels for the whole session.
            if (c is CharacterController) continue;
            if ((CharacterLayers & (1 << c.gameObject.layer)) != 0) continue;
            return false;
        }
        // Clear of the building's produce pile and pickup spot, which often
        // carry no collider at all.
        if (_b.pickupPoint != null && (_b.pickupPoint.position - ground).sqrMagnitude < 1.8f * 1.8f) return false;
        if (_b.resourceVisuals != null)
            foreach (var v in _b.resourceVisuals)
            {
                if (v == null) continue;
                foreach (var r in v.GetComponentsInChildren<Renderer>(true))
                {
                    Bounds rb = r.bounds; rb.Expand(1.2f);
                    if (rb.Contains(new Vector3(ground.x, rb.center.y, ground.z))) return false;
                }
            }
        return true;
    }

    // The building, its model and its plan are not obstacles to itself; the
    // models are often separate scene objects rather than children.
    private bool IsOwn(Transform t)
    {
        if (t.IsChildOf(_b.transform)) return true;
        if (_b.realModel != null && t.IsChildOf(_b.realModel.transform)) return true;
        if (_b.ghostModel != null && t.IsChildOf(_b.ghostModel.transform)) return true;
        return false;
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 23;
            if (s != null) foreach (char c in s) h = h * 31 + c;
            return h;
        }
    }

    // New props grow into place one after another rather than appearing.
    private IEnumerator PopIn(List<Transform> items)
    {
        var full = new Vector3[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == null) continue;
            full[i] = items[i].localScale;
            items[i].localScale = Vector3.zero;
        }
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null) StartCoroutine(Grow(items[i], full[i]));
            yield return new WaitForSeconds(0.14f);
        }
    }

    private static IEnumerator Grow(Transform t, Vector3 full)
    {
        for (float k = 0f; k < 1f && t != null; k += Time.deltaTime / 0.4f)
        {
            float e = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);
            t.localScale = full * Mathf.Max(0f, e);
            yield return null;
        }
        if (t != null) t.localScale = full;
    }
}
