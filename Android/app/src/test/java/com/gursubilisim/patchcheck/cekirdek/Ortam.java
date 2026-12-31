package com.gursubilisim.patchcheck.cekirdek;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.util.LinkedHashMap;
import java.util.Map;

import javax.xml.parsers.DocumentBuilderFactory;

import org.w3c.dom.Element;
import org.w3c.dom.NodeList;

/** Testlerin ortak yardımcıları: Ortak klasörü ve strings.xml. */
final class Ortam {
    private Ortam() {
    }

    /** Çalışma klasöründen yukarı doğru aranan yol. */
    static File bul(String yol) {
        for (File k = new File("").getAbsoluteFile(); k != null; k = k.getParentFile())
            if (new File(k, yol).exists()) return new File(k, yol);
        throw new IllegalStateException(yol + " bulunamadı");
    }

    static File ortak() {
        return bul("Ortak/KURALLAR.md").getParentFile();
    }

    static String oku(File f) throws IOException {
        try (InputStream s = new FileInputStream(f)) {
            ByteArrayOutputStream o = new ByteArrayOutputStream();
            Acici.kopyala(s, o);
            return new String(o.toByteArray(), StandardCharsets.UTF_8);
        }
    }

    static CihazTablolari tablolar() throws IOException {
        return CihazTablolari.coz(oku(new File(ortak(), "cihazlar.json")));
    }

    /** Bir dilin metinleri; dil "" ise kaynak dil (İngilizce). */
    static Map<String, String> metinler(String dil) throws Exception {
        File f = bul("src/main/res/values" + (dil.isEmpty() ? "" : "-" + dil) + "/strings.xml");
        NodeList l = DocumentBuilderFactory.newInstance().newDocumentBuilder().parse(f).getElementsByTagName("string");
        Map<String, String> m = new LinkedHashMap<>();
        for (int i = 0; i < l.getLength(); i++) {
            Element e = (Element) l.item(i);
            m.put(e.getAttribute("name"), e.getTextContent().replace("\\'", "'"));
        }
        return m;
    }

    static Metin.Kaynak kaynak(String dil) throws Exception {
        Map<String, String> m = metinler(dil);
        return new Metin.Kaynak() {
            @Override
            public String kalip(Ileti i) {
                String s = m.get(i.name().toLowerCase(java.util.Locale.ROOT));
                if (s == null) throw new IllegalStateException(i.name());
                return s;
            }

            @Override
            public String dil() {
                return m.get("dil_kodu");
            }
        };
    }

    /** Bir dosyayı okuyan; geçici klasör her seferinde boş kalmalıdır. */
    interface Okuma<T> {
        T oku(DosyaOkuyucu d);
    }

    static <T> T ac(File f, File gecici, Okuma<T> o) throws IOException {
        try (FileInputStream s = new FileInputStream(f)) {
            return o.oku(new DosyaOkuyucu(f.getName(), s.getChannel(), gecici, new Iptal()));
        }
    }
}
