using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class WheelGamepadScroll : ScrollRect
{
    public float gamepadScrollSpeed = 600f;
    public float gamepadDeadzone = 0.2f;
    public float minScrollDistance = 200f;

    public override void OnBeginDrag(PointerEventData eventData) { }
    public override void OnDrag(PointerEventData eventData) { }
    public override void OnEndDrag(PointerEventData eventData) { }

    public override void OnScroll(PointerEventData data)
    {
        if (!IsActive() || content == null || viewport == null)
        {
            return;
        }

        MoveContent(-data.scrollDelta.y * scrollSensitivity);
    }

    private void Update()
    {
        if (!Application.isPlaying || !ReInput.isReady || ReInput.controllers.joystickCount == 0)
        {
            return;
        }

        Joystick joystick = ReInput.controllers.Joysticks[0];
        float stickY = ReadRightStickY(joystick);

        if (Mathf.Abs(stickY) > gamepadDeadzone)
        {
            MoveContent(-stickY * gamepadScrollSpeed * Time.unscaledDeltaTime);
        }
    }

    private void MoveContent(float deltaY)
    {
        float overflow = content.rect.height - viewport.rect.height;
        float maxScroll = Mathf.Max(minScrollDistance, overflow);

        Vector2 pos = content.anchoredPosition;
        pos.y = Mathf.Clamp(pos.y + deltaY, 0f, maxScroll);
        content.anchoredPosition = pos;
    }

    private float ReadRightStickY(Joystick joystick)
    {
        IGamepadTemplate gamepad = joystick.GetTemplate<IGamepadTemplate>();
        if (gamepad != null)
        {
            return gamepad.rightStick.vertical.value;
        }

        return joystick.axisCount > 3 ? -joystick.GetAxis(3) : 0f;
    }
}