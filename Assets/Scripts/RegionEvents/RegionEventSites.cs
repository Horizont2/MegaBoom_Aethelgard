using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

// Where the region events may stand, and the small things every one of them
// needs: ground height, a clear patch of level land off the water and off any
// location, a spot beside a road, props set down on the ground, enemies
// spawned the way the rest of the game spawns them.
//
// The rules are the reliquaries' (ReliquaryDirector.TryFindSite): not in
// water, not on another location's ground, not on a slope, nothing built or
// grown in the way. Two systems placing things by different rules is how a
// merchant ends up inside a castle courtyard.
public static class RegionEventSites
{
    private static readonly Collider[] s_clear = new Collider[16];

    public static WorldGenerator Generator => Object.FindFirstObjectByType<WorldGenerator>();

    public static float GroundY(Vector3 p)
    {
        Terrain t = Terrain.activeTerrain;
        if (t != null) return t.SampleHeight(p) + t.transform.position.y;
        if (Physics.Raycast(p + Vector3.up * 120f, Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return p.y;
    }

    public static Vector3 OnGround(Vector3 p) { p.y = GroundY(p); return p; }

    // A patch of ground the event can stand on.
    public static bool IsGoodSite(Vector3 p, float clearRadius, float maxSpread, float locationClearance = 10f)
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null) return false;
        Vector3 o = terrain.transform.position, s = terrain.terrainData.size;

        float margin = Mathf.Min(140f, Mathf.Min(s.x, s.z) * 0.3f);
        if (p.x < o.x + margin || p.x > o.x + s.x - margin || p.z < o.z + margin || p.z > o.z + s.z - margin) return false;

        p.y = GroundY(p);
        var gen = Generator;
        if (gen != null && p.y < gen.AbsoluteWaterHeight + 1.5f) return false;
        if (gen != null && gen.IsInsideLocationFootprint(p, locationClearance)) return false;

        int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 1.5f, clearRadius, s_clear, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (s_clear[i] == null || s_clear[i] is TerrainCollider) continue;
            return false;
        }

        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            float y = GroundY(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * clearRadius);
            lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
        }
        return hi - lo <= maxSpread;
    }

    // Somewhere `minDist`..`maxDist` from `from`, away from everything in `taken`.
    public static bool FindSiteNear(Vector3 from, float minDist, float maxDist, List<Vector3> taken, float spacing,
                                    float clearRadius, float maxSpread, out Vector3 site, int tries = 80)
    {
        for (int i = 0; i < tries; i++)
        {
            // The early tries are strict; later ones accept a little more slope,
            // so a rugged region still gets its event rather than none at all.
            float ease = 1f + (i / (float)tries);
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(minDist, maxDist);
            Vector3 p = from + new Vector3(d.x, 0f, d.y);
            if (TooClose(p, taken, spacing)) continue;
            if (!IsGoodSite(p, clearRadius, maxSpread * ease)) continue;
            site = OnGround(p);
            return true;
        }
        site = Vector3.zero;
        return false;
    }

    // A spot a few metres off one of the region's roads, facing it.
    public static bool FindRoadside(Vector3 from, float minDist, float maxDist, List<Vector3> taken, float spacing,
                                    out Vector3 site, out Vector3 roadDir, out Vector3 roadPoint)
    {
        site = roadDir = roadPoint = Vector3.zero;
        var gen = Generator;
        if (gen == null || gen.RoadSplines == null || gen.RoadSplines.Count == 0) return false;

        for (int i = 0; i < 120; i++)
        {
            SplineContainer road = gen.RoadSplines[Random.Range(0, gen.RoadSplines.Count)];
            if (road == null || road.Spline == null || road.Spline.Count < 2) continue;
            float t = Random.Range(0.1f, 0.9f);
            Vector3 on = (Vector3)road.EvaluatePosition(t);
            Vector3 tan = (Vector3)road.EvaluateTangent(t);
            tan.y = 0f;
            if (tan.sqrMagnitude < 0.001f) continue;
            tan.Normalize();

            float dist = (new Vector3(on.x, 0f, on.z) - new Vector3(from.x, 0f, from.z)).magnitude;
            if (dist < minDist || dist > maxDist) continue;

            Vector3 side = Vector3.Cross(Vector3.up, tan) * (Random.value < 0.5f ? 1f : -1f);
            // Far enough that levelling his pad cannot reach the road surface.
            Vector3 p = on + side * 9f;
            if (TooClose(p, taken, spacing)) continue;
            if (!IsGoodSite(p, 4f, 2.2f + i / 60f)) continue;

            site = OnGround(p);
            roadPoint = OnGround(on);
            roadDir = tan;
            return true;
        }
        return false;
    }

    private static bool TooClose(Vector3 p, List<Vector3> taken, float spacing)
    {
        if (taken == null) return false;
        foreach (var t in taken)
        {
            Vector3 d = t - p; d.y = 0f;
            if (d.sqrMagnitude < spacing * spacing) return true;
        }
        return false;
    }

    // Levels a small pad under an event so its props do not stand on a slant.
    public static Vector3 Level(Vector3 site, float radius)
    {
        var gen = Generator;
        if (gen == null) return site;
        gen.FlattenTerrainRobust(site, radius, radius * 1.8f, site.y);
        return OnGround(site);
    }

    // Sets a prop down on the ground, relative to an event's root.
    public static GameObject Place(GameObject prefab, Transform root, Vector3 localOffset, float yaw, float scale = 1f)
    {
        if (prefab == null || root == null) return null;
        Vector3 world = root.TransformPoint(localOffset);
        world.y = GroundY(world);
        var go = Object.Instantiate(prefab, world, root.rotation * Quaternion.Euler(0f, yaw, 0f), root);
        if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
        return go;
    }

    // An enemy made the way the monolith and the reliquaries make theirs:
    // configured before its Start() runs, so the region's own scaling is
    // applied on top of whatever is set here.
    public static EnemyAI SpawnEnemy(GameObject prefab, Vector3 pos, Vector3 lookAt,
                                     float statMultiplier, bool elite, float scale = 1f)
    {
        if (prefab == null) return null;
        pos.y = GroundY(pos);
        Vector3 face = lookAt - pos; face.y = 0f;
        var go = Object.Instantiate(prefab, pos, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
        var ai = go.GetComponent<EnemyAI>();
        if (ai == null) { Object.Destroy(go); return null; }
        ai.startPassive = false;
        ai.canDeAggro = false;
        ai.maxHealth *= statMultiplier;
        ai.damage *= statMultiplier;
        if (elite)
        {
            ai.isElite = true;
            ai.maxHealth *= 1.8f;
            ai.damage *= 1.35f;
            scale *= 1.12f;
        }
        if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
        return ai;
    }

    // Rewards in the same tiers as the rest of the world: a little more for
    // each region already taken back, capped so it never outgrows the altars.
    public static float RewardScale()
    {
        int conquered = PlayerPrefs.GetInt("TotalConqueredRegions", 0);
        return 1f + Mathf.Min(conquered, 12) * 0.08f;
    }

    public static PlayerController Player
    {
        get
        {
            if (PlayerController.LocalInstance != null) return PlayerController.LocalInstance;
            var p = GameObject.FindGameObjectWithTag("Player");
            return p != null ? p.GetComponent<PlayerController>() : null;
        }
    }

    public static bool InRange(Transform a, Vector3 b, float range)
    {
        if (a == null) return false;
        Vector3 d = a.position - b; d.y = 0f;
        return d.sqrMagnitude <= range * range;
    }
}
