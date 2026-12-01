# Uçuş hareketleri (KIWIND mekanikleri)

Oyunun döngüsü: **CRAFT → DIVE → STRIKE → ASCEND.** Uçuşun kendisi dövüş ve ilerleme mekaniği oluyor:
ne kadar iyi uçarsan o kadar hızlı yükselirsin.

Hepsi `Assets/_Project/Scripts/Gameplay/Moves/` içinde, ayrı dosyalarda. `KiwiMoves` oyun açılınca kendini
kiwi'ye ekler; yalnızca `KiwiController`'ın açık durumunu okur ve Rigidbody'sine kuvvet uygular.
**`KiwiController`, `Kiwi.prefab` ve `Main.unity` değişmedi.** Her mekaniğin açma/kapama anahtarı var.

Ayarlar: **Tools > Fatih > Mekanik Ayarları (aç)** (`Assets/_Project/Data/Resources/KiwiMovesSettings.asset`).

## Mekanikler

| Mekanik | Nasıl yapılır | Ne olur |
|---|---|---|
| **Dive** | Shift (kanat kapalı) + burun aşağı | Dalış ne kadar dikse o kadar hızlanır. Ağır kanat daha hızlı dalar. |
| **Pull-up** | Hızlıyken Shift'i bırak | Oyunun kendi "fırlama"sına ek kısa bir itki, kamera vuruşu; combo'ya sayılır. |
| **Sonic Burst** | Bağıl hava hızı 40 m/s'yi geçince | Şok halkası, ekran parlaması, an durması, +6 m/s. 26 m içindeki enkaz parçalanır. Yeniden kurulması için hız 26 m/s'nin altına düşmeli. |
| **Falcon Strike** | Dalışta (≥ 20 m/s) bir enkaz parçasına vur | Parça dağılır, kanat hasar almaz, aşağı hız yukarı çevrilir (%60 + 5 m/s). Kanat açıkken vurursan eskisi gibi çarparsın. Sonic burst'ten sonra 2,5 sn kanat açıkken de vurulabilir. |
| **Near Miss** | ≥ 18 m/s ile bir engelin 3,2 m yakınından geç | +1,5 m/s, combo. |
| **Wind Ring** | Halkanın içinden geç | Halkanın gösterdiği yöne (girdap yönünde ve yukarı) +11 m/s. 9 halka, yükselen hava halkası boyunca sarmal dizilir; oyun açılırken yerleştirilir. |
| **Combo** | Yukarıdakileri 5 sn içinde zincirle | Her adımda nota yükselir. 2. adımdan itibaren arkadan rüzgâr (adım başına 0,5 m/s², en fazla 8 adım). Sert çarpma, yere inme ya da süre dolunca biter. |

Ekranda: altta hız çubuğu ve sonic işareti, sağda combo sayacı ve süresi, ortada hareketin adı, hızlanınca hız çizgileri.

## Kontroller: fareyle nişan (F2 ile klavyeye geçilir)

Havadayken fare **nereye gitmek istediğini** gösterir; kiwi oraya kendi dönüş hızıyla yatıp yönelir.
Kanat tasarımı hâlâ belirleyici: çevik kanat nişana hızlı döner, ağır kanat yavaş.

| Tuş | İşlev |
|---|---|
| Fare | Nişan (ekrandaki köşeli işaret). Küçük nokta kiwi'nin gerçekte gittiği yönü gösterir |
| **W** (ya da sol tık) | **İtki:** kanat çırparak nişana doğru hızlan, yukarı da aşağı da. Enerji harcar |
| **S** (ya da sağ tık) | **Fren / süzülme:** kanatları aç, bir anda yavaşla, sonra çok yavaş batarak süzül |
| Shift | Kanatları kapat, dal |
| Space | Tek kanat çırpışı (oyunun kendi üç hakkı) |
| A / D | Nişanın üstüne ek yatış (isteğe bağlı) |
| **F2** | Fareyle nişan ↔ klavyeyle uçuş. Seçim hatırlanır |

Klavye modunda (F2) W/S eskisi gibi burun kontrolüdür; itki sol tık, fren sağ tıktır.

### İtki ve enerji

- İtki nişan yönünde 10 m/s² verir, ağırlığın bir kısmını da taşır; çırparak en fazla 26 m/s'ye çıkılır.
  Daha hızlısı (sonic burst) için hâlâ dalış gerekir.
- **Enerji:** düz itki depoyu yaklaşık 6 saniyede, dik tırmanış 2,5-3,5 saniyede bitirir. İtki yokken 10 saniyede
  dolar, yükselen havada 2,5 kat hızlı. Her hareket (strike, near miss, halka, sonic burst, pull-up) %30 doldurur.
  Yere inince tamamen dolar. Bitince itki, depo %20'ye dolana kadar çalışmaz.
- **Süzülme** aynı enerjiden yavaşça harcar (tam depo 20 saniye). Havaya göre 1,5 m/s batar; yükselen hava bundan
  güçlüyse kiwi yükselir. Enerji bitince yine frenler ama 4,5 m/s batar.

Ölçüm (otopilot, Dengeli kanat):

| Deneme | Sonuç |
|---|---|
| Düz itki, 3 sn | 12 → 18 m/s, +11 m, enerji %100 → %52 |
| 35° yukarı itki, depo bitene kadar | 3,3 sn, +35 m |
| Fren, 26 m/s'den | 0,45 sn'de 11 m/s'nin altı |
| Süzülme, yükselen hava halkasında, depo bitene kadar | 20 sn, +52 m; sonra batmaya başlar |

Bu ikisi oyunu belirgin biçimde kolaylaştırır: çukurdan artık yalnızca itki ve dinlenme döngüleriyle de çıkılabilir.
Fazla kolay gelirse `energyDrain`, `energyClimbCost` ve `hoverDrain` yükseltilir; `thrustEnabled` / `hoverEnabled` kapatır.

- Yerde, suda ve duvar koşusunda kontroller eskisi gibi (klavye); fareyle nişan yalnızca havada devreye girer.
- Oyunun ilk uçuştaki ipucu klavye kontrollerini sayıyor; fare modundayken hemen ardından yeni kontrollerin ipucu gösterilir.
- **Tutunma yardımı:** burun, kanadın tutunmayı kaybedeceği kadar yukarı çekilmez. Hızın varken sert çekebilirsin,
  yavaşken burun süzülme açısında tutulur: tırmanmak için hız harcaman gerekir. `aimStallAssist` ile kapatılır.
- İlk açılıştaki varsayılan: `KiwiMovesSettings` > `mouseAimDefault` (şu an açık).

**Nasıl bağlı (Emirhan için):** `KiwiController`'ı kendi dış girdi kapısından sürüyor (`UseExternalInput`,
`ExternalMove`, `ExternalTuck`, `ExternalFlap`), dosyası değişmedi. Kamera hâlâ `CameraRig`; bakışın nişanda kalması
için `CameraRig`'in dört **private** alanını adıyla yazıyor: `airYawOffset`, `airPitchOffset`, `smoothFwd` (okur),
`lastMouseTime`. Bu alanların adı değişirse fareyle nişan kendini kapatır, konsola bir kez uyarı yazar ve klavyeyle
uçuş çalışmaya devam eder. Kalıcı çözüm `CameraRig`'e küçük bir "dışarıdan nişan" kapısı eklemek olur.

Ölçüm (otopilot, Dengeli kanat): 70 derecelik dönüş 1,4 sn; dönüş boyunca kameranın baktığı yön nişandan en fazla
5 derece ayrıldı; 45 derece yukarı nişanda tutunma kaybı olmadı (en yüksek hücum açısı 9,6, eşik 16).
Aynı noktadan 5 sn'lik karşılaştırma, klavye eller serbest / fare ufka nişanlı: yükselen hava halkasında +17,5 m / +17,3 m;
çukurun karşısına geçerken +2,6 m / +10,2 m (tutunma kaybı olan kare sayısı 539 / 19).
Gerçek fareyle denenmedi: testte nişan koddan verildi.

## Görsel his (hepsi kodla üretilir, hazır asset yok)

| An | Ne görünür |
|---|---|
| Hızlanma | Kamera çevresinde hız çizgileri; 17 m/s'den sonra kanat uçlarından iz, dalışta gövdeden kalın iz. Kiwi'de Emir'in `WingTipTrails` bileşeni varsa kanat ucu izlerini o çizer, buradakiler kapanır (çift iz olmasın) |
| Sonic'e yaklaşma | İzler sarıya döner, kiwi'den geriye sarı kıvılcımlar akar, önünde daralıp parlayan sarı bir basınç halkası oluşur |
| Sonic burst | Üç sarı-beyaz şok halkası, her yöne kıvılcım yağmuru, sıcak renkli ekran parlaması, an durması, FOV vuruşu. Sonraki 2,5 sn kiwi sarı iz bırakır |
| Çarpışma (4 m/s'den itibaren) | Temas noktasında parlak çekirdek, yüzeyden fırlayan turuncu kıvılcımlar, yumuşak toz, yayılan halka, parlama, kamera sarsıntısı ve FOV vuruşu; orta şiddetten itibaren an durması. Şiddet çarpma hızıyla ölçeklenir (28 m/s'de tam) |
| Falcon strike | Enkaz parçaları ve sarı kıvılcımlar, sarı parlama |
| Rüzgâr halkası | Halka yönünde turkuaz kıvılcım ve genişleyen halka |
| İtki | Her kanat çırpışında geriye hava püskürmesi |

İki malzeme dosyası (`Data/Resources/MovesFxGlow.mat` parlayan, `MovesFxSoft.mat` toz) **Tools > Fatih > Mekanik Ayarları**
ile üretilir; yumuşak nokta dokusu malzemenin içine gömülüdür (resim dosyası yok). Eksik olurlarsa efektler düz
malzemeyle (köşeli) çalışmaya devam eder. Kapatmak için: `speedLines` (çizgiler, izler, sarı birikme), `impactFx`, `hitStop`.

## Ölçümler (otopilot, 1 Ara 2026, editörde)

Kapalı kanatla dik dalış, saniye saniye bağıl hava hızı (m/s):

| Şablon | Kütle | 1. sn | 2. sn | 3. sn | 3,5 sn'de | Sonic burst |
|---|---|---|---|---|---|---|
| Süzülücü | 3,4 kg | 18 | 31 | 37 | 38 | 3,5 sn'de yok |
| Dengeli | 3,9 kg | 18 | 29 | 38 | 47 | 3,1 sn |
| Geniş | 3,9 kg | 21 | 33 | 40 | 49 | 3,0 sn |
| Zırhlı | 4,8 kg | 27 | 39 | 51 | 55 | 2,0 sn |

Bu mekaniklerden önce dört şablon da 32-33 m/s'de tavana vuruyordu. Şimdi kanat seçimi dalışı belirliyor:
ağır kanat "falcon/tank", hafif kanat "swift".

Tek tek denenenler: halka (18 → 26 m/s, halkanın ekseni boyunca), strike (dikey hız −31 → +23 m/s, kanat
hasarı yok, parça 12 sn sonra geri gelir), sonic burst (yakındaki 2 parça dağıldı, combo 3 oldu, 2,5 sn sonra
yeniden kuruldu), combo süresi (5 sn), duraklatma ve yeniden doğma (combo ve zaman ölçeği sıfırlanıyor).

## Bilinenler

- Kulakla ve elle oynanarak dengelenmedi: sayılar otopilot ölçümüne göre seçildi. Klavyeyle oynayıp ayarlamak gerek.
- Çukur bu hızlar için dar: 46 m/s ile çukuru 2,6 saniyede geçersin. Dalıştan düz çıkınca duvara varılıyor,
  dönerek çıkmak gerekiyor. Level tasarımı için not.
- Pull-up'ta geri kazanılan yükseklik (30 m'lik dalıştan sonra, dönerek, yükselen havanın içinde): şablona göre
  %47-110. Benim itkim küçük (2-4 m/s); asıl belirleyen oyunun kendi fiziği ve yükselen hava.
  "Rüzgâr olmadan başladığı yüksekliği aşamaz" kuralını ayrıca ölçemedim.
- Enkaz parçalanınca gizlenir, yok edilmez (`DebrisField` parçayı taşımaya devam ediyor), 12 sn sonra geri gelir.
- Rakip kiwi yok: falcon strike şimdilik yalnızca enkaza. Çok oyunculu, ghost rival, storm surge, malzeme toplama,
  madalyalar yazılmadı.
- Halkaların yeri kodda hesaplanıyor. Level tasarımcısı elle yerleştirmek isterse `ringsEnabled` kapatılır ve
  `WindRing` bir prefab'a alınır (şu an `Init` kodla çağrılıyor; prefab için küçük bir değişiklik gerekir).
