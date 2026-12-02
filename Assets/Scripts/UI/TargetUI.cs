using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum TargetType
{
    None,
    Grabbable,
    Interactable
}

public class TargetUI : MonoBehaviour
{
    public static TargetUI Instance { get; private set; }

    [SerializeField] private Image crosshairImage;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color grabbableColor = Color.green;
    [SerializeField] private Color interactableColor = Color.yellow;

    [SerializeField] private CanvasGroup targetInfoGroup;
    [SerializeField] private TextMeshProUGUI targetNameText;
    [SerializeField] private float hoverDelay = 0.25f;
    [SerializeField] private float fadeSpeed = 8f;

    private string pendingName = string.Empty;
    private float hoverTimer = 0f;
    private bool shouldShowPanel = false;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        targetInfoGroup.alpha = 0f;
        ClearTarget();
    }

    private void Update()
    {
        if (!shouldShowPanel && !string.IsNullOrEmpty(pendingName))
        {
            hoverTimer += Time.deltaTime;
            if (hoverTimer >= hoverDelay)
            {
                targetNameText.text = pendingName;
                shouldShowPanel = true;
            }
        }

        float targetAlpha = shouldShowPanel ? 1f : 0f;
        targetInfoGroup.alpha = Mathf.MoveTowards(targetInfoGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
    }

    public void SetTarget(string objectName, TargetType type)
    {
        crosshairImage.color = GetColorForType(type);

        if (string.IsNullOrEmpty(objectName))
        {
            pendingName = string.Empty;
            hoverTimer = 0f;
            shouldShowPanel = false;
            return;
        }

        if (pendingName != objectName)
        {
            pendingName = objectName;
            hoverTimer = 0f;
            shouldShowPanel = false;
        }
    }

    public void SetHeldTarget(string objectName, TargetType crosshairType)
    {
        crosshairImage.color = GetColorForType(crosshairType);
        pendingName = objectName;
        targetNameText.text = objectName;
        hoverTimer = hoverDelay;
        shouldShowPanel = !string.IsNullOrEmpty(objectName);
    }

    public void ClearTarget()
    {
        crosshairImage.color = normalColor;
        pendingName = string.Empty;
        hoverTimer = 0f;
        shouldShowPanel = false;
    }

    private Color GetColorForType(TargetType type)
    {
        if (type == TargetType.Grabbable)
        {
            return grabbableColor;
        }

        if (type == TargetType.Interactable)
        {
            return interactableColor;
        }

        return normalColor;
    }
}