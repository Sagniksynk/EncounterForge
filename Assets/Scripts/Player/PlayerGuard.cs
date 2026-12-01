using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CharacterController), typeof(PlayerInput), typeof(Health))]
public sealed class PlayerGuard : MonoBehaviour
{
    internal const float RaiseSeconds = 0.14f;
    private const float FrontArcDot = 0.5f;
    private const float ClashEffectLifetime = 0.55f;

    [SerializeField] private Transform shield;
    [SerializeField] private GameObject clashEffect;
    [SerializeField, Min(0.01f)] private float shieldRadius = 0.44f;
    [SerializeField] private float shieldFaceDepth = 0.12f;

    private CharacterController controller;
    private Health health;
    private PlayerElement element;
    private InputAction guard;
    private float raisedAt = float.PositiveInfinity;

    public bool IsHeld => isActiveAndEnabled && guard != null && guard.IsPressed() &&
        controller.isGrounded && !health.IsDepleted && (element == null || !element.IsCasting);

    public event Action Blocked;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        element = GetComponent<PlayerElement>();
    }

    private void Start()
    {
        guard = GetComponent<PlayerInput>().actions?.FindAction("Player/Guard");
        if (guard == null)
        {
            Debug.LogError("Player guard requires the Player/Guard input action.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!IsHeld)
            raisedAt = float.PositiveInfinity;
        else if (float.IsPositiveInfinity(raisedAt))
            raisedAt = Time.time + RaiseSeconds;
    }

    private void OnDisable() => raisedAt = float.PositiveInfinity;

    internal readonly struct Contact
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;

        public Contact(Vector3 point, Vector3 normal)
        {
            Point = point;
            Normal = normal;
        }
    }

    private bool CanBlock(Vector3 directionToThreat)
    {
        if (!IsHeld || Time.time < raisedAt || shield == null)
            return false;

        Vector3 planarDirection = Vector3.ProjectOnPlane(directionToThreat, Vector3.up);
        return Vector3.Dot(transform.forward, planarDirection.normalized) >= FrontArcDot;
    }

    internal bool TryGetMeleeContact(Vector3 directionToThreat, Vector3 strikePoint, out Contact contact)
    {
        contact = default;
        if (!CanBlock(directionToThreat))
            return false;

        Vector3 local = shield.InverseTransformPoint(strikePoint);
        Vector2 face = Vector2.ClampMagnitude(new Vector2(local.x, local.y), shieldRadius);
        contact = MakeContact(face);
        return true;
    }

    internal bool TrySweepArrow(Vector3 origin, Vector3 direction, float maxDistance, float tipRadius,
        out float distance, out Contact contact)
    {
        distance = 0f;
        contact = default;
        if (!CanBlock(-direction))
            return false;

        Vector3 normal = shield.forward;
        float approach = -Vector3.Dot(direction, normal);
        float fromFace = Vector3.Dot(origin - shield.TransformPoint(0f, 0f, shieldFaceDepth), normal);
        if (approach <= 0.001f || fromFace < -tipRadius)
            return false;

        distance = Mathf.Max(0f, (fromFace - tipRadius) / approach);
        if (distance > maxDistance)
            return false;

        Vector3 local = shield.InverseTransformPoint(origin + direction * distance);
        Vector2 face = new(local.x, local.y);
        float scale = Mathf.Abs(shield.lossyScale.x);
        if (scale < 0.001f)
            return false;

        float sweptRadius = shieldRadius + tipRadius / scale;
        if (face.sqrMagnitude > sweptRadius * sweptRadius)
            return false;

        contact = MakeContact(Vector2.ClampMagnitude(face, shieldRadius));
        return true;
    }

    private Contact MakeContact(Vector2 face) =>
        new(shield.TransformPoint(face.x, face.y, shieldFaceDepth), shield.forward);

    internal void ConfirmBlock(Contact contact)
    {
        if (clashEffect != null)
        {
            var effect = Instantiate(clashEffect, contact.Point + contact.Normal * 0.01f,
                Quaternion.LookRotation(contact.Normal));
            Destroy(effect, ClashEffectLifetime);
        }

        Blocked?.Invoke();
    }
}
