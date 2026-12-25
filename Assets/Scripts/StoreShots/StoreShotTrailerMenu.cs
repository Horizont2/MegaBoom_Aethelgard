#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Tools > Hollow Siege > Store Shots > Trailer takes — the takes for the launch
// trailer and the vertical shorts (StoreShotDirector.Trailer.cs).
//
// The run itself is the store-shot run: the same save backup, the same Game
// view at 1920x1080, the same queue of sessions, the same output folder
// (StoreShots/<date>_<language>/). Only the shots differ. This file sits with
// the store-shot scripts rather than in Assets/Editor, so it reaches the
// menu's queue through its one entry point by name.
public static class StoreShotTrailerMenu
{
    private const string Root = "Tools/Hollow Siege/Store Shots/Trailer takes/";

    [MenuItem(Root + "All trailer sessions", false, 100)]
    private static void All() => Run(StoreShotPlan.Trailer.Select(s => s.id).ToArray());

    [MenuItem(Root + "Camp: the forge goes up, five levels, dusk", false, 120)]
    private static void Camp() => Run("tr_camp");

    [MenuItem(Root + "Kingdom map: armies on the march", false, 121)]
    private static void Map() => Run("tr_map");

    [MenuItem(Root + "Forest: horde, rising dead, Bone Woodsman", false, 122)]
    private static void Forest() => Run("tr_forest");

    [MenuItem(Root + "Autumn: Iron Sentinel, dusk flight", false, 123)]
    private static void Autumn() => Run("tr_autumn");

    [MenuItem(Root + "Winter: totem, ice lake, warrior", false, 124)]
    private static void Winter() => Run("tr_winter");

    [MenuItem(Root + "Abyss: the Abyss Herald", false, 125)]
    private static void Abyss() => Run("tr_abyss");

    [MenuItem(Root + "Castle: the castle and the Pale King", false, 126)]
    private static void Castle() => Run("tr_castle");

    private static void Run(params string[] ids)
    {
        if (!EditorUtility.DisplayDialog("Trailer takes",
                $"{ids.Length} trailer session(s).\n\n" +
                "Every take is filmed at 60 fps in full HD, landscape and portrait, usually twice. " +
                "That is slow work for the editor: plan on 10 to 25 minutes a session, about two hours for all seven. " +
                "The game runs slower than real time while it is filmed; the takes come out smooth.\n\n" +
                "No sound is recorded. The files and _takes.json, which lists them, go to the same StoreShots folder as the store set.",
                "Continue", "Cancel")) return;

        Type menu = Type.GetType("StoreShotsMenu, Assembly-CSharp-Editor");
        MethodInfo begin = menu?.GetMethod("Begin", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (begin == null)
        {
            EditorUtility.DisplayDialog("Trailer takes",
                "The Store Shots menu (Assets/Editor/StoreShotsMenu.cs) was not found, so the run cannot start.", "OK");
            return;
        }
        begin.Invoke(null, new object[] { ids, StoreShotPlan.TrailerMode });
    }
}
#endif
