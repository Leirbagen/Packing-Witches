using Fusion;
using UnityEngine;

public class PlayerController : NetworkBehaviour
{
    private NetworkCharacterController characterController;

    [SerializeField] private float velocity = 5f;
    [SerializeField] private float runVelocity = 9f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaDrainPerSecond = 20f;
    [SerializeField] private float staminaRegenPerSecond = 15f;
    [SerializeField] private float regenDelay = 1.5f;
    [SerializeField] private float exhaustedRecover = 25f;

    [Networked] public float Stamina { get; set; }
    [Networked] public NetworkBool IsExhausted { get; set; }
    [Networked] private TickTimer regenTimer { get; set; }
    [Networked] public NetworkBool IsSprinting { get; set; }
    [Networked] public float NetworkYaw { get; set; }
    [Networked] public NetworkBool IsWalking { get; set; }
    [Networked] private Vector2 LastMoveInput { get; set; }
    [Networked] private NetworkBool LastRunInput { get; set; }
    [Networked] private int MissedInputTicks { get; set; }

    public Animator animator;

    public float StaminaNormalized => Stamina / Mathf.Max(1f, maxStamina);
    public AudioSource playerAudio;
    public AudioClip jumpSound;
    public GameObject cameraLook;

    private void Awake()
    {
        characterController = GetComponent<NetworkCharacterController>();
        characterController.acceleration = 60f;
        characterController.braking = 40f;
    }

    public override void Spawned()
    {
        base.Spawned();

        if (HasInputAuthority)
        {
            CameraController sceneCamera = FindFirstObjectByType<CameraController>();
            if (sceneCamera != null && cameraLook != null)
            {
                sceneCamera.SetTarget(transform, cameraLook.transform);

                PlayerInteractor interactor = GetComponent<PlayerInteractor>();
                if (interactor == null)
                {
                    interactor = GetComponentInChildren<PlayerInteractor>();
                }

                if (interactor != null)
                {
                    interactor.cameraTransform = sceneCamera.transform;
                }
            }
        }

        if (HasStateAuthority)
        {
            Stamina = maxStamina;
        }
    }

    public override void FixedUpdateNetwork()
    {
        base.FixedUpdateNetwork();

        if (!HasStateAuthority && !HasInputAuthority)
        {
            return;
        }

        Vector2 moveInput = Vector2.zero;
        bool jumpPressed = false;
        bool runPressed = false;

        if (GetInput(out NetworkInputData data))
        {
            NetworkYaw = data.look.x;
            moveInput = data.move;
            runPressed = data.buttons.IsSet(InputButton.run);
            jumpPressed = data.buttons.IsSet(InputButton.jump);

            LastMoveInput = moveInput;
            LastRunInput = runPressed;
            MissedInputTicks = 0;
        }
        else
        {
            MissedInputTicks++;
            if (MissedInputTicks <= 3)
            {
                moveInput = LastMoveInput;
                runPressed = LastRunInput;
            }
            else
            {
                LastMoveInput = Vector2.zero;
                LastRunInput = false;
            }
        }

        Quaternion yawRotation = Quaternion.Euler(0f, NetworkYaw, 0f);
        Vector3 cameraForward = yawRotation * Vector3.forward;
        Vector3 cameraRight = yawRotation * Vector3.right;

        Vector3 moveDirection = (cameraRight * moveInput.x) + (cameraForward * moveInput.y);
        if (moveDirection.sqrMagnitude > 1f)
        {
            moveDirection.Normalize();
        }

        bool isRunning = runPressed && moveDirection.sqrMagnitude > 0.01f && !IsExhausted && Stamina > 0f;

        if (isRunning)
        {
            characterController.maxSpeed = runVelocity;
        }
        else
        {
            characterController.maxSpeed = velocity;
        }

        if (jumpPressed && characterController.Grounded)
        {
            characterController.Jump();
            if (Runner.IsForward && playerAudio != null && jumpSound != null)
            {
                playerAudio.PlayOneShot(jumpSound);
            }
        }

        characterController.Move(moveDirection);

        UpdateStamina(isRunning);

        bool isWalking = false;

        if (moveDirection.sqrMagnitude > 0.01f && characterController.Grounded)
        {
            isWalking = true;
        }

        IsSprinting = isRunning;
        IsWalking = isWalking;

        transform.rotation = Quaternion.Euler(0f, NetworkYaw, 0f);
    }

    public override void Render()
    {
        if (animator != null)
        {
            animator.SetBool("walking", IsWalking);
        }
    }

    private void UpdateStamina(bool isRunning)
    {
        if (isRunning)
        {
            Stamina = Mathf.Max(0f, Stamina - staminaDrainPerSecond * Runner.DeltaTime);
            regenTimer = TickTimer.CreateFromSeconds(Runner, regenDelay);

            if (Stamina <= 0f)
            {
                IsExhausted = true;
            }
        }
        else if (regenTimer.ExpiredOrNotRunning(Runner))
        {
            Stamina = Mathf.Min(maxStamina, Stamina + staminaRegenPerSecond * Runner.DeltaTime);

            if (IsExhausted && Stamina >= exhaustedRecover)
            {
                IsExhausted = false;
            }
        }
    }
}