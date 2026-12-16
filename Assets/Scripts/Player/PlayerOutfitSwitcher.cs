using UnityEngine;

public class PlayerOutfitSwitcher : MonoBehaviour
{
    [Header("Character Models")]
    [SerializeField] private GameObject casualModel;
    [SerializeField] private GameObject shiftModel;

    [Header("Animators")]
    [SerializeField] private Animator casualAnimator;
    [SerializeField] private Animator shiftAnimator;

    private bool isShiftOutfitActive;
    private bool initialized;

    public Animator ActiveAnimator
    {
        get
        {
            if (isShiftOutfitActive && shiftAnimator != null)
            {
                return shiftAnimator;
            }
            return casualAnimator;
        }
    }

    private void Awake()
    {
        if (casualAnimator == null && casualModel != null)
        {
            casualAnimator = casualModel.GetComponentInChildren<Animator>(true);
        }

        if (shiftAnimator == null && shiftModel != null)
        {
            shiftAnimator = shiftModel.GetComponentInChildren<Animator>(true);
        }

        ApplyOutfit(false);
    }

    private void Update()
    {
        if (DayManager.Instance == null || DayManager.Instance.Object == null || !DayManager.Instance.Object.IsValid)
        {
            return;
        }

        bool shouldUseShiftOutfit = DayManager.Instance.CurrentPhase == DayPhase.ActiveShift;

        if (!initialized || shouldUseShiftOutfit != isShiftOutfitActive)
        {
            ApplyOutfit(shouldUseShiftOutfit);
            initialized = true;
        }
    }

    private void ApplyOutfit(bool useShiftOutfit)
    {
        isShiftOutfitActive = useShiftOutfit;

        if (casualModel != null)
        {
            casualModel.SetActive(!useShiftOutfit);
        }

        if (shiftModel != null)
        {
            shiftModel.SetActive(useShiftOutfit);
        }
    }
}
