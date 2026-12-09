using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A letter lying where its owner left it: beside a dead traveller, in a
// scout's pack, in a wounded man's hand.
//
// It does not glow and nothing marks it on the map. It is found because the
// player stopped to look at a scene that was worth stopping at, and the prompt
// only appears once they are standing over it. Reading it opens the page
// (LoreReader); folding the page files the entry in the codex.
public class LoreScroll : MonoBehaviour
{
    public string loreId;
    [Tooltip("Small line above the title on the page: where this was found.")]
    public string kickerKey = "LETTER_KICKER_ROAD";
    public float readRange = 2.2f;

    private bool _promptShown, _read;

    // A letter lies beside things that are also searched with E (a dead
    // scout's pack, a grave). Standing over the letter, the letter wins: the
    // other prompts step aside rather than both firing on one press.
    private static int s_nearFrame = -10;
    public static bool PlayerAtOne => Time.frameCount - s_nearFrame <= 1;

    private void Update()
    {
        if (_read) return;
        var pc = RegionEventSites.Player;
        if (pc == null) return;
        // Not while the world is stopped (pause, level-up choice, a tutorial
        // panel): the page would hand time back to the game behind the menu.
        bool near = RegionEventSites.InRange(pc.transform, transform.position, readRange)
                    && !LoreReader.IsOpen && !DialogueChoices.IsOpen && Time.timeScale > 0f;
        if (near) s_nearFrame = Time.frameCount;
        if (near != _promptShown)
        {
            _promptShown = near;
            if (GlobalHUD.Instance != null)
            {
                if (near) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_READ_LETTER"));
                else GlobalHUD.Instance.HidePrompt();
            }
        }
        if (near && Input.GetKeyDown(KeyCode.E)) Read();
    }

    public void Read()
    {
        if (_read) return;
        _read = true;
        _promptShown = false;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        string id = loreId;
        LoreReader.Open(id, LocalizationManager.Tr(kickerKey), () =>
        {
            LoreCodexManager.Unlock(id);
            RegionChronicle.Note(RegionChronicle.LetterRead);
            if (this != null) Destroy(gameObject);
        });
    }

    private void OnDisable()
    {
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
    }
}

// Which letters are still out there. A region never shows two copies of the
// same letter, never one the player has already read, and once all twelve are
// read the scenes that would have held a letter hold something else.
public static class LoreFinds
{
    private static readonly HashSet<string> s_placed = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook() => SceneManager.sceneLoaded += (s, _) => s_placed.Clear();

    public static bool AnyLeft
    {
        get
        {
            foreach (var id in LoreCodexManager.AllLoreIDs)
                if (!LoreCodexManager.IsUnlocked(id) && !s_placed.Contains(id)) return true;
            return false;
        }
    }

    // Reserves an unread letter for this region, or null if none is left.
    public static string Take()
    {
        var pool = new List<string>();
        foreach (var id in LoreCodexManager.AllLoreIDs)
            if (!LoreCodexManager.IsUnlocked(id) && !s_placed.Contains(id)) pool.Add(id);
        if (pool.Count == 0) return null;
        // The early chapters first, loosely: the first few letters a player
        // finds are drawn from the start of the list, so the story of the fall
        // comes before the footnotes about it.
        int span = Mathf.Min(pool.Count, 4);
        string pick = pool[Random.Range(0, span)];
        s_placed.Add(pick);
        return pick;
    }

    // Lays a letter down at `localOffset` under `root`. Returns null when every
    // letter has been read.
    public static LoreScroll Lay(GameObject scrollPrefab, Transform root, Vector3 localOffset, string kickerKey)
    {
        if (scrollPrefab == null || root == null) return null;
        string id = Take();
        if (id == null) return null;
        var go = RegionEventSites.PlaceSettled(scrollPrefab, root, localOffset, Random.Range(0f, 360f),
                                               0.85f, 0.01f, 0f, 0f, followSlope: true);
        if (go == null) return null;
        RegionEventSites.Quiet(go);
        var s = go.AddComponent<LoreScroll>();
        s.loreId = id;
        s.kickerKey = kickerKey;
        return s;
    }
}
