# PatchCheck

[English](README.md)

Özel recovery imajının (OrangeFox, TWRP, LineageOS recovery) kurulacak ROM'a uyup uymadığını denetler.
İki dosya seçilir, uygulama ne yapılacağını tek cümleyle söyler. Dosyaları yalnızca okur, telefona hiçbir şey
flaşlamaz.

## İndirme

Son sürümler [Releases](https://github.com/Gursu-Bilisim/PatchCheck/releases) sayfasındadır:

- **Windows:** `windows-v…` sürümündeki zip. Klasöre çıkarıp `PatchCheck.exe`'yi açın.
  [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) gerekir.
- **Android:** `android-v…` sürümündeki APK. Android 8.0 ve sonrası, root gerekmez.

Her dosyanın yanında SHA-256 özeti (`.sha256`) vardır.

## Klasörler

| Klasör | İçeriği |
|---|---|
| [`Windows`](Windows/README.tr.md) | Windows uygulaması (C#, .NET 10): kullanım, derleme, sınırlar |
| [`Android`](Android/README.tr.md) | Android uygulaması (Java, Android 8.0 ve sonrası): kullanım, derleme, imza |
| [`Ortak`](Ortak/KURALLAR.md) | İki uygulamanın ortak kuralları, cihaz tabloları ve test örnekleri |

İki uygulama aynı dosya çiftine aynı hükmü verir. Kurallar numaralıdır; raporda kural sürümü yazar.

## Lisans

Apache License 2.0, Copyright 2026 Gürsu Bilişim. Ayrıntılar: [LICENSE](LICENSE), [NOTICE](NOTICE).
