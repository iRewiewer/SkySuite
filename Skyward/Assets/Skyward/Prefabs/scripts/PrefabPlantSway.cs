using UnityEngine;

namespace SkySuite.Prefabs
{
    /// <summary>Optional gentle wind rotation for a plant with an authored ground-level pivot.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SkySuite/Prefab motion/Plant sway")]
    public sealed class PrefabPlantSway : MonoBehaviour
    {
        [Tooltip("Wind direction in the parent's local X/Z plane. Its length does not change the sway strength. Zero stops the sway.")]
        public Vector2 WindDirection = new Vector2(1, 0.3f);

        [Tooltip("Maximum tilt in degrees away from the authored rotation, including flutter.")]
        [Min(0)] public float MaxAngle = 4f;

        [Tooltip("Seconds for one complete gentle sway.")]
        [Min(0.1f)] public float Period = 3.5f;

        [Tooltip("Relative strength of a smaller, faster flutter. Zero leaves only the main sway; the total remains within Max Angle.")]
        [Range(0, 0.4f)] public float FlutterStrength = 0.15f;

        [Tooltip("Starting point in the sway cycle in degrees.")]
        [Range(0, 360)] public float PhaseDegrees;

        [Tooltip("Choose a random phase once instead of Phase Degrees. Re-enabling preserves the existing phase.")]
        public bool RandomizePhase = true;

        [Tooltip("Keep decorative wind moving while the game time scale is paused.")]
        public bool UseUnscaledTime = true;

        [Tooltip("Seconds to ease from the authored rotation into wind on the first enable. Zero starts at full strength.")]
        [Min(0)] public float FadeInSeconds = 2f;

        Quaternion authoredRotation;
        float phase, flutterPhase, fadeElapsed;
        bool hasAnchor;

        void OnEnable()
        {
            if (hasAnchor) return;
            // Capture once so disable/re-enable freezes and resumes rather than adopting a tilted origin.
            authoredRotation = transform.localRotation;
            float degrees = RandomizePhase ? (float)new System.Random(GetInstanceID()).NextDouble() * 360 : PhaseDegrees;
            phase = Mathf.Repeat(degrees * Mathf.Deg2Rad, Mathf.PI * 2);
            flutterPhase = Mathf.Repeat(phase + 1.2f, Mathf.PI * 2);
            hasAnchor = true;
        }

        void Update()
        {
            float delta = UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (delta <= 0) return;

            float rate = Mathf.PI * 2 / Mathf.Max(0.1f, Period);
            phase = Mathf.Repeat(phase + rate * delta, Mathf.PI * 2);
            flutterPhase = Mathf.Repeat(flutterPhase + rate * 2.37f * delta, Mathf.PI * 2);

            float fade = 1;
            if (FadeInSeconds > 0)
            {
                fadeElapsed = Mathf.Min(fadeElapsed + delta, FadeInSeconds);
                float progress = fadeElapsed / FadeInSeconds;
                fade = progress * progress * (3 - 2 * progress);
            }

            float flutter = Mathf.Clamp(FlutterStrength, 0, 0.4f);
            // Dividing by the sum of the weights bounds both sine waves together to [-1, 1].
            float wave = (Mathf.Sin(phase) + flutter * Mathf.Sin(flutterPhase)) / (1 + flutter);
            Vector3 wind = new Vector3(WindDirection.x, 0, WindDirection.y);
            if (wind.sqrMagnitude < 0.000001f)
            {
                transform.localRotation = authoredRotation;
                return;
            }

            Vector3 axis = Vector3.Cross(Vector3.up, wind.normalized);
            float angle = Mathf.Max(0, MaxAngle) * fade * wave;
            // Pre-multiplication keeps the tilt axis in parent space, even for a yawed plant root.
            transform.localRotation = Quaternion.AngleAxis(angle, axis) * authoredRotation;
        }
    }
}
