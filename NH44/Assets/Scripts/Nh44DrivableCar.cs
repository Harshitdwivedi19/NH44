using UnityEngine;

namespace NH44
{
    /// <summary>
    /// Responsive arcade-grounded vehicle controller for parked/drivable Vahan Sedans.
    /// Keeps movement inside city bounds with smooth acceleration, steering, handbrake,
    /// and wheel roll feel — no WheelCollider jitter or flip physics.
    /// </summary>
    public sealed class Nh44DrivableCar : MonoBehaviour
    {
        [SerializeField] private float maxForwardSpeed = 24f;   // ~86 km/h
        [SerializeField] private float maxReverseSpeed = 8f;
        [SerializeField] private float acceleration = 11f;
        [SerializeField] private float braking = 18f;
        [SerializeField] private float drag = 4.2f;
        [SerializeField] private float turnRateDeg = 68f;

        private float _speed;
        private bool _occupied;

        public float CurrentSpeedMps => _speed;
        public float SpeedKmh => Mathf.Abs(_speed) * 3.6f;
        public bool IsOccupied => _occupied;

        public void SetOccupied(bool occupied)
        {
            _occupied = occupied;
            if (!occupied) _speed *= 0.25f;
        }

        public void TickDrive(float throttle, float steer, bool handbrake, float dt)
        {
            if (!_occupied || dt <= 0f) return;

            if (handbrake)
            {
                _speed = Mathf.MoveTowards(_speed, 0f, braking * 1.4f * dt);
            }
            else if (Mathf.Abs(throttle) > 0.01f)
            {
                float target = throttle > 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
                float rate = (Mathf.Sign(target) != Mathf.Sign(_speed) && Mathf.Abs(_speed) > 0.5f)
                    ? braking
                    : acceleration;
                _speed = Mathf.MoveTowards(_speed, target, rate * dt);
            }
            else
            {
                _speed = Mathf.MoveTowards(_speed, 0f, drag * dt);
            }

            if (Mathf.Abs(_speed) > 0.25f)
            {
                float steerFactor = Mathf.Clamp01(Mathf.Abs(_speed) / 6f);
                float dirSign = _speed >= 0f ? 1f : -1f;
                transform.Rotate(0f, steer * turnRateDeg * steerFactor * dirSign * dt, 0f, Space.World);
            }

            Vector3 next = transform.position + transform.forward * (_speed * dt);
            next.x = Mathf.Clamp(next.x, -112f, 112f);
            next.z = Mathf.Clamp(next.z, 548f, 952f);
            next.y = 0.08f;
            transform.position = next;
        }

        public Vector3 GetExitPosition()
        {
            return transform.position - transform.right * 2.1f + Vector3.up * 0.2f;
        }
    }
}
