using System;
using System.Globalization;
using Cloudreach;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkySuite
{
    /// <summary>Small headset controls; configuration and detailed status live in the launcher.</summary>
    public sealed class SkySessionMenu : MonoBehaviour
    {
        public Transform Panel { get; private set; }
        public Transform DebugPanel { get; private set; }
        public string DebugConfigurationText => debugText ? debugText.text : "";
        public bool Visible => Panel && Panel.gameObject.activeSelf;
        SkyGameBase owner;
        TMP_Text title, debugText;
        CloudreachButton primary, stop;
        readonly Color teal = new Color(0.14f, 0.40f, 0.38f), ink = new Color(0.16f, 0.30f, 0.29f);

        public void Build(SkyGameBase game)
        {
            owner = game;
            var canvas = new GameObject(game.GameTitle + " / session controls", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            Panel = canvas.transform;
            Panel.localScale = Vector3.one * 0.0013f;
            ((RectTransform)Panel).sizeDelta = new Vector2(720, 410);
            Box(Panel, "Panel", Vector2.zero, new Vector2(720, 410), new Color(0.95f, 0.98f, 0.95f, 0.96f));
            title = Text(Panel, new Vector2(0, 140), new Vector2(650, 70), "Ready", 34, ink);
            primary = Button("Start session", new Vector2(0, 45), () =>
            {
                if (owner.State == SkySessionState.Paused) owner.ResumeSession();
                else owner.StartSession();
            }, true);
            stop = Button("End session", new Vector2(-170, -100), () => owner.EndSession("UserEnded"));
            Button("Exit game", new Vector2(170, -100), owner.RequestQuit);
            float debugHeight = owner.CloudOptions != null ? 790 : owner.RainOptions != null ? 760 : 620;
            var debugBackground = Box(Panel, "Configuration debug panel", new Vector2(760, 0), new Vector2(700, debugHeight), new Color(0.95f, 0.98f, 0.95f, 0.97f));
            DebugPanel = debugBackground.transform;
            Text(DebugPanel, new Vector2(0, debugHeight / 2 - 55), new Vector2(630, 65), "Configuration (debug)", 30, teal);
            debugText = Text(DebugPanel, new Vector2(0, -25), new Vector2(630, debugHeight - 145), "", 24, ink);
            debugText.alignment = TextAlignmentOptions.TopLeft;
            debugText.richText = false;
            DebugPanel.gameObject.SetActive(false);
            Place();
            Refresh();
        }

        public void SetVisible(bool visible)
        {
            if (Panel) Panel.gameObject.SetActive(visible);
            if (visible) { Place(); Refresh(); }
        }

        public void Place()
        {
            if (!Panel || !owner.Input || !owner.Input.Head) return;
            var head = owner.Input.Head.transform;
            bool debug = owner.ShowConfigurationDebug &&
                (owner.State == SkySessionState.Ready || owner.State == SkySessionState.Results);
            Panel.SetPositionAndRotation(head.position + head.rotation * new Vector3(debug ? -0.48f : 0, -0.18f, 2.1f), head.rotation);
        }

        public void Refresh()
        {
            if (!Panel) return;
            bool paused = owner.State == SkySessionState.Paused;
            title.text = paused ? "Paused" : owner.State == SkySessionState.Results ? "Session complete" : "Ready";
            primary.Label.text = paused ? "RESUME" : "START";
            stop.Label.text = "END SESSION";
            stop.gameObject.SetActive(paused);
            bool enabled = paused || owner.CanStartSession;
            primary.RestColor = enabled ? teal : new Color(0.48f, 0.59f, 0.55f);
            primary.Surface.color = primary.RestColor;
            var exit = Panel.Find("Exit game");
            if (exit) exit.GetComponent<RectTransform>().anchoredPosition = new Vector2(paused ? 170 : 0, -100);
            bool showDebug = owner.ShowConfigurationDebug &&
                (owner.State == SkySessionState.Ready || owner.State == SkySessionState.Results);
            if (DebugPanel.gameObject.activeSelf != showDebug)
            {
                DebugPanel.gameObject.SetActive(showDebug);
                Place();
            }
            if (showDebug) debugText.text = ConfigurationText();
        }

        string ConfigurationText()
        {
            var culture = CultureInfo.InvariantCulture;
            string text = "Game: " + owner.GameTitle +
                "\nRuntime: " + (owner.Input.IsXR ? "VR headset" : "Desktop preview") +
                "\nPosture: " + (owner.LyingOnly ? "Lying down" : owner.Posture.ToString());
            if (owner.CloudOptions == null) text += "\nDifficulty: " + new[] { "Easy", "Medium", "Hard" }[Mathf.Clamp(owner.Difficulty, 0, 2)];
            text +=
                "\nInteraction: " + owner.InputModeName +
                "\nController: " + (owner.Input.UseLeftController ? "Left" : "Right") +
                "\nPose recording: " + (owner.CapturePoses ? "On" : "Off") +
                "\nRound duration: " + (owner.RoundTimerEnabled ? owner.SessionDuration.ToString("0.##", culture) + " s" : "No time limit") +
                (owner.CloudOptions != null ? "\nMark time (head dwell): " : "\nHead dwell: ") + owner.DwellSeconds.ToString("0.##", culture) + " s" +
                "\nSoundscape: " + SoothingAudio.Labels[owner.Audio.Choice] +
                "\nAudio volume: " + (owner.Audio.Volume * 100).ToString("0.#", culture) + "%";
            if (owner.CloudOptions != null)
            {
                var clouds = owner.CloudOptions;
                text += "\nCloud speed: " + clouds.Speed.ToString("0.##", culture) + " m/s" +
                    "\nCloud size: " + (clouds.Size * 100).ToString("0.#", culture) + "%" +
                    "\nCloud density (count): " + clouds.Count +
                    "\nCloud tint: " + clouds.Tint +
                    "\nCloud source: " + clouds.Direction +
                    "\nPlayer score: " + (clouds.ShowPlayerScore ? "On" : "Off");
            }
            if (owner.SupportsAscent) text += "\nAscent: " + (owner.AscentSetting ? "Gentle rise" : "Rig stays still");
            var rain = owner.RainOptions;
            if (rain != null)
                text += "\nShared cloud speed: " + rain.CloudSpeed.ToString("0.##", culture) + " m/s" +
                    "\nGarden cloud spacing: " + rain.GardenCloudSpacing.ToString("0.##", culture) + " m" +
                    "\nSky clouds per altitude: " + rain.SkyCloudsPerAltitude +
                    "\nWatering zone speed: " + rain.WateringSpeed.ToString("0.##", culture) + " m/s" +
                    (rain.UseZoneCloudSpeed ? "" : " (shared)");
            return text;
        }

        CloudreachButton Button(string label, Vector2 position, Action action, bool main = false)
        {
            var size = main ? new Vector2(600, 90) : new Vector2(300, 76);
            var image = Box(Panel, label, position, size, main ? teal : new Color(0.85f, 0.92f, 0.88f));
            image.gameObject.layer = 8;
            image.gameObject.AddComponent<BoxCollider>().size = new Vector3(size.x, size.y, 16);
            var button = image.gameObject.AddComponent<CloudreachButton>();
            button.Surface = image;
            button.RestColor = image.color;
            button.Label = Text(image.transform, Vector2.zero, size - new Vector2(20, 10), label.ToUpperInvariant(), main ? 34 : 24, main ? Color.white : ink);
            button.Clicked = () => { action(); Refresh(); };
            return button;
        }

        static Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            var rect = (RectTransform)item.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TMP_Text Text(Transform parent, Vector2 position, Vector2 size, string value, float fontSize, Color color)
        {
            var item = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            item.transform.SetParent(parent, false);
            var rect = (RectTransform)item.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = item.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.text = value;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }
    }
}
