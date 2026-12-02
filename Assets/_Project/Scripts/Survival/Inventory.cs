using System;
using UnityEngine;

namespace Antjam.Survival
{
    public enum Resource { Wood, Metal, Fabric }

    /// <summary>Oyuncunun malzemeleri. Kanat yapmak bunları harcar; takasla el değiştirir.</summary>
    public class Inventory : MonoBehaviour
    {
        public static Inventory Instance { get; private set; }

        /// <summary>
        /// GELİŞTİRME: sınırsız malzeme. Açıkken her şey yapılabilir ve hiçbir şey harcanmaz.
        /// Oyunda F4 ile aç/kapa. Jam teslimi öncesi false yapın.
        /// </summary>
        // (Emir) Kapalı: malzemeler toplanıp kanat yaparken harcanıyor. Test için F4 ile hâlâ açılabilir.
        public static bool Unlimited = false;
        public const int UnlimitedAmount = 999;

        [SerializeField] int wood = 2, metal = 0, fabric = 2;

        /// <summary>(kaynak, değişim miktarı)</summary>
        public event Action<Resource, int> Changed;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4)) Unlimited = !Unlimited;
        }

        public int Get(Resource r) => Unlimited ? UnlimitedAmount : Stored(r);

        int Stored(Resource r) => r == Resource.Wood ? wood : r == Resource.Metal ? metal : fabric;

        public void Add(Resource r, int amount)
        {
            if (amount == 0) return;
            switch (r)
            {
                case Resource.Wood: wood = Mathf.Max(0, wood + amount); break;
                case Resource.Metal: metal = Mathf.Max(0, metal + amount); break;
                default: fabric = Mathf.Max(0, fabric + amount); break;
            }
            Changed?.Invoke(r, amount);
        }

        public bool Has(int w, int m, int f) => Unlimited || (wood >= w && metal >= m && fabric >= f);

        public bool TrySpend(int w, int m, int f)
        {
            if (!Has(w, m, f)) return false;
            if (Unlimited) return true; // geliştirme modunda harcama yok
            Add(Resource.Wood, -w);
            Add(Resource.Metal, -m);
            Add(Resource.Fabric, -f);
            return true;
        }

        public static string Name(Resource r) => r == Resource.Wood ? "Odun" : r == Resource.Metal ? "Metal" : "Kumaş";
    }
}
