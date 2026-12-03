using UnityEngine;

namespace SkySuite
{
    public sealed class SoothingAudio : MonoBehaviour
    {
        public static readonly string[] Labels={"Harp garden","Kalimba Relaxation Music","Meditation Impromptu 01","Soft wind","Silence"};
        static readonly string[] ResourcesNames={"HarpGarden","KalimbaRelaxation","MeditationImpromptu01","CloudreachWind"};
        AudioSource[] voices;
        public int Choice{get;private set;}
        public float Volume{get;private set;}=0.28f;
        public void Initialize()
        {
            voices=new AudioSource[4];
            for(int i=0;i<voices.Length;i++)
            {
                voices[i]=gameObject.AddComponent<AudioSource>();voices[i].clip=Resources.Load<AudioClip>(ResourcesNames[i]);
                voices[i].loop=true;voices[i].spatialBlend=0;voices[i].volume=0;
                if(voices[i].clip)voices[i].Play();
            }
        }
        public void SetChoice(int value)=>Choice=Mathf.Clamp(value,0,4);
        public void SetVolume(float value)=>Volume=Mathf.Clamp01(value);
        void Update()
        {
            if(voices==null)return;
            for(int i=0;i<voices.Length;i++)voices[i].volume=Mathf.MoveTowards(voices[i].volume,i==Choice?Volume:0,Time.unscaledDeltaTime*0.5f);
        }
    }
}
