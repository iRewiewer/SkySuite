using UnityEngine;
using UnityEngine.UI;

namespace Cloudreach.Experience
{
    /// <summary>A single cloud silhouette for the score badge's world-space canvas.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CloudreachScoreCloud : MaskableGraphic
    {
        static readonly Vector2[] Outline =
        {
            new(.20f,.12f), new(.14f,.14f), new(.09f,.19f), new(.05f,.27f),
            new(.033f,.37f), new(.045f,.47f), new(.075f,.55f), new(.12f,.61f),
            new(.17f,.64f), new(.223f,.63f), new(.246f,.72f), new(.29f,.79f),
            new(.34f,.826f), new(.392f,.82f), new(.418f,.80f), new(.445f,.88f),
            new(.486f,.933f), new(.536f,.952f), new(.585f,.937f), new(.63f,.895f),
            new(.661f,.815f), new(.674f,.742f), new(.716f,.772f), new(.761f,.757f),
            new(.802f,.708f), new(.827f,.634f), new(.876f,.623f), new(.922f,.579f),
            new(.955f,.512f), new(.973f,.422f), new(.969f,.327f), new(.951f,.247f),
            new(.919f,.182f), new(.873f,.136f), new(.815f,.116f), new(.70f,.108f),
            new(.56f,.098f), new(.43f,.104f), new(.31f,.102f)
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
            AddSilhouette(mesh, rect, -4f, new Color(.10f,.25f,.25f,.16f), new Color(.10f,.25f,.25f,.16f));
            AddSilhouette(mesh, rect, 0f, new Color(.89f,.95f,.92f,.98f), new Color(1f,.99f,.96f,.98f));
        }

        static void AddSilhouette(VertexHelper mesh, Rect rect, float offsetY, Color bottom, Color top)
        {
            int first = mesh.currentVertCount;
            AddPoint(new Vector2(.5f,.43f));
            foreach (var point in Outline) AddPoint(point);
            for (int i = 0; i < Outline.Length; i++)
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % Outline.Length);

            void AddPoint(Vector2 point)
            {
                Vector3 position = new Vector3(rect.xMin + point.x * rect.width,
                    rect.yMin + point.y * rect.height + offsetY, 0);
                mesh.AddVert(position, Color.Lerp(bottom, top, point.y), Vector2.zero);
            }
        }
    }
}
