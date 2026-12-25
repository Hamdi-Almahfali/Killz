using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    [Header("Running")]
    [SerializeField] private float runSpeed = 10f;
    [SerializeField] private float groundAcceleration = 80f;
    [SerializeField] private float airAcceleration = 30f;
    [SerializeField] private float momentumFriction = 20f;   // bleeds off extra speed while running

    [Header("Jumping")]
    [SerializeField] private float jumpHeight = 2f;
    [SerializeField] private float gravity = 30f;
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpBufferTime = 0.1f;

    [Header("Sliding")]
    [SerializeField] private float slideStartSpeed = 15f;
    [SerializeField] private float slideFriction = 6f;
    [SerializeField] private float slopeAcceleration = 30f;
    [SerializeField] private float maxSlideSpeed = 30f;
    [SerializeField] private float minSlideSpeed = 5f;
    [SerializeField] private float slideSteering = 60f;      // degrees per second
    [SerializeField] private float crouchMoveSpeed = 4f;     // used when stuck under a ceiling

    [Header("Body")]
    [SerializeField] private float standHeight = 2f;
    [SerializeField] private float slideHeight = 1f;
    [SerializeField] private float radius = 0.4f;
    [SerializeField] private LayerMask groundMask = ~0;

    public bool IsSliding { get; private set; }
    public bool IsGrounded { get; private set; }
    public float RunSpeed => runSpeed;
    public float MaxSlideSpeed => maxSlideSpeed;
    public float HorizontalSpeed => velocity.magnitude;

    private CharacterController controller;
    private Vector3 velocity;          // horizontal only
    private float verticalVelocity;
    private Vector3 groundNormal = Vector3.up;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float slideBufferTimer;
    private float jumpLockTimer;       // stops the ground check re-grabbing us right after a jump
    private bool momentumFollowsLook;  // true from a slide cancel until we land
    private readonly Collider[] overlaps = new Collider[8];

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.radius = radius;
        controller.slopeLimit = 50f;
        controller.stepOffset = 0.3f;
        SetHeight(standHeight);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed) input.y += 1f;
        if (kb.sKey.isPressed) input.y -= 1f;
        if (kb.dKey.isPressed) input.x += 1f;
        if (kb.aKey.isPressed) input.x -= 1f;
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 wish = transform.right * input.x + transform.forward * input.y;

        bool slideHeld = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
        bool slidePressed = kb.leftCtrlKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame;

        jumpBufferTimer = kb.spaceKey.wasPressedThisFrame ? jumpBufferTime : jumpBufferTimer - dt;
        slideBufferTimer = slidePressed ? 0.15f : slideBufferTimer - dt;
        jumpLockTimer -= dt;

        bool wasGrounded = IsGrounded;
        CheckGround();
        coyoteTimer = IsGrounded ? coyoteTime : coyoteTimer - dt;
        if (IsGrounded) momentumFollowsLook = false;

        // Landing with the slide key held starts a new slide
        if (IsGrounded && !wasGrounded && slideHeld) slideBufferTimer = 0.15f;

        if (!IsSliding && IsGrounded && slideHeld && slideBufferTimer > 0f) StartSlide(wish);

        if (IsSliding) UpdateSlide(wish, slideHeld, dt);
        else if (IsGrounded) UpdateRun(wish, dt);
        else UpdateAir(wish, dt);

        // Stand back up after a slide ended under a ceiling
        if (!IsSliding && controller.height < standHeight && CanStand()) SetHeight(standHeight);

        // Jump. Doing this mid-slide is the slide cancel: horizontal speed is kept.
        if (jumpBufferTimer > 0f && coyoteTimer > 0f && CanStand())
        {
            verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
            if (IsSliding) momentumFollowsLook = true; // slide cancel
            IsSliding = false;
            IsGrounded = false;
            SetHeight(standHeight);
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            jumpLockTimer = 0.15f;
        }

        // All horizontal speed points where the player is facing
        if (momentumFollowsLook) velocity = transform.forward * velocity.magnitude;

        Move(dt);
    }

    private void CheckGround()
    {
        IsGrounded = false;
        groundNormal = Vector3.up;
        if (jumpLockTimer > 0f || verticalVelocity > 0f) return;

        Vector3 origin = transform.position + Vector3.up * (radius + 0.1f);
        float distance = coyoteTimer >= coyoteTime ? 0.5f : 0.25f; // reach further to stick to slopes

        if (Physics.SphereCast(origin, radius * 0.9f, Vector3.down, out RaycastHit hit,
                distance, groundMask, QueryTriggerInteraction.Ignore)
            && Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit)
        {
            IsGrounded = true;
            groundNormal = hit.normal;
        }
    }

    private void UpdateRun(Vector3 wish, float dt)
    {
        float speed = velocity.magnitude;

        if (speed > runSpeed + 0.1f && wish.sqrMagnitude > 0f)
        {
            // Keep momentum from a slide and lose it gradually
            float newSpeed = Mathf.MoveTowards(speed, runSpeed, momentumFriction * dt);
            Vector3 dir = Vector3.RotateTowards(velocity.normalized, wish.normalized, 8f * dt, 0f);
            velocity = dir * newSpeed;
        }
        else
        {
            float target = controller.height < standHeight ? crouchMoveSpeed : runSpeed;
            velocity = Vector3.MoveTowards(velocity, wish * target, groundAcceleration * dt);
        }
    }

    private void UpdateAir(Vector3 wish, float dt)
    {
        if (momentumFollowsLook) return;     // the mouse steers after a slide cancel
        if (wish.sqrMagnitude == 0f) return; // no input: keep flying

        float speed = Mathf.Max(velocity.magnitude, runSpeed);
        velocity = Vector3.MoveTowards(velocity, wish.normalized * speed, airAcceleration * dt);
    }

    private void StartSlide(Vector3 wish)
    {
        Vector3 downhill = Flat(Vector3.ProjectOnPlane(Vector3.down, groundNormal));
        bool onSlope = downhill.magnitude > 0.1f;
        if (velocity.magnitude < 3f && !onSlope) return;

        Vector3 dir;
        if (velocity.magnitude >= 1f) dir = velocity.normalized;
        else if (onSlope) dir = downhill.normalized;
        else dir = transform.forward;

        // Max, not add, so chaining slide cancels cannot build endless speed
        velocity = dir * Mathf.Max(velocity.magnitude, slideStartSpeed);
        IsSliding = true;
        slideBufferTimer = 0f;
        SetHeight(slideHeight);
    }

    private void UpdateSlide(Vector3 wish, bool slideHeld, float dt)
    {
        if (!IsGrounded)
        {
            IsSliding = false; // slid off a ledge
            return;
        }

        Vector3 downhill = Flat(Vector3.ProjectOnPlane(Vector3.down, groundNormal));

        velocity += downhill * (slopeAcceleration * dt);
        velocity = Vector3.MoveTowards(velocity, Vector3.zero, slideFriction * dt);

        if (wish.sqrMagnitude > 0f && Vector3.Dot(wish, velocity) > 0f)
        {
            velocity = Vector3.RotateTowards(velocity, wish.normalized * velocity.magnitude,
                slideSteering * Mathf.Deg2Rad * dt, 0f);
        }

        velocity = Vector3.ClampMagnitude(velocity, maxSlideSpeed);

        bool goingDownhill = Vector3.Dot(velocity, downhill) > 0.5f;
        if (!slideHeld || (velocity.magnitude < minSlideSpeed && !goingDownhill))
        {
            IsSliding = false;
        }
    }

    private void Move(float dt)
    {
        Vector3 motion;

        if (IsGrounded)
        {
            // Follow the ground so we don't bounce down slopes
            motion = Vector3.ProjectOnPlane(velocity, groundNormal).normalized * velocity.magnitude;
            verticalVelocity = -2f;
            motion.y += verticalVelocity;
        }
        else
        {
            verticalVelocity -= gravity * dt;
            motion = velocity + Vector3.up * verticalVelocity;
        }

        CollisionFlags flags = controller.Move(motion * dt);

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Lose the speed that points into a wall
        if (Mathf.Abs(hit.normal.y) < 0.3f && Vector3.Dot(velocity, hit.normal) < 0f)
        {
            velocity = Vector3.ProjectOnPlane(velocity, Flat(hit.normal).normalized);
            momentumFollowsLook = false; // hitting a wall ends the redirect
        }
    }

    private bool CanStand()
    {
        if (controller.height >= standHeight) return true;

        Vector3 bottom = transform.position + Vector3.up * slideHeight;
        Vector3 top = transform.position + Vector3.up * (standHeight - radius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius * 0.9f, overlaps,
            groundMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (overlaps[i] != controller) return false;
        }
        return true;
    }

    private void SetHeight(float height)
    {
        controller.height = height;
        controller.center = Vector3.up * (height * 0.5f); // feet stay at the object's position
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
