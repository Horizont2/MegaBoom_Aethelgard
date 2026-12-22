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
        float minGap = Mathf.Max(2f, slopeOutcropSpacing);
        int count = 0;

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

            float temp = GetTemperature(c.x / w, c.y / l);
            Color tint = temp >= 0.65f ? desertRockColor
                       : (temp <= 0.35f || IsWinterRegion) ? snowRockColor
                       : forestRockColor;
            ApplyBiomeColor(rock, tint, true);

            placed.Add(new Vector2(wx, wz));
            count++;
            if (Time.realtimeSinceStartup - started > MAX_FRAME_TIME) { yield return null; started = Time.realtimeSinceStartup; }
        }

        Debug.Log($"[WorldGenerator] Slope rock: {count} outcrops on {candidates.Count} steep cells.");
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
