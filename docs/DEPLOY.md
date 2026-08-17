# Kurulum — FireWing.pro

Hedef: `firewing.pro` (site) + `api.firewing.pro` (master server), Let's Encrypt SSL,
Pelican paneliyle oyun sunucusu yönetimi.

## 1. DNS

Her ikisi de sunucunun IP'sine A kaydı:

```
firewing.pro        A     <sunucu-ip>
www.firewing.pro    A     <sunucu-ip>
api.firewing.pro    A     <sunucu-ip>
```

Certbot çalışmadan önce DNS yayılmış olmalı — bu, ilk kurulumda en sık takılınan yer.

## 2. Web stack

```bash
git clone https://github.com/AhmetYasir61/Hytalos.git
cd Hytalos/web

cp master-server/.env.example master-server/.env
openssl rand -base64 48        # çıktıyı FW_JWT_SECRET'e yaz
nano master-server/.env        # FW_CORS_ORIGIN=https://firewing.pro
```

`FW_JWT_SECRET` boşsa master server **açılmayı reddeder**. Bu kasıtlı: varsayılan bir
secret ile production'a çıkmak, herkesin herhangi bir hesap için geçerli token
üretebilmesi demek olurdu.

## 3. Sertifika — sıra önemli

`nginx/firewing.conf` içindeki 443 blokları sertifika olmadan başlamaz. İlk seferde:

```bash
# a) sadece HTTP ile ayağa kaldır: 443 server bloklarını geçici olarak yorumla
docker compose up -d nginx

# b) sertifikayı al
docker compose run --rm certbot certonly --webroot -w /var/www/certbot \
  -d firewing.pro -d www.firewing.pro -d api.firewing.pro \
  --email you@example.com --agree-tos --no-eff-email

# c) 443 bloklarını geri aç
docker compose up -d
```

Yenileme `certbot` servisiyle otomatik (12 saatte bir kontrol, süresi gelmemişse no-op).

## 4. Doğrulama

```bash
curl https://api.firewing.pro/health
curl https://api.firewing.pro/api/servers
```

## 5. Pelican paneli

Pelican (Pterodactyl'in devamı) oyun sunucularını yönetmek için — master server için
**değil**. İkisi ayrı işler:

| İş | Nerede |
|---|---|
| Oyun sunucularını başlat/durdur/izle | Pelican |
| Sunucuları herkese listele | master server |
| Hesap, harita atölyesi | master server |

Pelican'da FireWing için bir egg tanımla:

```
Startup:  ./fwserv {{FW_CONFIG}}
Image:    ghcr.io/pelican-eggs/games:source
Variables:
  FW_CONFIG      = server.serv
  FW_HOST_TOKEN  = (kullanıcı girer, siteden alınır)
```

Sunucu sahibinin akışı:

1. firewing.pro'da hesap aç
2. Account > Hosts > yeni token oluştur (bir kez gösterilir)
3. Token'ı Pelican'daki `FW_HOST_TOKEN` değişkenine yapıştır
4. Sunucuyu başlat — 30 saniye içinde listede belirir

Pelican'ın kendi veritabanı (MariaDB) master server'ınkinden ayrıdır. Aynı makinede
çalıştıracaksan port çakışmasına dikkat: Pelican 80/443 ister, nginx zaten orada. Ya
Pelican'ı ayrı bir subdomain + upstream olarak nginx'e ekle, ya da ayrı makinede tut.

## 6. İndirmeler

`web/downloads/` klasörü nginx'ten `/dl/` olarak sunuluyor:

```
web/downloads/FWEditorSetup.exe        ← installer/build_installer.ps1 çıktısı
web/downloads/FireWingLauncher.exe
web/downloads/FireWingServer.zip
```

Bu klasör repoda yok (binary'ler git'e girmez) — deploy sırasında oluştur.

## Sorun giderme

| Belirti | Sebep |
|---|---|
| `FW_JWT_SECRET must be set` | `.env` yok veya secret 32 karakterden kısa |
| Sunucular listelenmiyor ama heartbeat 200 dönüyor | `FW_SERVER_TIMEOUT`'tan uzun aralıkla sinyal gönderiliyor |
| Bütün sunucular aynı IP'de görünüyor | nginx `X-Forwarded-For` göndermiyor veya `trust proxy` yanlış |
| CORS hatası | `FW_CORS_ORIGIN` site origin'iyle birebir eşleşmiyor |
| certbot "challenge failed" | DNS henüz yayılmadı, ya da 80 portu kapalı |
