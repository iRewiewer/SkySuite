using System;
using UnityEngine;

namespace SkySuite
{
    public sealed class SkyTarget : MonoBehaviour
    {
        public string Id = Guid.NewGuid().ToString("N"), Kind;
        public int Index;
        public bool Marked;
        public Transform Visual;
        Renderer[] surfaces;
        MaterialPropertyBlock block;
        public void Tint(Color color)
        {
            surfaces ??= GetComponentsInChildren<Renderer>(); block ??= new MaterialPropertyBlock();
            block.SetColor("_Color", color); block.SetColor("_BaseColor", color);
            foreach (var surface in surfaces) if(surface) surface.SetPropertyBlock(block);
        }
    }
}
