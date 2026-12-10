using UnityEngine;

// Tutorials taught by doing, not by reading.
//
// Every hint used to open the big tutorial panel: the game stopped, and a
// title and a paragraph of thirty or forty words waited to be read — for
// "you can dash", for "diamonds are currency", for everything. Players skim
// a wall like that, and what they skim they do not learn.
//
// Now a hint is a small card at the bottom of the screen: the keys to press,
// drawn as keys, and a handful of words. Nothing stops.
//
//   Action steps (move, dash, swing, throw, block, purify...) stay up until
//   the player actually does the thing, then tick themselves off with a check
//   mark and go. "Move" leads straight on to "Dash" once you have moved.
//
//   Info steps (diamonds, XP, anchors, alarms, buildings...) are one short
//   sentence that leaves on its own after a few seconds.
//
// Where a hint has a video clip in the hint library, the clip loops above the
// card while it is up. TutorialHints still decides WHEN a hint fires and that
// it fires only once; this decides how it is shown. A key not in the catalogue
// keeps the old panel.
public static class Tutor
{
    public enum Key { None, W, A, S, D, E, F, Q, Shift, LMB, RMB, Wheel, Drag }

    public static bool Handles(string key) => TutorDirector.Handles(key);

    public static void Show(string key, string fallbackText)
    {
        if (!Handles(key)) return;
        TutorDirector.Ensure().Enqueue(key, fallbackText);
    }
}
