using UnityEngine;

namespace Skyward
{
    [DisallowMultipleComponent]
    public sealed class SkywardLevelDestination : MonoBehaviour
    {
        [Range(1, BirdSpawnPoint.MaximumTier)]
        [Tooltip("The level at which the lookout island's pivot reaches this marker.")]
        public int Tier = 1;

        void OnDrawGizmos()
        {
            if (Application.isPlaying)
            {
                return;
            }

            Color previous = Gizmos.color;
            Gizmos.color = new Color(1f, 0.76f, 0.32f);
            Vector3 pivot = transform.position;
            Gizmos.DrawWireCube(pivot, new Vector3(0.72f, 0.06f, 0.72f));
            Gizmos.DrawLine(pivot, pivot + Vector3.up * 0.5f);
            Gizmos.color = previous;
        }
    }
}
