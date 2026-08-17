# FireWing

Anime FPS oyunu, FWEditör authoring paketi ve topluluk sunucularını otomatik listeleyen
web altyapısı. Tek repo, dört parça.

> **Durum:** iskelet kuruldu. Her bileşenin mimarisi, veri formatları ve API'leri
> yazıldı ve çalışır durumda; 3D varlıklar, ağ transportu ve oynanış içeriği henüz
> doldurulmadı. Ne bitti / ne kaldı için [docs/ROADMAP.md](docs/ROADMAP.md).

## Parçalar

| Klasör | Ne | Çalıştırma |
|---|---|---|
| `Assets/FireWing/Runtime` | Oyun kodu (karakter, FPS kontrol, harita, ağ) | Unity 6000.3 HDRP |
| `Assets/FireWing/Editor` | **FWEditör** — Unity editör uzantısı | Unity'de `FWEditor` menüsü |
| `Assets/FireWing/Shaders` | Anime toon + outline shader'ları | — |
| `web/master-server` | Sunucu dizini, hesaplar, harita atölyesi API'si | `npm start` |
| `web/site` | FireWing.pro sitesi | statik |
| `server` | Dedicated server (`.serv` yapılandırma) | `./fwserv example.serv` |
| `installer` | FWEditör kurulumu (`FWEditorSetup.exe`) | `build_installer.ps1` |
| `tools/asset-library` | Ücretsiz varlık kataloğu + indirici | `fetch_assets.py` |

## Hızlı başlangıç

**Oyun / editör**

```
Unity Hub > Add project > bu klasör  (Unity 6000.3.18f1, HDRP 17.3)
Unity içinde: FWEditor > Hub   (veya Ctrl+Shift+F)
```

**Web altyapısı**

```bash
cd web
cp master-server/.env.example master-server/.env
# FW_JWT_SECRET doldur:  openssl rand -base64 48
docker compose up -d
```

Ayrıntı: [docs/DEPLOY.md](docs/DEPLOY.md) — domain, SSL, Pelican paneli.

**Varlık kataloğu**

```bash
python3 tools/asset-library/fetch_assets.py --list
python3 tools/asset-library/fetch_assets.py --all
```

## Sunucu listesi nasıl çalışıyor

FiveM modeli: kimse elle sunucu eklemiyor.

```
dedicated server ──30sn'de bir POST /api/servers/heartbeat──▶ master server
                                                                   │
oyun istemcisi / web sitesi ──GET /api/servers────────────────────┘
```

- Sunucunun adresi **istekten** okunur, gövdeden değil — kimse başkasının IP'sini
  listeleyemez.
- 90 saniye sinyal göndermeyen sunucu listeden düşer. Çöken sunucu kendi kendine kaybolur.
- Listelenmek için sitede alınan bir `host_token` gerekir; token'sız sunucu yine
  çalışır, sadece herkese açık listede görünmez (direct connect ile erişilir).

## Lisans ve içerik politikası

Kod MIT. Varlıklar ya bize ait ya da CC0/CC-BY/MIT — kurallar ve tam liste
`tools/asset-library/manifest.json` içinde. Yeniden dağıtıma izin vermeyen hiçbir
varlık repoya girmez.

**Karakter tabanı hakkında:** base mesh'ler kıyafet giydirilebilmesi için giysisiz ve
morph'a hazır ihraç edilir, ama hiçbir karakter öyle *render edilmez*. Her karakter
kalıcı bir taban katmanı (mayo) ile birleştirilir; katmanın altındaki gövde geometrisi
`FW_CoveredMask` blendshape'i ile tamamen gizlenir. Katmanı kaldırmak çıplak model
değil, delik verir — ayar, konsol komutu, mod veya kayıt dosyası ile kapatılamaz.
Oyuncunun seçebildiği tek şey katmanın *tasarımı*. Bkz.
`Assets/FireWing/Runtime/Character/LockedBaseLayer.cs`.
