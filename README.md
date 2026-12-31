# PatchCheck

[Türkçe](README.tr.md)

Checks whether a custom recovery image (OrangeFox, TWRP, LineageOS recovery) fits the ROM you are going to
install. Choose two files; it tells you in one sentence what to do. It only reads the files and does not flash
anything.

| Folder | Contents |
|---|---|
| [`Windows`](Windows/README.md) | Windows app (C#, .NET 10): use, build, limits |
| [`Android`](Android/README.md) | Android app (Java, Android 8.0 and later): use, build, signing |
| [`Ortak`](Ortak/KURALLAR.md) | Shared rules (in Turkish), device tables and test files for both apps |

Both apps give the same verdict for the same pair of files. The rules are numbered, and the report names the
rule version.

## License

Apache License 2.0, Copyright 2026 Gürsu Bilişim. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
