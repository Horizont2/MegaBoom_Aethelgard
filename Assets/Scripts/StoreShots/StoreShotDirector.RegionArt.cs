#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

// ==== THE REGION'S PORTRAIT FOR THE KINGDOM MAP ====
//
// Tools > Hollow Siege > Store Shots > Region art. One session per region:
// the region is generated from its own data, and its landmark - the capture
// totem and its arena, the castle, or failing those the largest location -
// is cut out of the world as a floating island and photographed from above
// at the golden hour, the way the panel's placeholder diorama was drawn.
//
// The cut is made on a COPY of the terrain data. The generator writes into
// the scene's own terrain asset, so holes or removed trees on it would still
// be there the next time the game was played; the copy dies with Play Mode.
//
//   - terrain outside a ragged circle becomes holes, its painted trees and
//     grass go with it,
//   - every renderer that does not sit wholly on the island is switched off
//     (roads and water planes that run off it included),
//   - a low-poly rock underside is built under the rim from the terrain's own
//     rock texture, so the island reads as a chunk of land, not a disc,
//   - it is shot on the panel's dark ground colour, with the game's lighting
//     and post-processing, and written to Assets/GameUI/RegionArt/Region_N.png.
//
// When the run ends the menu imports the pictures as sprites and puts each
// one into its RegionData.regionIllustration.
public partial class StoreShotDirector
{
    public const int ArtWidth = 768, ArtHeight = 512;
    private static readonly Color ArtGround = new Color(0.055f, 0.047f, 0.043f, 1f);   // the panel header behind the picture

    private IEnumerator RegionArt(int number)
    {
        var region = StoreShotPlan.LoadRegion(number);
        bool winter = region != null && region.regionBiome == RegionBiome.Winter;
        SetSky(winter ? 14.5f : 17.4f, WeatherState.Clear);
        ClearEnemies();
        ShowHero(false);
        yield return Seconds(2.5f);   // the sky settles on the hour

        Terrain t = Terrain.activeTerrain;
        if (t == null || t.terrainData == null) throw Skip("no terrain in this region");

        // ---- the subject
        Transform subject = null;
        var totem = MainTotem();
        if (totem != null)
        {
            var loc = totem.GetComponentInParent<SelfContainedLocation>();
            subject = loc != null ? loc.transform : totem.transform;
        }
        if (subject == null)
            foreach (var sc in Object.FindObjectsByType<SelfContainedLocation>(FindObjectsSortMode.None))
                if (sc != null && sc.name.ToLowerInvariant().Contains("castle")) { subject = sc.transform; break; }
        if (subject == null)
        {
            float biggest = 0f;
            foreach (var sc in Object.FindObjectsByType<SelfContainedLocation>(FindObjectsSortMode.None))
            {
                if (sc == null) continue;
                Bounds b = RendererBounds(sc.transform);
                float size = b.size.x * b.size.z;
                if (size > biggest) { biggest = size; subject = sc.transform; }
            }
        }
        Bounds sb = subject != null ? RendererBounds(subject) : new Bounds(t.transform.position + t.terrainData.size * 0.5f, Vector3.one * 20f);
        Vector3 c = sb.center;
        c.y = TerrainY(c);
        float radius = Mathf.Clamp(new Vector2(sb.extents.x, sb.extents.z).magnitude * 1.5f, 26f, 58f);

        // ---- the island
        float Edge(float angle) => radius * (1f + 0.07f * Mathf.Sin(angle * 3f + number) + 0.05f * Mathf.Sin(angle * 7f + number * 1.7f));
        bool Inside(Vector3 p)
        {
            Vector3 d = p - c; d.y = 0f;
            float a = Mathf.Atan2(d.z, d.x);
            return d.magnitude <= Edge(a);
        }

        CutTerrain(t, Inside);
        HideOffIsland(c, Edge, t);
        float rimLow = BuildUnderside(t, c, Edge, number);
        yield return Frames(30);      // LODs, grass and shadows settle on the cut-down world

        // ---- the lens: high and narrow, close to isometric, from the open side
        Vector3 side = OpenSide(new Bounds(c, Vector3.one * radius));
        float fov = 22f, pitch = 34f;
        float reach = radius * 1.32f;
        float dist = reach / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        Vector3 look = new Vector3(c.x, Mathf.Lerp(rimLow, c.y, 0.75f), c.z);
        Vector3 dir = Quaternion.Euler(0f, 35f, 0f) * side;
        Vector3 pos = look + (dir * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)) * dist;
        _distanceAnchor = c;          // keep the island's own objects switched on, not the ones by the lens
        PlaceRaw(pos, Quaternion.LookRotation((look - pos).normalized, Vector3.up), fov);

        // A plain ground behind it, and no haze between the lens and the island.
        var cycle = Cycle();
        if (cycle != null) cycle.enabled = false;   // the hour is already applied; it would put the fog back
        bool fogWas = RenderSettings.fog;
        RenderSettings.fog = false;
        CameraClearFlags flagsWas = _cam.clearFlags;
        Color bgWas = _cam.backgroundColor;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = ArtGround;
        try
        {
            yield return Frames(10);
            yield return new WaitForEndOfFrame();
            string dirPath = Path.Combine(Application.dataPath, "GameUI", "RegionArt");
            Directory.CreateDirectory(dirPath);
            StoreShotCapture.WriteCameraTo(Path.Combine(dirPath, $"Region_{number}.png"), _cam, ArtWidth, ArtHeight);
            Log($"art     Region_{number} ({(region != null ? region.regionName : "?")}) around {(subject != null ? subject.name : "the map centre")}, radius {radius:0} m");
        }
        finally
        {
            _cam.clearFlags = flagsWas;
            _cam.backgroundColor = bgWas;
            RenderSettings.fog = fogWas;
        }
    }

    // Holes outside the island, and its trees and grass with them - on a copy.
    private static void CutTerrain(Terrain t, System.Func<Vector3, bool> inside)
    {
        TerrainData src = t.terrainData;
        TerrainData td = Object.Instantiate(src);
        td.name = src.name + " (region art)";
        t.terrainData = td;
        var tc = t.GetComponent<TerrainCollider>();
        if (tc != null) tc.terrainData = td;

        Vector3 origin = t.transform.position, size = td.size;
        Vector3 World(float u, float v) => new Vector3(origin.x + u * size.x, 0f, origin.z + v * size.z);

        int hr = td.holesResolution;
        var solid = new bool[hr, hr];
        for (int z = 0; z < hr; z++)
            for (int x = 0; x < hr; x++)
                solid[z, x] = inside(World((x + 0.5f) / hr, (z + 0.5f) / hr));
        td.SetHoles(0, 0, solid);

        var keep = new List<TreeInstance>();
        foreach (var ti in td.treeInstances)
            if (inside(World(ti.position.x, ti.position.z))) keep.Add(ti);
        td.SetTreeInstances(keep.ToArray(), true);

        int dr = td.detailResolution;
        for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
        {
            int[,] d = td.GetDetailLayer(0, 0, dr, dr, layer);
            for (int z = 0; z < dr; z++)
                for (int x = 0; x < dr; x++)
                    if (d[z, x] != 0 && !inside(World((x + 0.5f) / dr, (z + 0.5f) / dr))) d[z, x] = 0;
            td.SetDetailLayer(0, 0, layer, d);
        }
    }

    // Anything that does not sit wholly on the island leaves the picture:
    // a road or a water plane running off its edge would hang in the air.
    private static void HideOffIsland(Vector3 c, System.Func<float, float> edge, Terrain t)
    {
        float min = edge(0f);
        for (int i = 1; i < 32; i++) min = Mathf.Min(min, edge(i / 32f * Mathf.PI * 2f));
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled) continue;
            if (r.GetComponentInParent<Terrain>() == t) continue;
            if (r.gameObject.layer == LayerMask.NameToLayer("UI")) continue;
            Bounds b = r.bounds;
            Vector2 d = new Vector2(b.center.x - c.x, b.center.z - c.z);
            float reach = d.magnitude + new Vector2(b.extents.x, b.extents.z).magnitude;
            bool weather = r is ParticleSystemRenderer && b.extents.y > 6f;
            if (reach > min * 1.02f || weather) r.enabled = false;
        }
    }

    // A rocky underside under the rim, low-poly like everything else in the
    // game, textured with the terrain's own rock layer. Returns the lowest rim
    // height, for framing.
    private static float BuildUnderside(Terrain t, Vector3 c, System.Func<float, float> edge, int seed)
    {
        const int Seg = 40;
        var rnd = new System.Random(seed * 977);
        float Jit(float amount) => (float)(rnd.NextDouble() * 2.0 - 1.0) * amount;

        float rimLow = float.MaxValue;
        var rings = new List<Vector3[]>();
        var rim = new Vector3[Seg];
        for (int i = 0; i < Seg; i++)
        {
            float a = i / (float)Seg * Mathf.PI * 2f;
            float r = edge(a) + 0.8f;
            Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            // The terrain's height just inside the cut, so the rock meets the grass.
            Vector3 inner = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - 2f);
            p.y = t.SampleHeight(inner) + t.transform.position.y + 0.25f;
            rim[i] = p;
            rimLow = Mathf.Min(rimLow, p.y);
        }
        rings.Add(rim);

        float[] shrink = { 0.97f, 0.82f, 0.55f, 0.22f };
        float[] drop = { 3.5f, 9f, 17f, 25f };
        for (int k = 0; k < shrink.Length; k++)
        {
            var ring = new Vector3[Seg];
            for (int i = 0; i < Seg; i++)
            {
                Vector3 off = rim[i] - c; off.y = 0f;
                Vector3 p = c + off * (shrink[k] + Jit(0.05f));
                p.y = rimLow - drop[k] * (1f + Jit(0.18f));
                ring[i] = p;
            }
            rings.Add(ring);
        }
        Vector3 tip = new Vector3(c.x + Jit(2f), rimLow - 33f, c.z + Jit(2f));

        // Flat-shaded: every triangle its own vertices, the way the game's
        // low-poly rocks are built.
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 d)
        {
            int n = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(d);
            uvs.Add(new Vector2(a.x + a.z, a.y) * 0.12f);
            uvs.Add(new Vector2(b.x + b.z, b.y) * 0.12f);
            uvs.Add(new Vector2(d.x + d.z, d.y) * 0.12f);
            tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
        }
        for (int k = 0; k < rings.Count - 1; k++)
        {
            var up = rings[k]; var dn = rings[k + 1];
            for (int i = 0; i < Seg; i++)
            {
                int j = (i + 1) % Seg;
                Tri(up[i], dn[i], up[j]);
                Tri(up[j], dn[i], dn[j]);
            }
        }
        var last = rings[rings.Count - 1];
        for (int i = 0; i < Seg; i++) Tri(last[i], tip, last[(i + 1) % Seg]);

        var mesh = new Mesh { name = "RegionArtUnderside" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject("[RegionArtUnderside]");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(lit != null ? lit : Shader.Find("Standard"));
        Texture rock = null;
        var layers = t.terrainData.terrainLayers;
        if (layers != null && layers.Length > 3 && layers[3] != null) rock = layers[3].diffuseTexture;   // grass 0, sand 1, snow 2, rock 3
        if (rock != null) { mat.SetTexture("_BaseMap", rock); mat.mainTexture = rock; }
        Color tint = new Color(0.55f, 0.47f, 0.40f);
        mat.SetColor("_BaseColor", tint); mat.color = tint;
        mat.SetFloat("_Smoothness", 0.08f);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return rimLow;
    }
}
#endif
