using UnityEngine;

public class NPC_Dialogue : MonoBehaviour
{
    [Header("Quest UI")]
    public GameObject questMarker; // ��������� �� ������� ���� ������

    private bool isPlayerInRange = false;
    private bool hasTalked = false;

    // Used by MinimapQuestTracker to decide whether this NPC should show up as
    // a quest target on the minimap.
    public bool HasActiveQuestMarker => !hasTalked && questMarker != null && questMarker.activeSelf;

    private void Start()
    {
        // ������������, �� ���� ������ ��������� �� ������� �����
        if (questMarker != null) questMarker.SetActive(true);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !hasTalked)
        {
            isPlayerInRange = true;
            if (GlobalHUD.Instance != null) GlobalHUD.Instance.ShowPrompt(LocalizationManager.Tr("PROMPT_TALK_STRANGER"));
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
        if (isPlayerInRange && !hasTalked && Input.GetKeyDown(KeyCode.E))
        {
            hasTalked = true;
            isPlayerInRange = false;

            if (GlobalHUD.Instance != null) GlobalHUD.Instance.HidePrompt();

            // ��������� ���� ������, �� ����� ���������
            if (questMarker != null) questMarker.SetActive(false);

            // ��������� ������ �� ������ — null-guard so a destroyed /
            // absent player entity doesn't NRE and abort the dialogue.
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Vector3 lookPos = playerObj.transform.position - transform.position;
                lookPos.y = 0;
                // Turn round to the player over a moment instead of snapping
                // (a snap reads as a puppet being yanked).
                if (lookPos.sqrMagnitude > 0.001f)
                    StartCoroutine(TurnTo(Quaternion.LookRotation(lookPos)));
            }

            // ���������� Ĳ����
            if (Level1_QuestManager.Instance != null)
            {
                Level1_QuestManager.Instance.StartIntroDialogue();
            }
        }
    }

    private System.Collections.IEnumerator TurnTo(Quaternion target)
    {
        while (Quaternion.Angle(transform.rotation, target) > 0.5f)
        {
            float k = Mathf.Clamp01(Quaternion.Angle(transform.rotation, target) / 90f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, Mathf.Lerp(90f, 300f, k) * Time.deltaTime);
            yield return null;
        }
        transform.rotation = target;
    }
}