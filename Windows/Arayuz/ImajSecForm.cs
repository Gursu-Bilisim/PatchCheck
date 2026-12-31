using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PatchCheck.Cekirdek;

namespace PatchCheck.Arayuz
{
    /// <summary>ROM paketindeki imajların listesi: hangilerinin nereye çıkarılacağı seçilir.</summary>
    internal sealed class ImajSecForm : Form
    {
        readonly ListView liste;
        readonly Label ozet, klasorEtiketi;
        readonly Button cikar;
        readonly string altKlasor;
        string ustKlasor;
        bool dolduruluyor = true;

        public List<string> Secilenler => liste.CheckedItems.Cast<ListViewItem>().Select(x => ((PaketImaji)x.Tag).Ad).ToList();
        /// <summary>Her ROM kendi klasörüne: iki sürümün boot.img'i karışmasın.</summary>
        public string Klasor => Path.Combine(ustKlasor, altKlasor);

        public ImajSecForm(string romYolu, List<PaketImaji> imajlar)
        {
            ustKlasor = Path.GetDirectoryName(Path.GetFullPath(romYolu));
            altKlasor = Path.GetFileNameWithoutExtension(romYolu) + "-images";

            SuspendLayout();
            Text = Dil.M("Save images from the ROM");
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            Font = Tema.YaziTipi();
            ClientSize = new Size(640, 520);
            MinimumSize = new Size(520, 380);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            BackColor = Tema.Zemin_;
            ForeColor = Tema.Metin;
            Icon = ProgramSimgesi.Al();
            Tema.BaslikCubugu(this);

            liste = new ListView
            {
                View = View.Details, CheckBoxes = true, FullRowSelect = true, MultiSelect = true, HideSelection = false, Dock = DockStyle.Fill,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BackColor = Tema.Kart, ForeColor = Tema.Metin, Margin = new Padding(0, 0, 0, 8),
                AccessibleName = Dil.M("Images in the package")
            };
            liste.Columns.Add(Dil.M("Image"), 170);
            liste.Columns.Add(Dil.M("Size"), 80, HorizontalAlignment.Right);
            liste.Columns.Add(Dil.M("Contents"), 340);
            foreach (var i in imajlar)
                liste.Items.Add(new ListViewItem(new[] { i.Ad, ImajKaydedici.BoyutMetni(i.Boyut), i.Aciklama }) { Tag = i, Checked = i.Onerilen });
            if (Tema.PencereKoyu)
            {
                // Başlık satırı listenin renklerini almaz; koyu temada açık zeminde açık yazı kalabiliyor
                liste.OwnerDraw = true;
                liste.DrawItem += (s, e) => e.DrawDefault = true;
                liste.DrawSubItem += (s, e) => e.DrawDefault = true;
                liste.DrawColumnHeader += (s, e) =>
                {
                    using (var f = new SolidBrush(Tema.Zemin_)) e.Graphics.FillRectangle(f, e.Bounds);
                    using (var k = new Pen(Tema.Kenar)) e.Graphics.DrawRectangle(k, e.Bounds.X - 1, e.Bounds.Y - 1, e.Bounds.Width, e.Bounds.Height);
                    var yon = e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
                    TextRenderer.DrawText(e.Graphics, e.Header.Text, liste.Font, Rectangle.Inflate(e.Bounds, -4, 0), Tema.Metin, yon | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                };
            }
            liste.ItemChecked += (s, e) => { if (!dolduruluyor) Guncelle(); };

            var secim = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8), WrapContents = true };
            secim.Controls.Add(Dugme(Dil.M("Recommended"), () => Isaretle(x => x.Onerilen)));
            secim.Controls.Add(Dugme(Dil.M("All"), () => Isaretle(x => true)));
            secim.Controls.Add(Dugme(Dil.M("None"), () => Isaretle(x => false)));
            ozet = new Label { AutoSize = true, Margin = new Padding(6, 8, 0, 0), UseMnemonic = false };
            secim.Controls.Add(ozet);

            var hedef = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 0, 0, 10) };
            hedef.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            hedef.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            klasorEtiketi = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, Margin = new Padding(0, 6, 8, 0) };
            hedef.Controls.Add(klasorEtiketi, 0, 0);
            hedef.Controls.Add(Dugme(Dil.M("Change folder..."), KlasorSec), 1, 0);

            var alt = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0) };
            var vazgec = Dugme(Dil.M("Cancel"), null);
            vazgec.DialogResult = DialogResult.Cancel;
            cikar = Dugme(Dil.M("Save"), null);
            cikar.DialogResult = DialogResult.OK;
            alt.Controls.Add(vazgec);
            alt.Controls.Add(cikar);

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14, 12, 14, 12) };
            ana.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(liste, 0, 0);
            ana.Controls.Add(secim, 0, 1);
            ana.Controls.Add(hedef, 0, 2);
            ana.Controls.Add(alt, 0, 3);
            Controls.Add(ana);
            AcceptButton = cikar;
            CancelButton = vazgec;
            ResumeLayout(true);
            // Form ölçeklenirken sütunlar ölçeklenmez
            Load += (s, e) =>
            {
                foreach (ColumnHeader c in liste.Columns) c.Width = LogicalToDeviceUnits(c.Width);
                dolduruluyor = false;
                Guncelle();
            };
        }

        static Button Dugme(string metin, Action tikla)
        {
            var b = new Button { Text = metin, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 8, 0), UseVisualStyleBackColor = true };
            if (tikla != null) b.Click += (s, e) => tikla();
            return b;
        }

        void Isaretle(Func<PaketImaji, bool> hangi)
        {
            dolduruluyor = true;
            foreach (ListViewItem x in liste.Items) x.Checked = hangi((PaketImaji)x.Tag);
            dolduruluyor = false;
            Guncelle();
        }

        void Guncelle()
        {
            var l = liste.CheckedItems.Cast<ListViewItem>().Select(x => (PaketImaji)x.Tag).ToList();
            ozet.Text = Dil.M("Selected: {0} of {1}, {2}", l.Count, liste.Items.Count, l.Count == 0 ? "0" : ImajKaydedici.BoyutMetni(l.Sum(x => x.Boyut)));
            klasorEtiketi.Text = Dil.M("Folder: {0}", Klasor);
            cikar.Enabled = l.Count > 0;
        }

        void KlasorSec()
        {
            using var d = new FolderBrowserDialog
            {
                Description = Dil.M("A new folder with the ROM's name is created here"), UseDescriptionForTitle = true, InitialDirectory = ustKlasor
            };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            ustKlasor = d.SelectedPath;
            Guncelle();
        }
    }
}
