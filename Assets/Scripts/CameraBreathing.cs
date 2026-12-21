using UnityEngine;

// A slow, small drift on a camera that otherwise holds perfectly still — the
// main menu's view of the camp — so it reads as a place, not a screenshot.
//
// It never fights another script for the camera. Each frame it checks whether
// the camera is still where it left it; if anything else moved it (the intro
// cinematic's Timeline, a menu transition), that new pose becomes the base the
// drift is added to. While the intro is playing it does nothing at all.
// Unscaled time, and scaled down by Reduce Motion.
[DisallowMultipleComponent]
public class CameraBreathing : MonoBehaviour
{
    public float meters = 0.12f;
    public float degrees = 0.45f;

    private Vector3 _basePos;
    private Quaternion _baseRot;
    private Vector3 _writtenPos;
    private Quaternion _writtenRot;
    private bool _haveBase;

    private void OnEnable() => _haveBase = false;

    private void OnDisable()
    {
        // Leave the camera exactly where its owner put it.
        if (_haveBase && transform.localPosition == _writtenPos && transform.localRotation == _writtenRot)
        {
            transform.localPosition = _basePos;
            transform.localRotation = _baseRot;
        }
        _haveBase = false;
    }

    private void LateUpdate()
    {
        if (IntroCinematicManager.IsPlaying) { _haveBase = false; return; }

        // Moved by someone else since the last frame: that is the new base.
        if (!_haveBase || transform.localPosition != _writtenPos || transform.localRotation != _writtenRot)
        {
            _basePos = transform.localPosition;
            _baseRot = transform.localRotation;
            _haveBase = true;
        }

        float t = Time.unscaledTime;
        float k = GameplaySettings.MotionScale;
        Vector3 drift = new Vector3(Mathf.Sin(t * 0.11f + 0.4f),
                                    Mathf.Sin(t * 0.19f + 1.1f) * 0.5f,
                                    Mathf.Sin(t * 0.08f + 2.3f)) * (meters * k);
        Quaternion sway = Quaternion.Euler(Mathf.Sin(t * 0.15f + 0.9f) * degrees * 0.5f * k,
                                           Mathf.Sin(t * 0.1f) * degrees * k, 0f);

        transform.localPosition = _basePos + drift;
        transform.localRotation = _baseRot * sway;
        _writtenPos = transform.localPosition;
        _writtenRot = transform.localRotation;
    }
}
