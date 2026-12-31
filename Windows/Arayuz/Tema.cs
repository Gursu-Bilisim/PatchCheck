using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using PatchCheck.Cekirdek;

namespace PatchCheck.Arayuz
{
    /// <summary>
    /// Açık ya da koyu tema (Ayarlar.Tema: "otomatik", "acik", "koyu"). WinForms'un koyu kipi yalnızca program açılırken,
    /// ilk pencereden önce ayarlanabilir. Otomatik seçimde Windows'un uygulama teması kayıt defterinden okunur;
    /// WinForms'un kendi "System" kipi yalnızca Windows 11'de çalıştığı için kullanılmaz. Yüksek karşıtlık kipinde
    /// sistemin renkleri kullanılır.
    /// </summary>
    internal static class Tema
    {
        const string ANAHTAR = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        static bool UygulamalarAcik
        {
            get
            {
                try
                {
                    using var k = Registry.CurrentUser.OpenSubKey(ANAHTAR);
                    return !(k?.GetValue("AppsUseLightTheme") is int v) || v != 0;
                }
                catch { return true; }
            }
        }

        /// <summary>Pencereler bu oturumda koyu mu; program açılırken belirlenir.</summary>
        public static bool PencereKoyu { get; private set; }

        /// <summary>Program.Main'de, ilk pencere oluşturulmadan önce çağrılır.</summary>
        public static void Ayarla(string tema)
        {
            PencereKoyu = !SystemInformation.HighContrast && (tema == "koyu" || (tema != "acik" && !UygulamalarAcik));
#pragma warning disable WFO5001 // WinForms koyu kipi .NET 10'da deneysel
            Application.SetColorMode(PencereKoyu ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
            if (SystemInformation.HighContrast) ToolStripManager.RenderMode = ToolStripManagerRenderMode.System;
            else ToolStripManager.Renderer = PencereKoyu ? new KoyuCizici() : new ToolStripProfessionalRenderer();
        }

        // ------------------------------------------------------------------ renkler

        /// <summary>
        /// Pencerelerin yazı tipi. Denetimler kurulurken daha pencereye eklenmedikleri için onun yazı tipini
        /// devralmaz; kalın ve büyük başlıklar bu yüzden buradan türetilir.
        /// </summary>
        public static Font YaziTipi() => new Font("Segoe UI", 9.75f);

        static bool Karsit => SystemInformation.HighContrast;

        public static Color Zemin_ => Karsit ? SystemColors.Control : PencereKoyu ? Color.FromArgb(32, 32, 32) : Color.FromArgb(246, 247, 248);
        public static Color Kart => Karsit ? SystemColors.Control : PencereKoyu ? Color.FromArgb(43, 43, 43) : Color.White;
        public static Color Kenar => Karsit ? SystemColors.ControlText : PencereKoyu ? Color.FromArgb(84, 84, 84) : Color.FromArgb(200, 205, 210);
        public static Color Metin => Karsit ? SystemColors.ControlText : PencereKoyu ? Color.FromArgb(242, 242, 242) : Color.FromArgb(28, 32, 36);
        public static Color SonukMetin => Karsit ? SystemColors.ControlText : PencereKoyu ? Color.FromArgb(178, 178, 178) : Color.FromArgb(88, 96, 104);
        public static Color Vurgu => Karsit ? SystemColors.Highlight : PencereKoyu ? Color.FromArgb(77, 182, 172) : Color.FromArgb(0, 121, 107);
        public static Color HataMetni => Karsit ? SystemColors.ControlText : PencereKoyu ? Color.FromArgb(255, 138, 128) : Color.FromArgb(183, 28, 28);

        /// <summary>Hükmün şeridi ve simgesi.</summary>
        public static Color Serit(Renk r) => r switch
        {
            Renk.Yesil => PencereKoyu ? Color.FromArgb(76, 175, 80) : Color.FromArgb(46, 125, 50),
            Renk.Sari => PencereKoyu ? Color.FromArgb(255, 193, 7) : Color.FromArgb(200, 130, 0),
            _ => PencereKoyu ? Color.FromArgb(239, 83, 80) : Color.FromArgb(198, 40, 40)
        };

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int ozellik, ref int deger, int boyut);

        /// <summary>
        /// Başlık çubuğunu pencerenin temasına uydurur. DWMWA_USE_IMMERSIVE_DARK_MODE Windows 10 20H1 ve sonrasında 20,
        /// daha eski Windows 10 derlemelerinde 19'dur.
        /// </summary>
        public static void BaslikCubugu(Form f)
        {
            void Uygula()
            {
                int deger = PencereKoyu ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref deger, sizeof(int)) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref deger, sizeof(int));
            }
            if (f.IsHandleCreated) Uygula();
            else f.HandleCreated += (s, e) => Uygula();
        }

        // ------------------------------------------------------------------ koyu menü çizicisi

        static readonly Color Zemin = Color.FromArgb(43, 43, 43);
        static readonly Color Secili = Color.FromArgb(65, 65, 65);
        static readonly Color Cizgi = Color.FromArgb(80, 80, 80);
        static readonly Color Yazi = Color.FromArgb(242, 242, 242);
        static readonly Color SonukYazi = Color.FromArgb(130, 130, 130);

        sealed class KoyuRenkler : ProfessionalColorTable
        {
            public KoyuRenkler() { UseSystemColors = false; }
            public override Color ToolStripDropDownBackground => Zemin;
            public override Color ImageMarginGradientBegin => Zemin;
            public override Color ImageMarginGradientMiddle => Zemin;
            public override Color ImageMarginGradientEnd => Zemin;
            public override Color MenuBorder => Cizgi;
            public override Color MenuItemBorder => Secili;
            public override Color MenuItemSelected => Secili;
            public override Color MenuItemSelectedGradientBegin => Secili;
            public override Color MenuItemSelectedGradientEnd => Secili;
            public override Color MenuItemPressedGradientBegin => Zemin;
            public override Color MenuItemPressedGradientMiddle => Zemin;
            public override Color MenuItemPressedGradientEnd => Zemin;
            public override Color SeparatorDark => Cizgi;
            public override Color SeparatorLight => Zemin;
            public override Color CheckBackground => Secili;
            public override Color CheckSelectedBackground => Cizgi;
            public override Color CheckPressedBackground => Cizgi;
            // Üst menü çubuğu pencerenin zemin rengini alır
            public override Color MenuStripGradientBegin => SystemColors.Control;
            public override Color MenuStripGradientEnd => SystemColors.Control;
            public override Color ToolStripBorder => Zemin;
        }

        sealed class KoyuCizici : ToolStripProfessionalRenderer
        {
            public KoyuCizici() : base(new KoyuRenkler()) { RoundedEdges = false; }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                // Pencere açıkken üst menü çubuğundaki seçili olmayan öğe açık zeminde durur; yazısı koyu kalmalı
                if (e.Item.Owner is MenuStrip && !PencereKoyu && !e.Item.Selected && !e.Item.Pressed)
                    e.TextColor = e.Item.Enabled ? SystemColors.ControlText : SystemColors.GrayText;
                else
                    e.TextColor = e.Item.Enabled ? Yazi : SonukYazi;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item != null && !e.Item.Enabled ? SonukYazi : Yazi;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                // Hazır onay işareti siyah çizilir ve koyu zeminde görünmez; açık renkli bir işaret çizilir
                var r = e.ImageRectangle;
                if (r.Width <= 0) return;
                using (var arka = new SolidBrush(Secili)) e.Graphics.FillRectangle(arka, Rectangle.Inflate(r, 1, 1));
                var g = e.Graphics;
                var eski = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float k = r.Width;
                using (var kalem = new Pen(e.Item.Enabled ? Yazi : SonukYazi, Math.Max(1.5f, k / 8f)))
                {
                    kalem.StartCap = kalem.EndCap = LineCap.Round;
                    g.DrawLines(kalem, new[]
                    {
                        new PointF(r.Left + k * 0.22f, r.Top + k * 0.52f),
                        new PointF(r.Left + k * 0.42f, r.Top + k * 0.72f),
                        new PointF(r.Left + k * 0.80f, r.Top + k * 0.30f)
                    });
                }
                g.SmoothingMode = eski;
            }
        }
    }
}
