using System.Collections.Generic;
using UnityEngine;

namespace SkySuite
{
    public static class SkyArt
    {
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        public static Material Material(Color color)
        {
            if(materials.TryGetValue(color,out var cached) && cached)return cached;
            var material=new Material(Shader.Find("Standard")); material.color=color;
            material.SetFloat("_Glossiness",0.12f); materials[color]=material; return material;
        }
        public static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color, bool collider=false)
        {
            var item=GameObject.CreatePrimitive(type);item.name=name;item.transform.SetParent(parent,false);
            item.transform.localPosition=position;item.transform.localScale=scale;
            item.GetComponent<Renderer>().sharedMaterial=Material(color);
            if(!collider)RemoveColliders(item);
            return item;
        }
        public static GameObject Instantiate(GameObject model,Transform parent,Vector3 localPosition,float width)
        {
            var root=new GameObject(model?model.name:"Soft cloud");root.transform.SetParent(parent,false);
            if(model)
            {
                var visual=Object.Instantiate(model,root.transform,false);visual.name="Visual";
                // Keep the FBX axis conversion instead of resetting the imported root rotation.
                var bounds=LocalBounds(root);float factor=width/Mathf.Max(0.001f,bounds.size.x);
                visual.transform.localPosition-=bounds.center;
                root.transform.localScale=Vector3.one*factor;
                // Bake normalization into the child so gameplay may animate the root's scale.
                visual.transform.localPosition*=factor;visual.transform.localScale*=factor;root.transform.localScale=Vector3.one;
            }
            else
            {
                Primitive("Cloud puff",PrimitiveType.Sphere,root.transform,Vector3.zero,new Vector3(width,width*0.45f,width*0.55f),new Color(0.96f,0.96f,0.91f));
                Primitive("Cloud puff",PrimitiveType.Sphere,root.transform,new Vector3(-width*0.23f,0,0),new Vector3(width*0.58f,width*0.38f,width*0.46f),new Color(0.96f,0.96f,0.91f));
            }
            root.transform.localPosition=localPosition;RemoveColliders(root);return root;
        }
        /// <summary>Use visible mesh surfaces so empty space between cloud lobes cannot intercept a ray.</summary>
        public static void AddVisualHitboxes(GameObject root)
        {
            foreach(var mesh in root.GetComponentsInChildren<MeshFilter>())
            {
                if(!mesh.sharedMesh || !mesh.GetComponent<Renderer>())continue;
                var hitbox=mesh.gameObject.AddComponent<MeshCollider>();
                hitbox.sharedMesh=mesh.sharedMesh;
                hitbox.convex=false;
            }
        }
        public static void RemoveColliders(GameObject root)
        {foreach(var collider in root.GetComponentsInChildren<Collider>()){collider.enabled=false;Object.Destroy(collider);}}
        public static Bounds Bounds(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return new Bounds(root.transform.position,Vector3.one);
            Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);return bounds;
        }
        public static Bounds LocalBounds(GameObject root)
        {
            var result=new Bounds();bool first=true;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>())
            {
                var bounds=renderer.localBounds;
                for(int i=0;i<8;i++)
                {
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var point=root.transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if(first){result=new Bounds(point,Vector3.zero);first=false;}else result.Encapsulate(point);
                }
            }
            return result;
        }
    }
}
