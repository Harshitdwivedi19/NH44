using UnityEngine;

namespace NH44.Core
{
    public enum LocomotionGait
    {
        Idle = 0,
        Walk = 1,
        Jog = 2,
        Sprint = 3,
        Crouch = 4
    }

    /// <summary>
    /// Responsive third-person character motor using Unity CharacterController.
    /// Includes input buffering for jump, acceleration/deceleration damping,
    /// gravity, slope handling, and reusable gait speeds for multiple protagonists.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonMotor : MonoBehaviour
    {
        [Header("Speeds (m/s)")]
        [SerializeField] private float walkSpeed = 2.0f;
        [SerializeField] private float jogSpeed = 4.6f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float crouchSpeed = 1.6f;

        [Header("Feel & Physics")]
        [SerializeField] private float acceleration = 18.0f;
        [SerializeField] private float deceleration = 22.0f;
        [SerializeField] private float turnSpeedDeg = 540.0f;
        [SerializeField] private float jumpHeight = 1.25f;
        [SerializeField] private float gravity = -19.62f;
        [SerializeField] private float jumpBufferSeconds = 0.14f;

        private CharacterController _cc;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _jumpBufferTimer;
        private bool _isCrouching;
        private float _standingHeight;
        private Vector3 _standingCenter;

        public LocomotionGait CurrentGait { get; private set; }
        public float PlanarSpeed => _horizontalVelocity.magnitude;
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public bool IsCrouching => _isCrouching;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _standingHeight = _cc.height;
            _standingCenter = _cc.center;
        }

        public void BufferJump()
        {
            _jumpBufferTimer = jumpBufferSeconds;
        }

        public void SetCrouch(bool crouch)
        {
            if (_isCrouching == crouch || _cc == null) return;
            _isCrouching = crouch;
            _cc.height = crouch ? _standingHeight * 0.6f : _standingHeight;
            _cc.center = crouch ? new Vector3(_standingCenter.x, _cc.height * 0.5f, _standingCenter.z) : _standingCenter;
        }

        public void TickMove(Vector2 moveInput, Transform cameraBasis, bool sprint, bool walkToggle, float dt)
        {
            if (_cc == null || dt <= 0f) return;

            if (_jumpBufferTimer > 0f) _jumpBufferTimer -= dt;

            Vector3 forward = cameraBasis != null ? cameraBasis.forward : Vector3.forward;
            Vector3 right = cameraBasis != null ? cameraBasis.right : Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector3 wishDir = (forward * moveInput.y + right * moveInput.x);
            float mag = Mathf.Clamp01(wishDir.magnitude);
            if (mag > 0.001f) wishDir.Normalize();

            float targetSpeed = 0f;
            if (mag > 0.01f)
            {
                if (_isCrouching) { targetSpeed = crouchSpeed * mag; CurrentGait = LocomotionGait.Crouch; }
                else if (sprint) { targetSpeed = sprintSpeed * mag; CurrentGait = LocomotionGait.Sprint; }
                else if (walkToggle) { targetSpeed = walkSpeed * mag; CurrentGait = LocomotionGait.Walk; }
                else { targetSpeed = jogSpeed * mag; CurrentGait = LocomotionGait.Jog; }
            }
            else
            {
                CurrentGait = _isCrouching ? LocomotionGait.Crouch : LocomotionGait.Idle;
            }

            Vector3 targetVel = wishDir * targetSpeed;
            float rate = mag > 0.01f ? acceleration : deceleration;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVel, rate * dt);

            if (wishDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(wishDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedDeg * dt);
            }

            if (_cc.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2.0f;
                if (_jumpBufferTimer > 0f && !_isCrouching)
                {
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    _jumpBufferTimer = 0f;
                }
            }
            else
            {
                _verticalVelocity += gravity * dt;
            }

            Vector3 motion = _horizontalVelocity;
            motion.y = _verticalVelocity;
            _cc.Move(motion * dt);
        }
    }
}
