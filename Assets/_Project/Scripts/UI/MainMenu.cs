using Antjam.Core;
using Antjam.Wind;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.UI
{
    /// <summary>
    /// Ana menü: kiwi yandan, kadrajda büyük, ağaçlı bir yamaç boyunca aşağı süzülüyor.
    /// Yamaç sonsuz akar; alan derinliği ve hız çizgileri hareket hissi verir.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public Transform kiwi;
        public WingRig kiwiWings;
        public Material debrisMaterial;
        public string gameScene = "Main";
        public string gameTitle = "KIWI";
        public string gameSubtitle = "Kendi kanatlarını tasarla, rüzgârı arkana al.";

        [Header("Kadraj")]
        [Tooltip("Kiwinin ekrandaki yatay konumu (0 sol, 1 sağ)")]
        public float kiwiScreenX = 0.6f;
        public float kiwiScreenY = 0.48f;
        public float cameraDistance = 2.5f;
        public float fieldOfView = 40f;

        [Header("Yamaç")]
        public float slopeAngle = 24f;
        public float fallSpeed = 14f;
        public Color skyColor = new Color(0.82f, 0.84f, 0.86f);
        [Tooltip("Kütüphaneden ağaç prefab'ları. Boşsa ArtLibrary, o da boşsa basit çamlar.")]
        public GameObject[] treePrefabs;

        Camera cam;
        float t;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cam = Camera.main;

            // Eski girdap çizgileri bu kompozisyonda yok
            foreach (var s in FindObjectsByType<VortexSwirlLines>(FindObjectsInactive.Exclude)) s.gameObject.SetActive(false);

            if (cam != null)
            {
                cam.fieldOfView = fieldOfView;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = skyColor;
            }
            RenderSettings.fogColor = skyColor;
            RenderSettings.fogDensity = 0.012f;

            if (kiwi != null)
            {
                var look = KiwiLook.Apply(kiwi);
                if (look != null) look.flying = 1f;
            }
            if (kiwiWings != null) kiwiWings.SetVisible(false);

            var slope = new GameObject("SlopeBackground").AddComponent<MenuSlopeBackground>();
            slope.slopeAngle = slopeAngle;
            slope.speed = fallSpeed;
            slope.treePrefabs = treePrefabs;

            var fx = cam != null ? cam.GetComponent<StylePostFX>() : null;
            if (fx != null) { fx.focusTarget = kiwi; fx.focusRange = 3.5f; fx.maxBlur = 11f; }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            // Kiwi ekranın (kiwiScreenX, kiwiScreenY) noktasında kalsın, en-boy oranı değişse de
            float halfH = cameraDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * cam.aspect;
            float ox = (kiwiScreenX - 0.5f) * 2f * halfW;
            float oy = (kiwiScreenY - 0.5f) * 2f * halfH;
            cam.transform.position = new Vector3(-ox, -oy, -cameraDistance);
            cam.transform.rotation = Quaternion.identity;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (kiwi != null)
            {
                // Profilden: gaga sola-aşağı, yamaç eğimine paralel süzülüş + hafif salınım
                kiwi.rotation = Quaternion.Euler(0f, -90f, 0f)
                              * Quaternion.Euler(slopeAngle + Mathf.Sin(t * 1.3f) * 3f, 0f, Mathf.Sin(t * 0.9f) * 6f);
                kiwi.position = new Vector3(Mathf.Sin(t * 0.7f) * 0.04f, Mathf.Sin(t * 1.1f) * 0.06f, 0f);
            }

            if (SettingsMenu.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Play();
        }

        void Play() { SceneManager.LoadScene(gameScene); }

        void OnGUI()
        {
            UIKit.Begin();
            if (SettingsMenu.Draw()) return;
            var title = new GUIStyle(UIKit.Huge) { fontSize = 150, alignment = TextAnchor.MiddleLeft };
            UIKit.Shadowed(new Rect(110, 70, 1000, 180), gameTitle, title);
            var sub = new GUIStyle(UIKit.Label) { fontSize = 32, fontStyle = FontStyle.Italic };
            UIKit.Shadowed(new Rect(118, 235, 900, 60), gameSubtitle, sub);

            if (GUI.Button(new Rect(118, 800, 340, 76), "OYNA", UIKit.Button)) Play();
            if (GUI.Button(new Rect(478, 800, 300, 76), "AYARLAR", UIKit.Button)) SettingsMenu.Open();
            if (GUI.Button(new Rect(798, 800, 260, 76), "ÇIKIŞ", UIKit.Button)) Application.Quit();

            GUI.Label(new Rect(118, 900, 1200, 120),
                "Yerde: W/A/S/D · Space zıpla · E tezgâh · Fare: bak\nHavada: S/W burun · A/D yatış · Space çırp · Shift kanat kapat",
                UIKit.Small);
        }
    }
}
