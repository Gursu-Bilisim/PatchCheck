package com.gursubilisim.patchcheck;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.net.Uri;
import android.os.Bundle;
import android.view.View;
import android.view.ViewGroup;
import android.widget.BaseAdapter;
import android.widget.Button;
import android.widget.CheckBox;
import android.widget.ListView;
import android.widget.TextView;
import android.widget.Toast;

import com.gursubilisim.patchcheck.cekirdek.Metin;
import com.gursubilisim.patchcheck.cekirdek.PaketImaji;

import java.util.ArrayList;
import java.util.List;

/** ROM paketindeki imajların listesi: hangilerinin nereye çıkarılacağı seçilir. Kaydetmeyi AnaEtkinlik başlatır. */
public final class ImajEtkinlik extends Activity {
    static final String SECILEN = "secilen", ALT_KLASOR = "altKlasor";
    private static final String ADLAR = "adlar", BOYLAR = "boylar", PAYLOAD = "payload", KLASOR = "klasor";
    private static final int KLASOR_SEC = 1;

    private final List<PaketImaji> imajlar = new ArrayList<>();
    private boolean[] secili;
    private Uri klasor;
    private Metin.Kaynak metinler;
    private BaseAdapter liste;

    static Intent niyet(Context c, List<PaketImaji> l, String altKlasor) {
        ArrayList<String> adlar = new ArrayList<>();
        long[] boylar = new long[l.size()];
        boolean payload = false;
        for (int i = 0; i < l.size(); i++) {
            adlar.add(l.get(i).ad);
            boylar[i] = l.get(i).boyut;
            payload |= l.get(i).payload;
        }
        return new Intent(c, ImajEtkinlik.class).putStringArrayListExtra(ADLAR, adlar).putExtra(BOYLAR, boylar)
                .putExtra(PAYLOAD, payload).putExtra(ALT_KLASOR, altKlasor);
    }

    @Override
    protected void onCreate(Bundle durum) {
        super.onCreate(durum);
        setContentView(R.layout.imajlar);
        Kenarlar.uygula(this, findViewById(R.id.kok), findViewById(R.id.govde));
        metinler = new Metinler(getResources());

        List<String> adlar = getIntent().getStringArrayListExtra(ADLAR);
        long[] boylar = getIntent().getLongArrayExtra(BOYLAR);
        for (int i = 0; i < adlar.size(); i++) imajlar.add(new PaketImaji(adlar.get(i), boylar[i], getIntent().getBooleanExtra(PAYLOAD, true)));
        secili = durum == null ? null : durum.getBooleanArray(SECILEN);
        if (secili == null || secili.length != imajlar.size()) {
            secili = new boolean[imajlar.size()];
            for (int i = 0; i < secili.length; i++) secili[i] = imajlar.get(i).onerilen();
        }
        String s = ayarlar().getString(KLASOR, null);
        if (s != null && SafKlasoru.kullanilabilir(getContentResolver(), Uri.parse(s))) klasor = Uri.parse(s);

        ListView l = findViewById(R.id.liste);
        View ust = getLayoutInflater().inflate(R.layout.imajlar_ust, l, false);
        ust.findViewById(R.id.onerilenler).setOnClickListener(v -> isaretle(1));
        ust.findViewById(R.id.tumu).setOnClickListener(v -> isaretle(2));
        ust.findViewById(R.id.hicbiri).setOnClickListener(v -> isaretle(0));
        l.addHeaderView(ust, null, false);
        liste = new Liste();
        l.setAdapter(liste);
        l.setOnItemClickListener((a, v, sira, kimlik) -> {
            int i = (int) kimlik;
            if (i < 0) return;
            secili[i] = !secili[i];
            guncelle();
        });
        findViewById(R.id.klasor_sec).setOnClickListener(v -> klasorSec());
        findViewById(R.id.vazgec).setOnClickListener(v -> finish());
        findViewById(R.id.kaydet).setOnClickListener(v -> kaydet());
        guncelle();
    }

    private SharedPreferences ayarlar() {
        return getSharedPreferences("ayarlar", MODE_PRIVATE);
    }

    @Override
    protected void onSaveInstanceState(Bundle b) {
        super.onSaveInstanceState(b);
        b.putBooleanArray(SECILEN, secili);
    }

    /** 0 hiçbiri, 1 önerilenler, 2 tümü. */
    private void isaretle(int hangi) {
        for (int i = 0; i < secili.length; i++) secili[i] = hangi == 2 || hangi == 1 && imajlar.get(i).onerilen();
        guncelle();
    }

    private void guncelle() {
        int adet = 0;
        long boy = 0;
        for (int i = 0; i < secili.length; i++)
            if (secili[i]) {
                adet++;
                boy += imajlar.get(i).boyut;
            }
        ((TextView) findViewById(R.id.ozet)).setText(getString(R.string.imaj_secili, String.valueOf(adet), String.valueOf(secili.length),
                adet == 0 ? "0" : Metin.boyut(boy).yaz(metinler)));
        ((TextView) findViewById(R.id.klasor)).setText(klasor == null ? getString(R.string.imaj_klasor_yok)
                : getString(R.string.imaj_klasor, SafKlasoru.yeri(klasor) + "/" + getIntent().getStringExtra(ALT_KLASOR)));
        ((Button) findViewById(R.id.klasor_sec)).setText(klasor == null ? R.string.imaj_klasor_sec : R.string.imaj_klasor_degistir);
        View k = findViewById(R.id.kaydet);
        k.setEnabled(adet > 0 && klasor != null);
        k.setAlpha(k.isEnabled() ? 1 : 0.4f);
        liste.notifyDataSetChanged();
    }

    private void klasorSec() {
        try {
            startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE), KLASOR_SEC);
        } catch (ActivityNotFoundException e) {
            Toast.makeText(this, R.string.dosya_secici_yok, Toast.LENGTH_LONG).show();
        }
    }

    @Override
    protected void onActivityResult(int istek, int sonuc, Intent veri) {
        super.onActivityResult(istek, sonuc, veri);
        if (istek != KLASOR_SEC || sonuc != RESULT_OK || veri == null || veri.getData() == null) return;
        Uri u = veri.getData();
        int izin = Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION;
        try {
            // Bu ekran kapanınca da geçerli olsun; sonraki ROM'da aynı klasör hazır gelir
            getContentResolver().takePersistableUriPermission(u, izin);
        } catch (SecurityException e) {
            Toast.makeText(this, R.string.klasor_uygun_degil, Toast.LENGTH_LONG).show();
            return;
        }
        String eski = ayarlar().getString(KLASOR, null);
        if (eski != null && !eski.equals(u.toString()))
            try {
                getContentResolver().releasePersistableUriPermission(Uri.parse(eski), izin);
            } catch (SecurityException e) {
                // izin zaten kalkmış
            }
        ayarlar().edit().putString(KLASOR, u.toString()).apply();
        klasor = u;
        guncelle();
    }

    private void kaydet() {
        ArrayList<String> l = new ArrayList<>();
        for (int i = 0; i < secili.length; i++) if (secili[i]) l.add(imajlar.get(i).ad);
        setResult(RESULT_OK, new Intent().setData(klasor).putStringArrayListExtra(SECILEN, l).putExtra(ALT_KLASOR, getIntent().getStringExtra(ALT_KLASOR)));
        finish();
    }

    private final class Liste extends BaseAdapter {
        @Override
        public int getCount() {
            return imajlar.size();
        }

        @Override
        public Object getItem(int i) {
            return imajlar.get(i);
        }

        @Override
        public long getItemId(int i) {
            return i;
        }

        @Override
        public View getView(int i, View v, ViewGroup ust) {
            if (v == null) v = getLayoutInflater().inflate(R.layout.imaj, ust, false);
            PaketImaji p = imajlar.get(i);
            CheckBox ad = v.findViewById(R.id.ad);
            TextView aciklama = v.findViewById(R.id.aciklama);
            ad.setText(p.ad);
            ad.setChecked(secili[i]);
            ((TextView) v.findViewById(R.id.boyut)).setText(Metin.boyut(p.boyut).yaz(metinler));
            aciklama.setVisibility(p.aciklama() == null ? View.GONE : View.VISIBLE);
            aciklama.setText(p.aciklama() == null ? "" : p.aciklama().yaz(metinler));
            return v;
        }
    }
}
