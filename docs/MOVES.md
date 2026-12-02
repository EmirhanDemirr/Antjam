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
| **Pull-up** | Dalıştan sonra Shift'i bırak | Dalışa başladığın yüksekliğin biraz üstüne çıkmana yetecek enerji geri verilir; kamera vuruşu; combo'ya sayılır. |
| **Sonic Burst** | Bağıl hava hızı 38 m/s'yi geçince | Şok halkası, ekran parlaması, an durması, +6 m/s. 20 m içindeki enkaz parçalanır (kilitli hedef hariç). Yeniden kurulması için hız 24 m/s'nin altına düşmeli. |
| **Falcon Strike** | Dalışta (≥ 20 m/s) bir enkaz parçasına vur | Parça dağılır, kanat hasar almaz, aşağı hız yukarı çevrilir (%60 + 5 m/s). Kanat açıkken vurursan eskisi gibi çarparsın. Sonic burst'ten sonra 2,5 sn kanat açıkken de vurulabilir. |
| **Near Miss** | ≥ 18 m/s ile bir engelin 3,2 m yakınından geç | +1,5 m/s, combo. |
| **Wind Ring** | Halkanın içinden geç | Halkanın gösterdiği yöne (girdap yönünde ve yukarı) +11 m/s. 9 halka, yükselen hava halkası boyunca sarmal dizilir; oyun açılırken yerleştirilir. |
| **Combo** | Yukarıdakileri 5 sn içinde zincirle | Her adımda nota yükselir. 2. adımdan itibaren arkadan rüzgâr (adım başına 0,5 m/s², en fazla 8 adım). Sert çarpma, yere inme ya da süre dolunca biter. |

Ekranda: altta hız çubuğu ve sonic işareti, sağda combo sayacı ve süresi, ortada hareketin adı, hızlanınca hız çizgileri.

## Dalış ayarları (oynayış geri bildirimi, 1 Ara 2026)

Fatih'in oynayışından üç şikâyet ve yapılanlar:

**1. Dalışta hedefi kestirmek zordu.** Hedef seçme, **sol tık** ile:
- Dalışta önündeki enkazlar ekranda soluk köşeli işaretlerle gösterilir.
- Nişanın üstüne geldiği parça beyaz çerçeve ve "SOL TIK: kilitle" yazısıyla sunulur (havadayken her zaman, dalmadan önce de).
- **Sol tık** onu kilitler: sarı, atan bir çerçeve ve "HEDEF 32 m". Boşa tıklamak kilidi kaldırır. Kilit, parça yok olana,
  uzaklaşana ya da arkada kalana kadar sürer.
- **Tıklamadan kilit olmaz ve oyun uçuşu hiçbir yere çekmez.** (İlk sürüm kendiliğinden kilitleniyordu; oyuncu sonic'e
  ulaşamadan hedefe çekiliyordu. Yalnızca hız için dalmak artık serbest.)
- Kilitliyken dalışta uçuş, hedefin varacağı noktaya doğru çekilir (saniyede 45°, son metrelerde 2 katına kadar).
  `targetAssist`, `targetRange` (75 m), `targetLockAngle` (9°: nişandan en fazla sapma), `strikeHoming`; 0 yapılırsa yalnızca işaretler.
- Sonic dolumu %60'ın üstündeyken yapılan vuruş patlamayı da tetikler (`sonicOnStrikeCharge`): hedefe eşikten bir an önce
  varmak cezalandırılmaz.
- Vuruş payı 1,3 → 2 m. Yandan sürüklenerek giren parça artık çarpma değil vuruş sayılır.
- Sonic burst'ün şok dalgası kilitli hedefi parçalamaz (önceden dalmakta olduğun hedefi yok ediyor, vuruş hiç olmuyordu).
  Şok yarıçapı 26 → 20 m.

**2. Sonic'in son %10'u yavaş doluyordu.** Eşiğe yaklaştıkça dalış ivmesi artar (`diveChargeBoost`), dalış 30°'den
itibaren tam ivme alır (önceden 53°), eşik 40 → 38 m/s.

**3. Dalıştan sonra başladığın yerin biraz üstüne çıkabilmek.** Dalışın başladığı yükseklik hatırlanır; Shift bırakılınca
kiwi'ye, o yüksekliğin biraz üstüne (4 m + alçalınan mesafenin %10'u) hâlâ uçar hızda varmasına yetecek enerji geri verilir.
İtkinin bir kısmı uçuş yönünde (oyuncu burnu kaldırarak yüksekliğe çevirir), bir kısmı doğrudan yukarıdır. 10 sn içinde
kullanılmalı; yeniden dalınca yeni dalış sayılır. En az 10 m alçalan dalışlarda geçerli. `zoom*` ayarları.

Ölçüm (otopilot, fare modu, nişan 65° aşağı; halkalar ve enkaz kapalı):

| Şablon | Sonic burst | Son %10 | Alçalma | Çıkışta tepe noktası (başlangıca göre) |
|---|---|---|---|---|
| Dengeli | 2,5 sn | 0,22 sn | 30 m | +8 m |
| Süzülücü | 3,0 sn | 0,18 sn | 34 m | +8 m |
| Geniş | 2,7 sn | 0,18 sn | 31 m | +4 m |
| Zırhlı | 2,3 sn | 0,22 sn | 29 m | +10 m |

Hedefleme (otopilot, enkazın 55 m üstünden ve 14 m yanından, nişan parçanın üstünde tutularak):
tık yokken 5 dalışta 0 kilit, 0 vuruş, 5 sonic burst (şok dalgası parçayı dağıtır); bir tıkla 8 dalışta 8 kilit, 6 vuruş,
8 sonic burst (altısında önce patlama, sonra vuruş). Vuruşun patlamayı tetiklemesi bu testte denenmedi: her dalışta
patlama vuruştan önce gelmişti.

## Kontroller: fareyle nişan (F2 ile klavyeye geçilir)

Havadayken fare **nereye gitmek istediğini** gösterir; kiwi oraya kendi dönüş hızıyla yatıp yönelir.
Kanat tasarımı hâlâ belirleyici: çevik kanat nişana hızlı döner, ağır kanat yavaş.

| Tuş | İşlev |
|---|---|
| Fare | Nişan (ekrandaki köşeli işaret). Küçük nokta kiwi'nin gerçekte gittiği yönü gösterir |
| **W** | **İtki:** kanat çırparak nişana doğru hızlan, yukarı da aşağı da. Enerji harcar |
| **Sol tık** | Nişanın üstündeki enkaza kilitlen (boşa tıklarsan kilit kalkar) |
| **S** (ya da sağ tık) | **Fren / süzülme:** kanatları aç, bir anda yavaşla, sonra çok yavaş batarak süzül |
| Shift | Kanatları kapat, dal |
| Space | Tek kanat çırpışı (oyunun kendi üç hakkı) |
| A / D | Nişanın üstüne ek yatış (isteğe bağlı) |
| **F2** | Fareyle nişan ↔ klavyeyle uçuş. Seçim hatırlanır |

Klavye modunda (F2) W/S eskisi gibi burun kontrolüdür; itki **Q**, fren sağ tıktır. Sol tık iki modda da hedef kilitler.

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

## Skor, madalya ve öğretici

**Skor** (sağ üstte): her hareket puan verir ve puan o anki **combo adımıyla çarpılır** (en fazla x10).
Bu, zincirlemenin nedenidir.

| Hareket | Puan |
|---|---|
| Near miss, pull-up | 100 |
| Şok dalgasının parçaladığı her enkaz | 150 |
| Rüzgâr halkası | 200 |
| Falcon strike | 300 |
| Sonic burst | 500 |
| Kazanılan her metre yükseklik | 10 (çarpansız, her metre bir kez) |
| Bitişte süre | 6 dakikanın altındaki her saniye için 20 |

**Bitiş ekranı:** oyunun kendi "YOU ESCAPED THE VORTEX." ekranının altına toplam puan, madalya, döküm
(en iyi combo, sonic burst, strike, halka, near miss, en yüksek hız) ve sonraki madalyanın eşiği yazılır.
Madalyalar: bronz 4.000, gümüş 10.000, altın 20.000. **Bu eşikler tahmindir, oynanarak ayarlanmalı.**
En iyi skor bilgisayarda saklanır.

**Öğretici:** kanatla ilk havalanışta başlar, dokuz adımdır; her adım ne yapılacağını söyler ve oyuncu yapınca
(ya da bir süre geçince) sonrakine geçer: nişan al, W ile çırp, S ile süzül, **95 m'ye yüksel**, Shift ile dal,
sonic burst, Shift'i bırak, enkaza vur, halkadan geç / combo yap. **Tab** ile geçilir.
Her yeni adımda zaman 1,6 saniyeliğine 0,35'e yavaşlar (uçarken yazıyı okuyabilmek için; `tutorialSlowMo`).
Dalış adımı, altında yeterli boşluk olsun diye yükselme adımından sonra gelir.

Giriş düşüşü (kanatsız) öğreticiye çevrilmedi: orada oyuncunun kontrolü yok ve sahne oyun akışının (`GameManager`) içinde. Her oyun açılışında bir kez gösterilir
(aynı bilgisayarda sıradaki oyuncu da görsün diye kalıcı olarak kapanmaz). Klavye modunda metinler ona göre değişir.

Anahtarlar: `scoreEnabled`, `tutorialEnabled`. Puanlar ve eşikler `KiwiMovesSettings` > Skor altında.

Denenen (otopilot): adımların hepsi ilgili hareketle ilerledi; yavaş çekim ilk saniyede 0,35, 2,6. saniyede 1,00;
56 m'deyken "yüksel (56 / 95 m)", 130 m'de dalış adımı; puanlar çarpanla eklendi (ör. strike +1.800, x6);
bitiş özeti oyunun kararma katmanının üstünde çizildi. Gerçek bir oyuncuyla denenmedi.

## Ghost rival ("PLAYER 1")

Ağ yok; en hızlı koşunun kaydı sonraki koşuda yanında uçar.

- Her koşu oynanırken kaydedilir (saniyede 10 kez konum, yön, kanat kapalı mı; ayrıca kanat tasarımı).
- Çıkışa ulaşan koşu, saklı olandan **daha hızlıysa** onun yerine geçer (oyuncunun veri klasöründe `ghost_best.json`;
  8 saniyelik deneme kaydı 12 KB tuttu).
- Sonraki koşuda kayıt aynı saat üzerinden oynatılır: üstünde **PLAYER 1** etiketi olan, kendi kanadını taşıyan
  ikinci bir kiwi. Sağ üstte kaç metre yukarıda ya da aşağıda olduğu yazar; bitiş özetinde geçilip geçilmediği.
- Yalnızca görüntüdür: çarpışmaz, oyunu etkilemez. Finaldeki "PLAYER 1" şakasının oyun boyunca hazırlığı olur.
- **Sol tıkla kilitlenir (2 Ara 2026):** nişan PLAYER 1'in üstüne gelince (140 m içinde, enkazdan 1,6 kat geniş bir
  payla) beyaz çerçeve ve "SOL TIK: kilitle" çıkar. Tık kilitler; kilitliyken **fare nişanı onu takip eder** (kamera ve uçuş
  yönü ona döner), fareyle nişan kısa süre itilebilir ama geri gelir. İkinci sol tık bırakır. Kilit; yere ya da suya inince,
  rakip görünmez olunca ya da 180 m'den uzaklaşınca kendiliğinden kalkar. Uçuş hiçbir yere çekilmez, yalnızca nişan tutulur;
  klavye modunda (F2) kilit yalnızca işaretler. Ayarlar: `KiwiMovesSettings` > `rivalLockRange`, `rivalPickFactor`,
  `rivalAimSharpness`. Play modunda ölçüldü (nişan 50° itilince 0,6 sn'de 2° içine döndü, uçarken sapma 0,4° altında);
  gerçek fare tıklamasıyla denenmedi, test tıklamayı koddan çağırdı.
- **Jüri bilgisayarında ilk koşuda rakip olsun diye:** bir kez oyunu bitir, sonra editörde
  **Tools > Fatih > Hayalet: en iyi koşuyu varsayılan yap**. Kayıt `Data/Resources/GhostDefault.json` olarak projeye girer
  ve kayıt olmayan her bilgisayarda o oynatılır. (Bu dosya henüz yok: gerçek bir koşu gerekiyor.)
  Yerel kaydı silmek için: **Tools > Fatih > Hayalet: bu bilgisayardaki kaydı sil**.

Anahtar: `ghostEnabled`. Denenen (otopilot): bir oturumda kayıt ve saklama, sonraki oturumda yükleme ve oynatma,
kanatlı görsel ve etiket (ekran görüntüsüyle), kayıt bitince hayaletin kaybolması. Baştan sona gerçek bir koşuyla denenmedi.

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

### Uçuş hissi: kamera gecikmesi, kanat dalgalanması, sinematik şerit (2 Ara 2026)

Normal uçuşun ağırlığını veren dört küçük şey. Hepsi `Scripts/Gameplay/Moves/FlightFeel.cs` içinde; `CameraRig` ve
`WingRig` dosyalarına dokunulmadı, bu bileşen her karede onlardan **sonra** çalışıp sonuçlarının üstüne ekler
(kiwi'ye `KiwiMoves` tarafından oyun başında eklenir, sahnede ya da prefab'da bir şey yok).

| Parça | Ne olur | Anahtar |
|---|---|---|
| Kamera gecikmesi | Kiwi hızlanınca kamera bir an geride kalır, hız oturunca yetişir; frende biraz yaklaşır. Kanat kapalı dalışta mesafe sınırı daha kısadır (hedef görünür kalsın) | `cameraLag` |
| Kanat dalgalanması | Kanatlar hızla birlikte titrer (iki kanat ayrı fazda, hafif burulmayla), hızlanırken ve itkide geriye süpürülür | `wingFlutter` |
| Sinematik şerit | Hızlanırken, itkide ve yüksek hızda ekranın üstü ve altı siyah şeritle hafifçe kısılır; HUD şeritlerin üstünde kalır | `letterbox` |
| Hızlanma sesi | Hızlanma başladığında kısa bir hava hücumu (rüzgâr halkası sesinin kısık hali). Sonic gerilimi başladıktan sonra ve patlamanın hemen ardından çalmaz | `surgeSound` |

**Sonic burst'te de aynıları olur:** kamera ek olarak geriye atılır (`cameraLagBurstKick`), şeritler bir anda tam
kapanır, kanatlar geriye süpürülür ve titrer. Bunun için `KiwiMoves` değiştirilmedi; patlama sayacı izlenir.

Ayarlar `KiwiMovesSettings` > **Uçuş hissi** başlığında; `flightFeel` hepsinin ana anahtarı. En çok oynanacak üçü:
`cameraLagPerSpeed` (gecikmenin gücü), `letterboxHeight` (şerit kalınlığı), `wingFlutterDegrees` (titreme).

**Oynayış geri bildirimiyle eklenenler (2 Ara 2026):**

- **Görüş açısı (FOV):** kameranın kendi hız FOV'unun üstüne, havada hızlanırken ve itkide (`fovPushDegrees`, 8°),
  yerde koşarken (`fovRunDegrees`, 6°) biraz daha açılır. Anahtar: `fovPush`. Kamera FOV'u her karede kendi değerinden
  yumuşattığı için eklenen pay bir sonraki karenin başında geri alınır; birikmez.
- **Koşunun sonunda şerit:** kanat takılıyken koşunun son kısmında (`letterboxRunFrom`, koşu hızının %60'ı) şeritler
  kapanmaya başlar, havalanmaya hazır olunca `letterboxAtRun` (0,8) oranına varır.

### Ekran sadeliği (2 Ara 2026)

| Ne | Önce | Şimdi | Ayar |
|---|---|---|---|
| Usta'nın karşılama konuşması | Oyuncu havalansa da 25 sn boyunca sürüyordu | Oyuncu 0,6 sn uçunca ya da 16 m uzaklaşınca kesilir (`GuideHush.cs`; `Onboarding` değiştirilmedi, satır sayacına yansıma ile erişilir). Yalnızca karşılama konuşması (`GiftTalk`) kesilir: hediye kanat havada dağıldıktan sonra düşerken başlayan malzeme konuşmasına (`MaterialTalk`) dokunulmaz | `guideHushInAir` |
| Fare modu ilk ipucu | Ekranın ortasında iki satır, 10 sn | Tek kısa satır, 6 sn | — |
| Sağ alttaki tuş ipucu satırı | Uçarken hep açık | Uçuşun ilk 20 saniyesinden sonra kaybolur; F2 ile mod değişince geri gelir. F1 hep tümünü gösterir | `hintSeconds` |
| "PLAYER 1 … m aşağıda" yazısı | Uçarken hep açık | Yalnızca rakip ekranda görünmüyorken | `rivalTextOnlyOffscreen` |
| Skorun altındaki "en iyi" | Uçarken hep açık | Yalnızca koşu sonu ekranında | `showBestWhileFlying` |
| Kiwi isim plakaları | Yakındakiler konuşmasa da soluk görünürdü, en çok 10 | Yalnızca konuşanlar, en çok 6 | `FlightAudioSettings.voiceTagNearRange`, `voiceTagMax` |

Dokunulmayanlar (Emirhan'ın `GameHUD` ve `Onboarding` dosyalarında, karar onun): sol üstteki durum başlığı ve kanat
kartı, hedef satırı, "Yeni bir kiwi düştü" bildirimi, "YENİ ZİRVE", STALL ve HAVALAN uyarıları.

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

## dev/emir ile birleştirme (1 Ara 2026)

`dev/emir` (büyütülmüş çukur, süzülen kaya engelleri ve sersemleme, enerji kilidi, kanat ucu izleri, görünür yükselen hava
halkası, hub düzeltmeleri) `dev/fatih`'e alındı; metin çakışması çıkmadı. Birlikte denenenler (otopilot, `Main` 220 m ve
`Sandbox_Emir` 330 m):

- Halkalar çukurun derinliğiyle ölçekleniyor: 220 m'de 9 halka (38-196 m), 330 m'de 14 halka (57-294 m).
- Dalış, sonic burst ve pull-up iki sahnede de çalışıyor (pull-up başlangıcın 9-10 m üstü).
- Emir'in enerji kilidi benim süzülme harcamamla birlikte çalışıyor: itkiyle ya da süzülmeyle enerji bitince 3 sn dolmuyor.
- Sersemleme (`Stun`) sırasında fareyle nişan ve hareketler kenara çekiliyor, bitince geri geliyor; combo biter.
- Kiwi'de `WingTipTrails` var: benim kanat ucu izlerim kapanıyor.
- Eklenen uyarlamalar: sersemlemede çarpma sesi, suda Space atılmasında sıçrama sesi; skorun süre eşiği çukur derinliğiyle
  ölçekleniyor; hayalet kaydı çukurun derinliğini saklıyor ve derinlik değişmişse rakip olarak kullanılmıyor.

**Emir için, düzeltilmesi gereken bir hata:** `Assets/_Project/Scripts/Wind/UpdraftGuide.cs` içinde parçacık hızının
eksenleri farklı modda veriliyor (`vel.x` ve `vel.z` sabit, `vel.y` iki sabit arası). Unity bunu kabul etmiyor ve oyun
boyunca konsola sürekli "Particle Velocity curves must all be in the same mode" hatası basıyor (20 saniyede 40-100 kez).
Düzeltme: `vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);` ve `vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);`.
Onun dosyası olduğu için dokunmadım.

Süzülen kayalar kilitlenebilir hedef değil (yalnızca `DebrisField` parçaları kilitlenir); kayaların kendi kırılma kuralı var.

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
