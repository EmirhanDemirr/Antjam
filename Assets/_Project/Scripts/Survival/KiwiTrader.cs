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
        // (Emir) Her emojiye bir kelime: 2-3 kelimelik çok basit sözler
        static readonly (string text, string[] emo)[] Pitches =
        {
            ("Takas? Takas!", new[] { "smile", "question" }),
            ("Gölden buldum!", new[] { "drop", "laugh" }),
            ("Kanatsız kaldım.", new[] { "sad", "wing" }),
            ("Odun! Metal!", new[] { "wood", "metal" }),
            ("Sır yok!", new[] { "surprised", "laugh" }),
        };
        static readonly (string text, string[] emo)[] Thanks =
        {
            ("Anlaştık, dostum!", new[] { "smile", "heart" }),
            ("İyi uçuşlar!", new[] { "wing", "wind" }),
            ("Bol rüzgâr!", new[] { "wind", "sparkle" }),
            ("Takas güzel!", new[] { "heart", "music" }),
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
                reply = Inventory.Name(Offer.give) + " az.";
                ReplyEmojis = new[] { Offer.give == Resource.Wood ? "wood" : Offer.give == Resource.Metal ? "metal" : "fabric", "sad" };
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
