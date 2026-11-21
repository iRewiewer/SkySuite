using UnityEngine;

namespace SkySuite
{
    [AddComponentMenu("")]
    public sealed class SkyPlayerPreview : MonoBehaviour
    {
        void Awake()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
