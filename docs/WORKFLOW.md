# Çalışma Akışı

Jam'de en çok vakit kaybettiren şey merge çakışmalarıdır. Aşağıdaki kurallar bunu önlemek için var.

## Branch yapısı

```
main            ← her zaman oynanabilir. Teslim build'i buradan alınır.
 └─ develop     ← entegrasyon. Herkesin işi burada buluşur.
     ├─ dev/emir
     ├─ dev/furkan
     ├─ dev/emirhan
     ├─ dev/fatih
     └─ dev/aysu
```

- `main` ve `develop`'a **doğrudan push yok**, sadece Pull Request ile girilir.
- Kişisel branch'iniz sizindir, oraya istediğiniz sıklıkta push edin.
- Büyük, ayrı bir iş için kişisel branch'ten alt branch açabilirsiniz: `dev/aysu/inventory`.

## Günlük döngü

```powershell
# 1. Güne başlarken / PR açmadan önce: develop'u kendi branch'ine al
git fetch origin
git merge origin/develop

# 2. Çalış, sık commit at
git add -A
git commit -m "[Aysu] feat: oyuncu zıplaması"
git push

# 3. Bir parça bitince GitHub'da PR aç:  dev/aysu → develop
```

- **Küçük ve sık PR.** Birkaç saatte bir, bir özellik bitince. 1 günlük dev PR = garanti çakışma.
- PR açmadan önce `origin/develop`'u merge edin ve Unity'de projenin hatasız açıldığını kontrol edin.
- Develop'a giren PR'ı merge eden kişi takıma haber verir: "develop güncellendi, çekin."
- Kişisel branch'e develop'u alırken **rebase değil merge** kullanın (Unity dosyalarında rebase çakışmaları tekrar tekrar çıkarır).

## Unity'ye özel kurallar (en önemli kısım)

1. **Main.unity'nin aynı anda tek sahibi olur.** Düzenlemeden önce takım kanalına yazın: *"Main'i alıyorum"*, bitince *"Main'i bıraktım"*. Sahne dosyaları aynı anda iki kişi tarafından değiştirilirse Smart Merge bile kurtaramayabilir.
2. **Her şeyi prefab olarak yapın.** Sahneye doğrudan obje eklemek yerine prefab'ı düzenleyin. Main sahnesi sadece prefab'ların yerleştirildiği yer olsun.
3. **Deneme işlerini kendi Sandbox sahnenizde yapın.** Başkasının sandbox'ına dokunmayın.
4. **Başkasının prefab'ını / script'ini değiştirecekseniz önce sorun.**
5. **`ProjectSettings/` ve `Packages/manifest.json` değişikliklerini duyurun.** (Paket ekleme, input ayarı, tag/layer, render pipeline vb.) Bunlar tek kişiden, ayrı küçük bir PR ile gelsin.
6. **`.meta` dosyalarını her zaman commit edin.** Dosya taşıma/yeniden adlandırmayı sadece Unity içinden yapın, Explorer'dan değil.
7. Unity sürümünü **asla** yükseltmeyin.

## Commit mesajı

```
[İsim] tür: kısa açıklama
```
Türler: `feat` (yeni özellik) · `fix` (hata) · `art` (görsel/ses) · `level` (bölüm/sahne) · `refactor` · `chore` (ayar, paket)

Örnek: `[Fatih] fix: düşman duvarın içinden geçiyordu`

## Çakışma olursa

- `.cs` dosyası: normal şekilde çözün.
- `.unity` / `.prefab`: `setup-git.ps1` çalıştırdıysanız Smart Merge otomatik dener. Çözemezse **kendi tarafınızı seçip** (`git checkout --ours <dosya>`) karşı taraftaki değişikliği Unity'de elle tekrar yapmak genelde en hızlısıdır. Emin değilseniz sahibine sorun.
- Takılırsanız merge'i iptal edin: `git merge --abort`
