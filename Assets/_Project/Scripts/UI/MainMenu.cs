using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.UI
{
    /// <summary>
    /// Ana menü: kiwi girdabın içinde sonsuz düşüşte. Yeşil sarmal çizgiler ve enkaz yukarı akar.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public Transform kiwi;
        public WingRig kiwiWings;
        public Material debrisMaterial;
        public string gameScene = "Main";
        public string gameTitle = "KIWI";
        public string gameSubtitle = "Kendi kanatlarını tasarla, rüzgârı arkana al.";

        Transform[] debris;
        float t;

        void Start()
        {
            Time.timeScale = 1f;
            if (kiwiWings != null)
            {
                kiwiWings.Build(WingDesign.Default());
                kiwiWings.SetBroken(true);
            }

            debris = new Transform[14];
            for (int i = 0; i < debris.Length; i++)
            {
                var go = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(Random.Range(0.2f, 0.9f), Random.Range(0.1f, 0.4f), Random.Range(0.2f, 0.9f));
                go.transform.position = RandomDebrisPos(Random.Range(-15f, 15f));
                go.transform.rotation = Random.rotation;
                if (debrisMaterial != null) go.GetComponent<Renderer>().sharedMaterial = debrisMaterial;
                debris[i] = go.transform;
            }
        }

        static Vector3 RandomDebrisPos(float y)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(2.5f, 9f);
            return new Vector3(c.x, y, c.y + 2f);
        }

        void Update()
        {
            t += Time.deltaTime;
            if (kiwi != null)
            {
                kiwi.rotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 25f + 20f, t * 35f, Mathf.Sin(t * 1.1f) * 30f);
                kiwi.position = new Vector3(Mathf.Sin(t * 0.5f) * 0.3f, Mathf.Sin(t * 0.8f) * 0.2f, 0f);
            }
            if (kiwiWings != null) kiwiWings.UpdatePose(0f, 0.9f, Time.deltaTime);

            for (int i = 0; i < debris.Length; i++)
            {
                var d = debris[i];
                d.position += Vector3.up * (14f + i % 4 * 2f) * Time.deltaTime;
                d.Rotate(new Vector3(40, 70, 20) * Time.deltaTime);
                if (d.position.y > 15f) d.position = RandomDebrisPos(-15f);
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Play();
        }

        void Play() { SceneManager.LoadScene(gameScene); }

        void OnGUI()
        {
            UIKit.Begin();
            var title = new GUIStyle(UIKit.Huge) { fontSize = 150, alignment = TextAnchor.MiddleLeft };
            UIKit.Shadowed(new Rect(120, 180, 1000, 180), gameTitle, title);
            var sub = new GUIStyle(UIKit.Label) { fontSize = 32, fontStyle = FontStyle.Italic };
            UIKit.Shadowed(new Rect(128, 350, 900, 60), gameSubtitle, sub);

            if (GUI.Button(new Rect(128, 480, 380, 80), "OYNA", UIKit.Button)) Play();
            if (GUI.Button(new Rect(128, 580, 380, 70), "ÇIKIŞ", UIKit.Button)) Application.Quit();

            GUI.Label(new Rect(128, 900, 1000, 120),
                "Yerde: W/A/S/D · Space zıpla · E tezgâh\nHavada: S/W burun · A/D yatış · Space çırp · Shift dalış",
                UIKit.Small);
        }
    }
}
