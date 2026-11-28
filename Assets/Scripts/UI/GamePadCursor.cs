using System.Collections.Generic;
using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GamepadCursor : MonoBehaviour
{
    public RectTransform cursorTransform;
    public Image cursorImage;
    public float cursorSpeed = 900f;
    public float deadzone = 0.2f;
    public Color normalColor = Color.white;
    public Color hoverColor = Color.yellow;

    private Vector2 cursorPosition;
    private Vector3 lastMousePosition;
    private bool usingGamepad;
    private GameObject currentHovered;

    private PointerEventData pointerData;
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    private void Awake()
    {
        DisableCursorRaycasts();
        cursorPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        lastMousePosition = Input.mousePosition;
        SetCursorVisual(false);
    }

    private void DisableCursorRaycasts()
    {
        if (cursorTransform == null)
        {
            return;
        }

        Graphic[] graphics = cursorTransform.GetComponentsInChildren<Graphic>(true);
        foreach (Graphic g in graphics)
        {
            g.raycastTarget = false;
        }
    }

    private void Update()
    {
        if (!ReInput.isReady || EventSystem.current == null)
        {
            return;
        }

        // Hidden during active gameplay
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            if (usingGamepad)
            {
                ClearHover();
                SetCursorVisual(false);
                usingGamepad = false;
            }
            return;
        }

        Joystick joystick = GetFirstConnectedJoystick();
        if (joystick == null)
        {
            if (usingGamepad)
            {
                SwitchToMouse();
            }
            return;
        }

        Vector2 stick = ReadLeftStick(joystick);
        bool submitDown = ReadSubmitDown(joystick);

        bool gamepadMoved = stick.magnitude > deadzone || submitDown || joystick.GetAnyButtonDown();
        bool mouseMoved = (Input.mousePosition - lastMousePosition).sqrMagnitude > 9f || Input.GetMouseButtonDown(0);
        lastMousePosition = Input.mousePosition;

        if (gamepadMoved && !usingGamepad)
        {
            usingGamepad = true;
            cursorPosition = Input.mousePosition;
            Cursor.visible = false;
            SetCursorVisual(true);
        }
        else if (mouseMoved && usingGamepad)
        {
            SwitchToMouse();
            return;
        }

        if (!usingGamepad)
        {
            return;
        }

        if (stick.magnitude > deadzone)
        {
            cursorPosition += stick * cursorSpeed * Time.unscaledDeltaTime;
            cursorPosition.x = Mathf.Clamp(cursorPosition.x, 0f, Screen.width);
            cursorPosition.y = Mathf.Clamp(cursorPosition.y, 0f, Screen.height);
        }

        if (cursorTransform != null)
        {
            cursorTransform.position = cursorPosition;
        }

        ProcessUI(submitDown);
    }

    private void ProcessUI(bool submitDown)
    {
        if (pointerData == null)
        {
            pointerData = new PointerEventData(EventSystem.current);
        }

        pointerData.Reset();
        pointerData.position = cursorPosition;

        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, raycastResults);

        GameObject clickableTarget = null;
        RaycastResult validResult = default;

        foreach (RaycastResult result in raycastResults)
        {
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(result.gameObject);
            if (handler != null)
            {
                clickableTarget = handler;
                validResult = result;
                break;
            }
        }

        if (clickableTarget != currentHovered)
        {
            if (currentHovered != null)
            {
                ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerExitHandler);
            }

            currentHovered = clickableTarget;

            if (currentHovered != null)
            {
                pointerData.pointerCurrentRaycast = validResult;
                ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerEnterHandler);
            }
        }

        if (cursorImage != null)
        {
            cursorImage.color = currentHovered != null ? hoverColor : normalColor;
        }

        if (submitDown && currentHovered != null)
        {
            pointerData.pointerCurrentRaycast = validResult;
            pointerData.pointerPressRaycast = validResult;

            EventSystem.current.SetSelectedGameObject(currentHovered);
            ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerClickHandler);
        }
    }

    private Joystick GetFirstConnectedJoystick()
    {
        if (ReInput.controllers.joystickCount == 0)
        {
            return null;
        }

        return ReInput.controllers.Joysticks[0];
    }

    private Vector2 ReadLeftStick(Joystick joystick)
    {
        IGamepadTemplate gamepad = joystick.GetTemplate<IGamepadTemplate>();
        if (gamepad != null)
        {
            return gamepad.leftStick.value;
        }

        float x = joystick.axisCount > 0 ? joystick.GetAxis(0) : 0f;
        float y = joystick.axisCount > 1 ? -joystick.GetAxis(1) : 0f;
        return new Vector2(x, y);
    }

    private bool ReadSubmitDown(Joystick joystick)
    {
        IGamepadTemplate gamepad = joystick.GetTemplate<IGamepadTemplate>();
        if (gamepad != null)
        {
            return gamepad.actionBottomRow1.justPressed;
        }

        return joystick.buttonCount > 0 && joystick.GetButtonDown(0);
    }

    private void SwitchToMouse()
    {
        usingGamepad = false;
        ClearHover();
        SetCursorVisual(false);
        Cursor.visible = true;
    }

    private void ClearHover()
    {
        if (currentHovered != null && pointerData != null)
        {
            ExecuteEvents.Execute(currentHovered, pointerData, ExecuteEvents.pointerExitHandler);
        }

        currentHovered = null;

        if (cursorImage != null)
        {
            cursorImage.color = normalColor;
        }
    }

    private void SetCursorVisual(bool visible)
    {
        if (cursorTransform != null && cursorTransform.gameObject != gameObject)
        {
            cursorTransform.gameObject.SetActive(visible);
        }

        if (cursorImage != null)
        {
            cursorImage.enabled = visible;
        }

        if (visible && cursorTransform != null)
        {
            cursorTransform.SetAsLastSibling();
        }
    }
}