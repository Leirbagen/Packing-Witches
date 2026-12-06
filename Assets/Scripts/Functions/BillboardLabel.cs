using UnityEngine;

public class BillboardLabel : MonoBehaviour
{
    private void LateUpdate()
    {
        if (Camera.main == null)
        {
            return;
        }

        transform.rotation = Camera.main.transform.rotation;
    }
}