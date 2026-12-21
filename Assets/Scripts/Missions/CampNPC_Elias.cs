using UnityEngine;
using TMPro;
using System.Collections;

public class CampNPC_Elias : MonoBehaviour
{
    [Header("UI & Objects")]
    public TextMeshProUGUI subtitleText;
    public float typingSpeed = 0.04f;

    [Header("Features")]
    public GameObject exclamationMark;
    public GameObject mapTableObject;

    [Header("Dialogue Settings")]
    public float dialogueBreakDistance = 7f;

    private Transform playerTransform;
    private bool _remarked;
    private bool _remarking;   // a passing remark, not a conversation: walking on does not cut it

    private bool isPlayerInRange = false;
    private bool isTalking = false;
    // Ownership token for the WHOLE conversation on the shared subtitle label
    // (CampDirector's intro drives the same TMP). Claimed once per conversation;
    // if another conversation claims a newer one, this whole sequence goes quiet.
    private int _subtitleSeq;
    private float stateCheckTimer = 0f;
    // Optional companion — if present, we pause its patrol during dialogue.
    private NPCPatroller patroller;

    private string[] idlePhrases = new string[]
    {
        "Elias: The Blight never sleeps. Neither should we.",
        "Elias: Keep your blade sharp. The outlands are unforgiving.",
        "Elias: I smell ash on the wind today...",
        "Elias: If you find any ancient scrolls out there, bring them to me.",
        "Elias: Aethelgard will rise again. I feel it."
    };

    private void Start()
    {
        UpdateNPCState();

        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) playerTransform = pObj.transform;

        patroller = GetComponent<NPCPatroller>();
    }

    private void Update()
    {
        // Back from a region with something to tell: he brings it up himself
        // as the player comes past, once per visit. Not a conversation — no
        // camera, no prompt to press — just a man who heard the news.
        if (!isTalking && !_remarked && playerTransform != null && RegionChronicle.Any
            && !CampDirector.IsPlaying && !ConversationStage.IsActive && !DialogueChoices.IsOpen
            && Vector3.Distance(transform.position, playerTransform.position) < 6.5f)
        {
            _remarked = true;
            StartCoroutine(RemarkRoutine());
        }

        if (!isTalking)
        {
            stateCheckTimer += Time.deltaTime;
            if (stateCheckTimer >= 1f)
            {
                stateCheckTimer = 0f;
                UpdateNPCState();
            }
        }
        else if (!_remarking)
        {
            if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) > dialogueBreakDistance)
            {
                InterruptDialogue();
            }
        }

        if (isPlayerInRange && !isTalking && Input.GetKeyDown(KeyCode.E))
        {
            if (patroller != null) patroller.HoldPosition = true;
            StartCoroutine(EliasDialogueRoutine());
        }
        // Keep patroller frozen while dialogue is active so Elias doesn't
        // walk off mid-sentence.
        if (patroller != null) patroller.HoldPosition = isTalking;
    }

    private void UpdateNPCState()
    {
        int lodgeLevel = PlayerPrefs.GetInt("SaveBld_ScoutsLodge", 1);
        if (mapTableObject != null)
        {
            mapTableObject.SetActive(lodgeLevel >= 2);
        }

        if (exclamationMark != null)
        {
            exclamationMark.SetActive(HasPendingDialogue());
        }
    }

    // The ending runs inside the camp scene, after this marker was set in
    // Start; it calls this so the "!" appears over Elias for his farewell.
    public void RefreshMarker()
    {
        if (exclamationMark != null && !isTalking) exclamationMark.SetActive(HasPendingDialogue());
    }

    private bool HasPendingDialogue()
    {
        int lodgeLvl = PlayerPrefs.GetInt("SaveBld_ScoutsLodge", 1);
        int conqueredCount = PlayerPrefs.GetInt("TotalConqueredRegions", 0);

        if (PlayerPrefs.GetInt(VictoryEndingSequence.EpiloguePendingKey, 0) == 1) return true;
        if (lodgeLvl == 1 && PlayerPrefs.GetInt("Elias_Intro", 0) == 0) return true;
        if (lodgeLvl == 2 && PlayerPrefs.GetInt("Elias_TableBuilt", 0) == 0
            && PlayerPrefs.GetInt("MapOpenedOnce", 0) == 0) return true;
        if (PlayerPrefs.GetInt("MapOpenedOnce", 0) == 1 && PlayerPrefs.GetInt("Elias_Helmet", 0) == 0) return true;
        if (conqueredCount >= 1 && PlayerPrefs.GetInt("Elias_WarChest", 0) == 0) return true;
        if (conqueredCount >= 1 && PlayerPrefs.GetInt("Elias_Lore1", 0) == 0 && !PutOff("Elias_Lore1")) return true;
        if (conqueredCount >= 4 && PlayerPrefs.GetInt("Elias_Lore2", 0) == 0 && !PutOff("Elias_Lore2")) return true;
        if (lodgeLvl == 3 && PlayerPrefs.GetInt("Elias_DesertBuilt", 0) == 0) return true;
        if (conqueredCount >= 10 && PlayerPrefs.GetInt("Elias_Lore3", 0) == 0 && !PutOff("Elias_Lore3")) return true;
        if (lodgeLvl == 4 && PlayerPrefs.GetInt("Elias_WinterBuilt", 0) == 0) return true;
        if (conqueredCount >= 20 && PlayerPrefs.GetInt("Elias_Lore4", 0) == 0 && !PutOff("Elias_Lore4")) return true;
        if (FinalRegionOpen() && PlayerPrefs.GetInt("Elias_Lore5", 0) == 0 && !PutOff("Elias_Lore5")) return true;

        return false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        // Always remember the player is here — a talk or a remark in progress
        // only holds the prompt back; the end of it shows the prompt again.
        isPlayerInRange = true;
        if (!isTalking && GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TALK_ELIAS"));
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        }
    }

    // ==== "NOT NOW" ====
    //
    // A lore talk can be put off. It is remembered for this visit to the camp
    // only, so it does not block the next story beat, and it is offered again
    // the next time the player comes back.
    private static readonly System.Collections.Generic.HashSet<string> s_putOff = new System.Collections.Generic.HashSet<string>();
    private static bool PutOff(string beat) => s_putOff.Contains(beat);

    // True while the final region (RegionData.isFinalRegion) is open but not
    // yet taken — the moment the road to the Throne Room is clear.
    private static bool FinalRegionOpen()
    {
        var mpm = MapProgressionManager.Instance;
        if (mpm == null || mpm.allRegionsInGame == null) return false;
        foreach (var r in mpm.allRegionsInGame)
        {
            if (r == null || !r.isFinalRegion) continue;
            return PlayerPrefs.GetInt("RegionState_" + r.regionID, 0) == (int)RegionState.Available;
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ForgetPutOffOnSceneChange()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (sc, _) => { if (sc.name == "CampScene") s_putOff.Clear(); };
    }

    // Shows the player's replies and returns the pick through `picked`.
    private IEnumerator Ask(System.Action<int> picked, params string[] replies)
    {
        var shown = new string[replies.Length];
        for (int i = 0; i < replies.Length; i++) shown[i] = LocalizationManager.Tr(replies[i]);
        yield return StartCoroutine(DialogueChoices.Ask(shown, picked));
    }

    // Offers to hear the rest of a lore talk. Returns through `wantsMore`.
    private IEnumerator OfferMore(string beat, System.Action<bool> wantsMore)
    {
        int pick = 0;
        yield return StartCoroutine(Ask(i => pick = i, "Tell me more.", "Not now, Elias."));
        if (pick == 1)
        {
            s_putOff.Add(beat);
            yield return StartCoroutine(ShowSubtitle("Elias: Another time, then.", 2.2f));
        }
        wantsMore(pick == 0);
    }

    private IEnumerator SmoothFacePlayer()
    {
        float t = 0f;
        while (t < 0.5f && playerTransform != null)
        {
            t += Time.deltaTime;
            Vector3 dir = playerTransform.position - transform.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime);
            yield return null;
        }
    }

    private IEnumerator EliasDialogueRoutine()
    {
        isTalking = true;
        _subtitleSeq = SubtitleGuard.Claim(); // own the shared label for this whole talk
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        if (exclamationMark != null) exclamationMark.SetActive(false);

        // Turn to face the player SMOOTHLY instead of snapping (robotic).
        if (playerTransform != null) StartCoroutine(SmoothFacePlayer());

        int lodgeLvl = PlayerPrefs.GetInt("SaveBld_ScoutsLodge", 1);
        int conqueredCount = PlayerPrefs.GetInt("TotalConqueredRegions", 0);

        // ==== "TALK TO ELIAS" GOT THE WRONG CONVERSATION FIRST ====
        //
        // The "new table is perfect, go use it" beat is only meaningful before
        // the player has used the table. Someone who built the lodge and went
        // straight to the table never heard it, so it was still queued — and it
        // sits ahead of the helmet beat the guide was sending them for. They
        // walked up to Elias as told, got told to go to a table they had just
        // used, and had to come back a second time for the real reason.
        // Once the map has been opened, that beat is spent.
        if (PlayerPrefs.GetInt("MapOpenedOnce", 0) == 1 && PlayerPrefs.GetInt("Elias_TableBuilt", 0) == 0)
            PlayerPrefs.SetInt("Elias_TableBuilt", 1);

        // Every story beat below is staged as a conversation (camera, letterbox,
        // looks and nods — see ConversationStage). The idle one-liner at the
        // end is not: a passing remark should not take the camera away.
        // His farewell, the first time he is spoken to after the ending
        // (VictoryEndingSequence leaves the note). It outranks everything: the
        // war is over, and he says so before anything else.
        if (PlayerPrefs.GetInt(VictoryEndingSequence.EpiloguePendingKey, 0) == 1)
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: So it is done. I watched the mist lift from the map table — province by province, all the way to the throne.", 5f));
            yield return StartCoroutine(ShowSubtitle("Elias: I drew these borders once, for a king who is gone. I think I will draw them again. For whoever comes after us.", 5f));
            yield return StartCoroutine(ShowSubtitle(conqueredCount >= 24
                ? "Elias: Every province on my map is ours. I never thought I would live to ink that."
                : "Elias: There is still land out there that has not heard the news. Take your time with it. It is ours now.", 4.5f));
            PlayerPrefs.SetInt(VictoryEndingSequence.EpiloguePendingKey, 0);
        }
        else if (lodgeLvl == 1 && PlayerPrefs.GetInt("Elias_Intro", 0) == 0)
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: Listen closely. This camp won't survive on scraps forever.", 3.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: The skeletons you fought? They are the cursed remains of Aethelgard's royal guard.", 4.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: Centuries ago, the Ashen Blight ruined this kingdom. We must reclaim the 24 lost provinces.", 5f));
            int pick = 0;
            yield return StartCoroutine(Ask(i => pick = i, "We'll take them back.", "Twenty-four? That's madness."));
            yield return StartCoroutine(ShowSubtitle(pick == 0
                ? "Elias: One province at a time. And it starts with this camp."
                : "Elias: Madness is sitting here and waiting for the Blight to reach us.", 3.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: Build me a drafting table here later, and I will chart a safe path to the forests.", 4.5f));
            PlayerPrefs.SetInt("Elias_Intro", 1);
        }
        else if (lodgeLvl >= 2 && PlayerPrefs.GetInt("Elias_TableBuilt", 0) == 0)
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: The new table is perfect. I've charted the first 8 regions on the map behind me.", 4f));
            yield return StartCoroutine(ShowSubtitle("Elias: Interact with the table to plan your assaults. We need those territories back.", 4.5f));
            PlayerPrefs.SetInt("Elias_TableBuilt", 1);
        }
        // The helmet purse, and it comes BEFORE the first sortie on purpose.
        //
        // It used to sit after the first conquest, which taught the player that
        // gear can be upgraded only once they had already fought a region
        // without upgrading any. Putting it here — the map is charted, the
        // target is picked, they have not left yet — means the lesson arrives
        // at the one moment it is useful, and it reads as Elias equipping
        // someone he is about to send into danger rather than as a consolation
        // prize for surviving.
        else if (PlayerPrefs.GetInt("MapOpenedOnce", 0) == 1 && PlayerPrefs.GetInt("Elias_Helmet", 0) == 0)
        {
            ConversationStage.Begin(transform);
            // Covers the first temper (80) with a little to spare. Not a purse —
            // enough to act on, not enough to skip the shop's economy entirely.
            const int purse = 120;
            yield return StartCoroutine(ShowSubtitle("Elias: Before you go. You are planning to walk into that province bare-headed, and I would rather not bury you.", 4.5f));
            int pick = 0;
            yield return StartCoroutine(Ask(i => pick = i, "I can handle myself.", "Thank you, Elias."));
            yield return StartCoroutine(ShowSubtitle(pick == 0
                ? "Elias: I have buried people who could handle themselves. Humour an old man."
                : "Elias: Thank me by coming back.", 3.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: The smith at the market will temper what you already carry. It costs less than you think and it holds between runs.", 4.5f));
            if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(purse);
            yield return StartCoroutine(ShowSubtitle(
                LocalizationManager.Tr("ELIAS_HELMET_GIVE", purse), 5f));
            PlayerPrefs.SetInt("Elias_Helmet", 1);
            // Arms the guided upgrade. The shop's tutorial director only exists
            // while this is set, so the walkthrough cannot ambush a player who
            // wandered into the shop for their own reasons.
            PlayerPrefs.SetInt(ShopTutorialDirector.PP_ACTIVE, 1);
            PlayerPrefs.Save();
        }
        // The war chest. Deliberately sits BEFORE the Lore1 beat so the first
        // thing Elias does after the player's first conquest is hand them the
        // means to take the next region — the guide plate has just sent them
        // here for exactly this, and a lore aside instead of the promised purse
        // would read as the quest lying.
        else if (conqueredCount >= 1 && PlayerPrefs.GetInt("Elias_WarChest", 0) == 0)
        {
            ConversationStage.Begin(transform);
            int purse = WarChestAmount();
            yield return StartCoroutine(ShowSubtitle("Elias: One province back. That changes what we can attempt next.", 3.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: The Whispering Thicket is next on my charts, and it is no place to walk into alone.", 4.5f));
            int pick = 0;
            yield return StartCoroutine(Ask(i => pick = i, "I'll raise a company.", "I work better alone."));
            yield return StartCoroutine(ShowSubtitle(pick == 0
                ? "Elias: Good. Coin is easier to replace than you are."
                : "Elias: Then at least let them walk in ahead of you.", 3.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: So don't. Raise the barracks, put coin in willing hands, and send them in your stead.", 4.5f));
            // Grant BEFORE the closing line, so the toast lands while he is
            // still talking about it rather than after he has finished.
            if (ResourceManager.Instance != null) ResourceManager.Instance.AddDiamonds(purse);
            yield return StartCoroutine(ShowSubtitle(
                LocalizationManager.Tr("ELIAS_WARCHEST_GIVE", purse, MercenaryRoster.GuideSquadSize), 5f));
            PlayerPrefs.SetInt("Elias_WarChest", 1);
        }
        else if (conqueredCount >= 1 && PlayerPrefs.GetInt("Elias_Lore1", 0) == 0 && !PutOff("Elias_Lore1"))
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: You survived your first conquest. I knew you had the spark.", 3.5f));
            bool more = true;
            yield return StartCoroutine(OfferMore("Elias_Lore1", m => more = m));
            if (more)
            {
                yield return StartCoroutine(ShowSubtitle("Elias: Did you notice the black ash falling in the woods? That is the physical form of the Blight.", 4.5f));
                yield return StartCoroutine(ShowSubtitle("Elias: It corrupts the land and the minds of those who fall in battle. Stay vigilant.", 4.5f));
                PlayerPrefs.SetInt("Elias_Lore1", 1);
            }
        }
        else if (conqueredCount >= 4 && PlayerPrefs.GetInt("Elias_Lore2", 0) == 0 && !PutOff("Elias_Lore2"))
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: You fight like a demon. It reminds me of the old days...", 3.5f));
            bool more = true;
            yield return StartCoroutine(OfferMore("Elias_Lore2", m => more = m));
            if (more)
            {
                yield return StartCoroutine(ShowSubtitle("Elias: I wasn't always a ragged scout. I was the Chief Cartographer of Aethelgard.", 4f));
                yield return StartCoroutine(ShowSubtitle("Elias: I drew the very borders you now bleed to reclaim. It breaks my heart to see them ruined.", 4.5f));
                PlayerPrefs.SetInt("Elias_Lore2", 1);
            }
        }
        else if (lodgeLvl >= 3 && PlayerPrefs.GetInt("Elias_DesertBuilt", 0) == 0)
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: The alchemical lab is complete. The reagents cleared the faded ink on the parchments.", 4.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: The Autumn Vales are now open to you. The woods there have burned to rust, and the dust hides more than leaves.", 4.5f));
            PlayerPrefs.SetInt("Elias_DesertBuilt", 1);
        }
        else if (conqueredCount >= 10 && PlayerPrefs.GetInt("Elias_Lore3", 0) == 0 && !PutOff("Elias_Lore3"))
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: We are pushing them back. The Blight recedes where you walk.", 3.5f));
            bool more = true;
            yield return StartCoroutine(OfferMore("Elias_Lore3", m => more = m));
            if (more)
            {
                yield return StartCoroutine(ShowSubtitle("Elias: But the deeper you go into the Wastes, the older the magic gets. Do not underestimate them.", 4.5f));
                PlayerPrefs.SetInt("Elias_Lore3", 1);
            }
        }
        else if (lodgeLvl >= 4 && PlayerPrefs.GetInt("Elias_WinterBuilt", 0) == 0)
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: The astrolabe is calibrated. I can finally chart a path through the magical blizzards.", 4.5f));
            yield return StartCoroutine(ShowSubtitle("Elias: The Northern Peaks are unlocked. The entire map of Aethelgard is restored.", 4f));
            PlayerPrefs.SetInt("Elias_WinterBuilt", 1);
        }
        else if (conqueredCount >= 20 && PlayerPrefs.GetInt("Elias_Lore4", 0) == 0 && !PutOff("Elias_Lore4"))
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: You are so close. Only the harshest lands remain.", 3.5f));
            bool more = true;
            yield return StartCoroutine(OfferMore("Elias_Lore4", m => more = m));
            if (more)
            {
                yield return StartCoroutine(ShowSubtitle("Elias: The King's personal guard fell in those mountains. They are ruthless. Prepare yourself.", 4.5f));
                PlayerPrefs.SetInt("Elias_Lore4", 1);
            }
        }
        // His last word before the end: the road to the Throne Room is open
        // (the final region is Available), and he knew the man who waits there.
        else if (FinalRegionOpen() && PlayerPrefs.GetInt("Elias_Lore5", 0) == 0 && !PutOff("Elias_Lore5"))
        {
            ConversationStage.Begin(transform);
            yield return StartCoroutine(ShowSubtitle("Elias: The Gates of Ruin have fallen. Nothing stands between you and the Throne Room now.", 4f));
            bool more = true;
            yield return StartCoroutine(OfferMore("Elias_Lore5", m => more = m));
            if (more)
            {
                yield return StartCoroutine(ShowSubtitle("Elias: The Pale King was one of ours once. A knight of our own banner — I marked his post on my maps myself.", 5f));
                yield return StartCoroutine(ShowSubtitle("Elias: If anything of that man is left under the crown, he will remember. Do not let it stay your hand. End the order.", 5f));
                PlayerPrefs.SetInt("Elias_Lore5", 1);
            }
        }
        else
        {
            string randomPhrase = idlePhrases[Random.Range(0, idlePhrases.Length)];
            yield return StartCoroutine(ShowSubtitle(randomPhrase, 3f));
        }

        PlayerPrefs.Save();
        // Guarantee the label is clear when the talk ends (belt-and-suspenders
        // against a line left on screen).
        if (subtitleText != null && SubtitleGuard.Owns(_subtitleSeq))
        {
            subtitleText.text = "";
            subtitleText.ForceMeshUpdate();
        }
        isTalking = false;
        ConversationStage.End();
        UpdateNPCState();

        MissionBoardMarker board = FindFirstObjectByType<MissionBoardMarker>();
        if (board != null) board.UpdateMarkerState();

        if (isPlayerInRange && GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TALK_ELIAS"));
    }

    // ==== WHAT HE HEARD ====
    //
    // One remark, about the thing that mattered most out there, in his own
    // words; two ways of saying each so a second visit is not a recording.
    // Order is weight: a man fed or left by the road outranks a cart looted,
    // and the letter gets its own short line after whatever came first.
    private static readonly (string id, string[] lines)[] s_remarks =
    {
        (RegionChronicle.ScoutFed, new[] {
            "Elias: A scout limped in at dawn, swearing a stranger shared food with him on the road. I think I know which stranger.",
            "Elias: Word travels faster than the dead. They say you fed a wounded man on the road. Good. We are not the Blight." }),
        (RegionChronicle.ScoutRefused, new[] {
            "Elias: A patrol passed a wounded man on your road. Too late to help him, they said. Hard times make hard choices. I only hope we never get used to them.",
            "Elias: You came back with full sacks. Some on that road came back with nothing at all." }),
        (RegionChronicle.RitualBroken, new[] {
            "Elias: The standing stones by the old road. That fire was yours? I saw the sky go clean over there.",
            "Elias: You broke a curse out there. I can smell the ash of it on you. Sit by the fire tonight; it will pass." }),
        (RegionChronicle.NightHuntWon, new[] {
            "Elias: You killed the thing that hunted you in the dark. I heard the howling stop. So did the whole camp.",
            "Elias: A pack led by one of the old guard, and you put him down. Aethelgard used to sing songs about less." }),
        (RegionChronicle.NightHuntOutlived, new[] {
            "Elias: Something hunted you all night and you are still standing. Sometimes outlasting it is the whole of the victory.",
            "Elias: You have the look of someone who did not sleep. The dead walked your trail, didn't they? Eat. Then rest." }),
        (RegionChronicle.WagonTrap, new[] {
            "Elias: A cart on its side and nobody about. Old bait, that. The dead learned it from the bandits. Glad you were quicker.",
            "Elias: Those goods came out of an ambush, not a market. Next time, look at the ground around a wreck before you touch it." }),
        (RegionChronicle.TreasureDug, new[] {
            "Elias: You dug up a cache from a dead man's map. Every scout buries something and hopes no one else reads his maps. You did him a kindness.",
            "Elias: Mud to the elbows. You found what the map promised, then? Maps rarely keep their promises." }),
        (RegionChronicle.AltarMocked, new[] {
            "Elias: A fate-stone took your diamonds and laughed at you? It laughed at kings too. Do not take it personally.",
            "Elias: You gambled at a fate-stone. I know that look. Everyone wears it after." }),
        (RegionChronicle.AltarBlessed, new[] {
            "Elias: You came back from a fate-stone smiling. That happens less often than the stories say. Don't tell the others.",
            "Elias: The fate-stone was kind to you. Be careful. It remembers its debts." }),
        (RegionChronicle.LetterRead, new[] {
            "Elias: You found one of the old letters out there. Bring it to my table some evening. I'd like to read it by candlelight.",
            "Elias: Another page of Aethelgard, carried home. You are rebuilding more than walls, you know." }),
        (RegionChronicle.DeadEndFind, new[] {
            "Elias: You followed a road to where it ends. Most turn back. That is where the forgotten things are.",
            "Elias: Roads that go nowhere were made to go somewhere, once. I'm glad someone still walks them." }),
        (RegionChronicle.WagonLooted, new[] {
            "Elias: A wrecked cart and nobody waiting by it? You were lucky. Don't count on that twice." }),
        (RegionChronicle.MerchantTrade, new[] {
            "Elias: You traded with a merchant out there? Mad, to sell where the dead walk. Or braver than all of us.",
            "Elias: Bought from a wandering trader, did you? Check the whetstone isn't painted wood." }),
    };

    private const string LetterAside = "Elias: And you found one of the old letters. Keep it safe. There are not many left.";

    private IEnumerator RemarkRoutine()
    {
        var heard = RegionChronicle.Read();
        string firstId = null, line = null;
        foreach (var r in s_remarks)
        {
            if (!heard.Contains(r.id)) continue;
            firstId = r.id;
            line = r.lines[Random.Range(0, r.lines.Length)];
            break;
        }
        if (line == null) yield break;

        isTalking = true;
        _remarking = true;
        _subtitleSeq = SubtitleGuard.Claim();
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        if (playerTransform != null) StartCoroutine(SmoothFacePlayer());

        yield return StartCoroutine(ShowSubtitle(line, 4.2f));
        // Only now is the news told; a remark lost to a scene change is kept
        // for the next visit.
        RegionChronicle.Clear();
        if (firstId != RegionChronicle.LetterRead && heard.Contains(RegionChronicle.LetterRead))
            yield return StartCoroutine(ShowSubtitle(LetterAside, 3.4f));

        if (subtitleText != null && SubtitleGuard.Owns(_subtitleSeq))
        {
            subtitleText.text = "";
            subtitleText.ForceMeshUpdate();
        }
        _remarking = false;
        isTalking = false;
        UpdateNPCState();
        if (isPlayerInRange && GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TALK_ELIAS"));
    }

    // What Elias hands over after the first region, in diamonds.
    //
    // Read from the actual price list rather than typed in, because the whole
    // promise of this quest is "this is enough". A designer retuning the
    // militia's hire cost would otherwise silently turn the purse into not
    // quite enough, and the failure would surface as a player stuck one
    // purchase short of an objective the game had just handed them.
    //
    // Only archetypes the player can actually hire at a fresh barracks count —
    // pricing the gift off a Knight they cannot recruit yet would be worse than
    // useless. One spare hire beyond the squad size is the cushion.
    private int WarChestAmount()
    {
        int cheapest = 0;
        var roster = MercenaryRoster.Instance;
        if (roster != null && roster.catalogue != null)
        {
            foreach (var d in roster.catalogue)
            {
                if (d == null || d.minBarracksLevel > 1) continue;
                if (cheapest == 0 || d.baseHireCost < cheapest) cheapest = d.baseHireCost;
            }
        }
        if (cheapest <= 0) cheapest = 25;   // the militia's authored price
        return cheapest * (MercenaryRoster.GuideSquadSize + 1);
    }

    private IEnumerator ShowSubtitle(string text, float stayDuration)
    {
        if (subtitleText == null) yield break;

        // Wrap through Tr so the English literals passed as call-site keys
        // can be translated by the LocalizationManager. Untranslated keys
        // fall back to the passed English verbatim.
        string full = LocalizationManager.Tr(text);
        ConversationStage.Line();   // he nods into each new line
        // "Elias:" becomes a small gold name line above the sentence; only the
        // sentence types out. His voice murmur starts the line.
        DialogueLine.Prepare(full, out string namePrefix, out full);
        DialogueLine.Voice(AudioID.Voice_Elias, transform);
        subtitleText.richText = true;
        subtitleText.maxVisibleCharacters = 99999;
        subtitleText.text = ""; subtitleText.ForceMeshUpdate(); // no residue from a prior line
        // Swallow input for a moment so the SAME keypress that opened the
        // dialogue (or advanced the previous line) can't instantly skip this one.
        float lineStart = Time.unscaledTime;

        // Typewriter via an <alpha=#00> tag: the full line is laid out from the
        // start (reveal "in place", no layout jumps) with the untyped tail
        // transparent. Plain `.text =` + ForceMeshUpdate renders reliably here,
        // unlike maxVisibleCharacters which left later lines un-rendered on this
        // TMP version (dialogues froze on the first line).
        // Skippable — Space/E/Enter jumps to the fully typed line.
        bool skippedTypewriter = false;
        for (int i = 0; i <= full.Length; i++)
        {
            if (!SubtitleGuard.Owns(_subtitleSeq)) yield break;
            if (!skippedTypewriter && Time.unscaledTime - lineStart > 0.25f && WasSkipPressed())
            {
                skippedTypewriter = true;
                i = full.Length; // jump to fully visible
            }
            subtitleText.text = namePrefix + full.Substring(0, i) + "<alpha=#00>" + full.Substring(i);
            subtitleText.ForceMeshUpdate();
            if (!skippedTypewriter) DialogueLine.Tick(full, i);
            yield return new WaitForSeconds(typingSpeed);
        }
        if (!SubtitleGuard.Owns(_subtitleSeq)) yield break;
        subtitleText.text = namePrefix + full;
        subtitleText.ForceMeshUpdate();

        // Skippable read-hold — same trigger cuts the wait short.
        float t = 0f;
        float holdStart = Time.unscaledTime;
        while (t < stayDuration)
        {
            if (Time.unscaledTime - holdStart > 0.25f && WasSkipPressed()) break;
            if (!SubtitleGuard.Owns(_subtitleSeq)) yield break;
            t += Time.deltaTime;
            yield return null;
        }
        if (!SubtitleGuard.Owns(_subtitleSeq)) yield break;
        subtitleText.text = "";
        subtitleText.ForceMeshUpdate();
    }

    private static bool WasSkipPressed()
    {
        // NOTE: E is deliberately NOT a skip key — it's the interact key that
        // opens/advances the talk, and using it to skip made pressing E to start
        // a conversation instantly blast through the first line.
        return Input.GetKeyDown(KeyCode.Space)
            || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter);
    }

    private void InterruptDialogue()
    {
        StopAllCoroutines();
        DialogueChoices.Close();

        if (subtitleText != null)
        {
            subtitleText.text = "";
            subtitleText.maxVisibleCharacters = 99999;
        }

        isTalking = false;
        _remarking = false;
        ConversationStage.End();
        UpdateNPCState();
    }
}