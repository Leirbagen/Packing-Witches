using UnityEngine;

[System.Serializable]
public class BoxRotator
{
    [SerializeField] private float rotateSpeed = 90f;
    [SerializeField] private float sendInterval = 0.05f;
    private float pending;
    private float timer;

    public void Reset()
    {
        pending = 0f;
        timer = 0f;
    }

    public void Tick(BoxLid lid)
    {
        if (lid == null)
        {
            return;
        }
        float input = 0f;
        if (Input.GetKey(KeyCode.E)) //change for the rewired option
        {
            input = 1f;
        }
        if (Input.GetKey(KeyCode.Q)) //change for the rewired option and create their own map for thsi mode
        {
            input = -1f;
        }
        pending += input * rotateSpeed * Time.deltaTime;
        timer += Time.deltaTime;
        if (timer >= sendInterval && Mathf.Abs(pending) > 0.01f)
        {
            lid.RequestRotateY(pending);
            pending = 0f;
            timer = 0f;
        }
    }
}