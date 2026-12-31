# PatchCheck: Android uygulaması

[English](README.md) | [Ana sayfa](../README.tr.md)

Özel recovery imajının (OrangeFox, TWRP, LineageOS recovery) kurulacak ROM'a uyup uymadığını telefonda denetler.
İki dosya seçilir, uygulama ne yapılacağını tek cümleyle söyler.

Uygulama seçilen dosyaları yalnızca okur, imajları yalnız istenirse yazar. Root istemez, izin istemez, internete çıkmaz, hiçbir şey flaşlamaz.

## Kullanım

1. ROM'u ve recovery'yi seçin. Uygulama dosyaları içeriğinden tanır, karıştırılan dosyayı öteki kutuya koyar.
   `ANDROID!` başlıklı çıplak imaj ikisi de olabilir; onda seçilen kutu geçerlidir.
2. Kartı okuyun:

| Renk | Anlamı |
|---|---|
| Yeşil | İmaj bu ROM'a uyuyor. |
| Sarı | Recovery `/data`'yı çözmez, ya da durum ölçülmedi ya da bilgi eksik. |
| Kırmızı | Yazmayın. |

| Kutu | Kabul edilen dosyalar |
|---|---|
| ROM | OTA zip'i (`payload.bin` ya da kökünde `boot.img`), çıplak `payload.bin`, çıplak `boot.img` |
| Recovery | OrangeFox zip'i ve içinde `recovery.img` olan öteki zip'ler, `recovery.img`, `vendor_boot.img` (başlık v3 ve v4), içinde `recovery.img` olan Samsung tar'ı |

Yarım inmiş ya da ramdisk'i bozuk imajda hüküm verilmez, hata yazılır. Yalnız sondaki dolgu eksikse imaj tam sayılır.
Boyu tam olup içeriği değişmiş dosya (çekirdek, DTB) görülmez. Yayıncı SHA-256 veriyorsa onu karşılaştırın.

**Raporu kopyala** ve **Raporu paylaş** sonucu düz metin olarak verir; dosya adları yazılır, yolları yazılmaz.

**ROM'un imajlarını kaydet** paketteki bütün imajları boyutlarıyla listeler, hangilerinin yazılacağı seçilir. Root yaması
ve geri dönüş için gereken küçükler (`boot`, `init_boot`, `vendor_boot`, `vendor_kernel_boot`, `recovery`, `dtbo`,
`vbmeta*`) işaretli gelir. İmajlar, seçilen klasörün içinde ROM'un adını taşıyan yeni bir klasöre yazılır; uygulama
seçilen klasörü hatırlar. Her imaj manifest'teki SHA-256 ile doğrulanır (zip'in kökündeki imajlarda zip'in CRC'siyle).
Var olan dosyanın üzerine yazılmaz, durdurulursa yarım dosya kalmaz. Kaydetme sürerken uygulama açık kalmalıdır.
Android, belleğin en üst klasörünün ve İndirilenler'in kendisinin seçilmesine izin vermez; içinde bir klasör açın.

Android 8.0 (API 26) ve sonrası, 32 ve 64 bit. Boot imajı uygulamanın önbellek klasörüne açılır, okuma bitince silinir.

## Windows uygulamasından farkları

- Hükümler, renkler ve kural sürümü aynıdır. İki uygulama da [`Ortak/sahte-ornekler`](../Ortak/sahte-ornekler)
  dosyalarını test olarak çalıştırır.
- İmajlar ROM'un yanına değil, sistemin klasör seçicisinde seçilen klasöre yazılır.

## Derleme

Windows'ta `DERLE.bat`. [Android Studio](https://developer.android.com/studio) kurulu olmalı; JDK ve SDK onunla gelir.
Önce testler ve lint, sonra APK. Çıktı bu klasörde `PatchCheck.apk`; ara dosyalar
`%LOCALAPPDATA%\PatchCheck-Android` klasöründedir ve silinebilir. Başka yerde JDK 17 ve Android SDK ile
`./gradlew testDebugUnitTest assembleDebug`.

`Ortak` klasörü bu klasörün yanında durmalı: cihaz tabloları oradan APK'ya kopyalanır, testler oradaki dosyaları okur.

| Klasör | İçeriği |
|---|---|
| `app/src/main/java/.../cekirdek` | Dosya okuma ve hüküm. Android sınıfı kullanmaz, testler telefonsuz çalışır |
| `app/src/main/java/.../patchcheck` | Ekran, dosya seçici, metinler |
| `app/src/test` | Ortak örnekler, sıkıştırma ve paket testleri, çeviri denetimi |

Araçlar: Gradle 9.6.0, Android Gradle eklentisi 9.5.3, derleme SDK'sı API 35. Kitaplıklar: Commons Compress 1.28.0,
XZ for Java 1.12.

## İmza ve yayın

Yayın sürümleri tek anahtarla imzalanır; yerelde ve GitHub'da derlenen APK'lar birbirinin üzerine kurulur. Anahtar
kaybolursa aynı paket adıyla güncelleme yayımlanamaz.

| Ne | Nerede |
|---|---|
| `patchcheck-release.jks` | Bu klasör ve bilgisayar dışında bir yedek. Depoya girmez (`.gitignore`) |
| Parola | Parola yöneticisi; bu bilgisayar için ayrıca `PATCHCHECK_SIGNING_PASSWORD` kullanıcı ortam değişkeni |
| GitHub kopyası | Settings > Secrets and variables > Actions: `ANDROID_KEYSTORE_BASE64`, `ANDROID_SIGNING_PASSWORD` |
| `imza-sha256.txt` | Sertifikanın SHA-256 özeti. Gizli değildir, depoya girer |

- **İlk kurulum (bir kez):** `IMZA_ANAHTARI.bat`. Anahtarı (RSA 4096, 50 yıl) ve parolayı üretir, GitHub'a girilecek iki
  değeri sırayla panoya kopyalar. Var olan anahtarın üzerine yazmaz.
- **Yeni ya da sıfırlanmış bilgisayar:** `patchcheck-release.jks` dosyasını bu klasöre koyup aynı dosyayı çalıştırın.
  Yalnız parolayı sorar.
- **`DERLE.bat`:** anahtar ve parola varsa imzalı yayın sürümü, yoksa hata ayıklama sürümü derler; hangisi olduğunu yazar.
- **Yayın:** `versionCode` ve `versionName` artırılır, `CHANGELOG.md`'ye bölümü yazılır, `android-v<sürüm>` etiketi
  gönderilir. İş akışı APK'yı aynı anahtarla imzalar, sertifikasını `imza-sha256.txt` ile karşılaştırır ve sürümü açar.
  Özet tutmuyorsa yayımlamaz.

## Çeviri

Metinler `app/src/main/res/values/strings.xml` (İngilizce) ve `values-<dil>/strings.xml` dosyalarındadır. Yeni dosya, dili
uygulamaya ekler; içindeki değer yerlerinin tuttuğunu bir test denetler.

## Lisans

Apache License 2.0, Copyright 2026 Gürsu Bilişim. Kitaplıklar: [NOTICE](NOTICE).
