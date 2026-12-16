using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class PlayerController : NetworkBehaviour
{
    private NetworkCharacterController characterController;
    private PlayerOutfitSwitcher outfitSwitcher;

    [SerializeField] private float velocity = 5f;
    [SerializeField] private float runVelocity = 9f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaDrainPerSecond = 20f;
    [SerializeField] private float staminaRegenPerSecond = 15f;
    [SerializeField] private float regenDelay = 1.5f;
    [SerializeField] private float exhaustedRecover = 25f;
    [SerializeField] private KeyCode showProductKey = KeyCode.G;
    [SerializeField] private string productShowStateName = "root_anim_productshow";
    [SerializeField] private string showProductPromptLabel = "Show Product Animation";

    [Networked] public float Stamina { get; set; }
    [Networked] public NetworkBool IsExhausted { get; set; }
    [Networked] private TickTimer regenTimer { get; set; }
    [Networked] public NetworkBool IsShowingProduct { get; set; }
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

    private readonly List<ActionPromptEntry> playerPromptBuffer = new List<ActionPromptEntry>();
    private bool localShowRequested;
    private bool enteredShowState;

    private void Awake()
    {
        characterController = GetComponent<NetworkCharacterController>();
        outfitSwitcher = GetComponent<PlayerOutfitSwitcher>();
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

        if (IsShowingProduct)
        {
            characterController.Move(Vector3.zero);
            UpdateStamina(false);
            IsSprinting = false;
            IsWalking = false;
            transform.rotation = Quaternion.Euler(0f, NetworkYaw, 0f);
            return;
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
        Animator activeAnim = GetActiveAnimator();
        if (activeAnim != null)
        {
            activeAnim.SetBool("walking", IsWalking);
        }
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority)
        {
            return;
        }

        Animator activeAnim = GetActiveAnimator();

        if (localShowRequested)
        {
            if (activeAnim != null)
            {
                AnimatorStateInfo currentState = activeAnim.GetCurrentAnimatorStateInfo(0);
                AnimatorStateInfo nextState = activeAnim.GetNextAnimatorStateInfo(0);

                bool inCurrentShow = currentState.IsName(productShowStateName);
                bool transitioningToShow = activeAnim.IsInTransition(0) && nextState.IsName(productShowStateName);

                if (inCurrentShow || transitioningToShow)
                {
                    enteredShowState = true;
                }
                else if (enteredShowState && !activeAnim.IsInTransition(0))
                {
                    localShowRequested = false;
                    enteredShowState = false;
                    RPC_SetShowingProduct(false);
                }
            }
            else
            {
                localShowRequested = false;
                enteredShowState = false;
                RPC_SetShowingProduct(false);
            }
        }

        UpdateShowProductHUD();

        if (BoxSealing.IsActive || IsShowingProduct || localShowRequested)
        {
            return;
        }

        if (Input.GetKeyDown(showProductKey))
        {
            bool isStandingStill = !IsWalking && LastMoveInput.sqrMagnitude < 0.01f && characterController.Grounded;
            if (isStandingStill)
            {
                localShowRequested = true;
                enteredShowState = false;
                RPC_TriggerProductShow();
            }
        }
    }

    private void UpdateShowProductHUD()
    {
        if (ActionPromptsHUD.Instance == null)
        {
            return;
        }

        bool canShowPrompt = !BoxSealing.IsActive && !IsWalking && !IsShowingProduct && !localShowRequested;

        playerPromptBuffer.Clear();
        if (canShowPrompt)
        {
            playerPromptBuffer.Add(new ActionPromptEntry
            {
                enabled = true,
                action = RealInputAction.ShowProduct,
                label = showProductPromptLabel
            });
        }

        ActionPromptsHUD.Instance.SetPlayerPrompts(playerPromptBuffer);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
    private void RPC_TriggerProductShow()
    {
        if (HasStateAuthority)
        {
            IsShowingProduct = true;
        }

        Animator activeAnim = GetActiveAnimator();
        if (activeAnim != null)
        {
            activeAnim.SetTrigger("showProduct");
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_SetShowingProduct(bool showing)
    {
        IsShowingProduct = showing;
    }

    private Animator GetActiveAnimator()
    {
        if (outfitSwitcher != null && outfitSwitcher.ActiveAnimator != null)
        {
            return outfitSwitcher.ActiveAnimator;
        }

        return animator;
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