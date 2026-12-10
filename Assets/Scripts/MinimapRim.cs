using UnityEngine;

// ==== FAR THINGS LOOK FAR ====
//
// An icon for something outside the minimap's view is pinned to the rim so it
// still says which way to walk. Pinned at full size, a camp two hundred metres
// off looked exactly like one just past the edge, and a rim crowded with
// full-size icons read as clutter rather than as a sense of what is near.
//
// So a pinned icon shrinks and dims the further past the rim its object is:
// full size at the edge of the view, down to about half by three view-radii
// out. Inside the view nothing changes. Every minimap icon goes through here
// so they all behave as one set.
public static class MinimapRim
{
    public const float FarScale = 0.55f;
    public const float FarAlpha = 0.7f;
    // How many view-radii past the rim the icon reaches its smallest.
    public const float FullyFarAt = 3f;

    // Clamps uiPos to the rim when it lies outside it and returns how much the
    // icon should shrink (scale) and fade (alpha) for that distance.
    public static Vector2 Place(Vector2 uiPos, float radius, out float scale, out float alpha)
    {
        scale = 1f;
        alpha = 1f;
        float mag = uiPos.magnitude;
        if (radius <= 1f || mag <= radius) return uiPos;

        float t = Mathf.InverseLerp(1f, FullyFarAt, mag / radius);
        t = t * t * (3f - 2f * t);
        scale = Mathf.Lerp(1f, FarScale, t);
        alpha = Mathf.Lerp(1f, FarAlpha, t);
        return uiPos / mag * radius;
    }
}
