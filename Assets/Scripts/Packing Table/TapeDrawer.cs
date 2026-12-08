using UnityEngine;

[System.Serializable]
public class TapeDrawer
{
    [SerializeField] private int binCount = 20;
    [SerializeField] private float lineTolerance = 0.12f;
    [SerializeField] private float requiredFraction = 0.95f;
    private bool[] bins;
    private int covered;
    private int lastIndex;
    private bool dragging;
    public bool IsDragging
    {
        get { return dragging; }
    }

    public float Progress
    {
        get
        {
            if (bins == null)
            {
                return 0f;
            }
            return (float)covered / binCount;
        }
    }

    public void Reset()
    {
        bins = new bool[binCount];
        covered = 0;
        lastIndex = -1;
        dragging = false;
    }

    public bool TryPick(Camera cam, LayerMask tapeLayer)
    {
        Ray pickRay = cam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(pickRay, out RaycastHit hit, 10f, tapeLayer))
        {
            dragging = true;
            return true;
        }
        return false;
    }

    public void StopStroke()
    {
        lastIndex = -1;
    }

    public void StopDrag()
    {
        dragging = false;
        lastIndex = -1;
    }

    public bool Drag(Camera cam, BoxLid lid)
    {
        if (lid == null || lid.tapeLine == null)
        {
            return false;
        }

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(lid.tapeLine.up, lid.tapeLine.position);
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return false;
        }

        Vector3 local = lid.tapeLine.InverseTransformPoint(ray.GetPoint(enter));
        if (Mathf.Abs(local.z) > lineTolerance)
        {
            lastIndex = -1;
            return false;
        }

        float t = (local.x + lid.tapeLength * 0.5f) / lid.tapeLength;
        if (t < 0f || t > 1f)
        {
            lastIndex = -1;
            return false;
        }

        int index = Mathf.Clamp((int)(t * binCount), 0, binCount - 1);
        int from = index;
        int to = index;
        if (lastIndex != -1)
        {
            from = Mathf.Min(lastIndex, index);
            to = Mathf.Max(lastIndex, index);
        }
        for (int i = from; i <= to; i++)
        {
            if (!bins[i])
            {
                bins[i] = true;
                covered++;
            }
        }
        lastIndex = index;
        return Progress >= requiredFraction;
    }
}