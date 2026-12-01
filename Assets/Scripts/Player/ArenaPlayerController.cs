using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(PlayerInput))]
public sealed class ArenaPlayerController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField, Min(0)] private float walkSpeed = 4.5f;
    [SerializeField, Min(0)] private float sprintSpeed = 7f;
    [SerializeField, Range(0.1f, 1f)] private float guardSpeedMultiplier = 0.55f;
    [SerializeField, Min(0)] private float jumpHeight = 1.1f;
    [SerializeField, Min(0.01f)] private float gravity = 20f;
    [SerializeField, Min(0.01f)] private float acceleration = 35f;
    [SerializeField, Min(0.01f)] private float braking = 50f;

    private CharacterController controller;
    private Health health;
    private PlayerGuard guard;
    private PlayerElement element;
    private InputAction move;
    private InputAction sprint;
    private InputAction jump;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float groundStepOffset;

    public float AnimationSpeed => Vector3.ProjectOnPlane(controller.velocity, Vector3.up).magnitude;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        guard = GetComponent<PlayerGuard>();
        element = GetComponent<PlayerElement>();
        groundStepOffset = controller.stepOffset;
    }

    private void Start()
    {
        var actions = GetComponent<PlayerInput>().actions;
        move = actions?.FindAction("Player/Move");
        sprint = actions?.FindAction("Player/Sprint");
        jump = actions?.FindAction("Player/Jump");

        if (cameraTransform == null || move == null || sprint == null || jump == null)
        {
            Debug.LogError("Arena player requires a camera and the Player/Move, Sprint, and Jump actions.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        planarVelocity = Vector3.zero;
        verticalVelocity = 0f;
        controller.stepOffset = groundStepOffset;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool defeated = health != null && health.IsDepleted;
        bool planted = defeated || (element != null && element.IsCasting);
        Vector2 input = planted ? Vector2.zero : Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
        Vector3 forward = Vector3.Cross(right, Vector3.up);
        bool guarding = guard != null && guard.IsHeld;
        float speed = guarding ? walkSpeed * guardSpeedMultiplier : sprint.IsPressed() ? sprintSpeed : walkSpeed;
        Vector3 direction = right * input.x + forward * input.y;
        if (direction.sqrMagnitude > 0f)
            transform.rotation = Quaternion.LookRotation(direction);

        Vector3 targetVelocity = direction * speed;
        planarVelocity = planted ? Vector3.zero : Vector3.MoveTowards(planarVelocity, targetVelocity,
            (input.sqrMagnitude > 0f ? acceleration : braking) * dt);

        bool grounded = controller.isGrounded;
        bool jumping = !planted && !guarding && grounded && jump.enabled && jump.WasPressedThisFrame();
        controller.stepOffset = grounded && !jumping ? groundStepOffset : 0f;

        if (jumping)
            verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
        else if (grounded && verticalVelocity <= 0f)
            verticalVelocity = -2f;

        float nextVerticalVelocity = verticalVelocity - gravity * dt;
        float verticalDisplacement = (verticalVelocity + nextVerticalVelocity) * 0.5f * dt;
        CollisionFlags hits = controller.Move(planarVelocity * dt + Vector3.up * verticalDisplacement);
        verticalVelocity = nextVerticalVelocity;
        if ((hits & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;
    }
}
