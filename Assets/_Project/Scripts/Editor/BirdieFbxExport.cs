using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Antjam.EditorTools
{
    /// <summary>
    /// İskeletli Birdie modelini (KiwiVisual içindeki Birdie: Body + Armature) FBX olarak dışa aktarır:
    /// Assets/_Project/Art/Models/Birdie/Birdie.fbx (mesh + kemikler + deri ağırlıkları + materyal/doku bağlantısı).
    /// FBX Exporter paketi (com.unity.formats.fbx) gerekir; derleme bağımlılığı olmasın diye yansıma ile çağrılır.
    /// </summary>
    public static class BirdieFbxExport
    {
        const string VisualPrefab = "Assets/_Project/Prefabs/KiwiVisual.prefab";
        const string OutPath = "Assets/_Project/Art/Models/Birdie/Birdie.fbx";
        const string Marker = "Temp/antjam_export_birdie_fbx";

        [MenuItem("Antjam/Birdie'yi FBX Olarak Dışa Aktar")]
        public static void Export()
        {
            var exporter = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.Formats.Fbx.Exporter.ModelExporter", false))
                .FirstOrDefault(t => t != null);
            if (exporter == null)
            {
                Debug.LogError("[BirdieFbx] FBX Exporter paketi yüklü değil (com.unity.formats.fbx).");
                return;
            }
            // Binary FBX (ASCII ~4 kat büyük): ExportObject(string, Object, ExportModelOptions) + ExportFormat.Binary
            var methods = exporter.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(m => m.Name == "ExportObject" && m.GetParameters().Length >= 2
                            && m.GetParameters()[0].ParameterType == typeof(string)
                            && m.GetParameters()[1].ParameterType == typeof(Object)).ToArray();
            var method = methods.FirstOrDefault(m => m.GetParameters().Length == 3) ?? methods.FirstOrDefault(m => m.GetParameters().Length == 2);
            if (method == null) { Debug.LogError("[BirdieFbx] ModelExporter.ExportObject bulunamadı."); return; }
            object options = null;
            if (method.GetParameters().Length == 3)
            {
                var optType = method.GetParameters()[2].ParameterType;
                options = Activator.CreateInstance(optType);
                var fmtProp = optType.GetProperty("ExportFormat");
                if (fmtProp != null && fmtProp.PropertyType.IsEnum)
                    fmtProp.SetValue(options, Enum.Parse(fmtProp.PropertyType, "Binary"));
                else Debug.LogWarning("[BirdieFbx] ExportFormat ayarı bulunamadı, varsayılan biçimle aktarılıyor.");
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefab);
            var src = prefab != null ? prefab.transform.Find("Birdie") : null;
            if (src == null) { Debug.LogError("[BirdieFbx] KiwiVisual içinde Birdie yok. Önce 'Yeni Kuş Modelini Kur' çalıştırın."); return; }

            // Geçici kopya: kök kimlik dönüşümde (model ölçeği 1, ayaklar y=0)
            var copy = Object.Instantiate(src.gameObject);
            copy.name = "Birdie";
            copy.hideFlags = HideFlags.DontSave;
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            copy.transform.localScale = Vector3.one;
            try
            {
                var args = method.GetParameters().Length == 3
                    ? new object[] { Path.GetFullPath(OutPath), copy, options }
                    : new object[] { Path.GetFullPath(OutPath), copy };
                var result = method.Invoke(null, args);
                AssetDatabase.ImportAsset(OutPath, ImportAssetOptions.ForceUpdate);
                var mi = AssetImporter.GetAtPath(OutPath) as ModelImporter;
                if (mi != null)
                {
                    mi.isReadable = true;
                    mi.animationType = ModelImporterAnimationType.Generic;
                    mi.SaveAndReimport();
                }
                Debug.Log("[BirdieFbx] Dışa aktarıldı: " + (result ?? OutPath));
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(OutPath));
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        /// <summary>Claude'un bıraktığı işaret dosyasını izler; belirince bir kez dışa aktarır.</summary>
        [InitializeOnLoadMethod]
        static void Watch()
        {
            double next = 0;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup < next) return;
                next = EditorApplication.timeSinceStartup + 1.0;
                if (!File.Exists(Marker) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                // Paket henüz kurulmadıysa bekle (kurulunca derleme sonrası tekrar yüklenir)
                if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("UnityEditor.Formats.Fbx.Exporter.ModelExporter", false) != null)) return;
                File.Delete(Marker);
                Export();
            };
        }
    }
}
