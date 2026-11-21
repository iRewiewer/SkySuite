using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cloudreach
{
    public sealed class CloudreachButton : MonoBehaviour
    {
        public Action Clicked;
        public Image Surface;
        public TMP_Text Label;
        public Color RestColor;
        public void Hover(bool value)
        {
            if (Surface) Surface.color = value ? Color.Lerp(RestColor, Color.white, 0.22f) : RestColor;
        }
        public void Press() { Clicked?.Invoke(); }
    }
}
