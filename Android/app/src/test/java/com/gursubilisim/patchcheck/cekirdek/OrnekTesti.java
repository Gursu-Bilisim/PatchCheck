package com.gursubilisim.patchcheck.cekirdek;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertTrue;

import java.io.File;
import java.util.ArrayList;
import java.util.Collection;
import java.util.EnumSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

import org.junit.AfterClass;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.junit.runner.RunWith;
import org.junit.runners.Parameterized;

/** Ortak/sahte-ornekler: Windows uygulamasıyla aynı dosyalar, aynı hüküm kodu ve renk. */
@RunWith(Parameterized.class)
public class OrnekTesti {
    private static final Set<HukumKodu> GORULEN = EnumSet.noneOf(HukumKodu.class);
    private static int calisan;

    @Rule
    public final TemporaryFolder gecici = new TemporaryFolder();
    private final Map<?, ?> ornek;

    public OrnekTesti(String ad, Map<?, ?> ornek) {
        this.ornek = ornek;
    }

    private static Map<?, ?> beklenen() throws Exception {
        return (Map<?, ?>) Json.coz(Ortam.oku(new File(Ortam.ortak(), "sahte-ornekler/beklenen.json")));
    }

    @Parameterized.Parameters(name = "{0}")
    public static Collection<Object[]> ornekler() throws Exception {
        Matcher m = Pattern.compile("Kural sürümü: (\\d+)").matcher(Ortam.oku(new File(Ortam.ortak(), "KURALLAR.md")));
        assertTrue(m.find());
        assertEquals("KURALLAR.md ile kodun kural sürümü", Integer.parseInt(m.group(1)), HukumVerici.KURAL_SURUMU);
        assertEquals("örneklerin kural sürümü", (double) HukumVerici.KURAL_SURUMU, beklenen().get("kuralSurumu"));
        List<Object[]> l = new ArrayList<>();
        for (Object o : (List<?>) beklenen().get("ornekler")) l.add(new Object[]{((Map<?, ?>) o).get("no") + " " + ((Map<?, ?>) o).get("ad"), o});
        assertTrue(l.size() > 0);
        return l;
    }

    private File dosya(String alan) throws Exception {
        String s = (String) ornek.get(alan);
        return s == null ? null : new File(Ortam.ortak(), "sahte-ornekler/" + s);
    }

    @Test
    public void hukum() throws Exception {
        calisan++;
        File rom = dosya("rom"), rec = dosya("recovery"), g = gecici.getRoot();
        String kod;
        Renk renk = null;
        try {
            RomBilgisi r = rom == null ? null : Ortam.ac(rom, g, DosyaOkuyucu::romOku);
            RecoveryBilgisi c = rec == null ? null : Ortam.ac(rec, g, DosyaOkuyucu::recoveryOku);
            Hukum h = c == null ? null : r == null ? HukumVerici.romsuzVer(c, Ortam.tablolar()) : HukumVerici.ver(r, c, Ortam.tablolar());
            kod = h == null ? "Okunur" : h.kod.name();
            if (h != null) {
                renk = h.renk;
                GORULEN.add(h.kod);
                for (String dil : new String[]{"", "tr"}) HukumVerici.rapor(h, r, c, "test", Ortam.kaynak(dil));
            }
        } catch (UyumHatasi e) {
            kod = "Hata";
        }
        assertEquals(ornek.get("beklenen"), kod);
        assertEquals(ornek.get("renk"), renk == null ? null : renk.name());
        // Windows eşlenmiş dosyayı sildirmez; telefonda ve GitHub'da (Linux) geçici imaj kalmamalı
        if (File.separatorChar == '/') assertEquals("geçici dosya kaldı", 0, g.list().length);
    }

    @AfterClass
    public static void herKodunOrnegiVar() throws Exception {
        if (calisan < ornekler().size()) return;   // tek örnek çalıştırıldı
        assertEquals("örneği olmayan hüküm kodu", EnumSet.allOf(HukumKodu.class), GORULEN);
    }
}
