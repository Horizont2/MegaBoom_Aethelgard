using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class MainMenuManager : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI crystalsText;
    public Button continueButton;

    [Header("Extended Menu (all optional)")]
    // NEW GAME button — hard-restart the save. Fires a confirmation
    // dialog first when a save already exists so an accidental click
    // doesn't erase 40 hours of progress.
    public Button newGameButton;
    // CREDITS button — shows the CreditsUI panel.
    public Button creditsButton;
    // QUIT button — closes the application.  Wired to a Yes/No confirm
    // so a stray click on the front page doesn't just kill the game.
    public Button quitButton;
    // Optional confirmation dialog (reused by New Game + Quit).
    public GameObject confirmDialog;
    public TextMeshProUGUI confirmDialogText;
    public Button confirmYesButton;
    public Button confirmNoButton;
    // Heading of the confirm window (optional).
    public TextMeshProUGUI confirmDialogTitle;

    [Header("Eternal Return (New Game+)")]
    // Shown once the ending has been seen. Starts the next cycle: the journey
    // resets like New Game, enemies grow 25% stronger per cycle, and gear,
    // settings and achievements stay with the player.
    public Button eternalReturnButton;
    // Credits panel — CanvasGroup so it can fade cleanly.
    public CreditsUI creditsUI;

    [Header("Scene Settings")]
    public string gameSceneName = "GameScene";
    public string shopSceneName = "ShopScene";
    public string campSceneName = "CampScene";

    [Header("Hero Spawning")]
    public GameObject heroPrefab;
    public GameObject[] weaponPrefabs; // ����'������ ����� ���� ����� � ���������!
    public Transform heroSpawnPoint;
    public RuntimeAnimatorController menuAnimatorController;

    private void Awake()
    {
        // Mark the Continue/Start button label so AutoLocalize never overwrites
        // it — its text is chosen by CheckContinueStatus (Continue vs Start
        // Adventure) and AutoLocalize was reverting it to the baked "Continue"
        // on the boot language-apply, so it read "Продовжити" even before the
        // tutorial was done. Done in Awake so the marker is present before
        // AutoLocalize captures texts.
        if (continueButton != null)
        {
            var lbl = continueButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null && lbl.GetComponent<NoAutoLocalize>() == null)
                lbl.gameObject.AddComponent<NoAutoLocalize>();
        }
        // Same for Eternal Return: its two-line label is built in code.
        if (eternalReturnButton != null)
        {
            var lbl = eternalReturnButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null && lbl.GetComponent<NoAutoLocalize>() == null)
                lbl.gameObject.AddComponent<NoAutoLocalize>();
        }
    }

    private void Start()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        StartCoroutine(AnimateCrystals());
        CheckContinueStatus();
        // The primary action stands apart by being the red button of the
        // column (authored in the scene). The runtime orange glow it used to
        // get on top of that painted over the button and recoloured its label.
        SpawnSelectedHero();
        WireExtendedMenu();

        // Re-evaluate the label on language change (it's excluded from
        // AutoLocalize, so nothing else would refresh it).
        LocalizationManager.OnLanguageChanged += CheckContinueStatus;
    }

    private void OnDestroy()
    {
        LocalizationManager.OnLanguageChanged -= CheckContinueStatus;
        // The dim is a root object now, so it is no longer swept away with the
        // menu's canvas. If the scene changes mid-confirm it has to go with us,
        // or the next scene opens behind a black sheet nothing can dismiss.
        if (quitDimOverlay != null) Destroy(quitDimOverlay);
    }

    // Wire the optional New Game / Credits / Quit buttons + confirm
    // dialog. Everything is null-safe so an old-style menu prefab with
    // only the Continue button still works unchanged.
    private void WireExtendedMenu()
    {
        if (confirmDialog != null) confirmDialog.SetActive(false);

        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(OnNewGameClicked);
        }
        if (creditsButton != null)
        {
            creditsButton.onClick.RemoveAllListeners();
            creditsButton.onClick.AddListener(OnCreditsClicked);
        }
        if (quitButton != null)
        {
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(OnQuitClicked);
        }
        if (eternalReturnButton != null)
        {
            eternalReturnButton.onClick.RemoveAllListeners();
            eternalReturnButton.onClick.AddListener(OnEternalReturnClicked);
        }
        RefreshEternalReturn();
    }

    private void OnNewGameClicked()
    {
        // If nothing to lose, straight through — no confirm popup.
        bool hasProgress = PlayerPrefs.GetInt("TutorialCompleted", 0) == 1
                        || PlayerPrefs.GetInt("HasCampSave", 0) == 1
                        || PlayerPrefs.GetInt("TotalConqueredRegions", 0) > 0;
        if (!hasProgress) { WipeAndStartFresh(); return; }

        ShowConfirmDialog(
            LocalizationManager.Tr("New Game"),
            LocalizationManager.Tr("MENU_CONFIRM_NEW_GAME"),
            LocalizationManager.Tr("MENU_NEW_GAME_YES"),
            onYes: WipeAndStartFresh);
    }

    private void OnQuitClicked()
    {
        // Route through the same two-tap Quit flow so the extended-menu
        // button behaves identically to a scene-wired button.
        QuitGame();
    }

    private void OnCreditsClicked()
    {
        // A credits button is enough: when no panel is wired, one is made on
        // the button's own canvas. CreditsUI builds its text and backdrop
        // itself, the same way the ending's credits do.
        if (creditsUI == null && creditsButton != null)
        {
            var canvas = creditsButton.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                var go = new GameObject("Credits", typeof(RectTransform), typeof(CanvasGroup));
                go.transform.SetParent(canvas.rootCanvas.transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                go.transform.SetAsLastSibling();
                creditsUI = go.AddComponent<CreditsUI>();
            }
        }
        if (creditsUI != null) creditsUI.Open();
    }

    // Confirm window — the one authored in the menu scene (ConfirmNewGame),
    // built from the same sprites and fonts as the settings panel and the
    // menu buttons. The code only fills in the words and hooks the buttons.
    // Cancel is the default (selected, and what Escape does): the other
    // answer erases a save.
    // Falls back to the runtime ConfirmDialog when a scene wires no window.
    private Coroutine confirmAnim;
    private bool confirmOpen;

    private void ShowConfirmDialog(string title, string message, string yesLabel, System.Action onYes, bool gold = false)
    {
        if (confirmDialog == null)
        {
            ConfirmDialog.Show(message, onYes, null, yesLabel, LocalizationManager.Tr("Cancel"));
            return;
        }
        ApplyConfirmVariant(gold);
        if (confirmDialogTitle != null) confirmDialogTitle.text = title.ToUpperInvariant();
        if (confirmDialogText != null) confirmDialogText.text = message;
        SetButtonLabel(confirmYesButton, yesLabel);
        SetButtonLabel(confirmNoButton, LocalizationManager.Tr("Cancel"));

        if (confirmYesButton != null)
        {
            confirmYesButton.onClick.RemoveAllListeners();
            confirmYesButton.onClick.AddListener(() =>
            {
                PlayClickSound();
                confirmOpen = false;
                confirmDialog.SetActive(false);
                onYes?.Invoke();
            });
        }
        if (confirmNoButton != null)
        {
            confirmNoButton.onClick.RemoveAllListeners();
            confirmNoButton.onClick.AddListener(() => { PlayClickSound(); CloseConfirmDialog(); });
        }

        confirmDialog.transform.SetAsLastSibling();
        confirmDialog.SetActive(true);
        confirmOpen = true;
        if (EventSystem.current != null && confirmNoButton != null)
            EventSystem.current.SetSelectedGameObject(confirmNoButton.gameObject);
        if (confirmAnim != null) StopCoroutine(confirmAnim);
        confirmAnim = StartCoroutine(AnimateConfirm(true));
    }

    private void CloseConfirmDialog()
    {
        if (confirmDialog == null || !confirmOpen) return;
        confirmOpen = false;
        if (confirmAnim != null) StopCoroutine(confirmAnim);
        confirmAnim = StartCoroutine(AnimateConfirm(false));
    }

    private static void SetButtonLabel(Button b, string text)
    {
        if (b == null || string.IsNullOrEmpty(text)) return;
        var label = b.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }

    // Fades the dim in and lets the window settle from slightly smaller —
    // the same quick, quiet entrance the settings panel makes.
    private System.Collections.IEnumerator AnimateConfirm(bool open)
    {
        var group = confirmDialog.GetComponent<CanvasGroup>();
        Transform window = confirmDialog.transform.childCount > 0 ? confirmDialog.transform.GetChild(0) : null;
        float from = group != null ? group.alpha : 1f;
        if (open) from = 0f;
        float to = open ? 1f : 0f;
        float dur = open ? 0.18f : 0.12f;
        if (group != null) group.interactable = open;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            if (group != null) group.alpha = Mathf.Lerp(from, to, k);
            if (window != null) window.localScale = Vector3.one * Mathf.Lerp(open ? 0.95f : 1f, open ? 1f : 0.97f, k);
            yield return null;
        }
        if (group != null) { group.alpha = to; group.interactable = true; }
        if (window != null) window.localScale = Vector3.one;
        if (!open) confirmDialog.SetActive(false);
        confirmAnim = null;
    }

    // ==== ETERNAL RETURN (NEW GAME+) ====
    //
    // SaveSlotManager has carried a difficulty tier and EnterNewGamePlus since
    // the start, with nothing that called them, so the "Eternal Return"
    // achievement could not be earned. Once the ending has been seen, the menu
    // offers the next cycle: the journey resets exactly as New Game resets it
    // (camp, regions, mercenaries, diamonds), gear and settings stay as they
    // do there, and so do achievements, which New Game erases. Enemies take
    // the cycle's multiplier in EnemyAI / TutorialBossAI.
    private void RefreshEternalReturn()
    {
        if (eternalReturnButton == null) return;
        bool show = PlayerPrefs.GetInt(ConquestMilestones.EndingSeenKey, 0) == 1;
        eternalReturnButton.gameObject.SetActive(show);
        if (!show) return;

        int next = SaveSlotManager.CurrentDifficultyTier + 1;
        var lbl = eternalReturnButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (lbl != null)
            lbl.text = LocalizationManager.Tr("NG_BUTTON") + "\n<size=60%><color=#CDB57A>"
                     + string.Format(LocalizationManager.Tr("NG_BUTTON_SUB"), CycleLabel(next + 1), BonusPercent(next))
                     + "</color></size>";
    }

    // Cycle I is the first playthrough (tier 0). Roman numerals read as a
    // count of returns; Chinese writes the number.
    private static string CycleLabel(int cycle)
    {
        if (LocalizationManager.CurrentLanguage == (int)LocalizationManager.Lang.Chinese) return cycle.ToString();
        string[] tens = { "", "X", "XX", "XXX" };
        string[] ones = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
        cycle = Mathf.Clamp(cycle, 1, 39);
        return tens[cycle / 10] + ones[cycle % 10];
    }

    private static int BonusPercent(int tier) => Mathf.RoundToInt((SaveSlotManager.ScalingFor(tier) - 1f) * 100f);

    private void OnEternalReturnClicked()
    {
        PlayClickSound();
        int next = SaveSlotManager.CurrentDifficultyTier + 1;
        string cycle = CycleLabel(next + 1);

        // Intro centred; then two columns — what stays, what starts over.
        string[] keeps = LocalizationManager.Tr("NG_KEEPS_LIST").Split('\n');
        string[] resets = LocalizationManager.Tr("NG_RESETS_LIST").Split('\n');
        var sb = new System.Text.StringBuilder();
        sb.Append("<align=center>").Append(string.Format(LocalizationManager.Tr("NG_CONFIRM_BODY"), BonusPercent(next), cycle)).Append("</align>\n\n");
        sb.Append("<align=left><size=80%><b><color=#D8B04A>").Append(LocalizationManager.Tr("NG_KEEPS"))
          .Append("</color><pos=52%><color=#E8A29A>").Append(LocalizationManager.Tr("NG_RESETS")).Append("</color></b></size>");
        int rows = Mathf.Max(keeps.Length, resets.Length);
        for (int i = 0; i < rows; i++)
        {
            sb.Append("\n<size=92%>").Append(i < keeps.Length ? keeps[i] : "")
              .Append("<pos=52%>").Append(i < resets.Length ? resets[i] : "").Append("</size>");
        }

        ShowConfirmDialog(LocalizationManager.Tr("NG_BUTTON"), sb.ToString(),
                          string.Format(LocalizationManager.Tr("NG_CONFIRM_YES"), cycle),
                          onYes: StartEternalReturn, gold: true);
    }

    private void StartEternalReturn()
    {
        int nextTier = SaveSlotManager.CurrentDifficultyTier + 1;

        // Achievements belong to the player, not to the cycle.
        string unlocked = SaveSystem.Current != null ? SaveSystem.Current.unlockedAchievements : "";
        var local = AchievementManager.SnapshotProgress();

        WipeSave();

        if (SaveSystem.Current != null)
        {
            SaveSystem.Current.unlockedAchievements = unlocked;
            SaveSystem.Save();
        }
        AchievementManager.RestoreProgress(local);

        // EnterNewGamePlus raises the tier by one, counts the cycle and earns
        // "Eternal Return"; the wipe took the stored tier, so it is put back
        // one below the target first.
        SaveSlotManager.SetDifficultyTier(nextTier - 1);
        SaveSlotManager.EnterNewGamePlus();
        PlayerPrefs.Save();

        SceneLoader.LoadScene("Lvl_1");
    }

    // The confirm window is shared. Eternal Return wears it gold and a little
    // larger (two columns); everything else gets the authored look back.
    private bool _confirmLookSaved;
    private Vector2 _confirmBaseSize;
    private Color _accentBase, _yesBase, _yesStrokeBase;
    private Image _accentImg, _yesImg, _yesStrokeImg;

    private void ApplyConfirmVariant(bool gold)
    {
        Transform window = confirmDialog.transform.childCount > 0 ? confirmDialog.transform.GetChild(0) : null;
        if (!_confirmLookSaved)
        {
            _confirmLookSaved = true;
            if (window is RectTransform wrt0) _confirmBaseSize = wrt0.sizeDelta;
            Transform accent = window != null ? window.Find("Accent") : null;
            _accentImg = accent != null ? accent.GetComponent<Image>() : null;
            _yesImg = confirmYesButton != null ? confirmYesButton.GetComponent<Image>() : null;
            Transform stroke = confirmYesButton != null ? confirmYesButton.transform.Find("Stroke") : null;
            _yesStrokeImg = stroke != null ? stroke.GetComponent<Image>() : null;
            if (_accentImg != null) _accentBase = _accentImg.color;
            if (_yesImg != null) _yesBase = _yesImg.color;
            if (_yesStrokeImg != null) _yesStrokeBase = _yesStrokeImg.color;
        }
        if (window is RectTransform wrt)
            wrt.sizeDelta = gold ? new Vector2(Mathf.Max(_confirmBaseSize.x, 820f), Mathf.Max(_confirmBaseSize.y, 470f)) : _confirmBaseSize;
        if (_accentImg != null) _accentImg.color = gold ? new Color(0.85f, 0.69f, 0.29f, 0.92f) : _accentBase;
        if (_yesImg != null) _yesImg.color = gold ? new Color(0.47f, 0.36f, 0.12f, 0.95f) : _yesBase;
        if (_yesStrokeImg != null) _yesStrokeImg.color = gold ? new Color(1f, 0.9f, 0.63f, 0.45f) : _yesStrokeBase;
    }

    // Wipes both the JSON save + every PlayerPrefs key we know the
    // game uses, then jumps to the tutorial scene as if it were the
    // very first launch. Kept in one place so future save-key
    // additions have a single place to opt into the wipe.
    private void WipeAndStartFresh()
    {
        WipeSave();
        // Go to the tutorial scene — the very first-launch entry point.
        SceneLoader.LoadScene("Lvl_1");
    }

    private void WipeSave()
    {
        // JSON save — the authoritative one going forward.
        SaveSystem.Reset();

        // Legacy PlayerPrefs — nuke the whole set. Settings (Settings_*
        // prefix + audio volumes) survive: PlayerPrefs has no
        // enumeration API, so we snapshot the ones we want to keep,
        // DeleteAll, then rewrite them.
        var settingsInts = new Dictionary<string, int>();
        var settingsFloats = new Dictionary<string, float>();
        // The full list lives beside the code that reads the keys. This one
        // was a hand-copied subset that had drifted: mouse sensitivity (saved
        // under a different name), photosensitivity, subtitles, aim assist,
        // difficulty and a dozen more were silently reset by every new game.
        string[] intKeys = SettingsApplier.IntKeys;
        string[] floatKeys = SettingsApplier.FloatKeys;
        foreach (var k in intKeys) if (PlayerPrefs.HasKey(k)) settingsInts[k] = PlayerPrefs.GetInt(k);
        foreach (var k in floatKeys) if (PlayerPrefs.HasKey(k)) settingsFloats[k] = PlayerPrefs.GetFloat(k);

        // ==== THE SHOP'S UPGRADES WERE PROMISED TO SURVIVE THIS ====
        //
        // The confirmation says "settings and shop unlocks are kept", and the
        // camp's first speech calls the shop "permanent meta-upgrades for your
        // future runs". DeleteAll took them anyway: weapon and armour
        // ownership, their levels and what was equipped all live in
        // PlayerPrefs. They are carried over now, so the promise is true.
        // Diamonds, the camp, regions and mercenaries reset as stated.
        var gear = SnapshotGear();

        PlayerPrefs.DeleteAll();

        foreach (var kv in settingsInts) PlayerPrefs.SetInt(kv.Key, kv.Value);
        foreach (var kv in settingsFloats) PlayerPrefs.SetFloat(kv.Key, kv.Value);
        RestoreGear(gear);
        PlayerPrefs.Save();
    }

    // Every PlayerPrefs key the shop writes for owned and equipped gear.
    // PlayerPrefs cannot list its keys, so the per-item ones are probed by id
    // (ids are small integers) and the per-slot ones by armour category.
    private static List<string> GearKeys()
    {
        var keys = new List<string>
        {
            "SelectedWeaponID", "EquippedWeaponCategory", "EquippedWeaponDamage", "EquippedWeaponCrit",
            "EquippedWeaponAttackSpeed", "EquippedArmorHealth", "EquippedArmorReduction", "PlayerTotalPower_Gear",
        };
        for (int id = 0; id < 512; id++)
        {
            keys.Add("WeaponUnlocked_" + id); keys.Add("WeaponLevel_" + id);
            keys.Add("ArmorUnlocked_" + id);  keys.Add("ArmorLevel_" + id);
        }
        foreach (var cat in System.Enum.GetNames(typeof(ArmorCategory))) keys.Add("EquippedArmor_" + cat);
        return keys;
    }

    private struct SavedPref { public string key; public int type; public int i; public float f; public string s; }

    // PlayerPrefs has no "what type is this key" call, but each getter
    // returns its default for a key of another type — so a sentinel default
    // tells int, float and string apart.
    private static List<SavedPref> SnapshotGear()
    {
        var list = new List<SavedPref>();
        foreach (var k in GearKeys())
        {
            if (!PlayerPrefs.HasKey(k)) continue;
            int i = PlayerPrefs.GetInt(k, int.MinValue);
            if (i != int.MinValue) { list.Add(new SavedPref { key = k, type = 0, i = i }); continue; }
            float f = PlayerPrefs.GetFloat(k, float.NaN);
            if (!float.IsNaN(f)) { list.Add(new SavedPref { key = k, type = 1, f = f }); continue; }
            list.Add(new SavedPref { key = k, type = 2, s = PlayerPrefs.GetString(k, "") });
        }
        return list;
    }

    private static void RestoreGear(List<SavedPref> list)
    {
        foreach (var p in list)
        {
            if (p.type == 0) PlayerPrefs.SetInt(p.key, p.i);
            else if (p.type == 1) PlayerPrefs.SetFloat(p.key, p.f);
            else PlayerPrefs.SetString(p.key, p.s);
        }
    }

    private System.Collections.IEnumerator AnimateCrystals()
    {
        if (crystalsText == null) yield break;

        int targetCrystals = PlayerPrefs.GetInt("PlayerDiamonds", 0);
        int currentCount = 0;
        float duration = 1.2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            currentCount = (int)Mathf.Lerp(0, targetCrystals, elapsed / duration);
            crystalsText.text = currentCount.ToString("N0");
            yield return null;
        }
        crystalsText.text = targetCrystals.ToString("N0");
    }

    private void SpawnSelectedHero()
    {
        if (heroPrefab != null && heroSpawnPoint != null)
        {
            GameObject currentVisual = Instantiate(heroPrefab, heroSpawnPoint.position, heroSpawnPoint.rotation);
            currentVisual.transform.localScale = new Vector3(1f, 1f, 1f); // ����� ������ �����, ���� �������

            // Բ��: ������� �����, ��� ������� �� ��������������!
            PlayerController pc = currentVisual.GetComponent<PlayerController>();
            if (pc != null) Destroy(pc);

            CharacterController cc = currentVisual.GetComponent<CharacterController>();
            if (cc != null) Destroy(cc);

            Animator anim = currentVisual.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                if (menuAnimatorController != null) anim.runtimeAnimatorController = menuAnimatorController;
                else { anim.SetBoolSafe("IsGrounded", true); anim.SetFloatSafe("Speed", 0f); }
            }

            // ������� ��������� �����
            ModularArmorManager mam = currentVisual.GetComponent<ModularArmorManager>();
            if (mam != null) mam.LoadEquippedArmor();

            // ������� ��������� �����
            Transform socket = FindDeepChild(currentVisual.transform, "handslot.r");
            if (socket == null) socket = FindDeepChild(currentVisual.transform, "RightHand");

            if (socket != null && weaponPrefabs != null && weaponPrefabs.Length > 0)
            {
                int savedWepID = PlayerPrefs.GetInt("SelectedWeaponID", 0);
                if (savedWepID < weaponPrefabs.Length && weaponPrefabs[savedWepID] != null)
                {
                    GameObject wep = Instantiate(weaponPrefabs[savedWepID], socket.position, socket.rotation, socket);
                    wep.transform.SetParent(socket);
                    foreach (var s in wep.GetComponents<MonoBehaviour>()) { if (s != null) s.enabled = false; }
                }
            }
        }
    }

    private Transform FindDeepChild(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name.ToLower() == name.ToLower()) return child;
            Transform r = FindDeepChild(child, name);
            if (r != null) return r;
        }
        return null;
    }

    private void CheckContinueStatus()
    {
        if (continueButton != null)
        {
            bool hasSave = PlayerPrefs.GetInt("HasCampSave", 0) == 1;
            bool tutorialDone = PlayerPrefs.GetInt("TutorialCompleted", 0) == 1;
            // Continue is only meaningful once the tutorial is behind us —
            // otherwise the button loads Lvl_1 anyway (see ContinueGame),
            // so pretend there's no save and show Start Adventure so the
            // label matches what actually happens on click.
            bool showContinue = hasSave && tutorialDone;

            TextMeshProUGUI btnText = continueButton.GetComponentInChildren<TextMeshProUGUI>();
            if (btnText != null) btnText.text = LocalizationManager.Tr(showContinue ? "Continue" : "Start new journey!");

            continueButton.interactable = true;
            CanvasGroup cg = continueButton.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f;

            continueButton.onClick.RemoveAllListeners();
            if (showContinue) continueButton.onClick.AddListener(ContinueGame);
            else continueButton.onClick.AddListener(StartNewRun);
        }

        // New Game sits under Continue and only appears when there is a
        // journey to throw away — the same test OnNewGameClicked uses for its
        // confirmation. With nothing saved, the main button already reads
        // "Start new journey!" and a second button saying the same would only
        // be noise.
        if (newGameButton != null)
        {
            bool hasProgress = PlayerPrefs.GetInt("TutorialCompleted", 0) == 1
                            || PlayerPrefs.GetInt("HasCampSave", 0) == 1
                            || PlayerPrefs.GetInt("TotalConqueredRegions", 0) > 0;
            newGameButton.gameObject.SetActive(hasProgress);
        }

        RefreshEternalReturn();
    }

    private void HideMenuBeforeLoad()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null) canvas.enabled = false;
        else gameObject.SetActive(false);
    }

    private void PlayClickSound() { AudioManager.Instance?.PlayUI(AudioID.UI_Click); }

    public void StartNewRun()
    {
        PlayClickSound();
        PlayerPrefs.DeleteKey("HasCampSave");
        PlayerPrefs.SetInt("IsRunActive", 0);
        PlayerPrefs.SetInt("IsContinuing", 0);
        PlayerPrefs.Save();

        ResourceManager.Instance?.ClearRunInventory();
        HideMenuBeforeLoad();

        if (PlayerPrefs.GetInt("TutorialCompleted", 0) == 0)
        {
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene("Lvl_1");
            else SceneLoader.LoadScene("Lvl_1");
        }
        else
        {
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene(campSceneName);
            else SceneLoader.LoadScene(campSceneName);
        }
    }

    public void ContinueGame()
    {
        PlayClickSound();
        HideMenuBeforeLoad();

        if (PlayerPrefs.GetInt("TutorialCompleted", 0) == 0)
        {
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene("Lvl_1");
            else SceneLoader.LoadScene("Lvl_1");
            return;
        }

        PlayerPrefs.SetInt("IsContinuing", 1);
        PlayerPrefs.Save();

        if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene(campSceneName);
        else SceneLoader.LoadScene(campSceneName);
    }

    public void OpenShop()
    {
        PlayClickSound();
        HideMenuBeforeLoad();

        if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene(shopSceneName);
        else SceneLoader.LoadScene(shopSceneName);
    }

    public void OpenOptions()
    {
        PlayClickSound();
        SettingsUI.Instance?.OpenSettings();
    }

    // Two-tap Quit confirm — no modal dialog. First tap dims the whole
    // menu except the Quit button and swaps the button label to a
    // "really quit?" prompt. Second tap on that same button quits.
    // Escape or a click anywhere else cancels.
    //
    // The scene's Quit button is wired to this method via UnityEvent,
    // and this method is the ONLY entry point (see also OnQuitClicked
    // which routes here too).
    private bool quitConfirming = false;
    private string quitOriginalLabel = null;
    private TextMeshProUGUI quitLabelTMP = null;
    private GameObject quitDimOverlay = null;
    // The button actually armed, which is not always `quitButton` — QuitGame
    // falls back to the focused button when the field was never dragged in.
    // Restoring the wrong one left the armed button permanently non-interactive.
    private Button quitArmedButton = null;
    // Isolate the Quit button on its own render layer while confirming
    // so a dim overlay parented to the root canvas can't visually
    // swallow it. We add a Canvas + GraphicRaycaster to the button on
    // entry and strip them on exit — no permanent prefab change.
    private Canvas quitButtonCanvas = null;
    private GraphicRaycaster quitButtonRaycaster = null;
    private bool quitButtonWasInteractable = true;
    // How the armed Quit looks: the plate turns dark red and its words light,
    // exactly as Give Up does in the pause menu. The authored look is kept to
    // be put back on cancel.
    private Image quitButtonImage = null;
    private Color quitOriginalFill;
    private Color quitOriginalColor;
    private FontStyles quitOriginalStyle;
    private static readonly Color QuitArmedFill = new Color(0.43f, 0.12f, 0.11f, 0.95f);
    private static readonly Color QuitLit = new Color(0.984f, 1f, 0.792f, 1f);

    public void QuitGame()
    {
        PlayClickSound();

        if (quitConfirming)
        {
            // Second tap — actually quit.
            RestoreQuitButton();
            QuitGameConfirmed();
            return;
        }

        // First tap — arm the confirmation.
        Button btn = quitButton;
        if (btn == null && EventSystem.current != null)
        {
            // Fallback if the scene wired Quit via UnityEvent but the
            // designer didn't drag the button into the `quitButton`
            // field — grab the currently-focused button.
            var sel = EventSystem.current.currentSelectedGameObject;
            if (sel != null) btn = sel.GetComponent<Button>();
        }
        if (btn == null) { QuitGameConfirmed(); return; } // nothing to arm — just quit

        quitLabelTMP = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (quitLabelTMP != null)
        {
            quitOriginalLabel = quitLabelTMP.text;
            quitOriginalStyle = quitLabelTMP.fontStyle;
            quitOriginalColor = quitLabelTMP.color;
            // The question big, how to answer it small under it — the same
            // two lines the pause menu's Give Up shows when it is armed. The
            // label's caps style would shout the second line too, so the caps
            // are written into the first line instead while armed.
            quitLabelTMP.fontStyle = quitOriginalStyle & ~FontStyles.UpperCase;
            quitLabelTMP.text = "<b>" + LocalizationManager.Tr("MENU_CONFIRM_QUIT").ToUpperInvariant() + "</b>\n<size=65%>"
                              + LocalizationManager.Tr("MENU_CONFIRM_QUIT_HINT") + "</size>";
            quitLabelTMP.color = QuitLit;
        }
        quitButtonImage = btn.GetComponent<Image>();
        if (quitButtonImage != null)
        {
            quitOriginalFill = quitButtonImage.color;
            quitButtonImage.color = QuitArmedFill;
        }

        quitArmedButton = btn;
        IsolateQuitButton(btn);
        BuildQuitDimOverlay();
        quitConfirming = true;
    }

    // ==== ESCAPE IS THE CANCEL ====
    //
    // The arm used to revert on its own after five seconds, which is long
    // enough to read the prompt and short enough to have already expired by the
    // time the player decides — so the second tap quietly did nothing, or worse,
    // re-armed. A confirmation should wait for an answer. It now waits, and
    // Escape says no, which is what every other dialog in the game does.
    private void Update()
    {
        if (confirmOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            PlayClickSound();
            CloseConfirmDialog();
            return;
        }
        if (!quitConfirming) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            PlayClickSound();
            RestoreQuitButton();
        }
    }

    // Give the Quit button its own Canvas with a higher sortingOrder
    // than the dim overlay's parent canvas, plus its own
    // GraphicRaycaster so clicks route to it. This is what actually
    // keeps the button bright + clickable — previously the button lived
    // deep inside a nested panel and SetAsLastSibling only reordered it
    // within its immediate parent, so the root-canvas overlay drew on
    // top and dimmed everything.
    private void IsolateQuitButton(Button btn)
    {
        if (btn == null) return;
        quitButtonWasInteractable = btn.interactable;
        btn.interactable = true;

        quitButtonCanvas = btn.gameObject.GetComponent<Canvas>();
        if (quitButtonCanvas == null)
            quitButtonCanvas = btn.gameObject.AddComponent<Canvas>();
        quitButtonCanvas.overrideSorting = true;
        quitButtonCanvas.sortingOrder = 32500; // above overlay (32000)

        quitButtonRaycaster = btn.gameObject.GetComponent<GraphicRaycaster>();
        if (quitButtonRaycaster == null)
            quitButtonRaycaster = btn.gameObject.AddComponent<GraphicRaycaster>();
    }

    // ==== THE DIM HAS TO OUTRANK EVERY CANVAS, NOT JUST ONE ====
    //
    // This used to be parented under the Quit button's own root canvas. A menu
    // is not one canvas — the settings panel, the credits panel and the HUD-like
    // overlays each have their own — and a nested canvas only sorts reliably
    // against its own root. Anything drawn on another canvas above it stayed
    // fully bright while the rest of the screen went dark, which is exactly the
    // "not everything dims" report.
    //
    // It is now a top-level Screen Space Overlay canvas of its own. Overlay
    // canvases sort globally by sortingOrder, so 32000 is over every panel in
    // the menu and under the isolated Quit button at 32500 — which is the one
    // thing that must stay lit, because it is where the answer is given.
    private void BuildQuitDimOverlay()
    {
        if (quitDimOverlay != null) Destroy(quitDimOverlay);

        quitDimOverlay = new GameObject("[QuitDim]", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
        var overlayCanvas = quitDimOverlay.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 32000; // below isolated Quit button (32500)

        var rt = quitDimOverlay.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = quitDimOverlay.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.82f);
        img.raycastTarget = true;

        // A click anywhere on the overlay = cancel.
        var overlayBtn = quitDimOverlay.AddComponent<Button>();
        overlayBtn.transition = Selectable.Transition.None;
        overlayBtn.onClick.AddListener(RestoreQuitButton);
    }

    private void RestoreQuitButton()
    {
        quitConfirming = false;
        if (quitLabelTMP != null && quitOriginalLabel != null)
        {
            quitLabelTMP.text = quitOriginalLabel;
            quitLabelTMP.fontStyle = quitOriginalStyle;
            quitLabelTMP.color = quitOriginalColor;
        }
        quitLabelTMP = null;
        quitOriginalLabel = null;
        if (quitButtonImage != null) { quitButtonImage.color = quitOriginalFill; quitButtonImage = null; }
        if (quitDimOverlay != null) { Destroy(quitDimOverlay); quitDimOverlay = null; }

        // Strip the isolation Canvas + Raycaster we added on entry so
        // the button ends the confirm sequence in exactly the state it
        // started in — no leaked components on the prefab.
        if (quitButtonRaycaster != null) { Destroy(quitButtonRaycaster); quitButtonRaycaster = null; }
        if (quitButtonCanvas != null) { Destroy(quitButtonCanvas); quitButtonCanvas = null; }
        if (quitArmedButton != null) quitArmedButton.interactable = quitButtonWasInteractable;
        quitArmedButton = null;
    }

    private void QuitGameConfirmed()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}