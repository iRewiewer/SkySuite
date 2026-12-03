using System;
using TMPro;
using UnityEngine;

namespace Skyward
{
    public sealed class SkywardCollectionMessage : MonoBehaviour
    {
        const float FadeInDuration = 0.25f;
        const float HoldDuration = 7f;
        const float FadeOutDuration = 0.35f;

        CanvasGroup canvasGroup;
        float elapsed;
        Action finished;

        public static SkywardCollectionMessage Show(Transform head, Action onFinished)
        {
            if (!head)
            {
                return null;
            }

            var panel = new GameObject("Skyward / collection complete", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(head, false);
            panelRect.localPosition = new Vector3(0f, 0.32f, 1.35f);
            panelRect.localScale = Vector3.one * 0.00155f;
            panelRect.sizeDelta = new Vector2(440f, 156f);

            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head.GetComponent<Camera>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 20;

            panel.AddComponent<SkywardCollectionCloud>().raycastTarget = false;
            var label = new GameObject("Collection complete message", typeof(RectTransform), typeof(TextMeshProUGUI));
            var labelRect = (RectTransform)label.transform;
            labelRect.SetParent(panelRect, false);
            labelRect.anchorMin = new Vector2(0.1f, 0.18f);
            labelRect.anchorMax = new Vector2(0.9f, 0.63f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var text = label.GetComponent<TextMeshProUGUI>();
            text.text = "You found every bird!";
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 34f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.10f, 0.26f, 0.24f);
            text.raycastTarget = false;

            var message = panel.AddComponent<SkywardCollectionMessage>();
            message.finished = onFinished;
            return message;
        }

        void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            const float fadeOutStart = FadeInDuration + HoldDuration;
            if (elapsed >= fadeOutStart + FadeOutDuration)
            {
                var onFinished = finished;
                Dismiss();
                onFinished?.Invoke();
                return;
            }

            float opacity = elapsed < fadeOutStart
                ? Mathf.Clamp01(elapsed / FadeInDuration)
                : 1f - (elapsed - fadeOutStart) / FadeOutDuration;
            canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, opacity);
        }

        public void Dismiss()
        {
            finished = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
