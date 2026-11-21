using UnityEngine;

namespace Rainkeeper
{
    /// <summary>Optional local motion for authored decoration, independent of session state.</summary>
    [DisallowMultipleComponent]
    public sealed class RainkeeperSceneryMotion : MonoBehaviour
    {
        [Tooltip("Local metres per second. Keep this zero for stationary scenery.")]
        public Vector3 DriftVelocity;
        [Min(0)] public float HorizontalWrapHalfWidth;
        [Min(0)] public float BobAmplitude;
        [Min(0)] public float BobFrequency = 0.18f;
        [Min(0)] public float SwayDegrees;
        [Min(0)] public float SwayFrequency = 0.18f;
        public float Phase;

        Vector3 origin, drift;
        Quaternion rotation;
        float elapsed;

        void Awake()
        {
            origin = transform.localPosition;
            rotation = transform.localRotation;
        }

        void Update()
        {
            float delta = Time.unscaledDeltaTime;
            elapsed += delta;
            drift += DriftVelocity * delta;
            Vector3 position = origin + drift;
            if (HorizontalWrapHalfWidth > 0 && Mathf.Abs(DriftVelocity.x) > 0)
                position.x = Mathf.Repeat(position.x + HorizontalWrapHalfWidth, HorizontalWrapHalfWidth * 2) - HorizontalWrapHalfWidth;
            position.y += Mathf.Sin(elapsed * BobFrequency + Phase) * BobAmplitude;
            transform.localPosition = position;
            transform.localRotation = rotation * Quaternion.Euler(
                Mathf.Sin(elapsed * SwayFrequency + Phase) * SwayDegrees,
                0, Mathf.Cos(elapsed * SwayFrequency * 0.75f + Phase) * SwayDegrees);
        }
    }
}
