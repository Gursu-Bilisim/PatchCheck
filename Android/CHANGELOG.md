# Changelog: Android app

Release tags are `android-v<version>`. The rule version is the number at the top of
[KURALLAR.md](../Ortak/KURALLAR.md).

## 0.1.1 - 2026-12-31

Rule version 2.

- An incomplete or damaged image is now reported as an error. Before, a partly downloaded `recovery.img` or `vendor_boot.img` could get a green verdict, because the parts that are read are at the start of the file. Zip and `payload.bin` packages were already checked. This includes downloads whose missing part is filled with zeros.
- A recovery whose ramdisk cannot be read no longer gets a green verdict based on its file name.

## 0.1.0 - 2026-12-31

First version. Rule version 1.

- Checks an OrangeFox, TWRP or LineageOS recovery against a ROM, with the same verdicts as the Windows app: device, kernel modules, compiler, Android version, security patch and fscrypt version.
- Reads OTA zips (`payload.bin` or `boot.img`), bare `payload.bin` and `boot.img`, recovery zips, `recovery.img`, `vendor_boot.img` (header v3 and v4) and Samsung tar files.
- Copies or shares the result as plain text.
- Saves the images of a ROM package to a folder you choose, with a list to select from. Each image is verified.
- Turkish and English, light and dark theme.
- Android 8.0 or later. No root, no permissions, no internet access. The app does not flash anything.
