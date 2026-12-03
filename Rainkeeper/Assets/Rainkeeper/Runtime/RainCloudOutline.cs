using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rainkeeper
{
    internal sealed class RainCloudOutline
    {
        static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        static Material material;

        readonly List<GameObject> shells = new List<GameObject>();
        bool visible;

        public static RainCloudOutline Create(Transform cloud, Color color)
        {
            var outline = new RainCloudOutline();
            if (!material)
            {
                var shader = Resources.Load<Shader>("RainkeeperCloudOutline");
                if (!shader || !shader.isSupported)
                {
                    return outline;
                }

                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            var properties = new MaterialPropertyBlock();
            properties.SetColor(OutlineColor, color);

            foreach (var source in cloud.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = source.sharedMesh;
                if (!mesh || mesh.subMeshCount == 0 ||
                    !source.TryGetComponent<MeshRenderer>(out var original) || !original.enabled)
                {
                    continue;
                }

                // Reuse the puff meshes so the border follows the silhouette without adding hitboxes.
                var shell = new GameObject("Watering window outline");
                shell.SetActive(false);
                shell.layer = source.gameObject.layer;
                shell.transform.SetParent(source.transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = shell.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var materials = new Material[mesh.subMeshCount];
                for (int index = 0; index < materials.Length; index++)
                {
                    materials[index] = material;
                }

                renderer.sharedMaterials = materials;
                renderer.SetPropertyBlock(properties);
                outline.shells.Add(shell);
            }

            return outline;
        }

        public void SetVisible(bool show)
        {
            if (visible == show)
            {
                return;
            }

            foreach (var shell in shells)
            {
                shell.SetActive(show);
            }

            visible = show;
        }
    }
}
