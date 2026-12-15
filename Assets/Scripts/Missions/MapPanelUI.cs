using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

[RequireComponent(typeof(CanvasGroup))]
public class MapPanelUI : MonoBehaviour
{
    [Header("UI Elements - Text")]
    public TextMeshProUGUI regionNameText;
    public TextMeshProUGUI descriptionText;
    public TextMeshProUGUI recommendedPowerText;
    public TextMeshProUGUI playerPowerText;

    [Header("UI Elements - One-Time Rewards (Conquer)")]
    public GameObject conquerTitleObj;
    public GameObject conquerContainerObj;
    public TextMeshProUGUI conquerWoodText;
    public TextMeshProUGUI conquerStoneText;
    public TextMeshProUGUI conquerFoodText;
    public TextMeshProUGUI conquerDiamondText;

    [Header("UI Elements - Passive Rewards")]
    public TextMeshProUGUI passiveWoodText;
    public TextMeshProUGUI passiveStoneText;
    public TextMeshProUGUI passiveFoodText;
    public TextMeshProUGUI passiveDiamondText;

    [Header("Reward Containers & Icons (NEW)")]
    // Контейнери (WoodItem, StoneItem...) - ПЕРЕТЯГНИ СЮДИ БАТЬКІВСЬКІ БЛОКИ!
    public GameObject passiveWoodItem;
    public GameObject passiveStoneItem;
    public GameObject passiveFoodItem;
    public GameObject passiveDiamondItem;

    public GameObject conquerWoodItem;
    public GameObject conquerStoneItem;
    public GameObject conquerFoodItem;
    public GameObject conquerDiamondItem;

    public GameObject upgWoodItem;
    public GameObject upgStoneItem;
    public GameObject upgFoodItem;

    // Самі картинки (ResourceSprite) - ПЕРЕТЯГНИ СЮДИ КАРТИНКИ!
    public Image passiveWoodIcon;
    public Image passiveStoneIcon;
    public Image passiveFoodIcon;
    public Image passiveDiamondIcon;

    public Image conquerWoodIcon;
    public Image conquerStoneIcon;
    public Image conquerFoodIcon;
    public Image conquerDiamondIcon;

    public Image upgWoodIcon;
    public Image upgStoneIcon;
    public Image upgFoodIcon;

    [Header("UI Elements - Graphics & Buttons")]
    public Image illustrationImage;
    public Button actionButton;
    public TextMeshProUGUI actionButtonText;
    public Button closeButton;

    [Header("Region Upgrade UI")]
    public Button upgradeButton;
    public TextMeshProUGUI upgradeButtonText;
    public GameObject upgradeTitleObj;
    public GameObject upgradeCostRoot;
    public TextMeshProUGUI upgWoodCostText;
    public TextMeshProUGUI upgStoneCostText;
    public TextMeshProUGUI upgFoodCostText;
    public TextMeshProUGUI upgMaxLevelText;

    [Header("Header band (conquered regions)")]
    [Tooltip("The red band over the illustration that carries the region's level once it is taken.")]
    public GameObject regionLevelBand;
    public TextMeshProUGUI regionLevelText;
    private static readonly Color PrimaryButton = new Color(0.59f, 0.19f, 0.17f, 0.95f);
    private static readonly Color SecondaryButton = new Color(0.086f, 0.075f, 0.07f, 0.7f);

    [Header("Dynamic UI Colors")]
    public Color affordableColor = new Color(0.298f, 0.686f, 0.314f, 1f);
    public Color unaffordableColor = new Color(0.957f, 0.263f, 0.212f, 1f);
    public Color btnTextAffordableColor = Color.white;
    public Color btnTextUnaffordableColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("AAA Juice Effects")]
    public ParticleSystem upgradeSuccessVFX;
    public float shakeIntensity = 8f;
    public float shakeDuration = 0.2f;

    [Header("Animation Settings")]
    public RectTransform panelRect;
    public float animationDuration = 0.3f;
    public float startOffset = 200f;
    public float edgePadding = 15f;

    [Header("Zoom Transition Effects")]
    public Image fullScreenCloudOverlay;
    public MapInteractiveViewer mapViewer;

    [Header("Mercenary Auto-Battle")]
    // Assigned in the inspector — regions without a totem prefab route to
    // this panel instead of loading a game scene. When null, the old
    // travel behaviour is used regardless (safe fallback).
    public PreBattlePanel preBattlePanel;

    private CanvasGroup canvasGroup;
    private RegionData currentRegion;
    private Coroutine animationCoroutine;
    private bool isConfirmingUpgrade = false;
    private Vector3 currentRegionPos;

    public RegionData GetCurrentRegion() { return currentRegion; }
    public bool IsPanelOpen() { return canvasGroup.interactable; }

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (panelRect == null) panelRect = GetComponent<RectTransform>();

        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        if (actionButton != null) actionButton.onClick.AddListener(OnActionButtonClicked);
        if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);
        if (upgradeButton != null) upgradeButton.onClick.AddListener(OnUpgradeButtonClicked);
    }

    public void OpenPanel(RegionData region, Vector3 regionWorldPosition)
    {
        isConfirmingUpgrade = false;
        ToggleUpgradeFocus(false);
        currentRegion = region;
        currentRegionPos = regionWorldPosition;
        PopulateData();

        // Guard — Camera.main can be null when the map opens from a
        // pause/cinematic scene that disables the main camera. NRE
        // used to abort MapPanelUI mid-open, leaving the panel half-
        // configured and the player unable to close it.
        Camera cam = Camera.main;
        Vector3 viewportPos = cam != null ? cam.WorldToViewportPoint(regionWorldPosition) : new Vector3(0.5f, 0.5f, 0f);
        bool putPanelOnRight = viewportPos.x < 0.5f;

        Vector2 hiddenPos, visiblePos;
        Vector2 cachedSize = panelRect.rect.size;

        if (putPanelOnRight)
        {
            panelRect.anchorMin = new Vector2(1, 0.5f);
            panelRect.anchorMax = new Vector2(1, 0.5f);
            panelRect.pivot = new Vector2(1, 0.5f);
            visiblePos = new Vector2(-edgePadding, 0);
            hiddenPos = new Vector2(cachedSize.x + startOffset, 0);
        }
        else
        {
            panelRect.anchorMin = new Vector2(0, 0.5f);
            panelRect.anchorMax = new Vector2(0, 0.5f);
            panelRect.pivot = new Vector2(0, 0.5f);
            visiblePos = new Vector2(edgePadding, 0);
            hiddenPos = new Vector2(-cachedSize.x - startOffset, 0);
        }

        panelRect.sizeDelta = cachedSize;
        panelRect.anchoredPosition = hiddenPos;

        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(AnimatePanel(visiblePos, 1f, true));
    }

    public void ClosePanel()
    {
        // ==== CLOSED MEANS CLOSED NOW, NOT WHEN THE SLIDE FINISHES ====
        //
        // IsPanelOpen() is canvasGroup.interactable, and the only thing that
        // cleared it was the last line of AnimatePanel. So the panel counted as
        // open for the whole quarter-second slide - and if anything cut that
        // coroutine short it counted as open forever. Closing the map disables
        // the map canvas at the end of CloseMapSequence, which is exactly the
        // kind of thing that cuts a coroutine short.
        //
        // A panel stuck reporting open is not a cosmetic problem. GlobalHUD's
        // Escape handler asks MapPanelUI whether it is open before it reaches
        // the pause menu, and closes it and swallows the key if it says yes.
        // One stuck flag and Escape never pauses the game again for the rest of
        // the session - which is the report.
        //
        // Interactivity ends the moment the close is asked for. The animation
        // is only the picture sliding away.
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (currentRegion == null) return;
        ToggleUpgradeFocus(false);

        float width = panelRect.rect.width;
        Vector2 hiddenPos = panelRect.pivot.x > 0.5f
            ? new Vector2(width + startOffset, 0)
            : new Vector2(-width - startOffset, 0);

        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(AnimatePanel(hiddenPos, 0f, false));
    }

    private void PopulateData()
    {
        if (regionNameText != null) regionNameText.text = LocalizationManager.Tr(currentRegion.regionName).ToUpper();
        if (descriptionText != null) descriptionText.text = LocalizationManager.Tr(currentRegion.loreDescription);
        if (upgradeButtonText != null) upgradeButtonText.text = LocalizationManager.Tr("UPGRADE");

        if (illustrationImage != null)
        {
            if (currentRegion.regionIllustration != null)
            {
                illustrationImage.sprite = currentRegion.regionIllustration;
                illustrationImage.gameObject.SetActive(true);
            }
            else illustrationImage.gameObject.SetActive(false);
        }

        int currentLevel = PlayerPrefs.GetInt("RegionLevel_" + currentRegion.regionID, 1);

        bool conquered = currentRegion.currentState == RegionState.Conquered;
        if (regionLevelBand != null) regionLevelBand.SetActive(conquered);
        if (regionLevelText != null && conquered)
        {
            int maxLevel = currentRegion.upgradeLevels != null && currentRegion.upgradeLevels.Length > 0 ? currentRegion.upgradeLevels.Length : 5;
            regionLevelText.text = LocalizationManager.Tr("SHOP_ROW_LEVEL", currentLevel, maxLevel);
        }
        // Setting out is the main action until the region is taken; after that
        // it is upgrading, and travelling there becomes the plain button.
        if (actionButton != null && actionButton.image != null) actionButton.image.color = conquered ? SecondaryButton : PrimaryButton;

        // Примусово вмикаємо ВСІ картинки, щоб вони не зникали
        if (passiveWoodIcon) { passiveWoodIcon.gameObject.SetActive(true); passiveWoodIcon.enabled = true; }
        if (passiveStoneIcon) { passiveStoneIcon.gameObject.SetActive(true); passiveStoneIcon.enabled = true; }
        if (passiveFoodIcon) { passiveFoodIcon.gameObject.SetActive(true); passiveFoodIcon.enabled = true; }
        if (passiveDiamondIcon) { passiveDiamondIcon.gameObject.SetActive(true); passiveDiamondIcon.enabled = true; }

        if (conquerWoodIcon) { conquerWoodIcon.gameObject.SetActive(true); conquerWoodIcon.enabled = true; }
        if (conquerStoneIcon) { conquerStoneIcon.gameObject.SetActive(true); conquerStoneIcon.enabled = true; }
        if (conquerFoodIcon) { conquerFoodIcon.gameObject.SetActive(true); conquerFoodIcon.enabled = true; }
        if (conquerDiamondIcon) { conquerDiamondIcon.gameObject.SetActive(true); conquerDiamondIcon.enabled = true; }

        if (upgWoodIcon) { upgWoodIcon.gameObject.SetActive(true); upgWoodIcon.enabled = true; }
        if (upgStoneIcon) { upgStoneIcon.gameObject.SetActive(true); upgStoneIcon.enabled = true; }
        if (upgFoodIcon) { upgFoodIcon.gameObject.SetActive(true); upgFoodIcon.enabled = true; }

        if (currentRegion.upgradeLevels != null && currentRegion.upgradeLevels.Length > 0)
        {
            RegionLevelData levelData = currentRegion.upgradeLevels[currentLevel - 1];

            if (!isConfirmingUpgrade)
            {
                if (passiveWoodText != null) passiveWoodText.text = $"+{levelData.passiveWood}{LocalizationManager.Tr("PER_HOUR")}";
                if (passiveStoneText != null) passiveStoneText.text = $"+{levelData.passiveStone}{LocalizationManager.Tr("PER_HOUR")}";
                if (passiveFoodText != null) passiveFoodText.text = $"+{levelData.passiveFood}{LocalizationManager.Tr("PER_HOUR")}";
                if (passiveDiamondText != null) passiveDiamondText.text = $"+{levelData.passiveDiamonds}{LocalizationManager.Tr("PER_HOUR")}";

                // Вмикаємо/Вимикаємо ЦІЛІ БЛОКИ (зсув списку)
                if (passiveWoodItem != null) passiveWoodItem.SetActive(levelData.passiveWood > 0);
                if (passiveStoneItem != null) passiveStoneItem.SetActive(levelData.passiveStone > 0);
                if (passiveFoodItem != null) passiveFoodItem.SetActive(levelData.passiveFood > 0);
                if (passiveDiamondItem != null) passiveDiamondItem.SetActive(levelData.passiveDiamonds > 0);
            }
        }

        switch (currentRegion.currentState)
        {
            case RegionState.Locked:
            case RegionState.Available:
                if (conquerTitleObj) conquerTitleObj.SetActive(true);
                if (conquerContainerObj) conquerContainerObj.SetActive(true);

                if (upgradeTitleObj) upgradeTitleObj.SetActive(false);
                if (upgradeCostRoot) upgradeCostRoot.SetActive(false);
                if (upgMaxLevelText) upgMaxLevelText.gameObject.SetActive(false);
                if (upgradeButton) upgradeButton.gameObject.SetActive(false);

                if (actionButtonText != null) actionButtonText.text = currentRegion.currentState == RegionState.Locked ? LocalizationManager.Tr("AREA LOCKED") : LocalizationManager.Tr("START JOURNEY");
                if (actionButton != null) actionButton.interactable = currentRegion.currentState == RegionState.Available;
                break;

            case RegionState.Conquered:
                if (conquerTitleObj) conquerTitleObj.SetActive(false);
                if (conquerContainerObj) conquerContainerObj.SetActive(false);

                if (actionButtonText != null) actionButtonText.text = LocalizationManager.Tr("TRAVEL");
                if (actionButton != null) actionButton.interactable = !isConfirmingUpgrade;
                if (upgradeButton) upgradeButton.gameObject.SetActive(true);

                UpdateUpgradeUI(currentLevel);
                break;
        }

        if (conquerWoodText != null) conquerWoodText.text = $"+{currentRegion.woodReward}";
        if (conquerStoneText != null) conquerStoneText.text = $"+{currentRegion.stoneReward}";
        if (conquerFoodText != null) conquerFoodText.text = $"+{currentRegion.foodReward}";
        if (conquerDiamondText != null) conquerDiamondText.text = $"+{currentRegion.diamondReward}";

        // Вмикаємо/Вимикаємо ЦІЛІ БЛОКИ (зсув списку)
        if (conquerWoodItem != null) conquerWoodItem.SetActive(currentRegion.woodReward > 0);
        if (conquerStoneItem != null) conquerStoneItem.SetActive(currentRegion.stoneReward > 0);
        if (conquerFoodItem != null) conquerFoodItem.SetActive(currentRegion.foodReward > 0);
        if (conquerDiamondItem != null) conquerDiamondItem.SetActive(currentRegion.diamondReward > 0);

        int currentPlayerPower = PlayerPrefs.GetInt("PlayerTotalPower", 70);

        string powerColor = (currentPlayerPower >= currentRegion.recommendedPower) ? ColorToHex(ColorblindPalette.Good(affordableColor)) : ColorToHex(ColorblindPalette.Bad(unaffordableColor));
        // Caption small and quiet over the number, as on the other panels.
        if (recommendedPowerText != null) recommendedPowerText.text = $"<size=46%><color=#A89F90>{LocalizationManager.Tr("RECOMMENDED")}</color></size>\n{currentRegion.recommendedPower}";
        if (playerPowerText != null) playerPowerText.text = $"<size=46%><color=#A89F90>{LocalizationManager.Tr("YOUR POWER")}</color></size>\n<color={powerColor}>{currentPlayerPower}</color>";
    }

    private void UpdateUpgradeUI(int currentLevel)
    {
        if (currentLevel < 5)
        {
            if (upgradeTitleObj) upgradeTitleObj.SetActive(true);
            if (upgradeCostRoot) upgradeCostRoot.SetActive(true);
            if (upgMaxLevelText) upgMaxLevelText.gameObject.SetActive(false);

            RegionLevelData nextLevelData = currentRegion.upgradeLevels[currentLevel];

            bool canAfford = ResourceManager.Instance != null && ResourceManager.Instance.CanAffordStash(nextLevelData.costWood, nextLevelData.costStone, nextLevelData.costFood);
            if (upgradeButton) upgradeButton.interactable = canAfford;

            if (upgradeButtonText != null && !isConfirmingUpgrade)
            {
                upgradeButtonText.color = canAfford ? btnTextAffordableColor : btnTextUnaffordableColor;
            }

            if (ResourceManager.Instance != null)
            {
                // A cost you can pay reads as plain text; only a shortfall is coloured.
                const string costOk = "#F3ECE0";
                string wCol = ResourceManager.Instance.stashWood >= nextLevelData.costWood ? costOk : ColorToHex(ColorblindPalette.Bad(unaffordableColor));
                string sCol = ResourceManager.Instance.stashStone >= nextLevelData.costStone ? costOk : ColorToHex(ColorblindPalette.Bad(unaffordableColor));
                string fCol = ResourceManager.Instance.stashFood >= nextLevelData.costFood ? costOk : ColorToHex(ColorblindPalette.Bad(unaffordableColor));

                if (upgWoodCostText) upgWoodCostText.text = $"<color={wCol}>{nextLevelData.costWood}</color>";
                if (upgStoneCostText) upgStoneCostText.text = $"<color={sCol}>{nextLevelData.costStone}</color>";
                if (upgFoodCostText) upgFoodCostText.text = $"<color={fCol}>{nextLevelData.costFood}</color>";
            }

            // Вмикаємо/Вимикаємо блоки вартості апгрейду
            if (upgWoodItem != null) upgWoodItem.SetActive(nextLevelData.costWood > 0);
            if (upgStoneItem != null) upgStoneItem.SetActive(nextLevelData.costStone > 0);
            if (upgFoodItem != null) upgFoodItem.SetActive(nextLevelData.costFood > 0);
        }
        else
        {
            if (upgradeTitleObj) upgradeTitleObj.SetActive(false);
            if (upgradeCostRoot) upgradeCostRoot.SetActive(false);
            if (upgMaxLevelText)
            {
                upgMaxLevelText.gameObject.SetActive(true);
                upgMaxLevelText.text = LocalizationManager.Tr("MAX LEVEL REACHED");
            }
            if (upgradeButton) upgradeButton.interactable = false;
        }
    }

    // ==== THE CONFIRM STATE MUST NOT BE ABLE TO LATCH ====
    //
    // Every previous bug on this button has had the same shape: something
    // partway through the handler threw, the lines that put the panel back
    // never ran, and the panel was left reading CONFIRM UPGRADE with
    // isConfirmingUpgrade stuck true. From there a single click is a purchase,
    // with nothing on screen saying so.
    //
    // So the exit is a finally, not a line at the bottom of a branch. Whatever
    // happens in the body - success, refusal, or an exception nobody predicted
    // - the panel comes back to a known state and the button reads what it
    // does.
    private void OnUpgradeButtonClicked()
    {
        bool wasConfirming = isConfirmingUpgrade;
        try { UpgradeClickBody(); }
        catch (System.Exception e)
        {
            Debug.LogError("[MapPanelUI] The upgrade click threw. The panel is being reset so the button cannot " +
                           "stay latched on CONFIRM. " + e);
            isConfirmingUpgrade = false;
        }
        finally
        {
            // Entering the confirm state is the ONE outcome that is meant to
            // leave the button changed. Everything else ends here.
            if (!(isConfirmingUpgrade && !wasConfirming)) ResetUpgradeButtonState();
        }
    }

    // Puts the upgrade button, its label and the travel button back to their
    // resting state and re-reads the region, so the next level's cost is on
    // screen before the player can click again.
    private void ResetUpgradeButtonState()
    {
        isConfirmingUpgrade = false;
        ToggleUpgradeFocus(false);
        if (actionButton != null) actionButton.interactable = true;
        if (upgradeButtonText != null) upgradeButtonText.text = LocalizationManager.Tr("UPGRADE");
        if (currentRegion != null) PopulateData();
    }

    private void UpgradeClickBody()
    {
        if (currentRegion == null || ResourceManager.Instance == null) { CancelUpgradeConfirm(); return; }

        int currentLevel = PlayerPrefs.GetInt("RegionLevel_" + currentRegion.regionID, 1);

        // Already maxed, or the region simply has fewer levels authored than the
        // five the array is sized for. Indexing past the end threw, the click
        // handler died on the exception, and the panel sat in its confirm state
        // doing nothing — which is the upgrade "hanging".
        int levels = currentRegion.upgradeLevels != null ? currentRegion.upgradeLevels.Length : 0;
        if (currentLevel >= 5 || currentLevel >= levels)
        {
            if (currentLevel < 5)
                Debug.LogWarning($"[MapPanelUI] '{currentRegion.regionName}' has only {levels} upgrade level(s) authored but is at level {currentLevel} — nothing to upgrade to.");
            CancelUpgradeConfirm();
            return;
        }

        {
            RegionLevelData nextLevelData = currentRegion.upgradeLevels[currentLevel];

            if (ResourceManager.Instance.CanAffordStash(nextLevelData.costWood, nextLevelData.costStone, nextLevelData.costFood))
            {
                if (!isConfirmingUpgrade)
                {
                    isConfirmingUpgrade = true;
                    ToggleUpgradeFocus(true);

                    if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);

                    if (upgradeButtonText != null)
                    {
                        upgradeButtonText.text = LocalizationManager.Tr("MAP_CONFIRM_UPGRADE");
                        upgradeButtonText.color = btnTextAffordableColor;
                    }
                    if (actionButton != null) actionButton.interactable = false;

                    ShowUpgradePreview(currentLevel);
                }
                else
                {
                    // ==== SPEND FIRST, DECORATE AFTER ====
                    //
                    // The order here was: play a sound, play a particle system,
                    // start a shake coroutine, THEN spend and save, THEN put the
                    // button back. Everything before the spend is presentation,
                    // and every one of those lines can throw — an unassigned
                    // particle system on a fresh prefab, a missing audio event, a
                    // null panelRect. When one did, the state below it never ran:
                    // the button was left reading CONFIRM with isConfirmingUpgrade
                    // latched true, so the very next click went straight down the
                    // confirm branch again and spent another level's worth of
                    // resources. That is the "upgrades the same level forever,
                    // wasting resources" report.
                    //
                    // The transaction happens first and unconditionally. The
                    // fireworks are wrapped, because a missing particle system
                    // must never cost the player a level.
                    ResourceManager.Instance.SpendStashResources(nextLevelData.costWood, nextLevelData.costStone, nextLevelData.costFood);
                    int newLevel = currentLevel + 1;
                    string levelKey = "RegionLevel_" + currentRegion.regionID;
                    PlayerPrefs.SetInt(levelKey, newLevel);
                    PlayerPrefs.Save();

                    // ==== SAY WHAT ACTUALLY HAPPENED ====
                    //
                    // The report is that resources are spent and the region stays
                    // on the same level, and from the code alone there is no way
                    // to tell whether the write is failing or whether it worked
                    // and nothing redrew. So the level is read straight back out
                    // of PlayerPrefs and both numbers go to the console with the
                    // key they were written under. One line settles it.
                    int readBack = PlayerPrefs.GetInt(levelKey, -1);
                    if (readBack != newLevel)
                    {
                        Debug.LogError($"[MapPanelUI] '{currentRegion.regionName}' was charged for level {newLevel} " +
                                       $"but {levelKey} reads back as {readBack}. The resources are gone and the " +
                                       "level did not move.");
                    }
                    else
                    {
                        Debug.Log($"[MapPanelUI] '{currentRegion.regionName}' upgraded {currentLevel} -> {newLevel} " +
                                  $"({levelKey}).");
                    }

                    // ==== TELLING THE REST OF THE GAME IS NOT DECORATION ====
                    //
                    // RefreshMapState was the LAST line inside the presentation
                    // try, behind a sound, a particle system and a coroutine. It
                    // is not presentation: it raises OnMapStateChanged, which is
                    // how every RegionUI on the map learns to re-read the level
                    // and swap its icon. Anything above it that threw took it down
                    // too, and then the level HAD changed while every region on
                    // the map carried on drawing the old one - which is exactly
                    // what "the region stays on the same level" looks like.
                    //
                    // It runs first now, outside the try, with the same standing
                    // as the spend and the save.
                    if (MapProgressionManager.Instance != null) MapProgressionManager.Instance.RefreshMapState();

                    // ==== ONE FAILURE MUST NOT SWALLOW THE OTHERS ====
                    //
                    // These were three statements sharing one try. An unassigned
                    // particle system took the shake down with it; a sound that
                    // threw took both. Each stands alone now and names itself, so
                    // a missing upgrade sound stays a missing upgrade sound
                    // instead of becoming a missing everything.
                    try { if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Camp_BuildDone); }
                    catch (System.Exception e) { Debug.LogError("[MapPanelUI] The upgrade sound threw. " + e); }

                    try { if (upgradeSuccessVFX != null) upgradeSuccessVFX.Play(); }
                    catch (System.Exception e) { Debug.LogError("[MapPanelUI] The upgrade VFX threw. " + e); }

                    try { StartCoroutine(ShakePanel()); }
                    catch (System.Exception e) { Debug.LogError("[MapPanelUI] The upgrade panel shake threw. " + e); }
                    finally
                    {
                        // ==== AND THEN COME OUT OF THE CONFIRM STATE ====
                        //
                        // Nothing did. The level went up in PlayerPrefs and the
                        // panel never heard about it: isConfirmingUpgrade stayed
                        // latched, the button still read CONFIRM, the action
                        // button stayed disabled, and the before/after preview
                        // was still showing the arrows for the level that had
                        // just been bought.
                        //
                        // So the screen said the same thing after the upgrade as
                        // before it — which is the "it always upgrades to the
                        // same level" report — and the next click went straight
                        // down the confirm branch with no confirmation step and
                        // spent again.
                        //
                        // ResetUpgradeButtonState clears the flag, restores the
                        // button and calls PopulateData, which re-reads the level
                        // and redraws the costs. In a finally, because a throwing
                        // particle system must not be able to leave the panel
                        // stuck the way it was before.
                        ResetUpgradeButtonState();
                    }
                }
            }
            else
            {
                // Cannot afford it. Without dropping out of the confirm state the
                // button stayed on CONFIRM and the action button stayed disabled
                // forever, so the panel was stuck with nothing but an error beep.
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Error);
                CancelUpgradeConfirm();
            }
        }
    }

    // Leave the confirm state and put the panel back the way it was. Called from
    // every path that cannot complete an upgrade, and when the panel repopulates.
    private void CancelUpgradeConfirm()
    {
        if (!isConfirmingUpgrade) return;
        // PopulateData dereferences currentRegion, and one caller reaches here
        // precisely because it is null — ResetUpgradeButtonState guards it.
        ResetUpgradeButtonState();
    }

    private void ToggleUpgradeFocus(bool isFocused)
    {
        float targetAlpha = isFocused ? 0.3f : 1f;
        Color dimColor = new Color(1f, 1f, 1f, targetAlpha);

        if (illustrationImage != null) illustrationImage.color = dimColor;
        // Alpha only: the lore keeps its own colour.
        if (descriptionText != null) descriptionText.alpha = targetAlpha;
        if (recommendedPowerText != null) recommendedPowerText.alpha = targetAlpha;
        if (playerPowerText != null) playerPowerText.alpha = targetAlpha;
    }

    private void ShowUpgradePreview(int currentLevel)
    {
        RegionLevelData currentData = currentRegion.upgradeLevels[currentLevel - 1];
        RegionLevelData nextData = currentRegion.upgradeLevels[currentLevel];

        string arrowCol = ColorToHex(ColorblindPalette.Good(affordableColor));

        if (passiveWoodText) passiveWoodText.text = $"{currentData.passiveWood} <color={arrowCol}>→ {nextData.passiveWood}</color>{LocalizationManager.Tr("PER_HOUR")}";
        if (passiveStoneText) passiveStoneText.text = $"{currentData.passiveStone} <color={arrowCol}>→ {nextData.passiveStone}</color>{LocalizationManager.Tr("PER_HOUR")}";
        if (passiveFoodText) passiveFoodText.text = $"{currentData.passiveFood} <color={arrowCol}>→ {nextData.passiveFood}</color>{LocalizationManager.Tr("PER_HOUR")}";
        if (passiveDiamondText) passiveDiamondText.text = $"{currentData.passiveDiamonds} <color={arrowCol}>→ {nextData.passiveDiamonds}</color>{LocalizationManager.Tr("PER_HOUR")}";
    }

    private IEnumerator ShakePanel()
    {
        Vector3 originalPos = panelRect.anchoredPosition;
        float elapsed = 0f;
        while (elapsed < shakeDuration)
        {
            float x = Random.Range(-1f, 1f) * shakeIntensity;
            float y = Random.Range(-1f, 1f) * shakeIntensity;
            panelRect.anchoredPosition = new Vector2(originalPos.x + x, originalPos.y + y);
            elapsed += Time.deltaTime;
            yield return null;
        }
        panelRect.anchoredPosition = originalPos;
    }

    private void OnActionButtonClicked()
    {
        if (currentRegion.currentState == RegionState.Available || currentRegion.currentState == RegionState.Conquered)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);

            // Auto-battle regions delegate the fight to a mercenary army —
            // route the click into PreBattlePanel and skip the scene load
            // entirely. UsesMercenaryAutoBattle folds the explicit combatMode
            // override and the "no totem prefab" heuristic into one call.
            // Conquered regions still travel normally (player can visit even
            // after auto-conquest, e.g. for lore).
            bool isAutoBattleRegion =
                currentRegion.UsesMercenaryAutoBattle &&
                currentRegion.currentState == RegionState.Available;

            // Loud warning if this SHOULD have gone to PreBattlePanel but the
            // panel field is not wired — otherwise the click silently falls
            // through to travel and the player wonders why.
            if (isAutoBattleRegion && preBattlePanel == null)
            {
                Debug.LogWarning("[MapPanelUI] Region '" + currentRegion.regionName + "' is auto-battle but `preBattlePanel` field is not wired — falling through to normal Travel. Drag the PreBattlePanel scene instance into the MapPanelUI inspector.");
            }

            if (isAutoBattleRegion && preBattlePanel != null)
            {
                // Guard against launching another campaign while one is
                // already in flight for this region — the manager only
                // supports one at a time.
                if (MercenaryCampaignManager.Instance != null &&
                    MercenaryCampaignManager.Instance.FindByRegion(currentRegion.regionID) != null)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Error);
                    return;
                }

                var region = currentRegion;
                ClosePanel();
                preBattlePanel.Open(region);
                return;
            }

            // --- ФІКС: Зберігаємо регіон у СТАТИЧНУ змінну, яка переживе зміну сцени! ---
            MissionInitializer.PendingMissionRegion = currentRegion;

            if (GameManager.Instance != null) GameManager.Instance.currentRegion = currentRegion;

            PlayerPrefs.SetInt("IsRegionMission", 1);
            PlayerPrefs.SetInt("RegionBiomeType", (int)currentRegion.regionBiome);
            PlayerPrefs.SetInt("IsRunActive", 1);
            PlayerPrefs.SetInt("IsContinuing", 0);
            PlayerPrefs.Save();

            ClosePanel();
            StartCoroutine(ZoomAndTravelTransition());
        }
    }

    private IEnumerator ZoomAndTravelTransition()
    {
        if (mapViewer != null)
        {
            mapViewer.enabled = false;
            RectTransform mapRect = mapViewer.GetComponent<RectTransform>();

            float duration = 1.2f;
            float elapsed = 0f;
            Vector3 startScale = mapRect.localScale;
            Vector3 targetScale = Vector3.one * 8f;

            Vector2 startPos = mapRect.anchoredPosition;
            Vector2 targetPos = -mapRect.InverseTransformPoint(currentRegionPos) * 8f;

            if (fullScreenCloudOverlay != null)
            {
                fullScreenCloudOverlay.gameObject.SetActive(true);
                // Start already half-visible so as soon as the zoom starts,
                // the camp scene behind the scaled map is already hidden.
                // Previously the overlay only reached full opacity right at
                // the end (easeInCubic keeps it near 0 for most of the
                // duration), which made the raw camp poke through the sides.
                fullScreenCloudOverlay.color = new Color(1, 1, 1, 0.5f);
            }

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                float easeInCubic = t * t * t;

                mapRect.localScale = Vector3.Lerp(startScale, targetScale, easeInCubic);
                mapRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, easeInCubic);

                if (fullScreenCloudOverlay != null)
                {
                    // Ramp to opaque in the first ~30% of the zoom so the camp
                    // scene is fully covered before the map has scaled far
                    // enough for its edges to leave the viewport.
                    float overlayAlpha = Mathf.Clamp01(0.5f + t * 2.5f);
                    fullScreenCloudOverlay.color = new Color(1, 1, 1, overlayAlpha);
                }

                yield return null;
            }

            if (fullScreenCloudOverlay != null)
                fullScreenCloudOverlay.color = new Color(1, 1, 1, 1f);
        }

        // A region can point at a dedicated hand-authored scene (e.g. the final
        // castle/village with its own terrain + water) instead of the procedural
        // GameScene. Empty customSceneName → normal procedural generation.
        string sceneToLoad = (currentRegion != null && !string.IsNullOrEmpty(currentRegion.customSceneName))
            ? currentRegion.customSceneName
            : "GameScene";
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene(sceneToLoad);
        else SceneLoader.LoadScene(sceneToLoad);
    }

    private IEnumerator AnimatePanel(Vector2 targetPos, float targetAlpha, bool state)
    {
        if (state) { canvasGroup.interactable = true; canvasGroup.blocksRaycasts = true; }

        float elapsed = 0f;
        Vector2 startPos = panelRect.anchoredPosition;
        float startAlpha = canvasGroup.alpha;

        while (elapsed < animationDuration)
        {
            elapsed += Time.deltaTime;
            float smoothT = 1f - Mathf.Pow(1f - (elapsed / animationDuration), 3f);
            panelRect.anchoredPosition = Vector2.Lerp(startPos, targetPos, smoothT);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, smoothT);
            yield return null;
        }

        panelRect.anchoredPosition = targetPos;
        canvasGroup.alpha = targetAlpha;
        if (!state) { canvasGroup.interactable = false; canvasGroup.blocksRaycasts = false; }
    }

    private string ColorToHex(Color color)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}