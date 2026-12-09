using System.Collections;
using UnityEngine;

// A man sitting against a rock beside the road, too hurt to walk on.
//
// ==== WHAT HE IS FOR ====
//
// Every other thing on the road wants to be killed or looted. He wants
// something FROM the player, and it costs them: the food they need to hold a
// camp is the food he is asking for. Feeding him pays back, but not in a way
// the player can see coming — a letter he was carrying, the place his unit
// buried its stores, the last coins he has — and refusing him costs nothing at
// all, except that Elias hears about it.
//
// ==== WHAT MAKES HIM A PERSON RATHER THAN A VENDOR ====
//
//   * He calls out once when the player comes up the road, and not again.
//   * He is sitting the whole time, and only gets up once he has eaten.
//   * A "no" is not final. Come back with food and he asks again, a little
//     more quietly.
//   * Once fed, he gets to his feet, takes a moment, and walks off down the
//     road away from you. Nobody stands by a road forever.
public class WoundedScout : MonoBehaviour
{
    private Transform _npc;
    private RegionEventSet _set;
    private Animator _anim;
    private bool _called, _talking, _fed, _refusedOnce, _askedWho, _promptShown;

    private const float CallRange = 17f;
    private const float TalkRange = 2.9f;

    public void Init(Transform npc, RegionEventSet set)
    {
        _npc = npc;
        _set = set;
        _anim = npc != null ? npc.GetComponentInChildren<Animator>() : null;
        Sit(true);
    }

    private void Sit(bool on)
    {
        if (_anim == null) return;
        if (AnimatorSafeExtensions.HasParameter(_anim, "IsSitting")) _anim.SetBool("IsSitting", on);
        if (AnimatorSafeExtensions.HasParameter(_anim, "Speed")) _anim.SetFloat("Speed", 0f);
    }

    private void Update()
    {
        if (_fed || _npc == null) return;
        var pc = RegionEventSites.Player;
        if (_talking)
        {
            // Walked off mid-conversation (or died): he lets them go, and the
            // replies close with them, as at the merchant's stall.
            if (pc == null || pc.IsDead || !RegionEventSites.InRange(pc.transform, _npc.position, TalkRange + 4f))
                EndTalk();
            return;
        }
        if (pc == null || pc.IsDead) return;
        Vector3 at = _npc.position;

        if (!_called && RegionEventSites.InRange(pc.transform, at, CallRange))
        {
            _called = true;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.ShowToast(LocalizationManager.Tr("SCOUT_CALL"), 3.2f);
            DialogueLine.Voice(AudioID.Voice_Stranger, _npc);
        }

        bool near = RegionEventSites.InRange(pc.transform, at, TalkRange) && !DialogueChoices.IsOpen && !LoreReader.IsOpen;
        if (near != _promptShown)
        {
            _promptShown = near;
            if (GlobalHUD.Instance != null)
            {
                if (near) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TALK"));
                else GlobalHUD.Instance.HidePrompt();
            }
        }
        if (near && Input.GetKeyDown(KeyCode.E)) StartCoroutine(Talk());
    }

    private void EndTalk()
    {
        StopAllCoroutines();
        DialogueChoices.Close();
        ConversationStage.End();
        _talking = false;
    }

    private IEnumerator Say(string line, string reply)
    {
        DialogueLine.Voice(AudioID.Voice_Stranger, _npc);
        ConversationStage.Line();
        yield return StartCoroutine(DialogueChoices.Ask(line, new[] { reply }, _ => { }, 0));
    }

    private IEnumerator Talk()
    {
        _talking = true;
        _promptShown = false;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        ConversationStage.Begin(_npc, keepHud: true);

        var rm = ResourceManager.Instance;
        int asked = _set != null ? _set.scoutFoodAsked : 15;
        bool first = !_refusedOnce;

        while (true)
        {
            bool canGive = rm != null && rm.runFood >= asked;
            string line = LocalizationManager.Tr(first ? "SCOUT_PLEA" : "SCOUT_PLEA_AGAIN");
            first = false;

            var labels = new System.Collections.Generic.List<string>();
            int give = -1, who = -1, no;
            if (canGive) { give = labels.Count; labels.Add(LocalizationManager.Tr("SCOUT_GIVE", asked)); }
            if (!_askedWho) { who = labels.Count; labels.Add(LocalizationManager.Tr("SCOUT_WHO")); }
            no = labels.Count;
            labels.Add(LocalizationManager.Tr(canGive ? "SCOUT_REFUSE" : "SCOUT_NOTHING"));

            int pick = no;
            DialogueLine.Voice(AudioID.Voice_Stranger, _npc);
            ConversationStage.Line();
            yield return StartCoroutine(DialogueChoices.Ask(line, labels.ToArray(), i => pick = i, no));

            if (pick == who)
            {
                _askedWho = true;
                yield return StartCoroutine(Say(LocalizationManager.Tr("SCOUT_WHO_ANSWER"), LocalizationManager.Tr("SCOUT_CONTINUE")));
                continue;
            }
            if (pick == give && canGive)
            {
                rm.runFood -= asked;
                rm.UpdateUI();
                yield return StartCoroutine(Fed());
                yield break;
            }

            _refusedOnce = true;
            yield return StartCoroutine(Say(LocalizationManager.Tr(canGive ? "SCOUT_REFUSED" : "SCOUT_UNDERSTOOD"),
                                            LocalizationManager.Tr("SCOUT_LEAVE")));
            if (canGive) RegionChronicle.Note(RegionChronicle.ScoutRefused);
            break;
        }

        DialogueChoices.Close();
        ConversationStage.End();
        _talking = false;
    }

    private IEnumerator Fed()
    {
        _fed = true;
        if (_anim != null && AnimatorSafeExtensions.HasParameter(_anim, "Pickup")) _anim.SetTrigger("Pickup");
        if (AudioManager.Instance != null && AudioManager.Instance.HasEvent(AudioID.UI_Click))
            AudioManager.Instance.PlaySFX3D(AudioID.UI_Click, _npc.position);
        yield return new WaitForSeconds(0.9f);

        RegionChronicle.Forget(RegionChronicle.ScoutRefused);
        RegionChronicle.Note(RegionChronicle.ScoutFed);

        string letter = LoreFinds.Take();
        if (letter != null)
        {
            yield return StartCoroutine(Say(LocalizationManager.Tr("SCOUT_THANKS_LETTER"), LocalizationManager.Tr("SCOUT_TAKE_LETTER")));
            DialogueChoices.Close();
            bool closed = false;
            LoreReader.Open(letter, LocalizationManager.Tr("LETTER_KICKER_SCOUT"), () =>
            {
                LoreCodexManager.Unlock(letter);
                RegionChronicle.Note(RegionChronicle.LetterRead);
                closed = true;
            });
            while (!closed) yield return null;
        }
        else if (RegionEventsDirector.Instance != null && !RegionEventsDirector.Instance.TreasureActive)
        {
            yield return StartCoroutine(Say(LocalizationManager.Tr("SCOUT_THANKS_CACHE"), LocalizationManager.Tr("SCOUT_THANKS_OK")));
            DialogueChoices.Close();
            if (!RegionEventsDirector.Instance.RevealTreasureNear(transform.position)) GiveCoins();
        }
        else
        {
            yield return StartCoroutine(Say(LocalizationManager.Tr("SCOUT_THANKS_COINS"), LocalizationManager.Tr("SCOUT_THANKS_OK")));
            GiveCoins();
        }

        DialogueChoices.Close();
        ConversationStage.End();
        _talking = false;
        yield return new WaitForSeconds(1.2f);
        Sit(false);
        yield return new WaitForSeconds(2.4f);   // gets his feet under him
        yield return StartCoroutine(WalkAway());
    }

    private void GiveCoins()
    {
        int d = Mathf.RoundToInt(Random.Range(9, 15) * RegionEventSites.RewardScale());
        if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(d);
        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("SCOUT_COINS_POPUP", d), new Color(0.92f, 0.8f, 0.34f));
    }

    // Down to the road, then along it, away from the player. Eases into a
    // walk and turns along a curve; gone once he is well out of the way.
    private IEnumerator WalkAway()
    {
        if (_npc == null) yield break;
        var pc = RegionEventSites.Player;
        Vector3 toRoad = transform.forward; toRoad.y = 0f; toRoad.Normalize();
        Vector3 along = Vector3.Cross(Vector3.up, toRoad);
        if (pc != null && Vector3.Dot(pc.transform.position - _npc.position, along) > 0f) along = -along;

        Vector3[] legs = { _npc.position + toRoad * 4.5f + along * 2f, _npc.position + toRoad * 4.5f + along * 80f };
        bool hasSpeed = _anim != null && AnimatorSafeExtensions.HasParameter(_anim, "Speed");
        float speed = 0f, walked = 0f;
        const float pace = 1.25f;

        foreach (var target in legs)
        {
            while (_npc != null)
            {
                Vector3 to = target - _npc.position; to.y = 0f;
                if (to.magnitude < 0.6f) break;
                Quaternion want = Quaternion.LookRotation(to.normalized);
                float off = Quaternion.Angle(_npc.rotation, want);
                _npc.rotation = Quaternion.RotateTowards(_npc.rotation, want, Mathf.Lerp(70f, 220f, off / 180f) * Time.deltaTime);
                // Hold back while still turning: a person turns, then goes.
                float aim = pace * Mathf.Clamp01(1f - off / 100f);
                speed = Mathf.MoveTowards(speed, aim, 1.1f * Time.deltaTime);
                Vector3 p = _npc.position + _npc.forward * speed * Time.deltaTime;
                p.y = RegionEventSites.GroundY(p);
                _npc.position = p;
                walked += speed * Time.deltaTime;
                if (hasSpeed) _anim.SetFloat("Speed", speed);

                pc = RegionEventSites.Player;
                if (walked > 40f && (pc == null || (pc.transform.position - _npc.position).sqrMagnitude > 45f * 45f))
                {
                    Destroy(_npc.gameObject);
                    yield break;
                }
                yield return null;
            }
        }
        if (_npc != null) Destroy(_npc.gameObject);
    }

    private void OnDisable()
    {
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
    }
}
