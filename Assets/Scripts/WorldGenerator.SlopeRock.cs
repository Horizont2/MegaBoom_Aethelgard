using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ==== A STEEP SLOPE SHOULD READ AS ROCK ====
//
// Ground steeper than cliffSteepnessThreshold already gets the rock splat and
// no trees, and that was all: a stretched texture on a smooth heightmap, so the
// steepest ground on the map looked like the softest. The rock formations in
// cliffPrefabs were only ever used at river sources and waterfalls.
//
// This pass dresses those slopes with them: steepest ground first (the budget
// goes to the real cliffs), each formation tilted part-way into the slope and
// sunk into it so it grows out of the hillside rather than sitting on it, and
// tinted like the rest of the region's rock. Nothing goes on a road, in a
// location, in the water or under the border mountains.
public partial class WorldGenerator
{
    [Header("Rock on steep slopes")]
    [Tooltip("Dress ground steeper than cliffSteepnessThreshold with the rock formations in cliffPrefabs.")]
    public bool dressSteepSlopes = true;
    [Tooltip("Most outcrops in one region (they carry LODs; this is the draw budget).")]
    public int maxSlopeOutcrops = 220;
    [Tooltip("Grid step of the search (m).")]
    public float slopeOutcropStep = 9f;
    [Tooltip("Smallest gap between two outcrops (m).")]
    public float slopeOutcropSpacing = 11f;
    [Tooltip("Absolute scale range. The formations are imported at 2x, so at 1 one is ~4.4 m across and ~5 m tall. Steeper ground adds up to a third on top.")]
    public Vector2 slopeOutcropScale = new Vector2(1.1f, 1.9f);
    [Tooltip("Loose stones (riverRockPrefabs) fallen to the foot of each outcrop. 0 = none.")]
    public Vector2Int screePerOutcrop = new Vector2Int(1, 4);

    private IEnumerator DressSteepSlopesRoutine()
    {
        if (!dressSteepSlopes || cliffPrefabs == null || cliffPrefabs.Length == 0 || terrain == null) yield break;

        TerrainData td = terrain.terrainData;
        float w = td.size.x, l = td.size.z;
        Vector3 tPos = transform.position;
        float waterY = tPos.y + depth * waterLevel;
        float started = Time.realtimeSinceStartup;

        // 1. Every steep cell, steepest first.
        var candidates = new List<Vector3>();   // x, z, steepness
        float step = Mathf.Max(3f, slopeOutcropStep);
        for (float x = step * 0.5f; x < w; x += step)
        {
            for (float z = step * 0.5f; z < l; z += step)
            {
                float jx = Mathf.Clamp(x + GetRandomRange(-0.4f, 0.4f) * step, 0f, w);
                float jz = Mathf.Clamp(z + GetRandomRange(-0.4f, 0.4f) * step, 0f, l);
                float steep = td.GetSteepness(jx / w, jz / l);
                if (steep >= cliffSteepnessThreshold) candidates.Add(new Vector3(jx, jz, steep));
            }
            if (Time.realtimeSinceStartup - started > MAX_FRAME_TIME) { yield return null; started = Time.realtimeSinceStartup; }
        }
        candidates.Sort((a, b) => b.z.CompareTo(a.z));

        Transform container = new GameObject("SlopeOutcrops").transform;
        container.SetParent(transform);

        var placed = new List<Vector2>();
        var footprints = new List<Vector3>();   // x, z, radius: what the painted trees must clear
        float minGap = Mathf.Max(2f, slopeOutcropSpacing);
        int count = 0, screeCount = 0;

        foreach (Vector3 c in candidates)
        {
            if (count >= maxSlopeOutcrops) break;
            float wx = tPos.x + c.x, wz = tPos.z + c.y, steep = c.z;

            if (InBorderBand(wx, wz)) continue;
            float wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
            if (wy <= waterY + 1f) continue;
            if (TooCloseXZ(placed, wx, wz, minGap)) continue;
            if (NearForbiddenXZ(wx, wz, 14f)) continue;                  // roads, POIs, the totem
            if (InAnyLocationCircle(wx, wz, 6f)) continue;
            if (InLocationTerritory(wx, wz, 4f)) continue;               // a raised castle and its hill
            if (_plateaus.Count > 0 && PlateauZoneAt(wx, wz) == 2) continue;   // the one way up stays open
            Vector3 pos = new Vector3(wx, wy, wz);
            if (!IsPositionClear(pos, 2.5f)) continue;

            // Grow out of the slope: tilt part-way towards the surface normal,
            // then sink it until the downhill edge is in the ground. Whatever
            // slope the tilt does not take up is still under the rock, and over
            // its radius that is radius * tan(residual) metres of air on the
            // low side.
            const float Tilt = 0.45f;
            Vector3 normal = td.GetInterpolatedNormal(c.x / w, c.y / l);
            float steepT = Mathf.InverseLerp(cliffSteepnessThreshold, 65f, steep);
            float scale = Mathf.Lerp(slopeOutcropScale.x, slopeOutcropScale.y, GetRandomFloat()) * (1f + 0.33f * steepT);
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, Tilt));
            Quaternion rot = tilt * Quaternion.Euler(0f, GetRandomRange(0f, 360f), 0f);
            float radius = 2.2f * scale;
            pos.y -= radius * Mathf.Tan(steep * (1f - Tilt) * Mathf.Deg2Rad) + 0.3f;

            GameObject prefab = GetRandomPrefab(cliffPrefabs);
            if (prefab == null) continue;
            GameObject rock = Instantiate(prefab, pos, rot, container);
            // Absolute, not on top of the prefab's own: one of the four carries
            // a 3.5x root scale and would come out a 60 m crag.
            rock.transform.localScale = Vector3.one * scale;

            Color tint = RockTintAt(wx, wz);
            ApplyBiomeColor(rock, tint, true);

            placed.Add(new Vector2(wx, wz));
            footprints.Add(new Vector3(wx, wz, radius * 0.8f));
            count++;

            screeCount += SpawnScree(new Vector3(wx, wy, wz), normal, radius, tint, container, waterY);
            if (Time.realtimeSinceStartup - started > MAX_FRAME_TIME) { yield return null; started = Time.realtimeSinceStartup; }
        }

        ClearPaintedTreesUnder(footprints);
        Debug.Log($"[WorldGenerator] Slope rock: {count} outcrops, {screeCount} scree stones, on {candidates.Count} steep cells.");
    }

    // ==== WHAT FALLS OFF A CLIFF LANDS AT ITS FOOT ====
    //
    // A crag standing on a clean slope looks pasted on. Real ones shed: a few
    // stones lie below, downhill, on ground shallow enough for them to have
    // stopped. The river-bank stones are the right size and already tinted
    // the same way.
    private int SpawnScree(Vector3 at, Vector3 normal, float radius, Color tint, Transform container, float waterY)
    {
        if (riverRockPrefabs == null || riverRockPrefabs.Length == 0 || screePerOutcrop.y <= 0) return 0;
        Vector3 down = new Vector3(normal.x, 0f, normal.z);
        if (down.sqrMagnitude < 0.0001f) return 0;
        down.Normalize();
        Vector3 side = new Vector3(-down.z, 0f, down.x);

        TerrainData td = terrain.terrainData;
        Vector3 tPos = transform.position;
        int n = GetRandomRangeInt(screePerOutcrop.x, screePerOutcrop.y + 1);
        int made = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = at + down * (radius * 0.9f + GetRandomRange(1f, 6f)) + side * GetRandomRange(-radius * 0.7f, radius * 0.7f);
            float u = (p.x - tPos.x) / td.size.x, v = (p.z - tPos.z) / td.size.z;
            if (u <= 0f || u >= 1f || v <= 0f || v >= 1f) continue;
            if (td.GetSteepness(u, v) > 35f) continue;               // still falling: nowhere to rest
            if (InBorderBand(p.x, p.z) || NearForbiddenXZ(p.x, p.z, 10f) || InAnyLocationCircle(p.x, p.z, 4f)
                || InLocationTerritory(p.x, p.z, 2f) || PlateauZoneAt(p.x, p.z) == 2) continue;
            p.y = terrain.SampleHeight(p) + tPos.y - 0.15f;
            if (p.y <= waterY + 0.5f) continue;

            GameObject prefab = GetRandomPrefab(riverRockPrefabs);
            if (prefab == null) continue;
            GameObject stone = Instantiate(prefab, p,
                Quaternion.Euler(GetRandomRange(-15f, 15f), GetRandomRange(0f, 360f), GetRandomRange(-10f, 10f)), container);
            stone.transform.localScale *= GetRandomRange(0.5f, 1.3f);
            ApplyBiomeColor(stone, tint, true);
            made++;
        }
        return made;
    }

    // Trees and bushes were painted before the outcrops existed, and a painted
    // tree has no collider for the placement test to find, so a crag could
    // come down round a trunk. Drop every painted instance inside one.
    private void ClearPaintedTreesUnder(List<Vector3> footprints)
    {
        if (footprints.Count == 0 || terrain == null) return;
        TerrainData td = terrain.terrainData;
        TreeInstance[] trees = td.treeInstances;
        if (trees == null || trees.Length == 0) return;

        Vector3 tPos = transform.position;
        var keep = new List<TreeInstance>(trees.Length);
        int removed = 0;
        for (int i = 0; i < trees.Length; i++)
        {
            float x = tPos.x + trees[i].position.x * td.size.x;
            float z = tPos.z + trees[i].position.z * td.size.z;
            bool inside = false;
            for (int f = 0; f < footprints.Count; f++)
            {
                float dx = x - footprints[f].x, dz = z - footprints[f].y, r = footprints[f].z;
                if (dx * dx + dz * dz < r * r) { inside = true; break; }
            }
            if (inside) removed++; else keep.Add(trees[i]);
        }
        if (removed == 0) return;
        td.SetTreeInstances(keep.ToArray(), true);
        terrain.Flush();
        Debug.Log($"[WorldGenerator] Slope rock: cleared {removed} painted trees/bushes standing inside outcrops.");
    }

    private static bool TooCloseXZ(List<Vector2> pts, float x, float z, float gap)
    {
        float g2 = gap * gap;
        for (int i = 0; i < pts.Count; i++)
        {
            float dx = pts[i].x - x, dz = pts[i].y - z;
            if (dx * dx + dz * dz < g2) return true;
        }
        return false;
    }

    private bool NearForbiddenXZ(float x, float z, float radius)
    {
        float r2 = radius * radius;
        for (int i = 0; i < forbiddenZones.Count; i++)
        {
            float dx = forbiddenZones[i].x - x, dz = forbiddenZones[i].z - z;
            if (dx * dx + dz * dz < r2) return true;
        }
        return false;
    }

    private bool InAnyLocationCircle(float x, float z, float extra)
    {
        for (int i = 0; i < locationExclusions.Count; i++)
        {
            Vector4 e = locationExclusions[i];
            float dx = x - e.x, dz = z - e.z, r = e.w + extra;
            if (dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }
}
