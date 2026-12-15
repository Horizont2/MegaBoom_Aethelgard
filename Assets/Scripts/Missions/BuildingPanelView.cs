using UnityEngine;
using UnityEngine.UI;
using TMPro;

// The parts of the camp building panel that CampBuilding does not own.
//
// Every building carries its own copy of InteractUI_Canvas, and the scene
// buildings point their CampBuilding fields at the objects of that copy one by
// one. Anything new on the panel would have needed the same wiring repeated on
// six buildings; this sits on the panel itself instead, so the prefab carries
// its own references and CampBuilding only has to ask for it.
//
// It also runs the small bits of the panel that need no data: the key chip in
// the hold ring gives way to the percentage once the player starts holding,
// and the close hint shows its key on a chip of its own.
public class BuildingPanelView : MonoBehaviour
{
    [Header("Effect block")]
    [Tooltip("Small caption over the effect line: \"Production\" / \"Feature\".")]
    public TextMeshProUGUI effectLabel;
    [Tooltip("Build or upgrade time, or the max-level note.")]
    public TextMeshProUGUI effectTime;

    [Header("What the player has, under each cost")]
    public TextMeshProUGUI haveWood;
    public TextMeshProUGUI haveStone;
    public TextMeshProUGUI haveFood;

    [Header("Hold ring")]
    public Image holdFill;
    public GameObject keyChip;
    public TextMeshProUGUI keyChipLabel;
    public TextMeshProUGUI progressText;

    [Header("Close hint")]
    public TextMeshProUGUI closeChipLabel;
    public TextMeshProUGUI closeLabel;

    public static readonly Color CostOk = new Color(0.953f, 0.925f, 0.878f, 1f);
    public static readonly Color CostShort = new Color(0.91f, 0.55f, 0.5f, 1f);
    private static readonly Color HaveOk = new Color(0.66f, 0.62f, 0.56f, 1f);

    private void OnEnable()
    {
        bool pad = InputCompat.AnyControllerConnected;
        if (keyChipLabel != null) keyChipLabel.text = pad ? "A" : "E";
        if (closeChipLabel != null) closeChipLabel.text = pad ? "X" : "F";
        if (closeLabel != null)
        {
            // The key is on its own chip, so the label is the words alone.
            if (closeLabel.GetComponent<NoAutoLocalize>() == null) closeLabel.gameObject.AddComponent<NoAutoLocalize>();
            closeLabel.text = LocalizationManager.Tr("[F] Close").Replace("[F]", "").Trim();
        }
        Update();
    }

    private void Update()
    {
        bool holding = holdFill != null && holdFill.fillAmount > 0.001f;
        if (keyChip != null && keyChip.activeSelf == holding) keyChip.SetActive(!holding);
        if (progressText != null && progressText.enabled != holding) progressText.enabled = holding;
    }

    // "have 420" under a cost, in the warning colour when it falls short.
    public static void SetHave(TextMeshProUGUI label, int have, int need)
    {
        if (label == null) return;
        if (need < 0) { label.text = ""; return; }
        label.text = LocalizationManager.Tr("CB_HAVE", have);
        label.color = have >= need ? HaveOk : ColorblindPalette.Bad(CostShort);
    }
}
