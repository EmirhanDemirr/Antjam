using Antjam.Core;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// Toplanabilir kaynak: Ağaç (E basılı → odun, devrilir, yeniden büyür), Hurda (E → metal, kaybolur),
    /// Saz (E basılı → kumaş lifi, birkaç kullanımlık, yeniden büyür).
    /// </summary>
    public class Harvestable : Interactable
    {
        public enum Kind { Tree, Scrap, Reed }

        public Kind kind;
        public int yieldAmount = 3;
        public int uses = 1;
        public float regrowTime = 90f;
        [Tooltip("(Emir) Yerden alınan küçük parça (ör. checkpoint'teki kütük yığını): basılı tutma ve devrilme yok, anında alınır")]
        public bool pickup;

        int usesLeft;
        float regrowAt = -1f;
        bool gone;
        Vector3 baseScale;
        Quaternion baseRot;
        float fallT = -1f;
        Vector3 fallAxis;

        public Resource ResourceType => kind == Kind.Tree ? Resource.Wood : kind == Kind.Scrap ? Resource.Metal : Resource.Fabric;

        public override bool Available => !gone && fallT < 0f;
        public override float HoldTime => pickup ? 0f : kind == Kind.Tree ? 1.6f : kind == Kind.Reed ? 0.6f : 0f;
        // (Emir) sol tıkla gagalayarak da toplanır: PeckHarvest
        public override string Prompt => pickup && kind == Kind.Tree ? "[Sol tık] Gagala  ·  [E] Odunu al  (+Odun)"
                                       : kind == Kind.Tree ? "[Sol tık] Gagala  ·  [E basılı] Ağacı kes  (+Odun)"
                                       : kind == Kind.Scrap ? "[Sol tık] Gagala  ·  [E] Hurdayı al  (+Metal)"
                                       : "[Sol tık] Gagala  ·  [E basılı] Saz lifi çek  (+Kumaş)";

        void Start()
        {
            usesLeft = uses;
            baseScale = transform.localScale;
            baseRot = transform.rotation;
            if (radius <= 0f) radius = 2f;
        }

        public override void OnHold(float progress)
        {
            // Kesilirken sallanır
            float s = Mathf.Sin(Time.time * 40f) * 3f * progress;
            transform.rotation = baseRot * Quaternion.Euler(s, 0f, s * 0.5f);
        }

        public override void Interact(GameManager game)
        {
            transform.rotation = baseRot;
            int amount = yieldAmount;
            if (kind == Kind.Scrap && Random.value < 0.25f) amount++; // şanslı hurda
            Inventory.Instance?.Add(ResourceType, amount);
            game.OnHarvested(this, amount);

            usesLeft--;
            if (usesLeft > 0) return;

            if (kind == Kind.Tree && !pickup)
            {
                fallT = 0f; // devrilme animasyonu
                Vector3 away = transform.position - game.kiwi.transform.position;
                away.y = 0f;
                fallAxis = Vector3.Cross(Vector3.up, away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward);
            }
            else Hide();
        }

        void Hide()
        {
            gone = true;
            regrowAt = Time.time + regrowTime;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void Update()
        {
            if (fallT >= 0f)
            {
                fallT += Time.deltaTime;
                float k = Mathf.Clamp01(fallT / 1.1f);
                transform.rotation = Quaternion.AngleAxis(90f * k * k, fallAxis) * baseRot;
                if (fallT > 2.2f)
                {
                    fallT = -1f;
                    Hide();
                }
                return;
            }

            if (gone && Time.time >= regrowAt)
            {
                gone = false;
                usesLeft = uses;
                transform.rotation = baseRot;
                transform.localScale = baseScale * 0.05f;
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;
            }
            // Yeniden büyüme
            if (!gone && transform.localScale.x < baseScale.x * 0.999f)
                transform.localScale = Vector3.MoveTowards(transform.localScale, baseScale, Time.deltaTime * baseScale.x * 0.5f);
        }
    }
}
