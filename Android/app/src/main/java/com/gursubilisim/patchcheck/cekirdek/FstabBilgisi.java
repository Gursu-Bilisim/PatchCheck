package com.gursubilisim.patchcheck.cekirdek;

import java.util.LinkedHashSet;
import java.util.Locale;
import java.util.Set;

/** fstab'daki /data satırlarının şifreleme ayarları. */
final class FstabBilgisi {
    /** "v1", "v2", "mixed" ya da "none". */
    final String fscrypt;
    final boolean metadataSifreleme;

    private FstabBilgisi(String fscrypt, boolean metadataSifreleme) {
        this.fscrypt = fscrypt;
        this.metadataSifreleme = metadataSifreleme;
    }

    /** /data satırı yoksa null. */
    static FstabBilgisi coz(String metin) {
        Set<String> sifre = new LinkedHashSet<>();
        boolean satirVar = false, meta = false;
        for (String ham : metin.split("\n")) {
            String s = Yazi.kirp(ham);
            if (s.isEmpty() || s.charAt(0) == '#') continue;
            String[] c = s.split("\\s+");
            if (c.length < 5 || !c[1].equals("/data")) continue;
            satirVar = true;
            for (String o : c[4].split(",")) {
                String k = o.toLowerCase(Locale.ROOT);
                if (k.startsWith("fileencryption=")) sifre.add(k.substring(15));
                else if (k.startsWith("metadata_encryption") || k.startsWith("keydirectory=")) meta = true;
            }
        }
        if (!satirVar) return null;
        int v2 = 0;
        for (String x : sifre) if (x.contains(":v2")) v2++;
        return new FstabBilgisi(sifre.isEmpty() ? "none" : v2 == sifre.size() ? "v2" : v2 == 0 ? "v1" : "mixed", meta);
    }
}
