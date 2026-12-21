using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System;

public class GlobalHUD : MonoBehaviour
{
    public static GlobalHUD Instance;

    private Camera mainGameplayCamera;
    private int originalCullingMask;
    private Terrain mainTerrainComponent;

    [Header("Visibility Control")]
    public GameObject[] gameplayPanels;

    [Header("Interaction Prompt")]
    public CanvasGroup promptCanvasGroup;
    public TextMeshProUGUI promptText;
    public float promptFadeSpeed = 5f;
    public float typingSpeed = 0.03f;

    [Header("Level Objective UI")]
    public CanvasGroup objectivePanelGroup;
    public TextMeshProUGUI objectiveText;

    [Header("Boss UI (AAA Style)")]
    public CanvasGroup bossUIGroup;
    public TextMeshProUGUI bossNameText;
    public Image bossHpFill;
    public Image bossHpCatchupFill;

    private float targetBossHpRatio = 1f;
    private Coroutine bossUIFadeRoutine;

    [Header("Cinematic Bars")]
    private RectTransform topCinematicBar;
    private RectTransform bottomCinematicBar;
    private Coroutine barsRoutine;

    [Header("Cinematic Skip Prompt")]
    private CanvasGroup skipPromptGroup;
    private TextMeshProUGUI skipPromptText;
    private Coroutine skipPromptRoutine;

    [Header("Pause Menu Settings")]
    public CanvasGroup pausePanelGroup;
    public GameObject[] pauseButtons;
    public CanvasGroup[] pauseButtonGroups;
    public CanvasGroup giveUpButtonGroup;
    public TextMeshProUGUI giveUpText;
    public float buttonDelay = 0.05f;

    [Header("Global Upgrade Tracking")]
    public GameObject buildWidgetPrefab;
    public Transform widgetContainer;

    [Header("Cinematic Pause (KCD2-style scenery)")]
    [Tooltip("Optional: PauseSceneController in the scene that owns the WaterfallPos camera + scenery. Auto-discovered on first TogglePause if left null.")]
    public PauseSceneController pauseSceneController;

    private bool isPaused = false;
    private bool isConfirmingGiveUp = false;
    private DepthOfField dofEffect;

    private Camera cachedMainCamera;
    private Camera cachedPauseCamera;
    private MonoBehaviour cachedCameraFollow;
    private bool wasPauseSceneActive = false; // Пам'ять про те, чи був увімкнений краєвид

    private Coroutine promptFadeCoroutine;
    private Coroutine promptTypingCoroutine;
    private RenderMode defaultRenderMode;
    private string currentPromptMessage = "";

    private readonly HashSet<GameObject> objectsHiddenByPause = new HashSet<GameObject>();
    private readonly HashSet<GameObject> hiddenByGlobalHUD = new HashSet<GameObject>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null) defaultRenderMode = canvas.renderMode;

        ApplySavedSettings();
        CheckActiveUpgradesOnLoad();

        if (promptCanvasGroup != null) promptCanvasGroup.alpha = 0f;
        if (objectivePanelGroup != null) objectivePanelGroup.alpha = 0f;
        if (bossUIGroup != null) bossUIGroup.alpha = 0f;
        if (pausePanelGroup != null) pausePanelGroup.gameObject.SetActive(false);

        CreateCinematicBarsIfNeeded();
        CreateLowHealthVignetteIfNeeded();
        CreatePickupPopupContainerIfNeeded();
    }

    private void ApplySavedSettings()
    {
        SettingsUI.ApplyFpsLimit(PlayerPrefs.GetInt("Settings_FPSLimit", 1) == 1);
    }

    private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Update()
    {
        if (bossUIGroup != null && bossUIGroup.alpha > 0f)
        {
            if (bossHpFill != null)
            {
                bossHpFill.fillAmount = Mathf.Lerp(bossHpFill.fillAmount, targetBossHpRatio, Time.deltaTime * 10f);
                if (Mathf.Abs(bossHpFill.fillAmount - targetBossHpRatio) < 0.005f)
                    bossHpFill.fillAmount = targetBossHpRatio;
            }

            if (bossHpCatchupFill != null)
            {
                if (bossHpCatchupFill.fillAmount > targetBossHpRatio)
                {
                    bossHpCatchupFill.fillAmount = Mathf.Lerp(bossHpCatchupFill.fillAmount, targetBossHpRatio, Time.deltaTime * 2.5f);
                    if (Mathf.Abs(bossHpCatchupFill.fillAmount - targetBossHpRatio) < 0.005f)
                        bossHpCatchupFill.fillAmount = targetBossHpRatio;
                }
                else
                {
                    bossHpCatchupFill.fillAmount = targetBossHpRatio;
                }
            }
        }

        if (boss2Group != null && boss2Group.alpha > 0f)
        {
            PositionSecondBossBar();
            if (boss2Fill != null)
            {
                boss2Fill.fillAmount = Mathf.Lerp(boss2Fill.fillAmount, targetBoss2HpRatio, Time.deltaTime * 10f);
                if (Mathf.Abs(boss2Fill.fillAmount - targetBoss2HpRatio) < 0.005f)
                    boss2Fill.fillAmount = targetBoss2HpRatio;
            }
            if (boss2Catchup != null)
            {
                if (boss2Catchup.fillAmount > targetBoss2HpRatio)
                {
                    boss2Catchup.fillAmount = Mathf.Lerp(boss2Catchup.fillAmount, targetBoss2HpRatio, Time.deltaTime * 2.5f);
                    if (Mathf.Abs(boss2Catchup.fillAmount - targetBoss2HpRatio) < 0.005f)
                        boss2Catchup.fillAmount = targetBoss2HpRatio;
                }
                else boss2Catchup.fillAmount = targetBoss2HpRatio;
            }
        }

        UpdateLowHealthVignette();
        UpdateStackReadout();

        // Pause key — Escape on keyboard, Start / Options on gamepad.
        if (InputCompat.PauseDown())
        {
            // No pause / no anything while a loading screen is up. Otherwise
            // ESC on the loading fade would open the pause menu behind it and
            // trap the player when the new scene finishes loading.
            if (LoadingManager.Instance != null && LoadingManager.Instance.isLoading) return;

            // Same guard for the intro cinematics — no pause while a story
            // beat is playing (menu intro OR the camp arrival narration).
            if (IntroCinematicManager.IsPlaying) return;
            if (CampDirector.IsPlaying) return;
            // Escape is also the Level 1 cutscene's skip key — without these
            // guards one Escape both skipped the cutscene AND opened the pause
            // (waterfall) camera, which then stuck until Escape was pressed again.
            if (StoryIntroPlayer.IsPlaying) return;
            if (Level1_QuestManager.IntroInProgress) return;
            // A conversation's replies are on screen: Escape is their "leave".
            if (DialogueChoices.IsOpenOrJustClosed) return;
            // A found letter is open: Escape folds it.
            if (LoreReader.IsOpenOrJustClosed) return;

            // ==== NO ESCAPE OUT OF A GUIDED STEP ====
            //
            // The spotlight dims every control except the one the step is
            // about, and it does that by covering them — but Escape is not a
            // control, it is a key, and it went straight past the dim. In the
            // shop that reopened the category grid underneath a spotlight still
            // pointing at a button that was no longer on screen, and neither
            // the guide nor the player could get out of it: the game was stuck.
            //
            // A guided step is a modal state. The key that leaves modal states
            // has to respect it like everything else does.
            if (TutorialSpotlight.IsShowing) return;

            if (SettingsUI.Instance != null && SettingsUI.Instance.settingsPanel != null && SettingsUI.Instance.settingsPanel.activeInHierarchy)
            {
                SettingsUI.Instance.CloseSettings();
                return;
            }

            if (LevelUpManager.IsMenuOpen) return;
            // No pause during the region-victory cinematic — it drives its own
            // timeScale and has a SPACE-to-skip; ESC-pausing broke the sequence.
            if (RegionManager.CinematicActive) return;
            if (MapTableInteract.IsMapActive) return;

            // Camp modal panels handle their own ESC and mark themselves open —
            // swallow the key here so pause menu doesn't cascade in on top.
            if (BarracksUpgradePanel.IsOpen) return;
            if (NoticeBoardManager.IsAnyBoardOpen) return;

            // ==== A REGION PANEL CANNOT LEGITIMATELY BE OPEN DOWN HERE ====
            //
            // MapTableInteract.IsMapActive is checked a few lines above and
            // returns, so by this point the map table is shut. A MapPanelUI
            // still reporting itself open is therefore a leftover, and
            // swallowing the key for it means Escape never reaches the pause
            // menu again.
            //
            // So it is closed, and then the key carries on to the pause menu
            // instead of being eaten. The panel not clearing its own flag is
            // fixed in MapPanelUI.ClosePanel; this is the second lock on the
            // same door, because being unable to pause is much worse than
            // closing a panel that was already shut.
            MapPanelUI mapPanel = FindFirstObjectByType<MapPanelUI>();
            if (mapPanel != null && mapPanel.IsPanelOpen()) mapPanel.ClosePanel();

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "ShopScene")
            {
                // The shop is one screen now (rail, list, card) with no grid
                // to back out to, and its exit button carries an "Esc" chip:
                // the key leaves for the camp, as the button says.
                ShopManager shop = FindFirstObjectByType<ShopManager>();
                if (shop != null)
                {
                    shop.GoToCampScene();
                    return;
                }
            }

            if (sceneName != "Menu")
            {
                TogglePause();
            }
        }
    }

    public void StartTrackingUpgrade(string buildingID, string buildingName, Sprite bIcon, float duration, long startTimeBinary)
    {
        string list = PlayerPrefs.GetString("ActiveUpgradesList", "");
        if (!list.Contains(buildingID))
        {
            list += (string.IsNullOrEmpty(list) ? "" : ",") + buildingID;
            PlayerPrefs.SetString("ActiveUpgradesList", list);
        }

        PlayerPrefs.SetString("UpgName_" + buildingID, buildingName);
        PlayerPrefs.SetFloat("UpgDur_" + buildingID, duration);
        PlayerPrefs.SetString("UpgStart_" + buildingID, startTimeBinary.ToString());
        PlayerPrefs.Save();

        if (buildWidgetPrefab != null && widgetContainer != null)
        {
            GameObject banner = Instantiate(buildWidgetPrefab, widgetContainer);
            ActiveBuildWidget tracker = banner.GetComponent<ActiveBuildWidget>();
            if (tracker != null)
            {
                DateTime startTime = DateTime.FromBinary(startTimeBinary);
                DateTime targetTime = startTime.AddSeconds(duration);
                tracker.Setup(buildingID, buildingName, bIcon, targetTime, duration);
            }
        }
    }

    public void RemoveUpgradeFromList(string buildingID)
    {
        string list = PlayerPrefs.GetString("ActiveUpgradesList", "");
        if (!string.IsNullOrEmpty(list))
        {
            List<string> ids = new List<string>(list.Split(','));
            if (ids.Contains(buildingID))
            {
                ids.Remove(buildingID);
                PlayerPrefs.SetString("ActiveUpgradesList", string.Join(",", ids));
                PlayerPrefs.Save();
            }
        }
    }

    private void CheckActiveUpgradesOnLoad()
    {
        string list = PlayerPrefs.GetString("ActiveUpgradesList", "");
        if (string.IsNullOrEmpty(list)) return;

        string[] ids = list.Split(',');
        foreach (string id in ids)
        {
            if (string.IsNullOrEmpty(id)) continue;

            if (PlayerPrefs.GetInt("IsUpgrading_" + id, 0) == 1)
            {
                string bName = PlayerPrefs.GetString("UpgName_" + id, "Building");
                float dur = PlayerPrefs.GetFloat("UpgDur_" + id, 10f);
                string startStr = PlayerPrefs.GetString("UpgStart_" + id, "0");

                if (long.TryParse(startStr, out long startBin))
                {
                    if (buildWidgetPrefab != null && widgetContainer != null)
                    {
                        GameObject banner = Instantiate(buildWidgetPrefab, widgetContainer);
                        ActiveBuildWidget tracker = banner.GetComponent<ActiveBuildWidget>();
                        if (tracker != null)
                        {
                            DateTime targetTime = DateTime.FromBinary(startBin).AddSeconds(dur);
                            tracker.Setup(id, bName, null, targetTime, dur);
                        }
                    }
                }
            }
            else
            {
                RemoveUpgradeFromList(id);
            }
        }
    }

    private void CreateCinematicBarsIfNeeded()
    {
        if (topCinematicBar != null && bottomCinematicBar != null) return;

        Transform parent = this.transform;

        GameObject topObj = new GameObject("CinematicBar_Top", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        topCinematicBar = topObj.GetComponent<RectTransform>();
        topCinematicBar.SetParent(parent, false);
        topCinematicBar.anchorMin = new Vector2(0, 1);
        topCinematicBar.anchorMax = new Vector2(1, 1);
        topCinematicBar.pivot = new Vector2(0.5f, 0);
        topCinematicBar.sizeDelta = new Vector2(0, 150);
        topCinematicBar.anchoredPosition = new Vector2(0, 150);
        Image topImg = topObj.GetComponent<Image>();
        topImg.color = Color.black;
        topImg.raycastTarget = false;

        GameObject botObj = new GameObject("CinematicBar_Bottom", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bottomCinematicBar = botObj.GetComponent<RectTransform>();
        bottomCinematicBar.SetParent(parent, false);
        bottomCinematicBar.anchorMin = new Vector2(0, 0);
        bottomCinematicBar.anchorMax = new Vector2(1, 0);
        bottomCinematicBar.pivot = new Vector2(0.5f, 1);
        bottomCinematicBar.sizeDelta = new Vector2(0, 150);
        bottomCinematicBar.anchoredPosition = new Vector2(0, -150);
        Image botImg = botObj.GetComponent<Image>();
        botImg.color = Color.black;
        botImg.raycastTarget = false;

        topCinematicBar.SetAsLastSibling();
        bottomCinematicBar.SetAsLastSibling();
    }

    private void CreateSkipPromptIfNeeded()
    {
        if (skipPromptGroup != null) return;

        GameObject host = new GameObject("CinematicSkipPrompt", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform hostRect = host.GetComponent<RectTransform>();
        hostRect.SetParent(this.transform, false);
        hostRect.anchorMin = new Vector2(0.5f, 0);
        hostRect.anchorMax = new Vector2(0.5f, 0);
        hostRect.pivot = new Vector2(0.5f, 0);
        hostRect.sizeDelta = new Vector2(420f, 60f);
        hostRect.anchoredPosition = new Vector2(0, 40f);

        skipPromptGroup = host.GetComponent<CanvasGroup>();
        skipPromptGroup.alpha = 0f;
        skipPromptGroup.interactable = false;
        skipPromptGroup.blocksRaycasts = false;

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
        RectTransform txtRect = txtObj.GetComponent<RectTransform>();
        txtRect.SetParent(hostRect, false);
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        skipPromptText = txtObj.AddComponent<TextMeshProUGUI>();
        AdoptHudFontStyle(skipPromptText);
        skipPromptText.text = LocalizationManager.Tr("Press <b>SPACE</b> to Skip");
        skipPromptText.fontSize = 24f;
        skipPromptText.alignment = TextAlignmentOptions.Center;
        skipPromptText.color = new Color(1f, 0.92f, 0.72f, 0.9f);
        skipPromptText.fontStyle = FontStyles.Normal;
        skipPromptText.raycastTarget = false;

        hostRect.SetAsLastSibling();
    }

    public void ShowSkipPrompt(string customText = null)
    {
        CreateSkipPromptIfNeeded();
        if (skipPromptGroup == null) return;
        if (!string.IsNullOrEmpty(customText) && skipPromptText != null)
            skipPromptText.text = customText;
        if (skipPromptRoutine != null) StopCoroutine(skipPromptRoutine);
        skipPromptRoutine = StartCoroutine(SkipPromptRoutine());
    }

    public void HideSkipPrompt()
    {
        if (skipPromptRoutine != null) StopCoroutine(skipPromptRoutine);
        if (skipPromptGroup != null) StartCoroutine(FadeSkipPromptOut());
    }

    private IEnumerator SkipPromptRoutine()
    {
        float fadeIn = 0.5f;
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.unscaledDeltaTime;
            skipPromptGroup.alpha = Mathf.Lerp(0f, 1f, t / fadeIn);
            yield return null;
        }
        while (true)
        {
            float k = (Mathf.Sin(Time.unscaledTime * 4.5f) + 1f) * 0.5f;
            skipPromptGroup.alpha = Mathf.Lerp(0.55f, 1f, k);
            yield return null;
        }
    }

    private IEnumerator FadeSkipPromptOut()
    {
        float startAlpha = skipPromptGroup.alpha;
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            skipPromptGroup.alpha = Mathf.Lerp(startAlpha, 0f, t / 0.3f);
            yield return null;
        }
        skipPromptGroup.alpha = 0f;
    }

    public void ShowCinematicBars()
    {
        CreateCinematicBarsIfNeeded();
        if (barsRoutine != null) StopCoroutine(barsRoutine);
        barsRoutine = StartCoroutine(AnimateBars(0f));
    }

    public void HideCinematicBars()
    {
        CreateCinematicBarsIfNeeded();
        if (barsRoutine != null) StopCoroutine(barsRoutine);
        barsRoutine = StartCoroutine(AnimateBars(150f));
    }

    private IEnumerator AnimateBars(float targetY)
    {
        if (topCinematicBar == null || bottomCinematicBar == null) yield break;
        float currentTopY = topCinematicBar.anchoredPosition.y;
        float currentBottomY = bottomCinematicBar.anchoredPosition.y;
        float elapsed = 0f;

        while (elapsed < 0.4f)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.4f);
            topCinematicBar.anchoredPosition = new Vector2(0, Mathf.Lerp(currentTopY, targetY, t));
            bottomCinematicBar.anchoredPosition = new Vector2(0, Mathf.Lerp(currentBottomY, -targetY, t));
            yield return null;
        }
    }

    // ==== TWO OVERLORDS, ONE HEALTH BAR ====
    //
    // There has only ever been one boss bar, one targetBossHpRatio and one
    // label. A region that summons two bosses at the same totem — and one
    // does — had them both writing that single bar: the second boss's
    // ShowBossUI overwrote the first one's name and health, and from then on
    // whichever of them was damaged last owned the bar. The player was left
    // watching one bar jump between two fights.
    //
    // Each boss now claims a SLOT, keyed on the boss itself. The first takes
    // the canonical spot; a second gets a bar of the same shape directly
    // below. When the top one dies its slot is not left empty — the survivor
    // is promoted into it, so a single remaining boss is always read where the
    // player's eye already is.
    [SerializeField] private float secondBossBarDrop = 78f;

    private CanvasGroup boss2Group;
    private Image boss2Fill, boss2Catchup;
    private TextMeshProUGUI boss2Label;
    private float targetBoss2HpRatio = 1f;

    private UnityEngine.Object bossOwner1, bossOwner2;
    // Remembered so a pause can put back exactly what was on screen.
    private bool bossBarShown, boss2BarShown;

    public void ShowBossUI(UnityEngine.Object owner, string bossName, float currentHp, float maxHp)
    {
        // A destroyed owner compares equal to null, so a slot whose boss is
        // already gone is free again without anyone having to release it.
        bool slot1Free = bossOwner1 == null || bossOwner1 == owner || !bossBarShown;

        if (!slot1Free && owner != null && EnsureSecondBossBar())
        {
            bossOwner2 = owner;
            boss2BarShown = true;
            boss2Group.alpha = 1f;
            if (boss2Label != null) boss2Label.text = bossName;
            targetBoss2HpRatio = Mathf.Clamp01(maxHp > 0f ? currentHp / maxHp : 1f);
            if (boss2Fill != null) boss2Fill.fillAmount = targetBoss2HpRatio;
            if (boss2Catchup != null) boss2Catchup.fillAmount = targetBoss2HpRatio;
            PositionSecondBossBar();
            return;
        }

        bossOwner1 = owner;
        ShowBossUI(bossName, currentHp, maxHp);
    }

    public void UpdateBossHealth(UnityEngine.Object owner, float currentHp, float maxHp)
    {
        if (owner != null && owner == bossOwner2)
        {
            targetBoss2HpRatio = maxHp > 0f ? currentHp / maxHp : 0f;
            return;
        }
        targetBossHpRatio = maxHp > 0f ? currentHp / maxHp : 0f;
    }

    public void HideBossUI(UnityEngine.Object owner)
    {
        if (owner != null && owner == bossOwner2)
        {
            bossOwner2 = null;
            boss2BarShown = false;
            if (boss2Group != null) boss2Group.alpha = 0f;
            return;
        }

        bossOwner1 = null;

        // Promote the survivor rather than leaving a hole where the first bar
        // was and a lone bar hanging underneath it.
        if (boss2BarShown && bossOwner2 != null)
        {
            bossOwner1 = bossOwner2;
            targetBossHpRatio = targetBoss2HpRatio;
            if (bossNameText != null && boss2Label != null) bossNameText.text = boss2Label.text;
            if (bossHpFill != null) bossHpFill.fillAmount = targetBossHpRatio;
            if (bossHpCatchupFill != null) bossHpCatchupFill.fillAmount = targetBossHpRatio;

            bossOwner2 = null;
            boss2BarShown = false;
            if (boss2Group != null) boss2Group.alpha = 0f;
            return;
        }

        HideBossUI();
    }

    private bool EnsureSecondBossBar()
    {
        if (boss2Group != null) return true;
        if (bossUIGroup == null) return false;

        var clone = Instantiate(bossUIGroup.gameObject, bossUIGroup.transform.parent);
        clone.name = "BossUI_Second";
        clone.SetActive(true);

        boss2Group = clone.GetComponent<CanvasGroup>();
        if (boss2Group == null) boss2Group = clone.AddComponent<CanvasGroup>();
        boss2Group.ignoreParentGroups = true;
        boss2Group.blocksRaycasts = false;
        boss2Group.interactable = false;
        boss2Group.alpha = 0f;

        boss2Fill = MirrorIn(clone.transform, bossUIGroup.transform, bossHpFill != null ? bossHpFill.transform : null)?.GetComponent<Image>();
        boss2Label = MirrorIn(clone.transform, bossUIGroup.transform, bossNameText != null ? bossNameText.transform : null)?.GetComponent<TextMeshProUGUI>();
        boss2Catchup = MirrorIn(clone.transform, bossUIGroup.transform, bossHpCatchupFill != null ? bossHpCatchupFill.transform : null)?.GetComponent<Image>();
        return true;
    }

    // Kept relative to the first bar every frame it is up, so it follows
    // whatever DropBossBar does when the objective bar comes and goes.
    private void PositionSecondBossBar()
    {
        if (boss2Group == null || bossUIGroup == null) return;
        var a = bossUIGroup.transform as RectTransform;
        var b = boss2Group.transform as RectTransform;
        if (a == null || b == null) return;
        b.anchoredPosition = a.anchoredPosition + new Vector2(0f, -secondBossBarDrop);
    }

    public void ShowBossUI(string bossName, float currentHp, float maxHp)
    {
        if (bossUIGroup == null)
        {
            Transform found = transform.Find("BossUI");
            if (found != null) bossUIGroup = found.GetComponent<CanvasGroup>();
        }
        if (bossUIGroup == null)
        {
            Debug.LogWarning("[GlobalHUD] ShowBossUI: bossUIGroup is null — wire it in the inspector.");
            return;
        }

        Transform t = bossUIGroup.transform;
        while (t != null)
        {
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            t = t.parent;
        }

        if (bossUIGroup.transform.childCount > 0)
        {
            for (int i = 0; i < bossUIGroup.transform.childCount; i++)
            {
                bossUIGroup.transform.GetChild(i).gameObject.SetActive(true);
            }
        }

        bossUIGroup.ignoreParentGroups = true;
        bossUIGroup.alpha = 1f;
        bossUIGroup.blocksRaycasts = true;
        bossUIGroup.interactable = true;

        if (bossUIFadeRoutine != null) { StopCoroutine(bossUIFadeRoutine); bossUIFadeRoutine = null; }

        NudgeTimerForBoss(true);   // lift the run timer so the boss bar doesn't overlap it

        if (bossNameText != null) bossNameText.text = bossName;
        targetBossHpRatio = Mathf.Clamp01(maxHp > 0f ? currentHp / maxHp : 1f);
        if (bossHpFill != null) bossHpFill.fillAmount = targetBossHpRatio;
        if (bossHpCatchupFill != null) bossHpCatchupFill.fillAmount = targetBossHpRatio;
        bossBarShown = true;
    }

    public void UpdateBossHealth(float currentHp, float maxHp) { targetBossHpRatio = currentHp / maxHp; }

    // ---- objective bar ------------------------------------------------------
    //
    // A second bar in the boss HP bar's shape, for anything the player has to
    // hold out through — currently breaking a reliquary's seal.
    //
    // It is a CLONE of the boss bar rather than a new widget, and that is the
    // whole point: the player has already learned to read that bar. A bespoke
    // progress meter somewhere else on screen would be a second thing to learn
    // for no reason, and it would not carry the same "this is a fight you are in
    // the middle of" weight.
    //
    // When a real boss turns up while one is running, the BOSS moves down and the
    // objective keeps the usual spot. That way the bar the player is actively
    // driving with their own held key stays where their eye already is.
    [SerializeField] private float bossDropWhenObjectiveShown = 78f;

    private CanvasGroup objectiveBarGroup;
    private Image objectiveBarFill;
    private TextMeshProUGUI objectiveBarLabel;
    private Vector2 bossBarBasePos;
    private bool bossBarDropped;
    private bool objectiveBarVisible;

    public void ShowObjectiveBar(string label, float ratio01, Color tint)
    {
        if (!EnsureObjectiveBar()) return;

        objectiveBarGroup.alpha = 1f;
        if (objectiveBarLabel != null) { objectiveBarLabel.text = label; objectiveBarLabel.color = tint; }
        if (objectiveBarFill != null) { objectiveBarFill.fillAmount = Mathf.Clamp01(ratio01); objectiveBarFill.color = tint; }

        if (!objectiveBarVisible)
        {
            objectiveBarVisible = true;
            DropBossBar(true);
            NudgeTimerForObjective(true);
        }
    }

    public void HideObjectiveBar()
    {
        if (!objectiveBarVisible) return;
        objectiveBarVisible = false;
        if (objectiveBarGroup != null) objectiveBarGroup.alpha = 0f;
        DropBossBar(false);
        NudgeTimerForObjective(false);
    }

    private bool EnsureObjectiveBar()
    {
        if (objectiveBarGroup != null) return true;
        if (bossUIGroup == null) return false;

        var clone = Instantiate(bossUIGroup.gameObject, bossUIGroup.transform.parent);
        clone.name = "ObjectiveBar";
        clone.SetActive(true);

        objectiveBarGroup = clone.GetComponent<CanvasGroup>();
        if (objectiveBarGroup == null) objectiveBarGroup = clone.AddComponent<CanvasGroup>();
        objectiveBarGroup.ignoreParentGroups = true;
        objectiveBarGroup.blocksRaycasts = false;
        objectiveBarGroup.interactable = false;
        objectiveBarGroup.alpha = 0f;

        // Find the clone's equivalents by walking the same child indices as the
        // original. Matching by name would break the moment someone renames a
        // node in the boss bar, and this hierarchy is a copy by construction.
        objectiveBarFill = MirrorIn(clone.transform, bossUIGroup.transform, bossHpFill != null ? bossHpFill.transform : null)?.GetComponent<Image>();
        objectiveBarLabel = MirrorIn(clone.transform, bossUIGroup.transform, bossNameText != null ? bossNameText.transform : null)?.GetComponent<TextMeshProUGUI>();

        // The catch-up fill is the boss bar's delayed red streak. On a progress
        // bar that fills upward it reads as the bar being ahead of itself, so it
        // is switched off rather than driven.
        var catchup = MirrorIn(clone.transform, bossUIGroup.transform, bossHpCatchupFill != null ? bossHpCatchupFill.transform : null);
        if (catchup != null) catchup.gameObject.SetActive(false);

        if (objectiveBarFill == null)
            Debug.LogWarning("[GlobalHUD] Objective bar cloned but its fill image could not be located — " +
                             "the bar will show a label with no progress. Check bossHpFill is wired.");
        return true;
    }

    // Same position in the copied hierarchy as `node` occupies under `origRoot`.
    private static Transform MirrorIn(Transform cloneRoot, Transform origRoot, Transform node)
    {
        if (node == null || origRoot == null) return null;

        var path = new List<int>();
        Transform t = node;
        while (t != null && t != origRoot) { path.Add(t.GetSiblingIndex()); t = t.parent; }
        if (t != origRoot) return null;   // not actually under the boss bar

        Transform cur = cloneRoot;
        for (int i = path.Count - 1; i >= 0; i--)
        {
            if (path[i] < 0 || path[i] >= cur.childCount) return null;
            cur = cur.GetChild(path[i]);
        }
        return cur;
    }

    private void DropBossBar(bool down)
    {
        if (bossUIGroup == null) return;
        var rt = bossUIGroup.transform as RectTransform;
        if (rt == null) return;

        if (down && !bossBarDropped)
        {
            bossBarBasePos = rt.anchoredPosition;
            rt.anchoredPosition = bossBarBasePos + new Vector2(0f, -bossDropWhenObjectiveShown);
            bossBarDropped = true;
        }
        else if (!down && bossBarDropped)
        {
            rt.anchoredPosition = bossBarBasePos;
            bossBarDropped = false;
        }
    }

    public void HideBossUI()
    {
        NudgeTimerForBoss(false);
        bossBarShown = false;
        bossOwner1 = null;
        if (bossUIGroup == null) return;
        if (bossUIFadeRoutine != null) StopCoroutine(bossUIFadeRoutine);
        bossUIFadeRoutine = StartCoroutine(FadeBossUIRoutine(0f));
    }

    // The run timer sits where the boss HP bar appears, so lift it a touch while
    // the boss bar is up and drop it back afterwards.
    [SerializeField] private float bossTimerLift = 70f;
    private RectTransform timerRectForBoss;
    private Vector2 timerBasePosForBoss;
    private bool timerLiftedForBoss;
    // ==== TWO BANNERS, ONE TIMER, AND ONLY ONE OF THEM MOVED IT ====
    //
    // The run timer sits exactly where the top banners appear. The BOSS bar
    // lifted it out of the way; the OBJECTIVE bar — the reliquary vigil, the
    // one the player stares at for twenty-six seconds — never did, so the hold
    // UI landed straight on top of the clock.
    //
    // Both ask for the lift now, through one flag each, and the timer only
    // comes back down when NEITHER wants it up. Refcounting matters here:
    // lighting a vigil during a boss fight and then killing the boss would
    // otherwise drop the timer back under the vigil bar.
    private bool _liftForBoss, _liftForObjective;

    private void NudgeTimerForObjective(bool up)
    {
        _liftForObjective = up;
        ApplyTimerLift();
    }

    private void NudgeTimerForBoss(bool up)
    {
        _liftForBoss = up;
        ApplyTimerLift();
    }

    private void ApplyTimerLift()
    {
        bool up = _liftForBoss || _liftForObjective;
        if (GameManager.Instance == null || GameManager.Instance.timerText == null) return;
        var rt = GameManager.Instance.timerText.rectTransform;
        if (rt == null) return;
        if (timerRectForBoss != rt) { timerRectForBoss = rt; timerBasePosForBoss = rt.anchoredPosition; timerLiftedForBoss = false; }
        if (up && !timerLiftedForBoss)
        {
            timerBasePosForBoss = rt.anchoredPosition;   // capture current rest pos
            // Clamp the lift — 70px read as the timer "flying up" when the boss
            // bar appeared. A small nudge is enough to clear the bar.
            float lift = Mathf.Min(bossTimerLift, 32f);
            rt.anchoredPosition = timerBasePosForBoss + new Vector2(0f, lift);
            timerLiftedForBoss = true;
        }
        else if (!up && timerLiftedForBoss)
        {
            rt.anchoredPosition = timerBasePosForBoss;
            timerLiftedForBoss = false;
        }
    }

    private IEnumerator FadeBossUIRoutine(float targetAlpha)
    {
        while (Mathf.Abs(bossUIGroup.alpha - targetAlpha) > 0.01f)
        {
            bossUIGroup.alpha = Mathf.MoveTowards(bossUIGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 3f);
            yield return null;
        }
        bossUIGroup.alpha = targetAlpha;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(SyncCameraAndVolumeRoutine());

        // The HUD survives the scene; last region's objective must not.
        ClearRegionCard();

        // This HUD outlives the scene, so a boss left mid-fight by a scene
        // change would otherwise keep its slot claimed into the next one.
        bossOwner1 = null;
        bossOwner2 = null;
        bossBarShown = false;
        boss2BarShown = false;
        if (boss2Group != null) boss2Group.alpha = 0f;

        bool isTutorial = (scene.name == "Lvl_1");
        bool showGameplayUI = (scene.name != "Menu" && scene.name != "ShopScene");

        if (gameplayPanels != null)
        {
            foreach (GameObject panel in gameplayPanels)
            {
                if (panel != null)
                {
                    if (isTutorial && (panel.name == "Resources" || panel.name == "MissionUIParent")) panel.SetActive(false);
                    else panel.SetActive(showGameplayUI);
                }
            }
        }

        if (promptCanvasGroup != null) promptCanvasGroup.alpha = 0f;
        HideBossUI();

        if (showGameplayUI)
        {
            if (pickupPopupContainer != null) pickupPopupContainer.gameObject.SetActive(true);
            if (widgetContainer != null) widgetContainer.gameObject.SetActive(true);
        }

        ClearAllPickupPopups();

        if (isPaused)
        {
            isPaused = false;
            Time.timeScale = 1f;
            if (pausePanelGroup != null) { pausePanelGroup.alpha = 0f; pausePanelGroup.gameObject.SetActive(false); }

            objectsHiddenByPause.Clear();
        }
    }

    private IEnumerator SyncCameraAndVolumeRoutine()
    {
        yield return new WaitForSeconds(0.5f);
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = defaultRenderMode;
            canvas.sortingOrder = 50;
            if (defaultRenderMode == RenderMode.ScreenSpaceCamera)
            {
                Camera cam = Camera.main;
                if (cam == null) cam = FindFirstObjectByType<Camera>();
                canvas.worldCamera = cam;
            }
        }

        // Resolve the scene's atmosphere volume DETERMINISTICALLY. This used to
        // walk FindObjectsByType in its arbitrary order and keep the first global
        // volume carrying a DepthOfField, yielding a frame between candidates —
        // so which volume won changed from run to run, and when none matched,
        // `dofEffect` kept pointing at the PREVIOUS scene's destroyed override.
        // That is why the region-map atmosphere effects came up only sometimes.
        dofEffect = null;
        for (int attempt = 0; attempt < 6 && dofEffect == null; attempt++)
        {
            Volume best = null;
            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (v == null || !v.isActiveAndEnabled || !v.isGlobal) continue;
                if (v.profile == null || v.weight <= 0f) continue;
                if (!v.profile.Has<DepthOfField>()) continue;
                // Highest priority wins, ties broken by name so it is stable.
                if (best == null || v.priority > best.priority ||
                    (Mathf.Approximately(v.priority, best.priority) &&
                     string.CompareOrdinal(v.name, best.name) < 0))
                    best = v;
            }

            if (best != null && best.profile.TryGet(out DepthOfField dof)) dofEffect = dof;
            else yield return new WaitForSecondsRealtime(0.15f);   // volume may still be spawning
        }

        if (dofEffect != null)
        {
            bool isShop = SceneManager.GetActiveScene().name == "ShopScene";
            dofEffect.active = isShop || isPaused;
        }
    }

    // Cinematic depth-of-field toggle — lets cutscene code rack the same
    // DoF override the pause/shop screens use, without exposing the field.
    // No-ops safely if the scene's global Volume has no DepthOfField.
    public void SetCinematicDoF(bool on)
    {
        if (dofEffect == null) return;
        // Never fight the pause menu's own DoF state.
        if (!on && isPaused) return;
        dofEffect.active = on;
    }

    public void FadeAndLoadScene(string sceneName)
    {
        if (isPaused) TogglePause();

        SceneLoader.LoadScene(sceneName);
    }

    public void ShowPrompt(string message)
    {
        // Swap [E]/[F]/SPACE/etc. for gamepad button glyphs when a
        // controller is connected (Steam Deck). No-op on keyboard.
        string localised = GamepadGlyphs.Apply(LocalizationManager.Tr(message));
        if (promptCanvasGroup != null && promptCanvasGroup.alpha > 0f && currentPromptMessage == localised) return;
        currentPromptMessage = localised;

        // ФІКС: Примусово вмикаємо об'єкт перед запуском корутин, 
        // якщо його випадково вимкнула інша система (пауза чи катсцена)
        if (promptCanvasGroup != null && !promptCanvasGroup.gameObject.activeSelf)
        {
            promptCanvasGroup.gameObject.SetActive(true);
        }

        if (promptFadeCoroutine != null) StopCoroutine(promptFadeCoroutine);
        if (promptTypingCoroutine != null) StopCoroutine(promptTypingCoroutine);
        promptFadeCoroutine = StartCoroutine(FadeCanvasGroup(1f));
        promptTypingCoroutine = StartCoroutine(TypeTextRoutine(localised, promptText));
    }

    // ==== A PROMPT WAITS TO BE DISMISSED. A TOAST DISMISSES ITSELF. ====
    //
    // ShowPrompt fades in, types, and then does nothing else forever — which is
    // correct for what it was built for ("[E] to open"), because the thing that
    // put it up is the thing that takes it down when the player walks away.
    //
    // The "building upgraded" message is not that. It is a one-shot
    // announcement, nobody owns it, and nobody was ever going to call
    // HidePrompt for it — so it simply stayed on screen for the rest of the
    // session. Announcements need their own call, one that knows when it is
    // finished.
    public void ShowToast(string message, float seconds = 3.5f)
    {
        ShowPrompt(message);
        if (_toastRoutine != null) StopCoroutine(_toastRoutine);
        _toastRoutine = StartCoroutine(ToastRoutine(LocalizationManager.Tr(message), seconds));
    }

    private Coroutine _toastRoutine;

    private IEnumerator ToastRoutine(string shown, float seconds)
    {
        // Unscaled: a toast fires from menus and cutscenes that stop the clock,
        // and one that waits on a stopped clock is exactly the stuck message
        // this replaces.
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }

        // Only clear if it is still OUR message. A real prompt raised in the
        // meantime ("[E] to open") belongs to whatever raised it, and pulling it
        // down here would make interaction prompts flicker off at random.
        if (currentPromptMessage == GamepadGlyphs.Apply(shown)) HidePrompt();
        _toastRoutine = null;
    }

    public void HidePrompt()
    {
        currentPromptMessage = "";
        if (promptFadeCoroutine != null) StopCoroutine(promptFadeCoroutine);
        if (promptTypingCoroutine != null) StopCoroutine(promptTypingCoroutine);
        promptFadeCoroutine = StartCoroutine(FadeCanvasGroup(0f));
    }

    private IEnumerator FadeCanvasGroup(float targetAlpha)
    {
        if (promptCanvasGroup == null) yield break;
        while (Mathf.Abs(promptCanvasGroup.alpha - targetAlpha) > 0.01f)
        {
            promptCanvasGroup.alpha = Mathf.MoveTowards(promptCanvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * promptFadeSpeed);
            yield return null;
        }
        promptCanvasGroup.alpha = targetAlpha;
    }

    private IEnumerator TypeTextRoutine(string message, TextMeshProUGUI textTarget)
    {
        if (textTarget == null) yield break;
        textTarget.text = message;
        textTarget.ForceMeshUpdate();
        int totalChars = textTarget.textInfo.characterCount;
        textTarget.maxVisibleCharacters = 0;
        for (int i = 0; i <= totalChars; i++)
        {
            textTarget.maxVisibleCharacters = i;
            yield return new WaitForSecondsRealtime(typingSpeed);
        }
        textTarget.maxVisibleCharacters = 99999;
    }

    public void CloseAllOtherActivePanels()
    {
        CampBuilding[] buildings = UnityEngine.Object.FindObjectsByType<CampBuilding>(FindObjectsSortMode.None);
        foreach (var b in buildings)
        {
            if (b != null && b.aaaPanel != null && b.aaaPanel.activeSelf)
            {
                b.aaaPanel.SetActive(false);
            }
        }

        GameObject missionBoardCanvas = GameObject.Find("MissionBoardCanvas");
        if (missionBoardCanvas == null) missionBoardCanvas = GameObject.Find("MissionBoard");
        if (missionBoardCanvas != null && missionBoardCanvas.activeSelf)
        {
            missionBoardCanvas.SetActive(false);
        }
    }

    // ==========================================
    // 🎬 AAA СВІТЧ КАМЕР ТА ПАУЗА
    // ==========================================
    public void TogglePause()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        if (currentScene == "Menu" || currentScene == "MainMenu" || currentScene == "ShopScene")
        {
            return;
        }

        if (pausePanelGroup == null) return;

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null && !canvas.enabled) canvas.enabled = true;

        isPaused = !isPaused;

        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);

        // 1. ПОВЕРТАЄМО ВІДОБРАЖЕННЯ UI МЕНЮ
        if (isPaused)
        {
            // Скидаємо стан підтвердження "Are you sure?" — інакше воно зависає
            // з минулого сеансу паузи і при наступному відкритті всі інші кнопки
            // одразу неактивні.
            ResetGiveUpState();
            try { CloseAllOtherActivePanels(); } catch (System.Exception) { }
            StartCoroutine(ShowMenuRoutine());
        }
        else
        {
            ResetGiveUpState();
            StartCoroutine(HideMenuRoutine());
        }

        // НАДІЙНИЙ ПОШУК КОНТРОЛЕРА
        try
        {
            if (pauseSceneController != null && !pauseSceneController.gameObject.scene.IsValid())
            {
                pauseSceneController = null;
            }

            if (pauseSceneController == null)
            {
                pauseSceneController = UnityEngine.Object.FindFirstObjectByType<PauseSceneController>(FindObjectsInactive.Include);
            }
        }
        catch (System.Exception) { }

        // 2. ЧИСТИЙ БЛОК ПАУЗИ (БЕЗ ВІДКЛЮЧЕННЯ ТЕРЕЙНУ)
        if (isPaused)
        {
            if (pauseSceneController != null)
            {
                if (!pauseSceneController.gameObject.activeInHierarchy)
                {
                    pauseSceneController.gameObject.SetActive(true);
                }

                Time.timeScale = 1f;
                try { pauseSceneController.EnterPause(); } catch { }
            }
            else
            {
                Time.timeScale = 0f;
            }
        }
        // Фрагмент методу TogglePause() при виході з паузи:
        else
        {
            if (pauseSceneController != null)
            {
                Time.timeScale = 1f;
                try { pauseSceneController.ExitPause(); } catch { }
            }
            else
            {
                Time.timeScale = 1f;
            }

            // ЖОРСТКИЙ FAILSAFE КАМЕРИ
            CameraFollow camFollow = UnityEngine.Object.FindFirstObjectByType<CameraFollow>(FindObjectsInactive.Include);
            if (camFollow != null) camFollow.SnapToTarget();
        }

        if (dofEffect != null)
        {
            bool isShop = currentScene == "ShopScene";
            dofEffect.active = isShop || isPaused;
        }

        try { ToggleGameplayUIForPause(isPaused); } catch (System.Exception) { }

        // КЕРУВАННЯ КУРСОРOM
        if (currentScene == "ShopScene" || currentScene == "Menu" || currentScene == "MainMenu")
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        else
        {
            Cursor.visible = isPaused;
            Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
        }
    }

    private void ToggleGameplayUIForPause(bool isPausedMenuVisible)
    {
        if (isPausedMenuVisible)
        {
            objectsHiddenByPause.Clear();
            if (gameplayPanels != null)
            {
                foreach (GameObject panel in gameplayPanels)
                {
                    if (panel != null && panel.activeSelf)
                    {
                        objectsHiddenByPause.Add(panel);
                        panel.SetActive(false);
                    }
                }
            }

            if (promptCanvasGroup != null && promptCanvasGroup.gameObject.activeSelf)
            {
                objectsHiddenByPause.Add(promptCanvasGroup.gameObject);
                promptCanvasGroup.gameObject.SetActive(false);
            }
            if (objectivePanelGroup != null && objectivePanelGroup.gameObject.activeSelf)
            {
                objectsHiddenByPause.Add(objectivePanelGroup.gameObject);
                objectivePanelGroup.gameObject.SetActive(false);
            }
            if (bossUIGroup != null && bossUIGroup.gameObject.activeSelf)
            {
                objectsHiddenByPause.Add(bossUIGroup.gameObject);
                bossUIGroup.gameObject.SetActive(false);
            }
            // The cloned bars are siblings of the boss bar, not members of
            // gameplayPanels, so nothing here had ever hidden them — they sat on
            // top of the pause menu. Restored by RestoreBossBarsAfterPause and
            // by ShowObjectiveBar respectively.
            if (boss2Group != null && boss2Group.gameObject.activeSelf)
                boss2Group.gameObject.SetActive(false);
            if (objectiveBarGroup != null && objectiveBarGroup.gameObject.activeSelf)
                objectiveBarGroup.gameObject.SetActive(false);
            if (lowHealthVignette != null && lowHealthVignette.gameObject.activeSelf)
            {
                objectsHiddenByPause.Add(lowHealthVignette.gameObject);
                lowHealthVignette.gameObject.SetActive(false);
            }
            if (pickupPopupContainer != null && pickupPopupContainer.gameObject.activeSelf)
            {
                // Clear live popups before hiding so none is orphaned in
                // the inactive container (see SetGameplayPanelsActive).
                ClearAllPickupPopups();
                objectsHiddenByPause.Add(pickupPopupContainer.gameObject);
                pickupPopupContainer.gameObject.SetActive(false);
            }
            if (widgetContainer != null && widgetContainer.gameObject.activeSelf)
            {
                objectsHiddenByPause.Add(widgetContainer.gameObject);
                widgetContainer.gameObject.SetActive(false);
            }

            PlayerController pc = PlayerController.LocalInstance;
            if (pc == null) pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (pc != null)
            {
                HidePlayerHUDElementForPause(pc.hpFill?.transform);
                HidePlayerHUDElementForPause(pc.dashStaminaFill?.transform);
                HidePlayerHUDElementForPause(pc.xpFill?.transform);
                HidePlayerHUDElementForPause(pc.levelText?.transform);
                HidePlayerHUDElementForPause(pc.crystalText?.transform);
            }
        }
        else
        {
            // ==== THE BOSS BAR CAME BACK LAST, AND SOMETIMES NOT AT ALL ====
            //
            // Restoring the boss bar sat at the BOTTOM of this block, behind a
            // PlayerController lookup and five ForceShowParentPanel calls — and
            // the whole method is invoked inside a `try { } catch { }` that
            // swallows everything. Any one of those steps throwing (a destroyed
            // hpFill, a missing player) skipped every line after it, and the
            // boss bar stayed off for the rest of the fight while the pause menu
            // reported no error at all.
            //
            // It now goes back FIRST, before anything that can throw, and it is
            // restored the way ShowBossUI presents it — parents on, children on,
            // alpha up — rather than by re-enabling one GameObject and hoping
            // the rest of the state survived.
            RestoreBossBarsAfterPause();

            // ЖОРСТКИЙ FAILSAFE: Завжди вмикаємо UI назад, ігноруючи списки "що було вимкнено"
            if (gameplayPanels != null)
            {
                foreach (GameObject panel in gameplayPanels)
                {
                    if (panel != null) panel.SetActive(true);
                }
            }

            PlayerController pc = PlayerController.LocalInstance;
            if (pc == null) pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (pc != null)
            {
                ForceShowParentPanel(pc.hpFill?.transform);
                ForceShowParentPanel(pc.dashStaminaFill?.transform);
                ForceShowParentPanel(pc.xpFill?.transform);
                ForceShowParentPanel(pc.levelText?.transform);
                ForceShowParentPanel(pc.crystalText?.transform);
            }

            // ==========================================
            // ФІКС: Відновлення Subtitle, Квестів та Босів
            // ==========================================
            if (promptCanvasGroup != null) promptCanvasGroup.gameObject.SetActive(true);
            if (objectivePanelGroup != null) objectivePanelGroup.gameObject.SetActive(true);
            if (bossUIGroup != null) bossUIGroup.gameObject.SetActive(true);
            // ==========================================

            if (lowHealthVignette != null) lowHealthVignette.gameObject.SetActive(true);
            if (pickupPopupContainer != null) pickupPopupContainer.gameObject.SetActive(true);
            if (widgetContainer != null) widgetContainer.gameObject.SetActive(true);

            objectsHiddenByPause.Clear();
        }
    }

    private void RestoreBossBarsAfterPause()
    {
        if (bossUIGroup != null)
        {
            // Always put the object back — an invisible bar costs nothing and a
            // missing one costs the fight. Only the alpha is conditional.
            Transform t = bossUIGroup.transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t = t.parent;
            }
            for (int i = 0; i < bossUIGroup.transform.childCount; i++)
                bossUIGroup.transform.GetChild(i).gameObject.SetActive(true);

            bossUIGroup.ignoreParentGroups = true;
            if (bossBarShown)
            {
                if (bossUIFadeRoutine != null) { StopCoroutine(bossUIFadeRoutine); bossUIFadeRoutine = null; }
                bossUIGroup.alpha = 1f;
            }
        }

        if (boss2Group != null)
        {
            if (!boss2Group.gameObject.activeSelf) boss2Group.gameObject.SetActive(true);
            boss2Group.ignoreParentGroups = true;
            boss2Group.alpha = boss2BarShown ? 1f : 0f;
            if (boss2BarShown) PositionSecondBossBar();
        }

        if (objectiveBarGroup != null)
        {
            if (!objectiveBarGroup.gameObject.activeSelf) objectiveBarGroup.gameObject.SetActive(true);
            objectiveBarGroup.ignoreParentGroups = true;
            objectiveBarGroup.alpha = objectiveBarVisible ? 1f : 0f;
        }
    }

    private void ForceShowParentPanel(Transform leaf)
    {
        if (leaf == null) return;
        Transform t = leaf;
        // Йдемо вгору, поки не знайдемо корінь панелі, який лежить прямо під Canvas
        while (t != null && t.parent != null && t.parent.GetComponent<Canvas>() == null)
        {
            t = t.parent;
        }

        if (t != null && t.parent != null && t.parent.GetComponent<Canvas>() != null)
        {
            t.gameObject.SetActive(true); // Вмикаємо саму панель
        }
    }

    private void HidePlayerHUDElementForPause(Transform leaf)
    {
        if (leaf == null) return;
        Transform t = leaf;
        while (t != null && t.parent != null && t.parent.GetComponent<Canvas>() == null)
            t = t.parent;

        if (t == null || t.parent == null || t.parent.GetComponent<Canvas>() == null) return;

        GameObject topPanel = t.gameObject;
        if (topPanel.activeSelf && !objectsHiddenByPause.Contains(topPanel))
        {
            objectsHiddenByPause.Add(topPanel);
            topPanel.SetActive(false);
        }
    }

    private IEnumerator ShowMenuRoutine()
    {
        if (pausePanelGroup == null) yield break;

        if (!pausePanelGroup.gameObject.activeSelf)
            pausePanelGroup.gameObject.SetActive(true);

        pausePanelGroup.blocksRaycasts = true;
        pausePanelGroup.interactable = true;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 5f;
            pausePanelGroup.alpha = Mathf.Lerp(0f, 1f, t);
            yield return null;
        }
        pausePanelGroup.alpha = 1f;
    }

    private IEnumerator HideMenuRoutine()
    {
        if (pausePanelGroup == null) yield break;

        pausePanelGroup.blocksRaycasts = false;
        pausePanelGroup.interactable = false;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 6f;
            pausePanelGroup.alpha = Mathf.Lerp(1f, 0f, t);
            yield return null;
        }

        pausePanelGroup.alpha = 0f;
        pausePanelGroup.gameObject.SetActive(false);
    }

    private IEnumerator AnimateButtonIn(RectTransform btn)
    {
        Vector3 targetScale = Vector3.one;
        float t = 0;
        while (t < 1) { t += Time.unscaledDeltaTime * 5f; float s = Mathf.Sin(t * Mathf.PI * 0.5f + 0.2f) * 1.15f; btn.localScale = new Vector3(s, s, s); yield return null; }
        btn.localScale = targetScale;
    }

    public void OnGiveUpClicked()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);
        string currentScene = SceneManager.GetActiveScene().name;

        if (!isConfirmingGiveUp)
        {
            isConfirmingGiveUp = true;
            if (giveUpText != null)
            {
                // "Sure?" big, the consequence small under it.
                string[] lines = LocalizationManager.Tr((currentScene == "GameScene") ? "You sure?\nAll journey progress will be lost" : "Are you sure?").Split('\n');
                string text = "<b>" + lines[0].ToUpperInvariant() + "</b>";
                for (int i = 1; i < lines.Length; i++) text += "\n<size=70%>" + lines[i] + "</size>";
                giveUpText.text = text;
                giveUpText.color = GiveUpLit;
            }
            SetGiveUpButtonColor(GiveUpArmed);
            foreach (var btn in pauseButtonGroups) { if (btn != null && btn != giveUpButtonGroup) { btn.alpha = 0.3f; btn.interactable = false; } }
        }
        else
        {
            if (currentScene == "GameScene")
            {
                if (ResourceManager.Instance != null) ResourceManager.Instance.ClearRunInventory();
                FadeAndLoadScene("CampScene");
            }
            else FadeAndLoadScene("Menu");
        }
    }

    private void ResetGiveUpState()
    {
        isConfirmingGiveUp = false;
        string currentScene = SceneManager.GetActiveScene().name;
        if (giveUpText != null)
        {
            giveUpText.text = "<b>" + LocalizationManager.Tr((currentScene == "GameScene") ? "Give Up" : "Back to Menu").ToUpperInvariant() + "</b>";
            giveUpText.color = GiveUpRest;
        }
        SetGiveUpButtonColor(GiveUpCalm);
        foreach (var btn in pauseButtonGroups) { if (btn != null) { btn.alpha = 1f; btn.interactable = true; } }
    }

    // The way out of the run is a plain button with muted red words, and
    // turns red itself only once it is asking for the second click.
    private static readonly Color GiveUpRest = new Color(0.91f, 0.64f, 0.6f, 1f);
    private static readonly Color GiveUpLit = new Color(0.984f, 1f, 0.792f, 1f);
    private static readonly Color GiveUpCalm = new Color(0.086f, 0.075f, 0.07f, 0.9f);
    private static readonly Color GiveUpArmed = new Color(0.43f, 0.12f, 0.11f, 0.95f);

    private void SetGiveUpButtonColor(Color c)
    {
        if (giveUpButtonGroup == null) return;
        var img = giveUpButtonGroup.GetComponent<Image>();
        if (img != null) img.color = c;
    }

    // Wire to a "Restart Run" pause-menu button. Only exposed in arena
    // scenes — in camp / shop / menu we no-op so a stray button can't
    // wipe someone's day.
    public void OnRestartRunClicked()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);
        string currentScene = SceneManager.GetActiveScene().name;
        if (currentScene == "Menu" || currentScene == "MainMenu"
            || currentScene == "CampScene" || currentScene == "ShopScene") return;

        if (ResourceManager.Instance != null) ResourceManager.Instance.ClearRunInventory();
        FadeAndLoadScene(currentScene);
    }

    // Wire to a "Quit to Desktop" pause-menu button. Opens a proper
    // Yes/No modal — matches the main-menu confirm dialog rather than
    // the give-up-button two-tap so accidental clicks don't kill the
    // process.
    public void OnQuitToDesktopClicked()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);

        ConfirmDialog.Show(
            LocalizationManager.Tr("Really quit to desktop?"),
            onYes: () =>
            {
                try { SaveSystem.Save(); } catch (System.Exception) { }
                try { PlayerPrefs.Save(); } catch (System.Exception) { }
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            });
    }

    public void SetLevelObjective(string message)
    {
        if (objectiveText != null)
        {
            objectiveText.text = message;
            if (objectivePanelGroup != null) objectivePanelGroup.alpha = 1f;
            return;
        }
        ShowRegionCard(message);
    }

    public void HideLevelObjective()
    {
        if (objectivePanelGroup != null && objectivePanelGroup.alpha > 0) StartCoroutine(HideObjectiveRoutine());
        // The region's objective is done, not withdrawn: strike it through the
        // way a finished mission is, and let the next scene clear it.
        if (_regionCard != null && _regionCard.gameObject.activeInHierarchy) _regionCard.CompleteMission();
    }

    // ==== EVERY TOTEM OBJECTIVE WAS WRITTEN INTO A LABEL THAT DOES NOT EXIST ====
    //
    // objectiveText and objectivePanelGroup are empty on HUD_Canvas, so every
    // line the capture sends here — destroy the anchors 2/4, the shield is
    // down, hold the totem 45%, slay the overlord — went nowhere. The player
    // fought through the whole capture with nothing on screen saying what the
    // fight was or how far along it was.
    //
    // The HUD already has the place objectives are read from: the mission
    // cards in the top-left. So the region gets one of those cards, the same
    // prefab the missions use, at the top of the same column. Its title is the
    // region's name, and it animates in again whenever the stage changes, while
    // a counter ticking inside a stage just updates the line.
    private MissionUIElement _regionCard;
    private string _regionCardStage;
    private string _regionCardText;

    private void ShowRegionCard(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (_regionCard == null)
        {
            var mm = MissionManager.Instance;
            if (mm == null || mm.missionUIPrefab == null || mm.missionUIParent == null) return;
            var go = Instantiate(mm.missionUIPrefab, mm.missionUIParent, false);
            go.name = "RegionObjectiveCard";
            go.transform.SetAsFirstSibling();
            _regionCard = go.GetComponent<MissionUIElement>();
            if (_regionCard == null) { Destroy(go); return; }
            _regionCardStage = null;
            _regionCardText = null;
        }
        if (!_regionCard.gameObject.activeSelf) _regionCard.gameObject.SetActive(true);
        if (message == _regionCardText) return;
        _regionCardText = message;

        string title = RegionCardTitle();
        string stage = StageOf(message);
        if (stage != _regionCardStage)
        {
            _regionCardStage = stage;
            _regionCard.Setup(title, message, 0, 0);
        }
        else _regionCard.Relabel(title, message);
    }

    // The words without the numbers, so "2/4" becoming "3/4" or 45% becoming
    // 46% is the same stage and only the line updates.
    private static string StageOf(string message)
    {
        var sb = new System.Text.StringBuilder(message.Length);
        foreach (char ch in message)
            if (!char.IsDigit(ch) && ch != '%' && ch != '/') sb.Append(ch);
        return sb.ToString().Trim();
    }

    private static string RegionCardTitle()
    {
        var region = GameManager.Instance != null ? GameManager.Instance.currentRegion : null;
        if (region != null && !string.IsNullOrEmpty(region.regionName))
            return LocalizationManager.Tr(region.regionName);
        return LocalizationManager.Tr("Objective");
    }

    private void ClearRegionCard()
    {
        if (_regionCard != null) Destroy(_regionCard.gameObject);
        _regionCard = null;
        _regionCardStage = null;
        _regionCardText = null;
    }

    private IEnumerator HideObjectiveRoutine()
    {
        RectTransform rect = objectivePanelGroup.GetComponent<RectTransform>();
        Vector2 startPos = rect.anchoredPosition;
        float t = 0;
        while (t < 1f) { t += Time.deltaTime * 6f; rect.anchoredPosition = Vector2.Lerp(startPos, startPos + new Vector2(30f, 0), Mathf.Sin(t * Mathf.PI * 0.5f)); yield return null; }
        t = 0;
        Vector2 midPos = rect.anchoredPosition;
        while (t < 1f) { t += Time.deltaTime * 3f; rect.anchoredPosition = Vector2.Lerp(midPos, midPos + new Vector2(-600f, 0), t * t * t); objectivePanelGroup.alpha = 1f - t; yield return null; }
        objectivePanelGroup.alpha = 0f;
        rect.anchoredPosition = startPos;
    }

    public void SetGameplayPanelsActive(bool active)
    {
        if (gameplayPanels != null) { foreach (GameObject panel in gameplayPanels) { if (panel != null) panel.SetActive(active); } }

        TogglePlayerHUDRoots(active);

        if (promptCanvasGroup != null)
        {
            if (!active) { promptCanvasGroup.alpha = 0f; promptCanvasGroup.blocksRaycasts = false; }
        }
        if (objectivePanelGroup != null)
        {
            if (!active) { objectivePanelGroup.alpha = 0f; objectivePanelGroup.blocksRaycasts = false; }
        }
        if (bossUIGroup != null)
        {
            if (!active && FindFirstObjectByType<TutorialBossAI>() == null)
            {
                bossUIGroup.alpha = 0f;
                bossUIGroup.blocksRaycasts = false;
            }
        }
        if (lowHealthVignette != null) lowHealthVignette.gameObject.SetActive(active);
        if (pickupPopupContainer != null)
        {
            // Clear live popups BEFORE deactivating the container. A popup
            // parented under a container that then goes inactive can't
            // finish its fade/destroy cleanly (the child is inactive), so
            // it used to reappear stuck at full alpha when the container
            // came back on — the "+40 Wood stays on screen" bug. Clearing
            // first guarantees no orphan survives the toggle.
            if (!active) ClearAllPickupPopups();
            pickupPopupContainer.gameObject.SetActive(active);
        }

        if (widgetContainer != null) widgetContainer.gameObject.SetActive(active);
    }

    private void TogglePlayerHUDRoots(bool active)
    {
        PlayerController pc = PlayerController.LocalInstance;
        if (pc == null) pc = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (pc == null) return;
        RectTransform hudRect = GetComponent<RectTransform>();
        if (hudRect == null) return;

        ToggleAncestorPanel(pc.hpFill, hudRect, active);
        ToggleAncestorPanel(pc.dashStaminaFill, hudRect, active);
        ToggleAncestorPanel(pc.xpFill, hudRect, active);
        ToggleAncestorPanelText(pc.levelText, hudRect, active);
        ToggleAncestorPanelText(pc.crystalText, hudRect, active);
    }

    private void ToggleAncestorPanel(Image img, RectTransform hudRect, bool active)
    {
        if (img != null) ToggleTopCanvasPanel(img.transform, active);
    }

    private void ToggleAncestorPanelText(TMPro.TextMeshProUGUI txt, RectTransform hudRect, bool active)
    {
        if (txt != null) ToggleTopCanvasPanel(txt.transform, active);
    }

    private void ToggleTopCanvasPanel(Transform leaf, bool active)
    {
        if (leaf == null) return;
        Transform t = leaf;
        while (t != null && t.parent != null && t.parent.GetComponent<Canvas>() == null)
            t = t.parent;
        if (t == null || t.parent == null || t.parent.GetComponent<Canvas>() == null) return;

        GameObject go = t.gameObject;

        if (active)
        {
            if (hiddenByGlobalHUD.Remove(go) && !go.activeSelf) go.SetActive(true);
            return;
        }

        string n = go.name.ToLower();
        bool looksLikeHUDPanel =
            n.Contains("hp") || n.Contains("health") ||
            n.Contains("stamina") || n.Contains("dash") ||
            n.Contains("xp") || n.Contains("level") || n.Contains("lvl") ||
            n.Contains("diamond") || n.Contains("crystal") ||
            n.Contains("hud") || n.Contains("playerui");
        if (!looksLikeHUDPanel) return;

        if (go.activeSelf)
        {
            go.SetActive(false);
            hiddenByGlobalHUD.Add(go);
        }
    }

    private Image lowHealthVignette;
    private float lowHealthAlpha;

    private void CreateLowHealthVignetteIfNeeded()
    {
        if (lowHealthVignette != null) return;
        RectTransform hudRect = GetComponent<RectTransform>();
        if (hudRect == null) return;

        GameObject go = new GameObject("LowHealthVignette");
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(hudRect, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsFirstSibling();

        lowHealthVignette = go.AddComponent<Image>();
        lowHealthVignette.color = new Color(0.6f, 0f, 0.02f, 0f);
        lowHealthVignette.raycastTarget = false;
        lowHealthVignette.maskable = false;
    }

    private float _vignetteRefresh;
    private bool _vignetteEnabled = true;

    private void UpdateLowHealthVignette()
    {
        if (lowHealthVignette == null) return;

        // Cached: this is called unconditionally from Update, and PlayerPrefs is
        // a marshalled native lookup rather than a field read.
        _vignetteRefresh -= Time.unscaledDeltaTime;
        if (_vignetteRefresh <= 0f)
        {
            _vignetteRefresh = 0.5f;
            _vignetteEnabled = PlayerPrefs.GetInt("Settings_LowHpVignette", 1) == 1;
        }

        if (!_vignetteEnabled)
        {
            lowHealthAlpha = Mathf.Lerp(lowHealthAlpha, 0f, Time.unscaledDeltaTime * 8f);
            Color cc = lowHealthVignette.color; cc.a = lowHealthAlpha; lowHealthVignette.color = cc;
            return;
        }

        PlayerController pc = PlayerController.LocalInstance;
        float targetAlpha = 0f;
        if (pc != null && !pc.isCampMode && pc.maxHealth > 0f)
        {
            float ratio = pc.currentHealth / pc.maxHealth;
            if (ratio < 0.25f && ratio > 0f)
            {
                float danger = 1f - (ratio / 0.25f);
                float pulse = (Mathf.Sin(Time.unscaledTime * (3f + danger * 4f)) * 0.5f + 0.5f);
                targetAlpha = Mathf.Lerp(0.08f, 0.28f, danger) * Mathf.Lerp(0.8f, 1f, pulse);
            }
        }
        lowHealthAlpha = Mathf.Lerp(lowHealthAlpha, targetAlpha, Time.unscaledDeltaTime * 8f);
        Color c = lowHealthVignette.color; c.a = lowHealthAlpha; lowHealthVignette.color = c;
    }

    private RectTransform pickupPopupContainer;
    private readonly List<RectTransform> activePickupPopups = new List<RectTransform>();
    // Track popup coroutines separately so ClearAllPickupPopups can
    // stop ONLY the popup animations, not the HUD's own boss-fade /
    // prompt-fade / cinematic-bars / etc coroutines (StopAllCoroutines
    // used to kill everything).
    private readonly List<Coroutine> activePickupCoroutines = new List<Coroutine>();

    // ── Coalescing resource toasts ────────────────────────────────────────
    // Passive income (region map nodes + camp gather buildings) grants a trickle
    // of resources every tick. Spawning a fresh pickup popup per tick flooded the
    // bottom-left and they piled up overlapping. Instead, resource gains COALESCE
    // by label: one growing "+N Wood" toast that accumulates and only fades once
    // that resource stops flowing.
    private class ResourceToast { public RectTransform rt; public TextMeshProUGUI tmp; public int total; public float expire; public Color color; public bool iconOnly; }

    // ==== THE FEED LIVES UNDER THE BACKPACK ====
    //
    // Gains used to print bottom-left, in the same column as the objective
    // cards, and ran over them. They now come up right under the backpack
    // panel they are filling, from a row authored in HUD_Canvas (PickupFeed /
    // FeedRow): the resource's own icon and "+N", stacking downward. Anything
    // without an icon (a heal, a one-off message) uses the same row as text.
    // Without the authored feed the old bottom-left column is built as before.
    [Header("Pickup feed (under the backpack)")]
    public RectTransform pickupFeed;
    public GameObject feedRowTemplate;
    public Sprite woodIcon, stoneIcon, foodIcon, diamondIcon;

    private bool UseAuthoredFeed => pickupFeed != null && feedRowTemplate != null;

    private Sprite IconFor(string key)
    {
        switch (key)
        {
            case "Wood": return woodIcon;
            case "Stone": return stoneIcon;
            case "Food": return foodIcon;
            case "Diamond":
            case "Diamonds": return diamondIcon;
            default: return null;
        }
    }

    private RectTransform NewFeedRow(string name, Sprite icon, out TextMeshProUGUI label)
    {
        GameObject go = Instantiate(feedRowTemplate, pickupPopupContainer, false);
        go.name = name;
        go.SetActive(true);
        label = go.GetComponentInChildren<TextMeshProUGUI>(true);
        Image img = go.GetComponentInChildren<Image>(true);
        if (img != null) { img.sprite = icon; img.enabled = icon != null; }
        // Text-only rows use the room the icon would have taken.
        if (label != null && icon == null) label.rectTransform.offsetMax = new Vector2(0f, label.rectTransform.offsetMax.y);
        return (RectTransform)go.transform;
    }
    private readonly Dictionary<string, ResourceToast> resourceToasts = new Dictionary<string, ResourceToast>();
    private const float RESOURCE_TOAST_HOLD = 1.6f;


    // ==== DO NOT BUILD A TMP MATERIAL AT RUNTIME. BORROW ONE. ====
    //
    // These labels are created with AddComponent<TextMeshProUGUI>() and then
    // had an outline set on them, and that one line has been breaking
    // purchases across the whole game.
    //
    // outlineWidth's setter instances a material off the font's own material.
    // With no font asset there is nothing to instance from and it throws
    // ArgumentNullException; give it a font and it still throws, now a
    // NullReferenceException from inside SetOutlineThickness, because a TMP
    // added this frame has not finished standing itself up. Either way the
    // exception lands in the middle of somebody's transaction.
    //
    // It damaged a lot, because SpendStashResources subtracts the resources
    // FIRST and then asks for a "-50 Wood" line. The coalescing branch reuses a
    // live toast and never touched this, so a spend only died when it was the
    // first of its resource in the last 1.6 seconds - intermittent, and fatal
    // to the region upgrade, which is the first thing most sessions buy.
    //
    // So nothing is instanced any more. The label takes the font AND the
    // material off a label authored in this HUD, which already has both, and
    // already has whatever outline the game's text uses. It is one assignment,
    // it cannot throw, and it makes these lines match the rest of the HUD
    // rather than approximate it.
    private TMP_Text _styleSource;

    private TMP_Text StyleSource()
    {
        if (_styleSource != null) return _styleSource;

        foreach (var t in GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null) continue;
            if (t.font == null || t.fontSharedMaterial == null) continue;
            _styleSource = t;
            break;
        }
        return _styleSource;
    }

    private void AdoptHudFontStyle(TMP_Text tmp)
    {
        if (tmp == null) return;

        var src = StyleSource();
        if (src == null)
        {
            Debug.LogWarning("[GlobalHUD] No authored TMP label in this HUD to take a font from, so runtime " +
                             "labels fall back to whatever TMP hands them.", this);
            return;
        }

        tmp.font = src.font;
        tmp.fontSharedMaterial = src.fontSharedMaterial;
    }

    public void ShowResourceGain(int amount, string label, Color color) => ShowResourceGain(amount, label, color, null);

    // iconKey: "Wood", "Stone", "Food" or "Diamonds" — with an icon the row
    // reads "+N [icon]" and the word is not needed.
    public void ShowResourceGain(int amount, string label, Color color, string iconKey)
    {
        if (!gameObject.activeInHierarchy || amount == 0) return;
        CreatePickupPopupContainerIfNeeded();
        if (pickupPopupContainer == null) return;

        if (resourceToasts.TryGetValue(label, out var existing) && existing != null && existing.rt != null)
        {
            existing.total += amount;
            existing.color = color;
            existing.expire = Time.unscaledTime + RESOURCE_TOAST_HOLD;
            ApplyResourceToastText(existing, label);
            return;
        }

        if (UseAuthoredFeed)
        {
            Sprite icon = IconFor(iconKey);
            RectTransform row = NewFeedRow("ResourceToast_" + label, icon, out TextMeshProUGUI rowText);
            var rowToast = new ResourceToast { rt = row, tmp = rowText, total = amount, color = color, iconOnly = icon != null,
                                               expire = Time.unscaledTime + RESOURCE_TOAST_HOLD };
            resourceToasts[label] = rowToast;
            ApplyResourceToastText(rowToast, label);
            RestackResourceToasts();
            return;
        }

        GameObject go = new GameObject("ResourceToast_" + label);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(pickupPopupContainer, false);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(400f, 36f);

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        AdoptHudFontStyle(tmp);
        tmp.fontSize = 26f; tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Left; tmp.raycastTarget = false;

        var toast = new ResourceToast { rt = rt, tmp = tmp, total = amount, color = color, expire = Time.unscaledTime + RESOURCE_TOAST_HOLD };
        resourceToasts[label] = toast;
        ApplyResourceToastText(toast, label);
        RestackResourceToasts();
    }

    private void ApplyResourceToastText(ResourceToast t, string label)
    {
        if (t == null || t.tmp == null) return;
        string sign = t.total > 0 ? "+" : "";
        t.tmp.text = t.iconOnly ? $"{sign}{t.total}" : $"{sign}{t.total} {label}";
        Color c = t.color; c.a = 1f; t.tmp.color = c;
    }

    private void TickResourceToasts()
    {
        if (resourceToasts.Count == 0) return;
        bool removed = false;
        var toRemove = s_toastKeyScratch;
        toRemove.Clear();
        foreach (var kv in resourceToasts)
        {
            var t = kv.Value;
            if (t == null || t.rt == null) { toRemove.Add(kv.Key); continue; }
            float remain = t.expire - Time.unscaledTime;
            if (remain <= 0f) { if (t.rt != null) Destroy(t.rt.gameObject); toRemove.Add(kv.Key); removed = true; }
            else if (remain < 0.4f && t.tmp != null)
            {
                Color c = t.tmp.color; c.a = remain / 0.4f; t.tmp.color = c; // fade out
            }
        }
        for (int i = 0; i < toRemove.Count; i++) resourceToasts.Remove(toRemove[i]);
        if (removed) RestackResourceToasts();
    }

    private static readonly List<string> s_toastKeyScratch = new List<string>(8);

    // ==== TWO STACKS WERE SHARING ONE COLUMN ====
    //
    // The bottom-left feed is written by two systems that knew nothing about
    // each other, both parented to pickupPopupContainer and both stepping 36px
    // from Y = 0: the coalescing resource toasts counted UPWARD (i * 36), and
    // the one-shot pickup popups counted DOWNWARD ((n-1-i) * 36). Every row
    // therefore had two claimants, and a chest that pays supplies AND diamonds
    // AND xp in the same second printed them on top of one another. Whichever
    // lost looked like it had never been logged at all — which is the report:
    // some reliquary chests seem to log nothing.
    //
    // One layout function for the whole feed, called by both. Resource toasts
    // sit at the bottom because they persist and grow in place; one-shot
    // popups ride above them.
    private void RestackResourceToasts() => RestackHudFeed();
    private void RestackPickupPopups() => RestackHudFeed();

    private const float FEED_ROW_HEIGHT = 36f;

    private void RestackHudFeed()
    {
        for (int i = activePickupPopups.Count - 1; i >= 0; i--)
            if (activePickupPopups[i] == null) activePickupPopups.RemoveAt(i);

        // The authored feed hangs under the backpack and grows downward; the
        // old bottom-left column grows upward.
        float step = UseAuthoredFeed ? -FEED_ROW_HEIGHT : FEED_ROW_HEIGHT;
        int row = 0;
        foreach (var kv in resourceToasts)
        {
            var t = kv.Value;
            if (t == null || t.rt == null) continue;
            t.rt.anchoredPosition = new Vector2(0f, row * step);
            row++;
        }
        for (int i = 0; i < activePickupPopups.Count; i++)
        {
            var rt = activePickupPopups[i];
            if (rt == null) continue;
            rt.anchoredPosition = new Vector2(0f, row * step);
            row++;
        }
    }

    // ==== THE STACK MULTIPLIER HAD NO READOUT ANYWHERE ====
    //
    // PlayerController.CheckStack computes the count, picks the tier (x2 at 15
    // enemies, x4 at 20, x5 at 30), really does multiply melee damage by it, and
    // formats a coloured string into `stackText`. That field is null on the
    // Player prefab AND explicitly overridden back to null in GameScene, which
    // is the only gameplay scene — so the whole readout has been dead.
    //
    // Wading into a crowd is the game's central risk/reward proposition, and
    // taking it currently quintuples the player's damage with nothing on screen
    // to say so. The difference between "I am being mobbed" and "I am winning"
    // is one number.
    //
    // Built here rather than authored because the HUD already builds the
    // low-health vignette and the pickup container the same way, and because a
    // runtime label cannot be overridden back to null by a scene.
    private TextMeshProUGUI stackReadout;
    private CanvasGroup stackReadoutGroup;

    private void CreateStackReadoutIfNeeded()
    {
        if (stackReadout != null) return;
        RectTransform hudRect = GetComponent<RectTransform>();
        if (hudRect == null) return;

        GameObject go = new GameObject("StackReadout");
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(hudRect, false);
        // Centred, a little above the crosshair line: close enough to the fight
        // to be read without looking away from it.
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 210f);
        rt.sizeDelta = new Vector2(520f, 60f);

        stackReadoutGroup = go.AddComponent<CanvasGroup>();
        stackReadoutGroup.alpha = 0f;
        stackReadoutGroup.interactable = false;
        stackReadoutGroup.blocksRaycasts = false;

        stackReadout = go.AddComponent<TextMeshProUGUI>();
        stackReadout.fontSize = 34f;
        stackReadout.alignment = TextAlignmentOptions.Center;
        stackReadout.raycastTarget = false;
        stackReadout.enableWordWrapping = false;
        stackReadout.color = Color.white;

        // Handing it to the player means CheckStack keeps owning the wording and
        // the colour tiers — one place decides what the stack says.
        var pc = PlayerController.LocalInstance;
        if (pc != null && pc.stackText == null) pc.stackText = stackReadout;
    }

    private void UpdateStackReadout()
    {
        var pc = PlayerController.LocalInstance;
        if (pc == null) return;

        CreateStackReadoutIfNeeded();
        if (stackReadout == null || stackReadoutGroup == null) return;

        // Re-claim after a scene change: LocalInstance is a new player, and its
        // own stackText is null again.
        if (pc.stackText == null) pc.stackText = stackReadout;

        // Only while there is a crowd worth naming. "STACK: 0 | x1" parked on
        // screen for the whole run is noise, and noise is what a HUD element
        // stops being read as.
        float want = pc.currentStack >= 5 ? 1f : 0f;
        stackReadoutGroup.alpha = Mathf.MoveTowards(stackReadoutGroup.alpha, want, 4f * Time.unscaledDeltaTime);

        // A tier change deserves to be felt, not just read. Scales down from a
        // punch rather than growing into one, so the beat lands immediately.
        if (pc.currentMultiplier != _lastStackTier)
        {
            _lastStackTier = pc.currentMultiplier;
            _stackPunch = pc.currentMultiplier > 1 ? 1f : 0f;
        }
        // ==== WRITING localScale DIRTIES THE WHOLE CANVAS ====
        //
        // This ran unconditionally, every frame, including the minutes at a time
        // when _stackPunch has been exactly zero. Assigning localScale on a
        // RectTransform under a Canvas marks that canvas dirty and forces a
        // batch rebuild, and HUD_Canvas carries 42 CanvasRenderers — so a punch
        // animation that is idle almost all of the time was rebuilding 42
        // graphics sixty times a second.
        //
        // Guarded on the value actually changing. _lastPunch is needed as well
        // as _stackPunch so the frame that lands ON zero still gets written and
        // the scale is left at exactly 1 rather than a hair above it.
        float punch = Mathf.MoveTowards(_stackPunch, 0f, 3f * Time.unscaledDeltaTime);
        if (!Mathf.Approximately(punch, _stackPunch) || !Mathf.Approximately(punch, _lastAppliedPunch))
        {
            _stackPunch = punch;
            _lastAppliedPunch = punch;
            stackReadout.rectTransform.localScale = Vector3.one * (1f + punch * 0.35f);
        }
    }

    private int _lastStackTier = 1;
    private float _stackPunch;
    private float _lastAppliedPunch = -1f;

    private void CreatePickupPopupContainerIfNeeded()
    {
        if (pickupPopupContainer != null) return;
        if (UseAuthoredFeed) { pickupPopupContainer = pickupFeed; return; }
        RectTransform hudRect = GetComponent<RectTransform>();
        if (hudRect == null) return;

        GameObject go = new GameObject("PickupPopupContainer");
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.SetParent(hudRect, false);
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(60f, 270f);
        rt.sizeDelta = new Vector2(400f, 300f);
        pickupPopupContainer = rt;
    }

    // Hard cap on concurrent pickup popups. Prevents the "wall of text"
    // stack when the player rapidly picks up dozens of resources.
    private const int MAX_PICKUP_POPUPS = 8;

    public void ShowPickupPopup(string text, Color color)
    {
        if (!gameObject.activeInHierarchy) return;
        CreatePickupPopupContainerIfNeeded();
        if (pickupPopupContainer == null) return;

        // Kill oldest until we're under the cap. Prevents unbounded growth
        // if pickups fire faster than the fade lifetime (e.g. clearing a
        // pile of gems).
        for (int i = activePickupPopups.Count - 1; i >= 0; i--)
        {
            if (activePickupPopups[i] == null) activePickupPopups.RemoveAt(i);
        }
        while (activePickupPopups.Count >= MAX_PICKUP_POPUPS)
        {
            var oldest = activePickupPopups[0];
            activePickupPopups.RemoveAt(0);
            if (oldest != null) Destroy(oldest.gameObject);
        }

        activePickupCoroutines.Add(StartCoroutine(PickupPopupRoutine(text, color)));
    }

    private IEnumerator PickupPopupRoutine(string text, Color color)
    {
        GameObject go;
        RectTransform rt;
        TextMeshProUGUI tmp;
        if (UseAuthoredFeed)
        {
            rt = NewFeedRow("PickupPopup", null, out tmp);
            go = rt.gameObject;
            if (tmp != null) { tmp.text = text; tmp.color = color; }
        }
        else
        {
            go = new GameObject("PickupPopup");
            rt = go.AddComponent<RectTransform>();
            rt.SetParent(pickupPopupContainer, false);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(400f, 36f);
            rt.anchoredPosition = new Vector2(0f, 0f);

            tmp = go.AddComponent<TextMeshProUGUI>();
            AdoptHudFontStyle(tmp);
            tmp.text = text;
            tmp.fontSize = 26f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.raycastTarget = false;
        }

        activePickupPopups.Add(rt);
        RestackPickupPopups();

        // Triple-guard cleanup so a popup can NEVER stick on screen:
        //   1. The lifecycle loop below (1.8s, unscaled) — normal path.
        //   2. A realtime failsafe coroutine (2.2s) — survives
        //      Time.timeScale==0 pauses/cutscenes.
        //   3. A native scheduled Destroy(go, 5f) — fires even if BOTH
        //      coroutines are stopped/orphaned (scene edge, container
        //      toggle). Uses scaled time, so it covers normal gameplay
        //      (timeScale=1); the realtime failsafe covers the paused
        //      case. Between the three, every path is destroyed.
        activePickupCoroutines.Add(StartCoroutine(PickupPopupFailsafeRoutine(go, rt, 2.2f)));
        Destroy(go, 5f);

        const float lifetime = 1.8f;
        float t = 0f;
        Vector2 startScale = Vector2.one * 0.7f;
        rt.localScale = startScale;

        while (t < lifetime)
        {
            // rt / tmp may have been destroyed by ClearAllPickupPopups —
            // bail cleanly instead of hitting a null-deref on the next
            // frame's access.
            if (rt == null || tmp == null) yield break;

            t += Time.unscaledDeltaTime;
            float k = t / lifetime;
            if (k < 0.12f) rt.localScale = Vector3.LerpUnclamped(startScale, Vector3.one * 1.05f, k / 0.12f);
            else if (k < 0.22f) rt.localScale = Vector3.LerpUnclamped(Vector3.one * 1.05f, Vector3.one, (k - 0.12f) / 0.1f);
            else rt.localScale = Vector3.one;

            Color cc = tmp.color;
            cc.a = k > 0.7f ? Mathf.Lerp(1f, 0f, (k - 0.7f) / 0.3f) : 1f;
            tmp.color = cc;

            yield return null;
        }

        activePickupPopups.Remove(rt);
        if (go != null) Destroy(go);
        RestackPickupPopups();
    }

    // Realtime destroy — survives Time.timeScale==0 pauses.
    private IEnumerator PickupPopupFailsafeRoutine(GameObject go, RectTransform rt, float delayRealtime)
    {
        yield return new WaitForSecondsRealtime(delayRealtime);
        if (go != null)
        {
            if (rt != null) activePickupPopups.Remove(rt);
            Destroy(go);
            RestackPickupPopups();
        }
    }

    // Prune stale null entries — the failsafe Destroy above may leave holes
    // in activePickupPopups if a coroutine was cancelled mid-lifetime.
    private void LateUpdate()
    {
        for (int i = activePickupPopups.Count - 1; i >= 0; i--)
            if (activePickupPopups[i] == null) activePickupPopups.RemoveAt(i);
        TickResourceToasts();
        KeepPromptOffPanels();
    }

    // ==== A PROMPT DOES NOT BELONG ON TOP OF A PANEL ====
    //
    // "[E] Talk to Elias" stayed up when the notice board opened next to him,
    // and sat across the board's own "Esc Close". The prompt is owned by
    // whatever put it up, and that thing does not know a panel opened. So
    // while a panel or the pause is up the prompt is held invisible, and it
    // comes back afterwards if its owner still wants it (a HidePrompt in the
    // meantime clears the message and it stays gone).
    private bool _promptHeldByPanel;

    private void KeepPromptOffPanels()
    {
        if (promptCanvasGroup == null) return;
        bool panel = isPaused || NoticeBoardManager.IsAnyBoardOpen || BarracksUpgradePanel.IsOpen
                     || DialogueChoices.IsOpen || PauseSceneController.IsPauseActive;
        if (panel)
        {
            if (promptCanvasGroup.alpha > 0f) { promptCanvasGroup.alpha = 0f; _promptHeldByPanel = true; }
        }
        else if (_promptHeldByPanel)
        {
            _promptHeldByPanel = false;
            if (!string.IsNullOrEmpty(currentPromptMessage)) promptCanvasGroup.alpha = 1f;
        }
    }



    private void ClearAllPickupPopups()
    {
        // Only stop the popup coroutines — not every routine on the HUD.
        // Previously this called StopAllCoroutines() which nuked
        // bossUIFadeRoutine, promptFadeCoroutine, promptTypingCoroutine,
        // cinematic bar routines, skip-prompt routines, etc.
        for (int i = 0; i < activePickupCoroutines.Count; i++)
        {
            if (activePickupCoroutines[i] != null) StopCoroutine(activePickupCoroutines[i]);
        }
        activePickupCoroutines.Clear();

        for (int i = 0; i < activePickupPopups.Count; i++)
        {
            if (activePickupPopups[i] == null) continue;
            Destroy(activePickupPopups[i].gameObject);
        }
        activePickupPopups.Clear();
        if (pickupPopupContainer != null)
        {
            for (int i = pickupPopupContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = pickupPopupContainer.GetChild(i).gameObject;
                if (child == feedRowTemplate) continue;   // the authored row everything is cloned from
                Destroy(child);
            }
        }
        resourceToasts.Clear(); // coalescing toasts live in the same container
    }
}