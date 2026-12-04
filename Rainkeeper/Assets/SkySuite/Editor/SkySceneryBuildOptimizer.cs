using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SkySuite.Editor
{
    /// <summary>Groups approved scenery renderers in the temporary scene Unity writes to a Windows player.</summary>
    public sealed class SkySceneryBuildOptimizer : IProcessSceneWithReport
    {
        const float CellSize = 16f;
        const int VertexLimit = 60000;

        static readonly string[] CloudreachRoots = { "Clearing", "Mountain cloud banks" };
        static readonly string[] RainkeeperRoots =
        {
            "Home Island", "Garden Islands", "Mid-distance Islands", "Distant Islands",
            "Distant Islands (1)", "Distant Islands (2)", "Distant Islands (3)",
            "Distant Islands (4)", "Distant Islands (5)", "Cloud Sea"
        };
        static readonly string[] SkywardRoots =
        {
            "Skyward Environment/Scenery/Distant Isles", "Skyward Environment/Scenery/Woodland Islands",
            "Skyward Environment/Scenery/Bird Islands"
        };

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != UnityEditor.BuildTarget.StandaloneWindows64)
            {
                return;
            }

            string[] approvedPaths = scene.path switch
            {
                "Assets/Cloudreach/Scenes/Cloudreach.unity" => CloudreachRoots,
                "Assets/Rainkeeper/Scenes/Rainkeeper.unity" => RainkeeperRoots,
                "Assets/Skyward/Scenes/Skyward.unity" => SkywardRoots,
                _ => null
            };
            if (approvedPaths == null)
            {
                return;
            }

            var evidence = new SceneryEvidence
            {
                Scene = scene.name,
                Baseline = Environment.GetEnvironmentVariable("SKYSUITE_SCENERY_BASELINE") == "1"
            };
            GameObject[] sceneRoots = scene.GetRootGameObjects();
            bool usesLightProbes = false;
            bool usesReflectionProbes = false;
            foreach (GameObject root in sceneRoots)
            {
                evidence.EnabledRenderersBefore += CountEnabledMeshRenderers(root);
                usesLightProbes |= root.GetComponentInChildren<LightProbeGroup>() != null;
                usesReflectionProbes |= root.GetComponentInChildren<ReflectionProbe>() != null;
            }

            if (!evidence.Baseline)
            {
                foreach (string path in approvedPaths)
                {
                    Transform anchor = FindAnchor(sceneRoots, path);
                    if (anchor && anchor.gameObject.activeInHierarchy)
                    {
                        evidence.ApprovedRoots++;
                        CombineUnderAnchor(anchor, usesLightProbes, usesReflectionProbes, evidence);
                    }
                }
            }

            foreach (GameObject root in sceneRoots)
            {
                evidence.EnabledRenderersAfter += CountEnabledMeshRenderers(root);
            }
            string json = JsonUtility.ToJson(evidence, true);
            Debug.Log("SKYSUITE_SCENERY " + JsonUtility.ToJson(evidence));
            string evidenceFolder = Environment.GetEnvironmentVariable("SKYSUITE_SCRATCH");
            if (!string.IsNullOrEmpty(evidenceFolder))
            {
                Directory.CreateDirectory(evidenceFolder);
                File.WriteAllText(Path.Combine(evidenceFolder, scene.name + "-scenery.json"), json);
            }
        }

        static int CountEnabledMeshRenderers(GameObject root)
        {
            int count = 0;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.enabled && !renderer.forceRenderingOff)
                {
                    count++;
                }
            }
            return count;
        }

        static Transform FindAnchor(GameObject[] roots, string path)
        {
            int separator = path.IndexOf('/');
            string rootName = separator < 0 ? path : path.Substring(0, separator);
            foreach (GameObject root in roots)
            {
                if (root.name == rootName)
                {
                    return separator < 0 ? root.transform : root.transform.Find(path.Substring(separator + 1));
                }
            }
            return null;
        }

        static void CombineUnderAnchor(Transform anchor, bool usesLightProbes, bool usesReflectionProbes, SceneryEvidence evidence)
        {
            var groups = new Dictionary<(Vector3Int Cell, Material Material, int Layer, uint RenderingLayers,
                ShadowCastingMode Shadows, bool ReceiveShadows, LightProbeUsage LightProbes, ReflectionProbeUsage Reflections,
                MotionVectorGenerationMode MotionVectors, bool AllowOcclusion), List<SceneryMesh>>();
            Matrix4x4 toAnchor = anchor.worldToLocalMatrix;

            foreach (MeshRenderer renderer in anchor.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.forceRenderingOff)
                {
                    continue;
                }
                evidence.ApprovedRenderers++;

                if (HasIncompatibleAncestor(renderer.transform, anchor) ||
                    renderer.isPartOfStaticBatch || renderer.HasPropertyBlock() || renderer.additionalVertexStreams ||
                    renderer.lightmapIndex >= 0 || renderer.realtimeLightmapIndex >= 0 || renderer.probeAnchor ||
                    renderer.lightProbeProxyVolumeOverride || renderer.sortingLayerID != 0 || renderer.sortingOrder != 0 ||
                    renderer.lightProbeUsage is not (LightProbeUsage.Off or LightProbeUsage.BlendProbes) ||
                    (usesLightProbes && renderer.lightProbeUsage != LightProbeUsage.Off) ||
                    (usesReflectionProbes && renderer.reflectionProbeUsage != ReflectionProbeUsage.Off))
                {
                    evidence.SkippedRendererSetup++;
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;
                if (materials.Length != 1 || !IsSupportedMaterial(materials[0]))
                {
                    evidence.SkippedMaterial++;
                    continue;
                }

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                Mesh mesh = filter ? filter.sharedMesh : null;
                Matrix4x4 matrix = toAnchor * renderer.localToWorldMatrix;
                Vector3 size = renderer.bounds.size;
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1 || mesh.vertexCount > VertexLimit ||
                    mesh.GetTopology(0) != MeshTopology.Triangles || mesh.GetIndexCount(0) == 0 ||
                    !(matrix.determinant > 0) || Mathf.Max(size.x, size.y, size.z) > CellSize)
                {
                    evidence.SkippedMesh++;
                    continue;
                }

                Vector3 position = toAnchor.MultiplyPoint3x4(renderer.bounds.center) / CellSize;
                var cell = new Vector3Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y), Mathf.FloorToInt(position.z));
                var key = (cell, materials[0], renderer.gameObject.layer, renderer.renderingLayerMask,
                    renderer.shadowCastingMode, renderer.receiveShadows, renderer.lightProbeUsage, renderer.reflectionProbeUsage,
                    renderer.motionVectorGenerationMode, renderer.allowOcclusionWhenDynamic);
                if (!groups.TryGetValue(key, out List<SceneryMesh> group))
                {
                    group = new List<SceneryMesh>();
                    groups.Add(key, group);
                }
                group.Add(new SceneryMesh(renderer, mesh, matrix));
                evidence.CandidateRenderers++;
            }

            foreach (var group in groups)
            {
                Vector3 origin = ((Vector3)group.Key.Cell + Vector3.one * 0.5f) * CellSize;
                int first = 0;
                int vertices = 0;
                for (int index = 0; index < group.Value.Count; index++)
                {
                    int next = group.Value[index].Mesh.vertexCount;
                    if (vertices + next > VertexLimit)
                    {
                        EmitBatch(anchor, group.Value, first, index - first, origin, group.Key.Material, evidence);
                        first = index;
                        vertices = 0;
                    }
                    vertices += next;
                }
                EmitBatch(anchor, group.Value, first, group.Value.Count - first, origin, group.Key.Material, evidence);
            }
        }

        static bool HasIncompatibleAncestor(Transform transform, Transform anchor)
        {
            for (Transform node = transform; node != null; node = node.parent)
            {
                if (node.GetComponent<LODGroup>() || node.GetComponent<Animator>() || node.GetComponent<Animation>() ||
                    node.GetComponent<Rigidbody>() || node.GetComponents<MonoBehaviour>().Length > 0)
                {
                    return true;
                }
                if (node == anchor)
                {
                    return false;
                }
            }
            return true;
        }

        static bool IsSupportedMaterial(Material material)
        {
            return material && material.shader &&
                (material.shader.name is "Standard" or "Standard (Specular setup)") &&
                material.renderQueue == (int)RenderQueue.Geometry &&
                material.GetTag("RenderType", true) == "Opaque";
        }

        static void EmitBatch(Transform anchor, List<SceneryMesh> group, int first, int count,
            Vector3 origin, Material material, SceneryEvidence evidence)
        {
            if (count < 2)
            {
                return;
            }

            var instances = new CombineInstance[count];
            uint expectedIndices = 0;
            Matrix4x4 toChunk = Matrix4x4.Translate(-origin);
            for (int index = 0; index < count; index++)
            {
                SceneryMesh input = group[first + index];
                instances[index] = new CombineInstance { mesh = input.Mesh, transform = toChunk * input.ToAnchor };
                expectedIndices += input.Mesh.GetIndexCount(0);
            }

            string name = $"Scenery batch {evidence.EmittedBatches + 1} - {material.name}";
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(instances, true, true);
            // Unity can skip an input mesh. Keep every source renderer if the result is incomplete.
            if (mesh.vertexCount == 0 || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) != expectedIndices)
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                evidence.FailedBatches++;
                return;
            }
            mesh.RecalculateBounds();

            MeshRenderer exemplar = group[first].Renderer;
            var chunk = new GameObject(name) { layer = exemplar.gameObject.layer };
            // Keep each chunk under its original scenery root, including roots moved together during play.
            chunk.transform.SetParent(anchor, false);
            chunk.transform.localPosition = origin;
            chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderingLayerMask = exemplar.renderingLayerMask;
            renderer.shadowCastingMode = exemplar.shadowCastingMode;
            renderer.receiveShadows = exemplar.receiveShadows;
            renderer.lightProbeUsage = exemplar.lightProbeUsage;
            renderer.reflectionProbeUsage = exemplar.reflectionProbeUsage;
            renderer.motionVectorGenerationMode = exemplar.motionVectorGenerationMode;
            renderer.allowOcclusionWhenDynamic = exemplar.allowOcclusionWhenDynamic;

            for (int index = 0; index < count; index++)
            {
                // Retain original objects, transforms, colliders and mesh references in the player scene.
                UnityEngine.Object.DestroyImmediate(group[first + index].Renderer);
            }
            evidence.CombinedSources += count;
            evidence.EmittedBatches++;
        }

        readonly struct SceneryMesh
        {
            public readonly MeshRenderer Renderer;
            public readonly Mesh Mesh;
            public readonly Matrix4x4 ToAnchor;

            public SceneryMesh(MeshRenderer renderer, Mesh mesh, Matrix4x4 toAnchor)
            {
                Renderer = renderer;
                Mesh = mesh;
                ToAnchor = toAnchor;
            }
        }

        [Serializable]
        sealed class SceneryEvidence
        {
            public string Scene;
            public bool Baseline;
            public int EnabledRenderersBefore;
            public int EnabledRenderersAfter;
            public int ApprovedRoots;
            public int ApprovedRenderers;
            public int CandidateRenderers;
            public int CombinedSources;
            public int EmittedBatches;
            public int SkippedRendererSetup;
            public int SkippedMaterial;
            public int SkippedMesh;
            public int FailedBatches;
        }
    }
}
