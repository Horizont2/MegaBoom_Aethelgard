using System.Collections;
using UnityEngine;

// Something left where a road gives out.
//
// ==== WHY AT THE DEAD ENDS ====
//
// The generator's roads branch, and some branches simply stop. A road that
// goes nowhere is a question, and until now the answer was "nowhere". People
// do not build roads to nothing: the track was cut to reach something — a
// hunter's camp, a dig, a shrine — or it is where somebody gave out. So the
// end of the road is where those are found, and a player who follows a branch
// for no reason is the one who finds them.
//
// Nothing here is on the map. The scenes are found by walking.
//
// Each kind is a small scene built by RoadsideScenes from props already in the
// project, and this component is the one thing in it that can be used: hold E
// to go through it, and what was there is yours.
public class RoadsideFind : MonoBehaviour
{
    public enum Kind { Traveller, Prospector, Hunter, Shrine }

    public Kind kind;
    // What vanishes when it is taken: the gems in the spoil heap, say.
    public GameObject takenProp;

    private HoldToAct _hold;
    private bool _done;

    public void Init(Kind k, GameObject taken = null)
    {
        kind = k;
        takenProp = taken;
        _hold = new HoldToAct();
        switch (k)
        {
            case Kind.Traveller:
                _hold.seconds = 1.1f; _hold.promptKey = "PROMPT_SEARCH_REMAINS"; _hold.barKey = "SEARCHING"; break;
            case Kind.Prospector:
                _hold.seconds = 2.6f; _hold.promptKey = "PROMPT_DIG_SPOIL"; _hold.barKey = "DIGGING"; break;
            case Kind.Hunter:
                _hold.seconds = 1.3f; _hold.promptKey = "PROMPT_SEARCH_CAMP"; _hold.barKey = "SEARCHING"; break;
            case Kind.Shrine:
                _hold.seconds = 1.6f; _hold.promptKey = "PROMPT_PRAY"; _hold.barKey = "PRAYING";
                _hold.barColor = new Color(0.82f, 0.74f, 0.5f); _hold.breakDamage = 1f; break;
        }
    }

    private float _nextClod;

    private void Update()
    {
        if (_done || _hold == null) return;
        bool finished = _hold.Tick(transform.position);

        if (_hold.Active && kind == Kind.Prospector && Time.time >= _nextClod)
        {
            _nextClod = Time.time + 0.65f;
            var set = RegionEventSet.Load();
            if (set != null && set.digEffectPrefab != null)
                Destroy(Instantiate(set.digEffectPrefab, transform.position + Vector3.up * 0.1f, Quaternion.identity), 3f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D(AudioID.Player_HitResource_Stone, transform.position);
        }

        if (finished) Complete();
    }

    private void Complete()
    {
        _done = true;
        float s = RegionEventSites.RewardScale();
        var rm = ResourceManager.Instance;
        var hud = GlobalHUD.Instance;
        Color gold = new Color(0.92f, 0.8f, 0.34f);

        switch (kind)
        {
            case Kind.Traveller:
            {
                int d = Mathf.RoundToInt(Random.Range(5, 10) * s), food = Random.Range(8, 15);
                if (rm != null) { rm.AddDiamonds(d); rm.AddRunResources(0, 0, food); }
                if (hud != null) hud.ShowPickupPopup(LocalizationManager.Tr("FIND_TRAVELLER", d, food), gold);
                Sound(AudioID.Board_PaperTake);
                break;
            }
            case Kind.Prospector:
            {
                int d = Mathf.RoundToInt(Random.Range(12, 19) * s), stone = Random.Range(15, 26);
                if (rm != null) { rm.AddDiamonds(d); rm.AddRunResources(0, stone, 0); }
                if (takenProp != null) StartCoroutine(Lift(takenProp));
                if (hud != null) hud.ShowPickupPopup(LocalizationManager.Tr("FIND_PROSPECTOR", d, stone), gold);
                Sound(AudioID.Player_HitResource_Stone);
                break;
            }
            case Kind.Hunter:
            {
                int food = Random.Range(18, 29), wood = Random.Range(12, 21);
                if (rm != null) rm.AddRunResources(wood, 0, food);
                if (takenProp != null) StartCoroutine(Lift(takenProp));
                if (hud != null) hud.ShowPickupPopup(LocalizationManager.Tr("FIND_HUNTER", food, wood), new Color(0.75f, 0.86f, 0.5f));
                Sound(AudioID.Board_PaperTake);
                break;
            }
            case Kind.Shrine:
            {
                var pc = RegionEventSites.Player;
                if (pc != null)
                {
                    pc.Heal(pc.maxHealth * 0.5f);
                    RegionBoon.For(pc).AddDamage(0.05f);
                }
                StartCoroutine(Kindle());
                if (hud != null) hud.ShowPickupPopup(LocalizationManager.Tr("FIND_SHRINE"), new Color(0.95f, 0.85f, 0.55f));
                Sound(AudioID.Totem_Activate);
                break;
            }
        }
        RegionChronicle.Note(RegionChronicle.DeadEndFind);
        if (rm != null) rm.UpdateUI();
    }

    private void Sound(string id)
    {
        if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(id))
            AudioManager.Instance.PlaySFX3D(id, transform.position);
    }

    // Taken things leave: shrink into the hand rather than blink out.
    private IEnumerator Lift(GameObject go)
    {
        Vector3 s0 = go.transform.localScale;
        float t = 0f;
        while (t < 1f && go != null)
        {
            t += Time.deltaTime / 0.35f;
            go.transform.localScale = s0 * (1f - Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // The shrine answers with a small warm light that stays: a found shrine is
    // a lit one, and it can be seen from the road at night afterwards.
    private IEnumerator Kindle()
    {
        var go = new GameObject("Shrine Light");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.2f, 0.6f);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.46f);
        l.range = 7f;
        l.shadows = LightShadows.None;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 1.2f;
            l.intensity = Mathf.Lerp(0f, 1.8f, t) * (0.9f + 0.1f * Mathf.Sin(Time.time * 9f));
            yield return null;
        }
        go.AddComponent<FlickeringLight>();
    }

    private void OnDisable() => _hold?.Stop();
}
