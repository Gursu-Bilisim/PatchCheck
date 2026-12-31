using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using PatchCheck.Cekirdek;

namespace PatchCheck.Arayuz
{
    /// <summary>
    /// Hüküm kartı: renkli şerit ve simge, ne yapılacağını söyleyen tek cümle, nedenleri ve kapalı duran ayrıntılar
    /// tablosu. Renk tek başına anlam taşımaz; simge ve cümle aynı şeyi söyler.
    /// </summary>
    internal sealed class SonucKarti : Panel
    {
        const int SERIT = 6;   // mantıksal piksel

        TableLayoutPanel govde;
        Color? serit;
        bool ayrintilarAcik;

        public event Action<bool> AyrintilarDegisti;

        public SonucKarti(bool ayrintilarAcik)
        {
            this.ayrintilarAcik = ayrintilarAcik;
            Font = Tema.YaziTipi();
            Dock = DockStyle.Fill;
            AutoScroll = true;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Tema.Kart;
            ForeColor = Tema.Metin;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = Dil.M("Result");
        }

        /// <summary>Hüküm olmayan durumlar: başlangıç, okuma sürüyor, hata.</summary>
        public void Bilgi(string baslik, string metin, bool hata = false)
        {
            Kur(hata ? Tema.Serit(Renk.Kirmizi) : (Color?)null, t =>
            {
                t.Controls.Add(Yazi(baslik, Baslik(), hata ? Tema.HataMetni : Tema.Metin, 6));
                if (!string.IsNullOrEmpty(metin)) t.Controls.Add(Yazi(metin, Font, Tema.SonukMetin, 0));
            });
        }

        public void Goster(Hukum h)
        {
            Kur(Tema.Serit(h.Renk), t =>
            {
                var ust = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, 8) };
                ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                ust.Controls.Add(new Isaret(h.Renk) { Size = LogicalToDeviceUnits(new Size(36, 36)), Margin = new Padding(0, 0, 12, 0) }, 0, 0);
                var b = Yazi(h.Baslik, Baslik(), Tema.Metin, 0);
                b.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                ust.Controls.Add(b, 1, 0);
                t.Controls.Add(ust);

                foreach (var g in h.Gerekceler) t.Controls.Add(Yazi(g, Font, Tema.Metin, 6));
                foreach (var n in h.Notlar) t.Controls.Add(Yazi(n, Font, Tema.SonukMetin, 6));

                var tablo = Tablo(h.Tablo);
                tablo.Visible = ayrintilarAcik;
                var dugme = new Button { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 8, 0, 8), UseVisualStyleBackColor = true, Text = DugmeMetni() };
                dugme.Click += (s, e) =>
                {
                    ayrintilarAcik = !ayrintilarAcik;
                    tablo.Visible = ayrintilarAcik;
                    dugme.Text = DugmeMetni();
                    AyrintilarDegisti?.Invoke(ayrintilarAcik);
                };
                t.Controls.Add(dugme);
                t.Controls.Add(tablo);
            });
        }

        string DugmeMetni() => ayrintilarAcik ? Dil.M("Hide details") : Dil.M("Show details");

        Font Baslik() => new Font(Font.FontFamily, Font.Size * 1.45f, FontStyle.Bold);

        void Kur(Color? renk, Action<TableLayoutPanel> doldur)
        {
            SuspendLayout();
            var eski = govde;
            serit = renk;
            govde = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                Padding = new Padding(LogicalToDeviceUnits(SERIT + 16), LogicalToDeviceUnits(14), LogicalToDeviceUnits(16), LogicalToDeviceUnits(12))
            };
            govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            govde.Paint += (s, e) => SeridiCiz(e.Graphics, govde.Height);
            doldur(govde);
            Controls.Add(govde);
            if (eski != null) { Controls.Remove(eski); eski.Dispose(); }
            AutoScrollPosition = Point.Empty;
            ResumeLayout(true);
            Invalidate(true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            SeridiCiz(e.Graphics, Height);
        }

        void SeridiCiz(Graphics g, int boy)
        {
            if (serit == null) return;
            using var f = new SolidBrush(serit.Value);
            g.FillRectangle(f, 0, 0, LogicalToDeviceUnits(SERIT), boy);
        }

        static Label Yazi(string metin, Font yazi, Color renk, int alt) => new Label
        {
            Text = metin, Font = yazi, ForeColor = renk, AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, Margin = new Padding(0, 0, 0, alt)
        };

        Control Tablo(List<Karsilastirma> satirlar)
        {
            var t = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 4, Margin = new Padding(0), CellBorderStyle = TableLayoutPanelCellBorderStyle.None };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var kalin = new Font(Font, FontStyle.Bold);
            void Hucre(string m, int s, int r, Font f, Color c)
            {
                var l = Yazi(m, f, c, 5);
                l.Margin = new Padding(0, 0, 14, 5);
                t.Controls.Add(l, s, r);
            }
            Hucre("ROM", 1, 0, kalin, Tema.Metin);
            Hucre("Recovery", 2, 0, kalin, Tema.Metin);
            int i = 1;
            foreach (var k in satirlar)
            {
                bool farkli = k.Durum == SatirDurumu.Farkli;
                Hucre(k.Ad, 0, i, Font, Tema.SonukMetin);
                Hucre(k.Rom ?? "-", 1, i, farkli ? kalin : Font, Tema.Metin);
                Hucre(k.Recovery ?? "-", 2, i, farkli ? kalin : Font, Tema.Metin);
                if (k.Durum != SatirDurumu.Bilgi) Hucre(farkli ? Dil.M("different") : Dil.M("same"), 3, i, farkli ? kalin : Font, farkli ? Tema.Metin : Tema.SonukMetin);
                i++;
            }
            return t;
        }

        /// <summary>Daire içinde onay, ünlem ya da çarpı.</summary>
        sealed class Isaret : Control
        {
            readonly Renk renk;
            public Isaret(Renk r)
            {
                renk = r;
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                AccessibleRole = AccessibleRole.Graphic;
                AccessibleName = r == Renk.Yesil ? Dil.M("Fits") : r == Renk.Sari ? Dil.M("Caution") : Dil.M("Do not flash");
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = Math.Min(Width, Height) - 1;
                using (var f = new SolidBrush(Tema.Serit(renk))) g.FillEllipse(f, 0, 0, s, s);
                using var k = new Pen(renk == Renk.Sari && Tema.PencereKoyu ? Color.Black : Color.White, s * 0.11f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                PointF N(float x, float y) => new PointF(s * x, s * y);
                if (renk == Renk.Yesil) g.DrawLines(k, new[] { N(.28f, .53f), N(.44f, .68f), N(.73f, .35f) });
                else if (renk == Renk.Sari)
                {
                    g.DrawLine(k, N(.5f, .24f), N(.5f, .56f));
                    using var f = new SolidBrush(k.Color);
                    g.FillEllipse(f, s * .43f, s * .68f, s * .14f, s * .14f);
                }
                else { g.DrawLine(k, N(.33f, .33f), N(.67f, .67f)); g.DrawLine(k, N(.67f, .33f), N(.33f, .67f)); }
            }
        }
    }
}
