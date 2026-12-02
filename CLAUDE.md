# Antjam — Claude için proje notları

- Unity 6000.6.11f1, Force Text serileştirme. Repo kökü = Unity proje kökü.
- Takım: Emir, Furkan, Emirhan, Fatih, Aysu. Branch'ler: `main` ← `develop` ← `dev/<isim>` (küçük harf).
- Kurallar `docs/WORKFLOW.md`'de; kod/asset üretirken bunlara uy:
  - Tüm proje dosyaları `Assets/_Project/` altında. Dış paketler `Assets/ThirdParty/`.
  - Sahneye doğrudan obje yerine prefab üret. Main.unity'ye dokunmayı minimumda tut.
  - Unity YAML (sahne/prefab/meta) dosyalarını elle yazmak gerekirse GUID çakışmalarına dikkat et; mümkünse Unity batchmode + editor script ile üret.
  - ProjectSettings / Packages değişikliklerini ayrı commit'te yap ve kullanıcıya bildir.
- Unity yolu: `C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe` (batchmode doğrulama için: `-batchmode -nographics -quit -projectPath C:\Antjam -logFile <log>`).
- Commit formatı: `[İsim] tür: açıklama`.

## Oyun
- GDD: kiwi girdaplı çukurdan kendi tasarladığı kanatlarla kaçar. Sistem haritası: `docs/PROTOTYPE.md`.
- Namespace `Antjam.*`. UI IMGUI (`UIKit` 1920x1080 referans). Input: eski Input Manager (activeInputHandler 0).
- Unity 6 API: `rb.linearVelocity`, `PhysicsMaterial`, `FindAnyObjectByType` (FindFirstObjectByType obsolete).
- Kiwi ve child'ları layer 2 (Ignore Raycast); zemin/kamera cast'leri `~(1<<2)` maskesi kullanır.
- `PrototypeSetup.Run` sahneleri ezer; sahneler elle düzenlenmeye başladıysa çalıştırma.
- Uçuş dengesini ölçmek için otopilot testi: play modda `KiwiController.UseExternalInput` + `ExternalMove` ile sür, batchmode'da `-executeMethod` + `EditorApplication.isPlaying = true` (SessionState ile domain reload sonrası devam), kamera RenderTexture ile PNG. Test scripti repoda tutulmuyor.
