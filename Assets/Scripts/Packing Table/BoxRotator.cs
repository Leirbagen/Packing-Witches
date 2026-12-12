
using UnityEngine;

[System.Serializable]
public class BoxRotator
{
    public void Reset()
    {
    }

    public void Tick(BoxLid lid)
    {
        if (lid == null)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.X))
        {
            Debug.Log("+90");
            lid.RequestRotateY(90f);
        }

        if (Input.GetKeyDown(KeyCode.Z))
        {
            Debug.Log("-90");
            lid.RequestRotateY(-90f);
        }
    }
}
