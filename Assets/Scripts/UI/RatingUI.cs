using UnityEngine;
using UnityEngine.UI;

public class RatingUI : MonoBehaviour
{
    [SerializeField] private Image[] filledStars;

    private void OnEnable()
    {
        ReputationManager.OnRatingChanged += UpdateStars;

        if (ReputationManager.Instance != null)
        {
            UpdateStars(ReputationManager.Instance.Average);
        }
        else
        {
            UpdateStars(0f);
        }
    }

    private void OnDisable()
    {
        ReputationManager.OnRatingChanged -= UpdateStars;
    }

    private void UpdateStars(float average)
    {
        for (int i = 0; i < filledStars.Length; i++)
        {
            float fill = Mathf.Clamp01(average - i);
            filledStars[i].fillAmount = fill;
        }
    }
}
