using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// One card of the level-up choice. It has three looks: resting, lit (under
// the pointer, and wherever the RANDOM roulette is passing) and picked. The
// lit and picked looks warm the card, brighten its frame and the ring round
// the icon, and turn the accent under the text red; the text itself stays
// light on every state, so a picked card never reads black-on-yellow.
public class UpgradeButtonUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI Elements")]
    public Image bgImage;
    public Image iconImage;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI descriptionText;
    [Tooltip("The bonus on its own chip (\"+5 Damage\"). When set, LevelUpManager writes the bonus here instead of appending it to the description.")]
    public TextMeshProUGUI statText;
    [Tooltip("The chip behind statText; hidden when an upgrade has no bonus line.")]
    public GameObject statChip;
    public Button buttonComponent;

    [Header("Card frame (optional)")]
    public Image strokeImage;
    public Image ringImage;
    public Image accentBar;

    [Header("Card colours")]
    public Color normalColor = new Color(0.086f, 0.075f, 0.07f, 0.92f);
    public Color hoverColor = new Color(0.227f, 0.149f, 0.11f, 0.94f);
    public Color selectedColor = new Color(0.30f, 0.19f, 0.13f, 0.96f);

    private static readonly Color TitleRest = new Color(0.953f, 0.925f, 0.878f, 1f);
    private static readonly Color TitleLit = new Color(0.984f, 1f, 0.792f, 1f);
    private static readonly Color BodyText = new Color(0.81f, 0.776f, 0.714f, 1f);
    private static readonly Color AccentRest = new Color(0.918f, 0.898f, 0.851f, 0.18f);
    private static readonly Color AccentLit = new Color(0.71f, 0.28f, 0.28f, 1f);
    private const float StrokeRest = 0.28f, StrokeLit = 0.62f;
    private const float RingRest = 0.35f, RingLit = 0.75f;

    private void Awake()
    {
        if (buttonComponent == null) buttonComponent = GetComponent<Button>();
        ResetVisuals();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!buttonComponent.interactable) return;
        ShowHover();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Hover);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (buttonComponent.interactable) ResetVisuals();
    }

    // The lit look. Also what the RANDOM roulette shows as it passes a card.
    public void ShowHover()
    {
        Apply(hoverColor, true);
        transform.localScale = new Vector3(1.03f, 1.03f, 1.03f);
    }

    public void ResetVisuals()
    {
        Apply(normalColor, false);
        transform.localScale = Vector3.one;
    }

    // The card that was chosen, by click or by the roulette.
    public void HighlightAsSelected()
    {
        Apply(selectedColor, true);
        transform.localScale = new Vector3(1.05f, 1.05f, 1.05f);
    }

    public void ResetTextColors()
    {
        if (titleText != null) titleText.color = TitleRest;
        if (descriptionText != null) descriptionText.color = BodyText;
    }

    private void Apply(Color bg, bool lit)
    {
        if (bgImage != null) bgImage.color = bg;
        SetAlpha(strokeImage, lit ? StrokeLit : StrokeRest);
        SetAlpha(ringImage, lit ? RingLit : RingRest);
        if (accentBar != null) accentBar.color = lit ? AccentLit : AccentRest;
        if (titleText != null) titleText.color = lit ? TitleLit : TitleRest;
    }

    private static void SetAlpha(Image img, float a)
    {
        if (img == null) return;
        Color c = img.color;
        c.a = a;
        img.color = c;
    }
}
