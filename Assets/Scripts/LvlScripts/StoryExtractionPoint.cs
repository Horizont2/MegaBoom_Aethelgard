using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class StoryExtractionPoint : MonoBehaviour
{
    [Header("Cinematic References")]
    public Transform horseTransform;
    public GameObject dustVFXPrefab;
    public GameObject riderDummy;

    [Header("Cinematic Extras")]
    public GameObject npcToHide;

    [Header("Manual Cinematic Path")]
    public Transform cinematicCameraPoint;
    public Transform horseDestination;

    [Header("Debug")]
    public bool forcePlayOnStart = false;

    [Header("Cinematic Settings")]
    public float horseRunSpeed = 12f;
    public float horseHeightOffset = 0f;

    private bool isPlayerInRange = false;
    private bool isEvacuating = false;

    // UI �������� ��� �������������
    private CanvasGroup fadeGroup;
    private RectTransform topBar;
    private RectTransform bottomBar;

    private Vector3 shakePosOffset = Vector3.zero;

    private void Start()
    {
        CreateCinematicUI();

        // Auto-wire hoof/breathing audio onto the horse so it plays during the
        // evacuation ride (and the lore trailer) with no manual scene setup.
        // The FMOD events themselves are wired on the AudioManager inspector
        // (horseGallop / horseBreath / horseSnort); this only adds the driver.
        if (horseTransform != null && horseTransform.GetComponent<HorseAudioController>() == null)
            horseTransform.gameObject.AddComponent<HorseAudioController>();

        if (forcePlayOnStart) StartCoroutine(DebugStartRoutine());
    }

    private IEnumerator DebugStartRoutine()
    {
        yield return new WaitForSeconds(0.1f);

        var brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        if (brain != null) brain.enabled = false;

        if (Level1_QuestManager.Instance != null && Level1_QuestManager.Instance.introDirector != null)
        {
            Level1_QuestManager.Instance.introDirector.Stop();
        }

        yield return new WaitForSeconds(0.9f);
        StartCoroutine(CinematicEscapeRoutine());
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !isEvacuating)
        {
            isPlayerInRange = true;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_MOUNT_HORSE"));
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();
        }
    }

    private void Update()
    {
        if (!forcePlayOnStart && isPlayerInRange && !isEvacuating && Input.GetKeyDown(KeyCode.E))
        {
            StartCoroutine(CinematicEscapeRoutine());
        }
    }

    private IEnumerator CinematicEscapeRoutine()
    {
        isEvacuating = true;

        // The moment he grabs the horse he is out of the fight: during the
        // fade below he is still standing there, and the horde used to land
        // its blows on him through it (and, once he was switched off, at the
        // spot where he had mounted for the whole ride).
        var mounting = GameObject.FindGameObjectWithTag("Player");
        if (mounting != null)
        {
            var mpc = mounting.GetComponent<PlayerController>();
            if (mpc != null) { mpc.isControlBlocked = true; mpc.isCinematicInvincible = true; }
        }

        var brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        if (brain != null) brain.enabled = false;

        if (GlobalHUD.Instance != null)
        {
            GlobalHUD.Instance.HidePrompt();
            GlobalHUD.Instance.SetGameplayPanelsActive(false);
            GlobalHUD.Instance.HideLevelObjective();
        }

        // The tutorial mission plate + minimap live outside
        // GlobalHUD.gameplayPanels — hide them explicitly or they sit on
        // screen through the whole horse-escape cutscene.
        var quest = FindFirstObjectByType<Level1_QuestManager>();
        if (quest != null && quest.objectiveUI != null)
            quest.objectiveUI.gameObject.SetActive(false);

        // The minimap RawImage lives in a UI widget (named "Minimap_Widget"
        // in Lvl_1), NOT on its own Canvas — so a canvas-name scan missed
        // it. Walk ALL transforms (incl. inactive) and hide anything whose
        // name mentions minimap/radar. Also kill the render camera so we
        // don't keep paying its draw cost during the cinematic.
        foreach (var tr in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (tr == null) continue;
            // Skip prefab assets / non-scene objects.
            if (!tr.gameObject.scene.IsValid()) continue;
            string n = tr.name.ToLowerInvariant();
            if (n.Contains("minimap") || n.Contains("mini_map") || n.Contains("radar"))
            {
                if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
            }
        }

        yield return StartCoroutine(FadeRoutine(1f, 0.4f));

        if (npcToHide != null) npcToHide.SetActive(false);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.isControlBlocked = true;
            player.SetActive(false);
        }

        if (riderDummy != null)
        {
            riderDummy.SetActive(true);

            // ���� ��'��� ������ �� � ��������, ������ ���� �����, ��� ���в����� ���� ������� �������
            if (riderDummy.transform.parent != horseTransform)
            {
                riderDummy.transform.SetParent(horseTransform, true);
            }

            // �������� Root Motion, ��� �������� �� �������� ��������
            Animator riderAnim = riderDummy.GetComponent<Animator>();
            if (riderAnim != null)
            {
                riderAnim.applyRootMotion = false;
            }
        }

        EnemyAI[] activeEnemies = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
        foreach (EnemyAI enemy in activeEnemies)
        {
            if (enemy != null) enemy.target = horseTransform;
        }

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            CameraFollow camFollow = mainCam.GetComponent<CameraFollow>();
            if (camFollow != null)
            {
                camFollow.isCinematicMode = true;
                camFollow.enabled = false;
            }
            mainCam.fieldOfView = 45f;
        }

        if (dustVFXPrefab != null)
            Instantiate(dustVFXPrefab, horseTransform.position, Quaternion.identity, horseTransform);

        Animator horseAnim = horseTransform.GetComponentInChildren<Animator>();
        if (horseAnim != null) horseAnim.SetTrigger("Run");

        StartCoroutine(LetterboxRoutine(0.12f, 0.8f));
        yield return StartCoroutine(FadeRoutine(0f, 0.4f));

        Vector3 startPos = horseTransform.position;
        Vector3 targetPos = horseDestination != null ? horseDestination.position : (startPos + horseTransform.forward * 20f);

        float elapsed = 0f;
        float totalTime = Vector3.Distance(startPos, targetPos) / horseRunSpeed;
        bool hasImpacted = false;

        List<Collider> horseColliders = new List<Collider>();
        if (horseTransform != null) horseColliders.AddRange(horseTransform.GetComponentsInChildren<Collider>(true));
        if (riderDummy != null) horseColliders.AddRange(riderDummy.GetComponentsInChildren<Collider>(true));

        while (elapsed < totalTime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / totalTime;

            Vector3 nextPos = Vector3.Lerp(startPos, targetPos, t * t);

            foreach (var col in horseColliders) if (col != null) col.enabled = false;

            if (TryGroundY(nextPos, out float groundY))
            {
                nextPos.y = groundY + horseHeightOffset;
            }

            foreach (var col in horseColliders) if (col != null) col.enabled = true;

            horseTransform.position = nextPos;

            if (horseDestination != null)
            {
                Vector3 lookDir = horseDestination.position - horseTransform.position;
                lookDir.y = 0;
                if (lookDir != Vector3.zero) horseTransform.rotation = Quaternion.LookRotation(lookDir);
            }

            if (mainCam != null && cinematicCameraPoint != null)
            {
                mainCam.transform.position = cinematicCameraPoint.position + shakePosOffset;
                mainCam.transform.rotation = cinematicCameraPoint.rotation;

                if (!hasImpacted)
                {
                    Vector3 horseToCam = cinematicCameraPoint.position - horseTransform.position;
                    float distanceAhead = Vector3.Dot(horseToCam, horseTransform.forward);

                    if (distanceAhead < 1.0f)
                    {
                        hasImpacted = true;
                        StartCoroutine(HeavyImpactRoutine(horseTransform.forward));
                    }
                }
            }

            yield return null;
        }

        float lingerDuration = 4.0f;
        float lingerElapsed = 0f;

        while (lingerElapsed < lingerDuration)
        {
            lingerElapsed += Time.deltaTime;

            Vector3 nextPos = horseTransform.position + horseTransform.forward * horseRunSpeed * Time.deltaTime;

            foreach (var col in horseColliders) if (col != null) col.enabled = false;

            if (TryGroundY(nextPos, out float groundY))
            {
                nextPos.y = groundY + horseHeightOffset;
            }

            foreach (var col in horseColliders) if (col != null) col.enabled = true;

            horseTransform.position = nextPos;

            if (mainCam != null && cinematicCameraPoint != null)
            {
                mainCam.transform.position = cinematicCameraPoint.position + shakePosOffset;
                mainCam.transform.rotation = cinematicCameraPoint.rotation;
            }

            yield return null;
        }

        Time.timeScale = 1f;

        yield return StartCoroutine(FadeRoutine(1f, 0.5f));

        if (ResourceManager.Instance != null) ResourceManager.Instance.EvacuateRunToStash();
        AchievementSystem.Unlock("FIRST_STEPS");
        if (GlobalHUD.Instance != null) GlobalHUD.Instance.FadeAndLoadScene("CampScene");
    }

    private static readonly string[] GroundNames = { "terrain", "floor", "ground", "road", "path", "plane" };

    // Ground-snap that ONLY accepts real ground — never enemies, the player, the
    // horse or trees. The old raycast used ~0 (all layers), so an enemy standing
    // in the horse's path got hit and lifted the horse up onto it.
    private bool TryGroundY(Vector3 pos, out float y)
    {
        y = pos.y;
        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 10f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        bool found = false;
        foreach (var h in hits)
        {
            Collider col = h.collider;
            if (col == null) continue;
            if (col.GetComponentInParent<EnemyAI>() != null) continue;                 // not enemies
            if (col.GetComponentInParent<PlayerController>() != null) continue;         // not the player
            if (horseTransform != null && col.transform.IsChildOf(horseTransform)) continue;
            if (riderDummy != null && col.transform.IsChildOf(riderDummy.transform)) continue;

            bool isGround = col.GetComponentInParent<Terrain>() != null;
            if (!isGround)
            {
                string n = col.name.ToLowerInvariant();
                foreach (var g in GroundNames) if (n.Contains(g)) { isGround = true; break; }
            }
            if (!isGround) continue;

            if (h.point.y > best) { best = h.point.y; found = true; }
        }
        if (found) { y = best; return true; }
        return false;
    }

    private IEnumerator HeavyImpactRoutine(Vector3 horseDirection)
    {
        // Snapshot timescale so we can restore whatever the caller had —
        // usually 1.0, but a nested cutscene could have set 0. try/finally
        // ensures the restore runs even if the coroutine is StopCoroutine'd
        // (scene reload / player death) mid-lerp — used to leave the
        // game frozen at 0.15× forever.
        float savedTimeScale = Time.timeScale;
        Time.timeScale = 0.15f;

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioID.Player_HitResource);

        try
        {
            float duration = 0.6f;
            float elapsed = 0f;

            Vector3 impactPush = horseDirection * 0.8f - Vector3.up * 0.3f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / duration;

                float springWobble = Mathf.Exp(-t * 6f) * Mathf.Sin(t * Mathf.PI * 12f);

                shakePosOffset = impactPush * springWobble;

                yield return null;
            }

            shakePosOffset = Vector3.zero;
        }
        finally
        {
            Time.timeScale = savedTimeScale > 0.01f ? savedTimeScale : 1f;
        }
    }

    private void CreateCinematicUI()
    {
        if (fadeGroup != null) return;

        GameObject canvasObj = new GameObject("CinematicFadeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        GameObject imageObj = new GameObject("FadeImage");
        imageObj.transform.SetParent(canvasObj.transform, false);
        Image img = imageObj.AddComponent<Image>();
        img.color = Color.black;

        RectTransform rt = img.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;

        fadeGroup = imageObj.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;

        GameObject topObj = new GameObject("TopBar");
        topObj.transform.SetParent(canvasObj.transform, false);
        Image topImg = topObj.AddComponent<Image>();
        topImg.color = Color.black;
        topBar = topImg.GetComponent<RectTransform>();
        topBar.anchorMin = new Vector2(0, 1);
        topBar.anchorMax = new Vector2(1, 1);
        topBar.pivot = new Vector2(0.5f, 1);
        topBar.sizeDelta = new Vector2(0, 0);

        GameObject botObj = new GameObject("BottomBar");
        botObj.transform.SetParent(canvasObj.transform, false);
        Image botImg = botObj.AddComponent<Image>();
        botImg.color = Color.black;
        bottomBar = botImg.GetComponent<RectTransform>();
        bottomBar.anchorMin = new Vector2(0, 0);
        bottomBar.anchorMax = new Vector2(1, 0);
        bottomBar.pivot = new Vector2(0.5f, 0);
        bottomBar.sizeDelta = new Vector2(0, 0);
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration)
    {
        if (fadeGroup == null) CreateCinematicUI();

        float startAlpha = fadeGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }

        fadeGroup.alpha = targetAlpha;
    }

    private IEnumerator LetterboxRoutine(float targetHeightRatio, float duration)
    {
        if (topBar == null || bottomBar == null) yield break;

        float startHeight = topBar.sizeDelta.y;
        float targetHeight = Screen.height * targetHeightRatio;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float smoothStep = t * t * (3f - 2f * t);
            float currentHeight = Mathf.Lerp(startHeight, targetHeight, smoothStep);

            topBar.sizeDelta = new Vector2(0, currentHeight);
            bottomBar.sizeDelta = new Vector2(0, currentHeight);
            yield return null;
        }

        topBar.sizeDelta = new Vector2(0, targetHeight);
        bottomBar.sizeDelta = new Vector2(0, targetHeight);
    }
}