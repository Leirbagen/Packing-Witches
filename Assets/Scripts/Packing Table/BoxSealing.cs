using UnityEngine;
using UnityEngine.EventSystems;

public class BoxSealing : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static BoxSealing Current { get; private set; }
    private Camera playerCamera;
    [SerializeField] private TapeDrawer tape = new TapeDrawer();
    [SerializeField] private OrbitCamera orbit = new OrbitCamera();
    [SerializeField] private BoxRotator rotator = new BoxRotator();
    [SerializeField] private ItemDragger dragger = new ItemDragger();
    [SerializeField] private PackingCursor cursor = new PackingCursor();
    private PackingTable table;
    private BoxContainer box;
    private BoxLid lid;

    public void Begin(PackingTable packingTable, BoxContainer target, Camera localCamera)
    {
        if (IsActive || packingTable == null || target == null || localCamera == null)
        {
            return;
        }
        BoxLid targetLid = target.GetComponent<BoxLid>();
        if (targetLid == null || packingTable.View == null || packingTable.View.topCamera == null)
        {
            return;
        }
        playerCamera = localCamera;
        table = packingTable;
        box = target;
        lid = targetLid;
        tape.Reset();
        dragger.Reset();
        rotator.Reset();
        IsActive = true;
        Current = this;
        SetWorldPromptsVisible(false);
        playerCamera.enabled = false;
        table.View.Show();
        table.RequestUnpackToStaging(box);
        orbit.Begin(table.View.topCamera.transform, table.Slot.Position);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cursor.Begin();
        InputController.Instance.ChangeGameMode(InputMode.Menu);
    }

    public void ToggleBox()
    {
        if (lid == null || lid.IsSealed)
        {
            return;
        }

        dragger.Release(box);
        dragger.Reset();
        cursor.Tick(false);

        if (lid.IsClosed)
        {
            tape.Reset();
            lid.SetLocalTapeProgress(0f);
            lid.RequestOpen();
        }
        else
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
        Camera tableCamera = table.View.topCamera;
        if (lid != null && !lid.IsSealed)
        {
            orbit.Tick(tableCamera.transform);
            if (!dragger.IsDragging)
            {
                rotator.Tick(lid);
            }
        }
        if (lid != null && lid.IsSealed)
        {
            dragger.Release(box);
            dragger.Reset();
            cursor.Tick(false);
            return;
        }
        if (lid != null && !lid.IsClosed)
        {
            dragger.Tick(tableCamera, box);
            cursor.Tick(dragger.IsDragging);
            return;
        }
        dragger.Release(box);
        dragger.Reset();
        UpdateTaping();
        cursor.Tick(tape.IsDragging);
    }

    private void UpdateTaping()
    {
        Camera cam = table.View.topCamera;
        if (!tape.IsDragging)
        {
            if (!Input.GetMouseButtonDown(0))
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

        if (!Input.GetMouseButton(0))
        {
            tape.StopStroke();
            return;
        }

        bool completed = tape.Drag(cam, lid);
        lid.SetLocalTapeProgress(tape.Progress);

        if (completed)
        {
            lid.RequestSeal();
            table.RequestLockBoxContents(box);
            tape.StopDrag();
        }
    }

    public void End()
    {
        if (!IsActive)
        {
            return;
        }

        bool isBoxSealed = lid != null && lid.IsSealed;

        if (!isBoxSealed)
        {
            if (lid != null)
            {
                lid.SetLocalTapeProgress(0f);
            }

            if (table != null && box != null)
            {
                table.RequestRepackOnExit(box);
            }
        }

        if (table != null)
        {
            orbit.Restore(table.View.topCamera.transform);
            table.View.Hide();
        }

        cursor.Restore();
        playerCamera.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        InputController.Instance.ChangeGameMode(InputMode.Gameplay);
        IsActive = false;
        Current = null;
        dragger.Release(box);
        dragger.Reset();
        box = null;
        lid = null;
        table = null;
    }

    private void OnDisable()
    {
        if (IsActive)
        {
            cursor.Restore();
        }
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