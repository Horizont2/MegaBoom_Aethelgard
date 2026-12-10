using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The player's replies in a conversation.
//
// A conversation pauses on a question, the options rise above the subtitle,
// and the player answers with a click or the number keys (1, 2, 3). Built as
// a prefab (Resources/UI/DialogueChoices) from the game's own menu buttons —
// the same Button_Default / Hover / Pressed art and fonts — so it can be
// restyled in the editor like any other screen.
//
// Dialogue code:   yield return StartCoroutine(DialogueChoices.Ask(new[] { a, b }, i => pick = i));
// Interrupted?     DialogueChoices.Close();
public class DialogueChoices : MonoBehaviour
{
    public const string PrefabResource = "UI/DialogueChoices";

    [Header("Parts")]
    public CanvasGroup group;
    public Button[] options;
    [Tooltip("Optional line above the replies — what the other person just said, with their name on top like a subtitle. Hidden when a conversation passes no line.")]
    public TMP_Text promptText;
    [Tooltip("Colour of the 1 / 2 / 3 key hint in front of each reply.")]
    public Color keyColour = new Color(0.91f, 0.76f, 0.35f, 1f);

    private static DialogueChoices s_inst;
    private Action<int> _onPick;
    private int _count;
    private bool _open;
    private bool _cursorSaved;
    private CursorLockMode _prevLock;
    private bool _prevVisible;
    private Coroutine _fade;
    private int _cancelIndex = -1;
    private Canvas _canvas;
    private Vector3 _lastPointer;
    private bool _syncPointer;

    public static bool IsOpen => s_inst != null && s_inst._open;
    // True on the frame the replies closed, so the Escape that picked "leave"
    // is not also read as "open the pause menu" by whoever updates after us.
    private static int s_closedFrame = -1;
    public static bool IsOpenOrJustClosed => IsOpen || Time.frameCount == s_closedFrame;

    // Shows the replies and waits for one. With no prefab the first reply is
    // taken, so a conversation can never hang on a missing asset.
    public static IEnumerator Ask(string[] replies, Action<int> picked)
    {
        return Ask(null, replies, picked);
    }

    // `prompt` is shown above the replies ("Merchant: What will it be?"), the
    // speaker's name split onto its own gold line like a subtitle. `cancelIndex`
    // is the reply Escape picks — the "leave" option — or -1 for none.
    public static IEnumerator Ask(string prompt, string[] replies, Action<int> picked, int cancelIndex = -1)
    {
        var ui = Get();
        if (ui == null || replies == null || replies.Length == 0) { picked?.Invoke(Mathf.Max(0, cancelIndex)); yield break; }
        int result = -1;
        ui._cancelIndex = cancelIndex;
        ui.SetPrompt(prompt);
        ui.Show(replies, i => result = i);
        while (result < 0)
        {
            if (ui == null) { result = 0; break; }
            yield return null;
        }
        picked?.Invoke(result);
    }

    public static void Close()
    {
        if (s_inst != null) s_inst.Hide();
    }

    private static DialogueChoices Get()
    {
        if (s_inst != null) return s_inst;
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null)
        {
            Debug.LogWarning("[DialogueChoices] Resources/" + PrefabResource + " is missing - taking the first reply.");
            return null;
        }
        var go = Instantiate(prefab);
        go.name = "[DialogueChoices]";
        s_inst = go.GetComponent<DialogueChoices>();
        return s_inst;
    }

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
        if (group != null) { group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false; }
        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] == null) continue;
            int idx = i;
            options[i].onClick.RemoveAllListeners();
            options[i].onClick.AddListener(() => Pick(idx));
            options[i].gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_open) RestoreCursor();
        if (s_inst == this) s_inst = null;
    }

    private void SetPrompt(string line)
    {
        if (promptText == null) return;
        bool has = !string.IsNullOrEmpty(line);
        promptText.gameObject.SetActive(has);
        if (!has) return;
        DialogueLine.Prepare(line, out string prefix, out string body);
        promptText.text = prefix + body;
    }

    private void Show(string[] replies, Action<int> onPick)
    {
        _onPick = onPick;
        _count = Mathf.Min(replies.Length, options.Length);
        string key = ColorUtility.ToHtmlStringRGB(keyColour);
        for (int i = 0; i < options.Length; i++)
        {
            if (options[i] == null) continue;
            bool on = i < _count;
            options[i].gameObject.SetActive(on);
            if (!on) continue;
            var label = options[i].GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = $"<color=#{key}><b>{i + 1}</b></color>   {replies[i]}";
        }

        if (!_cursorSaved) { _prevLock = Cursor.lockState; _prevVisible = Cursor.visible; _cursorSaved = true; }
        _open = true;
        if (EventSystem.current != null && _count > 0 && options[0] != null)
            EventSystem.current.SetSelectedGameObject(options[0].gameObject);
        _syncPointer = true;

        var am = AudioManager.Instance;
        if (am != null && am.HasEvent(AudioID.Dialogue_ChoiceShow)) am.PlayUI(AudioID.Dialogue_ChoiceShow);
        Fade(1f);
    }

    private void Update()
    {
        if (!_open) return;
        // Something else may lock the cursor every frame (the camera); a reply
        // has to stay clickable for as long as it is on screen.
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
        FollowPointer();

        for (int i = 0; i < _count; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Pick(i); return; }
        if (_cancelIndex >= 0 && _cancelIndex < _count && Input.GetKeyDown(KeyCode.Escape)) Pick(_cancelIndex);
    }

    // The lit reply follows the mouse. Unity ranks Selected above Highlighted,
    // so the first reply - pre-selected above for the keys and the pad - never
    // took the hover art under the mouse while the others did. The prefab now
    // gives Selected the same hover sprite, and pointing at a reply makes it
    // the selected one, so exactly one reply is lit whichever way it is chosen.
    private void FollowPointer()
    {
        Vector3 pointer = Input.mousePosition;
        if (!_syncPointer && pointer == _lastPointer) return;
        _syncPointer = false;
        _lastPointer = pointer;
        var es = EventSystem.current;
        if (es == null || (group != null && !group.interactable)) return;
        Camera cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
        for (int i = 0; i < _count; i++)
        {
            var option = options[i];
            if (option == null || !option.interactable) continue;
            if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)option.transform, pointer, cam)) continue;
            if (es.currentSelectedGameObject != option.gameObject) es.SetSelectedGameObject(option.gameObject);
            return;
        }
    }

    private void Pick(int i)
    {
        if (!_open) return;
        var am = AudioManager.Instance;
        if (am != null) am.PlayUI(AudioID.Dialogue_ChoiceSelect);
        var cb = _onPick;
        Hide();
        cb?.Invoke(i);
    }

    private void Hide()
    {
        if (!_open) return;
        _open = false;
        _onPick = null;
        _cancelIndex = -1;
        s_closedFrame = Time.frameCount;
        RestoreCursor();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Fade(0f);
    }

    private void RestoreCursor()
    {
        if (!_cursorSaved) return;
        _cursorSaved = false;
        Cursor.lockState = _prevLock;
        Cursor.visible = _prevVisible;
    }

    private void Fade(float to)
    {
        if (group == null) return;
        if (_fade != null) StopCoroutine(_fade);
        _fade = StartCoroutine(FadeRoutine(to));
    }

    private IEnumerator FadeRoutine(float to)
    {
        group.interactable = to > 0.5f;
        group.blocksRaycasts = to > 0.5f;
        float from = group.alpha;
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / 0.18f);
            yield return null;
        }
        group.alpha = to;
        if (to <= 0f)
            foreach (var o in options) if (o != null) o.gameObject.SetActive(false);
        _fade = null;
    }
}
