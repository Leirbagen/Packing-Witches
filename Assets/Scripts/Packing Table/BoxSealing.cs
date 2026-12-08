using UnityEngine;
using UnityEngine.EventSystems;

public class BoxSealing : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static BoxSealing Current { get; private set; }
    [SerializeField] private Camera playerCamera;
    [SerializeField] private TapeDrawer tape = new TapeDrawer();
    [SerializeField] private OrbitCamera orbit = new OrbitCamera();
    [SerializeField] private BoxRotator rotator = new BoxRotator();
    private PackingTable table;
    private BoxContainer box;
    private BoxLid lid;

    public void Begin(PackingTable packingTable, BoxContainer target)
    {
        if (IsActive || packingTable == null || target == null)
        {
            return;
        }
        BoxLid targetLid = target.GetComponent<BoxLid>();
        if (targetLid == null || packingTable.View == null || packingTable.View.topCamera == null)
        {
            return;
        }
        table = packingTable;
        box = target;
        lid = targetLid;
        tape.Reset();
        rotator.Reset();
        IsActive = true;
        Current = this;
        SetWorldPromptsVisible(false);
        playerCamera.enabled = false;
        table.View.Show();
        orbit.Begin(table.View.topCamera.transform, table.Slot.Position);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        InputController.Instance.ChangeGameMode(InputMode.Menu);
    }

    public void CloseBox()
    {
        if (lid != null && !lid.IsClosed)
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

        if (Input.GetKeyDown(KeyCode.Escape)) //change for the rewired option
        {
            End();
            return;
        }

        if (lid != null && lid.IsSealed)
        {
            orbit.Tick(table.View.topCamera.transform);
            rotator.Tick(lid);
            return;
        }

        UpdateTaping();
    }

    private void UpdateTaping()
    {
        Camera cam = table.View.topCamera;
        if (!tape.IsDragging)
        {
            if (!Input.GetMouseButtonDown(0)) //rewired
            {
                return;
            }

            bool lidReady = lid != null && lid.IsClosed && !lid.IsSealed;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!lidReady || overUi)
            {
                return;
            }

            if (tape.TryPick(cam, table.View.tapeLayer))
            {
                lid.SetLocalTapeProgress(tape.Progress);
            }
            return;
        }

        if (!Input.GetMouseButton(0)) //rewired
        {
            tape.StopStroke();
            return;
        }

        bool completed = tape.Drag(cam, lid);
        lid.SetLocalTapeProgress(tape.Progress);

        if (completed)
        {
            lid.RequestSeal();
            tape.StopDrag();
        }
    }

    public void End()
    {
        if (!IsActive)
        {
            return;
        }
        if (lid != null && !lid.IsSealed)
        {
            lid.SetLocalTapeProgress(0f);
        }
        if (table != null)
        {
            orbit.Restore(table.View.topCamera.transform);
            table.View.Hide();
        }

        playerCamera.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        InputController.Instance.ChangeGameMode(InputMode.Gameplay);
        IsActive = false;
        Current = null;
        box = null;
        lid = null;
        table = null;
    }

    private void SetWorldPromptsVisible(bool visible)
    {
        foreach (WorldPromptUI prompt in FindObjectsByType<WorldPromptUI>(FindObjectsSortMode.None))
        {
            if (prompt.visualContainer != null)
            {
                prompt.visualContainer.SetActive(visible);
            }
        }
    }
}