@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"

rem PATH'teki bir girdide cift tirnak varsa test sureci acilamaz: "Could not find or load main class Files\...".
rem Tirnaklar yalniz bu pencere icin silinir, bilgisayarin PATH ayari degismez.
set "PATH=%PATH:"=%"

rem Gradle 9.6 en az Java 17 ister. Android Studio 2026.2 ile gelen JDK Java 25.
rem Once Android Studio ile gelen JDK, sonra JAVA_HOME denenir; surumu uygun olan secilir.
set "SECILEN="
set "SECILEN_SURUM="
call :dene "%ProgramFiles%\Android\Android Studio\jbr"
if not defined SECILEN if defined JAVA_HOME call :dene "%JAVA_HOME%"
if defined SECILEN goto java_tamam
echo Uygun Java bulunamadi. Gradle 9.6 icin en az Java 17 gerekir.
if defined JAVA_HOME echo JAVA_HOME: %JAVA_HOME% - surum %SON_SURUM%
echo Android Studio kurun ya da JAVA_HOME'u Java 17 ya da sonrasi bir JDK'ya yonlendirin.
pause
exit /b 1

:java_tamam
set "JAVA_HOME=%SECILEN%"
echo Kullanilan Java: %JAVA_HOME% - surum %SECILEN_SURUM%

if not defined ANDROID_HOME (
    if exist "%LOCALAPPDATA%\Android\Sdk\platforms" set "ANDROID_HOME=%LOCALAPPDATA%\Android\Sdk"
)
if not defined ANDROID_HOME (
    echo Android SDK bulunamadi. Android Studio'yu bir kez acip SDK kurulumunu tamamlayin.
    pause
    exit /b 1
)
echo Kullanilan SDK: %ANDROID_HOME%

rem local.properties yolu ters bolu yerine duz bolu, iki noktanin onunde de ters bolu ister (C\:/...).
set "SDK_YOLU=%ANDROID_HOME:\=/%"
set "SDK_YOLU=%SDK_YOLU::=\:%"
> local.properties echo sdk.dir=%SDK_YOLU%

rem Gradle bu adresten indirilir (gradle-wrapper.properties). Indirme calismiyorsa zip dosyasini
rem gradle\wrapper klasorune koyun: asagida Gradle onbellegine kopyalanir, indirme gerekmez.
rem Klasor adi indirme adresinin MD5 ozetinden turetilir; adres degisirse bu da degismeli.
set "GRADLE_ZIP=gradle\wrapper\gradle-9.6.0-bin.zip"
set "GRADLE_EV=%USERPROFILE%\.gradle"
if defined GRADLE_USER_HOME set "GRADLE_EV=%GRADLE_USER_HOME%"
set "GRADLE_HEDEF=%GRADLE_EV%\wrapper\dists\gradle-9.6.0-bin\42k10rwplmzkhuboz9kdazi7s"
if exist "%GRADLE_ZIP%" if not exist "%GRADLE_HEDEF%\gradle-9.6.0-bin.zip" (
    mkdir "%GRADLE_HEDEF%" 2>nul
    copy /y "%GRADLE_ZIP%" "%GRADLE_HEDEF%\gradle-9.6.0-bin.zip" >nul
    echo Yerel Gradle zip dosyasi onbellege kopyalandi.
)

rem Yayin anahtari (patchcheck-release.jks) ve parolasi (PATCHCHECK_SIGNING_PASSWORD)
rem varsa imzali yayin surumu derlenir; GitHub Releases'tan kurulanla ayni anahtar, birbirinin uzerine
rem kurulur. Yoksa hata ayiklama anahtariyla. Anahtar ve parola kurulumu: IMZA_ANAHTARI.bat

rem Derleme ciktilari bu klasorun disinda durur: yolda Turkce harf varsa ("Windows programlari") Gradle'in test
rem sureci siniflari bulamaz. Bulut esitlemesi de binlerce ara dosyayla ugrasmaz. Silinebilir.
set "DERLEME=%LOCALAPPDATA%\PatchCheck-Android"

set "GOREV=assembleDebug"
set "CIKTI=%DERLEME%\outputs\apk\debug\app-debug.apk"
set "IMZA=hata ayiklama anahtari"
if exist "patchcheck-release.jks" if defined PATCHCHECK_SIGNING_PASSWORD (
    set "GOREV=assembleRelease"
    set "CIKTI=%DERLEME%\outputs\apk\release\app-release.apk"
    set "IMZA=yayin anahtari"
)
echo Imza: %IMZA%

rem Once testler (Ortak\sahte-ornekler dahil) ve lint, sonra APK
rem --no-daemon: acik kalmis Gradle sureci eski PATH ile calisir
call gradlew.bat --no-daemon "-PderlemeKlasoru=%DERLEME%" testDebugUnitTest lintDebug %GOREV%
if errorlevel 1 (
    echo.
    echo Derleme basarisiz. Hata yukarida.
    pause
    exit /b 1
)

rem copy salt okunur dosyanin uzerine yazmaz; once o ozellik kaldirilir. Dosya acik tutuluyorsa yine yazilamaz.
if exist "PatchCheck.apk" attrib -r "PatchCheck.apk"
copy /y "%CIKTI%" "PatchCheck.apk" >nul
if errorlevel 1 (
    echo.
    echo APK derlendi ama PatchCheck.apk uzerine yazilamadi. Dosyayi acik tutan programi kapatin
    echo ya da APK'yi buradan alin: "%CIKTI%"
    pause
    exit /b 1
)
echo.
echo Hazir (%IMZA%): %CD%\PatchCheck.apk
pause
exit /b 0

rem ---- :dene <jdk klasoru> ----------------------------------------------
rem java -version ciktisinin ilk satiri: openjdk version "21.0.8" 2025-07-15
:dene
if not exist "%~1\bin\java.exe" exit /b 0
set "SURUM="
for /f "tokens=3" %%v in ('call "%~1\bin\java.exe" -version 2^>^&1') do (
    if not defined SURUM set "SURUM=%%~v"
)
if not defined SURUM exit /b 0
set "SON_SURUM=%SURUM%"
set "ANA="
for /f "delims=." %%m in ("%SURUM%") do set "ANA=%%m"
if not defined ANA exit /b 0
if %ANA% GEQ 17 (
    set "SECILEN=%~1"
    set "SECILEN_SURUM=%SURUM%"
)
exit /b 0
