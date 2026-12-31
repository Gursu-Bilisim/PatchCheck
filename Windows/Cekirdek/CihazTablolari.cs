using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PatchCheck.Cekirdek
{
    /// <summary>
    /// Ölçüme dayanan cihaz tabloları (Ortak\cihazlar.json). Exe'ye gömülüdür; exe'nin yanında cihazlar.json varsa o okunur,
    /// böylece yeni ölçülen bir cihaz programı derlemeden eklenebilir. Adlar betikteki $NoDecrypt,
    /// $PlaceholderMeasured ve $PlaceholderMetadataMeasured tablolarının karşılığıdır.
    /// </summary>
    public sealed class CihazTablolari
    {
        public const string DOSYA = "cihazlar.json";

        Dictionary<string, Dictionary<string, string>> cozmez, yerTutucu, yerTutucuMetadata;

        /// <summary>/data'yı çözmeyen recovery'ler; ROM'un yamasına ve çekirdeğine bağlı değildir.</summary>
        public string Cozmez(string cihaz) => Bul(cozmez, cihaz);
        /// <summary>Yer tutucu yama değeri metadata şifrelemesi olmayan ROM'da ölçülmüş cihazlar.</summary>
        public string YerTutucuOlculdu(string cihaz) => Bul(yerTutucu, cihaz);
        /// <summary>Yer tutucu yama değeri metadata şifrelemeli ROM'da ölçülmüş cihazlar.</summary>
        public string YerTutucuMetadataOlculdu(string cihaz) => Bul(yerTutucuMetadata, cihaz);

        static string Bul(Dictionary<string, Dictionary<string, string>> t, string cihaz)
        {
            if (cihaz == null || !t.TryGetValue(cihaz, out var m)) return null;
            if (m.TryGetValue(Dil.Kod, out var s) || m.TryGetValue("en", out s)) return s;
            return cihaz;
        }

        public static CihazTablolari Yukle()
        {
            string yan = Path.Combine(AppContext.BaseDirectory, DOSYA);
            if (File.Exists(yan))
            {
                try { return Coz(File.ReadAllText(yan)); }
                catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException)
                {
                    throw new UyumHatasi(Dil.M("{0} next to the program could not be read: {1}", DOSYA, e.Message), e);
                }
            }
            using var s = typeof(CihazTablolari).Assembly.GetManifestResourceStream(DOSYA);
            using var r = new StreamReader(s);
            return Coz(r.ReadToEnd());
        }

        public static CihazTablolari Coz(string json)
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Dictionary<string, string>>>>(json);
            Dictionary<string, Dictionary<string, string>> Al(string ad) =>
                new Dictionary<string, Dictionary<string, string>>(
                    d.TryGetValue(ad, out var t) ? t : new Dictionary<string, Dictionary<string, string>>(), StringComparer.OrdinalIgnoreCase);
            return new CihazTablolari
            {
                cozmez = Al("noDecrypt"),
                yerTutucu = Al("placeholderMeasured"),
                yerTutucuMetadata = Al("placeholderMetadataMeasured")
            };
        }
    }
}
