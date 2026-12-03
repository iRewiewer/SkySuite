using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Skyward
{
    public sealed class SkywardResetFade : MonoBehaviour
    {
        const float FadeToBlackSeconds = 0.55f;
        const float FadeFromBlackSeconds = 0.65f;
        static readonly int OpacityProperty = Shader.PropertyToID("_Opacity");

        Mesh mesh;
        Material material;
        Action resetWhileBlack;
        Action finished;
        float elapsed;
        int opaqueFrame = -1;
        bool resetApplied;

        public float Opacity { get; private set; }

        public static SkywardResetFade Play(Camera head, Action resetWhileBlack, Action finished)
        {
            var shader = Resources.Load<Shader>("SkywardResetFade");
            if (!head || !head.isActiveAndEnabled || head.cullingMask == 0 || !shader || !shader.isSupported)
            {
                Debug.LogWarning("Skyward could not render the round reset fade.", head);
                resetWhileBlack?.Invoke();
                finished?.Invoke();
                return null;
            }

            var surface = new GameObject("Skyward / round reset fade", typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(head.transform, false);
            surface.transform.localPosition = Vector3.forward * Mathf.Lerp(head.nearClipPlane, head.farClipPlane, 0.001f);
            // The camera still culls the Renderer before the shader draws the full viewport.
            for (int layer = 0; layer < 32; layer++)
            {
                if ((head.cullingMask & (1 << layer)) != 0)
                {
                    surface.layer = layer;
                    break;
                }
            }

            var fade = surface.AddComponent<SkywardResetFade>();
            fade.mesh = CreateQuad();
            fade.material = new Material(shader) { enableInstancing = true };
            fade.resetWhileBlack = resetWhileBlack;
            fade.finished = finished;
            surface.GetComponent<MeshFilter>().sharedMesh = fade.mesh;
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = fade.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
            fade.SetOpacity(0f);
            return fade;
        }

        void Update()
        {
            if (opaqueFrame < 0)
            {
                elapsed += Time.unscaledDeltaTime;
                SetOpacity(Mathf.SmoothStep(0f, 1f, elapsed / FadeToBlackSeconds));
                if (elapsed >= FadeToBlackSeconds)
                {
                    opaqueFrame = Time.frameCount;
                    elapsed = 0f;
                }
                return;
            }

            if (!resetApplied)
            {
                if (Time.frameCount == opaqueFrame)
                {
                    return;
                }

                resetApplied = true;
                // Give the old and reset poses an opaque frame each before revealing the world.
                resetWhileBlack?.Invoke();
                resetWhileBlack = null;
                return;
            }

            elapsed += Time.unscaledDeltaTime;
            SetOpacity(Mathf.SmoothStep(1f, 0f, elapsed / FadeFromBlackSeconds));
            if (elapsed >= FadeFromBlackSeconds)
            {
                var onFinished = finished;
                finished = null;
                gameObject.SetActive(false);
                Destroy(gameObject);
                onFinished?.Invoke();
            }
        }

        void SetOpacity(float opacity)
        {
            Opacity = opacity;
            material.SetFloat(OpacityProperty, opacity);
        }

        void OnDestroy()
        {
            Destroy(material);
            Destroy(mesh);
        }

        static Mesh CreateQuad()
        {
            var quad = new Mesh { name = "Skyward reset fade quad" };
            quad.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3(1f, -1f, 0f),
                new Vector3(-1f, 1f, 0f),
                new Vector3(1f, 1f, 0f)
            };
            quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            return quad;
        }
    }
}
