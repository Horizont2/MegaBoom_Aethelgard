using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A merchant camped beside a road, with three things to sell.
//
// ==== WHAT HE IS FOR ====
//
// Everything the player carries in a region — wood, stone, food — is only worth
// something if they get it home: die and it is gone. He is the one place where
// that haul can be turned into something NOW. Spend twenty stone on a whetstone
// and the rest of the region is easier; trade wood for diamonds and that part of
// the haul is safe whatever happens next; or buy the map to a cache and go get
// more. It is the same choice every time — use it here, or carry it home — and
// that is a choice the game had nowhere else.
//
// He sells three of six wares, drawn when the camp is set up, each once. Prices
// are in the run's own resources (and diamonds for the map), shown in red when
// the player cannot afford them. The window is the game's own reply window, the
// conversation is staged like any other, and his boons last for this region.
public class WanderingMerchant : MonoBehaviour
{
    public enum Ware { Heal, Whetstone, TreasureMap, Charm, Padding, Exchange }
    public enum Currency { Wood, Stone, Food, Diamonds }

    private class Offer
    {
        public Ware ware;
        public Currency currency;
        public int price;
        public bool sold;
    }

    public float talkRange = 3.5f;

    private Transform _npc;
    private readonly List<Offer> _offers = new List<Offer>();
    private bool _promptShown, _trading, _greeted;

    public void Init(Transform npc)
    {
        _npc = npc;
        RollOffers();
    }

    private void RollOffers()
    {
        float scale = RegionEventSites.RewardScale();
        var pool = new List<Offer>
        {
            new Offer { ware = Ware.Heal,      currency = Currency.Food,     price = 12 },
            new Offer { ware = Ware.Whetstone, currency = Currency.Stone,    price = 20 },
            new Offer { ware = Ware.Charm,     currency = Currency.Wood,     price = 15 },
            new Offer { ware = Ware.Padding,   currency = Currency.Wood,     price = 25 },
            new Offer { ware = Ware.Exchange,  currency = Currency.Wood,     price = 30 },
        };
        // The map is the one ware that leads somewhere; it turns up half the
        // time, and only if there is no cache already waiting to be dug up.
        bool mapAllowed = RegionEventsDirector.Instance == null || !RegionEventsDirector.Instance.TreasureActive;
        if (mapAllowed && Random.value < 0.5f)
            _offers.Add(new Offer { ware = Ware.TreasureMap, currency = Currency.Diamonds, price = Mathf.RoundToInt(8 * scale) });

        while (_offers.Count < 3 && pool.Count > 0)
        {
            int i = Random.Range(0, pool.Count);
            _offers.Add(pool[i]);
            pool.RemoveAt(i);
        }
    }

    private void Update()
    {
        var pc = RegionEventSites.Player;
        if (pc == null || _npc == null) return;
        bool near = RegionEventSites.InRange(pc.transform, _npc.position, talkRange);

        if (_trading)
        {
            // He turns to whoever he is talking to, at a person's pace.
            Vector3 face = pc.transform.position - _npc.position; face.y = 0f;
            if (face.sqrMagnitude > 0.05f)
                _npc.rotation = Quaternion.RotateTowards(_npc.rotation, Quaternion.LookRotation(face), 140f * Time.deltaTime);
            // Walked off mid-trade: the stall closes behind them.
            if (!RegionEventSites.InRange(pc.transform, _npc.position, talkRange + 4f)) EndTrade();
            return;
        }

        if (near && !_promptShown)
        {
            _promptShown = true;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TRADE"));
        }
        else if (!near && _promptShown)
        {
            _promptShown = false;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        }

        if (near && Input.GetKeyDown(KeyCode.E) && !DialogueChoices.IsOpen) StartCoroutine(Trade(pc));
    }

    private IEnumerator Trade(PlayerController pc)
    {
        _trading = true;
        _promptShown = false;
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        ConversationStage.Begin(_npc, keepHud: true);   // the backpack stays on screen while trading
        if (TutorialHints.Instance != null)
            TutorialHints.Instance.ShowIfNew("REGION_MERCHANT", LocalizationManager.Tr("HINT_MERCHANT"));

        string line = LocalizationManager.Tr(_greeted ? "MERCHANT_AGAIN" : "MERCHANT_GREET");
        _greeted = true;

        while (true)
        {
            var live = _offers.FindAll(o => !o.sold);
            if (live.Count == 0)
            {
                int bye = 0;
                yield return StartCoroutine(DialogueChoices.Ask(LocalizationManager.Tr("MERCHANT_SOLD_OUT"),
                    new[] { LocalizationManager.Tr("MERCHANT_FAREWELL") }, i => bye = i, 0));
                break;
            }

            var labels = new string[live.Count + 1];
            for (int i = 0; i < live.Count; i++) labels[i] = Label(live[i]);
            labels[live.Count] = LocalizationManager.Tr("MERCHANT_LEAVE");

            int pick = -1;
            yield return StartCoroutine(DialogueChoices.Ask(line, labels, i => pick = i, live.Count));
            if (pick < 0 || pick >= live.Count) break;

            Offer o = live[pick];
            if (!CanAfford(o))
            {
                line = LocalizationManager.Tr("MERCHANT_POOR");
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Error);
                continue;
            }
            Pay(o);
            o.sold = true;
            Deliver(o, pc);
            line = LocalizationManager.Tr("MERCHANT_SOLD");
        }
        EndTrade();
    }

    private void EndTrade()
    {
        StopAllCoroutines();
        DialogueChoices.Close();
        ConversationStage.End();
        _trading = false;
        _promptShown = false;
    }

    private void OnDisable()
    {
        if (_trading) EndTrade();
        if (_promptShown && GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        _promptShown = false;
    }

    // ---- wares ----

    private static string WareName(Ware w) => LocalizationManager.Tr(w switch
    {
        Ware.Heal => "WARE_HEAL",
        Ware.Whetstone => "WARE_WHETSTONE",
        Ware.TreasureMap => "WARE_MAP",
        Ware.Charm => "WARE_CHARM",
        Ware.Padding => "WARE_PADDING",
        _ => "WARE_EXCHANGE",
    }, ExchangeDiamonds());

    private static int ExchangeDiamonds() => Mathf.RoundToInt(6 * RegionEventSites.RewardScale());

    private string Label(Offer o)
    {
        string cost = LocalizationManager.Tr(o.currency switch
        {
            Currency.Wood => "COST_WOOD",
            Currency.Stone => "COST_STONE",
            Currency.Food => "COST_FOOD",
            _ => "COST_DIAMONDS",
        }, o.price);
        if (!CanAfford(o)) cost = $"<color=#D9644F>{cost}</color>";
        // Name and price on the first line, what it does underneath, smaller —
        // one long line wrapped and pushed the price out of sight.
        string full = WareName(o.ware), name = full, what = null;
        int open = full.IndexOf(" (", System.StringComparison.Ordinal);
        int close = full.LastIndexOf(')');
        if (open > 0 && close > open)
        {
            name = full.Substring(0, open);
            what = full.Substring(open + 2, close - open - 2);
        }
        return what == null
            ? $"{name}  —  {cost}"
            : $"{name}  —  {cost}\n<size=72%><color=#DDD6C6>{what}</color></size>";
    }

    private static bool CanAfford(Offer o)
    {
        var rm = ResourceManager.Instance;
        if (rm == null) return false;
        return o.currency switch
        {
            Currency.Wood => rm.runWood >= o.price,
            Currency.Stone => rm.runStone >= o.price,
            Currency.Food => rm.runFood >= o.price,
            _ => rm.CanAffordDiamonds(o.price),
        };
    }

    private static void Pay(Offer o)
    {
        var rm = ResourceManager.Instance;
        if (rm == null) return;
        switch (o.currency)
        {
            case Currency.Wood: rm.runWood -= o.price; break;
            case Currency.Stone: rm.runStone -= o.price; break;
            case Currency.Food: rm.runFood -= o.price; break;
            default: rm.SpendDiamonds(o.price); break;
        }
        RegionChronicle.Note(RegionChronicle.MerchantTrade);
        rm.UpdateUI();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUI(AudioID.UI_Purchase);
    }

    private void Deliver(Offer o, PlayerController pc)
    {
        Color gold = new Color(0.92f, 0.8f, 0.34f);
        switch (o.ware)
        {
            case Ware.Heal:
                if (pc != null) pc.Heal(pc.maxHealth);
                break;
            case Ware.Whetstone:
                RegionBoon.For(pc)?.AddDamage(0.15f);
                break;
            case Ware.Charm:
                RegionBoon.For(pc)?.ScalePickupRadius(1.6f);
                break;
            case Ware.Padding:
                RegionBoon.For(pc)?.AddDamageReduction(0.10f);
                break;
            case Ware.Exchange:
                if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(ExchangeDiamonds());
                break;
            case Ware.TreasureMap:
                bool placed = RegionEventsDirector.Instance != null
                              && RegionEventsDirector.Instance.RevealTreasureNear(pc != null ? pc.transform.position : transform.position);
                if (!placed)
                {
                    // Nowhere in this region to put the cache: he takes the map back.
                    if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(o.price);
                    o.sold = false;
                    if (GlobalHUD.Instance != null)
                        GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("MERCHANT_MAP_REFUND"), gold);
                    return;
                }
                break;
        }
        if (GlobalHUD.Instance != null)
            GlobalHUD.Instance.ShowPickupPopup(LocalizationManager.Tr("MERCHANT_BOUGHT", WareName(o.ware)), gold);
    }
}
