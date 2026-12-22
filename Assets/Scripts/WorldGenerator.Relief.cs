using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ==== A REGION WITH SOMEWHERE TO CLIMB ====
//
// The whole terrain used to be 50 m tall over 1200 m, and the noise is pushed
// down towards the valleys, so the playable middle came out 10-30 m high with
// nothing to look down from: a bumpy floor. Two things change that, both in
// region missions only (the tutorial map keeps the shape it was tuned on).
//
// HIGHLANDS. A very low-frequency noise picks about a third of the map and
// lifts it by ~30 m with flanks a couple of hundred metres wide. The land
// rises towards the border mountains and the middle stays a valley. Measured
// on a copy of this generator: the highest ground goes from 50 m to ~80-90 m,
// while the share of ground too steep to walk (over 45 degrees) only goes from
// ~2% to ~3%, because the flanks are long rather than tall.
//
// PLATEAUS. One or two flat-topped hills, 15-20 m above the ground around
// them, with walls the player cannot walk up (they peak at ~51 degrees) and
// one ramp facing the middle of the map. The walls are steep enough to get the
// rock paint and the slope outcrops; enemies, which follow the ground height,
// scramble up them rather than run up a vertical face.
//
// What it must not change is everything that reads the height to decide what
// the ground IS: snow line, shoreline, where grass, trees and mist go. Those
// all compare height to fractions of `depth`. The lift is therefore remembered
// per heightmap cell, and ReliefNorm hands them the height the land would have
// had without it — a lifted meadow is still a meadow, not a snowfield.
public partial class WorldGenerator
{
    [Header("Relief: highlands")]
    [Tooltip("Metres the highland masses rise above the base terrain (region missions; scaled by the region archetype).")]
    public float highlandHeight = 30f;
    [Tooltip("Share of the playable area that becomes highland.")]
    [Range(0f, 0.7f)] public float highlandShare = 0.35f;
    [Tooltip("Frequency of the highland noise across the map. ~1.25 gives one or two masses.")]
    public float highlandScale = 1.25f;
    [Tooltip("Width of the flanks in noise units. Smaller = steeper.")]
    public float highlandFlank = 0.10f;
    [Tooltip("Radius of the valley kept low in the middle of the map, as a fraction of half the map.")]
    [Range(0f, 0.5f)] public float highlandValleyRadius = 0.10f;

    [Header("Relief: plateaus")]
    [Tooltip("Flat-topped hills per region (scaled by the region archetype).")]
    [Range(0, 3)] public int plateausPerRegion = 1;
    [Tooltip("Height of a plateau over the ground around it (m).")]
    public Vector2 plateauRise = new Vector2(15f, 19f);
    [Tooltip("Radius of the flat top (m).")]
    public Vector2 plateauRadius = new Vector2(40f, 56f);
    [Tooltip("Slope of the cliff band at the top of the walls (degrees). Over the player's 45-degree limit, so the ramp is the way up.")]
    [Range(46f, 70f)] public float plateauWallAngle = 55f;
    [Tooltip("Slope of the scree skirt below the cliff (degrees). Walkable: you can stand at the foot of the cliff.")]
    [Range(20f, 44f)] public float plateauSkirtAngle = 32f;
    [Tooltip("Share of a plateau's height that is cliff; the rest is skirt. Varies round the rim by a third either way.")]
    [Range(0.2f, 1f)] public float plateauCliffShare = 0.6f;
    [Tooltip("Slope of the ramp up (degrees), constant from the rim to wherever it meets the ground.")]
    [Range(8f, 25f)] public float plateauRampSlope = 15f;
    [Tooltip("Longest ramp allowed (m). A site whose every ramp direction runs longer is skipped.")]
    public float plateauMaxRamp = 90f;
    [Tooltip("Width of the ramp's level running surface (m).")]
    public float plateauRampWidth = 14f;

    // Runtime: set per generation by AdjustSettingsForBiome / the archetype.
    private float _highlandMul;
    private int _plateauTarget;
    // Metres added on top of the base terrain, per heightmap cell, laid out like
    // the heightmap ([z row, x column]). Null when nothing was lifted.
    private float[,] _reliefLift;
    private sealed class Plateau
    {
        public Vector2 centre;       // world XZ
        public float radius, topY;   // topY is world height
        public Vector2 rampDir;      // unit, XZ
        public float rampStart, rampEnd, rampHalfWidth;
    }
    private readonly List<Plateau> _plateaus = new List<Plateau>();

    [Header("Relief: what grows where")]
    [Tooltip("Height above the terrain origin (m) where the forest starts thinning: the tree line.")]
    public float uplandStart = 40f;
    [Tooltip("Height (m) at which the thinning is complete.")]
    public float uplandFull = 80f;
    [Tooltip("How far the forest density noise is pushed down on full upland. Measured on a copy of the generator: 0.14 takes the high ground from ~30-50% forest to ~11-19% (groves on open moor) and leaves the valleys as they were; 0.22 strips it almost bare.")]
    [Range(0f, 0.5f)] public float uplandForestThinning = 0.14f;

    // 0 in the valleys, 1 on the high ground. Unlike ReliefNorm this is the
    // REAL height: the snow line follows the land's own shape, the tree line
    // follows altitude.
    private float Upland01(float metresAboveOrigin) => Mathf.InverseLerp(uplandStart, uplandFull, metresAboveOrigin);

    // 0 nowhere near a plateau, 1 on its flat top, 2 on its ramp.
    private int PlateauZoneAt(float wx, float wz)
    {
        for (int i = 0; i < _plateaus.Count; i++)
        {
            Plateau p = _plateaus[i];
            float dx = wx - p.centre.x, dz = wz - p.centre.y;
            float along = dx * p.rampDir.x + dz * p.rampDir.y;
            if (along > p.rampStart - 2f && along < p.rampEnd)
            {
                float across = Mathf.Abs(-dx * p.rampDir.y + dz * p.rampDir.x);
                if (across < p.rampHalfWidth + 2f) return 2;
            }
            if (dx * dx + dz * dz < p.radius * p.radius * 0.72f) return 1;   // inside ~0.85 r: clear of the ragged rim
        }
        return 0;
    }

    // The terrain's real height range. Everything that converts metres to a
    // heightmap value or back must use this, not `depth`.
    private float HeightRange => terrain != null && terrain.terrainData != null ? terrain.terrainData.size.y : depth;

    private void ResetReliefProfile(bool regionMission)
    {
        _highlandMul = regionMission ? 1f : 0f;
        _plateauTarget = regionMission ? plateausPerRegion : 0;
    }

    // Headroom above `depth` the heightmap needs for the lift.
    private float ReliefHeadroom()
    {
        float h = Mathf.Max(0f, highlandHeight * _highlandMul);
        if (_plateauTarget > 0) h += plateauRise.y + 6f;
        return h;
    }

    // The noise value above which the map is highland, chosen so a fixed
    // share of the playable area is highland whatever the seed.
    private float HighlandThreshold()
    {
        if (_highlandMul <= 0f) return 2f;
        var vals = new List<float>(2400);
        const int G = 56;
        for (int i = 0; i < G; i++)
        {
            for (int j = 0; j < G; j++)
            {
                float u = (i + 0.5f) / G, v = (j + 0.5f) / G;
                float c = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                if (c > 0.75f) continue;
                vals.Add(HighlandNoise(u, v));
            }
        }
        if (vals.Count == 0) return 2f;
        vals.Sort();
        int k = Mathf.Clamp(Mathf.RoundToInt((1f - highlandShare) * (vals.Count - 1)), 0, vals.Count - 1);
        return vals[k];
    }

    private float HighlandNoise(float u, float v)
    {
        return Mathf.PerlinNoise(u * highlandScale + offsetX * 0.21f + 5.3f, v * highlandScale + offsetZ * 0.21f + 2.9f);
    }

    // Metres of lift at a heightmap point (u, v in 0..1), c = distance from the
    // centre as a fraction of half the map.
    private float HighlandLift(float u, float v, float c, float threshold)
    {
        if (_highlandMul <= 0f) return 0f;
        float m = HighlandNoise(u, v);
        float mask = Mathf.SmoothStep(0f, 1f, (m - threshold) / Mathf.Max(0.01f, highlandFlank) + 0.5f);
        float valley = Mathf.SmoothStep(0f, 1f, (c - highlandValleyRadius) / 0.25f);
        return highlandHeight * _highlandMul * mask * valley;
    }

    private float ReliefLiftAt01(float u, float v)
    {
        if (_reliefLift == null) return 0f;
        int res = _reliefLift.GetLength(0);
        int col = Mathf.Clamp(Mathf.RoundToInt(u * (res - 1)), 0, res - 1);
        int row = Mathf.Clamp(Mathf.RoundToInt(v * (res - 1)), 0, res - 1);
        return _reliefLift[row, col];
    }

    // Height as a fraction of `depth`, the way the paint and scatter rules
    // understand it: the lift taken back off, so snow, rock bands and mist
    // follow the land's own shape. Never pushed into the shoreline band by
    // that: lifted ground that is well above the water stays above it.
    private float ReliefNorm(float metresAboveOrigin, float u, float v)
    {
        float actual = metresAboveOrigin / depth;
        float lift = ReliefLiftAt01(u, v);
        if (lift <= 0f) return actual;
        float baseN = (metresAboveOrigin - lift) / depth;
        return Mathf.Max(baseN, Mathf.Min(actual, waterLevel + 0.05f));
    }

    // ---------------------------------------------------------------- plateaus

    private IEnumerator RaisePlateausRoutine()
    {
        _plateaus.Clear();
        if (_plateauTarget <= 0 || terrain == null) yield break;

        TerrainData td = terrain.terrainData;
        int res = td.heightmapResolution;
        float w = td.size.x, l = td.size.z, range = td.size.y;
        Vector3 tPos = transform.position;
        float[,] h = td.GetHeights(0, 0, res, res);
        if (_reliefLift == null || _reliefLift.GetLength(0) != res) _reliefLift = new float[res, res];

        // Its own random stream: placing plateaus must not shift the numbers
        // every later phase draws from the shared one.
        var rng = new System.Random(Mathf.RoundToInt(offsetX * 131f) ^ Mathf.RoundToInt(offsetZ * 977f) ^ 0x5A17);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        float GroundM(float wx, float wz)
        {
            int col = Mathf.Clamp(Mathf.RoundToInt((wx - tPos.x) / w * (res - 1)), 0, res - 1);
            int row = Mathf.Clamp(Mathf.RoundToInt((wz - tPos.z) / l * (res - 1)), 0, res - 1);
            return h[row, col] * range;
        }

        float waterM = depth * waterLevel;
        Vector2 mid = new Vector2(tPos.x + w * 0.5f, tPos.z + l * 0.5f);
        float half = Mathf.Min(w, l) * 0.5f;

        // Candidate centres: a ring between the valley and the border, on
        // ground gentle enough that a flat top sits on it rather than across a
        // ridge.
        var cands = new List<Vector2>();
        for (float x = 30f; x < w; x += 28f)
        {
            for (float z = 30f; z < l; z += 28f)
            {
                Vector2 p = new Vector2(tPos.x + x, tPos.z + z);
                float c = Vector2.Distance(p, mid) / half;
                if (c < 0.30f || c > 0.66f) continue;
                cands.Add(p);
            }
        }
        for (int i = cands.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = cands[i]; cands[i] = cands[j]; cands[j] = t; }

        int made = 0;
        float started = Time.realtimeSinceStartup;
        foreach (Vector2 p in cands)
        {
            if (made >= _plateauTarget) break;
            float radius = R(plateauRadius.x, plateauRadius.y);
            float rise = R(plateauRise.x, plateauRise.y);
            float reach = radius + rise + 10f;              // the walls; the ramp is checked as it is chosen

            if (InBorderBand(p.x, p.y) || InBorderBand(p.x + reach, p.y) || InBorderBand(p.x - reach, p.y)
                || InBorderBand(p.x, p.y + reach) || InBorderBand(p.x, p.y - reach)) continue;
            if (InLocationTerritory(p.x, p.y, reach + 30f)) continue;
            if (InAnyLocationCircle(p.x, p.y, reach + 30f)) continue;
            bool tooClose = false;
            foreach (Plateau q in _plateaus)
                if (Vector2.Distance(p, q.centre) < 320f) { tooClose = true; break; }
            if (tooClose) continue;

            // Ground under the top: gentle, dry.
            float gMin = float.MaxValue, gMax = float.MinValue;
            var ring = new List<float>(17);
            ring.Add(GroundM(p.x, p.y));
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI * 2f / 16f;
                float rr = (k & 1) == 0 ? radius : radius * 0.55f;
                ring.Add(GroundM(p.x + Mathf.Cos(a) * rr, p.y + Mathf.Sin(a) * rr));
            }
            foreach (float g in ring) { gMin = Mathf.Min(gMin, g); gMax = Mathf.Max(gMax, g); }
            if (gMin < waterM + 2f) continue;
            if (gMax - gMin > 12f) continue;
            ring.Sort();
            float median = ring[ring.Count / 2];
            float top = Mathf.Max(median + rise, gMax + 5f);
            if (top > range - 1f) continue;

            float ragX = (float)rng.NextDouble() * 50f, ragZ = (float)rng.NextDouble() * 50f;
            if (!ChooseRamp(p, radius, ragX, ragZ, top, mid, waterM, GroundM, out float rampYaw, out float rampLen)) continue;

            RaisePlateau(h, res, td, tPos, p, radius, ragX, ragZ, top, top - median, rampYaw, rampLen);
            float rampStart = RimAt(radius, rampYaw, ragX, ragZ);
            _plateaus.Add(new Plateau
            {
                centre = p, radius = radius, topY = tPos.y + top,
                rampDir = new Vector2(Mathf.Cos(rampYaw), Mathf.Sin(rampYaw)),
                rampStart = rampStart, rampEnd = rampStart + rampLen + 3f,
                rampHalfWidth = Mathf.Max(3f, plateauRampWidth * 0.5f),
            });
            made++;

            if (Time.realtimeSinceStartup - started > MAX_FRAME_TIME) { yield return null; started = Time.realtimeSinceStartup; }
        }

        if (made > 0)
        {
            td.SetHeights(0, 0, h);
            Debug.Log($"[WorldGenerator] Plateaus: {made} raised.");
        }
    }

    // A ragged rim, not a drawn circle.
    private static float RimAt(float radius, float ang, float ragX, float ragZ)
    {
        float rag = Mathf.PerlinNoise(Mathf.Cos(ang) * 1.7f + ragX, Mathf.Sin(ang) * 1.7f + ragZ) - 0.5f;
        return radius * (1f + 0.22f * rag);
    }

    // ==== WHICH WAY THE RAMP FACES ====
    //
    // A ramp at a fixed grade is as long as the drop it has to cover, and the
    // ground round a plateau is not level: facing downhill it can need three
    // times the length it needs facing across the slope. So each of sixteen
    // directions is walked out from the rim until the ramp meets the ground,
    // and the shortest wins — nudged towards the middle of the map, where the
    // roads and the fighting are. None short enough: no plateau here.
    private bool ChooseRamp(Vector2 centre, float radius, float ragX, float ragZ, float top, Vector2 mapMid, float waterM,
                            System.Func<float, float, float> groundM, out float bestYaw, out float bestLen)
    {
        float tanRamp = Mathf.Tan(plateauRampSlope * Mathf.Deg2Rad);
        float toMid = Mathf.Atan2(mapMid.y - centre.y, mapMid.x - centre.x);
        bestYaw = toMid; bestLen = float.MaxValue;
        float bestScore = float.MaxValue;

        for (int k = 0; k < 16; k++)
        {
            float yaw = k * Mathf.PI * 2f / 16f;
            float cx = Mathf.Cos(yaw), cz = Mathf.Sin(yaw);
            float rim = RimAt(radius, yaw, ragX, ragZ);
            float len = -1f;
            for (float d = 0f; d <= plateauMaxRamp; d += 3f)
            {
                float wx = centre.x + cx * (rim + d), wz = centre.y + cz * (rim + d);
                if (InBorderBand(wx, wz) || InLocationTerritory(wx, wz, 10f) || InAnyLocationCircle(wx, wz, 10f)) break;
                float g = groundM(wx, wz);
                if (g >= top - d * tanRamp - 0.5f)
                {
                    if (g > waterM + 1f) len = d;
                    break;
                }
            }
            if (len < 0f) continue;

            float off = Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, toMid * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
            float score = len + off * 25f;
            if (score < bestScore) { bestScore = score; bestYaw = yaw; bestLen = len; }
        }
        return bestLen <= plateauMaxRamp;
    }

    private void RaisePlateau(float[,] h, int res, TerrainData td, Vector3 tPos, Vector2 centre,
                              float radius, float ragX, float ragZ, float topM, float riseM, float rampYaw, float rampLen)
    {
        float w = td.size.x, l = td.size.z, range = td.size.y;
        float tanSkirt = Mathf.Tan(plateauSkirtAngle * Mathf.Deg2Rad);
        // Fixed grades, not smoothsteps: the wall is its angle and the ramp
        // its angle wherever the ground under them happens to be. The hill is
        // the union of two shapes — a wall round the ragged rim, and a
        // straight ramp of constant width with walls of its own down its
        // sides. A ramp cut as a wedge of the cone was 15 degrees along its
        // crest and 50-60 across it: a knife edge nobody could stand on.
        //
        // The wall is a cliff over a scree skirt, the way a real mesa stands:
        // a single 50-degree cone read as a cut-off pyramid. The cliff's height
        // wanders round the rim so no two faces match.
        float tanWall = Mathf.Tan(plateauWallAngle * Mathf.Deg2Rad);
        float tanRamp = Mathf.Tan(plateauRampSlope * Mathf.Deg2Rad);
        float rx = Mathf.Cos(rampYaw), rz = Mathf.Sin(rampYaw);
        float rampStart = RimAt(radius, rampYaw, ragX, ragZ);
        float rampEnd = rampStart + rampLen + 3f;
        float halfWidth = Mathf.Max(3f, plateauRampWidth * 0.5f);

        // Far enough for the ramp, and for a skirt that may have 20 m more to
        // fall than the plateau's own rise where the ground dips away.
        float cliffMax = riseM * plateauCliffShare * 1.33f;
        float wallReach = cliffMax / tanWall + Mathf.Max(0f, riseM + 20f - cliffMax) / tanSkirt + 2f;
        float reach = radius * 1.12f + Mathf.Max(rampLen + 6f + halfWidth + wallReach * 0.5f, wallReach);
        int c0 = Mathf.Clamp(Mathf.FloorToInt((centre.x - reach - tPos.x) / w * (res - 1)), 0, res - 1);
        int c1 = Mathf.Clamp(Mathf.CeilToInt((centre.x + reach - tPos.x) / w * (res - 1)), 0, res - 1);
        int r0 = Mathf.Clamp(Mathf.FloorToInt((centre.y - reach - tPos.z) / l * (res - 1)), 0, res - 1);
        int r1 = Mathf.Clamp(Mathf.CeilToInt((centre.y + reach - tPos.z) / l * (res - 1)), 0, res - 1);

        for (int row = r0; row <= r1; row++)
        {
            float wz = tPos.z + (float)row / (res - 1) * l;
            for (int col = c0; col <= c1; col++)
            {
                float wx = tPos.x + (float)col / (res - 1) * w;
                float dx = wx - centre.x, dz = wz - centre.y;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);

                float ang = Mathf.Atan2(dz, dx);
                float rim = RimAt(radius, ang, ragX, ragZ);
                float cliffH = CliffHeight(riseM, ang, ragX, ragZ);
                float shaped = dist <= rim ? topM : topM - WallDrop(dist - rim, cliffH, tanWall, tanSkirt);

                float along = dx * rx + dz * rz;
                if (along > 0f && along <= rampEnd)
                {
                    float across = Mathf.Abs(-dx * rz + dz * rx);
                    float ramp = topM - Mathf.Max(0f, along - rampStart) * tanRamp
                                      - WallDrop(Mathf.Max(0f, across - halfWidth), cliffH, tanWall, tanSkirt);
                    if (ramp > shaped) shaped = ramp;
                }

                float cur = h[row, col] * range;
                if (shaped <= cur) continue;           // only ever raise: uphill ground stays

                h[row, col] = Mathf.Clamp01(shaped / range);
                _reliefLift[row, col] += shaped - cur;
            }
        }
    }

    private float CliffHeight(float riseM, float ang, float ragX, float ragZ)
    {
        float wander = Mathf.PerlinNoise(Mathf.Cos(ang) * 3.1f + ragZ, Mathf.Sin(ang) * 3.1f + ragX) - 0.5f;
        return Mathf.Max(2f, riseM * plateauCliffShare * (1f + 0.66f * wander));
    }

    // How far below the rim the wall is, d metres out from it.
    private static float WallDrop(float d, float cliffH, float tanCliff, float tanSkirt)
    {
        float dCliff = cliffH / tanCliff;
        return d <= dCliff ? d * tanCliff : cliffH + (d - dCliff) * tanSkirt;
    }

    // The rock tint for a point, by the same rule the scatter uses: autumn
    // where it is warm, snow where it is cold or the whole region is winter,
    // forest grey otherwise. The river-bank and waterfall stones only knew the
    // first and last of those, so a winter river ran between green-grey rocks.
    private Color RockTintAt(float worldX, float worldZ)
    {
        if (terrain == null) return forestRockColor;
        TerrainData td = terrain.terrainData;
        float temp = GetTemperature((worldX - transform.position.x) / td.size.x, (worldZ - transform.position.z) / td.size.z);
        if (temp >= 0.65f) return desertRockColor;
        if (temp <= 0.35f || IsWinterRegion) return snowRockColor;
        return forestRockColor;
    }

    // ==== SOMETHING TO CLIMB UP FOR ====
    //
    // A flat empty top is a plateau nobody has a reason to climb. High ground
    // is where people set up stones, so each top that nothing else has claimed
    // (no POI, totem or location — those sit in forbiddenZones and the
    // location lists) gets a rune stone ringed by small stones. Ruin prefabs
    // the generator already scatters, keeping their authored material as the
    // scatter does.
    private IEnumerator DressPlateauTopsRoutine()
    {
        if (_plateaus.Count == 0 || ruinPrefabs == null || ruinPrefabs.Length == 0 || terrain == null) yield break;

        var rune = new List<GameObject>();
        var small = new List<GameObject>();
        foreach (GameObject g in ruinPrefabs)
        {
            if (g == null) continue;
            if (g.name.IndexOf("RuneRock", System.StringComparison.OrdinalIgnoreCase) >= 0) rune.Add(g);
            else if (g.name.IndexOf("StoneSmall", System.StringComparison.OrdinalIgnoreCase) >= 0) small.Add(g);
        }
        if (rune.Count == 0) yield break;

        TerrainData td = terrain.terrainData;
        Vector3 tPos = transform.position;
        Transform container = new GameObject("PlateauTops").transform;
        container.SetParent(transform);
        int dressed = 0;

        foreach (Plateau p in _plateaus)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float a = GetRandomRange(0f, Mathf.PI * 2f);
                float r = GetRandomRange(0f, p.radius * 0.45f);
                float x = p.centre.x + Mathf.Cos(a) * r, z = p.centre.y + Mathf.Sin(a) * r;
                float u = (x - tPos.x) / td.size.x, v = (z - tPos.z) / td.size.z;
                if (td.GetSteepness(u, v) > 8f) continue;
                if (NearForbiddenXZ(x, z, 16f) || InAnyLocationCircle(x, z, 6f) || InLocationTerritory(x, z, 4f)) continue;
                Vector3 pos = new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + tPos.y, z);
                if (!IsPositionClear(pos, 3f)) continue;

                GameObject stonePrefab = rune[GetRandomRangeInt(0, rune.Count)];
                GameObject stone = Instantiate(stonePrefab, pos - Vector3.up * 0.2f,
                    UprightYaw(stonePrefab, GetRandomRange(0f, 360f)), container);
                stone.transform.localScale *= GetRandomRange(1.0f, 1.35f);

                if (small.Count > 0)
                {
                    int ring = GetRandomRangeInt(5, 8);
                    float ringR = GetRandomRange(3.5f, 5f);
                    float phase = GetRandomRange(0f, Mathf.PI * 2f);
                    for (int i = 0; i < ring; i++)
                    {
                        float ang = phase + i * Mathf.PI * 2f / ring + GetRandomRange(-0.15f, 0.15f);
                        Vector3 sp = pos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * ringR;
                        sp.y = terrain.SampleHeight(sp) + tPos.y - 0.1f;
                        GameObject sPrefab = small[GetRandomRangeInt(0, small.Count)];
                        GameObject s = Instantiate(sPrefab, sp, UprightYaw(sPrefab, GetRandomRange(0f, 360f)), container);
                        s.transform.localScale *= GetRandomRange(0.8f, 1.2f);
                    }
                }

                // Keep later placements (and the slope pass, already done) off it.
                forbiddenZones.Add(pos);
                dressed++;
                break;
            }
            yield return null;
        }
        if (dressed > 0) Debug.Log($"[WorldGenerator] Plateau tops: {dressed} standing stones.");
    }
}
