# PatchCheck kuralları

Kural sürümü: 2

| Sürüm | Değişen |
|---|---|
| 2 | Yarım ya da bozuk imaj hata sayılır ("Eksik imaj"). Uygulamalar: Windows 0.3.4, Android 0.1.1 |
| 1 | İlk sürüm. Uygulamalar: Windows 0.3.3, Android 0.1.0 |

Windows ve Android uygulamalarının ortak kuralları. İki uygulama aynı dosya çiftine aynı hüküm kodunu ve
rengi verir. Metinler ve arayüz serbesttir; kod, renk ve sıra değildir.

Kod ile bu belge çelişirse sorun `ISTEKLER.md`'ye yazılır; hangisinin doğru olduğuna ölçüm karar verir.

## Bu klasör

| Dosya | İçeriği |
|---|---|
| `KURALLAR.md` | Bu belge |
| `cihazlar.json` | Ölçüme dayanan cihaz tabloları; iki uygulamaya da olduğu gibi gömülür |
| `sahte-ornekler/` | Küçük sahte ROM ve recovery dosyaları ile `beklenen.json`; iki uygulamada da test olarak çalışır |
| `gercek-ornekler.json` | Gerçek ROM ve recovery adları, beklenen hüküm ve imaj özetleri |
| `patch-check.ps1` | Başlık v0-v3 kurallarının ölçüldüğü betik; v4'ü ve "Eksik imaj" denetimini bilmez |
| `ISTEKLER.md` | Sohbetler arası istekler; GitHub'a gitmez |

## Bir kural değişince

Bu klasörü Windows sohbeti değiştirir. Android ve ROM sohbetleri yalnız `ISTEKLER.md`'ye yazar; kuralda ya da örnekte
hata bulan, düzeltmek yerine istek açar. Elle eklenen örnek, Windows testlerinin bir sonraki üretiminde testten düşer.

1. Önce ölçülür: cihazda, betikle ya da en az gerçek dosyalarla. Nasıl ölçüldüğü buraya yazılır.
2. Bu belge ve kural sürümü değişir. Bir çiftin hükmünü değiştirmeyen düzeltmede sürüm artmaz.
3. Yeni durum için sahte örnek eklenir (Windows testleri üretir: `PatchCheck.Testler --ornek-yaz [klasör]`).
4. İki uygulama da örnekleri geçene kadar istek "bitti" olmaz. Raporda kural sürümü yazar; iki rapor farklıysa
   önce bu sayıya bakılır.

`cihazlar.json`'a cihaz eklemek de hükmü değiştirir, aynı yoldan yapılır.

## Hüküm kodları

| Kod | Renk | Anlamı |
|---|---|---|
| `Uyar` | Yesil | İmaj bu ROM'a uyuyor |
| `UyarYerTutucu` | Yesil | Recovery yer tutucu yama bildiriyor, bu cihazda ölçüldü |
| `RomaBagliDegil` | Yesil | Recovery `/data`'yı çözmüyor; ROM'un yamasına ve çekirdeğine bağlı değil |
| `YazmaCihaz` | Kirmizi | Recovery başka cihaz için |
| `YazmaCihazBilinmiyor` | Kirmizi | Recovery'nin cihazı okunamıyor, dosya adında da geçmiyor |
| `YazmaModul` | Kirmizi | Modüller başka çekirdek sürümü (v4'te başka KMI) için |
| `YazmaDerleyici` | Kirmizi | Çekirdek sürümü aynı, clang farklı: çekirdek yeniden derlenmiş |
| `YazmaSembol` | Kirmizi | v4: bazı modüllerin sembol CRC'si tutmuyor, yüklenmezler |
| `YazmaYuksek` | Kirmizi | Recovery'nin Android'i ya da yaması yüksek; ROM kendi `/data`'sını açamayabilir |
| `CozmezDusuk` | Sari | Recovery'nin Android'i ya da yaması düşük; `/data` çözülmez, anahtar değişmez |
| `CozmezFscrypt` | Sari | fscrypt sürümleri farklı |
| `YerTutucuOlculmedi` | Sari | Yer tutucu yama, bu cihazda ölçülmedi |
| `V4Olculmedi` | Sari | v4: dosyalarda çelişki yok, cihazda ölçülmedi |
| `AltSurumFarkli` | Sari | Android ana sürümü ve yama ayı aynı, alt sürüm farklı |
| `Belirsiz` | Sari | Karar için gereken bir değer okunamadı |

ROM'un cihazı bilinmiyorsa (çıplak `boot.img` ya da `payload.bin`) kod değişmez, Yesil renk Sari'ya iner.
Dosya okunamıyorsa hüküm verilmez, hata gösterilir (`beklenen.json`'da `Hata`).

## Hüküm sırası

1. **Cihaz.** ROM'un cihazı metadata'daki `pre-device`'tır; `|` ve `,` ile birden çok ad olabilir, büyük küçük
   harf ayrılmaz. Recovery'ninki eşleşmiyorsa `YazmaCihaz`. Okunamıyorsa dosya adında aranır; yoksa
   `YazmaCihazBilinmiyor`. ROM'un cihazı bilinmiyorsa bu adım atlanır.
2. **`noDecrypt`** tablosundaki cihaz: `RomaBagliDegil`. ROM seçilmeden de verilir.
3. **`vendor_boot` v3** (bramble'da ölçüldü): çekirdek sürümü ya da modül okunamıyorsa `Belirsiz`; sürüm
   farklıysa `YazmaModul`; clang farklıysa `YazmaDerleyici`; clang bir tarafta okunamıyorsa `Belirsiz`; sonra
   Android ve yama.
4. **`vendor_boot` v4** (yalnız dosyalarla denendi: `oriole`):
   1. ROM'un kendi `vendor_boot`'uyla birebir aynı (sondaki sıfırlar sayılmaz): `Uyar`. Yamaya bakılmaz.
   2. Çekirdek sürümü okunamıyor ya da GKI değilse `Belirsiz`; bir modülün KMI'si çekirdeğinkinden farklıysa
      `YazmaModul`. Sürümü okunamayan modül bu adımda atlanır.
   3. ROM'un v4 `vendor_boot`'u yoksa ya da okunamıyorsa `Belirsiz`.
   4. Modül adları, sayısı ve SHA-256'ları ROM'unkiyle aynıysa sembol denetimi atlanır. Değilse yapılır;
      uyuşmayan modül varsa `YazmaSembol`.
   5. Android ve yama: yüksekse `YazmaYuksek`, düşükse `CozmezDusuk`, kalanı (aynı, alt sürüm farklı,
      bilinmiyor) `V4Olculmedi`.
5. **`recovery` bölümü** (başlık `ANDROID!`): ikisinde de `/data` satırı okunmuş ve fscrypt değerleri farklıysa
   `CozmezFscrypt`; Android ve yama aynıysa recovery'nin ramdisk'i okunduysa `Uyar`, okunmadıysa `Belirsiz`; yama yılı
   2099 ve sonrasıysa yer tutucu kuralı; kalanı Android ve yama. Ramdisk, sıkıştırması tanınmıyorsa, boyu 0 ise ya da
   başlık v3 ve sonrasıysa okunmamış sayılır: cihaz o zaman yalnız dosya adından biliniyordur, yeşil verilmez.

**Android ve yama.** Yama ay olarak (`2026-10`), sürüm eşitlikte `a.b.c`, yüksek ve düşükte yalnız `a` olarak
karşılaştırılır. Bir tarafta sürüm ya da yama yoksa `Belirsiz`. İkisi de aynıysa uyar.
Android ana sürümü ya da yama ayı yüksekse `YazmaYuksek` (düşük olan öteki değere bakılmaz), düşükse
`CozmezDusuk`, yalnız alt sürüm farklıysa `AltSurumFarkli`. Bramble'da düşük yamada keymaster -62, ardından -38 verdi
ve anahtar değişmedi.

**Yer tutucu.** Cihaz `placeholderMetadataMeasured`'da ise, ya da ROM'un fstab'ı okunup metadata
şifrelemesi olmadığı görülmüşken `placeholderMeasured`'da ise `UyarYerTutucu`; değilse `YerTutucuOlculmedi`.

**Sembol denetimi (v4).** Yeni takım: recovery'nin `vendor_boot` modülleri ile ROM'un `vendor_dlkm`'inde olup
recovery'de adı bulunmayan modüller (`-` ve `_` aynı sayılır). Her modülün `__versions` bölümündeki (sembol, CRC) isteği:

- sembolü takımdan bir modül sunuyorsa doğru CRC onun `__crc_ad` sembolündeki değerdir;
- yalnız ROM'un `vendor_boot` modülleri sunuyorduysa sembol artık yoktur: uymaz;
- kalanını çekirdek sunar; doğru CRC, ROM'un kendi modüllerinin beklediği değerdir (önce `vendor_boot`, sonra
  `vendor_dlkm`).

Bir sembolü iki modül sunuyorsa recovery'ninki geçerlidir. Doğru CRC bilinmiyorsa ya da `vendor_dlkm` okunamadıysa modül
uymaz sayılmaz, karşılaştırmanın eksik olduğu yazılır. İlk uyuşmayan sembolde modülün denetimi biter.

## Eksik imaj

Aşağıdakilerden biri olursa hüküm verilmez, `Hata` döner. ROM'un imajı için de recovery için de geçerlidir. Denetim, okunan
değerlerden önce gelir: okunan bölümler dosyanın başında durduğu için sonu eksik bir imaj yoksa `Uyar` alabilir.

1. **Bölümler dosyaya sığmıyor.** Başlıktaki her bölüm bir sayfanın başında durur, bir öncekinin sayfaya yuvarlanmış
   boyundan sonra gelir. Boyu 0 olan atlanır. Bir bölümün başlangıcı artı boyu dosyanın boyunu aşıyorsa imaj eksiktir.
   Sıra, parantezde boyun ofseti:
   - `ANDROID!` v0-v2, sayfa ofset 36: çekirdek (8), ramdisk (16), second (24), Samsung DT (40, yalnız değer 4'ten
     büyükse), recovery_dtbo (1632, v1 ve v2), DTB (1648, v2). Sayfa 0 ise bu denetim atlanır.
   - `ANDROID!` v3 ve v4, sayfa 4096: çekirdek (8), ramdisk (12), imza (1580, v4).
   - `VNDRBOOT`, sayfa ofset 12, ilk bölüm sayfaya yuvarlanmış başlıktan sonra: ramdisk (24), DTB (2100), v4'te parça
     tablosu (2112) ve bootconfig (2124).
2. **Bir bölüm baştan sona sıfır.** Bazı indiriciler dosyanın yerini baştan ayırır; yarıda kalan indirmede boy tamdır, eksik yer
   sıfırdır. 1. maddedeki bölümlerden biri yalnız 0 baytlarından oluşuyorsa imaj eksiktir. Tek
   ayrık durum `ANDROID!` v4'ün imza alanıdır: imzasız derlemede sıfır olabilir, yalnız dosyaya sığmasına bakılır.
3. **Ramdisk açılamıyor.** Tanınan sıkıştırmada çözücü hata veriyor. Çözücü bölümün bittiği yerden ötesini okumamalı:
   sonraki dolguyu okursa yarım bir LZ4 bloğunu tam sanar. LZ4'te 0 uzaklığı geçersizdir, hata sayılır. `vendor_boot`'ta
   açılan veri cpio değilse de (v4'te herhangi bir parça) açılamamış sayılır. v3 ve v4 `ANDROID!` ramdisk'i açılmaz.
4. **Ramdisk yarıda bitiyor.** Açılan veri 110 bayttan (bir cpio kaydının başlığı) kısaysa, sıkıştırma tanınsın tanınmasın,
   yarımdır. Uzunsa ve cpio ile (`07070`) başlıyorsa `TRAILER!!!` kaydına ulaşılmalıdır; kayıt dosyanın sonunu aşıyorsa,
   sıradaki kayıt `07070` ile başlamıyorsa ya da veri bitiyorsa yarımdır. v4'te her parça için ayrı bakılır. Arşiv bu yüzden
   sonuna kadar gezilir, aranan dosyalar bulununca durulmaz.

Hata sayılmayanlar: son bölümden sonraki dolgunun eksik olması (imaj onsuz da tamdır, bazı araçlar yazmaz), en az
110 bayt olup cpio ile başlamayan `ANDROID!` ramdisk'i (tanınmayan sıkıştırma; "Hüküm sırası" 5) ve çekirdeğin açılamaması (sürümü bilinmiyor sayılır).

LZ4 legacy çözücüsü sığmayan blokta durur, hata vermez. Çekirdeğin sonunda açılmış boyu yazan 4 bayt da böyle görünür, bu
yüzden blok yürüyüşüne ayrı bir hata konmadı; yarım ramdisk'i 4. madde yakalar. Bazı gzip kitaplıkları da kesik akışta
hata vermez (.NET), bazıları verir (Java); iki yol da `Hata`'dır.

Bilinen sınırlar, bilerek bırakıldı:
- Sıfırlar en son bölümün içinde başlıyorsa (çoğunlukla DTB, imajın %0,3 ile %3'ü) görülmez. Sağlam imajlarda da bölüm sonunda sıfır
  bulunur (ölçülen en çok 45420 bayt, çekirdekte), kesin bir eşik yoktur.
- Boyu tam, içeriği değişmiş dosya (çekirdek, DTB, LZ4 ramdisk'in içindeki bir dosya) görülmez: LZ4 legacy'de ve başlıkta
  güvenilir bir özet yoktur. gzip'in kendi özeti olduğu için orada görülür.

Ölçüm (31.12.2026): elde olan ROM, recovery ve yedeklerdeki birbirinden farklı 96 imajda (v0-v4, Samsung DT, gzip, LZMA, LZ4 legacy)
bölümlerin hepsi dosyaya sığıyor, hiçbiri baştan sona sıfır değil, açılan ramdisk'lerin hepsi `TRAILER!!!` ile bitiyor. Denetimsiz sürüm, %20'sinde kesilen
`OrangeFox-tucana-v2026.11.09` imajına `Uyar` veriyordu; şimdi %79'a kadar `Hata`, son bölümün bittiği yerden sonra `Uyar`.

## Dosyalardan okunanlar

- **Tanıma:** uzantıya değil içeriğe bakılır.
- **ROM zip:** kökte `boot.img` varsa o, yoksa `payload.bin` okunur. `META-INF/com/android/metadata`:
  `pre-device`, `post-security-patch-level`, `post-sdk-level`. ROM'un cihazı `boot.img`'den okunmaz.
- **Recovery:** kökteki `recovery.img`, yoksa başlığı `ANDROID!` ya da `VNDRBOOT` olan ilk `.img`; Samsung
  tar'ında `recovery.img` ya da `vendor_boot.img` (`.lz4` olabilir). Çıplak `ANDROID!` imajının ROM mu recovery
  mi olduğu sorulur.
- **`payload.bin`:** `CrAU`, sürüm (8 bayt, big-endian), manifest boyu (8), imza boyu (4), manifest, imza, veri.
  Manifest: alan 3 blok boyu, alan 13 bölümler (1 ad, 7 bilgi: 1 boyut, 2 SHA-256; 8 işlem: 1 tür, 2 ofset, 3
  uzunluk, 6 hedef aralık). İşlemler: 0 ham, 1 bzip2, 8 xz, 6 ve 7 sıfır; başkası artımlı pakettir. SHA-256
  yoksa ya da tutmazsa hüküm yok.
- **`ANDROID!`:** başlık sürümü ofset 40 (4'ten büyükse Samsung `--dt`: v0). `os_version` ofset 44, v3 ve
  sonrasında 16. Alt 11 bit yamadır (alt 4 bit ay, üstü 2000'den sonraki yıl); Android `a` = 25-31, `b` = 18-24,
  `c` = 11-17. bitler. 0 ise boştur: ROM'da metadata'daki yama ve `post-sdk-level` kullanılır (30: 11, 31-32:
  12, 33 ve sonrası: eksi 20). Çekirdek ofset 8 boy, v3+ sayfa 4096, öncesinde ofset 36. Ramdisk (boy ofset 16)
  yalnız v0-v2'de okunur; v3 ve sonrasında cihaz adı ve fstab bilinmez.
- **Çekirdek sürümü ve clang:** açılmış çekirdekte `Linux version <sürüm> (` yazısı; clang, sonraki 400 bayt
  içindeki `clang version ` yazısından sonra gelen rakam ve noktalardır.
- **`VNDRBOOT`:** sayfa 12, ramdisk boyu 24, başlık boyu 2096. v4'te ayrıca DTB boyu 2100, parça sayısı 2116,
  girdi boyu 2120; parça tablosu DTB'den sonraki sayfada (boy, ofset, tür: 1 platform, 2 recovery, 3 dlkm). Her
  parça ayrı sıkıştırılmıştır. Android `ro.build.version.release`, yama `ro.build.version.security_patch`
  (`prop.default`); eksik alt sürüm 0 sayılır. `prop.default` yoksa recovery için hata, ROM'un kendi
  `vendor_boot`'u için "yok" sayılır.
- **v3 modülleri:** `lib/modules/` altındaki `.ko` dosyaları; ilk bulunan `vermagic=` ve ilk bulunan `clang
  version `.
- **Cihaz adı:** `prop.default` (boot ve recovery'de `default.prop` da olur) içinde sırayla `ro.product.device`,
  `ro.product.system.device`, `ro.product.vendor.device`; `generic` ile başlayan değer atlanır.
- **fstab** (v0-v2): ROM'da ramdisk'in `first_stage_ramdisk/`, `system/etc/`, `etc/`, `vendor/etc/`
  klasörlerinde ya da kökünde ilk `fstab.*`; recovery'de `system/etc/`, `etc/` ya da kökte ilk `recovery.fstab`.
  İkinci sütunu `/data` olan satırların beşinci sütunu okunur. fscrypt değeri: `fileencryption=` yoksa `none`,
  hepsinde `:v2` varsa `v2`, hiçbirinde yoksa `v1`, karışıksa `mixed`. `metadata_encryption` ya da
  `keydirectory=` ile başlayan seçenek varsa metadata şifreleme.
- **KMI:** `6.1.162-android14-11-...` içinden `6.1-android14-11`.
- **`vendor_dlkm`:** ext4. Dosyalar parçalıdır, extent'ler izlenmeli; ELF imzası aramak `oriole`'de 323 modülün
  15'ini kaçırdı. erofs ise okunmaz, karşılaştırma eksik sayılır.
- **Sıkıştırma:** LZ4 legacy, LZ4 frame, gzip, LZMA.

## Android uygulaması için notlar

- İlk sürüm rootsuz: dosyalar Storage Access Framework ile seçilir. SAF dosya yolu vermez,
  `java.util.zip.ZipFile` ise yol ister. Commons Compress `ZipFile`, `SeekableByteChannel` kabul eder; kanal,
  `ParcelFileDescriptor`'dan açılır.
- İmajlar 64-128 MB'tır, uygulama belleği bu kadar diziyi birkaç kez taşımaz. İmajlar uygulamanın önbellek
  klasörüne yazılıp `FileChannel.map` ile okunmalı, iş bitince silinmeli.
- xz için `org.tukaani:xz`, bzip2 ve LZ4 frame için Commons Compress, legacy LZ4 blokları için küçük bir çözücü
  gerekir.
- `sahte-ornekler` JVM birim testinde telefon olmadan çalışır; okuma ve hüküm kodu Android sınıflarına
  bağlanmamalı.
- Root varsa etkin slottaki `vendor_boot` ya da `recovery` doğrudan okunabilir. Uygulama hiçbir şey yazmaz.
