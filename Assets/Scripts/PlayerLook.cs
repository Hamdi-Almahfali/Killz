using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerMotor))]
public class PlayerLook : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private Camera playerCamera;

    [Header("Mouse")]
    [SerializeField] private float sensitivity = 0.1f;

    [Header("Camera height")]
    [SerializeField] private float standEyeHeight = 1.6f;
    [SerializeField] private float slideEyeHeight = 0.7f;
    [SerializeField] private float heightSmoothing = 15f;

    [Header("Field of view (vertical)")]
    [SerializeField] private float baseFov = 68f;
    [SerializeField] private float runFovBonus = 4f;     // at full run speed
    [SerializeField] private float fastFovBonus = 12f;   // at max slide speed
    [SerializeField] private float fovSmoothing = 8f;

    private PlayerMotor motor;
    private float pitch;

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        playerCamera.fieldOfView = baseFov;
        LockCursor(true);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        if (mouse == null || kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
        if (mouse.leftButton.wasPressedThisFrame) LockCursor(true);
        if (Cursor.lockState != CursorLockMode.Locked) return;

        // Mouse delta is already per frame, so no Time.deltaTime here
        Vector2 look = mouse.delta.ReadValue() * sensitivity;
        transform.Rotate(0f, look.x, 0f);
        pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;

        // Smooth crouch when sliding
        float targetHeight = motor.IsSliding ? slideEyeHeight : standEyeHeight;
        Vector3 pos = cameraPivot.localPosition;
        pos.y = Mathf.Lerp(pos.y, targetHeight, 1f - Mathf.Exp(-heightSmoothing * dt));
        cameraPivot.localPosition = pos;

        // Small FOV bump from running, bigger one from going faster than that
        float speed = motor.HorizontalSpeed;
        float bonus = speed <= motor.RunSpeed
            ? runFovBonus * Mathf.InverseLerp(0f, motor.RunSpeed, speed)
            : Mathf.Lerp(runFovBonus, fastFovBonus,
                Mathf.InverseLerp(motor.RunSpeed, motor.MaxSlideSpeed, speed));

        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, baseFov + bonus,
            1f - Mathf.Exp(-fovSmoothing * dt));
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}