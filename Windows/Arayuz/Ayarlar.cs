using System;
using System.IO;
using System.Text.Json;

namespace PatchCheck.Arayuz
{
    /// <summary>Dil, tema ve ayrıntıların açık olup olmadığı. %LOCALAPPDATA%\PatchCheck\ayarlar.json.</summary>
    public sealed class Ayarlar
    {
        public string Dil { get; set; } = "otomatik";
        public string Tema { get; set; } = "otomatik";
        public bool AyrintilarAcik { get; set; }

        static string Yol => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PatchCheck", "ayarlar.json");

        public static Ayarlar Oku()
        {
            try { return JsonSerializer.Deserialize<Ayarlar>(File.ReadAllText(Yol)) ?? new Ayarlar(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { return new Ayarlar(); }
        }

        /// <summary>Yazılamazsa seçim yalnızca bu oturumda geçerli kalır; ayarlar kararı etkilemediği için hata gösterilmez.</summary>
        public void Yaz()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Yol));
                File.WriteAllText(Yol, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }
}
