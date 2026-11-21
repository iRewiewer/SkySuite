using UnityEngine;

namespace Cloudreach
{
    public sealed class CloudTarget : MonoBehaviour
    {
        public CloudResult Record { get; private set; }
        public UnityEngine.Events.UnityEvent OnTargeted = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent OnUntargeted = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent OnSelected = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent OnExpired = new UnityEngine.Events.UnityEvent();
        public UnityEngine.Events.UnityEvent OnCancelled = new UnityEngine.Events.UnityEvent();
        Renderer[] surfaces;
        MaterialPropertyBlock block;
        Vector3 restScale;
        float hover, ending = -1;
        float arrivalAge;
        Vector3 departureDestination, endingPosition;
        float departureDuration = 3.5f;
        bool departing;
        CalibrationSnapshot flightFrame;
        bool targeted;
        readonly Color ivory = new Color(0.94f, 0.98f, 1f);
        readonly Color mint = new Color(0.55f, 0.91f, 0.84f);

        public void Initialize(CloudResult record)
        {
            Record = record;
            surfaces = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            restScale = transform.localScale;
            if(record.VisualEntranceDuration>0)transform.localScale=restScale*0.15f;
        }

        public void SetTargeted(bool value)
        {
            if (targeted == value || ending >= 0) return;
            targeted = value;
            if (value) OnTargeted.Invoke(); else OnUntargeted.Invoke();
        }

        public void SetInteractive(bool value)
        {
            foreach(var collider in GetComponentsInChildren<Collider>())collider.enabled=value;
        }
        public void BindRecord(CloudResult record) => Record=record;
        public void ConfigureDeparture(Vector3 destination,float duration,CalibrationSnapshot frame)
        {departureDestination=destination;departureDuration=duration;flightFrame=frame;}

        public void Resolve(CloudOutcome outcome)
        {
            if (ending >= 0) return;
            SetTargeted(false);
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (outcome == CloudOutcome.Selected) OnSelected.Invoke();
            else if (outcome == CloudOutcome.Expired) OnExpired.Invoke();
            else OnCancelled.Invoke();
            departing=outcome!=CloudOutcome.Selected;
            endingPosition=transform.position;
            restScale=transform.localScale;
            ending = 0;
        }

        void Update()
        {
            if (surfaces == null) return;
            hover = Mathf.MoveTowards(hover, targeted ? 1 : 0, Time.unscaledDeltaTime * 5);
            var color = Color.Lerp(ivory, mint, hover * 0.7f);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            foreach (var surface in surfaces) surface.SetPropertyBlock(block);
            if (ending < 0)
            {
                arrivalAge+=Time.unscaledDeltaTime;
                float progress=Record.VisualEntranceDuration>0?Mathf.Clamp01(arrivalAge/Record.VisualEntranceDuration):1;
                transform.localScale=restScale*Mathf.Lerp(0.15f,1,Mathf.SmoothStep(0,1,progress));
                return;
            }
            ending += Time.unscaledDeltaTime;
            if(departing)
            {
                float t=Mathf.Clamp01(ending/departureDuration);
                transform.position=flightFrame!=null
                    ?flightFrame.ToWorld(CloudFlight.Interpolate(flightFrame.ToLocal(endingPosition),flightFrame.ToLocal(departureDestination),t))
                    :Vector3.Lerp(endingPosition,departureDestination,t);
                transform.localScale=restScale*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.8f,1,t)));
                if(t>=1)Destroy(gameObject);
                return;
            }
            transform.position += transform.up * (Time.unscaledDeltaTime * 0.12f);
            float factor = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(ending / 0.9f));
            transform.localScale = restScale * factor;
            if (ending >= 0.9f) Destroy(gameObject);
        }
    }
}
