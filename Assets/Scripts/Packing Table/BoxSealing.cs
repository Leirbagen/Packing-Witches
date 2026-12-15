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
        if (IsActive || packingTable == null || localCamera == null)
        {
            return;
        }
        if (packingTable.View == null || packingTable.View.topCamera == null)
        {
            return;
        }
        playerCamera = localCamera;
        table = packingTable;
        SetBox(target);
        tape.Reset();
        dragger.Reset();
        rotator.Reset();
        IsActive = true;
        Current = this;
        SetWorldPromptsVisible(false);
        playerCamera.enabled = false;
        table.View.Show();
        if (box != null)
        {
            table.RequestUnpackToStaging(box);
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cursor.Begin();
        if (InputController.Instance != null)
        {
            InputController.Instance.ChangeGameMode(InputMode.Menu);
        }
        UpdatePackingUI();
    }

    private void SetBox(BoxContainer target)
    {
        box = target;
        lid = null;
        if (target != null)
        {
            lid = target.GetComponent<BoxLid>();
        }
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
        if (!IsActive || Current != this)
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

        if (table == null || table.View == null)
        {
            return;
        }
        Camera tableCamera = table.View.ActiveCamera;
        if (lid != null)
        {
            if (table.View.isSideActive)
            {
                lid.UpdateWallVisibility(table.View.ActiveCamera);
            }
            else
            {
                lid.ShowAllWalls();
            }
        }
        BoxContainer onSlot = table.Slot.FindBox();
        if (onSlot != box)
        {
            SetBox(onSlot);
            tape.Reset();
            dragger.Reset();
            SetWorldPromptsVisible(false);
        }
        if (box == null || lid == null)
        {
            cursor.Tick(false);
            TryClickShelf(tableCamera);
            UpdatePackingUI();
            return;
        }
        if (!lid.IsSealed)
        {
            if (!dragger.IsDragging)
            {
                rotator.Tick(lid);
            }
        }
        if (lid.IsSealed)
        {
            dragger.Release(box);
            dragger.Reset();
            cursor.Tick(false);
        }
        else if (!lid.IsClosed)
        {
            dragger.Tick(tableCamera, box, table.View.controlsUI);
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
        if (table == null || table.View == null || table.View.controlsUI == null)
        {
            return;
        }

        table.View.controlsUI.UpdateCapacity(box);

        if (box == null || lid == null)
        {
            table.View.controlsUI.SetNoBoxState();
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

        if (table != null && table.View != null)
        {
            if (table.View.controlsUI != null)
            {
                table.View.controlsUI.ResetState();
            }
            table.View.Hide();
        }

        SetWorldPromptsVisible(true);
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
        if (lid != null)
        {
            lid.ShowAllWalls();
        }
        lid = null;
        table = null;
    }

    private void OnDisable()
    {
        if (IsActive && Current == this)
        {
            SetWorldPromptsVisible(true);
            cursor.Restore();
        }
    }

    private void SetWorldPromptsVisible(bool visible)
    {
        WorldPromptUI[] prompts = FindObjectsByType<WorldPromptUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < prompts.Length; i++)
        {
            WorldPromptUI prompt = prompts[i];
            if (prompt == null)
            {
                continue;
            }

            if (prompt.visualContainer != null)
            {
                prompt.visualContainer.SetActive(visible);
            }
            else if (prompt.TryGetComponent(out Canvas promptCanvas))
            {
                promptCanvas.enabled = visible;
            }
        }
    }

    private void TryClickShelf(Camera cam)
    {
        if (!Input.GetMouseButtonDown(0))
        {
            return;
        }
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 20f, table.View.shelfLayer))
        {
            return;
        }
        BoxSpawner spawner = hit.collider.GetComponentInParent<BoxSpawner>();
        if (spawner != null)
        {
            spawner.RequestSpawn(table);
        }
    }
}