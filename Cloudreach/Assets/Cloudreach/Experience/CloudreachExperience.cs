using System.Collections.Generic;
using Cloudreach;
using SkySuite;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cloudreach.Experience
{
    /// <summary>Clouds belong to the world, not the scoring session.</summary>
    public sealed class CloudreachExperience : SkyGameBase
    {
        public override string GameTitle=>"Cloudreach";
        public override string GameDescription=>"Rest on your cloud bed. Mark passing clouds with your head reticle or controller trigger.";
        public override bool LyingOnly=>true;
        public override CloudPosture DefaultPosture=>CloudPosture.LyingDown;
        public override CloudreachOptions CloudOptions=>cloudOptions;
        public override float MinimumDwellSeconds=>0.5f;
        public override float MaximumDwellSeconds=>5f;
        public int CloudCount=>clouds.Count;
        public Transform PlayerScorePanel{get;private set;}
        [Header("Persistent sky coverage")]
        [Min(1)] public float SkyHalfWidth=7.8f;
        [Min(1)] public float SkyHalfHeight=3.8f;
        readonly CloudreachOptions cloudOptions=new CloudreachOptions();
        readonly List<PassingCloud> clouds=new List<PassingCloud>();
        Transform bedGarden,sky;
        TMP_Text scoreText;
        int nextCloudIndex,lastDisplayedScore=-1;
        sealed class PassingCloud
        {
            public SkyTarget Target;
            public Vector3 Position;
            public Vector2 Direction;
            public float Width,BaseWidth;
            public int Generation;
        }
        protected override void CreateWorld()
        {
            sky=new GameObject("Passing sky").transform;sky.SetParent(WorldFrame,false);
            // The fixed calibrated frame is the resting view; clouds traverse its +Z sky plane.
            for(int i=0;i<cloudOptions.Count;i++)CreateCloud(true);
            CreateSurroundings();
            CreatePlayerScore();
        }
        void CreateCloud(bool prewarm)
        {
            int index=nextCloudIndex++;
            float depth=Mathf.Lerp(3.6f,4.8f,Mathf.Repeat(index*0.381966f,1));
            // Distribute both dimensions independently so the sky has no repeating narrow rows.
            float y=Mathf.Lerp(-SkyHalfHeight,SkyHalfHeight,Mathf.Repeat(index*0.618034f+0.19f,1));
            float x=prewarm?Mathf.Lerp(-SkyHalfWidth,SkyHalfWidth,(index+0.5f)/cloudOptions.Count):
                Mathf.Lerp(-SkyHalfWidth,SkyHalfWidth,Mathf.Repeat(index*0.754877f+0.31f,1));
            var model=CloudModels!=null && CloudModels.Length>0?CloudModels[index%CloudModels.Length]:null;
            float width=0.68f+(index%3)*0.12f;
            var item=SkyArt.Instantiate(model,sky,new Vector3(x,y,depth),width);
            item.name="Passing cloud "+(index+1);
            var target=RegisterTarget(item,"PassingCloud",index);
            var cloud=new PassingCloud{Target=target,Position=item.transform.localPosition,BaseWidth=width};
            ApplyCloudSettings(cloud);
            PresentCloud(cloud);
            clouds.Add(cloud);
        }
        void CreateSurroundings()
        {
            // Bed and trees remain physically upright while the sky frame may face upward.
            var ground=new GameObject("Cloud bed garden").transform;ground.SetParent(WorldFrame,false);
            bedGarden=ground;
            ground.rotation=Quaternion.Euler(0,Input.Head.transform.eulerAngles.y,0);
            ground.position=Input.Head.transform.position-new Vector3(0,0.68f,0);
            if(EnvironmentLayout && EnvironmentLayout.HasHome)EnvironmentLayout.AdoptHome(ground);
            else CreateDefaultHome(ground);
            if(EnvironmentLayout && EnvironmentLayout.HasScenery)EnvironmentLayout.AdoptScenery(ground);
            else CreateDefaultScenery(ground);
        }
        void CreateDefaultHome(Transform ground)
        {
            var island=SkyArt.Instantiate(IslandModel,ground,new Vector3(0,-1.15f,0.4f),11);
            island.transform.localPosition-=Vector3.up*SkyArt.LocalBounds(island).max.y;
            island.name="Home island beneath cloud bed";
            var bed=SkyArt.Instantiate(BedModel,ground,new Vector3(0,-0.12f,0.65f),2.4f);
            bed.name="Actual cloud raft bed / cloud pillows and blanket";
            // Trees frame the sky with space left open directly above the resting head.
            for(int i=0;i<10;i++)
            {
                float angle=(i/10f)*Mathf.PI*2;
                Vector3 position=new Vector3(Mathf.Sin(angle)*4.2f,1.7f,Mathf.Cos(angle)*4.2f);
                var tree=TreeModels!=null && TreeModels.Length>0?TreeModels[i%TreeModels.Length]:null;
                var item=SkyArt.Instantiate(tree,ground,position,1.6f+(i%3)*0.2f);item.name="Peripheral tree "+(i+1);
                var bounds=SkyArt.LocalBounds(item);float factor=(3.6f+(i%3)*0.5f)/Mathf.Max(0.1f,bounds.size.y);
                item.transform.localScale=Vector3.one*factor;
                item.transform.localPosition=new Vector3(position.x,-1.15f-bounds.min.y*factor,position.z);
                item.transform.localRotation=Quaternion.Euler(0,i*37,0);
            }
        }
        void CreateDefaultScenery(Transform ground)
        {
            for(int i=0;i<8;i++)
            {
                float angle=i/8f*Mathf.PI*2;
                var mountain=SkyArt.Instantiate(IslandModel,ground,new Vector3(Mathf.Sin(angle)*25,-2.4f+(i%3),Mathf.Cos(angle)*25),10+i%3*2);
                mountain.name="Distant floating mountain "+i;
                mountain.transform.localRotation=Quaternion.Euler(0,i*29,0);
            }
        }
        protected override void WorldRecalibrated()
        {
            if(!bedGarden)return;
            bedGarden.rotation=Quaternion.Euler(0,Input.Head.transform.eulerAngles.y,0);
            bedGarden.position=Input.Head.transform.position-new Vector3(0,0.68f,0);
        }
        protected override void TickWorld(float delta)
        {
            foreach(var cloud in clouds)
            {
                cloud.Position+=new Vector3(cloud.Direction.x,cloud.Direction.y,0)*cloudOptions.Speed*delta;
                PresentCloud(cloud);
                if(!PassedExitEdge(cloud))continue;
                // Recycle only well outside the resting view; no session event clears the stream.
                UnregisterTarget(cloud.Target);
                MoveToSourceEdge(cloud);
                var old=cloud.Target;var item=old.gameObject;
                foreach(Transform child in item.transform)if(child.name.StartsWith("Marked /"))Destroy(child.gameObject);
                old.Id=System.Guid.NewGuid().ToString("N");old.Marked=false;
                foreach(var collider in item.GetComponentsInChildren<Collider>())collider.enabled=true;
                cloud.Target=RegisterTarget(item,"PassingCloud",old.Index);
                ApplyCloudSettings(cloud);cloud.Generation++;
                PresentCloud(cloud);
            }
            Physics.SyncTransforms(); // Aim rays use the cloud positions and sizes presented this frame.
            UpdatePlayerScore();
        }
        protected override void GameSettingsChanged(bool initializing)
        {
            if(!sky)return;
            while(clouds.Count>cloudOptions.Count)
            {
                // Keep marked clouds when possible, and remove peripheral clouds before central ones.
                PassingCloud remove=null;
                foreach(var cloud in clouds)
                    if(remove==null || RemovalPriority(cloud)>RemovalPriority(remove))remove=cloud;
                UnregisterTarget(remove.Target);
                foreach(var collider in remove.Target.GetComponentsInChildren<Collider>())collider.enabled=false;
                Destroy(remove.Target.gameObject);clouds.Remove(remove);
            }
            while(clouds.Count<cloudOptions.Count)CreateCloud(false);
            foreach(var cloud in clouds)ApplyCloudSettings(cloud);
            UpdatePlayerScore();
        }
        float RemovalPriority(PassingCloud cloud)
        {
            return (cloud.Target.Marked?0:100)+Mathf.Abs(cloud.Position.x)/SkyHalfWidth+
                Mathf.Abs(cloud.Position.y)/SkyHalfHeight;
        }
        void ApplyCloudSettings(PassingCloud cloud)
        {
            var direction=DirectionFor(cloud.Target.Index);
            bool newVertical=direction.y!=0;
            bool changedAxis=cloud.Direction!=Vector2.zero && (cloud.Direction.y!=0)!=newVertical;
            cloud.Width=cloud.BaseWidth*cloudOptions.Size;
            cloud.Target.transform.localScale=Vector3.one*cloudOptions.Size;
            if(changedAxis || cloud.Direction==Vector2.zero && newVertical)FitPerpendicularPosition(cloud,newVertical);
            cloud.Direction=direction;
            if(!cloud.Target.Marked)
            {
                if(!ColorUtility.TryParseHtmlString(cloudOptions.Tint,out var tint))tint=new Color(0.96f,0.965f,0.91f);
                cloud.Target.Tint(tint);
            }
        }
        void FitPerpendicularPosition(PassingCloud cloud,bool vertical)
        {
            var viewport=Input.Head.WorldToViewportPoint(cloud.Target.transform.position);
            float coordinate=vertical?viewport.x:viewport.y;
            if(viewport.z>0 && coordinate>=0 && coordinate<=1)return;
            if(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(Input.Head),SkyArt.Bounds(cloud.Target.gameObject)))return;
            // Only off-screen clouds need a new lane when movement switches to the other axis.
            int axis=vertical?0:1;
            float projection=Mathf.Max(0.1f,Mathf.Abs(Input.Head.projectionMatrix[axis,axis]));
            float limit=Mathf.Min(vertical?SkyHalfWidth:SkyHalfHeight,cloud.Position.z/projection)*0.8f;
            float lane=Mathf.Lerp(-limit,limit,Mathf.Repeat(cloud.Target.Index*0.754877f+0.31f,1));
            if(vertical)cloud.Position.x=lane;else cloud.Position.y=lane;
            PresentCloud(cloud);
        }
        Vector2 DirectionFor(int index)
        {
            switch(cloudOptions.Direction)
            {
                case "FromLeft":return Vector2.right;
                case "FromRight":return Vector2.left;
                case "FromTop":return Vector2.down;
                case "FromBottom":return Vector2.up;
                default:return index%2==0?Vector2.right:Vector2.left;
            }
        }
        bool PassedExitEdge(PassingCloud cloud)
        {
            float horizontal=SkyHalfWidth+cloud.Width,vertical=SkyHalfHeight+cloud.Width;
            return cloud.Direction.x>0 && cloud.Position.x>horizontal ||
                cloud.Direction.x<0 && cloud.Position.x<-horizontal ||
                cloud.Direction.y>0 && cloud.Position.y>vertical ||
                cloud.Direction.y<0 && cloud.Position.y<-vertical;
        }
        void MoveToSourceEdge(PassingCloud cloud)
        {
            if(cloud.Direction.x!=0)cloud.Position.x=-cloud.Direction.x*(SkyHalfWidth+cloud.Width);
            else cloud.Position.y=-cloud.Direction.y*(SkyHalfHeight+cloud.Width);
        }
        void PresentCloud(PassingCloud cloud)
        {
            cloud.Target.transform.localPosition=cloud.Position+
                Vector3.up*Mathf.Sin(WorldTime*0.11f+cloud.Target.Index)*0.05f;
        }
        void CreatePlayerScore()
        {
            var panel=new GameObject("Cloudreach player score",typeof(RectTransform),typeof(Canvas));
            PlayerScorePanel=panel.transform;PlayerScorePanel.SetParent(Input.Head.transform,false);
            panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            PlayerScorePanel.localPosition=new Vector3(0.28f,-0.20f,1.05f);
            PlayerScorePanel.localScale=Vector3.one*0.001f;
            ((RectTransform)PlayerScorePanel).sizeDelta=new Vector2(280,72);
            var background=panel.AddComponent<Image>();background.color=new Color(0.94f,0.97f,0.95f,0.92f);background.raycastTarget=false;
            var label=new GameObject("Score",typeof(RectTransform),typeof(TextMeshProUGUI));
            label.transform.SetParent(PlayerScorePanel,false);
            var rect=(RectTransform)label.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            scoreText=label.GetComponent<TextMeshProUGUI>();scoreText.font=TMP_Settings.defaultFontAsset;
            scoreText.fontSize=28;scoreText.alignment=TextAlignmentOptions.Center;
            scoreText.color=new Color(0.13f,0.25f,0.24f);scoreText.raycastTarget=false;
            UpdatePlayerScore();
        }
        void UpdatePlayerScore()
        {
            if(!PlayerScorePanel)return;
            bool visible=cloudOptions.ShowPlayerScore && (IsPlaying || State==SkySessionState.Paused);
            PlayerScorePanel.gameObject.SetActive(visible);
            if(lastDisplayedScore!=Score){scoreText.text="Score: "+Score;lastDisplayedScore=Score;}
        }
        protected override void SessionStarted()
        {
            UpdatePlayerScore();
        }
        protected override void SessionEnded(string reason)
        {
            if(PlayerScorePanel)PlayerScorePanel.gameObject.SetActive(false);
        }
        protected override bool CanSelect(SkyTarget target,bool gaze)
        {
            return target.Kind=="PassingCloud";
        }
        protected override void SelectTarget(SkyTarget target,string method)
        {
            Award(target,10,method,new{CloudVariant=target.Index%5,MarkedWorldPosition=target.transform.position});
            // A marked cloud keeps drifting without blocking selection of clouds behind it.
            foreach(var collider in target.GetComponentsInChildren<Collider>())collider.enabled=false;
            target.Tint(new Color(0.60f,0.88f,0.73f));
            var mark=SkyArt.Primitive("Marked / warm gold star",PrimitiveType.Sphere,target.transform,new Vector3(0,0.28f,-0.12f),Vector3.one*0.075f,new Color(1,0.82f,0.35f));
            foreach(var collider in mark.GetComponentsInChildren<Collider>())collider.enabled=false;
            UpdatePlayerScore();
        }
        public override Dictionary<string,object> AdditionalSettings()=>new Dictionary<string,object>
        {
            {"CloudCount",CloudCount},{"CloudVariants",CloudModels?.Length??0},{"TreeVariants",TreeModels?.Length??0},
            {"CloudSpeedMetresPerSecond",cloudOptions.Speed},{"CloudSizeMultiplier",cloudOptions.Size},
            {"CloudTint",cloudOptions.Tint},{"CloudSourceDirection",cloudOptions.Direction},{"ShowPlayerScore",cloudOptions.ShowPlayerScore},
            {"SkyHalfWidthMetres",SkyHalfWidth},{"SkyHalfHeightMetres",SkyHalfHeight},{"AllCloudsSelectable",true},
            {"WorldRunsBeforeAndAfterSession",true},{"MarkedCloudsContinueMoving",true},{"PointsPerMark",10},{"UnmarkedDeparturesPenalty",0}
        };
    }
}
