# Changelog: Windows app

Release tags are `windows-v<version>`. The rule version is the number at the top of
[KURALLAR.md](../Ortak/KURALLAR.md).

## 0.3.4 - 2026-12-31

Rule version 2.

- An incomplete or damaged image is now reported as an error. Before, a partly downloaded `recovery.img` or `vendor_boot.img` could get a green verdict, because the parts that are read are at the start of the file. Zip and `payload.bin` packages were already checked. This includes downloads whose missing part is filled with zeros.
- A recovery whose ramdisk cannot be read no longer gets a green verdict based on its file name.
- Fixed: the menu text stayed small on a display with 150% scaling.

## 0.3.3 - 2026-12-31

First version in this repository. Rule version 1.

- Checks an OrangeFox, TWRP or LineageOS recovery against a ROM: device, kernel modules, compiler, Android version, security patch and fscrypt version.
- Reads OTA zips (`payload.bin` or `boot.img`), bare `payload.bin` and `boot.img`, recovery zips, `recovery.img`, `vendor_boot.img` (header v3 and v4) and Samsung tar files.
- Saves the images of a ROM package, with a list to choose from. Each image is verified.
- Turkish and English interface, light and dark theme.
- The About window links to the repository, releases and issues.
