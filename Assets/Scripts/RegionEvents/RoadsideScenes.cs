using UnityEngine;

// The small scenes found off and beside the roads, built from props already in
// the project.
//
// ==== WHAT MAKES ONE LOOK LEFT RATHER THAN SPAWNED ====
//
//   * Nothing stands in a grid or a ring. Things are where a person put them
//     or dropped them: the pack beside the body, the lantern on its side, the
//     shovel still standing in the spoil it was digging.
//   * Things lie on the ground, not on their pivot. Every prop is settled by
//     its own mesh (RegionEventSites.PlaceSettled), so a tipped crate rests on
//     its side instead of floating over the grass, and things lean a little
//     with the slope they lie on.
//   * Each scene gets its own small jitter in position and angle, so two
//     prospectors' digs in two regions are the same story, not the same model.
//   * Clutter has no colliders, lights or animators of its own: the player's
//     feet and the camera do not catch on a bottle, and a pack's candle does
//     not become another real-time light. The pieces that are meant to be
//     solid — the cart, the cairn, the rock beside the wounded man — keep theirs.
public static class RoadsideScenes
{
    private static Transform s_root;

    private static GameObject P(GameObject prefab, float x, float z, float yaw, float scale = 1f,
                                float sink = 0.03f, float pitch = 0f, float roll = 0f,
                                bool solid = false, float jitter = 0.12f)
    {
        if (prefab == null) return null;
        x += Random.Range(-jitter, jitter);
        z += Random.Range(-jitter, jitter);
        yaw += Random.Range(-14f, 14f);
        var go = RegionEventSites.PlaceSettled(prefab, s_root, new Vector3(x, 0f, z), yaw, scale, sink,
                                               pitch, roll, followSlope: true);
        if (!solid) RegionEventSites.Quiet(go);
        return go;
    }

    // ------------------------------------------------------------ dead ends ---

    // Somebody walked to the end of the road and no further, and somebody
    // else buried him there: a low cairn, the shovel left standing at its head,
    // his lantern set down on it, his pack where it was dropped.
    public static void Traveller(Transform root, RegionEventSet set)
    {
        s_root = root;
        var cairn = P(set.spoilHeapPrefab, 0f, 0.9f, Random.Range(-15f, 15f), 1f, 0.12f, solid: true, jitter: 0.03f);
        Squash(cairn, new Vector3(0.42f, 0.17f, 0.27f), new Vector3(0f, 0f, 0.9f), 0.14f);
        P(set.prospectorShovelPrefab, 0.05f, 2.05f, 90f, 1f, 0.36f, 4f, -6f, jitter: 0.04f);  // grave marker
        P(set.lanternPrefab, -0.42f, 1.95f, 30f, 1f, 0.02f, jitter: 0.04f);
        P(set.backpackPrefab, 1.15f, 0.35f, 35f, 1f, 0.02f, 0f, 14f);
        P(set.travellerBottlePrefab, 0.75f, -0.35f, 200f, 1f, 0.01f, 0f, 90f);
        LoreFinds.Lay(set.letterPrefab, root, new Vector3(0.7f, 0f, 0.15f), "LETTER_KICKER_TRAVELLER");
        root.gameObject.AddComponent<RoadsideFind>().Init(RoadsideFind.Kind.Traveller);
    }

    // A claim somebody was working when the dead came, or when the luck ran out.
    public static void Prospector(Transform root, RegionEventSet set)
    {
        s_root = root;
        // The heap is the one solid thing: a squashed boulder reads as a mound
        // of dug earth and stone, and the player stands against it to dig.
        var heap = P(set.spoilHeapPrefab, 0f, 1.9f, Random.Range(0f, 360f), 1f, 0.4f, solid: true, jitter: 0.05f);
        Squash(heap, new Vector3(0.72f, 0.4f, 0.66f), new Vector3(0f, 0f, 1.9f), 0.45f);
        var gems = P(set.gemClusterPrefab, 0.45f, 0.55f, 20f, 0.85f, 0.12f, 14f, 0f);
        P(set.prospectorShovelPrefab, -0.95f, 0.85f, 70f, 1f, 0.38f, 16f, 5f);   // still standing in the spoil
        P(set.prospectorPickaxePrefab, 1.1f, 0.0f, 300f, 1f, 0.02f, 0f, 90f);
        P(set.prospectorCratePrefab, -1.6f, -0.5f, 18f, 1f, 0.02f, solid: true);
        P(set.prospectorCratePrefab, -0.85f, -1.3f, 62f, 1f, 0.02f, 0f, 90f);     // knocked over
        P(set.prospectorLanternPrefab, -0.75f, -0.4f, 0f, 1f, 0.01f);
        var find = root.gameObject.AddComponent<RoadsideFind>();
        find.Init(RoadsideFind.Kind.Prospector, gems);
    }

    // Scales a placed prop unevenly (a boulder into a mound) and sets it back
    // down on the ground by its new shape.
    private static void Squash(GameObject go, Vector3 scale, Vector3 local, float sink)
    {
        if (go == null) return;
        go.transform.localScale = scale;
        RegionEventSites.Settle(go, s_root.TransformPoint(local), sink);
    }

    // Where a hunter worked the woods from: a fire ring, meat on the spit, a
    // hide pegged out to dry, a bedroll. Cold now, a day or two at most.
    public static void Hunter(Transform root, RegionEventSet set)
    {
        s_root = root;
        P(set.campfirePrefab, 0.1f, 0.4f, 0f, 1f, 0.02f);
        var meat = P(set.meatRackPrefab, 0.95f, 0.85f, 30f, 1f, 0.03f);
        P(set.hidePrefab, -1.45f, 0.55f, 40f, 1f, 0.0f);
        P(set.firewoodPrefab, 1.9f, -1.2f, 75f, 1f, 0.02f);
        P(set.axePrefab, 1.4f, -0.3f, 120f, 1f, 0.01f, 0f, 90f);
        P(set.bedrollPrefab, -1.4f, -1.7f, 95f, 1f, 0.01f);
        var find = root.gameObject.AddComponent<RoadsideFind>();
        find.Init(RoadsideFind.Kind.Hunter, meat);
    }

    // An old stone the road was cut to reach. Someone still leaves candles.
    public static void Shrine(Transform root, RegionEventSet set)
    {
        s_root = root;
        P(set.shrineStonePrefab, 0f, 0f, Random.Range(150f, 210f), 0.55f, 0.08f, solid: true, jitter: 0f);
        P(set.offeringBowlPrefab, 0.05f, 0.85f, 0f, 1.6f, 0.01f);
        P(set.candlePrefab, 0.6f, 0.55f, 30f, 0.19f, 0.02f);
        P(set.tallCandlePrefab, -0.55f, 0.65f, 200f, 0.14f, 0.02f);
        P(set.candlePrefab, -0.25f, 1.05f, 95f, 0.13f, 0.02f);
        root.gameObject.AddComponent<RoadsideFind>().Init(RoadsideFind.Kind.Shrine);
    }

    // ------------------------------------------------------------- the road ---

    // `root` faces the road. The man sits on a camp stool in the lee of a rock,
    // looking at the road. The sitting clip is a seated pose (hips at stool
    // height), so he gets a stool under him rather than an invisible chair.
    public static WoundedScout Scout(Transform root, RegionEventSet set)
    {
        s_root = root;
        P(set.leanRockPrefab, 0.35f, -1.25f, Random.Range(0f, 360f), 0.62f, 0.32f, solid: true, jitter: 0f);
        P(set.stoolPrefab, 0f, -0.28f, 0f, 1f, 0.01f, jitter: 0f);
        P(set.bedrollPrefab, -1.15f, 0.25f, 80f, 1f, 0.01f, jitter: 0.05f);
        P(set.backpackPrefab, 0.75f, -0.45f, 60f, 1f, 0.02f);
        P(set.travellerBottlePrefab, -0.55f, 0.55f, 0f, 1f, 0.01f, 0f, 90f);
        var npc = RegionEventSites.Place(set.scoutPrefab, root, new Vector3(0f, 0f, -0.15f), 0f);
        if (npc == null) return null;
        var anim = npc.GetComponentInChildren<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (npc.GetComponentInChildren<Collider>() == null)
        {
            var cap = npc.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.55f, 0f);
            cap.height = 1.1f;
            cap.radius = 0.4f;
        }
        var scout = root.gameObject.AddComponent<WoundedScout>();
        scout.Init(npc.transform, set);
        return scout;
    }

    // `root` sits on the road's verge, facing along the road, with +x pointing
    // away from it. The cart runs along the road and has slumped onto its
    // off-road side where the wheel came away; the horse is long gone.
    // The broken-cart model already sits on its axle on a stone, so it is
    // not rolled any further (the old whole cart was tipped -14° to fake it).
    public static BrokenWagon Wagon(Transform root, RegionEventSet set)
    {
        s_root = root;
        var cart = P(set.brokenCartPrefab, 0f, 0f, 0f, 1f, 0.18f, 0f, 0f, solid: true, jitter: 0f);
        RegionEventSites.AddMeshBoxes(cart, replaceExact: true);
        P(set.looseWheelPrefab, 2.1f, 0.9f, 70f, 1f, 0.02f, 90f, 0f);             // the wheel that came off
        // The cargo is solid: an ambush is fought around it.
        P(set.cratePrefab, 2.2f, -1.3f, 15f, 1f, 0.02f, 0f, 90f, solid: true);
        P(set.cratePrefab, 3.1f, 0.2f, 50f, 1f, 0.02f, solid: true);
        P(set.barrelPrefab, 1.6f, 1.9f, 0f, 1f, 0.02f, 0f, 90f, solid: true);     // rolled off the back
        P(set.prospectorCratePrefab, -1.5f, 1.2f, 33f, 1f, 0.02f, 0f, 90f);       // one went onto the road
        P(set.travellerBottlePrefab, 2.6f, -2.1f, 140f, 1f, 0.01f, 0f, 90f);
        var wreck = root.gameObject.AddComponent<BrokenWagon>();
        wreck.Init(set);
        return wreck;
    }
}
