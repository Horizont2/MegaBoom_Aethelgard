using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class TotemMinimapTracker : MonoBehaviour
{
    [Header("References")]
    public RectTransform minimapRect;
    public GameObject totemIconPrefab;
    public Camera minimapCamera;

    [Header("Settings")]
    public float iconMargin = 12f;

    private Transform player;
    private float minimapRadius;

    private Dictionary<RegionTotem, RectTransform> totemIcons = new Dictionary<RegionTotem, RectTransform>();

    // Բ�� ����̲��ֲ�: ������ ������
    private RegionTotem[] cachedTotems;
    private float searchTimer = 0f;

    private void Start()
    {
        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) player = pObj.transform;

        if (minimapCamera == null)
        {
            MinimapCamera camScript = FindFirstObjectByType<MinimapCamera>();
            if (camScript != null) minimapCamera = camScript.GetComponent<Camera>();
        }
    }

    private void LateUpdate()
    {
        if (player == null || minimapCamera == null || minimapRect == null || totemIconPrefab == null) return;

        // Refresh cache every 1s regardless of whether it's populated —
        // totems can spawn LATE (WorldGenerator finishes scene layout in
        // a coroutine, and RegionManager can add extra totems after
        // conquering neighbours). The old "only refresh while empty"
        // guard meant totems spawned after the first successful cache
        // never appeared on the minimap.
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            cachedTotems = FindObjectsByType<RegionTotem>(FindObjectsSortMode.None);
            searchTimer = 1f;
        }
        if (cachedTotems == null || cachedTotems.Length == 0) return;

        // Բ�� ����: ������������� rect.width ������ sizeDelta, ��� ���������� ��� �����
        float mapWidth = minimapRect.rect.width;
        if (mapWidth == 0) mapWidth = 200f; // ���������
        minimapRadius = (mapWidth / 2f) - iconMargin;

        float unitsInView;
        if (minimapCamera.orthographic)
        {
            unitsInView = minimapCamera.orthographicSize * 2f;
        }
        else
        {
            unitsInView = 2f * minimapCamera.transform.position.y * Mathf.Tan(minimapCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        float pixelsPerMeter = mapWidth / unitsInView;

        foreach (var totem in cachedTotems)
        {
            if (totem == null) continue;

            bool shouldShow = !totem.isActivated && !totem.isPurified;

            if (!shouldShow)
            {
                if (totemIcons.ContainsKey(totem))
                {
                    if (totemIcons[totem] != null) Destroy(totemIcons[totem].gameObject);
                    totemIcons.Remove(totem);
                }
                continue;
            }

            if (!totemIcons.ContainsKey(totem))
            {
                GameObject newIcon = Instantiate(totemIconPrefab, minimapRect);
                RectTransform rt = newIcon.GetComponent<RectTransform>();

                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one;

                totemIcons[totem] = rt;
            }

            RectTransform iconRect = totemIcons[totem];
            Vector3 relPos = totem.transform.position - player.position;
            Vector2 uiPos = new Vector2(relPos.x, relPos.z) * pixelsPerMeter;

            // Pinned to the rim when out of view, and smaller and dimmer the
            // further off the totem is — the same rule as every other minimap
            // icon (MinimapRim). This tracker was the one that never got it.
            uiPos = MinimapRim.Place(uiPos, minimapRadius, out float rimScale, out float rimAlpha);
            iconRect.localScale = new Vector3(rimScale, rimScale, 1f);
            var group = iconRect.GetComponent<CanvasGroup>();
            if (group == null) group = iconRect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = rimAlpha;

            iconRect.anchoredPosition = uiPos;
        }
    }
}