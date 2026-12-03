using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cloudreach.Experience
{
    internal sealed class CloudMarkRim
    {
        static readonly int RimColor = Shader.PropertyToID("_RimColor");
        static readonly int Strength = Shader.PropertyToID("_Strength");
        static Material material;

        readonly List<MeshRenderer> surfaces = new List<MeshRenderer>();
        readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        bool visible;

        public static CloudMarkRim Create(Transform cloud)
        {
            if (!material)
            {
                var shader = Resources.Load<Shader>("CloudreachMarkReadinessRim");
                if (!shader || !shader.isSupported)
                {
                    return null;
                }
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            var rim = new CloudMarkRim();
            foreach (var source in cloud.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = source.sharedMesh;
                if (!mesh || mesh.subMeshCount == 0 ||
                    !source.TryGetComponent<MeshRenderer>(out var original) || !original.enabled)
                {
                    continue;
                }

                // Reuse the display mesh so the cue follows the cloud without changing its hitbox or material.
                var overlay = new GameObject("Cloud mark readiness rim");
                overlay.SetActive(false);
                overlay.layer = source.gameObject.layer;
                overlay.transform.SetParent(source.transform, false);
                overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
                var surface = overlay.AddComponent<MeshRenderer>();
                surface.shadowCastingMode = ShadowCastingMode.Off;
                surface.receiveShadows = false;
                surface.lightProbeUsage = LightProbeUsage.Off;
                surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var materials = new Material[mesh.subMeshCount];
                for (int index = 0; index < materials.Length; index++)
                {
                    materials[index] = material;
                }
                surface.sharedMaterials = materials;
                rim.surfaces.Add(surface);
            }
            return rim;
        }

        public void Set(Color nextColor, float strength)
        {
            if (strength <= 0f)
            {
                Hide();
                return;
            }
            properties.SetColor(RimColor, nextColor);
            properties.SetFloat(Strength, Mathf.Clamp01(strength));
            foreach (var surface in surfaces)
            {
                surface.SetPropertyBlock(properties);
                if (!visible)
                {
                    surface.gameObject.SetActive(true);
                }
            }
            visible = true;
        }

        public void Hide()
        {
            if (!visible)
            {
                return;
            }
            foreach (var surface in surfaces)
            {
                surface.gameObject.SetActive(false);
            }
            visible = false;
        }
    }
}
