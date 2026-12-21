using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoMaze
{
    /// <summary>
    /// First-person movement using Unity Input System and CharacterController.
    /// Emits footsteps and wall-collision sounds solely through NoiseSystem.Emit.
    /// Crouch/pitch/config structure adapted from Welding (FPController.cs, MIT, Hamza Ezzaoui Rahali).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerConfig playerConfig;
        [SerializeField] private NoiseConfig noiseConfig;
        [SerializeField] private Transform cameraPivot;

        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsMoving { get; private set; }
        public float CurrentSpeed { get; private set; }

        private CharacterController _controller;
        private float _pitch;
        private float _verticalVelocity;
        private float _stepTimer;
        private float _collisionNoiseTimer;
        private float _currentHeight;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                Camera childCam = GetComponentInChildren<Camera>();
                if (childCam != null)
                {
                    cameraPivot = childCam.transform;
                }
            }

            if (playerConfig != null)
            {
                _currentHeight = playerConfig.standingHeight;
                ApplyCapsuleHeight(_currentHeight);
            }
            else
            {
                _currentHeight = _controller.height;
            }
        }

        public void Configure(PlayerConfig pConfig, NoiseConfig nConfig, Transform camPivot)
        {
            playerConfig = pConfig;
            noiseConfig = nConfig;
            cameraPivot = camPivot;
            if (playerConfig != null)
            {
                _currentHeight = playerConfig.standingHeight;
                if (_controller == null)
                {
                    _controller = GetComponent<CharacterController>();
                }
                ApplyCapsuleHeight(_currentHeight);
            }
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || playerConfig == null)
            {
                return;
            }

            if (_collisionNoiseTimer > 0f)
            {
                _collisionNoiseTimer -= Time.deltaTime;
            }

            UpdateLook();
            UpdateCrouch();
            UpdateMovementAndNoise();
        }

        private void UpdateLook()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            Vector2 delta = mouse.delta.ReadValue();
            if (delta.sqrMagnitude < 0.0001f)
            {
                return;
            }

            transform.Rotate(Vector3.up, delta.x * playerConfig.mouseSensitivity);
            _pitch = Mathf.Clamp(_pitch - delta.y * playerConfig.mouseSensitivity, playerConfig.minPitch, playerConfig.maxPitch);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void UpdateCrouch()
        {
            Keyboard kb = Keyboard.current;
            bool wantsCrouch = kb != null && kb.leftCtrlKey.isPressed;

            if (!wantsCrouch && IsCrouching)
            {
                // Ensure headroom before standing up
                float castDist = playerConfig.standingHeight - playerConfig.crouchHeight + 0.05f;
                Vector3 origin = transform.position + Vector3.up * playerConfig.crouchHeight;
                if (Physics.SphereCast(origin, playerConfig.capsuleRadius * 0.85f, Vector3.up, out _, castDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    wantsCrouch = true;
                }
            }

            IsCrouching = wantsCrouch;
            float targetHeight = IsCrouching ? playerConfig.crouchHeight : playerConfig.standingHeight;
            _currentHeight = Mathf.MoveTowards(_currentHeight, targetHeight, playerConfig.crouchTransitionSpeed * Time.deltaTime);
            ApplyCapsuleHeight(_currentHeight);
        }

        private void ApplyCapsuleHeight(float height)
        {
            _controller.radius = playerConfig.capsuleRadius;
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);

            if (cameraPivot != null)
            {
                Vector3 localPos = cameraPivot.localPosition;
                localPos.y = height * playerConfig.eyeHeightRatio;
                cameraPivot.localPosition = localPos;
            }
        }

        private void UpdateMovementAndNoise()
        {
            Keyboard kb = Keyboard.current;
            Vector2 moveInput = Vector2.zero;
            bool wantsSprint = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed) moveInput.x -= 1f;
                wantsSprint = kb.leftShiftKey.isPressed;
            }

            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }

            IsMoving = moveInput.sqrMagnitude > 0.001f;
            IsSprinting = IsMoving && wantsSprint && !IsCrouching;

            float targetSpeed = IsCrouching
                ? playerConfig.crouchSpeed
                : (IsSprinting ? playerConfig.sprintSpeed : playerConfig.walkSpeed);

            Vector3 planar = (transform.right * moveInput.x + transform.forward * moveInput.y) * targetSpeed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += playerConfig.gravity * Time.deltaTime;

            Vector3 velocity = new Vector3(planar.x, _verticalVelocity, planar.z);
            _controller.Move(velocity * Time.deltaTime);

            Vector3 horizontalVel = _controller.velocity;
            horizontalVel.y = 0f;
            CurrentSpeed = horizontalVel.magnitude;

            if (IsMoving && _controller.isGrounded && CurrentSpeed > 0.25f && noiseConfig != null)
            {
                float interval = IsCrouching
                    ? playerConfig.crouchStepInterval
                    : (IsSprinting ? playerConfig.sprintStepInterval : playerConfig.walkStepInterval);

                _stepTimer += Time.deltaTime;
                if (_stepTimer >= interval)
                {
                    _stepTimer -= interval;
                    float radius = IsCrouching
                        ? noiseConfig.crouchRadius
                        : (IsSprinting ? noiseConfig.sprintRadius : noiseConfig.walkRadius);
                    NoiseSystem.Emit(transform.position, radius);
                }
            }
            else
            {
                _stepTimer = 0f;
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (playerConfig == null || noiseConfig == null || _collisionNoiseTimer > 0f)
            {
                return;
            }

            // Ignore floor contacts; only emit noise on wall/prop bumps at speed
            if (Mathf.Abs(hit.normal.y) > 0.5f)
            {
                return;
            }

            Vector3 horizontalVel = _controller.velocity;
            horizontalVel.y = 0f;
            if (horizontalVel.magnitude >= playerConfig.collisionNoiseMinSpeed)
            {
                NoiseSystem.Emit(hit.point, noiseConfig.collisionRadius);
                _collisionNoiseTimer = playerConfig.collisionNoiseCooldown;
            }
        }
    }
}
