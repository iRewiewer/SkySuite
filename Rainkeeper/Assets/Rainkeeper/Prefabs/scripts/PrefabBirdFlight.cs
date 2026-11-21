using UnityEngine;

namespace SkySuite.Prefabs
{
    /// <summary>Optional local-space flight for decorative birds whose forward direction is +Z.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SkySuite/Prefab motion/Bird flight")]
    public sealed class PrefabBirdFlight : MonoBehaviour
    {
        [Header("Flight path")]
        [Tooltip("Sideways radius of the oval in metres. The authored local placement is its centre. Zero hovers without circling.")]
        [Min(0)] public float Radius = 1.4f;

        [Tooltip("Forward radius divided by sideways radius. One makes a circle.")]
        [Range(0.2f, 2f)] public float OvalAspect = 0.65f;

        [Tooltip("Flight height in metres above the authored placement, along the bird's authored local up.")]
        [Min(0)] public float Altitude = 1.3f;

        [Tooltip("Degrees per second around the oval. Larger paths travel faster at the same setting.")]
        [Min(0)] public float Speed = 16f;

        [Tooltip("Reverse the direction around the oval.")]
        public bool Clockwise;

        [Tooltip("Seconds to ease from the authored pose into flight on the first enable. Re-enabling resumes the existing flight.")]
        [Min(0.1f)] public float TakeoffSeconds = 3f;

        [Header("Gentle motion")]
        [Tooltip("Vertical bob in metres, added above and below the flight height.")]
        [Min(0)] public float BobAmplitude = 0.1f;

        [Tooltip("Complete vertical bobs per second.")]
        [Min(0)] public float BobFrequency = 0.16f;

        [Tooltip("How quickly the bird turns toward its movement. Higher values turn more promptly; zero holds its rotation.")]
        [Min(0)] public float TurnResponse = 2.5f;

        [Tooltip("Roll into the turn in degrees. Wings and children are not animated separately.")]
        [Range(0, 35)] public float BankDegrees = 12f;

        [Header("Timing")]
        [Tooltip("Starting point around the oval in degrees. Zero starts on the +X side of the loop.")]
        [Range(0, 360)] public float PhaseDegrees;

        [Tooltip("Choose a random initial phase once, instead of Phase Degrees. Toggling the component does not randomize again.")]
        public bool RandomizePhase;

        [Tooltip("Keep decorative flight moving when the game time scale is paused.")]
        public bool UseUnscaledTime = true;

        Vector3 anchorPosition;
        Quaternion anchorRotation;
        Quaternion heading = Quaternion.identity;
        float orbitAngle, bobAngle, takeoffElapsed;
        bool hasAnchor;

        void OnEnable()
        {
            if (hasAnchor) return;
            // Capture once: a disabled bird keeps its current pose and resumes without recentering.
            // Move its parent to reposition the whole authored flight path after initialization.
            anchorPosition = transform.localPosition;
            anchorRotation = transform.localRotation;
            float phase = RandomizePhase ? Random.Range(0f, 360f) : PhaseDegrees;
            orbitAngle = Mathf.Repeat(phase * Mathf.Deg2Rad, Mathf.PI * 2);
            bobAngle = orbitAngle;
            hasAnchor = true;
        }

        void Update()
        {
            float delta = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (delta <= 0) return;

            float angularSpeed = Mathf.Max(0, Speed) * Mathf.Deg2Rad * (Clockwise ? -1 : 1);
            float bobSpeed = Mathf.Max(0, BobFrequency) * Mathf.PI * 2;
            orbitAngle = Mathf.Repeat(orbitAngle + angularSpeed * delta, Mathf.PI * 2);
            bobAngle = Mathf.Repeat(bobAngle + bobSpeed * delta, Mathf.PI * 2);

            float duration = Mathf.Max(0.1f, TakeoffSeconds);
            takeoffElapsed = Mathf.Min(takeoffElapsed + delta, duration);
            float progress = takeoffElapsed / duration;
            float blend = progress * progress * (3 - 2 * progress);
            float blendSpeed = 6 * progress * (1 - progress) / duration;

            float radius = Mathf.Max(0, Radius);
            float forwardRadius = radius * Mathf.Clamp(OvalAspect, 0.2f, 2f);
            float sin = Mathf.Sin(orbitAngle), cos = Mathf.Cos(orbitAngle);
            var offset = new Vector3(radius * cos,
                Mathf.Max(0, Altitude) + Mathf.Sin(bobAngle) * Mathf.Max(0, BobAmplitude),
                forwardRadius * sin);

            // Always evaluate from the original local anchor, never from last frame's transform.
            transform.localPosition = anchorPosition + anchorRotation * (offset * blend);

            // Include the takeoff's outward movement so the bird turns toward its actual path.
            var velocity = new Vector3(-radius * sin * angularSpeed, 0,
                forwardRadius * cos * angularSpeed) * blend + offset * blendSpeed;
            velocity.y = 0;
            if (velocity.sqrMagnitude > 0.000001f)
                heading = Quaternion.LookRotation(velocity, Vector3.up);

            float bank = radius > 0.0001f && Mathf.Abs(angularSpeed) > 0.0001f
                ? Mathf.Clamp(BankDegrees, 0, 35) * Mathf.Sign(angularSpeed) * blend : 0;
            Quaternion targetRotation = anchorRotation * heading * Quaternion.Euler(0, 0, bank);
            float follow = 1 - Mathf.Exp(-Mathf.Max(0, TurnResponse) * delta);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, follow);
        }
    }
}
