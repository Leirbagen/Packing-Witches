using UnityEngine;

[System.Serializable]
public class PackingCursor
{
    [SerializeField] private Texture2D openHandTexture;
    [SerializeField] private Texture2D closedHandTexture;
    [SerializeField] private Vector2 hotspot = new Vector2(16f, 16f);

    private bool isActive;
    private bool showingClosed;

    public void Begin()
    {
        isActive = true;
        showingClosed = false;
        ApplyTexture(openHandTexture);
    }

    public void Tick(bool isGrabbing)
    {
        if (!isActive)
        {
            return;
        }

        if (showingClosed == isGrabbing)
        {
            return;
        }

        showingClosed = isGrabbing;

        if (showingClosed)
        {
            ApplyTexture(closedHandTexture);
        }
        else
        {
            ApplyTexture(openHandTexture);
        }
    }

    public void Restore()
    {
        isActive = false;
        showingClosed = false;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
    }

    private void ApplyTexture(Texture2D texture)
    {
        if (texture != null)
        {
            Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
        }
        else
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }
    }
}