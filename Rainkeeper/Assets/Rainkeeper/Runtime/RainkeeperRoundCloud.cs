using UnityEngine;
using UnityEngine.UI;

namespace Rainkeeper
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RainkeeperRoundCloud : MaskableGraphic
    {
        // The cloud silhouette used by Cloudreach's score and Skyward's completion message.
        static readonly Vector2[] Outline =
        {
            new(0.20f, 0.12f), new(0.14f, 0.14f), new(0.09f, 0.19f), new(0.05f, 0.27f),
            new(0.033f, 0.37f), new(0.045f, 0.47f), new(0.075f, 0.55f), new(0.12f, 0.61f),
            new(0.17f, 0.64f), new(0.223f, 0.63f), new(0.246f, 0.72f), new(0.29f, 0.79f),
            new(0.34f, 0.826f), new(0.392f, 0.82f), new(0.418f, 0.80f), new(0.445f, 0.88f),
            new(0.486f, 0.933f), new(0.536f, 0.952f), new(0.585f, 0.937f), new(0.63f, 0.895f),
            new(0.661f, 0.815f), new(0.674f, 0.742f), new(0.716f, 0.772f), new(0.761f, 0.757f),
            new(0.802f, 0.708f), new(0.827f, 0.634f), new(0.876f, 0.623f), new(0.922f, 0.579f),
            new(0.955f, 0.512f), new(0.973f, 0.422f), new(0.969f, 0.327f), new(0.951f, 0.247f),
            new(0.919f, 0.182f), new(0.873f, 0.136f), new(0.815f, 0.116f), new(0.70f, 0.108f),
            new(0.56f, 0.098f), new(0.43f, 0.104f), new(0.31f, 0.102f)
        };

        protected override void OnEnable()
        {
            useLegacyMeshGeneration = false;
            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            var shadow = new Color(0.10f, 0.25f, 0.25f, 0.16f);
            AddSilhouette(mesh, rect, -4f, shadow, shadow);
            AddSilhouette(mesh, rect, 0f, new Color(0.89f, 0.95f, 0.92f, 0.98f), new Color(1f, 0.99f, 0.96f, 0.98f));
        }

        static void AddSilhouette(VertexHelper mesh, Rect rect, float offsetY, Color bottom, Color top)
        {
            int first = mesh.currentVertCount;
            AddPoint(new Vector2(0.5f, 0.43f));
            foreach (var point in Outline)
            {
                AddPoint(point);
            }
            for (int index = 0; index < Outline.Length; index++)
            {
                mesh.AddTriangle(first, first + 1 + index, first + 1 + (index + 1) % Outline.Length);
            }

            void AddPoint(Vector2 point)
            {
                var position = new Vector3(rect.xMin + point.x * rect.width, rect.yMin + point.y * rect.height + offsetY, 0f);
                mesh.AddVert(position, Color.Lerp(bottom, top, point.y), Vector2.zero);
            }
        }
    }
}
