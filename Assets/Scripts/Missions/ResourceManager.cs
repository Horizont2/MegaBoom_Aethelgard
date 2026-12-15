using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class ResourceManager : MonoBehaviour
{
    public static ResourceManager Instance;

    [Header("STASH (����� � �����)")]
    public int stashWood = 0;
    public int stashStone = 0;
    public int stashFood = 0;
    public int diamonds = 0;

    [Header("Base Capacities (�����)")]
    public int baseMaxWood = 200;
    public int baseMaxStone = 100;
    public int baseMaxFood = 50;
    public int extraCapacity = 0;

    [Header("RUN INVENTORY (ǳ����� � �������)")]
    public int runWood = 0;
    public int runStone = 0;
    public int runFood = 0;

    [Header("Backpack Capacities (������)")]
    public int baseRunMaxWood = 100;
    public int baseRunMaxStone = 50;
    public int baseRunMaxFood = 30;
    public int extraRunCapacity = 0;

    [Header("UI Texts")]
    public TextMeshProUGUI inventoryTitleText;
    public TextMeshProUGUI woodText;
    public TextMeshProUGUI stoneText;
    public TextMeshProUGUI foodText;
    public TextMeshProUGUI diamondsText;

    [Header("UI Fills (���������� ������ ��������)")]
    public Image woodFill;
    public Image stoneFill;
    public Image foodFill;
    public float fillLerpSpeed = 5f;

    [Header("UI Popups")]
    public ResourcePopup woodPopup;
    public ResourcePopup stonePopup;
    public ResourcePopup foodPopup;

    private bool isCamp => SceneManager.GetActiveScene().name == "CampScene";

    // ������� ��� ���������� �������� �������� ������, ��� ���� �� ����������� ���� �� ����
    private Dictionary<TextMeshProUGUI, Coroutine> activeTextTweens = new Dictionary<TextMeshProUGUI, Coroutine>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            // Hand our inspector wiring to the survivor before dying.
            //
            // WHY: the HUD prefab carries this component, so every scene brings a
            // fresh copy wired to ITS widgets — and the first one ever created is
            // the one that lives forever. If a later scene's HUD is wired even
            // slightly differently (a counter added, a field left empty in an
            // older prefab instance), the survivor keeps pointing at whatever it
            // was born with. That is how "the bar filled but the numbers did not"
            // happens: one reference resolved and the other did not.
            //
            // Adopting anything the survivor is missing costs nothing and removes
            // a whole class of silent, scene-order-dependent HUD failures.
            Instance.AdoptMissingReferencesFrom(this);
            Destroy(gameObject);
            return;
        }

        LoadStash();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (isCamp) ClearRunInventory();
        // Kill any in-flight resource popup on scene change so the
        // floating +X / -X text from the previous scene doesn't ride
        // along to the new HUD.
        if (woodPopup  != null) woodPopup.ForceHide();
        if (stonePopup != null) stonePopup.ForceHide();
        if (foodPopup  != null) foodPopup.ForceHide();
        UpdateUI();
    }

    private void AdoptMissingReferencesFrom(ResourceManager other)
    {
        if (other == null) return;
        if (inventoryTitleText == null) inventoryTitleText = other.inventoryTitleText;
        if (woodText == null) woodText = other.woodText;
        if (stoneText == null) stoneText = other.stoneText;
        if (foodText == null) foodText = other.foodText;
        if (diamondsText == null) diamondsText = other.diamondsText;
        if (woodFill == null) woodFill = other.woodFill;
        if (stoneFill == null) stoneFill = other.stoneFill;
        if (foodFill == null) foodFill = other.foodFill;
        if (woodPopup == null) woodPopup = other.woodPopup;
        if (stonePopup == null) stonePopup = other.stonePopup;
        if (foodPopup == null) foodPopup = other.foodPopup;
        _lastShown = -1;   // force the counters to redraw against the new widgets
    }

    private void Update()
    {
        int targetWood = isCamp ? stashWood : runWood;
        int targetStone = isCamp ? stashStone : runStone;
        int targetFood = isCamp ? stashFood : runFood;

        // The counters are redrawn from HERE, next to the bars, and not only from
        // UpdateUI.
        //
        // The bars were lerped every frame while the numbers were written only by
        // whoever remembered to call UpdateUI — so any path that changed a total
        // without that call left a bar creeping up beside a stale number, which is
        // exactly what the chest payout looked like. Sharing one per-frame pass
        // makes the two physically incapable of disagreeing, and the change guard
        // means it still costs nothing on the frames where nothing moved.
        RefreshCounters();

        if (woodFill != null)
            woodFill.fillAmount = Mathf.Lerp(woodFill.fillAmount, (float)targetWood / GetCurrentMax("Wood"), Time.deltaTime * fillLerpSpeed);

        if (stoneFill != null)
            stoneFill.fillAmount = Mathf.Lerp(stoneFill.fillAmount, (float)targetStone / GetCurrentMax("Stone"), Time.deltaTime * fillLerpSpeed);

        if (foodFill != null)
            foodFill.fillAmount = Mathf.Lerp(foodFill.fillAmount, (float)targetFood / GetCurrentMax("Food"), Time.deltaTime * fillLerpSpeed);

        if (diamondTweenTimer < 1f && diamondsText != null)
        {
            diamondTweenTimer = Mathf.Min(1f, diamondTweenTimer + Time.unscaledDeltaTime / DIAMOND_TWEEN_DURATION);
            // Ease-out cubic so the counter races and settles.
            float k = 1f - Mathf.Pow(1f - diamondTweenTimer, 3f);
            int shown = Mathf.RoundToInt(Mathf.Lerp(diamondTweenFrom, diamondTweenTo, k));
            diamondsText.text = shown.ToString();   // the diamond icon beside it says what it is
            // Small punch on the text when a change fires — modest to avoid
            // motion sickness on repeated pickups.
            float pulseK = diamondTweenTimer < 0.25f ? diamondTweenTimer / 0.25f : 1f - (diamondTweenTimer - 0.25f) / 0.75f;
            float scale = 1f + pulseK * 0.10f;
            diamondsText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            if (diamondTweenTimer >= 1f)
                diamondsText.rectTransform.localScale = Vector3.one;
        }
    }

    private int GetCurrentMax(string type)
    {
        return isCamp ? GetMax(type) : GetRunMax(type);
    }

    public void SetExtraCapacity(int bonusAmount)
    {
        extraCapacity = bonusAmount;
        UpdateUI();
    }

    public int GetMax(string type)
    {
        if (type == "Wood") return baseMaxWood + extraCapacity;
        if (type == "Stone") return baseMaxStone + extraCapacity;
        if (type == "Food") return baseMaxFood + extraCapacity;
        return 999999;
    }

    public void SetExtraRunCapacity(int bonusAmount)
    {
        extraRunCapacity = bonusAmount;
        UpdateUI();
    }

    public int GetRunMax(string type)
    {
        if (type == "Wood") return baseRunMaxWood + extraRunCapacity;
        if (type == "Stone") return baseRunMaxStone + extraRunCapacity;
        if (type == "Food") return baseRunMaxFood + extraRunCapacity;
        return 999;
    }

    public void AddRunResources(int addWood, int addStone, int addFood)
    {
        if (isCamp) return;

        int oldWood = runWood;
        int oldStone = runStone;
        int oldFood = runFood;

        runWood = Mathf.Min(runWood + addWood, GetRunMax("Wood"));
        runStone = Mathf.Min(runStone + addStone, GetRunMax("Stone"));
        runFood = Mathf.Min(runFood + addFood, GetRunMax("Food"));

        int actualAddedWood = runWood - oldWood;
        int actualAddedStone = runStone - oldStone;
        int actualAddedFood = runFood - oldFood;

        // Route every resource delta through GlobalHUD's polished
        // left-side pickup toast. The old per-resource popup objects
        // (woodPopup / stonePopup / foodPopup) are still bounced for the
        // counter "pop" effect but no longer drive the small +N text —
        // that path now lives entirely in ShowPickupPopup so only ONE
        // toast appears per change, on every scene.
        if (actualAddedWood > 0)
        {
            ShowResourceToast(actualAddedWood, "Wood", new Color(0.85f, 0.6f, 0.35f));
            BounceText(woodText);
        }
        if (actualAddedStone > 0)
        {
            ShowResourceToast(actualAddedStone, "Stone", new Color(0.8f, 0.8f, 0.85f));
            BounceText(stoneText);
        }
        if (actualAddedFood > 0)
        {
            ShowResourceToast(actualAddedFood, "Food", new Color(0.7f, 0.95f, 0.5f));
            BounceText(foodText);
        }

        UpdateUI();
    }

    public void AddStashResources(int addWood, int addStone, int addFood)
    {
        int oldWood = stashWood; int oldStone = stashStone; int oldFood = stashFood;

        stashWood = Mathf.Min(stashWood + addWood, GetMax("Wood"));
        stashStone = Mathf.Min(stashStone + addStone, GetMax("Stone"));
        stashFood = Mathf.Min(stashFood + addFood, GetMax("Food"));

        int actualAddedWood = stashWood - oldWood;
        int actualAddedStone = stashStone - oldStone;
        int actualAddedFood = stashFood - oldFood;

        if (actualAddedWood > 0)
        {
            ShowResourceToast(actualAddedWood, "Wood", new Color(0.85f, 0.6f, 0.35f));
            BounceText(woodText);
        }
        if (actualAddedStone > 0)
        {
            ShowResourceToast(actualAddedStone, "Stone", new Color(0.8f, 0.8f, 0.85f));
            BounceText(stoneText);
        }
        if (actualAddedFood > 0)
        {
            ShowResourceToast(actualAddedFood, "Food", new Color(0.7f, 0.95f, 0.5f));
            BounceText(foodText);
        }

        SaveStash();
        UpdateUI();
    }

    public bool CanAffordStash(int costWood, int costStone, int costFood)
    {
        return (stashWood >= costWood && stashStone >= costStone && stashFood >= costFood);
    }

    // Mercenary system's currency helpers. Diamonds are the "gold" pool for
    // hiring/upgrading mercs and paying campaign rewards — kept in the
    // existing diamonds field so we don't add a second stashed currency.
    public bool CanAffordDiamonds(int cost)
    {
        return diamonds >= cost;
    }

    public void SpendDiamonds(int cost)
    {
        if (cost <= 0) return;
        diamonds -= cost;
        if (diamonds < 0) diamonds = 0;
        ShowResourceToast(-cost, "Diamonds", new Color(0.7f, 0.85f, 1f));
        PlaySpendSound();
        SaveStash();
        UpdateUI();
    }

    public void AddDiamonds(int amount)
    {
        if (amount <= 0) return;
        diamonds += amount;
        if (diamonds >= 2000) AchievementSystem.Unlock("DEEP_POCKETS");
        ShowResourceToast(amount, "Diamonds", new Color(0.7f, 0.85f, 1f));
        SaveStash();
        UpdateUI();
    }

    public void SpendStashResources(int costWood, int costStone, int costFood)
    {
        stashWood -= costWood;
        stashStone -= costStone;
        stashFood -= costFood;

        if (costWood > 0)  ShowResourceToast(-costWood,  "Wood",  new Color(0.85f, 0.6f, 0.35f));
        if (costStone > 0) ShowResourceToast(-costStone, "Stone", new Color(0.8f, 0.8f, 0.85f));
        if (costFood > 0)  ShowResourceToast(-costFood,  "Food",  new Color(0.7f, 0.95f, 0.5f));

        if (costWood > 0 || costStone > 0 || costFood > 0) PlaySpendSound();
        SaveStash();
        UpdateUI();
    }

    // The spend sound belongs HERE, not at each call site.
    //
    // Every purchase in the game funnels through these two methods, but the sound
    // was played by hand wherever someone remembered — the barracks rows and the
    // shop had it, camp building upgrades had it, and region upgrades, barracks
    // building upgrades and everything added later did not. Playing it at the
    // choke point means no future spend can be silent by omission.
    //
    // De-duplicated within a frame so a purchase that spends wood, stone and food
    // — or a call site that still plays its own — makes one sound rather than a
    // stack of them.
    private static int s_lastSpendFrame = -1;

    private void PlaySpendSound()
    {
        if (Time.frameCount == s_lastSpendFrame) return;
        s_lastSpendFrame = Time.frameCount;
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Purchase);
    }

    // What a bank of the backpack actually did: what went into the stash and
    // how many diamonds the overflow turned into.
    public struct BankReport
    {
        public int wood, stone, food, bonusDiamonds;
        public bool Any => wood + stone + food + bonusDiamonds > 0;
    }

    public void EvacuateRunToStash() => EvacuateRunToStashReport();

    public BankReport EvacuateRunToStashReport()
    {
        int maxW = GetMax("Wood");
        int maxS = GetMax("Stone");
        int maxF = GetMax("Food");

        // Clamped: a stash already over its cap (the cap can shrink) must not
        // make "what to store" negative, which took resources OUT of the stash
        // and counted them twice as overflow diamonds.
        int woodToStore = Mathf.Clamp(maxW - stashWood, 0, runWood);
        int stoneToStore = Mathf.Clamp(maxS - stashStone, 0, runStone);
        int foodToStore = Mathf.Clamp(maxF - stashFood, 0, runFood);

        stashWood += woodToStore;
        stashStone += stoneToStore;
        stashFood += foodToStore;

        int excessWood = runWood - woodToStore;
        int excessStone = runStone - stoneToStore;
        int excessFood = runFood - foodToStore;

        int bonusDiamonds = (excessWood / 5) + (excessStone / 3) + (excessFood / 2);
        diamonds += bonusDiamonds;

        // A successful extraction ends the run too — bank this run's
        // tallies into the career totals before clearing it out.
        RunSession.CommitToCareer();
        RunSession.End();

        ClearRunInventory();
        SaveStash();
        return new BankReport { wood = woodToStore, stone = stoneToStore, food = foodToStore, bonusDiamonds = bonusDiamonds };
    }

    // Bank the backpack at the cart WITHOUT leaving.
    //
    // Dying used to erase everything carried, which makes exploring strictly
    // worse than not exploring: the further you push after a good chest, the more
    // you stand to lose, so the correct play is to walk straight home the moment
    // anything valuable lands. That is the opposite of what a chest is for.
    //
    // The cart fixes it by being a SAVE POINT rather than only an exit. Carrying
    // is still a risk — the walk back to the cart is the risk — but the risk is
    // now a run of your choosing between two banks instead of the whole session.
    // Returns what was actually stored; anything over the stash cap stays in the
    // backpack rather than evaporating, and is worth diamonds on a real
    // extraction.
    public bool StowRunToStash(out int storedWood, out int storedStone, out int storedFood)
    {
        storedWood = Mathf.Clamp(Mathf.Min(GetMax("Wood") - stashWood, runWood), 0, runWood);
        storedStone = Mathf.Clamp(Mathf.Min(GetMax("Stone") - stashStone, runStone), 0, runStone);
        storedFood = Mathf.Clamp(Mathf.Min(GetMax("Food") - stashFood, runFood), 0, runFood);

        if (storedWood + storedStone + storedFood <= 0) return false;

        stashWood += storedWood;
        stashStone += storedStone;
        stashFood += storedFood;
        runWood -= storedWood;
        runStone -= storedStone;
        runFood -= storedFood;

        if (storedWood > 0) { ShowResourceToast(storedWood, "Wood", new Color(0.85f, 0.6f, 0.35f)); BounceText(woodText); }
        if (storedStone > 0) { ShowResourceToast(storedStone, "Stone", new Color(0.8f, 0.8f, 0.85f)); BounceText(stoneText); }
        if (storedFood > 0) { ShowResourceToast(storedFood, "Food", new Color(0.7f, 0.95f, 0.5f)); BounceText(foodText); }

        SaveStash();
        UpdateUI();
        return true;
    }

    public void ClearRunInventory()
    {
        runWood = 0; runStone = 0; runFood = 0;
        UpdateUI();
    }

    public void UpdateUI()
    {
        if (inventoryTitleText != null)
        {
            // Route through Tr — the walker only handles labels whose
            // text stays put at scene load, but this method rewrites
            // the title every stash update. Without Tr the UK/RU/etc.
            // player would see the label flash back to English on any
            // resource change.
            inventoryTitleText.text = LocalizationManager.Tr(isCamp ? "CAMP STASH" : "BACKPACK");
        }

        RefreshCounters(force: true);

        // Diamond text is handled by the tween in Update — start a new
        // tween from the currently-displayed number to the new total so
        // gains and spends are legible rather than jumping.
        StartDiamondTween(diamonds);
    }

    // Writes the three "( n / max )" counters. Cheap to call every frame: it
    // fingerprints what it last drew and returns immediately when nothing moved,
    // so the string building only happens on the frames a total actually changed.
    private long _lastShown = -1;

    private void RefreshCounters(bool force = false)
    {
        bool camp = isCamp;
        int w = camp ? stashWood : runWood;
        int s = camp ? stashStone : runStone;
        int f = camp ? stashFood : runFood;
        int maxW = camp ? GetMax("Wood") : GetRunMax("Wood");
        int maxS = camp ? GetMax("Stone") : GetRunMax("Stone");
        int maxF = camp ? GetMax("Food") : GetRunMax("Food");

        long fingerprint = (camp ? 1L : 0L)
                         + ((long)w * 3) + ((long)s * 5003) + ((long)f * 7919)
                         + ((long)maxW * 104729) + ((long)maxS * 1299709) + ((long)maxF * 15485863);
        if (!force && fingerprint == _lastShown) return;
        _lastShown = fingerprint;

        // "34 / 100" beside the resource's icon: the count bold, the cap dimmer.
        // A full backpack row turns red and says so, bar and all, so "the
        // counter stopped going up" is visibly a capacity problem rather than a
        // bug. Only in a run — the camp stash overflow is handled by the
        // extraction maths instead.
        string full = LocalizationManager.Tr("FULL");
        string Row(int value, int max) =>
            !camp && value >= max
                ? $"<color=#E8A29A>{value}<alpha=#99> / {max}</color><pos=66%><size=11><color=#E8A29A>{full}</color></size>"
                : $"{value}<alpha=#8C> / {max}";

        if (woodText) woodText.text = Row(w, maxW);
        if (stoneText) stoneText.text = Row(s, maxS);
        if (foodText) foodText.text = Row(f, maxF);
        TintFullBars(!camp && w >= maxW, !camp && s >= maxS, !camp && f >= maxF);
    }

    private static readonly Color FullBarColor = new Color(0.71f, 0.28f, 0.28f);
    private Color _woodBar, _stoneBar, _foodBar;
    private bool _barsCaptured;

    private void TintFullBars(bool woodFull, bool stoneFull, bool foodFull)
    {
        if (!_barsCaptured)
        {
            if (woodFill) _woodBar = woodFill.color;
            if (stoneFill) _stoneBar = stoneFill.color;
            if (foodFill) _foodBar = foodFill.color;
            _barsCaptured = true;
        }
        if (woodFill) woodFill.color = woodFull ? FullBarColor : _woodBar;
        if (stoneFill) stoneFill.color = stoneFull ? FullBarColor : _stoneBar;
        if (foodFill) foodFill.color = foodFull ? FullBarColor : _foodBar;
    }

    // -------- Diamond count animation --------
    private float diamondTweenTimer = 1f;   // 1 == idle
    private float diamondTweenFrom = 0f;
    private float diamondTweenTo = 0f;
    private const float DIAMOND_TWEEN_DURATION = 0.55f;
    private bool diamondDisplayInitialised = false;

    private void StartDiamondTween(int newValue)
    {
        if (diamondsText == null) return;

        if (!diamondDisplayInitialised)
        {
            // First frame — no animation, just show the loaded value.
            diamondTweenFrom = diamondTweenTo = newValue;
            diamondTweenTimer = 1f;
            diamondDisplayInitialised = true;
            diamondsText.text = newValue.ToString();
            return;
        }

        // Pick up from wherever the display currently is so mid-tween
        // updates don't snap.
        int currentDisplayed = Mathf.RoundToInt(Mathf.Lerp(diamondTweenFrom, diamondTweenTo, diamondTweenTimer));
        if (currentDisplayed == newValue) return;
        diamondTweenFrom = currentDisplayed;
        diamondTweenTo = newValue;
        diamondTweenTimer = 0f;
    }

    // Unified pickup toast — replaces the old per-resource popup
    // objects (which only existed on the camp HUD). Routes through
    // GlobalHUD so the polished left-side stack shows on every scene
    // (camp, region capture, gameplay).
    // ==== A TOAST MUST NOT BE ABLE TO CANCEL A TRANSACTION ====
    //
    // SpendStashResources subtracts the resources and then calls this. It is
    // the last, purely cosmetic step of a purchase - and for a long time it
    // was also the step that could kill one. A throw in the HUD's label
    // building (see GlobalHUD.AdoptHudFontStyle for what was throwing and why)
    // propagated out of SpendStashResources and abandoned whatever the caller
    // was half way through: the region upgrade took the wood, threw here, and
    // never wrote the level, played the sound or refreshed the map.
    //
    // The specific throw is fixed. This is the rule that makes the class of
    // bug impossible: whatever the HUD does, the money has already moved and
    // the caller is entitled to carry on. A line the player did not see is a
    // cosmetic loss; a purchase that charged and did nothing is not.
    private void ShowResourceToast(int amount, string label, Color color)
    {
        try { ShowResourceToastBody(amount, label, color); }
        catch (System.Exception e)
        {
            Debug.LogError($"[ResourceManager] The '{label}' gain/spend line could not be drawn. The transaction " +
                           "itself went through. " + e);
        }
    }

    private void ShowResourceToastBody(int amount, string label, Color color)
    {
        if (GlobalHUD.Instance == null || amount == 0) return;
        // Coalescing toast: passive income trickles in every tick, so this
        // accumulates into ONE growing "+N Wood" line instead of spawning a
        // fresh popup per tick (which stacked/overlapped bottom-left).
        GlobalHUD.Instance.ShowResourceGain(amount, LocalizationManager.Tr(label), color, label);
    }

    // --- ������� �Ͳ��ֲ� UI (JUICE) ---

    private void BounceText(TextMeshProUGUI textElement)
    {
        if (textElement == null) return;

        // ���������� ��������� ��������, ���� ������ ��������� ���� ������ (����)
        if (activeTextTweens.ContainsKey(textElement) && activeTextTweens[textElement] != null)
        {
            StopCoroutine(activeTextTweens[textElement]);
        }

        activeTextTweens[textElement] = StartCoroutine(TextBounceRoutine(textElement));
    }

    private IEnumerator TextBounceRoutine(TextMeshProUGUI textElement)
    {
        Vector3 originalScale = Vector3.one;
        // Softer punch (1.35 read as too aggressive), and start clean so a
        // previous bounce stopped mid-punch can't compound.
        Vector3 punchScale = new Vector3(1.18f, 1.18f, 1.18f);
        float upDuration = 0.08f;
        float downDuration = 0.2f;
        float elapsed = 0f;
        textElement.rectTransform.localScale = originalScale;

        // ��������� — UNSCALED so a menu at timeScale=0 (shop/pause) doesn't
        // freeze the text mid-punch at the enlarged scale.
        while (elapsed < upDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            textElement.rectTransform.localScale = Vector3.Lerp(originalScale, punchScale, elapsed / upDuration);
            yield return null;
        }

        // ����������
        elapsed = 0f;
        while (elapsed < downDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            textElement.rectTransform.localScale = Vector3.Lerp(punchScale, originalScale, elapsed / downDuration);
            yield return null;
        }

        textElement.rectTransform.localScale = originalScale;
    }

    // ------------------------------------

    public void SaveStash()
    {
        PlayerPrefs.SetInt("Stash_Wood", stashWood);
        PlayerPrefs.SetInt("Stash_Stone", stashStone);
        PlayerPrefs.SetInt("Stash_Food", stashFood);
        PlayerPrefs.SetInt("PlayerDiamonds", diamonds);
        PlayerPrefs.Save();
    }

    private void LoadStash()
    {
        stashWood = PlayerPrefs.GetInt("Stash_Wood", 50);
        stashStone = PlayerPrefs.GetInt("Stash_Stone", 20);
        stashFood = PlayerPrefs.GetInt("Stash_Food", 10);
        diamonds = PlayerPrefs.GetInt("PlayerDiamonds", 0);
    }
}