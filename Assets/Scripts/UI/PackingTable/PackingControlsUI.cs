using TMPro;
using UnityEngine;

public class PackingControlsUI : MonoBehaviour
{
    public enum PackingUIState
    {
        None,
        NoBox,
        Idle,
        Dragging,
        Taping,
        Sealed
    }

    [Header("Control Groups")]
    [SerializeField] private GameObject idleControlsGroup;
    [SerializeField] private GameObject draggingControlsGroup;
    [SerializeField] private GameObject tapingControlsGroup;

    [Header("Status Notice")]
    [SerializeField] private GameObject statusBanner;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Box Capacity")]
    [SerializeField] private GameObject capacityBanner;
    [SerializeField] private TextMeshProUGUI capacityText;
    [SerializeField] private Color normalCapacityColor = Color.white;
    [SerializeField] private Color fullCapacityColor = new Color(1f, 0.3f, 0.3f, 1f);
    [SerializeField] private string boxFullNotice = "Box is full! Cannot add more items";

    [Header("Notice Messages")]
    [SerializeField] private string noBoxMessage = "Select a box from the shelf to start packing";
    [SerializeField] private string idleMessage = "Arrange the products inside the box";
    [SerializeField] private string draggingMessage = "Locate the object and drop it by right clicking";
    [SerializeField] private string tapingMessage = "Drag the tape over the box to seal it";
    [SerializeField] private string sealedMessage = "Sealed box. Press Exit or Esc to leave";

    private PackingUIState currentState = PackingUIState.None;
    private float temporaryNoticeTimer;
    private int lastShownCount = -1;
    private int lastShownMax = -1;
    private string lastShownBoxName = string.Empty;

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
        lastShownCount = -1;
        lastShownMax = -1;
        lastShownBoxName = string.Empty;

        SetActiveSafe(idleControlsGroup, false);
        SetActiveSafe(draggingControlsGroup, false);
        SetActiveSafe(tapingControlsGroup, false);
        SetActiveSafe(capacityBanner, false);

        SetNoBoxState();
    }

    public void SetNoBoxState()
    {
        if (currentState == PackingUIState.NoBox)
        {
            return;
        }

        currentState = PackingUIState.NoBox;

        SetActiveSafe(idleControlsGroup, false);
        SetActiveSafe(draggingControlsGroup, false);
        SetActiveSafe(tapingControlsGroup, false);

        if (temporaryNoticeTimer <= 0f)
        {
            ApplyStatusMessage(currentState);
        }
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

    public void UpdateCapacity(BoxContainer box)
    {
        if (capacityText == null)
        {
            return;
        }

        if (box == null)
        {
            lastShownCount = -1;
            lastShownMax = -1;
            lastShownBoxName = string.Empty;
            SetActiveSafe(capacityBanner, false);
            return;
        }

        int current = box.GetItemCountInside();
        int max = box.maxItems;

        if (current == lastShownCount && max == lastShownMax && box.boxName == lastShownBoxName)
        {
            return;
        }

        lastShownCount = current;
        lastShownMax = max;
        lastShownBoxName = box.boxName;

        SetActiveSafe(capacityBanner, true);

        bool isFull = max > 0 && current >= max;
        if (isFull)
        {
            capacityText.text = $"{box.boxName}: {current} / {max} (FULL)";
            capacityText.color = fullCapacityColor;
        }
        else
        {
            capacityText.text = $"{box.boxName}: {current} / {max}";
            capacityText.color = normalCapacityColor;
        }
    }

    public void ShowBoxFullNotice(BoxContainer box)
    {
        if (box != null)
        {
            ShowNotice($"{boxFullNotice} ({box.GetItemCountInside()}/{box.maxItems})", 2f);
        }
        else
        {
            ShowNotice(boxFullNotice, 2f);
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

        if (state == PackingUIState.NoBox)
        {
            message = noBoxMessage;
        }
        else if (state == PackingUIState.Idle)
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