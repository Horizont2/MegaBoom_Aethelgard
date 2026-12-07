using UnityEngine;
using UnityEngine.SceneManagement;

// A boon that lasts for the rest of this region: the merchant's whetstone,
// padding and charm.
//
// Applied as a change on top of the player's own numbers and taken off again
// when the region ends — never by writing a fixed value — so it stacks
// correctly with the shop upgrades and the altar's blessings, which work on
// the same fields, and it can never leave the player permanently stronger.
public class RegionBoon : MonoBehaviour
{
    private PlayerController _pc;
    private float _damageBonus, _reductionBonus, _pickupAdded;

    public static RegionBoon For(PlayerController pc)
    {
        if (pc == null) return null;
        var b = pc.GetComponent<RegionBoon>();
        if (b == null) { b = pc.gameObject.AddComponent<RegionBoon>(); b._pc = pc; }
        return b;
    }

    public void AddDamage(float fraction)
    {
        if (_pc == null) return;
        _pc.globalDamageMultiplier += fraction;
        _damageBonus += fraction;
    }

    public void AddDamageReduction(float fraction)
    {
        if (_pc == null) return;
        float room = Mathf.Max(0f, 0.65f - _pc.damageReduction);   // never past the player's own cap (MAX_TOTAL_DR)
        float add = Mathf.Min(fraction, room);
        _pc.damageReduction += add;
        _reductionBonus += add;
    }

    public void ScalePickupRadius(float factor)
    {
        if (_pc == null) return;
        float add = _pc.pickupRadius * (factor - 1f);
        _pc.pickupRadius += add;
        _pickupAdded += add;
    }

    private void OnEnable() { SceneManager.sceneUnloaded += OnSceneUnloaded; }
    private void OnDisable() { SceneManager.sceneUnloaded -= OnSceneUnloaded; }

    // The region is over: the boons go with it, even if the player object
    // itself carries on into the next scene.
    private void OnSceneUnloaded(Scene s) { Destroy(this); }

    private void OnDestroy()
    {
        if (_pc == null) return;
        _pc.globalDamageMultiplier -= _damageBonus;
        _pc.damageReduction -= _reductionBonus;
        _pc.pickupRadius -= _pickupAdded;
        _damageBonus = _reductionBonus = _pickupAdded = 0f;
    }
}
