using UnityEditor;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Kiwi (ya da kemiklerinden biri) seçiliyken Scene görünümünde iskeleti çizer:
    /// kemikler arası çizgiler + tıklanabilir yuvarlak tutamaçlar. Tıklayınca o kemik seçilir,
    /// sonra Unity'nin döndürme aracıyla (E) döndürülür. Seçili kemik kırmızı.
    /// </summary>
    [InitializeOnLoad]
    static class BoneHandles
    {
        static BoneHandles() { SceneView.duringSceneGui += Draw; }

        static Transform FindArmature(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
            {
                if (p.name == "Armature") return p;
                var a = p.Find("Birdie/Armature") ?? p.Find("Armature");
                if (a != null) return a;
            }
            return null;
        }

        static void Draw(SceneView view)
        {
            var sel = Selection.activeTransform;
            if (sel == null) return;
            var arm = FindArmature(sel);
            if (arm == null) return;
            DrawBone(arm, sel);
        }

        static void DrawBone(Transform t, Transform selected)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (!c.name.StartsWith("Bone_")) continue;
                if (t.name.StartsWith("Bone_"))
                {
                    Handles.color = new Color(0.2f, 1f, 0.3f, 0.9f);
                    Handles.DrawLine(t.position, c.position, 3f);
                }
                DrawBone(c, selected);
            }
            if (!t.name.StartsWith("Bone_")) return;

            bool isSel = t == selected;
            float size = HandleUtility.GetHandleSize(t.position) * (isSel ? 0.09f : 0.07f);
            Handles.color = isSel ? new Color(1f, 0.2f, 0.15f) : new Color(0.2f, 1f, 0.3f);
            if (Handles.Button(t.position, Quaternion.identity, size, size * 1.2f, Handles.SphereHandleCap))
            {
                Selection.activeTransform = t;
                if (Tools.current != Tool.Move && Tools.current != Tool.Rotate) Tools.current = Tool.Rotate;
            }
            if (isSel || HandleUtility.DistanceToCircle(t.position, size) < 1f)
                Handles.Label(t.position + Vector3.up * size * 1.6f, t.name.Replace("Bone_", ""));
        }
    }
}
