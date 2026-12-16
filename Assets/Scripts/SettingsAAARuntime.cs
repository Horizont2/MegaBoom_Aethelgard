using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

// Runtime controller attached to the AAA Settings root by the editor
// builder. Drives category switching, hover-to-describe on the right
// rail, and the Reset / Discard / Apply footer buttons.
public class SettingsAAARuntime : MonoBehaviour
{
    [System.Serializable]
    public class HoverRow
    {
        public GameObject row;
        public string description;
    }

    public SettingsUI settingsUI;
    public CanvasGroup canvasGroup;
    public TextMeshProUGUI descriptionText;

    public List<RectTransform> categoryRoots = new List<RectTransform>();
    public List<Image> categoryStripes = new List<Image>();

    public Color accentColor = new Color(1f, 0.82f, 0.24f, 1f);
    public Color dimAccent = new Color(1f, 0.82f, 0.24f, 0.12f);

    public List<HoverRow> hoverRows = new List<HoverRow>();

    private int activeIndex = 0;
    private string defaultDescription = "Mouse over any option to read what it does.";

    // Editor-time AddListener calls don't survive scene save / play-mode
    // reloads — only persistent UnityEvent links from the inspector do.
    // Re-wire every button ourselves in OnEnable so the panel works
    // whether the user re-built it just now or loaded the saved scene.
    private void Awake() { Initialise(); }
    private void OnEnable()
    {
        Initialise();
        LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        LocalizationManager.OnLanguageChanged += OnLanguageChanged;
    }
    private void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguageChanged; }

    // Picking a language in this very panel has to re-letter the tabs at once.
    private void OnLanguageChanged()
    {
        StripCategoryIconGlyphs();
        SetDescription(defaultDescription);
    }

    public void Initialise()
    {
        StripCategoryIconGlyphs();

        // Hook hover behaviour into the runtime; the editor builder already
        // attaches a SettingsAAARowHover stub per row that defers to us.
        foreach (var hr in hoverRows)
        {
            if (hr.row == null) continue;
            SettingsAAARowHover h = hr.row.GetComponent<SettingsAAARowHover>();
            if (h == null) h = hr.row.AddComponent<SettingsAAARowHover>();
            h.description = hr.description;
            h.runtime = this;
        }
        // Hook category buttons.
        for (int i = 0; i < categoryRoots.Count; i++)
        {
            int captured = i;
            Transform parent = transform;
            Transform btnHost = FindChildRecursive(parent, "Cat_" + categoryNameAt(i));
            if (btnHost != null)
            {
                Button btn = btnHost.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    // Play the tab-switch click here (not inside SwitchCategory)
                    // so the programmatic SwitchCategory(0) on open stays silent.
                    btn.onClick.AddListener(() =>
                    {
                        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Click);
                        SwitchCategory(captured);
                    });
                }
            }
        }

        // Header buttons.
        Button back = FindButtonByName("BackButton");
        if (back != null) { back.onClick.RemoveAllListeners(); back.onClick.AddListener(Close); }
        Button close = FindButtonByName("CloseButton");
        if (close != null) { close.onClick.RemoveAllListeners(); close.onClick.AddListener(Close); }

        // Footer buttons.
        Button reset = FindButtonByName("ResetButton");
        if (reset != null) { reset.onClick.RemoveAllListeners(); reset.onClick.AddListener(ResetDefaults); }
        Button discard = FindButtonByName("DiscardButton");
        if (discard != null) { discard.onClick.RemoveAllListeners(); discard.onClick.AddListener(Discard); }
        Button apply = FindButtonByName("ApplyButton");
        if (apply != null) { apply.onClick.RemoveAllListeners(); apply.onClick.AddListener(Apply); }

        WireGraphicsPresetLogic();
        SwitchCategory(0);
    }

    // ===== Graphics preset linkage =====
    // - When the user picks Low / Medium / High / Ultra → all individual
    //   tier dropdowns + toggles get snapped to the matching values.
    // - When the user touches any individual tier manually → preset is
    //   pushed to "Custom" so the UI reflects that it's no longer the
    //   stock preset.
    //
    // The Preset dropdown is rebuilt with 5 entries (Low / Medium / High
    // / Ultra / Custom). Other tier dropdowns are looked up via reflection
    // so the runtime stays decoupled from the exact field names.

    private void WireGraphicsPresetLogic()
    {
        if (settingsUI == null) return;
        var s = settingsUI;

        TMPro.TMP_Dropdown preset = s.qualityDropdown;
        if (preset != null)
        {
            preset.ClearOptions();
            preset.AddOptions(new List<string> { "Low", "Medium", "High", "Ultra", "Custom" });
            int saved = Mathf.Clamp(PlayerPrefs.GetInt("Settings_QualityLevel", 3), 0, 4);
            preset.SetValueWithoutNotify(saved);
            preset.RefreshShownValue();
            // Picking a preset is handled by SettingsUI's own listener on this
            // dropdown, from the one table in GraphicsAutoConfig.WritePreset.
        }

        HookTierDropdown(s.antiAliasingDropdown);
        HookTierDropdown(s.textureQualityDropdown);
        HookTierDropdown(s.shadowQualityDropdown);
        HookTierToggle(s.postFXToggle);
        HookTierToggle(s.dynamicShadowsToggle);
        HookTierToggle(s.motionBlurToggle);
        HookTierToggle(s.depthOfFieldToggle);
        HookTierToggle(s.bloomToggle);
        HookTierToggle(s.ambientOcclusionToggle);
        HookTierToggle(s.volumetricsToggle);
        HookTierSlider(s.shadowDistanceSlider);
        HookTierSlider(s.renderScaleSlider);
    }

    private void HookTierDropdown(TMPro.TMP_Dropdown d)
    {
        if (d == null) return;
        d.onValueChanged.RemoveListener(OnTierTouched);
        d.onValueChanged.AddListener(OnTierTouched);
    }
    private void HookTierToggle(Toggle t)
    {
        if (t == null) return;
        t.onValueChanged.RemoveListener(OnTierTouchedBool);
        t.onValueChanged.AddListener(OnTierTouchedBool);
    }
    private void HookTierSlider(Slider s)
    {
        if (s == null) return;
        s.onValueChanged.RemoveListener(OnTierTouchedFloat);
        s.onValueChanged.AddListener(OnTierTouchedFloat);
    }

    private void OnTierTouched(int _) { MarkCustomPreset(); }
    private void OnTierTouchedBool(bool _) { MarkCustomPreset(); }
    private void OnTierTouchedFloat(float _) { MarkCustomPreset(); }

    // ==== OPENING THE PANEL TURNED EVERY PRESET INTO "CUSTOM" ====
    //
    // SettingsUI.OpenSettings loads each control from PlayerPrefs, and any
    // control whose prefab value differed from the saved one fired its change
    // event — which landed here and flipped the preset to Custom. Closing the
    // panel then saved Custom, and Custom used to drag the grass and draw
    // distances to Ultra. Loading a value is not the player touching it.
    private void MarkCustomPreset()
    {
        if (settingsUI == null || settingsUI.IsPopulating) return;
        var preset = settingsUI.qualityDropdown;
        if (preset == null) return;
        if (preset.value == 4) return;
        preset.SetValueWithoutNotify(4);
        preset.RefreshShownValue();
        // Saved straight away, so a Custom made from Low keeps Low's grass
        // and draw distance (SettingsApplier.DetailTier reads PresetBase).
        PlayerPrefs.SetInt("Settings_QualityLevel", 4);
    }

    public void Close()
    {
        if (settingsUI != null) settingsUI.CloseSettings();
        else gameObject.SetActive(false);
    }

    // Old AAA builds embedded a single-letter ASCII "icon" glyph
    // before each category label ("  G   GENERAL", "  P   GAMEPLAY",
    // …). Designers wanted to swap those for real image icons later,
    // and TMP was logging missing-glyph warnings on Unicode fallbacks.
    // Strip the prefix at runtime so the existing prefab works without
    // a rebuild — leaves the canonical label so AutoLocalize +
    // SmartTranslate can still translate "GENERAL" / "GAMEPLAY" / …
    private static readonly string[] s_canonicalCategories =
        { "GENERAL", "GAMEPLAY", "AUDIO", "VIDEO", "GRAPHICS", "CONTROLS", "ACCESSIBILITY", "LANGUAGE" };

    private void StripCategoryIconGlyphs()
    {
        var labels = GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
        foreach (var lbl in labels)
        {
            if (lbl == null) continue;
            // Only touch labels that sit on Cat_* GameObjects so we
            // don't mangle row labels that happen to start with extra
            // whitespace.
            Transform p = lbl.transform.parent;
            if (p == null || !p.name.StartsWith("Cat_")) continue;
            string current = lbl.text ?? "";
            string trimmed = current.Trim();
            // ==== THE TABS WERE WRITTEN IN ENGLISH, AFTER THE TRANSLATOR ====
            //
            // This padded every tab to "   GENERAL" and so on, which is not a
            // key, so no language ever reached the category names. The tab
            // is found by its English name, or by any language's name for it
            // once it has been translated, and written back translated.
            //
            // Matched by the Cat_ object's name first, which never changes.
            string canonical = null;
            for (int i = 0; i < s_canonicalCategories.Length && canonical == null; i++)
                if (p.name.Equals("Cat_" + s_canonicalCategories[i], System.StringComparison.OrdinalIgnoreCase))
                    canonical = s_canonicalCategories[i];
            for (int i = 0; i < s_canonicalCategories.Length && canonical == null; i++)
            {
                if (trimmed.EndsWith(s_canonicalCategories[i])
                    || trimmed.EndsWith(LocalizationManager.Tr(s_canonicalCategories[i])))
                    canonical = s_canonicalCategories[i];
            }
            if (canonical == null) continue;
            string clean = "   " + LocalizationManager.Tr(canonical);
            if (current != clean) lbl.text = clean;
        }
    }

    private string categoryNameAt(int i)
    {
        // Mirrors SettingsPanelAAABuilder.Categories order.
        string[] names = { "General", "Gameplay", "Audio", "Video", "Graphics", "Controls", "Accessibility", "Language" };
        return i >= 0 && i < names.Length ? names[i] : "";
    }

    public void SwitchCategory(int idx)
    {
        activeIndex = idx;
        for (int i = 0; i < categoryRoots.Count; i++)
        {
            if (categoryRoots[i] != null) categoryRoots[i].gameObject.SetActive(i == idx);
        }
        // Drive per-button state via SettingsAAACategoryButton if present
        // (two-layer themed flow).
        var stateBtns = GetComponentsInChildren<SettingsAAACategoryButton>(true);
        if (stateBtns != null && stateBtns.Length > 0)
        {
            var theme = GetComponent<SettingsAAATheme>();
            for (int i = 0; i < stateBtns.Length; i++)
            {
                if (stateBtns[i] == null) continue;
                if (theme != null) stateBtns[i].theme = theme;
                stateBtns[i].SetSelected(i == idx);
            }
            // Always keep every Stroke layer visible — colour drives the
            // selected/default look. A stuck disabled flag from the old
            // categoryStripes flow would otherwise hide 7 of 8 cards.
            for (int i = 0; i < categoryStripes.Count; i++)
                if (categoryStripes[i] != null) categoryStripes[i].enabled = true;
        }
        else
        {
            for (int i = 0; i < categoryStripes.Count; i++)
                if (categoryStripes[i] != null) categoryStripes[i].enabled = (i == idx);
        }
        SetDescription(defaultDescription);
    }

    public void SetDescription(string text)
    {
        // Run every description through LocalizationManager so the
        // right-rail copy follows the active language. English text is
        // also the localisation key so designers can wire entries via
        // Add6/Add7 in LocalizationManager. Missing keys fall through
        // to the literal English string — nothing breaks if a
        // translation isn't ready yet.
        if (descriptionText != null)
            descriptionText.text = string.IsNullOrEmpty(text) ? text : LocalizationManager.Tr(text);
    }

    public void ClearDescription()
    {
        SetDescription(defaultDescription);
    }

    public void Apply()
    {
        // CloseSettings saves every control and then applies everything.
        if (settingsUI != null) settingsUI.CloseSettings();
        else if (SettingsApplier.Instance != null) SettingsApplier.Instance.ApplyAll();
    }

    public void Discard()
    {
        // Restores what every setting held when the panel opened. (It used to
        // call CloseSettings, which saves the controls — the same as Apply.)
        if (settingsUI != null) settingsUI.DiscardChanges();
        else if (SettingsApplier.Instance != null) SettingsApplier.Instance.ApplyAll();
    }

    public void ResetDefaults()
    {
        // Apply per-category PlayerPrefs defaults, then re-open the panel
        // so reload-from-prefs picks them up.
        // 8 categories: General, Gameplay, Audio, Video, Graphics,
        // Controls, Accessibility, Language. Each branch only resets the
        // prefs it owns so other tabs stay untouched.
        switch (activeIndex)
        {
            case 0: // General
                PlayerPrefs.SetInt("Settings_FPSLimit", 1);
                PlayerPrefs.SetInt("Settings_ShowFPS", 0);
                PlayerPrefs.SetInt("Settings_AutoSave", 1);
                break;
            case 1: // Gameplay
                PlayerPrefs.SetInt("Settings_DamagePopups", 1);
                PlayerPrefs.SetInt("Settings_ScreenShake", 1);
                PlayerPrefs.SetInt("Settings_HitStop", 1);
                PlayerPrefs.SetInt("Settings_LowHpVignette", 1);
                PlayerPrefs.SetInt("Settings_TutorialHints", 1);
                PlayerPrefs.SetInt("Settings_Difficulty", 1);
                PlayerPrefs.SetInt("Settings_HoldToggleSprint", 0);
                break;
            case 2: // Audio — the same defaults AudioManager and SettingsApplier boot with
                PlayerPrefs.SetFloat("Settings_MasterVol", 80f);
                PlayerPrefs.SetFloat("Settings_MusicVol", 65f);
                PlayerPrefs.SetFloat("Settings_SFXVol", 90f);
                PlayerPrefs.SetFloat("Settings_VoiceVol", 100f);
                PlayerPrefs.SetFloat("Settings_UIVol", 70f);
                PlayerPrefs.SetFloat("Settings_AmbientVol", 75f);
                PlayerPrefs.SetInt("Settings_MuteWhenUnfocused", 1);
                break;
            case 3: // Video
                PlayerPrefs.DeleteKey("Settings_ResolutionIndex");
                PlayerPrefs.DeleteKey("Settings_RefreshRateIndex");
                // Borderless, not exclusive: see SettingsApplier.ApplyResolution
                // on why exclusive is the alt-tab crash mode.
                PlayerPrefs.SetInt("Settings_WindowMode", 1);
                // Forget the monitor rather than force the first one: the
                // window stays on whichever screen it is on.
                PlayerPrefs.DeleteKey("Settings_Monitor");
                PlayerPrefs.SetInt("Settings_VSync", 0);
                PlayerPrefs.SetInt("Settings_FpsCapIndex", 2);
                PlayerPrefs.SetFloat("Settings_FieldOfView", SettingsApplier.DefaultFieldOfView);
                PlayerPrefs.SetFloat("Settings_Brightness", 1f);
                PlayerPrefs.SetFloat("Settings_Gamma", 1f);
                break;
            case 4: // Graphics — back to what this machine was detected as
                GraphicsAutoConfig.WritePreset((int)GraphicsAutoConfig.Recommended());
                break;
            case 5: // Controls
                PlayerPrefs.SetFloat("Settings_MouseSensitivity", 1f);
                PlayerPrefs.SetInt("Settings_InvertYAxis", 0);
                PlayerPrefs.SetInt("Settings_ControllerVibration", 1);
                PlayerPrefs.SetFloat("Settings_AimAssist", 0.4f);
                break;
            case 6: // Accessibility
                PlayerPrefs.SetInt("Settings_Subtitles", 1);
                PlayerPrefs.SetInt("Settings_SubtitleSize", 1);
                PlayerPrefs.SetInt("Settings_SubtitleBg", 1);
                PlayerPrefs.SetInt("Settings_Colorblind", 0);
                PlayerPrefs.SetInt("Settings_HighContrast", 0);
                PlayerPrefs.SetInt("Settings_ReduceMotion", 0);
                PlayerPrefs.SetInt("Settings_Photosensitivity", 0);
                PlayerPrefs.SetFloat("Settings_UIScale", SettingsApplier.DefaultUIScale);
                break;
            case 7: // Language
                LocalizationManager.CurrentLanguage = 0;   // through the manager, so every label re-translates now
                PlayerPrefs.SetInt("Settings_VoiceLanguage", 0);
                break;
        }
        PlayerPrefs.Save();

        // ==== RESET WAS UNDONE BY ITS OWN LAST LINE ====
        //
        // It used to re-show the values by calling CloseSettings and then
        // OpenSettings. CloseSettings SAVES every control — the old values
        // still sitting in them — over the defaults written just above, so
        // Reset wrote the defaults, overwrote them with the old settings, and
        // re-displayed the old settings. The controls are reloaded from the
        // prefs directly now, and nothing writes the old values back.
        if (settingsUI != null) settingsUI.LoadControlsFromPrefs();
        SubtitleSettings.NotifyChanged();
        SettingsApplier.Instance?.ApplyAll();
    }

    private Button FindButtonByName(string name)
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        foreach (var b in buttons) if (b.name == name) return b;
        return null;
    }

    private Transform FindChildRecursive(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (c.name == name) return c;
            Transform deep = FindChildRecursive(c, name);
            if (deep != null) return deep;
        }
        return null;
    }
}
