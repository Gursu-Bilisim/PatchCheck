using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PatchCheck.Arayuz
{
    /// <summary>Logo, sürüm, lisans ve bağlantılar. Logo Simge\GursuBilisim.png dosyasından gömülür.</summary>
    public sealed class HakkindaForm : Form
    {
        const string ORGANIZASYON = "https://github.com/Gursu-Bilisim";
        const string DEPO = ORGANIZASYON + "/PatchCheck";

        public static string Surum()
        {
            var v = typeof(HakkindaForm).Assembly.GetName().Version;
            return $"{v.Major}.{v.Minor}.{v.Build}";
        }

        public HakkindaForm()
        {
            Text = Dil.M("About PatchCheck");
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            Font = Tema.YaziTipi();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Tema.Kart;
            ForeColor = Tema.Metin;
            Icon = ProgramSimgesi.Al();
            Tema.BaslikCubugu(this);

            var ana = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(24, 18, 24, 14), Dock = DockStyle.Fill };
            ana.Controls.Add(Resim());
            ana.Controls.Add(Etiket("PatchCheck " + Surum(), new Font(Font.FontFamily, Font.Size * 1.5f, FontStyle.Bold), Tema.Metin, 6));
            ana.Controls.Add(Etiket(Dil.M("Checks whether a custom recovery fits the ROM you are going to install. It uses the rules of patch-check.ps1."), Font, Tema.Metin, 10));
            ana.Controls.Add(Etiket(Dil.M("Copyright (c) 2026 Gürsu Bilişim. Distributed under the Apache License 2.0."), Font, Tema.Metin, 10));
            ana.Controls.Add(Baglanti("Gürsu Bilişim", ORGANIZASYON));
            ana.Controls.Add(Baglanti(Dil.M("Source code"), DEPO));
            ana.Controls.Add(Baglanti(Dil.M("Releases and downloads"), DEPO + "/releases"));
            ana.Controls.Add(Baglanti(Dil.M("Report a problem"), DEPO + "/issues"));
            ana.Controls.Add(Etiket(Dil.M("Rules {0}", Cekirdek.HukumVerici.KURAL_SURUMU) + $", {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}", Font, Tema.SonukMetin, 12, 8));
            var kapat = new Button { Text = Dil.M("Close"), DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = LogicalToDeviceUnits(new Size(90, 0)), Anchor = AnchorStyles.None, UseVisualStyleBackColor = true };
            ana.Controls.Add(kapat);
            AcceptButton = CancelButton = kapat;
            Controls.Add(ana);
            // Odak bağlantıda başlarsa Enter tarayıcıyı açar. Düğme pencereye eklendikten sonra verilmeli, yoksa hata atar.
            ActiveControl = kapat;
        }

        /// <summary>Gürsu Bilişim logosu, en çok 280x144 mantıksal piksel; gömülü değilse program simgesi.</summary>
        PictureBox Resim()
        {
            var p = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, Margin = new Padding(3, 3, 3, 12), AccessibleName = "Gürsu Bilişim" };
            using var s = typeof(HakkindaForm).Assembly.GetManifestResourceStream("Logo.png");
            if (s == null)
            {
                p.Size = LogicalToDeviceUnits(new Size(64, 64));
                p.Image = ProgramSimgesi.Resim(p.Size);
                return p;
            }
            // Akıştan açılan resim akış açık kaldıkça geçerlidir; kopyası kullanılır
            using (var gecici = new Bitmap(s)) p.Image = new Bitmap(gecici);
            double oran = Math.Min(1.0, Math.Min(280.0 / p.Image.Width, 144.0 / p.Image.Height));
            var boyut = new Size((int)(p.Image.Width * oran), (int)(p.Image.Height * oran));
            if (Tema.PencereKoyu)
            {
                // Logonun zemini beyaz ve saydam değil: koyu temada beyaz bir kartın içinde durur
                p.BackColor = Color.White;
                boyut = new Size(boyut.Width + 24, boyut.Height + 16);
            }
            p.Size = LogicalToDeviceUnits(boyut);
            return p;
        }

        static Label Etiket(string metin, Font yazi, Color renk, int alt, int ust = 0) => new Label
        {
            Text = metin, Font = yazi, ForeColor = renk, AutoSize = true, Anchor = AnchorStyles.None, MaximumSize = new Size(440, 0),
            TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(3, ust, 3, alt), UseMnemonic = false
        };

        static LinkLabel Baglanti(string metin, string adres)
        {
            var l = new LinkLabel { Text = metin, AutoSize = true, Anchor = AnchorStyles.None, LinkColor = Tema.Vurgu, VisitedLinkColor = Tema.Vurgu, ActiveLinkColor = Tema.Metin, Margin = new Padding(3, 0, 3, 5) };
            l.LinkClicked += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { }   // varsayılan tarayıcı yok
            };
            return l;
        }
    }
}
