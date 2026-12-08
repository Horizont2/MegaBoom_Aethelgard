using UnityEngine;

// "Hold E to …" for the roadside scenes: searching a dead man's coat, digging
// through a prospector's spoil, going through a wrecked wagon.
//
// The same rules as the buried cache, so the game teaches one thing once: the
// prompt shows when you are close, the bar fills while E is held, letting go
// loses a little of it, and a real blow spoils it.
public class HoldToAct
{
    public float seconds = 1.2f;
    public float range = 2.6f;
    public float breakDamage = 6f;
    public string promptKey;
    public string barKey;
    public Color barColor = new Color(0.78f, 0.6f, 0.36f);

    public bool Active { get; private set; }
    public float Progress { get; private set; }

    private bool _promptShown;
    private float _hpAtStart;

    // Call every frame. Returns true on the frame the hold completes.
    public bool Tick(Vector3 at)
    {
        var pc = RegionEventSites.Player;
        if (pc == null || pc.IsDead) { Stop(); return false; }
        bool near = RegionEventSites.InRange(pc.transform, at, range)
                    && !DialogueChoices.IsOpen && !LoreReader.IsOpen && !LoreScroll.PlayerAtOne;

        if (near != _promptShown && !Active)
        {
            _promptShown = near;
            if (GlobalHUD.Instance != null)
            {
                if (near) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr(promptKey));
                // Stepping aside for a letter: the prompt is the letter's now.
                else if (!LoreScroll.PlayerAtOne) GlobalHUD.Instance.HidePrompt();
            }
        }

        if (!near || !Input.GetKey(KeyCode.E))
        {
            if (Active)
            {
                Active = false;
                Progress = Mathf.Max(0f, Progress - 0.2f);
                if (GlobalHUD.Instance != null) GlobalHUD.Instance.HideObjectiveBar();
                _promptShown = false;   // re-show it on the next frame if still close
            }
            return false;
        }

        if (!Active)
        {
            Active = true;
            _hpAtStart = pc.currentHealth;
            _promptShown = false;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        }

        if (_hpAtStart - pc.currentHealth >= breakDamage)
        {
            Active = false;
            Progress = 0f;
            if (GlobalHUD.Instance != null)
            {
                GlobalHUD.Instance.HideObjectiveBar();
                GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("DIG_INTERRUPTED"), new Color(0.85f, 0.4f, 0.3f));
            }
            return false;
        }

        Progress += Time.deltaTime / Mathf.Max(0.2f, seconds);
        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowObjectiveBar(LocalizationManager.Tr(barKey), Mathf.Clamp01(Progress), barColor);
        if (Progress < 1f) return false;

        Stop();
        return true;
    }

    public void Stop()
    {
        if (Active && GlobalHUD.Instance != null) GlobalHUD.Instance.HideObjectiveBar();
        Active = false;
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
    }
}
