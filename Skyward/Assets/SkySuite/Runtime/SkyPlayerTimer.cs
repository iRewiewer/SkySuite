using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SkySuite
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkyPlayerTimer : MaskableGraphic
    {
        static readonly Vector2 BadgeSize = new Vector2(172f, 77f);
        static readonly Vector2[] CloudOutline =
        {
            new(.20f, .12f), new(.14f, .14f), new(.09f, .19f), new(.05f, .27f),
            new(.033f, .37f), new(.045f, .47f), new(.075f, .55f), new(.12f, .61f),
            new(.17f, .64f), new(.223f, .63f), new(.246f, .72f), new(.29f, .79f),
            new(.34f, .826f), new(.392f, .82f), new(.418f, .80f), new(.445f, .88f),
            new(.486f, .933f), new(.536f, .952f), new(.585f, .937f), new(.63f, .895f),
            new(.661f, .815f), new(.674f, .742f), new(.716f, .772f), new(.761f, .757f),
            new(.802f, .708f), new(.827f, .634f), new(.876f, .623f), new(.922f, .579f),
            new(.955f, .512f), new(.973f, .422f), new(.969f, .327f), new(.951f, .247f),
            new(.919f, .182f), new(.873f, .136f), new(.815f, .116f), new(.70f, .108f),
            new(.56f, .098f), new(.43f, .104f), new(.31f, .102f)
        };

        SkyGameBase owner;
        Canvas timerCanvas;
        TextMeshProUGUI label;
        long displayedSeconds = -1;

        public static void Create(SkyGameBase owner)
        {
            if (!owner || !owner.Input || !owner.Input.Head)
            {
                return;
            }

            var canvasObject = new GameObject("Player timer canvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(canvasObject, owner.gameObject.scene);
            var canvasRect = (RectTransform)canvasObject.transform;
            var timerCanvas = canvasObject.GetComponent<Canvas>();
            timerCanvas.enabled = false;
            timerCanvas.sortingOrder = 15;

            bool useHeadCanvas = owner.Input.IsXR;
            if (useHeadCanvas)
            {
                // Match the score cloud's depth and keep the badge inside the stereo view.
                var head = owner.Input.Head;
                canvasRect.SetParent(head.transform, false);
                canvasRect.localPosition = new Vector3(0f, .43f, 1.35f);
                canvasRect.localScale = Vector3.one * .00185f;
                canvasRect.sizeDelta = BadgeSize;
                timerCanvas.renderMode = RenderMode.WorldSpace;
                timerCanvas.worldCamera = head;
                timerCanvas.overrideSorting = true;
            }
            else
            {
                timerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scale = canvasObject.AddComponent<CanvasScaler>();
                scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution = new Vector2(1440f, 900f);
                scale.matchWidthOrHeight = .5f;
            }

            var badge = new GameObject("Player timer cloud", typeof(RectTransform), typeof(SkyPlayerTimer));
            var badgeRect = (RectTransform)badge.transform;
            badgeRect.SetParent(canvasRect, false);
            badgeRect.sizeDelta = BadgeSize;
            if (!useHeadCanvas)
            {
                badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(.5f, 1f);
                badgeRect.pivot = new Vector2(.5f, 1f);
                badgeRect.anchoredPosition = new Vector2(0f, -42f);
            }

            var text = new GameObject("Time", typeof(RectTransform), typeof(TextMeshProUGUI));
            var textRect = (RectTransform)text.transform;
            textRect.SetParent(badgeRect, false);
            textRect.anchorMin = new Vector2(.13f, .18f);
            textRect.anchorMax = new Vector2(.87f, .58f);
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;

            var timer = badge.GetComponent<SkyPlayerTimer>();
            timer.raycastTarget = false;
            timer.owner = owner;
            timer.timerCanvas = timerCanvas;
            timer.label = text.GetComponent<TextMeshProUGUI>();
            timer.label.font = TMP_Settings.defaultFontAsset;
            timer.label.fontSize = 22;
            timer.label.fontSizeMin = 14;
            timer.label.fontSizeMax = 22;
            timer.label.enableAutoSizing = true;
            timer.label.fontStyle = FontStyles.Bold;
            timer.label.alignment = TextAlignmentOptions.Center;
            timer.label.textWrappingMode = TextWrappingModes.NoWrap;
            timer.label.color = new Color(.10f, .26f, .24f);
            timer.label.raycastTarget = false;
        }

        void LateUpdate()
        {
            if (!owner)
            {
                Destroy(timerCanvas.gameObject);
                return;
            }

            bool visible = owner.isActiveAndEnabled && owner.ShowPlayerTimer && owner.WorldReady &&
                !owner.SceneResetting && (owner.State == SkySessionState.Playing || owner.State == SkySessionState.Paused);
            if (timerCanvas.enabled != visible)
            {
                timerCanvas.enabled = visible;
            }
            if (!visible)
            {
                return;
            }

            long wholeSeconds = owner.RoundTimerEnabled
                ? (long)Math.Ceiling(Math.Max(0d, owner.SessionDuration - owner.SessionTime))
                : (long)Math.Floor(Math.Max(0d, owner.SessionTime));
            if (wholeSeconds != displayedSeconds)
            {
                displayedSeconds = wholeSeconds;
                label.text = string.Format(CultureInfo.InvariantCulture, "Time: {0}:{1:00}",
                    displayedSeconds / 60, displayedSeconds % 60);
            }
        }

        protected override void OnEnable()
        {
            useLegacyMeshGeneration = false;
            base.OnEnable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            var shadow = new Color(.10f, .25f, .25f, .16f);
            AddSilhouette(mesh, rect, -2f, shadow, shadow);
            AddSilhouette(mesh, rect, 0f, new Color(.89f, .95f, .92f, .98f), new Color(1f, .99f, .96f, .98f));
        }

        static void AddSilhouette(VertexHelper mesh, Rect rect, float offsetY, Color bottom, Color top)
        {
            int first = mesh.currentVertCount;
            AddPoint(new Vector2(.5f, .43f));
            foreach (var point in CloudOutline)
            {
                AddPoint(point);
            }
            for (int index = 0; index < CloudOutline.Length; index++)
            {
                mesh.AddTriangle(first, first + 1 + index, first + 1 + (index + 1) % CloudOutline.Length);
            }

            void AddPoint(Vector2 point)
            {
                var position = new Vector3(rect.xMin + point.x * rect.width,
                    rect.yMin + point.y * rect.height + offsetY, 0f);
                mesh.AddVert(position, Color.Lerp(bottom, top, point.y), Vector2.zero);
            }
        }
    }
}
