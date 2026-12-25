using UnityEngine;
using System.Collections.Generic;

// Клас-маркер. Якщо повісити його на текст, AutoLocalize не буде його чіпати
public class LocalizedText : MonoBehaviour { }

// Lightweight localisation pipeline. Hardcoded English + Ukrainian
// strings live in a static dictionary so new languages can be added
// without an asset pipeline; the public API is a plain Tr(key)
// lookup that gracefully falls through to the key itself when an
// entry is missing.
//
// Usage in code:
//     toastText.text = LocalizationManager.Tr("MISSION_COMPLETE");
//     dialogueLabel.text = LocalizationManager.Tr("DIALOGUE_INTRO", "Aethelgard");
//
// The selected language persists via PlayerPrefs (Settings_Language)
// and a change broadcasts OnLanguageChanged so UI can re-pull strings.
public static partial class LocalizationManager
{
    // Order MUST match the LANGUAGE dropdown in SettingsPanelAAABuilder:
    //   English / Українська / Русский / Español / Deutsch / Français / Polski / 简体中文
    public enum Lang { English, Ukrainian, Russian, Spanish, German, French, Polish, Chinese }

    public static event System.Action OnLanguageChanged;

    private static Lang s_lang = Lang.English;
    private static bool s_loaded;

    private static readonly Dictionary<string, string> s_en = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_uk = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_ru = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_es = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_de = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_fr = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_pl = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> s_zh = new Dictionary<string, string>();

    // int for dropdown parity. 0=EN, 1=UK, 2=RU, 3=ES, 4=DE, 5=FR, 6=PL.
    // Highest shipped language INDEX (0 = English, 1 = Ukrainian,
    // 2 = Russian, …). Bump this once RU/ES/DE/FR/PL coverage is
    // complete — until then the setter clamps here so half-translated
    // languages can't be selected via any dropdown / hotkey / save.
    // 0=EN, 1=UK, 2=RU, 3=ES, 4=DE, 5=FR, 6=PL. Raised to 6 for the
    // full 7-language ship. Keys that still lack a translation in one
    // of the newer languages fall through to English via the runtime
    // Tr() fallback — visible but never wrong. The supplement passes
    // below fill them in batch by batch.
    // 7 = Simplified Chinese (LocalizationManager.Chinese.cs).
    public const int MAX_SHIPPED_LANGUAGE = 7;

    public static int CurrentLanguage
    {
        get { EnsureLoaded(); return (int)s_lang; }
        set
        {
            EnsureLoaded();
            Lang newLang = (Lang)Mathf.Clamp(value, 0, MAX_SHIPPED_LANGUAGE);
            if (s_lang == newLang) return;
            s_lang = newLang;
            PlayerPrefs.SetInt("Settings_Language", (int)s_lang);
            PlayerPrefs.Save();
            OnLanguageChanged?.Invoke();
        }
    }

    public static string Tr(string key)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(key)) return key;
        Dictionary<string, string> active = ActiveDictionary();
        if (active.TryGetValue(key, out string v)) return v;
        // Always fall through to English if the active locale is missing
        // the entry — keeps unlocalised strings readable instead of
        // surfacing the raw key in the UI.
        if (s_lang != Lang.English && s_en.TryGetValue(key, out v)) return v;
        // Compositional fallback for armor names like
        //   "Abyssal Chestplate", "Knight Boots (Elite)",
        //   "Barbarian's Officer Axe"
        // — decompose into set / piece / variant and translate each part
        // separately. Saves registering 108 armor combinations one-by-one.
        // Only runs when the key genuinely wasn't a direct hit AND the
        // active locale actually differs from English (no work in English).
        if (s_lang != Lang.English)
        {
            string composed = TryComposeTranslation(key, active);
            if (composed != null) return composed;
        }
        return key; // last resort — key acts as the literal string
    }

    // Split "X Y (Z)" into pieces, translate whichever ones we have, and
    // rebuild. Returns null if NOTHING could be translated — the caller
    // then falls through to the English literal.
    private static string TryComposeTranslation(string raw, Dictionary<string, string> active)
    {
        // Peel a trailing " (Variant)" first — the variant tag is a common
        // suffix on armor names.
        string variant = null;
        string body = raw;
        int parenIdx = body.LastIndexOf(" (");
        if (parenIdx > 0 && body.EndsWith(")"))
        {
            variant = body.Substring(parenIdx + 1); // includes the ()
            body = body.Substring(0, parenIdx);
        }

        // Body is "Word Word Word …" — translate every whitespace-
        // separated token individually. If ANY token has no translation
        // in the active dictionary and no fallback in English, bail out
        // for this token (keep original word).
        string[] words = body.Split(' ');
        bool anyTranslated = false;
        for (int i = 0; i < words.Length; i++)
        {
            string w = words[i];
            if (string.IsNullOrEmpty(w)) continue;
            if (active.TryGetValue(w, out string t))
            {
                words[i] = t;
                anyTranslated = true;
            }
        }

        string variantOut = null;
        if (variant != null)
        {
            if (active.TryGetValue(variant, out string vt)) { variantOut = vt; anyTranslated = true; }
            else variantOut = variant;
        }

        if (!anyTranslated) return null; // nothing to give — let caller fall back
        // Chinese runs words together: "Knight Boots" is 骑士靴子, not 骑士 靴子.
        string gap = s_lang == Lang.Chinese ? "" : " ";
        string joined = string.Join(gap, words);
        return variantOut != null ? joined + gap + variantOut : joined;
    }

    private static Dictionary<string, string> ActiveDictionary()
    {
        switch (s_lang)
        {
            case Lang.Ukrainian: return s_uk;
            case Lang.Russian:   return s_ru;
            case Lang.Spanish:   return s_es;
            case Lang.German:    return s_de;
            case Lang.French:    return s_fr;
            case Lang.Polish:    return s_pl;
            case Lang.Chinese:   return s_zh;
            default:             return s_en;
        }
    }

    public static string Tr(string key, params object[] args)
    {
        string template = Tr(key);
        return args == null || args.Length == 0 ? template : string.Format(template, args);
    }

    // Cheap check — is this literal a registered English key? Used by
    // AutoLocalizeScene to decide "should I try to translate this TMP
    // label" without allocating on strings that aren't ours.
    public static bool HasKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        EnsureLoaded();
        return s_en.ContainsKey(key);
    }

    // ==== STEAM'S LANGUAGE ====
    //
    // Steam tells a game which language its owner picked for it (Library →
    // Properties → General → Language, which defaults to the client's own
    // language). A game that ignores it opens in English for a Polish player
    // until they go looking in the settings — and the store page promises
    // otherwise.
    //
    // The rules, so an in-game choice is never trampled:
    //   * No language chosen yet (first launch)        → Steam's language.
    //   * Steam's language differs from last launch    → the player changed it
    //     in Steam on purpose → follow it.
    //   * Otherwise                                     → the in-game choice stands.
    // A Steam language the game does not ship changes nothing.
    private const string PlatformSeenKey = "Settings_PlatformLanguageSeen";

    public static void ApplyPlatformLanguage(string steamLanguage)
    {
        if (string.IsNullOrEmpty(steamLanguage)) return;
        steamLanguage = steamLanguage.Trim().ToLowerInvariant();
        string seen = PlayerPrefs.GetString(PlatformSeenKey, "");
        bool firstRun = !PlayerPrefs.HasKey("Settings_Language");
        bool changedInSteam = seen.Length > 0 && seen != steamLanguage;
        PlayerPrefs.SetString(PlatformSeenKey, steamLanguage);
        PlayerPrefs.Save();

        int lang = FromSteamLanguage(steamLanguage);
        if (lang < 0 || !(firstRun || changedInSteam)) return;
        CurrentLanguage = lang;
        // Saved explicitly: the setter skips saving when the language is
        // already the active one, and a first launch in English must still
        // count as "chosen" next time.
        PlayerPrefs.SetInt("Settings_Language", lang);
        PlayerPrefs.Save();
    }

    // Steam's API language codes (partner.steamgames.com → Languages).
    private static int FromSteamLanguage(string s)
    {
        switch (s)
        {
            case "english":   return (int)Lang.English;
            case "ukrainian": return (int)Lang.Ukrainian;
            case "russian":   return (int)Lang.Russian;
            case "spanish":
            case "latam":     return (int)Lang.Spanish;
            case "german":    return (int)Lang.German;
            case "french":    return (int)Lang.French;
            case "polish":    return (int)Lang.Polish;
            case "schinese":  return (int)Lang.Chinese;
            default:          return -1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        s_loaded = false;
    }

    private static void EnsureLoaded()
    {
        if (s_loaded) return;
        s_loaded = true;
        s_lang = (Lang)PlayerPrefs.GetInt("Settings_Language", 0);
        Seed();
    }

    private static void Seed()
    {
        // === Core UI ===
        Add("UI_SAVE_AND_CLOSE", "SAVE & CLOSE", "ЗБЕРЕГТИ І ЗАКРИТИ");
        Add("UI_CLOSE", "CLOSE", "ЗАКРИТИ");
        Add("UI_CONFIRM", "CONFIRM", "ПІДТВЕРДИТИ");
        Add("UI_CANCEL", "CANCEL", "СКАСУВАТИ");
        Add("UI_RESUME", "RESUME", "ПРОДОВЖИТИ");
        Add("UI_QUIT_TO_CAMP", "QUIT TO CAMP", "ВИЙТИ В ТАБІР");

        // === Settings ===
        Add("SETTINGS_TITLE", "SETTINGS", "НАЛАШТУВАННЯ");
        Add("SETTINGS_TAB_AUDIO", "AUDIO", "ЗВУК");
        Add("SETTINGS_TAB_GRAPHICS", "GRAPHICS", "ГРАФІКА");
        Add("SETTINGS_TAB_GAMEPLAY", "GAMEPLAY", "ГРА");
        Add("SETTINGS_TAB_CONTROLS", "CONTROLS", "КЕРУВАННЯ");
        Add("SETTINGS_TAB_LANG", "LANGUAGE", "МОВА");
        Add("SETTINGS_MASTER_VOLUME", "MASTER VOLUME", "ЗАГАЛЬНА ГУЧНІСТЬ");
        Add("SETTINGS_MUSIC_VOLUME", "MUSIC", "МУЗИКА");
        Add("SETTINGS_SFX_VOLUME", "SOUND EFFECTS", "ЕФЕКТИ");
        Add("SETTINGS_SENSITIVITY", "MOUSE SENSITIVITY", "ЧУТЛИВІСТЬ МИШІ");
        Add("SETTINGS_SUBTITLES", "SUBTITLES", "СУБТИТРИ");
        Add("SETTINGS_SUBTITLE_SIZE", "SUBTITLE SIZE", "РОЗМІР СУБТИТРІВ");
        Add("SETTINGS_SCREEN_SHAKE", "SCREEN SHAKE", "ТРЯСКА ЕКРАНУ");
        Add("SETTINGS_DMG_POPUPS", "DAMAGE NUMBERS", "ЦИФРИ УРОНУ");
        Add("SETTINGS_LIMIT_FPS", "LIMIT FPS TO 60", "ОБМЕЖИТИ FPS ДО 60");
        Add("SETTINGS_SHOW_FPS", "SHOW FPS COUNTER", "ПОКАЗАТИ ЛІЧИЛЬНИК FPS");
        Add("SETTINGS_COLORBLIND", "COLORBLIND MODE", "РЕЖИМ ДАЛЬТОНІКА");
        Add("SETTINGS_QUALITY", "GRAPHICS QUALITY", "ЯКІСТЬ ГРАФІКИ");
        Add("SETTINGS_QUALITY_LOW", "Low", "Низька");
        Add("SETTINGS_QUALITY_MED", "Medium", "Середня");
        Add("SETTINGS_QUALITY_HIGH", "High", "Висока");
        Add("SETTINGS_QUALITY_ULTRA", "Ultra", "Ультра");

        // === Notifications ===
        Add("TOAST_MISSION_DONE", "Mission Complete: {0}", "Завдання виконано: {0}");
        Add("TOAST_REGION_CLEARED", "Region Conquered: {0}", "Регіон захоплено: {0}");
        Add("TOAST_LEVEL_UP", "Level {0}", "Рівень {0}");
        Add("TOAST_ACHIEVEMENT", "Achievement Unlocked: {0}", "Досягнення: {0}");
        Add("TOAST_QUICKSAVED", "Game Saved", "Гру збережено");
        Add("TOAST_QUICKLOADED", "Save Restored", "Збереження відновлено");
        Add("TOAST_LORE_FOUND", "New Lore Entry: {0}", "Новий запис у літописі: {0}");

        // === Text-as-key entries for AutoLocalize ===
        // AutoLocalize uses the visible English text as the
        // localization key. Keep these in sync with what's shown in
        // scenes — missing entries fall through to the original.
        Add("PAUSED", "PAUSED", "ПАУЗА");
        Add("CONTINUE", "CONTINUE", "ПРОДОВЖИТИ");
        Add6("RESUME",            "RESUME",          "ПРОДОВЖИТИ",      "ПРОДОЛЖИТЬ",      "REANUDAR",         "FORTSETZEN",        "REPRENDRE");
        Add6("BACK TO MENU",      "BACK TO MENU",    "НА ГОЛОВНУ",      "В ГЛАВНОЕ МЕНЮ",  "VOLVER AL MENÚ",   "ZUM HAUPTMENÜ",     "MENU PRINCIPAL");
        Add6("SETTINGS",          "SETTINGS",        "НАЛАШТУВАННЯ",    "НАСТРОЙКИ",       "AJUSTES",          "EINSTELLUNGEN",     "PARAMÈTRES");
        Add6("BACK",              "BACK",            "НАЗАД",           "НАЗАД",           "ATRÁS",            "ZURÜCK",            "RETOUR");
        Add6("CLOSE",             "CLOSE",           "ЗАКРИТИ",         "ЗАКРЫТЬ",         "CERRAR",           "SCHLIESSEN",        "FERMER");
        Add6("APPLY",             "APPLY",           "ПРИЙНЯТИ",        "ПРИМЕНИТЬ",       "APLICAR",          "ÜBERNEHMEN",        "APPLIQUER");
        Add6("APPLY & CLOSE",     "APPLY & CLOSE",   "ПРИЙНЯТИ І ЗАКРИТИ","ПРИМЕНИТЬ И ЗАКРЫТЬ","APLICAR Y CERRAR","ÜBERNEHMEN U. SCHLIESSEN","APPLIQUER ET FERMER");
        Add6("RESET DEFAULTS",    "RESET DEFAULTS",  "СКИНУТИ ДО ЗАМОВЧУВАНЬ","СБРОСИТЬ ПО УМОЛЧАНИЮ","RESTABLECER","ZURÜCKSETZEN", "RÉINITIALISER");
        Add6("DISCARD",           "DISCARD",         "ВІДХИЛИТИ",       "ОТМЕНИТЬ",        "DESCARTAR",        "VERWERFEN",         "ANNULER");
        Add6("NEW GAME",          "NEW GAME",        "НОВА ГРА",        "НОВАЯ ИГРА",      "NUEVA PARTIDA",    "NEUES SPIEL",       "NOUVELLE PARTIE");
        Add6("LOAD GAME",         "LOAD GAME",       "ЗАВАНТАЖИТИ",     "ЗАГРУЗИТЬ",       "CARGAR PARTIDA",   "SPIEL LADEN",       "CHARGER");
        Add6("LOAD",              "LOAD",            "ЗАВАНТАЖИТИ",     "ЗАГРУЗИТЬ",       "CARGAR",           "LADEN",             "CHARGER");
        Add6("QUIT",              "QUIT",            "ВИЙТИ",           "ВЫХОД",           "SALIR",            "BEENDEN",           "QUITTER");
        Add6("QUIT TO DESKTOP",   "QUIT TO DESKTOP", "ВИЙТИ В ОС",      "ВЫЙТИ НА РАБОЧИЙ СТОЛ","SALIR AL ESCRITORIO","ZUM DESKTOP BEENDEN","QUITTER VERS BUREAU");
        Add6("EXIT",              "EXIT",            "ВИЙТИ",           "ВЫХОД",           "SALIR",            "BEENDEN",           "QUITTER");
        Add6("PLAY",              "PLAY",            "ГРАТИ",           "ИГРАТЬ",          "JUGAR",            "SPIELEN",           "JOUER");
        Add6("START",             "START",           "СТАРТ",           "СТАРТ",           "INICIAR",          "START",             "DÉMARRER");
        Add6("PAUSED",            "PAUSED",          "ПАУЗА",           "ПАУЗА",           "EN PAUSA",         "PAUSIERT",          "EN PAUSE");
        Add6("CONTINUE",          "CONTINUE",        "ПРОДОВЖИТИ",      "ПРОДОЛЖИТЬ",      "CONTINUAR",        "FORTSETZEN",        "CONTINUER");

        // Sidebar categories used by AAA settings panel — all 7 locales.
        Add7("GENERAL",       "GENERAL",       "ЗАГАЛЬНІ",     "ОБЩИЕ",       "GENERAL",     "ALLGEMEIN",   "GÉNÉRAL",        "OGÓLNE");
        Add7("GAMEPLAY",      "GAMEPLAY",      "ГРА",          "ИГРОВОЙ ПРОЦЕСС","JUEGO",    "SPIELABLAUF", "GAMEPLAY",       "ROZGRYWKA");
        Add7("AUDIO",         "AUDIO",         "ЗВУК",         "ЗВУК",        "AUDIO",       "AUDIO",       "AUDIO",          "DŹWIĘK");
        Add7("VIDEO",         "VIDEO",         "ВІДЕО",        "ВИДЕО",       "VIDEO",       "VIDEO",       "VIDÉO",          "WIDEO");
        Add7("GRAPHICS",      "GRAPHICS",      "ГРАФІКА",      "ГРАФИКА",     "GRÁFICOS",    "GRAFIK",      "GRAPHISMES",     "GRAFIKA");
        Add7("CONTROLS",      "CONTROLS",      "КЕРУВАННЯ",    "УПРАВЛЕНИЕ",  "CONTROLES",   "STEUERUNG",   "COMMANDES",      "STEROWANIE");
        Add7("ACCESSIBILITY", "ACCESSIBILITY", "ДОСТУПНІСТЬ",  "ДОСТУПНОСТЬ", "ACCESIBILIDAD","BARRIEREFREIHEIT","ACCESSIBILITÉ","DOSTĘPNOŚĆ");
        Add7("LANGUAGE",      "LANGUAGE",      "МОВА",         "ЯЗЫК",        "IDIOMA",      "SPRACHE",     "LANGUE",         "JĘZYK");

        // Section headers
        Add6("HUD",              "HUD",             "Інтерфейс",          "Интерфейс",           "HUD",            "HUD",            "ATH");
        Add6("SAVE",             "SAVE",            "ЗБЕРЕГТИ",   "СОХРАНИТЬ",    "GUARDAR",       "SPEICHERN",      "ENREGISTRER");
        Add6("MIX",              "MIX",             "МІКС",         "МИКС",          "MEZCLA",         "MIX",            "MIX");
        Add6("DISPLAY",          "DISPLAY",         "ЕКРАН",      "ЭКРАН",       "PANTALLA",       "ANZEIGE",        "AFFICHAGE");
        Add6("CAMERA",           "CAMERA",          "КАМЕРА",       "КАМЕРА",        "CÁMARA",         "KAMERA",         "CAMÉRA");
        Add6("QUALITY PRESET",   "QUALITY PRESET",  "ЯКІСТЬ","КАЧЕСТВО","CALIDAD",        "QUALITÄT","QUALITÉ");
        Add6("TIERS",            "TIERS",           "РІВНІ",        "УРОВНИ",        "NIVELES",        "STUFEN",         "NIVEAUX");
        Add6("POST-FX",          "POST-FX",         "ПОСТ-ЕФЕКТИ",  "ПОСТ-ЭФФЕКТЫ",  "POST-FX",        "POST-FX",        "POST-FX");
        Add6("MOUSE & KEYBOARD", "MOUSE & KEYBOARD","МИША ТА КЛАВІАТУРА","МЫШЬ И КЛАВИАТУРА","RATÓN Y TECLADO","MAUS & TASTATUR","SOURIS & CLAVIER");
        Add6("MOUSE & CAMERA",   "MOUSE & CAMERA",  "МИША ТА КАМЕРА","МЫШЬ И КАМЕРА", "RATÓN Y CÁMARA", "MAUS UND KAMERA","SOURIS ET CAMÉRA");
        Add6("GAMEPAD",          "GAMEPAD",         "ГЕЙМПАД",      "ГЕЙМПАД",       "MANDO",          "GAMEPAD",        "MANETTE");
        Add6("BINDINGS",         "BINDINGS",        "ПРИВ'ЯЗКИ",    "НАЗНАЧЕНИЯ",      "CONTROLES",   "TASTENBELEGUNG",       "TOUCHES");
        Add6("FEEDBACK",         "FEEDBACK",        "ЕФЕКТИ",       "ЭФФЕКТЫ",        "EFECTOS",     "EFFEKTE",       "EFFETS");
        Add6("DIFFICULTY",       "DIFFICULTY",      "СКЛАДНІСТЬ",   "СЛОЖНОСТЬ",     "DIFICULTAD",     "SCHWIERIGKEIT",  "DIFFICULTÉ");
        Add6("TUTORIAL",         "TUTORIAL",        "НАВЧАННЯ",     "ОБУЧЕНИЕ",      "TUTORIAL",       "TUTORIAL",       "TUTORIEL");
        Add6("BEHAVIOUR",        "BEHAVIOUR",       "ПОВЕДІНКА",    "ПОВЕДЕНИЕ",     "COMPORTAMIENTO", "VERHALTEN",      "COMPORTEMENT");
        Add6("VISUAL AIDS",      "VISUAL AIDS",     "ВІЗУАЛЬНА ДОПОМОГА","ВИЗУАЛЬНАЯ ПОМОЩЬ","AYUDAS VISUALES","SEHHILFEN",  "AIDES VISUELLES");
        Add6("UI",               "UI",              "Інтерфейс",    "Интерфейс",     "IU",       "UI","IU");
        Add6("TEXT",             "TEXT",            "ТЕКСТ",        "ТЕКСТ",         "TEXTO",          "TEXT",           "TEXTE");
        Add6("SUBTITLES",        "SUBTITLES",       "СУБТИТРИ",     "СУБТИТРЫ",      "SUBTÍTULOS",     "UNTERTITEL",     "SOUS-TITRES");
        Add6("PREVIEW",          "PREVIEW",         "ПРЕВ'Ю",       "ПРЕДПРОСМОТР",  "VISTA PREVIA",   "VORSCHAU",       "APERÇU");
        Add6("DESCRIPTION",      "DESCRIPTION",     "ОПИС",         "ОПИСАНИЕ",      "DESCRIPCIÓN",    "BESCHREIBUNG",   "DESCRIPTION");
        // Toggles & rows in settings panel
        Add6("Show FPS",     "Show FPS",     "Показувати FPS",     "Показывать FPS",  "Mostrar FPS",   "FPS anzeigen",     "Afficher FPS");
        Add6("Limit FPS",    "Limit FPS",    "Обмежити FPS",     "Ограничить FPS",  "Limitar FPS",   "FPS begrenzen",    "Limiter FPS");
        Add6("Auto-Save",    "Auto-Save",    "Автозбереження",  "Автосохранение",  "Autoguardado",  "Auto-Speichern",    "Sauvegarde auto");
        Add6("Damage Popups","Damage Popups","Числа шкоди",      "Числа урона",     "Números de daño","Schadenszahlen",   "Chiffres dégâts");
        Add6("Screen Shake", "Screen Shake", "Струс екрана",    "Тряска экрана",   "Vibración","Bildschütteln","Tremblement");
        Add6("Hit-Stop FX",  "Hit-Stop FX",  "Хіт-стоп","Хит-стоп","Hit-Stop","Trefferstopp",  "Hit-Stop");
        Add6("Low HP Vignette","Low HP Vignette","Віньєтка на низькому HP","Виньетка на низком HP","Viñeta HP baja","HP-Vignette","Vignette PV bas");
        Add6("Tutorial Hints","Tutorial Hints","Підказки навчання",       "Подсказки обучения",       "Consejos",   "Tutorial-Tipps",   "Conseils");
        Add6("Master",       "Master",       "Загальна",         "Общая",           "Maestro",       "Gesamt",  "Général");
        Add6("Music",        "Music",        "Музика",           "Музыка",          "Música",        "Musik",            "Musique");
        Add6("Sound FX",     "Sound FX",     "Звукові ефекти",           "Звук. эффекты","Efectos",       "Soundeffekte",     "Effets sonores");
        Add6("Voice",        "Voice",        "Голос",            "Голос",           "Voz",           "Stimme",           "Voix");
        Add6("Ambient",      "Ambient",      "Атмосфера",        "Окружение",       "Ambiente",      "Umgebung",         "Ambiance");
        Add6("Mute When Unfocused","Mute When Unfocused","Без звуку у фоні","Без звука в фоне","Silenciar en 2.º plano","Stumm im Hintergrund","Muet en arrière-plan");
        Add6("Resolution",   "Resolution",   "Роздільність","Разрешение",    "Resolución",    "Auflösung",        "Résolution");
        Add6("Window Mode",  "Window Mode",  "Режим вікна",      "Режим окна",      "Modo ventana","Fenstermodus",    "Mode fenêtre");
        Add6("Refresh Rate", "Refresh Rate", "Частота оновл.","Частота обновл.","Frecuencia","Bildrate","Fréquence");
        Add6("Monitor",      "Monitor",      "Монітор",          "Монитор",         "Monitor",       "Monitor",          "Écran");
        Add6("FPS Cap",      "FPS Cap",      "Ліміт FPS",        "Лимит FPS",       "Límite FPS",    "FPS-Limit",        "Limite FPS");
        Add6("V-Sync",       "V-Sync",       "Верт. синхр.","Верт. синхр.", "V-Sync",  "V-Sync",            "V-Sync");
        Add6("Field of View","Field of View","Поле зору",        "Поле зрения",     "Campo de visión","Sichtfeld",       "Champ de vision");
        Add6("Brightness",   "Brightness",   "Яскравість",       "Яркость",         "Brillo",        "Helligkeit",       "Luminosité");
        Add6("Gamma",        "Gamma",        "Гамма",            "Гамма",           "Gamma",         "Gamma",            "Gamma");
        Add("Preset", "Preset", "Пресет");
        Add("Render Scale (%)", "Render Scale (%)", "Рендер-масштаб (%)");
        Add("Anti-Aliasing", "Anti-Aliasing", "Згладжування");
        Add("Texture Quality", "Texture Quality", "Якість текстур");
        Add("Shadow Quality", "Shadow Quality", "Якість тіней");
        Add("Shadow Distance", "Shadow Distance", "Дистанція тіней");
        Add("Post Processing", "Post Processing", "Постобробка");
        Add("Dynamic Shadows", "Dynamic Shadows", "Динамічні тіні");
        Add("Motion Blur", "Motion Blur", "Розмиття руху");
        Add("Depth of Field", "Depth of Field", "Глибина різкості");
        Add("Bloom", "Bloom", "Свічення");
        Add("Ambient Occlusion", "Ambient Occlusion", "Затемнення");
        Add("Volumetric Lighting", "Volumetric Lighting", "Об'ємне світло");
        Add("Mouse Sensitivity", "Mouse Sensitivity", "Чутливість миші");
        Add("Invert Y Axis", "Invert Y Axis", "Інверсія Y");
        Add("Controller Vibration", "Controller Vibration", "Вібрація геймпада");
        Add("Aim Assist", "Aim Assist", "Прицілювання");
        Add("Subtitle Size", "Subtitle Size", "Розмір субтитрів");
        Add("Subtitle Background", "Subtitle Background", "Фон субтитрів");
        Add("Colorblind Mode", "Colorblind Mode", "Режим дальтоніка");
        Add("High Contrast UI", "High Contrast UI", "Високий контраст");
        Add("Reduce Motion", "Reduce Motion", "Менше анімацій");
        Add("Photosensitivity Safe Mode", "Photosensitivity Safe Mode", "Безпечний режим (фотосенсит.)");
        Add("UI Scale", "UI Scale", "Масштаб UI");
        Add("Game Language", "Game Language", "Мова гри");
        Add("Voice Language", "Voice Language", "Мова озвучення");
        Add("Hold to Sprint", "Hold to Sprint", "Утримувати спринт");
        Add("Custom key bindings coming soon.", "Custom key bindings coming soon.", "Власні клавіші — скоро.");
        Add("PREVIEW", "PREVIEW", "ПРЕВ'Ю");
        Add("DESCRIPTION", "DESCRIPTION", "ОПИС");
        Add("Mouse over any option to read what it does.",
                                       "Mouse over any option to read what it does.",
                                       "Наведи на будь-яку опцію, щоб прочитати опис.");
        // HUD prompts + section headers in gameplay
        Add("ENGINEERING MASTERY", "ENGINEERING MASTERY", "ІНЖЕНЕРНА МАЙСТЕРНІСТЬ");
        Add("WOOD", "WOOD", "ДЕРЕВО");
        Add("STONE", "STONE", "КАМІНЬ");
        Add("FOOD", "FOOD", "ЇЖА");
        Add("DIAMONDS", "DIAMONDS", "ДІАМАНТИ");
        Add("BACKPACK", "BACKPACK", "РЮКЗАК");
        Add("HP", "HP", "HP");
        Add("STAMINA", "STAMINA", "ВИТРИВАЛІСТЬ");
        Add("LVL", "LVL", "РІВ");
        Add("PURIFY TOTEM", "PURIFY TOTEM", "ОЧИСТИТИ ТОТЕМ");
        Add("[E] Open Map", "[E] Open Map", "[E] Відкрити мапу");
        Add("SLAY THE OVERLORD!", "SLAY THE OVERLORD!", "ЗНИЩ ВОЛОДАРЯ!");
        Add("SURVIVE THE SWARM!", "SURVIVE THE SWARM!", "ВИЖИВИ У РОЙОВИЩІ!");

        SeedFullLocale();

        // === Opening cutscene narration + new tutorial strings ===
        SeedIntroCutscene();

        // === Lore codex entries ===
        SeedLore();

        // === Achievements (names only — descriptions in AchievementManager) ===
        Add("ACH_FIRST_BLOOD", "First Blood", "Перша Кров");
        Add("ACH_FIRST_REGION", "Conqueror", "Завойовник");
        Add("ACH_FIVE_REGIONS", "Reclaimer", "Відновитель");
        Add("ACH_ALL_REGIONS", "King of Aethelgard", "Король Етельгарду");
        Add("ACH_LEVEL_10", "Veteran", "Ветеран");
        Add("ACH_LEVEL_25", "Hero of the Realm", "Герой Королівства");
        Add("ACH_BOSS_SLAIN", "Bonebreaker", "Костолам");
        Add("ACH_SCROLLS_5", "Loremaster", "Хранитель Знань");
        Add("ACH_SCROLLS_ALL", "Chronicler of Aethelgard", "Літописець Етельгарду");
        Add("ACH_PERFECT_DODGE_10", "Wind-Touched", "Тінь Вітру");
        Add("ACH_DIAMOND_HOARDER", "Hoarder's Gaze", "Скарбничий");
        Add("ACH_NG_PLUS", "Eternal Return", "Вічне Повернення");

        // Baked scene/prefab UI labels that AutoLocalize self-keys but had no
        // matching entry (settings labels, barracks/shop/HUD text) — they showed
        // in raw English until now.
        SeedBakedUILabels();

        // Simplified Chinese lives in its own table (LocalizationManager.Chinese.cs).
        SeedChinese();
    }

    // Self-keyed entries whose KEY is the exact English text baked into a scene
    // or prefab, so AutoLocalize (which uses the on-screen text as the key) can
    // translate them. Only STATIC labels — anything the code rewrites at runtime
    // with a number/name is handled in code instead.
    private static void SeedBakedUILabels()
    {
        // ── Settings: volume mixer ──
        Add7("Master",        "Master",        "Загальна",       "Общая",          "Maestro",        "Gesamt",         "Général",        "Główny");
        Add7("Music",         "Music",         "Музика",         "Музыка",         "Música",         "Musik",          "Musique",        "Muzyka");
        Add7("Sound FX",      "Sound FX",      "Звукові ефекти", "Звук. эффекты",  "Efectos",        "Soundeffekte",   "Effets sonores", "Efekty");
        Add7("Ambient",       "Ambient",       "Атмосфера",      "Окружение",      "Ambiente",       "Umgebung",       "Ambiance",       "Otoczenie");
        Add7("MIX",           "MIX",           "МІКС",           "МИКС",           "MEZCLA",         "MIX",            "MIX",            "MIKS");
        // ── Settings: display ──
        Add7("DISPLAY",       "DISPLAY",       "ЕКРАН",          "ЭКРАН",          "PANTALLA",       "ANZEIGE",        "AFFICHAGE",      "EKRAN");
        Add7("Resolution",    "Resolution",    "Роздільність",   "Разрешение",     "Resolución",     "Auflösung",      "Résolution",     "Rozdzielczość");
        Add7("Monitor",       "Monitor",       "Монітор",        "Монитор",        "Monitor",        "Monitor",        "Écran",          "Monitor");
        Add7("Refresh Rate",  "Refresh Rate",  "Частота оновл.", "Частота обновл.","Frecuencia",     "Bildrate",       "Fréquence",      "Odświeżanie");
        Add7("FPS Cap",       "FPS Cap",       "Ліміт FPS",      "Лимит FPS",      "Límite FPS",     "FPS-Limit",      "Limite FPS",     "Limit FPS");
        Add7("Limit FPS",     "Limit FPS",     "Обмежити FPS",   "Ограничить FPS", "Limitar FPS",    "FPS begrenzen",  "Limiter FPS",    "Ogranicz FPS");
        Add7("Show FPS",      "Show FPS",      "Показувати FPS", "Показывать FPS", "Mostrar FPS",    "FPS anzeigen",   "Afficher FPS",   "Pokaż FPS");
        Add7("QUALITY PRESET","QUALITY PRESET","ЯКІСТЬ",         "КАЧЕСТВО",       "CALIDAD",        "QUALITÄT",       "QUALITÉ",        "JAKOŚĆ");
        Add7("TIERS",         "TIERS",         "РІВНІ",          "УРОВНИ",         "NIVELES",        "STUFEN",         "NIVEAUX",        "POZIOMY");
        // ── Settings: post-fx / camera ──
        Add7("POST-FX",       "POST-FX",       "ПОСТ-ЕФЕКТИ",    "ПОСТ-ЭФФЕКТЫ",   "POST-FX",        "POST-FX",        "POST-FX",        "POST-FX");
        Add7("Brightness",    "Brightness",    "Яскравість",     "Яркость",        "Brillo",         "Helligkeit",     "Luminosité",     "Jasność");
        Add7("Gamma",         "Gamma",         "Гамма",          "Гамма",          "Gamma",          "Gamma",          "Gamma",          "Gamma");
        Add7("CAMERA",        "CAMERA",        "КАМЕРА",         "КАМЕРА",         "CÁMARA",         "KAMERA",         "CAMÉRA",         "KAMERA");
        Add7("Field of View", "Field of View", "Поле зору",      "Поле зрения",    "Campo de visión","Sichtfeld",      "Champ de vision","Pole widzenia");
        Add7("Screen Shake",  "Screen Shake",  "Струс екрана",   "Тряска экрана",  "Vibración",      "Bildschütteln",  "Tremblement",    "Wstrząsy");
        Add7("Damage Popups", "Damage Popups", "Числа шкоди",    "Числа урона",    "Números de daño","Schadenszahlen", "Chiffres dégâts","Liczby obrażeń");
        Add7("Hit-Stop FX",   "Hit-Stop FX",   "Хіт-стоп",       "Хит-стоп",       "Hit-Stop",       "Trefferstopp",   "Hit-Stop",       "Hit-Stop");
        Add7("Low HP Vignette","Low HP Vignette","Віньєтка на низькому HP","Виньетка на низком HP","Viñeta HP baja","HP-Vignette",  "Vignette PV bas","Winieta HP");
        Add7("High Contrast", "High Contrast", "Висока контрастність", "Высокая контрастность", "Alto contraste", "Hoher Kontrast", "Contraste élevé","Wysoki kontrast");
        // ── Settings: sections / misc ──
        Add7("HUD",           "HUD",           "Інтерфейс",      "Интерфейс",      "HUD",            "HUD",            "ATH",            "HUD");
        Add7("SUBTITLES",     "SUBTITLES",     "СУБТИТРИ",       "СУБТИТРЫ",       "SUBTÍTULOS",     "UNTERTITEL",     "SOUS-TITRES",    "NAPISY");
        Add7("TEXT",          "TEXT",          "ТЕКСТ",          "ТЕКСТ",          "TEXTO",          "TEXT",           "TEXTE",          "TEKST");
        Add7("FEEDBACK",      "FEEDBACK",      "ЕФЕКТИ",         "ЭФФЕКТЫ",        "EFECTOS",        "EFFEKTE",        "EFFETS",         "EFEKTY");
        Add7("BEHAVIOUR",     "BEHAVIOUR",     "ПОВЕДІНКА",      "ПОВЕДЕНИЕ",      "COMPORTAMIENTO", "VERHALTEN",      "COMPORTEMENT",   "ZACHOWANIE");
        Add7("DIFFICULTY",    "DIFFICULTY",    "СКЛАДНІСТЬ",     "СЛОЖНОСТЬ",      "DIFICULTAD",     "SCHWIERIGKEIT",  "DIFFICULTÉ",     "TRUDNOŚĆ");
        Add7("Auto-Save",     "Auto-Save",     "Автозбереження", "Автосохранение", "Autoguardado",   "Auto-Speichern", "Sauvegarde auto","Autozapis");
        Add7("Mute When Unfocused","Mute When Unfocused","Без звуку у фоні","Без звука в фоне","Silenciar en 2.º plano","Stumm im Hintergrund","Muet en arrière-plan","Wycisz w tle");
        Add7("GAMEPAD",       "GAMEPAD",       "ГЕЙМПАД",        "ГЕЙМПАД",        "MANDO",          "GAMEPAD",        "MANETTE",        "PAD");
        Add7("MOUSE & KEYBOARD","MOUSE & KEYBOARD","МИША ТА КЛАВІАТУРА","МЫШЬ И КЛАВИАТУРА","RATÓN Y TECLADO","MAUS & TASTATUR","SOURIS & CLAVIER","MYSZ I KLAWIATURA");
        Add7("BINDINGS",      "BINDINGS",      "ПРИВ'ЯЗКИ",     "НАЗНАЧЕНИЯ",     "CONTROLES",      "TASTENBELEGUNG", "TOUCHES",        "PRZYPISANIA");
        Add7("SAVE",          "SAVE",          "ЗБЕРЕГТИ",       "СОХРАНИТЬ",      "GUARDAR",        "SPEICHERN",      "ENREGISTRER",    "ZAPISZ");
        // ── Barracks ──
        Add7("HIRE",          "HIRE",          "НАЙНЯТИ",        "НАНЯТЬ",         "CONTRATAR",      "ANHEUERN",       "RECRUTER",       "NAJMIJ");
        Add7("CANCEL",        "CANCEL",        "СКАСУВАТИ",      "ОТМЕНА",         "CANCELAR",       "ABBRECHEN",      "ANNULER",        "ANULUJ");
        Add7("DEPLOY ARMY",   "DEPLOY ARMY",   "РОЗГОРНУТИ АРМІЮ","РАЗВЕРНУТЬ АРМИЮ","DESPLEGAR EJÉRCITO","ARMEE ENTSENDEN","DÉPLOYER L'ARMÉE","ROZMIEŚĆ ARMIĘ");
        Add7("ARMY DEPLOYMENT","ARMY DEPLOYMENT","РОЗГОРТАННЯ АРМІЇ","РАЗВЁРТЫВАНИЕ АРМИИ","DESPLIEGUE","ARMEE-AUFSTELLUNG","DÉPLOIEMENT","ROZMIESZCZENIE");
        // ── Shop ──
        Add7("Choose Category","Choose Category","Обери категорію","Выбери категорию","Elige categoría","Kategorie wählen","Choisir catégorie","Wybierz kategorię");
        Add7("Back to camp",  "Back to camp",  "Назад до табору","Назад в лагерь", "Volver al campamento","Zurück zum Lager","Retour au camp","Powrót do obozu");
        Add7("Back to Camp",  "Back to Camp",  "Назад до табору","Назад в лагерь", "Volver al campamento","Zurück zum Lager","Retour au camp","Powrót do obozu");
        Add7("Back to categories","Back to categories","Назад до категорій","К категориям","A las categorías","Zu Kategorien","Aux catégories","Do kategorii");
        Add7("Power",         "Power",         "Сила",           "Сила",           "Poder",          "Stärke",         "Puissance",      "Moc");
        Add7("Speed",         "Speed",         "Швидкість",      "Скорость",       "Velocidad",      "Tempo",          "Vitesse",        "Prędkość");
        // ── HUD / world prompts ──
        Add7("Backpack",      "Backpack",      "Рюкзак",         "Рюкзак",         "Mochila",        "Rucksack",       "Sac à dos",      "Plecak");
        Add7("Give up",       "Give up",       "Здатися",        "Сдаться",        "Rendirse",       "Aufgeben",       "Abandonner",     "Poddaj się");
        Add7("[F] Close",     "[F] Close",     "[F] Закрити",    "[F] Закрыть",    "[F] Cerrar",     "[F] Schließen",  "[F] Fermer",     "[F] Zamknij");
        Add7("Hold [E] to Build","Hold [E] to Build","Утримуй [E] щоб будувати","Держи [E] для стройки","Mantén [E] para construir","[E] halten zum Bauen","Maintiens [E] pour bâtir","Przytrzymaj [E] by budować");
        Add7("Press SPACE to Continue","Press SPACE to Continue","Натисни ПРОБІЛ, щоб продовжити","Нажми ПРОБЕЛ, чтобы продолжить","Pulsa ESPACIO para continuar","LEERTASTE zum Fortfahren","ESPACE pour continuer","Naciśnij SPACJĘ, by kontynuować");
        Add7("Press E to Enter the Shop","Press E to Enter the Shop","E — увійти в магазин","E — войти в магазин","Pulsa E para la tienda","E zum Betreten des Ladens","E pour la boutique","E — wejdź do sklepu");
        Add7("There are no new contracts right now. Come back later.","There are no new contracts right now. Come back later.","Нових контрактів поки немає. Зазирни пізніше.","Новых контрактов пока нет. Загляни позже.","No hay contratos nuevos ahora. Vuelve más tarde.","Derzeit keine neuen Aufträge. Komm später wieder.","Aucun contrat pour l'instant. Reviens plus tard.","Brak nowych kontraktów. Wróć później.");
        // ── Settings: remaining toggles / headers ──
        Add7("V-Sync",        "V-Sync",        "Верт. синхр.",   "Верт. синхр.",   "V-Sync",         "V-Sync",         "V-Sync",         "V-Sync");
        Add7("Voice",         "Voice",         "Голос",          "Голос",          "Voz",            "Stimme",         "Voix",           "Głos");
        Add7("Window Mode",   "Window Mode",   "Режим вікна",    "Режим окна",     "Modo ventana",   "Fenstermodus",   "Mode fenêtre",   "Tryb okna");
        Add7("VISUAL AIDS",   "VISUAL AIDS",   "ВІЗУАЛЬНА ДОПОМОГА","ВИЗУАЛЬНАЯ ПОМОЩЬ","AYUDAS VISUALES","SEHHILFEN",     "AIDES VISUELLES","POMOC WIZUALNA");
        Add7("UI",            "UI",            "Інтерфейс",      "Интерфейс",      "IU",             "UI",             "IU",             "UI");
        Add7("TUTORIAL",      "TUTORIAL",      "НАВЧАННЯ",       "ОБУЧЕНИЕ",       "TUTORIAL",       "TUTORIAL",       "TUTORIEL",       "SAMOUCZEK");
        Add7("Tutorial Hints","Tutorial Hints","Підказки навчання","Подсказки обучения","Consejos","Tutorial-Tipps", "Conseils",       "Podpowiedzi");
        // ── Barracks: upgrade tabs / cost ──
        Add7("UPGRADE BARRACKS","UPGRADE BARRACKS","ПОКРАЩИТИ КАЗАРМИ","УЛУЧШИТЬ КАЗАРМЫ","MEJORAR CUARTEL","KASERNE VERBESSERN","AMÉLIORER CASERNE","ULEPSZ KOSZARY");
        Add7("UPGRADE UNITS", "UPGRADE UNITS", "ПОКРАЩИТИ ЮНІТІВ","УЛУЧШИТЬ ЮНИТОВ", "MEJORAR UNIDADES","EINHEITEN VERBESSERN","AMÉLIORER UNITÉS","ULEPSZ JEDNOSTKI");
        Add7("UPGRADE COST",  "UPGRADE COST",  "ВАРТІСТЬ",       "СТОИМОСТЬ",      "COSTE",          "KOSTEN",         "COÛT",           "KOSZT");
        Add7("Win Probability","Win Probability","Шанс перемоги","Шанс победы",    "Prob. de victoria","Siegchance",   "Chance de victoire","Szansa wygranej");
        // ── Death screen ──
        Add7("YOU DIED",      "YOU DIED",      "ТИ ЗАГИНУВ",     "ТЫ ПОГИБ",       "HAS MUERTO",     "DU BIST TOT",    "VOUS ÊTES MORT", "ZGINĄŁEŚ");
        Add7("Try again",     "Try again",     "Спробувати знову","Попробовать снова","Reintentar",   "Erneut versuchen","Réessayer",     "Spróbuj ponownie");
        // ── Misc HUD ──
        Add7("Crystals:",     "Crystals:",     "Кристали:",      "Кристаллы:",     "Cristales:",     "Kristalle:",     "Cristaux :",     "Kryształy:");
        Add7("Press Esc or Space to skip...","Press Esc or Space to skip...","Esc або Пробіл, щоб пропустити...","Esc или Пробел, чтобы пропустить...","Esc o Espacio para saltar...","Esc oder Leertaste zum Überspringen...","Échap ou Espace pour passer...","Esc lub Spacja, aby pominąć...");
        // ── Raid pre-gate (corruption anchors shield the totem) ──
        Add7("DESTROY THE ANCHORS FIRST","DESTROY THE ANCHORS FIRST","СПОЧАТКУ ЗНИЩ ЯКОРІ","СНАЧАЛА УНИЧТОЖЬ ЯКОРЯ","DESTRUYE PRIMERO LOS ANCLAJES","ZUERST DIE ANKER ZERSTÖREN","DÉTRUIS D'ABORD LES ANCRAGES","NAJPIERW ZNISZCZ KOTWICE");
        Add7("THE SHIELD IS DOWN — PURIFY THE TOTEM","THE SHIELD IS DOWN — PURIFY THE TOTEM","ЩИТ ЗНЯТО — ОЧИСТИ ТОТЕМ","ЩИТ СНЯТ — ОЧИСТИ ТОТЕМ","EL ESCUDO CAYÓ — PURIFICA EL TÓTEM","SCHILD UNTEN — TOTEM REINIGEN","LE BOUCLIER EST TOMBÉ — PURIFIE LE TOTEM","TARCZA ZDJĘTA — OCZYŚĆ TOTEM");
        // Tutorial cards (Tutor): a few words each, keys drawn as keys.
        // Shop: one-screen layout
        Add7("SHOP_SECTION_WEAPONS", "WEAPONS",       "ЗБРОЯ",        "ОРУЖИЕ",        "ARMAS",          "WAFFEN",        "ARMES",       "BROŃ");
        Add7("SHOP_SECTION_ARMOR",   "ARMOR",         "ОБЛАДУНОК",    "ДОСПЕХИ",       "ARMADURA",       "RÜSTUNG",       "ARMURE",      "PANCERZ");
        Add7("SHOP_ROW_LEVEL",       "Lv. {0}/{1}",   "Рів. {0}/{1}", "Ур. {0}/{1}",   "Nv. {0}/{1}",    "Stufe {0}/{1}", "Niv. {0}/{1}", "Poz. {0}/{1}");
        Add7("SHOP_BUY",             "BUY",           "КУПИТИ",       "КУПИТЬ",        "COMPRAR",        "KAUFEN",        "ACHETER",     "KUP");
        Add7("SHOP_TIER_0",          "Common",        "Звичайний",    "Обычный",       "Común",          "Gewöhnlich",    "Commun",      "Pospolity");
        Add7("SHOP_TIER_1",          "Uncommon",      "Незвичайний",  "Необычный",     "Poco común",     "Ungewöhnlich",  "Peu commun",  "Niepospolity");
        Add7("SHOP_TIER_2",          "Rare",          "Рідкісний",    "Редкий",        "Raro",           "Selten",        "Rare",        "Rzadki");
        Add7("SHOP_TIER_3",          "Epic",          "Епічний",      "Эпический",     "Épico",          "Episch",        "Épique",      "Epicki");
        Add7("SHOP_TIER_4",          "Legendary",     "Легендарний",  "Легендарный",   "Legendario",     "Legendär",      "Légendaire",  "Legendarny");
        Add7("LEVELUP_SUBTITLE",     "Level {0}  ·  choose one upgrade", "Рівень {0}  ·  обери одне посилення", "Уровень {0}  ·  выбери одно усиление", "Nivel {0}  ·  elige una mejora", "Stufe {0}  ·  wähle eine Verbesserung", "Niveau {0}  ·  choisis une amélioration", "Poziom {0}  ·  wybierz jedno ulepszenie");
        Add7("PAUSE_TITLE",          "PAUSED",        "ПАУЗА",        "ПАУЗА",         "PAUSA",          "PAUSE",         "PAUSE",       "PAUZA");
        Add7("CB_HAVE",              "have {0}",      "є {0}",        "есть {0}",      "tienes {0}",     "hast {0}",      "tu as {0}",   "masz {0}");
        Add7("BOARD_TITLE",          "NOTICE BOARD",  "ДОШКА ОГОЛОШЕНЬ", "ДОСКА ОБЪЯВЛЕНИЙ", "TABLÓN DE ANUNCIOS", "ANSCHLAGBRETT", "TABLEAU D'AFFICHAGE", "TABLICA OGŁOSZEŃ");
        Add7("BOARD_ACTIVE",         "Active contracts: {0} / {1}", "Активні контракти: {0} / {1}", "Активные контракты: {0} / {1}", "Contratos activos: {0} / {1}", "Aktive Aufträge: {0} / {1}", "Contrats actifs : {0} / {1}", "Aktywne kontrakty: {0} / {1}");
        Add7("MISSION_OBJECTIVE_LABEL", "Objective",  "Завдання",     "Задание",       "Objetivo",       "Ziel",          "Objectif",    "Zadanie");
        Add7("MISSION_REWARD_CAPTION",  "Reward",     "Нагорода",     "Награда",       "Recompensa",     "Belohnung",     "Récompense",  "Nagroda");
        Add7("TIME_MIN_SEC",         "{0}m {1}s",     "{0} хв {1} с", "{0} мин {1} с", "{0} min {1} s",  "{0} Min. {1} Sek.", "{0} min {1} s", "{0} min {1} s");
        Add7("TIME_SEC",             "{0}s",          "{0} с",        "{0} с",         "{0} s",          "{0} Sek.",      "{0} s",       "{0} s");
        Add7("MERC_SQUAD",           "Squad",         "Загін",        "Отряд",         "Escuadra",       "Trupp",         "Escouade",    "Oddział");
        Add7("TUT_CAPTION_STEP", "TRAINING", "НАВЧАННЯ", "ОБУЧЕНИЕ", "ENTRENAMIENTO", "TRAINING", "ENTRAÎNEMENT", "SZKOLENIE");
        Add7("TUT_CAPTION_TIP",  "TIP",      "ПІДКАЗКА", "ПОДСКАЗКА", "CONSEJO",      "TIPP",     "ASTUCE",       "WSKAZÓWKA");
        Add7("TUT_CAPTION_DONE", "DONE",     "ГОТОВО",   "ГОТОВО",    "HECHO",        "ERLEDIGT", "FAIT",         "GOTOWE");
        Add7("TUT_MOVE", "Move", "Рух", "Движение", "Moverse", "Bewegen", "Se déplacer", "Ruch");
        Add7("TUT_DASH", "Dash through attacks", "Ривок крізь удари", "Рывок сквозь удары", "Esquiva atravesando ataques", "Durch Angriffe sprinten", "Traverse les attaques d'une ruée", "Zryw przez ciosy");
        Add7("TUT_ATTACK", "Hold to chain swings", "Утримуй — серія ударів", "Удерживай — серия ударов", "Mantén para encadenar golpes", "Halten für eine Schlagkette", "Maintiens pour enchaîner les coups", "Przytrzymaj, by wyprowadzić serię");
        Add7("TUT_GRENADE", "Hold to aim, release to throw", "Утримуй — приціл, відпусти — кидок", "Удерживай — прицел, отпусти — бросок", "Mantén para apuntar, suelta para lanzar", "Halten zum Zielen, loslassen zum Werfen", "Maintiens pour viser, relâche pour lancer", "Przytrzymaj, by celować, puść, by rzucić");
        Add7("TUT_BLOCK", "Shield up — time it to parry", "Щит — вчасно, щоб парирувати", "Щит — вовремя, чтобы парировать", "Escudo: a tiempo para desviar", "Schild hoch – im richtigen Moment parieren", "Bouclier : au bon moment pour parer", "Tarcza — w porę, by sparować");
        Add7("TUT_PERFECT_DODGE", "Dash as the flash peaks", "Ривок на піку спалаху", "Рывок на пике вспышки", "Esquiva en el pico del destello", "Sprinte, wenn es am hellsten blitzt", "Ruée au pic de l'éclat", "Zryw w szczycie błysku");
        Add7("TUT_TELEGRAPH", "Red flash — dodge it", "Червоний спалах — ухиляйся", "Красная вспышка — уклоняйся", "Destello rojo: ¡esquiva!", "Rotes Aufblitzen – ausweichen", "Éclat rouge : esquive", "Czerwony błysk — zrób unik");
        Add7("TUT_TOTEM", "Purify the totem", "Очисти тотем", "Очисти тотем", "Purifica el tótem", "Reinige das Totem", "Purifie le totem", "Oczyść totem");
        Add7("TUT_GLORY_KILL", "Finish the staggered boss", "Добий приголомшеного боса", "Добей оглушённого босса", "Remata al jefe aturdido", "Erledige den taumelnden Boss", "Achève le boss étourdi", "Dobij ogłuszonego bossa");
        Add7("TUT_GATHER", "Hit a tree for wood", "Рубай дерево — буде деревина", "Руби дерево — будет древесина", "Golpea un árbol para conseguir madera", "Schlag auf einen Baum für Holz", "Frappe un arbre pour du bois", "Uderzaj w drzewo, by zdobyć drewno");
        Add7("TUT_FIGHT_BACK", "Fight back", "Відбивайся", "Отбивайся", "Defiéndete", "Wehr dich", "Riposte", "Odpieraj atak");
        Add7("TUT_FLEE", "Dash to the extraction point", "Ривком — до точки евакуації", "Рывком — к точке эвакуации", "Corre hasta el punto de extracción", "Sprinte zum Abholpunkt", "Fonce vers le point d'extraction", "Zrywem do punktu ewakuacji");
        Add7("TUT_CAMP", "Your camp. Inspect or build at a building", "Твій табір. Біля будівлі — оглянь чи збудуй", "Твой лагерь. У здания — осмотри или построй", "Tu campamento. Junto a un edificio: inspecciona o construye", "Dein Lager. Am Gebäude: ansehen oder bauen", "Ton camp. Près d'un bâtiment : inspecte ou construis", "Twój obóz. Przy budynku: obejrzyj lub zbuduj");
        Add7("TUT_BARRACKS", "Hire mercenaries at the Barracks", "Наймай найманців у казармі", "Нанимай наёмников в казарме", "Contrata mercenarios en el cuartel", "Heuere Söldner in der Kaserne an", "Recrute des mercenaires à la caserne", "Najmuj najemników w koszarach");
        Add7("TUT_MAP", "Drag to move, scroll to zoom", "Тягни — рух, коліщатко — масштаб", "Тяни — сдвиг, колёсико — масштаб", "Arrastra para mover, rueda para hacer zoom", "Ziehen zum Verschieben, Rad zum Zoomen", "Glisse pour déplacer, molette pour zoomer", "Przeciągnij, by przesunąć, kółko — przybliżenie");
        Add7("TUT_LEVELUP", "Pick one of three upgrades", "Обери одне з трьох покращень", "Выбери одно из трёх улучшений", "Elige una de tres mejoras", "Wähle eine von drei Verbesserungen", "Choisis une amélioration sur trois", "Wybierz jedno z trzech ulepszeń");
        Add7("TUT_SHOP", "Diamonds buy better gear", "За алмази — краще спорядження", "За алмазы — лучшее снаряжение", "Los diamantes compran mejor equipo", "Diamanten kaufen bessere Ausrüstung", "Les diamants achètent un meilleur équipement", "Za diamenty kupisz lepszy ekwipunek");
        Add7("TUT_PREBATTLE", "Pick troops and a tactic", "Обери загін і тактику", "Выбери отряд и тактику", "Elige tropas y una táctica", "Wähle Truppen und eine Taktik", "Choisis des troupes et une tactique", "Wybierz oddział i taktykę");
        Add7("TUT_XP", "Crystals fill your level bar", "Кристали наповнюють шкалу рівня", "Кристаллы заполняют шкалу уровня", "Los cristales llenan tu barra de nivel", "Kristalle füllen deine Stufenleiste", "Les cristaux remplissent ta jauge de niveau", "Kryształy napełniają pasek poziomu");
        Add7("TUT_DIAMONDS", "Diamonds are spent in the Shop", "Алмази витрачаються в крамниці", "Алмазы тратятся в магазине", "Los diamantes se gastan en la tienda", "Diamanten gibst du im Laden aus", "Les diamants se dépensent à la boutique", "Diamenty wydajesz w sklepie");
        Add7("TUT_STACK", "More enemies near you — more damage", "Більше ворогів поруч — більше шкоди", "Больше врагов рядом — больше урона", "Más enemigos cerca, más daño", "Mehr Feinde um dich – mehr Schaden", "Plus d'ennemis autour : plus de dégâts", "Więcej wrogów wokół — więcej obrażeń");
        Add7("TUT_PURIFY_WAVE", "Defeat the whole wave", "Переможи всю хвилю", "Победи всю волну", "Derrota a toda la oleada", "Besiege die ganze Welle", "Vaincs toute la vague", "Pokonaj całą falę");
        Add7("TUT_ANCHORS", "Break the anchors to drop the shield", "Зруйнуй якорі — щит упаде", "Разрушь якоря — щит падёт", "Rompe los anclajes y caerá el escudo", "Zerstöre die Anker, dann fällt der Schild", "Brise les ancres pour faire tomber le bouclier", "Zniszcz kotwice, a tarcza opadnie");
        Add7("TUT_ALTAR", "Optional mini-boss: diamonds and XP", "Необов'язковий міні-бос: алмази й досвід", "Необязательный мини-босс: алмазы и опыт", "Minijefe opcional: diamantes y XP", "Optionaler Mini-Boss: Diamanten und XP", "Mini-boss facultatif : diamants et XP", "Opcjonalny minibos: diamenty i XP");
        Add7("TUT_ENCOUNTER", "Group wiped — bonus loot", "Загін знищено — бонусна здобич", "Отряд уничтожен — бонусная добыча", "Grupo eliminado: botín extra", "Gruppe besiegt – Bonusbeute", "Groupe éliminé : butin bonus", "Oddział rozbity — dodatkowy łup");
        Add7("TUT_ALARM", "Spotted! Break line of sight", "Тебе помітили! Зникни з поля зору", "Тебя заметили! Скройся из виду", "¡Te han visto! Rompe la línea de visión", "Entdeckt! Brich den Sichtkontakt ab", "Repéré ! Romps la ligne de vue", "Wykryto cię! Zniknij im z oczu");
        Add7("TUT_FIRST_REGION", "Neighbouring regions are now open", "Сусідні регіони відкрито", "Соседние регионы открыты", "Las regiones vecinas ya están abiertas", "Nachbarregionen sind jetzt offen", "Les régions voisines sont ouvertes", "Sąsiednie regiony są już otwarte");
        Add7("TUT_VAULT", "The Vault raises resource capacity", "Сховище збільшує запас ресурсів", "Хранилище увеличивает запас ресурсов", "El almacén amplía la capacidad de recursos", "Das Lager erhöht die Ressourcengrenze", "La réserve augmente la capacité de ressources", "Magazyn zwiększa pojemność zasobów");
        Add7("TUT_HUNTER", "The Hunter's Cabin produces food", "Хатина мисливця дає їжу", "Хижина охотника даёт еду", "La cabaña del cazador produce comida", "Die Jägerhütte liefert Nahrung", "La cabane du chasseur produit de la nourriture", "Chata myśliwego daje żywność");
        Add7("TUT_LUMBER", "The Lumberjack's Hut produces wood", "Хатина лісоруба дає деревину", "Хижина лесоруба даёт древесину", "La cabaña del leñador produce madera", "Die Holzfällerhütte liefert Holz", "La cabane du bûcheron produit du bois", "Chata drwala daje drewno");
        Add7("TUT_FORGE", "The Forge raises your weapon damage", "Кузня підвищує шкоду зброї", "Кузница повышает урон оружия", "La forja aumenta el daño de tu arma", "Die Schmiede erhöht deinen Waffenschaden", "La forge augmente les dégâts de ton arme", "Kuźnia zwiększa obrażenia broni");
        Add7("TUT_MERC_WON", "Your army won — the region is yours", "Військо перемогло — регіон твій", "Войско победило — регион твой", "Tu ejército venció: la región es tuya", "Dein Heer hat gesiegt – die Region gehört dir", "Ton armée a vaincu : la région est à toi", "Armia wygrała — region jest twój");
        Add7("TUT_MERC_LOST", "Your army fell — hire new troops", "Військо полягло — найми нових", "Войско пало — найми новых", "Tu ejército cayó: contrata nuevas tropas", "Dein Heer ist gefallen – heuere neue Truppen an", "Ton armée est tombée : recrute de nouvelles troupes", "Armia poległa — najmij nowych żołnierzy");
        Add7("TUT_NIGHT_HUNT", "A pack hunts you: kill the leader or last till dawn", "Тебе вистежує зграя: убий ватажка або протримайся до світанку", "Тебя выслеживает стая: убей вожака или продержись до рассвета", "Una jauría te caza: mata al líder o aguanta hasta el alba", "Ein Rudel jagt dich: Töte den Anführer oder halte bis zum Morgen durch", "Une meute te traque : tue le chef ou tiens jusqu'à l'aube", "Wataha cię tropi: zabij przywódcę lub przetrwaj do świtu");
        Add7("TUT_TREASURE", "Find the marked spot and hold to dig", "Знайди позначене місце й утримуй, щоб копати", "Найди отмеченное место и удерживай, чтобы копать", "Encuentra el lugar marcado y mantén para cavar", "Finde die markierte Stelle und halte zum Graben", "Trouve l'endroit marqué et maintiens pour creuser", "Znajdź oznaczone miejsce i przytrzymaj, by kopać");
        Add7("TUT_MERCHANT", "Trade your haul for boons in this region", "Обміняй здобич на посилення в цьому регіоні", "Обменяй добычу на усиления в этом регионе", "Cambia tu botín por ventajas en esta región", "Tausche deine Beute gegen Vorteile in dieser Region", "Échange ton butin contre des bonus dans cette région", "Wymień łup na wzmocnienia w tym regionie");
        Add7("FIND AND PURIFY THE TOTEM","FIND AND PURIFY THE TOTEM","ЗНАЙДИ Й ОЧИСТИ ТОТЕМ","НАЙДИ И ОЧИСТИ ТОТЕМ","ENCUENTRA Y PURIFICA EL TÓTEM","FINDE UND REINIGE DAS TOTEM","TROUVE ET PURIFIE LE TOTEM","ZNAJDŹ I OCZYŚĆ TOTEM");
        Add7("DESTROY THE CORRUPTION ANCHORS","DESTROY THE CORRUPTION ANCHORS","ЗНИЩ ЯКОРІ СКВЕРНИ","УНИЧТОЖЬ ЯКОРЯ СКВЕРНЫ","DESTRUYE LOS ANCLAJES DE CORRUPCIÓN","ZERSTÖRE DIE VERDERBNIS-ANKER","DÉTRUIS LES ANCRAGES DE CORRUPTION","ZNISZCZ KOTWICE ZEPSUCIA");
        // ── Caged ally roadside event ──
        Add7("FREE THE CAPTIVE — DEFEAT THE GUARDS!","FREE THE CAPTIVE — DEFEAT THE GUARDS!","ЗВІЛЬНИ ПОЛОНЕНОГО — ПОДОЛАЙ ВАРТУ!","ОСВОБОДИ ПЛЕННИКА — ПОБЕДИ СТРАЖУ!","¡LIBERA AL CAUTIVO — DERROTA A LOS GUARDIAS!","BEFREIE DEN GEFANGENEN — BESIEGE DIE WACHEN!","LIBÈRE LE CAPTIF — VAINCS LES GARDES !","UWOLNIJ JEŃCA — POKONAJ STRAŻE!");
        Add7("AN ALLY JOINS THE FIGHT!","AN ALLY JOINS THE FIGHT!","СОЮЗНИК ВСТУПАЄ В БІЙ!","СОЮЗНИК ВСТУПАЕТ В БОЙ!","¡UN ALIADO SE UNE!","EIN VERBÜNDETER HILFT!","UN ALLIÉ SE JOINT AU COMBAT !","SOJUSZNIK DOŁĄCZA DO WALKI!");
    }

    private static void SeedLore()
    {
        // Lore entry: NAME + BODY. Each has a unique key.
        AddLore("LORE_AETHELGARD_FALL",
            "The Fall of Aethelgard",
            "Падіння Етельгарду",
            "When the Pale King first marched south, our chronicles ended mid-sentence. " +
            "What remains is bone and ash — and the watchfires we light to remember that the kingdom was, " +
            "once, a place where children could sleep without dreaming of teeth.",
            "Коли Блідий Король вперше рушив на південь, наші літописи обірвалися на півслові. " +
            "Залишилися лише кістки та попіл — і сторожові вогні, які ми запалюємо, щоб пам'ятати: " +
            "королівство колись було місцем, де діти могли спати, не бачачи у снах ікла.");

        AddLore("LORE_AETHER_SHARDS",
            "The Aether Shards",
            "Уламки ефіру",
            "They are not crystals. They are the cooled grief of stars, fallen during the long siege. " +
            "Carry too many and you will hear the song they sang at the moment of their making — " +
            "and it is the song of something that should not have been born.",
            "Це не кристали. Це застиглий смуток зірок, які впали під час довгої облоги. " +
            "Носи їх забагато — і почуєш пісню, яку вони співали в момент свого створення. " +
            "А це пісня того, що не мало б народитися.");

        AddLore("LORE_BONE_TIDE",
            "Of the Bone Tide",
            "Про Кістяний Приплив",
            "The dead do not rise. They are RAISED. Some lord still stands in some keep beyond the mist " +
            "and orders them up like a man calling cattle to a slaughterhouse. " +
            "Find the keep. Find the lord. End the order.",
            "Мертві не повстають. Їх ПІДНІМАЮТЬ. Якийсь володар досі стоїть у якійсь твердині за туманом " +
            "і піднімає їх, як людина жене худобу на бійню. " +
            "Знайди твердиню. Знайди володаря. Зупини наказ.");

        AddLore("LORE_TOTEMS",
            "On the Purifying Totems",
            "Про очисні тотеми",
            "The first Watcher carved them from the hearthstones of villages that had already fallen. " +
            "Each totem holds a single name. When you strike it true, the name is freed, " +
            "and one soul that was bound to the Pale King's army walks at last into the long sleep.",
            "Перший Сторож вирізав їх із вогнищ сіл, які вже впали. " +
            "Кожен тотем тримає одне ім'я. Коли б'єш точно — ім'я звільняється, " +
            "і одна душа, прив'язана до армії Блідого Короля, нарешті входить у довгий сон.");

        AddLore("LORE_THE_FORGE",
            "The Forge at the Camp",
            "Кузня в таборі",
            "The forge-mother does not speak. She lost her tongue at the Sundering of Old Vael and " +
            "would not take a new one when offered. She works the bellows in three-beat rhythm: " +
            "in. out. silence. The silence is for the names of her sons.",
            "Ковалиха не говорить. Вона втратила язик під час Розриву Старого Веля " +
            "і відмовилася від нового, коли їй пропонували. Вона роздуває міхи в три удари: " +
            "вдих. видих. тиша. Тиша — за іменами її синів.");

        AddLore("LORE_NIGHT_BUFF",
            "Why the Dead are Stronger at Night",
            "Чому мертві сильніші вночі",
            "Sunlight is a small justice that comes back every morning. The dead remember justice; " +
            "they are ashamed of it. They wait until the world is fair to no one, " +
            "and then they take what they always wanted: another chance to feed.",
            "Сонячне світло — мала справедливість, що повертається щоранку. Мертві пам'ятають справедливість; " +
            "вона їм соромна. Вони чекають, доки світ стане несправедливим до всіх, " +
            "а тоді беруть те, чого завжди прагнули: ще один шанс наїстися.");

        AddLore("LORE_THE_PALE_KING",
            "Fragment: The Pale King",
            "Уривок: Блідий Король",
            "...and they say he was once a knight of our own banner, struck down at the gates of " +
            "Aethelgard and woken by something that crawled out of the moat. " +
            "If true, then somewhere under that crown is a man who still flinches at his own name.",
            "...і кажуть, він колись був лицарем нашого прапора, повалений біля воріт " +
            "Етельгарду і пробуджений тим, що виповзло з рову. " +
            "Якщо це правда, то десь під тією короною є людина, яка все ще здригається на власне ім'я.");

        AddLore("LORE_STRANGER",
            "The Stranger at the Cart",
            "Незнайомець біля Воза",
            "He says his cart broke. He says the wood will fix it. He says many things. " +
            "But when the second wave came he did not run, and his eyes did not move from yours. " +
            "Whoever sent him here is keeping a ledger.",
            "Він каже, що його віз зламався. Каже, що дерево все полагодить. Він багато чого каже. " +
            "Але коли прийшла друга хвиля — він не побіг, і його очі не відірвалися від твоїх. " +
            "Хто б його сюди не послав — той веде облік.");

        AddLore("LORE_FORGE_MOTHER",
            "The Forge-Mother's Pact",
            "Пакт Ковалихи",
            "Three sons. Two she watched march out the gates of Old Vael. The third she sent " +
            "willing into the fire of her own forge, because the realm needed a sword that " +
            "would not break, and a mother's grief is the only quench-water that holds.",
            "Троє синів. Двох вона провела за ворота Старого Веля. Третього вона послала " +
            "власноруч у вогонь своєї кузні — бо королівству потрібен був меч, що не зламається, " +
            "а материнський смуток — єдиний гарт, що тримає.");

        AddLore("LORE_WATCHFIRE",
            "On the Watchfires",
            "Про сторожові вогні",
            "We light them not for warmth, nor to see by. We light them so that the dead know " +
            "where the line is. So that the dead remember: this far, no further. So that on " +
            "the longest night, the dead see the fire and remember they were once afraid of it.",
            "Ми запалюємо їх не для тепла, не для світла. Ми запалюємо їх, щоб мертві знали, " +
            "де проходить межа. Щоб мертві пам'ятали: до цієї межі — і не далі. Щоб найдовшої " +
            "ночі мертві бачили вогонь і пригадували, що колись його боялися.");

        AddLore("LORE_DEAD_RIVER",
            "Of the Dead River",
            "Про мертву ріку",
            "Below the high country there is a river that no fish swims and no horse will " +
            "drink from. Some say it is the boundary the Pale King set. Others say it is " +
            "where the kingdom's prayers go when they are not answered, and they sink, and " +
            "they wait for someone to listen.",
            "За високим краєм є ріка, в якій не плаває риба і з якої не питиме жоден кінь. " +
            "Кажуть, це межа, яку поставив Блідий Король. Інші кажуть — туди йдуть молитви " +
            "королівства, коли на них не відповідають, тонуть і чекають, поки хтось почує.");

        AddLore("LORE_BLOOD_OATH",
            "The Blood Oath at the Gates",
            "Кривава присяга біля воріт",
            "Twelve hundred swore it. Eleven hundred and ninety-eight broke it within the year. " +
            "Two kept it. We do not know which two — only that the snow that fell on the gates " +
            "that winter did not melt in any spring since.",
            "Тисяча двісті присягнули. Тисяча сто дев'яносто вісім зламали присягу впродовж року. " +
            "Двоє стримали. Ми не знаємо, які двоє — лише те, що сніг, який тоді ліг на ворота, " +
            "не танув жодної з весен відтоді.");

        // === Mission flavor lines (shown as random tip text in loading screens) ===
        Add("TIP_LORE_1",
            "The aether shards sing when carried in odd numbers. Always carry even.",
            "Уламки ефіру співають, коли їх непарне число. Носи завжди парну кількість.");
        Add("TIP_LORE_2",
            "A grenade thrown into a Bone Tide will kill thirty things. A grenade thrown at the Pale King will kill one man, and that may be enough.",
            "Граната, кинута в Кістяний Приплив, вб'є тридцять. Граната, кинута в Блідого Короля, вб'є одного — і цього може вистачити.");
        Add("TIP_LORE_3",
            "The skeletons grow stronger at night because the dead remember being afraid of the dawn.",
            "Скелети сильнішають вночі, бо мертві пам'ятають, як боялися світанку.");
        Add("TIP_LORE_4",
            "A perfect dodge is not a step away from the strike. It is a step into the rhythm of the striker.",
            "Ідеальне ухилення — це не крок убік від удару. Це крок у ритм того, хто б'є.");
        Add("TIP_LORE_5",
            "The forge-mother does not take silver. She takes the names of those you have lost.",
            "Ковалиха не бере срібла. Вона бере імена тих, кого ти втратив.");
        Add("TIP_LORE_6",
            "The totems are not weapons. They are receipts. Each one is a debt the Pale King owes us, paid in his servants' freedom.",
            "Тотеми — не зброя. Тотеми — розписки. Кожна — борг, який Блідий Король сплачує нам свободою своїх слуг.");
        Add("TIP_LORE_7",
            "If you hear a child laugh in the forest, do not look toward the sound. Look for the cart.",
            "Якщо почуєш у лісі дитячий сміх — не повертай голови на звук. Шукай очима віз.");
        Add("TIP_LORE_8",
            "Hold the line until dawn. There is always another dawn.",
            "Тримай межу до світанку. Світанок завжди приходить ще раз.");

        // === Region-specific lore plaques (shown on entering a region for the first time) ===
        Add("REGION_INTRO_FOREST",
            "Forest of Vael — once a hunting ground for kings, now feeding the dead.",
            "Велівський Ліс — колись мисливські угіддя королів, тепер — годівля мерців.");
        Add("REGION_INTRO_HIGHLANDS",
            "The Highlands of Aethelgard — where the Blood Oath was sworn, and broken.",
            "Високогір'я Етельгарду — де присяга була дана й зламана.");
        Add("REGION_INTRO_BONEFIELDS",
            "The Bonefields — where the Pale King's first wave fell. They never stopped getting back up.",
            "Кістяні Поля — де впала перша хвиля Блідого Короля. Вони так і не перестали підніматися.");
        Add("REGION_INTRO_FROSTGATE",
            "Frostgate — the last waystation before the dead lands. Light a fire here. You will need it.",
            "Льодова Брама — остання застава перед мертвими землями. Запали тут вогонь. Він тобі знадобиться.");
        Add("REGION_INTRO_DEEP",
            "The Deep Approach — the road to the Pale King's keep. The dead walk both directions.",
            "Глибинний Підступ — дорога до твердині Блідого Короля. Мертві ходять в обидва боки.");

        // === Stranger NPC dialogue (more lines to flesh out the camp) ===
        Add("DLG_STRANGER_1",
            "Stranger: You smell like the gates of Aethelgard. I knew them once.",
            "Незнайомець: Від тебе тхне воротами Етельгарду. Я знав їх колись.");
        Add("DLG_STRANGER_2",
            "Stranger: The aether shards aren't crystals, friend. They were stars. They fell when we ran out of prayers.",
            "Незнайомець: Уламки — не кристали, друже. Це були зірки. Вони впали, коли в нас закінчилися молитви.");
        Add("DLG_STRANGER_3",
            "Stranger: I'm just a cart-mender. Don't look at me like that. The cart really is broken.",
            "Незнайомець: Я просто латаю воза. Не дивися на мене так. Віз справді зламаний.");
        Add("DLG_STRANGER_4",
            "Stranger: There was a banner once. Black on gold. Burnt now. If you find a piece, bring it.",
            "Незнайомець: Колись був прапор. Чорне на золотому. Тепер згорів. Якщо знайдеш клапоть — принеси.");
        Add("DLG_STRANGER_5",
            "Stranger: Every man you kill out there used to be one of us. You're not wrong to do it. Just be the one who remembers.",
            "Незнайомець: Кожен, кого ти там вбиваєш, колись був нашим. Ти не помиляєшся. Просто будь тим, хто пам'ятає.");

        // === Forge-mother dialogue (silent — pantomime in text) ===
        Add("DLG_FORGE_MOTHER_1",
            "[The forge-mother nods at the anvil. The hammer is waiting for you.]",
            "[Ковалиха киває на ковадло. Молот чекає тебе.]");
        Add("DLG_FORGE_MOTHER_2",
            "[She presses three fingers to her mouth, then to your shoulder. Her sons. Now you.]",
            "[Вона притискає три пальці до вуст, потім до твого плеча. Її сини. Тепер — ти.]");

        // === Region cleared lines (rotating flavour for the post-region screen) ===
        Add("REGION_CLEARED_1",
            "The watchfires of the realm burn a little brighter tonight.",
            "Сторожові вогні королівства цієї ночі горять трохи яскравіше.");
        Add("REGION_CLEARED_2",
            "One more name freed from the Pale King's ledger.",
            "Ще одне ім'я звільнене з реєстру Блідого Короля.");
        Add("REGION_CLEARED_3",
            "Aethelgard remembers what was taken. Aethelgard remembers what was returned.",
            "Етельгард пам'ятає, що було забрано. Етельгард пам'ятає, що було повернуто.");
    }

    // Opening story cutscene narration (self-keyed by the English scene text) +
    // the new movement hint + the location-title reveal. All 7 locales so a
    // language flip re-renders them.
    private static void SeedIntroCutscene()
    {
        // -- Menu intro cinematic (Timeline signals -> IntroCinematicManager) --
        // These four lines had no entries at all, which is why the opening
        // narration stayed English in every locale. Registered WITHOUT the
        // surrounding quotation marks; IntroCinematicManager strips them for the
        // lookup and puts them back around the translation.
        Add7("When the Pale King first marched south... our chronicles ended mid-sentence. Aethelgard was a place where children could sleep without dreaming of teeth. But darkness... darkness always finds a crack.",
            "When the Pale King first marched south... our chronicles ended mid-sentence. Aethelgard was a place where children could sleep without dreaming of teeth. But darkness... darkness always finds a crack.",
            "Коли Блідий Король уперше рушив на південь... наші літописи обірвалися на півслові. Етельгард був місцем, де діти могли спати, не бачачи у снах ікол. Але темрява... темрява завжди знаходить щілину.",
            "Когда Бледный Король впервые двинулся на юг... наши летописи оборвались на полуслове. Этельгард был местом, где дети могли спать, не видя во снах клыков. Но тьма... тьма всегда находит щель.",
            "Cuando el Rey Pálido marchó al sur por primera vez... nuestras crónicas se cortaron a media frase. Aethelgard era un lugar donde los niños podían dormir sin soñar con colmillos. Pero la oscuridad... la oscuridad siempre encuentra una grieta.",
            "Als der Bleiche König zum ersten Mal nach Süden zog... endeten unsere Chroniken mitten im Satz. Aethelgard war ein Ort, an dem Kinder schlafen konnten, ohne von Zähnen zu träumen. Doch die Dunkelheit... die Dunkelheit findet immer einen Riss.",
            "Quand le Roi Blême marcha vers le sud pour la première fois... nos chroniques s'interrompirent au milieu d'une phrase. Aethelgard était un lieu où les enfants pouvaient dormir sans rêver de crocs. Mais les ténèbres... les ténèbres trouvent toujours une fissure.",
            "Gdy Blady Król po raz pierwszy ruszył na południe... nasze kroniki urwały się w pół słowa. Aethelgard był miejscem, gdzie dzieci mogły spać, nie śniąc o kłach. Lecz mrok... mrok zawsze znajdzie szczelinę.");

        Add7("They say he was once a knight of our own banner. Struck down at the gates, he was woken by something... that crawled out of the moat. Now, he wears a crown of ash. And the Bone Tide... follows in his wake.",
            "They say he was once a knight of our own banner. Struck down at the gates, he was woken by something... that crawled out of the moat. Now, he wears a crown of ash. And the Bone Tide... follows in his wake.",
            "Кажуть, колись він був лицарем нашого ж стяга. Полеглий біля воріт, він був розбуджений чимось... що виповзло з рову. Тепер на ньому корона з попелу. А Кістяний Приплив... суне за ним слідом.",
            "Говорят, когда-то он был рыцарем нашего же знамени. Павший у ворот, он был разбужен чем-то... что выползло изо рва. Теперь на нём корона из пепла. А Костяной Прилив... идёт за ним следом.",
            "Dicen que una vez fue caballero de nuestro propio estandarte. Caído ante las puertas, lo despertó algo... que reptó fuera del foso. Ahora lleva una corona de ceniza. Y la Marea de Huesos... sigue su estela.",
            "Man sagt, er war einst ein Ritter unseres eigenen Banners. Vor den Toren gefallen, weckte ihn etwas... das aus dem Graben kroch. Nun trägt er eine Krone aus Asche. Und die Knochenflut... folgt seiner Spur.",
            "On dit qu'il fut jadis un chevalier de notre propre bannière. Abattu aux portes, il fut réveillé par quelque chose... qui rampa hors des douves. Il porte à présent une couronne de cendre. Et la Marée d'Os... suit dans son sillage.",
            "Mówią, że był kiedyś rycerzem naszego własnego sztandaru. Powalony u bram, obudziło go coś... co wypełzło z fosy. Teraz nosi koronę z popiołu. A Kościany Przypływ... podąża jego śladem.");

        Add7("The dead do not rise on their own. They are raised. Sunlight is a small justice they suffer only until nightfall. When the world becomes fair to no one... they take what they always wanted. Another chance to feed.",
            "The dead do not rise on their own. They are raised. Sunlight is a small justice they suffer only until nightfall. When the world becomes fair to no one... they take what they always wanted. Another chance to feed.",
            "Мертві не повстають самі. Їх піднімають. Сонячне світло — мала справедливість, яку вони терплять лише до смеркання. Коли світ перестає бути справедливим до всіх... вони беруть те, чого завжди хотіли. Ще одну нагоду наїстися.",
            "Мёртвые не встают сами. Их поднимают. Солнечный свет — малая справедливость, которую они терпят лишь до темноты. Когда мир перестаёт быть справедливым ко всем... они берут то, чего всегда хотели. Ещё одну возможность насытиться.",
            "Los muertos no se alzan solos. Son alzados. La luz del sol es una pequeña justicia que soportan sólo hasta el anochecer. Cuando el mundo deja de ser justo con nadie... toman lo que siempre quisieron. Otra oportunidad de alimentarse.",
            "Die Toten erheben sich nicht von selbst. Sie werden erhoben. Sonnenlicht ist eine kleine Gerechtigkeit, die sie nur bis zum Einbruch der Nacht ertragen. Wenn die Welt zu niemandem mehr gerecht ist... nehmen sie, was sie immer wollten. Eine weitere Gelegenheit zu fressen.",
            "Les morts ne se lèvent pas d'eux-mêmes. On les relève. La lumière du jour est une petite justice qu'ils ne subissent que jusqu'à la nuit. Quand le monde n'est plus juste envers personne... ils prennent ce qu'ils ont toujours voulu. Une nouvelle occasion de se repaître.",
            "Umarli nie powstają sami. Są podnoszeni. Światło słońca to drobna sprawiedliwość, którą znoszą tylko do zmierzchu. Gdy świat przestaje być sprawiedliwy dla kogokolwiek... biorą to, czego zawsze pragnęli. Kolejną okazję, by się nasycić.");

        Add7("...We lit the Watchfires. Not for warmth. But so the dead see the flames... and remember they were once afraid of it. Take up your weapon. Find the totems. Free their names. Let this tide break... against your wrath.",
            "...We lit the Watchfires. Not for warmth. But so the dead see the flames... and remember they were once afraid of it. Take up your weapon. Find the totems. Free their names. Let this tide break... against your wrath.",
            "...Ми запалили Сторожові вогні. Не заради тепла. А щоб мертві побачили полум'я... і згадали, що колись його боялися. Візьми зброю. Знайди тотеми. Звільни їхні імена. Хай цей приплив розіб'ється... об твій гнів.",
            "...Мы зажгли Сторожевые огни. Не ради тепла. А чтобы мёртвые увидели пламя... и вспомнили, что когда-то его боялись. Возьми оружие. Найди тотемы. Освободи их имена. Пусть этот прилив разобьётся... о твой гнев.",
            "...Encendimos las Hogueras de Guardia. No por calor. Sino para que los muertos vean las llamas... y recuerden que una vez las temieron. Toma tu arma. Halla los tótems. Libera sus nombres. Que esta marea se rompa... contra tu ira.",
            "...Wir entzündeten die Wachfeuer. Nicht der Wärme wegen. Sondern damit die Toten die Flammen sehen... und sich erinnern, dass sie sie einst fürchteten. Nimm deine Waffe. Finde die Totems. Befreie ihre Namen. Lass diese Flut zerbrechen... an deinem Zorn.",
            "...Nous avons allumé les Feux de Garde. Non pour la chaleur. Mais pour que les morts voient les flammes... et se souviennent qu'ils les craignaient jadis. Prends ton arme. Trouve les totems. Libère leurs noms. Que cette marée se brise... contre ta colère.",
            "...Rozpaliliśmy Ognie Strażnicze. Nie dla ciepła. Lecz by umarli ujrzeli płomienie... i przypomnieli sobie, że kiedyś się ich bali. Weź broń. Znajdź totemy. Uwolnij ich imiona. Niech ten przypływ rozbije się... o twój gniew.");

        // -- Slide narration (keys MUST match the scene subtitle text exactly) --
        Add7("Once upon a time, these forests breathed life. People cut wood, lit fires, and darkness stayed away.",
            "Once upon a time, these forests breathed life. People cut wood, lit fires, and darkness stayed away.",
            "Колись ці ліси дихали життям. Люди рубали дерево, палили вогні — і темрява трималася осторонь.",
            "Когда-то эти леса дышали жизнью. Люди рубили дерево, жгли костры — и тьма держалась в стороне.",
            "Érase una vez, estos bosques respiraban vida. La gente cortaba leña, encendía fuegos, y la oscuridad se mantenía lejos.",
            "Einst atmeten diese Wälder Leben. Menschen schlugen Holz, entfachten Feuer, und die Dunkelheit blieb fern.",
            "Autrefois, ces forêts respiraient la vie. Les gens coupaient du bois, allumaient des feux, et les ténèbres restaient à distance.",
            "Dawno temu te lasy tętniły życiem. Ludzie rąbali drewno, rozpalali ogniska, a mrok trzymał się z dala.");

        Add7("No one remembers where the Wasteland came from. It swallowed up the light, tree after tree, hearth after hearth.",
            "No one remembers where the Wasteland came from. It swallowed up the light, tree after tree, hearth after hearth.",
            "Ніхто не памʼятає, звідки прийшла Пустка. Вона поглинала світло — дерево за деревом, вогнище за вогнищем.",
            "Никто не помнит, откуда пришла Пустошь. Она поглощала свет — дерево за деревом, очаг за очагом.",
            "Nadie recuerda de dónde vino el Yermo. Engulló la luz, árbol tras árbol, hogar tras hogar.",
            "Niemand weiß mehr, woher das Ödland kam. Es verschlang das Licht, Baum für Baum, Herd für Herd.",
            "Nul ne se souvient d'où vint la Désolation. Elle engloutit la lumière, arbre après arbre, foyer après foyer.",
            "Nikt nie pamięta, skąd przyszła Pustka. Pochłaniała światło, drzewo po drzewie, palenisko po palenisku.");

        Add7("What lurked in the darkness no longer sleeps. Now the forest is full of those who were once human.",
            "What lurked in the darkness no longer sleeps. Now the forest is full of those who were once human.",
            "Те, що ховалося в темряві, більше не спить. Тепер ліс повний тих, хто колись був людиною.",
            "То, что таилось во тьме, больше не спит. Теперь лес полон тех, кто когда-то был человеком.",
            "Lo que acechaba en la oscuridad ya no duerme. Ahora el bosque está lleno de los que una vez fueron humanos.",
            "Was in der Dunkelheit lauerte, schläft nicht mehr. Nun ist der Wald voll von jenen, die einst Menschen waren.",
            "Ce qui rôdait dans les ténèbres ne dort plus. La forêt est désormais pleine de ceux qui furent humains.",
            "To, co czaiło się w mroku, już nie śpi. Las jest teraz pełen tych, którzy kiedyś byli ludźmi.");

        Add7("But one fire still burns. The last camp—and the old one who guarded it when all the others went out.",
            "But one fire still burns. The last camp—and the old one who guarded it when all the others went out.",
            "Та один вогонь ще горить. Останній табір — і старий, що беріг його, коли згасли всі інші.",
            "Но один огонь ещё горит. Последний лагерь — и старик, что хранил его, когда погасли все остальные.",
            "Pero un fuego aún arde. El último campamento, y el anciano que lo guardó cuando todos los demás se apagaron.",
            "Doch ein Feuer brennt noch. Das letzte Lager — und der Alte, der es hütete, als alle anderen erloschen.",
            "Mais un feu brûle encore. Le dernier camp, et le vieil homme qui le garda quand tous les autres s'éteignirent.",
            "Lecz jeden ogień wciąż płonie. Ostatni obóz — i starzec, który go strzegł, gdy wszystkie inne zgasły.");

        Add7("And then you emerged from the darkness. Another one who had nowhere else to go.",
            "And then you emerged from the darkness. Another one who had nowhere else to go.",
            "А тоді з темряви вийшов ти. Ще один, кому більше не було куди йти.",
            "А затем из тьмы вышел ты. Ещё один, кому больше некуда было идти.",
            "Y entonces surgiste de la oscuridad. Otro más que no tenía adónde ir.",
            "Und dann tratst du aus der Dunkelheit. Noch einer, der nirgendwo sonst hingehen konnte.",
            "Et puis tu as émergé des ténèbres. Un de plus qui n'avait nulle part où aller.",
            "A wtedy z mroku wyłoniłeś się ty. Kolejny, który nie miał dokąd pójść.");

        Add7("Here, survival is not by the sword, but by hard work. Every felled tree, every stone is a wall between us and the Wasteland.",
            "Here, survival is not by the sword, but by hard work. Every felled tree, every stone is a wall between us and the Wasteland.",
            "Тут виживають не мечем, а тяжкою працею. Кожне зрубане дерево, кожен камінь — це стіна між нами й Пусткою.",
            "Здесь выживают не мечом, а тяжёлым трудом. Каждое срубленное дерево, каждый камень — это стена между нами и Пустошью.",
            "Aquí no se sobrevive con la espada, sino con el trabajo duro. Cada árbol talado, cada piedra es un muro entre nosotros y el Yermo.",
            "Hier überlebt man nicht durch das Schwert, sondern durch harte Arbeit. Jeder gefällte Baum, jeder Stein ist eine Mauer zwischen uns und dem Ödland.",
            "Ici, on ne survit pas par l'épée, mais par le labeur. Chaque arbre abattu, chaque pierre est un mur entre nous et la Désolation.",
            "Tu przetrwanie zależy nie od miecza, lecz od ciężkiej pracy. Każde ścięte drzewo, każdy kamień to mur między nami a Pustką.");

        Add7("So take up your sword. The forest does not forgive the weak—but while the fire burns, we have a chance to reclaim what the darkness has taken.",
            "So take up your sword. The forest does not forgive the weak—but while the fire burns, we have a chance to reclaim what the darkness has taken.",
            "Тож бери меч. Ліс не прощає слабких — та поки горить вогонь, ми маємо шанс повернути те, що забрала темрява.",
            "Так возьми меч. Лес не прощает слабых — но пока горит огонь, у нас есть шанс вернуть то, что забрала тьма.",
            "Así que empuña tu espada. El bosque no perdona a los débiles, pero mientras el fuego arda, tenemos una oportunidad de recuperar lo que la oscuridad se llevó.",
            "Also nimm dein Schwert. Der Wald verzeiht den Schwachen nicht — doch solange das Feuer brennt, haben wir eine Chance, zurückzuholen, was die Dunkelheit nahm.",
            "Alors prends ton épée. La forêt ne pardonne pas aux faibles — mais tant que le feu brûle, nous avons une chance de reprendre ce que les ténèbres ont pris.",
            "Więc chwyć za miecz. Las nie wybacza słabym — lecz póki płonie ogień, mamy szansę odzyskać to, co zabrał mrok.");

        // -- Location title reveal --
        Add7("THE BLIGHTED WOODS",
            "THE BLIGHTED WOODS", "ПРОКЛЯТИЙ ЛІС", "ПРОКЛЯТЫЙ ЛЕС", "EL BOSQUE MARCHITO",
            "DER VERDORBENE WALD", "LES BOIS FLÉTRIS", "SPUSTOSZONY LAS");

        // -- New movement hint --
        Add7("Use WASD to move and the mouse to look around.",
            "Use WASD to move and the mouse to look around.",
            "Використовуй WASD, щоб рухатися, і мишу, щоб роззиратися.",
            "Используй WASD для движения и мышь, чтобы осматриваться.",
            "Usa WASD para moverte y el ratón para mirar alrededor.",
            "Nutze WASD zum Bewegen und die Maus zum Umsehen.",
            "Utilise WASD pour te déplacer et la souris pour regarder autour.",
            "Użyj WASD do poruszania się i myszy, aby się rozglądać.");

        // -- Region raid capture HUD --
        Add7("DESTROY THE CORRUPTION ANCHORS",
            "DESTROY THE CORRUPTION ANCHORS", "ЗНИЩ ЯКОРІ СКВЕРНИ", "УНИЧТОЖЬ ЯКОРЯ СКВЕРНЫ",
            "DESTRUYE LOS ANCLAJES DE CORRUPCIÓN", "ZERSTÖRE DIE VERDERBNIS-ANKER",
            "DÉTRUIS LES ANCRAGES DE CORRUPTION", "ZNISZCZ KOTWICE ZEPSUCIA");
        Add7("HOLD THE TOTEM — PURIFYING",
            "HOLD THE TOTEM — PURIFYING", "УТРИМУЙ ТОТЕМ — ОЧИЩЕННЯ", "УДЕРЖИВАЙ ТОТЕМ — ОЧИЩЕНИЕ",
            "DEFIENDE EL TÓTEM — PURIFICANDO", "HALTE DAS TOTEM — REINIGUNG",
            "TIENS LE TOTEM — PURIFICATION", "UTRZYMAJ TOTEM — OCZYSZCZANIE");
        Add7("AN ALLY JOINS THE FIGHT!",
            "AN ALLY JOINS THE FIGHT!", "СОЮЗНИК ВСТУПАЄ В БІЙ!", "СОЮЗНИК ВСТУПАЕТ В БОЙ!",
            "¡UN ALIADO SE UNE!", "EIN VERBÜNDETER HILFT!",
            "UN ALLIÉ SE JOINT AU COMBAT !", "SOJUSZNIK DOŁĄCZA DO WALKI!");

        // -- Barracks proximity hint --
        Add7("This is the Barracks — press <b>F</b> to hire mercenaries. They conquer regions on the map for you while you raid others.",
            "This is the Barracks — press <b>F</b> to hire mercenaries. They conquer regions on the map for you while you raid others.",
            "Це Казарма — натисни <b>F</b>, щоб наймати найманців. Вони захоплюють регіони на мапі за тебе, поки ти штурмуєш інші.",
            "Это Казарма — нажми <b>F</b>, чтобы нанимать наёмников. Они захватывают регионы на карте за тебя, пока ты штурмуешь другие.",
            "Este es el Cuartel — pulsa <b>F</b> para contratar mercenarios. Conquistan regiones del mapa por ti mientras asaltas otras.",
            "Das ist die Kaserne — drücke <b>F</b>, um Söldner anzuheuern. Sie erobern für dich Regionen auf der Karte, während du andere stürmst.",
            "Voici la Caserne — appuie sur <b>F</b> pour engager des mercenaires. Ils conquièrent des régions sur la carte pour toi pendant que tu en assailles d'autres.",
            "To są Koszary — naciśnij <b>F</b>, aby najmować najemników. Zdobywają regiony na mapie za ciebie, gdy ty szturmujesz inne.");
    }

    // Editor-only guard against the table drifting apart again.
    //
    // Keys are deliberately written more than once -- Add() supplies EN/UK and a
    // later Add5() fills the other five -- so a repeat is normal. What is NOT
    // normal is the same key and language being written twice with DIFFERENT
    // text: the last write silently wins, and which one that is depends on the
    // order Seed() happens to call its sub-seeders, which is nothing like the
    // order the file reads in. That is how the game ended up showing "Жорсткі"
    // for combat difficulty and calling the same kingdom two different names.
    //
    // This shouts in the console the moment a conflicting write appears, naming
    // the key and both strings, so it gets fixed while it is still one line.
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private static void WarnIfConflicting(Dictionary<string, string> dict, string lang, string key, string value)
    {
        if (dict.TryGetValue(key, out string existing) && existing != value)
        {
            Debug.LogWarning($"[Localization] '{key}' [{lang}] is defined twice with different text. " +
                             $"The later write wins, and seeder order is not file order:\n" +
                             $"    was: {existing}\n    now: {value}");
        }
    }

    private static void Set(Dictionary<string, string> dict, string lang, string key, string value)
    {
        WarnIfConflicting(dict, lang, key, value);
        dict[key] = value;
    }

    private static void Add(string key, string en, string uk)
    {
        Set(s_en, "en", key, en);
        Set(s_uk, "uk", key, uk);
    }

    // Shorthand for entries where the English string IS the lookup key.
    // Handy for wrapping call-site literals with Tr() without inventing
    // a separate MERC_* / PROMPT_* identifier.
    private static void AddSelf(string en, string uk)
    {
        Set(s_en, "en", en, en);
        Set(s_uk, "uk", en, uk);
    }

    // Bulk pass that touches every visible string we ship in the AAA
    // settings panel — row labels, description copy, dropdown options,
    // section headers, and the right-rail PREVIEW / DESCRIPTION text.
    // Splits out of Seed so the table is easier to maintain. Every
    // entry here uses Add7 (all 7 locales) so language flips actually
    // re-render the panel.
    private static void SeedFullLocale()
    {
        // -- Common dropdown values --
        Add7("Low",     "Low",     "Низька",  "Низкое",  "Bajo",    "Niedrig", "Bas",     "Niskie");
        Add7("Medium",  "Medium",  "Середня", "Среднее", "Medio",   "Mittel",  "Moyen",   "Średnie");
        Add7("High",    "High",    "Висока",  "Высокое", "Alto",    "Hoch",    "Élevé",   "Wysokie");
        Add7("Ultra",   "Ultra",   "Ультра",  "Ультра",  "Ultra",   "Ultra",   "Ultra",   "Ultra");
        Add7("Custom",  "Custom",  "Власна",  "Кастом",  "Personal.","Eigene", "Perso.",  "Własne");
        Add7("Off",     "Off",     "Вимк.",   "Выкл.",   "Apagado", "Aus",     "Désactivé","Wył.");
        Add7("On",      "On",      "Увімк.",  "Вкл.",    "Encendido","An",     "Activé",  "Wł.");
        Add7("Easy",    "Easy",    "Легко",   "Легко",   "Fácil",   "Leicht",  "Facile",  "Łatwo");
        Add7("Normal",  "Normal",  "Норма",   "Нормально","Normal",  "Normal", "Normal",  "Normalnie");
        Add7("Hard",    "Hard",    "Складно", "Сложно",  "Difícil", "Schwer",  "Difficile","Trudno");
        Add7("Hardcore","Hardcore","Хардкор", "Хардкор", "Hardcore","Hardcore","Hardcore","Hardcore");
        Add7("Small",   "Small",   "Малий",   "Малый",   "Pequeño", "Klein",   "Petit",   "Mały");
        Add7("Large",   "Large",   "Великий", "Большой", "Grande",  "Groß",    "Grand",   "Duży");
        Add7("Fullscreen","Fullscreen","Повноекр.","Полноэкр.","Pant. completa","Vollbild","Plein écran","Pełny ekran");
        Add7("Borderless","Borderless","Без рамки","Без рамки","Sin bordes","Randlos","Sans bord","Bezramkowy");
        Add7("Windowed","Windowed","У вікні","Оконный","Ventana","Fenster","Fenêtré","Okno");
        Add7("FXAA",    "FXAA",    "FXAA",    "FXAA",    "FXAA",    "FXAA",    "FXAA",    "FXAA");
        Add7("SMAA",    "SMAA",    "SMAA",    "SMAA",    "SMAA",    "SMAA",    "SMAA",    "SMAA");
        Add7("TAA",     "TAA",     "TAA",     "TAA",     "TAA",     "TAA",     "TAA",     "TAA");
        Add7("Sharp",   "Sharp",   "Різкі",   "Резкие",  "Nítidas", "Scharf",  "Nettes",  "Ostre");
        Add7("Soft Low","Soft Low","М'які слабкі","Мягкие низкие","Suaves bajo","Weich niedrig","Doux faible","Miękkie niskie");
        Add7("Soft High","Soft High","М'які високі","Мягкие высокие","Suaves alto","Weich hoch","Doux élevé","Miękkie wysokie");
        Add7("Unlimited","Unlimited","Без ліміту","Без ограничения","Sin límite","Unbegrenzt","Illimité","Bez limitu");
        Add7("Primary",  "Primary",  "Основний","Основной","Principal","Primär","Principal","Główny");

        // -- More row labels --
        Add7("Texture Quality","Texture Quality","Якість текстур","Качество текстур","Calidad de texturas","Texturqualität","Qualité des textures","Jakość tekstur");
        Add7("Shadow Quality", "Shadow Quality", "Якість тіней",   "Качество теней",  "Calidad de sombras", "Schattenqualität",     "Qualité des ombres", "Jakość cieni");
        Add7("Shadow Distance","Shadow Distance","Дистанція тіней","Дальность теней","Distancia de sombras","Schattendistanz",   "Distance des ombres","Odległość cieni");
        Add7("Post Processing","Post Processing","Постобробка",    "Пост-обработка",  "Postprocesado",       "Nachbearbeitung",      "Post-traitement",    "Post-processing");
        Add7("Dynamic Shadows","Dynamic Shadows","Динамічні тіні", "Динамические тени","Sombras dinámicas",  "Dynamische Schatten",  "Ombres dynamiques",  "Dynamiczne cienie");
        Add7("Motion Blur",    "Motion Blur",    "Розмиття руху",  "Размытие в движении","Desenfoque mov.", "Bewegungsunschärfe",  "Flou cinétique",     "Rozmycie ruchu");
        Add7("Depth of Field", "Depth of Field", "Глибина різкості","Глубина резкости","Profundidad de campo","Tiefenschärfe",     "Profondeur de champ","Głębia ostrości");
        Add7("Bloom",          "Bloom",          "Свічення",       "Свечение",        "Bloom",               "Bloom",                "Bloom",              "Bloom");
        Add7("Ambient Occlusion","Ambient Occlusion","Затемнення", "Окружающее затемн.","Oclusión ambiental","Umgebungsverdeckung","Occlusion ambiante", "Ambient Occlusion");
        Add7("Volumetric Lighting","Volumetric Lighting","Об'ємне світло","Объёмное освещение","Iluminación volumétrica","Volumetrisches Licht","Éclairage volumétrique","Oświetlenie wolumetryczne");
        Add7("Mouse Sensitivity","Mouse Sensitivity","Чутливість миші","Чувствительность мыши","Sensibilidad ratón","Mausempfindlichkeit","Sensibilité souris","Czułość myszy");
        Add7("Invert Y Axis",  "Invert Y Axis",  "Інверсія Y",     "Инверсия Y",      "Invertir eje Y",      "Y-Achse invertieren",   "Inverser axe Y",     "Odwróć oś Y");
        Add7("Controller Vibration","Controller Vibration","Вібрація геймпада","Вибрация геймпада","Vibración del mando","Controller-Vibration","Vibration manette","Wibracje pada");
        Add7("Aim Assist",     "Aim Assist",     "Прицілювання",   "Помощь прицела",  "Asistencia de mira",  "Zielhilfe",            "Aide à la visée",    "Asystent celow.");
        Add7("Subtitle Size",  "Subtitle Size",  "Розмір субтитрів","Размер субтитров","Tamaño subtítulos",  "Untertitelgröße",      "Taille sous-titres", "Rozmiar napisów");
        Add7("Subtitle Background","Subtitle Background","Фон субтитрів","Фон субтитров","Fondo de subtítulos","Untertitelhintergrund","Fond des sous-titres","Tło napisów");
        Add7("Colorblind Mode","Colorblind Mode","Режим дальтоніка","Режим дальтоника","Modo daltónico",     "Farbenblindmodus",     "Mode daltonien",     "Tryb daltonisty");
        Add7("High Contrast UI","High Contrast UI","Високий контраст","Высокий контраст","Alto contraste",  "Hoher Kontrast",       "Contraste élevé",    "Wysoki kontrast");
        Add7("Reduce Motion",  "Reduce Motion",  "Менше анімацій", "Меньше анимаций", "Reducir movimiento",  "Bewegung reduzieren",  "Réduire les mouvts.","Mniej ruchu");
        Add7("Photosensitivity Safe Mode","Photosensitivity Safe Mode","Безпечний режим (фотосенсит.)","Безопасный режим (фоточувств.)","Modo seguro fotosen.","Sicherer Modus (lichtempf.)","Mode photosensible","Tryb fotoczuły");
        Add7("UI Scale",       "UI Scale",       "Масштаб UI",     "Масштаб UI",      "Escala de IU",        "UI-Skalierung",        "Échelle IU",         "Skala UI");
        Add7("Game Language",  "Game Language",  "Мова гри",       "Язык игры",       "Idioma del juego",    "Spielsprache",         "Langue du jeu",      "Język gry");
        Add7("Voice Language", "Voice Language", "Мова озвучення", "Язык озвучки",    "Idioma de voz",       "Sprachausgabe",        "Langue voix",        "Język głosu");
        Add7("Hold to Sprint", "Hold to Sprint", "Утримувати спринт","Удерживать спринт","Mantener para correr","Halten zum Sprinten","Maintenir pour courir","Trzymaj by biec");
        Add7("Preset",         "Preset",         "Пресет",         "Пресет",          "Preset",              "Voreinstellung",       "Préréglage",         "Predefiniowane");
        Add7("Render Scale (%)","Render Scale (%)","Рендер-масштаб (%)","Масштаб рендера (%)","Escala render (%)","Rendering-Skala (%)","Échelle rendu (%)","Skala renderu (%)");
        Add7("Anti-Aliasing",  "Anti-Aliasing",  "Згладжування",   "Сглаживание",     "Suavizado",           "Kantenglättung",       "Anti-aliasing",      "Wygładzanie");
        Add7("Difficulty",     "Difficulty",     "Складність",     "Сложность",       "Dificultad",          "Schwierigkeit",        "Difficulté",         "Trudność");

        // -- Description text shown in right rail on hover --
        Add7("Toggle the on-screen frames-per-second counter.",
            "Toggle the on-screen frames-per-second counter.",
            "Увімкнути/вимкнути екранний лічильник кадрів.",
            "Включить/выключить счётчик кадров на экране.",
            "Activa el contador de FPS en pantalla.",
            "FPS-Anzeige auf dem Bildschirm umschalten.",
            "Active/désactive l'indicateur de FPS à l'écran.",
            "Pokaż/ukryj licznik klatek na ekranie.");
        Add7("Quick on/off cap. Use the FPS Cap dropdown in Video for exact values.",
            "Quick on/off cap. Use the FPS Cap dropdown in Video for exact values.",
            "Швидкий перемикач ліміту. Точне значення — у Video → FPS Cap.",
            "Быстрое включение лимита. Точное значение — в Video → FPS Cap.",
            "Limitador rápido. Usa FPS Cap en Video para el valor exacto.",
            "Schneller An/Aus-Schalter. Genauer Wert in Video → FPS Cap.",
            "Bascule rapide. Limite précise dans Vidéo → FPS Cap.",
            "Szybki limit. Dokładna wartość w Wideo → FPS Cap.");
        Add7("Periodically save progress without prompting.",
            "Periodically save progress without prompting.",
            "Періодично зберігає прогрес без сповіщень.",
            "Периодически сохраняет прогресс без подтверждения.",
            "Guarda progreso periódicamente sin preguntar.",
            "Speichert den Fortschritt regelmäßig im Hintergrund.",
            "Sauvegarde régulière, sans confirmation.",
            "Okresowo zapisuje postępy bez pytania.");
        Add7("Combat scaling. Easy / Normal / Hard / Hardcore. Hardcore disables checkpoints.",
            "Combat scaling. Easy / Normal / Hard / Hardcore. Hardcore disables checkpoints.",
            "Складність бою. Легко / Норма / Складно / Хардкор. У хардкорі чекпойнти відключені.",
            "Сложность боя. Легко / Норма / Сложно / Хардкор. В хардкоре нет чекпоинтов.",
            "Escala de combate. Hardcore desactiva los puntos de control.",
            "Kampfskalierung. Hardcore deaktiviert Checkpoints.",
            "Échelle de combat. Hardcore désactive les points de contrôle.",
            "Skalowanie walki. Hardcore wyłącza punkty kontrolne.");
        Add7("Show floating damage numbers above enemies you hit.",
            "Show floating damage numbers above enemies you hit.",
            "Показувати літаючі цифри урону над ворогами.",
            "Показывать всплывающие цифры урона над врагами.",
            "Muestra cifras de daño flotantes sobre los enemigos.",
            "Schwebende Schadenszahlen über Gegnern anzeigen.",
            "Affiche les dégâts au-dessus des ennemis touchés.",
            "Pokazuj cyfry obrażeń nad trafionymi wrogami.");
        Add7("Camera shake on impacts and explosions. Disable if it causes discomfort.",
            "Camera shake on impacts and explosions. Disable if it causes discomfort.",
            "Тряска камери на ударах і вибухах. Вимкніть, якщо викликає дискомфорт.",
            "Тряска камеры от ударов и взрывов. Отключите при дискомфорте.",
            "Vibración por impactos y explosiones.",
            "Bildschirmrütteln bei Treffern und Explosionen.",
            "Tremblement de caméra. Désactivable si gênant.",
            "Wstrząsy kamery przy trafieniach i wybuchach.");
        Add7("Brief freeze on heavy hits for impact. Disable for smoother combat.",
            "Brief freeze on heavy hits for impact. Disable for smoother combat.",
            "Коротка заморозка при важких ударах. Вимкніть для плавнішого бою.",
            "Кратковременная заморозка при тяжёлых ударах.",
            "Pausa breve en golpes pesados.",
            "Kurze Freeze-Pause bei harten Treffern.",
            "Pause brève sur coups lourds.",
            "Krótka pauza przy mocnych trafieniach.");
        Add7("Red edge tint when health is critical. Disable to reduce visual noise.",
            "Red edge tint when health is critical. Disable to reduce visual noise.",
            "Червоний контур при критичному HP. Вимкніть, щоб менше відволікало.",
            "Красный край при критическом HP.",
            "Borde rojo cuando el HP es crítico.",
            "Roter Rand bei kritischem HP.",
            "Vignette rouge quand HP critique.",
            "Czerwony brzeg przy krytycznym HP.");
        Add7("Show contextual hint popups when new mechanics appear.",
            "Show contextual hint popups when new mechanics appear.",
            "Показувати підказки при появі нових механік.",
            "Показывать подсказки при новых механиках.",
            "Muestra sugerencias contextuales con mecánicas nuevas.",
            "Zeigt Tutorial-Tipps bei neuen Mechaniken.",
            "Affiche les astuces sur les nouvelles mécaniques.",
            "Pokazuj wskazówki przy nowych mechanikach.");
        Add7("Overall game volume — affects every channel.",
            "Overall game volume — affects every channel.",
            "Загальна гучність гри — впливає на всі канали.",
            "Общая громкость — влияет на все каналы.",
            "Volumen general — afecta a todos los canales.",
            "Gesamtlautstärke — alle Kanäle betroffen.",
            "Volume général — affecte tous les canaux.",
            "Główna głośność — wpływa na wszystkie kanały.");
        Add7("Background music and ambient score.",
            "Background music and ambient score.",
            "Фонова музика та амбіент.",
            "Фоновая музыка и амбиент.",
            "Música de fondo y ambiental.",
            "Hintergrundmusik und Ambient.",
            "Musique de fond et ambiance.",
            "Muzyka tła i ambient.");
        Add7("Combat and world impact sounds.",
            "Combat and world impact sounds.",
            "Звуки бою та світу.",
            "Звуки боя и мира.",
            "Sonidos de combate y mundo.",
            "Kampf- und Weltklänge.",
            "Sons de combat et du monde.",
            "Dźwięki walki i świata.");
        Add7("Dialogue and narration.",
            "Dialogue and narration.",
            "Діалоги та розповідь.",
            "Диалоги и закадровый текст.",
            "Diálogo y narración.",
            "Dialoge und Erzählung.",
            "Dialogues et narration.",
            "Dialogi i narracja.");
        Add7("Menu, button, and HUD sounds.",
            "Menu, button, and HUD sounds.",
            "Звуки меню, кнопок та HUD.",
            "Звуки меню, кнопок и HUD.",
            "Sonidos de menú, botones e HUD.",
            "Menü-, Tasten- und HUD-Sounds.",
            "Sons du menu, des boutons, du HUD.",
            "Dźwięki menu, przycisków, HUD.");
        Add7("World ambience — wind, fire, water.",
            "World ambience — wind, fire, water.",
            "Атмосфера світу — вітер, вогонь, вода.",
            "Окружение — ветер, огонь, вода.",
            "Ambiente — viento, fuego, agua.",
            "Weltatmosphäre — Wind, Feuer, Wasser.",
            "Ambiance — vent, feu, eau.",
            "Otoczenie — wiatr, ogień, woda.");
        Add7("Silence the game when the window loses focus (Alt-Tab).",
            "Silence the game when the window loses focus (Alt-Tab).",
            "Заглушує гру при втраті фокусу вікна (Alt-Tab).",
            "Глушит звук при потере фокуса (Alt-Tab).",
            "Silencia el juego al perder el foco (Alt-Tab).",
            "Stumm, wenn das Fenster den Fokus verliert.",
            "Coupe le son si la fenêtre perd le focus.",
            "Wycisza grę gdy okno traci fokus.");
        Add7("Wider FOV shows more peripheral vision but distorts edges. Default 75.",
            "Wider FOV shows more peripheral vision but distorts edges. Default 75.",
            "Ширше поле зору — більше периферії, але викривляє краї. За замовч. 75.",
            "Шире поле обзора — больше периферии. По умолчанию 75.",
            "Más amplio: más visión periférica, distorsiona bordes. Por defecto 75.",
            "Breiteres FOV: mehr Peripherie, verzerrte Ränder. Standard 75.",
            "FOV plus large : plus de périphérie, bords distordus. Défaut 75.",
            "Szersze FOV: więcej peryferium, zniekształca brzegi. Domyślnie 75.");

        Add7("Mouse over any option to read what it does.",
            "Mouse over any option to read what it does.",
            "Наведи на будь-яку опцію, щоб прочитати опис.",
            "Наведи на любую опцию, чтобы прочитать описание.",
            "Pasa el ratón por una opción para leer su descripción.",
            "Mit der Maus über eine Option fahren, um die Beschreibung zu lesen.",
            "Survolez une option pour lire sa description.",
            "Najedź na opcję by przeczytać opis.");

        // -- Pause menu + main menu basics --
        Add7("PRESS START",   "PRESS START",   "НАТИСНІТЬ START",  "НАЖМИТЕ START",   "PULSA START",      "DRÜCKE START",     "APPUYEZ SUR START","WCIŚNIJ START");
        Add7("Save",          "Save",          "Зберегти",         "Сохранить",       "Guardar",          "Speichern",        "Sauvegarder",      "Zapisz");
        Add7("Load",          "Load",          "Завантажити",      "Загрузить",       "Cargar",           "Laden",            "Charger",          "Wczytaj");
        Add7("Delete",        "Delete",        "Видалити",         "Удалить",         "Eliminar",         "Löschen",          "Supprimer",        "Usuń");
        Add7("Yes",           "Yes",           "Так",              "Да",              "Sí",               "Ja",               "Oui",              "Tak");
        Add7("No",            "No",            "Ні",               "Нет",             "No",               "Nein",             "Non",              "Nie");
        Add7("OK",            "OK",            "Гаразд",           "ОК",              "Aceptar",          "OK",               "OK",               "OK");
        Add7("Cancel",        "Cancel",        "Скасувати",        "Отмена",          "Cancelar",         "Abbrechen",        "Annuler",          "Anuluj");
        Add7("OPTIONS",       "OPTIONS",       "ОПЦІЇ",            "ОПЦИИ",           "OPCIONES",         "OPTIONEN",         "OPTIONS",          "OPCJE");
        Add7("CREDITS",       "CREDITS",       "АВТОРИ",            "АВТОРЫ",          "CRÉDITOS",         "MITWIRKENDE",          "CRÉDITS",          "TWÓRCY");
        Add7("MAP",           "MAP",           "КАРТА",            "КАРТА",           "MAPA",             "KARTE",            "CARTE",            "MAPA");
        Add7("INVENTORY",     "INVENTORY",     "ІНВЕНТАР",         "ИНВЕНТАРЬ",       "INVENTARIO",       "INVENTAR",         "INVENTAIRE",       "EKWIPUNEK");
        Add7("CODEX",         "CODEX",         "КОДЕКС",           "КОДЕКС",          "CÓDEX",            "KODEX",            "CODEX",            "KODEKS");
        Add7("ACHIEVEMENTS",  "ACHIEVEMENTS",  "ДОСЯГНЕННЯ",       "ДОСТИЖЕНИЯ",      "LOGROS",           "ERFOLGE",          "SUCCÈS",           "OSIĄGNIĘCIA");
        Add7("CAMP STASH",    "CAMP STASH",    "ЗАПАСИ ТАБОРУ",    "ЗАПАСЫ ЛАГЕРЯ",   "ALMACÉN",          "LAGERVORRAT",      "RÉSERVE DU CAMP",  "ZAPASY OBOZU");
        Add7("BACKPACK",      "BACKPACK",      "РЮКЗАК",           "РЮКЗАК",          "MOCHILA",          "RUCKSACK",         "SAC À DOS",        "PLECAK");
        Add7("WOOD",          "WOOD",          "ДЕРЕВО",           "ДЕРЕВО",          "MADERA",           "HOLZ",             "BOIS",             "DREWNO");
        Add7("STONE",         "STONE",         "КАМІНЬ",           "КАМЕНЬ",          "PIEDRA",           "STEIN",            "PIERRE",           "KAMIEŃ");
        Add7("FOOD",          "FOOD",          "ЇЖА",              "ЕДА",             "COMIDA",           "NAHRUNG",          "NOURRITURE",       "JEDZENIE");
        Add7("DIAMONDS",      "DIAMONDS",      "ДІАМАНТИ",           "АЛМАЗЫ",          "DIAMANTES",        "DIAMANTEN",        "DIAMANTS",         "DIAMENTY");
        Add7("HP",            "HP",            "HP",               "HP",              "PV",               "LP",               "PV",               "HP");
        Add7("STAMINA",       "STAMINA",       "ВИТРИВАЛІСТЬ",     "ВЫНОСЛИВОСТЬ",    "ENERGÍA",          "AUSDAUER",         "ENDURANCE",        "WYTRZYMAŁOŚĆ");
        Add7("LVL",           "LVL",           "РІВ",              "УР",              "NV",               "LVL",              "NV",               "POZIOM");
        Add7("FULL",          "FULL",          "ПОВНИЙ",           "ПОЛНЫЙ",          "LLENO",            "VOLL",             "PLEIN",            "PEŁNY");
        Add7("REGION_CAPTURED_STAMP", "CAPTURED", "ЗАХОПЛЕНО",  "ЗАХВАЧЕНО", "CONQUISTADA", "EROBERT", "CONQUISE",  "ZDOBYTY");
        Add7("REGION_OPENED_STAMP",   "OPENED",   "ВІДКРИТО",   "ОТКРЫТО",   "ABIERTA",     "OFFEN",   "OUVERTE",   "OTWARTY");
        Add7("Level {0}",     "Level {0}",     "Рівень {0}",       "Уровень {0}",     "Nivel {0}",        "Stufe {0}",        "Niveau {0}",       "Poziom {0}");
        Add7("PURIFY TOTEM",  "PURIFY TOTEM",  "ОЧИСТИТИ ТОТЕМ",   "ОЧИСТИТЬ ТОТЕМ",  "PURIFICAR TÓTEM",  "TOTEM REINIGEN",   "PURIFIER LE TOTEM","OCZYŚĆ TOTEM");
        Add7("[E] Open Map",  "[E] Open Map",  "[E] Відкрити мапу","[E] Открыть карту","[E] Abrir mapa",  "[E] Karte öffnen", "[E] Ouvrir carte", "[E] Otwórz mapę");
        Add7("[F] EXECUTE",   "[F] EXECUTE",   "[F] ДОБИТИ",     "[F] КАЗНИТЬ",     "[F] EJECUTAR",     "[F] HINRICHTEN",   "[F] EXÉCUTER",     "[F] EGZEKUCJA");
        Add7("SLAY THE OVERLORD!","SLAY THE OVERLORD!","ЗНИЩ ВОЛОДАРЯ!","УБЕЙ ВЛАДЫКУ!","¡MATA AL SEÑOR SUPREMO!","TÖTE DEN OBERHERRN!","TUE LE SUZERAIN !","ZABIJ WŁADCĘ!");
        Add7("SURVIVE THE SWARM!","SURVIVE THE SWARM!","ВИЖИВИ У РОЙОВИЩІ!","ВЫЖИВИ ПРОТИВ РОЯ!","¡SOBREVIVE AL ENJAMBRE!","ÜBERLEBE DEN SCHWARM!","SURVIS À L'ESSAIM !","PRZEŻYJ ROJ!");
        Add7("ENGINEERING MASTERY","ENGINEERING MASTERY","ІНЖЕНЕРНА МАЙСТЕРНІСТЬ","ИНЖЕНЕРНОЕ МАСТЕРСТВО","MAESTRÍA EN INGENIERÍA","INGENIEURSMEISTERSCHAFT","MAÎTRISE TECHNIQUE","MISTRZOSTWO INŻYNIERII");
        Add7("Reach a new level of camp efficiency. (0/5)",
             "Reach a new level of camp efficiency. (0/5)",
             "Досягни нового рівня ефективності табору. (0/5)",
             "Достигни нового уровня эффективности лагеря. (0/5)",
             "Alcanza un nuevo nivel de eficiencia. (0/5)",
             "Erreiche eine neue Effizienzstufe. (0/5)",
             "Atteignez un nouveau niveau d'efficacité. (0/5)",
             "Osiągnij nowy poziom efektywności. (0/5)");

        // -- Footer + header text --
        Add7("RESET DEFAULTS","RESET DEFAULTS","СКИНУТИ ДО ЗАМОВЧУВАНЬ","СБРОСИТЬ ПО УМОЛЧАНИЮ","RESTABLECER","ZURÜCKSETZEN","RÉINITIALISER","PRZYWRÓĆ DOMYŚLNE");
        Add7("S E T T I N G S","S E T T I N G S","Н А Л А Ш Т У В А Н Н Я","Н А С Т Р О Й К И","A J U S T E S","E I N S T E L L U N G E N","P A R A M È T R E S","U S T A W I E N I A");

        // == In-game UI vocabulary ==

        // Pause menu + main menu chrome
        Add7("Give Up",            "Give Up",            "Здатися",          "Сдаться",         "Rendirse",          "Aufgeben",          "Abandonner",         "Poddaj się");
        Add7("Back to Menu",       "Back to Menu",       "На головну",       "В главное меню",  "Volver al menú",    "Zum Hauptmenü",     "Menu principal",     "Menu główne");
        Add7("Restart Run",        "Restart Run",        "Почати спробу знову","Начать заново",   "Reiniciar intento", "Lauf neu starten",  "Recommencer",        "Zacznij od nowa");
        Add7("Quit to Desktop",    "Quit to Desktop",    "Вийти на робочий стіл","Выйти на рабочий стол","Salir al escritorio","Beenden",       "Quitter",            "Wyjdź do systemu");
        Add7("Really quit to desktop?","Really quit to desktop?","Точно вийти?","Точно выйти?","¿Salir de verdad?","Wirklich beenden?","Vraiment quitter ?","Na pewno wyjść?");
        Add7("Main Menu",          "Main Menu",          "Головне меню",     "Главное меню",    "Menú principal",    "Hauptmenü",         "Menu principal",     "Menu główne");
        Add7("Save Game",          "Save Game",          "Зберегти гру",     "Сохранить игру",  "Guardar partida",   "Spiel speichern",   "Sauvegarder",        "Zapisz grę");
        Add7("Load Game",          "Load Game",          "Завантажити гру",  "Загрузить игру",  "Cargar partida",    "Spiel laden",       "Charger",            "Wczytaj grę");
        Add7("Save Slot",          "Save Slot",          "Слот збереження",  "Слот сохранения", "Ranura",            "Speicherplatz",     "Emplacement",        "Slot zapisu");
        Add7("Empty",              "Empty",              "Порожньо",         "Пусто",           "Vacío",             "Leer",              "Vide",               "Pusto");
        Add7("Overwrite?",         "Overwrite?",         "Перезаписати?",    "Перезаписать?",   "¿Sobrescribir?",    "Überschreiben?",    "Écraser ?",          "Nadpisać?");

        // Building / construction UI
        Add7("Build",              "Build",              "Будувати",         "Строить",         "Construir",         "Bauen",             "Construire",         "Buduj");
        Add7("Building",           "Building",           "Будівля",          "Постройка",       "Edificio",          "Gebäude",           "Bâtiment",           "Budynek");
        Add7("Cost",               "Cost",               "Вартість",         "Стоимость",       "Coste",             "Kosten",            "Coût",               "Koszt");
        Add7("Upgrade",            "Upgrade",            "Покращити",        "Улучшить",        "Mejorar",           "Verbessern",        "Améliorer",          "Ulepsz");
        Add7("Repair",             "Repair",             "Відновити",        "Починить",        "Reparar",           "Reparieren",        "Réparer",            "Napraw");
        Add7("Demolish",           "Demolish",           "Знести",           "Снести",          "Demoler",           "Abreißen",          "Démolir",            "Wyburz");
        Add7("Place",              "Place",              "Розмістити",       "Разместить",      "Colocar",           "Platzieren",        "Placer",             "Umieść");
        Add7("Level",              "Level",              "Рівень",           "Уровень",         "Nivel",             "Stufe",             "Niveau",             "Poziom");
        Add7("Max Level",          "Max Level",          "Макс. рівень",     "Макс. уровень",   "Nivel máximo",      "Maximalstufe",      "Niveau max",         "Maks. poziom");
        Add7("Available",          "Available",          "Доступно",         "Доступно",        "Disponible",        "Verfügbar",         "Disponible",         "Dostępne");
        Add7("Locked",             "Locked",             "Заблоковано",      "Заблокировано",   "Bloqueado",         "Gesperrt",          "Verrouillé",         "Zablokowane");
        Add7("Unlocked",           "Unlocked",           "Розблоковано",     "Разблокировано",  "Desbloqueado",      "Freigeschaltet",    "Déverrouillé",       "Odblokowane");
        Add7("Required",           "Required",           "Потрібно",         "Требуется",       "Requerido",         "Erforderlich",      "Requis",             "Wymagane");
        Add7("Insufficient resources","Insufficient resources","Недостатньо ресурсів","Недостаточно ресурсов","Recursos insuficientes","Nicht genug Ressourcen","Ressources insuffisantes","Brak zasobów");
        Add7("Construction Complete","Construction Complete","Будівлю завершено","Постройка завершена","Construcción completada","Bau abgeschlossen","Construction terminée","Budowa ukończona");

        // Mission UI
        Add7("Missions",           "Missions",           "Місії",            "Миссии",          "Misiones",          "Missionen",         "Missions",           "Misje");
        Add7("Mission",            "Mission",            "Місія",            "Миссия",          "Misión",            "Mission",           "Mission",            "Misja");
        Add7("Active Missions",    "Active Missions",    "Активні місії",    "Активные миссии", "Misiones activas",  "Aktive Missionen",  "Missions actives",   "Aktywne misje");
        Add7("Completed",          "Completed",          "Виконано",         "Выполнено",       "Completado",        "Abgeschlossen",     "Terminé",            "Ukończono");
        Add7("In Progress",        "In Progress",        "Виконується",      "В процессе",      "En progreso",       "Läuft",             "En cours",           "W trakcie");
        Add7("Failed",             "Failed",             "Провалено",        "Провалена",       "Fallida",           "Fehlgeschlagen",    "Échouée",            "Nieudana");
        Add7("Objective",          "Objective",          "Завдання",         "Цель",            "Objetivo",          "Ziel",              "Objectif",           "Cel");
        Add7("Reward",             "Reward",             "Нагорода",         "Награда",         "Recompensa",        "Belohnung",         "Récompense",         "Nagroda");
        Add7("Rewards",            "Rewards",            "Нагороди",         "Награды",         "Recompensas",       "Belohnungen",       "Récompenses",        "Nagrody");
        Add7("Accept",             "Accept",             "Прийняти",         "Принять",         "Aceptar",           "Annehmen",          "Accepter",           "Przyjmij");
        Add7("Decline",            "Decline",            "Відхилити",        "Отклонить",       "Rechazar",          "Ablehnen",          "Refuser",            "Odrzuć");
        Add7("Mission Board",      "Mission Board",      "Дошка місій",      "Доска миссий",    "Tablero de misiones","Missionsbrett",    "Tableau de missions","Tablica misji");
        Add7("Generate Mission",   "Generate Mission",   "Створити місію",   "Сгенерировать миссию","Generar misión","Mission generieren","Générer une mission","Generuj misję");
        Add7("Mission Complete",   "Mission Complete",   "Місія виконана",   "Миссия выполнена","Misión completada", "Mission erfüllt",   "Mission terminée",   "Misja ukończona");
        Add7("Mission Failed",     "Mission Failed",     "Місію провалено",  "Миссия провалена","Misión fallida",    "Mission fehlgeschlagen","Mission échouée","Misja nieudana");

        // Shop UI
        Add7("Shop",               "Shop",               "Магазин",          "Магазин",         "Tienda",            "Laden",             "Boutique",           "Sklep");
        Add7("Buy",                "Buy",                "Купити",           "Купить",          "Comprar",           "Kaufen",            "Acheter",            "Kup");
        Add7("Sell",               "Sell",               "Продати",          "Продать",         "Vender",            "Verkaufen",         "Vendre",             "Sprzedaj");
        Add7("Equip",              "Equip",              "Одягнути",        "Надеть",     "Equipar",           "Ausrüsten",         "Équiper",            "Załóż");
        Add7("Equipped",           "Equipped",           "Споряджено",       "Экипировано",     "Equipado",          "Ausgerüstet",       "Équipé",             "Założono");
        Add7("Owned",              "Owned",              "Володієте",      "В наличии",            "Poseído",         "Im Besitz",         "Possédé",            "Posiadane");
        Add7("Price",              "Price",              "Ціна",             "Цена",            "Precio",            "Preis",             "Prix",               "Cena");
        Add7("Purchase",           "Purchase",           "Купити",           "Купить",          "Comprar",           "Kaufen",            "Acheter",            "Kup");
        Add7("Weapons",            "Weapons",            "Зброя",            "Оружие",          "Armas",             "Waffen",            "Armes",              "Broń");
        Add7("Armor",              "Armor",              "Броня",            "Броня",           "Armadura",          "Rüstung",           "Armure",             "Pancerz");
        Add7("Consumables",        "Consumables",        "Витратні",         "Расходники",      "Consumibles",       "Verbrauchsgüter",   "Consommables",       "Materiały");
        Add7("Items",              "Items",              "Предмети",         "Предметы",        "Objetos",           "Gegenstände",       "Objets",             "Przedmioty");
        Add7("Stats",              "Stats",              "Характеристики",   "Характеристики",  "Estadísticas",      "Werte",             "Statistiques",       "Statystyki");
        Add7("Damage",             "Damage",             "Урон",             "Урон",            "Daño",              "Schaden",           "Dégâts",             "Obrażenia");
        Add7("Defense",            "Defense",            "Захист",            "Защита",          "Defensa",           "Verteidigung",      "Défense",            "Obrona");
        Add7("Description",        "Description",        "Опис",             "Описание",        "Descripción",       "Beschreibung",      "Description",        "Opis");

        // Resource names + camp HUD
        Add7("Wood",               "Wood",               "Дерево",           "Дерево",          "Madera",            "Holz",              "Bois",               "Drewno");
        Add7("Stone",              "Stone",              "Камінь",           "Камень",          "Piedra",            "Stein",             "Pierre",             "Kamień");
        Add7("Food",               "Food",               "Їжа",              "Еда",             "Comida",            "Nahrung",           "Nourriture",         "Jedzenie");
        Add7("Diamond",            "Diamond",            "Діамант",            "Диамант",           "Diamante",          "Diamant",           "Diamant",            "Diament");
        Add7("XP",                 "XP",                 "ДОСВІД",           "ОПЫТ",            "EXP",               "ERFAHRUNG",         "EXP",                "DOŚW.");
        Add7("XP Crystal",         "XP Crystal",         "Кристал досвіду",  "Кристалл опыта",  "Cristal de EXP",    "EP-Kristall",       "Cristal d'EXP",      "Kryształ EXP");
        Add7("Iron",               "Iron",               "Залізо",           "Железо",          "Hierro",            "Eisen",             "Fer",                "Żelazo");
        Add7("REGION_INCOME",      "Tribute from your regions", "Данина з ваших регіонів", "Дань с ваших регионов", "Tributo de tus regiones", "Tribut aus deinen Regionen", "Tribut de vos régions", "Danina z twoich regionów");
        Add7("Gold",               "Gold",               "Золото",           "Золото",          "Oro",               "Gold",              "Or",                 "Złoto");
        Add7("Day",                "Day",                "День",             "День",            "Día",               "Tag",               "Jour",               "Dzień");
        Add7("Night",              "Night",              "Ніч",              "Ночь",            "Noche",             "Nacht",             "Nuit",               "Noc");
        Add7("Storm",              "Storm",              "Шторм",            "Шторм",           "Tormenta",          "Sturm",             "Tempête",            "Burza");
        Add7("Clear",              "Clear",              "Ясно",             "Ясно",            "Despejado",         "Klar",              "Clair",              "Pogodnie");
        Add7("Region Cleared",     "Region Cleared",     "Регіон зачищено",  "Регион зачищен",  "Región despejada",  "Region erobert",    "Région libérée",     "Region oczyszczony");

        // Map / region descriptions
        Add7("World Map",          "World Map",          "Мапа світу",       "Карта мира",      "Mapa del mundo",    "Weltkarte",         "Carte du monde",     "Mapa świata");
        Add7("Region",             "Region",             "Регіон",           "Регион",          "Región",            "Region",            "Région",             "Region");
        Add7("Regions",            "Regions",            "Регіони",          "Регионы",         "Regiones",          "Regionen",          "Régions",            "Regiony");
        Add7("Conquered",          "Conquered",          "Захоплено",        "Захвачен",        "Conquistado",       "Erobert",           "Conquise",           "Podbity");
        Add7("Available Region",   "Available Region",   "Доступний регіон", "Доступный регион","Región disponible", "Verfügbare Region", "Région disponible",  "Dostępny region");
        Add7("Recommended Power",  "Recommended Power",  "Рекомендована сила","Рекомендуемая сила","Poder recomendado","Empfohlene Macht","Puissance recomm.",  "Zalecana moc");
        Add7("Power Level",        "Power Level",        "Рівень сили",      "Уровень силы",    "Nivel de poder",    "Machtstufe",        "Niveau de puissance","Poziom mocy");
        Add7("Confront",           "Confront",           "Атакувати",        "Атаковать",       "Atacar",            "Angreifen",         "Affronter",          "Zaatakuj");
        Add7("Travel",             "Travel",             "Подорожувати",     "Путешествовать",  "Viajar",            "Reisen",            "Voyager",            "Podróżuj");
        Add7("Enter",              "Enter",              "Увійти",           "Войти",           "Entrar",            "Betreten",          "Entrer",             "Wejdź");

        // Generic combat / status
        Add7("Boss",               "Boss",               "Бос",              "Босс",            "Jefe",              "Boss",              "Boss",               "Boss");
        Add7("Enemy",              "Enemy",              "Ворог",            "Враг",            "Enemigo",           "Gegner",            "Ennemi",             "Wróg");
        Add7("Enemies",            "Enemies",            "Вороги",           "Враги",           "Enemigos",          "Gegner",            "Ennemis",            "Wrogowie");
        Add7("Player",             "Player",             "Гравець",          "Игрок",           "Jugador",           "Spieler",           "Joueur",             "Gracz");
        Add7("Health",             "Health",             "Здоров'я",         "Здоровье",        "Salud",             "Gesundheit",        "Santé",              "Zdrowie");
        Add7("Energy",             "Energy",             "Енергія",          "Энергия",         "Energía",           "Energie",           "Énergie",            "Energia");
        Add7("Stamina",            "Stamina",            "Витривалість",     "Выносливость",    "Energía",           "Ausdauer",          "Endurance",          "Wytrzymałość");
        Add7("Critical Hit",       "Critical Hit",       "Критичний удар",   "Критический удар","Golpe crítico",     "Kritischer Treffer","Coup critique",      "Cios krytyczny");
        Add7("Defeated",           "Defeated",           "Переможено",       "Побеждён",        "Derrotado",         "Besiegt",           "Vaincu",             "Pokonany");
        Add7("Victory",            "Victory",            "Перемога",         "Победа",          "Victoria",          "Sieg",              "Victoire",           "Zwycięstwo");
        Add7("Defeat",             "Defeat",             "Поразка",          "Поражение",       "Derrota",           "Niederlage",        "Défaite",            "Porażka");
        Add7("You Died",           "You Died",           "Ти загинув",       "Ты погиб",        "Has muerto",        "Du bist gestorben", "Tu es mort",         "Zginąłeś");
        Add7("Respawn",            "Respawn",            "Відродитися",      "Возродиться",     "Reaparecer",        "Wiederbeleben",     "Réapparaître",       "Odrodzenie");
        Add7("Wait",               "Wait",               "Чекати",           "Ждать",           "Esperar",           "Warten",            "Attendre",           "Czekaj");

        // Achievements + codex
        Add7("Achievement Unlocked","Achievement Unlocked","Досягнення розблоковано","Достижение получено","Logro desbloqueado","Erfolg freigeschaltet","Succès débloqué","Osiągnięcie zdobyte");
        Add7("New Lore Entry",     "New Lore Entry",     "Новий запис у лорі","Новая запись в лоре","Nuevo registro",    "Neuer Eintrag",     "Nouvelle entrée",    "Nowy wpis");
        Add7("Codex Updated",      "Codex Updated",      "Кодекс оновлено",  "Кодекс обновлён", "Códex actualizado", "Kodex aktualisiert","Codex mis à jour",   "Kodeks zaktualiz.");

        // Prompts / hints
        Add7("Press {0}",          "Press {0}",          "Натисни {0}",      "Нажми {0}",       "Pulsa {0}",         "Drücke {0}",        "Appuie {0}",         "Wciśnij {0}");
        Add7("Hold {0}",           "Hold {0}",           "Утримуй {0}",      "Удерживай {0}",   "Mantén {0}",        "Halte {0}",         "Maintenir {0}",      "Trzymaj {0}");
        Add7("Press SPACE to Skip","Press SPACE to Skip","Натисни ПРОБІЛ щоб пропустити","Нажми ПРОБЕЛ чтобы пропустить","Pulsa ESPACIO para saltar","SPACE drücken zum Überspringen","Appuyez sur ESPACE pour passer","Wciśnij SPACJĘ, by pominąć");
        Add7("TIP:",               "TIP:",               "ПОРАДА:",          "СОВЕТ:",          "CONSEJO:",          "TIPP:",             "ASTUCE :",           "WSKAZÓWKA:");
        Add7("Tutorial",           "Tutorial",           "Навчання",         "Обучение",        "Tutorial",          "Tutorial",          "Tutoriel",           "Samouczek");
        Add7("Custom key bindings coming soon.",
             "Custom key bindings coming soon.",
             "Власні клавіші — скоро.",
             "Кастомные клавиши — скоро.",
             "Combinaciones personalizadas próximamente.",
             "Eigene Tastenbelegung folgt bald.",
             "Touches personnalisées bientôt.",
             "Własne klawisze wkrótce.");

        SeedInGameRuntime();
        SeedPolishBackfill();
        SeedDialogues();
        SeedPrompts();
        SeedFiveLangSupplements();
        SeedRemainingLangSupplements();
        SeedBuildingAndHintText();
        SeedLevelUpFiveLang();
        SeedCampSceneBuildingText();
        SeedCampMissionText();
    }

    // 7-language names + flavour for the 21 Notice Board camp missions. These
    // self-key on the English string from the Mission_* assets and were showing
    // in English in every language.
    private static void SeedCampMissionText()
    {
        Add7("Skeleton Cull", "Skeleton Cull", "Проріджування скелетів", "Отбраковка скелетов", "Purga de esqueletos", "Skelett-Ausmerzung", "Élagage des squelettes", "Odstrzał szkieletów");
        Add7("Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.",
             "Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.",
             "Проріди патрулі, що кружляють уздовж узлісся. Їхні кістки гноять те, що мала б живити земля.",
             "Проредить патрули, кружащие вдоль опушки. Их кости гноят то, что должна питать земля.",
             "Diezma las patrullas que rondan la linde del bosque. Sus huesos pudren lo que la tierra debería nutrir.",
             "Lichte die Patrouillen am Waldrand. Ihre Knochen verderben, was der Boden nähren sollte.",
             "Éclaircis les patrouilles qui rôdent à la lisière. Leurs os pourrissent ce que la terre devrait nourrir.",
             "Przerzedź patrole krążące wzdłuż skraju lasu. Ich kości gniją to, co ziemia powinna żywić.");
        Add7("Scrap Run", "Scrap Run", "Похід за брухтом", "Ходка за ломом", "Recogida de chatarra", "Schrott-Lauf", "Course à la ferraille", "Wyprawa po złom");
        Add7("Drag back enough aether shards to feed the camp's furnace through dawn.",
             "Drag back enough aether shards to feed the camp's furnace through dawn.",
             "Притягни досить осколків ефіру, щоб горно табору дотягнуло до світанку.",
             "Притащи достаточно осколков эфира, чтобы горн лагеря дожил до рассвета.",
             "Arrastra suficientes fragmentos de éter para alimentar el horno del campamento hasta el alba.",
             "Schlepp genug Äthersplitter heran, damit die Esse des Lagers bis zum Morgengrauen brennt.",
             "Ramène assez d'éclats d'éther pour nourrir la forge du camp jusqu'à l'aube.",
             "Przywlecz dość odłamków eteru, by piec obozu dotrwał do świtu.");
        Add7("Long Watch", "Long Watch", "Довга варта", "Долгий дозор", "Larga guardia", "Lange Wache", "Longue veille", "Długa warta");
        Add7("Hold position while the runners get clear. Don't die. Don't move.",
             "Hold position while the runners get clear. Don't die. Don't move.",
             "Тримай позицію, поки гінці не відірвуться. Не помри. Не рухайся.",
             "Держи позицию, пока гонцы не оторвутся. Не умри. Не двигайся.",
             "Mantén la posición mientras los correos escapan. No mueras. No te muevas.",
             "Halte die Stellung, bis die Läufer entkommen sind. Stirb nicht. Beweg dich nicht.",
             "Tiens la position le temps que les coureurs s'échappent. Ne meurs pas. Ne bouge pas.",
             "Utrzymaj pozycję, aż gońcy się oddalą. Nie zgiń. Nie ruszaj się.");
        Add7("Bone Tide", "Bone Tide", "Кістяний приплив", "Костяной прилив", "Marea de huesos", "Knochenflut", "Marée d'os", "Kościany przypływ");
        Add7("The hollowed dead drift in waves now. Break the next one before it reaches the palisade.",
             "The hollowed dead drift in waves now. Break the next one before it reaches the palisade.",
             "Порожні мерці тепер сунуть хвилями. Розбий наступну, поки вона не дійшла до частоколу.",
             "Полые мертвецы теперь идут волнами. Разбей следующую, пока она не дошла до частокола.",
             "Los muertos huecos avanzan ya en oleadas. Rompe la siguiente antes de que llegue a la empalizada.",
             "Die ausgehöhlten Toten treiben nun in Wellen. Brich die nächste, bevor sie die Palisade erreicht.",
             "Les morts creux déferlent en vagues désormais. Brise la prochaine avant qu'elle n'atteigne la palissade.",
             "Wydrążeni umarli nadciągają teraz falami. Rozbij następną, nim dotrze do palisady.");
        Add7("Crystal Vein", "Crystal Vein", "Кристальна жила", "Кристальная жила", "Veta de cristal", "Kristallader", "Filon de cristal", "Żyła kryształu");
        Add7("A cluster surfaced near the old shrine. Strip it before the mist returns.",
             "A cluster surfaced near the old shrine. Strip it before the mist returns.",
             "Скупчення проступило біля старого святилища. Обдери його, поки не повернувся туман.",
             "Скопление проступило у старого святилища. Обдери его, пока не вернулся туман.",
             "Un cúmulo afloró cerca del viejo santuario. Despójalo antes de que vuelva la niebla.",
             "Ein Cluster ist beim alten Schrein aufgetaucht. Räum ihn ab, bevor der Nebel zurückkehrt.",
             "Un amas a surgi près du vieux sanctuaire. Dépouille-le avant le retour de la brume.",
             "Skupisko wyszło na powierzchnię przy starej kapliczce. Ogołoć je, nim wróci mgła.");
        Add7("Forest Patrol", "Forest Patrol", "Лісовий патруль", "Лесной патруль", "Patrulla del bosque", "Waldpatrouille", "Patrouille forestière", "Patrol leśny");
        Add7("Sweep the south road. The traders will not pay tribute if they cannot reach us.",
             "Sweep the south road. The traders will not pay tribute if they cannot reach us.",
             "Зачисти південну дорогу. Торговці не платитимуть данину, якщо не зможуть дістатися нас.",
             "Зачисти южную дорогу. Торговцы не заплатят дань, если не смогут добраться до нас.",
             "Despeja el camino del sur. Los mercaderes no pagarán tributo si no pueden llegar hasta nosotros.",
             "Räum die Südstraße frei. Die Händler zahlen keinen Tribut, wenn sie uns nicht erreichen.",
             "Ratisse la route du sud. Les marchands ne paieront pas tribut s'ils ne peuvent nous atteindre.",
             "Oczyść południową drogę. Kupcy nie zapłacą daniny, jeśli nie zdołają do nas dotrzeć.");
        Add7("Hold the Line", "Hold the Line", "Тримати лінію", "Держать оборону", "Mantener la línea", "Die Linie halten", "Tenir la ligne", "Utrzymać linię");
        Add7("Three runners are crossing the bog. Hold here until the signal-fire lights.",
             "Three runners are crossing the bog. Hold here until the signal-fire lights.",
             "Троє гінців переходять трясовину. Тримайся тут, поки не спалахне сигнальний вогонь.",
             "Трое гонцов переходят топь. Держись здесь, пока не вспыхнет сигнальный огонь.",
             "Tres correos cruzan la ciénaga. Aguanta aquí hasta que se encienda la hoguera de señal.",
             "Drei Läufer durchqueren den Sumpf. Halte hier, bis das Signalfeuer aufflammt.",
             "Trois coureurs traversent le marécage. Tiens ici jusqu'à ce que le feu de signal s'allume.",
             "Trzej gońcy przeprawiają się przez bagno. Wytrwaj tu, aż zapłonie ogień sygnałowy.");
        Add7("Camp Expansion", "Camp Expansion", "Розширення табору", "Расширение лагеря", "Ampliación del campamento", "Lagerausbau", "Expansion du camp", "Rozbudowa obozu");
        Add7("Lay the first stones for a new outpost. The wood comes from your hand.",
             "Lay the first stones for a new outpost. The wood comes from your hand.",
             "Заклади перше каміння нового форпосту. Дерево — з твоїх рук.",
             "Заложи первые камни нового форпоста. Дерево — из твоих рук.",
             "Coloca las primeras piedras de un nuevo puesto. La madera sale de tu mano.",
             "Leg die ersten Steine für einen neuen Vorposten. Das Holz kommt aus deiner Hand.",
             "Pose les premières pierres d'un nouvel avant-poste. Le bois vient de ta main.",
             "Połóż pierwsze kamienie nowej placówki. Drewno pochodzi z twojej ręki.");
        Add7("Wildcrop Harvest", "Wildcrop Harvest", "Дикий врожай", "Дикий урожай", "Cosecha silvestre", "Wildernte", "Récolte sauvage", "Dziki zbiór");
        Add7("Bring in enough aether shards to refill the war-stores.",
             "Bring in enough aether shards to refill the war-stores.",
             "Принеси досить осколків ефіру, щоб поповнити воєнні запаси.",
             "Принеси достаточно осколков эфира, чтобы пополнить военные запасы.",
             "Trae suficientes fragmentos de éter para reponer las reservas de guerra.",
             "Bring genug Äthersplitter, um die Kriegsvorräte aufzufüllen.",
             "Rapporte assez d'éclats d'éther pour reconstituer les réserves de guerre.",
             "Przynieś dość odłamków eteru, by uzupełnić zapasy wojenne.");
        Add7("Elite Hunt", "Elite Hunt", "Полювання на еліту", "Охота на элиту", "Caza de élite", "Elite-Jagd", "Chasse à l'élite", "Polowanie na elitę");
        Add7("An iron-marked captain leads the next patrol. End him and his honor guard.",
             "An iron-marked captain leads the next patrol. End him and his honor guard.",
             "Наступний патруль веде капітан із залізним тавром. Прикінчи його та його почесну варту.",
             "Следующий патруль ведёт капитан с железным клеймом. Прикончи его и его почётную стражу.",
             "Un capitán marcado con hierro dirige la próxima patrulla. Acaba con él y su guardia de honor.",
             "Ein eisengezeichneter Hauptmann führt die nächste Patrouille. Beende ihn und seine Ehrengarde.",
             "Un capitaine marqué au fer mène la prochaine patrouille. Achève-le, lui et sa garde d'honneur.",
             "Następny patrol prowadzi kapitan z żelaznym piętnem. Skończ z nim i jego gwardią honorową.");
        Add7("Mountain Vigil", "Mountain Vigil", "Гірська варта", "Горный дозор", "Vigilia de la montaña", "Bergwache", "Vigie de la montagne", "Górska straż");
        Add7("Keep the high pass watched. If you fall, the eastern villages fall with you.",
             "Keep the high pass watched. If you fall, the eastern villages fall with you.",
             "Стеж за високим перевалом. Якщо ти впадеш — східні села впадуть із тобою.",
             "Следи за высоким перевалом. Если падёшь — восточные деревни падут с тобой.",
             "Vigila el paso alto. Si caes, los pueblos del este caen contigo.",
             "Bewache den hohen Pass. Fällst du, fallen die östlichen Dörfer mit dir.",
             "Surveille le haut col. Si tu tombes, les villages de l'est tombent avec toi.",
             "Pilnuj wysokiej przełęczy. Jeśli padniesz, wschodnie wioski padną z tobą.");
        Add7("Crystal Rush", "Crystal Rush", "Кристальна гарячка", "Кристальная лихорадка", "Fiebre del cristal", "Kristallrausch", "Ruée du cristal", "Gorączka kryształu");
        Add7("The aetherwells are bleeding. Reap what they leak before the corruption seals them.",
             "The aetherwells are bleeding. Reap what they leak before the corruption seals them.",
             "Ефірні джерела кровоточать. Збери те, що вони точать, поки скверна їх не запечатала.",
             "Эфирные источники кровоточат. Собери то, что они точат, пока скверна их не запечатала.",
             "Los pozos de éter sangran. Cosecha lo que rezuman antes de que la corrupción los selle.",
             "Die Ätherquellen bluten. Ernte, was sie lecken, bevor die Verderbnis sie versiegelt.",
             "Les puits d'éther saignent. Récolte ce qu'ils suintent avant que la corruption ne les scelle.",
             "Źródła eteru krwawią. Zbierz to, co sączą, nim zepsucie je zapieczętuje.");
        Add7("Highland Purge", "Highland Purge", "Чистка нагір'я", "Зачистка нагорья", "Purga de las tierras altas", "Hochland-Säuberung", "Purge des hautes terres", "Czystka wyżyn");
        Add7("Burn the hillside clean. Every skeleton, every wraith, every chained thing.",
             "Burn the hillside clean. Every skeleton, every wraith, every chained thing.",
             "Випали схил дочиста. Кожен скелет, кожен привид, кожну ланцюгову тварюку.",
             "Выжги склон дочиста. Каждый скелет, каждый призрак, каждую цепную тварь.",
             "Quema la ladera hasta dejarla limpia. Cada esqueleto, cada espectro, cada cosa encadenada.",
             "Brenn den Hang sauber. Jedes Skelett, jeden Geist, jedes angekettete Ding.",
             "Brûle le versant à blanc. Chaque squelette, chaque spectre, chaque chose enchaînée.",
             "Wypal zbocze do czysta. Każdy szkielet, każdą zjawę, każde skute stworzenie.");
        Add7("Engineering Mastery", "Engineering Mastery", "Майстерність будівництва", "Мастерство строительства", "Maestría en ingeniería", "Meisterhafte Baukunst", "Maîtrise de la construction", "Mistrzostwo inżynierii");
        Add7("Two more structures, and the camp will hold a winter.",
             "Two more structures, and the camp will hold a winter.",
             "Ще дві будівлі — і табір перезимує.",
             "Ещё две постройки — и лагерь переживёт зиму.",
             "Dos estructuras más, y el campamento resistirá un invierno.",
             "Zwei weitere Bauten, und das Lager übersteht einen Winter.",
             "Deux structures de plus, et le camp tiendra un hiver.",
             "Jeszcze dwie budowle, a obóz przetrwa zimę.");
        Add7("Frontline Trench", "Frontline Trench", "Окоп на передовій", "Окоп на передовой", "Trinchera del frente", "Frontgraben", "Tranchée de front", "Okop na froncie");
        Add7("Four minutes alone against everything in the wood. The wall comes after.",
             "Four minutes alone against everything in the wood. The wall comes after.",
             "Чотири хвилини сам проти всього, що є в лісі. Стіна — потім.",
             "Четыре минуты в одиночку против всего, что есть в лесу. Стена — потом.",
             "Cuatro minutos solo contra todo lo que hay en el bosque. El muro viene después.",
             "Vier Minuten allein gegen alles im Wald. Die Mauer kommt danach.",
             "Quatre minutes seul contre tout ce qui rôde dans le bois. Le mur viendra ensuite.",
             "Cztery minuty sam przeciw wszystkiemu w lesie. Mur potem.");
        Add7("Bone Tide Eternal", "Bone Tide Eternal", "Вічний кістяний приплив", "Вечный костяной прилив", "Marea de huesos eterna", "Ewige Knochenflut", "Marée d'os éternelle", "Wieczny kościany przypływ");
        Add7("Wave after wave, until the dawn breaks them. None pass the line.",
             "Wave after wave, until the dawn breaks them. None pass the line.",
             "Хвиля за хвилею, доки світанок їх не зламає. Ніхто не пройде лінію.",
             "Волна за волной, пока рассвет их не сломит. Никто не пройдёт линию.",
             "Oleada tras oleada, hasta que el alba las quiebre. Ninguna cruza la línea.",
             "Welle um Welle, bis der Morgen sie bricht. Keiner passiert die Linie.",
             "Vague après vague, jusqu'à ce que l'aube les brise. Nul ne franchit la ligne.",
             "Fala za falą, aż świt je złamie. Nikt nie przejdzie linii.");
        Add7("Aether Motherlode", "Aether Motherlode", "Багата ефірна жила", "Материнская жила эфира", "Filón madre de éter", "Äther-Mutterader", "Filon-mère d'éther", "Macierzysta żyła eteru");
        Add7("A motherlode under the chapel. Strip it bare before the wardens wake.",
             "A motherlode under the chapel. Strip it bare before the wardens wake.",
             "Багатюща жила під каплицею. Обдери її до дна, поки не прокинулися вартові.",
             "Богатая жила под часовней. Обдери её до дна, пока не проснулись стражи.",
             "Un filón enorme bajo la capilla. Despójalo por completo antes de que despierten los guardianes.",
             "Eine Mutterader unter der Kapelle. Räum sie leer, bevor die Wächter erwachen.",
             "Un filon-mère sous la chapelle. Dépouille-le entièrement avant le réveil des gardiens.",
             "Bogate złoże pod kaplicą. Ogołoć je do dna, nim obudzą się strażnicy.");
        Add7("The Long Night", "The Long Night", "Довга ніч", "Долгая ночь", "La larga noche", "Die lange Nacht", "La longue nuit", "Długa noc");
        Add7("Six minutes between you and Aethelgard's mercy. Stand.",
             "Six minutes between you and Aethelgard's mercy. Stand.",
             "Шість хвилин між тобою і милістю Етельгарду. Вистій.",
             "Шесть минут между тобой и милостью Этельгарда. Устой.",
             "Seis minutos entre tú y la clemencia de Aethelgard. Resiste.",
             "Sechs Minuten zwischen dir und Aethelgards Gnade. Halte stand.",
             "Six minutes entre toi et la clémence d'Aethelgard. Tiens bon.",
             "Sześć minut między tobą a łaską Aethelgardu. Wytrwaj.");
        Add7("Captain Hunt", "Captain Hunt", "Полювання на капітанів", "Охота на капитанов", "Caza de capitanes", "Hauptmann-Jagd", "Chasse aux capitaines", "Polowanie na kapitanów");
        Add7("Five captains in the field tonight. Bring back proof of all five.",
             "Five captains in the field tonight. Bring back proof of all five.",
             "Сьогодні в полі п'ятеро капітанів. Принеси доказ усіх п'ятьох.",
             "Сегодня в поле пять капитанов. Принеси доказательство всех пятерых.",
             "Cinco capitanes en el campo esta noche. Trae prueba de los cinco.",
             "Fünf Hauptleute heute Nacht im Feld. Bring den Beweis für alle fünf.",
             "Cinq capitaines sur le terrain cette nuit. Rapporte la preuve des cinq.",
             "Pięciu kapitanów w polu tej nocy. Przynieś dowód całej piątki.");
        Add7("Master Architect", "Master Architect", "Головний зодчий", "Главный зодчий", "Arquitecto maestro", "Baumeister", "Maître architecte", "Mistrz budowniczy");
        Add7("Three pillars. Stone, wood, and patience. The camp must endure.",
             "Three pillars. Stone, wood, and patience. The camp must endure.",
             "Три стовпи. Камінь, дерево і терпіння. Табір мусить вистояти.",
             "Три столпа. Камень, дерево и терпение. Лагерь должен выстоять.",
             "Tres pilares. Piedra, madera y paciencia. El campamento debe perdurar.",
             "Drei Säulen. Stein, Holz und Geduld. Das Lager muss bestehen.",
             "Trois piliers. Pierre, bois et patience. Le camp doit tenir.",
             "Trzy filary. Kamień, drewno i cierpliwość. Obóz musi przetrwać.");
        Add7("Final Stand", "Final Stand", "Останній рубіж", "Последний рубеж", "Última resistencia", "Letztes Gefecht", "Dernier combat", "Ostatni bastion");
        Add7("The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.",
             "The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.",
             "Останній контракт на дошці. Тримай стіну до світанкових дзвонів. А тоді живи, якщо зможеш.",
             "Последний контракт на доске. Держи стену до рассветных колоколов. А потом живи, если сможешь.",
             "El último contrato del tablón. Aguanta el muro hasta las campanas del alba. Luego vive, si puedes.",
             "Der letzte Auftrag am Brett. Halte die Mauer bis zu den Glocken der Morgendämmerung. Dann lebe, wenn du kannst.",
             "Le dernier contrat du tableau. Tiens le mur jusqu'aux cloches de l'aube. Puis vis, si tu le peux.",
             "Ostatni kontrakt na tablicy. Utrzymaj mur do dzwonów świtu. A potem żyj, jeśli zdołasz.");
    }

    // Scout's Lodge + Barracks descriptions and per-level feature lines live
    // INLINE in CampScene (not in the Buildings prefabs), self-keyed via Tr, so
    // they showed in English in every language until now.
    private static void SeedCampSceneBuildingText()
    {
        // ── Scout's Lodge ──
        Add7("Elias's quarters and cartography workshop. Upgrading it provides him with better tools to chart dangerous territories.",
             "Elias's quarters and cartography workshop. Upgrading it provides him with better tools to chart dangerous territories.",
             "Покої Еліаса та картографічна майстерня. Покращення дає йому кращі інструменти, щоб наносити небезпечні території на карту.",
             "Покои Элиаса и картографическая мастерская. Улучшение даёт ему лучшие инструменты для картографирования опасных территорий.",
             "Los aposentos de Elias y su taller de cartografía. Mejorarlo le da mejores herramientas para cartografiar territorios peligrosos.",
             "Elias' Gemächer und Kartografie-Werkstatt. Ein Ausbau gibt ihm bessere Werkzeuge, um gefährliche Gebiete zu kartieren.",
             "Les quartiers d'Elias et son atelier de cartographie. L'améliorer lui donne de meilleurs outils pour cartographier les territoires dangereux.",
             "Kwatery Eliasa i pracownia kartograficzna. Ulepszenie daje mu lepsze narzędzia do nanoszenia niebezpiecznych terenów na mapę.");
        Add7("Unlocks Map Table (8 Regions)",
             "Unlocks Map Table (8 Regions)",
             "Відкриває Карту (8 регіонів)",
             "Открывает Карту (8 регионов)",
             "Desbloquea la Mesa de Mapas (8 regiones)",
             "Schaltet den Kartentisch frei (8 Regionen)",
             "Débloque la Table des cartes (8 régions)",
             "Odblokowuje Stół map (8 regionów)");
        Add7("Unlocks next 8 regions (16 Regions)",
             "Unlocks next 8 regions (16 Regions)",
             "Відкриває наступні 8 регіонів (16 регіонів)",
             "Открывает следующие 8 регионов (16 регионов)",
             "Desbloquea 8 regiones más (16 regiones)",
             "Schaltet 8 weitere Regionen frei (16 Regionen)",
             "Débloque 8 régions de plus (16 régions)",
             "Odblokowuje kolejne 8 regionów (16 regionów)");
        Add7("Unlocks Winter Map (24 Regions)",
             "Unlocks Winter Map (24 Regions)",
             "Відкриває Зимову мапу (24 регіони)",
             "Открывает Зимнюю карту (24 региона)",
             "Desbloquea el Mapa de Invierno (24 regiones)",
             "Schaltet die Winterkarte frei (24 Regionen)",
             "Débloque la Carte d'hiver (24 régions)",
             "Odblokowuje Zimową mapę (24 regiony)");

        // ── Building names (title is Tr(buildingName).ToUpper()). FORGE / CABIN /
        //    HUT / VAULT were registered elsewhere; these two were not. ──
        Add7("SCOUT'S LODGE", "SCOUT'S LODGE", "ХИЖА РОЗВІДНИКА", "ХИЖИНА РАЗВЕДЧИКА",
             "CABAÑA DEL EXPLORADOR", "SPÄHERHÜTTE", "CABANE DE L'ÉCLAIREUR", "CHATA ZWIADOWCY");
        Add7("Barracks", "Barracks", "Казарма", "Казарма", "Cuartel", "Kaserne", "Caserne", "Koszary");

        // ── Barracks ──
        Add7("A barracks trains and dispatches mercenary companies to distant regions.",
             "A barracks trains and dispatches mercenary companies to distant regions.",
             "Казарма тренує та відправляє загони найманців у далекі регіони.",
             "Казарма обучает и отправляет отряды наёмников в дальние регионы.",
             "El cuartel entrena y despacha compañías de mercenarios a regiones lejanas.",
             "Die Kaserne bildet Söldnertruppen aus und entsendet sie in ferne Regionen.",
             "La caserne entraîne et envoie des compagnies de mercenaires vers des régions lointaines.",
             "Koszary szkolą i wysyłają kompanie najemników do odległych regionów.");
        Add7("Basic Levy — Militia only",
             "Basic Levy — Militia only",
             "Базовий призов — лише Ополчення",
             "Базовый призыв — только Ополчение",
             "Leva básica — solo Milicia",
             "Grundaushebung — nur Miliz",
             "Levée de base — Milice uniquement",
             "Podstawowy zaciąg — tylko Milicja");
        Add7("Unlocks Ranger recruits",
             "Unlocks Ranger recruits",
             "Відкриває найм Рейнджерів",
             "Открывает наём Рейнджеров",
             "Desbloquea reclutas Montaraces",
             "Schaltet Waldläufer-Rekruten frei",
             "Débloque les recrues Rôdeurs",
             "Odblokowuje rekrutów Łowców");
        Add7("Unlocks Knight recruits",
             "Unlocks Knight recruits",
             "Відкриває найм Лицарів",
             "Открывает наём Рыцарей",
             "Desbloquea reclutas Caballeros",
             "Schaltet Ritter-Rekruten frei",
             "Débloque les recrues Chevaliers",
             "Odblokowuje rekrutów Rycerzy");
        Add7("+Army cap, Ambush & Siege tactics",
             "+Army cap, Ambush & Siege tactics",
             "+Ліміт армії, тактики Засідка та Облога",
             "+Лимит армии, тактики Засада и Осада",
             "+Límite de ejército, tácticas Emboscada y Asedio",
             "+Armeelimit, Hinterhalt- & Belagerungstaktiken",
             "+Limite d'armée, tactiques Embuscade et Siège",
             "+Limit armii, taktyki Zasadzka i Oblężenie");
        Add7("Max army cap, +30% march speed",
             "Max army cap, +30% march speed",
             "Макс. ліміт армії, +30% швидкості маршу",
             "Макс. лимит армии, +30% скорости марша",
             "Límite máx. de ejército, +30% velocidad de marcha",
             "Max. Armeelimit, +30% Marschtempo",
             "Limite d'armée max, +30% vitesse de marche",
             "Maks. limit armii, +30% szybkości marszu");
    }

    // RU/ES/DE/FR/PL for the 15 in-run level-up cards (name + flavour + stat
    // line each). They were registered EN+UK only, so the other languages showed
    // the cards in English. Keys are the exact English strings from
    // LevelUpManager (self-keyed via Tr).
    private static void SeedLevelUpFiveLang()
    {
        // ── Names ──
        Add5("Vitality Reserves", "Резервы жизненных сил", "Reservas de vitalidad", "Vitalitätsreserven", "Réserves de vitalité", "Rezerwy witalności");
        Add5("Vanguard March", "Марш авангарда", "Marcha de vanguardia", "Vorhut-Marsch", "Marche d'avant-garde", "Marsz awangardy");
        Add5("Siege Might", "Осадная мощь", "Poder de asedio", "Belagerungswucht", "Puissance de siège", "Potęga oblężnicza");
        Add5("Crystal Lure", "Кристальная приманка", "Señuelo de cristal", "Kristallköder", "Appât de cristal", "Kryształowa przynęta");
        Add5("Whetstone Rhythm", "Ритм точила", "Ritmo de la piedra de afilar", "Wetzstein-Rhythmus", "Rythme de la meule", "Rytm osełki");
        Add5("Aethelgard Plate", "Латы Этельгарда", "Coraza de Aethelgard", "Aethelgard-Panzer", "Cuirasse d'Aethelgard", "Pancerz Aethelgardu");
        Add5("Field Medicine", "Полевая медицина", "Medicina de campaña", "Feldmedizin", "Médecine de campagne", "Medycyna polowa");
        Add5("Keen Eye", "Острый глаз", "Ojo agudo", "Scharfes Auge", "Œil aiguisé", "Bystre oko");
        Add5("Executioner's Edge", "Клинок палача", "Filo del verdugo", "Klinge des Henkers", "Tranchant du bourreau", "Ostrze kata");
        Add5("Bloodbound Pact", "Кровавый пакт", "Pacto de sangre", "Blutbund", "Pacte de sang", "Pakt krwi");
        Add5("Wind-Touched", "Тронутый ветром", "Tocado por el viento", "Windberührt", "Touché par le vent", "Muśnięty wiatrem");
        Add5("Reaver's Reward", "Награда налётчика", "Recompensa del asaltante", "Lohn des Räubers", "Récompense du pillard", "Nagroda grabieżcy");
        Add5("Wardbreaker Sigil", "Печать разрушителя оберегов", "Sello rompeguardas", "Bannbrecher-Siegel", "Sceau brise-garde", "Pieczęć łamacza osłon");
        Add5("Soulreader", "Чтец душ", "Lector de almas", "Seelenleser", "Liseur d'âmes", "Czytający dusze");
        Add5("Hoarder's Gaze", "Взор скопидома", "Mirada del avaro", "Blick des Hamsterers", "Regard de l'avare", "Spojrzenie skąpca");

        // ── Flavour descriptions ──
        Add5("Forged sinew. Each layer means another swing you outlast.",
             "Закалённые жилы. Каждый слой — ещё один удар, который ты переживёшь.",
             "Tendones forjados. Cada capa es otro golpe que sobrevives.",
             "Geschmiedete Sehnen. Jede Schicht ist ein weiterer Schlag, den du überstehst.",
             "Tendons forgés. Chaque couche est un coup de plus que tu encaisses.",
             "Zahartowane ścięgna. Każda warstwa to kolejny cios, który przetrwasz.");
        Add5("Lighter step, longer stride. The blade always arrives first.",
             "Легче поступь, шире шаг. Клинок всегда приходит первым.",
             "Paso más ligero, zancada más larga. La hoja siempre llega primero.",
             "Leichterer Tritt, größere Schrittweite. Die Klinge kommt immer zuerst.",
             "Pas plus léger, foulée plus longue. La lame arrive toujours en premier.",
             "Lżejsza stopa, dłuższy krok. Ostrze zawsze przybywa pierwsze.");
        Add5("The hammer drinks deeper. Bones break at half the effort.",
             "Молот пьёт глубже. Кости ломаются вдвое легче.",
             "El martillo bebe más hondo. Los huesos se rompen con la mitad de esfuerzo.",
             "Der Hammer trinkt tiefer. Knochen brechen mit halber Mühe.",
             "Le marteau boit plus profond. Les os cèdent pour moitié moins d'effort.",
             "Młot pije głębiej. Kości pękają przy połowie wysiłku.");
        Add5("Aether shards leap toward you from farther afield.",
             "Осколки эфира летят к тебе с большего расстояния.",
             "Los fragmentos de éter saltan hacia ti desde más lejos.",
             "Äthersplitter springen aus größerer Entfernung zu dir.",
             "Les éclats d'éther bondissent vers toi de plus loin.",
             "Odłamki eteru skaczą ku tobie z większej odległości.");
        Add5("The swing-arc tightens. More strikes per breath.",
             "Дуга удара сжимается. Больше ударов на вдох.",
             "El arco del golpe se estrecha. Más golpes por aliento.",
             "Der Schwungbogen wird enger. Mehr Schläge pro Atemzug.",
             "L'arc du coup se resserre. Plus de frappes par souffle.",
             "Łuk zamachu się zacieśnia. Więcej ciosów na oddech.");
        Add5("Damp the next blow with old steel and older oaths.",
             "Смягчи следующий удар старой сталью и ещё более старыми клятвами.",
             "Amortigua el próximo golpe con acero viejo y juramentos aún más viejos.",
             "Dämpfe den nächsten Schlag mit altem Stahl und älteren Schwüren.",
             "Amortis le prochain coup avec de l'acier ancien et des serments plus anciens.",
             "Stłum następny cios starą stalą i jeszcze starszymi przysięgami.");
        Add5("Slow knit, but knit it does. Health returns with every footfall.",
             "Медленно, но затягивается. Здоровье возвращается с каждым шагом.",
             "Cierra despacio, pero cierra. La salud vuelve con cada paso.",
             "Langsam, aber es heilt. Gesundheit kehrt mit jedem Schritt zurück.",
             "Lente, mais la plaie se referme. La santé revient à chaque pas.",
             "Powoli, ale się zrasta. Zdrowie wraca z każdym krokiem.");
        Add5("You read where bone is brittle. Strikes find the weak point oftener.",
             "Ты видишь, где кость хрупка. Удары чаще находят слабое место.",
             "Lees dónde el hueso es frágil. Los golpes hallan el punto débil más a menudo.",
             "Du erkennst, wo Knochen spröde sind. Schläge finden die Schwachstelle öfter.",
             "Tu lis où l'os est fragile. Les coups trouvent plus souvent le point faible.",
             "Widzisz, gdzie kość jest krucha. Ciosy częściej trafiają w słaby punkt.");
        Add5("When the blade bites true, it bites deeper.",
             "Когда клинок бьёт точно, он бьёт глубже.",
             "Cuando la hoja muerde certera, muerde más hondo.",
             "Wenn die Klinge richtig trifft, trifft sie tiefer.",
             "Quand la lame mord juste, elle mord plus profond.",
             "Gdy ostrze tnie celnie, tnie głębiej.");
        Add5("Every wound you deliver feeds you back a sip.",
             "Каждая нанесённая рана возвращает тебе глоток.",
             "Cada herida que infliges te devuelve un sorbo.",
             "Jede Wunde, die du zufügst, gibt dir einen Schluck zurück.",
             "Chaque blessure que tu infliges te rend une gorgée.",
             "Każda zadana rana zwraca ci łyk.");
        Add5("The air parts before you. Some blows pass through nothing.",
             "Воздух расступается перед тобой. Некоторые удары бьют в пустоту.",
             "El aire se abre ante ti. Algunos golpes no dan en nada.",
             "Die Luft teilt sich vor dir. Manche Schläge treffen ins Leere.",
             "L'air s'écarte devant toi. Certains coups ne frappent que le vide.",
             "Powietrze rozstępuje się przed tobą. Niektóre ciosy trafiają w pustkę.");
        Add5("Each kill stitches another scar shut.",
             "Каждое убийство затягивает ещё один шрам.",
             "Cada muerte cierra otra cicatriz.",
             "Jede Tötung vernäht eine weitere Narbe.",
             "Chaque mise à mort referme une cicatrice de plus.",
             "Każde zabójstwo zaszywa kolejną bliznę.");
        Add5("Those who strike you bleed for the privilege.",
             "Те, кто бьёт тебя, платят за это кровью.",
             "Quienes te golpean sangran por el privilegio.",
             "Wer dich schlägt, blutet für das Privileg.",
             "Ceux qui te frappent saignent pour ce privilège.",
             "Ci, którzy cię uderzają, krwawią za ten przywilej.");
        Add5("You hear the song each fallen soul carries. Learn faster.",
             "Ты слышишь песню каждой павшей души. Учишься быстрее.",
             "Oyes la canción que porta cada alma caída. Aprendes más rápido.",
             "Du hörst das Lied jeder gefallenen Seele. Lerne schneller.",
             "Tu entends le chant que porte chaque âme tombée. Apprends plus vite.",
             "Słyszysz pieśń każdej poległej duszy. Uczysz się szybciej.");
        Add5("Aether shards spill heavier where you walk.",
             "Осколки эфира сыплются щедрее там, где ты идёшь.",
             "Los fragmentos de éter caen más abundantes por donde caminas.",
             "Äthersplitter fallen reichlicher, wo du gehst.",
             "Les éclats d'éther se répandent plus abondamment sur tes pas.",
             "Odłamki eteru sypią się obficiej tam, gdzie stąpasz.");

        // ── Stat lines ──
        Add5("+10 Max HP", "+10 макс. HP", "+10 HP máx", "+10 max. LP", "+10 PV max", "+10 maks. HP");
        Add5("+0.5 Speed", "+0.5 скорости", "+0.5 velocidad", "+0.5 Tempo", "+0.5 vitesse", "+0.5 prędkości");
        Add5("+5 Damage", "+5 урона", "+5 daño", "+5 Schaden", "+5 dégâts", "+5 obrażeń");
        Add5("+0.5 Pickup Range", "+0.5 радиуса подбора", "+0.5 rango de recogida", "+0.5 Aufsammelreichweite", "+0.5 portée de ramassage", "+0.5 zasięgu zbierania");
        Add5("+15 Atk Speed", "+15 скорости атаки", "+15 vel. de ataque", "+15 Angriffstempo", "+15 vitesse d'attaque", "+15 szybkości ataku");
        Add5("+5% Damage Resist", "+5% сопротивления урону", "+5% resist. al daño", "+5% Schadensresistenz", "+5% résist. aux dégâts", "+5% odporności na obrażenia");
        Add5("+0.3 HP/sec", "+0.3 HP/сек", "+0.3 HP/seg", "+0.3 LP/Sek", "+0.3 PV/s", "+0.3 HP/s");
        Add5("+5% Crit Chance", "+5% шанс крита", "+5% prob. crítico", "+5% Kritchance", "+5% chance de crit", "+5% szansy kryt.");
        Add5("+25% Crit Damage", "+25% крит. урона", "+25% daño crítico", "+25% Kritschaden", "+25% dégâts crit.", "+25% obrażeń kryt.");
        Add5("+5% Lifesteal", "+5% вампиризма", "+5% robo de vida", "+5% Lebensraub", "+5% vol de vie", "+5% kradzieży życia");
        Add5("+5% Dodge", "+5% уклонения", "+5% evasión", "+5% Ausweichen", "+5% esquive", "+5% uniku");
        Add5("+3 HP per Kill", "+3 HP за убийство", "+3 HP por muerte", "+3 LP pro Kill", "+3 PV par kill", "+3 HP za zabójstwo");
        Add5("+15% Thorns", "+15% шипов", "+15% espinas", "+15% Dornen", "+15% épines", "+15% kolców");
        Add5("+15% XP Gain", "+15% к опыту", "+15% de XP", "+15% EP-Gewinn", "+15% d'XP", "+15% XP");
        Add5("+20% Diamond Gain", "+20% к алмазам", "+20% de diamantes", "+20% Diamanten", "+20% de diamants", "+20% diamentów");
    }

    // === 5-language supplement (RU/ES/DE/FR/PL) for keys originally
    // registered with Add() or AddSelf() (EN+UK only).
    //
    // Batch 1 — Core UI + Menu chrome + Pause + Confirm dialogs.
    // These are the highest-visibility strings a language-switching
    // player sees first.
    private static void SeedFiveLangSupplements()
    {
        // --- Core UI ---
        Add5("UI_SAVE_AND_CLOSE",  "СОХРАНИТЬ И ЗАКРЫТЬ", "GUARDAR Y CERRAR",   "SPEICHERN & SCHLIESSEN", "SAUVEGARDER & FERMER", "ZAPISZ I ZAMKNIJ");
        Add5("UI_CLOSE",           "ЗАКРЫТЬ",            "CERRAR",             "SCHLIESSEN",             "FERMER",               "ZAMKNIJ");
        Add5("UI_CONFIRM",         "ПОДТВЕРДИТЬ",        "CONFIRMAR",          "BESTÄTIGEN",             "CONFIRMER",            "POTWIERDŹ");
        Add5("UI_CANCEL",          "ОТМЕНА",             "CANCELAR",           "ABBRECHEN",              "ANNULER",              "ANULUJ");
        Add5("UI_RESUME",          "ПРОДОЛЖИТЬ",         "REANUDAR",           "FORTSETZEN",             "REPRENDRE",            "WZNÓW");
        Add5("UI_QUIT_TO_CAMP",    "ВЫЙТИ В ЛАГЕРЬ",     "SALIR AL CAMPAMENTO","INS LAGER",              "RETOUR AU CAMP",       "DO OBOZU");

        // --- Menu buttons (also caught by AutoLocalizeScene walker) ---
        Add5("Continue",           "Продолжить",     "Continuar",  "Fortsetzen",  "Continuer", "Kontynuuj");
        Add5("Achievements",       "Достижения",     "Logros",     "Erfolge",     "Succès",    "Osiągnięcia");
        Add5("Settings",           "Настройки",      "Ajustes",    "Einstellungen","Paramètres","Ustawienia");
        Add5("Quit",               "Выход",          "Salir",      "Beenden",     "Quitter",   "Wyjdź");
        // Uppercase / lowercase variants — some scenes author button
        // labels in ALL CAPS; register both so the walker's HasKey
        // check hits regardless of the exact case in the prefab.
        AddSelf("SETTINGS",        "НАЛАШТУВАННЯ");
        Add5("SETTINGS",           "НАСТРОЙКИ",      "AJUSTES",    "EINSTELLUNGEN","PARAMÈTRES","USTAWIENIA");
        AddSelf("QUIT",            "ВИЙТИ");
        Add5("QUIT",               "ВЫХОД",          "SALIR",      "BEENDEN",     "QUITTER",   "WYJDŹ");
        AddSelf("ACHIEVEMENTS",    "ДОСЯГНЕННЯ");
        Add5("ACHIEVEMENTS",       "ДОСТИЖЕНИЯ",     "LOGROS",     "ERFOLGE",     "SUCCÈS",    "OSIĄGNIĘCIA");
        AddSelf("CONTINUE",        "ПРОДОВЖИТИ");
        Add5("CONTINUE",           "ПРОДОЛЖИТЬ",     "CONTINUAR",  "FORTSETZEN",  "CONTINUER", "KONTYNUUJ");
        AddSelf("PLAY",            "ГРАТИ");
        Add5("PLAY",               "ИГРАТЬ",         "JUGAR",      "SPIELEN",     "JOUER",     "GRAJ");
        AddSelf("NEW GAME",        "НОВА ГРА");
        Add5("NEW GAME",           "НОВАЯ ИГРА",     "NUEVA PARTIDA","NEUES SPIEL","NOUVELLE PARTIE","NOWA GRA");
        AddSelf("CREDITS",         "АВТОРИ");
        Add5("CREDITS",            "АВТОРЫ",         "CRÉDITOS",   "MITWIRKENDE", "CRÉDITS",   "TWÓRCY");
        Add5("Retry",              "Заново",         "Reintentar", "Erneut versuchen", "Réessayer", "Spróbuj ponownie");
        Add5("Return to Camp",     "В лагерь",       "Al campamento","Ins Lager", "Au camp",   "Do obozu");
        Add5("Return to Menu",     "В меню",         "Al menú",    "Zum Menü",    "Au menu",   "Do menu");
        Add5("Main Menu",          "Главное меню",   "Menú principal","Hauptmenü","Menu principal","Menu główne");
        Add5("Play",               "Играть",         "Jugar",      "Spielen",     "Jouer",     "Graj");
        Add5("Start",              "Начать",         "Empezar",    "Starten",     "Commencer", "Start");
        Add5("Close",              "Закрыть",        "Cerrar",     "Schließen",   "Fermer",    "Zamknij");
        Add5("Confirm",            "Подтвердить",    "Confirmar",  "Bestätigen",  "Confirmer", "Potwierdź");
        Add5("Yes",                "Да",             "Sí",         "Ja",          "Oui",       "Tak");
        Add5("No",                 "Нет",            "No",         "Nein",        "Non",       "Nie");
        Add5("Back",               "Назад",          "Atrás",      "Zurück",      "Retour",    "Wstecz");
        Add5("Next",               "Далее",          "Siguiente",  "Weiter",      "Suivant",   "Dalej");
        Add5("Accept",             "Принять",        "Aceptar",    "Annehmen",    "Accepter",  "Przyjmij");
        Add5("Decline",            "Отклонить",      "Rechazar",   "Ablehnen",    "Refuser",   "Odrzuć");
        Add5("Skip",               "Пропустить",     "Saltar",     "Überspringen","Passer",    "Pomiń");

        // --- Pause + Restart Run + Quit to Desktop confirmation ---
        Add5("Restart Run",        "Начать заново",  "Reiniciar intento","Lauf neu starten","Recommencer","Zacznij od nowa");
        Add5("Quit to Desktop",    "Выйти на рабочий стол","Salir al escritorio","Spiel beenden","Quitter le jeu","Wyjdź do systemu");
        Add5("Really quit to desktop?","Точно выйти?","¿Salir de verdad?","Wirklich beenden?","Vraiment quitter ?","Na pewno wyjść?");
        Add5("Give Up",            "Сдаться",        "Rendirse",   "Aufgeben",    "Abandonner","Poddaj się");
        Add5("Back to Menu",       "В главное меню", "Volver al menú","Zum Hauptmenü","Menu principal","Menu główne");
        Add5("Are you sure?",      "Ты уверен?",     "¿Estás seguro?","Bist du sicher?","Es-tu sûr ?","Na pewno?");
        Add5("MENU_CONFIRM_QUIT",  "Выйти из игры?","¿Salir del juego?","Spiel beenden?","Quitter le jeu ?","Wyjść z gry?");

        // --- Batch 2: HUD chrome, camp building UI, mission labels ---
        Add5("CAMP STASH",         "ЗАПАСЫ ЛАГЕРЯ", "ALMACÉN DEL CAMPAMENTO", "LAGERVORRAT",  "RÉSERVE DU CAMP", "ZAPASY OBOZU");
        Add5("BACKPACK",           "РЮКЗАК",       "MOCHILA",          "RUCKSACK",           "SAC À DOS",       "PLECAK");
        Add5("CONQUER REWARDS",    "НАГРАДЫ ЗА ЗАХВАТ","RECOMPENSAS DE CONQUISTA","EROBERUNGSBELOHNUNGEN","RÉCOMPENSES DE CONQUÊTE","NAGRODY ZA PODBÓJ");
        Add5("EMBARK ON JOURNEY",  "ОТПРАВИТЬСЯ",  "PARTIR",            "AUFBRECHEN",         "PARTIR",           "WYRUSZAJ");
        Add5("Take Mission",       "Взять миссию", "Aceptar misión",    "Mission annehmen",   "Prendre la mission","Podejmij misję");
        Add5("TAKE MISSION",       "ВЗЯТЬ МИССИЮ", "TOMAR MISIÓN",     "MISSION ANNEHMEN",   "PRENDRE LA MISSION","PODEJMIJ MISJĘ");
        Add5("Hold the Line",      "Держать оборону",  "Mantener la línea",   "Die Linie halten", "Tenir la ligne",    "Utrzymać linię");
        Add5("Rewards:",           "Награды:",     "Recompensas:",      "Belohnungen:",       "Récompenses :",     "Nagrody:");

        // Camp Building panel labels
        Add5("CB_UNBUILT_LABEL",   "(Не построено)","(Sin construir)",  "(Nicht gebaut)",     "(Non construit)",   "(Nie zbudowano)");
        Add5("CB_LEVEL_LABEL",     "(Уровень {0})", "(Nivel {0})",       "(Stufe {0})",        "(Niveau {0})",      "(Poziom {0})");
        Add5("CB_MAX_LEVEL",       "Максимальный уровень","Nivel máximo","Maximalstufe","Niveau maximum",  "Poziom maksymalny");
        Add5("CB_PRODUCTION_LABEL","Производство", "Producción",        "Produktion",         "Production",        "Produkcja");
        Add5("CB_FEATURE_LABEL",   "Особенность",  "Característica",    "Merkmal",            "Caractéristique",   "Cecha");
        Add5("CB_BUILD_TIME",      "Время: {0} с", "Tiempo: {0}s",      "Bauzeit: {0} s",     "Temps : {0}s",      "Czas: {0}s");
        Add5("CB_UPGRADE_TIME",    "Улучшение: {0} с","Mejora: {0}s",   "Aufwertung: {0} s",  "Amélioration : {0}s","Ulepszenie: {0}s");

        // Mission paper labels
        Add5("MISSION_DONE_TAG",   "ГОТОВО",       "HECHO",             "ERLEDIGT",           "FAIT",              "ZROBIONE");
        Add5("MISSION_TARGET_LABEL","Цель: {0}",   "Objetivo: {0}",     "Ziel: {0}",          "Objectif : {0}",    "Cel: {0}");
        Add5("MISSION_REWARDS_LABEL","Награды:",   "Recompensas:",      "Belohnungen:",       "Récompenses :",     "Nagrody:");
        Add5("MISSION_RES_WOOD",   "{0} дерева",   "{0} de madera",     "{0} Holz",           "{0} bois",          "{0} drewna");
        Add5("MISSION_RES_STONE",  "{0} камня",    "{0} de piedra",     "{0} Stein",          "{0} pierre",        "{0} kamienia");
        Add5("MISSION_RES_FOOD",   "{0} еды",      "{0} de comida",     "{0} Nahrung",        "{0} nourriture",    "{0} jedzenia");
        Add5("MISSION_RES_GEMS",   "{0} самоцветов","{0} de gemas",     "{0} Edelsteine",     "{0} gemmes",        "{0} klejnotów");

        // Shop tabs
        Add5("Sword",              "Меч",          "Espada",            "Schwert",            "Épée",              "Miecz");
        Add5("Axe",                "Топор",        "Hacha",             "Axt",                "Hache",             "Topór");
        Add5("Shield",             "Щит",          "Escudo",            "Schild",             "Bouclier",          "Tarcza");
        Add5("Helmet",             "Шлем",         "Casco",             "Helm",               "Casque",            "Hełm");
        Add5("Gloves",             "Перчатки",     "Guantes",           "Handschuhe",         "Gantelets",         "Rękawice");
        Add5("Legguards",          "Поножи",       "Grebas",            "Beinschienen",       "Jambières",         "Nagolenniki");
        Add5("BACK TO CATEGORIES", "К КАТЕГОРИЯМ", "A CATEGORÍAS",      "ZURÜCK ZU KATEGORIEN","AUX CATÉGORIES",   "DO KATEGORII");
        Add5("Purchase",           "Купить",       "Comprar",           "Kaufen",             "Acheter",           "Kup");
        Add5("Sell",               "Продать",      "Vender",            "Verkaufen",          "Vendre",            "Sprzedaj");
        Add5("Equip",              "Надеть",       "Equipar",           "Ausrüsten",          "Équiper",           "Załóż");
        Add5("Unequip",            "Снять",        "Quitar",            "Ablegen",            "Retirer",           "Zdejmij");
        Add5("Owned",              "В наличии",    "Poseído",           "Im Besitz",          "Possédé",           "Posiadane");
        Add5("New",                "Новое",        "Nuevo",             "Neu",                "Nouveau",           "Nowe");

        // Barracks tab strip + upgrade tier text
        Add5("UNITS",              "ЮНИТЫ",        "UNIDADES",          "EINHEITEN",          "UNITÉS",            "JEDNOSTKI");
        Add5("BARRACKS",           "КАЗАРМА",      "CUARTEL",           "KASERNE",            "CASERNE",           "KOSZARY");
        Add5("Upgrade UNITS",      "Улучшить ЮНИТОВ","Mejorar UNIDADES","EINHEITEN aufwerten","Améliorer UNITÉS", "Ulepsz JEDNOSTKI");
        Add5("Upgrade BARRACKS",   "Улучшить КАЗАРМУ","Mejorar CUARTEL","KASERNE aufwerten","Améliorer CASERNE",  "Ulepsz KOSZARY");
        Add5("Unlocks new recruit types","Открывает новые типы новобранцев","Desbloquea nuevos reclutas","Schaltet neue Rekrutentypen frei","Débloque de nouveaux types de recrues","Odblokowuje nowe typy rekrutów");

        // --- Batch 3: Level-up upgrade cards ---
        Add5("Vitality Reserves",     "Резервы жизненных сил",       "Reservas de vitalidad",    "Vitalitätsreserven",  "Réserves de vitalité",    "Rezerwy witalności");
        Add5("Forged sinew. Each layer means another swing you outlast.",
             "Закалённые жилы. Каждый слой — ещё один удар, который ты переживёшь.",
             "Tendones forjados. Cada capa es otro golpe que sobrevives.",
             "Geschmiedete Sehnen. Jede Schicht ist ein weiterer Schlag, den du überstehst.",
             "Tendons forgés. Chaque couche est un coup de plus que tu encaisses.",
             "Zahartowane ścięgna. Każda warstwa to kolejny cios, który przetrwasz.");
        Add5("+10 Max HP",            "+10 макс. HP",         "+10 HP máx",         "+10 max. LP",         "+10 PV max",           "+10 maks. HP");
        Add5("Vanguard March",        "Марш авангарда",       "Marcha de vanguardia","Vorhut-Marsch",       "Marche d'avant-garde", "Marsz awangardy");
        Add5("Lighter step, longer stride. The blade always arrives first.",
             "Легче поступь, шире шаг. Клинок всегда приходит первым.",
             "Paso más ligero, zancada más larga. La hoja siempre llega primero.",
             "Leichterer Tritt, größere Schrittweite. Die Klinge kommt immer zuerst.",
             "Pas plus léger, foulée plus longue. La lame arrive toujours en premier.",
             "Lżejsza stopa, dłuższy krok. Ostrze zawsze przybywa pierwsze.");
        Add5("+0.5 Speed",            "+0.5 скорости",        "+0.5 velocidad",      "+0.5 Tempo",          "+0.5 vitesse",         "+0.5 prędkości");
        Add5("Siege Might",           "Осадная мощь",         "Poder de asedio",     "Belagerungswucht",    "Puissance de siège",   "Potęga oblężnicza");
        Add5("The hammer drinks deeper. Bones break at half the effort.",
             "Молот пьёт глубже. Кости ломаются вдвое легче.",
             "El martillo bebe más hondo. Los huesos se rompen con la mitad de esfuerzo.",
             "Der Hammer trinkt tiefer. Knochen brechen mit halber Mühe.",
             "Le marteau boit plus profond. Les os cèdent pour moitié moins d'effort.",
             "Młot pije głębiej. Kości pękają przy połowie wysiłku.");
        Add5("+5 Damage",             "+5 урона",             "+5 daño",             "+5 Schaden",          "+5 dégâts",            "+5 obrażeń");
        Add5("Crystal Lure",          "Кристальная приманка", "Señuelo de cristal",  "Kristallköder",       "Appât de cristal",     "Kryształowa przynęta");
        Add5("Aether shards leap toward you from farther afield.",
             "Осколки эфира летят к тебе с большего расстояния.",
             "Los fragmentos de éter saltan hacia ti desde más lejos.",
             "Äthersplitter springen aus größerer Entfernung zu dir.",
             "Les éclats d'éther bondissent vers toi de plus loin.",
             "Odłamki eteru skaczą ku tobie z większej odległości.");
        Add5("+0.5 Pickup Range",     "+0.5 радиуса подбора", "+0.5 rango de recogida","+0.5 Aufsammelreichweite","+0.5 portée de ramassage","+0.5 zasięgu zbierania");
        Add5("Whetstone Rhythm",      "Ритм точила",          "Ritmo de la piedra de afilar","Wetzstein-Rhythmus","Rythme de la meule",   "Rytm osełki");
        Add5("The swing-arc tightens. More strikes per breath.",
             "Дуга удара сжимается. Больше ударов на вдох.",
             "El arco del golpe se estrecha. Más golpes por aliento.",
             "Der Schwungbogen wird enger. Mehr Schläge pro Atemzug.",
             "L'arc du coup se resserre. Plus de frappes par souffle.",
             "Łuk zamachu się zacieśnia. Więcej ciosów na oddech.");
        Add5("+15 Atk Speed",         "+15 скорости атаки",   "+15 vel. de ataque",     "+15 Angriffstempo",   "+15 vitesse d'attaque",     "+15 szybkości ataku");
        Add5("Aethelgard Plate",      "Латы Этельгарда",     "Coraza de Aethelgard", "Aethelgard-Panzer",   "Cuirasse d'Aethelgard",  "Pancerz Aethelgardu");
        Add5("Damp the next blow with old steel and older oaths.",
             "Смягчи следующий удар старой сталью и ещё более старыми клятвами.",
             "Amortigua el próximo golpe con acero viejo y juramentos aún más viejos.",
             "Dämpfe den nächsten Schlag mit altem Stahl und älteren Schwüren.",
             "Amortis le prochain coup avec de l'acier ancien et des serments plus anciens.",
             "Stłum następny cios starą stalą i jeszcze starszymi przysięgami.");
        Add5("+5% Damage Resist",     "+5% сопротивления урону","+5% resist. al daño",  "+5% Schadensresistenz","+5% résist. aux dégâts",  "+5% odporności na obrażenia");
        Add5("Field Medicine",        "Полевая медицина",     "Medicina de campaña",   "Feldmedizin",         "Médecine de campagne",  "Medycyna polowa");
        Add5("Slow knit, but knit it does. Health returns with every footfall.",
             "Медленно, но затягивается. Здоровье возвращается с каждым шагом.",
             "Cierra despacio, pero cierra. La salud vuelve con cada paso.",
             "Langsam, aber es heilt. Gesundheit kehrt mit jedem Schritt zurück.",
             "Lente, mais la plaie se referme. La santé revient à chaque pas.",
             "Powoli, ale się zrasta. Zdrowie wraca z każdym krokiem.");
        Add5("+0.3 HP/sec",           "+0.3 HP/сек",           "+0.3 HP/seg",           "+0.3 LP/Sek",           "+0.3 PV/s",            "+0.3 HP/s");
        Add5("Keen Eye",              "Острый глаз",           "Ojo agudo",           "Scharfes Auge",       "Œil aiguisé",          "Bystre oko");
        Add5("You read where bone is brittle. Strikes find the weak point oftener.",
             "Ты видишь, где кость хрупка. Удары чаще находят слабое место.",
             "Lees dónde el hueso es frágil. Los golpes hallan el punto débil más a menudo.",
             "Du erkennst, wo Knochen spröde sind. Schläge finden die Schwachstelle öfter.",
             "Tu lis où l'os est fragile. Les coups trouvent plus souvent le point faible.",
             "Widzisz, gdzie kość jest krucha. Ciosy częściej trafiają w słaby punkt.");
        Add5("+5% Crit Chance",       "+5% шанс крита",       "+5% prob. crítico",   "+5% Kritchance",    "+5% chance de crit",      "+5% szansy kryt.");
        Add5("Executioner's Edge",    "Клинок палача",             "Filo del verdugo",    "Klinge des Henkers",       "Tranchant du bourreau","Ostrze kata");
        Add5("When the blade bites true, it bites deeper.",
             "Когда клинок бьёт точно, он бьёт глубже.",
             "Cuando la hoja muerde certera, muerde más hondo.",
             "Wenn die Klinge richtig trifft, trifft sie tiefer.",
             "Quand la lame mord juste, elle mord plus profond.",
             "Gdy ostrze tnie celnie, tnie głębiej.");
        Add5("+25% Crit Damage",      "+25% крит. урона",       "+25% daño crítico",   "+25% Kritschaden",  "+25% dégâts crit.",     "+25% obrażeń kryt.");
        Add5("Bloodbound Pact",       "Кровавый пакт",         "Pacto de sangre",     "Blutbund",       "Pacte de sang",        "Pakt krwi");
        Add5("Every wound you deliver feeds you back a sip.",
             "Каждая нанесённая рана возвращает тебе глоток.",
             "Cada herida que infliges te devuelve un sorbo.",
             "Jede Wunde, die du zufügst, gibt dir einen Schluck zurück.",
             "Chaque blessure que tu infliges te rend une gorgée.",
             "Każda zadana rana zwraca ci łyk.");
        Add5("+5% Lifesteal",         "+5% вампиризма",   "+5% robo de vida",    "+5% Lebensraub",      "+5% vol de vie",       "+5% kradzieży życia");
        Add5("Wind-Touched",          "Тронутый ветром",       "Tocado por el viento","Windberührt",         "Touché par le vent", "Muśnięty wiatrem");
        Add5("The air parts before you. Some blows pass through nothing.",
             "Воздух расступается перед тобой. Некоторые удары бьют в пустоту.",
             "El aire se abre ante ti. Algunos golpes no dan en nada.",
             "Die Luft teilt sich vor dir. Manche Schläge treffen ins Leere.",
             "L'air s'écarte devant toi. Certains coups ne frappent que le vide.",
             "Powietrze rozstępuje się przed tobą. Niektóre ciosy trafiają w pustkę.");
        Add5("+5% Dodge",             "+5% уклонения",          "+5% evasión",         "+5% Ausweichen",      "+5% esquive",          "+5% uniku");
        Add5("Reaver's Reward",       "Награда налётчика",     "Recompensa del asaltante","Lohn des Räubers",   "Récompense du pillard","Nagroda grabieżcy");
        Add5("Each kill stitches another scar shut.",
             "Каждое убийство затягивает ещё один шрам.",
             "Cada muerte cierra otra cicatriz.",
             "Jede Tötung vernäht eine weitere Narbe.",
             "Chaque mise à mort referme une cicatrice de plus.",
             "Każde zabójstwo zaszywa kolejną bliznę.");
        Add5("+3 HP per Kill",        "+3 HP за убийство",      "+3 HP por muerte",    "+3 LP pro Kill",      "+3 PV par kill","+3 HP za zabójstwo");
        Add5("Wardbreaker Sigil",     "Печать разрушителя оберегов", "Sello rompeguardas", "Bannbrecher-Siegel","Sceau brise-garde",  "Pieczęć łamacza osłon");
        Add5("Those who strike you bleed for the privilege.",
             "Те, кто бьёт тебя, платят за это кровью.",
             "Quienes te golpean sangran por el privilegio.",
             "Wer dich schlägt, blutet für das Privileg.",
             "Ceux qui te frappent saignent pour ce privilège.",
             "Ci, którzy cię uderzają, krwawią za ten przywilej.");
        Add5("+15% Thorns",           "+15% шипов",             "+15% espinas",           "+15% Dornen",         "+15% épines",          "+15% kolców");
        Add5("Soulreader",            "Чтец душ",           "Lector de almas",     "Seelenleser",         "Liseur d'âmes",        "Czytający dusze");
        Add5("You hear the song each fallen soul carries. Learn faster.",
             "Ты слышишь песню каждой павшей души. Учишься быстрее.",
             "Oyes la canción que porta cada alma caída. Aprendes más rápido.",
             "Du hörst das Lied jeder gefallenen Seele. Lerne schneller.",
             "Tu entends le chant que porte chaque âme tombée. Apprends plus vite.",
             "Słyszysz pieśń każdej poległej duszy. Uczysz się szybciej.");
        Add5("+15% XP Gain",          "+15% к опыту",             "+15% de XP",             "+15% EP-Gewinn",             "+15% d'XP",              "+15% XP");
        Add5("Hoarder's Gaze",        "Взор скопидома",          "Mirada del avaro",    "Blick des Hamsterers",  "Regard de l'avare",    "Spojrzenie skąpca");
        Add5("Aether shards spill heavier where you walk.",
             "Осколки эфира сыплются щедрее там, где ты идёшь.",
             "Los fragmentos de éter caen más abundantes por donde caminas.",
             "Äthersplitter fallen reichlicher, wo du gehst.",
             "Les éclats d'éther se répandent plus abondamment sur tes pas.",
             "Odłamki eteru sypią się obficiej tam, gdzie stąpasz.");
        Add5("+20% Diamond Gain",     "+20% к алмазам",         "+20% de diamantes",      "+20% Diamanten",      "+20% de diamants",        "+20% diamentów");

        // --- Batch 3: Achievement titles (short names) ---
        Add5("First Steps",              "Первые шаги",       "Primeros pasos",  "Erste Schritte",     "Premiers pas",       "Pierwsze kroki");
        Add5("Homestead",                "Дом",               "Hogar",           "Heimstatt",           "Foyer",              "Osada");
        Add5("Scout's Map",              "Карта Разведчика",  "Mapa del Explorador","Karte des Spähers","Carte de l'Éclaireur","Mapa Zwiadowcy");
        Add5("First Blood",              "Первая кровь",      "Primera sangre",  "Erstes Blut",         "Premier Sang",       "Pierwsza krew");
        Add5("Supply Lines",             "Снабжение",         "Suministros",     "Nachschub",           "Ravitaillement",     "Zaopatrzenie");
        Add5("For Hire",                 "На службу",         "A sueldo",        "Anwerbung",           "À gages",            "Na żołdzie");
        Add5("March of War",             "Марш войны",        "Marcha de guerra","Marsch des Krieges", "Marche de guerre",   "Marsz wojny");
        Add5("Veterans",                 "Ветераны",          "Veteranos",       "Veteranen",           "Vétérans",           "Weterani");
        Add5("Strategist",               "Стратег",           "Estratega",       "Stratege",            "Stratège",           "Strateg");
        Add5("Halfway",                  "На полпути",        "A mitad de camino","Auf halbem Weg",     "À mi-chemin",        "W połowie drogi");
        Add5("Altar Hunter",             "Охотник за Алтарями","Cazador de Altares","Altarjäger",       "Chasseur d'Autels",  "Łowca Ołtarzy");
        Add5("Executioner",              "Палач",             "Verdugo",         "Henker",              "Bourreau",           "Kat");
        Add5("The Shopkeeper's Friend",  "Друг Торговца",     "Amigo del Tendero","Freund des Ladenbesitzers","Ami du Marchand","Przyjaciel Kupca");
        Add5("Untouchable",              "Неуловимый",        "Intocable",       "Unantastbar",         "Intouchable",        "Nietykalny");
        Add5("Blood in the Air",         "Кровь в воздухе",   "Sangre en el aire","Blut in der Luft",   "Sang dans l'air",    "Krew w powietrzu");
        Add5("City Siege",               "Осада города",      "Asedio a la ciudad","Stadtbelagerung", "Siège de la ville",  "Oblężenie miasta");
        Add5("The Throne Taken",         "Трон захвачен",     "Trono tomado",    "Der Thron erobert",   "Trône pris",         "Zdobyty Tron");
        Add5("Kingdom Restored",         "Королевство восстановлено","Reino restaurado","Königreich wiederhergestellt","Royaume restauré","Królestwo przywrócone");
        Add5("Lore Master",              "Знаток Легенд",     "Maestro del Saber","Legendenmeister",   "Maître du Savoir",   "Znawca Legend");
        Add5("Deep Pockets",             "Глубокие карманы",  "Bolsillos profundos","Tiefe Taschen",     "Poches profondes",   "Głębokie kieszenie");

        // Achievement toast + heading
        Add5("ACHIEVEMENT_UNLOCKED", "Достижение открыто: {0}","Logro desbloqueado: {0}","Erfolg freigeschaltet: {0}","Succès débloqué : {0}","Odblokowano osiągnięcie: {0}");
        Add5("ACHIEVEMENT UNLOCKED", "ДОСТИЖЕНИЕ ОТКРЫТО",   "LOGRO DESBLOQUEADO",    "ERFOLG FREIGESCHALTET",     "SUCCÈS DÉBLOQUÉ",       "ODBLOKOWANO OSIĄGNIĘCIE");

        // --- Batch 4: Achievement descriptions (long form) ---
        Add5("Complete the tutorial.",                            "Пройди обучение.","Completa el tutorial.","Absolviere das Tutorial.","Termine le tutoriel.","Ukończ samouczek.");
        Add5("Return to the camp for the first time.",            "Впервые вернись в лагерь.","Vuelve al campamento por primera vez.","Kehre erstmals ins Lager zurück.","Reviens au camp pour la première fois.","Wróć do obozu po raz pierwszy.");
        Add5("Upgrade the Scout's Lodge to level 2.",             "Улучши Хижину Разведчика до 2-го уровня.","Mejora la Cabaña del Explorador al nivel 2.","Verbessere die Späherhütte auf Stufe 2.","Améliore la Cabane de l'Éclaireur au niveau 2.","Ulepsz Chatę Zwiadowcy do poziomu 2.");
        Add5("Conquer your first region.",                        "Захвати свой первый регион.","Conquista tu primera región.","Erobere deine erste Region.","Conquiers ta première région.","Zdobądź swój pierwszy region.");
        Add5("Build the Storage Vault.",                          "Построй Хранилище.","Construye el Almacén.","Baue das Lagergewölbe.","Construis l'Entrepôt.","Zbuduj Skarbiec.");
        Add5("Hire your first mercenary.",                        "Найми первого наёмника.","Contrata a tu primer mercenario.","Heuere deinen ersten Söldner an.","Engage ton premier mercenaire.","Wynajmij pierwszego najemnika.");
        Add5("Send your first army on a campaign.",               "Отправь первую армию в поход.","Envía a tu primer ejército en campaña.","Sende dein erstes Heer auf Feldzug.","Envoie ta première armée en campagne.","Wyślij pierwszą armię na wyprawę.");
        Add5("Fill your entire mercenary roster (5 units).",      "Заполни весь состав наёмников (5 юнитов).","Llena toda tu lista de mercenarios (5 unidades).","Fülle deine gesamte Söldnerliste (5 Einheiten).","Complète toute ta liste de mercenaires (5 unités).","Uzupełnij pełną listę najemników (5 jednostek).");
        Add5("Win an auto-battle with a Siege tactic.",           "Выиграй авто-бой с тактикой Осада.","Gana un combate automático con la táctica de Asedio.","Gewinne einen Auto-Kampf mit der Belagerungstaktik.","Gagne un combat auto avec la tactique de Siège.","Wygraj auto-bitwę z taktyką Oblężenia.");
        Add5("Conquer 12 regions.",                               "Захвати 12 регионов.","Conquista 12 regiones.","Erobere 12 Regionen.","Conquiers 12 régions.","Zdobądź 12 regionów.");
        Add5("Purify a roadside altar.",                          "Очисти придорожный алтарь.","Purifica un altar al borde del camino.","Reinige einen Wegaltar.","Purifie un autel au bord de la route.","Oczyść przydrożny ołtarz.");
        Add5("Perform a Glory Kill on a boss.",                   "Соверши Славное Убийство над боссом.","Realiza una Muerte Gloriosa a un jefe.","Führe eine Ruhmestötung an einem Boss aus.","Exécute une Frappe de Gloire sur un boss.","Wykonaj Chwalebne Zabójstwo na bossie.");
        Add5("Spend 500 diamonds in the Shop.",                   "Потрать 500 алмазов в Магазине.","Gasta 500 diamantes en la Tienda.","Gib 500 Diamanten im Laden aus.","Dépense 500 diamants dans la Boutique.","Wydaj 500 diamentów w Sklepie.");
        Add5("Land a Perfect Dodge.",                             "Соверши Идеальный Уклон.","Realiza una Esquiva Perfecta.","Führe ein perfektes Ausweichmanöver aus.","Réalise une Esquive Parfaite.","Wykonaj Idealny Unik.");
        Add5("Reach a 15-enemy Stack.",                           "Достигни стека из 15 врагов.","Alcanza una pila de 15 enemigos.","Erreiche einen 15-Feind-Stapel.","Atteins une pile de 15 ennemis.","Osiągnij stos 15 wrogów.");
        Add5("Conquer the Citadel Outskirts.",                    "Захвати Окраины Цитадели.","Conquista las Afueras de la Ciudadela.","Erobere die Zitadellen-Vororte.","Conquiers les Faubourgs de la Citadelle.","Zdobądź Przedmieścia Cytadeli.");
        Add5("Defeat the Overlord in the Throne Room.",           "Победи Владыку в Тронном зале.","Derrota al Señor Supremo en la Sala del Trono.","Besiege den Oberherrn im Thronsaal.","Vaincs le Suzerain dans la Salle du Trône.","Pokonaj Władcę w Sali Tronowej.");
        Add5("Conquer every region in Aethelgard.",               "Захвати каждый регион Этельгарда.","Conquista todas las regiones de Aethelgard.","Erobere jede Region Aethelgards.","Conquiers chaque région d'Aethelgard.","Zdobądź każdy region Aethelgardu.");
        Add5("Recover 5 lore scrolls.",                           "Найди 5 свитков легенд.","Recupera 5 pergaminos de saber.","Sammle 5 Legendenrollen.","Récupère 5 parchemins de savoir.","Odnajdź 5 zwojów legend.");
        Add5("Hoard 2000 diamonds at once.",                      "Накопи 2000 алмазов разом.","Acumula 2000 diamantes a la vez.","Horte 2000 Diamanten auf einmal.","Accumule 2000 diamants d'un coup.","Nazbieraj 2000 diamentów naraz.");

        // --- Batch 4: Loading hints ---
        Add5("The Kingdom of Aethelgard does not forgive mistakes. Always compare your Power with the Recommended Power of a region before venturing out.",
             "Королевство Этельгард не прощает ошибок. Всегда сверяй свою Силу с Рекомендованной Силой региона перед вылазкой.",
             "El reino de Aethelgard no perdona errores. Compara siempre tu Poder con el Poder Recomendado antes de salir.",
             "Das Königreich Aethelgard verzeiht keine Fehler. Vergleiche deine Macht stets mit der empfohlenen Macht einer Region.",
             "Le royaume d'Aethelgard ne pardonne pas les erreurs. Compare toujours ta Puissance à la Puissance Recommandée.",
             "Królestwo Aethelgardu nie wybacza błędów. Zawsze porównuj Moc z Rekomendowaną Mocą regionu.");
        Add5("Retreat is not cowardice. If a battle turns against you, it is better to Give Up and return to Camp than to perish in the woods.",
             "Отступление — не трусость. Если бой обернулся против тебя, лучше Сдаться и вернуться в лагерь, чем погибнуть в лесу.",
             "Retirarse no es cobardía. Si la batalla se te tuerce, mejor Rendirte y volver al campamento que perecer en el bosque.",
             "Rückzug ist keine Feigheit. Wenn eine Schlacht sich wendet, ist Aufgeben besser als im Wald zu sterben.",
             "Battre en retraite n'est pas de la lâcheté. Mieux vaut Abandonner que périr dans les bois.",
             "Odwrót to nie tchórzostwo. Lepiej Poddać się i wrócić do obozu niż zginąć w lesie.");
        Add5("Grenades are your best friend against a crowd. Use them to thin the enemy ranks before drawing your sword.",
             "Гранаты — твой лучший друг против толпы. Прореди ими вражеские ряды прежде, чем достать меч.",
             "Las granadas son tus mejores amigas contra una multitud. Úsalas para diezmar las filas antes de sacar la espada.",
             "Granaten sind dein bester Freund gegen die Masse. Lichte damit die Reihen, bevor du das Schwert ziehst.",
             "Les grenades sont tes meilleures amies contre la foule. Éclaircis les rangs avant de dégainer.",
             "Granaty to twój najlepszy przyjaciel przeciw tłumowi. Przerzedź szeregi wroga zanim wyciągniesz miecz.");
        Add5("Even the thickest helmet won't save you if you stand still. Keep moving during combat.",
             "Даже самый толстый шлем не спасёт, если стоишь на месте. Двигайся постоянно в бою.",
             "Ni el casco más grueso te salvará si te quedas quieto. Sigue moviéndote en combate.",
             "Selbst der dickste Helm rettet dich nicht, wenn du stillstehst. Bleib in Bewegung.",
             "Même le casque le plus épais ne te sauvera pas si tu restes immobile. Bouge en combat.",
             "Nawet najgrubszy hełm cię nie ocali, jeśli stoisz w miejscu. Ruszaj się w walce.");
        Add5("Conquered territories provide passive income. Don't forget to regularly collect resources from your domain.",
             "Захваченные территории дают пассивный доход. Не забывай регулярно собирать ресурсы со своих владений.",
             "Los territorios conquistados ofrecen ingresos pasivos. Recoge recursos con regularidad.",
             "Eroberte Gebiete geben passives Einkommen. Vergiss nicht, regelmäßig Ressourcen einzusammeln.",
             "Les territoires conquis donnent un revenu passif. N'oublie pas de collecter tes ressources.",
             "Zdobyte terytoria dają dochód pasywny. Nie zapomnij regularnie zbierać zasobów.");
        Add5("Invest wood, stone, and food to upgrade your controlled regions. Higher levels yield more resources per hour.",
             "Вкладывай дерево, камень и еду в улучшение подконтрольных регионов. Уровни выше — доход больше.",
             "Invierte madera, piedra y comida para mejorar tus regiones. Los niveles altos rinden más.",
             "Investiere Holz, Stein und Nahrung, um Regionen aufzuwerten. Höhere Stufen bringen mehr pro Stunde.",
             "Investis bois, pierre et nourriture pour améliorer tes régions. Les niveaux hauts rapportent plus.",
             "Inwestuj drewno, kamień i jedzenie w ulepszanie regionów. Wyższy poziom to więcej zasobów.");
        Add5("Gems are incredibly rare. Spend them wisely and save them for the most crucial upgrades.",
             "Самоцветы невероятно редки. Трать их мудро и береги для самых важных улучшений.",
             "Las gemas son muy raras. Gástalas con sabiduría, guárdalas para lo más crucial.",
             "Edelsteine sind selten. Gib sie weise aus und spare für die wichtigsten Verbesserungen.",
             "Les gemmes sont très rares. Dépense-les avec sagesse pour les améliorations cruciales.",
             "Klejnoty są niezwykle rzadkie. Wydawaj mądrze i zachowaj na kluczowe ulepszenia.");
        Add5("A well-fed warrior fights better. A steady supply of food from your territories is vital for expanding your influence.",
             "Сытый воин сражается лучше. Стабильный приток еды с территорий — залог расширения влияния.",
             "Un guerrero bien alimentado lucha mejor. Un flujo estable de comida es vital.",
             "Ein satter Krieger kämpft besser. Ein steter Nahrungsstrom ist überlebenswichtig.",
             "Un guerrier bien nourri combat mieux. Un flux constant de nourriture est vital.",
             "Najedzony wojownik walczy lepiej. Stały napływ jedzenia jest kluczowy.");
        Add5("Explore the World Map thoroughly. New territories can hide both vast riches and lethal dangers.",
             "Исследуй Карту Мира внимательно. Новые территории могут скрывать как богатства, так и смертельную опасность.",
             "Explora bien el Mapa Mundial. Nuevos territorios ocultan riquezas y peligros mortales.",
             "Erkunde die Weltkarte gründlich. Neue Gebiete verbergen Reichtümer und tödliche Gefahren.",
             "Explore soigneusement la Carte du Monde. De nouveaux territoires cachent richesses et dangers mortels.",
             "Badaj Mapę Świata dokładnie. Nowe terytoria skrywają skarby i śmiertelne zagrożenia.");
        Add5("They say in Stonefall Quarry, undead miners still mindlessly swing their pickaxes. Stay on your guard.",
             "Говорят, в Каменопадном Карьере мёртвые шахтёры всё ещё бездумно машут кирками. Будь настороже.",
             "Dicen que en la Cantera de Piedracaída los mineros muertos aún blanden sus picos. Mantente alerta.",
             "Es heißt, im Steinfall-Steinbruch schwingen tote Grubenarbeiter noch immer stumpf ihre Spitzhacken.",
             "On dit qu'à la Carrière des Pierres Tombées, des mineurs morts manient encore leurs pioches. Reste sur tes gardes.",
             "Mówią, że w Kamieniołomie Kamiennego Zwaliska martwi górnicy wciąż bezmyślnie machają kilofami.");
        Add5("Your Camp is the only truly safe haven in all of Aethelgard. Return there to catch your breath by the fire.",
             "Твой Лагерь — единственная по-настоящему безопасная гавань во всём Этельгарде. Вернись передохнуть у костра.",
             "Tu campamento es el único refugio verdaderamente seguro. Vuelve a respirar junto al fuego.",
             "Dein Lager ist der einzige wirklich sichere Hafen. Kehre zurück und verschnaufe am Feuer.",
             "Ton Camp est le seul véritable havre. Reviens y reprendre haleine près du feu.",
             "Twój Obóz to jedyna prawdziwa bezpieczna przystań. Wróć tam odetchnąć przy ogniu.");
        Add5("The dead do not feel pain, but they can still be hacked to pieces. Keep your blade sharp.",
             "Мёртвые не чувствуют боли, но их всё равно можно порубить на куски. Держи клинок острым.",
             "Los muertos no sienten dolor, pero se les puede hacer pedazos. Mantén afilada tu hoja.",
             "Die Toten fühlen keinen Schmerz, doch man kann sie zerhacken. Halt die Klinge scharf.",
             "Les morts ne sentent pas la douleur, mais on peut les tailler en pièces. Garde ta lame affûtée.",
             "Martwi nie czują bólu, ale wciąż można ich porąbać. Ostrze musi być ostre.");
        Add5("Only the strongest and most ruthless rulers can unite the fractured Kingdom of Aethelgard. Will you be one of them?",
             "Лишь сильнейшие и самые жестокие правители могут объединить разодранный Этельгард. Станешь ли ты одним из них?",
             "Solo los soberanos más fuertes y despiadados pueden unir el reino fracturado. ¿Serás uno de ellos?",
             "Nur die stärksten und rücksichtslosesten Herrscher können Aethelgard einen. Wirst du einer von ihnen sein?",
             "Seuls les souverains les plus forts et impitoyables uniront le royaume brisé. En feras-tu partie ?",
             "Tylko najsilniejsi i najbezwzględniejsi władcy zjednoczą rozbite królestwo. Będziesz jednym z nich?");
        Add5("The dense, dark forests and steep cliffs of Aethelgard show no mercy to those who lose their focus.",
             "Густые тёмные леса и крутые скалы Этельгарда не щадят потерявших бдительность.",
             "Los densos bosques oscuros y los acantilados de Aethelgard no perdonan al distraído.",
             "Die dichten Wälder und steilen Klippen Aethelgards zeigen den Unachtsamen keine Gnade.",
             "Les forêts denses et les falaises abruptes d'Aethelgard ne pardonnent pas la distraction.",
             "Gęste, ciemne lasy i strome klify Aethelgardu nie okazują litości nieuważnym.");
        Add5("New armor doesn't just increase your defense—it changes your appearance. Find gear worthy of a true lord.",
             "Новая броня не только повышает защиту — она меняет твой облик. Найди снаряжение достойное истинного лорда.",
             "La armadura nueva no solo aumenta la defensa: cambia tu apariencia. Halla equipo digno.",
             "Neue Rüstung erhöht nicht nur die Verteidigung — sie ändert dein Aussehen. Finde würdige Ausrüstung.",
             "Une nouvelle armure ne fait pas qu'augmenter ta défense — elle change ton apparence.",
             "Nowa zbroja nie tylko zwiększa obronę — zmienia twój wygląd. Znajdź sprzęt godny lorda.");
        Add5("Always check the Notice Board in your Camp. It frequently offers new, lucrative contracts and missions.",
             "Всегда проверяй Доску Объявлений в Лагере. На ней часто появляются выгодные контракты и миссии.",
             "Consulta siempre el Tablón de Anuncios de tu Campamento. Ofrece contratos y misiones lucrativas.",
             "Prüfe stets die Anschlagtafel im Lager. Sie bietet oft neue, lukrative Aufträge.",
             "Vérifie toujours le Panneau d'Affichage du Camp. Il propose souvent des contrats lucratifs.",
             "Zawsze sprawdzaj Tablicę Ogłoszeń w Obozie. Oferuje nowe, dochodowe kontrakty.");
        Add5("Heavy armor provides excellent protection against direct hits, but it slows you down. Find your perfect balance in battle.",
             "Тяжёлая броня отлично защищает от прямых ударов, но замедляет. Найди свой баланс в бою.",
             "La armadura pesada protege bien de golpes directos, pero te frena. Halla tu equilibrio.",
             "Schwere Rüstung schützt ausgezeichnet vor direkten Treffern, verlangsamt dich aber.",
             "L'armure lourde protège des coups directs mais te ralentit. Trouve ton équilibre parfait.",
             "Ciężka zbroja świetnie chroni przed bezpośrednimi ciosami, ale spowalnia. Znajdź balans.");
        Add5("Getting dizzy from the action? You can always disable Screen Shake or adjust your Mouse Sensitivity in the Settings menu.",
             "Кружится голова от происходящего? В Настройках можно отключить Тряску Экрана или подстроить Чувствительность Мыши.",
             "¿Te marea la acción? Puedes desactivar el Temblor de Pantalla o ajustar la Sensibilidad del Ratón en Ajustes.",
             "Wird dir schwindlig? In den Einstellungen kannst du Bildschirmwackeln aus oder Mausempfindlichkeit anpassen.",
             "Vertige de l'action ? Désactive le Tremblement d'Écran ou ajuste la Sensibilité de la Souris.",
             "Kręci ci się w głowie? Możesz wyłączyć Trzęsienie Ekranu lub dostosować Czułość Myszy w Ustawieniach.");

        // --- Batch 5: Weapon names + flavor descriptions ---
        Add5("Rusty Peasant Sword",         "Ржавый Крестьянский Меч","Espada Campesina Oxidada","Verrostetes Bauernschwert","Épée Paysanne Rouillée","Zardzewiały Miecz Chłopski");
        Add5("Iron Oathkeeper",             "Железный Клятвохранитель","Guardián de Juramento de Hierro","Eiserner Eidwahrer","Gardien du Serment de Fer","Żelazny Strażnik Przysięgi");
        Add5("Aethelgard's Vengeance",      "Месть Этельгарда",     "Venganza de Aethelgard","Aethelgards Rache","Vengeance d'Aethelgard","Zemsta Aethelgardu");
        Add5("Barbarian Axe",               "Варварский Топор",     "Hacha Bárbara",         "Barbarenaxt",         "Hache Barbare",        "Topór Barbarzyński");
        Add5("Barbarian's Officer Axe",     "Офицерский Топор Варваров","Hacha de Oficial Bárbaro","Barbaren-Offiziersaxt","Hache d'Officier Barbare","Oficerski Topór Barbarzyński");
        Add5("Pulled from the cellar of a torched farm in the Aethelgard ruins. Edge chipped, balance gone — but it still bites.",
             "Извлечён из погреба сожжённой фермы в руинах Этельгарда. Лезвие иззубрено, баланс потерян — но он ещё кусает.",
             "Sacado del sótano de una granja quemada en las ruinas de Aethelgard. Filo mellado, equilibrio perdido — pero muerde.",
             "Aus dem Keller eines abgebrannten Hofs in den Aethelgard-Ruinen geborgen. Klinge zerschlagen, Balance dahin — beißt aber noch.",
             "Extraite de la cave d'une ferme incendiée dans les ruines d'Aethelgard. Tranchant ébréché, équilibre perdu — mais elle mord encore.",
             "Wyciągnięty z piwnicy spalonej farmy w ruinach Aethelgardu. Ostrze wyszczerbione, balans stracony — ale wciąż gryzie.");
        Add5("Forged in the Royal Smithy. What a knight receives at his vigil — plain steel, perfect balance.",
             "Выкован в Королевской Кузне. То, что рыцарь получает в час бдения — простая сталь, идеальный баланс.",
             "Forjada en la Fragua Real. Lo que un caballero recibe en su vigilia — acero puro, equilibrio perfecto.",
             "In der Königlichen Schmiede geschmiedet. Was ein Ritter zu seiner Vigil erhält — blanker Stahl, perfekte Balance.",
             "Forgée à la Forge Royale. Ce qu'un chevalier reçoit à sa veillée — acier pur, équilibre parfait.",
             "Wykuty w Królewskiej Kuźni. To, co rycerz otrzymuje w czuwaniu — czysta stal, doskonały balans.");
        Add5("Recovered from the King's tomb beneath Old Aethelgard. The steel is older than the kingdom and remembers every hand that has carried it.",
             "Извлечён из гробницы короля под Старым Этельгардом. Сталь старше королевства и помнит каждую руку, что её несла.",
             "Recuperada de la tumba real bajo la Vieja Aethelgard. El acero es más antiguo que el reino y recuerda cada mano.",
             "Aus dem Königsgrab unter Alt-Aethelgard geborgen. Der Stahl ist älter als das Königreich und erinnert sich an jede Hand.",
             "Récupérée de la tombe du Roi sous la Vieille Aethelgard. L'acier est plus vieux que le royaume et se souvient de chaque main.",
             "Wydobyty z grobowca króla pod Starym Aethelgardem. Stal jest starsza niż królestwo i pamięta każdą dłoń.");
        // The sixth shop weapon: the obsidian relic.
        Add7("Oathbreaker", "Oathbreaker", "Клятволомець", "Клятвопреступник", "Rompejuramentos", "Eidbrecher", "Briseur de serment", "Łamacz Przysięgi");
        Add7("Black glass cut in the Throne Room for the knight who became the Pale King. The light inside it never went out, and it hums in the hand as if it remembers whose it was.",
             "Black glass cut in the Throne Room for the knight who became the Pale King. The light inside it never went out, and it hums in the hand as if it remembers whose it was.",
             "Чорне скло, вирізане в Тронній залі для лицаря, що став Блідим Королем. Світло в ньому так і не згасло, і в руці воно гуде, ніби пам’ятає, чиїм було.",
             "Чёрное стекло, вырезанное в Тронном зале для рыцаря, ставшего Бледным Королём. Свет внутри так и не погас, и в руке клинок гудит, будто помнит, чьим он был.",
             "Vidrio negro tallado en la Sala del Trono para el caballero que se convirtió en el Rey Pálido. La luz de su interior nunca se apagó, y zumba en la mano como si recordara de quién fue.",
             "Schwarzes Glas, im Thronsaal für den Ritter geschliffen, der zum Bleichen König wurde. Das Licht darin ist nie erloschen, und es summt in der Hand, als wüsste es noch, wem es gehörte.",
             "Verre noir taillé dans la Salle du Trône pour le chevalier devenu le Roi Blême. La lumière qu'il renferme ne s'est jamais éteinte, et il vibre dans la main comme s'il se souvenait de son maître.",
             "Czarne szkło oszlifowane w Sali Tronowej dla rycerza, który stał się Bladym Królem. Światło w nim nigdy nie zgasło, a w dłoni brzęczy, jakby pamiętało, czyje było.");
        Add5("Crude work of the Northclans. Hard wood, harder iron, and a leather thong stained with last winter's blood.",
             "Грубая работа Северных Кланов. Твёрдое дерево, ещё твёрже железо и кожаный ремень, залитый прошлозимней кровью.",
             "Obra tosca de los Clanes del Norte. Madera dura, hierro más duro, correa de cuero manchada con sangre del último invierno.",
             "Grobe Arbeit der Nordclans. Hartes Holz, härteres Eisen, Lederband getränkt mit dem Blut des letzten Winters.",
             "Œuvre grossière des Clans du Nord. Bois dur, fer plus dur, lanière de cuir tachée du sang de l'hiver dernier.",
             "Prymitywna robota Klanów Północy. Twarde drewno, twardsze żelazo, skórzany rzemień zbryzgany krwią zeszłej zimy.");
        Add5("Officer's piece of the Wild Clans. Rune-etched for the Bear Spirit; its weight rewards a single, killing blow.",
             "Офицерское оружие Диких Кланов. Гравирован рунами Медвежьего Духа; его вес вознаграждает один смертельный удар.",
             "Arma de oficial de los Clanes Salvajes. Grabada con runas del Espíritu Oso; su peso premia un único golpe letal.",
             "Offizierswaffe der Wilden Clans. Runengeätzt für den Bärengeist; ihr Gewicht belohnt einen einzigen tödlichen Schlag.",
             "Arme d'officier des Clans Sauvages. Gravée de runes de l'Esprit-Ours; son poids récompense un unique coup fatal.",
             "Broń oficerska Dzikich Klanów. Wygrawerowana runami Ducha Niedźwiedzia; jej ciężar nagradza jedno śmiertelne cięcie.");

        // --- Batch 6: All 36 armor flavor descriptions ---
        Add5("A knight's chestplate, fluted in the old style of the capital.",
             "Рыцарский нагрудник с желобами в старом стиле столицы.","Peto de caballero, acanalado al viejo estilo de la capital.","Ritterpanzer, geriffelt im alten Stil der Hauptstadt.","Plastron de chevalier, cannelé au vieux style de la capitale.","Napierśnik rycerski, żłobkowany w starym stylu stolicy.");
        Add5("A sellsword's chestplate, repainted twice over a different sigil each campaign.",
             "Нагрудник наёмника, дважды перекрашенный поверх разного знака каждую кампанию.","Peto de mercenario, repintado dos veces sobre distintos sellos cada campaña.","Söldnerharnisch, zweimal über einem anderen Siegel jeder Kampagne übermalt.","Plastron de mercenaire, repeint deux fois sur un sigle différent chaque campagne.","Napierśnik najemnika, dwukrotnie przemalowany na inny znak każdej kampanii.");
        Add5("Abyssal belt. Its clasp is shaped as something old, and never quite still.",
             "Бездонный пояс. Его застёжка вырезана как нечто древнее и никогда не совсем неподвижное.","Cinturón abisal. Su hebilla tallada como algo antiguo y nunca del todo quieto.","Abyssaler Gürtel. Seine Schnalle geformt wie etwas Uraltes, das nie ganz still ist.","Ceinture abyssale. Sa boucle sculptée telle une chose ancienne jamais tout à fait immobile.","Otchłanny pas. Klamra wyrzeźbiona jak coś starożytnego, nigdy zupełnie nieruchomego.");
        Add5("Abyssal boots. The wearer's footprints, faint at first, deepen over miles. Why is unknown.",
             "Бездонные сапоги. Следы носителя, слабые вначале, углубляются с милями. Почему — неизвестно.","Botas abisales. Las huellas del portador, tenues al principio, se ahondan con las millas.","Abyssale Stiefel. Fußspuren des Trägers vertiefen sich mit den Meilen. Warum, weiß niemand.","Bottes abyssales. Les empreintes du porteur, faibles d'abord, s'enfoncent au fil des lieues.","Otchłanne buty. Ślady noszącego pogłębiają się z milami. Dlaczego — nikt nie wie.");
        Add5("Abyssal chestplate. It does not rust. It does not warm. It does not breathe with the wearer.",
             "Бездонный нагрудник. Не ржавеет. Не греется. Не дышит с носителем.","Peto abisal. No se oxida. No calienta. No respira con el portador.","Abyssaler Brustpanzer. Er rostet nicht. Er wärmt nicht. Er atmet nicht mit dem Träger.","Plastron abyssal. Il ne rouille pas. Il ne chauffe pas. Il ne respire pas avec le porteur.","Otchłanny napierśnik. Nie rdzewieje. Nie grzeje. Nie oddycha z noszącym.");
        Add5("Abyssal gauntlets. The grip closes a heartbeat after the wearer wills it.",
             "Бездонные наручи. Хват смыкается на удар сердца позже воли носителя.","Guanteletes abisales. El puño se cierra un latido después de la voluntad.","Abyssale Panzerhandschuhe. Der Griff schließt sich einen Herzschlag später als der Wille.","Gantelets abyssaux. La poigne se referme un battement de cœur après la volonté.","Otchłanne rękawice. Chwyt zaciska się uderzenie serca później niż wola.");
        Add5("Abyssal leggings. Cold metal that takes no scratch and casts the wrong shadow.",
             "Бездонные поножи. Холодный металл, что не берёт царапин и отбрасывает неверную тень.","Grebas abisales. Metal frío que no toma rasguños y proyecta la sombra equivocada.","Abyssale Beinschienen. Kaltes Metall, das keinen Kratzer nimmt und den falschen Schatten wirft.","Jambières abyssales. Métal froid qui ne prend pas les griffures et projette la mauvaise ombre.","Otchłanne nagolenniki. Zimny metal, który nie bierze zadrapań i rzuca zły cień.");
        Add5("Articulated plate leggings, oiled against the rain of the borderlands.",
             "Сочленённые пластинчатые поножи, смазанные от пограничных дождей.","Grebas articuladas, engrasadas contra la lluvia de las fronteras.","Gelenkige Plattenbeinschienen, geölt gegen den Regen der Grenzländer.","Jambières articulées, huilées contre la pluie des frontières.","Przegubowe nagolenniki, naoliwione przeciw deszczom pogranicza.");
        Add5("Belt of a Royal Order knight. The buckle is shaped as a falcon mid-strike.",
             "Пояс рыцаря Королевского Ордена. Пряжка в форме сокола в полёте удара.","Cinturón de caballero de la Orden Real. Hebilla en forma de halcón en pleno ataque.","Gürtel eines Ritters des Königsordens. Die Schnalle geformt wie ein Falke im Sturzflug.","Ceinture d'un chevalier de l'Ordre Royal. Boucle en forme de faucon en plein assaut.","Pas rycerza Królewskiego Zakonu. Klamra w kształcie sokoła w locie ataku.");
        Add5("Belt of the Royal Sash. Bears the bear-spirit clasp passed from sworn-brother to sworn-brother.",
             "Пояс Королевской Ленты. Носит застёжку Медвежьего Духа, передаваемую от побратима к побратиму.","Cinturón de la Faja Real. Lleva la hebilla del Espíritu Oso pasada entre juramentados.","Gürtel der Königlichen Schärpe. Trägt die Bärengeist-Schnalle, weitergegeben von Schwurbruder zu Schwurbruder.","Ceinture de l'Écharpe Royale. Porte la boucle de l'Esprit-Ours transmise entre frères jurés.","Pas Królewskiej Wstęgi. Nosi klamrę Ducha Niedźwiedzia, przekazywaną między pobratymcami.");
        Add5("Boots of the Hollow Sun. Each step is said to drive a foot deeper into hallowed soil.",
             "Сапоги Пустого Солнца. Говорят, каждый шаг вгоняет ступню глубже в освящённую землю.","Botas del Sol Hueco. Dicen que cada paso hunde el pie más en tierra santa.","Stiefel der Hohlen Sonne. Jeder Schritt soll den Fuß tiefer in geweihten Boden treiben.","Bottes du Soleil Creux. On dit que chaque pas enfonce le pied plus profond dans le sol consacré.","Buty Pustego Słońca. Mówią, że każdy krok wgania stopę głębiej w poświęconą ziemię.");
        Add5("Cord-and-plate belt of the Order. Three silver bells warn the wearer of curses.",
             "Пояс Ордена из шнуров и пластин. Три серебряных колокольчика предупреждают о проклятиях.","Cinturón de cuerda y placas de la Orden. Tres campanillas plateadas advierten de maldiciones.","Schnur-und-Platten-Gürtel des Ordens. Drei silberne Glöckchen warnen vor Flüchen.","Ceinture de corde et de plates de l'Ordre. Trois clochettes d'argent avertissent des malédictions.","Pas Zakonu ze sznurów i pytek. Trzy srebrne dzwoneczki ostrzegają przed klątwami.");
        Add5("Drill-yard gauntlets. The grip is sturdy; the knuckles, untested.",
             "Наручи с учебного плаца. Хват крепкий; костяшки — не проверены.","Guanteletes de patio de armas. Empuñadura sólida; nudillos, sin probar.","Exerzierplatz-Handschuhe. Der Griff ist fest; die Knöchel unerprobt.","Gantelets de terrain d'exercice. Prise solide; jointures non testées.","Rękawice z placu ćwiczeń. Chwyt mocny; kostki niesprawdzone.");
        Add5("Gauntlets blessed at the Hollow Sun chapel. Filigree of holy runes.",
             "Наручи, освящённые в часовне Пустого Солнца. Филигрань святых рун.","Guanteletes bendecidos en la capilla del Sol Hueco. Filigrana de runas santas.","Handschuhe, gesegnet in der Kapelle der Hohlen Sonne. Filigran heiliger Runen.","Gantelets bénis à la chapelle du Soleil Creux. Filigrane de runes saintes.","Rękawice pobłogosławione w kaplicy Pustego Słońca. Filigran świętych run.");
        Add5("Gauntlets fitted by the Royal Master Smith. The plates whisper when fingers close.",
             "Наручи, подогнанные Королевским Мастером Кузни. Пластины шепчут, когда сжимаются пальцы.","Guanteletes ajustados por el Maestro Herrero Real. Las placas susurran al cerrar los dedos.","Handschuhe vom Königlichen Meisterschmied angepasst. Die Platten flüstern beim Fingerschließen.","Gantelets ajustés par le Maître Forgeron Royal. Les plaques chuchotent en se refermant.","Rękawice dopasowane przez Królewskiego Mistrza Kuźni. Płyty szepczą, gdy palce się zamykają.");
        Add5("Heavy belt with hooks for spoils — purse, hatchet, a saint's finger.",
             "Тяжёлый пояс с крюками для добычи — кошель, топорик, палец святого.","Cinturón pesado con ganchos para el botín — bolsa, hacha, dedo de un santo.","Schwerer Gürtel mit Haken für Beute — Geldbeutel, Beil, Fingerknochen eines Heiligen.","Ceinture lourde à crochets pour le butin — bourse, hachette, doigt d'un saint.","Ciężki pas z hakami na łupy — sakwa, siekierka, palec świętego.");
        Add5("Helm dredged from beneath the Bloodstone Mines. It is not iron. The smiths refuse to name what it is.",
             "Шлем, поднятый со дна Кровекаменных Шахт. Это не железо. Кузнецы отказываются называть что это.","Yelmo rescatado bajo las Minas de Piedra de Sangre. No es hierro. Los herreros callan qué es.","Helm, aus den Blutstein-Minen geborgen. Kein Eisen. Die Schmiede weigern sich, es zu benennen.","Heaume dragué sous les Mines de Pierre-Sang. Ce n'est pas du fer. Les forgerons refusent de le nommer.","Hełm wydobyty spod Krwawokamiennych Kopalni. To nie żelazo. Kowale odmawiają nazwać.");
        Add5("Helm of the Crown's Companion. The visor is inlaid with silver bear-spirit runes.",
             "Шлем Королевского Побратима. Забрало инкрустировано серебряными рунами Медвежьего Духа.","Yelmo del Compañero de la Corona. La visera lleva runas plateadas del Espíritu Oso.","Helm des Kronen-Gefährten. Das Visier ist mit Silber-Bärengeist-Runen eingelegt.","Heaume du Compagnon de la Couronne. La visière incrustée de runes d'argent de l'Esprit-Ours.","Hełm Towarzysza Korony. Przyłbica inkrustowana srebrnymi runami Ducha Niedźwiedzia.");
        Add5("Helm of the Hollow Sun. The seer's prayer is etched along the cheekguard.",
             "Шлем Пустого Солнца. Молитва провидца выгравирована по нащёчнику.","Yelmo del Sol Hueco. La plegaria del vidente grabada en el guardacara.","Helm der Hohlen Sonne. Das Sehergebet ist entlang des Wangenschutzes eingeätzt.","Heaume du Soleil Creux. La prière du voyant gravée le long de la couvre-joue.","Hełm Pustego Słońca. Modlitwa wieszcza wyryta wzdłuż policznika.");
        Add5("Hobnail boots of the Aethelgard infantry. The soles still bite cobblestone.",
             "Шипованные сапоги пехоты Этельгарда. Подошвы всё ещё грызут брусчатку.","Botas claveteadas de la infantería de Aethelgard. Suelas que aún muerden adoquines.","Nagelstiefel der Aethelgard-Infanterie. Die Sohlen beißen noch Kopfsteinpflaster.","Bottes cloutées de l'infanterie d'Aethelgard. Les semelles mordent encore les pavés.","Ćwiekowane buty piechoty Aethelgardu. Podeszwy wciąż gryzą bruk.");
        Add5("Issue chestplate of the city watch. The lining still smells of mothproof.",
             "Уставный нагрудник городской стражи. Подкладка ещё пахнет средством от моли.","Peto reglamentario de la guardia urbana. El forro aún huele a antipolillas.","Standardharnisch der Stadtwache. Die Innenschicht riecht noch nach Mottenschutz.","Plastron réglementaire de la garde municipale. La doublure sent encore l'antimite.","Regulaminowy napierśnik straży miejskiej. Podszewka wciąż pachnie środkiem na mole.");
        Add5("Knight's boots, weighted for the saddle and slow on broken ground.",
             "Рыцарские сапоги, утяжелённые для седла и медленные на разбитой земле.","Botas de caballero, pesadas para la silla y lentas en terreno roto.","Ritterstiefel, für den Sattel beschwert, langsam auf rauem Grund.","Bottes de chevalier, alourdies pour la selle, lentes sur sol brisé.","Buty rycerskie, obciążone do siodła, powolne na nierównym gruncie.");
        Add5("Knight's helm forged in the Royal Smithy. The visor still carries the king's seal.",
             "Рыцарский шлем, выкованный в Королевской Кузне. Забрало ещё несёт королевскую печать.","Yelmo de caballero forjado en la Fragua Real. La visera aún lleva el sello del rey.","Ritterhelm, in der Königlichen Schmiede geschmiedet. Das Visier trägt noch das königliche Siegel.","Heaume de chevalier forgé à la Forge Royale. La visière porte encore le sceau du roi.","Hełm rycerski wykuty w Królewskiej Kuźni. Przyłbica wciąż nosi królewską pieczęć.");
        Add5("Mercenary gauntlets, polished only where coin is counted.",
             "Наёмничьи наручи, отполированные лишь там, где считают монету.","Guanteletes de mercenario, pulidos solo donde se cuenta la moneda.","Söldnerhandschuhe, poliert nur dort, wo Münzen gezählt werden.","Gantelets de mercenaire, polis seulement là où l'on compte les pièces.","Rękawice najemnika, wypolerowane tylko tam, gdzie liczy się monety.");
        Add5("Open-faced helm of the Lowland Free Companies. The brow bears a healed crack.",
             "Открытый шлем Низинных Вольных Отрядов. На лбу — зажившая трещина.","Yelmo abierto de las Compañías Libres de las Tierras Bajas. La frente lleva una grieta sanada.","Offener Helm der Tiefland-Freikompanien. Die Stirn trägt einen verheilten Riss.","Heaume ouvert des Compagnies Libres des Basses-Terres. Le front porte une fissure cicatrisée.","Otwarty hełm Nizinnych Wolnych Kompanii. Czoło nosi zagojone pęknięcie.");
        Add5("Paladin's chestplate. It hums faintly when corruption draws near.",
             "Нагрудник паладина. Тихо гудит, когда скверна приближается.","Peto de paladín. Zumba débilmente cuando la corrupción se acerca.","Paladinsharnisch. Er summt leise, wenn Verderbnis naht.","Plastron de paladin. Il bourdonne faiblement quand la corruption approche.","Napierśnik paladyna. Cicho brzęczy, gdy nadchodzi skaza.");
        Add5("Patched campaign leggings. Whatever they were paid, it bought one more season.",
             "Латаные походные поножи. Что бы им ни заплатили, хватило на ещё один сезон.","Grebas de campaña remendadas. Cualquiera que fuera su paga, compró una temporada más.","Geflickte Feldzugsbeinschienen. Was auch immer sie bezahlten, es kaufte eine weitere Saison.","Jambières de campagne rapiécées. Peu importe la solde, elle a payé une saison de plus.","Załatane nagolenniki wyprawowe. Cokolwiek dostali w zapłacie, wystarczyło na kolejny sezon.");
        Add5("Plain leather belt of the foot militia. Bears a single dull buckle.",
             "Простой кожаный пояс пешего ополчения. Носит одну тусклую пряжку.","Cinturón de cuero llano de la milicia a pie. Lleva una única hebilla opaca.","Schlichter Ledergürtel der Fußmiliz. Trägt eine einzelne stumpfe Schnalle.","Simple ceinture de cuir de la milice à pied. Porte une seule boucle terne.","Prosty skórzany pas piechoty ochotniczej. Nosi jedną matową klamrę.");
        Add5("Quilted leggings cut for long marches. Easy to mend in the field.",
             "Стёганые поножи, скроенные для долгих маршей. Легко чинить в поле.","Grebas acolchadas cortadas para marchas largas. Fáciles de remendar en el campo.","Gesteppte Beinschienen für lange Märsche. Leicht im Feld zu flicken.","Jambières matelassées taillées pour les longues marches. Faciles à réparer sur le terrain.","Pikowane nagolenniki skrojone na długie marsze. Łatwe do naprawy w polu.");
        Add5("Royal chestplate of the King's Inner Guard. Lined with crimson, weighted for ceremony and killing.",
             "Королевский нагрудник Внутренней Гвардии. Подбит багрянцем, утяжелён для церемонии и убийства.","Peto real de la Guardia Interior del Rey. Forrado de carmesí, pesado para ceremonia y matanza.","Königlicher Harnisch der Inneren Königsgarde. Karmesin gefüttert, für Zeremonie und Töten schwer.","Plastron royal de la Garde Intérieure du Roi. Doublé de cramoisi, alourdi pour la cérémonie et le meurtre.","Królewski napierśnik Wewnętrznej Gwardii. Podszyty karmazynem, obciążony do ceremonii i zabijania.");
        Add5("Royal greaves, polished only when a king's eye might fall upon them.",
             "Королевские поножи, натёртые лишь когда на них может взглянуть король.","Grebas reales, pulidas solo cuando el ojo del rey pueda posarse en ellas.","Königliche Beinschienen, poliert nur, wenn ein Königsblick auf sie fallen könnte.","Grèves royales, polies seulement lorsqu'un œil royal pourrait s'y poser.","Królewskie nagolenniki, polerowane tylko gdy może na nie spojrzeć król.");
        Add5("Royal leggings, the steel scoured by ash to a near-black sheen.",
             "Королевские поножи, сталь потёрта пеплом до почти чёрного лоска.","Grebas reales, el acero limpiado con ceniza hasta un brillo casi negro.","Königliche Beinschienen, der Stahl mit Asche zu fast schwarzem Glanz gescheuert.","Jambières royales, l'acier récuré à la cendre jusqu'à un éclat presque noir.","Królewskie nagolenniki, stal wyszorowana popiołem do niemal czarnego połysku.");
        Add5("Sanctified leggings. They never tire the knee, neither in prayer nor in charge.",
             "Освящённые поножи. Никогда не утомляют колена — ни в молитве, ни в атаке.","Grebas santificadas. Jamás cansan la rodilla, ni en oración ni en carga.","Geweihte Beinschienen. Sie ermüden nie das Knie — weder im Gebet noch im Sturm.","Jambières sanctifiées. Elles ne fatiguent jamais le genou, ni en prière ni en charge.","Uświęcone nagolenniki. Nigdy nie męczą kolana — ani w modlitwie, ani w szarży.");
        Add5("Standard militia helm. Light dents from drills, no real battle scars.",
             "Стандартный шлем ополчения. Лёгкие вмятины от учений, боевых шрамов нет.","Yelmo estándar de milicia. Ligeras abolladuras de instrucción, sin cicatrices reales de combate.","Standard-Milizhelm. Leichte Dellen von Übungen, keine echten Kampfnarben.","Heaume standard de milice. Légers coups d'entraînement, sans vraies cicatrices de combat.","Standardowy hełm milicji. Lekkie wgniecenia z ćwiczeń, brak prawdziwych blizn bojowych.");
        Add5("Tournament gauntlets reissued for war. The fingerplates click softly with each step.",
             "Турнирные наручи, повторно выданные для войны. Пальцевые пластины тихо щёлкают на каждом шагу.","Guanteletes de torneo reeditados para la guerra. Las placas de dedos chasquean suavemente.","Turnierhandschuhe, für den Krieg neu aufgelegt. Die Fingerplatten klicken sanft bei jedem Schritt.","Gantelets de tournoi réédités pour la guerre. Les plaques de doigts cliquettent à chaque pas.","Turniejowe rękawice ponownie wydane na wojnę. Płytki palców cicho klikają z każdym krokiem.");
        Add5("Worn boots that have walked from the Bone Coast to the Hollow Pass.",
             "Изношенные сапоги, что прошли от Костяного Побережья до Пустого Перевала.","Botas gastadas que han caminado de la Costa de Hueso al Paso Hueco.","Abgetragene Stiefel, die vom Knochenküste bis zum Hohlen Pass gewandert sind.","Bottes usées qui ont marché de la Côte des Os au Col Creux.","Zniszczone buty, które przeszły od Kościanego Wybrzeża do Pustego Przełomu.");

        // --- Batch 7: Building + Mercenary + Credits + Compass + Ending ---

        // Building descriptions (CampBuilding SO English keys)
        Add5("A reinforced cellar to keep your camp's resources safe from the harsh weather and scavengers.",
             "Укреплённый погреб, что бережёт ресурсы лагеря от непогоды и мародёров.",
             "Un sótano reforzado para mantener a salvo los recursos del campamento.",
             "Ein verstärkter Keller, um die Ressourcen deines Lagers zu schützen.",
             "Une cave renforcée pour garder les ressources du camp à l'abri.",
             "Wzmocniona piwnica chroniąca zasoby obozu przed pogodą i mародerami.");

        // Mercenary flavor descriptions
        Add5("Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Levy would break against.",
             "Помазанные чемпионы Этельгарда, преданные стали и огню. Один Рыцарь в строю удержит пролом, о который Ополчение разобьётся.",
             "Campeones ungidos de Aethelgard, jurados al acero y al fuego. Un solo Caballero cierra una brecha donde la Milicia se rompe.",
             "Gesalbte Champions Aethelgards, geschworen auf Stahl und Feuer. Ein einzelner Ritter hält eine Bresche, an der die Miliz zerschellt.",
             "Champions oints d'Aethelgard, jurés à l'acier et au feu. Un seul Chevalier tient la brèche où la Milice se briserait.",
             "Namaszczeni bohaterowie Aethelgardu, zaprzysiężeni stali i ognia. Jeden Rycerz utrzyma wyłom, o który Pospolite Ruszenie się rozbije.");
        Add5("Farmers with pitchforks and stubborn courage. Cheap to hire, quick to fall, but a full line of them turns a hopeless assault into an even one.",
             "Крестьяне с вилами и упрямой отвагой. Дешёвые, гибнут быстро — но полный ряд превращает безнадёжный штурм в равный.",
             "Campesinos con horcas y coraje terco. Baratos, caen rápido — pero una línea completa iguala una carga desesperada.",
             "Bauern mit Mistgabeln und stumpfer Tapferkeit. Billig, fallen schnell — doch eine ganze Reihe verwandelt hoffnungslose Angriffe in ausgeglichene.",
             "Paysans à fourches et courage têtu. Bon marché, tombent vite — mais toute une ligne égalise un assaut désespéré.",
             "Chłopi z widłami i uporczywą odwagą. Tani, giną szybko — ale pełna linia zmienia beznadziejny szturm w wyrównany bój.");
        Add5("Silent scouts from the borderland forests. Devastating against unarmored conscripts and the pace-setters of any ambush.",
             "Молчаливые разведчики из пограничных лесов. Опустошительны против безбронных рекрутов и задают темп любой засаде.",
             "Exploradores silenciosos de los bosques fronterizos. Devastadores contra reclutas sin armadura y marcan el ritmo de toda emboscada.",
             "Stille Späher aus den Grenzwäldern. Verheerend gegen unbepanzerte Rekruten und Taktgeber jedes Hinterhalts.",
             "Éclaireurs silencieux des forêts frontalières. Dévastateurs contre les conscrits sans armure et donnent le tempo à toute embuscade.",
             "Cisi zwiadowcy z pogranicznych lasów. Wyniszczający wobec bezpancernych rekrutów, wyznaczają tempo każdej zasadzki.");

        // Credits body prose lines
        Add5("Hollow Siege / Aethelgard",                           "Hollow Siege / Этельгард","Hollow Siege / Aethelgard","Hollow Siege / Aethelgard","Hollow Siege / Aethelgard","Hollow Siege / Aethelgard");
        Add5("Game Design, Programming, Level Design",              "Гейм-дизайн, программирование, дизайн уровней","Diseño de juego, programación, diseño de niveles","Spieldesign, Programmierung, Leveldesign","Design de jeu, programmation, level design","Projektowanie gier, programowanie, projektowanie poziomów");
        Add5("3D Models & Environment",                             "3D-модели и окружение","Modelos 3D y entorno","3D-Modelle & Umgebung","Modèles 3D et environnement","Modele 3D i otoczenie");
        Add5("FMOD Studio by Firelight Technologies",               "FMOD Studio от Firelight Technologies","FMOD Studio de Firelight Technologies","FMOD Studio von Firelight Technologies","FMOD Studio par Firelight Technologies","FMOD Studio od Firelight Technologies");
        Add5("English · Ukrainian",                                 "Английский · Украинский","Inglés · Ucraniano","Englisch · Ukrainisch","Anglais · Ukrainien","Angielski · Ukraiński");

        // Credits headers
        Add5("CREDITS_HEADER_STUDIO",       "СТУДИЯ",         "ESTUDIO",         "STUDIO",             "STUDIO",              "STUDIO");
        Add5("CREDITS_HEADER_DESIGN",       "ДИЗАЙН И КОД",   "DISEÑO Y CÓDIGO", "DESIGN & CODE",      "DESIGN & CODE",       "PROJEKT I KOD");
        Add5("CREDITS_HEADER_ART",          "АРТ",            "ARTE",            "GRAFIK",             "ART",                 "GRAFIKA");
        Add5("CREDITS_HEADER_ENGINE",       "ДВИЖОК",         "MOTOR",           "ENGINE",             "MOTEUR",              "SILNIK");
        Add5("CREDITS_HEADER_AUDIO",        "АУДИО",          "AUDIO",           "AUDIO",              "AUDIO",               "DŹWIĘK");
        Add5("CREDITS_HEADER_ASSETS",       "РЕСУРСЫ И ПЛАГИНЫ","RECURSOS Y PLUGINS","ASSETS & PLUG-INS", "ASSETS & PLUG-INS",   "ZASOBY I WTYCZKI");
        Add5("CREDITS_HEADER_LOCALISATION", "ЛОКАЛИЗАЦИЯ",    "LOCALIZACIÓN",    "LOKALISIERUNG",      "LOCALISATION",        "LOKALIZACJA");
        Add5("CREDITS_HEADER_THANKS",       "ОСОБАЯ БЛАГОДАРНОСТЬ","AGRADECIMIENTOS ESPECIALES","BESONDERER DANK","REMERCIEMENTS SPÉCIAUX","SPECJALNE PODZIĘKOWANIA");
        Add5("CREDITS_HEADER_COPYRIGHT",    "АВТОРСКИЕ ПРАВА","DERECHOS DE AUTOR","COPYRIGHT",         "COPYRIGHT",           "PRAWA AUTORSKIE");
        Add5("CREDITS_THANKS_LINE",         "Всем, кто тестировал, играл и верил.","A todos los que probaron, jugaron y creyeron.","An alle, die getestet, gespielt und geglaubt haben.","À tous ceux qui ont testé, joué et cru.","Wszystkim, którzy testowali, grali i wierzyli.");
        Add5("CREDITS_END_TAGLINE",         "Этельгард помнит.","Aethelgard recuerda.","Aethelgard erinnert sich.","Aethelgard se souvient.","Aethelgard pamięta.");

        // Compass cardinals
        Add5("COMPASS_N",  "С", "N", "N", "N", "N");
        Add5("COMPASS_S",  "Ю", "S", "S", "S", "P");
        Add5("COMPASS_E",  "В", "E", "O", "E", "W");
        Add5("COMPASS_W",  "З", "O", "W", "O", "Z");

        // Ending narration (VictoryEndingSequence lines)
        // Menu extended dialogs
        Add5("MENU_CONFIRM_NEW_GAME",
             "Начать новую игру?\n\nВесь прогресс лагеря, захваченные регионы и наёмники будут утеряны. Настройки и разблокированное в магазине останется.",
             "¿Empezar una nueva partida?\n\nSe perderá el progreso del campamento, las regiones conquistadas y los mercenarios. Los ajustes y lo desbloqueado en la tienda se mantienen.",
             "Neues Spiel starten?\n\nDer gesamte Lagerfortschritt, eroberte Regionen und Söldner gehen verloren. Einstellungen und im Shop Freigeschaltetes bleiben erhalten.",
             "Commencer une nouvelle partie ?\n\nTout le progrès du camp, les régions conquises et les mercenaires seront perdus. Les paramètres et les déblocages du magasin sont conservés.",
             "Rozpocząć nową grę?\n\nCały postęp obozu, zdobyte regiony i najemnicy zostaną utracone. Ustawienia i sklep pozostają.");

        // Barracks upgrade tab extra
        Add5("BASIC LEVY — OFFICER FEUDAL ONLY",
             "БАЗОВОЕ ОПОЛЧЕНИЕ — ТОЛЬКО ФЕОДАЛЬНЫЙ ОФИЦЕР",
             "LEVA BÁSICA — SOLO OFICIAL FEUDAL",
             "GRUNDLEVIE — NUR FEUDALER OFFIZIER",
             "LEVÉE DE BASE — OFFICIER FÉODAL UNIQUEMENT",
             "PODSTAWOWE POSPOLITE RUSZENIE — TYLKO OFICER FEUDALNY");

        // --- Batch 8: All 24 region names ---
        // Regions appear on the world map (map label + region panel).
        // RegionUI already Tr's regionName; these entries make it land.
        Add5("Abyssal Descent",    "Бездонный Спуск",         "Descenso Abisal",       "Abyssaler Abstieg",     "Descente Abyssale",     "Otchłanne Zejście");
        Add5("Bandit's Crossing",  "Разбойничий Переход",     "Cruce del Bandido",     "Räubers Furt",          "Passage du Bandit",     "Rozbójnicza Przeprawa");
        Add5("Bloodstone Mines",   "Кровекаменные Шахты",     "Minas de Sangrepiedra", "Blutstein-Minen",       "Mines de Pierre-Sang",  "Krwawokamienne Kopalnie");
        Add5("Citadel Outskirts",  "Окраины Цитадели",        "Afueras de la Ciudadela","Zitadellen-Vororte",   "Faubourgs de la Citadelle","Przedmieścia Cytadeli");
        Add5("Cursed Swampland",   "Проклятые Топи",          "Ciénaga Maldita",       "Verfluchte Sumpflande", "Marais Maudit",         "Przeklęte Bagna");
        Add5("Deadman's Gorge",    "Ущелье Мертвеца",         "Garganta del Muerto",   "Totmannschlucht",       "Gorge du Mort",         "Wąwóz Umarłego");
        Add5("Withered Hills",     "Увядшие Холмы",           "Colinas Marchitas",     "Welke Hügel",           "Collines Flétries",     "Zwiędłe Wzgórza");
        Add5("Forgotten Shrine",   "Забытая Святыня",         "Santuario Olvidado",    "Vergessener Schrein",   "Sanctuaire Oublié",     "Zapomniana Kapliczka");
        Add5("Gates of Ruin",      "Врата Разрухи",           "Puertas de la Ruina",   "Tore des Ruins",        "Portes de la Ruine",    "Bramy Ruiny");
        Add5("Howling Valley",     "Воющая Долина",           "Valle Aullador",        "Heulendes Tal",         "Vallée Hurlante",       "Wyjąca Dolina");
        Add5("Ironpeak Pass",      "Железнопиковый Перевал",  "Paso del Pico de Hierro","Eisengipfel-Pass",     "Col du Pic de Fer",     "Przełęcz Żelaznego Szczytu");
        Add5("Mossy Foothills",    "Мшистые Предгорья",       "Colinas Musgosas",      "Moosige Vorberge",      "Contreforts Moussus",   "Mszyste Przedgórza");
        Add5("Obsidian Crags",     "Обсидиановые Утёсы",      "Riscos de Obsidiana",   "Obsidianfelsen",        "Falaises d'Obsidienne", "Obsydianowe Turnie");
        Add5("Old Lumberyard",     "Старая Лесопилка",        "Aserradero Viejo",      "Alter Holzplatz",       "Vieille Scierie",       "Stary Tartak");
        Add5("Ruined Tollkeep",    "Разрушенная Застава",     "Aduana en Ruinas",      "Zerfallene Zollfeste",  "Douane en Ruines",      "Zrujnowana Rogatka");
        Add5("Shattered Bridge",   "Разбитый Мост",           "Puente Roto",           "Zerschmetterte Brücke", "Pont Brisé",            "Roztrzaskany Most");
        Add5("Smuggler's Cove",    "Контрабандистская Бухта", "Cala del Contrabandista","Schmugglerbucht",     "Crique du Contrebandier","Zatoka Przemytnika");
        Add5("Stonefall Quarry",   "Каменопадный Карьер",     "Cantera de Piedracaída","Steinfall-Steinbruch",  "Carrière des Pierres Tombées","Kamieniołom Kamiennego Zwaliska");
        Add5("Sunken Outpost",     "Затопленный Форпост",     "Puesto Hundido",        "Versunkener Außenposten","Avant-poste Englouti", "Zatopiona Placówka");
        Add5("The Ashen Woods",    "Пепельные Леса",          "Los Bosques de Ceniza", "Die Aschenwälder",      "Les Bois de Cendre",    "Popielne Lasy");
        Add5("The Poisoned Vein",  "Отравленная Жила",        "La Vena Envenenada",    "Die Vergiftete Ader",   "La Veine Empoisonnée",  "Zatruta Żyła");
        Add5("The Throne Room",    "Тронный Зал",             "La Sala del Trono",     "Der Thronsaal",         "La Salle du Trône",     "Sala Tronowa");
        Add5("Warlord's Camp",     "Лагерь Воеводы",          "Campamento del Señor de Guerra","Kriegsherren-Lager","Camp du Chef de Guerre","Obóz Wodza");
        Add5("Whispering Thicket", "Шепчущая Чаща",           "Espesura Susurrante",   "Flüsterndes Dickicht",  "Fourré Chuchotant",     "Szepczący Zagajnik");

        // Region intro plaques
        Add5("REGION_INTRO_FOREST",
             "Лес Ваэль — когда-то охотничьи угодья королей, теперь — корм мертвецам.",
             "Bosque de Vael — antaño coto de caza real, ahora sustento de los muertos.",
             "Wald von Vael — einst Jagdrevier der Könige, jetzt Nahrung der Toten.",
             "Forêt de Vael — jadis terrain de chasse royal, désormais pâture aux morts.",
             "Las Vael — niegdyś królewskie łowisko, teraz karma dla zmarłych.");
        Add5("REGION_INTRO_HIGHLANDS",
             "Нагорье Этельгарда — где Кровавая Клятва была принесена и нарушена.",
             "Tierras Altas de Aethelgard — donde el Juramento de Sangre fue jurado y roto.",
             "Hochland von Aethelgard — wo der Blutschwur geleistet und gebrochen wurde.",
             "Hautes-terres d'Aethelgard — où le Serment de Sang fut prêté et brisé.",
             "Wyżyny Aethelgardu — gdzie Krwawa Przysięga została złożona i złamana.");
        Add5("REGION_INTRO_BONEFIELDS",
             "Костяные Поля — где пала первая волна Бледного Короля. Они так и не перестали вставать.",
             "Los Campos de Hueso — donde cayó la primera ola del Rey Pálido. Nunca dejaron de levantarse.",
             "Die Knochenfelder — wo die erste Welle des Bleichen Königs fiel. Sie hörten nie auf, aufzustehen.",
             "Les Champs d'Ossements — où tomba la première vague du Roi Pâle. Ils ne cessèrent jamais de se relever.",
             "Kościane Pola — gdzie padła pierwsza fala Bladego Króla. Nigdy nie przestali wstawać.");
        Add5("REGION_INTRO_FROSTGATE",
             "Ледяные Врата — последний привал перед мёртвыми землями. Зажги здесь огонь. Он тебе понадобится.",
             "Puerta Helada — la última posta antes de las tierras muertas. Enciende aquí un fuego. Lo necesitarás.",
             "Frosttor — die letzte Raststätte vor den toten Landen. Entzünde hier ein Feuer. Du wirst es brauchen.",
             "Porte du Givre — dernière halte avant les terres mortes. Allume un feu ici. Tu en auras besoin.",
             "Mroźna Brama — ostatnia postoja przed martwymi ziemiami. Rozpal tu ogień. Będziesz go potrzebować.");
        Add5("REGION_INTRO_DEEP",
             "Глубинный Подступ — дорога к твердыне Бледного Короля. Мёртвые ходят в обе стороны.",
             "El Acceso Profundo — el camino a la fortaleza del Rey Pálido. Los muertos caminan en ambos sentidos.",
             "Der Tiefe Zugang — der Weg zur Feste des Bleichen Königs. Die Toten wandern in beide Richtungen.",
             "L'Approche Profonde — la route vers la forteresse du Roi Pâle. Les morts marchent dans les deux sens.",
             "Głębokie Podejście — droga do twierdzy Bladego Króla. Umarli wędrują w obie strony.");

        // Region cleared flavor lines
        Add5("REGION_CLEARED_1",
             "Сторожевые огни королевства сегодня ночью горят чуть ярче.",
             "Las hogueras del reino arden un poco más brillantes esta noche.",
             "Die Wachfeuer des Reichs brennen heute Nacht ein wenig heller.",
             "Les feux de garde du royaume brûlent un peu plus vif ce soir.",
             "Ognie strażnicze królestwa płoną tej nocy nieco jaśniej.");
        Add5("REGION_CLEARED_2",
             "Ещё одно имя вычеркнуто из реестра Бледного Короля.",
             "Un nombre más liberado del registro del Rey Pálido.",
             "Ein weiterer Name aus dem Register des Bleichen Königs gestrichen.",
             "Un nom de plus effacé du registre du Roi Pâle.",
             "Kolejne imię wykreślone z rejestru Bladego Króla.");
        Add5("REGION_CLEARED_3",
             "Этельгард помнит, что было отнято. Этельгард помнит, что было возвращено.",
             "Aethelgard recuerda lo que fue tomado. Aethelgard recuerda lo que fue devuelto.",
             "Aethelgard erinnert sich an das Genommene. Aethelgard erinnert sich an das Zurückgegebene.",
             "Aethelgard se souvient de ce qui fut pris. Aethelgard se souvient de ce qui fut rendu.",
             "Aethelgard pamięta, co zostało zabrane. Aethelgard pamięta, co zostało zwrócone.");

        // --- Batch 9: Tutorial hint fallbacks + interaction prompts ---
        Add5("Welcome to camp — your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
             "Добро пожаловать в лагерь — твой безопасный хаб. Подойди к слоту и нажми <b>F</b> чтобы осмотреть или построить. Миссии — на Доске Объявлений.",
             "Bienvenido al campamento, tu refugio. Acércate a un solar y pulsa <b>F</b> para inspeccionar o construir. Elige misiones en el Tablón.",
             "Willkommen im Lager — deinem sicheren Hub. Geh zu einem Bauplatz und drücke <b>F</b>. Missionen findest du am Anschlagbrett.",
             "Bienvenue au camp, ton refuge. Approche un emplacement et appuie sur <b>F</b>. Prends des missions au Panneau.",
             "Witaj w obozie — bezpiecznym schronieniu. Podejdź do miejsca i naciśnij <b>F</b>. Misje znajdziesz na Tablicy.");
        Add5("WASD to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.",
             "WASD — движение, мышь — обзор. Удерживай <b>SHIFT</b> для рывка сквозь атаки.",
             "WASD para moverte, ratón para mirar. Mantén <b>SHIFT</b> para esquivar.",
             "WASD zum Bewegen, Maus zum Umsehen. Halte <b>SHIFT</b>, um auszuweichen.",
             "WASD pour bouger, souris pour regarder. Maintiens <b>SHIFT</b> pour esquiver.",
             "WASD do ruchu, mysz do rozglądania. Trzymaj <b>SHIFT</b> aby zrobić unik.");
        Add5("Hold <b>LMB</b> to chain melee swings. Killing enemies grows the STACK — every 15 stacks adds a damage multiplier.",
             "Удерживай <b>ЛКМ</b> для серии ударов. Убийства растят СТЕК — каждые 15 добавляют множитель урона.",
             "Mantén <b>LMB</b> para encadenar golpes. Matar aumenta la PILA — cada 15 añade un multiplicador de daño.",
             "Halte <b>LMB</b> für Nahkampfketten. Kills erhöhen den STAPEL — je 15 gibt Schadensmultiplikator.",
             "Maintiens <b>LMB</b> pour enchaîner les coups. Tuer augmente la PILE — chaque 15 ajoute un multiplicateur.",
             "Trzymaj <b>LMB</b> aby łączyć cięcia. Zabójstwa zwiększają STOS — co 15 dodaje mnożnik obrażeń.");
        Add5("Hold <b>G</b> to aim a grenade — releases when you let go. Slows time while aiming.",
             "Удерживай <b>G</b> для прицела гранаты — бросок при отпускании. Замедляет время.",
             "Mantén <b>G</b> para apuntar granada — lanza al soltar. Ralentiza el tiempo.",
             "Halte <b>G</b> für Granatenzielen — Wurf beim Loslassen. Verlangsamt Zeit.",
             "Maintiens <b>G</b> pour viser une grenade — lâche pour lancer. Ralentit le temps.",
             "Trzymaj <b>G</b> aby wycelować granat — rzut przy puszczeniu. Zwalnia czas.");
        Add5("STACK = enemies near you. At 15+ you start dealing multiplied damage. At 30+ you become a typhoon — but you also lose acceleration.",
             "СТЕК = враги вокруг. С 15+ получаешь множитель урона. С 30+ — тайфун, но теряешь ускорение.",
             "PILA = enemigos cerca. Con 15+ multiplicas daño. Con 30+ eres un tifón, pero pierdes aceleración.",
             "STAPEL = Feinde in Nähe. Ab 15 Schadensmultiplikator. Ab 30 Taifun — aber ohne Beschleunigung.",
             "PILE = ennemis proches. À 15+ multiplicateur de dégâts. À 30+ tu deviens typhon, sans accélération.",
             "STOS = wrogowie w pobliżu. Od 15+ mnożnik obrażeń. Od 30+ tajfun, ale bez przyspieszenia.");
        Add5("ELITE windup detected. Dash (<b>SHIFT</b>) right as their flash peaks to trigger Perfect Dodge — guaranteed crit + slow-mo.",
             "Замах ЭЛИТЫ! Рывок (<b>SHIFT</b>) на пике вспышки — Идеальный Уклон, гарантированный крит и замедление.",
             "¡Preparación ÉLITE! Esquiva (<b>SHIFT</b>) en el pico del flash — Esquiva Perfecta, crítico + cámara lenta.",
             "ELITE holt aus! Ausweichen (<b>SHIFT</b>) im Blitzhoch — Perfekter Ausweich, Krit + Slow-Mo.",
             "Charge ÉLITE ! Esquive (<b>SHIFT</b>) au pic du flash — Esquive Parfaite, crit + slow-mo.",
             "Zamach ELITY! Unik (<b>SHIFT</b>) w szczycie błysku — Idealny Unik, kryt i slow-mo.");
        Add5("A staggered boss can be executed with F. A short cinematic + free kill. Do it whenever the prompt appears.",
             "Оглушённого босса можно казнить нажатием F. Короткая катсцена + бесплатное убийство. Делай, когда есть подсказка.",
             "Un jefe aturdido puede ejecutarse con F. Cinemática corta + muerte gratis. Hazlo cuando aparezca el aviso.",
             "Ein taumelnder Boss kann mit F hingerichtet werden. Kurze Zwischensequenz + freier Kill.",
             "Un boss étourdi peut être exécuté avec F. Cinématique courte + kill gratuit. Fais-le quand l'invite apparaît.",
             "Oszołomionego bossa można stracić klawiszem F. Krótka scenka + darmowe zabójstwo. Rób gdy pojawi się podpowiedź.");
        Add5("Stand on the corrupted totem and press <b>F</b> to purify it. A wave of enemies will spawn — survive to claim the region.",
             "Встань на осквернённый тотем и нажми <b>F</b> для очищения. Появится волна врагов — переживи её, чтобы захватить регион.",
             "Ponte en el tótem corrupto y pulsa <b>F</b> para purificar. Aparecerá una oleada de enemigos — sobrevive para reclamar la región.",
             "Stell dich auf den verderbten Totem und drücke <b>F</b>. Eine Feindwelle erscheint — überlebe, um die Region zu beanspruchen.",
             "Place-toi sur le totem corrompu et appuie sur <b>F</b>. Une vague apparaît — survis pour revendiquer la région.",
             "Stań na skalanym totemie i wciśnij <b>F</b>. Pojawi się fala wrogów — przeżyj by przejąć region.");
        Add5("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it — the next totem unlocks afterward.",
             "Активация тотема вызывает волну. Победи <b>всех</b> врагов для очищения — следующий тотем откроется затем.",
             "Activar un tótem invoca una oleada. Derrota a <b>todos</b> los enemigos — el siguiente tótem se abre después.",
             "Ein aktivierter Totem ruft eine Welle. Besiege <b>alle</b> Feinde — der nächste Totem wird danach freigeschaltet.",
             "Activer un totem invoque une vague. Vaincs <b>tous</b> les ennemis — le prochain totem se débloque.",
             "Aktywacja totemu przywołuje falę. Pokonaj <b>wszystkich</b> wrogów — następny totem się odblokuje.");
        Add5("Roadside altars summon a mini-boss on activation. Defeat it for a diamond + XP bonus. Optional but tempting.",
             "Придорожные алтари вызывают мини-босса. Победа даёт диаманты + XP. Опционально, но заманчиво.",
             "Los altares del camino invocan un mini-jefe. Derrótalo por diamantes + XP. Opcional pero tentador.",
             "Wegaltäre rufen einen Mini-Boss. Besiegen bringt Diamanten + XP. Optional aber verlockend.",
             "Les autels de bord de route invoquent un mini-boss. Vaincs-le pour diamants + XP. Optionnel mais tentant.",
             "Przydrożne ołtarze przywołują miniboosa. Pokonanie daje diamenty + PD. Opcjonalne, ale kuszące.");
        Add5("TIP: red flash on an enemy = incoming attack. DASH (SHIFT) through it to dodge.",
             "СОВЕТ: красная вспышка на враге = входящая атака. РЫВОК (SHIFT) сквозь неё для уклонения.",
             "PISTA: destello rojo en un enemigo = ataque entrante. ESQUIVA (SHIFT) para evitarla.",
             "TIPP: rotes Blinken beim Feind = eingehender Angriff. AUSWEICHEN (SHIFT) hindurch.",
             "ASTUCE : flash rouge sur un ennemi = attaque entrante. ESQUIVE (SHIFT) à travers.",
             "PORADA: czerwony błysk u wroga = nadchodzący cios. UNIK (SHIFT) przez niego.");
        Add5("Each level lets you pick one of three upgrades. Hover a card to read its effect, click to commit.",
             "Каждый уровень даёт выбор из трёх улучшений. Наведи на карту чтобы прочитать эффект, кликни чтобы взять.",
             "Cada nivel te deja elegir una de tres mejoras. Pasa el ratón para ver el efecto, clic para elegir.",
             "Jede Stufe erlaubt eine von drei Aufwertungen. Karte anschauen für Effekt, klicken zum Wählen.",
             "Chaque niveau te laisse choisir une amélioration parmi trois. Survole une carte pour l'effet, clique pour prendre.",
             "Każdy poziom daje wybór jednego z trzech ulepszeń. Najedź na kartę by zobaczyć efekt, kliknij by wybrać.");
        Add5("Diamonds are persistent currency. Carry them out alive — they're spent in the Shop on weapons, armor, and meta-upgrades.",
             "Диаманты — постоянная валюта. Вынеси их живым — они тратятся в Магазине на оружие, броню и мета-улучшения.",
             "Los diamantes son moneda persistente. Sácalos con vida — se gastan en la Tienda.",
             "Diamanten sind persistente Währung. Bring sie lebend heraus — für Shop-Ausrüstung.",
             "Les diamants sont une monnaie persistante. Sors-les vivant — pour la Boutique.",
             "Diamenty to trwała waluta. Wynieś je żywy — wydajesz je w Sklepie.");
        Add5("Enemies drop XP shards. Fill the XP bar to level up and pick a new upgrade.",
             "Враги роняют осколки опыта. Заполни шкалу опыта чтобы получить уровень и улучшение.",
             "Los enemigos sueltan fragmentos de XP. Llena la barra de XP para subir de nivel y elegir mejora.",
             "Feinde lassen EP-Splitter fallen. Fülle die EP-Leiste für Levelaufstieg + Aufwertung.",
             "Les ennemis lâchent des éclats d'XP. Remplis la barre pour monter de niveau et choisir une amélioration.",
             "Wrogowie upuszczają odłamki PD. Wypełnij pasek PD by awansować i wybrać ulepszenie.");
        Add5("Region cleared! Its neighbours are now Available. Chain conquests outward — the map opens as you go.",
             "Регион очищен! Соседние теперь Доступны. Захватывай цепочкой — карта открывается по мере продвижения.",
             "¡Región limpia! Sus vecinas están Disponibles. Encadena conquistas — el mapa se abre a medida.",
             "Region befreit! Nachbarn sind nun Verfügbar. Verkette Eroberungen — die Karte öffnet sich mit jedem Schritt.",
             "Région nettoyée ! Ses voisines sont maintenant Disponibles. Enchaîne les conquêtes — la carte s'ouvre au fur.",
             "Region oczyszczony! Sąsiednie są teraz Dostępne. Łańcuchowo zdobywaj — mapa otwiera się z każdym krokiem.");
        Add5("The Barracks is open! Walk over and press F to hire mercenaries — they'll conquer regions for you.",
             "Казарма открыта! Подойди и нажми F чтобы нанять наёмников — они будут захватывать регионы за тебя.",
             "¡El Cuartel está abierto! Acércate y pulsa F para contratar mercenarios — conquistarán regiones por ti.",
             "Die Kaserne ist offen! Geh hin und drücke F für Söldner — sie erobern Regionen für dich.",
             "La Caserne est ouverte ! Approche et appuie sur F pour engager des mercenaires — ils conquièrent pour toi.",
             "Koszary otwarte! Podejdź i wciśnij F by wynająć najemników — zdobędą regiony za ciebie.");
        Add5("Pick units + a tactic. Ambush is fast + risky, Assault is balanced, Siege is slow + safer. Win chance updates live.",
             "Выбери юнитов и тактику. Засада — быстро и рискованно, Штурм — сбалансированно, Осада — долго и безопаснее. Шанс победы обновляется вживую.",
             "Elige unidades y táctica. Emboscada rápida y arriesgada, Asalto equilibrado, Asedio lento y seguro.",
             "Wähle Einheiten + Taktik. Hinterhalt schnell aber riskant, Sturm ausgewogen, Belagerung langsam aber sicher.",
             "Choisis unités + tactique. Embuscade rapide + risquée, Assaut équilibré, Siège lent + plus sûr.",
             "Wybierz jednostki + taktykę. Zasadzka szybka i ryzykowna, Szturm zbalansowany, Oblężenie powolne i bezpieczniejsze.");
        Add5("Drag to pan, scroll to zoom. Click an available region to see its rewards and deploy when ready.",
             "Тяни чтобы двигать, колесо — зум. Клик по доступному региону — просмотр наград и отправка.",
             "Arrastra para desplazar, rueda para zoom. Clic en una región disponible para ver recompensas y desplegar.",
             "Ziehen zum Verschieben, Rad zum Zoomen. Klick auf verfügbare Region für Belohnungen + Einsatz.",
             "Fais glisser pour déplacer, molette pour zoomer. Clique une région disponible pour voir les récompenses.",
             "Przeciągaj by przesunąć, kółko myszy do zoomu. Kliknij dostępny region by zobaczyć nagrody.");
        Add5("Cleared encounter — bonus loot dropped at the camp center. Wipe more groups to stack rewards.",
             "Стычка зачищена — бонусный лут у центра лагеря. Зачищай больше групп для стакающихся наград.",
             "Encuentro limpio — botín extra en el centro del campamento. Limpia más grupos para acumular.",
             "Begegnung geräumt — Bonusbeute im Lagerzentrum. Räume mehr Gruppen für gestapelte Belohnungen.",
             "Rencontre nettoyée — butin bonus au centre du camp. Nettoie plus de groupes pour cumuler.",
             "Zaczyszczono spotkanie — bonusowy łup w centrum obozu. Zaczyść więcej grup by kumulować nagrody.");
        Add5("Spend diamonds to unlock and upgrade weapons & armor. Higher tiers boost your Power Score, which gates harder regions.",
             "Трать диаманты в Магазине на оружие и броню. Высокие тиры повышают Силу, что открывает сложнее регионы.",
             "Gasta diamantes en armas y armadura. Niveles altos aumentan tu Poder, que abre regiones más duras.",
             "Diamanten für Waffen + Rüstung. Höhere Stufen erhöhen Macht, was schwerere Regionen freischaltet.",
             "Dépense des diamants pour armes + armure. Tiers élevés augmentent ta Puissance, débloquant les régions dures.",
             "Wydawaj diamenty na broń i zbroję. Wyższe poziomy zwiększają Moc, otwierając trudniejsze regiony.");
        Add5("The Lumberjack's Hut generates LOGS per minute. Cheapest resource but every build needs some.",
             "Хижина Лесоруба даёт БРЁВНА в минуту. Самый дешёвый ресурс, но нужен для любой постройки.",
             "La Cabaña del Leñador genera TRONCOS por minuto. El recurso más barato, pero necesario en todo.",
             "Die Holzfällerhütte gibt STÄMME pro Minute. Günstigste Ressource — jeder Bau braucht sie.",
             "La Cabane du Bûcheron produit des BÛCHES par minute. Ressource la moins chère, indispensable.",
             "Chata Drwala produkuje KŁODY na minutę. Najtańszy surowiec, ale każda budowa go potrzebuje.");
        Add5("The Hunter's Cabin produces FOOD per minute — the rarest basic resource. Prioritise it before high-tier builds.",
             "Хижина Охотника даёт ЕДУ в минуту — самый редкий базовый ресурс. Прокачай её раньше построек высоких уровней.",
             "La Cabaña del Cazador da COMIDA por minuto — el recurso básico más raro. Prioridad antes de altos niveles.",
             "Die Jägerhütte gibt NAHRUNG pro Minute — die seltenste Basisressource. Priorität vor High-Tier-Bauten.",
             "La Cabane du Chasseur produit de la NOURRITURE — la ressource de base la plus rare. À prioriser.",
             "Chata Łowcy produkuje JEDZENIE — najrzadszy surowiec podstawowy. Priorytet przed wysokimi poziomami.");
        Add5("The Storage Vault raises your max Wood / Stone / Food capacity. Upgrade it BEFORE big builds so nothing overflows.",
             "Хранилище повышает максимум Дерева / Камня / Еды. Улучши ДО больших построек чтобы не переполнить.",
             "El Almacén sube la capacidad máxima de Madera / Piedra / Comida. Mejora ANTES de grandes construcciones.",
             "Das Lagergewölbe hebt die Max-Kapazität für Holz / Stein / Nahrung. VOR großen Bauten aufwerten.",
             "L'Entrepôt augmente ta capacité max de Bois / Pierre / Nourriture. Améliore AVANT les gros builds.",
             "Skarbiec zwiększa maks. pojemność Drewna / Kamienia / Jedzenia. Ulepsz PRZED dużymi budowami.");
        Add5("The Forge boosts your in-mission weapon damage by up to +15% at max level. Stacks with weapon tier.",
             "Кузня повышает урон оружия в миссии до +15% на макс. уровне. Стакается с тиром оружия.",
             "La Fragua aumenta el daño del arma en misión hasta +15% al máximo. Se acumula con nivel de arma.",
             "Die Schmiede erhöht Waffenschaden in Missionen um bis zu +15%. Kumuliert mit Waffenstufe.",
             "La Forge augmente les dégâts d'arme en mission jusqu'à +15% au max. Cumule avec le niveau d'arme.",
             "Kuźnia zwiększa obrażenia broni w misji do +15% na maks. Kumuluje się z poziomem broni.");

        // Interaction prompts (PROMPT_* keys used at NPC/object interactions)
        Add5("PROMPT_OPEN_CHEST",           "[E] Открыть сундук",      "[E] Abrir cofre",           "[E] Truhe öffnen",           "[E] Ouvrir le coffre",         "[E] Otwórz skrzynię");
        Add5("PROMPT_ACTIVATE_ALTAR",       "[F] Активировать Древний Алтарь","[F] Activar Altar Antiguo","[F] Alten Altar aktivieren","[F] Activer l'Autel Ancien","[F] Aktywuj Starożytny Ołtarz");
        Add5("PROMPT_INSPECT_BUILDING",     "[F] Осмотр: {0}",         "[F] Inspeccionar: {0}",     "[F] Untersuchen: {0}",       "[F] Inspecter : {0}",          "[F] Zbadaj: {0}");
        Add5("PROMPT_OPEN_MAP",             "[E] Открыть карту",       "[E] Abrir mapa",            "[E] Karte öffnen",           "[E] Ouvrir la carte",          "[E] Otwórz mapę");
        Add5("PROMPT_OPEN_BOARD",           "Нажми E чтобы открыть доску","Pulsa E para abrir el tablón","E drücken für die Tafel","Appuie sur E pour le panneau","Naciśnij E by otworzyć tablicę");
        Add5("PROMPT_TALK_STRANGER",        "[E] Поговорить с незнакомцем","[E] Hablar con desconocido","[E] Mit Fremdem sprechen","[E] Parler à l'inconnu",     "[E] Porozmawiaj z nieznajomym");
        Add5("PROMPT_PET_CAT",              "[E] Погладить кота",      "[E] Acariciar gato",        "[E] Katze streicheln",       "[E] Caresser le chat",         "[E] Pogłaszcz kota");
        Add5("PROMPT_EVACUATE",             "Нажми E чтобы эвакуироваться","Pulsa E para evacuar",  "E drücken zur Evakuierung",  "Appuie sur E pour évacuer",    "Naciśnij E by ewakuować");
        Add5("PROMPT_MOUNT_HORSE",          "[E] Оседлать коня и бежать","[E] Montar caballo y huir","[E] Pferd besteigen und fliehen","[E] Monter le cheval et fuir","[E] Wsiądź na konia i uciekaj");
        Add5("PROMPT_EVACUATE_OR_STOW",     "[E] Эвакуация   ·   [{0}] Сложить припасы в повозку","[E] Evacuar   ·   [{0}] Guardar provisiones en el carro","[E] Evakuieren   ·   [{0}] Vorräte im Karren verstauen","[E] Évacuer   ·   [{0}] Ranger les vivres dans la charrette","[E] Ewakuacja   ·   [{0}] Schowaj zapasy do wozu");
        Add5("PROMPT_STOWED",               "Сложено {0} припасов — они уцелеют, если ты погибнешь","Guardadas {0} provisiones: a salvo si caes","{0} Vorräte verstaut — sicher, falls du fällst","{0} vivres rangés — à l'abri si tu tombes","Schowano {0} zapasów — przetrwają twoją śmierć");
        Add5("PROMPT_STOW_NOTHING",         "Нечего складывать",       "No hay nada que guardar",   "Nichts zu verstauen",        "Rien à ranger",                "Nie ma czego chować");
        Add5("HAUL_MEAGRE",                 "Разграблено",             "Saqueado",                  "Ausgeplündert",              "Pillé",                        "Splądrowane");
        Add5("HAUL_FAIR",                   "Найдены припасы",         "Provisiones halladas",      "Vorräte gefunden",           "Vivres trouvés",               "Znaleziono zapasy");
        Add5("HAUL_RICH",                   "Богатый схрон",           "Un rico alijo",             "Ein reicher Hort",           "Une riche cache",              "Bogata skrytka");
        Add5("HAUL_HOARD",                  "Клад!",                   "¡Un tesoro!",               "Ein Schatz!",                "Un trésor !",                  "Skarb!");
        Add5("ELIAS_HELMET_GIVE",          "Элиас: {0} алмазов. Пусть кузнец закалит твой шлем перед выходом — это дёшево и остаётся с тобой.","Elias: {0} diamantes. Que el herrero temple tu yelmo antes de partir: es barato y te acompaña.","Elias: {0} Diamanten. Lass den Schmied deinen Helm härten, bevor du aufbrichst.","Elias : {0} diamants. Fais tremper ton heaume avant de partir.","Elias: {0} diamentów. Niech kowal zahartuje twój hełm przed wymarszem.");
        Add5("GUIDE_TALK_ELIAS_HELMET",     "Поговори с Элиасом перед выходом","Habla con Elias antes de partir","Sprich mit Elias, bevor du aufbrichst","Parle à Elias avant de partir","Porozmawiaj z Eliasem przed wymarszem");
        Add5("GUIDE_UPGRADE_HELMET",        "Улучши шлем в магазине",  "Mejora un yelmo en la tienda","Rüste einen Helm im Laden auf","Améliore un heaume à la boutique","Ulepsz hełm w sklepie");
        Add5("STEP_HELMET_CATEGORY_TITLE",  "Шлемы",                   "Yelmos",                    "Helme",                      "Heaumes",                      "Hełmy");
        Add5("STEP_HELMET_CATEGORY_BODY",   "Снаряжение разделено по слотам. Открой шлемы.","El equipo se ordena por ranura. Abre los yelmos.","Ausrüstung ist nach Slots sortiert. Öffne die Helme.","L'équipement est trié par emplacement. Ouvre les heaumes.","Ekwipunek podzielony jest na sloty. Otwórz hełmy.");
        Add5("STEP_HELMET_PICK_TITLE",      "Выбери шлем",             "Elige un yelmo",            "Wähle einen Helm",           "Choisis un heaume",            "Wybierz hełm");
        Add5("STEP_HELMET_PICK_BODY",       "Выбери любой, чтобы увидеть характеристики.","Elige uno para ver sus estadísticas.","Wähle einen, um die Werte zu sehen.","Choisis-en un pour voir ses stats.","Wybierz jeden, by zobaczyć statystyki.");
        Add5("STEP_HELMET_BUY_TITLE",       "Закали его",              "Témplalo",                  "Härte ihn",                  "Trempe-le",                    "Zahartuj go");
        Add5("STEP_HELMET_BUY_BODY",        "Каждый уровень стоит алмазы и навсегда поднимает броню.","Cada nivel cuesta diamantes y sube la armadura para siempre.","Jede Stufe kostet Diamanten und erhöht die Rüstung dauerhaft.","Chaque niveau coûte des diamants et augmente l'armure définitivement.","Każdy poziom kosztuje diamenty i trwale zwiększa pancerz.");
        Add5("STEP_HELMET_DONE_TITLE",      "Готово",                  "Listo",                     "Fertig",                     "Terminé",                      "Gotowe");
        Add5("STEP_HELMET_DONE_BODY",       "Эта броня теперь твоя в каждом забеге. Возвращайся в лагерь.","Esa armadura es tuya en cada partida. Vuelve al campamento.","Diese Rüstung gehört dir in jedem Lauf. Kehr ins Lager zurück.","Cette armure est à toi à chaque partie. Rentre au camp.","Ten pancerz jest twój w każdym biegu. Wracaj do obozu.");
        Add5("PARRY",                       "ПАРИРОВАНИЕ!",            "¡PARADA!",                  "PARIERT!",                   "PARADE !",                     "PARADA!");
        Add5("RITUAL_PROMPT", "Удерживай [E], чтобы зажечь жаровню  (осталось {0})", "Mantén [E] para encender el brasero  (quedan {0})", "Halte [E], um das Kohlebecken zu entzünden  (noch {0})", "Maintiens [E] pour allumer le brasier  (reste {0})", "Przytrzymaj [E], by zapalić palenisko  (zostało {0})");
        Add5("RITUAL_CHANNEL", "ЗАЖИГАЕШЬ ЖАРОВНЮ", "ENCENDIENDO EL BRASERO", "KOHLEBECKEN ENTZÜNDEN", "ALLUMAGE DU BRASIER", "ZAPALANIE PALENISKA");
        Add5("RITUAL_BROKEN", "ПЛАМЯ ПОГАСЛО", "LA LLAMA SE APAGA", "DIE FLAMME ERLISCHT", "LA FLAMME S'ÉTEINT", "PŁOMIEŃ GAŚNIE");
        Add5("RITUAL_LIT", "ЖАРОВНЯ {0} ИЗ {1}", "BRASERO {0} DE {1}", "KOHLEBECKEN {0} VON {1}", "BRASIER {0} SUR {1}", "PALENISKO {0} Z {1}");
        Add5("RITUAL_CLEANSED_TITLE", "ПРОКЛЯТИЕ СПАЛО", "LA MALDICIÓN SE ROMPE", "DER FLUCH BRICHT", "LA MALÉDICTION SE BRISE", "KLĄTWA PRYSŁA");
        Add5("RITUAL_CLEANSED_BODY", "Монолит затих.  +{0} алмазов", "El monolito calla.  +{0} diamantes", "Der Monolith verstummt.  +{0} Diamanten", "Le monolithe se tait.  +{0} diamants", "Monolit milknie.  +{0} diamentów");
        Add5("ALTAR_FATE_PROMPT", "[E] Пожертвовать алтарю {0} алмазов", "[E] Ofrecer {0} diamantes al altar", "[E] Dem Altar {0} Diamanten opfern", "[E] Offrir {0} diamants à l'autel", "[E] Ofiaruj ołtarzowi {0} diamentów");
        Add5("ALTAR_FATE_TOO_POOR", "Алтарь просит {0} алмазов", "El altar pide {0} diamantes", "Der Altar verlangt {0} Diamanten", "L'autel demande {0} diamants", "Ołtarz żąda {0} diamentów");
        Add5("ALTAR_FATE_MOCKERY_TITLE", "БОГИ СМЕЮТСЯ", "LOS DIOSES RÍEN", "DIE GÖTTER LACHEN", "LES DIEUX RIENT", "BOGOWIE SIĘ ŚMIEJĄ");
        Add5("ALTAR_FATE_MOCKERY_BODY", "Кости и пепел. Больше ничего.", "Huesos y ceniza. Nada más.", "Knochen und Asche. Sonst nichts.", "Des os et de la cendre. Rien d'autre.", "Kości i popiół. Nic więcej.");
        Add5("ALTAR_FATE_CURSE_TITLE", "СКВЕРНА", "CORRUPCIÓN", "VERDERBNIS", "SOUILLURE", "SKAZA");
        Add5("ALTAR_FATE_CURSE_BODY", "Ноги наливаются свинцом на {0} с.", "Tus piernas pesan durante {0} s.", "Deine Beine sind {0} s lang Blei.", "Tes jambes pèsent du plomb pendant {0} s.", "Nogi ciążą przez {0} s.");
        Add5("ALTAR_FATE_AMBUSH_TITLE", "ЛОВУШКА", "UNA TRAMPA", "EINE FALLE", "UN PIÈGE", "PUŁAPKA");
        Add5("ALTAR_FATE_AMBUSH_BODY", "Что-то ждало внутри камня.", "Algo esperaba dentro de la piedra.", "Etwas wartete im Stein.", "Quelque chose attendait dans la pierre.", "Coś czekało w kamieniu.");
        Add5("ALTAR_FATE_ALMS_TITLE", "МИЛОСТЫНЯ", "LIMOSNA", "ALMOSEN", "AUMÔNE", "JAŁMUŻNA");
        Add5("ALTAR_FATE_ALMS_BODY", "Половина возвращается.  +{0}", "Vuelve la mitad.  +{0}", "Die Hälfte kommt zurück.  +{0}", "La moitié revient.  +{0}", "Połowa wraca.  +{0}");
        Add5("ALTAR_FATE_GIFT_TITLE", "ДАР ДРЕВНИХ", "DON DE LOS ANTIGUOS", "GABE DER ALTEN", "DON DES ANCIENS", "DAR PRADAWNYCH");
        Add5("ALTAR_FATE_GIFT_BODY", "Выбери силу.", "Elige un poder.", "Wähle eine Kraft.", "Choisis un pouvoir.", "Wybierz moc.");
        Add5("ALTAR_FATE_WRATH_TITLE", "ГНЕВ КОРОЛЯ", "IRA DEL REY", "ZORN DES KÖNIGS", "COURROUX DU ROI", "GNIEW KRÓLA");
        Add5("ALTAR_FATE_WRATH_BODY", "Двойной урон на {0} с.", "Daño doble durante {0} s.", "Doppelter Schaden für {0} s.", "Dégâts doublés pendant {0} s.", "Podwójne obrażenia przez {0} s.");
        Add5("ALTAR_FATE_MAGNET_TITLE", "АНОМАЛИЯ", "ANOMALÍA", "ANOMALIE", "ANOMALIE", "ANOMALIA");
        Add5("ALTAR_FATE_MAGNET_BODY", "Весь регион летит к тебе.", "Toda la región viene a ti.", "Die ganze Region kommt zu dir.", "Toute la région vient à toi.", "Cały region leci do ciebie.");
        Add5("PUNISH",                      "НАКАЗАНИЕ!",              "¡CASTIGO!",                 "BESTRAFT!",                  "PUNITION !",                   "KARA!");
        Add5("BACKSTAB",                    "УДАР В СПИНУ!",           "¡POR LA ESPALDA!",          "RÜCKENSTICH!",               "DANS LE DOS !",                "CIOS W PLECY!");
        Add5("PRESS_ANY_KEY",               "Нажми любую клавишу, чтобы продолжить","Pulsa cualquier tecla para continuar","Beliebige Taste zum Fortfahren","Appuie sur une touche pour continuer","Naciśnij dowolny klawisz, by kontynuować");
        Add5("PROMPT_TALK_ELIAS",           "[E] Поговорить с Элиасом","[E] Hablar con Elias",      "[E] Mit Elias sprechen",     "[E] Parler à Elias",           "[E] Porozmawiaj z Eliasem");
        Add5("PROMPT_ENTER_SHOP",           "Нажми E чтобы зайти в магазин","Pulsa E para entrar a la tienda","E drücken für den Laden","Appuie sur E pour entrer","Naciśnij E by wejść do sklepu");
        Add5("TUTORIAL_TIP_DEFAULT",        "СОВЕТ",                   "PISTA",                     "TIPP",                       "ASTUCE",                       "PORADA");
        Add5("MISSION_DONE_TAG",            "ГОТОВО",                  "HECHO",                     "ERLEDIGT",                   "FAIT",                         "ZROBIONE");

        // --- Batch 10: Stranger + Forge-mother + region cinematic HUD ---
        Add5("DLG_STRANGER_1",
             "Незнакомец: От тебя пахнет вратами Этельгарда. Я знал их когда-то.",
             "Desconocido: Hueles a las puertas de Aethelgard. Las conocí alguna vez.",
             "Fremder: Du riechst nach den Toren Aethelgards. Ich kannte sie einst.",
             "Étranger : Tu sens les portes d'Aethelgard. Je les ai connues, jadis.",
             "Nieznajomy: Pachniesz bramami Aethelgardu. Znałem je kiedyś.");
        Add5("DLG_STRANGER_2",
             "Незнакомец: Осколки эфира — не кристаллы, друг. Это были звёзды. Они упали, когда закончились молитвы.",
             "Desconocido: Los fragmentos de éter no son cristales, amigo. Eran estrellas. Cayeron cuando se acabaron las plegarias.",
             "Fremder: Ätherscherben sind keine Kristalle, Freund. Es waren Sterne. Sie fielen, als uns die Gebete ausgingen.",
             "Étranger : Les éclats d'éther ne sont pas des cristaux, ami. C'étaient des étoiles. Elles tombèrent quand nos prières furent épuisées.",
             "Nieznajomy: Odłamki eteru to nie kryształy, przyjacielu. To były gwiazdy. Spadły, gdy skończyły się modlitwy.");
        Add5("DLG_STRANGER_3",
             "Незнакомец: Я просто чиню телегу. Не смотри на меня так. Телега правда сломана.",
             "Desconocido: Solo remiendo un carro. No me mires así. El carro está roto de verdad.",
             "Fremder: Ich flicke bloß einen Karren. Schau mich nicht so an. Der Karren ist wirklich kaputt.",
             "Étranger : Je répare juste une charrette. Ne me regarde pas comme ça. Elle est vraiment cassée.",
             "Nieznajomy: Naprawiam tylko wóz. Nie patrz tak. Wóz naprawdę jest zepsuty.");
        Add5("DLG_STRANGER_4",
             "Незнакомец: Был когда-то стяг. Чёрное на золотом. Теперь сгорел. Найдёшь клочок — принеси.",
             "Desconocido: Hubo un estandarte una vez. Negro sobre oro. Quemado ya. Si hallas un jirón, tráelo.",
             "Fremder: Es gab einst ein Banner. Schwarz auf Gold. Verbrannt jetzt. Findest du ein Stück, bring es her.",
             "Étranger : Il y avait un étendard, jadis. Noir sur or. Brûlé maintenant. Si tu en trouves un lambeau, apporte-le.",
             "Nieznajomy: Był kiedyś sztandar. Czarne na złocie. Teraz spalony. Znajdź strzęp — przynieś.");
        Add5("DLG_STRANGER_5",
             "Незнакомец: Каждый, кого ты там убиваешь, был одним из нас. Ты не ошибаешься. Просто будь тем, кто помнит.",
             "Desconocido: Cada uno que matas ahí fuera fue uno de nosotros. No te equivocas al hacerlo. Sé el que recuerda.",
             "Fremder: Jeder, den du da draußen tötest, war einst einer von uns. Du liegst nicht falsch. Sei nur der, der sich erinnert.",
             "Étranger : Chaque homme que tu tues là-bas fut l'un des nôtres. Tu n'as pas tort de le faire. Sois seulement celui qui se souvient.",
             "Nieznajomy: Każdy, którego tam zabijasz, był jednym z nas. Nie mylisz się. Bądź tym, który pamięta.");
        Add5("DLG_FORGE_MOTHER_1",
             "[Ковалиха кивает на наковальню. Молот ждёт тебя.]",
             "[La herrera asiente hacia el yunque. El martillo te espera.]",
             "[Die Schmiedin nickt zum Amboss. Der Hammer wartet auf dich.]",
             "[La forgeronne fait un signe vers l'enclume. Le marteau t'attend.]",
             "[Kowalka kiwa głową w stronę kowadła. Młot na ciebie czeka.]");
        Add5("DLG_FORGE_MOTHER_2",
             "[Она прижимает три пальца к губам, потом к твоему плечу. Её сыновья. Теперь — ты.]",
             "[Ella presiona tres dedos a sus labios, luego a tu hombro. Sus hijos. Ahora tú.]",
             "[Sie drückt drei Finger auf den Mund, dann auf deine Schulter. Ihre Söhne. Jetzt du.]",
             "[Elle presse trois doigts à sa bouche, puis à ton épaule. Ses fils. Maintenant, toi.]",
             "[Przyciska trzy palce do ust, potem do twojego ramienia. Jej synowie. Teraz — ty.]");

        // Region cinematic HUD strings
        Add5("UNKNOWN REGION",             "НЕИЗВЕСТНЫЙ РЕГИОН",     "REGIÓN DESCONOCIDA",     "UNBEKANNTE REGION",     "RÉGION INCONNUE",     "NIEZNANY REGION");
        Add5("PURIFY THE CORRUPTED TOTEMS","ОЧИСТИ ЗАРАЖЁННЫЕ ТОТЕМЫ","PURIFICA LOS TÓTEMS CORRUPTOS","REINIGE DIE VERDERBTEN TOTEMS","PURIFIE LES TOTEMS CORROMPUS","OCZYŚĆ SKALANE TOTEMY");
        Add5("Press <b>SPACE</b> to Skip", "Нажми <b>ПРОБЕЛ</b> чтобы пропустить","Pulsa <b>ESPACIO</b> para saltar","<b>LEERTASTE</b> zum Überspringen","Appuie sur <b>ESPACE</b> pour passer","Naciśnij <b>SPACJĘ</b> by pominąć");
        Add5("REGION CONQUERED",           "РЕГИОН ЗАВОЁВАН",        "REGIÓN CONQUISTADA",     "REGION EROBERT",        "RÉGION CONQUISE",     "REGION PODBITY");
        Add5("THE CURSE HAS BEEN LIFTED",  "ПРОКЛЯТИЕ СНЯТО",        "LA MALDICIÓN HA SIDO LEVANTADA","DER FLUCH IST GEBROCHEN","LA MALÉDICTION EST LEVÉE","KLĄTWA ZOSTAŁA ZDJĘTA");
        Add5("SLAY THE OVERLORD!",         "УБЕЙ ВЛАДЫКУ!",          "¡MATA AL SEÑOR SUPREMO!","TÖTE DEN OBERHERRN!",   "TUE LE SUZERAIN !",   "ZABIJ WŁADCĘ!");
        Add5("SURVIVE THE SWARM!",         "ВЫЖИВИ ПРОТИВ РОЯ!",     "¡SOBREVIVE AL ENJAMBRE!","ÜBERLEBE DEN SCHWARM!", "SURVIS À L'ESSAIM !", "PRZEŻYJ ROJ!");
        Add5("SKELETON OVERLORD",          "СКЕЛЕТ-ВЛАДЫКА",         "SEÑOR ESQUELETO",        "SKELETT-OBERHERR",      "SUZERAIN SQUELETTE",  "WŁADCA SZKIELETÓW");
        Add5("[F] PURIFY TOTEM",           "[F] ОЧИСТИТЬ ТОТЕМ",     "[F] PURIFICAR TÓTEM",    "[F] TOTEM REINIGEN",    "[F] PURIFIER LE TOTEM","[F] OCZYŚĆ TOTEM");

        // Extraction / codex prompts
        Add5("Press E to Return to Camp",  "Нажми E чтобы вернуться в лагерь","Pulsa E para volver al campamento","E drücken zur Rückkehr ins Lager","Appuie sur E pour revenir au camp","Naciśnij E by wrócić do obozu");
        Add5("[E] Read scroll",            "[E] Прочитать свиток",   "[E] Leer pergamino",     "[E] Schriftrolle lesen","[E] Lire le parchemin","[E] Przeczytaj zwój");
        Add5("No scrolls recovered yet...","Свитков пока не найдено...","Ningún pergamino recuperado aún...","Noch keine Schriftrollen geborgen...","Aucun parchemin récupéré...","Nie odnaleziono jeszcze zwojów...");
        Add5("This scroll has not been recovered.","Этот свиток ещё не найден.","Este pergamino aún no ha sido recuperado.","Diese Schriftrolle wurde noch nicht geborgen.","Ce parchemin n'a pas été récupéré.","Ten zwój nie został odnaleziony.");

        // Region rewards popup
        Add5("REGION REWARDS",             "НАГРАДЫ ЗА РЕГИОН",       "RECOMPENSAS DE REGIÓN",  "REGION-BELOHNUNGEN",    "RÉCOMPENSES DE RÉGION","NAGRODY REGIONU");
        Add5("Wood",                       "Дерево",                  "Madera",                 "Holz",                  "Bois",                "Drewno");
        Add5("Stone",                      "Камень",                  "Piedra",                 "Stein",                 "Pierre",              "Kamień");
        Add5("Food",                       "Еда",                     "Comida",                 "Nahrung",               "Nourriture",          "Jedzenie");
        Add5("Diamonds",                   "Диаманты",                "Diamantes",              "Diamanten",             "Diamants",            "Diamenty");
        Add5("Diamond",                    "Диамант",                 "Diamante",               "Diamant",               "Diamant",             "Diament");

        // Shop level tag + level-up milestone
        Add5("MILESTONE_LEVEL_HP",         "РУБЕЖ УР.{0}: +10 макс. HP","HITO NV.{0}: +10 PV máx.","MEILENSTEIN LV{0}: +10 max. LP","JALON NIV.{0} : +10 PV max","KAMIEŃ MILOWY POZ.{0}: +10 maks. PŻ");
        Add5("SHOP_ITEM_LEVEL_TAG",        "(Ур. {0}/{1})",           "(Nv. {0}/{1})",          "(Stufe {0}/{1})",       "(Niv. {0}/{1})",      "(Poz. {0}/{1})");
        Add5("SHOP_NEED_MORE_DIAMONDS",    "Нужно +{0} диамантов",    "Faltan +{0} diamantes",  "Fehlen +{0} Diamanten", "Il manque +{0} diamants","Brakuje +{0} diamentów");

        // --- Batch 11: Elias dialogue (all 24 lines) ---
        Add5("Elias: The Blight never sleeps. Neither should we.",
             "Элиас: Порча никогда не спит. И нам нельзя.",
             "Elias: La Plaga nunca duerme. Nosotros tampoco deberíamos.",
             "Elias: Der Verfall schläft nie. Wir sollten es auch nicht.",
             "Elias : Le Fléau ne dort jamais. Nous non plus.",
             "Elias: Skaza nigdy nie śpi. Ani my nie powinniśmy.");
        Add5("Elias: Keep your blade sharp. The outlands are unforgiving.",
             "Элиас: Держи клинок острым. Пустоши не прощают.",
             "Elias: Mantén tu hoja afilada. Las tierras exteriores no perdonan.",
             "Elias: Halt deine Klinge scharf. Das Ödland verzeiht nicht.",
             "Elias : Garde ta lame affûtée. Les terres sauvages ne pardonnent pas.",
             "Elias: Trzymaj ostrze ostre. Pustkowia nie wybaczają.");
        Add5("Elias: I smell ash on the wind today...",
             "Элиас: Сегодня на ветру чую пепел...",
             "Elias: Hoy huelo ceniza en el viento...",
             "Elias: Heute rieche ich Asche im Wind...",
             "Elias : Aujourd'hui je sens la cendre dans le vent...",
             "Elias: Dziś czuję popiół na wietrze...");
        Add5("Elias: If you find any ancient scrolls out there, bring them to me.",
             "Элиас: Найдёшь древние свитки — принеси их мне.",
             "Elias: Si encuentras pergaminos antiguos, tráemelos.",
             "Elias: Findest du alte Schriftrollen, bring sie mir.",
             "Elias : Si tu trouves d'anciens parchemins, apporte-les moi.",
             "Elias: Znajdziesz starożytne zwoje — przynieś je.");
        Add5("Elias: Aethelgard will rise again. I feel it.",
             "Элиас: Этельгард восстанет вновь. Я это чувствую.",
             "Elias: Aethelgard se alzará de nuevo. Lo siento.",
             "Elias: Aethelgard wird sich erheben. Ich spüre es.",
             "Elias : Aethelgard se relèvera. Je le sens.",
             "Elias: Aethelgard powstanie na nowo. Czuję to.");
        Add5("Elias: Listen closely. This camp won't survive on scraps forever.",
             "Элиас: Слушай внимательно. Лагерь не выживет на объедках вечно.",
             "Elias: Escucha bien. Este campamento no sobrevivirá con sobras para siempre.",
             "Elias: Hör gut zu. Dieses Lager überlebt nicht ewig von Resten.",
             "Elias : Écoute bien. Ce camp ne survivra pas éternellement de restes.",
             "Elias: Słuchaj uważnie. Ten obóz nie przetrwa wiecznie na resztkach.");
        Add5("Elias: The skeletons you fought? They are the cursed remains of Aethelgard's royal guard.",
             "Элиас: Скелеты, с которыми ты дрался? Это проклятые останки королевской гвардии Этельгарда.",
             "Elias: ¿Los esqueletos que combatiste? Son los restos malditos de la guardia real de Aethelgard.",
             "Elias: Die Skelette, gegen die du gekämpft hast? Verfluchte Reste der königlichen Garde.",
             "Elias : Les squelettes contre lesquels tu combats ? Les restes maudits de la garde royale.",
             "Elias: Szkielety, z którymi walczyłeś? To przeklęte szczątki królewskiej gwardii.");
        Add5("Elias: Centuries ago, the Ashen Blight ruined this kingdom. We must reclaim the 24 lost provinces.",
             "Элиас: Столетия назад Пепельная Порча уничтожила это королевство. Мы должны вернуть 24 потерянные провинции.",
             "Elias: Hace siglos, la Plaga Cenicienta arruinó este reino. Debemos recuperar las 24 provincias.",
             "Elias: Vor Jahrhunderten ruinierte der Aschverfall dieses Reich. Wir müssen die 24 Provinzen zurückholen.",
             "Elias : Il y a des siècles, le Fléau de Cendre a ruiné ce royaume. Il faut reprendre les 24 provinces.",
             "Elias: Wieki temu Popielna Skaza zniszczyła to królestwo. Musimy odzyskać 24 utracone prowincje.");
        Add5("Elias: Build me a drafting table here later, and I will chart a safe path to the forests.",
             "Элиас: Построй мне чертёжный стол — и я проложу безопасный путь к лесам.",
             "Elias: Constrúyeme una mesa de dibujo aquí, y trazaré una senda segura a los bosques.",
             "Elias: Bau mir hier einen Zeichentisch, dann kartiere ich einen sicheren Pfad zu den Wäldern.",
             "Elias : Construis-moi une table à dessin, et je tracerai une route sûre vers les forêts.",
             "Elias: Zbuduj mi stół kreślarski, a wytyczę bezpieczną drogę do lasów.");
        Add5("Elias: The new table is perfect. I've charted the first 8 regions on the map behind me.",
             "Элиас: Новый стол — идеален. Я нанёс первые 8 регионов на карту позади меня.",
             "Elias: La mesa nueva es perfecta. He trazado las primeras 8 regiones en el mapa.",
             "Elias: Der neue Tisch ist perfekt. Ich habe die ersten 8 Regionen kartiert.",
             "Elias : La nouvelle table est parfaite. J'ai cartographié les 8 premières régions.",
             "Elias: Nowy stół jest idealny. Naniosłem pierwsze 8 regionów na mapę.");
        Add5("Elias: Interact with the table to plan your assaults. We need those territories back.",
             "Элиас: Взаимодействуй со столом, чтобы планировать штурмы. Эти территории нужно вернуть.",
             "Elias: Interactúa con la mesa para planear tus asaltos. Necesitamos esos territorios.",
             "Elias: Nutze den Tisch, um Angriffe zu planen. Wir brauchen diese Gebiete zurück.",
             "Elias : Utilise la table pour planifier tes assauts. Nous devons reprendre ces terres.",
             "Elias: Użyj stołu do planowania ataków. Musimy odzyskać te terytoria.");
        Add5("Elias: You survived your first conquest. I knew you had the spark.",
             "Элиас: Ты пережил своё первое завоевание. Я знал — в тебе есть искра.",
             "Elias: Sobreviviste a tu primera conquista. Sabía que tenías la chispa.",
             "Elias: Du hast deine erste Eroberung überlebt. Ich wusste, du hast den Funken.",
             "Elias : Tu as survécu à ta première conquête. Je savais que tu avais l'étincelle.",
             "Elias: Przeżyłeś swój pierwszy podbój. Wiedziałem, że masz iskrę.");
        Add5("Elias: Did you notice the black ash falling in the woods? That is the physical form of the Blight.",
             "Элиас: Заметил чёрный пепел, что падает в лесах? Это физическая форма Порчи.",
             "Elias: ¿Notaste la ceniza negra cayendo en los bosques? Es la forma física de la Plaga.",
             "Elias: Hast du den schwarzen Aschefall in den Wäldern bemerkt? Das ist die physische Form des Verfalls.",
             "Elias : As-tu remarqué la cendre noire tombant dans les bois ? C'est la forme physique du Fléau.",
             "Elias: Zauważyłeś czarny popiół spadający w lasach? To fizyczna forma Skazy.");
        Add5("Elias: It corrupts the land and the minds of those who fall in battle. Stay vigilant.",
             "Элиас: Она разлагает землю и разум павших. Будь бдителен.",
             "Elias: Corrompe la tierra y las mentes de los caídos. Mantente alerta.",
             "Elias: Sie verdirbt Land und Geist der Gefallenen. Bleib wachsam.",
             "Elias : Il corrompt la terre et l'esprit des tombés. Reste vigilant.",
             "Elias: Skaża ziemię i umysły poległych. Bądź czujny.");
        Add5("Elias: You fight like a demon. It reminds me of the old days...",
             "Элиас: Ты бьёшься как демон. Напоминает старые времена...",
             "Elias: Peleas como un demonio. Me recuerda los viejos días...",
             "Elias: Du kämpfst wie ein Dämon. Erinnert mich an die alten Tage...",
             "Elias : Tu combats comme un démon. Ça me rappelle les vieux jours...",
             "Elias: Walczysz jak demon. Przypomina mi to dawne czasy...");
        Add5("Elias: I wasn't always a ragged scout. I was the Chief Cartographer of Aethelgard.",
             "Элиас: Я не всегда был обтрёпанным разведчиком. Я был Главным Картографом Этельгарда.",
             "Elias: No siempre fui un explorador andrajoso. Fui el Cartógrafo Jefe de Aethelgard.",
             "Elias: Ich war nicht immer ein zerlumpter Späher. Ich war Chefkartograph Aethelgards.",
             "Elias : Je n'ai pas toujours été un éclaireur en haillons. J'étais Cartographe en Chef d'Aethelgard.",
             "Elias: Nie zawsze byłem obszarpanym zwiadowcą. Byłem Głównym Kartografem Aethelgardu.");
        Add5("Elias: I drew the very borders you now bleed to reclaim. It breaks my heart to see them ruined.",
             "Элиас: Я чертил те самые границы, за которые ты сейчас проливаешь кровь. Сердце разрывается.",
             "Elias: Yo tracé las fronteras que ahora sangras por reclamar. Se me parte el corazón verlas rotas.",
             "Elias: Ich zeichnete jene Grenzen, für die du nun blutest. Es bricht mir das Herz.",
             "Elias : J'ai tracé les frontières mêmes pour lesquelles tu saignes. Cela me brise le cœur.",
             "Elias: To ja rysowałem te granice, o które teraz krwawisz. Serce mi się kraje.");
        Add5("Elias: The alchemical lab is complete. The reagents cleared the faded ink on the parchments.",
             "Элиас: Алхимическая лаборатория готова. Реагенты проявили выцветшие чернила на пергаментах.",
             "Elias: El laboratorio alquímico está listo. Los reactivos revelaron la tinta borrada.",
             "Elias: Das Alchemielabor ist fertig. Die Reagenzien enthüllten verblasste Tinte.",
             "Elias : Le laboratoire alchimique est prêt. Les réactifs ont révélé l'encre effacée.",
             "Elias: Laboratorium alchemiczne gotowe. Odczynniki ujawniły wyblakły atrament.");
        Add5("Elias: The Autumn Vales are now open to you. The woods there have burned to rust, and the dust hides more than leaves.",
             "Элиас: Осенние Долы теперь открыты. Леса там выгорели до ржавчины, а пыль прячет не только листья.",
             "Elias: Los Valles Otoñales están abiertos. Allí los bosques se han vuelto óxido, y el polvo esconde algo más que hojas.",
             "Elias: Die Herbsttäler sind nun offen. Die Wälder dort sind zu Rost verbrannt, und der Staub verbirgt mehr als Laub.",
             "Elias : Les Vallons d'Automne te sont ouverts. Là-bas, les bois ont viré à la rouille, et la poussière cache plus que des feuilles.",
             "Elias: Jesienne Doliny stoją przed tobą otworem. Lasy spłonęły tam na rdzawo, a pył skrywa coś więcej niż liście.");
        Add5("Elias: We are pushing them back. The Blight recedes where you walk.",
             "Элиас: Мы теснем их. Порча отступает там, где ты идёшь.",
             "Elias: Los estamos empujando. La Plaga retrocede por donde caminas.",
             "Elias: Wir drängen sie zurück. Der Verfall weicht, wo du gehst.",
             "Elias : Nous les repoussons. Le Fléau recule là où tu marches.",
             "Elias: Spychamy ich. Skaza cofa się tam, gdzie idziesz.");
        Add5("Elias: But the deeper you go into the Wastes, the older the magic gets. Do not underestimate them.",
             "Элиас: Но чем глубже в Пустошах — тем древнее магия. Не недооценивай их.",
             "Elias: Pero cuanto más te adentres en los Yermos, más antigua la magia. No los subestimes.",
             "Elias: Doch je tiefer in die Öde, desto älter die Magie. Unterschätze sie nicht.",
             "Elias : Mais plus tu t'enfonces dans les Landes, plus la magie est ancienne. Ne les sous-estime pas.",
             "Elias: Ale im głębiej w Pustkowia, tym starsza magia. Nie lekceważ ich.");
        Add5("Elias: The astrolabe is calibrated. I can finally chart a path through the magical blizzards.",
             "Элиас: Астролябия откалибрована. Наконец могу проложить путь сквозь магические бураны.",
             "Elias: El astrolabio está calibrado. Por fin puedo trazar una ruta a través de las ventiscas mágicas.",
             "Elias: Das Astrolabium ist kalibriert. Endlich kann ich einen Pfad durch die magischen Schneestürme kartieren.",
             "Elias : L'astrolabe est calibré. Je peux enfin tracer une voie à travers les blizzards magiques.",
             "Elias: Astrolabium jest skalibrowane. Nareszcie mogę wytyczyć drogę przez magiczne zamiecie.");
        Add5("Elias: The Northern Peaks are unlocked. The entire map of Aethelgard is restored.",
             "Элиас: Северные Вершины открыты. Вся карта Этельгарда восстановлена.",
             "Elias: Los Picos del Norte están abiertos. Todo el mapa de Aethelgard está restaurado.",
             "Elias: Die Nordgipfel sind offen. Die gesamte Karte Aethelgards ist wiederhergestellt.",
             "Elias : Les Pics du Nord sont ouverts. La carte entière d'Aethelgard est restaurée.",
             "Elias: Północne Szczyty otwarte. Cała mapa Aethelgardu jest przywrócona.");
        Add5("Elias: You are so close. Only the harshest lands remain.",
             "Элиас: Ты так близко. Осталось лишь самое суровое.",
             "Elias: Estás tan cerca. Solo quedan las tierras más duras.",
             "Elias: Du bist so nah. Nur die härtesten Lande bleiben.",
             "Elias : Tu es si proche. Il ne reste que les terres les plus rudes.",
             "Elias: Jesteś tak blisko. Zostały tylko najsurowsze ziemie.");
        Add5("Elias: The King's personal guard fell in those mountains. They are ruthless. Prepare yourself.",
             "Элиас: Личная гвардия Короля пала в тех горах. Они безжалостны. Готовься.",
             "Elias: La guardia personal del Rey cayó en esas montañas. Son implacables. Prepárate.",
             "Elias: Die Leibgarde des Königs fiel in jenen Bergen. Sie sind gnadenlos. Rüste dich.",
             "Elias : La garde personnelle du Roi tomba dans ces montagnes. Ils sont impitoyables. Prépare-toi.",
             "Elias: Osobista gwardia Króla padła w tych górach. Są bezwzględni. Przygotuj się.");

        // --- Batch 12: Death recap panel ---
        Add7("DEATH_RECAP_TITLE",
             "YOUR TALE ENDS HERE",
             "ТВОЯ ІСТОРІЯ ЗАКІНЧУЄТЬСЯ ТУТ",
             "ТВОЯ ИСТОРИЯ ЗАКАНЧИВАЕТСЯ ЗДЕСЬ",
             "TU HISTORIA ACABA AQUÍ",
             "DEINE GESCHICHTE ENDET HIER",
             "TON HISTOIRE S'ACHÈVE ICI",
             "TWOJA OPOWIEŚĆ KOŃCZY SIĘ TU");
        Add7("DEATH_RECAP_CAUSE",
             "Slain by {0}",
             "Загинув від: {0}",
             "Убит: {0}",
             "Muerto por {0}",
             "Getötet von {0}",
             "Tué par {0}",
             "Zabity przez: {0}");
        Add7("DEATH_RECAP_CAUSE_UNKNOWN",
             "Fell in battle",
             "Впав у бою",
             "Пал в бою",
             "Caído en combate",
             "Im Kampf gefallen",
             "Tombé au combat",
             "Poległ w bitwie");
        Add7("DEATH_RECAP_TIME_SURVIVED",  "Time Survived",     "Час у бою",           "Время в бою",       "Tiempo sobrevivido","Überlebte Zeit",    "Temps survécu",     "Czas przetrwania");
        Add7("DEATH_RECAP_ENEMIES",        "Enemies Felled",    "Ворогів здолано",     "Побеждено врагов",  "Enemigos abatidos", "Feinde erschlagen", "Ennemis abattus",   "Wrogów pokonano");
        Add7("DEATH_RECAP_ELITES",         "Elites Felled",     "Еліт здолано",        "Побеждено элит",    "Élites abatidas",   "Elite erschlagen",  "Élites abattues",   "Elit pokonano");
        Add7("DEATH_RECAP_BOSSES",         "Bosses Felled",     "Босів здолано",       "Побеждено боссов",  "Jefes abatidos",    "Bosse erschlagen",  "Boss abattus",      "Bossów pokonano");
        Add7("DEATH_RECAP_DIAMONDS",       "Diamonds Earned",   "Діамантів здобуто",   "Заработано диамантов","Diamantes ganados","Diamanten verdient","Diamants gagnés",   "Zdobyto diamentów");
        Add7("DEATH_RECAP_LEVEL_REACHED",  "Level Reached",     "Досягнутий рівень",   "Достигнутый уровень","Nivel alcanzado",  "Stufe erreicht",    "Niveau atteint",    "Osiągnięty poziom");
        Add7("DEATH_RECAP_LEVELS_GAINED",  "Levels Gained",     "Рівнів набрано",      "Уровней набрано",   "Niveles ganados",   "Stufen erlangt",    "Niveaux gagnés",    "Poziomów zdobyto");
        Add7("DEATH_RECAP_PERFECT_DODGES", "Perfect Dodges",    "Ідеальних ухилів",    "Идеальных уклонов", "Esquivas perfectas","Perfekte Ausweiche","Esquives parfaites","Idealnych uników");
        Add7("DEATH_RECAP_MISSIONS",       "Missions Completed","Місій виконано",      "Миссий выполнено",  "Misiones completadas","Missionen erfüllt","Missions accomplies","Misji ukończono");
        Add7("DEATH_RECAP_SCROLLS",        "Scrolls Recovered", "Сувоїв знайдено",     "Свитков найдено",   "Pergaminos hallados","Rollen geborgen",  "Parchemins trouvés","Zwojów odnaleziono");
        // Run summary (death recap extras, victory screen)
        Add7("BACKPACK_LOST",       "BACKPACK LOST",          "РЮКЗАК ВТРАЧЕНО",          "РЮКЗАК ПОТЕРЯН",           "MOCHILA PERDIDA",        "RUCKSACK VERLOREN",      "SAC À DOS PERDU",         "PLECAK STRACONY");
        Add7("BACKPACK_BANKED",     "BACKPACK TO CAMP STASH", "РЮКЗАК У ЗАПАСИ ТАБОРУ",   "РЮКЗАК В ЗАПАСЫ ЛАГЕРЯ",   "MOCHILA AL ALMACÉN",     "RUCKSACK INS LAGER",     "SAC À DOS À LA RÉSERVE",  "PLECAK DO ZAPASÓW OBOZU");
        Add7("RECAP_ELITES_BOSSES", "{0} elites, {1} bosses", "еліт: {0}, босів: {1}",    "элит: {0}, боссов: {1}",   "{0} élites, {1} jefes",  "{0} Elite, {1} Bosse",   "{0} élites, {1} boss",    "elity: {0}, bossowie: {1}");
        Add7("RECAP_LEVELS_GAINED", "+{0} this run",          "+{0} за забіг",            "+{0} за забег",            "+{0} en esta partida",   "+{0} in diesem Lauf",    "+{0} cette partie",       "+{0} w tej wyprawie");
        Add7("RECAP_LINE",
             "<b>{0}</b> in battle  ·  <b>{1}</b> enemies  ·  level <b>{2}</b>  ·  <b>{3}</b> perfect dodges",
             "<b>{0}</b> у бою  ·  <b>{1}</b> ворогів  ·  рівень <b>{2}</b>  ·  <b>{3}</b> ідеальних ухилів",
             "<b>{0}</b> в бою  ·  <b>{1}</b> врагов  ·  уровень <b>{2}</b>  ·  <b>{3}</b> идеальных уклонов",
             "<b>{0}</b> en combate  ·  <b>{1}</b> enemigos  ·  nivel <b>{2}</b>  ·  <b>{3}</b> esquivas perfectas",
             "<b>{0}</b> im Kampf  ·  <b>{1}</b> Gegner  ·  Stufe <b>{2}</b>  ·  <b>{3}</b> perfekte Ausweicher",
             "<b>{0}</b> au combat  ·  <b>{1}</b> ennemis  ·  niveau <b>{2}</b>  ·  <b>{3}</b> esquives parfaites",
             "<b>{0}</b> w walce  ·  <b>{1}</b> wrogów  ·  poziom <b>{2}</b>  ·  <b>{3}</b> idealnych uników");
    }

    // Add6 fills EN/UK/RU/ES/DE/FR but skips Polish, so Polish fell
    // through to English for ~65 keys (menu chrome, section headers,
    // toggle rows). This backfill patches s_pl directly so nothing is
    // still English when the player picks Polski.
    private static void SeedPolishBackfill()
    {
        // Menu chrome
        AddPl("RESUME", "WZNÓW");
        AddPl("BACK TO MENU", "DO MENU");
        AddPl("SETTINGS", "USTAWIENIA");
        AddPl("BACK", "WSTECZ");
        AddPl("CLOSE", "ZAMKNIJ");
        AddPl("APPLY", "ZASTOSUJ");
        AddPl("APPLY & CLOSE", "ZASTOSUJ I ZAMKNIJ");
        AddPl("RESET DEFAULTS", "PRZYWRÓĆ DOMYŚLNE");
        AddPl("DISCARD", "ODRZUĆ");
        AddPl("NEW GAME", "NOWA GRA");
        AddPl("LOAD GAME", "WCZYTAJ GRĘ");
        AddPl("LOAD", "WCZYTAJ");
        AddPl("QUIT", "WYJDŹ");
        AddPl("QUIT TO DESKTOP", "WYJDŹ DO PULPITU");
        AddPl("EXIT", "WYJDŹ");
        AddPl("PLAY", "GRAJ");
        AddPl("START", "START");
        AddPl("PAUSED", "PAUZA");
        AddPl("CONTINUE", "KONTYNUUJ");

        // Section headers
        AddPl("HUD", "HUD");
        AddPl("SAVE", "ZAPISZ");
        AddPl("MIX", "MIKS");
        AddPl("DISPLAY", "EKRAN");
        AddPl("CAMERA", "KAMERA");
        AddPl("QUALITY PRESET", "JAKOŚĆ");
        AddPl("TIERS", "POZIOMY");
        AddPl("POST-FX", "POST-FX");
        AddPl("MOUSE & KEYBOARD", "MYSZ I KLAWIATURA");
        AddPl("MOUSE & CAMERA", "MYSZ I KAMERA");
        AddPl("GAMEPAD", "PAD");
        AddPl("BINDINGS", "PRZYPISANIA");
        AddPl("FEEDBACK", "EFEKTY");
        AddPl("DIFFICULTY", "TRUDNOŚĆ");
        AddPl("TUTORIAL", "SAMOUCZEK");
        AddPl("BEHAVIOUR", "ZACHOWANIE");
        AddPl("VISUAL AIDS", "POMOC WIZUALNA");
        AddPl("UI", "UI");
        AddPl("TEXT", "TEKST");
        AddPl("SUBTITLES", "NAPISY");
        AddPl("PREVIEW", "PODGLĄD");
        AddPl("DESCRIPTION", "OPIS");

        // Toggle rows
        AddPl("Show FPS", "Pokaż FPS");
        AddPl("Limit FPS", "Ogranicz FPS");
        AddPl("Auto-Save", "Autozapis");
        AddPl("Damage Popups", "Liczby obrażeń");
        AddPl("Screen Shake", "Wstrząsy");
        AddPl("Hit-Stop FX", "Hit-Stop");
        AddPl("Low HP Vignette", "Winieta HP");
        AddPl("Tutorial Hints", "Podpowiedzi");
        AddPl("Master", "Główny");
        AddPl("Music", "Muzyka");
        AddPl("Sound FX", "Efekty");
        AddPl("Voice", "Głos");
        AddPl("Ambient", "Otoczenie");
        AddPl("Mute When Unfocused", "Wycisz w tle");
        AddPl("Resolution", "Rozdzielczość");
        AddPl("Window Mode", "Tryb okna");
        AddPl("Refresh Rate", "Odświeżanie");
        AddPl("Monitor", "Monitor");
        AddPl("FPS Cap", "Limit FPS");
        AddPl("V-Sync", "V-Sync");
        AddPl("Field of View", "Pole widzenia");
        AddPl("Brightness", "Jasność");
        AddPl("Gamma", "Gamma");

        // Runtime-set button labels from MainMenuManager (mixed case)
        AddPl("Continue", "Kontynuuj");
        AddPl("Start Adventure!", "Rozpocznij przygodę!");
        AddPl("Give Up", "Poddaj się");
        AddPl("Back to Menu", "Menu główne");
        AddPl("You sure?\nAll journey progress will be lost", "Na pewno?\nCały postęp wyprawy zostanie utracony");
        AddPl("Are you sure?", "Na pewno?");

        // Same mixed-case pair for the other locales — MainMenuManager
        // sets these at runtime, they aren't inspector-baked.
        Add7("Continue", "Continue", "Продовжити", "Продолжить", "Continuar", "Fortsetzen", "Continuer", "Kontynuuj");
        Add7("Start Adventure!", "Start Adventure!", "Почати подорож", "Начать приключение!", "¡Comenzar aventura!", "Abenteuer starten!", "Commencer l'aventure !", "Rozpocznij przygodę!");
        // Shown on the main-menu button in place of "Continue" when the tutorial
        // has not been cleared -- the button starts Lvl_1 in that state, so the
        // label has to say so.
        Add7("Start new journey!", "Start new journey!", "Почати нову подорож!", "Начать новое путешествие!", "¡Comenzar un nuevo viaje!", "Neue Reise beginnen!", "Commencer un nouveau voyage !", "Rozpocznij nową podróż!");
        Add7("You sure?\nAll journey progress will be lost",
             "You sure?\nAll journey progress will be lost",
             "Точно?\nВесь прогрес подорожі буде втрачено",
             "Точно?\nВесь прогресс путешествия будет потерян",
             "¿Seguro?\nSe perderá todo el progreso del viaje",
             "Sicher?\nDer gesamte Reisefortschritt geht verloren",
             "Sûr ?\nToute la progression du voyage sera perdue",
             "Na pewno?\nCały postęp wyprawy zostanie utracony");
        Add7("Are you sure?", "Are you sure?", "Ти впевнений?", "Ты уверен?", "¿Estás seguro?", "Bist du sicher?", "Es-tu sûr ?", "Na pewno?");
    }

    private static void AddPl(string key, string pl)
    {
        Set(s_pl, "pl", key, pl);
    }

    // Camp intro + tutorial subtitle lines. Keys stay as the English
    // string so the call sites read naturally (Tr("Stranger: ...")).
    private static void SeedDialogues()
    {
        // Camp intro (CampDirector.IntroCoroutine)
        Add7("Stranger: Welcome to your new Camp. This is your safe haven between dangerous journeys.",
             "Stranger: Welcome to your new Camp. This is your safe haven between dangerous journeys.",
             "Незнайомець: Ласкаво просимо до твого табору. Це твій безпечний прихисток між небезпечними подорожами.",
             "Незнакомец: Добро пожаловать в твой лагерь. Это твоё безопасное убежище между опасными путешествиями.",
             "Extraño: Bienvenido a tu campamento. Es tu refugio seguro entre viajes peligrosos.",
             "Fremder: Willkommen in deinem Lager. Es ist dein sicherer Hafen zwischen gefährlichen Reisen.",
             "Étranger : Bienvenue dans ton camp. C'est ton havre entre les voyages dangereux.",
             "Nieznajomy: Witaj w swoim obozie. To twoje bezpieczne schronienie między niebezpiecznymi wyprawami.");
        Add7("Stranger: Up there is the Camp Stash. All the resources you manage to bring back from the forest are stored here safely.",
             "Stranger: Up there is the Camp Stash. All the resources you manage to bring back from the forest are stored here safely.",
             "Незнайомець: Там нагорі — запаси табору. Усі ресурси, які ти приносиш із лісу, зберігаються там у безпеці.",
             "Незнакомец: Там наверху — Запасы Лагеря. Все ресурсы, что ты приносишь из леса, хранятся там в безопасности.",
             "Extraño: Allí arriba está el Almacén del Campamento. Todos los recursos que traes del bosque se guardan allí.",
             "Fremder: Dort oben ist der Lagervorrat. Alle Ressourcen, die du aus dem Wald bringst, sind dort sicher.",
             "Étranger : Là-haut se trouve la Réserve du Camp. Toutes les ressources rapportées de la forêt y sont stockées.",
             "Nieznajomy: Tam na górze są Zapasy Obozu. Wszystkie zasoby, które przyniesiesz z lasu, są tam bezpieczne.");
        Add7("Stranger: You can use those resources to rebuild this place. Walk up to a plot and hold [E]. Restored buildings will generate resources over time!",
             "Stranger: You can use those resources to rebuild this place. Walk up to a plot and hold [E]. Restored buildings will generate resources over time!",
             "Незнайомець: Ти можеш використовувати ці ресурси, щоб відбудовувати це місце. Підійди до ділянки й утримуй [E]. Відновлені будівлі даватимуть ресурси з часом!",
             "Незнакомец: Используй эти ресурсы, чтобы восстанавливать это место. Подойди к участку и удерживай [E]. Восстановленные постройки будут давать ресурсы со временем!",
             "Extraño: Puedes usar esos recursos para reconstruir este lugar. Acércate a una parcela y mantén [E]. ¡Los edificios restaurados generarán recursos con el tiempo!",
             "Fremder: Nutze diese Ressourcen, um diesen Ort wiederaufzubauen. Geh zu einem Grundstück und halte [E]. Wiederhergestellte Gebäude erzeugen mit der Zeit Ressourcen!",
             "Étranger : Utilise ces ressources pour reconstruire cet endroit. Approche-toi d'une parcelle et maintiens [E]. Les bâtiments restaurés génèrent des ressources avec le temps !",
             "Nieznajomy: Możesz użyć tych zasobów, by odbudować to miejsce. Podejdź do działki i przytrzymaj [E]. Odbudowane budynki będą z czasem generować zasoby!");
        Add7("Stranger: Check the Notice Board over there. You can take on special missions to earn resources and valuable Diamonds.",
             "Stranger: Check the Notice Board over there. You can take on special missions to earn resources and valuable Diamonds.",
             "Незнайомець: Глянь на дошку оголошень. Там можна брати особливі місії, щоб заробляти ресурси й цінні Діаманти.",
             "Незнакомец: Проверь Доску Объявлений. Там можно брать особые миссии, чтобы получать ресурсы и ценные Алмазы.",
             "Extraño: Revisa el Tablón de Anuncios. Puedes aceptar misiones especiales para ganar recursos y valiosos Diamantes.",
             "Fremder: Schau am Anschlagbrett vorbei. Dort kannst du besondere Missionen annehmen für Ressourcen und wertvolle Diamanten.",
             "Étranger : Regarde le Tableau d'Annonces. Tu peux y prendre des missions spéciales pour gagner ressources et précieux Diamants.",
             "Nieznajomy: Sprawdź Tablicę Ogłoszeń. Możesz podjąć specjalne misje po zasoby i cenne Diamenty.");
        Add7("Stranger: At the edge of the camp is the mysterious Shop. Use your Diamonds there to buy permanent meta-upgrades for your future runs.",
             "Stranger: At the edge of the camp is the mysterious Shop. Use your Diamonds there to buy permanent meta-upgrades for your future runs.",
             "Незнайомець: На краю табору стоїть таємничий Магазин. Витрачай там Діаманти на постійні мета-покращення для майбутніх забігів.",
             "Незнакомец: На краю лагеря — загадочный Магазин. Трать там Алмазы на постоянные мета-улучшения для будущих забегов.",
             "Extraño: Al borde del campamento hay una Tienda misteriosa. Usa tus Diamantes para comprar mejoras meta permanentes para tus futuras partidas.",
             "Fremder: Am Rand des Lagers steht der geheimnisvolle Laden. Gib deine Diamanten dort für permanente Meta-Upgrades aus.",
             "Étranger : À la lisière du camp se trouve la mystérieuse Boutique. Dépense tes Diamants pour des méta-améliorations permanentes.",
             "Nieznajomy: Na skraju obozu jest tajemniczy Sklep. Wydawaj tam Diamenty na trwałe meta-ulepszenia na przyszłe wyprawy.");
        Add7("[TIP] Try to prioritize upgrading your Storage Vault early on, so you have enough space for all your hard-earned loot!",
             "[TIP] Try to prioritize upgrading your Storage Vault early on, so you have enough space for all your hard-earned loot!",
             "[ПОРАДА] Постарайся спочатку прокачати Сховище — щоб було місце для всієї здобичі!",
             "[СОВЕТ] Постарайся сначала прокачать Хранилище — чтобы было место для всей добычи!",
             "[CONSEJO] Prioriza mejorar la Bóveda de Almacenamiento cuanto antes para tener sitio para todo el botín.",
             "[TIPP] Baue früh das Lagergewölbe aus, damit du Platz für die ganze Beute hast!",
             "[ASTUCE] Améliore ta Réserve tôt pour avoir la place pour tout ton butin !",
             "[WSKAZÓWKA] Ulepsz najpierw Skarbiec, byś miał miejsce na cały łup!");

        // Level_1 tutorial subtitles + hints
        Add7("Stranger: Thank the heavens you're here! My cart is busted and this forest is cursed.",
             "Stranger: Thank the heavens you're here! My cart is busted and this forest is cursed.",
             "Незнайомець: Слава небесам, ти тут! Мій віз зламався, а цей ліс проклятий.",
             "Незнакомец: Слава небесам, ты здесь! Моя телега сломалась, а этот лес проклят.",
             "Extraño: ¡Gracias al cielo estás aquí! Mi carro se ha roto y este bosque está maldito.",
             "Fremder: Dem Himmel sei Dank, du bist hier! Mein Karren ist kaputt und dieser Wald ist verflucht.",
             "Étranger : Dieu merci, tu es là ! Ma charrette est en panne et cette forêt est maudite.",
             "Nieznajomy: Dzięki niebiosom, że jesteś! Mój wóz się zepsuł, a ten las jest przeklęty.");
        Add7("Stranger: I need wood to fix the wheels. Gather 12 pieces, or we're not getting out of here alive!",
             "Stranger: I need wood to fix the wheels. Gather 12 pieces, or we're not getting out of here alive!",
             "Незнайомець: Мені потрібне дерево, щоб полагодити колеса. Збери 12 шматків, інакше живими звідси не виберемось!",
             "Незнакомец: Мне нужно дерево, чтобы починить колёса. Собери 12 кусков, иначе живыми отсюда не выберемся!",
             "Extraño: Necesito madera para arreglar las ruedas. Reúne 12 piezas o no saldremos vivos.",
             "Fremder: Ich brauche Holz für die Räder. Sammle 12 Stück, sonst kommen wir hier nicht lebend raus!",
             "Étranger : Il me faut du bois pour réparer les roues. Récupère 12 morceaux, sinon on ne sortira pas vivants !",
             "Nieznajomy: Potrzebuję drewna do naprawy kół. Zbierz 12 sztuk, inaczej stąd nie wyjdziemy żywi!");
        Add7("[TIP] Walk up to a tree and press Left Mouse Button to attack and gather wood.",
             "[TIP] Walk up to a tree and press Left Mouse Button to attack and gather wood.",
             "[ПОРАДА] Підійди до дерева і натисни ліву кнопку миші, щоб рубати і збирати дерево.",
             "[СОВЕТ] Подойди к дереву и нажми левую кнопку мыши, чтобы рубить и собирать древесину.",
             "[CONSEJO] Acércate a un árbol y pulsa el botón izquierdo del ratón para atacar y recolectar madera.",
             "[TIPP] Geh zu einem Baum und drücke die linke Maustaste, um zu schlagen und Holz zu sammeln.",
             "[ASTUCE] Approche-toi d'un arbre et clique gauche pour l'attaquer et récolter du bois.",
             "[WSKAZÓWKA] Podejdź do drzewa i wciśnij lewy przycisk myszy, by atakować i zbierać drewno.");
        Add7("Stranger: Watch out! They're crawling from the dirt!",
             "Stranger: Watch out! They're crawling from the dirt!",
             "Незнайомець: Обережно! Вони лізуть із землі!",
             "Незнакомец: Осторожно! Они вылезают из земли!",
             "Extraño: ¡Cuidado! ¡Salen del suelo!",
             "Fremder: Vorsicht! Sie kriechen aus der Erde!",
             "Étranger : Attention ! Ils sortent de terre !",
             "Nieznajomy: Uważaj! Wypełzają spod ziemi!");
        Add7("[TIP] Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
             "[TIP] Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
             "[ПОРАДА] Вороги атакують! Ліва кнопка миші — атака, стеж за здоров'ям.",
             "[СОВЕТ] Враги атакуют! Левая кнопка мыши — атака, следи за здоровьем.",
             "[CONSEJO] ¡Los enemigos atacan! Usa el botón izquierdo del ratón y vigila tu salud.",
             "[TIPP] Feinde greifen an! Linke Maustaste zum Kämpfen, achte auf deine Gesundheit.",
             "[ASTUCE] Ennemis en approche ! Clic gauche pour attaquer, surveille ta santé.",
             "[WSKAZÓWKA] Wrogowie atakują! Lewy przycisk myszy do walki, uważaj na zdrowie.");
        Add7("Stranger: Good job! Wait... do you hear that?",
             "Stranger: Good job! Wait... do you hear that?",
             "Незнайомець: Молодець! Стривай… ти це чуєш?",
             "Незнакомец: Молодец! Погоди… ты это слышишь?",
             "Extraño: ¡Bien hecho! Espera… ¿oyes eso?",
             "Fremder: Gut gemacht! Warte… hörst du das?",
             "Étranger : Bien joué ! Attends… tu entends ça ?",
             "Nieznajomy: Dobra robota! Czekaj… słyszysz to?");
        Add7("Stranger: IT'S A WHOLE ARMY! THERE'S TOO MANY!",
             "Stranger: IT'S A WHOLE ARMY! THERE'S TOO MANY!",
             "Незнайомець: ЦЕ ЦІЛА АРМІЯ! ЇХ ЗАБАГАТО!",
             "Незнакомец: ЭТО ЦЕЛАЯ АРМИЯ! ИХ СЛИШКОМ МНОГО!",
             "Extraño: ¡ES UN EJÉRCITO ENTERO! ¡SON DEMASIADOS!",
             "Fremder: DAS IST EINE GANZE ARMEE! ES SIND ZU VIELE!",
             "Étranger : C'EST UNE ARMÉE ENTIÈRE ! ILS SONT TROP NOMBREUX !",
             "Nieznajomy: TO CAŁA ARMIA! JEST ICH ZA DUŻO!");
        Add7("Stranger: RUN TO THE HORSE, NOW!!",
             "Stranger: RUN TO THE HORSE, NOW!!",
             "Незнайомець: ДО КОНЯ, ШВИДКО!!",
             "Незнакомец: К КОНЮ, БЫСТРО!!",
             "Extraño: ¡AL CABALLO, YA!!",
             "Fremder: ZUM PFERD, SOFORT!!",
             "Étranger : AU CHEVAL, TOUT DE SUITE !!",
             "Nieznajomy: DO KONIA, JUŻ!!");
        Add7("[TIP] You can't kill them! Dash with SHIFT and reach the Extraction Point!",
             "[TIP] You can't kill them! Dash with SHIFT and reach the Extraction Point!",
             "[ПОРАДА] Їх не вбити! Ухиляйся ривком (SHIFT) і дістанься точки евакуації!",
             "[СОВЕТ] Их не убить! Уклоняйся рывком (SHIFT) и добеги до точки эвакуации!",
             "[CONSEJO] ¡No puedes matarlos! ¡Esquiva con SHIFT y llega al Punto de Extracción!",
             "[TIPP] Sie sind unbesiegbar! Weiche mit SHIFT aus und erreiche den Fluchtpunkt!",
             "[ASTUCE] Impossible de les tuer ! Esquive avec SHIFT et rejoins le Point d'Extraction !",
             "[WSKAZÓWKA] Nie da się ich zabić! Unikaj skokiem (SHIFT) i dotrzyj do Punktu Ewakuacji!");
        Add7("YOU HAVE FALLEN...",
             "<color=#8B0000>YOU HAVE FALLEN...</color>",
             "<color=#8B0000>ТИ ЗАГИНУВ...</color>",
             "<color=#8B0000>ТЫ ПАЛ...</color>",
             "<color=#8B0000>HAS CAÍDO...</color>",
             "<color=#8B0000>DU BIST GEFALLEN...</color>",
             "<color=#8B0000>TU ES TOMBÉ...</color>",
             "<color=#8B0000>ZGINĄŁEŚ...</color>");

        // Objective / mission text (Level1_QuestManager.UpdateObjectiveUI)
        Add7("Main Quest",         "Main Quest",         "Головне завдання",  "Главный квест",   "Misión principal",   "Hauptquest",         "Quête principale",     "Główna misja");
        Add7("Investigate the Outpost","Investigate the Outpost","Обстеж заставу","Разведай заставу","Investigar el puesto","Vorposten untersuchen","Enquêter au poste","Zbadaj placówkę");
        Add7("Stranger's Request", "Stranger's Request", "Прохання незнайомця","Просьба незнакомца","Petición del extraño","Bitte des Fremden","Requête de l'étranger", "Prośba Nieznajomego");
        Add7("Gather Wood",        "Gather Wood",        "Назбирай дерева", "Собери дерево",   "Recoge madera",      "Sammle Holz",        "Récolter du bois",     "Zbierz drewno");
        Add7("Ambush!",            "Ambush!",            "Засідка!",          "Засада!",         "¡Emboscada!",        "Hinterhalt!",        "Embuscade !",          "Zasadzka!");
        Add7("Survive the Skeletons","Survive the Skeletons","Виживи проти скелетів","Выживи против скелетов","Sobrevive a los esqueletos","Überlebe die Skelette","Survivre aux squelettes","Przetrwaj szkielety");
        Add7("Escape!",            "Escape!",            "Тікай!",            "Беги!",           "¡Escapa!",           "Flieh!",             "Fuir !",               "Uciekaj!");
        Add7("REACH THE HORSE BEFORE THEY KILL YOU!",
             "REACH THE HORSE BEFORE THEY KILL YOU!",
             "ДІСТАНЬСЯ КОНЯ, ПОКИ ТЕБЕ НЕ ВБИЛИ!",
             "ДОБЕГИ ДО КОНЯ, ПОКА ТЕБЯ НЕ УБИЛИ!",
             "¡LLEGA AL CABALLO ANTES DE QUE TE MATEN!",
             "ERREICHE DAS PFERD, BEVOR SIE DICH TÖTEN!",
             "ATTEINS LE CHEVAL AVANT QU'ILS NE TE TUENT !",
             "DOTRZYJ DO KONIA, ZANIM CIĘ ZABIJĄ!");
    }

    // Prompt strings shown via GlobalHUD.ShowPrompt across the world.
    private static void SeedPrompts()
    {
        Add7("Press E to Enter Shop",   "Press E to Enter Shop",   "E — увійти в магазин", "E — войти в магазин",  "Pulsa E para entrar en la tienda","E zum Betreten des Ladens","Appuie E pour la boutique","E — wejdź do sklepu");
        Add7("Press E to Evacuate",     "Press E to Evacuate",     "E — евакуюватися",     "E — эвакуироваться",   "Pulsa E para evacuar",           "E zum Evakuieren",         "Appuie E pour évacuer",     "E — ewakuuj się");
        Add7("Press E to Open Board",   "Press E to Open Board",   "E — відкрити дошку",   "E — открыть доску",    "Pulsa E para abrir el tablero",  "E öffnet das Brett",       "Appuie E pour ouvrir le tableau","E — otwórz tablicę");
        Add7("[E] Talk to Elias",       "[E] Talk to Elias",       "[E] Говорити з Еліасом","[E] Говорить с Элиасом","[E] Hablar con Elias",         "[E] Mit Elias sprechen",    "[E] Parler à Elias",        "[E] Rozmowa z Eliasem");
        Add7("[E] Talk to Stranger",   "[E] Talk to Stranger",   "[E] Говорити з Незнайомцем","[E] Говорить с Незнакомцем","[E] Hablar con el Extraño","[E] Mit dem Fremden sprechen","[E] Parler à l'Étranger","[E] Rozmowa z Nieznajomym");
        Add7("[E] Pet Cat",             "[E] Pet Cat",             "[E] Погладити кота",   "[E] Погладить кота",   "[E] Acariciar al gato",          "[E] Katze streicheln",     "[E] Caresser le chat",      "[E] Pogłaskaj kota");
        Add7("[E] Mount Horse & Escape","[E] Mount Horse & Escape","[E] На коня і тікати","[E] На коня и бежать","[E] Montar y escapar",           "[E] Aufsteigen & Fliehen","[E] Monter et fuir",        "[E] Wsiądź i uciekaj");
        Add7("REGION CONQUERED!",       "REGION CONQUERED!",       "РЕГІОН ЗАХОПЛЕНО!",    "РЕГИОН ЗАХВАЧЕН!",     "¡REGIÓN CONQUISTADA!",           "REGION EROBERT!",          "RÉGION CONQUISE !",         "REGION PODBITY!");
        Add7("[F] PURIFY TOTEM",        "[F] PURIFY TOTEM",        "[F] ОЧИСТИТИ ТОТЕМ",   "[F] ОЧИСТИТЬ ТОТЕМ",   "[F] PURIFICAR TÓTEM",            "[F] TOTEM REINIGEN",       "[F] PURIFIER LE TOTEM",     "[F] OCZYŚĆ TOTEM");
        Add7("[F] EXECUTE",             "[F] EXECUTE",             "[F] ДОБИТИ",         "[F] КАЗНИТЬ",          "[F] EJECUTAR",                   "[F] HINRICHTEN",           "[F] EXÉCUTER",              "[F] EGZEKUCJA");
        Add7("Upgrade Elias's Lodge first!","<color=#FF4444>Upgrade Elias's Lodge first!</color>",
             "<color=#FF4444>Спершу покращ Хатину Еліаса!</color>",
             "<color=#FF4444>Сначала улучши Хижину Элиаса!</color>",
             "<color=#FF4444>¡Primero mejora la Cabaña de Elias!</color>",
             "<color=#FF4444>Rüste zuerst Elias' Hütte auf!</color>",
             "<color=#FF4444>Améliore d'abord la Cabane d'Elias !</color>",
             "<color=#FF4444>Najpierw ulepsz Chatę Eliasa!</color>");

        // === Barracks / Mercenary System ===
        Add("MERC_BARRACKS_TITLE", "BARRACKS", "КАЗАРМА");
        Add("MERC_TAB_HIRE", "HIRE", "НАЙМ");
        Add("MERC_TAB_UPGRADE_UNITS", "UPGRADE UNITS", "ПОЛІПШИТИ ВОЯКІВ");
        Add("MERC_TAB_UPGRADE_BARRACKS", "UPGRADE BARRACKS", "ПОЛІПШИТИ КАЗАРМУ");
        Add("MERC_BTN_HIRE", "HIRE", "НАЙНЯТИ");
        Add("MERC_BTN_UPGRADE", "UPGRADE", "ПОЛІПШИТИ");
        Add("MERC_BTN_MAX", "MAX", "МАКС");
        Add("MERC_OWNED", "OWNED: {0}", "Є: {0}");

        // Mercenary unit flavour descriptions (self-keyed by the English text), all 7 locales.
        Add7("Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Militia would break against.",
            "Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Militia would break against.",
            "Помазані звитяжці Етельгарду, віддані сталі й вогню. Один Лицар у строю втримає пролом, об який Ополчення розбилося б.",
            "Помазанные защитники Этельгарда, преданные стали и огню. Один Рыцарь в строю удержит брешь, о которую Ополчение разбилось бы.",
            "Campeones ungidos de Aethelgard, jurados al acero y al fuego. Un solo Caballero en la línea sostiene una brecha contra la que la Milicia se quebraría.",
            "Gesalbte Streiter von Aethelgard, dem Stahl und Feuer geweiht. Ein einzelner Ritter in der Reihe hält eine Bresche, an der die Miliz zerbrechen würde.",
            "Champions oints d'Aethelgard, voués à l'acier et au feu. Un seul Chevalier dans la ligne tient une brèche contre laquelle la Milice se briserait.",
            "Namaszczeni bohaterowie Aethelgardu, zaprzysiężeni stali i ogniu. Jeden Rycerz w szeregu utrzyma wyłom, o który Milicja by się rozbiła.");
        Add7("Silent scouts from the borderland forests. Devastating against unarmoured conscripts and the pace-setters of any ambush.",
            "Silent scouts from the borderland forests. Devastating against unarmoured conscripts and the pace-setters of any ambush.",
            "Мовчазні розвідники з прикордонних лісів. Нищівні проти неброньованих новобранців і задають темп будь-якій засідці.",
            "Молчаливые разведчики из приграничных лесов. Разрушительны против небронированных новобранцев и задают темп любой засаде.",
            "Exploradores silenciosos de los bosques fronterizos. Devastadores contra reclutas sin armadura y marcan el ritmo de cualquier emboscada.",
            "Stille Späher aus den Grenzwäldern. Verheerend gegen ungepanzerte Rekruten und die Taktgeber jedes Hinterhalts.",
            "Éclaireurs silencieux des forêts frontalières. Dévastateurs contre les conscrits sans armure et les meneurs de toute embuscade.",
            "Cisi zwiadowcy z pogranicznych lasów. Zabójczy przeciw nieopancerzonym rekrutom i nadający tempo każdej zasadzce.");
        Add7("Farmers with pitchforks and stubborn courage. Cheap to hire, quick to fall, but a full line of them turns a hopeless assault into an even one.",
            "Farmers with pitchforks and stubborn courage. Cheap to hire, quick to fall, but a full line of them turns a hopeless assault into an even one.",
            "Селяни з вилами і впертою відвагою. Дешеві, гинуть швидко — але повний ряд перетворює безнадійний штурм на рівний бій.",
            "Крестьяне с вилами и упрямой отвагой. Дешёвые, гибнут быстро — но полный ряд превращает безнадёжный штурм в равный.",
            "Campesinos con horcas y coraje terco. Baratos, caen rápido — pero una línea completa iguala una carga desesperada.",
            "Bauern mit Mistgabeln und stumpfer Tapferkeit. Billig, fallen schnell — doch eine ganze Reihe verwandelt hoffnungslose Angriffe in ausgeglichene.",
            "Paysans à fourches et courage têtu. Bon marché, tombent vite — mais toute une ligne égalise un assaut désespéré.",
            "Chłopi z widłami i uporczywą odwagą. Tani, giną szybko — ale pełna linia zmienia beznadziejny szturm w wyrównany bój.");

        // Barracks / PreBattle static labels that AutoLocalize self-keys off the
        // baked English text but had no dictionary entry (so they showed English).
        Add7("[F] CLOSE", "[F] CLOSE", "[F] ЗАКРИТИ", "[F] ЗАКРЫТЬ", "[F] CERRAR", "[F] SCHLIESSEN", "[F] FERMER", "[F] ZAMKNIJ");
        Add7("CHOOSE TACTIC", "CHOOSE TACTIC", "ОБЕРИ ТАКТИКУ", "ВЫБЕРИ ТАКТИКУ", "ELIGE TÁCTICA", "TAKTIK WÄHLEN", "CHOISIR UNE TACTIQUE", "WYBIERZ TAKTYKĘ");
        Add7("Choose", "Choose", "Обрати", "Выбрать", "Elegir", "Wählen", "Choisir", "Wybierz");
        Add7("Ambush", "Ambush", "Засідка", "Засада", "Emboscada", "Hinterhalt", "Embuscade", "Zasadzka");
        Add7("Assault", "Assault", "Штурм", "Штурм", "Asalto", "Sturm", "Assaut", "Szturm");
        Add7("Siege", "Siege", "Облога", "Осада", "Asedio", "Belagerung", "Siège", "Oblężenie");
        Add7("ATK", "ATK", "АТК", "АТК", "ATQ", "ANG", "ATT", "ATK");
        Add7("DEF", "DEF", "ЗАХ", "ЗАЩ", "DEF", "VERT", "DÉF", "OBR");
        Add7("Subtitles", "Subtitles", "Субтитри", "Субтитры", "Subtítulos", "Untertitel", "Sous-titres", "Napisy");
        Add("MERC_AVAILABLE", "Available: {0}", "Доступно: {0}");
        Add("MERC_LEVEL_XY", "LEVEL {0} / {1}", "РІВЕНЬ {0} / {1}");
        Add("MERC_MAX_LEVEL", "MAX LEVEL", "МАКС РІВЕНЬ");
        Add("MERC_PERKS_MAXED", "All barracks perks unlocked.", "Усі можливості казарми відкриті.");
        Add("MERC_LEVEL_HEADER", "LEVEL {0}", "РІВЕНЬ {0}");

        // === PreBattle / Army Deployment ===
        Add("MERC_ARMY_DEPLOYMENT", "ARMY DEPLOYMENT", "РОЗГОРТАННЯ АРМІЇ");
        Add("MERC_ENEMY_STRENGTH", "Enemy Strength: {0}", "Сила ворога: {0}");
        Add("MERC_ENEMY_POWER", "Enemy Power: {0}", "Сила ворога: {0}");
        Add("MERC_TRAVEL_TIME", "Travel Time: {0}", "Час у дорозі: {0}");
        Add("MERC_ARMY_SCORE", "Army Score: {0}", "Сила армії: {0}");
        Add("MERC_RISK_LABEL", "Risk: {0}", "Ризик: {0}");
        Add("MERC_EXPECTED_LOSSES", "Expected Losses: {0}-{1}", "Очікувані втрати: {0}-{1}");
        Add("MERC_EXPECTED_LOSSES_NONE", "Expected Losses: —", "Очікувані втрати: —");
        Add("MERC_WIN_PROBABILITY", "Win Probability", "Ймовірність перемоги");
        Add("MERC_BTN_DEPLOY", "DEPLOY ARMY", "ВІДПРАВИТИ АРМІЮ");
        Add("MERC_BTN_MARCH", "MARCH", "У ПОХІД");

        // Risk band strings
        Add("MERC_RISK_OVERWHELMING", "Overwhelming", "Переважна");
        Add("MERC_RISK_FAVOURABLE",   "Favourable",   "Вигідна");
        Add("MERC_RISK_EVEN",         "Even",         "Рівна");
        Add("MERC_RISK_RISKY",        "Risky",        "Ризикована");
        Add("MERC_RISK_SUICIDAL",     "Suicidal",     "Самогубна");

        // === Battle Result ===
        Add("MERC_VICTORY", "VICTORY", "ПЕРЕМОГА");
        Add("MERC_DEFEAT", "DEFEAT", "ПОРАЗКА");
        Add("MERC_VICTORY_TEXT", "Your army routed the defenders.", "Твоя армія розгромила захисників.");
        Add("MERC_DEFEAT_TEXT",  "Your army was broken. The region remains hostile.", "Твою армію розбито. Регіон лишається ворожим.");
        Add("MERC_LOSSES_LINE",  "Losses: {0} / {1}", "Втрати: {0} / {1}");

        // === Unit flavour (short) ===
        Add("MERC_UNIT_MILITIA", "Militia", "Ополчення");
        Add("MERC_UNIT_RANGER",  "Ranger",  "Слідопит");
        Add("MERC_UNIT_KNIGHT",  "Knight",  "Лицар");

        // === Merc campaign toasts (Show() on start / return) ===
        Add("MERC_TOAST_DEPLOYED", "{0} units marching on {1}", "{0} воїнів вирушили на {1}");
        Add("MERC_TOAST_VICTORY",  "Victory at {0}! +◆{1}",     "Перемога в {0}! +◆{1}");
        Add("MERC_TOAST_DEFEAT",   "Defeated at {0}. {1} fell.", "Поразка в {0}. Загинуло: {1}.");

        Add("MERC_TOAST_ARMY_FULL", "Company is full ({0} units max)", "Загін повний (макс. {0} воїнів)");

        // === Campaign phase labels (CampaignStatusHUD strip) ===
        Add("MERC_PHASE_MARCHING",  "MARCHING",  "МАРШ");
        Add("MERC_PHASE_FIGHTING",  "FIGHTING",  "БИТВА");
        Add("MERC_PHASE_RETURNING", "RETURNING", "ПОВЕРНЕННЯ");

        // Tactic tooltip lines (shown in PreBattlePanel.tacticDescriptionText)
        Add("MERC_TACTIC_DESC_AMBUSH",
            "Ambush — ×0.6 travel, +8% win chance. LOSS is catastrophic (×1.6 casualties).",
            "Засідка — ×0.6 часу, +8% шанс. Поразка — катастрофа (×1.6 втрат).");
        Add("MERC_TACTIC_DESC_ASSAULT",
            "Assault — standard march. Small casualty bonus either way (×0.9 win / ×0.8 loss).",
            "Штурм — стандартний марш. Невеликий бонус до втрат (×0.9 перемога / ×0.8 поразка).");
        Add("MERC_TACTIC_DESC_SIEGE",
            "Siege — ×2 travel, +12% win chance. Engines cut casualties in half (×0.5 / ×0.6).",
            "Облога — ×2 часу, +12% шанс. Машини вдвічі скорочують втрати (×0.5 / ×0.6).");

        // === Elias dialogue lines (CampNPC_Elias.EliasDialogueRoutine) ===
        AddSelf("Elias: The Blight never sleeps. Neither should we.",
            "Еліас: Порча ніколи не спить. І ми не повинні.");
        AddSelf("Elias: Keep your blade sharp. The outlands are unforgiving.",
            "Еліас: Тримай клинок гострим. Пустки не прощають слабкості.");
        AddSelf("Elias: I smell ash on the wind today...",
            "Еліас: Сьогодні на вітрі чую попіл...");
        AddSelf("Elias: If you find any ancient scrolls out there, bring them to me.",
            "Еліас: Якщо знайдеш стародавні сувої — принеси їх мені.");
        AddSelf("Elias: Aethelgard will rise again. I feel it.",
            "Еліас: Етельгард повстане знову. Я це відчуваю.");
        AddSelf("Elias: Listen closely. This camp won't survive on scraps forever.",
            "Еліас: Слухай уважно. Цей табір не виживе на недоїдках вічно.");
        AddSelf("Elias: The skeletons you fought? They are the cursed remains of Aethelgard's royal guard.",
            "Еліас: Скелети, з якими ти бився? Це прокляті рештки королівської варти Етельгарду.");
        AddSelf("Elias: Centuries ago, the Ashen Blight ruined this kingdom. We must reclaim the 24 lost provinces.",
            "Еліас: Століття тому Попеляста Порча знищила це королівство. Треба повернути 24 втрачені провінції.");
        AddSelf("Elias: Build me a drafting table here later, and I will chart a safe path to the forests.",
            "Еліас: Побудуй мені креслярський стіл — і я прокладу безпечний шлях до лісів.");
        AddSelf("Elias: The new table is perfect. I've charted the first 8 regions on the map behind me.",
            "Еліас: Новий стіл — досконалий. Я вже наніс перші 8 регіонів на мапу позаду мене.");
        AddSelf("Elias: Interact with the table to plan your assaults. We need those territories back.",
            "Еліас: Взаємодій зі столом, щоб планувати штурми. Ці території треба повернути.");
        AddSelf("Elias: You survived your first conquest. I knew you had the spark.",
            "Еліас: Ти пережив своє перше завоювання. Я знав, що в тобі є іскра.");
        AddSelf("Elias: Did you notice the black ash falling in the woods? That is the physical form of the Blight.",
            "Еліас: Помітив чорний попіл, що падає у лісах? Це фізична форма Порчі.");
        AddSelf("Elias: It corrupts the land and the minds of those who fall in battle. Stay vigilant.",
            "Еліас: Вона розкладає землю й розум тих, хто гине в бою. Будь пильним.");
        AddSelf("Elias: You fight like a demon. It reminds me of the old days...",
            "Еліас: Ти б'єшся як демон. Це нагадує мені старі часи...");
        AddSelf("Elias: I wasn't always a ragged scout. I was the Chief Cartographer of Aethelgard.",
            "Еліас: Я не завжди був обірваним розвідником. Я був Головним Картографом Етельгарду.");
        AddSelf("Elias: I drew the very borders you now bleed to reclaim. It breaks my heart to see them ruined.",
            "Еліас: Я малював ті самі кордони, за які ти зараз проливаєш кров. Серце розривається дивитися на них зруйнованими.");
        AddSelf("Elias: The alchemical lab is complete. The reagents cleared the faded ink on the parchments.",
            "Еліас: Алхімічну лабораторію завершено. Реагенти проявили вицвіле чорнило на пергаментах.");
        AddSelf("Elias: The Autumn Vales are now open to you. The woods there have burned to rust, and the dust hides more than leaves.",
            "Еліас: Осінні Доли тепер відкриті. Ліси там згоріли до іржі, а пил ховає не лише листя.");
        AddSelf("Elias: We are pushing them back. The Blight recedes where you walk.",
            "Еліас: Ми відтісняємо їх назад. Порча відступає там, де ти йдеш.");
        AddSelf("Elias: But the deeper you go into the Wastes, the older the magic gets. Do not underestimate them.",
            "Еліас: Але чим глибше в Пустках — тим давніша магія. Не недооцінюй їх.");
        AddSelf("Elias: The astrolabe is calibrated. I can finally chart a path through the magical blizzards.",
            "Еліас: Астролябію відкалібровано. Нарешті можу прокласти шлях крізь магічні хуртовини.");
        AddSelf("Elias: The Northern Peaks are unlocked. The entire map of Aethelgard is restored.",
            "Еліас: Північні Вершини відкриті. Уся мапа Етельгарду відновлена.");
        AddSelf("Elias: You are so close. Only the harshest lands remain.",
            "Еліас: Ти так близько. Залишились лише найсуворіші землі.");
        AddSelf("Elias: The King's personal guard fell in those mountains. They are ruthless. Prepare yourself.",
            "Еліас: Королівська особиста варта загинула в тих горах. Вони безжальні. Готуйся.");

        // === Region cinematic (RegionManager) ===
        Add("UNKNOWN REGION", "UNKNOWN REGION", "НЕВІДОМИЙ РЕГІОН");
        Add("PURIFY THE CORRUPTED TOTEMS", "PURIFY THE CORRUPTED TOTEMS", "ОЧИСТИ ЗАРАЖЕНІ ТОТЕМИ");
        Add("Press <b>SPACE</b> to Skip", "Press <b>SPACE</b> to Skip", "Натисни <b>ПРОБІЛ</b> щоб пропустити");
        Add("REGION CONQUERED", "REGION CONQUERED", "РЕГІОН ЗАВОЙОВАНО");
        Add("THE CURSE HAS BEEN LIFTED", "THE CURSE HAS BEEN LIFTED", "ПРОКЛЯТТЯ ЗНЯТО");
        Add("SLAY THE OVERLORD!", "SLAY THE OVERLORD!", "ЗНИЩ ВОЛОДАРЯ!");
        Add("SURVIVE THE SWARM!", "SURVIVE THE SWARM!", "ВИЖИВИ У РОЙОВИЩІ!");
        Add("SKELETON OVERLORD", "SKELETON OVERLORD", "СКЕЛЕТ-ВОЛОДАР");
        Add("[F] PURIFY TOTEM", "[F] PURIFY TOTEM", "[F] ОЧИСТИТИ ТОТЕМ");

        // === Extraction / codex ===
        Add("Press E to Return to Camp", "Press E to Return to Camp", "Натисни E щоб повернутися в табір");
        Add("[E] Read scroll", "[E] Read scroll", "[E] Прочитати сувій");
        Add("No scrolls recovered yet...", "No scrolls recovered yet...", "Сувоїв ще не знайдено...");
        Add("This scroll has not been recovered.", "This scroll has not been recovered.", "Цей сувій ще не знайдено.");

        // === Region rewards popup ===
        AddSelf("REGION REWARDS", "НАГОРОДИ ЗА РЕГІОН");
        AddSelf("Wood", "Дерево");
        AddSelf("Stone", "Камінь");
        AddSelf("Food", "Їжа");
        AddSelf("Diamonds", "Діаманти");
        AddSelf("Diamond", "Діамант");

        // === Level up / shop level tag / boss ===
        Add("MILESTONE_LEVEL_HP", "MILESTONE LV{0}: +10 Max HP", "РУБІЖ РІВ.{0}: +10 макс. HP");
        Add("SHOP_ITEM_LEVEL_TAG", "(Lv. {0}/{1})", "(Рів. {0}/{1})");
        Add("SHOP_NEED_MORE_DIAMONDS", "Need +{0} diamonds", "Потрібно +{0} діамантів");
        Add("PROMPT_OPEN_CHEST", "[E] Open Chest", "[E] Відкрити скриню");
        AddSelf("The Barracks is open! Walk over and press F to hire mercenaries — they'll conquer regions for you.",
            "Казарми відкриті! Підійди й натисни F, щоб найняти найманців — вони захоплять регіони замість тебе.");

        // === Armor compositional translation ===
        // Instead of registering 108 armor combinations, register the
        // WORDS. Tr's compositional fallback decomposes runtime-authored
        // asset names like "Abyssal Chestplate (Elite)" into these parts.
        // Sets
        AddSelf("Novice",     "Новачок");
        AddSelf("Mercenary",  "Найманець");
        AddSelf("Knight",     "Лицар");
        AddSelf("Barbarian",  "Варварський");
        AddSelf("Barbarian's","Варварський");
        AddSelf("Abyssal",    "Прірвний");
        AddSelf("Paladin",    "Паладинський");
        AddSelf("Royal",      "Королівський");
        // Pieces
        AddSelf("Helm",       "Шолом");
        AddSelf("Chestplate", "Латний Нагрудник");
        AddSelf("Gauntlets",  "Наручі");
        AddSelf("Belt",       "Пояс");
        AddSelf("Greaves",    "Поножі");
        AddSelf("Boots",      "Чоботи");
        // Variants
        AddSelf("(Sturdy)",   "(Міцний)");
        AddSelf("(Elite)",    "(Елітний)");

        // === Weapon names (only 5) ===
        AddSelf("Rusty Peasant Sword",       "Іржавий Селянський Меч");
        AddSelf("Iron Oathkeeper",           "Залізний Клятводержець");
        AddSelf("Barbarian Axe",             "Варварська Сокира");
        AddSelf("Barbarian's Officer Axe",   "Офіцерська Варварська Сокира");
        AddSelf("Aethelgard's Vengeance",    "Помста Етельгарду");

        // === Tutorial hint titles + bodies (HintData assets) ===
        AddSelf("ARMOR SLOTS", "СЛОТИ БРОНІ");
        AddSelf("Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
            "Шість слотів: голова, груди, руки, пояс, ноги, ступні. Ранги можна змішувати — Сила рахує кожен вдягнений предмет.");
        AddSelf("MELEE", "БЛИЖНІЙ БІЙ");
        AddSelf("Hold <b>LMB</b> to chain swings.", "Тримай <b>ЛКМ</b> для серії ударів.");
        AddSelf("BUILD", "БУДІВНИЦТВО");
        AddSelf("CAMP HUB", "ТАБІР");
        AddSelf("Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
            "Твій безпечний хаб. Підійди до слота будівлі й натисни <b>F</b> для огляду чи будівництва. Місії обирай на Дошці оголошень.");
        AddSelf("INCOMING ATTACK", "АТАКА");
        AddSelf("CLEARED REGION", "ЗАЧИЩЕНИЙ РЕГІОН");
        AddSelf("This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
            "Цей регіон уже очищено — тотеми мовчать. Лишились малі патрулі для фарму, але без хвиль босів.");
        AddSelf("DIAMONDS", "ДІАМАНТИ");
        AddSelf("Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
            "Діаманти — постійна валюта. <b>Винеси їх живим</b> — вони витрачаються в Магазині на зброю, броню та мета-покращення.");
        AddSelf("ENCOUNTER CLEARED", "ГРУПУ ЗАЧИЩЕНО");
        AddSelf("Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
            "Знищення цілого патруля чи табору дає бонусну купу здобичі. Полюй на сутички між тотемами, щоб накопичувати XP і діаманти.");
        AddSelf("BLACKSMITH'S FORGE", "КУЗНЯ КОВАЛЯ");
        AddSelf("Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
            "Кожен рівень Кузні підіймає <b>шкоду зброї</b> в місії: +2% / +5% / +8% / +11% / +15%. Додається поверх характеристик зброї.");
        AddSelf("GRENADE", "ГРАНАТА");
        AddSelf("HUNTER'S CABIN", "ХАТИНА МИСЛИВЦЯ");
        AddSelf("Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
            "Виробляє <b>ЇЖУ</b> щохвилини. Їжа — найрідкісніший базовий ресурс; прокачай Хатину перед будівлями вищих рівнів.");
        AddSelf("LEVEL UP", "НОВИЙ РІВЕНЬ");
        AddSelf("LUMBERJACK'S HUT", "ХАТА ЛІСОРУБА");
        AddSelf("Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
            "Виробляє <b>КОЛОДИ</b> щохвилини, що зберігаються у Сховищі. Дерево — найдешевший ресурс, але його потребує все.");
        AddSelf("WORLD MAP", "МАПА СВІТУ");
        AddSelf("STACK MULTIPLIER", "МНОЖНИК STACK");
        AddSelf("XP SHARDS", "ОСКОЛКИ ДОСВІДУ");
        AddSelf("STORAGE VAULT", "СХОВ ТАБОРУ");
        AddSelf("WEAPON UPGRADE", "ПОКРАЩЕННЯ ЗБРОЇ");
        AddSelf("ARMOR UPGRADE", "ПОКРАЩЕННЯ БРОНІ");
        AddSelf("CORRUPTED TOTEM", "ЗАРАЖЕНИЙ ТОТЕМ");
        AddSelf("BLACKSMITH'S SHOP", "МАГАЗИН КОВАЛЯ");
        AddSelf("PASSIVE INCOME", "ПАСИВНИЙ ДОХІД");
        AddSelf("Hold <b>E</b> to begin an upgrade. Resources are spent up-front. The build finishes over time — even when you're on a run.",
            "Тримай <b>E</b> для покращення. Ресурси витрачаються одразу. Будівництво завершиться з часом — навіть коли ти в поході.");
        AddSelf("Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw.",
            "Тримай <b>ПКМ</b> для прицілювання гранати. Час сповільниться. Відпусти щоб кинути.");
        AddSelf("Pick one of three upgrade cards each level. Hover for the effect, click to commit.",
            "Обирай одне з трьох покращень кожного рівня. Наведи для ефекту, клацни щоб обрати.");
        AddSelf("<b>WASD</b> to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.",
            "<b>WASD</b> — рух, миша — огляд. Тримай <b>SHIFT</b> для ривка й ухилення.");
        AddSelf("<b>Drag</b> to pan, scroll to zoom. Click an available region to see rewards and deploy when ready.",
            "<b>Тягни</b> для переміщення, скрол — масштаб. Клацни доступний регіон для нагород і вирушення.");
        AddSelf("Each armor piece can be levelled 0→5 in the Shop. Higher tier + level = bigger Power Score.",
            "Кожен предмет броні можна прокачати 0→5 у Магазині. Вищий ранг + рівень = більша Сила.");
        AddSelf("Raises your maximum Wood / Stone / Food capacity — otherwise resources overflow and cap at max.",
            "Підвищує макс. запас Дерева / Каменю / Їжі — інакше ресурси переливаються й обрізаються.");
        AddSelf("Spend diamonds in the Shop to level up your equipped weapon — bigger damage per swing.",
            "Витрачай діаманти в Магазині для прокачки зброї — більша шкода за удар.");
        AddSelf("Spend diamonds to unlock and upgrade gear — the higher-tier sets need Storage Vault upgrades to unlock.",
            "Витрачай діаманти на нові комплекти — вищі ранги потребують прокачки Схову.");
        AddSelf("Elite tells are slower and hit harder. Perfect-dodge them with SHIFT to trigger a crit + slow-mo.",
            "Елітні розмахи повільніші й сильніші. Perfect-dodge (SHIFT) — крит + slow-mo.");

        // === Roadside altar (dead-end mini-boss) ===
        Add("PROMPT_ACTIVATE_ALTAR", "[F] Activate Ancient Altar", "[F] Активувати Стародавній Вівтар");
        Add("TOAST_ALTAR_PURIFIED", "Altar purified! +◆{0}", "Вівтар очищено! +◆{0}");

        // === Tutorial hint fallback bodies (TutorialHints wraps through Tr) ===
        AddSelf("TIP", "ПОРАДА");
        AddSelf("Each level lets you pick one of three upgrades. Hover a card to read its effect, click to commit.",
            "Кожен рівень дає вибір одного з трьох покращень. Наведи на картку, щоб прочитати ефект, клацни щоб обрати.");
        AddSelf("Diamonds are persistent currency. Carry them out alive — they're spent in the Shop on weapons, armor, and meta-upgrades.",
            "Діаманти — постійна валюта. Винеси їх живим — вони витрачаються в Магазині на зброю, броню та мета-покращення.");
        AddSelf("Stand on the corrupted totem and press <b>F</b> to purify it. A wave of enemies will spawn — survive to claim the region.",
            "Стань на заражений тотем і натисни <b>F</b> для очищення. З'явиться хвиля ворогів — виживи, щоб захопити регіон.");
        AddSelf("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it — the next totem unlocks afterward.",
            "Активація тотема викликає хвилю. Знищ <b>усіх</b> ворогів для очищення — після цього відкриється наступний тотем.");
        AddSelf("TIP: red flash on an enemy = incoming attack. DASH (SHIFT) through it to dodge.",
            "ПОРАДА: червоний спалах на ворогові = атака. РИВОК (SHIFT) крізь неї — ухилення.");
        AddSelf("Welcome to camp — your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
            "Вітаємо в таборі — твоєму безпечному хабі. Підійди до будівлі й натисни <b>F</b> для огляду чи будівництва. Місії — на Дошці оголошень.");
        AddSelf("WASD to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.",
            "WASD — рух, миша — огляд. Тримай <b>SHIFT</b> для ривка й прослизай повз атаки.");
        AddSelf("Hold <b>G</b> to aim a grenade — releases when you let go. Slows time while aiming.",
            "Тримай <b>G</b> для прицілювання гранати — кидок при відпусканні. Час сповільнюється під час прицілювання.");
        AddSelf("STACK = enemies near you. At 15+ you start dealing multiplied damage. At 30+ you become a typhoon — but you also lose acceleration.",
            "STACK = вороги поруч. Від 15+ шкода множиться. Від 30+ ти тайфун — але втрачаєш прискорення.");
        AddSelf("ELITE windup detected. Dash (<b>SHIFT</b>) right as their flash peaks to trigger Perfect Dodge — guaranteed crit + slow-mo.",
            "ЕЛІТНИЙ замах! Ривок (<b>SHIFT</b>) у пік спалаху = Ідеальне ухилення — гарантований крит + слоу-мо.");
        AddSelf("Hold <b>LMB</b> to chain melee swings. Killing enemies grows the STACK — every 15 stacks adds a damage multiplier.",
            "Тримай <b>ЛКМ</b> для серії ударів. Вбивства ростять STACK — кожні 15 стаків додають множник шкоди.");
        AddSelf("Spend diamonds to unlock and upgrade weapons & armor. Higher tiers boost your Power Score, which gates harder regions.",
            "Витрачай діаманти на зброю та броню. Вищі рівні підіймають Силу, яка відкриває складніші регіони.");
        AddSelf("Enemies drop XP shards. Fill the XP bar to level up and pick a new upgrade.",
            "Вороги лишають осколки досвіду. Заповни шкалу XP, щоб підняти рівень і обрати покращення.");
        AddSelf("Drag to pan, scroll to zoom. Click an available region to see its rewards and deploy when ready.",
            "Тягни для переміщення, скрол — масштаб. Клацни доступний регіон, щоб побачити нагороди й вирушити.");
        AddSelf("Cleared encounter — bonus loot dropped at the camp center. Wipe more groups to stack rewards.",
            "Групу зачищено — бонусний лут у центрі табору. Знищуй більше груп, щоб нагороди стакались.");

        // === Tutorial hint bodies for newly-added mechanics ===
        AddSelf("Pick units + a tactic. Ambush is fast + risky, Assault is balanced, Siege is slow + safer. Win chance updates live.",
            "Обирай воїнів + тактику. Засідка — швидка + ризикова, Штурм — збалансована, Облога — повільна + безпечніша. Шанс перемоги оновлюється вживу.");
        AddSelf("Roadside altars summon a mini-boss on activation. Defeat it for a diamond + XP bonus. Optional but tempting.",
            "Придорожні вівтарі викликають міні-боса. Здолай його для бонусних діамантів + XP. Опційно, але спокусливо.");
        AddSelf("A staggered boss can be executed with F. A short cinematic + free kill. Do it whenever the prompt appears.",
            "Оглушеного боса можна добити натиском F. Коротка катсцена + безкоштовне вбивство. Роби це щоразу як з'являється підказка.");
        AddSelf("Your army returned victorious! The region flips to Conquered, its neighbours unlock, and you can send new campaigns.",
            "Твоя армія повернулася з перемогою! Регіон стає Захопленим, сусіди відкриваються, можеш відправляти нові кампанії.");
        AddSelf("Your army was defeated — fallen units are gone for good (permadeath). Hire replacements at the Barracks and try again.",
            "Твою армію переможено — загиблі воїни втрачені назавжди (пермадеус). Найми нових у Казармах і спробуй знову.");
        AddSelf("Region cleared! Its neighbours are now Available. Chain conquests outward — the map opens as you go.",
            "Регіон зачищено! Його сусіди тепер Доступні. Захоплюй ланцюгом назовні — мапа розкривається по мірі просування.");
        AddSelf("The Storage Vault raises your max Wood / Stone / Food capacity. Upgrade it BEFORE big builds so nothing overflows.",
            "Схов Табору підіймає макс. запас Дерева / Каменю / Їжі. Прокачай його ДО великих будов, щоб ресурси не переливались.");
        AddSelf("The Hunter's Cabin produces FOOD per minute — the rarest basic resource. Prioritise it before high-tier builds.",
            "Хатина Мисливця виробляє ЇЖУ за хвилину — найрідкісніший базовий ресурс. Прокачай її раніше за будівлі вищих рівнів.");
        AddSelf("The Lumberjack's Hut generates LOGS per minute. Cheapest resource but every build needs some.",
            "Хата Лісоруба виробляє КОЛОДИ за хвилину. Найдешевший ресурс, але кожна будова щось потребує.");
        AddSelf("The Forge boosts your in-mission weapon damage by up to +15% at max level. Stacks with weapon tier.",
            "Кузня підіймає шкоду зброї в місії до +15% на макс. рівні. Множиться на ранг зброї.");

        // === Achievements ===
        Add("ACHIEVEMENT_UNLOCKED", "Achievement unlocked: {0}", "Досягнення відкрито: {0}");
        AddSelf("ACHIEVEMENT UNLOCKED", "ДОСЯГНЕННЯ ВІДКРИТО");
        AddSelf("First Steps",              "Перші кроки");
        AddSelf("Homestead",                "Домівка");
        AddSelf("Scout's Map",              "Мапа Розвідника");
        AddSelf("First Blood",              "Перша кров");
        AddSelf("Supply Lines",             "Постачання");
        AddSelf("For Hire",                 "На службу");
        AddSelf("March of War",             "Марш війни");
        AddSelf("Veterans",                 "Ветерани");
        AddSelf("Strategist",               "Стратег");
        AddSelf("Halfway",                  "На півдорозі");
        AddSelf("Altar Hunter",             "Мисливець на Вівтарі");
        AddSelf("Executioner",              "Кат");
        AddSelf("The Shopkeeper's Friend",  "Друг Крамаря");
        AddSelf("Untouchable",              "Невразливий");
        AddSelf("Blood in the Air",         "Кров у повітрі");
        AddSelf("City Siege",               "Облога міста");
        AddSelf("The Throne Taken",         "Трон здобуто");
        AddSelf("Kingdom Restored",         "Королівство відроджено");
        AddSelf("Lore Master",              "Знавець Легенд");
        AddSelf("Deep Pockets",             "Глибокі кишені");

        // Achievement descriptions (English == key). One-line each.
        AddSelf("Complete the tutorial.",                            "Пройди навчання.");
        AddSelf("Return to the camp for the first time.",            "Вперше повернись до табору.");
        AddSelf("Upgrade the Scout's Lodge to level 2.",             "Покращ Хижу Розвідника до 2 рівня.");
        AddSelf("Conquer your first region.",                        "Захопи свій перший регіон.");
        AddSelf("Build the Storage Vault.",                          "Збудуй Сховище.");
        AddSelf("Hire your first mercenary.",                        "Найми першого найманця.");
        AddSelf("Send your first army on a campaign.",               "Відправ першу армію в похід.");
        AddSelf("Fill your entire mercenary roster (5 units).",      "Наповни весь склад найманців (5 юнітів).");
        AddSelf("Win an auto-battle with a Siege tactic.",           "Виграй авто-бій з тактикою Облога.");
        AddSelf("Conquer 12 regions.",                               "Захопи 12 регіонів.");
        AddSelf("Purify a roadside altar.",                          "Очисти придорожній вівтар.");
        AddSelf("Perform a Glory Kill on a boss.",                   "Виконай Славне Вбивство над босом.");
        AddSelf("Spend 500 diamonds in the Shop.",                   "Витрать 500 діамантів у Крамниці.");
        AddSelf("Land a Perfect Dodge.",                             "Виконай Ідеальний Ухил.");
        AddSelf("Reach a 15-enemy Stack.",                           "Досягни стеку з 15 ворогів.");
        AddSelf("Conquer the Citadel Outskirts.",                    "Захопи Околиці Цитаделі.");
        AddSelf("Defeat the Overlord in the Throne Room.",           "Перемож Володаря в Тронній залі.");
        AddSelf("Conquer every region in Aethelgard.",               "Захопи кожен регіон Етельгарду.");
        AddSelf("Recover 5 lore scrolls.",                           "Відшукай 5 свитків легенд.");
        AddSelf("Hoard 2000 diamonds at once.",                      "Накопич 2000 діамантів одночасно.");

        // === Level-up upgrades (names, flavor descriptions, stat lines) ===
        // Each upgrade is a 3-string set. The English literal is the loc
        // key. Registered via AddSelf so a UK player sees translations,
        // an EN player sees the authored source.
        AddSelf("Vitality Reserves",                                                  "Резерви Витривалості");
        AddSelf("Forged sinew. Each layer means another swing you outlast.",          "Загартовані жили. Кожен шар — ще один удар, який ти переживеш.");
        AddSelf("+10 Max HP",                                                         "+10 макс. HP");
        AddSelf("Vanguard March",                                                     "Хода Авангарду");
        AddSelf("Lighter step, longer stride. The blade always arrives first.",       "Легший крок, довший розмах. Клинок завжди прибуває першим.");
        AddSelf("+0.5 Speed",                                                         "+0.5 швидкості");
        AddSelf("Siege Might",                                                        "Облогова Сила");
        AddSelf("The hammer drinks deeper. Bones break at half the effort.",          "Молот п'є глибше. Кістки ламаються з півзусилля.");
        AddSelf("+5 Damage",                                                          "+5 шкоди");
        AddSelf("Crystal Lure",                                                       "Приманка Кристалів");
        AddSelf("Aether shards leap toward you from farther afield.",                 "Осколки Ефіру летять до тебе з більшої відстані.");
        AddSelf("+0.5 Pickup Range",                                                  "+0.5 радіусу підбирання");
        AddSelf("Whetstone Rhythm",                                                   "Ритм Точила");
        AddSelf("The swing-arc tightens. More strikes per breath.",                   "Дуга удару стискається. Більше ударів на подих.");
        AddSelf("+15 Atk Speed",                                                      "+15 швидкості атаки");
        AddSelf("Aethelgard Plate",                                                   "Броня Етельгарду");
        AddSelf("Damp the next blow with old steel and older oaths.",                 "Приглуш наступний удар старою сталлю і ще старішими клятвами.");
        AddSelf("+5% Damage Resist",                                                  "+5% опору шкоди");
        AddSelf("Field Medicine",                                                     "Польова Медицина");
        AddSelf("Slow knit, but knit it does. Health returns with every footfall.",   "Повільно, але зростається. Здоров'я повертається з кожним кроком.");
        AddSelf("+0.3 HP/sec",                                                        "+0.3 HP/сек");
        AddSelf("Keen Eye",                                                           "Гостре Око");
        AddSelf("You read where bone is brittle. Strikes find the weak point oftener.","Ти бачиш, де кістка тендітна. Удари частіше знаходять слабке місце.");
        AddSelf("+5% Crit Chance",                                                    "+5% шансу криту");
        AddSelf("Executioner's Edge",                                                 "Лезо Ката");
        AddSelf("When the blade bites true, it bites deeper.",                        "Коли клинок кусає точно — кусає глибше.");
        AddSelf("+25% Crit Damage",                                                   "+25% крит-шкоди");
        AddSelf("Bloodbound Pact",                                                    "Кривавий Пакт");
        AddSelf("Every wound you deliver feeds you back a sip.",                      "Кожна завдана рана повертає тобі ковток.");
        AddSelf("+5% Lifesteal",                                                      "+5% викрадання життя");
        AddSelf("Wind-Touched",                                                       "Торкнутий Вітром");
        AddSelf("The air parts before you. Some blows pass through nothing.",         "Повітря розступається перед тобою. Деякі удари проходять крізь порожнечу.");
        AddSelf("+5% Dodge",                                                          "+5% ухилу");
        AddSelf("Reaver's Reward",                                                    "Нагорода Розбійника");
        AddSelf("Each kill stitches another scar shut.",                              "Кожне вбивство зашиває ще один шрам.");
        AddSelf("+3 HP per Kill",                                                     "+3 HP за вбивство");
        AddSelf("Wardbreaker Sigil",                                                  "Печатка Руйнівника Вартового");
        AddSelf("Those who strike you bleed for the privilege.",                      "Ті, хто б'ють тебе — платять за цю честь кров'ю.");
        AddSelf("+15% Thorns",                                                        "+15% шипів");
        AddSelf("Soulreader",                                                         "Читач Душ");
        AddSelf("You hear the song each fallen soul carries. Learn faster.",          "Ти чуєш пісню, яку несе кожна полегла душа. Вчишся швидше.");
        AddSelf("+15% XP Gain",                                                       "+15% отримання досвіду");
        AddSelf("Hoarder's Gaze",                                                     "Погляд Скнари");
        AddSelf("Aether shards spill heavier where you walk.",                        "Осколки Ефіру сиплються рясніше там, де ти йдеш.");
        AddSelf("+20% Diamond Gain",                                                  "+20% приросту діамантів");

        // === Credits body (prose lines shown between headers) ===
        AddSelf("Hollow Siege / Aethelgard",                                "Hollow Siege / Етельгард");
        AddSelf("Game Design, Programming, Level Design",                   "Гейм-дизайн, програмування, дизайн рівнів");
        AddSelf("3D Models & Environment",                                  "3D-моделі та оточення");
        AddSelf("FMOD Studio by Firelight Technologies",                    "FMOD Studio від Firelight Technologies");
        AddSelf("English · Ukrainian",                                      "Англійська · Українська");

        // === Compass cardinals (MapAAAEnhancer rose) ===
        Add("COMPASS_N", "N", "Пн");
        Add("COMPASS_S", "S", "Пд");
        Add("COMPASS_E", "E", "Сх");
        Add("COMPASS_W", "W", "Зх");

        // === Inspector-authored labels caught by AutoLocalizeScene ===
        // These strings live on TMP components in scenes / prefabs, not
        // in code. The walker at scene load looks them up as keys and
        // swaps to the localised value. Every string here MUST match the
        // authored English exactly (case, punctuation, spacing).
        AddSelf("Achievements",           "Досягнення");
        AddSelf("CONQUER REWARDS",        "НАГОРОДИ ЗА ЗАХОПЛЕННЯ");
        AddSelf("EMBARK ON JOURNEY",      "ВИРУШИТИ В ПОХІД");
        AddSelf("Hold the Line",          "Тримати лінію");
        AddSelf("Rewards:",               "Нагороди:");
        AddSelf("UNITS",                  "ЮНІТИ");
        AddSelf("BARRACKS",               "КАЗАРМА");
        AddSelf("Upgrade UNITS",          "Покращити ЮНІТИ");
        AddSelf("Upgrade BARRACKS",       "Покращити КАЗАРМУ");
        AddSelf("Purchase",               "Купити");
        AddSelf("Sell",                   "Продати");
        AddSelf("Equip",                  "Одягнути");
        AddSelf("Unequip",                "Зняти");
        AddSelf("Owned",                  "Володієте");
        AddSelf("New",                    "Новий");
        AddSelf("Continue",               "Продовжити");
        // The main menu's four buttons are authored as "Continue" /
        // "Achievements" / "Settings" / "Quit". The first two had entries; the
        // last two only ever got an Add5(), which supplies RU/ES/DE/FR/PL and no
        // English or Ukrainian at all -- so Tr() found nothing, fell through to
        // nothing, and returned the key. That is why the menu showed two
        // translated buttons above two English ones.
        AddSelf("Settings",               "Налаштування");
        AddSelf("Quit",                   "Вийти");
        AddSelf("Retry",                  "Спробувати знову");
        AddSelf("Return to Camp",         "Повернутись до табору");
        AddSelf("Return to Menu",         "На головну");
        AddSelf("Play",                   "Грати");
        AddSelf("Start",                  "Почати");
        AddSelf("Close",                  "Закрити");
        AddSelf("Confirm",                "Підтвердити");
        AddSelf("Take Mission",           "Взяти місію");
        AddSelf("TAKE MISSION",           "ВЗЯТИ МІСІЮ");
        AddSelf("Accept",                 "Прийняти");
        AddSelf("Decline",                "Відхилити");
        AddSelf("Skip",                   "Пропустити");
        AddSelf("Back",                   "Назад");
        AddSelf("Next",                   "Далі");

        // === Loading-screen hints (LoadingCanvas.gameHints array) ===
        AddSelf("The Kingdom of Aethelgard does not forgive mistakes. Always compare your Power with the Recommended Power of a region before venturing out.",
                "Королівство Етельгард не пробачає помилок. Завжди порівнюй свою Силу з Рекомендованою Силою регіону, перш ніж вирушати.");
        AddSelf("Retreat is not cowardice. If a battle turns against you, it is better to Give Up and return to Camp than to perish in the woods.",
                "Відступ — не боягузтво. Якщо бій обертається проти тебе, краще Здатись і повернутись до табору, ніж загинути в лісі.");
        AddSelf("Grenades are your best friend against a crowd. Use them to thin the enemy ranks before drawing your sword.",
                "Гранати — твій найкращий друг проти натовпу. Використовуй їх, щоб прорідити лави ворогів, перш ніж діставати меч.");
        AddSelf("Even the thickest helmet won't save you if you stand still. Keep moving during combat.",
                "Навіть найтовщий шолом не врятує, якщо ти стоїш на місці. Постійно рухайся в бою.");
        AddSelf("Conquered territories provide passive income. Don't forget to regularly collect resources from your domain.",
                "Захоплені території дають пасивний прибуток. Не забувай регулярно збирати ресурси зі своїх володінь.");
        AddSelf("Invest wood, stone, and food to upgrade your controlled regions. Higher levels yield more resources per hour.",
                "Вкладай дерево, камінь і їжу в покращення підконтрольних регіонів. Вищі рівні дають більше ресурсів на годину.");
        AddSelf("Gems are incredibly rare. Spend them wisely and save them for the most crucial upgrades.",
                "Самоцвіти неймовірно рідкісні. Витрачай їх обачно й бережи для найважливіших покращень.");
        AddSelf("A well-fed warrior fights better. A steady supply of food from your territories is vital for expanding your influence.",
                "Ситий воїн б'ється краще. Стабільне постачання їжі з твоїх територій — запорука розширення впливу.");
        AddSelf("Explore the World Map thoroughly. New territories can hide both vast riches and lethal dangers.",
                "Досліджуй Карту Світу ретельно. Нові території можуть ховати як великі багатства, так і смертельну небезпеку.");
        AddSelf("They say in Stonefall Quarry, undead miners still mindlessly swing their pickaxes. Stay on your guard.",
                "Кажуть, у Кам'яному Каменярі мертві шахтарі досі бездумно махають кирками. Тримай варту.");
        AddSelf("Your Camp is the only truly safe haven in all of Aethelgard. Return there to catch your breath by the fire.",
                "Твій Табір — єдина по-справжньому безпечна гавань у всьому Етельгарді. Повертайся туди перевести дух біля вогнища.");
        AddSelf("The dead do not feel pain, but they can still be hacked to pieces. Keep your blade sharp.",
                "Мертві не відчувають болю, але їх усе одно можна порубати на шматки. Тримай клинок гострим.");
        AddSelf("Only the strongest and most ruthless rulers can unite the fractured Kingdom of Aethelgard. Will you be one of them?",
                "Лише найсильніші й найжорстокіші правителі можуть об'єднати роздертий Етельгард. Чи станеш ти одним із них?");
        AddSelf("The dense, dark forests and steep cliffs of Aethelgard show no mercy to those who lose their focus.",
                "Густі темні ліси й круті скелі Етельгарду не милують тих, хто втрачає пильність.");
        AddSelf("New armor doesn't just increase your defense—it changes your appearance. Find gear worthy of a true lord.",
                "Нова броня не тільки збільшує захист — вона змінює твій вигляд. Знайди спорядження, гідне справжнього лорда.");
        AddSelf("Always check the Notice Board in your Camp. It frequently offers new, lucrative contracts and missions.",
                "Завжди перевіряй Дошку Оголошень у Таборі. На ній часто з'являються нові вигідні контракти й місії.");
        AddSelf("Heavy armor provides excellent protection against direct hits, but it slows you down. Find your perfect balance in battle.",
                "Важка броня чудово захищає від прямих ударів, але сповільнює. Знайди свій ідеальний баланс у бою.");
        AddSelf("Getting dizzy from the action? You can always disable Screen Shake or adjust your Mouse Sensitivity in the Settings menu.",
                "Крутиться голова від дії? Ти завжди можеш вимкнути Тряску Екрану або відрегулювати Чутливість Миші в меню Налаштувань.");

        // Barracks upgrade tier prose ("Unlocks X recruits", etc.)
        AddSelf("Unlocks new recruit types",       "Відкриває нові типи рекрутів");
        AddSelf("BASIC LEVY — OFFICER FEUDAL ONLY","БАЗОВИЙ НАБІР — ЛИШЕ ФЕОДАЛЬНИЙ ОФІЦЕР");

        // Mercenary flavor descriptions (MercenaryData authored English).
        AddSelf("Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Levy would break against.",
                "Освячені чемпіони Етельгарду, віддані сталі й вогню. Один Лицар у строю здатен утримати пролом, від якого Ополчення розсипалось би.");
        AddSelf("Farmers with pitchforks and stubborn courage. Cheap to hire, quick to fall, but a full line of them turns a hopeless assault into an even one.",
                "Селяни з вилами і впертою відвагою. Дешеві, гинуть швидко — але повний ряд перетворює безнадійний штурм на рівний бій.");
        AddSelf("Silent scouts from the borderland forests. Devastating against unarmored conscripts and the pace-setters of any ambush.",
                "Мовчазні розвідники з прикордонних лісів. Спустошливі проти беззбройних новобранців і задають темп будь-якій засідці.");

        // Building descriptions (CampBuilding authored English).
        AddSelf("A reinforced cellar to keep your camp's resources safe from the harsh weather and scavengers.",
                "Укріплений льох, що береже ресурси табору від негоди і мародерів.");

        // === Shop category labels (Inspector-authored on tab buttons) ===
        AddSelf("Sword",     "Меч");
        AddSelf("Axe",       "Сокира");
        AddSelf("Shield",    "Щит");
        AddSelf("Helmet",    "Шолом");
        AddSelf("Gloves",    "Рукавиці");
        AddSelf("Legguards", "Поножі");
        AddSelf("BACK TO CATEGORIES", "ДО КАТЕГОРІЙ");

        // === Shop weapon names + descriptions ===
        AddSelf("Rusty Peasant Sword",         "Іржавий Селянський Меч");
        AddSelf("Iron Oathkeeper",             "Залізний Клятводержець");
        AddSelf("Aethelgard's Vengeance",      "Помста Етельгарду");
        AddSelf("Barbarian Axe",               "Варварська Сокира");
        AddSelf("Barbarian's Officer Axe",     "Офіцерська Варварська Сокира");
        AddSelf("Pulled from the cellar of a torched farm in the Aethelgard ruins. Edge chipped, balance gone — but it still bites.",
                "Витягнутий з льоху випаленої ферми в руїнах Етельгарду. Лезо щерблене, баланс втрачено — але він досі кусає.");
        AddSelf("Forged in the Royal Smithy. What a knight receives at his vigil — plain steel, perfect balance.",
                "Викуваний у Королівській Кузні. Те, що лицар отримує на своїй чуванні — проста сталь, ідеальний баланс.");
        AddSelf("Recovered from the King's tomb beneath Old Aethelgard. The steel is older than the kingdom and remembers every hand that has carried it.",
                "Здобутий з гробниці короля під Старим Етельгардом. Сталь старша за королівство й пам'ятає кожну руку, що її несла.");
        AddSelf("Crude work of the Northclans. Hard wood, harder iron, and a leather thong stained with last winter's blood.",
                "Груба робота Північних Кланів. Тверде дерево, ще твердіше залізо і шкіряний ремінь, змочений минулозимовою кров'ю.");
        AddSelf("Officer's piece of the Wild Clans. Rune-etched for the Bear Spirit; its weight rewards a single, killing blow.",
                "Офіцерська зброя Диких Кланів. Гравірована рунами Ведмежого Духа; її вага винагороджує один-єдиний смертельний удар.");

        // === Shop armor descriptions (all 36 unique strings) ===
        AddSelf("A knight's chestplate, fluted in the old style of the capital.",
                "Лицарський нагрудник, з жолобами в старому стилі столиці.");
        AddSelf("A sellsword's chestplate, repainted twice over a different sigil each campaign.",
                "Нагрудник найманця, двічі перефарбований — щоразу під інший знак.");
        AddSelf("Abyssal belt. Its clasp is shaped as something old, and never quite still.",
                "Прірвний пояс. Його застібка вирізьблена як щось стародавнє й ніколи не зовсім нерухоме.");
        AddSelf("Abyssal boots. The wearer's footprints, faint at first, deepen over miles. Why is unknown.",
                "Прірвні чоботи. Сліди носія, ледь помітні спочатку, поглиблюються з милями. Причина невідома.");
        AddSelf("Abyssal chestplate. It does not rust. It does not warm. It does not breathe with the wearer.",
                "Прірвний нагрудник. Не іржавіє. Не гріється. Не дихає з носієм.");
        AddSelf("Abyssal gauntlets. The grip closes a heartbeat after the wearer wills it.",
                "Прірвні наручі. Хватка стискається на удар серця пізніше волі носія.");
        AddSelf("Abyssal leggings. Cold metal that takes no scratch and casts the wrong shadow.",
                "Прірвні поножі. Холодний метал, що не бере подряпин і кидає невірну тінь.");
        AddSelf("Articulated plate leggings, oiled against the rain of the borderlands.",
                "Шарнірні пластинчасті поножі, змащені проти дощу прикордоння.");
        AddSelf("Belt of a Royal Order knight. The buckle is shaped as a falcon mid-strike.",
                "Пояс лицаря Королівського Ордену. Пряжка вирізьблена як сокіл у польоті удару.");
        AddSelf("Belt of the Royal Sash. Bears the bear-spirit clasp passed from sworn-brother to sworn-brother.",
                "Пояс Королівської Стрічки. Носить застібку Ведмежого Духа, передану від побратима до побратима.");
        AddSelf("Boots of the Hollow Sun. Each step is said to drive a foot deeper into hallowed soil.",
                "Чоботи Порожнього Сонця. Кажуть, кожен крок вганяє ступню глибше в освячений ґрунт.");
        AddSelf("Cord-and-plate belt of the Order. Three silver bells warn the wearer of curses.",
                "Пояс Ордену зі шнурів і пластин. Три срібні дзвіночки попереджають носія про прокляття.");
        AddSelf("Drill-yard gauntlets. The grip is sturdy; the knuckles, untested.",
                "Наручі з учбового плацу. Хватка міцна; кулаки — неперевірені.");
        AddSelf("Gauntlets blessed at the Hollow Sun chapel. Filigree of holy runes.",
                "Наручі, освячені в каплиці Порожнього Сонця. Філігрань святих рун.");
        AddSelf("Gauntlets fitted by the Royal Master Smith. The plates whisper when fingers close.",
                "Наручі, підігнані Королівським Майстром Кузні. Пластини шепочуть, коли пальці стискаються.");
        AddSelf("Heavy belt with hooks for spoils — purse, hatchet, a saint's finger.",
                "Важкий пояс з гачками для здобичі — гаманець, топірець, палець святого.");
        AddSelf("Helm dredged from beneath the Bloodstone Mines. It is not iron. The smiths refuse to name what it is.",
                "Шолом, витягнутий з-під Кривавокам'яних Шахт. Це не залізо. Ковалі відмовляються називати що це.");
        AddSelf("Helm of the Crown's Companion. The visor is inlaid with silver bear-spirit runes.",
                "Шолом Королівського Побратима. Забрало інкрустоване срібними рунами Ведмежого Духа.");
        AddSelf("Helm of the Hollow Sun. The seer's prayer is etched along the cheekguard.",
                "Шолом Порожнього Сонця. Молитва провидця вигравірувана вздовж нащічника.");
        AddSelf("Hobnail boots of the Aethelgard infantry. The soles still bite cobblestone.",
                "Шиповані чоботи піхоти Етельгарду. Підошви досі гризуть бруківку.");
        AddSelf("Issue chestplate of the city watch. The lining still smells of mothproof.",
                "Стандартний нагрудник міської варти. Підкладка досі пахне засобом від молі.");
        AddSelf("Knight's boots, weighted for the saddle and slow on broken ground.",
                "Лицарські чоботи, обважені для сідла й повільні на нерівному ґрунті.");
        AddSelf("Knight's helm forged in the Royal Smithy. The visor still carries the king's seal.",
                "Лицарський шолом, викуваний у Королівській Кузні. Забрало досі несе королівську печать.");
        AddSelf("Mercenary gauntlets, polished only where coin is counted.",
                "Найманські наручі, натерті лише там, де рахують монети.");
        AddSelf("Open-faced helm of the Lowland Free Companies. The brow bears a healed crack.",
                "Відкритий шолом Низинних Вільних Загонів. На чолі — загоєна тріщина.");
        AddSelf("Paladin's chestplate. It hums faintly when corruption draws near.",
                "Нагрудник паладина. Тихо гуде, коли скверна наближається.");
        AddSelf("Patched campaign leggings. Whatever they were paid, it bought one more season.",
                "Латані похідні поножі. Що б їм не заплатили — вистачило на ще один сезон.");
        AddSelf("Plain leather belt of the foot militia. Bears a single dull buckle.",
                "Простий шкіряний пояс піхотного ополчення. Носить одну тьмяну пряжку.");
        AddSelf("Quilted leggings cut for long marches. Easy to mend in the field.",
                "Стьобані поножі, скроєні для довгих маршів. Легко полагодити в полі.");
        AddSelf("Royal chestplate of the King's Inner Guard. Lined with crimson, weighted for ceremony and killing.",
                "Королівський нагрудник Внутрішньої Гвардії. Підбитий кармазином, обважений для церемонії і вбивства.");
        AddSelf("Royal greaves, polished only when a king's eye might fall upon them.",
                "Королівські поножі, натерті лише коли на них може впасти око короля.");
        AddSelf("Royal leggings, the steel scoured by ash to a near-black sheen.",
                "Королівські поножі, сталь витерта попелом до майже чорного полиску.");
        AddSelf("Sanctified leggings. They never tire the knee, neither in prayer nor in charge.",
                "Освячені поножі. Ніколи не втомлюють коліна — ні в молитві, ні в атаці.");
        AddSelf("Standard militia helm. Light dents from drills, no real battle scars.",
                "Стандартний шолом ополчення. Легкі вм'ятини від навчань, жодних справжніх бойових шрамів.");
        AddSelf("Tournament gauntlets reissued for war. The fingerplates click softly with each step.",
                "Турнірні наручі, повторно видані для війни. Пальцеві пластини тихо клацають з кожним кроком.");
        AddSelf("Worn boots that have walked from the Bone Coast to the Hollow Pass.",
                "Зношені чоботи, що пройшли від Кістяного Узбережжя до Порожнього Перевалу.");

        // === Main menu extended ===
        Add("MENU_CONFIRM_NEW_GAME",
            "Start a new game?\n\nAll camp progress, conquered regions and mercenaries will be lost. Settings + shop unlocks are kept.",
            "Почати нову гру?\n\nВесь прогрес табору, захоплені регіони й найманці будуть втрачені. Налаштування й розблоковане в магазині залишиться.");
        Add("MENU_CONFIRM_QUIT",
            "Quit the game?",
            "Вийти з гри?");

        // === Credits ===
        Add("CREDITS_HEADER_STUDIO",       "STUDIO",             "СТУДІЯ");
        Add("CREDITS_HEADER_DESIGN",       "DESIGN & CODE",      "ДИЗАЙН І КОД");
        Add("CREDITS_HEADER_ART",          "ART",                "АРТ");
        Add("CREDITS_HEADER_ENGINE",       "ENGINE",             "РУШІЙ");
        Add("CREDITS_HEADER_AUDIO",        "AUDIO",              "АУДІО");
        Add("CREDITS_HEADER_ASSETS",       "ASSETS & PLUGINS",   "РЕСУРСИ ТА ПЛАГІНИ");
        Add("CREDITS_HEADER_LOCALISATION", "LOCALISATION",       "ЛОКАЛІЗАЦІЯ");
        Add("CREDITS_HEADER_THANKS",       "SPECIAL THANKS",     "ОСОБЛИВА ПОДЯКА");
        Add("CREDITS_HEADER_COPYRIGHT",    "COPYRIGHT",          "АВТОРСЬКІ ПРАВА");
        Add7("CREDITS_HEADER_FONTS", "FONTS", "ШРИФТИ", "ШРИФТЫ", "FUENTES", "SCHRIFTARTEN", "POLICES", "CZCIONKI");
        // The main menu's Credits button label (title case, like "Settings" and "Quit").
        Add7("Credits", "Credits", "Автори", "Авторы", "Créditos", "Mitwirkende", "Crédits", "Twórcy");
        // The main menu's New Game button (title case, like the other menu buttons).
        Add7("New Game", "New Game", "Нова гра", "Новая игра", "Nueva partida", "Neues Spiel", "Nouvelle partie", "Nowa gra");
        Add7("MENU_NEW_GAME_YES", "Start Over", "Почати заново", "Начать заново", "Empezar de nuevo", "Neu beginnen", "Recommencer", "Zacznij od nowa");
        // Main menu: the line under the logo, and the small second line the
        // Quit button shows while it waits for the second click.
        // Barracks panel captions.
        Add7("MERC_IN_SQUAD", "In squad", "У загоні", "В отряде", "En la escuadra", "Im Trupp", "Dans l'escouade", "W oddziale");
        Add7("MERC_NEXT_LEVEL", "Next level", "Наступний рівень", "Следующий уровень", "Siguiente nivel", "Nächste Stufe", "Niveau suivant", "Następny poziom");
        Add7("MENU_SUBTITLE", "The Kingdom of Aethelgard", "Королівство Етельгард", "Королевство Этельгард", "El Reino de Aethelgard", "Das Königreich Aethelgard", "Le Royaume d'Aethelgard", "Królestwo Aethelgardu");
        // Loading screen: the stage over the bar (the number is beside it) and
        // the caption of the tip plate.
        Add7("LOADING_STAGE_ASSETS", "Loading assets", "Завантаження ресурсів", "Загрузка ресурсов", "Cargando recursos", "Lade Ressourcen", "Chargement", "Ładowanie zasobów");
        Add7("LOADING_STAGE_WORLD", "Generating world", "Генерація світу", "Генерация мира", "Generando mundo", "Generiere Welt", "Génération du monde", "Generowanie świata");
        Add7("LOADING_TIP", "Tip", "Порада", "Совет", "Consejo", "Tipp", "Astuce", "Wskazówka");
        Add7("MENU_CONFIRM_QUIT_HINT", "Click again to quit · Esc to cancel", "Натисни ще раз, щоб вийти · Esc — скасувати", "Нажми ещё раз, чтобы выйти · Esc — отмена", "Pulsa otra vez para salir · Esc para cancelar", "Erneut klicken zum Beenden · Esc zum Abbrechen", "Clique encore pour quitter · Échap pour annuler", "Kliknij ponownie, aby wyjść · Esc, aby anulować");
        // Region events: the wandering merchant, the treasure map, the night hunt.
        Add7("PROMPT_TRADE", "[E] Trade", "[E] Торгувати", "[E] Торговать", "[E] Comerciar", "[E] Handeln", "[E] Commercer", "[E] Handluj");
        Add7("MERCHANT_GREET", "Merchant: Long roads, and the dead don't sleep. Care to buy something before you go on?", "Торговець: Дороги довгі, а мертві не сплять. Купиш щось, перш ніж іти далі?", "Торговец: Дороги длинные, а мёртвые не спят. Купишь что-нибудь, прежде чем идти дальше?", "Mercader: Los caminos son largos y los muertos no duermen. ¿Compras algo antes de seguir?", "Händler: Lange Wege, und die Toten schlafen nicht. Willst du etwas kaufen, bevor du weiterziehst?", "Marchand : Les routes sont longues et les morts ne dorment pas. Tu achètes quelque chose avant de repartir ?", "Kupiec: Drogi są długie, a umarli nie śpią. Kupisz coś, zanim ruszysz dalej?");
        Add7("MERCHANT_AGAIN", "Merchant: Anything else?", "Торговець: Ще щось?", "Торговец: Что-нибудь ещё?", "Mercader: ¿Algo más?", "Händler: Sonst noch etwas?", "Marchand : Autre chose ?", "Kupiec: Coś jeszcze?");
        Add7("MERCHANT_POOR", "Merchant: That won't cover it, friend.", "Торговець: Цього не вистачить, друже.", "Торговец: Этого не хватит, друг.", "Mercader: Con eso no alcanza, amigo.", "Händler: Das reicht nicht, Freund.", "Marchand : Ça ne suffira pas, l'ami.", "Kupiec: To nie wystarczy, przyjacielu.");
        Add7("MERCHANT_SOLD", "Merchant: A fine choice. What else?", "Торговець: Добрий вибір. Що ще?", "Торговец: Хороший выбор. Что ещё?", "Mercader: Buena elección. ¿Qué más?", "Händler: Gute Wahl. Was noch?", "Marchand : Bon choix. Quoi d'autre ?", "Kupiec: Dobry wybór. Co jeszcze?");
        Add7("MERCHANT_SOLD_OUT", "Merchant: That's all I carry. Safe roads.", "Торговець: Це все, що я віз. Безпечних доріг.", "Торговец: Это всё, что у меня было. Безопасных дорог.", "Mercader: Es todo lo que llevo. Buen camino.", "Händler: Mehr habe ich nicht. Sichere Wege.", "Marchand : C'est tout ce que j'ai. Bonne route.", "Kupiec: To wszystko, co mam. Bezpiecznej drogi.");
        Add7("MERCHANT_FAREWELL", "Farewell.", "Бувай.", "Бывай.", "Adiós.", "Leb wohl.", "Adieu.", "Bywaj.");
        Add7("MERCHANT_LEAVE", "Nothing, thanks.", "Нічого, дякую.", "Ничего, спасибо.", "Nada, gracias.", "Nichts, danke.", "Rien, merci.", "Nic, dziękuję.");
        Add7("MERCHANT_BOUGHT", "Bought: {0}", "Куплено: {0}", "Куплено: {0}", "Comprado: {0}", "Gekauft: {0}", "Acheté : {0}", "Kupiono: {0}");
        Add7("MERCHANT_MAP_REFUND", "The merchant takes the map back — there is nowhere left to dig here.", "Торговець забрав карту назад — тут більше ніде копати.", "Торговец забрал карту обратно — здесь больше негде копать.", "El mercader recupera el mapa: aquí no queda dónde cavar.", "Der Händler nimmt die Karte zurück – hier gibt es nichts mehr zu graben.", "Le marchand reprend la carte : plus rien à creuser ici.", "Kupiec zabiera mapę z powrotem — tu nie ma już gdzie kopać.");
        Add7("HINT_MERCHANT", "A wandering merchant trades what you carry for boons that last the rest of this region — use your haul here instead of carrying it home.", "Мандрівний торговець міняє те, що ти несеш, на посилення до кінця регіону. Скористайся здобиччю тут, замість нести її додому.", "Странствующий торговец меняет то, что ты несёшь, на усиления до конца региона. Используй добычу здесь, вместо того чтобы нести её домой.", "Un mercader errante cambia lo que llevas por ventajas que duran toda la región: usa tu botín aquí en vez de llevarlo a casa.", "Ein fahrender Händler tauscht deine Vorräte gegen Vorteile für diese Region – nutze deine Beute hier, statt sie heimzutragen.", "Un marchand itinérant échange ce que tu portes contre des bonus pour toute la région : utilise ton butin ici plutôt que de le ramener.", "Wędrowny kupiec wymienia to, co niesiesz, na wzmocnienia do końca regionu — wykorzystaj łup tutaj, zamiast nieść go do domu.");
        Add7("WARE_HEAL", "Healing draught (full health)", "Цілюще зілля (повне здоров'я)", "Целебное зелье (полное здоровье)", "Poción curativa (salud completa)", "Heiltrank (volle Gesundheit)", "Potion de soin (santé pleine)", "Mikstura lecznicza (pełne zdrowie)");
        Add7("WARE_WHETSTONE", "Whetstone (+15% damage in this region)", "Точильний камінь (+15% шкоди в цьому регіоні)", "Точильный камень (+15% урона в этом регионе)", "Piedra de afilar (+15% de daño en esta región)", "Wetzstein (+15 % Schaden in dieser Region)", "Pierre à aiguiser (+15 % de dégâts dans cette région)", "Osełka (+15% obrażeń w tym regionie)");
        Add7("WARE_MAP", "Treasure map (a buried cache)", "Карта скарбів (закопана схованка)", "Карта сокровищ (закопанный тайник)", "Mapa del tesoro (un alijo enterrado)", "Schatzkarte (ein vergrabenes Versteck)", "Carte au trésor (une cache enterrée)", "Mapa skarbów (zakopana skrytka)");
        Add7("WARE_CHARM", "Gatherer's charm (wider pick-up range here)", "Амулет збирача (більший радіус підбору тут)", "Амулет собирателя (больший радиус подбора здесь)", "Amuleto del recolector (mayor radio de recogida aquí)", "Sammleramulett (größerer Aufsammelradius hier)", "Amulette du glaneur (rayon de ramassage accru ici)", "Amulet zbieracza (większy zasięg podnoszenia tutaj)");
        Add7("WARE_PADDING", "Quilted padding (-10% damage taken here)", "Стьобана підкладка (-10% отриманої шкоди тут)", "Стёганая подкладка (-10% получаемого урона здесь)", "Acolchado (-10% de daño recibido aquí)", "Gesteppte Polsterung (-10 % erlittener Schaden hier)", "Rembourrage matelassé (-10 % de dégâts subis ici)", "Pikowana podszewka (-10% otrzymywanych obrażeń tutaj)");
        Add7("WARE_EXCHANGE", "Swap wood for {0} diamonds (safe if you fall)", "Обміняти дерево на {0} діамантів (не згорять, якщо загинеш)", "Обменять дерево на {0} алмазов (не пропадут, если погибнешь)", "Cambiar madera por {0} diamantes (a salvo si caes)", "Holz gegen {0} Diamanten tauschen (sicher, falls du fällst)", "Échanger du bois contre {0} diamants (à l'abri si tu tombes)", "Wymień drewno na {0} diamentów (bezpieczne, jeśli zginiesz)");
        Add7("COST_WOOD", "{0} wood", "{0} дерева", "{0} дерева", "{0} de madera", "{0} Holz", "{0} bois", "{0} drewna");
        Add7("COST_STONE", "{0} stone", "{0} каменю", "{0} камня", "{0} de piedra", "{0} Stein", "{0} pierre", "{0} kamienia");
        Add7("COST_FOOD", "{0} food", "{0} їжі", "{0} еды", "{0} de comida", "{0} Nahrung", "{0} nourriture", "{0} jedzenia");
        Add7("COST_DIAMONDS", "{0} diamonds", "{0} діамантів", "{0} алмазов", "{0} diamantes", "{0} Diamanten", "{0} diamants", "{0} diamentów");
        Add7("PROMPT_SEARCH_CAMP", "[E] Search the belongings", "[E] Оглянути пожитки", "[E] Осмотреть пожитки", "[E] Registrar las pertenencias", "[E] Habseligkeiten durchsuchen", "[E] Fouiller les affaires", "[E] Przeszukaj rzeczy");
        Add7("CAMP_LEFTOVERS", "Among the scout's things: {0} diamonds", "Серед речей розвідника: {0} діамантів", "Среди вещей разведчика: {0} алмазов", "Entre las cosas del explorador: {0} diamantes", "Unter den Sachen des Spähers: {0} Diamanten", "Parmi les affaires de l'éclaireur : {0} diamants", "Wśród rzeczy zwiadowcy: {0} diamentów");
        Add7("MAP_FOUND_TITLE", "Torn map", "Рвана карта", "Рваная карта", "Mapa rasgado", "Zerrissene Karte", "Carte déchirée", "Podarta mapa");
        Add7("MAP_FOUND_SUB", "A cache is marked on it. Find the spot on your map.", "На ній позначено схованку. Шукай місце на мапі.", "На ней отмечен тайник. Ищи место на карте.", "Marca un alijo. Busca el lugar en tu mapa.", "Ein Versteck ist markiert. Suche die Stelle auf deiner Karte.", "Une cache y est marquée. Trouve l'endroit sur ta carte.", "Zaznaczono na niej skrytkę. Znajdź miejsce na mapie.");
        Add7("HINT_TREASURE", "A torn map marks a buried cache. Find the marked spot, then hold E to dig — a hit spoils the dig.", "Рвана карта вказує на закопану схованку. Знайди позначене місце й утримуй E, щоб копати — удар перериває копання.", "Рваная карта указывает на закопанный тайник. Найди отмеченное место и удерживай E, чтобы копать — удар прерывает раскопки.", "Un mapa rasgado marca un alijo enterrado. Encuentra el lugar y mantén E para cavar: un golpe interrumpe la excavación.", "Eine zerrissene Karte zeigt ein vergrabenes Versteck. Finde die Stelle und halte E zum Graben – ein Treffer unterbricht es.", "Une carte déchirée indique une cache enterrée. Trouve l'endroit et maintiens E pour creuser : un coup interrompt le creusage.", "Podarta mapa wskazuje zakopaną skrytkę. Znajdź miejsce i przytrzymaj E, by kopać — cios przerywa kopanie.");
        Add7("PROMPT_DIG", "Hold [E] to dig", "Утримуй [E], щоб копати", "Удерживай [E], чтобы копать", "Mantén [E] para cavar", "[E] halten zum Graben", "Maintiens [E] pour creuser", "Przytrzymaj [E], by kopać");
        Add7("DIGGING", "DIGGING", "КОПАЄМО", "КОПАЕМ", "CAVANDO", "GRABEN", "CREUSAGE", "KOPANIE");
        Add7("DIG_INTERRUPTED", "The dig is spoiled!", "Копання перервано!", "Раскопки прерваны!", "¡Excavación interrumpida!", "Graben unterbrochen!", "Creusage interrompu !", "Kopanie przerwane!");
        Add7("TREASURE_AMBUSH", "It was guarded!", "Схованку стерегли!", "Тайник охраняли!", "¡Estaba vigilado!", "Es wurde bewacht!", "C'était gardé !", "Była strzeżona!");
        Add7("TREASURE_TITLE", "Cache unearthed", "Схованку відкопано", "Тайник выкопан", "Alijo desenterrado", "Versteck ausgegraben", "Cache déterrée", "Skrytka odkopana");
        Add7("TREASURE_SUB", "Whoever buried it never came back for it.", "Хто її закопав, так і не повернувся.", "Тот, кто его закопал, так и не вернулся.", "Quien lo enterró nunca volvió a por él.", "Wer es vergraben hat, kam nie zurück.", "Celui qui l'a enterrée n'est jamais revenu.", "Ten, kto ją zakopał, nigdy po nią nie wrócił.");
        Add7("HUNT_TITLE", "NIGHT HUNT", "НІЧНЕ ПОЛЮВАННЯ", "НОЧНАЯ ОХОТА", "CACERÍA NOCTURNA", "NÄCHTLICHE JAGD", "CHASSE NOCTURNE", "NOCNE ŁOWY");
        Add7("HUNT_SUB", "A pack has picked up your trail", "Зграя взяла твій слід", "Стая взяла твой след", "Una jauría ha dado con tu rastro", "Ein Rudel hat deine Fährte aufgenommen", "Une meute a trouvé ta piste", "Wataha złapała twój trop");
        Add7("HUNT_LEADER", "Pack Leader", "Ватажок зграї", "Вожак стаи", "Líder de la jauría", "Rudelführer", "Chef de meute", "Przywódca watahy");
        Add7("HUNT_WON_TITLE", "The pack leader has fallen", "Ватажок зграї впав", "Вожак стаи пал", "El líder de la jauría ha caído", "Der Rudelführer ist gefallen", "Le chef de meute est tombé", "Przywódca watahy poległ");
        Add7("HUNT_WON_SUB", "Without him the pack scatters.", "Без нього зграя розбігається.", "Без него стая разбегается.", "Sin él, la jauría se dispersa.", "Ohne ihn zerstreut sich das Rudel.", "Sans lui, la meute se disperse.", "Bez niego wataha się rozprasza.");
        Add7("HUNT_DAWN", "Dawn breaks — the pack withdraws.", "Світає — зграя відступає.", "Светает — стая отступает.", "Amanece: la jauría se retira.", "Der Morgen graut – das Rudel zieht sich zurück.", "L'aube se lève : la meute se retire.", "Świta — wataha się wycofuje.");
        Add7("HINT_NIGHT_HUNT", "Some nights a pack hunts you. It follows your trail: kill the leader for a rich reward, or keep moving until dawn.", "Деякими ночами на тебе полює зграя. Вона йде твоїм слідом: убий ватажка заради щедрої нагороди або протримайся до світанку.", "Иногда ночью на тебя охотится стая. Она идёт по твоему следу: убей вожака ради щедрой награды или продержись до рассвета.", "Algunas noches una jauría te caza. Sigue tu rastro: mata al líder para una gran recompensa o aguanta hasta el amanecer.", "In manchen Nächten jagt dich ein Rudel. Es folgt deiner Fährte: Töte den Anführer für eine reiche Belohnung oder halte bis zum Morgengrauen durch.", "Certaines nuits, une meute te traque. Elle suit ta piste : tue le chef pour une belle récompense, ou tiens jusqu'à l'aube.", "Niektórych nocy poluje na ciebie wataha. Idzie twoim tropem: zabij przywódcę dla sowitej nagrody albo przetrwaj do świtu.");
        // Player replies in Elias's conversations (DialogueChoices) and his answers.
        Add7("Tell me more.", "Tell me more.", "Розкажи більше.", "Расскажи подробнее.", "Cuéntame más.", "Erzähl mir mehr.", "Dis-m'en plus.", "Opowiedz mi więcej.");
        Add7("Not now, Elias.", "Not now, Elias.", "Не зараз, Еліасе.", "Не сейчас, Элиас.", "Ahora no, Elias.", "Nicht jetzt, Elias.", "Pas maintenant, Elias.", "Nie teraz, Eliasie.");
        Add7("Elias: Another time, then.", "Elias: Another time, then.", "Еліас: Тоді іншим разом.", "Элиас: Тогда в другой раз.", "Elias: Otra vez será.", "Elias: Dann ein andermal.", "Elias : Une autre fois, alors.", "Elias: Zatem innym razem.");
        Add7("We'll take them back.", "We'll take them back.", "Ми їх повернемо.", "Мы их вернём.", "Las recuperaremos.", "Wir holen sie uns zurück.", "Nous les reprendrons.", "Odbijemy je.");
        Add7("Twenty-four? That's madness.", "Twenty-four? That's madness.", "Двадцять чотири? Це божевілля.", "Двадцать четыре? Это безумие.", "¿Veinticuatro? Es una locura.", "Vierundzwanzig? Das ist Wahnsinn.", "Vingt-quatre ? C'est de la folie.", "Dwadzieścia cztery? To szaleństwo.");
        Add7("Elias: One province at a time. And it starts with this camp.", "Elias: One province at a time. And it starts with this camp.", "Еліас: По одній провінції за раз. І почнемо з цього табору.", "Элиас: По одной провинции за раз. И начнём с этого лагеря.", "Elias: Una provincia cada vez. Y se empieza por este campamento.", "Elias: Eine Provinz nach der anderen. Und es beginnt mit diesem Lager.", "Elias : Une province à la fois. Et ça commence par ce camp.", "Elias: Jedna prowincja na raz. A zaczyna się od tego obozu.");
        Add7("Elias: Madness is sitting here and waiting for the Blight to reach us.", "Elias: Madness is sitting here and waiting for the Blight to reach us.", "Еліас: Божевілля — сидіти тут і чекати, поки Порча дійде до нас.", "Элиас: Безумие — сидеть здесь и ждать, пока Порча доберётся до нас.", "Elias: La locura es quedarse aquí sentado esperando a que la Plaga nos alcance.", "Elias: Wahnsinn ist, hier zu sitzen und zu warten, bis der Aschverfall uns erreicht.", "Elias : La folie, c'est de rester assis ici à attendre que le Fléau nous atteigne.", "Elias: Szaleństwem jest siedzieć tu i czekać, aż Skaza do nas dotrze.");
        Add7("I can handle myself.", "I can handle myself.", "Я сам впораюся.", "Я справлюсь сам.", "Sé cuidarme solo.", "Ich komme allein zurecht.", "Je sais me débrouiller.", "Poradzę sobie.");
        Add7("Thank you, Elias.", "Thank you, Elias.", "Дякую, Еліасе.", "Спасибо, Элиас.", "Gracias, Elias.", "Danke, Elias.", "Merci, Elias.", "Dziękuję, Eliasie.");
        Add7("Elias: I have buried people who could handle themselves. Humour an old man.", "Elias: I have buried people who could handle themselves. Humour an old man.", "Еліас: Я ховав тих, хто теж «сам впорався». Зроби старому приємність.", "Элиас: Я хоронил тех, кто тоже «справлялся сам». Уважь старика.", "Elias: He enterrado a gente que sabía cuidarse sola. Dale el gusto a un viejo.", "Elias: Ich habe Leute begraben, die allein zurechtkamen. Tu einem alten Mann den Gefallen.", "Elias : J'ai enterré des gens qui savaient se débrouiller. Fais plaisir à un vieil homme.", "Elias: Pochowałem ludzi, którzy sobie radzili. Zrób przyjemność staremu człowiekowi.");
        Add7("Elias: Thank me by coming back.", "Elias: Thank me by coming back.", "Еліас: Подякуєш, коли повернешся.", "Элиас: Поблагодаришь, когда вернёшься.", "Elias: Dame las gracias volviendo.", "Elias: Dank mir, indem du zurückkommst.", "Elias : Remercie-moi en revenant.", "Elias: Podziękujesz mi, wracając.");
        Add7("I'll raise a company.", "I'll raise a company.", "Я зберу загін.", "Я соберу отряд.", "Reuniré una compañía.", "Ich stelle eine Truppe auf.", "Je lèverai une compagnie.", "Zbiorę oddział.");
        Add7("I work better alone.", "I work better alone.", "Мені краще самому.", "Мне лучше одному.", "Trabajo mejor solo.", "Allein arbeite ich besser.", "Je travaille mieux seul.", "Lepiej działam sam.");
        Add7("Elias: Good. Coin is easier to replace than you are.", "Elias: Good. Coin is easier to replace than you are.", "Еліас: Добре. Монети замінити легше, ніж тебе.", "Элиас: Хорошо. Монеты заменить проще, чем тебя.", "Elias: Bien. Las monedas se reponen más fácil que tú.", "Elias: Gut. Münzen sind leichter zu ersetzen als du.", "Elias : Bien. Les pièces se remplacent plus facilement que toi.", "Elias: Dobrze. Monety łatwiej zastąpić niż ciebie.");
        Add7("Elias: Then at least let them walk in ahead of you.", "Elias: Then at least let them walk in ahead of you.", "Еліас: Тоді хоча б пусти їх уперед себе.", "Элиас: Тогда хотя бы пусти их впереди себя.", "Elias: Entonces al menos deja que entren delante de ti.", "Elias: Dann lass sie wenigstens vor dir hineingehen.", "Elias : Alors au moins, laisse-les passer devant toi.", "Elias: To przynajmniej pozwól im iść przed tobą.");
        // Letters, roadside finds, the wounded scout, the wrecked cart, and what Elias heard.
        Add7("PROMPT_READ_LETTER", "[E] Read the letter", "[E] Прочитати лист", "[E] Прочитать письмо", "[E] Leer la carta", "[E] Brief lesen", "[E] Lire la lettre", "[E] Przeczytaj list");
        Add7("LETTER_FOLD_HINT", "[E] Fold the letter", "[E] Згорнути лист", "[E] Свернуть письмо", "[E] Doblar la carta", "[E] Brief falten", "[E] Replier la lettre", "[E] Złóż list");
        Add7("LETTER_KICKER_ROAD", "Found on the road", "Знайдено на дорозі", "Найдено на дороге", "Hallada en el camino", "Am Weg gefunden", "Trouvée sur la route", "Znaleziony na drodze");
        Add7("LETTER_KICKER_TRAVELLER", "Left on a traveller's grave", "Залишено на могилі подорожнього", "Оставлено на могиле путника", "Dejada sobre la tumba de un viajero", "Auf dem Grab eines Reisenden zurückgelassen", "Laissée sur la tombe d'un voyageur", "Zostawiony na grobie wędrowca");
        Add7("LETTER_KICKER_SCOUT", "Given to you by a wounded scout", "Від пораненого розвідника", "От раненого разведчика", "Te lo dio un explorador herido", "Von einem verwundeten Späher", "Remise par un éclaireur blessé", "Od rannego zwiadowcy");
        Add7("LETTER_KICKER_SCOUT_CAMP", "Tucked into a dead scout's pack", "У наплічнику загиблого розвідника", "В заплечном мешке погибшего разведчика", "Guardada en la mochila de un explorador muerto", "Im Rucksack eines toten Spähers", "Glissée dans le sac d'un éclaireur mort", "W plecaku martwego zwiadowcy");
        Add7("PROMPT_SEARCH_REMAINS", "Hold [E] to search what he left", "Утримуй [E], щоб оглянути, що лишилося після нього", "Удерживай [E], чтобы осмотреть, что после него осталось", "Mantén [E] para registrar lo que dejó", "[E] halten, um zu durchsuchen, was er hinterließ", "Maintiens [E] pour fouiller ce qu'il a laissé", "Przytrzymaj [E], by przeszukać to, co po nim zostało");
        Add7("PROMPT_DIG_SPOIL", "Hold [E] to dig through the spoil", "Утримуй [E], щоб перекопати відвал", "Удерживай [E], чтобы перекопать отвал", "Mantén [E] para cavar en la escombrera", "[E] halten, um den Aushub zu durchgraben", "Maintiens [E] pour fouiller les déblais", "Przytrzymaj [E], by przekopać urobek");
        Add7("PROMPT_PRAY", "Hold [E] to pray at the stone", "Утримуй [E], щоб помолитися біля каменя", "Удерживай [E], чтобы помолиться у камня", "Mantén [E] para rezar ante la piedra", "[E] halten, um am Stein zu beten", "Maintiens [E] pour prier devant la pierre", "Przytrzymaj [E], by pomodlić się przy kamieniu");
        Add7("PROMPT_SEARCH_WAGON", "Hold [E] to search the wreck", "Утримуй [E], щоб обшукати уламки", "Удерживай [E], чтобы обыскать обломки", "Mantén [E] para registrar los restos", "[E] halten, um das Wrack zu durchsuchen", "Maintiens [E] pour fouiller l'épave", "Przytrzymaj [E], by przeszukać wrak");
        Add7("PROMPT_TALK", "[E] Talk", "[E] Говорити", "[E] Говорить", "[E] Hablar", "[E] Sprechen", "[E] Parler", "[E] Rozmawiaj");
        Add7("SEARCHING", "SEARCHING", "ОБШУКУЄМО", "ОБЫСКИВАЕМ", "REGISTRANDO", "DURCHSUCHEN", "FOUILLE", "PRZESZUKIWANIE");
        Add7("PRAYING", "PRAYING", "МОЛИТВА", "МОЛИТВА", "REZANDO", "GEBET", "PRIÈRE", "MODLITWA");
        Add7("FIND_TRAVELLER", "In his pack: {0} diamonds, {1} food", "У його наплічнику: {0} діамантів, {1} їжі", "В его заплечном мешке: {0} алмазов, {1} еды", "En su mochila: {0} diamantes, {1} de comida", "In seinem Rucksack: {0} Diamanten, {1} Nahrung", "Dans son sac : {0} diamants, {1} vivres", "W jego plecaku: {0} diamentów, {1} jedzenia");
        Add7("FIND_PROSPECTOR", "In the spoil: {0} diamonds, {1} stone", "У відвалі: {0} діамантів, {1} каменю", "В отвале: {0} алмазов, {1} камня", "En la escombrera: {0} diamantes, {1} de piedra", "Im Aushub: {0} Diamanten, {1} Stein", "Dans les déblais : {0} diamants, {1} pierre", "W urobku: {0} diamentów, {1} kamienia");
        Add7("FIND_HUNTER", "Left at the camp: {0} food, {1} wood", "Лишилося в таборі: {0} їжі, {1} дерева", "Осталось в лагере: {0} еды, {1} дерева", "Quedaba en el campamento: {0} de comida, {1} de madera", "Im Lager zurückgelassen: {0} Nahrung, {1} Holz", "Laissé au camp : {0} vivres, {1} bois", "Zostawione w obozie: {0} jedzenia, {1} drewna");
        Add7("FIND_SHRINE", "The road remembers you. Wounds close, and your blows land harder in this region (+5%).", "Дорога пам'ятає тебе. Рани затягуються, а удари в цьому регіоні сильніші (+5%).", "Дорога помнит тебя. Раны затягиваются, а удары в этом регионе сильнее (+5%).", "El camino te recuerda. Las heridas se cierran y tus golpes pegan más fuerte en esta región (+5%).", "Der Weg erinnert sich an dich. Wunden schließen sich, und deine Schläge treffen in dieser Region härter (+5 %).", "La route se souvient de toi. Les blessures se referment et tes coups frappent plus fort dans cette région (+5 %).", "Droga cię pamięta. Rany się zasklepiają, a twoje ciosy w tym regionie są mocniejsze (+5%).");
        Add7("WAGON_AMBUSH", "It was bait!", "Це була пастка!", "Это была приманка!", "¡Era un cebo!", "Es war ein Köder!", "C'était un appât !", "To była przynęta!");
        Add7("WAGON_TITLE", "The wreck's cargo", "Вантаж з уламків", "Груз с обломков", "La carga del carro", "Die Ladung des Wracks", "La cargaison de l'épave", "Ładunek z wraku");
        Add7("WAGON_SUB", "Whoever drove it won't be needing it.", "Тому, хто ним правив, воно вже не знадобиться.", "Тому, кто им правил, это уже не понадобится.", "Quien lo conducía ya no lo necesitará.", "Wer ihn gefahren hat, braucht es nicht mehr.", "Celui qui la conduisait n'en aura plus besoin.", "Temu, kto nim powoził, już się nie przyda.");
        Add7("WAGON_TRAP_TITLE", "The bait, taken", "Приманку забрано", "Приманка взята", "El cebo, tomado", "Der Köder ist genommen", "L'appât, emporté", "Przynęta zabrana");
        Add7("WAGON_TRAP_SUB", "They waited for the wrong traveller.", "Вони чекали не на того подорожнього.", "Они ждали не того путника.", "Esperaban al viajero equivocado.", "Sie haben auf den falschen Reisenden gewartet.", "Ils attendaient le mauvais voyageur.", "Czekali na niewłaściwego wędrowca.");
        Add7("SCOUT_CALL", "Scout: Hey... you. Over here. Please.", "Розвідник: Гей... ти. Сюди. Прошу.", "Разведчик: Эй... ты. Сюда. Прошу.", "Explorador: Eh... tú. Aquí. Por favor.", "Späher: He... du. Hierher. Bitte.", "Éclaireur : Hé... toi. Par ici. S'il te plaît.", "Zwiadowca: Hej... ty. Tutaj. Proszę.");
        Add7("SCOUT_PLEA", "Scout: The dead took our wagon at dawn. I haven't eaten in two days, and this leg won't carry me. Could you spare some food?", "Розвідник: На світанку мертві розбили наш віз. Я два дні нічого не їв, а нога мене не тримає. Поділишся їжею?", "Разведчик: На рассвете мёртвые разбили наш обоз. Я два дня ничего не ел, а нога меня не держит. Поделишься едой?", "Explorador: Los muertos asaltaron nuestro carro al alba. Llevo dos días sin comer y esta pierna no me sostiene. ¿Puedes darme algo de comida?", "Späher: Die Toten haben im Morgengrauen unseren Wagen geholt. Ich habe seit zwei Tagen nichts gegessen, und das Bein trägt mich nicht. Hast du etwas zu essen übrig?", "Éclaireur : Les morts ont pris notre chariot à l'aube. Je n'ai rien mangé depuis deux jours et cette jambe ne me porte plus. Tu pourrais me donner un peu à manger ?", "Zwiadowca: O świcie umarli rozbili nasz wóz. Od dwóch dni nic nie jadłem, a noga mnie nie niesie. Podzielisz się jedzeniem?");
        Add7("SCOUT_PLEA_AGAIN", "Scout: You came back. ...I won't beg twice. Unless you've changed your mind.", "Розвідник: Ти повернувся. ...Двічі благати не буду. Хіба що ти передумав.", "Разведчик: Ты вернулся. ...Дважды умолять не стану. Разве что ты передумал.", "Explorador: Has vuelto. ...No suplicaré dos veces. A menos que hayas cambiado de idea.", "Späher: Du bist zurück. ...Zweimal bettle ich nicht. Es sei denn, du hast es dir anders überlegt.", "Éclaireur : Tu es revenu. ...Je ne supplierai pas deux fois. Sauf si tu as changé d'avis.", "Zwiadowca: Wróciłeś. ...Dwa razy błagać nie będę. Chyba że zmieniłeś zdanie.");
        Add7("SCOUT_GIVE", "Here. Eat. ({0} food)", "Ось. Їж. ({0} їжі)", "Вот. Ешь. ({0} еды)", "Toma. Come. ({0} de comida)", "Hier. Iss. ({0} Nahrung)", "Tiens. Mange. ({0} vivres)", "Masz. Jedz. ({0} jedzenia)");
        Add7("SCOUT_WHO", "Who are you?", "Хто ти?", "Кто ты?", "¿Quién eres?", "Wer bist du?", "Qui es-tu ?", "Kim jesteś?");
        Add7("SCOUT_WHO_ANSWER", "Scout: A scout of the northern watch. What's left of it. We were charting this road for the camp.", "Розвідник: Розвідник північної варти. Того, що від неї лишилося. Ми прокладали цю дорогу для табору.", "Разведчик: Разведчик северного дозора. Того, что от него осталось. Мы прокладывали эту дорогу для лагеря.", "Explorador: Un explorador de la guardia del norte. Lo que queda de ella. Cartografiábamos este camino para el campamento.", "Späher: Ein Späher der Nordwacht. Was von ihr übrig ist. Wir haben diesen Weg für das Lager kartiert.", "Éclaireur : Un éclaireur de la garde du nord. Ce qu'il en reste. Nous cartographiions cette route pour le camp.", "Zwiadowca: Zwiadowca północnej straży. Tego, co z niej zostało. Wytyczaliśmy tę drogę dla obozu.");
        Add7("SCOUT_CONTINUE", "Go on.", "Продовжуй.", "Продолжай.", "Sigue.", "Weiter.", "Continue.", "Mów dalej.");
        Add7("SCOUT_REFUSE", "I can't spare any.", "Не можу нічим поділитися.", "Не могу ничем поделиться.", "No puedo darte nada.", "Ich kann nichts entbehren.", "Je ne peux rien te donner.", "Nie mogę się niczym podzielić.");
        Add7("SCOUT_NOTHING", "I have nothing to give you.", "Мені нічого тобі дати.", "Мне нечего тебе дать.", "No tengo nada que darte.", "Ich habe nichts, was ich dir geben könnte.", "Je n'ai rien à te donner.", "Nie mam ci czego dać.");
        Add7("SCOUT_REFUSED", "Scout: ...Then go. The road isn't kind to anyone.", "Розвідник: ...Тоді йди. Дорога ні до кого не добра.", "Разведчик: ...Тогда иди. Дорога ни к кому не добра.", "Explorador: ...Entonces vete. El camino no es amable con nadie.", "Späher: ...Dann geh. Der Weg ist zu niemandem gütig.", "Éclaireur : ...Alors va. La route n'est tendre avec personne.", "Zwiadowca: ...To idź. Droga dla nikogo nie jest łaskawa.");
        Add7("SCOUT_UNDERSTOOD", "Scout: Then may the road be kinder to you than it was to me.", "Розвідник: Тоді хай дорога буде до тебе добріша, ніж до мене.", "Разведчик: Тогда пусть дорога будет к тебе добрее, чем ко мне.", "Explorador: Entonces que el camino sea más amable contigo que conmigo.", "Späher: Dann möge der Weg gütiger zu dir sein als zu mir.", "Éclaireur : Alors que la route te soit plus douce qu'à moi.", "Zwiadowca: To niech droga będzie dla ciebie łaskawsza niż dla mnie.");
        Add7("SCOUT_LEAVE", "Leave.", "Піти.", "Уйти.", "Marcharse.", "Gehen.", "Partir.", "Odejdź.");
        Add7("SCOUT_THANKS_LETTER", "Scout: Gods... thank you. Here, I was carrying this for the captain. He won't be needing it now. Someone should read it.", "Розвідник: Боги... дякую. Ось, я ніс це для капітана. Йому воно вже не знадобиться. Хтось має це прочитати.", "Разведчик: Боги... спасибо. Вот, я нёс это для капитана. Ему это уже не понадобится. Кто-то должен это прочитать.", "Explorador: Dioses... gracias. Toma, llevaba esto para el capitán. Ya no lo necesitará. Alguien debería leerlo.", "Späher: Götter... danke. Hier, das habe ich für den Hauptmann getragen. Er braucht es nicht mehr. Jemand sollte es lesen.", "Éclaireur : Dieux... merci. Tiens, je portais ceci pour le capitaine. Il n'en aura plus besoin. Quelqu'un devrait le lire.", "Zwiadowca: Bogowie... dziękuję. Masz, niosłem to dla kapitana. Już mu się nie przyda. Ktoś powinien to przeczytać.");
        Add7("SCOUT_TAKE_LETTER", "Take the letter.", "Взяти лист.", "Взять письмо.", "Tomar la carta.", "Den Brief nehmen.", "Prendre la lettre.", "Weź list.");
        Add7("SCOUT_THANKS_CACHE", "Scout: Thank you. Listen, we buried our stores before the attack, not far from here. I'll mark it for you. Take it before the dead do.", "Розвідник: Дякую. Слухай, ми закопали свої запаси перед нападом, недалеко звідси. Я позначу тобі місце. Забери, поки мертві не дісталися.", "Разведчик: Спасибо. Слушай, мы закопали свои запасы перед нападением, недалеко отсюда. Я отмечу тебе место. Забери, пока мёртвые не добрались.", "Explorador: Gracias. Escucha, enterramos nuestras provisiones antes del ataque, no lejos de aquí. Te lo marcaré. Llévatelas antes que los muertos.", "Späher: Danke. Hör zu, wir haben unsere Vorräte vor dem Angriff vergraben, nicht weit von hier. Ich markiere es dir. Hol sie, bevor die Toten es tun.", "Éclaireur : Merci. Écoute, nous avons enterré nos provisions avant l'attaque, pas loin d'ici. Je te marque l'endroit. Prends-les avant les morts.", "Zwiadowca: Dziękuję. Słuchaj, przed atakiem zakopaliśmy zapasy, niedaleko stąd. Zaznaczę ci miejsce. Zabierz je, zanim zrobią to umarli.");
        Add7("SCOUT_THANKS_COINS", "Scout: Thank you. It's not much, but take this. Coin is no use to a man who starves.", "Розвідник: Дякую. Це небагато, але візьми. Голодному монети ні до чого.", "Разведчик: Спасибо. Это немного, но возьми. Голодному монеты ни к чему.", "Explorador: Gracias. No es mucho, pero tómalo. Las monedas no le sirven a un hombre hambriento.", "Späher: Danke. Es ist nicht viel, aber nimm es. Münzen nützen einem Verhungernden nichts.", "Éclaireur : Merci. Ce n'est pas grand-chose, mais prends ça. Les pièces ne servent à rien à un homme qui meurt de faim.", "Zwiadowca: Dziękuję. To niewiele, ale weź. Głodnemu monety na nic.");
        Add7("SCOUT_THANKS_OK", "Thank you.", "Дякую.", "Спасибо.", "Gracias.", "Danke.", "Merci.", "Dziękuję.");
        Add7("SCOUT_COINS_POPUP", "The scout's purse: {0} diamonds", "Гаманець розвідника: {0} діамантів", "Кошель разведчика: {0} алмазов", "La bolsa del explorador: {0} diamantes", "Der Beutel des Spähers: {0} Diamanten", "La bourse de l'éclaireur : {0} diamants", "Sakiewka zwiadowcy: {0} diamentów");
        Add7("Elias: A scout limped in at dawn, swearing a stranger shared food with him on the road. I think I know which stranger.", "Elias: A scout limped in at dawn, swearing a stranger shared food with him on the road. I think I know which stranger.", "Еліас: На світанку до нас пришкандибав розвідник і клявся, що на дорозі якийсь незнайомець поділився з ним їжею. Здається, я знаю, який саме.", "Элиас: На рассвете к нам приковылял разведчик и клялся, что на дороге какой-то незнакомец поделился с ним едой. Кажется, я знаю, какой именно.", "Elias: Un explorador llegó cojeando al alba, jurando que un desconocido compartió su comida con él en el camino. Creo saber qué desconocido.", "Elias: Ein Späher humpelte im Morgengrauen herein und schwor, ein Fremder habe auf dem Weg sein Essen mit ihm geteilt. Ich glaube, ich weiß, welcher Fremde.", "Elias : Un éclaireur est arrivé en boitant à l'aube, jurant qu'un inconnu avait partagé son repas avec lui sur la route. Je crois savoir quel inconnu.", "Elias: O świcie przykuśtykał zwiadowca i przysięgał, że na drodze jakiś nieznajomy podzielił się z nim jedzeniem. Chyba wiem, który.");
        Add7("Elias: Word travels faster than the dead. They say you fed a wounded man on the road. Good. We are not the Blight.", "Elias: Word travels faster than the dead. They say you fed a wounded man on the road. Good. We are not the Blight.", "Еліас: Чутки біжать швидше за мерців. Кажуть, ти нагодував пораненого на дорозі. Добре. Ми не Порча.", "Элиас: Слухи бегут быстрее мертвецов. Говорят, ты накормил раненого на дороге. Хорошо. Мы не Порча.", "Elias: Las noticias corren más que los muertos. Dicen que alimentaste a un herido en el camino. Bien. No somos la Plaga.", "Elias: Neuigkeiten sind schneller als die Toten. Man sagt, du hast einen Verwundeten am Weg gespeist. Gut. Wir sind nicht der Verfall.", "Elias : Les nouvelles vont plus vite que les morts. On dit que tu as nourri un blessé sur la route. Bien. Nous ne sommes pas le Fléau.", "Elias: Wieści biegną szybciej niż umarli. Mówią, że nakarmiłeś rannego na drodze. Dobrze. Nie jesteśmy Skazą.");
        Add7("Elias: A patrol passed a wounded man on your road. Too late to help him, they said. Hard times make hard choices. I only hope we never get used to them.", "Elias: A patrol passed a wounded man on your road. Too late to help him, they said. Hard times make hard choices. I only hope we never get used to them.", "Еліас: Патруль проходив повз пораненого на твоїй дорозі. Казали, допомагати вже було пізно. Тяжкі часи — тяжкі рішення. Сподіваюся лише, що ми до них не звикнемо.", "Элиас: Патруль прошёл мимо раненого на твоей дороге. Говорят, помогать было уже поздно. Тяжёлые времена — тяжёлые решения. Надеюсь только, что мы к ним не привыкнем.", "Elias: Una patrulla pasó junto a un herido en tu camino. Demasiado tarde para ayudarle, dijeron. Tiempos duros, decisiones duras. Solo espero que nunca nos acostumbremos.", "Elias: Eine Patrouille kam auf deinem Weg an einem Verwundeten vorbei. Zu spät, um ihm zu helfen, sagten sie. Harte Zeiten, harte Entscheidungen. Ich hoffe nur, wir gewöhnen uns nie daran.", "Elias : Une patrouille a croisé un blessé sur ta route. Trop tard pour l'aider, disent-ils. Les temps durs imposent des choix durs. J'espère seulement qu'on ne s'y habituera jamais.", "Elias: Patrol minął rannego na twojej drodze. Mówią, że było już za późno, by mu pomóc. Ciężkie czasy, ciężkie wybory. Mam tylko nadzieję, że nigdy do nich nie przywykniemy.");
        Add7("Elias: You came back with full sacks. Some on that road came back with nothing at all.", "Elias: You came back with full sacks. Some on that road came back with nothing at all.", "Еліас: Ти повернувся з повними мішками. Дехто з тієї дороги не повернувся взагалі ні з чим.", "Элиас: Ты вернулся с полными мешками. Кое-кто с той дороги не вернулся вообще ни с чем.", "Elias: Volviste con los sacos llenos. Algunos en ese camino no volvieron con nada.", "Elias: Du kamst mit vollen Säcken zurück. Manche auf diesem Weg kamen mit gar nichts zurück.", "Elias : Tu es revenu les sacs pleins. Certains, sur cette route, ne sont revenus avec rien du tout.", "Elias: Wróciłeś z pełnymi workami. Niektórzy z tej drogi nie wrócili z niczym.");
        Add7("Elias: The standing stones by the old road. That fire was yours? I saw the sky go clean over there.", "Elias: The standing stones by the old road. That fire was yours? I saw the sky go clean over there.", "Еліас: Стоячі камені біля старої дороги. Той вогонь — твоя робота? Я бачив, як небо там очистилося.", "Элиас: Стоячие камни у старой дороги. Тот огонь — твоя работа? Я видел, как небо там очистилось.", "Elias: Las piedras erguidas junto al viejo camino. ¿Ese fuego fue cosa tuya? Vi cómo el cielo se limpiaba allí.", "Elias: Die Steinkreise am alten Weg. Das Feuer war deins? Ich sah, wie der Himmel dort klar wurde.", "Elias : Les pierres levées près de la vieille route. Ce feu, c'était toi ? J'ai vu le ciel s'éclaircir là-bas.", "Elias: Stojące kamienie przy starej drodze. Ten ogień to twoja sprawka? Widziałem, jak niebo tam się oczyściło.");
        Add7("Elias: You broke a curse out there. I can smell the ash of it on you. Sit by the fire tonight; it will pass.", "Elias: You broke a curse out there. I can smell the ash of it on you. Sit by the fire tonight; it will pass.", "Еліас: Ти зламав там прокляття. Я чую на тобі його попіл. Посидь сьогодні біля вогню — минеться.", "Элиас: Ты сломал там проклятие. Я чую на тебе его пепел. Посиди сегодня у огня — пройдёт.", "Elias: Rompiste una maldición allí fuera. Huelo su ceniza en ti. Siéntate junto al fuego esta noche; se pasará.", "Elias: Du hast da draußen einen Fluch gebrochen. Ich rieche seine Asche an dir. Setz dich heute Nacht ans Feuer; es vergeht.", "Elias : Tu as brisé une malédiction là-bas. Je sens sa cendre sur toi. Assieds-toi près du feu ce soir ; ça passera.", "Elias: Złamałeś tam klątwę. Czuję na tobie jej popiół. Posiedź dziś przy ogniu; minie.");
        Add7("Elias: You killed the thing that hunted you in the dark. I heard the howling stop. So did the whole camp.", "Elias: You killed the thing that hunted you in the dark. I heard the howling stop. So did the whole camp.", "Еліас: Ти вбив те, що полювало на тебе в темряві. Я чув, як стихло виття. Весь табір чув.", "Элиас: Ты убил то, что охотилось на тебя в темноте. Я слышал, как стих вой. Весь лагерь слышал.", "Elias: Mataste a lo que te cazaba en la oscuridad. Oí cesar los aullidos. Todo el campamento los oyó.", "Elias: Du hast getötet, was dich im Dunkeln gejagt hat. Ich hörte das Heulen verstummen. Das ganze Lager hörte es.", "Elias : Tu as tué ce qui te chassait dans le noir. J'ai entendu les hurlements cesser. Tout le camp les a entendus.", "Elias: Zabiłeś to, co polowało na ciebie w ciemności. Słyszałem, jak ucichło wycie. Cały obóz słyszał.");
        Add7("Elias: A pack led by one of the old guard, and you put him down. Aethelgard used to sing songs about less.", "Elias: A pack led by one of the old guard, and you put him down. Aethelgard used to sing songs about less.", "Еліас: Зграю вів хтось зі старої гвардії, і ти його поклав. Етельгард складав пісні й про менше.", "Элиас: Стаю вёл кто-то из старой гвардии, и ты его уложил. Этельгард слагал песни и о меньшем.", "Elias: Una jauría guiada por uno de la vieja guardia, y lo abatiste. Aethelgard cantaba canciones por menos.", "Elias: Ein Rudel, angeführt von einem der alten Garde, und du hast ihn niedergestreckt. Aethelgard sang Lieder über weniger.", "Elias : Une meute menée par un de la vieille garde, et tu l'as abattu. Aethelgard chantait des chansons pour moins que ça.", "Elias: Watahę prowadził ktoś ze starej gwardii, a ty go powaliłeś. Aethelgard układał pieśni o mniejszych czynach.");
        Add7("Elias: Something hunted you all night and you are still standing. Sometimes outlasting it is the whole of the victory.", "Elias: Something hunted you all night and you are still standing. Sometimes outlasting it is the whole of the victory.", "Еліас: Щось полювало на тебе всю ніч, а ти досі на ногах. Іноді вистояти — це і є вся перемога.", "Элиас: Что-то охотилось на тебя всю ночь, а ты всё ещё на ногах. Иногда выстоять — это и есть вся победа.", "Elias: Algo te cazó toda la noche y sigues en pie. A veces aguantar es toda la victoria.", "Elias: Etwas hat dich die ganze Nacht gejagt, und du stehst noch. Manchmal ist Durchhalten der ganze Sieg.", "Elias : Quelque chose t'a traqué toute la nuit et tu tiens encore debout. Parfois, tenir, c'est toute la victoire.", "Elias: Coś polowało na ciebie całą noc, a ty wciąż stoisz. Czasem przetrwać to całe zwycięstwo.");
        Add7("Elias: You have the look of someone who did not sleep. The dead walked your trail, didn't they? Eat. Then rest.", "Elias: You have the look of someone who did not sleep. The dead walked your trail, didn't they? Eat. Then rest.", "Еліас: У тебе вигляд людини, яка не спала. Мертві йшли твоїм слідом, так? Поїж. А тоді відпочинь.", "Элиас: У тебя вид человека, который не спал. Мёртвые шли по твоему следу, так? Поешь. А потом отдохни.", "Elias: Tienes cara de no haber dormido. Los muertos siguieron tu rastro, ¿verdad? Come. Luego descansa.", "Elias: Du siehst aus, als hättest du nicht geschlafen. Die Toten sind deiner Spur gefolgt, nicht wahr? Iss. Dann ruh dich aus.", "Elias : Tu as la tête de quelqu'un qui n'a pas dormi. Les morts ont suivi ta trace, pas vrai ? Mange. Puis repose-toi.", "Elias: Wyglądasz, jakbyś nie spał. Umarli szli twoim tropem, prawda? Zjedz. Potem odpocznij.");
        Add7("Elias: A cart on its side and nobody about. Old bait, that. The dead learned it from the bandits. Glad you were quicker.", "Elias: A cart on its side and nobody about. Old bait, that. The dead learned it from the bandits. Glad you were quicker.", "Еліас: Перекинутий віз і нікого довкола. Стара приманка. Мерці навчилися її в розбійників. Добре, що ти був швидшим.", "Элиас: Перевёрнутая телега и никого вокруг. Старая приманка. Мертвецы научились ей у разбойников. Хорошо, что ты был быстрее.", "Elias: Un carro volcado y nadie alrededor. Un cebo viejo. Los muertos lo aprendieron de los bandidos. Me alegra que fueras más rápido.", "Elias: Ein umgestürzter Karren und niemand in der Nähe. Ein alter Köder. Die Toten haben ihn von den Banditen gelernt. Gut, dass du schneller warst.", "Elias : Une charrette renversée et personne autour. Vieil appât, ça. Les morts l'ont appris des bandits. Content que tu aies été plus rapide.", "Elias: Przewrócony wóz i nikogo wokół. Stara przynęta. Umarli nauczyli się jej od bandytów. Dobrze, że byłeś szybszy.");
        Add7("Elias: Those goods came out of an ambush, not a market. Next time, look at the ground around a wreck before you touch it.", "Elias: Those goods came out of an ambush, not a market. Next time, look at the ground around a wreck before you touch it.", "Еліас: Ці речі з засідки, а не з ринку. Наступного разу спершу подивись на землю довкола уламків, а тоді вже торкайся.", "Элиас: Эти вещи из засады, а не с рынка. В следующий раз сначала посмотри на землю вокруг обломков, а потом уже трогай.", "Elias: Esas mercancías salieron de una emboscada, no de un mercado. La próxima vez, mira el suelo alrededor de los restos antes de tocarlos.", "Elias: Diese Waren stammen aus einem Hinterhalt, nicht vom Markt. Sieh dir nächstes Mal den Boden um ein Wrack an, bevor du es anfasst.", "Elias : Ces marchandises sortent d'une embuscade, pas d'un marché. La prochaine fois, regarde le sol autour d'une épave avant d'y toucher.", "Elias: Te towary pochodzą z zasadzki, nie z targu. Następnym razem najpierw obejrzyj ziemię wokół wraku, a dopiero potem go dotykaj.");
        Add7("Elias: You dug up a cache from a dead man's map. Every scout buries something and hopes no one else reads his maps. You did him a kindness.", "Elias: You dug up a cache from a dead man's map. Every scout buries something and hopes no one else reads his maps. You did him a kindness.", "Еліас: Ти викопав схованку за картою мертвого. Кожен розвідник щось закопує й сподівається, що його карти ніхто не прочитає. Ти зробив йому послугу.", "Элиас: Ты выкопал тайник по карте мертвеца. Каждый разведчик что-то закапывает и надеется, что его карты никто не прочтёт. Ты оказал ему услугу.", "Elias: Desenterraste un alijo del mapa de un muerto. Todo explorador entierra algo y espera que nadie lea sus mapas. Le hiciste un favor.", "Elias: Du hast ein Versteck nach der Karte eines Toten ausgegraben. Jeder Späher vergräbt etwas und hofft, dass niemand seine Karten liest. Du hast ihm einen Gefallen getan.", "Elias : Tu as déterré une cache grâce à la carte d'un mort. Chaque éclaireur enterre quelque chose en espérant que personne ne lise ses cartes. Tu lui as rendu service.", "Elias: Wykopałeś skrytkę z mapy umarłego. Każdy zwiadowca coś zakopuje i ma nadzieję, że nikt nie przeczyta jego map. Wyświadczyłeś mu przysługę.");
        Add7("Elias: Mud to the elbows. You found what the map promised, then? Maps rarely keep their promises.", "Elias: Mud to the elbows. You found what the map promised, then? Maps rarely keep their promises.", "Еліас: У багнюці по лікті. Знайшов, що обіцяла карта? Карти рідко дотримують обіцянок.", "Элиас: В грязи по локти. Нашёл, что обещала карта? Карты редко держат обещания.", "Elias: Barro hasta los codos. ¿Encontraste lo que prometía el mapa? Los mapas rara vez cumplen sus promesas.", "Elias: Bis zu den Ellbogen im Dreck. Hast du gefunden, was die Karte versprach? Karten halten selten ihre Versprechen.", "Elias : De la boue jusqu'aux coudes. Tu as trouvé ce que la carte promettait ? Les cartes tiennent rarement leurs promesses.", "Elias: W błocie po łokcie. Znalazłeś to, co obiecywała mapa? Mapy rzadko dotrzymują obietnic.");
        Add7("Elias: A fate-stone took your diamonds and laughed at you? It laughed at kings too. Do not take it personally.", "Elias: A fate-stone took your diamonds and laughed at you? It laughed at kings too. Do not take it personally.", "Еліас: Камінь долі забрав твої діаманти й посміявся з тебе? Він сміявся й з королів. Не бери до серця.", "Элиас: Камень судьбы забрал твои алмазы и посмеялся над тобой? Он смеялся и над королями. Не принимай близко к сердцу.", "Elias: ¿Una piedra del destino se llevó tus diamantes y se rio de ti? También se rio de reyes. No te lo tomes como algo personal.", "Elias: Ein Schicksalsstein hat deine Diamanten genommen und dich ausgelacht? Er hat auch über Könige gelacht. Nimm es nicht persönlich.", "Elias : Une pierre du destin a pris tes diamants et s'est moquée de toi ? Elle s'est moquée des rois aussi. Ne le prends pas personnellement.", "Elias: Kamień losu zabrał twoje diamenty i cię wyśmiał? Śmiał się też z królów. Nie bierz tego do siebie.");
        Add7("Elias: You gambled at a fate-stone. I know that look. Everyone wears it after.", "Elias: You gambled at a fate-stone. I know that look. Everyone wears it after.", "Еліас: Ти грав з каменем долі. Знаю цей погляд. Він у всіх такий після.", "Элиас: Ты играл с камнем судьбы. Знаю этот взгляд. Он у всех такой после.", "Elias: Apostaste en una piedra del destino. Conozco esa mirada. Todos la tienen después.", "Elias: Du hast an einem Schicksalsstein gespielt. Ich kenne diesen Blick. Jeder hat ihn danach.", "Elias : Tu as joué à une pierre du destin. Je connais ce regard. Tout le monde l'a, après.", "Elias: Grałeś z kamieniem losu. Znam to spojrzenie. Każdy tak wygląda potem.");
        Add7("Elias: You came back from a fate-stone smiling. That happens less often than the stories say. Don't tell the others.", "Elias: You came back from a fate-stone smiling. That happens less often than the stories say. Don't tell the others.", "Еліас: Ти повернувся від каменя долі з усмішкою. Таке трапляється рідше, ніж кажуть у байках. Іншим не розповідай.", "Элиас: Ты вернулся от камня судьбы с улыбкой. Такое случается реже, чем говорят в байках. Остальным не рассказывай.", "Elias: Volviste sonriendo de una piedra del destino. Eso pasa menos de lo que cuentan las historias. No se lo digas a los demás.", "Elias: Du kamst lächelnd von einem Schicksalsstein zurück. Das passiert seltener, als die Geschichten sagen. Erzähl es den anderen nicht.", "Elias : Tu es revenu d'une pierre du destin avec le sourire. Ça arrive moins souvent que dans les histoires. Ne le dis pas aux autres.", "Elias: Wróciłeś od kamienia losu z uśmiechem. To zdarza się rzadziej, niż mówią opowieści. Nie mów innym.");
        Add7("Elias: The fate-stone was kind to you. Be careful. It remembers its debts.", "Elias: The fate-stone was kind to you. Be careful. It remembers its debts.", "Еліас: Камінь долі був до тебе прихильний. Обережно. Він пам'ятає свої борги.", "Элиас: Камень судьбы был к тебе благосклонен. Осторожнее. Он помнит свои долги.", "Elias: La piedra del destino fue amable contigo. Ten cuidado. Recuerda sus deudas.", "Elias: Der Schicksalsstein war dir gnädig. Sei vorsichtig. Er vergisst seine Schulden nicht.", "Elias : La pierre du destin a été clémente avec toi. Prudence. Elle se souvient de ses dettes.", "Elias: Kamień losu był dla ciebie łaskawy. Uważaj. On pamięta swoje długi.");
        Add7("Elias: You found one of the old letters out there. Bring it to my table some evening. I'd like to read it by candlelight.", "Elias: You found one of the old letters out there. Bring it to my table some evening. I'd like to read it by candlelight.", "Еліас: Ти знайшов там один зі старих листів. Принеси його якось увечері до мого столу. Хочу прочитати при свічці.", "Элиас: Ты нашёл там одно из старых писем. Принеси его как-нибудь вечером к моему столу. Хочу прочесть при свече.", "Elias: Encontraste una de las viejas cartas. Tráela a mi mesa alguna noche. Me gustaría leerla a la luz de una vela.", "Elias: Du hast einen der alten Briefe gefunden. Bring ihn eines Abends an meinen Tisch. Ich würde ihn gern bei Kerzenlicht lesen.", "Elias : Tu as trouvé une des vieilles lettres. Apporte-la à ma table un soir. J'aimerais la lire à la bougie.", "Elias: Znalazłeś jeden ze starych listów. Przynieś go któregoś wieczoru do mojego stołu. Chciałbym przeczytać go przy świecy.");
        Add7("Elias: Another page of Aethelgard, carried home. You are rebuilding more than walls, you know.", "Elias: Another page of Aethelgard, carried home. You are rebuilding more than walls, you know.", "Еліас: Ще одна сторінка Етельгарду повернулася додому. Знаєш, ти відбудовуєш не лише стіни.", "Элиас: Ещё одна страница Этельгарда вернулась домой. Знаешь, ты восстанавливаешь не только стены.", "Elias: Otra página de Aethelgard, de vuelta a casa. ¿Sabes? Estás reconstruyendo algo más que muros.", "Elias: Wieder eine Seite Aethelgards, heimgebracht. Weißt du, du baust mehr wieder auf als nur Mauern.", "Elias : Encore une page d'Aethelgard rapportée à la maison. Tu reconstruis plus que des murs, tu sais.", "Elias: Kolejna strona Aethelgardu wróciła do domu. Wiesz, odbudowujesz coś więcej niż mury.");
        Add7("Elias: You followed a road to where it ends. Most turn back. That is where the forgotten things are.", "Elias: You followed a road to where it ends. Most turn back. That is where the forgotten things are.", "Еліас: Ти пройшов дорогою туди, де вона закінчується. Більшість повертає назад. А саме там лежить забуте.", "Элиас: Ты прошёл дорогой туда, где она кончается. Большинство поворачивает назад. А именно там лежит забытое.", "Elias: Seguiste un camino hasta donde termina. La mayoría se da la vuelta. Ahí es donde están las cosas olvidadas.", "Elias: Du bist einem Weg bis zu seinem Ende gefolgt. Die meisten kehren um. Genau dort liegt das Vergessene.", "Elias : Tu as suivi une route jusqu'à son bout. La plupart font demi-tour. C'est là que sont les choses oubliées.", "Elias: Poszedłeś drogą aż do jej końca. Większość zawraca. A właśnie tam leży to, co zapomniane.");
        Add7("Elias: Roads that go nowhere were made to go somewhere, once. I'm glad someone still walks them.", "Elias: Roads that go nowhere were made to go somewhere, once. I'm glad someone still walks them.", "Еліас: Дороги в нікуди колись вели кудись. Радий, що хтось досі ними ходить.", "Элиас: Дороги в никуда когда-то вели куда-то. Рад, что кто-то ещё по ним ходит.", "Elias: Los caminos que no llevan a ninguna parte llevaban a algún sitio, antes. Me alegra que alguien aún los recorra.", "Elias: Wege ins Nirgendwo führten einst irgendwohin. Gut, dass sie noch jemand geht.", "Elias : Les routes qui ne mènent nulle part menaient quelque part, autrefois. Content que quelqu'un les parcoure encore.", "Elias: Drogi donikąd kiedyś dokądś prowadziły. Cieszę się, że ktoś jeszcze nimi chodzi.");
        Add7("Elias: A wrecked cart and nobody waiting by it? You were lucky. Don't count on that twice.", "Elias: A wrecked cart and nobody waiting by it? You were lucky. Don't count on that twice.", "Еліас: Розбитий віз, і ніхто біля нього не чатував? Тобі пощастило. Двічі на таке не розраховуй.", "Элиас: Разбитая телега, и никто возле неё не поджидал? Тебе повезло. Дважды на такое не рассчитывай.", "Elias: ¿Un carro destrozado y nadie esperando junto a él? Tuviste suerte. No cuentes con ello dos veces.", "Elias: Ein zerstörter Karren und niemand, der dabei lauert? Du hattest Glück. Verlass dich nicht zweimal darauf.", "Elias : Une charrette en miettes et personne pour la guetter ? Tu as eu de la chance. N'y compte pas deux fois.", "Elias: Rozbity wóz i nikt przy nim nie czekał? Miałeś szczęście. Nie licz na to drugi raz.");
        Add7("Elias: You traded with a merchant out there? Mad, to sell where the dead walk. Or braver than all of us.", "Elias: You traded with a merchant out there? Mad, to sell where the dead walk. Or braver than all of us.", "Еліас: Ти торгував там із купцем? Божевільний — торгувати там, де ходять мертві. Або сміливіший за всіх нас.", "Элиас: Ты торговал там с купцом? Безумец — торговать там, где ходят мёртвые. Или смелее всех нас.", "Elias: ¿Comerciaste con un mercader allí fuera? Hay que estar loco para vender donde caminan los muertos. O ser más valiente que todos nosotros.", "Elias: Du hast da draußen mit einem Händler gehandelt? Verrückt, dort zu verkaufen, wo die Toten wandeln. Oder mutiger als wir alle.", "Elias : Tu as commercé avec un marchand là-bas ? Fou, de vendre là où marchent les morts. Ou plus brave que nous tous.", "Elias: Handlowałeś tam z kupcem? Szaleniec, sprzedawać tam, gdzie chodzą umarli. Albo odważniejszy od nas wszystkich.");
        Add7("Elias: Bought from a wandering trader, did you? Check the whetstone isn't painted wood.", "Elias: Bought from a wandering trader, did you? Check the whetstone isn't painted wood.", "Еліас: Купував у мандрівного торговця, так? Перевір, чи точило не з фарбованого дерева.", "Элиас: Покупал у бродячего торговца, да? Проверь, не из крашеного ли дерева точильный камень.", "Elias: Le compraste a un comerciante ambulante, ¿eh? Comprueba que la piedra de afilar no sea madera pintada.", "Elias: Bei einem fahrenden Händler gekauft, was? Prüf, ob der Wetzstein nicht aus bemaltem Holz ist.", "Elias : Tu as acheté à un marchand ambulant, hein ? Vérifie que la pierre à aiguiser n'est pas du bois peint.", "Elias: Kupowałeś od wędrownego handlarza, co? Sprawdź, czy osełka nie jest z malowanego drewna.");
        Add7("Elias: And you found one of the old letters. Keep it safe. There are not many left.", "Elias: And you found one of the old letters. Keep it safe. There are not many left.", "Еліас: І ти знайшов один зі старих листів. Бережи його. Їх лишилося небагато.", "Элиас: И ты нашёл одно из старых писем. Береги его. Их осталось немного.", "Elias: Y encontraste una de las viejas cartas. Guárdala bien. No quedan muchas.", "Elias: Und du hast einen der alten Briefe gefunden. Bewahre ihn gut auf. Es gibt nicht mehr viele.", "Elias : Et tu as trouvé une des vieilles lettres. Garde-la bien. Il n'en reste plus beaucoup.", "Elias: I znalazłeś jeden ze starych listów. Strzeż go. Niewiele ich zostało.");
        // ==== Localisation audit fill ====
        // Everything the audit found shown to the player without a full set of
        // translations: the twelve letters, two of Elias's lines, the barrow and
        // backpack notices, two tutorial hints, the level-up upgrades, the boss
        // names, the settings-panel descriptions, a few static labels, the credits
        // lines that are prose, and one intro line that was never registered.
        Add5("LORE_AETHELGARD_FALL_TITLE", "Падение Этельгарда", "La caída de Aethelgard", "Der Fall von Aethelgard", "La chute d'Aethelgard", "Upadek Aethelgardu");
        Add5("LORE_AETHELGARD_FALL_BODY", "Когда Бледный Король впервые двинулся на юг, наши летописи оборвались на полуслове. Остались лишь кости и пепел — и сторожевые огни, которые мы зажигаем, чтобы помнить: королевство когда-то было местом, где дети могли спать, не видя во сне клыков.", "Cuando el Rey Pálido marchó por primera vez hacia el sur, nuestras crónicas se interrumpieron a mitad de frase. Lo que queda son huesos y ceniza, y las hogueras de vigía que encendemos para recordar que el reino fue, una vez, un lugar donde los niños podían dormir sin soñar con colmillos.", "Als der Bleiche König zum ersten Mal nach Süden zog, brachen unsere Chroniken mitten im Satz ab. Was bleibt, sind Knochen und Asche – und die Wachfeuer, die wir entzünden, um uns zu erinnern, dass das Königreich einst ein Ort war, an dem Kinder schlafen konnten, ohne von Zähnen zu träumen.", "Quand le Roi Blême marcha pour la première fois vers le sud, nos chroniques s'arrêtèrent au milieu d'une phrase. Il ne reste que des os et des cendres — et les feux de veille que nous allumons pour nous souvenir que le royaume fut, jadis, un lieu où les enfants pouvaient dormir sans rêver de crocs.", "Gdy Blady Król po raz pierwszy ruszył na południe, nasze kroniki urwały się w pół zdania. Zostały tylko kości i popiół — oraz ogniska strażnicze, które palimy, by pamiętać, że królestwo było kiedyś miejscem, gdzie dzieci mogły spać, nie śniąc o kłach.");
        Add5("LORE_AETHER_SHARDS_TITLE", "Осколки эфира", "Los fragmentos de éter", "Die Äthersplitter", "Les éclats d'éther", "Odłamki eteru");
        Add5("LORE_AETHER_SHARDS_BODY", "Это не кристаллы. Это застывшая скорбь звёзд, упавших во время долгой осады. Носи их слишком много — и услышишь песню, которую они пели в миг своего рождения. А это песня того, что не должно было родиться.", "No son cristales. Son el duelo enfriado de las estrellas que cayeron durante el largo asedio. Lleva demasiados y oirás la canción que cantaron en el momento de su creación: la canción de algo que nunca debió nacer.", "Es sind keine Kristalle. Es ist die erkaltete Trauer der Sterne, die während der langen Belagerung fielen. Trag zu viele davon, und du hörst das Lied, das sie im Augenblick ihrer Entstehung sangen – das Lied von etwas, das nie hätte geboren werden dürfen.", "Ce ne sont pas des cristaux. C'est le chagrin refroidi des étoiles tombées pendant le long siège. Portes-en trop et tu entendras le chant qu'elles chantaient au moment de leur création — le chant de quelque chose qui n'aurait jamais dû naître.", "To nie kryształy. To ostygły żal gwiazd, które spadły podczas długiego oblężenia. Noś ich za dużo, a usłyszysz pieśń, którą śpiewały w chwili swego powstania — pieśń czegoś, co nigdy nie powinno było się narodzić.");
        Add5("LORE_BONE_TIDE_TITLE", "О Костяном приливе", "Sobre la Marea de Huesos", "Von der Knochenflut", "De la Marée d'Os", "O Kościanym Przypływie");
        Add5("LORE_BONE_TIDE_BODY", "Мёртвые не восстают. Их ПОДНИМАЮТ. Какой-то владыка до сих пор стоит в какой-то твердыне за туманом и поднимает их, как человек гонит скот на бойню. Найди твердыню. Найди владыку. Останови приказ.", "Los muertos no se levantan. Los LEVANTAN. Algún señor sigue en pie en alguna fortaleza más allá de la niebla y los convoca como quien arrea ganado al matadero. Encuentra la fortaleza. Encuentra al señor. Acaba con la orden.", "Die Toten erheben sich nicht. Sie werden ERHOBEN. Irgendein Fürst steht noch immer in irgendeiner Feste jenseits des Nebels und ruft sie herauf wie ein Mann, der Vieh zur Schlachtbank treibt. Finde die Feste. Finde den Fürsten. Beende den Befehl.", "Les morts ne se relèvent pas. On les RELÈVE. Quelque seigneur se tient encore dans quelque forteresse au-delà de la brume et les appelle comme on mène le bétail à l'abattoir. Trouve la forteresse. Trouve le seigneur. Mets fin à l'ordre.", "Umarli nie powstają. Są PODNOSZENI. Jakiś władca wciąż stoi w jakiejś twierdzy za mgłą i wzywa ich jak człowiek, który pędzi bydło na rzeź. Znajdź twierdzę. Znajdź władcę. Zakończ ten rozkaz.");
        Add5("LORE_TOTEMS_TITLE", "Об очищающих тотемах", "Sobre los tótems purificadores", "Über die läuternden Totems", "Des totems purificateurs", "O totemach oczyszczenia");
        Add5("LORE_TOTEMS_BODY", "Первый Страж вырезал их из очагов деревень, которые уже пали. Каждый тотем хранит одно имя. Когда бьёшь точно, имя освобождается, и одна душа, привязанная к армии Бледного Короля, наконец уходит в долгий сон.", "El primer Vigía los talló con las piedras de hogar de aldeas que ya habían caído. Cada tótem guarda un solo nombre. Cuando golpeas certero, el nombre queda libre, y un alma atada al ejército del Rey Pálido entra por fin en el largo sueño.", "Der erste Wächter schnitzte sie aus den Herdsteinen von Dörfern, die bereits gefallen waren. Jedes Totem hält einen einzigen Namen. Triffst du es genau, wird der Name frei, und eine Seele, die an das Heer des Bleichen Königs gebunden war, geht endlich in den langen Schlaf.", "Le premier Veilleur les tailla dans les pierres d'âtre de villages déjà tombés. Chaque totem retient un seul nom. Frappe juste, et le nom est libéré : une âme liée à l'armée du Roi Blême entre enfin dans le long sommeil.", "Pierwszy Strażnik wyrzeźbił je z palenisk wiosek, które już upadły. Każdy totem więzi jedno imię. Gdy uderzysz celnie, imię zostaje uwolnione, a jedna dusza związana z armią Bladego Króla wreszcie zapada w długi sen.");
        Add5("LORE_THE_FORGE_TITLE", "Кузница в лагере", "La forja del campamento", "Die Schmiede im Lager", "La forge du camp", "Kuźnia w obozie");
        Add5("LORE_THE_FORGE_BODY", "Мать-кузница не говорит. Она лишилась языка во время Раскола Старого Веля и отказалась от нового, когда ей предлагали. Она раздувает мехи в три удара: вдох. выдох. тишина. Тишина — по именам её сыновей.", "La forja-madre no habla. Perdió la lengua en la Ruptura de Vael la Vieja y no quiso otra cuando se la ofrecieron. Maneja el fuelle a tres tiempos: dentro. fuera. silencio. El silencio es por los nombres de sus hijos.", "Die Schmiedemutter spricht nicht. Sie verlor ihre Zunge beim Bruch von Alt-Vael und wollte keine neue, als man sie ihr anbot. Sie tritt den Blasebalg im Dreierschlag: ein. aus. Stille. Die Stille gilt den Namen ihrer Söhne.", "La mère-forge ne parle pas. Elle a perdu sa langue lors de la Fracture du Vieux Vael et n'en a pas voulu d'autre quand on lui en offrit une. Elle actionne le soufflet en trois temps : inspire. expire. silence. Le silence est pour les noms de ses fils.", "Matka-kuźnia nie mówi. Straciła język podczas Rozłamu Starego Vaelu i nie przyjęła nowego, gdy jej go oferowano. Porusza miechem w trzech taktach: wdech. wydech. cisza. Cisza jest dla imion jej synów.");
        Add5("LORE_NIGHT_BUFF_TITLE", "Почему мёртвые сильнее ночью", "Por qué los muertos son más fuertes de noche", "Warum die Toten nachts stärker sind", "Pourquoi les morts sont plus forts la nuit", "Dlaczego umarli są silniejsi nocą");
        Add5("LORE_NIGHT_BUFF_BODY", "Солнечный свет — малая справедливость, что возвращается каждое утро. Мёртвые помнят справедливость; она им стыдна. Они ждут, пока мир станет несправедлив ко всем, и тогда берут то, чего всегда хотели: ещё один шанс насытиться.", "La luz del sol es una pequeña justicia que vuelve cada mañana. Los muertos recuerdan la justicia y se avergüenzan de ella. Esperan a que el mundo no sea justo con nadie, y entonces toman lo que siempre quisieron: otra oportunidad de alimentarse.", "Sonnenlicht ist eine kleine Gerechtigkeit, die jeden Morgen wiederkehrt. Die Toten erinnern sich an Gerechtigkeit; sie schämen sich ihrer. Sie warten, bis die Welt zu niemandem gerecht ist, und nehmen sich dann, was sie immer wollten: noch eine Gelegenheit zu fressen.", "La lumière du soleil est une petite justice qui revient chaque matin. Les morts se souviennent de la justice ; elle leur fait honte. Ils attendent que le monde ne soit juste envers personne, puis prennent ce qu'ils ont toujours voulu : une autre chance de se repaître.", "Światło słońca to mała sprawiedliwość, która wraca każdego ranka. Umarli pamiętają sprawiedliwość i wstydzą się jej. Czekają, aż świat nie będzie sprawiedliwy dla nikogo, a wtedy biorą to, czego zawsze pragnęli: jeszcze jedną szansę, by się nasycić.");
        Add5("LORE_THE_PALE_KING_TITLE", "Отрывок: Бледный Король", "Fragmento: el Rey Pálido", "Fragment: Der Bleiche König", "Fragment : le Roi Blême", "Fragment: Blady Król");
        Add5("LORE_THE_PALE_KING_BODY", "...и говорят, когда-то он был рыцарем нашего знамени, сражённым у ворот Этельгарда и разбуженным тем, что выползло из рва. Если это правда, то где-то под этой короной есть человек, который всё ещё вздрагивает от собственного имени.", "...y dicen que una vez fue caballero de nuestro estandarte, abatido a las puertas de Aethelgard y despertado por algo que salió reptando del foso. Si es cierto, en algún lugar bajo esa corona hay un hombre que aún se estremece al oír su propio nombre.", "...und man sagt, er sei einst ein Ritter unseres eigenen Banners gewesen, niedergestreckt an den Toren von Aethelgard und geweckt von etwas, das aus dem Burggraben kroch. Wenn das stimmt, steckt irgendwo unter dieser Krone ein Mann, der noch immer bei seinem eigenen Namen zusammenzuckt.", "...et l'on dit qu'il fut jadis un chevalier de notre propre bannière, abattu aux portes d'Aethelgard et réveillé par une chose sortie en rampant des douves. Si c'est vrai, alors quelque part sous cette couronne se trouve un homme qui tressaille encore à son propre nom.", "...i mówią, że był kiedyś rycerzem naszego sztandaru, powalonym u bram Aethelgardu i zbudzonym przez coś, co wypełzło z fosy. Jeśli to prawda, to gdzieś pod tą koroną jest człowiek, który wciąż drży na dźwięk własnego imienia.");
        Add5("LORE_STRANGER_TITLE", "Незнакомец у повозки", "El desconocido de la carreta", "Der Fremde am Karren", "L'étranger à la charrette", "Nieznajomy przy wozie");
        Add5("LORE_STRANGER_BODY", "Он говорит, что у него сломалась повозка. Говорит, что дерево всё починит. Он много чего говорит. Но когда пришла вторая волна, он не побежал, и его глаза не отрывались от твоих. Кто бы его сюда ни послал — тот ведёт учёт.", "Dice que su carreta se rompió. Dice que la madera lo arreglará. Dice muchas cosas. Pero cuando llegó la segunda oleada no huyó, y sus ojos no se apartaron de los tuyos. Quienquiera que lo enviara aquí lleva la cuenta.", "Er sagt, sein Karren sei zerbrochen. Er sagt, das Holz werde ihn reparieren. Er sagt vieles. Doch als die zweite Welle kam, lief er nicht davon, und seine Augen wichen nicht von deinen. Wer auch immer ihn geschickt hat, führt Buch.", "Il dit que sa charrette s'est brisée. Il dit que le bois la réparera. Il dit beaucoup de choses. Mais quand la deuxième vague est venue, il n'a pas fui, et ses yeux n'ont pas quitté les tiens. Qui que ce soit qui l'a envoyé ici tient des comptes.", "Mówi, że jego wóz się zepsuł. Mówi, że drewno wszystko naprawi. Mówi wiele rzeczy. Ale gdy przyszła druga fala, nie uciekł, a jego oczy nie odrywały się od twoich. Ktokolwiek go tu przysłał, prowadzi rachunki.");
        Add5("LORE_FORGE_MOTHER_TITLE", "Пакт Матери-кузницы", "El pacto de la forja-madre", "Der Pakt der Schmiedemutter", "Le pacte de la mère-forge", "Pakt Matki-kuźni");
        Add5("LORE_FORGE_MOTHER_BODY", "Трое сыновей. Двоих она проводила за ворота Старого Веля. Третьего послала сама, по своей воле, в огонь собственной кузницы — потому что королевству нужен был меч, который не сломается, а материнская скорбь — единственная закалка, что держит.", "Tres hijos. A dos los vio marchar por las puertas de Vael la Vieja. Al tercero lo envió, de buen grado, al fuego de su propia forja, porque el reino necesitaba una espada que no se rompiera, y el duelo de una madre es el único temple que aguanta.", "Drei Söhne. Zwei sah sie durch die Tore von Alt-Vael ziehen. Den dritten schickte sie bereitwillig ins Feuer ihrer eigenen Schmiede, denn das Reich brauchte ein Schwert, das nicht bricht, und die Trauer einer Mutter ist das einzige Härtewasser, das hält.", "Trois fils. Elle en vit deux franchir les portes du Vieux Vael. Le troisième, elle l'envoya de son plein gré dans le feu de sa propre forge, car le royaume avait besoin d'une épée qui ne se brise pas, et le chagrin d'une mère est la seule trempe qui tienne.", "Trzech synów. Dwóch odprowadziła za bramy Starego Vaelu. Trzeciego sama, z własnej woli, posłała w ogień swojej kuźni — bo królestwo potrzebowało miecza, który się nie złamie, a matczyny żal to jedyny hart, który trzyma.");
        Add5("LORE_WATCHFIRE_TITLE", "О сторожевых огнях", "Sobre las hogueras de vigía", "Über die Wachfeuer", "Des feux de veille", "O ogniskach strażniczych");
        Add5("LORE_WATCHFIRE_BODY", "Мы зажигаем их не ради тепла и не ради света. Мы зажигаем их, чтобы мёртвые знали, где проходит черта. Чтобы мёртвые помнили: до сих пор — и не дальше. Чтобы в самую долгую ночь мёртвые видели огонь и вспоминали, что когда-то его боялись.", "No las encendemos para calentarnos ni para ver. Las encendemos para que los muertos sepan dónde está la línea. Para que recuerden: hasta aquí, y no más. Para que, en la noche más larga, vean el fuego y recuerden que una vez le tuvieron miedo.", "Wir entzünden sie nicht der Wärme wegen und nicht, um zu sehen. Wir entzünden sie, damit die Toten wissen, wo die Grenze verläuft. Damit sie sich erinnern: bis hierher und nicht weiter. Damit sie in der längsten Nacht das Feuer sehen und sich erinnern, dass sie es einst fürchteten.", "Nous ne les allumons ni pour la chaleur ni pour y voir. Nous les allumons pour que les morts sachent où passe la ligne. Pour qu'ils se souviennent : jusqu'ici, et pas plus loin. Pour que, la nuit la plus longue, ils voient le feu et se rappellent qu'ils l'ont craint autrefois.", "Nie palimy ich dla ciepła ani dla światła. Palimy je, by umarli wiedzieli, gdzie przebiega granica. By pamiętali: dotąd, i ani kroku dalej. By w najdłuższą noc ujrzeli ogień i przypomnieli sobie, że kiedyś się go bali.");
        Add5("LORE_DEAD_RIVER_TITLE", "О мёртвой реке", "Sobre el río muerto", "Vom toten Fluss", "De la rivière morte", "O martwej rzece");
        Add5("LORE_DEAD_RIVER_BODY", "За высоким краем есть река, в которой не плавает рыба и из которой не станет пить ни один конь. Говорят, это граница, которую поставил Бледный Король. Другие говорят — туда уходят молитвы королевства, когда на них не отвечают: тонут и ждут, пока кто-нибудь услышит.", "Más allá de las tierras altas hay un río donde no nada ningún pez y del que ningún caballo quiere beber. Unos dicen que es la frontera que trazó el Rey Pálido. Otros, que es adonde van las plegarias del reino cuando nadie las responde: se hunden y esperan a que alguien escuche.", "Unterhalb des Hochlands fließt ein Fluss, in dem kein Fisch schwimmt und aus dem kein Pferd trinken will. Manche sagen, es sei die Grenze, die der Bleiche König zog. Andere sagen, dorthin gingen die Gebete des Reiches, wenn sie nicht erhört werden: Sie sinken und warten, dass jemand zuhört.", "Sous les hautes terres coule une rivière où ne nage aucun poisson et où aucun cheval ne veut boire. Certains disent que c'est la frontière tracée par le Roi Blême. D'autres, que c'est là que vont les prières du royaume quand nul n'y répond : elles sombrent et attendent que quelqu'un écoute.", "Poniżej wysokiego kraju płynie rzeka, w której nie pływa żadna ryba i z której nie napije się żaden koń. Jedni mówią, że to granica wyznaczona przez Bladego Króla. Inni, że trafiają tam modlitwy królestwa, na które nikt nie odpowiada: toną i czekają, aż ktoś usłyszy.");
        Add5("LORE_BLOOD_OATH_TITLE", "Кровавая клятва у ворот", "El juramento de sangre ante las puertas", "Der Blutschwur an den Toren", "Le serment de sang aux portes", "Krwawa przysięga u bram");
        Add5("LORE_BLOOD_OATH_BODY", "Тысяча двести поклялись. Тысяча сто девяносто восемь нарушили клятву в течение года. Двое сдержали её. Мы не знаем, какие двое — только то, что снег, выпавший той зимой на ворота, не растаял ни одной весной с тех пор.", "Mil doscientos lo juraron. Mil ciento noventa y ocho lo rompieron antes de un año. Dos lo cumplieron. No sabemos cuáles; solo que la nieve que cayó sobre las puertas aquel invierno no se ha derretido en ninguna primavera desde entonces.", "Zwölfhundert schworen ihn. Elfhundertachtundneunzig brachen ihn binnen eines Jahres. Zwei hielten ihn. Wir wissen nicht, welche zwei – nur, dass der Schnee, der in jenem Winter auf die Tore fiel, seither in keinem Frühling geschmolzen ist.", "Mille deux cents le jurèrent. Mille cent quatre-vingt-dix-huit le rompirent dans l'année. Deux le tinrent. Nous ne savons pas lesquels — seulement que la neige tombée sur les portes cet hiver-là n'a fondu à aucun printemps depuis.", "Tysiąc dwustu ją złożyło. Tysiąc sto dziewięćdziesięciu ośmiu złamało ją w ciągu roku. Dwóch dotrzymało. Nie wiemy, którzy dwaj — wiemy tylko, że śnieg, który tamtej zimy spadł na bramy, nie stopniał od tamtej pory ani jednej wiosny.");
        Add5("BARROW_NO_ARMOUR_TITLE", "КУРГАН УЖЕ РАЗГРАБЛЕН", "EL TÚMULO FUE SAQUEADO", "DAS HÜGELGRAB WURDE GEPLÜNDERT", "LE TUMULUS A ÉTÉ PILLÉ", "KURHAN ZOSTAŁ SPLĄDROWANY");
        Add5("BARROW_NO_ARMOUR_BODY", "Брони в нём не осталось. Берёшь монеты: {0} алмазов.", "No queda armadura. Te llevas las monedas: {0} diamantes.", "Keine Rüstung mehr darin. Du nimmst stattdessen die Münzen: {0} Diamanten.", "Plus aucune armure. Tu prends les pièces à la place : {0} diamants.", "Nie ma już w nim zbroi. Bierzesz monety: {0} diamentów.");
        Add5("HAUL_BACKPACK_FULL_TITLE", "РЮКЗАК ПОЛОН", "MOCHILA LLENA", "RUCKSACK VOLL", "SAC PLEIN", "PLECAK PEŁNY");
        Add5("HAUL_BACKPACK_FULL_BODY", "В сундуке были припасы. Тебе некуда их положить.", "El cofre tenía provisiones. No tienes dónde ponerlas.", "Die Truhe enthielt Vorräte. Du hast keinen Platz dafür.", "Le coffre contenait des provisions. Tu n'as nulle part où les mettre.", "W skrzyni były zapasy. Nie masz gdzie ich schować.");
        Add5("Elias: Before you go. You are planning to walk into that province bare-headed, and I would rather not bury you.", "Элиас: Постой. Ты собрался идти в ту провинцию с непокрытой головой, а мне не хочется тебя хоронить.", "Elias: Antes de que te vayas. Piensas entrar en esa provincia sin nada en la cabeza, y preferiría no enterrarte.", "Elias: Bevor du gehst. Du willst barhäuptig in diese Provinz ziehen, und ich würde dich lieber nicht begraben.", "Elias : Avant que tu partes. Tu comptes entrer dans cette province tête nue, et je préférerais ne pas t'enterrer.", "Elias: Zanim pójdziesz. Chcesz wejść do tej prowincji z gołą głową, a ja wolałbym cię nie chować.");
        Add5("Elias: The smith at the market will temper what you already carry. It costs less than you think and it holds between runs.", "Элиас: Кузнец на рынке закалит то, что у тебя уже есть. Это дешевле, чем кажется, и сохраняется между вылазками.", "Elias: El herrero del mercado templará lo que ya llevas. Cuesta menos de lo que crees y se mantiene entre incursiones.", "Elias: Der Schmied auf dem Markt härtet, was du schon trägst. Es kostet weniger, als du denkst, und es bleibt zwischen den Streifzügen erhalten.", "Elias : Le forgeron du marché trempera ce que tu portes déjà. Ça coûte moins que tu ne le penses, et ça tient d'une expédition à l'autre.", "Elias: Kowal na targu zahartuje to, co już nosisz. Kosztuje mniej, niż myślisz, i zostaje między wyprawami.");
        Add7("Hold <b>Q</b> to raise your shield. Press it just as the ring closes to PARRY — that staggers the attacker. The guard only covers the FRONT, and pink swings go straight through it.", "Hold <b>Q</b> to raise your shield. Press it just as the ring closes to PARRY — that staggers the attacker. The guard only covers the FRONT, and pink swings go straight through it.", "Утримуй <b>Q</b>, щоб підняти щит. Натисни саме тоді, коли кільце змикається, щоб ПАРИРУВАТИ — це оглушує нападника. Щит закриває лише ПЕРЕД, а рожеві удари проходять крізь нього.", "Удерживай <b>Q</b>, чтобы поднять щит. Нажми ровно тогда, когда кольцо смыкается, чтобы ПАРИРОВАТЬ — это ошеломляет атакующего. Щит прикрывает только СПЕРЕДИ, а розовые удары проходят сквозь него.", "Mantén <b>Q</b> para alzar el escudo. Púlsalo justo cuando el anillo se cierre para hacer un BLOQUEO PERFECTO: aturde al atacante. La guardia solo cubre el FRENTE, y los golpes rosas la atraviesan.", "Halte <b>Q</b>, um den Schild zu heben. Drück genau dann, wenn sich der Ring schließt, um zu PARIEREN – das bringt den Angreifer ins Taumeln. Die Deckung schützt nur nach VORN, und rosa Hiebe gehen glatt hindurch.", "Maintiens <b>Q</b> pour lever ton bouclier. Appuie juste quand l'anneau se referme pour PARER — cela déstabilise l'attaquant. La garde ne couvre que l'AVANT, et les coups roses passent au travers.", "Przytrzymaj <b>Q</b>, by unieść tarczę. Naciśnij dokładnie wtedy, gdy pierścień się zamyka, by SPAROWAĆ — to ogłusza atakującego. Garda osłania tylko PRZÓD, a różowe ciosy przechodzą przez nią na wylot.");
        Add7("You've been spotted — a horn has gone up. Patrols are converging on your last known position. Break line of sight and move; the alarm lapses if they lose you.", "You've been spotted — a horn has gone up. Patrols are converging on your last known position. Break line of sight and move; the alarm lapses if they lose you.", "Тебе помітили — засурмив ріг. Патрулі стягуються туди, де тебе бачили востаннє. Зникни з поля зору й рухайся: тривога вщухне, якщо вони тебе загублять.", "Тебя заметили — протрубил рог. Патрули стягиваются туда, где тебя видели в последний раз. Скройся из виду и двигайся: тревога утихнет, если они тебя потеряют.", "Te han visto: ha sonado un cuerno. Las patrullas convergen en tu última posición conocida. Rompe la línea de visión y muévete; la alarma cesa si te pierden.", "Du wurdest entdeckt – ein Horn ist erschallt. Patrouillen rücken auf deine letzte bekannte Position vor. Brich die Sichtlinie und bleib in Bewegung; der Alarm erlischt, wenn sie dich verlieren.", "Tu as été repéré — un cor a retenti. Les patrouilles convergent vers ta dernière position connue. Sors de leur champ de vision et bouge ; l'alerte retombe s'ils te perdent.", "Zauważono cię — zabrzmiał róg. Patrole zbiegają się tam, gdzie widziano cię ostatnio. Zejdź im z oczu i ruszaj się; alarm wygaśnie, jeśli cię zgubią.");
        Add7("Increases maximum health capacity. Allows you to withstand more hits.", "Increases maximum health capacity. Allows you to withstand more hits.", "Збільшує максимальне здоров'я. Дозволяє витримати більше ударів.", "Увеличивает максимальное здоровье. Позволяет выдержать больше ударов.", "Aumenta la salud máxima. Te permite aguantar más golpes.", "Erhöht die maximale Gesundheit. Du hältst mehr Treffer aus.", "Augmente la santé maximale. Te permet d'encaisser davantage de coups.", "Zwiększa maksymalne zdrowie. Pozwala wytrzymać więcej ciosów.");
        Add7("Increases movement speed and tactical maneuverability on the battlefield.", "Increases movement speed and tactical maneuverability on the battlefield.", "Збільшує швидкість руху й маневреність на полі бою.", "Увеличивает скорость передвижения и манёвренность на поле боя.", "Aumenta la velocidad de movimiento y la maniobrabilidad en el campo de batalla.", "Erhöht Bewegungstempo und Wendigkeit auf dem Schlachtfeld.", "Augmente la vitesse de déplacement et la manœuvrabilité sur le champ de bataille.", "Zwiększa szybkość ruchu i zwrotność na polu bitwy.");
        Add7("Increases the kinetic force of your weapon, allowing you to break through enemy lines faster.", "Increases the kinetic force of your weapon, allowing you to break through enemy lines faster.", "Посилює удар твоєї зброї, тож ти швидше проламуєш ворожі ряди.", "Усиливает удар твоего оружия, и ты быстрее проламываешь вражеские ряды.", "Aumenta la fuerza de tu arma para atravesar antes las líneas enemigas.", "Verstärkt die Wucht deiner Waffe, sodass du feindliche Reihen schneller durchbrichst.", "Augmente la force de ton arme pour percer plus vite les lignes ennemies.", "Zwiększa siłę uderzenia broni, dzięki czemu szybciej przełamujesz szeregi wroga.");
        Add7("Expands the magnetic radius for collecting experience crystals.", "Expands the magnetic radius for collecting experience crystals.", "Збільшує радіус, з якого притягуються кристали досвіду.", "Увеличивает радиус, с которого притягиваются кристаллы опыта.", "Amplía el radio de atracción de los cristales de experiencia.", "Vergrößert den Radius, aus dem Erfahrungskristalle angezogen werden.", "Agrandit le rayon d'attraction des cristaux d'expérience.", "Zwiększa promień przyciągania kryształów doświadczenia.");
        Add7("You slowly regenerate health over time during combat.", "You slowly regenerate health over time during combat.", "Під час бою здоров'я повільно відновлюється.", "Во время боя здоровье медленно восстанавливается.", "Regeneras salud lentamente durante el combate.", "Du regenerierst im Kampf langsam Gesundheit.", "Tu régénères lentement ta santé pendant le combat.", "Podczas walki powoli odnawiasz zdrowie.");
        Add7("+5% Speed", "+5% Speed", "+5% до швидкості", "+5% к скорости", "+5% de velocidad", "+5 % Tempo", "+5 % de vitesse", "+5% szybkości");
        Add7("+3% Radius", "+3% Radius", "+3% до радіуса", "+3% к радиусу", "+3% de radio", "+3 % Radius", "+3 % de rayon", "+3% promienia");
        Add7("+0.3 HP / Sec", "+0.3 HP / Sec", "+0,3 ОЗ / с", "+0,3 ОЗ / с", "+0,3 PS / s", "+0,3 LP / s", "+0,3 PV / s", "+0,3 PŻ / s");
        Add7("ROGUE SKELETON", "ROGUE SKELETON", "СКЕЛЕТ-РОЗБІЙНИК", "СКЕЛЕТ-РАЗБОЙНИК", "ESQUELETO PÍCARO", "SCHURKENSKELETT", "SQUELETTE VOLEUR", "SZKIELET ŁOTR");
        // Region bosses: one for every region the player raids (RegionData.regionBossPrefabs).
        Add7("BONE WOODSMAN", "BONE WOODSMAN", "КІСТЯНИЙ ЛІСОРУБ", "КОСТЯНОЙ ЛЕСОРУБ", "LEÑADOR DE HUESO", "KNOCHENHOLZFÄLLER", "BÛCHERON D'OS", "KOŚCIANY DRWAL");
        Add7("THICKET STALKER", "THICKET STALKER", "ХАЩОВИЙ МИСЛИВЕЦЬ", "ОХОТНИК ЧАЩИ", "ACECHADOR DE LA ESPESURA", "DICKICHTPIRSCHER", "TRAQUEUR DES FOURRÉS", "TROPICIEL GĄSZCZU");
        Add7("BANDIT BONE-CAPTAIN", "BANDIT BONE-CAPTAIN", "КІСТЯНИЙ ОТАМАН", "КОСТЯНОЙ АТАМАН", "CAPITÁN BANDIDO DE HUESO", "KNOCHEN-BANDITENHAUPTMANN", "CAPITAINE BANDIT D'OS", "KOŚCIANY HERSZT");
        Add7("SHRINE WARDEN", "SHRINE WARDEN", "СТОРОЖ СВЯТИЛИЩА", "СТРАЖ СВЯТИЛИЩА", "GUARDIÁN DEL SANTUARIO", "SCHREINWÄCHTER", "GARDIEN DU SANCTUAIRE", "STRAŻNIK KAPLICZKI");
        Add7("DROWNED SERGEANT", "DROWNED SERGEANT", "УТОПЛЕНИЙ СЕРЖАНТ", "УТОПШИЙ СЕРЖАНТ", "SARGENTO AHOGADO", "ERTRUNKENER FELDWEBEL", "SERGENT NOYÉ", "UTOPIONY SIERŻANT");
        Add7("IRON SENTINEL", "IRON SENTINEL", "ЗАЛІЗНИЙ ВАРТОВИЙ", "ЖЕЛЕЗНЫЙ ЧАСОВОЙ", "CENTINELA DE HIERRO", "EISERNER WÄCHTER", "SENTINELLE DE FER", "ŻELAZNY WARTOWNIK");
        Add7("ABYSS HERALD", "ABYSS HERALD", "ВІСНИК БЕЗОДНІ", "ВЕСТНИК БЕЗДНЫ", "HERALDO DEL ABISMO", "HEROLD DES ABGRUNDS", "HÉRAUT DE L'ABÎME", "HEROLD OTCHŁANI");
        Add7("ROYAL BONE GUARD", "ROYAL BONE GUARD", "КОРОЛІВСЬКИЙ КІСТЯНИЙ СТРАЖ", "КОРОЛЕВСКИЙ КОСТЯНОЙ СТРАЖ", "GUARDIA REAL DE HUESO", "KÖNIGLICHE KNOCHENWACHE", "GARDE ROYAL D'OS", "KRÓLEWSKI KOŚCIANY STRAŻNIK");
        Add7("WARRIOR SKELETON", "WARRIOR SKELETON", "СКЕЛЕТ-ВОЇН", "СКЕЛЕТ-ВОИН", "ESQUELETO GUERRERO", "KRIEGERSKELETT", "SQUELETTE GUERRIER", "SZKIELET WOJOWNIK");
        Add7("A barracks trains and dispatches mercenary companies to distant regions. Upgrade to unlock stronger unit tiers and battle tactics.", "A barracks trains and dispatches mercenary companies to distant regions. Upgrade to unlock stronger unit tiers and battle tactics.", "Казарма навчає загони найманців і відправляє їх у далекі регіони. Покращуй її, щоб відкрити сильніші рівні загонів і бойові тактики.", "Казарма обучает отряды наёмников и отправляет их в далёкие регионы. Улучшай её, чтобы открыть более сильные уровни отрядов и боевые тактики.", "El cuartel entrena compañías de mercenarios y las envía a regiones lejanas. Mejóralo para desbloquear tropas más fuertes y tácticas de batalla.", "Die Kaserne bildet Söldnertrupps aus und schickt sie in ferne Regionen. Baue sie aus, um stärkere Einheitenstufen und Kampftaktiken freizuschalten.", "La caserne forme des compagnies de mercenaires et les envoie vers des régions lointaines. Améliore-la pour débloquer des unités plus fortes et des tactiques de combat.", "Koszary szkolą oddziały najemników i wysyłają je do odległych regionów. Ulepszaj je, by odblokować silniejsze poziomy jednostek i taktyki bitewne.");
        Add7("Kingdom of Aethelgard", "Kingdom of Aethelgard", "Королівство Етельгард", "Королевство Этельгард", "Reino de Aethelgard", "Königreich Aethelgard", "Royaume d'Aethelgard", "Królestwo Aethelgardu");
        Add7("RANDOM", "RANDOM", "ВИПАДКОВО", "СЛУЧАЙНО", "ALEATORIO", "ZUFÄLLIG", "ALÉATOIRE", "LOSOWO");
        Add7("SAVE & CONTINUE", "SAVE & CONTINUE", "ЗБЕРЕГТИ Й ПРОДОВЖИТИ", "СОХРАНИТЬ И ПРОДОЛЖИТЬ", "GUARDAR Y CONTINUAR", "SPEICHERN & WEITER", "SAUVEGARDER ET CONTINUER", "ZAPISZ I KONTYNUUJ");
        Add7("<b>Hollow Siege:</b> \\nThe Kingdom Of Aethelgard", "<b>Hollow Siege:</b> \\nThe Kingdom Of Aethelgard", "<b>Hollow Siege:</b> \\nКоролівство Етельгард", "<b>Hollow Siege:</b> \\nКоролевство Этельгард", "<b>Hollow Siege:</b> \\nEl Reino de Aethelgard", "<b>Hollow Siege:</b> \\nDas Königreich Aethelgard", "<b>Hollow Siege:</b> \\nLe Royaume d'Aethelgard", "<b>Hollow Siege:</b> \\nKrólestwo Aethelgardu");
        Add7("Additional models, textures and effects from the Unity Asset Store", "Additional models, textures and effects from the Unity Asset Store", "Додаткові моделі, текстури й ефекти з Unity Asset Store", "Дополнительные модели, текстуры и эффекты из Unity Asset Store", "Modelos, texturas y efectos adicionales de Unity Asset Store", "Zusätzliche Modelle, Texturen und Effekte aus dem Unity Asset Store", "Modèles, textures et effets supplémentaires de l'Unity Asset Store", "Dodatkowe modele, tekstury i efekty z Unity Asset Store");
        Add7("© 2026 Horizon Games. All rights reserved.", "© 2026 Horizon Games. All rights reserved.", "© 2026 Horizon Games. Усі права захищено.", "© 2026 Horizon Games. Все права защищены.", "© 2026 Horizon Games. Todos los derechos reservados.", "© 2026 Horizon Games. Alle Rechte vorbehalten.", "© 2026 Horizon Games. Tous droits réservés.", "© 2026 Horizon Games. Wszelkie prawa zastrzeżone.");
        Add7("Third-party licences: THIRD_PARTY_NOTICES.txt in the game folder.", "Third-party licences: THIRD_PARTY_NOTICES.txt in the game folder.", "Ліцензії третіх сторін: THIRD_PARTY_NOTICES.txt у теці гри.", "Лицензии третьих сторон: THIRD_PARTY_NOTICES.txt в папке игры.", "Licencias de terceros: THIRD_PARTY_NOTICES.txt en la carpeta del juego.", "Lizenzen Dritter: THIRD_PARTY_NOTICES.txt im Spielordner.", "Licences tierces : THIRD_PARTY_NOTICES.txt dans le dossier du jeu.", "Licencje stron trzecich: THIRD_PARTY_NOTICES.txt w folderze gry.");
        Add7("PER_HOUR", "/hr", "/год", "/ч", "/h", "/Std.", "/h", "/godz.");
        Add7("The sky wept over us. Stars fell, turning into Aether Shards—the cooled grief of a long siege. If you listen closely, they sing the song of something that should not have been born. It seemed like the end. But...", "The sky wept over us. Stars fell, turning into Aether Shards—the cooled grief of a long siege. If you listen closely, they sing the song of something that should not have been born. It seemed like the end. But...", "Небо плакало над нами. Падали зірки, обертаючись на уламки ефіру — застиглий смуток довгої облоги. Якщо прислухатися, вони співають пісню того, що не мало б народитися. Здавалося, це кінець. Але...", "Небо плакало над нами. Падали звёзды, превращаясь в осколки эфира — застывшую скорбь долгой осады. Если прислушаться, они поют песню того, что не должно было родиться. Казалось, это конец. Но...", "El cielo lloró sobre nosotros. Cayeron estrellas que se convirtieron en fragmentos de éter: el duelo enfriado de un largo asedio. Si escuchas con atención, cantan la canción de algo que nunca debió nacer. Parecía el final. Pero...", "Der Himmel weinte über uns. Sterne fielen und wurden zu Äthersplittern – der erkalteten Trauer einer langen Belagerung. Wer genau hinhört, hört sie das Lied von etwas singen, das nie hätte geboren werden dürfen. Es schien das Ende zu sein. Doch...", "Le ciel a pleuré sur nous. Des étoiles sont tombées, devenant des éclats d'éther — le chagrin refroidi d'un long siège. Si tu écoutes bien, elles chantent le chant de quelque chose qui n'aurait jamais dû naître. On aurait dit la fin. Mais...", "Niebo płakało nad nami. Spadały gwiazdy, zamieniając się w odłamki eteru — ostygły żal długiego oblężenia. Jeśli się wsłuchasz, śpiewają pieśń czegoś, co nigdy nie powinno było się narodzić. Wydawało się, że to koniec. Ale...");
        Add7("Boost contrast on HUD elements for visibility.", "Boost contrast on HUD elements for visibility.", "Підсилює контраст елементів інтерфейсу для кращої видимості.", "Усиливает контраст элементов интерфейса для лучшей видимости.", "Aumenta el contraste de la interfaz para verla mejor.", "Erhöht den Kontrast der HUD-Elemente für bessere Sichtbarkeit.", "Renforce le contraste de l'interface pour une meilleure lisibilité.", "Zwiększa kontrast elementów interfejsu dla lepszej widoczności.");
        Add7("Synchronise rendering to monitor refresh. Eliminates tearing but adds input lag.", "Synchronise rendering to monitor refresh. Eliminates tearing but adds input lag.", "Синхронізує рендеринг з оновленням монітора. Прибирає розриви кадру, але додає затримку вводу.", "Синхронизирует рендеринг с обновлением монитора. Убирает разрывы кадра, но добавляет задержку ввода.", "Sincroniza el renderizado con el refresco del monitor. Elimina el tearing pero añade retraso de entrada.", "Synchronisiert das Rendering mit der Bildwiederholrate. Verhindert Tearing, erhöht aber die Eingabeverzögerung.", "Synchronise le rendu avec le rafraîchissement de l'écran. Supprime le déchirement mais ajoute de la latence.", "Synchronizuje renderowanie z odświeżaniem monitora. Usuwa rozrywanie obrazu, ale dodaje opóźnienie sterowania.");
        Add7("Fullscreen (exclusive), Borderless (snappy alt-tab), or Windowed.", "Fullscreen (exclusive), Borderless (snappy alt-tab), or Windowed.", "Повний екран (ексклюзивний), Без рамки (швидкий Alt+Tab) або У вікні.", "Полный экран (эксклюзивный), Без рамки (быстрый Alt+Tab) или В окне.", "Pantalla completa (exclusiva), Sin bordes (Alt+Tab rápido) o Ventana.", "Vollbild (exklusiv), Randlos (schnelles Alt+Tab) oder Fenster.", "Plein écran (exclusif), Sans bordure (Alt+Tab rapide) ou Fenêtré.", "Pełny ekran (wyłączny), Bez ramki (szybki Alt+Tab) lub W oknie.");
        Add7("Soft shading in crevices and corners — adds depth, costs frames.", "Soft shading in crevices and corners — adds depth, costs frames.", "М'яке затінення в щілинах і кутах — додає глибини, але знижує FPS.", "Мягкое затенение в щелях и углах — добавляет глубины, но снижает FPS.", "Sombreado suave en grietas y esquinas: añade profundidad pero cuesta FPS.", "Weiche Schattierung in Spalten und Ecken – mehr Tiefe, kostet aber FPS.", "Ombrage doux dans les creux et les coins — ajoute de la profondeur, coûte des FPS.", "Miękkie cieniowanie w szczelinach i narożnikach — dodaje głębi, kosztem FPS.");
        Add7("Mid-tone luminance. Lift shadows or crush highlights.", "Mid-tone luminance. Lift shadows or crush highlights.", "Яскравість середніх тонів. Висвітлює тіні або приглушує світлі ділянки.", "Яркость средних тонов. Осветляет тени или приглушает светлые участки.", "Luminancia de los tonos medios. Aclara las sombras o atenúa las luces.", "Helligkeit der Mitteltöne. Hellt Schatten auf oder dämpft Lichter.", "Luminance des tons moyens. Éclaircit les ombres ou atténue les hautes lumières.", "Jasność półtonów. Rozjaśnia cienie lub przygasza jasne partie.");
        Add7("Disable camera bob, screen sway, and aggressive transitions.", "Disable camera bob, screen sway, and aggressive transitions.", "Вимикає похитування камери, хитання екрана й різкі переходи.", "Отключает покачивание камеры, раскачивание экрана и резкие переходы.", "Desactiva el balanceo de cámara, el vaivén de pantalla y las transiciones bruscas.", "Deaktiviert Kamerawippen, Bildschirmschwanken und harte Übergänge.", "Désactive le balancement de caméra, l'oscillation de l'écran et les transitions brusques.", "Wyłącza kołysanie kamery, bujanie ekranu i gwałtowne przejścia.");
        Add7("Spoken dialogue language for cutscenes and barks.", "Spoken dialogue language for cutscenes and barks.", "Мова озвучення в кат-сценах і репліках.", "Язык озвучки в катсценах и репликах.", "Idioma de las voces en cinemáticas y frases.", "Sprache der Sprachausgabe in Zwischensequenzen und Zurufen.", "Langue des voix dans les cinématiques et les répliques.", "Język głosów w przerywnikach i okrzykach.");
        Add7("Render subtitles on a translucent dark plate for readability.", "Render subtitles on a translucent dark plate for readability.", "Показує субтитри на напівпрозорій темній підкладці для кращої читабельності.", "Показывает субтитры на полупрозрачной тёмной подложке для лучшей читаемости.", "Muestra los subtítulos sobre un fondo oscuro translúcido para leerlos mejor.", "Zeigt Untertitel auf einem halbtransparenten dunklen Hintergrund für bessere Lesbarkeit.", "Affiche les sous-titres sur un fond sombre translucide pour une meilleure lisibilité.", "Wyświetla napisy na półprzezroczystym ciemnym tle dla lepszej czytelności.");
        Add7("Realtime shadows on minor lights (torches, candles).", "Realtime shadows on minor lights (torches, candles).", "Тіні в реальному часі від дрібних джерел світла (факели, свічки).", "Тени в реальном времени от мелких источников света (факелы, свечи).", "Sombras en tiempo real de luces menores (antorchas, velas).", "Echtzeitschatten kleiner Lichtquellen (Fackeln, Kerzen).", "Ombres en temps réel des petites sources de lumière (torches, bougies).", "Cienie w czasie rzeczywistym od drobnych źródeł światła (pochodnie, świece).");
        Add7("Master quality preset. Overrides individual tiers below.", "Master quality preset. Overrides individual tiers below.", "Загальний пресет якості. Перекриває окремі налаштування нижче.", "Общий пресет качества. Переопределяет отдельные настройки ниже.", "Preajuste general de calidad. Sustituye los ajustes individuales de abajo.", "Gesamt-Qualitätsvoreinstellung. Überschreibt die Einzelstufen darunter.", "Préréglage de qualité global. Remplace les réglages individuels ci-dessous.", "Główny profil jakości. Zastępuje poszczególne ustawienia poniżej.");
        Add7("Render and output resolution. Lower for performance, higher for sharpness.", "Render and output resolution. Lower for performance, higher for sharpness.", "Роздільна здатність рендерингу й виводу. Нижча — для продуктивності, вища — для чіткості.", "Разрешение рендеринга и вывода. Ниже — для производительности, выше — для чёткости.", "Resolución de renderizado y salida. Más baja para rendimiento, más alta para nitidez.", "Render- und Ausgabeauflösung. Niedriger für Leistung, höher für Schärfe.", "Résolution de rendu et d'affichage. Plus basse pour les performances, plus haute pour la netteté.", "Rozdzielczość renderowania i wyjścia. Niższa dla wydajności, wyższa dla ostrości.");
        Add7("How far from the camera shadows are rendered, in metres.", "How far from the camera shadows are rendered, in metres.", "На якій відстані від камери малюються тіні, у метрах.", "На каком расстоянии от камеры отрисовываются тени, в метрах.", "Hasta qué distancia de la cámara se dibujan las sombras, en metros.", "Bis zu welcher Entfernung von der Kamera Schatten gerendert werden, in Metern.", "Distance de la caméra jusqu'à laquelle les ombres sont rendues, en mètres.", "Do jakiej odległości od kamery rysowane są cienie, w metrach.");
        Add7("Rumble on impacts when using a gamepad.", "Rumble on impacts when using a gamepad.", "Вібрація при ударах під час гри з геймпадом.", "Вибрация при ударах во время игры с геймпадом.", "Vibración al recibir impactos con mando.", "Vibration bei Treffern, wenn ein Gamepad verwendet wird.", "Vibration lors des impacts avec une manette.", "Wibracje przy uderzeniach podczas gry na padzie.");
        Add7("Recolor highlights for color-vision deficiencies.", "Recolor highlights for color-vision deficiencies.", "Змінює кольори підсвічування для людей з порушенням кольорового зору.", "Меняет цвета подсветки для людей с нарушением цветового зрения.", "Cambia los colores de resaltado para deficiencias en la visión del color.", "Färbt Hervorhebungen für Farbsehschwächen um.", "Recolore les surbrillances pour les déficiences de la vision des couleurs.", "Zmienia kolory podświetleń dla osób z zaburzeniami widzenia barw.");
        Add7("Off / Sharp / Soft Low / Soft High. Biggest single-toggle performance lever.", "Off / Sharp / Soft Low / Soft High. Biggest single-toggle performance lever.", "Вимк. / Чіткі / М'які низькі / М'які високі. Найбільше впливає на продуктивність з усіх окремих налаштувань.", "Выкл. / Чёткие / Мягкие низкие / Мягкие высокие. Сильнее всего влияет на производительность из отдельных настроек.", "Desactivadas / Nítidas / Suaves bajas / Suaves altas. El ajuste individual que más influye en el rendimiento.", "Aus / Scharf / Weich niedrig / Weich hoch. Die Einzeleinstellung mit dem größten Einfluss auf die Leistung.", "Désactivées / Nettes / Douces basses / Douces hautes. Le réglage individuel qui pèse le plus sur les performances.", "Wył. / Ostre / Miękkie niskie / Miękkie wysokie. Pojedyncze ustawienie o największym wpływie na wydajność.");
        Add7("Soft glow around bright pixels.", "Soft glow around bright pixels.", "М'яке сяйво навколо яскравих пікселів.", "Мягкое свечение вокруг ярких пикселей.", "Brillo suave alrededor de los píxeles luminosos.", "Weiches Leuchten um helle Pixel.", "Halo doux autour des pixels lumineux.", "Delikatna poświata wokół jasnych pikseli.");
        Add7("Scale the HUD up to 150% for readability.", "Scale the HUD up to 150% for readability.", "Збільшує інтерфейс до 150% для кращої читабельності.", "Увеличивает интерфейс до 150% для лучшей читаемости.", "Escala la interfaz hasta un 150% para leerla mejor.", "Skaliert das HUD für bessere Lesbarkeit auf bis zu 150 %.", "Agrandit l'interface jusqu'à 150 % pour une meilleure lisibilité.", "Powiększa interfejs do 150% dla lepszej czytelności.");
        Add7("Scene brightness multiplier. 1 = default.", "Scene brightness multiplier. 1 = default.", "Множник яскравості сцени. 1 = за замовчуванням.", "Множитель яркости сцены. 1 = по умолчанию.", "Multiplicador de brillo de la escena. 1 = predeterminado.", "Multiplikator für die Szenenhelligkeit. 1 = Standard.", "Multiplicateur de luminosité de la scène. 1 = par défaut.", "Mnożnik jasności sceny. 1 = domyślnie.");
        Add7("Hard frame-rate cap. Unlimited = no cap. Lower caps reduce heat / battery.", "Hard frame-rate cap. Unlimited = no cap. Lower caps reduce heat / battery.", "Жорстке обмеження частоти кадрів. Без обмеження = вимкнено. Нижчий ліміт зменшує нагрівання та витрату батареї.", "Жёсткое ограничение частоты кадров. Без ограничения = выключено. Меньший лимит снижает нагрев и расход батареи.", "Límite fijo de FPS. Sin límite = desactivado. Límites más bajos reducen el calor y el consumo de batería.", "Feste Bildratenbegrenzung. Unbegrenzt = keine Grenze. Niedrigere Grenzen verringern Wärme und Akkuverbrauch.", "Limite stricte d'images par seconde. Illimité = aucune limite. Une limite plus basse réduit la chauffe et la consommation de batterie.", "Sztywny limit klatek. Bez limitu = wyłączony. Niższy limit zmniejsza nagrzewanie i zużycie baterii.");
        Add7("Show on-screen text for dialogue and narration.", "Show on-screen text for dialogue and narration.", "Показує на екрані текст діалогів і оповіді.", "Показывает на экране текст диалогов и повествования.", "Muestra en pantalla el texto de diálogos y narración.", "Zeigt Text für Dialoge und Erzählung auf dem Bildschirm an.", "Affiche à l'écran le texte des dialogues et de la narration.", "Wyświetla na ekranie tekst dialogów i narracji.");
        Add7("God rays through fog. Expensive on lower-end GPUs.", "God rays through fog. Expensive on lower-end GPUs.", "Промені світла крізь туман. Вимогливо до слабких відеокарт.", "Лучи света сквозь туман. Требовательно к слабым видеокартам.", "Rayos de luz a través de la niebla. Exigente en GPU modestas.", "Lichtstrahlen durch Nebel. Aufwendig auf schwächeren Grafikkarten.", "Rayons de lumière à travers le brouillard. Coûteux sur les cartes graphiques modestes.", "Promienie światła przez mgłę. Wymagające na słabszych kartach graficznych.");
        Add7("Which display the game uses on multi-monitor setups.", "Which display the game uses on multi-monitor setups.", "Який монітор використовує гра, якщо їх кілька.", "Какой монитор использует игра, если их несколько.", "Qué pantalla usa el juego en configuraciones con varios monitores.", "Welchen Bildschirm das Spiel bei mehreren Monitoren nutzt.", "Écran utilisé par le jeu en configuration multi-écrans.", "Którego monitora używa gra przy kilku ekranach.");
        Add7("Game text language. Voice remains in its original language unless changed below.", "Game text language. Voice remains in its original language unless changed below.", "Мова текстів гри. Озвучення лишається мовою оригіналу, якщо не змінити її нижче.", "Язык текстов игры. Озвучка остаётся на языке оригинала, если не изменить её ниже.", "Idioma de los textos del juego. Las voces se mantienen en su idioma original salvo que lo cambies abajo.", "Sprache der Spieltexte. Die Sprachausgabe bleibt in der Originalsprache, sofern unten nicht anders eingestellt.", "Langue des textes du jeu. Les voix restent dans leur langue d'origine sauf si tu la changes ci-dessous.", "Język tekstów w grze. Głosy pozostają w oryginalnym języku, chyba że zmienisz go poniżej.");
        Add7("Monitor refresh rate target — only meaningful in Fullscreen.", "Monitor refresh rate target — only meaningful in Fullscreen.", "Частота оновлення монітора — має значення лише в повноекранному режимі.", "Частота обновления монитора — имеет значение только в полноэкранном режиме.", "Frecuencia de refresco del monitor: solo tiene efecto en pantalla completa.", "Ziel-Bildwiederholrate des Monitors – nur im Vollbild relevant.", "Fréquence de rafraîchissement visée — n'a d'effet qu'en plein écran.", "Częstotliwość odświeżania monitora — ma znaczenie tylko w trybie pełnoekranowym.");
        Add7("Internal resolution as % of output. Lower for more FPS, higher for super-sampling.", "Internal resolution as % of output. Lower for more FPS, higher for super-sampling.", "Внутрішня роздільна здатність у % від вихідної. Нижча — більше FPS, вища — суперсемплінг.", "Внутреннее разрешение в % от выходного. Ниже — больше FPS, выше — суперсэмплинг.", "Resolución interna en % de la salida. Más baja para más FPS, más alta para supermuestreo.", "Interne Auflösung in % der Ausgabe. Niedriger für mehr FPS, höher für Supersampling.", "Résolution interne en % de la sortie. Plus basse pour plus de FPS, plus haute pour le suréchantillonnage.", "Rozdzielczość wewnętrzna w % wyjściowej. Niższa — więcej FPS, wyższa — supersampling.");
        Add7("Smooths jagged edges. FXAA cheap, SMAA balanced, TAA highest quality.", "Smooths jagged edges. FXAA cheap, SMAA balanced, TAA highest quality.", "Згладжує зубчасті краї. FXAA — дешево, SMAA — збалансовано, TAA — найвища якість.", "Сглаживает зубчатые края. FXAA — дёшево, SMAA — сбалансированно, TAA — наивысшее качество.", "Suaviza los bordes dentados. FXAA, barato; SMAA, equilibrado; TAA, máxima calidad.", "Glättet gezackte Kanten. FXAA günstig, SMAA ausgewogen, TAA höchste Qualität.", "Lisse les bords crénelés. FXAA peu coûteux, SMAA équilibré, TAA qualité maximale.", "Wygładza poszarpane krawędzie. FXAA — tanio, SMAA — zrównoważenie, TAA — najwyższa jakość.");
        Add7("Texture mip level. Low saves VRAM, Ultra gives sharpest surfaces.", "Texture mip level. Low saves VRAM, Ultra gives sharpest surfaces.", "Рівень деталізації текстур. Низький економить відеопам'ять, Ультра дає найчіткіші поверхні.", "Уровень детализации текстур. Низкий экономит видеопамять, Ультра даёт самые чёткие поверхности.", "Nivel de detalle de las texturas. Bajo ahorra VRAM; Ultra da las superficies más nítidas.", "Textur-Detailstufe. Niedrig spart VRAM, Ultra liefert die schärfsten Oberflächen.", "Niveau de détail des textures. Bas économise la VRAM, Ultra donne les surfaces les plus nettes.", "Poziom szczegółowości tekstur. Niski oszczędza VRAM, Ultra daje najostrzejsze powierzchnie.");
        Add7("Master post-processing toggle (bloom + grading + DOF).", "Master post-processing toggle (bloom + grading + DOF).", "Загальний перемикач постобробки (світіння + кольорокорекція + глибина різкості).", "Общий переключатель постобработки (свечение + цветокоррекция + глубина резкости).", "Interruptor general de posprocesado (resplandor + etalonaje + profundidad de campo).", "Hauptschalter für Nachbearbeitung (Bloom + Farbkorrektur + Tiefenschärfe).", "Interrupteur général de post-traitement (halo + étalonnage + profondeur de champ).", "Główny przełącznik postprocesu (poświata + korekcja barw + głębia ostrości).");
        Add7("Per-object motion blur on fast movement. Off for clarity.", "Per-object motion blur on fast movement. Off for clarity.", "Розмиття в русі для швидких об'єктів. Вимкніть для чіткості.", "Размытие в движении для быстрых объектов. Отключите для чёткости.", "Desenfoque de movimiento por objeto en movimientos rápidos. Desactívalo para más claridad.", "Bewegungsunschärfe pro Objekt bei schnellen Bewegungen. Für Klarheit ausschalten.", "Flou de mouvement par objet lors des déplacements rapides. Désactive-le pour plus de netteté.", "Rozmycie ruchu dla szybkich obiektów. Wyłącz dla wyrazistości.");
        Add7("Cinematic focus blur during cutscenes and aim.", "Cinematic focus blur during cutscenes and aim.", "Кінематографічне розмиття фокуса в кат-сценах і під час прицілювання.", "Кинематографическое размытие фокуса в катсценах и при прицеливании.", "Desenfoque cinematográfico en cinemáticas y al apuntar.", "Filmische Fokusunschärfe in Zwischensequenzen und beim Zielen.", "Flou de mise au point cinématographique pendant les cinématiques et la visée.", "Kinowe rozmycie ostrości w przerywnikach i podczas celowania.");
        Add7("Camera sensitivity multiplier. 1 = default. Raise for snappy aim.", "Camera sensitivity multiplier. 1 = default. Raise for snappy aim.", "Множник чутливості камери. 1 = за замовчуванням. Збільште для швидшого прицілювання.", "Множитель чувствительности камеры. 1 = по умолчанию. Увеличьте для более быстрого прицеливания.", "Multiplicador de sensibilidad de la cámara. 1 = predeterminado. Súbelo para apuntar más rápido.", "Multiplikator der Kameraempfindlichkeit. 1 = Standard. Erhöhen für schnelleres Zielen.", "Multiplicateur de sensibilité de la caméra. 1 = par défaut. Augmente-le pour viser plus vite.", "Mnożnik czułości kamery. 1 = domyślnie. Zwiększ, by celować szybciej.");
        Add7("Flip vertical look direction. Down on the mouse looks up.", "Flip vertical look direction. Down on the mouse looks up.", "Інвертує вертикальний огляд: рух миші вниз — погляд угору.", "Инвертирует вертикальный обзор: движение мыши вниз — взгляд вверх.", "Invierte la cámara vertical: mover el ratón hacia abajo mira hacia arriba.", "Kehrt die vertikale Blickrichtung um: Maus nach unten blickt nach oben.", "Inverse l'axe vertical : souris vers le bas, regard vers le haut.", "Odwraca pionowe rozglądanie: ruch myszy w dół — spojrzenie w górę.");
        Add7("Sticky-aim strength on gamepad. 0 = off, 1 = strong magnet.", "Sticky-aim strength on gamepad. 0 = off, 1 = strong magnet.", "Сила допомоги в прицілюванні на геймпаді. 0 = вимк., 1 = сильне притягування.", "Сила помощи в прицеливании на геймпаде. 0 = выкл., 1 = сильное притягивание.", "Intensidad de la ayuda al apuntar con mando. 0 = desactivada, 1 = imán fuerte.", "Stärke der Zielhilfe am Gamepad. 0 = aus, 1 = starker Magnet.", "Intensité de l'aide à la visée à la manette. 0 = désactivée, 1 = aimant fort.", "Siła wspomagania celowania na padzie. 0 = wył., 1 = silny magnes.");
        Add7("How large subtitle text is rendered.", "How large subtitle text is rendered.", "Розмір тексту субтитрів.", "Размер текста субтитров.", "Tamaño del texto de los subtítulos.", "Wie groß der Untertiteltext dargestellt wird.", "Taille du texte des sous-titres.", "Rozmiar tekstu napisów.");
        Add7("Replace strobing flashes with steady glows.", "Replace strobing flashes with steady glows.", "Замінює стробоскопічні спалахи на рівне світіння.", "Заменяет стробоскопические вспышки ровным свечением.", "Sustituye los destellos estroboscópicos por un brillo constante.", "Ersetzt stroboskopartige Blitze durch gleichmäßiges Leuchten.", "Remplace les flashs stroboscopiques par une lueur constante.", "Zastępuje stroboskopowe błyski równomierną poświatą.");

        Add("CREDITS_THANKS_LINE",         "To everyone who tested, played, and believed.",
            "Всім, хто тестував, грав і вірив.");
        Add("CREDITS_END_TAGLINE",         "Aethelgard remembers.",
            "Етельгард пам'ятає.");

        // === The final boss (RegionManager.FinalBoss.cs) — the lore's own names ===
        Add7("FINAL_BOSS_NAME", "The Pale King", "Блідий Король", "Бледный Король", "El Rey Pálido", "Der Bleiche König", "Le Roi Blême", "Blady Król");
        Add7("FINAL_BOSS_OBJECTIVE", "END THE ORDER", "ЗУПИНИ НАКАЗ", "ОСТАНОВИ ПРИКАЗ", "ACABA CON LA ORDEN", "BEENDE DEN BEFEHL", "METS FIN À L'ORDRE", "ZAKOŃCZ TEN ROZKAZ");

        // === Ending narration (VictoryEndingSequence) — the Pale King's fall ===
        // One text in every language; the old Slavic/Romance lines told a
        // different ending from the English one.
        Add7("ENDING_LINE_1",
            "The Pale King falls. Beneath the crown of ash, a knight of our own banner — and for one breath, he remembers his name.",
            "Блідий Король падає. Під короною з попелу — лицар нашого ж прапора, і на один подих він згадує своє ім'я.",
            "Бледный Король падает. Под короной из пепла — рыцарь нашего же знамени, и на один вздох он вспоминает своё имя.",
            "El Rey Pálido cae. Bajo la corona de ceniza, un caballero de nuestro propio estandarte, y por un instante recuerda su nombre.",
            "Der Bleiche König fällt. Unter der Krone aus Asche ein Ritter unseres eigenen Banners – und für einen Atemzug erinnert er sich an seinen Namen.",
            "Le Roi Blême tombe. Sous la couronne de cendre, un chevalier de notre propre bannière — et, le temps d'un souffle, il se souvient de son nom.",
            "Blady Król upada. Pod koroną z popiołu — rycerz naszego własnego sztandaru, i przez jeden oddech pamięta swoje imię.");
        Add7("ENDING_LINE_2",
            "With no one left to give the order, the dead lie down. The Bone Tide ebbs.",
            "Нікому більше віддавати наказ — і мертві лягають. Кістяний Приплив відступає.",
            "Некому больше отдавать приказ — и мёртвые ложатся. Костяной Прилив отступает.",
            "Sin nadie que dé la orden, los muertos se tienden. La Marea de Huesos se retira.",
            "Niemand gibt mehr den Befehl, und die Toten legen sich nieder. Die Knochenflut weicht zurück.",
            "Plus personne pour donner l'ordre : les morts se couchent. La Marée d'Os se retire.",
            "Nie ma już kto wydać rozkazu — i umarli się kładą. Kościany Przypływ cofa się.");
        Add7("ENDING_LINE_3",
            "The Watchfires burn on. Not to frighten the dead now — to guide the living home.",
            "Сторожові вогні горять і далі. Тепер не щоб лякати мертвих — щоб вести живих додому.",
            "Сторожевые огни горят и дальше. Теперь не чтобы пугать мёртвых — чтобы вести живых домой.",
            "Las Hogueras de Guardia siguen ardiendo. Ya no para asustar a los muertos, sino para guiar a los vivos a casa.",
            "Die Wachfeuer brennen weiter. Nicht mehr, um die Toten zu schrecken – sondern um die Lebenden heimzuführen.",
            "Les Feux de Garde brûlent toujours. Non plus pour effrayer les morts — mais pour guider les vivants jusque chez eux.",
            "Ognie Strażnicze płoną dalej. Już nie po to, by straszyć umarłych — lecz by prowadzić żywych do domu.");
        Add7("ENDING_LINE_FINAL",
            "You have restored Aethelgard.",
            "Ти відродив Етельгард.",
            "Ты возродил Этельгард.",
            "Has restaurado Aethelgard.",
            "Du hast Aethelgard wiederhergestellt.",
            "Tu as restauré Aethelgard.",
            "Odrodziłeś Aethelgard.");

        // === Elias's farewell — his first conversation after the ending ===
        Add7("Elias: So it is done. I watched the mist lift from the map table — province by province, all the way to the throne.",
            "Elias: So it is done. I watched the mist lift from the map table — province by province, all the way to the throne.",
            "Еліас: Отже, все скінчено. Я бачив, як туман сходить з карти — провінція за провінцією, аж до самого трону.",
            "Элиас: Значит, всё кончено. Я видел, как туман сходит с карты — провинция за провинцией, до самого трона.",
            "Elias: Así que está hecho. Vi cómo la niebla se levantaba del mapa, provincia a provincia, hasta el mismo trono.",
            "Elias: Es ist also vollbracht. Ich sah, wie sich der Nebel von der Karte hob – Provinz um Provinz, bis hin zum Thron.",
            "Elias : C'est donc fini. J'ai vu la brume se lever de la carte, province après province, jusqu'au trône.",
            "Elias: Więc to koniec. Patrzyłem, jak mgła schodzi z mapy — prowincja po prowincji, aż do samego tronu.");
        Add7("Elias: I drew these borders once, for a king who is gone. I think I will draw them again. For whoever comes after us.",
            "Elias: I drew these borders once, for a king who is gone. I think I will draw them again. For whoever comes after us.",
            "Еліас: Колись я накреслив ці кордони для короля, якого вже нема. Думаю, накреслю їх знову. Для тих, хто прийде після нас.",
            "Элиас: Когда-то я начертил эти границы для короля, которого больше нет. Думаю, начерчу их снова. Для тех, кто придёт после нас.",
            "Elias: Una vez tracé estas fronteras para un rey que ya no está. Creo que volveré a trazarlas. Para quienes vengan después de nosotros.",
            "Elias: Einst zog ich diese Grenzen für einen König, den es nicht mehr gibt. Ich glaube, ich ziehe sie noch einmal. Für die, die nach uns kommen.",
            "Elias : J'ai tracé ces frontières autrefois, pour un roi qui n'est plus. Je crois que je vais les tracer à nouveau. Pour ceux qui viendront après nous.",
            "Elias: Kiedyś wykreśliłem te granice dla króla, którego już nie ma. Chyba wykreślę je znowu. Dla tych, którzy przyjdą po nas.");
        Add7("Elias: There is still land out there that has not heard the news. Take your time with it. It is ours now.",
            "Elias: There is still land out there that has not heard the news. Take your time with it. It is ours now.",
            "Еліас: Десь там ще є земля, до якої новина не дійшла. Не поспішай. Тепер вона наша.",
            "Элиас: Где-то там ещё есть земля, до которой весть не дошла. Не спеши. Теперь она наша.",
            "Elias: Aún queda tierra ahí fuera a la que no han llegado las noticias. Tómate tu tiempo. Ahora es nuestra.",
            "Elias: Da draußen gibt es noch Land, das die Nachricht nicht erreicht hat. Lass dir Zeit. Es gehört jetzt uns.",
            "Elias : Il reste là-bas des terres où la nouvelle n'est pas encore arrivée. Prends ton temps. Elles sont à nous, désormais.",
            "Elias: Gdzieś tam jest jeszcze ziemia, do której wieść nie dotarła. Nie spiesz się. Teraz jest nasza.");
        Add7("Elias: Every province on my map is ours. I never thought I would live to ink that.",
            "Elias: Every province on my map is ours. I never thought I would live to ink that.",
            "Еліас: Кожна провінція на моїй карті — наша. Не думав, що доживу, щоб це записати.",
            "Элиас: Каждая провинция на моей карте — наша. Не думал, что доживу до того, чтобы это записать.",
            "Elias: Cada provincia de mi mapa es nuestra. Nunca creí que viviría para escribirlo.",
            "Elias: Jede Provinz auf meiner Karte gehört uns. Ich hätte nie gedacht, dass ich das noch eintragen darf.",
            "Elias : Chaque province de ma carte est à nous. Je n'aurais jamais cru vivre assez longtemps pour l'écrire.",
            "Elias: Każda prowincja na mojej mapie jest nasza. Nie sądziłem, że dożyję chwili, by to zapisać.");

        // === Elias before the Throne Room (Elias_Lore5) ===
        Add7("Elias: The Gates of Ruin have fallen. Nothing stands between you and the Throne Room now.",
            "Elias: The Gates of Ruin have fallen. Nothing stands between you and the Throne Room now.",
            "Еліас: Ворота Руїни впали. Тепер між тобою і Тронною залою нічого немає.",
            "Элиас: Врата Разрухи пали. Теперь между тобой и Тронным залом ничего нет.",
            "Elias: Las Puertas de la Ruina han caído. Ya nada se interpone entre tú y la Sala del Trono.",
            "Elias: Die Tore des Ruins sind gefallen. Nichts steht mehr zwischen dir und dem Thronsaal.",
            "Elias : Les Portes de la Ruine sont tombées. Plus rien ne se dresse entre toi et la Salle du Trône.",
            "Elias: Bramy Ruiny upadły. Nic już nie stoi między tobą a Salą Tronową.");
        Add7("Elias: The Pale King was one of ours once. A knight of our own banner — I marked his post on my maps myself.",
            "Elias: The Pale King was one of ours once. A knight of our own banner — I marked his post on my maps myself.",
            "Еліас: Блідий Король колись був одним із нас. Лицар нашого ж прапора — я сам позначав його пост на своїх мапах.",
            "Элиас: Бледный Король когда-то был одним из нас. Рыцарь нашего же знамени — я сам отмечал его пост на своих картах.",
            "Elias: El Rey Pálido fue uno de los nuestros. Un caballero de nuestro propio estandarte; yo mismo marqué su puesto en mis mapas.",
            "Elias: Der Bleiche König war einst einer von uns. Ein Ritter unseres eigenen Banners – ich habe seinen Posten selbst auf meinen Karten eingezeichnet.",
            "Elias : Le Roi Blême était des nôtres, autrefois. Un chevalier de notre propre bannière — j'ai moi-même marqué son poste sur mes cartes.",
            "Elias: Blady Król był kiedyś jednym z nas. Rycerz naszego własnego sztandaru — sam zaznaczałem jego posterunek na swoich mapach.");
        Add7("Elias: If anything of that man is left under the crown, he will remember. Do not let it stay your hand. End the order.",
            "Elias: If anything of that man is left under the crown, he will remember. Do not let it stay your hand. End the order.",
            "Еліас: Якщо під короною лишилося щось від того чоловіка, він згадає. Не дай цьому спинити твою руку. Зупини наказ.",
            "Элиас: Если под короной осталось хоть что-то от того человека, он вспомнит. Не дай этому остановить твою руку. Останови приказ.",
            "Elias: Si queda algo de aquel hombre bajo la corona, recordará. No dejes que eso detenga tu mano. Acaba con la orden.",
            "Elias: Wenn unter der Krone noch etwas von jenem Mann übrig ist, wird er sich erinnern. Lass dir davon nicht die Hand aufhalten. Beende den Befehl.",
            "Elias : S'il reste quelque chose de cet homme sous la couronne, il se souviendra. Ne laisse pas cela retenir ta main. Mets fin à l'ordre.",
            "Elias: Jeśli pod koroną zostało coś z tamtego człowieka, przypomni sobie. Nie pozwól, by to powstrzymało twoją rękę. Zakończ ten rozkaz.");

        // === Eternal Return (New Game+) — main menu button and its confirm ===
        // {0} cycle numeral, {1} enemy bonus in percent (button); body: {0} percent, {1} cycle.
        Add7("NG_BUTTON", "ETERNAL RETURN", "ВІЧНЕ ПОВЕРНЕННЯ", "ВЕЧНОЕ ВОЗВРАЩЕНИЕ", "ETERNO RETORNO", "EWIGE WIEDERKEHR", "ÉTERNEL RETOUR", "WIECZNY POWRÓT");
        Add7("NG_BUTTON_SUB", "NEW GAME+ · CYCLE {0} · ENEMIES +{1}%", "НОВА ГРА+ · КОЛО {0} · ВОРОГИ +{1}%", "НОВАЯ ИГРА+ · КРУГ {0} · ВРАГИ +{1}%",
             "NUEVA PARTIDA+ · CICLO {0} · ENEMIGOS +{1}%", "NEUES SPIEL+ · ZYKLUS {0} · FEINDE +{1} %", "NOUVELLE PARTIE+ · CYCLE {0} · ENNEMIS +{1} %", "NOWA GRA+ · KRĄG {0} · WROGOWIE +{1}%");
        Add7("NG_CONFIRM_BODY",
            "Aethelgard falls into darkness again — and this time the dead are stronger:\n<b>+{0}% enemy health and damage</b> (cycle {1}).",
            "Етельгард знову падає в темряву — і цього разу мертві сильніші:\n<b>+{0}% здоров'я і шкоди ворогів</b> (коло {1}).",
            "Этельгард снова погружается во тьму — и на этот раз мёртвые сильнее:\n<b>+{0}% к здоровью и урону врагов</b> (круг {1}).",
            "Aethelgard vuelve a caer en la oscuridad, y esta vez los muertos son más fuertes:\n<b>+{0}% de salud y daño enemigos</b> (ciclo {1}).",
            "Aethelgard versinkt erneut in Dunkelheit – und diesmal sind die Toten stärker:\n<b>+{0} % Leben und Schaden der Feinde</b> (Zyklus {1}).",
            "Aethelgard sombre à nouveau dans les ténèbres — et cette fois, les morts sont plus forts :\n<b>+{0} % de vie et de dégâts ennemis</b> (cycle {1}).",
            "Aethelgard znów pogrąża się w ciemności — a tym razem umarli są silniejsi:\n<b>+{0}% zdrowia i obrażeń wrogów</b> (krąg {1}).");
        Add7("NG_KEEPS", "STAYS WITH YOU", "З ТОБОЮ ЛИШАЄТЬСЯ", "ОСТАЁТСЯ С ТОБОЙ", "SE QUEDA CONTIGO", "BLEIBT BEI DIR", "RESTE AVEC TOI", "ZOSTAJE Z TOBĄ");
        Add7("NG_KEEPS_LIST",
            "Gear and its upgrades\nSettings\nAchievements",
            "Спорядження і його покращення\nНалаштування\nДосягнення",
            "Снаряжение и его улучшения\nНастройки\nДостижения",
            "El equipo y sus mejoras\nLos ajustes\nLos logros",
            "Ausrüstung und ihre Verbesserungen\nEinstellungen\nErfolge",
            "L'équipement et ses améliorations\nLes paramètres\nLes succès",
            "Ekwipunek i jego ulepszenia\nUstawienia\nOsiągnięcia");
        Add7("NG_RESETS", "STARTS OVER", "ПОЧИНАЄТЬСЯ ЗАНОВО", "НАЧИНАЕТСЯ ЗАНОВО", "EMPIEZA DE NUEVO", "BEGINNT VON VORN", "RECOMMENCE À ZÉRO", "ZACZYNA SIĘ OD NOWA");
        Add7("NG_RESETS_LIST",
            "The camp and its buildings\nAll 24 regions\nMercenaries and diamonds",
            "Табір і його будівлі\nУсі 24 регіони\nНайманці й діаманти",
            "Лагерь и его постройки\nВсе 24 региона\nНаёмники и алмазы",
            "El campamento y sus edificios\nLas 24 regiones\nMercenarios y diamantes",
            "Das Lager und seine Gebäude\nAlle 24 Regionen\nSöldner und Diamanten",
            "Le camp et ses bâtiments\nLes 24 régions\nMercenaires et diamants",
            "Obóz i jego budynki\nWszystkie 24 regiony\nNajemnicy i diamenty");
        Add7("NG_CONFIRM_YES", "BEGIN CYCLE {0}", "ПОЧАТИ КОЛО {0}", "НАЧАТЬ КРУГ {0}", "EMPEZAR CICLO {0}", "ZYKLUS {0} BEGINNEN", "COMMENCER LE CYCLE {0}", "ROZPOCZNIJ KRĄG {0}");

        // === Mission element status tag ===
        Add("MISSION_DONE_TAG", "DONE", "ЗРОБЛЕНО");

        // === Region UI misc ===
        Add("REGION_UNKNOWN_LABEL", "???", "???");

        // === Mercenary unit names (ScriptableObject displayName defaults) ===
        AddSelf("Militia", "Ополчення");
        AddSelf("Ranger",  "Слідопит");
        AddSelf("Knight",  "Лицар");
        // Common merc SO flavour lines. If your unit data uses different
        // English text, extend the table with the same AddSelf pattern.
        AddSelf("Cheap conscripts armed with pitchforks.",
                "Дешеві ополченці, озброєні вилами.");
        AddSelf("Skirmishers who peel back enemy lines.",
                "Стрільці, що розривають ворожі лави.");
        AddSelf("Armored elites — few in number, huge in impact.",
                "Броньована еліта — небагато числом, але грізні у бою.");

        // === Combat prompts ===
        AddSelf("[F] EXECUTE", "[F] ДОБИТИ");

        // === Chest haul ===
        Add("BARROW_NO_ARMOUR_TITLE", "THE BARROW WAS PLUNDERED", "КУРГАН УЖЕ РОЗГРАБОВАНО");
        Add("BARROW_NO_ARMOUR_BODY",
            "No armour left in it. You take the coin instead: {0} diamonds.",
            "Броні в ньому не лишилось. Береш монету: {0} алмазів.");
        Add("HAUL_BACKPACK_FULL_TITLE", "BACKPACK FULL", "РЮКЗАК ПОВНИЙ");
        Add("HAUL_BACKPACK_FULL_BODY",
            "The chest had supplies. You have nowhere to put them.",
            "У скрині були припаси. Тобі нема куди їх покласти.");

        // === Elias dialogue: the helmet and war-chest beats ===
        // CampNPC_Elias passes each spoken line straight to Tr(), so the
        // English sentence IS the key. Most of his script was registered when
        // it was written; these five arrived with the helmet-upgrade and
        // barracks steps and never were, so they showed in English whatever
        // language the game was set to — Tr returns an unknown key unchanged.
        AddSelf("Elias: Before you go. You are planning to walk into that province bare-headed, and I would rather not bury you.",
                "Еліас: Стривай. Ти зібрався йти в ту провінцію з непокритою головою, а мені не хочеться тебе ховати.");
        AddSelf("Elias: The smith at the market will temper what you already carry. It costs less than you think and it holds between runs.",
                "Еліас: Коваль на ринку загартує те, що вже маєш. Це дешевше, ніж здається, і зберігається між вилазками.");
        AddSelf("Elias: One province back. That changes what we can attempt next.",
                "Еліас: Одна провінція повернена. Це змінює те, за що ми можемо взятися далі.");
        AddSelf("Elias: The Whispering Thicket is next on my charts, and it is no place to walk into alone.",
                "Еліас: Наступний на моїх картах — Шепітливий Гущавник, і туди не ходять самотою.");
        AddSelf("Elias: So don't. Raise the barracks, put coin in willing hands, and send them in your stead.",
                "Еліас: То й не ходи. Зведи казарми, поклади монету в охочі руки — і пошли їх замість себе.");

        // === Camp onboarding guide (CampGuideDirector.promptKey) ===
        Add("GUIDE_TALK_ELIAS",         "Talk to Elias",                        "Поговори з Еліасом");
        Add("GUIDE_BUILD_LODGE",        "Upgrade the Scout's Lodge",            "Прокачай Хатину Розвідника");
        Add("GUIDE_USE_MAP_TABLE",      "Open the Map Table (press E)",          "Відкрий Мапу (натисни E)");
        Add("GUIDE_CONQUER_FIRST",      "Conquer your first region",            "Захопи свій перший регіон");
        Add("GUIDE_BUILD_BARRACKS",     "Build the Barracks",                   "Побудуй Казарми");
        Add("GUIDE_HIRE_MERCS",         "Hire a mercenary at the Barracks",     "Найми найманця в Казармах");
        Add("GUIDE_SEND_ARMY",          "Send an army to an auto-battle region", "Пошли армію в регіон авто-битви");
        Add("GUIDE_TALK_ELIAS_AGAIN",   "Return to Elias — he has news",         "Повернися до Еліаса — у нього новини");

        // === Exploration =================================================
        // {0} = how many guardians are still standing.
        Add7("RELIQUARY_SEALED",
             "Sealed — {0} guardian(s) remain",
             "Запечатано — лишилось вартових: {0}",
             "Запечатано — осталось стражей: {0}",
             "Sellado — quedan {0} guardián(es)",
             "Versiegelt — {0} Wächter übrig",
             "Scellé — {0} gardien(s) restant(s)",
             "Zapieczętowane — pozostało strażników: {0}");

        Add7("RELIQUARY_PROMPT",
             "[E] Open",
             "[E] Відкрити",
             "[E] Открыть",
             "[E] Abrir",
             "[E] Öffnen",
             "[E] Ouvrir",
             "[E] Otwórz");

        // {0} = how many seconds the vigil will last. Said UP FRONT, because a
        // twenty-six second siege sprung on a player at low health is not a
        // challenge, it is an ambush by the UI.
        Add7("RELIQUARY_LIGHT",
             "[E] Light the seal — hold this ground for {0}s",
             "[E] Запалити печатку — втримай позицію {0} с",
             "[E] Зажечь печать — удержи позицию {0} с",
             "[E] Encender el sello: aguanta {0} s",
             "[E] Siegel entzünden — halte {0} s stand",
             "[E] Allumer le sceau — tiens {0} s",
             "[E] Zapal pieczęć — utrzymaj {0} s");

        // {0} = seconds left.
        Add7("RELIQUARY_VIGIL",
             "Hold the ground — {0}s",
             "Тримай позицію — {0} с",
             "Держи позицию — {0} с",
             "Aguanta la posición — {0} s",
             "Halte die Stellung — {0} s",
             "Tiens la position — {0} s",
             "Utrzymaj pozycję — {0} s");

        Add7("RELIQUARY_VIGIL_LOST",
             "You have left the ground — the seal is waiting",
             "Ти покинув позицію — печатка чекає",
             "Ты покинул позицию — печать ждёт",
             "Has abandonado la posición: el sello espera",
             "Du hast die Stellung verlassen — das Siegel wartet",
             "Tu as quitté la position — le sceau attend",
             "Opuściłeś pozycję — pieczęć czeka");

        Add7("RELIQUARY_OPENING",
             "Breaking the seal — hold your ground",
             "Ламаєш печатку — тримай позицію",
             "Ломаешь печать — держи позицию",
             "Rompiendo el sello: mantén la posición",
             "Siegel bricht — halte die Stellung",
             "Le sceau cède — tiens la position",
             "Łamiesz pieczęć — utrzymaj pozycję");

        Add7("RELIQUARY_HOLD",
             "The seal is closing again",
             "Печатка знову стягується",
             "Печать снова смыкается",
             "El sello vuelve a cerrarse",
             "Das Siegel schließt sich wieder",
             "Le sceau se referme",
             "Pieczęć znów się zamyka");

        // Subtitle under the big centred reward icon.
        // {0} = rarity, {1} = armour slot, {2} = its power rating.
        Add7("REVEAL_ARMOUR_SUB",
             "{0} · {1} · Power {2}",
             "{0} · {1} · Сила {2}",
             "{0} · {1} · Сила {2}",
             "{0} · {1} · Poder {2}",
             "{0} · {1} · Stärke {2}",
             "{0} · {1} · Puissance {2}",
             "{0} · {1} · Moc {2}");

        Add7("RARITY_COMMON",    "Common",     "Звичайна",   "Обычная",     "Común",      "Gewöhnlich", "Commune",   "Zwykła");
        Add7("RARITY_UNCOMMON",  "Uncommon",   "Незвична",   "Необычная",   "Poco común", "Ungewöhnlich", "Peu commune", "Niezwykła");
        Add7("RARITY_RARE",      "Rare",       "Рідкісна",   "Редкая",      "Rara",       "Selten",     "Rare",      "Rzadka");
        Add7("RARITY_EPIC",      "Epic",       "Епічна",     "Эпическая",   "Épica",      "Episch",     "Épique",    "Epicka");
        Add7("RARITY_LEGENDARY", "Legendary",  "Легендарна", "Легендарная", "Legendaria", "Legendär",   "Légendaire", "Legendarna");

        // === The post-first-region mercenary arc =========================
        //
        // {0} in GUIDE_HIRE_SQUAD is MercenaryRoster.GuideSquadSize, which is
        // 3. The Slavic translations use the 2-4 plural form accordingly — if
        // that constant ever moves to 1 or past 4, these lines need revisiting,
        // which is exactly the kind of thing a plain hardcoded "3" would have
        // hidden instead of flagged.
        Add7("GUIDE_HIRE_SQUAD",
             "Hire {0} mercenaries at the Barracks",
             "Найми {0} найманців у Казармах",
             "Найми {0} наёмников в Казармах",
             "Contrata {0} mercenarios en el Cuartel",
             "Heuere {0} Söldner in der Kaserne an",
             "Engage {0} mercenaires à la Caserne",
             "Najmij {0} najemników w Koszarach");

        // {0} = diamonds granted, {1} = how many swords that buys.
        Add7("ELIAS_WARCHEST_GIVE",
             "Elias: Take these {0} diamonds. Enough for {1} good swords — send them to the Thicket and let them earn it.",
             "Еліас: Візьми ці {0} діамантів. Вистачить на {1} добрі мечі — пошли їх у Хащі, хай відпрацюють.",
             "Элиас: Возьми эти {0} алмазов. Хватит на {1} добрых меча — отправь их в Чащу, пусть отработают.",
             "Elias: Toma estos {0} diamantes. Bastan para {1} buenas espadas: mándalas a la Espesura y que se lo ganen.",
             "Elias: Nimm diese {0} Diamanten. Genug für {1} gute Klingen — schick sie ins Dickicht, sie sollen es verdienen.",
             "Elias : Prends ces {0} diamants. De quoi payer {1} bonnes lames — envoie-les dans le Fourré, qu'elles le méritent.",
             "Elias: Weź te {0} diamentów. Starczy na {1} dobre miecze — poślij je w Zagajnik, niech zapracują.");

        Add7("Elias: One province back. That changes what we can attempt next.",
             "Elias: One province back. That changes what we can attempt next.",
             "Еліас: Одна провінція повернута. Це змінює те, за що ми можемо взятися далі.",
             "Элиас: Одна провинция возвращена. Это меняет то, за что мы можем взяться дальше.",
             "Elias: Una provincia recuperada. Eso cambia lo que podemos intentar ahora.",
             "Elias: Eine Provinz zurück. Das ändert, was wir als Nächstes wagen können.",
             "Elias : Une province reprise. Cela change ce que nous pouvons tenter ensuite.",
             "Elias: Jedna prowincja odzyskana. To zmienia to, czego możemy się teraz podjąć.");

        Add7("Elias: The Whispering Thicket is next on my charts, and it is no place to walk into alone.",
             "Elias: The Whispering Thicket is next on my charts, and it is no place to walk into alone.",
             "Еліас: Наступні на моїх картах — Шепітні Хащі, і туди не ходять поодинці.",
             "Элиас: Следующая на моих картах — Шепчущая Чаща, и туда не ходят в одиночку.",
             "Elias: La Espesura Susurrante es la siguiente en mis mapas, y no es lugar para entrar solo.",
             "Elias: Als Nächstes steht das Flüsternde Dickicht auf meinen Karten — kein Ort, den man allein betritt.",
             "Elias : Le Fourré Chuchotant est le suivant sur mes cartes, et ce n'est pas un lieu où l'on entre seul.",
             "Elias: Następny na moich mapach jest Szepczący Zagajnik, a tam nie chodzi się samemu.");

        Add7("Elias: So don't. Raise the barracks, put coin in willing hands, and send them in your stead.",
             "Elias: So don't. Raise the barracks, put coin in willing hands, and send them in your stead.",
             "Еліас: То й не ходи. Постав казарми, вклади монету в охочі руки — і пошли їх замість себе.",
             "Элиас: Так и не ходи. Подними казармы, вложи монету в охотные руки — и пошли их вместо себя.",
             "Elias: Pues no vayas. Levanta el cuartel, pon monedas en manos dispuestas y mándalos en tu lugar.",
             "Elias: Dann tu es nicht. Richte die Kaserne her, gib Münzen in willige Hände und schick sie an deiner statt.",
             "Elias : Alors n'y va pas. Monte la caserne, mets des pièces dans des mains volontaires, et envoie-les à ta place.",
             "Elias: To nie chodź. Postaw koszary, włóż monety w chętne ręce i poślij ich zamiast siebie.");
        Add("GUIDE_STEP_DONE",          "Objective complete!",                   "Ціль виконано!");
        Add("GUIDE_PLATE_TITLE",        "Camp Task",                             "Завдання табору");
        Add("GUIDE_BUILD_STORAGE",      "Build the Storage Vault",               "Побудуй Схов Табору");
        Add("GUIDE_NOTICE_BOARD",       "Check the Notice Board for missions",   "Перевір Дошку Оголошень");
        Add("GUIDE_HIRE_MERC",          "Hire your first mercenary",             "Найми свого першого найманця");
        Add("GUIDE_SEND_ARMY",          "Send an army to an auto-battle region", "Пошли армію в регіон авто-битви");
        Add("GUIDE_VISIT_SHOP",         "Visit the Shop and upgrade your gear",  "Відвідай Магазин і покращ спорядження");
        Add("GUIDE_MIDGAME_REGION",     "Push deeper — conquer the Sunken Outpost", "Просувайся далі — захопи Затоплений Форпост");
        Add("GUIDE_REACH_CITY",         "March on the Citadel Outskirts",         "Виступай на Околиці Цитаделі");
        Add("GUIDE_FINAL_PUSH",         "Storm the Throne Room — end the Blight", "Штурмуй Тронну Залу — покінчи з Порчею");

        // === Graphics auto-detect (wire a button to GraphicsAutoConfig.DetectAndApply) ===
        Add("SETTINGS_AUTODETECT",        "Auto-Detect (Recommended)", "Авто-визначення (рекомендовано)");
        Add("SETTINGS_TIER_APPLIED",      "Graphics set to: {0}",      "Графіку встановлено на: {0}");
        Add("SETTINGS_TIER_LOW",          "Low",                       "Низька");
        Add("SETTINGS_TIER_MEDIUM",       "Medium",                    "Середня");
        Add("SETTINGS_TIER_HIGH",         "High",                      "Висока");
        Add("SETTINGS_TIER_ULTRA",        "Ultra",                     "Ультра");

        // === World interaction prompts (F/E keys near objects) ===
        Add("PROMPT_INSPECT_BUILDING", "[F] Inspect {0}", "[F] Огляд: {0}");
        Add("PROMPT_OPEN_MAP", "[E] Open Map", "[E] Відкрити мапу");
        Add("PROMPT_OPEN_BOARD", "Press E to Open Board", "Натисни E щоб відкрити дошку");
        Add("PROMPT_TALK_STRANGER", "[E] Talk to Stranger", "[E] Поговорити з незнайомцем");
        Add("PROMPT_PET_CAT", "[E] Pet Cat", "[E] Погладити кота");
        Add("PROMPT_EVACUATE", "Press E to Evacuate", "Натисни E щоб евакуюватися");
        Add("PROMPT_EVACUATE_OR_STOW",
            "[E] Evacuate   ·   [{0}] Stow supplies at the cart",
            "[E] Евакуація   ·   [{0}] Скласти припаси до воза");
        Add("PROMPT_STOWED", "Stowed {0} supplies — safe if you fall", "Складено {0} припасів — вони вціліють, якщо ти загинеш");
        Add("PROMPT_STOW_NOTHING", "Nothing to stow", "Нема чого складати");

        // === Chest haul reveal ===
        Add("HAUL_MEAGRE", "Picked Over", "Розграбовано");
        Add("HAUL_FAIR", "Supplies Found", "Знайдено припаси");
        Add("HAUL_RICH", "A Rich Cache", "Багатий схрон");
        Add("HAUL_HOARD", "A Hoard!", "Скарб!");

        // === Region victory screen ===
        Add("PRESS_ANY_KEY", "Press any key to continue", "Натисни будь-яку клавішу, щоб продовжити");

        // === Combat ===
        Add("PARRY", "PARRY!", "ПАРИРУВАННЯ!");

        // === Ritual of Cleansing / Altar of Fate ===
        Add("RITUAL_PROMPT", "Hold [E] to light the brazier  ({0} left)", "Утримуй [E], щоб запалити жаровню  (лишилось {0})");
        Add("RITUAL_CHANNEL", "LIGHTING THE BRAZIER", "ЗАПАЛЮЄШ ЖАРОВНЮ");
        Add("RITUAL_BROKEN", "THE FLAME GUTTERS", "ПОЛУМ'Я ЗГАСЛО");
        Add("RITUAL_LIT", "BRAZIER {0} OF {1}", "ЖАРОВНЯ {0} З {1}");
        Add("RITUAL_CLEANSED_TITLE", "THE CURSE BREAKS", "ПРОКЛЯТТЯ СПАЛО");
        Add("RITUAL_CLEANSED_BODY", "The monolith goes quiet.  +{0} diamonds", "Моноліт затих.  +{0} діамантів");
        Add("ALTAR_FATE_PROMPT", "[E] Offer {0} diamonds to the altar", "[E] Пожертвувати вівтарю {0} діамантів");
        Add("ALTAR_FATE_TOO_POOR", "The altar wants {0} diamonds", "Вівтар просить {0} діамантів");
        Add("ALTAR_FATE_MOCKERY_TITLE", "THE GODS LAUGH", "БОГИ СМІЮТЬСЯ");
        Add("ALTAR_FATE_MOCKERY_BODY", "Bones and ash. Nothing more.", "Кістки й попіл. Більше нічого.");
        Add("ALTAR_FATE_CURSE_TITLE", "TAINTED", "СКВЕРНА");
        Add("ALTAR_FATE_CURSE_BODY", "Your legs are lead for {0} seconds.", "Ноги наливаються свинцем на {0} с.");
        Add("ALTAR_FATE_AMBUSH_TITLE", "A TRAP", "ПАСТКА");
        Add("ALTAR_FATE_AMBUSH_BODY", "Something was waiting inside the stone.", "Щось чекало всередині каменю.");
        Add("ALTAR_FATE_ALMS_TITLE", "ALMS", "МИЛОСТИНЯ");
        Add("ALTAR_FATE_ALMS_BODY", "Half of it comes back.  +{0}", "Половина повертається.  +{0}");
        Add("ALTAR_FATE_GIFT_TITLE", "GIFT OF THE ANCIENTS", "ДАР ДРЕВНІХ");
        Add("ALTAR_FATE_GIFT_BODY", "Choose a power.", "Обери силу.");
        Add("ALTAR_FATE_WRATH_TITLE", "WRATH OF THE KING", "ГНІВ КОРОЛЯ");
        Add("ALTAR_FATE_WRATH_BODY", "Double damage for {0} seconds.", "Подвійний урон на {0} с.");
        Add("ALTAR_FATE_MAGNET_TITLE", "ANOMALY", "АНОМАЛІЯ");
        Add("ALTAR_FATE_MAGNET_BODY", "The whole region comes to you.", "Увесь регіон летить до тебе.");
        Add("PUNISH", "PUNISH!", "ПОКАРАННЯ!");
        Add("BACKSTAB", "BACKSTAB!", "УДАР У СПИНУ!");

        // === The guided first upgrade ===
        Add("ELIAS_HELMET_GIVE",
            "Elias: {0} diamonds. Have the smith temper your helmet before you ride out — it is cheap, and it stays with you.",
            "Еліас: {0} діамантів. Хай коваль загартує твій шолом, перш ніж ти вирушиш — це дешево, і воно лишається з тобою.");
        Add("GUIDE_TALK_ELIAS_HELMET", "Speak to Elias before you ride out", "Поговори з Еліасом перед виступом");
        Add("GUIDE_UPGRADE_HELMET", "Upgrade a helmet at the shop", "Покращ шолом у магазині");

        Add("STEP_HELMET_CATEGORY_TITLE", "Helmets", "Шоломи");
        Add("STEP_HELMET_CATEGORY_BODY",
            "Gear is sorted by slot. Open the helmets.",
            "Спорядження поділене за слотами. Відкрий шоломи.");
        Add("STEP_HELMET_PICK_TITLE", "Choose a helmet", "Обери шолом");
        Add("STEP_HELMET_PICK_BODY",
            "Pick one to see its stats. Anything you already own can be tempered.",
            "Обери будь-який, щоб побачити характеристики. Усе, чим ти вже володієш, можна загартувати.");
        Add("STEP_HELMET_BUY_TITLE", "Temper it", "Загартуй його");
        Add("STEP_HELMET_BUY_BODY",
            "Each level costs diamonds and raises armour for good — it carries between runs.",
            "Кожен рівень коштує діамантів і піднімає броню назавжди — вона переходить між забігами.");
        Add("STEP_HELMET_DONE_TITLE", "Done", "Готово");
        Add("STEP_HELMET_DONE_BODY",
            "That armour is yours for every run from now on. Head back to camp when you are ready.",
            "Ця броня тепер твоя в кожному забігу. Повертайся до табору, коли будеш готовий.");
        Add("PROMPT_MOUNT_HORSE", "[E] Mount Horse & Escape", "[E] Осідлати коня і втекти");
        Add("PROMPT_UPGRADE_ELIAS_FIRST",
            "<color=#FF4444>Upgrade Elias's Lodge first!</color>",
            "<color=#FF4444>Спершу покращ Хатину Еліаса!</color>");

        // === Building upgrade toast ===
        Add("TOAST_BUILDING_UPGRADED", "{0} UPGRADED!", "{0} ПОЛІПШЕНО!");

        // === Camp building CampBuilding.cs hardcoded texts ===
        Add("CB_UNBUILT_LABEL", "(Unbuilt)", "(Ще не збудовано)");
        Add("CB_LEVEL_LABEL", "(Level {0})", "(Рівень {0})");
        Add("CB_MAX_LEVEL", "Max Level Reached", "Досягнуто максимального рівня");
        Add("CB_PRODUCTION_LABEL", "Production", "Виробництво");
        Add("CB_FEATURE_LABEL", "Feature", "Особливість");
        Add("CB_BUILD_TIME", "Build Time: {0}s", "Час: {0} с");
        Add("CB_UPGRADE_TIME", "Upgrade Time: {0}s", "Час поліпшення: {0} с");

        // === MapPanelUI ===
        Add("MAP_CONFIRM_UPGRADE", "<color=#FFD700>CONFIRM</color>", "<color=#FFD700>ПІДТВЕРДИТИ</color>");

        // === LoreCodex ===
        Add("LORE_EMPTY_TITLE", "—", "—");

        // === Tutorial hints ===
        Add("TUTORIAL_TIP_DEFAULT", "TIP", "ПОРАДА");
        // NPC talk prompts
        Add("PROMPT_TALK_ELIAS", "[E] Talk to Elias", "[E] Поговорити з Еліасом");
        Add("PROMPT_ENTER_SHOP", "Press E to Enter Shop", "Натисни E щоб зайти в крамницю");

        // Hint titles + bodies (extend with Add7 for RU/ES/DE/FR/PL)
        Add("ARMOR SLOTS", "ARMOR SLOTS", "СЛОТИ БРОНІ");
        Add("Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
            "Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
            "Шість слотів: голова, груди, руки, пояс, ноги, ступні. Ранги можна змішувати — Сила рахує кожен вдягнений предмет.");
        Add("MELEE", "MELEE", "БЛИЖНІЙ БІЙ");
        Add("Hold <b>LMB</b> to chain swings.", "Hold <b>LMB</b> to chain swings.", "Тримай <b>ЛКМ</b> для серії ударів.");
        Add("BUILD", "BUILD", "БУДІВНИЦТВО");
        Add("CAMP HUB", "CAMP HUB", "ТАБІР");
        Add("Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
            "Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
            "Твій безпечний хаб. Підійди до слота будівлі й натисни <b>F</b> для огляду чи будівництва. Місії обирай на Дошці оголошень.");
        Add("INCOMING ATTACK", "INCOMING ATTACK", "АТАКА");
        Add("CLEARED REGION", "CLEARED REGION", "ЗАЧИЩЕНИЙ РЕГІОН");
        Add("This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
            "This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
            "Цей регіон уже очищено — тотеми мовчать. Лишились малі патрулі для фарму, але без хвиль босів.");
        Add("DIAMONDS", "DIAMONDS", "ДІАМАНТИ");
        Add("Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
            "Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
            "Діаманти — постійна валюта. <b>Винеси їх живим</b> — вони витрачаються в Магазині на зброю, броню та мета-покращення.");
        Add("ENCOUNTER CLEARED", "ENCOUNTER CLEARED", "ГРУПУ ЗАЧИЩЕНО");
        // RegionTotem.cs sets this as the level objective when the pre-gate
        // ambush triggers. It had no entry at all, so every locale rendered the
        // raw English key.
        Add7("CLEAR THE AMBUSH!", "CLEAR THE AMBUSH!", "ВІДБИЙ ЗАСІДКУ!", "ОТБЕЙ ЗАСАДУ!",
             "¡REPELE LA EMBOSCADA!", "SCHLAG DEN HINTERHALT ZURÜCK!", "REPOUSSE L'EMBUSCADE !", "ODEPRZYJ ZASADZKĘ!");
        Add("Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
            "Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
            "Знищення цілого патруля чи табору дає бонусну купу здобичі. Полюй на сутички між тотемами, щоб накопичувати XP і діаманти.");
        Add("BLACKSMITH'S FORGE", "BLACKSMITH'S FORGE", "КУЗНЯ КОВАЛЯ");
        Add("Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
            "Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
            "Кожен рівень Кузні підіймає <b>шкоду зброї</b> в місії: +2% / +5% / +8% / +11% / +15%. Додається поверх характеристик зброї.");
        Add("GRENADE", "GRENADE", "ГРАНАТА");
        Add("HUNTER'S CABIN", "HUNTER'S CABIN", "ХАТИНА МИСЛИВЦЯ");
        Add("Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
            "Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
            "Виробляє <b>ЇЖУ</b> щохвилини. Їжа — найрідкісніший базовий ресурс; прокачай Хатину перед будівлями вищих рівнів.");
        Add("LEVEL UP", "LEVEL UP", "НОВИЙ РІВЕНЬ");
        Add("LUMBERJACK'S HUT", "LUMBERJACK'S HUT", "ХАТА ЛІСОРУБА");
        Add("Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
            "Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
            "Виробляє <b>КОЛОДИ</b> щохвилини, що зберігаються у Сховищі. Дерево — найдешевший ресурс, але його потребує все.");
        Add("WORLD MAP", "WORLD MAP", "МАПА СВІТУ");
        Add("MOVEMENT", "MOVEMENT", "РУХ");
        Add("PASSIVE INCOME", "PASSIVE INCOME", "ПАСИВНИЙ ДОХІД");
        Add("Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.",
            "Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.",
            "Будівлі виробляють ресурси, поки ти в місіях або поза табором. Поточну швидкість дивись у панелі.");
        Add("PERFECT DODGE", "PERFECT DODGE", "ІДЕАЛЬНИЙ УХИЛ");
        Add("POWER SCORE", "POWER SCORE", "РЕЙТИНГ СИЛИ");
        Add("Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.",
            "Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.",
            "Сила = твоя зброя + броня + мета. Регіони показують Рекомендовану Силу. Нижче неї: вороги б'ють сильніше. Вище: легше, але менше XP.");
        Add("DEFEND THE TOTEM", "DEFEND THE TOTEM", "ЗАХИСТИ ТОТЕМ");
        Add("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.",
            "Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.",
            "Активація тотема викликає хвилю. Знищ <b>кожного</b> ворога, щоб очистити його. Хвилю не можна пропустити.");
        Add("OBJECTIVE BEACON", "OBJECTIVE BEACON", "МАЯК ЦІЛІ");
        Add("The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.",
            "The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.",
            "Високий червоний стовп позначає наступний заражений тотем — його видно з усього регіону. Біжи до нього.");

        // === Region names + lore (24 regions) ===
        Add("Old Lumberyard", "Old Lumberyard", "Стара лісопилка");
        Add("An abandoned camp where woodcutters once thrived. Now, only restless bones remain among the logs.",
            "An abandoned camp where woodcutters once thrived. Now, only restless bones remain among the logs.",
            "Покинутий табір лісорубів. Тепер серед колод лишились самі неспокійні кістки.");
        Add("Whispering Thicket", "Whispering Thicket", "Шепітні Хащі");
        Add("The trees here absorb the moonlight, making it dangerously dark. Beware of ambushes.",
            "The trees here absorb the moonlight, making it dangerously dark. Beware of ambushes.",
            "Дерева тут поглинають місячне світло — небезпечно темно. Стережись засідок.");
        Add("Bandit's Crossing", "Bandit's Crossing", "Розбійницьке перепуття");
        Add("A broken bridge heavily guarded by corrupted scavengers. A great source of basic materials.",
            "A broken bridge heavily guarded by corrupted scavengers. A great source of basic materials.",
            "Зламаний міст під охороною осквернених стерв'ятників. Гарне джерело базових матеріалів.");
        Add("Forgotten Shrine", "Forgotten Shrine", "Забутий храм");
        Add("An overgrown statue of a nameless god. The enemies here are slightly more aggressive.",
            "An overgrown statue of a nameless god. The enemies here are slightly more aggressive.",
            "Заросла статуя безіменного бога. Вороги тут трохи агресивніші.");
        Add("Mossy Foothills", "Mossy Foothills", "Мохові передгір'я");
        Add("The forest begins to thin out, revealing rocky terrain. Stone is easier to find here.",
            "The forest begins to thin out, revealing rocky terrain. Stone is easier to find here.",
            "Ліс рідшає, відкриваючи скелястий рельєф. Тут легше знайти камінь.");
        Add("Ruined Tollkeep", "Ruined Tollkeep", "Зруйнована митниця");
        Add("The border between the forest and the old kingdom. Heavily defended by skeleton guards.",
            "The border between the forest and the old kingdom. Heavily defended by skeleton guards.",
            "Кордон між лісом і старим королівством. Пильно охороняється скелетами.");
        Add("Stonefall Quarry", "Stonefall Quarry", "Каменепадний кар'єр");
        Add("Deep pits where slaves once mined stone. The undead miners still blindly swing their pickaxes.",
            "Deep pits where slaves once mined stone. The undead miners still blindly swing their pickaxes.",
            "Глибокі ями, де раби колись добували камінь. Мертві шахтарі досі сліпо махають кирками.");
        Add("Sunken Outpost", "Sunken Outpost", "Затоплений форпост");
        Add("A flooded military camp. Movement is slightly impaired, and enemies hit harder.",
            "A flooded military camp. Movement is slightly impaired, and enemies hit harder.",
            "Затоплений військовий табір. Рухи трохи скуті, вороги б'ють сильніше.");
        Add("Howling Valley", "Howling Valley", "Долина виття");
        Add("The wind through this canyon sounds like screaming. The cursed souls here are relentless.",
            "The wind through this canyon sounds like screaming. The cursed souls here are relentless.",
            "Вітер у каньйоні звучить як крик. Прокляті душі тут невтомні.");
        Add("The Ashen Woods", "The Ashen Woods", "Попелясті ліси");
        Add("A forest burned down by dragon fire centuries ago. Resources are scarce but valuable.",
            "A forest burned down by dragon fire centuries ago. Resources are scarce but valuable.",
            "Ліс, спалений драконовим вогнем сторіччя тому. Ресурсів мало — але цінних.");
        Add("Ironpeak Pass", "Ironpeak Pass", "Залізовершинний перевал");
        Add("A dangerous mountain road. You'll need decent armor and a sharp blade to survive the swarm.",
            "A dangerous mountain road. You'll need decent armor and a sharp blade to survive the swarm.",
            "Небезпечний гірський шлях. Потрібна пристойна броня і гострий клинок щоб пережити рій.");
        Add("Deadman's Gorge", "Deadman's Gorge", "Ущелина мерця");
        Add("A massive graveyard of fallen knights. Their rusted armor makes them tougher to kill.",
            "A massive graveyard of fallen knights. Their rusted armor makes them tougher to kill.",
            "Величезний цвинтар полеглих лицарів. Іржава броня робить їх живучішими.");
        Add("Smuggler's Cove", "Smuggler's Cove", "Бухта контрабандистів");
        Add("Hidden caches of stolen goods remain here, guarded by the ghosts of greedy mercenaries.",
            "Hidden caches of stolen goods remain here, guarded by the ghosts of greedy mercenaries.",
            "Тут лишились сховки крадених товарів під охороною привидів жадібних найманців.");
        Add("Cursed Swampland", "Cursed Swampland", "Прокляті болота");
        Add("Toxic fog blankets the ground. You must move fast, strike hard, and leave quickly.",
            "Toxic fog blankets the ground. You must move fast, strike hard, and leave quickly.",
            "Отруйний туман вкриває землю. Рухайся швидко, бий сильно, виходь швидко.");
        Add("Bloodstone Mines", "Bloodstone Mines", "Копальні кривавого каменю");
        Add("The crystals here glow with dark energy. The enemies are highly mutated and resilient.",
            "The crystals here glow with dark energy. The enemies are highly mutated and resilient.",
            "Кристали тут світяться темною енергією. Вороги дуже мутовані й живучі.");
        Add("Withered Hills", "Withered Hills", "Зів'ялі Пагорби");
        Add("Wind-stripped hills on the edge of the north, the last autumn before the snow. The dead here guard rich stores.",
            "Wind-stripped hills on the edge of the north, the last autumn before the snow. The dead here guard rich stores.",
            "Обдуті вітром пагорби на краю півночі — остання осінь перед снігом. Мертві тут стережуть багаті запаси.");
        Add("Warlord's Camp", "Warlord's Camp", "Табір воєводи");
        Add("The staging ground for the undead army. Huge swarms of enemies will test your crowd control.",
            "The staging ground for the undead army. Huge swarms of enemies will test your crowd control.",
            "Плацдарм армії мертвих. Величезні рої ворогів випробують твоє вміння стримувати натовп.");
        Add("Shattered Bridge", "Shattered Bridge", "Розтрощений міст");
        Add("The only way to the Dark Citadel. The defense here is brutal. Don't go without upgrading your forge.",
            "The only way to the Dark Citadel. The defense here is brutal. Don't go without upgrading your forge.",
            "Єдиний шлях до Темної Цитаделі. Оборона тут жорстока. Не йди без поліпшення кузні.");
        Add("Obsidian Crags", "Obsidian Crags", "Обсидіанові скелі");
        Add("Sharp volcanic rocks tear at your boots. The undead here are infused with molten magic.",
            "Sharp volcanic rocks tear at your boots. The undead here are infused with molten magic.",
            "Гострі вулканічні скелі рвуть чоботи. Мертві тут насичені розплавленою магією.");
        Add("The Poisoned Vein", "The Poisoned Vein", "Отруєна жила");
        Add("The water supply for the citadel. It is completely corrupted. A grim and difficult battleground.",
            "The water supply for the citadel. It is completely corrupted. A grim and difficult battleground.",
            "Водопостачання цитаделі. Повністю зіпсуте. Похмуре й важке поле бою.");
        Add("Abyssal Descent", "Abyssal Descent", "Спуск у безодню");
        Add("A dark staircase leading into the depths of the earth. Claustrophobic combat awaits.",
            "A dark staircase leading into the depths of the earth. Claustrophobic combat awaits.",
            "Темні сходи вглиб землі. Чекає клаустрофобний бій.");
        Add("Citadel Outskirts", "Citadel Outskirts", "Околиці цитаделі");
        Add("The inner walls of the fortress. Elite guards patrol these ruins relentlessly.",
            "The inner walls of the fortress. Elite guards patrol these ruins relentlessly.",
            "Внутрішні стіни фортеці. Елітна варта невпинно патрулює руїни.");
        Add("Gates of Ruin", "Gates of Ruin", "Ворота Руїни");
        Add("The final barrier. Only the strongest heroes with the sharpest blades stand a chance here.",
            "The final barrier. Only the strongest heroes with the sharpest blades stand a chance here.",
            "Останній бар'єр. Тільки найсильніші герої з найгострішими клинками мають шанс тут.");
        Add("The Throne Room", "The Throne Room", "Тронна зала");
        Add("The heart of the curse. Survival is a miracle. The rewards, however, are legendary.",
            "The heart of the curse. Survival is a miracle. The rewards, however, are legendary.",
            "Серце прокляття. Вижити — це диво. Але нагороди — легендарні.");

        // === Mission Paper ===
        Add("MISSION_TARGET_LABEL", "Target: {0}", "Ціль: {0}");
        Add("MISSION_REWARDS_LABEL", "Rewards:", "Нагороди:");
        Add("MISSION_RES_WOOD", "{0} Wood", "{0} Дерева");
        Add("MISSION_RES_STONE", "{0} Stone", "{0} Каменю");
        Add("MISSION_RES_FOOD", "{0} Food", "{0} Їжі");
        Add("MISSION_RES_GEMS", "{0} Gems", "{0} Самоцвітів");

        // === Mission objectives (the WHAT-TO-DO line on the paper + HUD) ===
        // Full form — used on the mission paper the player picks up.
        Add7("OBJECTIVE_KILL_ENEMIES",
             "Defeat {0} enemies",
             "Здолай {0} ворогів",
             "Победи {0} врагов",
             "Derrota a {0} enemigos",
             "Besiege {0} Gegner",
             "Vaincs {0} ennemis",
             "Pokonaj {0} wrogów");
        Add7("OBJECTIVE_COLLECT_CRYSTALS",
             "Collect {0} crystals",
             "Збери {0} кристалів",
             "Собери {0} кристаллов",
             "Recoge {0} cristales",
             "Sammle {0} Kristalle",
             "Récupère {0} cristaux",
             "Zbierz {0} kryształów");
        Add7("OBJECTIVE_SURVIVE_MINUTES",
             "Survive for {0} min",
             "Виживи {0} хв",
             "Продержись {0} мин",
             "Sobrevive {0} min",
             "Überlebe {0} Min.",
             "Survis {0} min",
             "Przeżyj {0} min");
        Add7("OBJECTIVE_SURVIVE_MIN_SEC",
             "Survive for {0}m {1}s",
             "Виживи {0} хв {1} с",
             "Продержись {0} мин {1} с",
             "Sobrevive {0}m {1}s",
             "Überlebe {0} Min {1} Sek",
             "Survis {0}m {1}s",
             "Przeżyj {0}m {1}s");
        Add7("OBJECTIVE_SURVIVE_SECONDS",
             "Survive for {0} s",
             "Виживи {0} с",
             "Продержись {0} с",
             "Sobrevive {0} s",
             "Überlebe {0} Sek.",
             "Survis {0} s",
             "Przeżyj {0} s");
        Add7("OBJECTIVE_BUILD_STRUCTURES",
             "Build {0} structures",
             "Збудуй {0} споруд",
             "Построй {0} строений",
             "Construye {0} estructuras",
             "Errichte {0} Bauwerke",
             "Construis {0} bâtiments",
             "Zbuduj {0} budowli");

        // Short form — used in the HUD widget under the mission title,
        // where the (X/Y) progress counter follows automatically.
        Add7("OBJECTIVE_SHORT_KILL",     "Defeat enemies",  "Здолай ворогів",  "Побеждай врагов", "Derrota enemigos", "Gegner besiegen", "Vaincs les ennemis", "Pokonaj wrogów");
        Add7("OBJECTIVE_SHORT_COLLECT",  "Collect crystals","Збирай кристали", "Собирай кристаллы","Recoge cristales", "Kristalle sammeln","Récupère les cristaux","Zbieraj kryształy");
        Add7("OBJECTIVE_SHORT_SURVIVE",  "Survive",         "Виживи",          "Продержись",      "Sobrevive",        "Überlebe",         "Survis",              "Przetrwaj");
        Add7("OBJECTIVE_SHORT_BUILD",    "Build structures","Будуй споруди",   "Строй строения",  "Construye",        "Bauen",            "Construis",           "Buduj");

        // === Mission names + descriptions ===
        // Each mission's English text is used as the key so calling
        // LocalizationManager.Tr(missionData.missionName) transparently
        // returns EN if untranslated, UK when a matching Add() below exists.
        // Extend these Add() lines to Add7() to cover the other 5 languages.
        Add("Skeleton Cull", "Skeleton Cull", "Проріджування скелетів");
        Add("Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.",
            "Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.",
            "Проріди патрулі, що кружляють уздовж узлісся. Їхні кістки гноять те, що мала б живити земля.");
        Add("Scrap Run", "Scrap Run", "Похід за брухтом");
        Add("Drag back enough aether shards to feed the camp's furnace through dawn.",
            "Drag back enough aether shards to feed the camp's furnace through dawn.",
            "Притягни досить осколків ефіру, щоб горно табору дотягнуло до світанку.");
        Add("Long Watch", "Long Watch", "Довга варта");
        Add("Hold position while the runners get clear. Don't die. Don't move.",
            "Hold position while the runners get clear. Don't die. Don't move.",
            "Тримай позицію, поки гінці не відірвуться. Не помри. Не рухайся.");
        Add("Bone Tide", "Bone Tide", "Кістяний приплив");
        Add("The hollowed dead drift in waves now. Break the next one before it reaches the palisade.",
            "The hollowed dead drift in waves now. Break the next one before it reaches the palisade.",
            "Порожні мерці тепер сунуть хвилями. Розбий наступну, поки вона не дійшла до частоколу.");
        Add("Crystal Vein", "Crystal Vein", "Кристальна жила");
        Add("A cluster surfaced near the old shrine. Strip it before the mist returns.",
            "A cluster surfaced near the old shrine. Strip it before the mist returns.",
            "Скупчення проступило біля старого святилища. Обдери його, поки не повернувся туман.");
        Add("Forest Patrol", "Forest Patrol", "Лісовий патруль");
        Add("Sweep the south road. The traders will not pay tribute if they cannot reach us.",
            "Sweep the south road. The traders will not pay tribute if they cannot reach us.",
            "Зачисти південну дорогу. Торговці не платитимуть данину, якщо не зможуть дістатися нас.");
        Add("Hold the Line", "Hold the Line", "Тримати лінію");
        Add("Three runners are crossing the bog. Hold here until the signal-fire lights.",
            "Three runners are crossing the bog. Hold here until the signal-fire lights.",
            "Троє гінців переходять трясовину. Тримайся тут, поки не спалахне сигнальний вогонь.");
        Add("Camp Expansion", "Camp Expansion", "Розширення табору");
        Add("Lay the first stones for a new outpost. The wood comes from your hand.",
            "Lay the first stones for a new outpost. The wood comes from your hand.",
            "Заклади перше каміння нового форпосту. Дерево — з твоїх рук.");
        Add("Elite Hunt", "Elite Hunt", "Полювання на еліту");
        Add("An iron-marked captain leads the next patrol. End him and his honor guard.",
            "An iron-marked captain leads the next patrol. End him and his honor guard.",
            "Наступний патруль веде капітан із залізним тавром. Прикінчи його та його почесну варту.");
        Add("Mountain Vigil", "Mountain Vigil", "Гірська варта");
        Add("Keep the high pass watched. If you fall, the eastern villages fall with you.",
            "Keep the high pass watched. If you fall, the eastern villages fall with you.",
            "Стеж за високим перевалом. Якщо ти впадеш — східні села впадуть із тобою.");
        Add("Crystal Rush", "Crystal Rush", "Кришталева гарячка");
        Add("The aetherwells are bleeding. Reap what they leak before the corruption seals them.",
            "The aetherwells are bleeding. Reap what they leak before the corruption seals them.",
            "Ефірні джерела кровоточать. Збери те, що вони точать, поки скверна їх не запечатала.");
        Add("Highland Purge", "Highland Purge", "Чистка нагір'я");
        Add("Burn the hillside clean. Every skeleton, every wraith, every chained thing.",
            "Burn the hillside clean. Every skeleton, every wraith, every chained thing.",
            "Випали схил дочиста. Кожен скелет, кожен привид, кожну ланцюгову тварюку.");
        Add("Engineering Mastery", "Engineering Mastery", "Майстерність будівництва");
        Add("Two more structures, and the camp will hold a winter.",
            "Two more structures, and the camp will hold a winter.",
            "Ще дві будівлі — і табір перезимує.");
        Add("Frontline Trench", "Frontline Trench", "Окоп на передовій");
        Add("Four minutes alone against everything in the wood. The wall comes after.",
            "Four minutes alone against everything in the wood. The wall comes after.",
            "Чотири хвилини сам проти всього, що є в лісі. Стіна — потім.");
        Add("Bone Tide Eternal", "Bone Tide Eternal", "Вічний кістяний приплив");
        Add("Wave after wave, until the dawn breaks them. None pass the line.",
            "Wave after wave, until the dawn breaks them. None pass the line.",
            "Хвиля за хвилею, доки світанок їх не зламає. Ніхто не пройде лінію.");
        Add("Aether Motherlode", "Aether Motherlode", "Багата ефірна жила");
        Add("A motherlode under the chapel. Strip it bare before the wardens wake.",
            "A motherlode under the chapel. Strip it bare before the wardens wake.",
            "Багатюща жила під каплицею. Обдери її до дна, поки не прокинулися вартові.");
        Add("The Long Night", "The Long Night", "Довга ніч");
        Add("Six minutes between you and Aethelgard's mercy. Stand.",
            "Six minutes between you and Aethelgard's mercy. Stand.",
            "Шість хвилин між тобою і милістю Етельгарду. Вистій.");
        Add("Captain Hunt", "Captain Hunt", "Полювання на капітанів");
        Add("Five captains in the field tonight. Bring back proof of all five.",
            "Five captains in the field tonight. Bring back proof of all five.",
            "Сьогодні в полі п'ятеро капітанів. Принеси доказ усіх п'ятьох.");
        Add("Master Architect", "Master Architect", "Головний зодчий");
        Add("Three pillars. Stone, wood, and patience. The camp must endure.",
            "Three pillars. Stone, wood, and patience. The camp must endure.",
            "Три стовпи. Камінь, дерево і терпіння. Табір мусить вистояти.");
        Add("Final Stand", "Final Stand", "Останній рубіж");
        Add("The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.",
            "The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.",
            "Останній контракт на дошці. Тримай стіну до світанкових дзвонів. А тоді живи, якщо зможеш.");
    }

    // Runtime-set labels that AutoLocalize can't reach (their text is
    // assigned in code AFTER the language flip fires). Callers use
    // LocalizationManager.Tr(key) directly; this table just supplies
    // the translations.
    private static void SeedInGameRuntime()
    {
        // --- Shop scene runtime labels ---
        Add7("DAMAGE",         "DAMAGE",         "УРОН",             "УРОН",            "DAÑO",              "SCHADEN",            "DÉGÂTS",              "OBRAŻENIA");
        Add7("ATK SPEED",      "ATK SPEED",      "ШВ. АТАКИ",        "СКОР. АТАКИ",     "VEL. ATAQUE",       "ANGRIFFSTEMPO",      "VIT. ATTAQUE",        "SZYB. ATAKU");
        Add7("CRIT",           "CRIT",           "КРИТ",             "КРИТ",            "CRÍTICO",           "KRIT",               "CRIT",                "KRYT.");
        Add7("HEALTH",         "HEALTH",         "ЗДОРОВ'Я",         "ЗДОРОВЬЕ",        "SALUD",             "GESUNDHEIT",         "SANTÉ",               "ZDROWIE");
        Add7("DEFENSE",        "DEFENSE",        "ЗАХИСТ",           "ЗАЩИТА",          "DEFENSA",           "VERTEIDIGUNG",       "DÉFENSE",             "OBRONA");
        Add7("POWER",          "POWER",          "СИЛА",             "СИЛА",            "PODER",             "MACHT",              "PUISSANCE",           "MOC");
        // Shield stat rows. A shield is described by these, not by damage.
        Add7("PARRY WINDOW",   "PARRY WINDOW",   "ВІКНО ПАРИРУВАННЯ", "ОКНО ПАРИРОВАНИЯ", "VENTANA DE PARADA", "PARIER-FENSTER",    "FENÊTRE DE PARADE",   "OKNO PARowania");
        Add7("STAMINA COST",   "STAMINA COST",   "ВИТРАТА ВИТРИВАЛОСТІ", "РАСХОД ВЫНОСЛИВОСТИ", "COSTE DE AGUANTE", "AUSDAUERKOSTEN", "COÛT D'ENDURANCE",   "KOSZT WYTRZYMAŁOŚCI");
        Add7("GUARD ARC",      "GUARD ARC",      "СЕКТОР ЗАХИСТУ",   "СЕКТОР ЗАЩИТЫ",   "ARCO DE GUARDIA",   "DECKUNGSWINKEL",     "ARC DE GARDE",        "ŁUK OSŁONY");
        Add7("REFLECTED",      "REFLECTED",      "ВІДБИТО",          "ОТРАЖЕНО",        "REFLEJADO",         "REFLEKTIERT",        "RENVOYÉ",             "ODBITE");
        Add7("EQUIP",          "EQUIP",          "СПОРЯДИТИ",        "ЭКИПИРОВАТЬ",     "EQUIPAR",           "AUSRÜSTEN",          "ÉQUIPER",             "ZAŁÓŻ");
        Add7("EQUIPPED",       "EQUIPPED",       "СПОРЯДЖЕНО",       "ЭКИПИРОВАНО",     "EQUIPADO",          "AUSGERÜSTET",        "ÉQUIPÉ",              "ZAŁOŻONO");
        Add7("MAX",            "MAX",            "МАКС",             "МАКС",            "MÁX",               "MAX",                "MAX",                 "MAKS");
        Add7("Diamonds:",      "Diamonds:",      "Алмази:",          "Алмазы:",         "Diamantes:",        "Diamanten:",         "Diamants:",           "Diamenty:");
        Add7("Empty Category", "Empty Category", "Порожня категорія","Пустая категория","Categoría vacía",   "Leere Kategorie",    "Catégorie vide",      "Pusta kategoria");
        Add7("There are no items in this category yet.",
             "There are no items in this category yet.",
             "У цій категорії ще немає предметів.",
             "В этой категории пока нет предметов.",
             "Aún no hay artículos en esta categoría.",
             "In dieser Kategorie sind noch keine Gegenstände.",
             "Aucun objet dans cette catégorie pour l'instant.",
             "W tej kategorii nie ma jeszcze przedmiotów.");
        Add7("Upgrade for {0}",
             "Upgrade for {0}",
             "Покращити за {0}",
             "Улучшить за {0}",
             "Mejorar por {0}",
             "Verbessern für {0}",
             "Améliorer pour {0}",
             "Ulepsz za {0}");

        // --- HUD runtime labels ---
        Add7("LVL: {0}",       "LVL: {0}",       "РІВ: {0}",         "УР: {0}",         "NV: {0}",           "STUFE: {0}",         "NV: {0}",             "POZ.: {0}");
        Add7("STACK: {0}  |  x{1}",
             "STACK: {0}  |  x{1}",
             "СТЕК: {0}  |  x{1}",
             "СТЕК: {0}  |  x{1}",
             "ACUMUL.: {0}  |  x{1}",
             "STACK: {0}  |  x{1}",
             "PILE : {0}  |  x{1}",
             "STOS: {0}  |  x{1}");
        Add7("Diamonds: {0}",  "Diamonds: {0}",  "Алмази: {0}",      "Алмазы: {0}",     "Diamantes: {0}",    "Diamanten: {0}",     "Diamants: {0}",       "Diamenty: {0}");

        // --- Loading screen ---
        Add7("LOADING ASSETS... {0}%",
             "LOADING ASSETS... {0}%",
             "ЗАВАНТАЖЕННЯ РЕСУРСІВ... {0}%",
             "ЗАГРУЗКА РЕСУРСОВ... {0}%",
             "CARGANDO RECURSOS... {0}%",
             "LADE RESSOURCEN... {0}%",
             "CHARGEMENT... {0}%",
             "ŁADOWANIE ZASOBÓW... {0}%");
        Add7("GENERATING WORLD... {0}%",
             "GENERATING WORLD... {0}%",
             "ГЕНЕРАЦІЯ СВІТУ... {0}%",
             "ГЕНЕРАЦИЯ МИРА... {0}%",
             "GENERANDO MUNDO... {0}%",
             "GENERIERE WELT... {0}%",
             "GÉNÉRATION DU MONDE... {0}%",
             "GENEROWANIE ŚWIATA... {0}%");
        Add7("READY",          "READY",          "ГОТОВО",           "ГОТОВО",          "LISTO",             "BEREIT",             "PRÊT",                "GOTOWE");

        // --- Camp building prompts ---
        Add7("MAX LEVEL",      "MAX LEVEL",      "МАКС. РІВЕНЬ",     "МАКС. УРОВЕНЬ",   "NIVEL MÁX",         "MAX. STUFE",         "NIVEAU MAX",          "MAKS. POZIOM");
        Add7("HOLD [E] TO BUILD","HOLD [E] TO BUILD","УТРИМУЙ [E] ЩОБ БУДУВАТИ","УДЕРЖИВАЙ [E] ЧТОБЫ СТРОИТЬ","MANTÉN [E] PARA CONSTRUIR","[E] HALTEN ZUM BAUEN","MAINTENIR [E] POUR CONSTRUIRE","TRZYMAJ [E] BY BUDOWAĆ");
        Add7("HOLD [E] TO UPGRADE","HOLD [E] TO UPGRADE","УТРИМУЙ [E] ЩОБ ПОКРАЩИТИ","УДЕРЖИВАЙ [E] ЧТОБЫ УЛУЧШИТЬ","MANTÉN [E] PARA MEJORAR","[E] HALTEN ZUM AUFRÜSTEN","MAINTENIR [E] POUR AMÉLIORER","TRZYMAJ [E] BY ULEPSZYĆ");

        // --- Map / Region UI ---
        Add7("UPGRADE",        "UPGRADE",        "ПОКРАЩИТИ",        "УЛУЧШИТЬ",        "MEJORAR",           "VERBESSERN",         "AMÉLIORER",           "ULEPSZ");
        Add7("TRAVEL",         "TRAVEL",         "ПОДОРОЖУВАТИ",     "ПУТЕШЕСТВОВАТЬ",  "VIAJAR",            "REISEN",             "VOYAGER",             "PODRÓŻUJ");
        Add7("MAX LEVEL REACHED","MAX LEVEL REACHED","ДОСЯГНУТО МАКС. РІВНЯ","ДОСТИГНУТ МАКС. УРОВЕНЬ","NIVEL MÁX. ALCANZADO","MAXIMALSTUFE ERREICHT","NIVEAU MAX ATTEINT","OSIĄGNIĘTO MAKS. POZIOM");
        Add7("AREA LOCKED",   "AREA LOCKED",   "ЗОНА ЗАБЛОКОВАНА", "ЗОНА ЗАБЛОКИРОВАНА","ZONA BLOQUEADA",    "GEBIET GESPERRT",    "ZONE VERROUILLÉE",    "OBSZAR ZAMKNIĘTY");
        Add7("START JOURNEY", "START JOURNEY", "ПОЧАТИ ПОДОРОЖ",   "НАЧАТЬ ПУТЕШЕСТВИЕ","INICIAR VIAJE",     "REISE BEGINNEN",     "COMMENCER LE VOYAGE", "ROZPOCZNIJ WYPRAWĘ");
        Add7("RECOMMENDED",   "RECOMMENDED",   "РЕКОМЕНДОВАНО",    "РЕКОМЕНДУЕТСЯ",   "RECOMENDADO",       "EMPFOHLEN",          "RECOMMANDÉ",          "ZALECANE");
        Add7("YOUR POWER",    "YOUR POWER",    "ТВОЯ СИЛА",        "ТВОЯ СИЛА",       "TU PODER",          "DEINE MACHT",        "VOTRE PUISSANCE",     "TWOJA MOC");

        // --- Notice board ---
        Add7("You already have 3 active missions.\nComplete them first!",
             "You already have 3 active missions.\nComplete them first!",
             "У вас вже 3 активні місії.\nСпершу завершіть їх!",
             "У вас уже 3 активные миссии.\nСначала завершите их!",
             "Ya tienes 3 misiones activas.\n¡Termínalas primero!",
             "Du hast bereits 3 aktive Missionen.\nSchließe sie zuerst ab!",
             "Vous avez déjà 3 missions actives.\nTerminez-les d'abord !",
             "Masz już 3 aktywne misje.\nNajpierw je ukończ!");
        Add7("No new missions available right now.\nCheck back later.",
             "No new missions available right now.\nCheck back later.",
             "Нових місій зараз немає.\nПеревір пізніше.",
             "Новых миссий сейчас нет.\nЗайди позже.",
             "No hay misiones nuevas ahora.\nVuelve más tarde.",
             "Zurzeit keine neuen Missionen.\nSchau später vorbei.",
             "Aucune mission disponible pour le moment.\nRevenez plus tard.",
             "Brak nowych misji.\nWróć później.");

        // --- Cinematic skip prompt ---
        Add7("Press <b>SPACE</b> to Skip",
             "Press <b>SPACE</b> to Skip",
             "Натисни <b>ПРОБІЛ</b> щоб пропустити",
             "Нажми <b>ПРОБЕЛ</b> чтобы пропустить",
             "Pulsa <b>ESPACIO</b> para saltar",
             "<b>LEERTASTE</b> zum Überspringen",
             "Appuie sur <b>ESPACE</b> pour passer",
             "Naciśnij <b>SPACJĘ</b> by pominąć");

        // --- Save & Close ---
        Add7("SAVE & CLOSE",   "SAVE & CLOSE",   "ЗБЕРЕГТИ І ЗАКРИТИ","СОХРАНИТЬ И ЗАКРЫТЬ","GUARDAR Y CERRAR","SPEICHERN & SCHLIESSEN","SAUVEGARDER ET FERMER","ZAPISZ I ZAMKNIJ");
    }

    // === Building-panel descriptions, per-level production lines, tutorial
    // hint bodies (the actual .asset text, self-keyed), the level-1 quest
    // fallback hints and the raid corruption-anchor prompt — every one of
    // these strings was still showing in raw English in RU/ES/DE/FR/PL
    // because it self-keys on the English literal and had no Add7 entry.
    // Keys must match the source byte-for-byte (real <b> tags, em-dash —,
    // arrow →, straight apostrophes) or Tr falls back to English. ===
    private static void SeedBuildingAndHintText()
    {
        // ── Building descriptions (the long blurb in the inspect panel).
        //    Storage/Vault already covered elsewhere; these three were not. ──
        Add7("A roaring hearth for crafting tools and weapons. Attracts skilled metalworkers to your camp.",
             "A roaring hearth for crafting tools and weapons. Attracts skilled metalworkers to your camp.",
             "Ревуче горно для виготовлення знарядь і зброї. Приваблює вправних ковалів до твого табору.",
             "Ревущий горн для ковки инструментов и оружия. Привлекает умелых кузнецов в твой лагерь.",
             "Un horno rugiente para forjar herramientas y armas. Atrae a hábiles herreros a tu campamento.",
             "Eine lodernde Esse zum Fertigen von Werkzeugen und Waffen. Zieht geschickte Metallhandwerker in dein Lager.",
             "Un âtre rugissant pour forger outils et armes. Attire d'habiles forgerons dans ton camp.",
             "Buchające palenisko do wykuwania narzędzi i broni. Przyciąga zdolnych kowali do twojego obozu.");
        Add7("A quiet lodge for skilled trackers. Provides fresh meat and pelts to keep the camp fed and warm.",
             "A quiet lodge for skilled trackers. Provides fresh meat and pelts to keep the camp fed and warm.",
             "Тиха хатина для вправних слідопитів. Дає свіже м'ясо та шкури, щоб табір був ситий і в теплі.",
             "Тихая хижина для умелых следопытов. Даёт свежее мясо и шкуры, чтобы лагерь был сыт и в тепле.",
             "Un albergue tranquilo para hábiles rastreadores. Aporta carne fresca y pieles para mantener el campamento alimentado y abrigado.",
             "Eine ruhige Hütte für geschickte Fährtenleser. Liefert frisches Fleisch und Felle, damit das Lager satt und warm bleibt.",
             "Un gîte tranquille pour d'habiles pisteurs. Fournit viande fraîche et peaux pour nourrir et réchauffer le camp.",
             "Cicha chata dla zdolnych tropicieli. Zapewnia świeże mięso i skóry, by obóz był najedzony i ogrzany.");
        Add7("A sturdy hut for the camp's woodcutters. Ensures a steady supply of timber from the dark woods.",
             "A sturdy hut for the camp's woodcutters. Ensures a steady supply of timber from the dark woods.",
             "Міцна хата для табірних лісорубів. Забезпечує стабільний потік деревини з темних лісів.",
             "Крепкая хижина для лагерных лесорубов. Обеспечивает стабильный поток древесины из тёмных лесов.",
             "Una cabaña robusta para los leñadores del campamento. Asegura un suministro constante de madera de los bosques oscuros.",
             "Eine robuste Hütte für die Holzfäller des Lagers. Sichert einen steten Nachschub an Holz aus den dunklen Wäldern.",
             "Une hutte solide pour les bûcherons du camp. Assure un approvisionnement régulier en bois des forêts sombres.",
             "Solidna chata dla drwali z obozu. Zapewnia stały dopływ drewna z mrocznych lasów.");

        // ── Per-level production lines (Barracks/inspect panels self-key on
        //    these; every value is a distinct string). ──
        // Hunter — FOOD/MIN
        Add7("+2 FOOD/MIN",  "+2 FOOD/MIN",  "+2 ЇЖІ/ХВ",  "+2 ЕДЫ/МИН",  "+2 COMIDA/MIN",  "+2 NAHRUNG/MIN",  "+2 NOURRITURE/MIN",  "+2 JEDZENIA/MIN");
        Add7("+6 FOOD/MIN",  "+6 FOOD/MIN",  "+6 ЇЖІ/ХВ",  "+6 ЕДЫ/МИН",  "+6 COMIDA/MIN",  "+6 NAHRUNG/MIN",  "+6 NOURRITURE/MIN",  "+6 JEDZENIA/MIN");
        Add7("+11 FOOD/MIN", "+11 FOOD/MIN", "+11 ЇЖІ/ХВ", "+11 ЕДЫ/МИН", "+11 COMIDA/MIN", "+11 NAHRUNG/MIN", "+11 NOURRITURE/MIN", "+11 JEDZENIA/MIN");
        Add7("+18 FOOD/MIN", "+18 FOOD/MIN", "+18 ЇЖІ/ХВ", "+18 ЕДЫ/МИН", "+18 COMIDA/MIN", "+18 NAHRUNG/MIN", "+18 NOURRITURE/MIN", "+18 JEDZENIA/MIN");
        Add7("+25 FOOD/MIN", "+25 FOOD/MIN", "+25 ЇЖІ/ХВ", "+25 ЕДЫ/МИН", "+25 COMIDA/MIN", "+25 NAHRUNG/MIN", "+25 NOURRITURE/MIN", "+25 JEDZENIA/MIN");
        // Forge — % WEAPON DMG
        Add7("+2% WEAPON DMG",  "+2% WEAPON DMG",  "+2% ШКОДИ ЗБРОЇ",  "+2% УРОНА ОРУЖИЯ",  "+2% DAÑO DE ARMA",  "+2% WAFFENSCHADEN",  "+2% DÉGÂTS D'ARME",  "+2% OBRAŻEŃ BRONI");
        Add7("+5% WEAPON DMG",  "+5% WEAPON DMG",  "+5% ШКОДИ ЗБРОЇ",  "+5% УРОНА ОРУЖИЯ",  "+5% DAÑO DE ARMA",  "+5% WAFFENSCHADEN",  "+5% DÉGÂTS D'ARME",  "+5% OBRAŻEŃ BRONI");
        Add7("+8% WEAPON DMG",  "+8% WEAPON DMG",  "+8% ШКОДИ ЗБРОЇ",  "+8% УРОНА ОРУЖИЯ",  "+8% DAÑO DE ARMA",  "+8% WAFFENSCHADEN",  "+8% DÉGÂTS D'ARME",  "+8% OBRAŻEŃ BRONI");
        Add7("+11% WEAPON DMG", "+11% WEAPON DMG", "+11% ШКОДИ ЗБРОЇ", "+11% УРОНА ОРУЖИЯ", "+11% DAÑO DE ARMA", "+11% WAFFENSCHADEN", "+11% DÉGÂTS D'ARME", "+11% OBRAŻEŃ BRONI");
        Add7("+15% WEAPON DMG", "+15% WEAPON DMG", "+15% ШКОДИ ЗБРОЇ", "+15% УРОНА ОРУЖИЯ", "+15% DAÑO DE ARMA", "+15% WAFFENSCHADEN", "+15% DÉGÂTS D'ARME", "+15% OBRAŻEŃ BRONI");
        // Lumberjack — LOGS/MIN
        Add7("+6 LOGS/MIN",  "+6 LOGS/MIN",  "+6 КОЛОД/ХВ",  "+6 БРЁВЕН/МИН",  "+6 TRONCOS/MIN",  "+6 STÄMME/MIN",  "+6 RONDINS/MIN",  "+6 KŁÓD/MIN");
        Add7("+12 LOGS/MIN", "+12 LOGS/MIN", "+12 КОЛОД/ХВ", "+12 БРЁВЕН/МИН", "+12 TRONCOS/MIN", "+12 STÄMME/MIN", "+12 RONDINS/MIN", "+12 KŁÓD/MIN");
        Add7("+19 LOGS/MIN", "+19 LOGS/MIN", "+19 КОЛОД/ХВ", "+19 БРЁВЕН/МИН", "+19 TRONCOS/MIN", "+19 STÄMME/MIN", "+19 RONDINS/MIN", "+19 KŁÓD/MIN");
        Add7("+31 LOGS/MIN", "+31 LOGS/MIN", "+31 КОЛОД/ХВ", "+31 БРЁВЕН/МИН", "+31 TRONCOS/MIN", "+31 STÄMME/MIN", "+31 RONDINS/MIN", "+31 KŁÓD/MIN");
        Add7("+50 LOGS/MIN", "+50 LOGS/MIN", "+50 КОЛОД/ХВ", "+50 БРЁВЕН/МИН", "+50 TRONCOS/MIN", "+50 STÄMME/MIN", "+50 RONDINS/MIN", "+50 KŁÓD/MIN");
        // Storage Vault (Elias + Storage variants) — MAX CAPACITY
        Add7("+100 MAX CAPACITY",  "+100 MAX CAPACITY",  "+100 МАКС. ЄМНІСТЬ",  "+100 МАКС. ВМЕСТИМОСТЬ",  "+100 CAPACIDAD MÁX",  "+100 MAX. KAPAZITÄT",  "+100 CAPACITÉ MAX",  "+100 MAKS. POJEMNOŚĆ");
        Add7("+220 MAX CAPACITY",  "+220 MAX CAPACITY",  "+220 МАКС. ЄМНІСТЬ",  "+220 МАКС. ВМЕСТИМОСТЬ",  "+220 CAPACIDAD MÁX",  "+220 MAX. KAPAZITÄT",  "+220 CAPACITÉ MAX",  "+220 MAKS. POJEMNOŚĆ");
        Add7("+400 MAX CAPACITY",  "+400 MAX CAPACITY",  "+400 МАКС. ЄМНІСТЬ",  "+400 МАКС. ВМЕСТИМОСТЬ",  "+400 CAPACIDAD MÁX",  "+400 MAX. KAPAZITÄT",  "+400 CAPACITÉ MAX",  "+400 MAKS. POJEMNOŚĆ");
        Add7("+600 MAX CAPACITY",  "+600 MAX CAPACITY",  "+600 МАКС. ЄМНІСТЬ",  "+600 МАКС. ВМЕСТИМОСТЬ",  "+600 CAPACIDAD MÁX",  "+600 MAX. KAPAZITÄT",  "+600 CAPACITÉ MAX",  "+600 MAKS. POJEMNOŚĆ");
        Add7("+1000 MAX CAPACITY", "+1000 MAX CAPACITY", "+1000 МАКС. ЄМНІСТЬ", "+1000 МАКС. ВМЕСТИМОСТЬ", "+1000 CAPACIDAD MÁX", "+1000 MAX. KAPAZITÄT", "+1000 CAPACITÉ MAX", "+1000 MAKS. POJEMNOŚĆ");
        Add7("+125 MAX CAPACITY",  "+125 MAX CAPACITY",  "+125 МАКС. ЄМНІСТЬ",  "+125 МАКС. ВМЕСТИМОСТЬ",  "+125 CAPACIDAD MÁX",  "+125 MAX. KAPAZITÄT",  "+125 CAPACITÉ MAX",  "+125 MAKS. POJEMNOŚĆ");
        Add7("+275 MAX CAPACITY",  "+275 MAX CAPACITY",  "+275 МАКС. ЄМНІСТЬ",  "+275 МАКС. ВМЕСТИМОСТЬ",  "+275 CAPACIDAD MÁX",  "+275 MAX. KAPAZITÄT",  "+275 CAPACITÉ MAX",  "+275 MAKS. POJEMNOŚĆ");
        Add7("+500 MAX CAPACITY",  "+500 MAX CAPACITY",  "+500 МАКС. ЄМНІСТЬ",  "+500 МАКС. ВМЕСТИМОСТЬ",  "+500 CAPACIDAD MÁX",  "+500 MAX. KAPAZITÄT",  "+500 CAPACITÉ MAX",  "+500 MAKS. POJEMNOŚĆ");
        Add7("+750 MAX CAPACITY",  "+750 MAX CAPACITY",  "+750 МАКС. ЄМНІСТЬ",  "+750 МАКС. ВМЕСТИМОСТЬ",  "+750 CAPACIDAD MÁX",  "+750 MAX. KAPAZITÄT",  "+750 CAPACITÉ MAX",  "+750 MAKS. POJEMNOŚĆ");
        Add7("+1250 MAX CAPACITY", "+1250 MAX CAPACITY", "+1250 МАКС. ЄМНІСТЬ", "+1250 МАКС. ВМЕСТИМОСТЬ", "+1250 CAPACIDAD MÁX", "+1250 MAX. KAPAZITÄT", "+1250 CAPACITÉ MAX", "+1250 MAKS. POJEMNOŚĆ");

        // ── Tutorial hint bodies — the exact .asset `body` strings that
        //    TutorialPanelUI runs through Tr. ──
        Add7("Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
             "Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
             "Шість слотів: голова, груди, руки, пояс, ноги, ступні. Ранги можна змішувати — Сила рахує кожен вдягнений предмет.",
             "Шесть слотов: голова, грудь, руки, пояс, ноги, ступни. Ранги можно смешивать — Сила считает каждый надетый предмет.",
             "Seis ranuras: Cabeza, Pecho, Brazos, Cinturón, Piernas, Pies. Mezcla niveles libremente: el Power Score suma cada pieza equipada.",
             "Sechs Slots: Kopf, Brust, Arme, Gürtel, Beine, Füße. Mische Stufen frei — Power Score summiert jedes angelegte Teil.",
             "Six emplacements : Tête, Torse, Bras, Ceinture, Jambes, Pieds. Mélange les paliers librement — le Power Score additionne chaque pièce équipée.",
             "Sześć slotów: Głowa, Klatka, Ramiona, Pas, Nogi, Stopy. Mieszaj poziomy dowolnie — Power Score sumuje każdy założony element.");
        Add7("Hold <b>LMB</b> to chain swings.",
             "Hold <b>LMB</b> to chain swings.",
             "Тримай <b>ЛКМ</b> для серії ударів.",
             "Удерживай <b>ЛКМ</b> для серии ударов.",
             "Mantén <b>clic izq.</b> para encadenar golpes.",
             "Halte <b>LMT</b> für Schlagketten.",
             "Maintiens <b>clic gauche</b> pour enchaîner les coups.",
             "Przytrzymaj <b>LPM</b>, by łączyć ciosy.");
        Add7("Hold <b>E</b> to start construction. Resources are spent up-front. The build runs on a real-time timer — even while you're away.",
             "Hold <b>E</b> to start construction. Resources are spent up-front. The build runs on a real-time timer — even while you're away.",
             "Тримай <b>E</b>, щоб почати будівництво. Ресурси витрачаються одразу. Будівництво йде за таймером реального часу — навіть коли тебе немає.",
             "Удерживай <b>E</b>, чтобы начать строительство. Ресурсы тратятся сразу. Стройка идёт по таймеру реального времени — даже пока тебя нет.",
             "Mantén <b>E</b> para iniciar la construcción. Los recursos se gastan por adelantado. La obra corre con un temporizador en tiempo real, incluso si no estás.",
             "Halte <b>E</b>, um den Bau zu starten. Ressourcen werden im Voraus verbraucht. Der Bau läuft über einen Echtzeit-Timer — auch wenn du weg bist.",
             "Maintiens <b>E</b> pour lancer la construction. Les ressources sont dépensées d'avance. Le chantier suit un minuteur en temps réel, même en ton absence.",
             "Przytrzymaj <b>E</b>, by rozpocząć budowę. Zasoby są wydawane z góry. Budowa działa na zegarze czasu rzeczywistego — nawet gdy cię nie ma.");
        Add7("Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
             "Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
             "Твій безпечний хаб. Підійди до слота будівлі й натисни <b>F</b> для огляду чи будівництва. Місії обирай на Дошці оголошень.",
             "Твоё безопасное убежище. Подойди к месту здания и нажми <b>F</b>, чтобы осмотреть или построить. Миссии бери на доске объявлений.",
             "Tu refugio seguro. Acércate a una ranura de edificio y pulsa <b>F</b> para inspeccionar o construir. Elige misiones en el Tablón de Anuncios.",
             "Dein sicherer Rückzugsort. Geh zu einem Gebäudeplatz und drücke <b>F</b>, um zu prüfen oder zu bauen. Wähle Missionen am Anschlagbrett.",
             "Ton refuge sûr. Approche-toi d'un emplacement de bâtiment et appuie sur <b>F</b> pour inspecter ou construire. Choisis des missions au Tableau d'Affichage.",
             "Twoja bezpieczna przystań. Podejdź do miejsca budowy i naciśnij <b>F</b>, by zbadać lub budować. Misje wybierz przy Tablicy Ogłoszeń.");
        Add7("An enemy is winding up. Watch the <b>red pulse</b> grow brighter — peak brightness means the strike lands NOW. Dash to evade.",
             "An enemy is winding up. Watch the <b>red pulse</b> grow brighter — peak brightness means the strike lands NOW. Dash to evade.",
             "Ворог замахується. Стеж за <b>червоним пульсом</b> — коли він найяскравіший, удар влучає ЗАРАЗ. Ривок, щоб ухилитись.",
             "Враг замахивается. Следи за <b>красным пульсом</b> — на пике яркости удар проходит СЕЙЧАС. Рывок, чтобы уклониться.",
             "Un enemigo prepara su golpe. Observa cómo el <b>pulso rojo</b> brilla más — el brillo máximo significa que el golpe cae AHORA. Esquiva con el dash.",
             "Ein Feind holt aus. Beobachte, wie der <b>rote Puls</b> heller wird — maximale Helligkeit heißt, der Schlag trifft JETZT. Weiche mit dem Dash aus.",
             "Un ennemi charge son attaque. Regarde la <b>pulsation rouge</b> s'intensifier — au pic, le coup frappe MAINTENANT. Esquive avec le dash.",
             "Wróg się zamachuje. Obserwuj, jak <b>czerwony puls</b> jaśnieje — szczyt jasności oznacza, że cios pada TERAZ. Unik dashem.");
        Add7("This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
             "This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
             "Цей регіон уже очищено — тотеми мовчать. Лишились малі патрулі для фарму, але без хвиль босів.",
             "Этот регион уже очищен — тотемы молчат. Остались мелкие патрули для фарма, но без волн боссов.",
             "Esta región ya está purificada: los tótems callan. Quedan pequeñas patrullas para farmear, pero sin oleadas de jefes.",
             "Diese Region ist bereits gereinigt — die Totems schweigen. Kleine Patrouillen bleiben zum Farmen, aber keine Boss-Wellen.",
             "Cette région est déjà purifiée — les totems se taisent. De petites patrouilles restent pour farmer, mais sans vagues de boss.",
             "Ten region jest już oczyszczony — totemy milczą. Zostały małe patrole do farmienia, ale bez fal bossów.");
        Add7("Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
             "Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
             "Діаманти — постійна валюта. <b>Винеси їх живим</b> — вони витрачаються в Магазині на зброю, броню та мета-покращення.",
             "Алмазы — постоянная валюта. <b>Вынеси их живым</b> — они тратятся в Магазине на оружие, броню и мету.",
             "Los diamantes son moneda persistente. <b>Sácalos con vida</b> — se gastan en la Tienda en armas, armaduras y mejoras meta.",
             "Diamanten sind dauerhafte Währung. <b>Bring sie lebend heraus</b> — sie werden im Shop für Waffen, Rüstung und Meta ausgegeben.",
             "Les diamants sont une monnaie persistante. <b>Ressors-en vivant</b> — ils se dépensent à la Boutique en armes, armures et méta.",
             "Diamenty to trwała waluta. <b>Wynieś je żywy</b> — wydajesz je w Sklepie na broń, pancerz i meta-ulepszenia.");
        Add7("Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
             "Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
             "Знищення цілого патруля чи табору дає бонусну купу здобичі. Полюй на сутички між тотемами, щоб накопичувати XP і діаманти.",
             "Уничтожение целого патруля или лагеря даёт бонусный кластер лута. Охоться на стычки между тотемами, чтобы копить XP и алмазы.",
             "Aniquilar una patrulla o campamento entero suelta un botín extra. Caza encuentros entre tótems para acumular XP y diamantes.",
             "Das Auslöschen einer ganzen Patrouille oder eines Lagers lässt Bonus-Beute fallen. Jage Begegnungen zwischen den Totems, um XP und Diamanten zu sammeln.",
             "Anéantir une patrouille ou un camp entier fait tomber un butin bonus. Chasse les rencontres entre les totems pour cumuler XP et diamants.",
             "Wybicie całego patrolu lub obozu upuszcza bonusowy łup. Poluj na spotkania między totemami, by zbierać XP i diamenty.");
        Add7("Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
             "Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
             "Кожен рівень Кузні підіймає <b>шкоду зброї</b> в місії: +2% / +5% / +8% / +11% / +15%. Додається поверх характеристик зброї.",
             "Каждый уровень Кузницы повышает <b>урон оружия</b> в миссии: +2% / +5% / +8% / +11% / +15%. Складывается поверх характеристик оружия.",
             "Cada nivel de la Fragua aumenta tu <b>daño de arma</b> en misión: +2% / +5% / +8% / +11% / +15%. Se acumula sobre las estadísticas del arma.",
             "Jede Schmiede-Stufe erhöht deinen <b>Waffenschaden</b> im Einsatz: +2% / +5% / +8% / +11% / +15%. Zählt zusätzlich zu den Waffenwerten.",
             "Chaque niveau de la Forge augmente tes <b>dégâts d'arme</b> en mission : +2% / +5% / +8% / +11% / +15%. S'ajoute aux stats de l'arme.",
             "Każdy poziom Kuźni zwiększa <b>obrażenia broni</b> w misji: +2% / +5% / +8% / +11% / +15%. Kumuluje się ze statystykami broni.");
        Add7("Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw. Cooldown — don't waste it on stragglers. You can also cancel aiming a grenade using LMB.",
             "Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw. Cooldown — don't waste it on stragglers. You can also cancel aiming a grenade using LMB.",
             "Тримай <b>ПКМ</b>, щоб прицілити гранату. Час сповільнюється під час прицілювання. Відпусти, щоб кинути. Є перезарядка — не витрачай на одинаків. Прицілювання гранати можна скасувати натиском ЛКМ.",
             "Удерживай <b>ПКМ</b>, чтобы прицелить гранату. Время замедляется при прицеливании. Отпусти, чтобы бросить. Есть перезарядка — не трать на одиночек. Прицеливание гранаты можно отменить нажатием ЛКМ.",
             "Mantén <b>clic der.</b> para apuntar una granada. El tiempo se ralentiza al apuntar. Suelta para lanzar. Tiene enfriamiento — no la malgastes en rezagados. También puedes cancelar el apuntado con clic izq.",
             "Halte <b>RMT</b>, um eine Granate zu zielen. Beim Zielen verlangsamt sich die Zeit. Loslassen zum Werfen. Es gibt eine Abklingzeit — verschwende sie nicht an Nachzügler. Das Zielen kannst du auch mit LMT abbrechen.",
             "Maintiens <b>clic droit</b> pour viser une grenade. Le temps ralentit pendant la visée. Relâche pour lancer. Il y a un temps de recharge — ne la gaspille pas sur les traînards. Tu peux aussi annuler la visée avec le clic gauche.",
             "Przytrzymaj <b>PPM</b>, by wycelować granat. Czas zwalnia podczas celowania. Puść, by rzucić. Jest czas odnowienia — nie marnuj go na maruderów. Celowanie granatem możesz też anulować LPM.");
        Add7("Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
             "Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
             "Виробляє <b>ЇЖУ</b> щохвилини. Їжа — найрідкісніший базовий ресурс; прокачай Хатину перед будівлями вищих рівнів.",
             "Производит <b>ЕДУ</b> в минуту. Еда — самый редкий из базовых ресурсов; улучши Хижину перед высокоуровневыми постройками.",
             "Produce <b>COMIDA</b> por minuto. La comida es el más raro de los recursos básicos; mejora la Cabaña antes de construcciones de alto nivel.",
             "Produziert <b>NAHRUNG</b> pro Minute. Nahrung ist die seltenste der Grundressourcen; verbessere die Hütte vor hochstufigen Bauten.",
             "Produit de la <b>NOURRITURE</b> par minute. La nourriture est la plus rare des ressources de base ; améliore la Cabane avant les constructions de haut niveau.",
             "Produkuje <b>JEDZENIE</b> na minutę. Jedzenie to najrzadszy z podstawowych surowców; ulepsz Chatę przed budowlami wysokiego poziomu.");
        Add7("Pick one of three upgrade cards each level. Hover for the effect, click to commit — your choice locks in for the run.",
             "Pick one of three upgrade cards each level. Hover for the effect, click to commit — your choice locks in for the run.",
             "Обирай одну з трьох карток покращень на кожному рівні. Наведи, щоб побачити ефект, клацни, щоб підтвердити — вибір фіксується на забіг.",
             "Выбирай одну из трёх карт улучшений на каждом уровне. Наведи, чтобы увидеть эффект, кликни, чтобы подтвердить — выбор фиксируется на забег.",
             "Elige una de las tres cartas de mejora en cada nivel. Pasa el cursor para ver el efecto, haz clic para confirmar — tu elección queda fijada para la partida.",
             "Wähle auf jeder Stufe eine von drei Upgrade-Karten. Zeige darauf für den Effekt, klicke zum Bestätigen — deine Wahl gilt für den ganzen Run.",
             "Choisis l'une des trois cartes d'amélioration à chaque niveau. Survole pour voir l'effet, clique pour valider — ton choix est verrouillé pour la partie.",
             "Wybierz jedną z trzech kart ulepszeń na każdym poziomie. Najedź, by zobaczyć efekt, kliknij, by zatwierdzić — wybór jest wiążący na całą rozgrywkę.");
        Add7("Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
             "Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
             "Виробляє <b>КОЛОДИ</b> щохвилини, що зберігаються у Сховищі. Дерево — найдешевший ресурс, але його потребує все.",
             "Производит <b>БРЁВНА</b> в минуту, хранятся в Хранилище. Дерево — самый дешёвый ресурс, но оно нужно для всего.",
             "Produce <b>TRONCOS</b> por minuto, guardados en la Bóveda. La madera es el recurso más barato — pero todo cuesta algo.",
             "Produziert <b>STÄMME</b> pro Minute, gelagert im Gewölbe. Holz ist die billigste Ressource — aber alles kostet etwas davon.",
             "Produit des <b>RONDINS</b> par minute, stockés dans le Coffre. Le bois est la ressource la moins chère — mais tout en coûte un peu.",
             "Produkuje <b>KŁODY</b> na minutę, magazynowane w Skarbcu. Drewno to najtańszy surowiec — ale wszystko go trochę wymaga.");
        Add7("<b>Drag</b> to pan. <b>Scroll</b> to zoom. Click any unlocked region to see rewards and deploy. Each capture opens its neighbors.",
             "<b>Drag</b> to pan. <b>Scroll</b> to zoom. Click any unlocked region to see rewards and deploy. Each capture opens its neighbors.",
             "<b>Тягни</b>, щоб рухати. <b>Скрол</b> для масштабу. Клацни будь-який відкритий регіон, щоб побачити нагороди й вирушити. Кожне захоплення відкриває сусідів.",
             "<b>Тяни</b>, чтобы перемещать. <b>Скролл</b> для масштаба. Кликни любой открытый регион, чтобы увидеть награды и отправиться. Каждый захват открывает соседей.",
             "<b>Arrastra</b> para desplazar. <b>Rueda</b> para acercar. Haz clic en cualquier región desbloqueada para ver recompensas y desplegarte. Cada conquista abre a sus vecinas.",
             "<b>Ziehen</b> zum Verschieben. <b>Scrollen</b> zum Zoomen. Klicke eine freigeschaltete Region an, um Belohnungen zu sehen und aufzubrechen. Jede Eroberung öffnet die Nachbarn.",
             "<b>Glisse</b> pour te déplacer. <b>Molette</b> pour zoomer. Clique sur une région débloquée pour voir les récompenses et partir. Chaque conquête ouvre ses voisines.",
             "<b>Przeciągnij</b>, by przesuwać. <b>Kółko</b>, by przybliżać. Kliknij dowolny odblokowany region, by zobaczyć nagrody i wyruszyć. Każdy podbój otwiera sąsiadów.");
        Add7("<b>WASD</b> to move. Mouse to look. Hold <b>SHIFT</b> to dash through danger — i-frames during the dash.",
             "<b>WASD</b> to move. Mouse to look. Hold <b>SHIFT</b> to dash through danger — i-frames during the dash.",
             "<b>WASD</b> — рух. Миша — огляд. Тримай <b>SHIFT</b> для ривка крізь небезпеку — під час ривка є кадри невразливості.",
             "<b>WASD</b> — движение. Мышь — обзор. Удерживай <b>SHIFT</b> для рывка сквозь опасность — во время рывка есть кадры неуязвимости.",
             "<b>WASD</b> para moverte. Ratón para mirar. Mantén <b>SHIFT</b> para hacer dash a través del peligro — con fotogramas de invulnerabilidad durante el dash.",
             "<b>WASD</b> zum Bewegen. Maus zum Umsehen. Halte <b>SHIFT</b>, um durch Gefahr zu dashen — mit unverwundbaren Frames während des Dashs.",
             "<b>WASD</b> pour te déplacer. Souris pour regarder. Maintiens <b>SHIFT</b> pour esquiver à travers le danger — frames d'invincibilité pendant le dash.",
             "<b>WASD</b>, by się poruszać. Mysz, by patrzeć. Przytrzymaj <b>SHIFT</b>, by przemknąć przez niebezpieczeństwo — klatki nietykalności podczas dashu.");
        Add7("Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.",
             "Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.",
             "Будівлі виробляють ресурси, поки ти в місіях або поза табором. Поточну швидкість дивись у панелі.",
             "Здания производят ресурсы, пока ты на миссиях или вне лагеря. Текущую скорость смотри в панели.",
             "Los edificios producen recursos mientras juegas misiones o estás fuera del campamento. Consulta el panel para ver la tasa actual.",
             "Gebäude produzieren Ressourcen, während du Missionen spielst oder vom Lager weg bist. Die aktuelle Rate siehst du im Panel.",
             "Les bâtiments produisent des ressources pendant que tu joues des missions ou es loin du camp. Consulte le panneau pour le taux actuel.",
             "Budynki produkują surowce, gdy grasz misje lub jesteś poza obozem. Aktualne tempo sprawdzisz w panelu.");
        Add7("Elite tells are slower. Dash (<b>SHIFT</b>) right as the windup peaks to slow time and guarantee a critical follow-up.",
             "Elite tells are slower. Dash (<b>SHIFT</b>) right as the windup peaks to slow time and guarantee a critical follow-up.",
             "Замахи еліт повільніші. Ривок (<b>SHIFT</b>) точно в пік замаху сповільнює час і гарантує критичну відповідь.",
             "Замахи элит медленнее. Рывок (<b>SHIFT</b>) точно на пике замаха замедляет время и гарантирует критический ответ.",
             "Los avisos de las élites son más lentos. Haz dash (<b>SHIFT</b>) justo en el pico del gesto para ralentizar el tiempo y garantizar un golpe crítico.",
             "Elite-Ankündigungen sind langsamer. Dashe (<b>SHIFT</b>) genau am Höhepunkt des Ausholens, um die Zeit zu verlangsamen und einen kritischen Konter zu sichern.",
             "Les signaux des élites sont plus lents. Esquive (<b>SHIFT</b>) pile au pic de la charge pour ralentir le temps et garantir un coup critique.",
             "Zapowiedzi elit są wolniejsze. Dash (<b>SHIFT</b>) dokładnie w szczycie zamachu spowalnia czas i gwarantuje krytyczne kontr-uderzenie.");
        Add7("Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.",
             "Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.",
             "Сила = твоя зброя + броня + мета. Регіони показують Рекомендовану Силу. Нижче неї: вороги б'ють сильніше. Вище: легше, але менше XP.",
             "Сила = твоё оружие + броня + мета. Регионы показывают Рекомендуемую Силу. Ниже неё: враги бьют сильнее. Выше: легче, но меньше XP.",
             "Poder = tu arma + armadura + meta. Las regiones muestran un Poder Recomendado. Por debajo: los enemigos pegan más fuerte. Por encima: más fácil, menos XP.",
             "Stärke = deine Waffe + Rüstung + Meta. Regionen zeigen eine empfohlene Stärke. Darunter: Feinde treffen härter. Darüber: leichter, weniger XP.",
             "Puissance = ton arme + armure + méta. Les régions affichent une Puissance recommandée. En dessous : les ennemis frappent plus fort. Au-dessus : plus facile, moins d'XP.",
             "Moc = twoja broń + pancerz + meta. Regiony pokazują Zalecaną Moc. Poniżej: wrogowie biją mocniej. Powyżej: łatwiej, mniej XP.");
        Add7("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.",
             "Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.",
             "Активація тотема викликає хвилю. Знищ <b>кожного</b> ворога, щоб очистити його. Хвилю не можна пропустити.",
             "Активация тотема вызывает волну. Уничтожь <b>каждого</b> врага, чтобы очистить его. Волну нельзя пропустить.",
             "Activar un tótem invoca una oleada. Derrota a <b>todos</b> los enemigos para purificarlo. La oleada no se puede saltar.",
             "Das Aktivieren eines Totems beschwört eine Welle. Besiege <b>jeden</b> Feind, um es zu reinigen. Die Welle kann nicht übersprungen werden.",
             "Activer un totem invoque une vague. Vaincs <b>tous</b> les ennemis pour le purifier. La vague ne peut pas être ignorée.",
             "Aktywacja totemu przywołuje falę. Pokonaj <b>każdego</b> wroga, by go oczyścić. Fali nie można pominąć.");
        Add7("The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.",
             "The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.",
             "Високий червоний стовп позначає наступний заражений тотем — його видно з усього регіону. Біжи до нього.",
             "Высокий красный столб отмечает следующий заражённый тотем — виден по всему региону. Беги к нему.",
             "El alto pilar rojo marca el siguiente tótem corrupto — visible en toda la región. Corre hacia él.",
             "Die hohe rote Säule markiert das nächste verdorbene Totem — in der ganzen Region sichtbar. Lauf darauf zu.",
             "Le grand pilier rouge marque le prochain totem corrompu — visible dans toute la région. Cours vers lui.",
             "Wysoki czerwony filar oznacza następny skażony totem — widoczny w całym regionie. Biegnij ku niemu.");
        Add7("Spend diamonds to unlock and upgrade gear. Higher tiers raise your Power Score, which gates the harder regions.",
             "Spend diamonds to unlock and upgrade gear. Higher tiers raise your Power Score, which gates the harder regions.",
             "Витрачай діаманти, щоб відкривати та покращувати спорядження. Вищі рівні підіймають Силу, яка відкриває складніші регіони.",
             "Трать алмазы, чтобы открывать и улучшать снаряжение. Высшие ранги повышают Силу, которая открывает более сложные регионы.",
             "Gasta diamantes para desbloquear y mejorar equipo. Los niveles superiores elevan tu Power Score, que da acceso a las regiones más difíciles.",
             "Gib Diamanten aus, um Ausrüstung freizuschalten und zu verbessern. Höhere Stufen steigern deinen Power Score, der die schwereren Regionen freischaltet.",
             "Dépense des diamants pour débloquer et améliorer l'équipement. Les paliers supérieurs augmentent ton Power Score, qui donne accès aux régions plus difficiles.",
             "Wydawaj diamenty, by odblokowywać i ulepszać sprzęt. Wyższe poziomy podnoszą Power Score, który otwiera trudniejsze regiony.");
        Add7("The STACK counts enemies near you. At <b>15+</b> damage starts multiplying. At <b>30+</b> you become a typhoon — but you lose acceleration.",
             "The STACK counts enemies near you. At <b>15+</b> damage starts multiplying. At <b>30+</b> you become a typhoon — but you lose acceleration.",
             "STACK рахує ворогів поруч. Від <b>15+</b> шкода починає множитись. Від <b>30+</b> ти стаєш тайфуном — але втрачаєш прискорення.",
             "STACK считает врагов рядом. От <b>15+</b> урон начинает множиться. От <b>30+</b> ты становишься тайфуном — но теряешь ускорение.",
             "El STACK cuenta los enemigos cercanos. A partir de <b>15+</b> el daño empieza a multiplicarse. A partir de <b>30+</b> te vuelves un tifón — pero pierdes aceleración.",
             "Der STACK zählt Feinde in deiner Nähe. Ab <b>15+</b> beginnt der Schaden sich zu vervielfachen. Ab <b>30+</b> wirst du zum Taifun — aber du verlierst Beschleunigung.",
             "Le STACK compte les ennemis proches. À <b>15+</b>, les dégâts commencent à se multiplier. À <b>30+</b>, tu deviens un typhon — mais tu perds en accélération.",
             "STACK liczy wrogów w pobliżu. Od <b>15+</b> obrażenia zaczynają się mnożyć. Od <b>30+</b> stajesz się tajfunem — ale tracisz przyspieszenie.");
        Add7("Raises your maximum Wood / Stone / Food capacity. Without enough capacity, passive income caps and starts wasting.",
             "Raises your maximum Wood / Stone / Food capacity. Without enough capacity, passive income caps and starts wasting.",
             "Підіймає максимальну ємність Дерева / Каменю / Їжі. Без достатньої ємності пасивний дохід упирається в стелю й марнується.",
             "Повышает максимальную вместимость Дерева / Камня / Еды. Без достаточной вместимости пассивный доход упирается в предел и тратится впустую.",
             "Aumenta tu capacidad máxima de Madera / Piedra / Comida. Sin suficiente capacidad, el ingreso pasivo se topa y empieza a desperdiciarse.",
             "Erhöht deine maximale Holz- / Stein- / Nahrungskapazität. Ohne genug Kapazität stößt das passive Einkommen an die Grenze und wird verschwendet.",
             "Augmente ta capacité maximale de Bois / Pierre / Nourriture. Sans capacité suffisante, le revenu passif plafonne et commence à se gaspiller.",
             "Zwiększa maksymalną pojemność Drewna / Kamienia / Jedzenia. Bez wystarczającej pojemności dochód pasywny osiąga limit i się marnuje.");
        Add7("Stand on the corrupted totem and press <b>F</b>. A wave will spawn — survive to purify it. Next totem unlocks afterward.",
             "Stand on the corrupted totem and press <b>F</b>. A wave will spawn — survive to purify it. Next totem unlocks afterward.",
             "Стань на заражений тотем і натисни <b>F</b>. З'явиться хвиля — виживи, щоб очистити його. Далі відкриється наступний тотем.",
             "Встань на заражённый тотем и нажми <b>F</b>. Появится волна — выживи, чтобы очистить его. Потом откроется следующий тотем.",
             "Colócate sobre el tótem corrupto y pulsa <b>F</b>. Aparecerá una oleada — sobrevive para purificarlo. Después se desbloquea el siguiente tótem.",
             "Stell dich auf das verdorbene Totem und drücke <b>F</b>. Eine Welle erscheint — überlebe, um es zu reinigen. Danach wird das nächste Totem freigeschaltet.",
             "Place-toi sur le totem corrompu et appuie sur <b>F</b>. Une vague apparaîtra — survis pour le purifier. Le totem suivant se débloque ensuite.",
             "Stań na skażonym totemie i wciśnij <b>F</b>. Pojawi się fala — przetrwaj, by go oczyścić. Potem odblokuje się następny totem.");
        Add7("Each armor piece can be levelled 0→5. Linear cost — no surprise spikes. Maxed sets unlock the toughest regions.",
             "Each armor piece can be levelled 0→5. Linear cost — no surprise spikes. Maxed sets unlock the toughest regions.",
             "Кожен елемент броні можна прокачати 0→5. Лінійна ціна — без несподіваних стрибків. Повністю прокачані комплекти відкривають найважчі регіони.",
             "Каждый элемент брони можно прокачать 0→5. Линейная цена — без неожиданных скачков. Полностью прокачанные сеты открывают самые сложные регионы.",
             "Cada pieza de armadura sube de 0→5. Coste lineal — sin picos sorpresa. Los conjuntos al máximo desbloquean las regiones más duras.",
             "Jedes Rüstungsteil lässt sich von 0→5 aufwerten. Lineare Kosten — keine überraschenden Sprünge. Maximierte Sets schalten die härtesten Regionen frei.",
             "Chaque pièce d'armure monte de 0→5. Coût linéaire — pas de pics surprise. Les sets au max débloquent les régions les plus dures.",
             "Każdy element pancerza można ulepszyć 0→5. Liniowy koszt — bez niespodziewanych skoków. Maksymalne zestawy odblokowują najtrudniejsze regiony.");
        Add7("Hold <b>E</b> to begin an upgrade. Each tier raises production and unlocks a stronger passive bonus.",
             "Hold <b>E</b> to begin an upgrade. Each tier raises production and unlocks a stronger passive bonus.",
             "Тримай <b>E</b>, щоб почати покращення. Кожен рівень підіймає виробництво й відкриває сильніший пасивний бонус.",
             "Удерживай <b>E</b>, чтобы начать улучшение. Каждый уровень повышает производство и открывает более сильный пассивный бонус.",
             "Mantén <b>E</b> para iniciar una mejora. Cada nivel aumenta la producción y desbloquea un bonus pasivo más fuerte.",
             "Halte <b>E</b>, um eine Verbesserung zu starten. Jede Stufe steigert die Produktion und schaltet einen stärkeren passiven Bonus frei.",
             "Maintiens <b>E</b> pour lancer une amélioration. Chaque palier augmente la production et débloque un bonus passif plus fort.",
             "Przytrzymaj <b>E</b>, by rozpocząć ulepszenie. Każdy poziom zwiększa produkcję i odblokowuje silniejszy bonus pasywny.");
        Add7("Spend diamonds in the Shop to level up your equipped weapon. Each level scales damage, crit, and Power Score.",
             "Spend diamonds in the Shop to level up your equipped weapon. Each level scales damage, crit, and Power Score.",
             "Витрачай діаманти в Магазині, щоб прокачати вдягнену зброю. Кожен рівень підіймає шкоду, крит і Силу.",
             "Трать алмазы в Магазине, чтобы прокачать снаряжённое оружие. Каждый уровень поднимает урон, крит и Силу.",
             "Gasta diamantes en la Tienda para subir de nivel el arma equipada. Cada nivel escala daño, crítico y Power Score.",
             "Gib Diamanten im Shop aus, um deine ausgerüstete Waffe zu verbessern. Jede Stufe skaliert Schaden, Krit und Power Score.",
             "Dépense des diamants à la Boutique pour améliorer l'arme équipée. Chaque niveau augmente les dégâts, le crit et le Power Score.",
             "Wydawaj diamenty w Sklepie, by ulepszać założoną broń. Każdy poziom skaluje obrażenia, kryta i Power Score.");
        Add7("Enemies drop XP shards. Fill the XP bar to level up and pick an in-run upgrade.",
             "Enemies drop XP shards. Fill the XP bar to level up and pick an in-run upgrade.",
             "Вороги лишають осколки XP. Заповни шкалу XP, щоб підняти рівень і обрати покращення на забіг.",
             "Враги роняют осколки XP. Заполни шкалу XP, чтобы поднять уровень и выбрать улучшение на забег.",
             "Los enemigos sueltan fragmentos de XP. Llena la barra de XP para subir de nivel y elegir una mejora para la partida.",
             "Feinde lassen XP-Splitter fallen. Fülle die XP-Leiste, um aufzusteigen und ein Upgrade für den Run zu wählen.",
             "Les ennemis lâchent des éclats d'XP. Remplis la barre d'XP pour monter de niveau et choisir une amélioration pour la partie.",
             "Wrogowie upuszczają odłamki XP. Wypełnij pasek XP, by awansować i wybrać ulepszenie na rozgrywkę.");

        // ── Level-1 quest fallback hints. These self-key on the RAW English
        //    body the quest manager passes to Tr (no "[TIP] " prefix — the
        //    panel shows the "TIP" title separately). The earlier "[TIP] "-
        //    prefixed entries never matched and were dead. ──
        Add7("Walk up to a tree and press Left Mouse Button to attack and gather wood.",
             "Walk up to a tree and press Left Mouse Button to attack and gather wood.",
             "Підійди до дерева і натисни ліву кнопку миші, щоб рубати і збирати дерево.",
             "Подойди к дереву и нажми левую кнопку мыши, чтобы рубить и собирать древесину.",
             "Acércate a un árbol y pulsa el botón izquierdo del ratón para atacar y recolectar madera.",
             "Geh zu einem Baum und drücke die linke Maustaste, um zu schlagen und Holz zu sammeln.",
             "Approche-toi d'un arbre et clique gauche pour l'attaquer et récolter du bois.",
             "Podejdź do drzewa i wciśnij lewy przycisk myszy, by atakować i zbierać drewno.");
        Add7("Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
             "Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
             "Вороги атакують! Ліва кнопка миші — атака, стеж за здоров'ям.",
             "Враги атакуют! Левая кнопка мыши — атака, следи за здоровьем.",
             "¡Los enemigos atacan! Usa el botón izquierdo del ratón y vigila tu salud.",
             "Feinde greifen an! Linke Maustaste zum Kämpfen, achte auf deine Gesundheit.",
             "Ennemis en approche ! Clic gauche pour attaquer, surveille ta santé.",
             "Wrogowie atakują! Lewy przycisk myszy do walki, uważaj na zdrowie.");
        Add7("You can't kill them! Dash with SHIFT and reach the Extraction Point!",
             "You can't kill them! Dash with SHIFT and reach the Extraction Point!",
             "Їх не вбити! Ухиляйся ривком (SHIFT) і дістанься точки евакуації!",
             "Их не убить! Уклоняйся рывком (SHIFT) и добеги до точки эвакуации!",
             "¡No puedes matarlos! ¡Esquiva con SHIFT y llega al Punto de Extracción!",
             "Sie sind unbesiegbar! Weiche mit SHIFT aus und erreiche den Fluchtpunkt!",
             "Impossible de les tuer ! Esquive avec SHIFT et rejoins le Point d'Extraction !",
             "Nie da się ich zabić! Unikaj skokiem (SHIFT) i dotrzyj do Punktu Ewakuacji!");

        // ── Raid pre-gate prompt shown when the totem is anchor-shielded. ──
        Add7("The totem is shielded by <b>corruption anchors</b>. Destroy every anchor to break the shield — only then can you purify the totem.",
             "The totem is shielded by <b>corruption anchors</b>. Destroy every anchor to break the shield — only then can you purify the totem.",
             "Тотем захищено <b>якорями скверни</b>. Знищ кожен якір, щоб зруйнувати щит — лише тоді ти зможеш очистити тотем.",
             "Тотем защищён <b>якорями скверны</b>. Уничтожь каждый якорь, чтобы разрушить щит — только тогда ты сможешь очистить тотем.",
             "El tótem está protegido por <b>anclas de corrupción</b>. Destruye cada ancla para romper el escudo — solo entonces podrás purificar el tótem.",
             "Das Totem wird von <b>Verderbnis-Ankern</b> geschützt. Zerstöre jeden Anker, um den Schild zu brechen — erst dann kannst du das Totem reinigen.",
             "Le totem est protégé par des <b>ancres de corruption</b>. Détruis chaque ancre pour briser le bouclier — alors seulement tu pourras purifier le totem.",
             "Totem jest chroniony przez <b>kotwice zepsucia</b>. Zniszcz każdą kotwicę, by przełamać tarczę — dopiero wtedy oczyścisz totem.");
    }

    // Full-locale add — feed all 6 translations at once. Polish silently
    // falls back to English here; use Add7 below to provide all 7.
    private static void Add6(string key, string en, string uk, string ru, string es, string de, string fr)
    {
        Set(s_en, "en", key, en);
        Set(s_uk, "uk", key, uk);
        Set(s_ru, "ru", key, ru);
        Set(s_es, "es", key, es);
        Set(s_de, "de", key, de);
        Set(s_fr, "fr", key, fr);
    }

    private static void Add7(string key, string en, string uk, string ru, string es, string de, string fr, string pl)
    {
        Set(s_en, "en", key, en);
        Set(s_uk, "uk", key, uk);
        Set(s_ru, "ru", key, ru);
        Set(s_es, "es", key, es);
        Set(s_de, "de", key, de);
        Set(s_fr, "fr", key, fr);
        Set(s_pl, "pl", key, pl);
    }

    // Single-language supplements — used by the batch translation passes
    // below to fill in RU/ES/DE/FR for keys originally registered with
    // just EN+UK (via Add or AddSelf). Assumes the EN key already
    // exists; silently overwrites if it doesn't. (AddPl already
    // defined above for the same purpose.)
    private static void AddRu(string key, string ru) => Set(s_ru, "ru", key, ru);
    private static void AddEs(string key, string es) => Set(s_es, "es", key, es);
    private static void AddDe(string key, string de) => Set(s_de, "de", key, de);
    private static void AddFr(string key, string fr) => Set(s_fr, "fr", key, fr);

    // 5-in-one supplement — feeds RU/ES/DE/FR/PL in a single call.
    // Much less noisy than 5 separate lines per key.
    // === Final 5-language backfill (RU/ES/DE/FR/PL) ===
    // Closes the last coverage gap: 261 keys that previously had only
    // EN+UK (region/mission descriptions, achievement names, barracks
    // UI, settings labels, tutorial hint bodies, armor set pieces).
    // After this every shipped language resolves without English fallback.
    private static void SeedRemainingLangSupplements()
    {
        Add5("(Elite)", "(Элитный)", "(Élite)", "(Elite)", "(Élite)", "(Elitarny)");
        Add5("(Sturdy)", "(Прочный)", "(Robusto)", "(Robust)", "(Robuste)", "(Wytrzymały)");
        Add5("<b>Drag</b> to pan, scroll to zoom. Click an available region to see rewards and deploy when ready.", "<b>Тяни</b>, чтобы двигать карту, колёсико — зум. Кликни доступный регион, чтобы увидеть награды, и отправляйся, когда будешь готов.", "<b>Arrastra</b> para desplazar, rueda para zoom. Haz clic en una región disponible para ver recompensas y despliega cuando estés listo.", "<b>Ziehen</b> zum Verschieben, Scrollen zum Zoomen. Klicke eine verfügbare Region an, um Belohnungen zu sehen, und rücke aus, wenn du bereit bist.", "<b>Glisse</b> pour déplacer, molette pour zoomer. Clique une région disponible pour voir les récompenses et déploie-toi quand tu es prêt.", "<b>Przeciągnij</b>, by przesuwać, kółkiem przybliżasz. Kliknij dostępny region, by zobaczyć nagrody, i wyrusz, gdy będziesz gotów.");
        Add5("<b>WASD</b> to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.", "<b>WASD</b> — движение, мышь — обзор. Держи <b>SHIFT</b>, чтобы рвануть и уйти от атак.", "<b>WASD</b> para moverte, ratón para mirar. Mantén <b>SHIFT</b> para esquivar y evadir ataques.", "<b>WASD</b> zum Bewegen, Maus zum Umsehen. Halte <b>SHIFT</b>, um zu hechten und Angriffen zu entgehen.", "<b>WASD</b> pour te déplacer, souris pour regarder. Maintiens <b>SHIFT</b> pour foncer et esquiver les attaques.", "<b>WASD</b> do ruchu, mysz do rozglądania. Przytrzymaj <b>SHIFT</b>, by doskoczyć i wymknąć się atakom.");
        Add5("A broken bridge heavily guarded by corrupted scavengers. A great source of basic materials.", "Разрушенный мост под охраной осквернённых падальщиков. Отличный источник базовых материалов.", "Un puente roto fuertemente vigilado por carroñeros corruptos. Una gran fuente de materiales básicos.", "Eine zerstörte Brücke, schwer bewacht von verdorbenen Aasfressern. Eine reiche Quelle für Grundmaterialien.", "Un pont brisé lourdement gardé par des charognards corrompus. Une riche source de matériaux de base.", "Zniszczony most pilnowany przez skażonych padlinożerców. Świetne źródło podstawowych surowców.");
        Add5("A cluster surfaced near the old shrine. Strip it before the mist returns.", "Скопление проступило у старого святилища. Обдери его, пока не вернулся туман.", "Un cúmulo afloró cerca del viejo santuario. Despójalo antes de que vuelva la niebla.", "Ein Cluster ist beim alten Schrein aufgetaucht. Räum ihn ab, bevor der Nebel zurückkehrt.", "Un amas a surgi près du vieux sanctuaire. Dépouille-le avant le retour de la brume.", "Skupisko wyszło na powierzchnię przy starej kapliczce. Ogołoć je, nim wróci mgła.");
        Add5("A dangerous mountain road. You'll need decent armor and a sharp blade to survive the swarm.", "Опасная горная дорога. Чтобы пережить рой, нужны хорошая броня и острый клинок.", "Un peligroso camino de montaña. Necesitarás buena armadura y una hoja afilada para sobrevivir al enjambre.", "Eine gefährliche Bergstraße. Du brauchst gute Rüstung und eine scharfe Klinge, um den Schwarm zu überleben.", "Une route de montagne dangereuse. Il te faudra une bonne armure et une lame affûtée pour survivre à la nuée.", "Niebezpieczna górska droga. Do przetrwania roju potrzebujesz solidnego pancerza i ostrego ostrza.");
        Add5("A dark staircase leading into the depths of the earth. Claustrophobic combat awaits.", "Тёмная лестница, ведущая в недра земли. Впереди — тесный, удушливый бой.", "Una escalera oscura que se hunde en las profundidades de la tierra. Te espera un combate claustrofóbico.", "Eine dunkle Treppe hinab in die Tiefen der Erde. Klaustrophobische Kämpfe erwarten dich.", "Un escalier obscur menant dans les profondeurs de la terre. Un combat claustrophobe t'attend.", "Ciemne schody wiodące w głąb ziemi. Czeka klaustrofobiczna walka.");
        Add5("A flooded military camp. Movement is slightly impaired, and enemies hit harder.", "Затопленный военный лагерь. Движение слегка затруднено, а враги бьют сильнее.", "Un campamento militar inundado. El movimiento se ve algo impedido y los enemigos golpean más fuerte.", "Ein überflutetes Militärlager. Die Bewegung ist leicht behindert und Feinde schlagen härter zu.", "Un camp militaire inondé. Les déplacements sont un peu entravés et les ennemis frappent plus fort.", "Zalany obóz wojskowy. Ruch jest nieco utrudniony, a wrogowie biją mocniej.");
        Add5("A forest burned down by dragon fire centuries ago. Resources are scarce but valuable.", "Лес, сожжённый драконьим пламенем века назад. Ресурсов мало, но они ценны.", "Un bosque calcinado por fuego de dragón hace siglos. Los recursos son escasos pero valiosos.", "Ein Wald, vor Jahrhunderten von Drachenfeuer niedergebrannt. Ressourcen sind rar, aber wertvoll.", "Une forêt calcinée par le feu d'un dragon il y a des siècles. Les ressources sont rares mais précieuses.", "Las spalony smoczym ogniem przed wiekami. Surowców jest mało, lecz są cenne.");
        Add5("Wind-stripped hills on the edge of the north, the last autumn before the snow. The dead here guard rich stores.", "Обдуваемые ветром холмы на краю севера — последняя осень перед снегом. Мёртвые здесь стерегут богатые запасы.", "Colinas azotadas por el viento al borde del norte, el último otoño antes de la nieve. Los muertos guardan aquí ricas reservas.", "Windgepeitschte Hügel am Rand des Nordens, der letzte Herbst vor dem Schnee. Die Toten hier bewachen reiche Vorräte.", "Des collines balayées par le vent aux portes du nord, le dernier automne avant la neige. Les morts y gardent de riches réserves.", "Smagane wiatrem wzgórza na skraju północy, ostatnia jesień przed śniegiem. Umarli strzegą tu bogatych zapasów.");
        Add5("A massive graveyard of fallen knights. Their rusted armor makes them tougher to kill.", "Огромное кладбище павших рыцарей. Их ржавая броня делает их живучее.", "Un enorme cementerio de caballeros caídos. Su armadura oxidada los hace más difíciles de matar.", "Ein riesiger Friedhof gefallener Ritter. Ihre verrostete Rüstung macht sie schwerer zu töten.", "Un immense cimetière de chevaliers déchus. Leur armure rouillée les rend plus coriaces.", "Ogromny cmentarz poległych rycerzy. Zardzewiały pancerz czyni ich trudniejszymi do zabicia.");
        Add5("A motherlode under the chapel. Strip it bare before the wardens wake.", "Богатая жила под часовней. Обдери её до дна, пока не проснулись стражи.", "Un filón enorme bajo la capilla. Despójalo por completo antes de que despierten los guardianes.", "Eine Mutterader unter der Kapelle. Räum sie leer, bevor die Wächter erwachen.", "Un filon-mère sous la chapelle. Dépouille-le entièrement avant le réveil des gardiens.", "Bogate złoże pod kaplicą. Ogołoć je do dna, nim obudzą się strażnicy.");
        Add5("ACH_ALL_REGIONS", "Король Этельгарда", "Rey de Aethelgard", "König von Aethelgard", "Roi d'Aethelgard", "Król Aethelgardu");
        Add5("ACH_BOSS_SLAIN", "Костолом", "Rompehuesos", "Knochenbrecher", "Brise-Os", "Łamikość");
        Add5("ACH_DIAMOND_HOARDER", "Взгляд скряги", "Mirada del Avaro", "Blick des Hamsterers", "Regard de l'Avare", "Spojrzenie Skąpca");
        Add5("ACH_FIRST_BLOOD", "Первая кровь", "Primera Sangre", "Erstes Blut", "Premier Sang", "Pierwsza Krew");
        Add5("ACH_FIRST_REGION", "Завоеватель", "Conquistador", "Eroberer", "Conquérant", "Zdobywca");
        Add5("ACH_FIVE_REGIONS", "Освободитель", "Reclamador", "Zurückeroberer", "Récupérateur", "Odzyskiwacz");
        Add5("ACH_LEVEL_10", "Ветеран", "Veterano", "Veteran", "Vétéran", "Weteran");
        Add5("ACH_LEVEL_25", "Герой королевства", "Héroe del Reino", "Held des Reiches", "Héros du Royaume", "Bohater Królestwa");
        Add5("ACH_NG_PLUS", "Вечное возвращение", "Retorno Eterno", "Ewige Wiederkehr", "Éternel Retour", "Wieczny Powrót");
        Add5("ACH_PERFECT_DODGE_10", "Тронутый ветром", "Tocado por el Viento", "Windberührt", "Effleuré par le Vent", "Muśnięty Wiatrem");
        Add5("ACH_SCROLLS_5", "Хранитель знаний", "Maestro del Saber", "Meister der Überlieferung", "Maître du Savoir", "Mistrz Wiedzy");
        Add5("ACH_SCROLLS_ALL", "Летописец Этельгарда", "Cronista de Aethelgard", "Chronist von Aethelgard", "Chroniqueur d'Aethelgard", "Kronikarz Aethelgardu");
        Add5("ARMOR SLOTS", "СЛОТЫ БРОНИ", "RANURAS DE ARMADURA", "RÜSTUNGSPLÄTZE", "EMPLACEMENTS D'ARMURE", "SLOTY PANCERZA");
        Add5("ARMOR UPGRADE", "УЛУЧШЕНИЕ БРОНИ", "MEJORA DE ARMADURA", "RÜSTUNGS-UPGRADE", "AMÉLIORATION D'ARMURE", "ULEPSZENIE PANCERZA");
        Add5("Abyssal", "Бездонный", "Abisal", "Abgründig", "Abyssal", "Otchłanny");
        Add5("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.", "Активация тотема вызывает волну. Уничтожь <b>каждого</b> врага, чтобы очистить его. Волну нельзя пропустить.", "Activar un tótem invoca una oleada. Derrota a <b>todos</b> los enemigos para purificarlo. La oleada no se puede saltar.", "Das Aktivieren eines Totems beschwört eine Welle. Besiege <b>jeden</b> Feind, um es zu reinigen. Die Welle kann nicht übersprungen werden.", "Activer un totem invoque une vague. Vaincs <b>tous</b> les ennemis pour le purifier. La vague ne peut pas être ignorée.", "Aktywacja totemu przywołuje falę. Pokonaj <b>każdego</b> wroga, by go oczyścić. Fali nie można pominąć.");
        Add5("Aether Motherlode", "Эфирная материнская жила", "Filón madre de éter", "Äther-Mutterader", "Filon-mère d'éther", "Eterowa macierz złoża");
        Add5("An abandoned camp where woodcutters once thrived. Now, only restless bones remain among the logs.", "Заброшенный лагерь, где некогда процветали лесорубы. Теперь среди брёвен остались лишь беспокойные кости.", "Un campamento abandonado donde antaño prosperaron los leñadores. Ahora solo quedan huesos inquietos entre los troncos.", "Ein verlassenes Lager, in dem einst Holzfäller gediehen. Nun bleiben nur ruhelose Knochen zwischen den Stämmen.", "Un camp abandonné où prospéraient jadis les bûcherons. Il ne reste que des os agités parmi les rondins.", "Opuszczony obóz, gdzie niegdyś prosperowali drwale. Teraz wśród kłód zostały tylko niespokojne kości.");
        Add5("An iron-marked captain leads the next patrol. End him and his honor guard.", "Следующий патруль ведёт капитан с железным клеймом. Прикончи его и его почётную стражу.", "Un capitán marcado con hierro dirige la próxima patrulla. Acaba con él y su guardia de honor.", "Ein eisengezeichneter Hauptmann führt die nächste Patrouille. Beende ihn und seine Ehrengarde.", "Un capitaine marqué au fer mène la prochaine patrouille. Achève-le, lui et sa garde d'honneur.", "Następny patrol prowadzi kapitan z żelaznym piętnem. Skończ z nim i jego gwardią honorową.");
        Add5("An overgrown statue of a nameless god. The enemies here are slightly more aggressive.", "Заросшая статуя безымянного бога. Враги здесь чуть агрессивнее.", "Una estatua cubierta de maleza de un dios sin nombre. Los enemigos aquí son algo más agresivos.", "Eine überwucherte Statue eines namenlosen Gottes. Die Feinde hier sind etwas aggressiver.", "Une statue envahie de végétation d'un dieu sans nom. Les ennemis ici sont un peu plus agressifs.", "Zarośnięty posąg bezimiennego boga. Wrogowie są tu nieco bardziej agresywni.");
        Add5("Armored elites — few in number, huge in impact.", "Бронированная элита — мало числом, велика уроном.", "Élites acorazadas: pocas, pero decisivas.", "Gepanzerte Elite — wenige, aber wuchtig.", "Élites blindées — peu nombreuses, dévastatrices.", "Opancerzona elita — nieliczna, lecz potężna.");
        Add5("BLACKSMITH'S FORGE", "КУЗНИЦА", "FRAGUA DEL HERRERO", "SCHMIEDE", "FORGE DU FORGERON", "KUŹNIA");
        Add5("BLACKSMITH'S SHOP", "ЛАВКА КУЗНЕЦА", "TIENDA DEL HERRERO", "SCHMIEDELADEN", "BOUTIQUE DU FORGERON", "SKLEP KOWALA");
        Add5("BUILD", "СТРОИТЬ", "CONSTRUIR", "BAUEN", "CONSTRUIRE", "BUDUJ");
        Add5("Barbarian", "Варварский", "Bárbaro", "Barbarisch", "Barbare", "Barbarzyński");
        Add5("Barbarian's", "Варварский", "del Bárbaro", "Barbaren", "du Barbare", "Barbarzyńcy");
        Add5("Belt", "Пояс", "Cinturón", "Gürtel", "Ceinture", "Pas");
        Add5("Bone Tide", "Костяной прилив", "Marea de huesos", "Knochenflut", "Marée d'os", "Kościany przypływ");
        Add5("Bone Tide Eternal", "Вечный костяной прилив", "Marea de huesos eterna", "Ewige Knochenflut", "Marée d'os éternelle", "Wieczny kościany przypływ");
        Add5("Boots", "Сапоги", "Botas", "Stiefel", "Bottes", "Buty");
        Add5("Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.", "Здания производят ресурсы, пока ты на миссиях или вне лагеря. Текущую скорость смотри в панели.", "Los edificios producen recursos mientras juegas misiones o estás fuera del campamento. Consulta el panel para ver la tasa actual.", "Gebäude produzieren Ressourcen, während du Missionen spielst oder vom Lager weg bist. Die aktuelle Rate siehst du im Panel.", "Les bâtiments produisent des ressources pendant que tu joues des missions ou es loin du camp. Consulte le panneau pour le taux actuel.", "Budynki produkują surowce, gdy grasz misje lub jesteś poza obozem. Aktualne tempo sprawdzisz w panelu.");
        Add5("Burn the hillside clean. Every skeleton, every wraith, every chained thing.", "Выжги склон дочиста. Каждый скелет, каждый призрак, каждую цепную тварь.", "Quema la ladera hasta dejarla limpia. Cada esqueleto, cada espectro, cada cosa encadenada.", "Brenn den Hang sauber. Jedes Skelett, jeden Geist, jedes angekettete Ding.", "Brûle le versant à blanc. Chaque squelette, chaque spectre, chaque chose enchaînée.", "Wypal zbocze do czysta. Każdy szkielet, każdą zjawę, każde skute stworzenie.");
        Add5("CAMP HUB", "ЛАГЕРЬ", "CENTRO DEL CAMPAMENTO", "LAGER-ZENTRALE", "CENTRE DU CAMP", "CENTRUM OBOZU");
        Add5("CLEARED REGION", "ЗАЧИЩЕННЫЙ РЕГИОН", "REGIÓN LIBERADA", "BEFREITE REGION", "RÉGION LIBÉRÉE", "OCZYSZCZONY REGION");
        Add5("CORRUPTED TOTEM", "ОСКВЕРНЁННЫЙ ТОТЕМ", "TÓTEM CORRUPTO", "VERDORBENER TOTEM", "TOTEM CORROMPU", "SKAŻONY TOTEM");
        Add5("Camp Expansion", "Расширение лагеря", "Ampliación del campamento", "Lager-Ausbau", "Expansion du camp", "Rozbudowa obozu");
        Add5("Captain Hunt", "Охота на капитанов", "Caza de capitanes", "Hauptmann-Jagd", "Chasse aux capitaines", "Polowanie na kapitanów");
        Add5("Cheap conscripts armed with pitchforks.", "Дешёвые рекруты, вооружённые вилами.", "Reclutas baratos armados con horcas.", "Billige Rekruten mit Mistgabeln.", "Des conscrits bon marché armés de fourches.", "Tani rekruci uzbrojeni w widły.");
        Add5("Chestplate", "Нагрудник", "Peto", "Brustpanzer", "Plastron", "Napierśnik");
        Add5("Crystal Rush", "Кристальный рывок", "Fiebre del cristal", "Kristallrausch", "Ruée du cristal", "Gorączka kryształu");
        Add5("Crystal Vein", "Кристальная жила", "Veta de cristal", "Kristallader", "Filon de cristal", "Żyła kryształu");
        Add5("DEFEND THE TOTEM", "ЗАЩИТИТЕ ТОТЕМ", "DEFIENDE EL TÓTEM", "VERTEIDIGE DEN TOTEM", "DÉFENDS LE TOTEM", "BROŃ TOTEMU");
        Add5("Deep pits where slaves once mined stone. The undead miners still blindly swing their pickaxes.", "Глубокие ямы, где рабы некогда добывали камень. Мёртвые рудокопы всё ещё слепо машут кирками.", "Fosas profundas donde los esclavos extraían piedra. Los mineros no-muertos aún blanden sus picos a ciegas.", "Tiefe Gruben, in denen einst Sklaven Stein abbauten. Die untoten Bergleute schwingen noch blind ihre Spitzhacken.", "Des fosses profondes où des esclaves extrayaient la pierre. Les mineurs morts-vivants balancent encore aveuglément leurs pioches.", "Głębokie doły, gdzie niewolnicy wydobywali kamień. Nieumarli górnicy wciąż ślepo machają kilofami.");
        Add5("Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.", "Алмазы — постоянная валюта. <b>Вынеси их живым</b> — они тратятся в Магазине на оружие, броню и мету.", "Los diamantes son moneda persistente. <b>Sácalos con vida</b> — se gastan en la Tienda en armas, armaduras y mejoras meta.", "Diamanten sind dauerhafte Währung. <b>Bring sie lebend heraus</b> — sie werden im Shop für Waffen, Rüstung und Meta ausgegeben.", "Les diamants sont une monnaie persistante. <b>Ressors-en vivant</b> — ils se dépensent à la Boutique en armes, armures et méta.", "Diamenty to trwała waluta. <b>Wynieś je żywy</b> — wydajesz je w Sklepie na broń, pancerz i meta-ulepszenia.");
        Add5("Drag back enough aether shards to feed the camp's furnace through dawn.", "Притащи достаточно осколков эфира, чтобы горн лагеря дожил до рассвета.", "Arrastra suficientes fragmentos de éter para alimentar el horno del campamento hasta el alba.", "Schlepp genug Äthersplitter heran, damit die Esse des Lagers bis zum Morgengrauen brennt.", "Ramène assez d'éclats d'éther pour nourrir la forge du camp jusqu'à l'aube.", "Przywlecz dość odłamków eteru, by piec obozu dotrwał do świtu.");
        Add5("ENCOUNTER CLEARED", "СТЫЧКА ЗАВЕРШЕНА", "ENCUENTRO SUPERADO", "BEGEGNUNG GEMEISTERT", "RENCONTRE TERMINÉE", "STARCIE ZAKOŃCZONE");
        Add5("Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.", "Каждый уровень Кузницы повышает <b>урон оружия</b> в миссии: +2% / +5% / +8% / +11% / +15%. Складывается поверх характеристик оружия.", "Cada nivel de la Fragua aumenta tu <b>daño de arma</b> en misión: +2% / +5% / +8% / +11% / +15%. Se acumula sobre las estadísticas del arma.", "Jede Schmiede-Stufe erhöht deinen <b>Waffenschaden</b> im Einsatz: +2% / +5% / +8% / +11% / +15%. Zählt zusätzlich zu den Waffenwerten.", "Chaque niveau de la Forge augmente tes <b>dégâts d'arme</b> en mission : +2% / +5% / +8% / +11% / +15%. S'ajoute aux stats de l'arme.", "Każdy poziom Kuźni zwiększa <b>obrażenia broni</b> w misji: +2% / +5% / +8% / +11% / +15%. Kumuluje się ze statystykami broni.");
        Add5("Each armor piece can be levelled 0→5 in the Shop. Higher tier + level = bigger Power Score.", "Каждую часть брони можно прокачать 0→5 в лавке. Выше ранг + уровень = больше Сила.", "Cada pieza de armadura puede subir de nivel 0→5 en la Tienda. Mayor tier + nivel = más Poder.", "Jedes Rüstungsteil kann im Laden von 0→5 aufgestuft werden. Höhere Stufe + Level = größerer Machtwert.", "Chaque pièce d'armure peut monter de 0→5 à la Boutique. Palier + niveau supérieurs = plus de Puissance.", "Każdą część pancerza można ulepszyć 0→5 w Sklepie. Wyższy poziom + tier = większy Wynik Mocy.");
        Add5("Elite Hunt", "Охота на элиту", "Caza de élite", "Elite-Jagd", "Chasse à l'élite", "Polowanie na elitę");
        Add5("Elite tells are slower and hit harder. Perfect-dodge them with SHIFT to trigger a crit + slow-mo.", "Замахи элиты медленнее и бьют сильнее. Идеально уклонись SHIFT, чтобы вызвать крит и замедление времени.", "Los avisos de las élites son más lentos y golpean más fuerte. Esquívalos perfectamente con SHIFT para desencadenar un crítico + cámara lenta.", "Elite-Ansätze sind langsamer und treffen härter. Weiche ihnen perfekt mit SHIFT aus, um einen Krit + Zeitlupe auszulösen.", "Les amorces des élites sont plus lentes et frappent plus fort. Esquive-les parfaitement avec SHIFT pour déclencher un critique + ralenti.", "Zapowiedzi elit są wolniejsze i biją mocniej. Wykonaj idealny unik SHIFT, by wywołać kryta i spowolnienie czasu.");
        Add5("Engineering Mastery", "Мастерство строительства", "Maestría de ingeniería", "Baumeisterschaft", "Maîtrise du génie", "Mistrzostwo inżynierii");
        Add5("Final Stand", "Последний рубеж", "Última resistencia", "Letztes Gefecht", "Dernier combat", "Ostatni bastion");
        Add5("Five captains in the field tonight. Bring back proof of all five.", "Сегодня в поле пять капитанов. Принеси доказательство всех пятерых.", "Cinco capitanes en el campo esta noche. Trae prueba de los cinco.", "Fünf Hauptleute heute Nacht im Feld. Bring den Beweis für alle fünf.", "Cinq capitaines sur le terrain cette nuit. Rapporte la preuve des cinq.", "Pięciu kapitanów w polu tej nocy. Przynieś dowód całej piątki.");
        Add5("Forest Patrol", "Лесной патруль", "Patrulla del bosque", "Waldpatrouille", "Patrouille forestière", "Patrol leśny");
        Add5("Four minutes alone against everything in the wood. The wall comes after.", "Четыре минуты в одиночку против всего, что есть в лесу. Стена — потом.", "Cuatro minutos solo contra todo lo que hay en el bosque. El muro viene después.", "Vier Minuten allein gegen alles im Wald. Die Mauer kommt danach.", "Quatre minutes seul contre tout ce qui rôde dans le bois. Le mur viendra ensuite.", "Cztery minuty sam przeciw wszystkiemu w lesie. Mur potem.");
        Add5("Frontline Trench", "Окоп на передовой", "Trinchera del frente", "Frontgraben", "Tranchée de front", "Okop na froncie");
        Add5("GRENADE", "ГРАНАТА", "GRANADA", "GRANATE", "GRENADE", "GRANAT");
        Add5("GUIDE_BUILD_BARRACKS", "Построй казармы", "Construye el Cuartel", "Baue die Kaserne", "Construis la Caserne", "Zbuduj Koszary");
        Add5("GUIDE_BUILD_LODGE", "Улучши хижину разведчика", "Mejora la Cabaña del Explorador", "Verbessere die Späterhütte", "Améliore le Pavillon de l'Éclaireur", "Ulepsz Chatę Zwiadowcy");
        Add5("GUIDE_BUILD_STORAGE", "Построй хранилище", "Construye la Bóveda de Almacén", "Baue das Lagergewölbe", "Construis le Coffre de Stockage", "Zbuduj Skarbiec");
        Add5("GUIDE_CONQUER_FIRST", "Завоюй свой первый регион", "Conquista tu primera región", "Erobere deine erste Region", "Conquiers ta première région", "Zdobądź swój pierwszy region");
        Add5("GUIDE_FINAL_PUSH", "Штурмуй Тронный зал — покончи с Порчей", "Asalta la Sala del Trono: acaba con la Plaga", "Stürme den Thronsaal — beende die Fäule", "Prends la Salle du Trône — mets fin à la Corruption", "Szturmuj Salę Tronową — zakończ Zarazę");
        Add5("GUIDE_HIRE_MERC", "Найми первого наёмника", "Contrata a tu primer mercenario", "Heuere deinen ersten Söldner an", "Engage ton premier mercenaire", "Najmij pierwszego najemnika");
        Add5("GUIDE_HIRE_MERCS", "Найми наёмника в казармах", "Contrata un mercenario en el Cuartel", "Heuere einen Söldner in der Kaserne an", "Engage un mercenaire à la Caserne", "Najmij najemnika w Koszarach");
        Add5("GUIDE_MIDGAME_REGION", "Иди глубже — захвати Затонувший форпост", "Avanza más: conquista el Puesto Sumergido", "Dring tiefer vor — erobere den Versunkenen Vorposten", "Enfonce-toi — conquiers l'Avant-poste Submergé", "Ruszaj głębiej — zdobądź Zatopiony Posterunek");
        Add5("GUIDE_NOTICE_BOARD", "Проверь доску объявлений", "Consulta el Tablón de Anuncios", "Prüfe das Anschlagbrett", "Consulte le Tableau d'Affichage", "Sprawdź Tablicę Ogłoszeń");
        Add5("GUIDE_PLATE_TITLE", "Задача лагеря", "Tarea del Campamento", "Lager-Aufgabe", "Tâche du Camp", "Zadanie Obozu");
        Add5("GUIDE_REACH_CITY", "Иди на Окраины Цитадели", "Marcha a las Afueras de la Ciudadela", "Marschiere zum Zitadellenrand", "Marche sur les Faubourgs de la Citadelle", "Rusz na Obrzeża Cytadeli");
        Add5("GUIDE_SEND_ARMY", "Отправь армию в регион авто-битвы", "Envía un ejército a una región de batalla automática", "Sende eine Armee in eine Auto-Kampf-Region", "Envoie une armée dans une région de bataille auto", "Wyślij armię do regionu auto-bitwy");
        Add5("GUIDE_STEP_DONE", "Цель выполнена!", "¡Objetivo completado!", "Ziel erreicht!", "Objectif accompli !", "Cel ukończony!");
        Add5("GUIDE_TALK_ELIAS", "Поговори с Элиасом", "Habla con Elias", "Sprich mit Elias", "Parle à Elias", "Porozmawiaj z Eliasem");
        Add5("GUIDE_TALK_ELIAS_AGAIN", "Вернись к Элиасу — у него новости", "Vuelve con Elias: tiene noticias", "Kehre zu Elias zurück — er hat Neuigkeiten", "Retourne voir Elias — il a des nouvelles", "Wróć do Eliasa — ma wieści");
        Add5("GUIDE_USE_MAP_TABLE", "Открой стол с картой (нажми E)", "Abre la Mesa de Mapas (pulsa E)", "Öffne den Kartentisch (drücke E)", "Ouvre la Table des Cartes (appuie sur E)", "Otwórz Stół z Mapą (naciśnij E)");
        Add5("GUIDE_VISIT_SHOP", "Загляни в лавку и улучши снаряжение", "Visita la Tienda y mejora tu equipo", "Besuche den Laden und verbessere deine Ausrüstung", "Visite la Boutique et améliore ton équipement", "Odwiedź Sklep i ulepsz ekwipunek");
        Add5("Gauntlets", "Латные перчатки", "Guanteletes", "Panzerhandschuhe", "Gantelets", "Rękawice");
        Add5("Greaves", "Поножи", "Grebas", "Beinschienen", "Jambières", "Nagolenniki");
        Add5("HUNTER'S CABIN", "ХИЖИНА ОХОТНИКА", "CABAÑA DEL CAZADOR", "JÄGERHÜTTE", "CABANE DU CHASSEUR", "CHATA MYŚLIWEGO");
        Add5("Helm", "Шлем", "Yelmo", "Helm", "Heaume", "Hełm");
        Add5("Hidden caches of stolen goods remain here, guarded by the ghosts of greedy mercenaries.", "Здесь спрятаны тайники с краденым добром, охраняемые призраками жадных наёмников.", "Aquí quedan escondites de bienes robados, custodiados por los fantasmas de mercenarios avariciosos.", "Hier verbergen sich Verstecke gestohlener Güter, bewacht von den Geistern gieriger Söldner.", "Des caches de biens volés subsistent ici, gardées par les fantômes de mercenaires avides.", "Ukryte skrytki skradzionych dóbr wciąż tu są, strzeżone przez duchy chciwych najemników.");
        Add5("Highland Purge", "Зачистка нагорья", "Purga de las tierras altas", "Hochland-Säuberung", "Purge des hautes terres", "Czystka wyżyn");
        Add5("Hold <b>E</b> to begin an upgrade. Resources are spent up-front. The build finishes over time — even when you're on a run.", "Держи <b>E</b>, чтобы начать улучшение. Ресурсы тратятся сразу. Постройка завершается со временем — даже пока ты в забеге.", "Mantén <b>E</b> para iniciar una mejora. Los recursos se gastan por adelantado. La construcción termina con el tiempo, incluso durante una partida.", "Halte <b>E</b>, um ein Upgrade zu beginnen. Ressourcen werden im Voraus bezahlt. Der Bau wird mit der Zeit fertig — auch während eines Laufs.", "Maintiens <b>E</b> pour lancer une amélioration. Les ressources sont dépensées d'avance. La construction s'achève avec le temps — même pendant une partie.", "Przytrzymaj <b>E</b>, by rozpocząć ulepszenie. Surowce wydajesz z góry. Budowa kończy się z czasem — nawet gdy jesteś na wyprawie.");
        Add5("Hold <b>LMB</b> to chain swings.", "Удерживай <b>ЛКМ</b> для серии ударов.", "Mantén <b>clic izq.</b> para encadenar golpes.", "Halte <b>LMT</b> für Schlagketten.", "Maintiens <b>clic gauche</b> pour enchaîner les coups.", "Przytrzymaj <b>LPM</b>, by łączyć ciosy.");
        Add5("Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw.", "Держи <b>ПКМ</b>, чтобы прицелиться гранатой. Во время прицеливания время замедляется. Отпусти, чтобы бросить.", "Mantén <b>clic der.</b> para apuntar una granada. El tiempo se ralentiza al apuntar. Suelta para lanzar.", "Halte <b>RMT</b>, um eine Granate zu zielen. Beim Zielen verlangsamt sich die Zeit. Loslassen zum Werfen.", "Maintiens <b>clic droit</b> pour viser une grenade. Le temps ralentit pendant la visée. Relâche pour lancer.", "Przytrzymaj <b>PPM</b>, by wycelować granat. Podczas celowania czas zwalnia. Puść, by rzucić.");
        Add5("Hold position while the runners get clear. Don't die. Don't move.", "Держи позицию, пока гонцы не оторвутся. Не умри. Не двигайся.", "Mantén la posición mientras los correos escapan. No mueras. No te muevas.", "Halte die Stellung, bis die Läufer entkommen sind. Stirb nicht. Beweg dich nicht.", "Tiens la position le temps que les coureurs s'échappent. Ne meurs pas. Ne bouge pas.", "Utrzymaj pozycję, aż gońcy się oddalą. Nie zgiń. Nie ruszaj się.");
        Add5("INCOMING ATTACK", "АТАКА!", "ATAQUE ENTRANTE", "ANGRIFF IM ANMARSCH", "ATTAQUE IMMINENTE", "NADCHODZI ATAK");
        Add5("Keep the high pass watched. If you fall, the eastern villages fall with you.", "Следи за высоким перевалом. Если падёшь — восточные деревни падут с тобой.", "Vigila el paso alto. Si caes, los pueblos del este caen contigo.", "Bewache den hohen Pass. Fällst du, fallen die östlichen Dörfer mit dir.", "Surveille le haut col. Si tu tombes, les villages de l'est tombent avec toi.", "Pilnuj wysokiej przełęczy. Jeśli padniesz, wschodnie wioski padną z tobą.");
        Add5("Knight", "Рыцарский", "Caballero", "Ritter", "Chevalier", "Rycerz");
        Add5("LEVEL UP", "ПОВЫШЕНИЕ УРОВНЯ", "SUBIR DE NIVEL", "STUFENAUFSTIEG", "MONTÉE DE NIVEAU", "AWANS");
        Add5("LORE_EMPTY_TITLE", "—", "—", "—", "—", "—");
        Add5("LUMBERJACK'S HUT", "ХИЖИНА ЛЕСОРУБА", "CABAÑA DEL LEÑADOR", "HOLZFÄLLERHÜTTE", "HUTTE DU BÛCHERON", "CHATA DRWALA");
        Add5("Lay the first stones for a new outpost. The wood comes from your hand.", "Заложи первые камни нового форпоста. Дерево — из твоих рук.", "Coloca las primeras piedras de un nuevo puesto. La madera sale de tu mano.", "Leg die ersten Steine für einen neuen Vorposten. Das Holz kommt aus deiner Hand.", "Pose les premières pierres d'un nouvel avant-poste. Le bois vient de ta main.", "Połóż pierwsze kamienie nowej placówki. Drewno pochodzi z twojej ręki.");
        Add5("Long Watch", "Долгий дозор", "Larga guardia", "Lange Wache", "Longue veille", "Długa warta");
        Add5("MAP_CONFIRM_UPGRADE", "<color=#FFD700>ПОДТВЕРДИТЬ</color>", "<color=#FFD700>CONFIRMAR</color>", "<color=#FFD700>BESTÄTIGEN</color>", "<color=#FFD700>CONFIRMER</color>", "<color=#FFD700>POTWIERDŹ</color>");
        Add5("MELEE", "БЛИЖНИЙ БОЙ", "CUERPO A CUERPO", "NAHKAMPF", "MÊLÉE", "WALKA WRĘCZ");
        Add5("MERC_ARMY_DEPLOYMENT", "РАЗВЁРТЫВАНИЕ АРМИИ", "DESPLIEGUE DEL EJÉRCITO", "ARMEE-EINSATZ", "DÉPLOIEMENT DE L'ARMÉE", "ROZMIESZCZENIE ARMII");
        Add5("MERC_ARMY_SCORE", "Сила армии: {0}", "Poder del Ejército: {0}", "Armee-Wert: {0}", "Score de l'Armée : {0}", "Wynik Armii: {0}");
        Add5("MERC_AVAILABLE", "Доступно: {0}", "Disponible: {0}", "Verfügbar: {0}", "Disponible : {0}", "Dostępne: {0}");
        Add5("MERC_BARRACKS_TITLE", "КАЗАРМЫ", "CUARTEL", "KASERNE", "CASERNE", "KOSZARY");
        Add5("MERC_BTN_DEPLOY", "РАЗВЕРНУТЬ АРМИЮ", "DESPLEGAR EJÉRCITO", "ARMEE ENTSENDEN", "DÉPLOYER L'ARMÉE", "ROZMIEŚĆ ARMIĘ");
        Add5("MERC_BTN_HIRE", "НАНЯТЬ", "CONTRATAR", "ANHEUERN", "ENGAGER", "NAJMIJ");
        Add5("MERC_BTN_MARCH", "В ПОХОД", "MARCHAR", "MARSCHIEREN", "MARCHER", "MASZERUJ");
        Add5("MERC_BTN_MAX", "МАКС", "MÁX", "MAX", "MAX", "MAKS");
        Add5("MERC_BTN_UPGRADE", "УЛУЧШИТЬ", "MEJORAR", "VERBESSERN", "AMÉLIORER", "ULEPSZ");
        Add5("MERC_DEFEAT", "ПОРАЖЕНИЕ", "DERROTA", "NIEDERLAGE", "DÉFAITE", "PORAŻKA");
        Add5("MERC_DEFEAT_TEXT", "Твою армию разбили. Регион остаётся враждебным.", "Tu ejército fue destrozado. La región sigue hostil.", "Deine Armee wurde zerschlagen. Die Region bleibt feindlich.", "Ton armée a été brisée. La région reste hostile.", "Twoja armia została rozbita. Region pozostaje wrogi.");
        Add5("MERC_ENEMY_POWER", "Сила врага: {0}", "Poder Enemigo: {0}", "Feindmacht: {0}", "Puissance Ennemie : {0}", "Moc Wroga: {0}");
        Add5("MERC_ENEMY_STRENGTH", "Мощь врага: {0}", "Fuerza Enemiga: {0}", "Feindstärke: {0}", "Force Ennemie : {0}", "Siła Wroga: {0}");
        Add5("MERC_EXPECTED_LOSSES", "Ожидаемые потери: {0}-{1}", "Bajas Estimadas: {0}-{1}", "Erwartete Verluste: {0}-{1}", "Pertes Estimées : {0}-{1}", "Oczekiwane Straty: {0}-{1}");
        Add5("MERC_EXPECTED_LOSSES_NONE", "Ожидаемые потери: —", "Bajas Estimadas: —", "Erwartete Verluste: —", "Pertes Estimées : —", "Oczekiwane Straty: —");
        Add5("MERC_LEVEL_HEADER", "УРОВЕНЬ {0}", "NIVEL {0}", "STUFE {0}", "NIVEAU {0}", "POZIOM {0}");
        Add5("MERC_LEVEL_XY", "УРОВЕНЬ {0} / {1}", "NIVEL {0} / {1}", "STUFE {0} / {1}", "NIVEAU {0} / {1}", "POZIOM {0} / {1}");
        Add5("MERC_LOSSES_LINE", "Потери: {0} / {1}", "Bajas: {0} / {1}", "Verluste: {0} / {1}", "Pertes : {0} / {1}", "Straty: {0} / {1}");
        Add5("MERC_MAX_LEVEL", "МАКС. УРОВЕНЬ", "NIVEL MÁX", "MAX. STUFE", "NIVEAU MAX", "MAKS. POZIOM");
        Add5("MERC_OWNED", "В НАЛИЧИИ: {0}", "EN POSESIÓN: {0}", "IM BESITZ: {0}", "POSSÉDÉS : {0}", "POSIADANE: {0}");
        Add5("MERC_PERKS_MAXED", "Все улучшения казарм открыты.", "Todas las mejoras del cuartel desbloqueadas.", "Alle Kasernen-Vorteile freigeschaltet.", "Tous les bonus de caserne débloqués.", "Wszystkie atuty koszar odblokowane.");
        Add5("MERC_PHASE_FIGHTING", "БОЙ", "COMBATIENDO", "IM KAMPF", "COMBAT", "WALKA");
        Add5("MERC_PHASE_MARCHING", "В ПОХОДЕ", "MARCHANDO", "AUF DEM MARSCH", "EN MARCHE", "W MARSZU");
        Add5("MERC_PHASE_RETURNING", "ВОЗВРАЩЕНИЕ", "REGRESANDO", "AUF DEM RÜCKWEG", "RETOUR", "POWRÓT");
        Add5("MERC_RISK_EVEN", "Равные", "Equilibrado", "Ausgeglichen", "Équilibré", "Wyrównane");
        Add5("MERC_RISK_FAVOURABLE", "Благоприятный", "Favorable", "Günstig", "Favorable", "Korzystne");
        Add5("MERC_RISK_LABEL", "Риск: {0}", "Riesgo: {0}", "Risiko: {0}", "Risque : {0}", "Ryzyko: {0}");
        Add5("MERC_RISK_OVERWHELMING", "Подавляющий", "Abrumador", "Erdrückend", "Écrasant", "Przytłaczające");
        Add5("MERC_RISK_RISKY", "Рискованный", "Arriesgado", "Riskant", "Risqué", "Ryzykowne");
        Add5("MERC_RISK_SUICIDAL", "Самоубийственный", "Suicida", "Selbstmörderisch", "Suicidaire", "Samobójcze");
        Add5("MERC_TAB_HIRE", "НАЁМ", "CONTRATAR", "ANHEUERN", "ENGAGER", "NAJEM");
        Add5("MERC_TAB_UPGRADE_BARRACKS", "УЛУЧШИТЬ КАЗАРМЫ", "MEJORAR CUARTEL", "KASERNE VERBESSERN", "AMÉLIORER CASERNE", "ULEPSZ KOSZARY");
        Add5("MERC_TAB_UPGRADE_UNITS", "УЛУЧШИТЬ ОТРЯДЫ", "MEJORAR UNIDADES", "EINHEITEN VERBESSERN", "AMÉLIORER UNITÉS", "ULEPSZ JEDNOSTKI");
        Add5("MERC_TACTIC_DESC_AMBUSH", "Засада — ×0.6 к пути, +8% к победе. Поражение катастрофично (×1.6 потерь).", "Emboscada: ×0.6 viaje, +8% victoria. La DERROTA es catastrófica (×1.6 bajas).", "Hinterhalt — ×0.6 Reise, +8% Siegchance. NIEDERLAGE ist katastrophal (×1.6 Verluste).", "Embuscade — ×0.6 trajet, +8% victoire. La DÉFAITE est catastrophique (×1.6 pertes).", "Zasadzka — ×0.6 podróży, +8% szansy. PORAŻKA jest katastrofalna (×1.6 strat).");
        Add5("MERC_TACTIC_DESC_ASSAULT", "Штурм — обычный марш. Небольшой бонус к потерям в любом исходе (×0.9 победа / ×0.8 поражение).", "Asalto: marcha estándar. Pequeño bono de bajas en ambos casos (×0.9 victoria / ×0.8 derrota).", "Sturm — normaler Marsch. Kleiner Verlust-Bonus in beiden Fällen (×0.9 Sieg / ×0.8 Niederlage).", "Assaut — marche standard. Petit bonus de pertes dans les deux cas (×0.9 victoire / ×0.8 défaite).", "Szturm — standardowy marsz. Mały bonus do strat w obu przypadkach (×0.9 wygrana / ×0.8 przegrana).");
        Add5("MERC_TACTIC_DESC_SIEGE", "Осада — ×2 к пути, +12% к победе. Машины вдвое снижают потери (×0.5 / ×0.6).", "Asedio: ×2 viaje, +12% victoria. Las máquinas reducen bajas a la mitad (×0.5 / ×0.6).", "Belagerung — ×2 Reise, +12% Siegchance. Maschinen halbieren Verluste (×0.5 / ×0.6).", "Siège — ×2 trajet, +12% victoire. Les engins réduisent les pertes de moitié (×0.5 / ×0.6).", "Oblężenie — ×2 podróży, +12% szansy. Machiny wpół tną straty (×0.5 / ×0.6).");
        Add5("MERC_TOAST_ARMY_FULL", "Отряд полон ({0} юнитов макс.)", "Compañía llena ({0} unidades máx.)", "Kompanie ist voll ({0} Einheiten max.)", "Compagnie pleine ({0} unités max.)", "Kompania pełna (maks. {0} jednostek)");
        Add5("MERC_TOAST_DEFEAT", "Поражение при {0}. Пало: {1}.", "Derrota en {0}. Cayeron {1}.", "Niederlage bei {0}. {1} gefallen.", "Défaite à {0}. {1} sont tombés.", "Porażka pod {0}. Poległo: {1}.");
        Add5("MERC_TOAST_DEPLOYED", "{0} юнитов идут на {1}", "{0} unidades marchan sobre {1}", "{0} Einheiten marschieren auf {1}", "{0} unités marchent sur {1}", "{0} jednostek maszeruje na {1}");
        Add5("MERC_TOAST_VICTORY", "Победа при {0}! +◆{1}", "¡Victoria en {0}! +◆{1}", "Sieg bei {0}! +◆{1}", "Victoire à {0} ! +◆{1}", "Zwycięstwo pod {0}! +◆{1}");
        Add5("MERC_TRAVEL_TIME", "Время в пути: {0}", "Tiempo de Viaje: {0}", "Reisezeit: {0}", "Temps de Trajet : {0}", "Czas Podróży: {0}");
        Add5("MERC_UNIT_KNIGHT", "Рыцарь", "Caballero", "Ritter", "Chevalier", "Rycerz");
        Add5("MERC_UNIT_MILITIA", "Ополченец", "Miliciano", "Milizionär", "Milicien", "Milicjant");
        Add5("MERC_UNIT_RANGER", "Следопыт", "Montaraz", "Waldläufer", "Rôdeur", "Zwiadowca");
        Add5("MERC_VICTORY", "ПОБЕДА", "VICTORIA", "SIEG", "VICTOIRE", "ZWYCIĘSTWO");
        Add5("MERC_VICTORY_TEXT", "Твоя армия разгромила защитников.", "Tu ejército derrotó a los defensores.", "Deine Armee schlug die Verteidiger in die Flucht.", "Ton armée a mis en déroute les défenseurs.", "Twoja armia rozgromiła obrońców.");
        Add5("MERC_WIN_PROBABILITY", "Вероятность победы", "Probabilidad de Victoria", "Siegwahrscheinlichkeit", "Probabilité de Victoire", "Szansa na Zwycięstwo");
        Add5("MOVEMENT", "ДВИЖЕНИЕ", "MOVIMIENTO", "BEWEGUNG", "MOUVEMENT", "RUCH");
        Add5("Master Architect", "Главный зодчий", "Arquitecto maestro", "Baumeister", "Maître architecte", "Mistrz architekt");
        Add5("Mercenary", "Наёмник", "Mercenario", "Söldner", "Mercenaire", "Najemnik");
        Add5("Militia", "Ополчение", "Milicia", "Miliz", "Milice", "Milicja");
        Add5("Mountain Vigil", "Горный дозор", "Vigilia de la montaña", "Bergwache", "Vigie de la montagne", "Górska straż");
        Add5("Novice", "Новичок", "Novato", "Novize", "Novice", "Nowicjusz");
        Add5("OBJECTIVE BEACON", "МАЯК ЦЕЛИ", "BALIZA DE OBJETIVO", "ZIEL-LEUCHTFEUER", "BALISE D'OBJECTIF", "SYGNALIZATOR CELU");
        Add5("PASSIVE INCOME", "ПАССИВНЫЙ ДОХОД", "INGRESO PASIVO", "PASSIVES EINKOMMEN", "REVENU PASSIF", "DOCHÓD PASYWNY");
        Add5("PERFECT DODGE", "ИДЕАЛЬНЫЙ УКЛОН", "ESQUIVA PERFECTA", "PERFEKTES AUSWEICHEN", "ESQUIVE PARFAITE", "IDEALNY UNIK");
        Add5("POWER SCORE", "СИЛА", "PUNTOS DE PODER", "MACHTWERT", "SCORE DE PUISSANCE", "WYNIK MOCY");
        Add5("PROMPT_UPGRADE_ELIAS_FIRST", "<color=#FF4444>Сначала улучши хижину Элиаса!</color>", "<color=#FF4444>¡Mejora primero la Cabaña de Elias!</color>", "<color=#FF4444>Verbessere zuerst Elias' Hütte!</color>", "<color=#FF4444>Améliore d'abord le Pavillon d'Elias !</color>", "<color=#FF4444>Najpierw ulepsz Chatę Eliasa!</color>");
        Add5("Paladin", "Паладин", "Paladín", "Paladin", "Paladin", "Paladyn");
        Add5("Pick one of three upgrade cards each level. Hover for the effect, click to commit.", "На каждом уровне выбирай одну из трёх карт улучшений. Наведись, чтобы увидеть эффект, кликни, чтобы выбрать.", "Elige una de tres cartas de mejora en cada nivel. Pasa el cursor para ver el efecto, haz clic para confirmar.", "Wähle auf jeder Stufe eine von drei Upgrade-Karten. Zeige darauf für den Effekt, klicke zum Bestätigen.", "Choisis une carte d'amélioration parmi trois à chaque niveau. Survole pour l'effet, clique pour valider.", "Na każdym poziomie wybierz jedną z trzech kart ulepszeń. Najedź, by zobaczyć efekt, kliknij, by zatwierdzić.");
        Add5("Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.", "Сила = твоё оружие + броня + мета. Регионы показывают Рекомендуемую Силу. Ниже неё: враги бьют сильнее. Выше: легче, но меньше XP.", "Poder = tu arma + armadura + meta. Las regiones muestran un Poder Recomendado. Por debajo: los enemigos pegan más fuerte. Por encima: más fácil, menos XP.", "Stärke = deine Waffe + Rüstung + Meta. Regionen zeigen eine empfohlene Stärke. Darunter: Feinde treffen härter. Darüber: leichter, weniger XP.", "Puissance = ton arme + armure + méta. Les régions affichent une Puissance recommandée. En dessous : les ennemis frappent plus fort. Au-dessus : plus facile, moins d'XP.", "Moc = twoja broń + pancerz + meta. Regiony pokazują Zalecaną Moc. Poniżej: wrogowie biją mocniej. Powyżej: łatwiej, mniej XP.");
        Add5("Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.", "Производит <b>ЕДУ</b> в минуту. Еда — самый редкий из базовых ресурсов; улучши Хижину перед высокоуровневыми постройками.", "Produce <b>COMIDA</b> por minuto. La comida es el más raro de los recursos básicos; mejora la Cabaña antes de construcciones de alto nivel.", "Produziert <b>NAHRUNG</b> pro Minute. Nahrung ist die seltenste der Grundressourcen; verbessere die Hütte vor hochstufigen Bauten.", "Produit de la <b>NOURRITURE</b> par minute. La nourriture est la plus rare des ressources de base ; améliore la Cabane avant les constructions de haut niveau.", "Produkuje <b>JEDZENIE</b> na minutę. Jedzenie to najrzadszy z podstawowych surowców; ulepsz Chatę przed budowlami wysokiego poziomu.");
        Add5("Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.", "Производит <b>БРЁВНА</b> в минуту, хранятся в Хранилище. Дерево — самый дешёвый ресурс, но оно нужно для всего.", "Produce <b>TRONCOS</b> por minuto, guardados en la Bóveda. La madera es el recurso más barato — pero todo cuesta algo.", "Produziert <b>STÄMME</b> pro Minute, gelagert im Gewölbe. Holz ist die billigste Ressource — aber alles kostet etwas davon.", "Produit des <b>RONDINS</b> par minute, stockés dans le Coffre. Le bois est la ressource la moins chère — mais tout en coûte un peu.", "Produkuje <b>KŁODY</b> na minutę, magazynowane w Skarbcu. Drewno to najtańszy surowiec — ale wszystko go trochę wymaga.");
        Add5("REGION_UNKNOWN_LABEL", "???", "???", "???", "???", "???");
        Add5("Raises your maximum Wood / Stone / Food capacity — otherwise resources overflow and cap at max.", "Повышает максимум дерева / камня / еды — иначе ресурсы переполняются и упираются в предел.", "Aumenta tu capacidad máxima de Madera / Piedra / Comida; de lo contrario los recursos se desbordan y se topan con el límite.", "Erhöht deine maximale Holz- / Stein- / Nahrungskapazität — sonst laufen Ressourcen über und stoßen an die Grenze.", "Augmente ta capacité maximale de Bois / Pierre / Nourriture — sinon les ressources débordent et plafonnent.", "Zwiększa maksymalny zapas Drewna / Kamienia / Żywności — inaczej surowce się przelewają i stają na maksie.");
        Add5("Ranger", "Следопыт", "Montaraz", "Waldläufer", "Rôdeur", "Zwiadowca");
        Add5("Royal", "Королевский", "Real", "Königlich", "Royal", "Królewski");
        Add5("SETTINGS_AUTODETECT", "Автоопределение (реком.)", "Autodetectar (Recom.)", "Autoerkennung (Empf.)", "Détection auto (Recom.)", "Autowykrywanie (Zalec.)");
        Add5("SETTINGS_COLORBLIND", "РЕЖИМ ДАЛЬТОНИКА", "MODO DALTÓNICO", "FARBENBLIND-MODUS", "MODE DALTONIEN", "TRYB DLA DALTONISTÓW");
        Add5("SETTINGS_DMG_POPUPS", "ЦИФРЫ УРОНА", "NÚMEROS DE DAÑO", "SCHADENSZAHLEN", "NOMBRES DE DÉGÂTS", "LICZBY OBRAŻEŃ");
        Add5("SETTINGS_LIMIT_FPS", "ОГРАНИЧИТЬ FPS ДО 60", "LIMITAR FPS A 60", "FPS AUF 60 BEGRENZEN", "LIMITER FPS À 60", "OGRANICZ FPS DO 60");
        Add5("SETTINGS_MASTER_VOLUME", "ОБЩАЯ ГРОМКОСТЬ", "VOLUMEN GENERAL", "GESAMTLAUTSTÄRKE", "VOLUME GÉNÉRAL", "GŁOŚNOŚĆ GŁÓWNA");
        Add5("SETTINGS_MUSIC_VOLUME", "МУЗЫКА", "MÚSICA", "MUSIK", "MUSIQUE", "MUZYKA");
        Add5("SETTINGS_QUALITY", "КАЧЕСТВО ГРАФИКИ", "CALIDAD GRÁFICA", "GRAFIKQUALITÄT", "QUALITÉ GRAPHIQUE", "JAKOŚĆ GRAFIKI");
        Add5("SETTINGS_QUALITY_HIGH", "Высокое", "Alta", "Hoch", "Élevée", "Wysoka");
        Add5("SETTINGS_QUALITY_LOW", "Низкое", "Baja", "Niedrig", "Faible", "Niska");
        Add5("SETTINGS_QUALITY_MED", "Среднее", "Media", "Mittel", "Moyenne", "Średnia");
        Add5("SETTINGS_QUALITY_ULTRA", "Ультра", "Ultra", "Ultra", "Ultra", "Ultra");
        Add5("SETTINGS_SCREEN_SHAKE", "ТРЯСКА ЭКРАНА", "SACUDIDA DE PANTALLA", "BILDSCHIRMWACKELN", "TREMBLEMENT D'ÉCRAN", "WSTRZĄSY EKRANU");
        Add5("SETTINGS_SENSITIVITY", "ЧУВСТВИТЕЛЬНОСТЬ МЫШИ", "SENSIBILIDAD DEL RATÓN", "MAUSEMPFINDLICHKEIT", "SENSIBILITÉ SOURIS", "CZUŁOŚĆ MYSZY");
        Add5("SETTINGS_SFX_VOLUME", "ЗВУКОВЫЕ ЭФФЕКТЫ", "EFECTOS", "SOUNDEFFEKTE", "EFFETS SONORES", "EFEKTY DŹWIĘKOWE");
        Add5("SETTINGS_SHOW_FPS", "ПОКАЗАТЬ СЧЁТЧИК FPS", "MOSTRAR CONTADOR FPS", "FPS-ANZEIGE", "AFFICHER LE COMPTEUR FPS", "POKAŻ LICZNIK FPS");
        Add5("SETTINGS_SUBTITLES", "СУБТИТРЫ", "SUBTÍTULOS", "UNTERTITEL", "SOUS-TITRES", "NAPISY");
        Add5("SETTINGS_SUBTITLE_SIZE", "РАЗМЕР СУБТИТРОВ", "TAMAÑO DE SUBTÍTULOS", "UNTERTITELGRÖSSE", "TAILLE DES SOUS-TITRES", "ROZMIAR NAPISÓW");
        Add5("SETTINGS_TAB_AUDIO", "ЗВУК", "AUDIO", "AUDIO", "AUDIO", "DŹWIĘK");
        Add5("SETTINGS_TAB_CONTROLS", "УПРАВЛЕНИЕ", "CONTROLES", "STEUERUNG", "COMMANDES", "STEROWANIE");
        Add5("SETTINGS_TAB_GAMEPLAY", "ИГРА", "JUGABILIDAD", "GAMEPLAY", "JOUABILITÉ", "ROZGRYWKA");
        Add5("SETTINGS_TAB_GRAPHICS", "ГРАФИКА", "GRÁFICOS", "GRAFIK", "GRAPHISMES", "GRAFIKA");
        Add5("SETTINGS_TAB_LANG", "ЯЗЫК", "IDIOMA", "SPRACHE", "LANGUE", "JĘZYK");
        Add5("SETTINGS_TIER_APPLIED", "Графика: {0}", "Gráficos: {0}", "Grafik: {0}", "Graphismes : {0}", "Grafika: {0}");
        Add5("SETTINGS_TIER_HIGH", "Высокое", "Alta", "Hoch", "Élevée", "Wysoka");
        Add5("SETTINGS_TIER_LOW", "Низкое", "Baja", "Niedrig", "Faible", "Niska");
        Add5("SETTINGS_TIER_MEDIUM", "Среднее", "Media", "Mittel", "Moyenne", "Średnia");
        Add5("SETTINGS_TIER_ULTRA", "Ультра", "Ultra", "Ultra", "Ultra", "Ultra");
        Add5("SETTINGS_TITLE", "НАСТРОЙКИ", "AJUSTES", "EINSTELLUNGEN", "PARAMÈTRES", "USTAWIENIA");
        Add5("STACK MULTIPLIER", "МНОЖИТЕЛЬ СТАКОВ", "MULTIPLICADOR DE PILA", "STAPEL-MULTIPLIKATOR", "MULTIPLICATEUR DE CUMUL", "MNOŻNIK STOSU");
        Add5("STORAGE VAULT", "ХРАНИЛИЩЕ", "BÓVEDA DE ALMACÉN", "LAGERGEWÖLBE", "COFFRE DE STOCKAGE", "SKARBIEC");
        Add5("Scrap Run", "Ходка за ломом", "Recogida de chatarra", "Schrott-Lauf", "Course à la ferraille", "Wyprawa po złom");
        Add5("Sharp volcanic rocks tear at your boots. The undead here are infused with molten magic.", "Острые вулканические камни рвут твои сапоги. Здешняя нежить напитана расплавленной магией.", "Rocas volcánicas afiladas desgarran tus botas. Los no-muertos aquí están imbuidos de magia fundida.", "Scharfe Vulkangesteine zerreißen deine Stiefel. Die Untoten hier sind von geschmolzener Magie durchdrungen.", "Des roches volcaniques tranchantes déchirent tes bottes. Les morts-vivants ici sont imprégnés de magie en fusion.", "Ostre wulkaniczne skały rozdzierają twe buty. Tutejsi nieumarli przesyceni są roztopioną magią.");
        Add5("Six minutes between you and Aethelgard's mercy. Stand.", "Шесть минут между тобой и милостью Этельгарда. Устой.", "Seis minutos entre tú y la clemencia de Aethelgard. Resiste.", "Sechs Minuten zwischen dir und Aethelgards Gnade. Halte stand.", "Six minutes entre toi et la clémence d'Aethelgard. Tiens bon.", "Sześć minut między tobą a łaską Aethelgardu. Wytrwaj.");
        Add5("Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.", "Шесть слотов: голова, грудь, руки, пояс, ноги, ступни. Ранги можно смешивать — Сила считает каждый надетый предмет.", "Seis ranuras: Cabeza, Pecho, Brazos, Cinturón, Piernas, Pies. Mezcla niveles libremente: el Power Score suma cada pieza equipada.", "Sechs Slots: Kopf, Brust, Arme, Gürtel, Beine, Füße. Mische Stufen frei — Power Score summiert jedes angelegte Teil.", "Six emplacements : Tête, Torse, Bras, Ceinture, Jambes, Pieds. Mélange les paliers librement — le Power Score additionne chaque pièce équipée.", "Sześć slotów: Głowa, Klatka, Ramiona, Pas, Nogi, Stopy. Mieszaj poziomy dowolnie — Power Score sumuje każdy założony element.");
        Add5("Skeleton Cull", "Отбраковка скелетов", "Purga de esqueletos", "Skelett-Ausmerzung", "Élagage des squelettes", "Odstrzał szkieletów");
        Add5("Skirmishers who peel back enemy lines.", "Застрельщики, что вскрывают вражеский строй.", "Escaramuzadores que desgarran las líneas enemigas.", "Plänkler, die feindliche Linien aufreißen.", "Tirailleurs qui percent les lignes ennemies.", "Harcownicy przełamujący linie wroga.");
        Add5("Spend diamonds in the Shop to level up your equipped weapon — bigger damage per swing.", "Трать алмазы в лавке, чтобы прокачать надетое оружие — больше урона за удар.", "Gasta diamantes en la Tienda para subir de nivel tu arma equipada: más daño por golpe.", "Gib Diamanten im Laden aus, um deine ausgerüstete Waffe aufzuwerten — mehr Schaden pro Schlag.", "Dépense des diamants à la Boutique pour améliorer ton arme équipée — plus de dégâts par coup.", "Wydawaj diamenty w Sklepie, by ulepszać założoną broń — więcej obrażeń na cios.");
        Add5("Spend diamonds to unlock and upgrade gear — the higher-tier sets need Storage Vault upgrades to unlock.", "Трать алмазы, чтобы открывать и улучшать снаряжение — сеты высоких рангов открываются после улучшений хранилища.", "Gasta diamantes para desbloquear y mejorar equipo: los sets de mayor tier requieren mejoras de la Bóveda para desbloquearse.", "Gib Diamanten aus, um Ausrüstung freizuschalten und zu verbessern — höherstufige Sets brauchen Gewölbe-Upgrades zum Freischalten.", "Dépense des diamants pour débloquer et améliorer l'équipement — les sets de palier supérieur nécessitent des améliorations du Coffre.", "Wydawaj diamenty, by odblokowywać i ulepszać sprzęt — zestawy wyższego tieru wymagają ulepszeń Skarbca.");
        Add5("Sweep the south road. The traders will not pay tribute if they cannot reach us.", "Зачисти южную дорогу. Торговцы не заплатят дань, если не смогут добраться до нас.", "Despeja el camino del sur. Los mercaderes no pagarán tributo si no pueden llegar hasta nosotros.", "Räum die Südstraße frei. Die Händler zahlen keinen Tribut, wenn sie uns nicht erreichen.", "Ratisse la route du sud. Les marchands ne paieront pas tribut s'ils ne peuvent nous atteindre.", "Oczyść południową drogę. Kupcy nie zapłacą daniny, jeśli nie zdołają do nas dotrzeć.");
        Add5("TIP", "СОВЕТ", "CONSEJO", "TIPP", "ASTUCE", "WSKAZÓWKA");
        Add5("TIP_LORE_1", "Эфирные осколки поют, когда их носят нечётным числом. Всегда носи чётное.", "Los fragmentos de éter cantan cuando se llevan en número impar. Lleva siempre pares.", "Die Äthersplitter singen, wenn man sie in ungerader Zahl trägt. Trage stets gerade.", "Les éclats d'éther chantent quand on les porte en nombre impair. Portez toujours pair.", "Odłamki eteru śpiewają, gdy nosi się je w nieparzystej liczbie. Zawsze noś parzyście.");
        Add5("TIP_LORE_2", "Граната, брошенная в костяной прилив, убьёт тридцать тварей. Граната, брошенная в Бледного Короля, убьёт одного человека — и, быть может, этого хватит.", "Una granada lanzada a una Marea de Huesos matará a treinta. Una lanzada al Rey Pálido matará a un hombre, y quizá baste.", "Eine Granate in eine Knochenflut tötet dreißig Wesen. Eine Granate auf den Bleichen König tötet einen Mann — und das mag genügen.", "Une grenade jetée dans une Marée d'Os tuera trente créatures. Jetée sur le Roi Blême, elle tuera un homme, et cela suffira peut-être.", "Granat rzucony w Kościany Przypływ zabije trzydzieści istot. Rzucony w Bladego Króla zabije jednego człowieka — i może to wystarczy.");
        Add5("TIP_LORE_3", "Скелеты сильнее ночью, ибо мёртвые помнят, как боялись рассвета.", "Los esqueletos se fortalecen de noche porque los muertos recuerdan haber temido al alba.", "Die Skelette werden nachts stärker, weil die Toten sich erinnern, die Dämmerung gefürchtet zu haben.", "Les squelettes se renforcent la nuit car les morts se souviennent d'avoir craint l'aube.", "Szkielety silnieją nocą, bo umarli pamiętają, jak bali się świtu.");
        Add5("TIP_LORE_4", "Идеальный уклон — не шаг от удара. Это шаг в ритм наносящего его.", "Una esquiva perfecta no es apartarse del golpe. Es entrar en el ritmo del que golpea.", "Ein perfektes Ausweichen ist kein Schritt weg vom Schlag. Es ist ein Schritt in den Rhythmus des Schlagenden.", "Une esquive parfaite n'est pas un pas hors du coup. C'est un pas dans le rythme de celui qui frappe.", "Idealny unik to nie krok od ciosu. To krok w rytm zadającego cios.");
        Add5("TIP_LORE_5", "Мать-кузница не берёт серебро. Она берёт имена тех, кого ты потерял.", "La forja-madre no acepta plata. Toma los nombres de aquellos que has perdido.", "Die Schmiedemutter nimmt kein Silber. Sie nimmt die Namen derer, die du verloren hast.", "La mère-forge ne prend pas d'argent. Elle prend les noms de ceux que tu as perdus.", "Matka-kuźnia nie bierze srebra. Bierze imiona tych, których straciłeś.");
        Add5("TIP_LORE_6", "Тотемы — не оружие. Это расписки. Каждый — долг, что Бледный Король должен нам, оплаченный свободой его слуг.", "Los tótems no son armas. Son recibos. Cada uno es una deuda que el Rey Pálido nos debe, pagada con la libertad de sus siervos.", "Die Totems sind keine Waffen. Sie sind Quittungen. Jeder ist eine Schuld, die der Bleiche König uns schuldet, beglichen mit der Freiheit seiner Diener.", "Les totems ne sont pas des armes. Ce sont des reçus. Chacun est une dette que le Roi Blême nous doit, payée par la liberté de ses serviteurs.", "Totemy to nie broń. To pokwitowania. Każdy jest długiem, który Blady Król nam winien, spłaconym wolnością jego sług.");
        Add5("TIP_LORE_7", "Если услышишь в лесу детский смех — не смотри на звук. Ищи повозку.", "Si oyes reír a un niño en el bosque, no mires hacia el sonido. Busca la carreta.", "Hörst du im Wald ein Kind lachen, sieh nicht zum Klang. Suche den Karren.", "Si tu entends un enfant rire dans la forêt, ne regarde pas vers le son. Cherche la charrette.", "Jeśli usłyszysz w lesie śmiech dziecka, nie patrz w stronę dźwięku. Szukaj wozu.");
        Add5("TIP_LORE_8", "Держи строй до рассвета. Рассвет приходит всегда.", "Mantén la línea hasta el alba. Siempre hay otro amanecer.", "Halte die Linie bis zur Dämmerung. Es gibt immer eine neue Dämmerung.", "Tiens la ligne jusqu'à l'aube. Il y a toujours une autre aube.", "Trzymaj linię do świtu. Zawsze nadchodzi kolejny świt.");
        Add5("TOAST_ACHIEVEMENT", "Достижение получено: {0}", "Logro Desbloqueado: {0}", "Erfolg freigeschaltet: {0}", "Succès débloqué : {0}", "Zdobyto Osiągnięcie: {0}");
        Add5("TOAST_ALTAR_PURIFIED", "Алтарь очищен! +◆{0}", "¡Altar purificado! +◆{0}", "Altar gereinigt! +◆{0}", "Autel purifié ! +◆{0}", "Ołtarz oczyszczony! +◆{0}");
        Add5("TOAST_BUILDING_UPGRADED", "{0} УЛУЧШЕНО!", "¡{0} MEJORADO!", "{0} VERBESSERT!", "{0} AMÉLIORÉ !", "{0} ULEPSZONO!");
        Add5("TOAST_LEVEL_UP", "Уровень {0}", "Nivel {0}", "Stufe {0}", "Niveau {0}", "Poziom {0}");
        Add5("TOAST_LORE_FOUND", "Новая запись знаний: {0}", "Nueva Entrada de Saber: {0}", "Neuer Überlieferungs-Eintrag: {0}", "Nouvelle Entrée de Savoir : {0}", "Nowy Wpis Wiedzy: {0}");
        Add5("TOAST_MISSION_DONE", "Миссия выполнена: {0}", "Misión Completada: {0}", "Mission abgeschlossen: {0}", "Mission accomplie : {0}", "Misja Ukończona: {0}");
        Add5("TOAST_QUICKLOADED", "Сохранение восстановлено", "Partida Restaurada", "Spielstand wiederhergestellt", "Sauvegarde Restaurée", "Zapis Przywrócony");
        Add5("TOAST_QUICKSAVED", "Игра сохранена", "Partida Guardada", "Spiel gespeichert", "Partie Sauvegardée", "Gra Zapisana");
        Add5("TOAST_REGION_CLEARED", "Регион завоёван: {0}", "Región Conquistada: {0}", "Region erobert: {0}", "Région Conquise : {0}", "Region Zdobyty: {0}");
        Add5("The Long Night", "Долгая ночь", "La larga noche", "Die lange Nacht", "La longue nuit", "Długa noc");
        Add5("The aetherwells are bleeding. Reap what they leak before the corruption seals them.", "Эфирные источники кровоточат. Собери то, что они точат, пока скверна их не запечатала.", "Los pozos de éter sangran. Cosecha lo que rezuman antes de que la corrupción los selle.", "Die Ätherquellen bluten. Ernte, was sie lecken, bevor die Verderbnis sie versiegelt.", "Les puits d'éther saignent. Récolte ce qu'ils suintent avant que la corruption ne les scelle.", "Źródła eteru krwawią. Zbierz to, co sączą, nim zepsucie je zapieczętuje.");
        Add5("The border between the forest and the old kingdom. Heavily defended by skeleton guards.", "Граница между лесом и старым королевством. Тщательно охраняется скелетами-стражами.", "La frontera entre el bosque y el viejo reino. Fuertemente defendida por guardias esqueleto.", "Die Grenze zwischen dem Wald und dem alten Königreich. Schwer verteidigt von Skelettwachen.", "La frontière entre la forêt et l'ancien royaume. Lourdement défendue par des gardes squelettes.", "Granica między lasem a starym królestwem. Silnie broniona przez szkielety-strażników.");
        Add5("The crystals here glow with dark energy. The enemies are highly mutated and resilient.", "Кристаллы здесь светятся тёмной энергией. Враги сильно мутировали и очень живучи.", "Los cristales aquí brillan con energía oscura. Los enemigos están muy mutados y son resistentes.", "Die Kristalle hier leuchten in dunkler Energie. Die Feinde sind stark mutiert und widerstandsfähig.", "Les cristaux ici luisent d'une énergie sombre. Les ennemis sont très mutés et résistants.", "Kryształy jarzą się tu mroczną energią. Wrogowie są mocno zmutowani i wytrzymali.");
        Add5("The final barrier. Only the strongest heroes with the sharpest blades stand a chance here.", "Последний рубеж. Лишь сильнейшие герои с острейшими клинками имеют здесь шанс.", "La barrera final. Solo los héroes más fuertes con las hojas más afiladas tienen una oportunidad aquí.", "Die letzte Barriere. Nur die stärksten Helden mit den schärfsten Klingen haben hier eine Chance.", "L'ultime barrière. Seuls les héros les plus forts aux lames les plus tranchantes ont une chance ici.", "Ostatnia bariera. Tylko najsilniejsi bohaterowie o najostrzejszych ostrzach mają tu szansę.");
        Add5("The forest begins to thin out, revealing rocky terrain. Stone is easier to find here.", "Лес начинает редеть, обнажая каменистую местность. Камень здесь найти легче.", "El bosque comienza a ralear, revelando terreno rocoso. La piedra es más fácil de hallar aquí.", "Der Wald lichtet sich und gibt felsiges Gelände frei. Stein ist hier leichter zu finden.", "La forêt commence à s'éclaircir, révélant un terrain rocheux. La pierre est plus facile à trouver ici.", "Las zaczyna rzednąć, odsłaniając skaliste tereny. Kamień łatwiej tu znaleźć.");
        Add5("The heart of the curse. Survival is a miracle. The rewards, however, are legendary.", "Сердце проклятия. Выжить — чудо. Но награды здесь легендарны.", "El corazón de la maldición. Sobrevivir es un milagro. Las recompensas, sin embargo, son legendarias.", "Das Herz des Fluchs. Zu überleben ist ein Wunder. Die Belohnungen jedoch sind legendär.", "Le cœur de la malédiction. Survivre tient du miracle. Les récompenses, cependant, sont légendaires.", "Serce klątwy. Przetrwanie to cud. Nagrody są jednak legendarne.");
        Add5("The hollowed dead drift in waves now. Break the next one before it reaches the palisade.", "Полые мертвецы теперь идут волнами. Разбей следующую, пока она не дошла до частокола.", "Los muertos huecos avanzan ya en oleadas. Rompe la siguiente antes de que llegue a la empalizada.", "Die ausgehöhlten Toten treiben nun in Wellen. Brich die nächste, bevor sie die Palisade erreicht.", "Les morts creux déferlent en vagues désormais. Brise la prochaine avant qu'elle n'atteigne la palissade.", "Wydrążeni umarli nadciągają teraz falami. Rozbij następną, nim dotrze do palisady.");
        Add5("The inner walls of the fortress. Elite guards patrol these ruins relentlessly.", "Внутренние стены крепости. Элитная стража безустанно патрулирует эти руины.", "Las murallas interiores de la fortaleza. Guardias de élite patrullan estas ruinas sin descanso.", "Die inneren Mauern der Festung. Elitewachen patrouillieren unermüdlich durch diese Ruinen.", "Les murs intérieurs de la forteresse. Des gardes d'élite patrouillent ces ruines sans relâche.", "Wewnętrzne mury twierdzy. Elitarni strażnicy niestrudzenie patrolują te ruiny.");
        Add5("The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.", "Последний контракт на доске. Держи стену до рассветных колоколов. А потом живи, если сможешь.", "El último contrato del tablón. Aguanta el muro hasta las campanas del alba. Luego vive, si puedes.", "Der letzte Auftrag am Brett. Halte die Mauer bis zu den Glocken der Morgendämmerung. Dann lebe, wenn du kannst.", "Le dernier contrat du tableau. Tiens le mur jusqu'aux cloches de l'aube. Puis vis, si tu le peux.", "Ostatni kontrakt na tablicy. Utrzymaj mur do dzwonów świtu. A potem żyj, jeśli zdołasz.");
        Add5("The only way to the Dark Citadel. The defense here is brutal. Don't go without upgrading your forge.", "Единственный путь к Тёмной Цитадели. Оборона здесь жестока. Не иди, не улучшив кузницу.", "El único camino a la Ciudadela Oscura. La defensa aquí es brutal. No vayas sin mejorar tu fragua.", "Der einzige Weg zur Dunklen Zitadelle. Die Verteidigung ist hier brutal. Geh nicht, ohne deine Schmiede zu verbessern.", "Le seul chemin vers la Citadelle Sombre. La défense y est brutale. N'y va pas sans améliorer ta forge.", "Jedyna droga do Mrocznej Cytadeli. Obrona jest tu brutalna. Nie idź bez ulepszenia kuźni.");
        Add5("The staging ground for the undead army. Huge swarms of enemies will test your crowd control.", "Плацдарм армии нежити. Огромные рои врагов испытают твоё умение сдерживать толпу.", "El punto de reunión del ejército no-muerto. Enormes enjambres de enemigos pondrán a prueba tu control de masas.", "Der Sammelplatz der Untotenarmee. Riesige Feindschwärme fordern deine Massenkontrolle heraus.", "Le point de rassemblement de l'armée morte-vivante. D'énormes nuées d'ennemis testeront ton contrôle de foule.", "Miejsce zbiórki armii nieumarłych. Ogromne roje wrogów wystawią na próbę twoją kontrolę tłumu.");
        Add5("The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.", "Высокий красный столб отмечает следующий заражённый тотем — виден по всему региону. Беги к нему.", "El alto pilar rojo marca el siguiente tótem corrupto — visible en toda la región. Corre hacia él.", "Die hohe rote Säule markiert das nächste verdorbene Totem — in der ganzen Region sichtbar. Lauf darauf zu.", "Le grand pilier rouge marque le prochain totem corrompu — visible dans toute la région. Cours vers lui.", "Wysoki czerwony filar oznacza następny skażony totem — widoczny w całym regionie. Biegnij ku niemu.");
        Add5("The trees here absorb the moonlight, making it dangerously dark. Beware of ambushes.", "Деревья здесь поглощают лунный свет, отчего опасно темно. Берегись засад.", "Los árboles aquí absorben la luz de la luna, volviéndolo peligrosamente oscuro. Cuidado con las emboscadas.", "Die Bäume hier verschlucken das Mondlicht und machen es gefährlich dunkel. Hüte dich vor Hinterhalten.", "Les arbres ici absorbent le clair de lune, rendant l'endroit dangereusement sombre. Gare aux embuscades.", "Drzewa pochłaniają tu światło księżyca, czyniąc mrok niebezpiecznym. Strzeż się zasadzek.");
        Add5("The water supply for the citadel. It is completely corrupted. A grim and difficult battleground.", "Источник воды для цитадели. Он полностью осквернён. Мрачное и трудное поле боя.", "El suministro de agua de la ciudadela. Está completamente corrompido. Un campo de batalla sombrío y difícil.", "Die Wasserversorgung der Zitadelle. Sie ist völlig verdorben. Ein düsteres und schweres Schlachtfeld.", "L'approvisionnement en eau de la citadelle. Il est totalement corrompu. Un champ de bataille sombre et difficile.", "Zaopatrzenie cytadeli w wodę. Jest całkowicie skażone. Ponure i trudne pole bitwy.");
        Add5("The wind through this canyon sounds like screaming. The cursed souls here are relentless.", "Ветер в этом каньоне звучит как крик. Проклятые души здесь неумолимы.", "El viento en este cañón suena como gritos. Las almas malditas aquí son implacables.", "Der Wind durch diese Schlucht klingt wie Schreie. Die verfluchten Seelen hier sind unerbittlich.", "Le vent dans ce canyon ressemble à des cris. Les âmes maudites ici sont implacables.", "Wiatr w tym kanionie brzmi jak krzyk. Przeklęte dusze są tu bezlitosne.");
        Add5("Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.", "Проредить патрули, кружащие вдоль опушки. Их кости гноят то, что должна питать земля.", "Diezma las patrullas que rondan la linde del bosque. Sus huesos pudren lo que la tierra debería nutrir.", "Lichte die Patrouillen am Waldrand. Ihre Knochen verderben, was der Boden nähren sollte.", "Éclaircis les patrouilles qui rôdent à la lisière. Leurs os pourrissent ce que la terre devrait nourrir.", "Przerzedź patrole krążące wzdłuż skraju lasu. Ich kości gniją to, co ziemia powinna żywić.");
        Add5("This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.", "Этот регион уже очищен — тотемы молчат. Остались мелкие патрули для фарма, но без волн боссов.", "Esta región ya está purificada: los tótems callan. Quedan pequeñas patrullas para farmear, pero sin oleadas de jefes.", "Diese Region ist bereits gereinigt — die Totems schweigen. Kleine Patrouillen bleiben zum Farmen, aber keine Boss-Wellen.", "Cette région est déjà purifiée — les totems se taisent. De petites patrouilles restent pour farmer, mais sans vagues de boss.", "Ten region jest już oczyszczony — totemy milczą. Zostały małe patrole do farmienia, ale bez fal bossów.");
        Add5("Three pillars. Stone, wood, and patience. The camp must endure.", "Три столпа. Камень, дерево и терпение. Лагерь должен выстоять.", "Tres pilares. Piedra, madera y paciencia. El campamento debe perdurar.", "Drei Säulen. Stein, Holz und Geduld. Das Lager muss bestehen.", "Trois piliers. Pierre, bois et patience. Le camp doit tenir.", "Trzy filary. Kamień, drewno i cierpliwość. Obóz musi przetrwać.");
        Add5("Three runners are crossing the bog. Hold here until the signal-fire lights.", "Трое гонцов переходят топь. Держись здесь, пока не вспыхнет сигнальный огонь.", "Tres correos cruzan la ciénaga. Aguanta aquí hasta que se encienda la hoguera de señal.", "Drei Läufer durchqueren den Sumpf. Halte hier, bis das Signalfeuer aufflammt.", "Trois coureurs traversent le marécage. Tiens ici jusqu'à ce que le feu de signal s'allume.", "Trzej gońcy przeprawiają się przez bagno. Wytrwaj tu, aż zapłonie ogień sygnałowy.");
        Add5("Toxic fog blankets the ground. You must move fast, strike hard, and leave quickly.", "Ядовитый туман стелется по земле. Двигайся быстро, бей сильно и уходи скорее.", "Una niebla tóxica cubre el suelo. Debes moverte rápido, golpear fuerte y salir cuanto antes.", "Giftiger Nebel bedeckt den Boden. Bewege dich schnell, schlage hart zu und verschwinde rasch.", "Un brouillard toxique recouvre le sol. Tu dois bouger vite, frapper fort et partir rapidement.", "Trująca mgła zaściela ziemię. Musisz poruszać się szybko, uderzać mocno i szybko odejść.");
        Add5("Two more structures, and the camp will hold a winter.", "Ещё две постройки — и лагерь переживёт зиму.", "Dos estructuras más, y el campamento resistirá un invierno.", "Zwei weitere Bauten, und das Lager übersteht einen Winter.", "Deux structures de plus, et le camp tiendra un hiver.", "Jeszcze dwie budowle, a obóz przetrwa zimę.");
        Add5("WEAPON UPGRADE", "УЛУЧШЕНИЕ ОРУЖИЯ", "MEJORA DE ARMA", "WAFFEN-UPGRADE", "AMÉLIORATION D'ARME", "ULEPSZENIE BRONI");
        Add5("WORLD MAP", "КАРТА МИРА", "MAPA DEL MUNDO", "WELTKARTE", "CARTE DU MONDE", "MAPA ŚWIATA");
        Add5("Wave after wave, until the dawn breaks them. None pass the line.", "Волна за волной, пока рассвет их не сломит. Никто не пройдёт линию.", "Oleada tras oleada, hasta que el alba las quiebre. Ninguna cruza la línea.", "Welle um Welle, bis der Morgen sie bricht. Keiner passiert die Linie.", "Vague après vague, jusqu'à ce que l'aube les brise. Nul ne franchit la ligne.", "Fala za falą, aż świt je złamie. Nikt nie przejdzie linii.");
        Add5("Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.", "Уничтожение целого патруля или лагеря даёт бонусный кластер лута. Охоться на стычки между тотемами, чтобы копить XP и алмазы.", "Aniquilar una patrulla o campamento entero suelta un botín extra. Caza encuentros entre tótems para acumular XP y diamantes.", "Das Auslöschen einer ganzen Patrouille oder eines Lagers lässt Bonus-Beute fallen. Jage Begegnungen zwischen den Totems, um XP und Diamanten zu sammeln.", "Anéantir une patrouille ou un camp entier fait tomber un butin bonus. Chasse les rencontres entre les totems pour cumuler XP et diamants.", "Wybicie całego patrolu lub obozu upuszcza bonusowy łup. Poluj na spotkania między totemami, by zbierać XP i diamenty.");
        Add5("XP SHARDS", "ОСКОЛКИ ОПЫТА", "FRAGMENTOS DE XP", "EP-SPLITTER", "ÉCLATS D'XP", "ODŁAMKI XP");
        Add5("Your army returned victorious! The region flips to Conquered, its neighbours unlock, and you can send new campaigns.", "Твоя армия вернулась с победой! Регион становится Завоёванным, его соседи открываются, и ты можешь слать новые походы.", "¡Tu ejército regresó victorioso! La región pasa a Conquistada, sus vecinas se desbloquean y puedes enviar nuevas campañas.", "Deine Armee kehrte siegreich zurück! Die Region wird zu Erobert, ihre Nachbarn schalten frei, und du kannst neue Feldzüge senden.", "Ton armée est revenue victorieuse ! La région passe à Conquise, ses voisines se débloquent, et tu peux lancer de nouvelles campagnes.", "Twoja armia wróciła zwycięsko! Region staje się Zdobyty, jego sąsiedzi się odblokowują, a ty możesz wysyłać nowe kampanie.");
        Add5("Your army was defeated — fallen units are gone for good (permadeath). Hire replacements at the Barracks and try again.", "Твоя армия разбита — павшие юниты потеряны навсегда (перма-смерть). Найми замену в казармах и попробуй снова.", "Tu ejército fue derrotado: las unidades caídas se pierden para siempre (muerte permanente). Contrata reemplazos en el Cuartel e inténtalo de nuevo.", "Deine Armee wurde besiegt — gefallene Einheiten sind für immer verloren (Permadeath). Heuere Ersatz in der Kaserne an und versuch es erneut.", "Ton armée a été vaincue — les unités tombées sont perdues à jamais (mort permanente). Engage des remplaçants à la Caserne et réessaie.", "Twoja armia została pokonana — polegli są straceni na zawsze (permadeath). Najmij zastępstwo w Koszarach i spróbuj ponownie.");
        Add5("Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.", "Твоё безопасное убежище. Подойди к месту здания и нажми <b>F</b>, чтобы осмотреть или построить. Миссии бери на доске объявлений.", "Tu refugio seguro. Acércate a una ranura de edificio y pulsa <b>F</b> para inspeccionar o construir. Elige misiones en el Tablón de Anuncios.", "Dein sicherer Rückzugsort. Geh zu einem Gebäudeplatz und drücke <b>F</b>, um zu prüfen oder zu bauen. Wähle Missionen am Anschlagbrett.", "Ton refuge sûr. Approche-toi d'un emplacement de bâtiment et appuie sur <b>F</b> pour inspecter ou construire. Choisis des missions au Tableau d'Affichage.", "Twoja bezpieczna przystań. Podejdź do miejsca budowy i naciśnij <b>F</b>, by zbadać lub budować. Misje wybierz przy Tablicy Ogłoszeń.");
    }

    private static void Add5(string key, string ru, string es, string de, string fr, string pl)
    {
        Set(s_ru, "ru", key, ru);
        Set(s_es, "es", key, es);
        Set(s_de, "de", key, de);
        Set(s_fr, "fr", key, fr);
        Set(s_pl, "pl", key, pl);
    }

    private static void AddLore(string key, string titleEn, string titleUk, string bodyEn, string bodyUk)
    {
        Set(s_en, "en", key + "_TITLE", titleEn);
        Set(s_uk, "uk", key + "_TITLE", titleUk);
        Set(s_en, "en", key + "_BODY", bodyEn);
        Set(s_uk, "uk", key + "_BODY", bodyUk);
    }
}