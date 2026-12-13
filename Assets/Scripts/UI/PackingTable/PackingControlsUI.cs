using TMPro;
using UnityEngine;

public class PackingControlsUI : MonoBehaviour
{
    public enum PackingUIState
    {
        None,
        Idle,
        Dragging,
        Taping,
        Sealed
    }

    [Header("Control Groups")]
    [SerializeField] private GameObject idleControlsGroup;
    [SerializeField] private GameObject draggingControlsGroup;
    [SerializeField] private GameObject tapingControlsGroup;

    [Header("Status Banner")]
    [SerializeField] private GameObject statusBanner;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Notice Messages")]
    [SerializeField] private string idleMessage = "Arrange the products inside the box";
    [SerializeField] private string draggingMessage = "Locate the object and drop it by right clicking";
    [SerializeField] private string tapingMessage = "Drag the tape over the box to seal it";
    [SerializeField] private string sealedMessage = "Sealed box. Press Exit or Esc to exit.";

    private PackingUIState currentState = PackingUIState.None;
    private float temporaryNoticeTimer;

    private void Update()
    {
        if (temporaryNoticeTimer > 0f)
        {
            temporaryNoticeTimer -= Time.deltaTime;
            if (temporaryNoticeTimer <= 0f)
            {
                ApplyStatusMessage(currentState);
            }
        }
    }

    public void ResetState()
    {
        currentState = PackingUIState.None;
        temporaryNoticeTimer = 0f;
    }

    public void UpdateState(bool isClosed, bool isSealed, bool isDragging)
    {
        PackingUIState nextState;

        if (isSealed)
        {
            nextState = PackingUIState.Sealed;
        }
        else if (isClosed)
        {
            nextState = PackingUIState.Taping;
        }
        else if (isDragging)
        {
            nextState = PackingUIState.Dragging;
        }
        else
        {
            nextState = PackingUIState.Idle;
        }

        if (nextState == currentState)
        {
            return;
        }

        currentState = nextState;

        SetActiveSafe(idleControlsGroup, currentState == PackingUIState.Idle);
        SetActiveSafe(draggingControlsGroup, currentState == PackingUIState.Dragging);
        SetActiveSafe(tapingControlsGroup, currentState == PackingUIState.Taping);

        if (temporaryNoticeTimer <= 0f)
        {
            ApplyStatusMessage(currentState);
        }
    }

    public void ShowNotice(string message, float duration = 2f)
    {
        if (statusText == null)
        {
            return;
        }

        SetActiveSafe(statusBanner, true);
        statusText.text = message;
        temporaryNoticeTimer = duration;
    }

    private void ApplyStatusMessage(PackingUIState state)
    {
        if (statusText == null)
        {
            return;
        }

        string message = string.Empty;

        if (state == PackingUIState.Idle)
        {
            message = idleMessage;
        }
        else if (state == PackingUIState.Dragging)
        {
            message = draggingMessage;
        }
        else if (state == PackingUIState.Taping)
        {
            message = tapingMessage;
        }
        else if (state == PackingUIState.Sealed)
        {
            message = sealedMessage;
        }

        bool hasMessage = !string.IsNullOrEmpty(message);
        SetActiveSafe(statusBanner, hasMessage);
        statusText.text = message;
    }

    private void SetActiveSafe(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active)
        {
            target.SetActive(active);
        }
    }
}