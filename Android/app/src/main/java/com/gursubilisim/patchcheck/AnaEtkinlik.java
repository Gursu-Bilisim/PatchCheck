package com.gursubilisim.patchcheck;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.text.TextUtils;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;
import android.widget.Toast;

import com.gursubilisim.patchcheck.Oturum.Rol;
import com.gursubilisim.patchcheck.Oturum.Secim;
import com.gursubilisim.patchcheck.cekirdek.Hukum;
import com.gursubilisim.patchcheck.cekirdek.HukumVerici;
import com.gursubilisim.patchcheck.cekirdek.ImajKaydedici;
import com.gursubilisim.patchcheck.cekirdek.Metin;
import com.gursubilisim.patchcheck.cekirdek.PaketImaji;
import com.gursubilisim.patchcheck.cekirdek.Renk;

import java.util.List;

/** Tek ekran: iki dosya kutusu ve sonuç kartı. */
public final class AnaEtkinlik extends Activity implements Oturum.Izleyen {
    private static final String DEPO = "https://github.com/Gursu-Bilisim/PatchCheck";
    /** Dosya seçme istekleri Rol sırasını kullanır. */
    private static final int IMAJ_SEC = 10;

    private Oturum oturum;
    private Hukum hukum;

    @Override
    protected void onCreate(Bundle durum) {
        super.onCreate(durum);
        setContentView(R.layout.ana);
        Kenarlar.uygula(this, findViewById(R.id.kok), findViewById(R.id.govde));

        oturum = (Oturum) getLastNonConfigurationInstance();
        boolean yeni = oturum == null;
        if (yeni) oturum = new Oturum(this);
        oturum.izle(this);
        if (yeni && durum != null) {
            // Uygulama arka planda kapatılmış: seçilen dosyalar yeniden okunur
            oturum.ayrintiAcik = durum.getBoolean("ayrinti");
            for (Rol r : Rol.values()) {
                String s = durum.getString(r.name());
                if (s != null) oturum.sec(Uri.parse(s), r);
            }
        }

        for (Rol r : Rol.values()) {
            View k = kutu(r);
            ((TextView) k.findViewById(R.id.rol)).setText(r == Rol.ROM ? R.string.rom : R.string.recovery);
            Button sec = k.findViewById(R.id.sec), kaldir = k.findViewById(R.id.kaldir);
            sec.setContentDescription(getString(r == Rol.ROM ? R.string.rom_sec : R.string.recovery_sec));
            sec.setOnClickListener(v -> dosyaSec(r));
            k.findViewById(R.id.degistir).setOnClickListener(v -> dosyaSec(r));
            kaldir.setOnClickListener(v -> oturum.kaldir(r));
        }
        kutu(Rol.RECOVERY).findViewById(R.id.imajlar).setVisibility(View.GONE);
        kutu(Rol.ROM).findViewById(R.id.imaj_kaydet).setOnClickListener(v -> {
            if (oturum.kayit() == null) oturum.imajlariListele();
            else oturum.kaydetmeyiDurdur();
        });
        findViewById(R.id.hakkinda).setOnClickListener(v -> hakkinda());
        findViewById(R.id.kopyala).setOnClickListener(v -> kopyala());
        findViewById(R.id.paylas).setOnClickListener(v -> paylas());
        findViewById(R.id.ayrinti).setOnClickListener(v -> {
            oturum.ayrintiAcik = !oturum.ayrintiAcik;
            ayrintilar();
        });
        ((View) findViewById(R.id.serit).getParent()).setClipToOutline(true);
        degisti();
    }

    @Override
    public Object onRetainNonConfigurationInstance() {
        return oturum;
    }

    @Override
    protected void onSaveInstanceState(Bundle b) {
        super.onSaveInstanceState(b);
        b.putBoolean("ayrinti", oturum.ayrintiAcik);
        for (Rol r : Rol.values()) if (oturum.secim(r) != null) b.putString(r.name(), oturum.secim(r).uri.toString());
    }

    @Override
    protected void onDestroy() {
        if (isChangingConfigurations()) oturum.izle(null);
        else oturum.kapat();
        super.onDestroy();
    }

    // ------------------------------------------------------------------ dosya seçme

    private void dosyaSec(Rol r) {
        // Zip ve imajların türü sağlayıcıya göre değişir, bu yüzden süzülmez; dosya içeriğinden tanınır
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*");
        try {
            startActivityForResult(i, r.ordinal());
        } catch (ActivityNotFoundException e) {
            bildirim(getString(R.string.dosya_secici_yok));
        }
    }

    @Override
    protected void onActivityResult(int istek, int sonuc, Intent veri) {
        super.onActivityResult(istek, sonuc, veri);
        if (sonuc != RESULT_OK || veri == null || veri.getData() == null) return;
        if (istek == IMAJ_SEC) oturum.imajlariKaydet(veri.getData(), veri.getStringExtra(ImajEtkinlik.ALT_KLASOR), veri.getStringArrayListExtra(ImajEtkinlik.SECILEN));
        else oturum.sec(veri.getData(), Rol.values()[istek]);
    }

    @Override
    public void dosyaHatasi(String ad, Oturum.Hata h) {
        if (isFinishing()) return;
        new AlertDialog.Builder(this)
                .setTitle(ad == null ? getString(R.string.adsiz) : ad)
                .setMessage(h.yaz(this))
                .setPositiveButton(R.string.kapat, null)
                .show();
    }

    @Override
    public void otekiKutuyaKondu(Rol rol) {
        bildirim(getString(rol == Rol.ROM ? R.string.rom_kutusuna : R.string.recovery_kutusuna));
    }

    private void bildirim(String s) {
        Toast.makeText(this, s, Toast.LENGTH_LONG).show();
    }

    // ------------------------------------------------------------------ gösterme

    private View kutu(Rol r) {
        return findViewById(r == Rol.ROM ? R.id.rom_kutusu : R.id.recovery_kutusu);
    }

    @Override
    public void degisti() {
        for (Rol r : Rol.values()) kutuyuGoster(r);
        kayitIlerledi();
        hukum = oturum.hukum();
        Secim rom = oturum.secim(Rol.ROM), rec = oturum.secim(Rol.RECOVERY);
        StringBuilder hatalar = new StringBuilder();
        for (Secim s : new Secim[]{rom, rec})
            if (s != null && s.hata != null) hatalar.append(hatalar.length() == 0 ? "" : "\n\n").append(ad(s)).append(": ").append(s.hata.yaz(this));

        if (oturum.okunuyor()) bilgi(R.string.okunuyor, getString(R.string.okunuyor_aciklama), false);
        else if (hatalar.length() > 0) bilgi(R.string.sonuc_yok, hatalar.toString(), true);
        else if (hukum != null) hukmuGoster();
        else if (rec != null) bilgi(R.string.simdi_rom, getString(R.string.simdi_rom_aciklama), false);
        else if (rom != null) bilgi(R.string.simdi_recovery, null, false);
        else bilgi(R.string.baslangic, getString(R.string.baslangic_aciklama), false);
        findViewById(R.id.ilerleme).setVisibility(oturum.okunuyor() ? View.VISIBLE : View.GONE);
    }

    private String ad(Secim s) {
        return s.ad == null ? getString(R.string.adsiz) : s.ad;
    }

    private void kutuyuGoster(Rol r) {
        Secim s = oturum.secim(r);
        View k = kutu(r);
        TextView dosya = k.findViewById(R.id.dosya), bilgi = k.findViewById(R.id.bilgi);
        boolean dolu = s != null;
        dosya.setVisibility(dolu ? View.VISIBLE : View.GONE);
        k.findViewById(R.id.sec).setVisibility(dolu ? View.GONE : View.VISIBLE);
        k.findViewById(R.id.degistir).setVisibility(dolu ? View.VISIBLE : View.GONE);
        k.findViewById(R.id.kaldir).setVisibility(dolu ? View.VISIBLE : View.GONE);
        bilgi.setTextColor(getColor(dolu && s.hata != null ? R.color.hata_metni : R.color.sonuk_metin));
        if (!dolu) {
            bilgi.setText(r == Rol.ROM ? R.string.rom_ipucu : R.string.recovery_ipucu);
            return;
        }
        dosya.setText(ad(s));
        k.findViewById(R.id.kaldir).setContentDescription(getString(R.string.kapat_x, ad(s)));
        if (s.hata != null) bilgi.setText(s.hata.yaz(this));
        else if (s.okunuyor) bilgi.setText(R.string.okunuyor);
        else if (s.rom != null) bilgi.setText(ozet(s.rom.cihaz(), s.rom.androidAna(), s.rom.yama()));
        else bilgi.setText(ozet(s.recovery.imaj().cihaz(), s.recovery.imaj().androidAna(), s.recovery.imaj().yamaTarihi()));
        bilgi.setVisibility(bilgi.length() == 0 ? View.GONE : View.VISIBLE);
    }

    // ------------------------------------------------------------------ imaj kaydetme

    @Override
    public void kayitIlerledi() {
        View k = kutu(Rol.ROM);
        Oturum.Kayit kayit = oturum.kayit();
        Secim s = oturum.secim(Rol.ROM);
        boolean suruyor = kayit != null, var = s != null && s.rom != null && s.rom.imajlariKaydedilebilir();
        k.findViewById(R.id.imajlar).setVisibility(suruyor || var ? View.VISIBLE : View.GONE);
        TextView durum = k.findViewById(R.id.kayit_durumu);
        ProgressBar ilerleme = k.findViewById(R.id.kayit_ilerlemesi);
        Button dugme = k.findViewById(R.id.imaj_kaydet);
        durum.setVisibility(suruyor ? View.VISIBLE : View.GONE);
        ilerleme.setVisibility(suruyor ? View.VISIBLE : View.GONE);
        dugme.setText(suruyor ? R.string.imaj_durdur : R.string.imajlari_kaydet);
        dugme.setEnabled(!suruyor || !kayit.durduruluyor);
        if (suruyor) {
            durum.setText(kayit.durduruluyor ? getString(R.string.imaj_durduruluyor)
                    : getString(R.string.imaj_kaydediliyor, String.valueOf(kayit.yuzde)) + "\n" + getString(R.string.imaj_acik_kalsin));
            ilerleme.setProgress(kayit.yuzde);
        }
        // Ekran kapanınca sistem uygulamayı durdurabilir
        if (suruyor) getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        else getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }

    @Override
    public void imajlariSec(List<PaketImaji> l, String altKlasor) {
        startActivityForResult(ImajEtkinlik.niyet(this, l, altKlasor), IMAJ_SEC);
    }

    @Override
    public void kaydetmeBitti(String klasor, ImajKaydedici.Sonuc sonuc, Oturum.Hata hata) {
        if (isFinishing()) return;
        if (sonuc == null && hata == null) {
            bildirim(getString(R.string.imaj_durduruldu));
            return;
        }
        StringBuilder s = new StringBuilder(hata != null ? hata.yaz(this) : klasor);
        if (sonuc != null && !sonuc.yazilan.isEmpty()) s.append("\n\n").append(getString(R.string.imaj_kaydedildi, TextUtils.join(", ", sonuc.yazilan)));
        if (sonuc != null && !sonuc.duran.isEmpty()) s.append("\n\n").append(getString(R.string.imaj_duran, TextUtils.join(", ", sonuc.duran)));
        new AlertDialog.Builder(this).setTitle(R.string.imaj_baslik).setMessage(s).setPositiveButton(R.string.kapat, null).show();
    }

    // ------------------------------------------------------------------

    private String ozet(String cihaz, int android, String yama) {
        StringBuilder s = new StringBuilder(cihaz == null ? "" : cihaz);
        if (android > 0) s.append(s.length() == 0 ? "" : ", ").append("Android ").append(android);
        if (yama != null) s.append(s.length() == 0 ? "" : ", ").append(getString(R.string.yama, yama));
        return s.toString();
    }

    /** Hüküm olmayan durumlar: başlangıç, okuma sürüyor, hata. */
    private void bilgi(int baslik, String aciklama, boolean hata) {
        findViewById(R.id.serit).setVisibility(hata ? View.VISIBLE : View.GONE);
        findViewById(R.id.serit).setBackgroundColor(getColor(R.color.kirmizi));
        findViewById(R.id.isaret).setVisibility(View.GONE);
        findViewById(R.id.hukum_dugmeleri).setVisibility(View.GONE);
        basligiYaz(getString(baslik), hata ? R.color.hata_metni : R.color.metin);
        LinearLayout y = findViewById(R.id.yazilar);
        y.removeAllViews();
        if (aciklama != null) yazi(y, aciklama, R.style.Sonuk);
    }

    private void hukmuGoster() {
        Metin.Kaynak k = new Metinler(getResources());
        boolean yesil = hukum.renk == Renk.Yesil, sari = hukum.renk == Renk.Sari;
        View serit = findViewById(R.id.serit);
        serit.setVisibility(View.VISIBLE);
        serit.setBackgroundColor(getColor(yesil ? R.color.yesil : sari ? R.color.sari : R.color.kirmizi));
        ImageView isaret = findViewById(R.id.isaret);
        isaret.setVisibility(View.VISIBLE);
        isaret.setImageResource(yesil ? R.drawable.isaret_yesil : sari ? R.drawable.isaret_sari : R.drawable.isaret_kirmizi);
        isaret.setContentDescription(getString(yesil ? R.string.uyar : sari ? R.string.dikkat : R.string.yazmayin));
        basligiYaz(hukum.baslik.yaz(k), R.color.metin);

        LinearLayout y = findViewById(R.id.yazilar);
        y.removeAllViews();
        for (Metin g : hukum.gerekceler) yazi(y, g.yaz(k), R.style.Govde);
        for (Metin n : hukum.notlar) yazi(y, n.yaz(k), R.style.Sonuk);

        LinearLayout t = findViewById(R.id.tablo);
        t.removeAllViews();
        satir(t, "", getString(R.string.rom), getString(R.string.recovery), null, true);
        for (Hukum.Satir s : hukum.tablo)
            satir(t, s.ad.yaz(k), s.rom == null ? "-" : s.rom.yaz(k), s.recovery == null ? "-" : s.recovery.yaz(k), s.ayni, false);
        findViewById(R.id.hukum_dugmeleri).setVisibility(View.VISIBLE);
        ayrintilar();
    }

    private void basligiYaz(String s, int renk) {
        TextView b = findViewById(R.id.baslik);
        b.setTextColor(getColor(renk));
        // aynı yazı yeniden verilirse ekran okuyucu yineler
        if (!s.contentEquals(b.getText())) b.setText(s);
    }

    private void yazi(LinearLayout l, String s, int bicim) {
        TextView t = new TextView(this, null, 0, bicim);
        t.setText(s);
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        p.topMargin = Math.round(10 * getResources().getDisplayMetrics().density);
        l.addView(t, p);
    }

    private void satir(LinearLayout tablo, String ad, String rom, String recovery, Boolean ayni, boolean basliklar) {
        View v = getLayoutInflater().inflate(R.layout.satir, tablo, false);
        TextView a = v.findViewById(R.id.ad), d = v.findViewById(R.id.durum), x = v.findViewById(R.id.rom), y = v.findViewById(R.id.recovery);
        a.setText(ad);
        x.setText(rom);
        y.setText(recovery);
        boolean farkli = ayni != null && !ayni;
        if (ayni != null) d.setText(farkli ? R.string.farkli : R.string.ayni);
        if (basliklar) ((View) a.getParent()).setVisibility(View.GONE);
        if (farkli || basliklar)
            for (TextView t : new TextView[]{d, x, y}) {
                t.setTypeface(t.getTypeface(), android.graphics.Typeface.BOLD);
                t.setTextColor(getColor(R.color.metin));
            }
        tablo.addView(v);
    }

    private void ayrintilar() {
        findViewById(R.id.tablo).setVisibility(oturum.ayrintiAcik ? View.VISIBLE : View.GONE);
        ((Button) findViewById(R.id.ayrinti)).setText(oturum.ayrintiAcik ? R.string.ayrinti_gizle : R.string.ayrinti_goster);
    }

    // ------------------------------------------------------------------ rapor

    private String rapor() {
        Secim rom = oturum.secim(Rol.ROM);
        return HukumVerici.rapor(hukum, rom == null ? null : rom.rom, oturum.secim(Rol.RECOVERY).recovery, BuildConfig.VERSION_NAME, new Metinler(getResources()));
    }

    private void kopyala() {
        if (hukum == null) return;
        getSystemService(ClipboardManager.class).setPrimaryClip(ClipData.newPlainText("PatchCheck", rapor()));
        // Android 13'ten beri sistem kendi bildirimini gösterir
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) bildirim(getString(R.string.rapor_kopyalandi));
    }

    private void paylas() {
        if (hukum == null) return;
        Intent i = new Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, rapor());
        startActivity(Intent.createChooser(i, getString(R.string.raporu_paylas)));
    }

    // ------------------------------------------------------------------ hakkında

    private void hakkinda() {
        View v = getLayoutInflater().inflate(R.layout.hakkinda, null);
        ((TextView) v.findViewById(R.id.surum)).setText(getString(R.string.hakkinda_surum, BuildConfig.VERSION_NAME, String.valueOf(HukumVerici.KURAL_SURUMU)));
        v.findViewById(R.id.kaynak_kod).setOnClickListener(x -> ac(DEPO));
        v.findViewById(R.id.surumler).setOnClickListener(x -> ac(DEPO + "/releases"));
        v.findViewById(R.id.sorun_bildir).setOnClickListener(x -> ac(DEPO + "/issues"));
        new AlertDialog.Builder(this).setView(v).setPositiveButton(R.string.kapat, null).show();
    }

    private void ac(String adres) {
        try {
            startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(adres)));
        } catch (ActivityNotFoundException e) {
            bildirim(adres);   // tarayıcı yok
        }
    }
}
