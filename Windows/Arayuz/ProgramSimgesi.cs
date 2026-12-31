using System.Drawing;

namespace PatchCheck.Arayuz
{
    /// <summary>Exe'ye gömülü simge; içinde ayrı çizilmiş boyutlar vardır (Simge\simge_uret.py).</summary>
    internal static class ProgramSimgesi
    {
        public static Icon Al()
        {
            using var s = typeof(ProgramSimgesi).Assembly.GetManifestResourceStream("PatchCheck.ico");
            return new Icon(s);
        }

        public static Bitmap Resim(Size boyut)
        {
            using var s = typeof(ProgramSimgesi).Assembly.GetManifestResourceStream("PatchCheck.ico");
            using var i = new Icon(s, boyut);
            return i.ToBitmap();
        }
    }
}
