using System;
using TMPro;
using UnityEngine;

namespace Rainkeeper
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class RainkeeperRoundMessage : MonoBehaviour
    {
        const float Duration = 6f;
        const float FadeInDuration = 0.3f;
        const float FadeOutDuration = 0.4f;

        CanvasGroup canvasGroup;
        float elapsed;
        Action finished;

        public static RainkeeperRoundMessage Show(Transform head, Action onFinished)
        {
            if (!head)
            {
                return null;
            }

            var panel = new GameObject("Rainkeeper / round complete", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup));
            var panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(head, false);
            panelRect.localPosition = new Vector3(0f, 0f, 1.35f);
            panelRect.localScale = Vector3.one * 0.00155f;
            panelRect.sizeDelta = new Vector2(440f, 156f);

            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head.GetComponent<Camera>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 20;

            panel.AddComponent<RainkeeperRoundCloud>().raycastTarget = false;

            var label = new GameObject("Congrats", typeof(RectTransform), typeof(TextMeshProUGUI));
            var labelRect = (RectTransform)label.transform;
            labelRect.SetParent(panelRect, false);
            labelRect.anchorMin = new Vector2(0.1f, 0.18f);
            labelRect.anchorMax = new Vector2(0.9f, 0.63f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var text = label.GetComponent<TextMeshProUGUI>();
            text.text = "Congrats";
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = 40f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.10f, 0.26f, 0.24f);
            text.raycastTarget = false;

            var message = panel.AddComponent<RainkeeperRoundMessage>();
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
            if (elapsed >= Duration)
            {
                var onFinished = finished;
                Dismiss();
                onFinished?.Invoke();
                return;
            }

            float opacity = elapsed < Duration - FadeOutDuration
                ? elapsed / FadeInDuration
                : (Duration - elapsed) / FadeOutDuration;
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
