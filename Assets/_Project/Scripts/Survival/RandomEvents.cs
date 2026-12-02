using System;
using System.Collections;
using Antjam.Level;
using Antjam.Wind;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>
    /// Oynanışı canlı tutan rastgele olaylar. Her 70–120 sn'de bir, aynısı arka arkaya gelmez.
    /// Yeni olay eklemek: Events dizisine bir satır.
    /// </summary>
    public class RandomEvents : MonoBehaviour
    {
        public Vector2 interval = new Vector2(70f, 120f);
        public float firstEventAfter = 45f;

        KiwiColony colony;
        ResourceField resources;
        Action<string, string> announce;
        float nextAt;
        int lastIndex = -1;
        bool running;

        struct GameEvent
        {
            public string title, subtitle;
            public Func<RandomEvents, IEnumerator> run;
        }

        static readonly GameEvent[] Events =
        {
            new GameEvent { title = "KİWİ YAĞMURU!", subtitle = "Gökyüzü kiwi yağdırıyor. Başını koru!", run = e => e.KiwiRain() },
            new GameEvent { title = "RÜZGÂR FIRTINASI", subtitle = "Akımlar güçlendi, türbülans arttı. Yükselmek için tam zamanı... ya da düşmek için.", run = e => e.WindStorm() },
            new GameEvent { title = "HURDA YAĞMURU", subtitle = "Yukarıdan metal düşüyor! Çabuk topla.", run = e => e.ScrapRain() },
            new GameEvent { title = "KİWİ DANS PARTİSİ", subtitle = "Bütün çukur dans ediyor. Neden? Kimse bilmiyor.", run = e => e.Dance() },
            new GameEvent { title = "TAKAS GÜNÜ", subtitle = "Kiwiler cömert: takaslarda iki kat mal!", run = e => e.Bargain() },
            new GameEvent { title = "RÜZGÂR DİNDİ", subtitle = "Akımlar zayıfladı. Yerde iş yapmak için iyi bir an.", run = e => e.Calm() },
        };

        const int DanceIndex = 3;   // Events içindeki "KİWİ DANS PARTİSİ"

        public static RandomEvents Create(KiwiColony colony, ResourceField resources, Action<string, string> announce)
        {
            var go = new GameObject("RandomEvents");
            var e = go.AddComponent<RandomEvents>();
            e.colony = colony;
            e.resources = resources;
            e.announce = announce;
            return e;
        }

        void Start() { nextAt = Time.time + firstEventAfter; }

        void Update()
        {
            // F3: kiwi dans partisi hemen, her zaman (başka bir olay sürse bile; olay sırasını bozmaz)
            if (Input.GetKeyDown(KeyCode.F3))
            {
                var ev = Events[DanceIndex];
                announce?.Invoke(ev.title, ev.subtitle);
                if (colony != null) colony.DanceParty(10f);
                else Debug.LogWarning("[RandomEvents] F3: koloni yok, dans başlatılamadı.");
            }
            if (running || Time.time < nextAt) return;
            int i;
            do i = UnityEngine.Random.Range(0, Events.Length); while (i == lastIndex && Events.Length > 1);
            lastIndex = i;
            StartCoroutine(Run(Events[i]));
        }

        IEnumerator Run(GameEvent ev)
        {
            running = true;
            announce?.Invoke(ev.title, ev.subtitle);
            yield return ev.run(this);
            running = false;
            nextAt = Time.time + UnityEngine.Random.Range(interval.x, interval.y);
        }

        // ---------------------------------------------------------------- Olaylar
        IEnumerator KiwiRain()
        {
            if (colony != null) colony.Burst(UnityEngine.Random.Range(6, 11), 0.5f);
            yield return new WaitForSeconds(6f);
        }

        IEnumerator WindStorm()
        {
            var w = WindField.Instance;
            if (w == null) yield break;
            float up = w.maxUpdraft, turb = w.turbulenceStrength, tang = w.maxTangentialSpeed;
            w.maxUpdraft = up * 1.45f;
            w.turbulenceStrength = turb * 2.2f;
            w.maxTangentialSpeed = tang * 1.3f;
            yield return new WaitForSeconds(22f);
            w.maxUpdraft = up;
            w.turbulenceStrength = turb;
            w.maxTangentialSpeed = tang;
        }

        IEnumerator ScrapRain()
        {
            if (resources != null) resources.ScrapRain(UnityEngine.Random.Range(8, 14));
            yield return new WaitForSeconds(8f);
        }

        IEnumerator Dance()
        {
            if (colony != null) colony.DanceParty(10f);
            yield return new WaitForSeconds(11f);
        }

        IEnumerator Bargain()
        {
            KiwiTrader.PriceBonus = 2f;
            yield return new WaitForSeconds(45f);
            KiwiTrader.PriceBonus = 1f;
        }

        IEnumerator Calm()
        {
            var w = WindField.Instance;
            if (w == null) yield break;
            float up = w.maxUpdraft, turb = w.turbulenceStrength;
            w.maxUpdraft = up * 0.55f;
            w.turbulenceStrength = turb * 0.3f;
            yield return new WaitForSeconds(20f);
            w.maxUpdraft = up;
            w.turbulenceStrength = turb;
        }

        void OnDestroy() { KiwiTrader.PriceBonus = 1f; }
    }
}
