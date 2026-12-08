using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A torn map in a dead scout's pack, and the cache it points to.
//
// ==== THE SHAPE OF IT ====
//
// The scout's camp is not marked: it is found by walking the region, the way
// the reliquaries' remains are. Searching it hands over the map, and the map
// puts a buried chest on the minimap with the game's own "buried chest" icon —
// so the player now has somewhere to go that they chose to go to.
//
// At the spot a post marks the ground. Holding E digs, with the progress on the
// same bar the ritual braziers use, and taking a hit spoils the dig, so it is
// done in a quiet moment or not at all. The chest rises out of the hole. Some
// caches were never meant to be found: guards climb out of the ground around
// it, and the lid stays shut until they are dealt with.
public class ScoutCamp : MonoBehaviour
{
    public float searchRange = 3f;
    private bool _searched, _promptShown;

    private void Update()
    {
        if (_searched) return;
        var pc = RegionEventSites.Player;
        if (pc == null) return;
        bool near = RegionEventSites.InRange(pc.transform, transform.position, searchRange)
                    && !LoreScroll.PlayerAtOne && !LoreReader.IsOpen;

        if (near != _promptShown)
        {
            _promptShown = near;
            if (GlobalHUD.Instance != null)
            {
                if (near) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_SEARCH_CAMP"));
                else if (!LoreScroll.PlayerAtOne) GlobalHUD.Instance.HidePrompt();
            }
        }
        if (!near || !Input.GetKeyDown(KeyCode.E)) return;

        _searched = true;
        _promptShown = false;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Board_PaperTake);
        bool mapped = RegionEventsDirector.Instance != null && RegionEventsDirector.Instance.RevealTreasureNear(transform.position);
        if (!mapped)
        {
            // Already following a map (or nowhere to dig): the pack still had a
            // few diamonds in it, so searching is never for nothing.
            int found = Mathf.RoundToInt(6 * RegionEventSites.RewardScale());
            if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(found);
            if (GlobalHUD.Instance != null)
                GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("CAMP_LEFTOVERS", found), new Color(0.92f, 0.8f, 0.34f));
        }
    }

    private void OnDisable()
    {
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
    }
}
