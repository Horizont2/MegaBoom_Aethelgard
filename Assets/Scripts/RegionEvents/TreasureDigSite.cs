using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TreasureDigSite : MonoBehaviour
{
    public float digRange = 3f;
    public float digSeconds = 3.5f;
    [Tooltip("Health lost in one dig that spoils it.")]
    public float breakDamage = 6f;

    private RegionEventSet _set;
    private MapEventMarker _marker;
    private float _progress;
    private bool _digging, _dug, _promptShown;
    private float _healthAtStart;
    private float _nextClod;
    private LootChest _chest;
    private readonly List<EnemyAI> _guards = new List<EnemyAI>();

    public void Init(RegionEventSet set, MapEventMarker marker)
    {
        _set = set;
        _marker = marker;
    }

    private void Update()
    {
        if (_dug) { WatchGuards(); return; }
        var pc = RegionEventSites.Player;
        if (pc == null) return;
        bool near = RegionEventSites.InRange(pc.transform, transform.position, digRange);

        if (near != _promptShown && !_digging)
        {
            _promptShown = near;
            if (GlobalHUD.Instance != null)
            {
                if (near) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_DIG"));
                else GlobalHUD.Instance.HidePrompt();
            }
        }

        bool holding = near && Input.GetKey(KeyCode.E);
        if (!holding)
        {
            if (_digging) { _digging = false; _progress = Mathf.Max(0f, _progress - 0.15f); }
            return;
        }

        if (!_digging)
        {
            _digging = true;
            _healthAtStart = pc.currentHealth;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
            _promptShown = false;
        }

        // A blow spoils the dig, as it spoils a brazier's channel.
        if (_healthAtStart - pc.currentHealth >= breakDamage)
        {
            _digging = false;
            _progress = 0f;
            if (GlobalHUD.Instance != null)
                GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("DIG_INTERRUPTED"), new Color(0.85f, 0.4f, 0.3f));
            return;
        }

        _progress += Time.deltaTime / Mathf.Max(0.5f, digSeconds);
        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowObjectiveBar(LocalizationManager.Tr("DIGGING"), _progress, new Color(0.78f, 0.6f, 0.36f));
        _barShownAt = Time.unscaledTime;

        if (Time.time >= _nextClod)
        {
            _nextClod = Time.time + 0.7f;
            if (_set != null && _set.digEffectPrefab != null)
                Destroy(Instantiate(_set.digEffectPrefab, transform.position + Vector3.up * 0.1f, Quaternion.identity), 3f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX3D(AudioManager.Instance.HasEvent(AudioID.Treasure_Dig)
                    ? AudioID.Treasure_Dig : AudioID.Player_HitResource_Stone, transform.position);
        }

        if (_progress >= 1f) StartCoroutine(Unearth(pc));
    }

    private IEnumerator Unearth(PlayerController pc)
    {
        _dug = true;
        _digging = false;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();

        // ---- guards, sometimes ----
        bool ambush = _set != null && Random.value < _set.treasureAmbushChance
                      && _set.treasureGuardPrefabs != null && _set.treasureGuardPrefabs.Length > 0;
        if (ambush)
        {
            int count = 3 + (RegionEventSites.RewardScale() > 1.4f ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 pos = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(7f, 9f);
                var prefab = _set.treasureGuardPrefabs[Random.Range(0, _set.treasureGuardPrefabs.Length)];
                var ai = RegionEventSites.SpawnEnemy(prefab, pos, transform.position, 1f, i == 0);
                if (ai == null) continue;
                ai.aggroRange = 30f;
                ai.leashRange = 120f;
                // EnemyAI.Start raises it out of the ground with its spawn effect.
                _guards.Add(ai);
            }
            if (GlobalHUD.Instance != null)
                GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("TREASURE_AMBUSH"), new Color(0.85f, 0.4f, 0.3f));
            if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(AudioID.Enemy_Spawn))
                AudioManager.Instance.PlaySFX3D(AudioID.Enemy_Spawn, transform.position);
        }

        // ---- the chest climbs out of the hole ----
        if (_set == null || _set.chestPrefab == null) { GrantHaul(pc, transform.position + Vector3.up); yield break; }

        // ==== NOT OUT OF THE GROUND UNDER THE PLAYER'S FEET ====
        //
        // The player digs standing on the mark, and the chest used to rise
        // right there, through the hero. The camera boom collides with props,
        // so with a chest round the hero's legs it snapped in against the back
        // of his head and stayed there. The chest now comes up at the edge of
        // the dig, at least 1.8 m in front of the player, and its colliders
        // are on Ignore Raycast so the camera never treats it as a wall.
        Vector3 site = transform.position + transform.forward * 0.2f;
        if (pc != null)
        {
            Vector3 away = site - pc.transform.position; away.y = 0f;
            if (away.sqrMagnitude < 1.8f * 1.8f)
            {
                Vector3 dir = away.sqrMagnitude > 0.04f ? away.normalized : pc.transform.forward;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                site = pc.transform.position + dir.normalized * 1.8f;
            }
        }
        Vector3 rest = RegionEventSites.OnGround(site);
        Vector3 face = pc != null ? pc.transform.position - rest : transform.forward;
        face.y = 0f;
        Quaternion rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : transform.rotation;
        var go = Instantiate(_set.chestPrefab, rest - Vector3.up * 1.3f, rot);
        int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
        if (ignoreRaycast >= 0)
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                col.gameObject.layer = ignoreRaycast;
        _chest = go.GetComponent<LootChest>();
        if (_chest != null)
        {
            _chest.suppressOwnInteraction = _guards.Count > 0;
            _chest.LidOpened += OnChestOpened;
        }
        if (_set.digEffectPrefab != null) Destroy(Instantiate(_set.digEffectPrefab, rest, Quaternion.identity), 3f);

        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            if (go == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t / 1.2f);
            go.transform.position = Vector3.Lerp(rest - Vector3.up * 1.3f, rest, k);
            yield return null;
        }
        if (go != null) go.transform.position = rest;
    }

    private void WatchGuards()
    {
        if (_chest == null || !_chest.suppressOwnInteraction) return;
        _guards.RemoveAll(g => g == null || g.IsDead);
        if (_guards.Count == 0) _chest.suppressOwnInteraction = false;
    }

    private void OnChestOpened()
    {
        if (_chest != null) _chest.LidOpened -= OnChestOpened;
        GrantHaul(RegionEventSites.Player, _chest != null ? _chest.LootOrigin : transform.position + Vector3.up);
    }

    private void GrantHaul(PlayerController pc, Vector3 mouth)
    {
        float scale = RegionEventSites.RewardScale();
        int diamonds = Mathf.RoundToInt(Random.Range(10, 17) * scale);
        int wood = Mathf.RoundToInt(Random.Range(10, 21) * scale);
        int stone = Mathf.RoundToInt(Random.Range(6, 13) * scale);
        int food = Mathf.RoundToInt(Random.Range(4, 9) * scale);

        if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(diamonds);
        if (pc != null) pc.GainXP(60f * scale);

        var rs = ReliquarySet.Load();
        int leftW = Scatter(rs != null ? rs.woodDrop : null, ResourceDrop.ResourceType.Wood, wood, mouth);
        int leftS = Scatter(rs != null ? rs.stoneDrop : null, ResourceDrop.ResourceType.Stone, stone, mouth);
        int leftF = Scatter(rs != null ? rs.foodDrop : null, ResourceDrop.ResourceType.Food, food, mouth);
        if ((leftW | leftS | leftF) != 0 && ResourceManager.Instance != null)
            ResourceManager.Instance.AddRunResources(leftW, leftS, leftF);

        var row = new List<(Sprite, int)>();
        if (rs != null)
        {
            row.Add((rs.diamondIcon, diamonds));
            row.Add((rs.woodIcon, wood));
            row.Add((rs.stoneIcon, stone));
            row.Add((rs.foodIcon, food));
        }
        RewardReveal.ShowHaul(BarrowIcon(), LocalizationManager.Tr("TREASURE_TITLE"),
                              LocalizationManager.Tr("TREASURE_SUB"), new Color(0.92f, 0.8f, 0.34f), row);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.Reward_Reveal);

        if (_marker != null) _marker.MarkDone();
        RegionChronicle.Note(RegionChronicle.TreasureDug);
        if (RegionEventsDirector.Instance != null) RegionEventsDirector.Instance.TreasureActive = false;
    }

    // Same burst the reliquaries throw out of an opened chest.
    public static int Scatter(GameObject prefab, ResourceDrop.ResourceType type, int total, Vector3 mouth)
    {
        if (total <= 0) return 0;
        if (prefab == null) return total;
        int pieces = Mathf.Clamp(Mathf.CeilToInt(total / 12f), 3, 8);
        int per = Mathf.Max(1, total / pieces);
        int left = total;
        for (int i = 0; i < pieces && left > 0; i++)
        {
            int give = (i == pieces - 1) ? left : Mathf.Min(per, left);
            left -= give;
            var go = Instantiate(prefab, mouth + Random.insideUnitSphere * 0.15f, Random.rotation);
            var drop = go.GetComponent<ResourceDrop>();
            if (drop == null) drop = go.AddComponent<ResourceDrop>();
            drop.resourceType = type;
            drop.amount = give;
            drop.popForce = Random.Range(4.5f, 7.5f);
        }
        return left;
    }

    public static Sprite BarrowIcon()
    {
        var set = MapEventIcons.Load();
        var e = set != null ? set.For(MapEventIcons.Kind.ChestBarrow) : null;
        return e != null ? e.icon : null;
    }

    // The bar is taken down a moment after the last frame that showed it, the
    // way the reliquaries do it: letting go, a hit, finishing and walking off
    // all stop showing it, so none of them needs its own teardown.
    private float _barShownAt = -1f;

    private void LateUpdate()
    {
        if (_barShownAt < 0f || Time.unscaledTime - _barShownAt < 0.25f) return;
        _barShownAt = -1f;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HideObjectiveBar();
    }

    private void OnDisable()
    {
        if (_barShownAt >= 0f && GlobalHUD.Instance != null) GlobalHUD.Instance.HideObjectiveBar();
        _barShownAt = -1f;
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
        if (_chest != null) _chest.LidOpened -= OnChestOpened;
    }
}
