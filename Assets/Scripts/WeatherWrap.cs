using UnityEngine;

// ==== WEATHER THAT KEEPS UP WITH A RUNNING PLAYER ====
//
// Snow and ash fall slowly: a flake born at the top of the weather box takes
// ten seconds or more to reach eye level. In world space it stays where it was
// born, so a player running at full speed outruns the whole fall and reaches
// air that holds nothing yet — the weather "lags behind".
//
// Instead of spawning faster, the box wraps: any particle that drifts more than
// half a box behind the player (on X or Z) is moved one box width ahead, at the
// same height. The fall is endless in every direction at any speed, and the
// flakes still hang in the world rather than sliding along with the player.
public static class WeatherWrap
{
    private static ParticleSystem.Particle[] s_buffer;

    public static void Wrap(ParticleSystem ps, Vector3 centre, float halfX, float halfZ)
    {
        if (ps == null || !ps.gameObject.activeInHierarchy) return;
        if (halfX <= 0.5f || halfZ <= 0.5f) return;
        int count = ps.particleCount;
        if (count == 0) return;

        int cap = ps.main.maxParticles;
        if (s_buffer == null || s_buffer.Length < cap) s_buffer = new ParticleSystem.Particle[cap];
        count = ps.GetParticles(s_buffer, cap);

        bool moved = false;
        float sizeX = halfX * 2f, sizeZ = halfZ * 2f;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = s_buffer[i].position;
            float dx = p.x - centre.x, dz = p.z - centre.z;
            bool hit = false;
            if (dx > halfX) { p.x -= sizeX; hit = true; }
            else if (dx < -halfX) { p.x += sizeX; hit = true; }
            if (dz > halfZ) { p.z -= sizeZ; hit = true; }
            else if (dz < -halfZ) { p.z += sizeZ; hit = true; }
            if (hit) { s_buffer[i].position = p; moved = true; }
        }
        if (moved) ps.SetParticles(s_buffer, count);
    }

    // Half the box footprint in world units, from the authored Box shape and
    // the emitter's scale. Falls back to the given size for other shapes.
    public static Vector2 HalfFootprint(ParticleSystem ps, float fallback)
    {
        if (ps == null) return new Vector2(fallback, fallback);
        var shape = ps.shape;
        if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.Box) return new Vector2(fallback, fallback);
        Vector3 s = ps.transform.lossyScale;
        return new Vector2(Mathf.Abs(shape.scale.x * s.x) * 0.5f, Mathf.Abs(shape.scale.z * s.z) * 0.5f);
    }
}
