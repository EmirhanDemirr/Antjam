using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// E ile etkileşilen her şey (ağaç, hurda, saz, takas kiwisi). GameManager en yakını bulur, HUD istemi gösterir.
    /// HoldTime > 0 ise E basılı tutulur (ilerleme çubuğu), değilse tek basış.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        public float radius = 2f;

        public abstract bool Available { get; }
        public abstract string Prompt { get; }
        public virtual float HoldTime => 0f;
        /// <summary>Etkileşim noktası (oyuncu buraya göre ölçülür)</summary>
        public virtual Vector3 Point => transform.position;

        public abstract void Interact(Core.GameManager game);
        /// <summary>Basılı tutarken 0..1 ilerleme (sallanma vb. için)</summary>
        public virtual void OnHold(float progress) { }

        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        public static Interactable Nearest(Vector3 pos)
        {
            Interactable best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var it = All[i];
                if (!it.Available) continue;
                float d = (it.Point - pos).sqrMagnitude;
                if (d < it.radius * it.radius && d < bestD) { bestD = d; best = it; }
            }
            return best;
        }
    }
}
