# PatchCheck: Windows app

[Türkçe](README.tr.md) | [Main page](../README.md)

A Windows program that checks whether a custom recovery image (OrangeFox, TWRP, LineageOS recovery)
fits the ROM you are going to install. Choose two files; it tells you in one sentence what to do. It
only reads the files. It does not connect to the phone and does not flash anything.

An image that does not fit can have two results:

- **Android does not start.** On devices whose recovery lives in `vendor_boot` (for example bramble),
  when the kernel modules in the image do not fit the ROM kernel.
- **`/data` is not decrypted.** When the Android version or security patch of the recovery differs from
  the ROM's. A higher value is the more dangerous one: keymaster can upgrade the key, and the ROM can
  then no longer unlock its own data.

## Use

1. Drop the ROM and the recovery on the window, or use Choose. The program tells them apart by content.
   A bare image with an `ANDROID!` header can be either, so it asks.
2. Read the card:

| Color | Meaning |
|---|---|
| Green | The image fits this ROM. |
| Yellow | The recovery does not decrypt `/data`, or the case was not measured or lacks information. |
| Red | Do not flash. |

| Box | Accepted files |
|---|---|
| ROM | OTA zip (`payload.bin`, or `boot.img` at its root), a bare `payload.bin`, a bare `boot.img` |
| Recovery | OrangeFox zip and other zips with a `recovery.img`, `recovery.img`, `vendor_boot.img` (header v3 and v4), a Samsung tar with a `recovery.img` |

**Save the ROM's images** lists every image in the package with its size and lets you choose. The small ones
needed for root patching and going back (`boot`, `init_boot`, `vendor_boot`, `vendor_kernel_boot`,
`recovery`, `dtbo`, `vbmeta*`) are checked at first; large partitions such as `system` and device firmware are
not. The images go to a new folder named after the ROM. Each one is checked against the SHA-256 in the
manifest (the zip's CRC for images at the root of the zip). Existing files are not overwritten. Saving can
be stopped; no unfinished file is left behind.

**Copy report** puts the result on the clipboard as plain text, with file names but without paths.

## Build

`DERLE.bat`, or `dotnet build PatchCheck.csproj -c Release`, on Windows with the .NET 10 SDK. Running it
needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). No NuGet packages.

Tests: `dotnet run -c Release` in `Testler`, optionally followed by `-- <folder with ROMs>`.

## Rules

The [`Ortak`](../Ortak) (shared) folder holds what the Windows app and the planned Android app have in common: the full rules
([KURALLAR.md](../Ortak/KURALLAR.md), in Turkish), device tables and test files.

The rules come from `../Ortak/patch-check.ps1`; new rules are measured there first. The device tables are in
`../Ortak/cihazlar.json`; a `cihazlar.json` next to the exe replaces the built-in one. The differences
from the script are listed in [README.tr.md](README.tr.md#betikten-farklar). For
`vendor_boot` header v4 the program compares the symbol CRCs of the kernel modules; that rule was checked
with files only, not on a phone, so its best result is yellow unless the image is the ROM's own.

## License

Apache License 2.0, Copyright 2026 Gürsu Bilişim. The LZMA decoder is ported from the public domain
LzmaSpec source by Igor Pavlov.
