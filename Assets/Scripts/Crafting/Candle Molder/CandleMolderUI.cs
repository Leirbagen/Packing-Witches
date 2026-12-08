using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CandleMolderUI : MonoBehaviour
{
    public static CandleMolderUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text moldNameText;
    [SerializeField] private TMP_Text resultNameText;
    [SerializeField] private Image previewImage;

    private CandleMolder currentMolder;

    private void Awake()
    {
        Instance = this;
        IsOpen = false;
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    public void Open(CandleMolder molder)
    {
        currentMolder = molder;
        IsOpen = true;
        panel.SetActive(true);

        if (moldNameText != null)
        {
            moldNameText.text = $"Mold: {molder.GetLoadedMoldName()}";
        }

        ClearPreview();

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void Close()
    {
        currentMolder = null;
        IsOpen = false;
        panel.SetActive(false);

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void PreviewBlack() => ShowPreview(CandleColor.Black);
    public void PreviewWhite() => ShowPreview(CandleColor.White);
    public void PreviewRed() => ShowPreview(CandleColor.Red);

    public void ClearPreview()
    {
        if (resultNameText != null)
        {
            resultNameText.text = "Select a color";
        }

        if (previewImage != null)
        {
            previewImage.sprite = null;
            previewImage.enabled = false;
        }
    }

    private void ShowPreview(CandleColor color)
    {
        if (currentMolder == null) return;

        ProductData result = currentMolder.GetResultProductForColor(color);
        if (result == null)
        {
            if (resultNameText != null) resultNameText.text = "Not available";
            if (previewImage != null) previewImage.enabled = false;
            return;
        }

        if (resultNameText != null)
        {
            resultNameText.text = result.productName;
        }

        if (previewImage != null)
        {
            if (result.icon != null)
            {
                previewImage.sprite = result.icon;
                previewImage.enabled = true;
            }
            else
            {
                previewImage.enabled = false;
            }
        }
    }

    public void SelectBlack() => ConfirmColor(CandleColor.Black);
    public void SelectRed() => ConfirmColor(CandleColor.Red);
    public void SelectWhite() => ConfirmColor(CandleColor.White);

    private void ConfirmColor(CandleColor color)
    {
        if (currentMolder != null)
        {
            currentMolder.RequestCraftWithColor(color);
        }

        Close();
    }
}