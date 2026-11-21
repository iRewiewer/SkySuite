using UnityEngine;

namespace SkySuite.Prefabs
{
    /// <summary>Optional decoration motion around the object's authored local placement.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SkySuite/Prefab motion/Cloud drift")]
    public sealed class PrefabCloudDrift : MonoBehaviour
    {
        [Header("Horizontal drift")]
        [Tooltip("Direction in the parent's local X/Z plane. Its length does not affect speed; zero stops horizontal drift.")]
        public Vector2 Direction = Vector2.right;

        [Min(0)]
        [Tooltip("Peak horizontal speed in metres per second, reached while passing the origin. Motion slows smoothly at each end.")]
        public float Speed = 0.06f;

        [Min(0)]
        [Tooltip("Maximum horizontal distance in metres on either side of the authored origin. A full cycle takes 2π × distance / speed seconds.")]
        public float Distance = 1.2f;

        [Header("Gentle bob")]
        [Min(0)]
        [Tooltip("Maximum vertical offset in metres above or below the authored local position. Zero disables bobbing.")]
        public float BobHeight = 0.06f;

        [Min(0.1f)]
        [Tooltip("Seconds for one complete up/down bob cycle.")]
        public float BobPeriod = 9f;

        [Header("Gentle sway")]
        [Min(0)]
        [Tooltip("Maximum yaw angle in degrees either side of the authored local rotation. Zero disables sway.")]
        public float SwayAngle = 2f;

        [Min(0.1f)]
        [Tooltip("Seconds for one complete left/right sway cycle.")]
        public float SwayPeriod = 12f;

        [Header("Timing")]
        [Tooltip("Continue decorative motion when Time.timeScale is zero. Disabling this component freezes its current pose; re-enabling resumes without changing the anchor.")]
        public bool UseUnscaledTime = true;

        Vector3 originPosition;
        Quaternion originRotation;
        float driftPhase, bobPhase, swayPhase;

        void Awake()
        {
            // Capture once, never on re-enable: the current offset must not become a new origin.
            originPosition = transform.localPosition;
            originRotation = transform.localRotation;
        }

        void Update()
        {
            float delta = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float distance = Mathf.Max(0, Distance);
            Vector2 direction = Direction.normalized;
            if (distance > 0 && direction.sqrMagnitude > 0)
                driftPhase = Advance(driftPhase, delta * Mathf.Max(0, Speed) / distance);
            bobPhase = Advance(bobPhase, delta * Mathf.PI * 2 / Mathf.Max(0.1f, BobPeriod));
            swayPhase = Advance(swayPhase, delta * Mathf.PI * 2 / Mathf.Max(0.1f, SwayPeriod));

            Vector3 offset = new Vector3(direction.x, 0, direction.y) * (Mathf.Sin(driftPhase) * distance);
            offset.y = Mathf.Sin(bobPhase) * Mathf.Max(0, BobHeight);
            transform.localPosition = originPosition + offset;
            transform.localRotation = originRotation * Quaternion.Euler(0, Mathf.Sin(swayPhase) * Mathf.Max(0, SwayAngle), 0);
        }

        static float Advance(float phase, float amount)
        {
            return Mathf.Repeat(phase + amount, Mathf.PI * 2);
        }
    }
}
