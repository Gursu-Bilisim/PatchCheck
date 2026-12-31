package com.gursubilisim.patchcheck;

import android.content.ContentResolver;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import android.system.ErrnoException;
import android.system.Os;
import android.system.OsConstants;
import android.system.StructStatVfs;

import com.gursubilisim.patchcheck.cekirdek.ImajKlasoru;
import com.gursubilisim.patchcheck.cekirdek.UyumHatasi;

import java.io.FileInputStream;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.util.HashMap;
import java.util.Map;

/** Sistemin klasör seçicisiyle seçilen klasörün içinde, ROM'un adını taşıyan alt klasör. İzin gerektirmez. */
final class SafKlasoru implements ImajKlasoru {
    private static final String TUR = "application/octet-stream";

    private final ContentResolver c;
    private final Uri agac;
    private final String ad;
    /** Alt klasör; henüz yoksa null. */
    private Uri klasor;
    private boolean actik;
    private final Map<String, Uri> dosyalar = new HashMap<>();

    SafKlasoru(ContentResolver c, Uri agac, String ad) throws IOException {
        this.c = c;
        this.agac = agac;
        this.ad = ad;
        klasor = icindekiler(DocumentsContract.getTreeDocumentId(agac), true).get(ad);
        if (klasor != null) dosyalar.putAll(icindekiler(DocumentsContract.getDocumentId(klasor), false));
    }

    /** Seçilen klasörün gösterilecek adı: "Download/ROM", SD kartta "1A2B-3C4D/ROM". */
    static String yeri(Uri agac) {
        String s = DocumentsContract.getTreeDocumentId(agac);
        int i = s.indexOf(':');
        if (i < 0) return s;
        String kok = s.substring(0, i), yol = s.substring(i + 1);
        return kok.equals("primary") || kok.equals("raw") ? (yol.isEmpty() ? "/" : yol) : yol.isEmpty() ? kok : kok + "/" + yol;
    }

    /** Klasör duruyor mu ve yazılabiliyor mu. */
    static boolean kullanilabilir(ContentResolver c, Uri agac) {
        Uri u = DocumentsContract.buildDocumentUriUsingTree(agac, DocumentsContract.getTreeDocumentId(agac));
        try (Cursor k = c.query(u, new String[]{Document.COLUMN_FLAGS}, null, null, null)) {
            return k != null && k.moveToFirst() && (k.getInt(0) & Document.FLAG_DIR_SUPPORTS_CREATE) != 0;
        } catch (RuntimeException e) {
            return false;   // izin geri alınmış ya da klasör silinmiş
        }
    }

    private Map<String, Uri> icindekiler(String kimlik, boolean klasorler) throws IOException {
        Map<String, Uri> m = new HashMap<>();
        Uri u = DocumentsContract.buildChildDocumentsUriUsingTree(agac, kimlik);
        String[] sutun = {Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME, Document.COLUMN_MIME_TYPE};
        try (Cursor k = c.query(u, sutun, null, null, null)) {
            if (k == null) throw new FileNotFoundException(yer());
            while (k.moveToNext())
                if (Document.MIME_TYPE_DIR.equals(k.getString(2)) == klasorler)
                    m.put(k.getString(1), DocumentsContract.buildDocumentUriUsingTree(agac, k.getString(0)));
        } catch (RuntimeException e) {
            throw new IOException(e.getMessage(), e);
        }
        return m;
    }

    private Uri yeni(Uri ust, String tur, String isim) throws IOException {
        try {
            Uri u = DocumentsContract.createDocument(c, ust, tur, isim);
            if (u == null) throw new IOException(isim);
            return u;
        } catch (RuntimeException e) {
            throw new IOException(e.getMessage(), e);
        }
    }

    @Override
    public boolean varMi(String isim) {
        return dosyalar.containsKey(isim);
    }

    @Override
    public Dosya olustur(String isim) throws IOException {
        if (klasor == null) {
            klasor = yeni(DocumentsContract.buildDocumentUriUsingTree(agac, DocumentsContract.getTreeDocumentId(agac)), Document.MIME_TYPE_DIR, ad);
            actik = true;
        }
        sil(isim);
        Uri u = yeni(klasor, TUR, isim);
        dosyalar.put(isim, u);
        ParcelFileDescriptor p;
        try {
            p = c.openFileDescriptor(u, "rw");
        } catch (RuntimeException e) {
            throw new IOException(e.getMessage(), e);
        }
        if (p == null) throw new FileNotFoundException(isim);
        try {
            Os.lseek(p.getFileDescriptor(), 0, OsConstants.SEEK_SET);
        } catch (ErrnoException e) {
            p.close();
            throw UyumHatasi.klasorUygunDegil();
        }
        return new AcikImaj(p);
    }

    @Override
    public void adlandir(String eski, String yeniAd) throws IOException {
        try {
            Uri u = DocumentsContract.renameDocument(c, dosyalar.get(eski), yeniAd);
            dosyalar.put(yeniAd, u == null ? dosyalar.get(eski) : u);
            dosyalar.remove(eski);
        } catch (RuntimeException e) {
            throw new IOException(e.getMessage(), e);
        }
    }

    @Override
    public void sil(String isim) {
        Uri u = dosyalar.remove(isim);
        if (u != null) sil(u);
    }

    private void sil(Uri u) {
        try {
            DocumentsContract.deleteDocument(c, u);
        } catch (Exception e) {
            // silinemeyen dosya için yapılacak bir şey yok
        }
    }

    @Override
    public void bosKaldiysaSil() {
        if (!actik || klasor == null) return;
        // Klasörü silmek içindekileri de siler: önce gerçekten boş mu diye bakılır
        try {
            String kimlik = DocumentsContract.getDocumentId(klasor);
            if (icindekiler(kimlik, false).isEmpty() && icindekiler(kimlik, true).isEmpty()) sil(klasor);
        } catch (IOException e) {
            // içi bilinmiyorsa silinmez
        }
    }

    @Override
    public String yer() {
        return yeri(agac) + "/" + ad;
    }

    private static final class AcikImaj extends Dosya {
        private final ParcelFileDescriptor p;

        AcikImaj(ParcelFileDescriptor p) {
            super(new FileOutputStream(p.getFileDescriptor()).getChannel(), new FileInputStream(p.getFileDescriptor()).getChannel());
            this.p = p;
        }

        @Override
        public long bosYer() {
            try {
                StructStatVfs s = Os.fstatvfs(p.getFileDescriptor());
                return s.f_bavail * s.f_frsize;
            } catch (ErrnoException e) {
                return -1;
            }
        }

        @Override
        public void close() throws IOException {
            p.close();
        }
    }
}
