using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ==== A CASTLE IS A RECTANGLE, AND IT HAS TO BE PLANNED BEFORE THE RIVERS ====
//
// Region 24's castle (Location_Castle, SelfContainedLocation.raiseHill) is
// 296 x 418 m, on a 1200 m map. The ordinary placement path treats every
// location as a CIRCLE sized off its box's half-diagonal — 261 m here — and a
// raised one then adds its 90 m slope to the exclusion. That is a disc 700 m
// across in the middle of the map where no tree, bush, rock, grass, point of
// interest or event may stand, which is the "nothing generates around the
// castle" report. Worse:
//
//   * the disc is centred on the prefab's PIVOT, while the castle's footprint
//     centre sits 68 m away from it — so the far corner of the castle (320 m
//     from the pivot) ran off the plateau and down the slope;
//   * the spot search wants a 520 m disc that is flat within 12 m and clear of
//     every river, which almost never exists, so the castle fell back to "the
//     highest dry spot" and its plateau was raised straight across a river;
//   * every road converged on the pivot — inside the keep — and carved its way
//     there through the walls; dead-end roads and extraction carts (which look
//     for flat ground, and the plateau is the flattest ground there is) were
//     dropped inside the town.
//
// So a raised location is now handled as what it is:
//   1. Its site is chosen right after the heightmap, BEFORE rivers: the box,
//      at one of twelve headings, wherever the ground under it is most even
//      and dry and the whole hill fits inside the map. Rivers then flow round
//      the hill instead of under it.
//   2. The plateau is the box itself (plus a walkway margin), and the slope
//      runs out from the box's edge — a rectangle with rounded corners, not a
//      disc.
//   3. Trees, bushes, rocks and grass are kept off the castle itself, and only
//      off the castle: the slope is wooded like any other hillside. Things that
//      level their own ground (points of interest, events, reliquaries, carts,
//      the player's arrival point) stay off the whole hill, as before.
//   4. Roads arrive at the castle's edge on the side facing the open map, and
//      route AROUND the castle rather than through it.
//
// Only locations with raiseHill take this path; the other 23 regions place
// exactly as they did.
public partial class WorldGenerator
{
    // A placed location's footprint as an oriented rectangle.
    private struct LocationRect
    {
        public float cx, cz;     // world XZ of the footprint centre
        public float hx, hz;     // half extents along the location's own X and Z
        public float cos, sin;   // of the location's yaw
        public float margin;     // vegetation-free band outside the walls
        public float slope;      // the hill's skirt beyond the footprint
    }

    private readonly List<LocationRect> _locationRects = new List<LocationRect>();

    // The planned site (step 1), consumed when the location is placed.
    private bool _raisedSitePlanned;
    private GameObject _raisedSitePrefab;
    private LocationRect _raisedSite;
    private float _raisedSiteYaw;

    // Where roads converge for a raised location (step 4).
    private bool _haveRoadHub;
    private Vector3 _roadHub;

    // Cells the road search must not enter (inside a castle). Built per road
    // pass; null when nothing is blocked.
    private bool[] _navBlocked;

    // Walkway left level around the walls before the slope starts, so the
    // outermost trees and towers do not stand on the shoulder of the hill.
    private const float RaisedPadMargin = 10f;

    private void ResetRaisedSite()
    {
        _locationRects.Clear();
        _raisedSitePlanned = false;
        _raisedSitePrefab = null;
        _haveRoadHub = false;
        _navBlocked = null;
    }

    // ---------------------------------------------------------------- geometry

    // How far (m, in XZ) a point lies outside the rectangle; 0 inside it.
    private static float OutsideDistance(in LocationRect r, float x, float z)
    {
        float dx = x - r.cx, dz = z - r.cz;
        // World -> the location's own axes. Unity's yaw maps local (lx, lz) to
        // world (lx*c + lz*s, -lx*s + lz*c); this is the inverse.
        float lx = dx * r.cos - dz * r.sin;
        float lz = dx * r.sin + dz * r.cos;
        float ox = Mathf.Abs(lx) - r.hx;
        float oz = Mathf.Abs(lz) - r.hz;
        if (ox <= 0f && oz <= 0f) return 0f;
        ox = Mathf.Max(ox, 0f);
        oz = Mathf.Max(oz, 0f);
        return Mathf.Sqrt(ox * ox + oz * oz);
    }

    // Local (location axes) -> world XZ offset.
    private static Vector2 RotateLocalXZ(float lx, float lz, float cos, float sin)
        => new Vector2(lx * cos + lz * sin, -lx * sin + lz * cos);

    // Inside a location's walls (plus its own margin and `extra`).
    private bool InLocationRect(float x, float z, float extra)
    {
        for (int i = 0; i < _locationRects.Count; i++)
        {
            LocationRect r = _locationRects[i];
            if (OutsideDistance(r, x, z) <= r.margin + extra) return true;
        }
        return false;
    }

    // On a location's hill: the footprint and its whole slope (plus `extra`).
    private bool InLocationTerritory(float x, float z, float extra)
    {
        for (int i = 0; i < _locationRects.Count; i++)
        {
            LocationRect r = _locationRects[i];
            if (OutsideDistance(r, x, z) <= r.slope + extra) return true;
        }
        return false;
    }

    // ------------------------------------------------------------ 1. planning

    private static bool TryRaisedFootprint(GameObject prefab, out SelfContainedLocation sc, out BoxCollider box)
    {
        sc = prefab != null ? prefab.GetComponent<SelfContainedLocation>() : null;
        box = prefab != null ? prefab.GetComponent<BoxCollider>() : null;
        return sc != null && sc.raiseHill && box != null;
    }

    private IEnumerator PlanRaisedLocationSiteRoutine()
    {
        _raisedSitePlanned = false;

        RegionData region = null;
        if (GameManager.Instance != null && GameManager.Instance.currentRegion != null)
            region = GameManager.Instance.currentRegion;
        else if (MissionInitializer.PendingMissionRegion != null)
            region = MissionInitializer.PendingMissionRegion;
        GameObject prefab = region != null ? region.regionTotemPrefab : null;
        if (!TryRaisedFootprint(prefab, out SelfContainedLocation sc, out BoxCollider box)) yield break;

        TerrainData td = terrain.terrainData;
        float w = td.size.x, l = td.size.z;
        Vector3 tPos = transform.position;
        float waterY = tPos.y + depth * waterLevel;

        Vector3 s = prefab.transform.localScale;
        float hx = Mathf.Abs(box.size.x * s.x) * 0.5f + RaisedPadMargin;
        float hz = Mathf.Abs(box.size.z * s.z) * 0.5f + RaisedPadMargin;
        float slope = Mathf.Max(sc.hillSlopeLength, sc.hillHeight * 2.5f);
        float edge = Mathf.Max(30f, _borderBand + 15f);

        float bestScore = float.MaxValue;
        float bestYaw = 0f;
        Vector2 bestCentre = new Vector2(tPos.x + w * 0.5f, tPos.z + l * 0.5f);
        float started = Time.realtimeSinceStartup;

        // Two passes: the second drops the border-band margin, for a map whose
        // mountains leave no room for the hill. Never needed on the shipped map,
        // but a castle in the wrong place beats no castle.
        for (int pass = 0; pass < 2 && bestScore == float.MaxValue; pass++)
        {
            float margin = pass == 0 ? edge : 10f;
            for (int yi = 0; yi < 12; yi++)
            {
                float yaw = yi * 30f;
                float c = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
                float reachX = Mathf.Abs(hx * c) + Mathf.Abs(hz * sn) + slope;
                float reachZ = Mathf.Abs(hx * sn) + Mathf.Abs(hz * c) + slope;
                if (2f * (reachX + margin) > w || 2f * (reachZ + margin) > l) continue;

                for (float x = margin + reachX; x <= w - margin - reachX; x += 24f)
                {
                    for (float z = margin + reachZ; z <= l - margin - reachZ; z += 24f)
                    {
                        float score = ScoreRaisedSite(tPos.x + x, tPos.z + z, hx, hz, c, sn, slope, waterY, w, l);
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestYaw = yaw;
                            bestCentre = new Vector2(tPos.x + x, tPos.z + z);
                        }
                    }
                    if (Time.realtimeSinceStartup - started > MAX_FRAME_TIME) { yield return null; started = Time.realtimeSinceStartup; }
                }
            }
        }

        _raisedSitePrefab = prefab;
        _raisedSiteYaw = bestYaw;
        _raisedSite = new LocationRect
        {
            cx = bestCentre.x, cz = bestCentre.y, hx = hx, hz = hz,
            cos = Mathf.Cos(bestYaw * Mathf.Deg2Rad), sin = Mathf.Sin(bestYaw * Mathf.Deg2Rad),
            margin = sc.margin, slope = slope
        };
        _raisedSitePlanned = true;
        // Registered now, so the rivers that come next already flow round it.
        _locationRects.Add(_raisedSite);
        Debug.Log($"[WorldGenerator] Planned '{prefab.name}' at ({bestCentre.x:0},{bestCentre.y:0}), heading {bestYaw:0}°, " +
                  $"footprint {hx * 2f:0} x {hz * 2f:0} m + {slope:0} m slope (score {bestScore:0.0}).");
    }

    // Lower is better. The ground under the walls should be even and dry; the
    // slope should not run into the sea; a site nearer the middle of the map
    // leaves roads room to arrive from every side.
    private float ScoreRaisedSite(float cx, float cz, float hx, float hz, float c, float sn, float slope,
                                  float waterY, float w, float l)
    {
        float minH = float.MaxValue, maxH = float.MinValue, sum = 0f;
        int n = 0, wet = 0;
        const int NX = 8, NZ = 10;
        for (int i = 0; i <= NX; i++)
        {
            for (int j = 0; j <= NZ; j++)
            {
                float lx = Mathf.Lerp(-hx, hx, i / (float)NX);
                float lz = Mathf.Lerp(-hz, hz, j / (float)NZ);
                Vector2 o = RotateLocalXZ(lx, lz, c, sn);
                float h = terrain.SampleHeight(new Vector3(cx + o.x, 0f, cz + o.y)) + transform.position.y;
                if (h < minH) minH = h;
                if (h > maxH) maxH = h;
                if (h < waterY + 1f) wet++;
                sum += h; n++;
            }
        }

        // The rim of the slope: a hill that runs down into a lake is fine, one
        // whose whole skirt is under water is a castle on an island.
        int rimWet = 0;
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.PI * 2f / 16f;
            float lx = Mathf.Cos(a) * (hx + slope), lz = Mathf.Sin(a) * (hz + slope);
            Vector2 o = RotateLocalXZ(lx, lz, c, sn);
            float h = terrain.SampleHeight(new Vector3(cx + o.x, 0f, cz + o.y)) + transform.position.y;
            if (h < waterY + 0.5f) rimWet++;
        }

        float centreX = transform.position.x + w * 0.5f, centreZ = transform.position.z + l * 0.5f;
        float fromCentre = new Vector2(cx - centreX, cz - centreZ).magnitude;
        return (maxH - minH) + wet * 40f + rimWet * 6f + fromCentre * 0.015f;
    }

    // ----------------------------------------------------------- 2. placement

    // Flattens the plateau as the footprint rectangle and runs the slope out
    // from its edge: a rounded rectangle, matching the castle, not a disc.
    private void FlattenTerrainRect(in LocationRect r, float falloff, float targetWorldY)
    {
        TerrainData td = terrain.terrainData;
        int res = td.heightmapResolution;
        float w = td.size.x, l = td.size.z;
        Vector3 tPos = transform.position;
        float mPerCellX = w / (res - 1), mPerCellZ = l / (res - 1);

        float reachX = Mathf.Abs(r.hx * r.cos) + Mathf.Abs(r.hz * r.sin) + falloff;
        float reachZ = Mathf.Abs(r.hx * r.sin) + Mathf.Abs(r.hz * r.cos) + falloff;
        int x0 = Mathf.Clamp(Mathf.FloorToInt((r.cx - reachX - tPos.x) / mPerCellX), 0, res - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((r.cx + reachX - tPos.x) / mPerCellX), 0, res - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((r.cz - reachZ - tPos.z) / mPerCellZ), 0, res - 1);
        int z1 = Mathf.Clamp(Mathf.CeilToInt((r.cz + reachZ - tPos.z) / mPerCellZ), 0, res - 1);
        int width = x1 - x0 + 1, height = z1 - z0 + 1;
        if (width <= 0 || height <= 0) return;

        float[,] heights = td.GetHeights(x0, z0, width, height);
        float target = (targetWorldY - tPos.y) / td.size.y;
        for (int y = 0; y < height; y++)
        {
            float wz = tPos.z + (z0 + y) * mPerCellZ;
            for (int x = 0; x < width; x++)
            {
                float wx = tPos.x + (x0 + x) * mPerCellX;
                float d = OutsideDistance(r, wx, wz);
                if (d <= 0f) heights[y, x] = target;
                else if (d < falloff)
                {
                    float t = d / falloff;
                    t = t * t * (3f - 2f * t);
                    heights[y, x] = Mathf.Lerp(target, heights[y, x], t);
                }
            }
        }
        td.SetHeights(x0, z0, heights);
    }

    // The raised-location counterpart of the tail of SpawnRegionTotemRoutine.
    private IEnumerator PlaceRaisedLocationRoutine(GameObject prefab, SelfContainedLocation sc, BoxCollider box, float yOffset)
    {
        LocationRect r = _raisedSite;
        float waterY = transform.position.y + depth * waterLevel;

        // Plateau height: the ground under the walls on average, raised by the
        // hill. Average, not the centre sample — the castle is 400 m long and
        // one point says little about it.
        float sum = 0f; int n = 0;
        for (int i = 0; i <= 6; i++)
        {
            for (int j = 0; j <= 8; j++)
            {
                Vector2 o = RotateLocalXZ(Mathf.Lerp(-r.hx, r.hx, i / 6f), Mathf.Lerp(-r.hz, r.hz, j / 8f), r.cos, r.sin);
                sum += terrain.SampleHeight(new Vector3(r.cx + o.x, 0f, r.cz + o.y)) + transform.position.y;
                n++;
            }
        }
        float ground = Mathf.Max(sum / Mathf.Max(1, n), waterY + 4f);
        float ceilingY = transform.position.y + terrain.terrainData.size.y * 0.92f;
        float padY = Mathf.Min(ground + sc.hillHeight, ceilingY);

        FlattenTerrainRect(r, r.slope, padY);
        terrain.Flush();
        TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
        if (tc != null) { tc.enabled = false; tc.enabled = true; }
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        // Pivot from the footprint centre: the box centre is offset from the
        // prefab's pivot (by 68 m on the castle), and the plateau was planned
        // around the box.
        Quaternion rot = Quaternion.Euler(0f, _raisedSiteYaw, 0f) * prefab.transform.rotation;
        Vector3 s = prefab.transform.localScale;
        Vector3 boxCentre = rot * Vector3.Scale(box.center, s);
        float groundAfter = terrain.SampleHeight(new Vector3(r.cx, 0f, r.cz)) + transform.position.y;
        float bottom = (box.center.y - box.size.y * 0.5f) * s.y;
        Vector3 pivot = new Vector3(r.cx - boxCentre.x, groundAfter - bottom + yOffset, r.cz - boxCentre.z);

        GameObject camp = Instantiate(prefab, pivot, rot);
        camp.transform.SetParent(transform);
        // Same grounding as the ordinary path for a location without ground of
        // its own; its LocationGroundSnapper fine-tunes once the world is done.
        // With ground of its own it is grounded by its box, as before.
        bool ownGround = HasOwnGround(camp, sc);
        if (!ownGround) SnapInstanceToGround(camp, groundAfter + yOffset);
        else if (sc.cutTerrainHole) CutHoleForLocation(camp, sc, box, Mathf.Max(r.hx, r.hz));

        spawnedTotemPos = camp.transform.position;
        _regionLocation = camp;
        forbiddenZones.Add(spawnedTotemPos);

        // Roads arrive at the castle's edge on the side that faces the middle
        // of the map — where most of the map, and so most road targets, are.
        Vector2 toCentre = new Vector2(transform.position.x + terrain.terrainData.size.x * 0.5f - r.cx,
                                       transform.position.z + terrain.terrainData.size.z * 0.5f - r.cz);
        float lxC = toCentre.x * r.cos - toCentre.y * r.sin;
        float lzC = toCentre.x * r.sin + toCentre.y * r.cos;
        // Pick the side by direction relative to the rectangle's proportions,
        // so a centre that sits off the long side picks the long side.
        bool useX = Mathf.Abs(lxC) / r.hx > Mathf.Abs(lzC) / r.hz;
        float out_ = 8f;
        float hubLX = useX ? Mathf.Sign(lxC == 0f ? 1f : lxC) * (r.hx + out_) : 0f;
        float hubLZ = useX ? 0f : Mathf.Sign(lzC == 0f ? 1f : lzC) * (r.hz + out_);
        Vector2 hubO = RotateLocalXZ(hubLX, hubLZ, r.cos, r.sin);
        Vector3 hub = new Vector3(r.cx + hubO.x, 0f, r.cz + hubO.y);
        hub.y = terrain.SampleHeight(hub) + transform.position.y;
        _roadHub = hub;
        _haveRoadHub = true;
        roadTargets.Add(hub);

        Debug.Log($"[WorldGenerator] Raised '{prefab.name}': plateau at {padY:0.0} m (ground {ground:0.0} + {sc.hillHeight:0}), " +
                  $"roads arrive at ({hub.x:0},{hub.z:0}).");
    }

    // ----------------------------------------------------------- 4. road grid

    // Marks the road-grid cells inside a castle as closed, so roads go round
    // it. The hub sits outside the walls, so every road still has a way in.
    private void BuildRoadBlockMask(int gridW, int gridL, float cellSize)
    {
        _navBlocked = null;
        if (_locationRects.Count == 0) return;
        _navBlocked = new bool[gridW * gridL];
        for (int x = 0; x < gridW; x++)
        {
            float wx = transform.position.x + x * cellSize;
            for (int z = 0; z < gridL; z++)
            {
                float wz = transform.position.z + z * cellSize;
                if (InLocationRect(wx, wz, 0f)) _navBlocked[x * gridL + z] = true;
            }
        }
    }

    // ------------------------------------------------------------ 3. grass

    // Fades the grass to nothing over the castle and its margin, back to full
    // over `fade` metres outside it. Writes into the same keep map the circle
    // exclusions use.
    private void ApplyLocationRectsToDetailKeep(float[,] keep, int dRes, TerrainData td)
    {
        if (_locationRects.Count == 0 || keep == null) return;
        const float fade = 12f;
        Vector3 tPos = terrain.transform.position;
        float mX = td.size.x / dRes, mZ = td.size.z / dRes;
        for (int i = 0; i < _locationRects.Count; i++)
        {
            LocationRect r = _locationRects[i];
            float reachX = Mathf.Abs(r.hx * r.cos) + Mathf.Abs(r.hz * r.sin) + r.margin + fade;
            float reachZ = Mathf.Abs(r.hx * r.sin) + Mathf.Abs(r.hz * r.cos) + r.margin + fade;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((r.cx - reachX - tPos.x) / mX));
            int x1 = Mathf.Min(dRes - 1, Mathf.CeilToInt((r.cx + reachX - tPos.x) / mX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((r.cz - reachZ - tPos.z) / mZ));
            int z1 = Mathf.Min(dRes - 1, Mathf.CeilToInt((r.cz + reachZ - tPos.z) / mZ));
            for (int zz = z0; zz <= z1; zz++)
            {
                float wz = tPos.z + zz * mZ;
                for (int xx = x0; xx <= x1; xx++)
                {
                    float d = OutsideDistance(r, tPos.x + xx * mX, wz) - r.margin;
                    if (d >= fade) continue;
                    float k = d <= 0f ? 0f : d / fade;
                    if (k < keep[zz, xx]) keep[zz, xx] = k;
                }
            }
        }
    }
}
