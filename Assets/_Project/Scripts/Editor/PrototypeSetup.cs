using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using Antjam.Wind;
using Antjam.Wings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Prototip sahnelerini, prefab'ları ve materyalleri sıfırdan kurar.
    /// DİKKAT: MainMenu.unity ve Main.unity'yi ÜZERİNE YAZAR. Sahneler elle düzenlenmeye başladıktan sonra çalıştırmayın.
    /// Menü: Antjam → Rebuild Prototype (overwrites scenes)
    /// </summary>
    public static class PrototypeSetup
    {
        const string Root = "Assets/_Project";
        const string MatDir = Root + "/Art/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";

        [MenuItem("Antjam/Rebuild Prototype (overwrites scenes)")]
        public static void RebuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Prototipi yeniden kur", "MainMenu ve Main sahneleri silinip yeniden üretilecek. Emin misin?", "Evet", "Vazgeç")) return;
            Run();
        }

        public static void Run()
        {
            var mats = new Mats();
            var kiwiVisual = BuildKiwiVisualPrefab(mats);
            var kiwi = BuildKiwiPrefab(kiwiVisual, mats);
            var bench = BuildWorkbenchPrefab(mats);
            var ledge = BuildLedgePrefab(mats);
            BuildMenuScene(kiwiVisual, mats);
            BuildGameScene(kiwi, kiwiVisual, bench, ledge, mats);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneDir + "/MainMenu.unity", true),
                new EditorBuildSettingsScene(SceneDir + "/Main.unity", true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[Antjam] Prototype rebuilt");
        }

        // ------------------------------------------------------------------ Materyaller
        class Mats
        {
            public Material kiwiBody, beak, eye, leg, wing, rock, floor, water, platform, wood, metal, fabric, debris, swirl, windParticle, tree;

            public Mats()
            {
                kiwiBody = Std("KiwiBody", new Color(0.78f, 0.07f, 0.06f), 0f, 0.1f); // sanat yönü: tek renkli öğe
                beak = Std("KiwiBeak", new Color(0.88f, 0.78f, 0.58f), 0f, 0.3f);
                eye = Std("KiwiEye", new Color(0.03f, 0.03f, 0.03f), 0f, 0.9f);
                leg = Std("KiwiLeg", new Color(0.82f, 0.66f, 0.45f), 0f, 0.2f);
                wing = Std("Wing", Color.white, 0f, 0.3f);
                rock = Std("Rock", new Color(0.36f, 0.33f, 0.3f), 0f, 0.08f);
                floor = Std("Floor", new Color(0.3f, 0.33f, 0.22f), 0f, 0.05f);
                platform = Std("Platform", new Color(0.46f, 0.41f, 0.34f), 0f, 0.1f);
                wood = Std("Wood", new Color(0.5f, 0.33f, 0.18f), 0f, 0.15f);
                metal = Std("Metal", new Color(0.55f, 0.57f, 0.6f), 0.8f, 0.55f);
                fabric = Std("Fabric", new Color(0.86f, 0.8f, 0.64f), 0f, 0.05f);
                debris = Std("Debris", new Color(0.42f, 0.26f, 0.15f), 0.5f, 0.25f);
                tree = Std("Tree", new Color(0.22f, 0.35f, 0.18f), 0f, 0.05f);
                water = Water();
                swirl = Unlit("Swirl");
                windParticle = Unlit("WindParticle");
            }

            static Material Std(string name, Color c, float metallic, float gloss)
            {
                var m = LoadOrCreate(name, Shader.Find("Standard"));
                m.color = c;
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Glossiness", gloss);
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material Unlit(string name)
            {
                var m = LoadOrCreate(name, Shader.Find("Sprites/Default"));
                m.color = Color.white;
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material Water()
            {
                var m = LoadOrCreate("Water", Shader.Find("Standard"));
                m.color = new Color(0.11f, 0.11f, 0.11f, 0.85f); // saydamlar renk filtresinden geçmez, gri olmalı
                m.SetFloat("_Mode", 3f); // Transparent
                m.SetFloat("_Glossiness", 0.6f);
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material LoadOrCreate(string name, Shader shader)
            {
                string path = $"{MatDir}/M_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(shader);
                    AssetDatabase.CreateAsset(m, path);
                }
                else m.shader = shader;
                return m;
            }
        }

        // ------------------------------------------------------------------ Prefab'lar
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject BuildKiwiVisualPrefab(Mats m)
        {
            var root = new GameObject("KiwiVisual");
            Prim(PrimitiveType.Sphere, "Body", root.transform, Vector3.zero, new Vector3(0.62f, 0.55f, 0.72f), m.kiwiBody);
            Prim(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0, 0.2f, 0.34f), Vector3.one * 0.3f, m.kiwiBody);
            Prim(PrimitiveType.Cylinder, "Beak", root.transform, new Vector3(0, 0.14f, 0.69f), new Vector3(0.04f, 0.22f, 0.04f), m.beak, new Vector3(100, 0, 0));
            Prim(PrimitiveType.Sphere, "Eye_L", root.transform, new Vector3(-0.085f, 0.25f, 0.45f), Vector3.one * 0.05f, m.eye);
            Prim(PrimitiveType.Sphere, "Eye_R", root.transform, new Vector3(0.085f, 0.25f, 0.45f), Vector3.one * 0.05f, m.eye);
            Prim(PrimitiveType.Cylinder, "Leg_L", root.transform, new Vector3(-0.1f, -0.28f, 0.02f), new Vector3(0.035f, 0.1f, 0.035f), m.leg);
            Prim(PrimitiveType.Cylinder, "Leg_R", root.transform, new Vector3(0.1f, -0.28f, 0.02f), new Vector3(0.035f, 0.1f, 0.035f), m.leg);
            Prim(PrimitiveType.Cube, "Foot_L", root.transform, new Vector3(-0.1f, -0.37f, 0.07f), new Vector3(0.09f, 0.02f, 0.14f), m.leg);
            Prim(PrimitiveType.Cube, "Foot_R", root.transform, new Vector3(0.1f, -0.37f, 0.07f), new Vector3(0.09f, 0.02f, 0.14f), m.leg);
            // Mekanik kanat bağlantısı (sırt çantası)
            Prim(PrimitiveType.Cube, "Harness", root.transform, new Vector3(0, 0.2f, -0.02f), new Vector3(0.5f, 0.08f, 0.22f), m.metal);

            new GameObject("WingPivot_R").transform.SetParent(root.transform, false);
            root.transform.Find("WingPivot_R").localPosition = new Vector3(0.26f, 0.16f, 0.0f);
            new GameObject("WingPivot_L").transform.SetParent(root.transform, false);
            root.transform.Find("WingPivot_L").localPosition = new Vector3(-0.26f, 0.16f, 0.0f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/KiwiVisual.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildKiwiPrefab(GameObject visualPrefab, Mats m)
        {
            var root = new GameObject("Kiwi");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, root.transform);
            visual.name = "Visual";

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 2.2f;
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.36f;

            var rig = root.AddComponent<WingRig>();
            rig.rightPivot = visual.transform.Find("WingPivot_R");
            rig.leftPivot = visual.transform.Find("WingPivot_L");
            rig.wingMaterial = m.wing;

            var ctrl = root.AddComponent<KiwiController>();
            ctrl.wingRig = rig;

            SetLayerRecursive(root, 2); // Ignore Raycast: kendi sphere cast'lerimize takılmasın
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Kiwi.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildWorkbenchPrefab(Mats m)
        {
            var root = new GameObject("Workbench");
            var t = root.transform;
            Prim(PrimitiveType.Cube, "Top", t, new Vector3(0, 0.9f, 0), new Vector3(1.9f, 0.12f, 0.95f), m.wood, default, true);
            Prim(PrimitiveType.Cube, "Leg1", t, new Vector3(-0.85f, 0.42f, -0.38f), new Vector3(0.12f, 0.84f, 0.12f), m.wood, default, true);
            Prim(PrimitiveType.Cube, "Leg2", t, new Vector3(0.85f, 0.42f, -0.38f), new Vector3(0.12f, 0.84f, 0.12f), m.wood, default, true);
            Prim(PrimitiveType.Cube, "Leg3", t, new Vector3(-0.85f, 0.42f, 0.38f), new Vector3(0.12f, 0.84f, 0.12f), m.wood, default, true);
            Prim(PrimitiveType.Cube, "Leg4", t, new Vector3(0.85f, 0.42f, 0.38f), new Vector3(0.12f, 0.84f, 0.12f), m.wood, default, true);
            Prim(PrimitiveType.Cube, "Vise", t, new Vector3(0.65f, 1.05f, 0.25f), new Vector3(0.25f, 0.2f, 0.2f), m.metal);
            Prim(PrimitiveType.Cylinder, "FabricRoll", t, new Vector3(-0.45f, 1.05f, -0.15f), new Vector3(0.18f, 0.4f, 0.18f), m.fabric, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cube, "MetalSheet", t, new Vector3(0.1f, 0.98f, 0.1f), new Vector3(0.6f, 0.02f, 0.4f), m.metal, new Vector3(0, 15, 0));
            Prim(PrimitiveType.Cylinder, "Gear", t, new Vector3(0.3f, 0.99f, -0.25f), new Vector3(0.22f, 0.02f, 0.22f), m.metal);
            Prim(PrimitiveType.Cube, "Plank", t, new Vector3(-0.2f, 0.98f, 0.25f), new Vector3(0.9f, 0.04f, 0.12f), m.wood, new Vector3(0, -10, 0));
            // Fener: tezgâhı uzaktan fark ettirsin
            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(t, false);
            lampGo.transform.localPosition = new Vector3(0, 2.2f, 0.4f);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.78f, 0.45f);
            lamp.range = 9f;
            lamp.intensity = 2.2f;

            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(t, false);
            spawn.localPosition = new Vector3(0, 0.6f, 1.7f);
            spawn.localEulerAngles = new Vector3(0, 180, 0);

            var wb = root.AddComponent<Workbench>();
            wb.spawnPoint = spawn;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Workbench.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildLedgePrefab(Mats m)
        {
            var root = new GameObject("Ledge");
            var top = Prim(PrimitiveType.Cylinder, "Rock", root.transform, Vector3.zero, new Vector3(9f, 0.5f, 9f), m.platform);
            top.AddComponent<MeshCollider>().sharedMesh = top.GetComponent<MeshFilter>().sharedMesh;
            var under = Prim(PrimitiveType.Sphere, "Underside", root.transform, new Vector3(0, -1.2f, 0), new Vector3(8.5f, 2.6f, 8.5f), m.rock);
            under.AddComponent<SphereCollider>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Ledge.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ Sahneler
        static void BuildMenuScene(GameObject kiwiVisual, Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Color bg = new Color(0.1f, 0.13f, 0.11f);
            SetupAtmosphere(bg, 0.04f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.fieldOfView = 50f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(-2.2f, -0.6f, -6.5f);
            camGo.transform.LookAt(new Vector3(-2.2f, 0.2f, 0f));

            AddSun(new Vector3(40, -30, 0), 1.1f);

            var kiwi = (GameObject)PrefabUtility.InstantiatePrefab(kiwiVisual);
            kiwi.transform.position = Vector3.zero;
            var rig = kiwi.AddComponent<WingRig>();
            rig.rightPivot = kiwi.transform.Find("WingPivot_R");
            rig.leftPivot = kiwi.transform.Find("WingPivot_L");
            rig.wingMaterial = m.wing;

            var swirlGo = new GameObject("SwirlLines");
            var swirl = swirlGo.AddComponent<VortexSwirlLines>();
            swirl.material = m.swirl;
            swirl.lineCount = 16;
            swirl.minRadius = 1.6f;
            swirl.maxRadius = 6f;
            swirl.height = 26f;
            swirl.angularSpeed = 150f;
            swirl.riseSpeed = 13f;
            swirl.trailTime = 0.55f;
            swirl.width = 0.28f;

            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            menu.kiwi = kiwi.transform;
            menu.kiwiWings = rig;
            menu.debrisMaterial = m.debris;

            EditorSceneManager.SaveScene(scene, SceneDir + "/MainMenu.unity");
        }

        static void BuildGameScene(GameObject kiwiPrefab, GameObject kiwiVisual, GameObject benchPrefab, GameObject ledgePrefab, Mats m)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Color fog = new Color(0.3f, 0.34f, 0.29f);
            SetupAtmosphere(fog, 0.0065f);
            AddSun(new Vector3(62, 35, 0), 1.25f);

            // Girdap
            var vortexGo = new GameObject("Vortex");
            var wind = vortexGo.AddComponent<WindField>();
            var swirlGo = new GameObject("VortexSwirlLines");
            swirlGo.transform.SetParent(vortexGo.transform, false);
            swirlGo.transform.localPosition = new Vector3(0, 115f, 0);
            var swirl = swirlGo.AddComponent<VortexSwirlLines>();
            swirl.material = m.swirl;
            swirl.lineCount = 26;
            swirl.minRadius = 10f;
            swirl.maxRadius = 42f;
            swirl.height = 230f;
            swirl.angularSpeed = 28f;
            swirl.riseSpeed = 5f;
            swirl.trailTime = 3.5f;
            swirl.width = 0.9f;
            swirl.lineColor = new Color(0.9f, 0.9f, 0.9f, 0.4f);

            // Çukur ve göl
            var pitGo = new GameObject("Pit");
            var pit = pitGo.AddComponent<PitGenerator>();
            pit.wallMaterial = m.rock;
            pit.floorMaterial = m.floor;
            wind.pitHeight = pit.height;

            var lakeGo = new GameObject("Lake");
            var lake = lakeGo.AddComponent<Lake>();
            lake.radius = pit.lakeRadius;
            lake.pit = pit;
            lake.waterMaterial = m.water;

            // Başlangıç tezgâhı (dipte, kıyıda)
            var benches = new System.Collections.Generic.List<Workbench>();
            float a0 = 200f * Mathf.Deg2Rad;
            float r0 = pit.lakeRadius + 10f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * r0, pit.FloorHeight(r0), Mathf.Sin(a0) * r0);
            benches.Add(PlaceBench(benchPrefab, p0, 0));

            // Duvar çıkıntıları: (yükseklik, açı, tezgâh var mı)
            var ledges = new (float h, float deg, bool bench)[]
            {
                (38f, 40f, false), (72f, 150f, true), (104f, 260f, false),
                (136f, 10f, false), (168f, 120f, true), (196f, 230f, false),
            };
            var ledgeParent = new GameObject("Ledges").transform;
            int order = 1;
            foreach (var l in ledges)
            {
                float a = l.deg * Mathf.Deg2Rad;
                float r = pit.WallRadius(a, l.h) - 3.5f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * r, l.h, Mathf.Sin(a) * r);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(ledgePrefab, ledgeParent);
                go.name = $"Ledge_{l.h:0}m";
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
                if (l.bench)
                {
                    Vector3 inward = -new Vector3(pos.x, 0, pos.z).normalized;
                    benches.Add(PlaceBench(benchPrefab, pos + Vector3.up * 0.5f - inward * 1.2f, order++));
                }
                else AddTree(go.transform, new Vector3(1.5f, 0.5f, 1f), m);
            }

            // Örnek WindVolume: delikli kayadan çıkan yükselen akım (level tasarımcıları için örnek)
            {
                float a = 260f * Mathf.Deg2Rad;
                float r = pit.WallRadius(a, 104f) - 10f;
                var vgo = new GameObject("WindVolume_Updraft_Example");
                vgo.transform.position = new Vector3(Mathf.Cos(a) * r, 120f, Mathf.Sin(a) * r);
                vgo.transform.rotation = Quaternion.Euler(-90, 0, 0);
                vgo.transform.localScale = new Vector3(8f, 8f, 34f);
                var wv = vgo.AddComponent<WindVolume>();
                wv.shape = WindVolume.Shape.Box;
                wv.strength = 6f;
            }

            // Dipte eğilmiş ağaçlar
            var trees = new GameObject("Trees").transform;
            for (int i = 0; i < 7; i++)
            {
                float a = (i * 51f + 15f) * Mathf.Deg2Rad;
                float r = pit.lakeRadius + 14f + (i % 3) * 3f;
                var anchor = new GameObject("Tree_" + i).transform;
                anchor.SetParent(trees, false);
                anchor.position = new Vector3(Mathf.Cos(a) * r, pit.FloorHeight(r), Mathf.Sin(a) * r);
                anchor.rotation = Quaternion.Euler(0, -i * 51f, 0);
                AddTree(anchor, Vector3.zero, m);
            }

            // Enkaz
            var debris = new GameObject("Debris").AddComponent<DebrisField>();
            debris.material = m.debris;

            // Kiwi
            var kiwiGo = (GameObject)PrefabUtility.InstantiatePrefab(kiwiPrefab);
            kiwiGo.transform.position = benches[0].SpawnPosition;
            var kiwi = kiwiGo.GetComponent<KiwiController>();

            // Rüzgâr partikülleri
            var wpGo = new GameObject("WindParticles");
            wpGo.AddComponent<ParticleSystem>();
            wpGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = m.windParticle;
            var wp = wpGo.AddComponent<WindParticles>();
            wp.follow = kiwiGo.transform;

            // Kamera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fog;
            cam.farClipPlane = 800f;
            camGo.AddComponent<AudioListener>();
            var rigCam = camGo.AddComponent<CameraRig>();
            rigCam.target = kiwi;
            var audio = camGo.AddComponent<WindAudio>();
            audio.kiwi = kiwi;
            camGo.transform.position = kiwiGo.transform.position + new Vector3(0, 2, -5);

            // Oyun yöneticisi + UI
            var gmGo = new GameObject("Game");
            var gm = gmGo.AddComponent<GameManager>();
            var hud = gmGo.AddComponent<GameHUD>();
            var designer = gmGo.AddComponent<WingDesignerUI>();
            gm.kiwi = kiwi;
            gm.cameraRig = rigCam;
            gm.designer = designer;
            gm.hud = hud;
            gm.startBench = benches[0];
            gm.player1VisualPrefab = kiwiVisual;
            gm.wingMaterial = m.wing;
            gm.exitHeight = pit.height - 6f;
            hud.game = gm;
            hud.kiwi = kiwi;
            hud.cam = cam;

            EditorSceneManager.SaveScene(scene, SceneDir + "/Main.unity");
        }

        static Workbench PlaceBench(GameObject prefab, Vector3 pos, int order)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = $"Workbench_{order}";
            go.transform.position = pos;
            Vector3 toCenter = -new Vector3(pos.x, 0, pos.z);
            go.transform.rotation = Quaternion.LookRotation(toCenter.normalized);
            var wb = go.GetComponent<Workbench>();
            wb.order = order;
            return wb;
        }

        static void AddTree(Transform parent, Vector3 localPos, Mats m)
        {
            var t = new GameObject("BentTree").transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            float lean = Random.Range(18f, 35f);
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0, 1.4f, 0.5f), new Vector3(0.25f, 1.5f, 0.25f), m.wood, new Vector3(lean, 0, 0), true);
            Prim(PrimitiveType.Sphere, "Canopy", t, new Vector3(0, 2.9f, 1.4f), new Vector3(2.2f, 1.4f, 2.6f), m.tree);
            trunk.GetComponent<Renderer>().sharedMaterial = m.wood;
        }

        static void SetupAtmosphere(Color fog, float density)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.55f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.32f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.12f, 0.1f);
            RenderSettings.skybox = null;
        }

        static void AddSun(Vector3 euler, float intensity)
        {
            var go = new GameObject("Sun");
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.9f, 0.75f);
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            go.transform.eulerAngles = euler;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }
    }
}
