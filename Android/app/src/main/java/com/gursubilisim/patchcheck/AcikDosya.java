package com.gursubilisim.patchcheck;

import android.content.ContentResolver;
import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import android.system.ErrnoException;
import android.system.Os;
import android.system.OsConstants;

import com.gursubilisim.patchcheck.cekirdek.Iptal;

import java.io.Closeable;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.channels.FileChannel;

/**
 * Dosya seçiciden gelen dosyanın kanalı. Seçici dosya yolu vermez. Bazı sağlayıcılar (bulut depoları) dosya yerine boru
 * verir, onda geri dönülemez; o durumda dosya önce geçici klasöre kopyalanır.
 */
final class AcikDosya implements Closeable {
    private final ParcelFileDescriptor pfd;
    private final FileInputStream akis;
    private final FileChannel kanal;

    private AcikDosya(ParcelFileDescriptor pfd, FileInputStream akis) {
        this.pfd = pfd;
        this.akis = akis;
        this.kanal = akis.getChannel();
    }

    static AcikDosya ac(ContentResolver c, Uri uri, File gecici, Iptal iptal) throws IOException {
        ParcelFileDescriptor p = c.openFileDescriptor(uri, "r");
        if (p == null) throw new FileNotFoundException();
        AcikDosya d = new AcikDosya(p, new FileInputStream(p.getFileDescriptor()));
        if (d.konumlanabilir()) return d;
        try {
            return d.kopyala(gecici, iptal);
        } finally {
            d.close();
        }
    }

    private boolean konumlanabilir() {
        try {
            Os.lseek(pfd.getFileDescriptor(), 0, OsConstants.SEEK_SET);
            return pfd.getStatSize() >= 0;
        } catch (ErrnoException e) {
            return false;
        }
    }

    private AcikDosya kopyala(File gecici, Iptal iptal) throws IOException {
        if (!gecici.isDirectory() && !gecici.mkdirs()) throw new IOException(gecici.getName());
        File f = File.createTempFile("kaynak", ".tmp", gecici);
        try {
            try (FileOutputStream o = new FileOutputStream(f)) {
                byte[] b = new byte[1 << 16];
                for (int k; (k = akis.read(b)) > 0; ) {
                    iptal.denetle();
                    o.write(b, 0, k);
                }
            }
            ParcelFileDescriptor p = ParcelFileDescriptor.open(f, ParcelFileDescriptor.MODE_READ_ONLY);
            return new AcikDosya(p, new FileInputStream(p.getFileDescriptor()));
        } finally {
            f.delete();   // açık kaldıkça okunur, kapanınca yer boşalır
        }
    }

    FileChannel kanal() {
        return kanal;
    }

    @Override
    public void close() throws IOException {
        akis.close();
        pfd.close();
    }

    /** Dosyanın adı; sağlayıcı bildirmiyorsa null. Recovery'nin cihazı okunamazsa bu adda aranır. */
    static String adi(ContentResolver c, Uri uri) {
        try (Cursor k = c.query(uri, new String[]{OpenableColumns.DISPLAY_NAME}, null, null, null)) {
            if (k != null && k.moveToFirst() && !k.isNull(0)) return k.getString(0);
        } catch (RuntimeException e) {
            // izin kalkmış ya da sağlayıcı hatalı; açarken de hata çıkar ve gösterilir
        }
        return null;
    }
}
