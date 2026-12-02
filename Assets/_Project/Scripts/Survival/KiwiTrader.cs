using Antjam.Core;
using Antjam.Level;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>Bir takas teklifi: "give" verirsin, "get" alırsın.</summary>
    public struct TradeOffer
    {
        public Resource give, get;
        public int giveAmount, getAmount;

        public static TradeOffer Random()
        {
            // Kiwi ekonomisi: metal kıt, odun bol, kumaş orta
            var options = new[]
            {
                new TradeOffer { give = Resource.Wood,   giveAmount = 3, get = Resource.Metal,  getAmount = 1 },
                new TradeOffer { give = Resource.Wood,   giveAmount = 2, get = Resource.Fabric, getAmount = 2 },
                new TradeOffer { give = Resource.Fabric, giveAmount = 3, get = Resource.Metal,  getAmount = 1 },
                new TradeOffer { give = Resource.Fabric, giveAmount = 2, get = Resource.Wood,   getAmount = 3 },
                new TradeOffer { give = Resource.Metal,  giveAmount = 1, get = Resource.Wood,   getAmount = 4 },
                new TradeOffer { give = Resource.Metal,  giveAmount = 1, get = Resource.Fabric, getAmount = 3 },
                new TradeOffer { give = Resource.Wood,   giveAmount = 1, get = Resource.Fabric, getAmount = 1 },
            };
            return options[UnityEngine.Random.Range(0, options.Length)];
        }

        public string Describe(float bonus = 1f)
        {
            return $"{giveAmount} {Inventory.Name(give)}  →  {Mathf.RoundToInt(getAmount * bonus)} {Inventory.Name(get)}";
        }
    }

    /// <summary>Yerdeki her kiwi takas yapabilir. Teklif rastgele; takastan sonra bir süre yeni teklif yok.</summary>
    public class KiwiTrader : Interactable
    {
        // (Emir) Kısa, hafif mağara adamı ama tatlı; her sözün üstünde emojileri
        static readonly (string text, string[] emo)[] Pitches =
        {
            ("Psst. Takas? Takas iyi.", new[] { "smile", "heart" }),
            ("Göl kenarında buldum. Bedava değil.", new[] { "drop", "laugh" }),
            ("Ben uçamadım. Malzeme kaldı. İster?", new[] { "sad", "wing" }),
            ("Taze odun! Az paslı metal!", new[] { "wood", "metal" }),
            ("Takas yap, sır söylerim. Şaka. Sır yok.", new[] { "surprised", "laugh" }),
        };
        static readonly (string text, string[] emo)[] Thanks =
        {
            ("Anlaştık!", new[] { "smile", "heart" }),
            ("İyi uç!", new[] { "wing" }),
            ("Bol rüzgâr!", new[] { "wind" }),
            ("Takas güzel.", new[] { "heart" }),
        };

        public static float PriceBonus = 1f; // rastgele olay: takas indirimi

        public TradeOffer Offer { get; private set; }
        public string Pitch { get; private set; }
        /// <summary>(Emir) Açılış sözünün ve son cevabın emojileri.</summary>
        public string[] PitchEmojis { get; private set; }
        public string[] ReplyEmojis { get; private set; }

        KiwiNPC npc;
        float cooldownUntil;

        void Awake()
        {
            npc = GetComponent<KiwiNPC>();
            radius = 2.2f;
            NewOffer();
        }

        void NewOffer()
        {
            Offer = TradeOffer.Random();
            var p = Pitches[Random.Range(0, Pitches.Length)];
            Pitch = p.text; PitchEmojis = p.emo;
        }

        public override bool Available =>
            Time.time >= cooldownUntil && npc != null &&
            (npc.CurrentState == KiwiNPC.State.Idle || npc.CurrentState == KiwiNPC.State.Walking);

        public override string Prompt => "[E]  Takas  ·  " + Offer.Describe(PriceBonus);

        public override void Interact(GameManager game) => game.OpenTrade(this);

        public bool TryTrade(out string reply)
        {
            var inv = Inventory.Instance;
            if (inv == null || inv.Get(Offer.give) < Offer.giveAmount)
            {
                reply = "Sende " + Inventory.Name(Offer.give).ToLower() + " az. Takas yok.";
                ReplyEmojis = new[] { "sad" };
                return false;
            }
            inv.Add(Offer.give, -Offer.giveAmount);
            inv.Add(Offer.get, Mathf.RoundToInt(Offer.getAmount * PriceBonus));
            var th = Thanks[Random.Range(0, Thanks.Length)];
            reply = th.text; ReplyEmojis = th.emo;
            cooldownUntil = Time.time + 45f;
            NewOffer();
            return true;
        }

        public void HoldStill(bool hold) { if (npc != null) npc.SetTalking(hold); }
    }
}
