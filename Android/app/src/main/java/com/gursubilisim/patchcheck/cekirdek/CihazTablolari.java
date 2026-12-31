package com.gursubilisim.patchcheck.cekirdek;

import java.util.HashMap;
import java.util.Locale;
import java.util.Map;

/** Ölçüme dayanan cihaz tabloları: Ortak/cihazlar.json, derlemede olduğu gibi gömülür. */
public final class CihazTablolari {
    private final Map<String, Metin> cozmez, yerTutucu, yerTutucuMetadata;

    private CihazTablolari(Map<?, ?> j) {
        cozmez = al(j, "noDecrypt");
        yerTutucu = al(j, "placeholderMeasured");
        yerTutucuMetadata = al(j, "placeholderMetadataMeasured");
    }

    public static CihazTablolari coz(String json) {
        return new CihazTablolari((Map<?, ?>) Json.coz(json));
    }

    private static Map<String, Metin> al(Map<?, ?> j, String ad) {
        Map<String, Metin> r = new HashMap<>();
        Object t = j.get(ad);
        if (t instanceof Map)
            for (Map.Entry<?, ?> c : ((Map<?, ?>) t).entrySet()) {
                Map<String, String> diller = new HashMap<>();
                for (Map.Entry<?, ?> d : ((Map<?, ?>) c.getValue()).entrySet()) diller.put((String) d.getKey(), (String) d.getValue());
                r.put(((String) c.getKey()).toLowerCase(Locale.ROOT), Metin.tablodan(diller));
            }
        return r;
    }

    private static Metin bul(Map<String, Metin> t, String cihaz) {
        return cihaz == null ? null : t.get(cihaz.toLowerCase(Locale.ROOT));
    }

    /** /data'yı çözmeyen recovery'ler; değilse null. */
    Metin cozmez(String cihaz) {
        return bul(cozmez, cihaz);
    }

    /** Yer tutucu yama, metadata şifrelemesi olmayan ROM'da ölçüldüyse açıklaması. */
    Metin yerTutucu(String cihaz) {
        return bul(yerTutucu, cihaz);
    }

    /** Yer tutucu yama, metadata şifrelemeli ROM'da ölçüldüyse açıklaması. */
    Metin yerTutucuMetadata(String cihaz) {
        return bul(yerTutucuMetadata, cihaz);
    }
}
