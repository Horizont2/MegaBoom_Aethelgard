using TMPro;
using UnityEngine;

// A centred line of "LABEL  [icon] n  [icon] n ..." on an authored strip.
//
// The strip, the label and the slots are authored in the prefab/scene (each
// slot a RectTransform with an "Icon" Image and a "Count" text). This only
// writes the numbers, hides the slots with nothing in them, and lays the rest
// out centred by their measured widths, so a long translation of the label
// pushes the icons along instead of running into them.
public static class UIIconStrip
{
    private const float LabelGap = 22f;
    private const float IconSize = 30f;
    private const float IconToCount = 6f;

    // Returns false (and hides the strip) when every value is zero.
    public static bool Show(RectTransform strip, TextMeshProUGUI label, string labelText,
                            RectTransform[] slots, int[] values, string countFormat)
    {
        if (strip == null) return false;
        bool any = false;
        for (int i = 0; values != null && i < values.Length; i++) if (values[i] > 0) { any = true; break; }
        strip.gameObject.SetActive(any);
        if (!any) return false;

        float total = 0f;
        float labelW = 0f;
        if (label != null)
        {
            label.text = labelText;
            labelW = label.GetPreferredValues(labelText).x;
            total += labelW;
        }

        var countW = new float[slots != null ? slots.Length : 0];
        for (int i = 0; i < countW.Length; i++)
        {
            if (slots[i] == null) continue;
            bool on = values != null && i < values.Length && values[i] > 0;
            slots[i].gameObject.SetActive(on);
            if (!on) continue;
            var count = slots[i].Find("Count")?.GetComponent<TextMeshProUGUI>();
            string s = string.Format(countFormat, values[i]);
            if (count != null) { count.text = s; countW[i] = count.GetPreferredValues(s).x; }
            total += LabelGap + IconSize + IconToCount + countW[i];
        }

        float x = -total * 0.5f;
        if (label != null)
        {
            Place(label.rectTransform, x, labelW);
            x += labelW;
        }
        for (int i = 0; i < countW.Length; i++)
        {
            if (slots[i] == null || !slots[i].gameObject.activeSelf) continue;
            x += LabelGap;
            float w = IconSize + IconToCount + countW[i];
            Place(slots[i], x, w);
            var icon = slots[i].Find("Icon") as RectTransform;
            if (icon != null) Place(icon, 0f, IconSize, IconSize);
            var count = slots[i].Find("Count") as RectTransform;
            if (count != null) Place(count, IconSize + IconToCount, countW[i]);
            x += w;
        }
        return true;
    }

    // Left edge at x (relative to the parent's centre for direct children of
    // the strip, to the slot's left edge for a slot's own parts).
    private static void Place(RectTransform rt, float x, float width, float height = -1f)
    {
        bool inSlot = rt.parent != null && rt.parent.name.StartsWith("Slot_");
        rt.anchorMin = rt.anchorMax = new Vector2(inSlot ? 0f : 0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(width, height > 0f ? height : rt.sizeDelta.y);
    }
}
