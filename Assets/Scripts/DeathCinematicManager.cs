using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using UnityEngine.SceneManagement;

public class DeathCinematicManager : MonoBehaviour
{
    public static DeathCinematicManager Instance;

    [Header("UI References")]
    public GameObject deathCanvas;
    public Image backgroundOverlay;
    public CanvasGroup textCanvasGroup;
    public RectTransform textTransform;
    public CanvasGroup buttonsCanvasGroup;

    // ==== WHAT THE RUN WAS ====
    //
    // The screen used to be "YOU DIED" and two buttons: no word on what killed
    // you, how far you got, or that the backpack is gone. The recap sits under
    // the title in ButtonsContainer, so it arrives with the buttons. All of it
    // is authored in the scene; this only writes the numbers.
    [Header("Run recap")]
    public TextMeshProUGUI causeText;
    [Tooltip("Values in order: time, enemies, level, diamonds, perfect dodges, scrolls.")]
    public TextMeshProUGUI[] statValues = new TextMeshProUGUI[6];
    [Tooltip("Captions in the same order.")]
    public TextMeshProUGUI[] statLabels = new TextMeshProUGUI[6];
    public TextMeshProUGUI killsSubText;
    public TextMeshProUGUI levelSubText;
    [Tooltip("Red strip listing what the backpack held — lost with the run.")]
    public RectTransform lostStrip;
    public TextMeshProUGUI lostLabel;
    [Tooltip("Wood, stone, food slots (each with an Icon and a Count).")]
    public RectTransform[] lostSlots = new RectTransform[3];

    private static readonly string[] s_statKeys =
    {
        "DEATH_RECAP_TIME_SURVIVED", "DEATH_RECAP_ENEMIES", "DEATH_RECAP_LEVEL_REACHED",
        "DEATH_RECAP_DIAMONDS", "DEATH_RECAP_PERFECT_DODGES", "DEATH_RECAP_SCROLLS",
    };

    [Header("Cinematic Settings")]
    public float slowMoTimeScale = 0.2f;
    public float textFadeDuration = 2.5f;
    public float buttonsDelay = 1.5f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
        else if (deathCanvas != null && deathCanvas != gameObject) deathCanvas.SetActive(false);
    }

    public void TriggerDeathCinematic()
    {
        if (AudioManager.Instance != null)
        {
            // Duck the score hard so the game-over stinger reads clearly
            // and the slow-mo doesn't feel like the fight is still going.
            AudioManager.Instance.DuckMusic(0.15f, 0.3f, -1f, 0f);
            AudioManager.Instance.PlaySFX(AudioID.UI_GameOver);
        }
        try { FillRecap(); }
        catch (System.Exception e) { Debug.LogError("[Death] The run recap could not be filled. " + e); }
        StartCoroutine(DeathSequence());
    }

    private void FillRecap()
    {
        string source = RunSession.LastDamageSource;
        if (causeText != null)
            causeText.text = string.IsNullOrEmpty(source)
                ? LocalizationManager.Tr("DEATH_RECAP_CAUSE_UNKNOWN")
                : LocalizationManager.Tr("DEATH_RECAP_CAUSE", LocalizationManager.Tr(source));

        int secs = Mathf.FloorToInt(RunSession.SecondsElapsed);
        string time = secs >= 3600 ? $"{secs / 3600}:{secs / 60 % 60:00}:{secs % 60:00}" : $"{secs / 60}:{secs % 60:00}";
        int level = RunSession.MaxLevelReached;
        var pc = RegionEventSites.Player;
        if (pc != null) level = Mathf.Max(level, pc.currentLevel);

        string[] values =
        {
            time,
            RunSession.Kills.ToString(),
            level.ToString(),
            "+" + RunSession.DiamondsEarned,
            RunSession.PerfectDodges.ToString(),
            RunSession.ScrollsFound.ToString(),
        };
        for (int i = 0; i < values.Length; i++)
        {
            if (statValues != null && i < statValues.Length && statValues[i] != null) statValues[i].text = values[i];
            if (statLabels != null && i < statLabels.Length && statLabels[i] != null) statLabels[i].text = LocalizationManager.Tr(s_statKeys[i]);
        }
        if (killsSubText != null)
            killsSubText.text = RunSession.Elites + RunSession.Bosses > 0
                ? LocalizationManager.Tr("RECAP_ELITES_BOSSES", RunSession.Elites, RunSession.Bosses) : "";
        if (levelSubText != null)
            levelSubText.text = RunSession.LevelUps > 0 ? LocalizationManager.Tr("RECAP_LEVELS_GAINED", RunSession.LevelUps) : "";

        // The backpack goes with the run. Say so, and say what was in it,
        // instead of letting the player find the stash unchanged in camp.
        var rm = ResourceManager.Instance;
        int[] lost = rm != null ? new[] { rm.runWood, rm.runStone, rm.runFood } : new int[3];
        UIIconStrip.Show(lostStrip, lostLabel, LocalizationManager.Tr("BACKPACK_LOST"), lostSlots, lost, "<s>{0}</s>");
    }

    private IEnumerator DeathSequence()
    {
        Time.timeScale = slowMoTimeScale;

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = true;
        else if (deathCanvas != null) deathCanvas.SetActive(true);

        if (backgroundOverlay != null) backgroundOverlay.color = new Color(0f, 0f, 0f, 0f);
        if (textCanvasGroup != null) textCanvasGroup.alpha = 0f;
        if (textTransform != null) textTransform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
        if (buttonsCanvasGroup != null) buttonsCanvasGroup.alpha = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        float elapsed = 0f;

        while (elapsed < textFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / textFadeDuration;

            // Բ��: ����� ����� ��� �� 98% ������ (����� �������)
            if (backgroundOverlay != null) backgroundOverlay.color = new Color(0f, 0f, 0f, t * 0.98f);

            if (textCanvasGroup != null) textCanvasGroup.alpha = t;
            if (textTransform != null) textTransform.localScale = Vector3.Lerp(new Vector3(0.7f, 0.7f, 0.7f), Vector3.one, Mathf.SmoothStep(0f, 1f, t));

            yield return null;
        }

        yield return new WaitForSecondsRealtime(buttonsDelay);

        // NOTE: the code-built DeathRecapPanel was removed — the run
        // recap will be designed in Figma and wired scene-side later.
        // RunSession still tracks the per-run stats so that future panel
        // has data to show.

        elapsed = 0f;
        float buttonsFadeTime = 1f;
        while (elapsed < buttonsFadeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            if (buttonsCanvasGroup != null) buttonsCanvasGroup.alpha = elapsed / buttonsFadeTime;
            yield return null;
        }

        Time.timeScale = 0f;
    }

    // --- Բ��: ����� ����������Ӫ�� ����� ������������ ---
    public void RetryLevel()
    {
        Time.timeScale = 1f;
        if (AudioManager.Instance != null) AudioManager.Instance.UnduckMusic(0.6f);

        // Retry is a FRESH run: the arena reloads (not camp), so the run
        // inventory would otherwise survive the death. Player XP/level/upgrades
        // reset with the new PlayerController, so the backpack must reset too —
        // matches the pause-menu "Restart Run" path and closes a die/retry/
        // extract farm of the previous run's resources.
        if (ResourceManager.Instance != null) ResourceManager.Instance.ClearRunInventory();

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
        else if (deathCanvas != null) deathCanvas.SetActive(false);

        SceneLoader.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ReturnToCamp()
    {
        Time.timeScale = 1f;
        if (AudioManager.Instance != null) AudioManager.Instance.UnduckMusic(0.6f);

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null) canvas.enabled = false;
        else if (deathCanvas != null) deathCanvas.SetActive(false);

        SceneLoader.LoadScene("CampScene");
    }
}