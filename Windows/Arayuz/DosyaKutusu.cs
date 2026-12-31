using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PatchCheck.Arayuz
{
    /// <summary>Bir dosyanın seçildiği kutu: başlık, dosya adı, okunan bilgi, Seç ve Kaldır düğmeleri.</summary>
    internal sealed class DosyaKutusu : UserControl
    {
        readonly Label baslik, dosya, bilgi;
        readonly Button sec, kaldir;
        readonly string ipucu;
        bool dolu, surukleniyor;

        public event Action SecIstendi;
        public event Action KaldirIstendi;

        public DosyaKutusu(string baslikMetni, string ipucu)
        {
            this.ipucu = ipucu;
            AccessibleName = baslikMetni;
            Font = Tema.YaziTipi();
            AutoScaleMode = AutoScaleMode.Inherit;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Dock = DockStyle.Fill;
            BackColor = Tema.Kart;
            ForeColor = Tema.Metin;
            Padding = new Padding(14, 10, 14, 10);

            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            baslik = new Label { Text = baslikMetni, AutoSize = true, Font = new Font(Font.FontFamily, Font.Size * 1.2f, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4), UseMnemonic = false };
            // Uzun ROM adları tek satırda, sonu üç noktayla; tamamı ipucu balonunda
            dosya = new Label { AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 2), UseMnemonic = false };
            bilgi = new Label { AutoSize = false, Dock = DockStyle.Fill, Margin = new Padding(0), UseMnemonic = false, AutoEllipsis = true };
            sec = Dugme(Dil.M("Choose..."));
            kaldir = Dugme(Dil.M("Remove"));
            sec.AccessibleName = baslikMetni + ": " + sec.Text;
            kaldir.AccessibleName = baslikMetni + ": " + kaldir.Text;
            sec.Click += (s, e) => SecIstendi?.Invoke();
            kaldir.Click += (s, e) => KaldirIstendi?.Invoke();
            var d = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0), WrapContents = false };
            d.Controls.Add(sec);
            d.Controls.Add(kaldir);

            t.Controls.Add(baslik, 0, 0);
            t.Controls.Add(dosya, 0, 1);
            t.Controls.Add(bilgi, 0, 2);
            t.Controls.Add(d, 0, 3);
            Controls.Add(t);
            Bosalt();
        }

        static Button Dugme(string metin) => new Button
        {
            Text = metin, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 8, 0), UseVisualStyleBackColor = true
        };

        public void Bosalt()
        {
            dolu = false;
            dosya.Text = "";
            dosya.Visible = false;
            bilgi.Text = ipucu;
            bilgi.ForeColor = Tema.SonukMetin;
            kaldir.Visible = false;
            Invalidate();
        }

        public void Goster(string ad, string bilgiMetni, bool hata = false)
        {
            dolu = true;
            dosya.Text = ad;
            dosya.Height = dosya.PreferredHeight;   // pencerenin o anki ölçeğinde
            dosya.Visible = true;
            bilgi.Text = bilgiMetni;
            bilgi.ForeColor = hata ? Tema.HataMetni : Tema.SonukMetin;
            kaldir.Visible = true;
            Invalidate();
        }

        /// <summary>Üzerine dosya sürüklenirken kenar belirginleşir.</summary>
        public void Vurgula(bool acik)
        {
            if (surukleniyor == acik) return;
            surukleniyor = acik;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f;
            float w = (surukleniyor ? 2.5f : 1.2f) * k;
            using var kalem = new Pen(surukleniyor ? Tema.Vurgu : Tema.Kenar, w);
            if (!dolu && !surukleniyor) kalem.DashPattern = new[] { 5f, 3f };
            float b = w / 2 + 1;
            e.Graphics.DrawRectangle(kalem, b, b, Width - 2 * b - 1, Height - 2 * b - 1);
        }
    }
}
