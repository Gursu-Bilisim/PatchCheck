using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PatchCheck.Arayuz;

namespace PatchCheck
{
    internal static class Program
    {
        /// <summary>Komut satırında verilen ya da exe'nin simgesine bırakılan dosyalar açılışta seçilir.</summary>
        [STAThread]
        static void Main(string[] args)
        {
            var ayar = Ayarlar.Oku();
            Dil.Ayarla(ayar.Dil);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Tema.Ayarla(ayar.Tema);
            Application.Run(new AnaPencere(ayar, args.Where(File.Exists).Take(2).ToArray()));
        }
    }
}
