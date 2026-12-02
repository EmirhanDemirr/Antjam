using System.Collections;
using UnityEngine;

namespace Antjam.UI
{
    /// <summary>
    /// (Emirhan) Oyun bitince simsiyah ekranda yalnızca stüdyo logosu (Resources/Antjam/UI/studio_logo).
    /// Her şeyin üstünde çizilir; yavaşça belirir, bir süre durur, söner. 1 sn sonra bir tuşla geçilebilir.
    /// Kullanım: yield return StudioLogo.Play();
    /// </summary>
    public class StudioLogo : MonoBehaviour
    {
        const float FadeIn = 0.9f, Hold = 3f, FadeOut = 0.8f, SkipAfter = 1f;

        Texture2D logo;
        float alpha;
        float pop;

        public static IEnumerator Play()
        {
            var go = new GameObject("StudioLogo");
            var s = go.AddComponent<StudioLogo>();
            s.logo = Resources.Load<Texture2D>("Antjam/UI/studio_logo");
            yield return s.Run();
            Destroy(go);
        }

        IEnumerator Run()
        {
            if (logo == null) yield break;
            float t = 0f;
            bool skip = false;
            while (t < FadeIn + Hold)
            {
                t += Time.unscaledDeltaTime;
                alpha = Mathf.SmoothStep(0f, 1f, t / FadeIn);
                pop = t;
                if (t > SkipAfter && Input.anyKeyDown) { skip = true; break; }
                yield return null;
            }
            float from = alpha;
            float o = 0f;
            float dur = skip ? 0.35f : FadeOut;
            while (o < dur)
            {
                o += Time.unscaledDeltaTime;
                pop += Time.unscaledDeltaTime;
                alpha = from * (1f - Mathf.SmoothStep(0f, 1f, o / dur));
                yield return null;
            }
            alpha = 0f;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = -2000;   // skor, HUD, her şeyin üstünde
            var m = GUI.matrix; var c = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            if (logo != null && alpha > 0f)
            {
                // orijinal en-boy (715x999): içe aktarma 2'nin kuvvetine ölçeklese de bozulmasın
                const float aspect = 715f / 999f;
                float h = Screen.height * 0.62f * (1f + 0.03f * Mathf.Clamp01(pop / (FadeIn + Hold)));
                float w = h * aspect;
                var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(r, logo, ScaleMode.StretchToFill, true);
            }
            GUI.color = c; GUI.matrix = m;
        }
    }
}
