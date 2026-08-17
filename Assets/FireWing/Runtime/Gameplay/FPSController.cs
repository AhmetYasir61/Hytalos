using UnityEngine;
using UnityEngine.InputSystem;

namespace FireWing.Gameplay
{
    /// <summary>
    /// First-person character controller for the FireWing sample game.
    ///
    /// Reads devices directly through the Input System's low-level API so it works
    /// whether or not an .inputactions asset is wired up — one less setup step for
    /// anyone opening a map straight out of FWEditor.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FPSController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] float m_WalkSpeed = 4.2f;
        [SerializeField] float m_SprintSpeed = 7.4f;
        [SerializeField] float m_CrouchSpeed = 2.0f;
        [SerializeField] float m_Acceleration = 14f;
        [SerializeField] float m_AirControl = 0.35f;
        [SerializeField] float m_JumpHeight = 1.15f;
        [SerializeField] float m_Gravity = -22f;

        [Header("Look")]
        [SerializeField] float m_Sensitivity = 0.12f;
        [SerializeField] float m_PitchMin = -85f;
        [SerializeField] float m_PitchMax = 85f;
        [SerializeField] Transform m_CameraPivot;

        [Header("Feel")]
        [SerializeField] float m_StandHeight = 1.8f;
        [SerializeField] float m_CrouchHeight = 1.1f;
        [SerializeField] float m_HeadBobAmount = 0.035f;
        [SerializeField] float m_HeadBobSpeed = 9f;
        [SerializeField, Tooltip("Grace period after leaving a ledge where a jump still registers.")]
        float m_CoyoteTime = 0.12f;

        CharacterController m_Controller;
        Vector3 m_Velocity;
        Vector3 m_HorizontalVelocity;
        float m_Pitch;
        float m_BobPhase;
        float m_CameraBaseY;
        float m_LastGroundedTime;
        bool m_Crouching;

        public bool LookEnabled { get; set; } = true;

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Controller.height = m_StandHeight;

            if (m_CameraPivot == null && Camera.main != null)
                m_CameraPivot = Camera.main.transform;

            if (m_CameraPivot != null)
                m_CameraBaseY = m_CameraPivot.localPosition.y;
        }

        void OnEnable() => SetCursorLocked(true);
        void OnDisable() => SetCursorLocked(false);

        void Update()
        {
            HandleLook();
            HandleCrouch();
            HandleMove();
            HandleHeadBob();

            // Escape releases the cursor so the player can reach the pause UI.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && LookEnabled)
                SetCursorLocked(true);
        }

        void HandleLook()
        {
            if (!LookEnabled || Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 delta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            transform.Rotate(Vector3.up, delta.x * m_Sensitivity, Space.World);

            m_Pitch = Mathf.Clamp(m_Pitch - delta.y * m_Sensitivity, m_PitchMin, m_PitchMax);
            if (m_CameraPivot != null)
                m_CameraPivot.localRotation = Quaternion.Euler(m_Pitch, 0f, 0f);
        }

        void HandleCrouch()
        {
            var kb = Keyboard.current;
            bool wantCrouch = kb != null && kb.leftCtrlKey.isPressed;

            // Refuse to stand up under a ceiling.
            if (m_Crouching && !wantCrouch)
            {
                float needed = m_StandHeight - m_CrouchHeight;
                if (Physics.Raycast(transform.position, Vector3.up, needed + 0.1f))
                    wantCrouch = true;
            }

            m_Crouching = wantCrouch;
            float target = m_Crouching ? m_CrouchHeight : m_StandHeight;
            m_Controller.height = Mathf.Lerp(m_Controller.height, target, Time.deltaTime * 12f);
            m_Controller.center = new Vector3(0f, m_Controller.height * 0.5f, 0f);
        }

        void HandleMove()
        {
            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool sprint = false, jump = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                sprint = kb.leftShiftKey.isPressed && !m_Crouching;
                jump = kb.spaceKey.wasPressedThisFrame;
            }

            input = Vector2.ClampMagnitude(input, 1f);

            float speed = m_Crouching ? m_CrouchSpeed : (sprint ? m_SprintSpeed : m_WalkSpeed);
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;

            bool grounded = m_Controller.isGrounded;
            if (grounded) m_LastGroundedTime = Time.time;

            float control = grounded ? 1f : m_AirControl;
            m_HorizontalVelocity = Vector3.MoveTowards(
                m_HorizontalVelocity, wish, m_Acceleration * control * Time.deltaTime);

            if (grounded && m_Velocity.y < 0f)
                m_Velocity.y = -2f; // keep the controller pinned to the ground

            bool canJump = Time.time - m_LastGroundedTime <= m_CoyoteTime;
            if (jump && canJump && !m_Crouching)
            {
                m_Velocity.y = Mathf.Sqrt(m_JumpHeight * -2f * m_Gravity);
                m_LastGroundedTime = -999f;
            }

            m_Velocity.y += m_Gravity * Time.deltaTime;

            Vector3 motion = m_HorizontalVelocity + Vector3.up * m_Velocity.y;
            m_Controller.Move(motion * Time.deltaTime);
        }

        void HandleHeadBob()
        {
            if (m_CameraPivot == null) return;

            float planarSpeed = new Vector2(m_HorizontalVelocity.x, m_HorizontalVelocity.z).magnitude;
            if (m_Controller.isGrounded && planarSpeed > 0.3f)
                m_BobPhase += Time.deltaTime * m_HeadBobSpeed * (planarSpeed / m_WalkSpeed);
            else
                m_BobPhase = Mathf.Lerp(m_BobPhase, 0f, Time.deltaTime * 6f);

            float bob = Mathf.Sin(m_BobPhase) * m_HeadBobAmount;
            var p = m_CameraPivot.localPosition;
            float crouchOffset = m_Crouching ? -(m_StandHeight - m_Controller.height) : 0f;
            p.y = Mathf.Lerp(p.y, m_CameraBaseY + bob + crouchOffset, Time.deltaTime * 14f);
            m_CameraPivot.localPosition = p;
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
