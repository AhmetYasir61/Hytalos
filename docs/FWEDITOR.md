# FWEditör

Unity içinde çalışan FireWing authoring paketi. Menü: **FWEditor** (kısayol `Ctrl+Shift+F`).

## Kurulum

**Kullanıcı olarak:** `FWEditorSetup.exe` (siteden, giriş yaptıktan sonra). Installer
Unity Hub yoksa indirir, `FWEditor.unitypackage`'ı kurar ve `firewing://` protokolünü
kaydeder.

**Geliştirici olarak:** bu repoyu Unity Hub'a proje olarak ekle. `Assets/FireWing`
zaten yerinde.

## Pencereler

### Hub
Diğer her şeyin giriş kapısı. Yeni gelen birinin menü ağacını öğrenmesi gerekmesin diye.

### Character Studio
`.fwchar` yazar/okur. Oyun içi karakter yaratım ekranıyla **aynı** veri yapısını
düzenler — ikisinin birbirinden sapmaması için tek şema.

- **Import Morph Names From Base Mesh** base mesh'in blendshape'lerini tarar ve slider
  olarak ekler. `FW_CoveredMask`'i kasten atlar: o motor kontrollü bir maske, oyuncu
  slider'ı değil.
- **Locked Base Layer** bölümünde sadece *stil* seçilir. Katmanın kendisi seçenek değil.

### Map Editor
`.fwmap` yazar/okur, Scene view'da doğrudan çalışır. Tüm araçlar `Ctrl+Click` ile:

| Araç | Ctrl+Click | Ctrl+Shift+Click |
|---|---|---|
| Place | seçili varlığı yüzeye koyar (normale hizalı, rastgele yaw) | — |
| Sculpt | terrain yükseltir | terrain alçaltır |
| Spawn | spawn noktası bırakır (kamera yaw'ı yön olur) | — |

Sculpt fırçası smoothstep düşüşlü — sert kenarlı krater bırakmaz. Sonucu `.fwmap`'e
yazmak için **Capture Terrain From Scene**.

### Asset Library
`tools/asset-library/manifest.json` üzerinde tarayıcı. Kendisi hiçbir şey indirmez;
girdiyi, lisansını ve atıf metnini gösterir, indirmeyi `fetch_assets.py`'ye bırakır.
Aynı listenin hem CI'yi hem temiz bir clone'u beslemesi için.

### Toon Material Wizard
İçe aktarılan materyalleri `FireWing/AnimeToon`'a çevirir. Preset'i materyal adından
tahmin eder (skin/face/body, hair, eye, cloth) çünkü bunlar farklı gölge yumuşaklığı
ister: ten asla keskin terminator almamalı, saç ise tam tersine sert bir highlight bandı
istiyor, göz neredeyse düz ve outline'sız olmalı.

### Bake Smoothed Outline Normals
Alan ağırlıklı yumuşatılmış normalleri vertex color'a bake eder. **Karakter ithal ettikten
sonra bunu çalıştırmayı unutma** — split normal'lı her mesh (yani neredeyse her ihraç
edilmiş karakter) bu olmadan yırtık outline verir.

Mesh'in import ayarlarında Read/Write açık olmalı, yoksa atlanır ve uyarı basar.

### Publish & Account
FireWing.pro girişi ve harita yayınlama. Token'lar sadece editör oturumu boyunca bellekte
durur, projeye yazılmaz — yanlışlıkla commit edilemesinler diye.

Editör kodu MonoBehaviour coroutine kullanamaz, o yüzden istekler
`EditorApplication.update`'ten pompalanıyor (`Send()`).

## Build

| Menü | Çıktı |
|---|---|
| Build > Game Client | `Build/Client/FireWing.exe` |
| Build > Dedicated Server | `Build/Server/FireWingServer.exe` (headless subtarget) |
| Build > Dedicated Server (Linux) | `Build/Server-linux/FireWingServer` |
| Build > Export FWEditor Package | `Build/FWEditor/FWEditor.unitypackage` |

CI'dan:

```bash
Unity -quit -batchmode -nographics -projectPath . \
  -executeMethod FireWing.EditorTools.FWBuildPipeline.BuildServerCI
```

Build Settings'te en az bir sahne etkin olmalı, yoksa pipeline anlaşılır bir hata verip
durur.
