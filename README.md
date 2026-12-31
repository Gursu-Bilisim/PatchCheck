# PatchCheck

[Türkçe](README.tr.md)

Checks whether a custom recovery image (OrangeFox, TWRP, LineageOS recovery) fits the ROM you are going to
install. Choose two files; it tells you in one sentence what to do. It only reads the files and does not flash
anything.

## Download

The latest versions are on the [Releases](https://github.com/Gursu-Bilisim/PatchCheck/releases) page:

- **Windows:** the zip of the `windows-v…` release. Extract it and open `PatchCheck.exe`.
  Needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- **Android:** the APK of the `android-v…` release. Android 8.0 or later, no root.

Every file comes with its SHA-256 hash (`.sha256`).

## Folders

| Folder | Contents |
|---|---|
| [`Windows`](Windows/README.md) | Windows app (C#, .NET 10): use, build, limits |
| [`Android`](Android/README.md) | Android app (Java, Android 8.0 and later): use, build, signing |
| [`Ortak`](Ortak/KURALLAR.md) | Shared rules (in Turkish), device tables and test files for both apps |

Both apps give the same verdict for the same pair of files. The rules are numbered, and the report names the
rule version.

## License

Apache License 2.0, Copyright 2026 Gürsu Bilişim. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
