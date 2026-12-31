# PatchCheck: Android app

[Türkçe](README.tr.md) | [Main page](../README.md)

Checks on the phone whether a custom recovery image (OrangeFox, TWRP, LineageOS recovery) fits the ROM you are
going to install. Choose two files; it tells you in one sentence what to do.

The app only reads the files you choose, and writes images only if you ask it to. It does not need root, asks for no permission, does not use the
internet and does not flash anything.

## Use

1. Choose the ROM and the recovery. The app tells them apart by content and puts a file into the other box if
   you mixed them up. A bare image with an `ANDROID!` header can be either, so the box you choose decides.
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

A partly downloaded image, or one with a damaged ramdisk, gets an error, not a verdict. If only the padding at the end
is missing, the image counts as complete. A file of full size with changed contents (kernel, DTB) is not noticed.
Compare the SHA-256 when the publisher gives one.

**Copy report** and **Share report** give the result as plain text, with file names but without paths.

**Save the ROM's images** lists every image in the package with its size and lets you choose. The small ones needed
for root patching and going back (`boot`, `init_boot`, `vendor_boot`, `vendor_kernel_boot`, `recovery`, `dtbo`,
`vbmeta*`) are checked at first. The images go to a new folder named after the ROM inside the folder you choose; the
app remembers that folder. Each image is checked against the SHA-256 in the manifest (the zip's CRC for images at the
root of the zip). Existing files are not overwritten, and no unfinished file is left behind when you stop. Keep the app
open while it saves. Android does not allow the top level of the storage or the Download folder itself to be chosen;
create a folder in it.

Android 8.0 (API 26) or later, 32 and 64 bit. The boot image is unpacked to the app's cache folder and deleted when
reading ends.

## Differences from the Windows app

- The verdicts, colors and rule version are the same. Both apps run the files in
  [`Ortak/sahte-ornekler`](../Ortak/sahte-ornekler) as tests.
- Images are saved to a folder you choose in the system's folder picker, not next to the ROM.

## Build

`DERLE.bat` on Windows with [Android Studio](https://developer.android.com/studio) installed (it brings the JDK and
the SDK), or `./gradlew testDebugUnitTest assembleDebug` with JDK 17 and the Android SDK. The `Ortak` folder must be
next to this one: the device tables are copied from it into the APK, and the tests read it.

`app/src/main/java/.../cekirdek` holds the readers and the rules. It does not use Android classes, so the tests run
without a phone.

## Translations

Texts are in `app/src/main/res/values/strings.xml` (English) and `values-<language>/strings.xml`. A new file adds the
language to the app; a test checks that the placeholders match.

## License

Apache License 2.0, Copyright 2026 Gürsu Bilişim. Third-party notices: [NOTICE](NOTICE).
