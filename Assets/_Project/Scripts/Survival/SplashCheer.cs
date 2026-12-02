using System.Collections;
using System.Collections.Generic;
using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Survival
{
    /// <summary>
    /// Oyuncu göle düşünce kıyıdaki kiwiler tezahürat yapar: sırayla cıvıldayan kiwi sesleri, 🎉😂❤️ emojileri ve en yakındakilerin sevinç dansı.
    /// GameVoices'un "viyyy" karşılamasının üstüne biner. Oyun sahnesinde kendiliğinden kurulur.
    /// </summary>
    public class SplashCheer : MonoBehaviour
    {
        public float range = 45f;
        public int maxCheerers = 12, maxDancers = 5;
        public float cooldown = 6f;

        GameManager game;
        KiwiController kiwi;
        float nextFind, nextAllowed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }
        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();
        static void Install()
        {
            if (FindAnyObjectByType<GameManager>() == null || FindAnyObjectByType<SplashCheer>() != null) return;
            new GameObject("[Audio] SplashCheer").AddComponent<SplashCheer>();
        }

        void Update()
        {
            if (kiwi != null || Time.unscaledTime < nextFind) return;
            nextFind = Time.unscaledTime + 1f;
            if (game == null) game = FindAnyObjectByType<GameManager>();
            kiwi = game != null && game.kiwi != null ? game.kiwi : FindAnyObjectByType<KiwiController>();
            if (kiwi != null) kiwi.Splashed += OnSplash;
        }

        void OnDestroy() { if (kiwi != null) kiwi.Splashed -= OnSplash; }

        void OnSplash()
        {
            if (Time.time < nextAllowed) return;
            nextAllowed = Time.time + cooldown;
            StartCoroutine(Cheer(kiwi.transform.position));
        }

        IEnumerator Cheer(Vector3 at)
        {
            // izleyiciler: yerde/yüzen, menzildeki en yakın kiwiler
            var crowd = new List<(float d, KiwiNPC n)>();
            foreach (var n in FindObjectsByType<KiwiNPC>())
            {
                if (n == null || n.CurrentState == KiwiNPC.State.Falling || n.CurrentState == KiwiNPC.State.Flying) continue;
                float d = (n.Position - at).sqrMagnitude;
                if (d < range * range) crowd.Add((d, n));
            }
            if (crowd.Count == 0) yield break;
            crowd.Sort((a, b) => a.d.CompareTo(b.d));
            int count = Mathf.Min(maxCheerers, crowd.Count);

            yield return new WaitForSeconds(0.35f);       // sıçrama bir otursun, "viyyy" başlasın

            string[][] sets = { new[] { "party" }, new[] { "laugh" }, new[] { "heart" }, new[] { "party", "sparkle" }, new[] { "wave" }, new[] { "laugh", "party" } };
            var emotes = EmoteSystem.Instance;
            for (int i = 0; i < count; i++)
            {
                var n = crowd[i].n;
                if (n == null) continue;
                if (i < maxDancers) n.StartDance(2.2f);
                emotes?.ShowFor(n.transform, 1f, 2.6f, sets[Random.Range(0, sets.Length)]);
                FlightAudio.Talk(n.Position, Random.Range(0.75f, 1f), 0.07f);
                yield return new WaitForSeconds(Random.Range(0.06f, 0.18f));
            }
            // ikinci dalga: birkaç tezahürat daha
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < Mathf.Min(4, count); i++)
            {
                var n = crowd[Random.Range(0, count)].n;
                if (n != null) FlightAudio.Talk(n.Position, Random.Range(0.6f, 0.85f), 0.1f);
                yield return new WaitForSeconds(Random.Range(0.15f, 0.3f));
            }
        }
    }
}
