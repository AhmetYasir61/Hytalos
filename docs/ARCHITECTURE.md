# Mimari

## Neden Unity, kendi motor değil

İlk plan kendi C++/Vulkan motoruydu. Unity HDRP'de karar kılındı çünkü:

- HDRP zaten repoda kuruluydu ve anime toon shading için gereken forward pass'i veriyor
- FWEditör'ün Unity+Blender+C4D karışımı olması isteniyordu; Unity'nin editör API'si
  (`EditorWindow`, `SceneView.duringSceneGui`, `Handles`) bunun %70'ini bedava veriyor
- Dedicated server, IL2CPP headless build ve platform desteği hazır geliyor

Bedeli: Unity lisansına bağımlıyız (Personal ücretsiz, gelir eşiğine kadar). Motor
katmanı bilinçli olarak ince tutuldu — veri formatları (`.fwmap`, `.fwchar`) tamamen
Unity'den bağımsız JSON, yani ileride başka bir motora taşımak mümkün.

## Bileşenler

```
                          ┌──────────────────────┐
                          │   FireWing.pro       │
                          │   (web/site)         │
                          └──────────┬───────────┘
                                     │ HTTPS
                          ┌──────────▼───────────┐
     ┌────────heartbeat──▶│   master server      │◀──server list──┐
     │                    │   (web/master-server)│                │
     │                    │   hesap · dizin ·    │                │
     │                    │   harita atölyesi    │◀──publish──┐   │
     │                    └──────────────────────┘            │   │
     │                                                         │   │
┌────┴─────────┐                                    ┌──────────┴┐  │
│ dedicated    │                                    │ FWEditör  │  │
│ server       │◀───────── connect ─────────────────│ (Unity)   │  │
│ (.serv)      │                                    └───────────┘  │
└──────────────┘                                                   │
                                              ┌────────────────────┴┐
                                              │  oyun istemcisi      │
                                              └──────────────────────┘
```

## Veri formatları

Üçü de düz JSON, üçü de motordan bağımsız. Bu kasıtlı: sunucu bir haritayı istemciye
gönderebilsin, atölye onu saklayabilsin, hiçbiri asset bundle veya rebuild gerektirmesin.

| Format | Şema | Nerede |
|---|---|---|
| `.fwmap` | `MapDefinition` | `Runtime/World/MapDefinition.cs` |
| `.fwchar` | `CharacterDefinition` | `Runtime/Character/CharacterDefinition.cs` |
| `.serv` | TOML benzeri düz anahtar/değer | `server/example.serv` |

Her ikisinde de `Sanitize()` var ve güven sınırını geçen her veride (disk, ağ, editör
alanı) çağrılır. Bilinmeyen alanlar sessizce yok sayılır, bilinmeyen `version` uyarı
verir ama yüklemeyi durdurmaz — eski istemci yeni haritayı açabilsin diye.

## Render

Anime shading `FireWing/AnimeToon` ile yapılıyor, elle yazıldı (üçüncü parti shader kodu
yok). İki pass:

1. **OUTLINE** — ters hull. Genişlik view derinliğine ve projeksiyonun y ölçeğine
   bölünüyor, böylece çizgi kalınlığı mesafeye ve FOV'a göre değişmiyor.
   Yumuşatılmış normaller vertex color'a bake ediliyor (`OutlineNormalBaker`) — bu
   olmadan sert kenarlı her meshte outline yırtılır, toon outline'ların en sık bozulma
   nedeni budur.
2. **TOON** — iki basamaklı diffuse rampası, basamaklı specular, ışığa yanlı rim.

Shader HDRP'nin Lit çatısına bağlanmıyor; karakter ışığını `FWSunDriver`'ın global
shader değişkeni olarak yayınladığı bir "art-directed key light"tan okuyor. Sevk edilen
anime oyunlarının çoğu zaten böyle yapıyor (yüz ışığı dünya güneşinden ayrıdır) ve yan
faydası: aynı shader HDRP, URP ve built-in altında derleniyor.

## Karakter sistemi

```
Character (CharacterBuilder)
 ├── BaseMesh      SkinnedMeshRenderer + rig + morph'lar
 ├── BaseLayer     LockedBaseLayer  ← kalıcı, kaldırılamaz
 └── Outfit/<slot> saç, üst, alt, ayakkabı, aksesuar
```

Bütün eklentiler base mesh'in kemiklerine yeniden bağlanıyor (`RebindToBaseRig`), yani
kıyafetler kendi blendshape'lerine ihtiyaç duymadan vücut morph'larıyla deforme oluyor.

Kilitli katmanın uygulanışı üç katmanlı:

1. `CharacterBuilder` katmanı her zaman ekler; katman bulunamazsa karakteri render
   etmemeyi seçer
2. `FW_CoveredMask` blendshape'i 100'e çekilerek altındaki gövde üçgenleri kapatılır
3. `LockedBaseLayer` her `LateUpdate`'te renderer'ları tekrar açar, ölçeği sıfırlanmışsa
   düzeltir

Kritik olan 2. madde: koruma "katmanı zorla aç" değil, "altında zaten geometri yok".

## Güvenlik notları

- Parolalar argon2id
- Refresh token'lar tek kullanımlık ve hash'lenmiş saklanıyor — çalınan token en fazla
  bir kez işe yarar, ve meşru istemcinin bir sonraki yenilemesi patlayacağı için hırsızlık
  fark edilir
- Access token'lar hiçbir yere yazılmıyor (editörde de sadece bellekte)
- Sunucu adresi `req.ip`'ten alınıyor, payload'dan değil
- nginx tek proxy hop olarak güveniliyor (`trust proxy: 1`), yoksa istemci kendi
  X-Forwarded-For'unu uydurabilir
- Sunucu adları DOM API'leriyle yazılıyor, `innerHTML` ile değil
