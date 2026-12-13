using UnityEngine;
using UnityEngine.EventSystems;

public class BoxSealing : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static BoxSealing Current { get; private set; }
    private Camera playerCamera;
    [SerializeField] private TapeDrawer tape = new TapeDrawer();
    [SerializeField] private BoxRotator rotator = new BoxRotator();
    [SerializeField] private ItemDragger dragger = new ItemDragger();
    [SerializeField] private PackingCursor cursor = new PackingCursor();
    [SerializeField] private KeyCode changeViewKey = KeyCode.V;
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
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cursor.Begin();
        if (InputController.Instance != null)
        {
            InputController.Instance.ChangeGameMode(InputMode.Menu);
        }
        UpdatePackingUI();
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
        if (Input.GetKeyDown(changeViewKey))
        {
            table.View.ToggleView();
        }

        Camera tableCamera = table.View.ActiveCamera;

        if (lid != null && !lid.IsSealed)
        {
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
        }
        else if (lid != null && !lid.IsClosed)
        {
            dragger.Tick(tableCamera, box);
            cursor.Tick(dragger.IsDragging);
        }
        else
        {
            dragger.Release(box);
            dragger.Reset();
            UpdateTaping();
            cursor.Tick(tape.IsDragging);
        }

        UpdatePackingUI();
    }

    private void UpdatePackingUI()
    {
        if (table == null || table.View == null || table.View.controlsUI == null || lid == null)
        {
            return;
        }

        table.View.controlsUI.UpdateState(lid.IsClosed, lid.IsSealed, dragger.IsDragging);
    }

    private void UpdateTaping()
    {
        Camera cam = table.View.ActiveCamera;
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
            table.View.Hide();
        }

        cursor.Restore();
        playerCamera.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (InputController.Instance != null)
        {
            InputController.Instance.ChangeGameMode(InputMode.Gameplay);
        }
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