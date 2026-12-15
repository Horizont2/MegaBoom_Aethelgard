using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using UnityEngine.EventSystems;

[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public class MissionPaperUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI Elements")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descText;
    public TextMeshProUGUI rewardText;
    public Button acceptButton;

    [Header("Card layout (optional)")]
    [Tooltip("What to do, on its own line in its own box. Without it the objective leads the description, as before.")]
    public TextMeshProUGUI objectiveText;
    [Tooltip("Wood, stone, food, gems: icon-and-number chips authored on the card. Without them the row is built at runtime, as before.")]
    public GameObject[] rewardChips;
    public TextMeshProUGUI[] rewardAmounts;
    [Tooltip("Card plate, frame and the accept button's plate: warmed while the pointer is over the card.")]
    public Image cardImage;
    public Image cardStroke;
    public Image acceptImage;
    private static readonly Color CardRest = new Color(0.086f, 0.075f, 0.07f, 0.93f);
    private static readonly Color CardLit = new Color(0.227f, 0.149f, 0.11f, 0.94f);
    private static readonly Color ButtonRest = new Color(0.086f, 0.075f, 0.07f, 0.7f);
    private static readonly Color ButtonLit = new Color(0.59f, 0.19f, 0.17f, 0.95f);

    private MissionData myMissionData;

    [Header("Animation Settings")]
    public float flyDuration = 0.6f;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        acceptButton.onClick.AddListener(AcceptMission);
    }

    public void SetupPaper(MissionData baseData, float multiplier)
    {
        myMissionData = baseData;

        int finalTarget = Mathf.RoundToInt(baseData.targetAmount * multiplier);
        int finalWood = Mathf.RoundToInt(baseData.woodReward * multiplier);
        int finalStone = Mathf.RoundToInt(baseData.stoneReward * multiplier);
        int finalFood = Mathf.RoundToInt(baseData.foodReward * multiplier);
        int finalDiamond = Mathf.RoundToInt(baseData.diamondReward * multiplier);

        titleText.text = LocalizationManager.Tr(baseData.missionName);

        // Primary line: WHAT the player must do, in a call-to-action colour.
        // Secondary line: the flavor description (smaller, muted).
        string objective = MissionData.BuildObjective(baseData.missionType, finalTarget);
        string flavor = LocalizationManager.Tr(baseData.missionDescription);
        bool hasFlavor = !string.IsNullOrEmpty(flavor)
                         && flavor != "Mission description..."
                         && flavor != baseData.missionName;

        if (objectiveText != null)
        {
            objectiveText.text = objective;
            descText.text = hasFlavor ? flavor : "";
        }
        else
        {
            // Light colours: the card is dark. The old dark red and brown were
            // picked for a parchment card and all but vanished on this one.
            string primary = $"<size=110%><color=#E9C46A><b>{objective}</b></color></size>";
            descText.text = hasFlavor ? $"{primary}\n\n<size=90%><color=#CFC6B6>{flavor}</color></size>" : primary;
        }

        BuildRewardRow(finalWood, finalStone, finalFood, finalDiamond);
    }

    // ==== THE REWARD IS FOUR NUMBERS, NOT A SENTENCE ====
    //
    // This read "REWARDS: 40 Wood  25 Stone  10 Food" — a label, then the name
    // of each resource spelled out beside its amount, in four different text
    // colours. On a small paper card next to an objective line and a line of
    // flavour that is a wall of words, and the part the player actually scans
    // for — how much of what — is the part buried deepest in it.
    //
    // The icons already exist and are already the language the rest of the game
    // uses for these three resources: the region victory screen and the chest
    // rewards both draw them from the same sheet. Reusing them here means the
    // card says the same thing in a quarter of the space, and says it in a form
    // the player has already learned everywhere else.
    private Transform _rewardRow;

    private void BuildRewardRow(int wood, int stone, int food, int diamond)
    {
        // Chips authored on the card: show the ones with an amount.
        if (rewardChips != null && rewardChips.Length >= 4 && rewardAmounts != null && rewardAmounts.Length >= 4)
        {
            int[] amounts = { wood, stone, food, diamond };
            for (int i = 0; i < 4; i++)
            {
                if (rewardChips[i] != null) rewardChips[i].SetActive(amounts[i] > 0);
                if (rewardAmounts[i] != null) rewardAmounts[i].text = amounts[i].ToString();
            }
            if (rewardText != null) rewardText.gameObject.SetActive(false);
            return;
        }

        if (rewardText == null) return;

        var set = ReliquarySet.Load();
        // No icon set resolved: keep the words rather than showing nothing.
        if (set == null || (set.woodIcon == null && set.stoneIcon == null
                            && set.foodIcon == null && set.diamondIcon == null))
        {
            rewardText.gameObject.SetActive(true);
            string rewText = $"<b>{LocalizationManager.Tr("MISSION_REWARDS_LABEL")}</b> ";
            if (wood > 0)    rewText += $"<color=#5C4033>{LocalizationManager.Tr("MISSION_RES_WOOD", wood)}</color>  ";
            if (stone > 0)   rewText += $"<color=#4A4A4A>{LocalizationManager.Tr("MISSION_RES_STONE", stone)}</color>  ";
            if (food > 0)    rewText += $"<color=#B85E00>{LocalizationManager.Tr("MISSION_RES_FOOD", food)}</color>  ";
            if (diamond > 0) rewText += $"<color=#005500>{LocalizationManager.Tr("MISSION_RES_GEMS", diamond)}</color>";
            rewardText.text = rewText;
            return;
        }

        // The row takes the label's place exactly, so it lands wherever the card
        // was laid out to put the rewards — no prefab has to be re-authored, and
        // a card with a different layout still works.
        if (_rewardRow == null)
        {
            var go = new GameObject("RewardRow", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(rewardText.transform.parent, false);
            rt.SetSiblingIndex(rewardText.transform.GetSiblingIndex());

            var src = rewardText.rectTransform;
            rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax;
            rt.pivot = src.pivot;
            rt.anchoredPosition = src.anchoredPosition;
            rt.sizeDelta = src.sizeDelta;

            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            // Centred. Left-aligned put the rewards hard against the card's edge
            // while the title, the objective and the button above and below them
            // are all centred — one row out of alignment is what makes an
            // otherwise tidy card look unfinished.
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childControlHeight = true;

            _rewardRow = rt;
        }

        for (int i = _rewardRow.childCount - 1; i >= 0; i--) Destroy(_rewardRow.GetChild(i).gameObject);
        rewardText.gameObject.SetActive(false);

        float h = Mathf.Max(22f, rewardText.fontSize * 1.35f);
        AddReward(set.woodIcon, wood, h);
        AddReward(set.stoneIcon, stone, h);
        AddReward(set.foodIcon, food, h);
        // Gems get the same treatment as everything else now that the set
        // carries their icon. Falls back to the word if it has not been built.
        if (diamond > 0)
        {
            if (set.diamondIcon != null) AddReward(set.diamondIcon, diamond, h);
            else AddReward(null, diamond, h, LocalizationManager.Tr("MISSION_RES_GEMS", diamond));
        }
    }

    private void AddReward(Sprite icon, int amount, float height, string overrideLabel = null)
    {
        if (amount <= 0 && overrideLabel == null) return;

        var cell = new GameObject(icon != null ? "Reward" : "RewardText", typeof(RectTransform));
        cell.transform.SetParent(_rewardRow, false);
        var row = cell.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 4f;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;
        row.childControlWidth = true;
        row.childControlHeight = true;
        cell.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (icon != null)
        {
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(cell.transform, false);
            var img = iconGo.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = iconGo.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.preferredWidth = height;
        }

        var textGo = new GameObject("Amount", typeof(RectTransform));
        textGo.transform.SetParent(cell.transform, false);
        var tmp = textGo.AddComponent<TextMeshProUGUI>();
        tmp.text = overrideLabel ?? amount.ToString();
        tmp.font = rewardText.font;
        tmp.fontSize = rewardText.fontSize;
        tmp.color = rewardText.color;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.raycastTarget = false;
        tmp.enableWordWrapping = false;
        textGo.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (acceptButton != null && acceptButton.interactable) SetLit(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetLit(false);
    }

    private void SetLit(bool lit)
    {
        if (cardImage != null) cardImage.color = lit ? CardLit : CardRest;
        if (cardStroke != null) { Color c = cardStroke.color; c.a = lit ? 0.6f : 0.3f; cardStroke.color = c; }
        if (acceptImage != null) acceptImage.color = lit ? ButtonLit : ButtonRest;
    }

    private void AcceptMission()
    {
        acceptButton.interactable = false;

        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.Board_PaperTake);

        transform.SetParent(transform.root);
        transform.SetAsLastSibling();

        SaveMissionForWorld();
        _flying = true;
        StartCoroutine(FlyToCornerRoutine());
    }

    // ==== A TAKEN PAPER NEVER OUTLIVES ITS FLIGHT ====
    //
    // The taken paper is moved to the board's root and flies off in a
    // coroutine. Closing the board mid-flight deactivates that root, which
    // kills the coroutine before its Destroy — and the half-flown paper was
    // left on the board, showing again every time it was opened, for good.
    // The mission is already saved by then, so the paper has no reason left
    // to exist: if it is switched off while flying, it goes.
    private bool _flying;

    private void OnDisable()
    {
        if (_flying) Destroy(gameObject);
    }

    private void SaveMissionForWorld()
    {
        if (MissionManager.Instance != null)
        {
            MissionManager.Instance.AddNewMission(myMissionData, myMissionData.targetAmount);
        }
    }

    private IEnumerator FlyToCornerRoutine()
    {
        Vector3 startPos = rectTransform.localPosition;

        // ������ ��������� ������ ������ �������� �������: ������ ����� � ������ 
        // (��������� ����, �� �������� ������ To-Do ����)
        // -600 �� �� X ��������� ������� ���� ����!
        Vector3 targetPos = startPos + new Vector3(-600f, 300f, 0f);
        Vector3 startScale = rectTransform.localScale;

        float timer = 0f;
        while (timer < flyDuration)
        {
            // Unscaled: the board can be open while the game clock is stopped.
            timer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(timer / flyDuration);

            // ���������� ��� ������ ��������� (�������� ����� ����������, ���� ���� ������)
            float easeInBack = progress * progress * (2.70158f * progress - 1.70158f);

            // ������������
            rectTransform.localPosition = Vector3.LerpUnclamped(startPos, targetPos, easeInBack);
            rectTransform.localScale = Vector3.Lerp(startScale, Vector3.zero, progress);

            // ����� ��������� �� ��� ������� ��� �����
            rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, -25f, progress));

            canvasGroup.alpha = Mathf.Lerp(1f, 0f, progress);

            yield return null;
        }
        Destroy(gameObject);
    }
}