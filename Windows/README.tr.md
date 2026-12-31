# PatchCheck: Windows uygulaması

[English](README.md) | [Ana sayfa](../README.tr.md)

Özel recovery imajının (OrangeFox, TWRP, LineageOS recovery) kurulacak ROM'a uyup uymadığını
denetleyen Windows programı. İki dosya seçilir, program ne yapılacağını tek cümleyle söyler.
Dosyaları yalnızca okur; telefona bağlanmaz ve hiçbir şey yazmaz.

Uymayan imajın iki sonucu olabilir:

- **Android açılmaz.** Recovery'si `vendor_boot` içinde olan cihazlarda (örneğin bramble) imajdaki
  çekirdek modülleri ROM'un çekirdeğine uymazsa.
- **`/data` çözülmez.** Recovery'nin Android sürümü ya da güvenlik yaması ROM'unkinden farklıysa.
  Yüksek değer daha tehlikelidir: keymaster anahtarı yükseltebilir ve ROM kendi verisini açamaz.

## Kullanım

1. ROM'u ve recovery'yi pencereye bırakın ya da Seç ile gösterin. Hangisinin hangisi olduğu içeriğinden
   anlaşılır. Başlığı `ANDROID!` olan çıplak imaj boot da recovery de olabilir, program sorar.
2. Kartı okuyun:

| Renk | Anlamı |
|---|---|
| Yeşil | İmaj bu ROM'a uyuyor. |
| Sarı | Recovery `/data`'yı çözmez, ya da sonuç ölçülmemiştir veya eksik bilgi vardır. |
| Kırmızı | Yazmayın. |

| Kutu | Kabul edilen dosyalar |
|---|---|
| ROM | OTA zip'i (`payload.bin` ya da kökünde `boot.img`), çıplak `payload.bin`, çıplak `boot.img` |
| Recovery | OrangeFox zip'i ve içinde `recovery.img` olan öteki zip'ler, `recovery.img`, `vendor_boot.img` (başlık v3 ve v4), içinde `recovery.img` olan Samsung tar'ı |

**ROM'un imajlarını kaydet** düğmesi paketteki bütün imajları boyutlarıyla listeler; istenenler seçilir. Root
yaması ve geri dönüş için gereken küçük imajlar (`boot`, `init_boot`, `vendor_boot`, `vendor_kernel_boot`,
`recovery`, `dtbo`, `vbmeta*`) işaretli gelir; `system` gibi büyük bölümler ve cihaz yazılımı işaretsizdir.
İmajlar, seçilen yerde ROM'un adını taşıyan yeni bir klasöre yazılır. Her imaj manifest'teki SHA-256 ile (zip'in
kökünde duran imajlar CRC ile) doğrulanır, var olan dosyanın üzerine yazılmaz. Kaydetme durdurulabilir; yarım
dosya bırakılmaz.

**Raporu kopyala** sonucu düz metin olarak panoya alır; dosya yolları yazılmaz, yalnızca adları.

## Derleme

.NET 10 SDK kurulu Windows'ta `DERLE.bat`. Çıktı: `bin\Release\net10.0-windows\PatchCheck.exe`. Çalışan
bilgisayarda [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) gerekir. Ek
NuGet paketi yok.

## Testler

`TEST.bat` kuralları küçük sahte imajlarla sınar. ROM'ların ve recovery'lerin durduğu klasör `TEST.bat`
üzerine bırakılırsa `..\Ortak\gercek-ornekler.json` içindeki gerçek dosyalar da sınanır; bulunmayan dosya atlanır.

31.12.2026'da dokuz gerçek ROM ve recovery çifti, 9 MB'ta kesilmiş bir `payload.bin` ve
lineage-24.0-20261226 bramble paketinden çıkan üç imajın SHA-256 değerleri tuttu. Aynı gün
`..\Ortak\patch-check.ps1` ile 69 dosya çifti karşılaştırıldı, çelişen hüküm çıkmadı.

## Kurallar

Kuralların tam metni [Ortak/KURALLAR.md](../Ortak/KURALLAR.md) içindedir. Kural sürümü Hakkında penceresinde ve raporda yazar.

Kuralların kaynağı `..\Ortak\patch-check.ps1` betiğidir (SHA-256
`c41cffcb2161f5009040436a1a84426673b79aeb4953e8739a7ad58286a5ccf7`). Yeni kural önce betikte ölçülür.
`Cekirdek\FoxUnpack3.cs` ve `Cekirdek\FoxPayload2.cs` betikteki blokların aynısıdır.

Ölçüme dayanan cihaz tabloları `..\Ortak\cihazlar.json` içindedir ve exe'ye gömülür. Exe'nin yanına bir
`cihazlar.json` konursa o okunur; yeni ölçülen cihaz böyle, derlemeden eklenir.

### Betikten farklar

| Durum | Betik | PatchCheck |
|---|---|---|
| `pre-device` içinde `\|` ile ayrılmış birden çok ad | tek ad sayılır | her biri karşılaştırılır |
| `vendor_boot` başlık v4 | hata, hüküm yok | dosyalar karşılaştırılır (aşağıda) |
| Boot başlığında Android sürümü ve yama yok | uymaz | paketin metadata'sından alınır; o da yoksa hüküm yok |
| `recovery` bölümü, yaması ya da Android'i ROM'unkinden yüksek | uymaz (sarı) | yazma (kırmızı) |
| Yer tutucu yama, ölçülmemiş cihaz, ROM metadata şifrelemeli ya da fstab okunamıyor | uymaz (sarı) | ölçülmedi (sarı), anahtar uyarısıyla |
| Zip'teki imajın CRC'si tutmuyor | denetlenmez | hata, hüküm yok |
| İmaj yarım inmiş ya da ramdisk'i bozuk | okunan bölümle hüküm verir | hata, hüküm yok |
| Recovery'nin ramdisk'i okunamıyor (tanınmayan sıkıştırma) | uyar diyebilir | en iyi hâlde sarı |
| Samsung tar'ı | okunmaz | okunur |

### vendor_boot başlık v4

v4 kullanan GKI cihazlarda modüllerin sürüm yazısı ROM'un kendi paketinde bile çekirdeğinkiyle tutmaz
(lineage-24.0-20261228 `oriole`: 204 modülden yalnız biri aynı). Bu yüzden v3'ün kuralı kullanılmaz:

1. İmaj, ROM'un kendi `vendor_boot`'uyla birebir aynıysa: uyar.
2. Modüllerin KMI sürümü (örneğin `6.1-android14-11`) çekirdeğinkinden farklıysa: yazma.
3. Recovery'nin modülleri ile ROM'un `vendor_dlkm` modülleri birlikte denetlenir. Birinin beklediği sembol
   CRC'si, sembolü sunanınkinden farklıysa çekirdek o modülü yüklemez: yazma.
4. Çelişki yoksa Android sürümü ve yama karşılaştırılır. Sonuç en iyi hâlde sarıdır: "dosyalar tutuyor,
   telefonda ölçülmedi".

Project Infinity-X 3.12 ile lineage-24.0-20261228 `oriole` arasında, iki yönde de üç modül
tutmuyor: `google_ccd`, `google_dock`, `max77779-fg-i2c`.

### Sınırlar

- Yarım inmiş imaj, başlığında yazan bölümler eksikse yakalanır. Yalnız sondaki dolgu eksikse imaj tam sayılır. Boyu tam
  olup içeriği değişmiş dosya (çekirdek, DTB) görülmez. Yayıncı SHA-256 veriyorsa onu karşılaştırın.
- v4 kuralı yalnızca dosyalarla denendi, cihazda ölçülmedi. Yalnızca recovery parçası (`.cpio`) içeren
  OrangeFox zip'leri okunmaz. `vendor_dlkm` ext4 değilse (erofs) karşılaştırma eksik kalır ve bu yazılır.
- `noDecrypt` tablosu cihaz adına bakar. O cihaz için başka birinin yaptığı, `/data`'yı çözen bir recovery de
  aynı hükmü alır.

## Klasörler

- `Cekirdek/`: dosya tanıma, imaj okuma, hüküm, dil.
- `Arayuz/`: pencere, dosya kutusu, hüküm kartı, tema.
- `../Ortak/`: Windows ve Android uygulamalarının ortak dosyaları: kurallar (`KURALLAR.md`), cihaz tabloları, örnek
  dosyalar, `patch-check.ps1`.
- `Diller/`: çeviriler (`tr.po`), şablon ve şablonu üreten betik. Koddaki metinler İngilizcedir.
- `Simge/`: simge ve onu üreten betik.
- `Testler/`: ayrı test projesi.

Ayarlar `%LOCALAPPDATA%\PatchCheck\ayarlar.json` dosyasındadır.

## Lisans

Apache License 2.0, Copyright 2026 Gürsu Bilişim. LZMA çözücü, Igor Pavlov'un kamu malı LzmaSpec
kaynağından uyarlanmıştır.
