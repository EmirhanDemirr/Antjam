using System;
using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>
    /// Oyuncunun tasarladığı TEK kanat (diğeri aynalanır) + materyal oranları.
    /// Koordinatlar metre: x = gövdeden dışarı (açıklık), y = ileri (kiriş yönü).
    /// Kök noktaları sabittir, kontrol noktalarını oyuncu sürükler.
    /// </summary>
    [Serializable]
    public class WingDesign
    {
        public static readonly Vector2 RootFront = new Vector2(0f, 0.16f);
        public static readonly Vector2 RootBack = new Vector2(0f, -0.16f);

        public const float MaxSpan = 1.7f;   // tek kanat
        public const float MaxChord = 0.65f; // ±y
        public const float MinArea = 0.04f;

        [Tooltip("Ön kenardan uca, oradan arka kenara doğru sıralı kontrol noktaları.")]
        public Vector2[] points;
        [Range(0, 1)] public float wood = 0.4f;
        [Range(0, 1)] public float metal = 0.2f;
        [Range(0, 1)] public float fabric = 0.4f;

        // ---- Görünüm (Emir): boya ızgarası ve yazı, bkz. WingPaint
        [Tooltip("WingPaint.GW × GH hücre; 0 = boyasız, 1.. = WingPaint.Colors renk kodu")]
        public byte[] paint;
        public string text = "";
        public byte textColor = 2;
        [Tooltip("Yazının merkezi, ızgaraya göre 0..1")]
        public Vector2 textPos = new Vector2(0.45f, 0.5f);
        [Range(1, 3)] public int textSize = 1;
        public bool textOutline = true;

        public Vector2[] GetPolygon()
        {
            var poly = new Vector2[points.Length + 2];
            poly[0] = RootFront;
            for (int i = 0; i < points.Length; i++) poly[i + 1] = points[i];
            poly[poly.Length - 1] = RootBack;
            return poly;
        }

        public bool IsValid(out string reason)
        {
            var poly = GetPolygon();
            if (!PolygonUtil.IsSimple(poly)) { reason = "Kanat kenarları kesişiyor"; return false; }
            if (PolygonUtil.Area(poly) < MinArea) { reason = "Kanat çok küçük"; return false; }
            reason = null;
            return true;
        }

        public void NormalizeMaterials()
        {
            float s = wood + metal + fabric;
            if (s <= 0.0001f) { wood = metal = fabric = 1f / 3f; return; }
            wood /= s; metal /= s; fabric /= s;
        }

        public WingDesign Clone()
        {
            return new WingDesign
            {
                points = (Vector2[])points.Clone(), wood = wood, metal = metal, fabric = fabric,
                paint = paint != null ? (byte[])paint.Clone() : null,
                text = text, textColor = textColor, textPos = textPos, textSize = textSize, textOutline = textOutline,
            };
        }

        public Color BlendedColor()
        {
            return WingMaterials.Wood * wood + WingMaterials.Metal * metal + WingMaterials.Fabric * fabric;
        }

        public WingStats Compute(float bodyMass) => WingStats.Compute(this, bodyMass);

        /// <summary>m² başına malzeme birimi (iki kanadın toplam alanı üzerinden)</summary>
        public const float UnitsPerSquareMeter = 6f;

        /// <summary>Bu kanadı yapmanın maliyeti: alan × materyal oranı. Oranı %5'in altındaki materyal bedava.</summary>
        public void Cost(out int wood, out int metal, out int fabric)
        {
            float area = PolygonUtil.Area(GetPolygon()) * 2f;
            int Units(float frac) => frac < 0.05f ? 0 : Mathf.Max(1, Mathf.CeilToInt(area * frac * UnitsPerSquareMeter));
            wood = Units(this.wood);
            metal = Units(this.metal);
            fabric = Units(this.fabric);
        }

        // ---------------- Hazır şablonlar ----------------
        public static WingDesign Default() => new WingDesign
        {
            points = new[] { new Vector2(0.35f, 0.24f), new Vector2(0.75f, 0.22f), new Vector2(1.05f, 0.1f),
                             new Vector2(1.0f, -0.08f), new Vector2(0.65f, -0.22f), new Vector2(0.3f, -0.26f) },
            wood = 0.4f, metal = 0.2f, fabric = 0.4f,
        };

        public static WingDesign Glider() => new WingDesign
        {
            points = new[] { new Vector2(0.45f, 0.16f), new Vector2(1.0f, 0.12f), new Vector2(1.6f, 0.05f),
                             new Vector2(1.6f, -0.04f), new Vector2(1.0f, -0.1f), new Vector2(0.45f, -0.16f) },
            wood = 0.55f, metal = 0.05f, fabric = 0.4f,
        };

        public static WingDesign Broad() => new WingDesign
        {
            points = new[] { new Vector2(0.3f, 0.45f), new Vector2(0.7f, 0.5f), new Vector2(1.0f, 0.3f),
                             new Vector2(1.0f, -0.3f), new Vector2(0.7f, -0.5f), new Vector2(0.3f, -0.45f) },
            wood = 0.25f, metal = 0.05f, fabric = 0.7f,
        };

        public static WingDesign Armored() => new WingDesign
        {
            points = new[] { new Vector2(0.25f, 0.22f), new Vector2(0.55f, 0.24f), new Vector2(0.8f, 0.12f),
                             new Vector2(0.8f, -0.1f), new Vector2(0.55f, -0.24f), new Vector2(0.25f, -0.24f) },
            wood = 0.2f, metal = 0.7f, fabric = 0.1f,
        };
    }

    public static class WingMaterials
    {
        // Siyah-beyaz sanat yönü: materyaller tonla ayrılır (odun koyu, metal orta-parlak, kumaş açık)
        public static readonly Color Wood = new Color(0.32f, 0.32f, 0.32f);
        public static readonly Color Metal = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color Fabric = new Color(0.9f, 0.9f, 0.9f);

        // kg/m² — kanat yüzeyinin birim alan kütlesi
        public const float WoodDensity = 1.8f, MetalDensity = 5.0f, FabricDensity = 0.45f;
        // Dayanıklılık katkısı (HP)
        public const float WoodHP = 70f, MetalHP = 170f, FabricHP = 15f, BaseHP = 30f;
        // Parazit sürükleme katkısı (kumaş çırpınır, metal pürüzsüz)
        public const float WoodCd0 = 0.012f, MetalCd0 = 0.004f, FabricCd0 = 0.03f, BaseCd0 = 0.018f;

        // ---- Terazi dengesi (Emir): her malzemenin güçlü ve zayıf yanı. Karışımda oranlarla harmanlanır. Odun = 1 (dengeli)
        //                          Odun   Metal  Kumaş
        // İtki ivmesi (W/Q)        1.0    1.5    0.7    metal hızlı ivmelenir, kumaş yavaş
        // İtkide en yüksek hız     1.0    1.15   0.9
        // Enerji harcaması         1.0    1.7    0.6    metal çabuk yorar, kumaş idareli
        // Enerji dolumu            1.0    0.7    1.4
        // Süzülürken alçalma (S)   1.0    2.0    0.45   kumaş havada asılı kalır, metal düşer
        // Dönüş çevikliği          1.0    0.8    1.2
        // Kayada sersemleme süresi 1.0    0.4    1.5    metal sarsılmaz, kumaş savrulur
        // Kayayı kırma hızı        1.0    0.75   1.25   metal kayaları daha kolay kırar
        public static readonly Vector3 ThrustMul = new Vector3(1f, 1.5f, 0.7f);
        public static readonly Vector3 TopSpeedMul = new Vector3(1f, 1.15f, 0.9f);
        public static readonly Vector3 DrainMul = new Vector3(1f, 1.7f, 0.6f);
        public static readonly Vector3 RechargeMul = new Vector3(1f, 0.7f, 1.4f);
        public static readonly Vector3 HoverSinkMul = new Vector3(1f, 2f, 0.45f);
        public static readonly Vector3 AgilityMul = new Vector3(1f, 0.8f, 1.2f);
        public static readonly Vector3 StunMul = new Vector3(1f, 0.4f, 1.5f);
        public static readonly Vector3 BreakMul = new Vector3(1f, 0.75f, 1.25f);

        /// <summary>Oranlarla harmanlanmış çarpan (x odun, y metal, z kumaş).</summary>
        public static float Blend(Vector3 m, WingDesign d) => d.wood * m.x + d.metal * m.y + d.fabric * m.z;
    }

    /// <summary>Geometriden ve materyalden türetilen fiziksel değerler + UI için 0..1 statlar.</summary>
    public struct WingStats
    {
        public const float AirDensity = 1.225f;
        public const float BodyWidth = 0.52f; // kanat kökleri arası mesafe
        public const float Oswald = 0.8f;

        // Fiziksel
        public float oneWingArea, area, span, aspectRatio;
        public float wingMass, totalMass, maxHP;
        public float cd0, clAlpha, clMax, cl0, liftToDragMax, bestGlideSpeed, flapImpulse;

        // UI (0..1)
        public float lift, speed, durability, agility, weight, glide;

        // Malzeme dengesi çarpanları (Emir); kanatsızken 0 olur, kullanırken WingStats.M() ile 1'e düşür
        public float thrustMul, topSpeedMul, drainMul, rechargeMul, hoverSinkMul, agilityMul, stunMul, breakMul;
        // Malzeme dengesi UI (0..1)
        public float accel01, stamina01, float01, toughness01;

        /// <summary>Çarpan tanımsızsa (kanat yok) 1.</summary>
        public static float M(float v) => v > 0f ? v : 1f;

        public static WingStats Compute(WingDesign d, float bodyMass)
        {
            var s = new WingStats();
            var poly = d.GetPolygon();
            s.oneWingArea = PolygonUtil.Area(poly);
            s.area = s.oneWingArea * 2f;
            float maxX = 0f;
            foreach (var p in poly) maxX = Mathf.Max(maxX, p.x);
            s.span = maxX * 2f + BodyWidth;
            s.aspectRatio = s.span * s.span / Mathf.Max(0.01f, s.area);

            float areal = d.wood * WingMaterials.WoodDensity + d.metal * WingMaterials.MetalDensity + d.fabric * WingMaterials.FabricDensity;
            s.wingMass = s.area * areal + 0.1f;
            s.totalMass = bodyMass + s.wingMass;

            float structural = 1f / (1f + Mathf.Max(0f, s.aspectRatio - 5f) * 0.12f); // uzun ince kanat kırılgan
            s.maxHP = (WingMaterials.BaseHP + d.wood * WingMaterials.WoodHP + d.metal * WingMaterials.MetalHP + d.fabric * WingMaterials.FabricHP) * structural;

            s.cd0 = WingMaterials.BaseCd0 + d.wood * WingMaterials.WoodCd0 + d.metal * WingMaterials.MetalCd0 + d.fabric * WingMaterials.FabricCd0;
            s.clAlpha = 2f * Mathf.PI * s.aspectRatio / (s.aspectRatio + 2f); // sonlu kanat eğimi (1/rad)
            s.cl0 = 0.2f + d.fabric * 0.15f;                                  // kumaş kamburluk verir
            s.clMax = 1.1f + d.fabric * 0.35f + d.wood * 0.1f;

            s.liftToDragMax = 0.5f * Mathf.Sqrt(Mathf.PI * Oswald * s.aspectRatio / s.cd0);
            float clOpt = Mathf.Sqrt(s.cd0 * Mathf.PI * Oswald * s.aspectRatio);
            s.bestGlideSpeed = Mathf.Sqrt(2f * s.totalMass * 9.81f / (AirDensity * Mathf.Max(0.01f, s.area) * Mathf.Max(0.1f, clOpt)));
            s.flapImpulse = 14f * Mathf.Sqrt(s.area / 0.9f) * (1f - d.metal * 0.25f);

            // UI normalizasyonu (playtest ile ayarlanacak)
            s.lift = Mathf.Clamp01(s.area * s.clMax / s.totalMass / 0.55f);
            s.speed = Mathf.Clamp01(s.bestGlideSpeed / 20f);
            s.durability = Mathf.Clamp01(s.maxHP / 200f);
            s.agility = Mathf.Clamp01(2.2f / (Mathf.Sqrt(s.totalMass) * s.span));
            s.weight = Mathf.Clamp01(s.totalMass / 8f);
            s.glide = Mathf.Clamp01(s.liftToDragMax / 18f);

            // Malzeme dengesi (oranların toplamı 1 varsayılır)
            float sum = Mathf.Max(0.0001f, d.wood + d.metal + d.fabric);
            var n = new WingDesign { wood = d.wood / sum, metal = d.metal / sum, fabric = d.fabric / sum };
            s.thrustMul = WingMaterials.Blend(WingMaterials.ThrustMul, n);
            s.topSpeedMul = WingMaterials.Blend(WingMaterials.TopSpeedMul, n);
            s.drainMul = WingMaterials.Blend(WingMaterials.DrainMul, n);
            s.rechargeMul = WingMaterials.Blend(WingMaterials.RechargeMul, n);
            s.hoverSinkMul = WingMaterials.Blend(WingMaterials.HoverSinkMul, n);
            s.agilityMul = WingMaterials.Blend(WingMaterials.AgilityMul, n);
            s.stunMul = WingMaterials.Blend(WingMaterials.StunMul, n);
            s.breakMul = WingMaterials.Blend(WingMaterials.BreakMul, n);
            s.accel01 = Mathf.InverseLerp(0.7f, 1.5f, s.thrustMul);
            s.stamina01 = Mathf.InverseLerp(0.7f / 1.7f, 1.4f / 0.6f, s.rechargeMul / s.drainMul);
            s.float01 = Mathf.InverseLerp(2f, 0.45f, s.hoverSinkMul);
            s.toughness01 = Mathf.InverseLerp(1.5f, 0.4f, s.stunMul);
            return s;
        }

        /// <summary>Hücum açısına (rad) göre kaldırma katsayısı, basit stall modeli ile.</summary>
        public float LiftCoefficient(float aoa, float stallAngleRad, out bool stalled)
        {
            float abs = Mathf.Abs(aoa);
            if (abs > Mathf.PI * 0.5f) { stalled = true; return Mathf.Sign(aoa) * 0.2f; } // geriye uçuş
            stalled = abs > stallAngleRad;
            if (!stalled) return Mathf.Clamp(cl0 + clAlpha * aoa, -clMax * 0.8f, clMax);
            // stall sonrası: kaldırma düşer
            float post = clMax * Mathf.Pow(stallAngleRad / abs, 0.8f);
            return Mathf.Sign(aoa) * post;
        }

        public float DragCoefficient(float cl, float aoa)
        {
            float induced = cl * cl / (Mathf.PI * Oswald * Mathf.Max(0.5f, aspectRatio));
            float sa = Mathf.Sin(aoa);
            return cd0 + induced + 1.1f * sa * sa; // son terim: yüksek açıda düz plaka direnci
        }
    }
}
