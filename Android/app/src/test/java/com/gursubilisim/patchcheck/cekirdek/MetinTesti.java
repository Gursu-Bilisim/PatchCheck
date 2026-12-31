package com.gursubilisim.patchcheck.cekirdek;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import java.io.File;
import java.util.Collections;
import java.util.Locale;
import java.util.Map;
import java.util.TreeSet;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

import org.junit.Test;

/** strings.xml ile Ileti'nin ve çevirilerin uyumu. */
public class MetinTesti {
    private static TreeSet<String> degerler(String s) {
        TreeSet<String> l = new TreeSet<>();
        Matcher m = Pattern.compile("%(\\d+)\\$s").matcher(s);
        while (m.find()) l.add(m.group(1));
        return l;
    }

    @Test
    public void herIletininMetniVar() throws Exception {
        Map<String, String> en = Ortam.metinler("");
        for (Ileti i : Ileti.values()) {
            String s = en.get(i.name().toLowerCase(Locale.ROOT));
            assertTrue(i.name(), s != null && !s.isEmpty());
        }
    }

    @Test
    public void cevirilerAyniDegerleriKullanir() throws Exception {
        Map<String, String> en = Ortam.metinler("");
        int dil = 0;
        for (String k : Ortam.bul("src/main/res").list()) {
            if (!k.startsWith("values-") || !new File(Ortam.bul("src/main/res"), k + "/strings.xml").exists()) continue;
            dil++;
            for (Map.Entry<String, String> c : Ortam.metinler(k.substring(7)).entrySet()) {
                String ad = k + "/" + c.getKey();
                assertTrue(ad + " kaynak dilde yok", en.containsKey(c.getKey()));
                assertEquals(ad, degerler(en.get(c.getKey())), degerler(c.getValue()));
                assertFalse(ad + " bozuk biçim", c.getValue().replaceAll("%\\d+\\$s|%%", "").contains("%") && !degerler(c.getValue()).isEmpty());
            }
        }
        assertTrue(dil > 0);
    }

    @Test
    public void cumleBirlestirme() throws Exception {
        Metin m = Metin.al(Ileti.N_MODUL_UYAR, "4.19", "22.0.2").ekle(Metin.duz("x"));
        assertEquals("The kernel modules fit the ROM kernel (4.19, clang 22.0.2). x", m.yaz(Ortam.kaynak("")));
        assertEquals("Çekirdek modülleri ROM'un çekirdeğine uyuyor (4.19, clang 22.0.2). x", m.yaz(Ortam.kaynak("tr")));
        // tabloda olmayan dilde İngilizce açıklama
        assertEquals("a.", Metin.tablodan(Collections.singletonMap("en", "a")).yaz(Ortam.kaynak("tr")));
    }
}
