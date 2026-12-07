using UnityEngine;

// Lowers an enemy back into the ground and removes it — the way the pack leaves
// at dawn, mirroring how it rose.
public class SinkAway : MonoBehaviour
{
    private float _t;
    private Vector3 _from;

    private void Start()
    {
        _from = transform.position;
        var ai = GetComponent<EnemyAI>();
        if (ai != null) ai.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    private void Update()
    {
        _t += Time.deltaTime / 1.6f;
        transform.position = _from - Vector3.up * (2.6f * Mathf.SmoothStep(0f, 1f, _t));
        if (_t >= 1f) Destroy(gameObject);
    }
}
