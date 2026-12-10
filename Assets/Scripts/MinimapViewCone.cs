using UnityEngine;

// The wedge under the player's chevron on the minimap that shows where the
// camera is looking.
//
// It sits under the chevron, which turns with the hero, but the view is the
// camera's, and in a third-person game the two are rarely the same direction:
// the hero runs one way while the player looks another. So every frame it
// takes the camera's heading and lays itself flat, pointing that way. The
// minimap is north-up, so that heading is exactly the screen direction.
public class MinimapViewCone : MonoBehaviour
{
    private Transform _cam;

    private void LateUpdate()
    {
        if (_cam == null)
        {
            var c = Camera.main;
            if (c == null) return;
            _cam = c.transform;
        }
        Vector3 f = _cam.forward;
        f.y = 0f;
        // Looking straight down there is no heading in forward; up still has one.
        if (f.sqrMagnitude < 0.0001f) { f = _cam.up; f.y = 0f; }
        if (f.sqrMagnitude < 0.0001f) return;
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(90f, yaw, 0f);
    }
}
