using UnityEngine;

namespace SkySuite.Prefabs
{
    /// <summary>Optional wind rotation around an authored bottom pivot, in the parent's local space.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SkySuite/Prefab motion/Tree sway")]
    public sealed class PrefabTreeSway : MonoBehaviour
    {
        [Tooltip("Wind in the parent's local X/Z plane. +X leans toward parent +X regardless of this object's authored yaw. Zero gives no sway.")]
        public Vector2 WindDirection = Vector2.right;

        [Min(0)]
        [Tooltip("Maximum rotation in degrees away from the authored pose. Main sway and crosswind share this angle budget.")]
        public float MaxAngle = 1.5f;

        [Min(0.1f)]
        [Tooltip("Seconds for one complete main sway cycle. Crosswind varies a little more slowly.")]
        public float Period = 7.5f;

        [Range(0, 0.35f)]
        [Tooltip("Small crosswind relative to the main sway. Zero gives motion in one direction; the total rotation still stays within Max Angle.")]
        public float CrosswindAmount = 0.15f;

        [Range(0, 360)]
        [Tooltip("Initial point in the wind cycle, used when Randomize Phase is off.")]
        public float PhaseDegrees;

        [Tooltip("Choose the phase once per instance without changing Unity's gameplay random state. Re-enabling keeps the existing phase.")]
        public bool RandomizePhase = true;

        [Min(0)]
        [Tooltip("Seconds to ease from the authored pose into wind on first enable. Zero starts at full strength.")]
        public float FadeInSeconds = 2f;

        [Tooltip("Continue swaying when Time.timeScale is zero. Disabling the component freezes its pose; re-enabling resumes without recapturing its origin.")]
        public bool UseUnscaledTime = true;

        Quaternion authoredRotation;
        float mainPhase, crossPhase, fadeElapsed;
        bool initialized;

        void OnEnable()
        {
            if (initialized) return;
            authoredRotation = transform.localRotation;
            float phase = RandomizePhase ? (float)new System.Random(GetInstanceID()).NextDouble() * 360f : PhaseDegrees;
            mainPhase = Mathf.Repeat(phase * Mathf.Deg2Rad, Mathf.PI * 2);
            crossPhase = Mathf.Repeat(mainPhase * 0.73f + 1.2f, Mathf.PI * 2);
            initialized = true;
        }

        void Update()
        {
            float delta = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (delta <= 0) return;
            float step = delta * Mathf.PI * 2 / Mathf.Max(0.1f, Period);
            mainPhase = Mathf.Repeat(mainPhase + step, Mathf.PI * 2);
            crossPhase = Mathf.Repeat(crossPhase + step * 0.73f, Mathf.PI * 2);

            float duration = Mathf.Max(0, FadeInSeconds);
            fadeElapsed = Mathf.Min(fadeElapsed + delta, Mathf.Max(0.0001f, duration));
            float strength = duration > 0 ? Mathf.SmoothStep(0, 1, fadeElapsed / duration) : 1;
            Vector2 wind = WindDirection.normalized;
            Vector2 crosswind = new Vector2(-wind.y, wind.x);
            float crossAmount = Mathf.Clamp(CrosswindAmount, 0, 0.35f);
            // Orthogonal components are divided by their worst-case combined length.
            Vector2 lean = (wind * Mathf.Sin(mainPhase) + crosswind * (crossAmount * Mathf.Sin(crossPhase))) /
                Mathf.Sqrt(1 + crossAmount * crossAmount);
            float angle = Mathf.Max(0, MaxAngle) * lean.magnitude * strength;
            Vector3 axis = new Vector3(lean.y, 0, -lean.x);
            Quaternion sway = axis.sqrMagnitude > 0 ? Quaternion.AngleAxis(angle, axis.normalized) : Quaternion.identity;
            // Left multiplication applies the lean in parent space, before the authored rotation.
            transform.localRotation = sway * authoredRotation;
        }
    }
}
