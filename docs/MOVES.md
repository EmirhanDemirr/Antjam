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
