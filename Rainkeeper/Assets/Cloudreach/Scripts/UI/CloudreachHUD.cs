using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cloudreach
{
    public sealed class CloudreachHUD : MonoBehaviour
    {
        public TMP_FontAsset Font;
        public Transform Panel { get; private set; }
        public string Notice { get; set; } = "Settle comfortably, then calibrate to your resting view.";
        TMP_Text eyebrow, title, subtitle, metricA, metricB, metricC, footer;
        RectTransform metricsRect;
        Image shadow, face;
        CloudreachButton primary, posture, difficulty, mode, hand;
        GameObject choices;
        static Sprite round;
        readonly Color ink = new Color(0.12f, 0.26f, 0.29f);
        readonly Color muted = new Color(0.34f, 0.48f, 0.48f);
        readonly Color teal = new Color(0.13f, 0.43f, 0.43f);
        bool playing;

        public void Build(Action begin, Action stop, Action cyclePosture, Action cycleDifficulty, Action cycleMode, Action cycleHand)
        {
            var canvas = new GameObject("Cloudreach / Session panel", typeof(RectTransform), typeof(Canvas));
            canvas.transform.SetParent(transform, false);
            var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            Panel = canvas.transform;
            Panel.localScale = Vector3.one * 0.001f;
            var rect = (RectTransform)Panel; rect.sizeDelta = new Vector2(1680, 1000);
            shadow=Box(Panel, "Soft shadow", new Vector2(0, -12), new Vector2(1680, 1000), new Color(0.12f, 0.26f, 0.28f, 0.12f));
            face=Box(Panel, "Ivory panel", Vector2.zero, new Vector2(1660, 980), new Color(0.96f, 0.985f, 0.975f, 0.98f));
            eyebrow = Text(Panel,"Eyebrow",new Vector2(0,405),new Vector2(1480,50),"C L O U D R E A C H",28,teal);
            title = Text(Panel,"Title",new Vector2(0,305),new Vector2(1480,120),"A little movement.\nA little sky.",58,ink);
            subtitle = Text(Panel,"Subtitle",new Vector2(0,180),new Vector2(1490,95),"Find a comfortable position. Your resting view becomes your exercise space.",29,muted);
            var metrics = new GameObject("Session measures",typeof(RectTransform)); metrics.transform.SetParent(Panel,false);
            ((RectTransform)metrics.transform).sizeDelta = new Vector2(1550,130);
            ((RectTransform)metrics.transform).anchoredPosition = new Vector2(0,45);
            metricsRect=(RectTransform)metrics.transform;
            metricA = Metric(metrics.transform,-505,"READY","to begin");
            metricB = Metric(metrics.transform,0,"03:00","gentle session");
            metricC = Metric(metrics.transform,505,"ONE HAND","at your pace");
            choices = new GameObject("Exercise choices",typeof(RectTransform)); choices.transform.SetParent(Panel,false);
            posture = Button(choices.transform,"Posture",new Vector2(-555,-110),new Vector2(350,80),"LYING DOWN",()=>cyclePosture(),false);
            difficulty = Button(choices.transform,"Difficulty",new Vector2(-185,-110),new Vector2(350,80),"EASY",()=>cycleDifficulty(),false);
            mode = Button(choices.transform,"Selection",new Vector2(185,-110),new Vector2(350,80),"TRIGGER + DWELL",()=>cycleMode(),false);
            hand = Button(choices.transform,"Hand",new Vector2(555,-110),new Vector2(350,80),"RIGHT HAND",()=>cycleHand(),false);
            primary = Button(Panel,"Primary action",new Vector2(0,-245),new Vector2(840,105),"CALIBRATE & BEGIN",()=>{if(playing)stop();else begin();},true);
            footer = Text(Panel,"Footer",new Vector2(0,-380),new Vector2(1450,105),Notice,25,muted);
        }

        public void Place(Vector3 position, Quaternion rotation, bool compact)
        {
            if (!Panel) return;
            Panel.SetPositionAndRotation(position + rotation * (compact ? new Vector3(0,-1.15f,2.65f) : new Vector3(0,-0.08f,2.15f)), rotation);
            Panel.localScale = Vector3.one * (compact ? 0.0011f : 0.0014f);
            ((RectTransform)Panel).sizeDelta=new Vector2(1680,compact?440:1000);
            shadow.rectTransform.sizeDelta=new Vector2(1680,compact?440:1000);
            face.rectTransform.sizeDelta=new Vector2(1660,compact?420:980);
            title.gameObject.SetActive(!compact);subtitle.gameObject.SetActive(!compact);
            eyebrow.rectTransform.anchoredPosition=new Vector2(0,compact?170:405);
            metricsRect.anchoredPosition=new Vector2(0,compact?35:45);
            ((RectTransform)primary.transform).anchoredPosition=compact?new Vector2(530,-135):new Vector2(0,-245);
            ((RectTransform)primary.transform).sizeDelta=compact?new Vector2(400,75):new Vector2(840,105);
            primary.GetComponent<BoxCollider>().size=compact?new Vector3(400,75,14):new Vector3(840,105,14);
            primary.Label.rectTransform.sizeDelta=compact?new Vector2(370,65):new Vector2(820,85);
            primary.Label.fontSize=compact?27:31;
            footer.rectTransform.anchoredPosition=compact?new Vector2(-220,-135):new Vector2(0,-380);
            footer.rectTransform.sizeDelta=compact?new Vector2(1000,90):new Vector2(1450,105);
            footer.fontSize=compact?27:25;
        }

        public void Show(bool running, bool finished, string profile, string level, string selection, string controller, double remaining, int selected, int expired, int cancelled, double? accuracy, double? meanSelection)
        {
            playing = running;
            choices.SetActive(!running);
            posture.Label.text = profile.ToUpperInvariant(); difficulty.Label.text=level.ToUpperInvariant();
            mode.Label.text=selection.ToUpperInvariant(); hand.Label.text=controller=="simulated"?"DESKTOP POINTER":controller.ToUpperInvariant()+" HAND";
            eyebrow.text = running ? profile.ToUpperInvariant()+"   /   "+level.ToUpperInvariant()+"   /   "+selection.ToUpperInvariant() : "C L O U D R E A C H";
            title.text = running ? "Follow your own pace." : finished ? "A moment well spent." : "A little movement.\nA little sky.";
            title.fontSize = running ? 52 : 58;
            subtitle.text = running ? profile+"  ·  "+level+"  ·  "+selection : finished ? "Your session is complete. Take a comfortable rest." : "Settle comfortably. Calibration captures your resting view for this session.";
            if (running || finished)
            {
                metricA.text = "<size=52>"+selected+"</size>\nSELECTED";
                metricB.text = running ? "<size=52>"+TimeText(remaining)+"</size>\nREMAINING" : "<size=52>"+(accuracy.HasValue?accuracy.Value.ToString("0")+"%":"N/A")+"</size>\nACCURACY";
                metricC.text = running ? "<size=52>"+(accuracy.HasValue?accuracy.Value.ToString("0")+"%":"N/A")+"</size>\nACCURACY" : "<size=52>"+(meanSelection.HasValue?meanSelection.Value.ToString("0.00")+"s":"N/A")+"</size>\nTIME TO SELECTION";
            }
            else {metricA.text="<size=46>READY</size>\nto begin";metricB.text="<size=46>"+TimeText(remaining)+"</size>\ngentle session";metricC.text="<size=46>ONE HAND</size>\nat your pace";}
            primary.Label.text = running ? "END SESSION" : finished ? "CALIBRATE & BEGIN AGAIN" : "CALIBRATE & BEGIN";
            string runningControls=controller=="simulated"?"C to recalibrate between sessions · Esc to finish":"B/Y to calibrate between sessions · grip + B/Y to finish";
            footer.text = running ? "Expired: "+expired+"  ·  Follow your staff's movement instructions.\n"+runningControls : finished ? "Expired: "+expired+"  ·  Cancelled: "+cancelled+" (excluded from accuracy)\n"+Notice : Notice;
        }

        public static string TimeText(double seconds) { int s=Mathf.CeilToInt((float)Math.Max(0,seconds));return (s/60).ToString("00")+":"+(s%60).ToString("00"); }
        TMP_Text Metric(Transform parent,float x,string value,string caption)
        {
            Box(parent,"Metric card",new Vector2(x,0),new Vector2(480,150),new Color(0.87f,0.93f,0.91f));
            return Text(parent,"Metric",new Vector2(x,0),new Vector2(450,140),"<size=46>"+value+"</size>\n"+caption,22,ink);
        }
        Image Box(Transform parent,string name,Vector2 position,Vector2 size,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.sizeDelta=size;rect.anchoredPosition=position;
            var img=go.GetComponent<Image>();img.color=color;img.sprite=Rounded();img.type=Image.Type.Sliced;img.raycastTarget=false;return img;
        }
        TMP_Text Text(Transform parent,string name,Vector2 position,Vector2 size,string value,float fontSize,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.sizeDelta=size;rect.anchoredPosition=position;
            var text=go.GetComponent<TextMeshProUGUI>();if(Font)text.font=Font;text.text=value;text.fontSize=fontSize;text.color=color;text.alignment=TextAlignmentOptions.Center;text.textWrappingMode=TextWrappingModes.Normal;text.raycastTarget=false;return text;
        }
        CloudreachButton Button(Transform parent,string name,Vector2 pos,Vector2 size,string label,Action click,bool emphasis)
        {
            var img=Box(parent,name,pos,size,emphasis?teal:new Color(0.85f,0.91f,0.90f));img.gameObject.layer=8;
            var btn=img.gameObject.AddComponent<CloudreachButton>();btn.Surface=img;btn.RestColor=img.color;btn.Clicked=click;
            btn.Label=Text(img.transform,"Label",Vector2.zero,size-Vector2.one*20,label,emphasis?31:23,emphasis?Color.white:ink);
            var col=img.gameObject.AddComponent<BoxCollider>();col.size=new Vector3(size.x,size.y,14);return btn;
        }
        static Sprite Rounded()
        {
            if(round)return round;
            const int n=64;var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);tex.name="Cloudreach rounded panel";
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){var p=new Vector2(Mathf.Max(Mathf.Abs(x-31.5f)-16,0),Mathf.Max(Mathf.Abs(y-31.5f)-16,0));float a=Mathf.Clamp01(16-p.magnitude);tex.SetPixel(x,y,new Color(1,1,1,a));}
            tex.Apply();round=Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*0.5f,100,0,SpriteMeshType.FullRect,new Vector4(20,20,20,20));return round;
        }
    }
}
