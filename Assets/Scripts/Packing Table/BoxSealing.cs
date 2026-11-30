using UnityEngine;
using UnityEngine.EventSystems;

public class BoxSealing : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static BoxSealing Current { get; private set; }
    [SerializeField] private Camera playerCamera;
    [SerializeField] private int binCount = 20;
    [SerializeField] private float lineTolerance = 0.12f;
    [SerializeField] private float requiredFraction = 0.95f;
    private PackingTable table;
    private BoxContainer box;
    private BoxLid lid;
    private bool taping;
    private bool[] bins;
    private int covered;
    private int lastIndex;

    public void Begin(PackingTable packingTable, BoxContainer target)
    {
        if (IsActive || packingTable == null || target == null || packingTable.topCamera == null)
        {
            return;
        }
        BoxLid targetLid = target.GetComponent<BoxLid>();
        table = packingTable;
        box = target;
        lid = targetLid;
        bins = new bool[binCount];
        covered = 0;
        lastIndex = -1;
        taping = false;
        IsActive = true;
        Current = this;

        playerCamera.enabled = false;
        table.topCamera.enabled = true;

        if (table.panel != null)
        {
            table.panel.SetActive(true);
        }
        if (table.tapeObject != null)
        {
            table.tapeObject.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        InputController.Instance.ChangeGameMode(InputMode.Menu);
    }

    public void CloseBox()
    {
        if (box != null && !lid.IsClosed)
        {
            lid.RequestClose();
        }
    }

    private void Update()
    {
        if (!IsActive)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            End();
            return;
        }

        if (!taping)
        {
            if (Input.GetMouseButtonDown(0) && lid.IsClosed && !lid.IsSealed)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }

                Ray pickRay = table.topCamera.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(pickRay, out RaycastHit hit, 10f, table.tapeLayer))
                {
                    taping = true;
                    lid.SetLocalTapeProgress((float)covered / binCount);
                }
            }
            return;
        }

        if (!Input.GetMouseButton(0))
        {
            lastIndex = -1;
            return;
        }

        Ray ray = table.topCamera.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(lid.tapeLine.up, lid.tapeLine.position);
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return;
        }

        Vector3 local = lid.tapeLine.InverseTransformPoint(ray.GetPoint(enter));
        if (Mathf.Abs(local.z) > lineTolerance)
        {
            lastIndex = -1;
            return;
        }

        float t = (local.x + lid.tapeLength * 0.5f) / lid.tapeLength;
        if (t < 0f || t > 1f)
        {
            lastIndex = -1;
            return;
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

        float fraction = (float)covered / binCount;
        lid.SetLocalTapeProgress(fraction);

        if (fraction >= requiredFraction)
        {
            lid.RequestSeal();
            taping = false;
        }
    }

    public void End()
    {
        if (!IsActive)
        {
            return;
        }

        if (table != null)
        {
            if (table.topCamera != null)
            {
                table.topCamera.enabled = false;
            }
            if (table.panel != null)
            {
                table.panel.SetActive(false);
            }
            if (table.tapeObject != null)
            {
                table.tapeObject.SetActive(false);
            }
        }

        if (lid != null && !lid.IsSealed)
        {
            lid.SetLocalTapeProgress(0f);
        }

        playerCamera.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        InputController.Instance.ChangeGameMode(InputMode.Gameplay);

        IsActive = false;
        Current = null;
        taping = false;
        box = null;
        lid = null;
        table = null;
    }
}
