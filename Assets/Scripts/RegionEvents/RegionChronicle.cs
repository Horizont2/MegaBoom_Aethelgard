using System.Collections.Generic;
using UnityEngine;

// What happened out there, kept until somebody in the camp has heard about it.
//
// Region events note the moments worth telling — the hunt survived, the
// altar that laughed, the man by the road who was or was not fed. Back in
// the camp, Elias brings up the one that matters most and the rest are let
// go: people remember a trip by its best story, not by its inventory.
//
// Stored in PlayerPrefs so it survives the scene change (and a quit between
// the region and the camp). Never more than a handful, newest kept.
public static class RegionChronicle
{
    public const string NightHuntWon      = "hunt_won";
    public const string NightHuntOutlived = "hunt_dawn";
    public const string AltarBlessed      = "altar_won";
    public const string AltarMocked       = "altar_lost";
    public const string TreasureDug       = "treasure";
    public const string RitualBroken      = "ritual";
    public const string MerchantTrade     = "merchant";
    public const string ScoutFed          = "scout_fed";
    public const string ScoutRefused      = "scout_refused";
    public const string WagonTrap         = "wagon_trap";
    public const string WagonLooted       = "wagon_quiet";
    public const string LetterRead        = "letter";
    public const string DeadEndFind       = "dead_end";

    private const string Key = "Chronicle_Pending";
    private const int Max = 8;

    public static void Note(string what)
    {
        if (string.IsNullOrEmpty(what)) return;
        var list = Read();
        list.Remove(what);
        list.Add(what);
        while (list.Count > Max) list.RemoveAt(0);
        PlayerPrefs.SetString(Key, string.Join(",", list));
        PlayerPrefs.Save();
    }

    public static List<string> Read()
    {
        string raw = PlayerPrefs.GetString(Key, "");
        var list = new List<string>();
        if (string.IsNullOrEmpty(raw)) return list;
        foreach (var s in raw.Split(',')) if (!string.IsNullOrEmpty(s)) list.Add(s);
        return list;
    }

    // A later moment can overrule an earlier one: the man refused at noon and
    // fed at dusk was, in the end, fed.
    public static void Forget(string what)
    {
        var list = Read();
        if (!list.Remove(what)) return;
        PlayerPrefs.SetString(Key, string.Join(",", list));
        PlayerPrefs.Save();
    }

    public static bool Has(string what) => Read().Contains(what);
    public static bool Any => !string.IsNullOrEmpty(PlayerPrefs.GetString(Key, ""));

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}
