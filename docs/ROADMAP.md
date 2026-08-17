# Yol haritası

Bu dosya dürüst bir durum tablosu. "İskelet kuruldu" ne demek, ne çalışıyor, ne
çalışmıyor.

## Bitti — çalışır durumda

- **Veri formatları.** `.fwmap`, `.fwchar`, `.serv` şemaları, sanitize/validate,
  round-trip
- **Anime toon shader.** İki pass, elle yazılmış, HDRP/URP/built-in altında derlenir
- **Outline normal baker.** Alan ağırlıklı yumuşatma, vertex color'a bake
- **Karakter sistemi.** Builder, morph uygulama, rig rebind, kilitli taban katmanı
  (üç katmanlı zorlama)
- **FPS kontrolcüsü.** Hareket, sprint, çömelme (tavan kontrolüyle), coyote time, head bob
- **Harita yükleyici.** Terrain decode/encode, obje yerleştirme, spawn seçimi
- **FWEditör.** Hub, Character Studio, Map Editor (place/sculpt/spawn), Asset Library,
  Toon Wizard, Outline Baker, Publish, Build pipeline
- **Master server.** Hesaplar (argon2id, rotating refresh token), host token'ları,
  sunucu dizini (heartbeat + expiry), harita atölyesi, rate limiting
- **Web sitesi.** Sunucu listesi, canlı istatistik, kayıt/giriş, atölye, indirme
- **Deploy.** Docker compose, nginx, Let's Encrypt, Pelican entegrasyon notları
- **Installer.** Inno Setup script'i, protokol kaydı, Unity Hub kontrolü
- **Varlık kataloğu.** 17 kaynak, lisans kuralları, indirici, otomatik atıf üretimi

## Yapılmadı — bir sonraki adımlar

Öncelik sırasıyla:

1. **3D varlıklar.** Katalog kaynakları listeli ama hiçbir mesh repoda yok. Base body
   için en temiz yol MakeHuman (çıktısı açıkça CC0) — oradan bir gövde çıkarıp
   `FW_CoveredMask` blendshape'ini ve morph setini Blender'da yazmak gerek. Taban
   katmanı (mayo) mesh'leri de bizim modellememiz lazım.
2. **Ağ transportu.** Şu an `-connect` argümanı loglanıyor ama bağlanmıyor. Sunucu
   dizini ve heartbeat hazır; eksik olan gerçek replikasyon. Unity Netcode for
   GameObjects veya doğrudan LiteNetLib.
3. **Oyun içi karakter yaratım ekranı.** Veri katmanı ve editör tarafı bitti; UI
   Toolkit ekranı yazılacak (`ServerBrowserUI` aynı desende yazıldı, örnek olarak
   kullanılabilir).
4. **Örnek harita.** `sakura_district.fwmap` — Kenney City Kit + Quaternius nature ile
   kit-bash.
5. **Oynanış.** Silah, hasar, oyun modu (deathmatch), skor.
6. **Launcher.** `web/site` indirme kartı ona işaret ediyor ama uygulama yazılmadı.
   Görevi: güncelleme, `firewing://connect/...` protokolünü karşılama, giriş.
7. **Animasyon.** Mixamo retarget, Humanoid avatar kurulumu.
8. **Ses.** Freesound CC0 filtresi katalogda; ses bankası yok.

## Bilinerek yapılmayanlar

- **Kendi motor.** İlk istek buydu, Unity'de karar kılındı (gerekçe:
  `docs/ARCHITECTURE.md`). Veri formatları motordan bağımsız tutuldu, karar geri
  alınabilir.
- **Portal scraping.** `fetch_assets.py` lisans tıklaması arkasındaki siteleri
  kazımıyor, manuel adım olarak raporluyor. Kazımak varlığın kullanılabilir olduğunu
  kanıtlayan kaydı yok eder.
- **CC-BY-NC varlıklar.** Ticari kullanıma kapalı, katalog kuralları dışlıyor.
