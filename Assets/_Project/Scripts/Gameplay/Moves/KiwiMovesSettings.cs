using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// Tuning of the flight moves (dive, pull-up, sonic burst, falcon strike, near miss, combo, wind rings).
    /// One asset, Resources/KiwiMovesSettings; without it the defaults below apply. Every mechanic has a switch.
    /// </summary>
    public sealed class KiwiMovesSettings : ScriptableObject
    {
        public const string ResourcesName = "KiwiMovesSettings";

        [Header("Dalış (Shift ile kanat kapalı, aşağı doğru)")]
        public bool diveEnabled = true;
        [Tooltip("Dik dalışta eklenen ivme (m/s²). Dalış ne kadar dikse o kadar etkili.")]
        public float diveAccel = 11f;
        [Tooltip("Sonic eşiğine yaklaştıkça dalış ivmesine eklenen oran (0,8 = tam dolumda %80 daha güçlü). Son %10'un sürünmemesi için.")]
        public float diveChargeBoost = 0.8f;
        [Tooltip("Ağır kanat daha hızlı dalar: en hafif ve en ağır kanatta ivme çarpanı.")]
        public float diveLightFactor = 0.85f, diveHeavyFactor = 1.3f;

        [Header("Pull-up (dalıştan Shift'i bırakıp çıkış)")]
        public bool zoomEnabled = true;
        [Tooltip("En az bu kadar (m) alçalan dalıştan sonra geri verilir.")]
        public float zoomMinDrop = 10f;
        [Tooltip("Dalışın başladığı yüksekliğin üstüne çıkarılan pay: sabit (m) + alçalınan her metre için oran.")]
        public float zoomBonus = 4f, zoomBonusPerDrop = 0.1f;
        [Tooltip("Geri verme penceresi (sn): bu sürede burnu kaldırıp yüksekliğe çevirmek oyuncuya kalır.")]
        public float zoomSeconds = 10f;
        [Tooltip("İtkinin doğrudan yukarı verilen kısmı (0 = tamamı uçuş yönünde, 1 = tamamı yukarı).")]
        [Range(0f, 1f)] public float zoomLift = 0.55f;
        [Tooltip("Uygulanabilecek en büyük itki (m/s²) ve hedef yüksekliğe varıldığında kalması istenen hız (m/s).")]
        public float zoomMaxAccel = 18f, zoomArriveSpeed = 10f;

        [Header("Sonic burst")]
        public bool sonicEnabled = true;
        [Tooltip("Gerilimin başladığı, patlamanın olduğu ve yeniden kurulmak için altına düşülmesi gereken bağıl hava hızı (m/s).")]
        public float sonicChargeFromSpeed = 26f, sonicSpeed = 38f, sonicRearmSpeed = 24f;
        [Tooltip("Şok dalgasının enkazı parçaladığı yarıçap (m).")]
        public float sonicRadius = 20f;
        [Tooltip("Patlamayla gelen ek hız (m/s).")]
        public float sonicSurge = 6f;
        [Tooltip("Patlamadan sonra kanat açıkken de strike yapılabilen süre (sn).")]
        public float sonicStrikeWindow = 2.5f;

        [Header("Falcon strike (dalışta enkaza vurmak)")]
        public bool strikeEnabled = true;
        public float strikeMinSpeed = 20f;
        [Tooltip("Vuruşun tuttuğu mesafe payı (m).")]
        public float strikeReach = 2f;
        [Tooltip("Hedef seçme: nişanın üstündeki enkaz SOL TIK ile kilitlenir; kilitliyken dalış ona doğru çekilir. Tıklamadan kilit olmaz.")]
        public bool targetAssist = true;
        [Tooltip("Kilitlenme menzili (m). Bir parçanın 'nişanın üstünde' sayılması için nişandan en fazla sapma (derece).")]
        public float targetRange = 75f, targetLockAngle = 9f;
        [Tooltip("Dalışta işaretlenen (kilitlenmeyen) parçalar için uçuş ya da nişan yönünden en fazla sapma (derece).")]
        public float targetShowAngle = 45f;
        [Tooltip("Kilitli hedefe doğru uçuşun saniyede çevrildiği açı (derece). 0 = yalnızca işaretle.")]
        public float strikeHoming = 45f;
        [Tooltip("Rakip (PLAYER 1) SOL TIK ile kilitlenebilir: kilitliyken fare nişanı onu takip eder, bir tık daha bırakır. Menzil (m).")]
        public float rivalLockRange = 140f;
        [Tooltip("Rakibi seçmek için izin verilen sapma, enkaz için olanın kaç katı (küçük ve hareketli bir hedef).")]
        public float rivalPickFactor = 1.6f;
        [Tooltip("Kilitliyken nişanın rakibe ne kadar sıkı yapıştığı (1/sn). Fare yine de nişanı biraz oynatabilir.")]
        public float rivalAimSharpness = 8f;
        [Tooltip("Sonic dolumu en az bu orandayken yapılan vuruş patlamayı da tetikler (1 = kapalı).")]
        [Range(0f, 1f)] public float sonicOnStrikeCharge = 0.6f;
        [Tooltip("Vuruştan sonra aşağı hızın yukarı çevrilen oranı ve eklenen yukarı hız (m/s).")]
        public float strikeBounce = 0.6f, strikeLift = 5f;
        [Tooltip("Parçalanan enkazın geri gelme süresi (sn).")]
        public float debrisRespawnSeconds = 12f;

        [Header("Near miss (engelin yanından hızlı geçmek)")]
        public bool nearMissEnabled = true;
        public float nearMissMinSpeed = 18f, nearMissDistance = 3.2f;
        [Tooltip("Ödül: ileri doğru ek hız (m/s).")]
        public float nearMissBoost = 1.5f;

        [Header("Combo")]
        public bool comboEnabled = true;
        [Tooltip("Yeni bir hareket gelmezse combo bu kadar saniyede biter.")]
        public float comboSeconds = 5f;
        [Tooltip("Combo sürerken ileri itki: adım başına ivme (m/s²) ve sayılan en yüksek adım.")]
        public float comboThrustPerStep = 0.5f;
        public int comboThrustMaxSteps = 8;

        [Header("Rüzgâr halkaları")]
        public bool ringsEnabled = true;
        public int ringCount = 9;
        [Tooltip("İlk ve son halkanın yüksekliği ve halka sayısı 220 m derinlikte bir çukur içindir; çukur derinleşirse oranla artar.")]
        public float ringFirstHeight = 38f, ringLastHeight = 196f, ringRadius = 3.6f;
        [Tooltip("Halkanın eksenine doğru verilen hız (m/s) ve mevcut hızın eksene çevrilen oranı.")]
        public float ringBoost = 11f, ringRedirect = 0.5f;
        public float ringCooldown = 3f;

        [Header("Fareyle nişan (F2 ile oyunda değişir)")]
        [Tooltip("İlk açılışta fareyle nişan açık mı. Oyuncu F2 ile değiştirir, seçimi hatırlanır.")]
        public bool mouseAimDefault = true;
        [Tooltip("Nişan ile burun arasındaki açı bu kadar olunca tam yatış / tam burun hareketi verilir (derece).")]
        public float aimFullBankAngle = 30f, aimFullPitchAngle = 12f;
        [Tooltip("Açık: burun, kanadın tutunmayı kaybedeceği kadar yukarı çekilmez.")]
        public bool aimStallAssist = true;
        [Tooltip("Burnun sertçe yukarı çekilebilmesi için gereken hız, kanadın en iyi süzülme hızının katı olarak: bu katta başlar, ikincisinde tamdır.")]
        public float aimPullFromSpeed = 1.0f, aimPullFullSpeed = 1.6f;
        [Tooltip("Nişan, uçuş yönünün en fazla bu kadar yanına götürülebilir (derece).")]
        public float aimMaxLead = 110f;

        [Header("İtki (fare modunda W, klavye modunda Q): nişana doğru kanat çırparak hızlanma")]
        public bool thrustEnabled = true;
        [Tooltip("Nişan yönünde ivme (m/s²) ve çırparak ulaşılabilen en yüksek hız (m/s). Daha hızlısı için dalış gerekir.")]
        public float thrustAccel = 10f, thrustMaxSpeed = 26f;
        [Tooltip("Çırparken ağırlığın taşınan oranı (0..1). Düşükse yukarı nişanda tırmanamaz.")]
        [Range(0f, 1f)] public float thrustCarry = 0.75f;
        [Tooltip("Kanat çırpma aralığı (sn): görüntü ve ses.")]
        public float thrustBeatSeconds = 0.3f;

        [Header("Enerji (itki bununla çalışır)")]
        [Tooltip("Düz itkide saniyede harcanan enerji (1 = tam depo). 0 = sınırsız.")]
        public float energyDrain = 0.16f;
        [Tooltip("Dik yukarı itkide harcamanın kaç kat arttığı (ek olarak).")]
        public float energyClimbCost = 1.5f;
        [Tooltip("İtki yokken saniyede dolan enerji; yükselen havada bunun kaç katı.")]
        public float energyRecharge = 0.1f, energyUpdraftFactor = 2.5f;
        [Tooltip("Her hareketin (strike, near miss, halka, sonic burst, pull-up) doldurduğu enerji.")]
        public float energyPerMove = 0.3f;
        [Tooltip("Enerji bitince itkinin yeniden çalışması için dolması gereken oran.")]
        public float energyRestart = 0.2f;
        [Tooltip("Enerji tamamen bitince bu süre hiç dolmaz, çubuk kırmızı yanar (sn). (Emir)")]
        public float exhaustedLockSeconds = 3f;

        [Header("Fren ve süzülme (fare modunda S ya da sağ tık)")]
        public bool hoverEnabled = true;
        [Tooltip("Frenin yavaşlattığı hız (m/s) ve fren ivmesi (m/s²).")]
        public float hoverSpeed = 9f, hoverBrake = 24f;
        [Tooltip("Süzülürken havaya göre batış hızı (m/s). Yükselen hava bundan güçlüyse kiwi yükselir.")]
        public float hoverSink = 1.5f;
        [Tooltip("Batışı durdurmak için uygulanabilecek en büyük ivme (m/s²).")]
        public float hoverLift = 30f;
        [Tooltip("Süzülürken saniyede harcanan enerji (0 = sınırsız) ve enerji bitince batış hızı (m/s).")]
        public float hoverDrain = 0.05f, hoverSinkEmpty = 4.5f;

        [Header("Skor")]
        public bool scoreEnabled = true;
        public int pointsNearMiss = 100, pointsPullUp = 100, pointsRing = 200, pointsStrike = 300, pointsSonicBurst = 500, pointsShockwave = 150;
        [Tooltip("Puan combo adımıyla çarpılır; en fazla bu kadar.")]
        public int maxMultiplier = 10;
        [Tooltip("Kazanılan her metre yükseklik için puan (her metre bir kez sayılır).")]
        public int pointsPerMetre = 10;
        [Tooltip("Bu süreden (sn) kısa bitirilirse aradaki her saniye için puan.")]
        public float parSeconds = 360f;
        public int pointsPerSecondUnderPar = 20;
        [Tooltip("Madalya eşikleri (toplam puan). Oynanarak ayarlanmalı.")]
        public int bronzeScore = 4000, silverScore = 10000, goldScore = 20000;

        [Header("Ghost rival (en hızlı koşu 'PLAYER 1' olarak yanında uçar)")]
        public bool ghostEnabled = true;

        [Header("Öğretici (ilk uçuşta, adım adım; Tab ile geçilir)")]
        public bool tutorialEnabled = true;
        [Tooltip("Her yeni adımda zaman kısa bir an yavaşlar (okumak için).")]
        public bool tutorialSlowMo = true;
        [Tooltip("Yavaş çekimin hızı (1 = normal) ve süresi (gerçek saniye).")]
        [Range(0.1f, 1f)] public float tutorialSlowScale = 0.35f;
        public float tutorialSlowSeconds = 1.6f;
        [Tooltip("Dalış adımı için çıkılması gereken yükseklik (m, çukurun dibinden).")]
        public float tutorialDiveHeight = 95f;

        [Header("His")]
        public bool hitStop = true;
        [Tooltip("Hız çizgileri, kanat izleri ve sonic'e yaklaşırken biriken sarı enerji.")]
        public bool speedLines = true;
        [Tooltip("Çarpışma efekti: toz, kıvılcım, halka, parlama, kamera vuruşu.")]
        public bool impactFx = true;
        [Tooltip("Çarpışma efektinin başladığı ve en güçlü olduğu çarpma hızı (m/s).")]
        public float impactFxMinSpeed = 4f, impactFxFullSpeed = 28f;
        public bool hud = true;

        static KiwiMovesSettings s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; }

        public static KiwiMovesSettings Get()
        {
            if (s_instance != null) return s_instance;
            s_instance = Resources.Load<KiwiMovesSettings>(ResourcesName);
            if (s_instance == null)
            {
                s_instance = CreateInstance<KiwiMovesSettings>();
                s_instance.name = ResourcesName + " (defaults)";
            }
            return s_instance;
        }
    }
}
