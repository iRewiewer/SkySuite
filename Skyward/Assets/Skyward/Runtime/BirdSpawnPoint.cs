using UnityEngine;

namespace Skyward
{
    [DisallowMultipleComponent]
    public sealed class BirdSpawnPoint : MonoBehaviour
    {
        public const int MaximumTier = 5;

        [Range(1, MaximumTier)]
        [Tooltip("The level where this bird becomes available.")]
        public int Tier = 1;

        [Range(0.12f, 0.30f)]
        [Tooltip("Bird width in metres. Place the marker origin at the bird's feet and rotate it around Y to set its facing.")]
        public float BirdWidth = 0.20f;

        [Tooltip("Optional bird prefab for this spot. Leave empty to use Skyward's default bird.")]
        public GameObject BirdModel;

        [Tooltip("Points assigned to the same island and tier are alternate hiding spots for one bird.")]
        public Transform BirdIsland;

        void OnDrawGizmos()
        {
            if (Application.isPlaying) return;

            Gizmos.color = new Color(0.27f, 0.84f, 0.66f);
            Gizmos.DrawWireSphere(transform.position, 0.04f);
            Gizmos.DrawRay(transform.position, transform.forward * 0.16f);
        }
    }
}
