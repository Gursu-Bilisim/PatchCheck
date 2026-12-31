using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PatchCheck.Cekirdek;

namespace PatchCheck.Arayuz
{
    /// <summary>
    /// Tek pencere: iki dosya kutusu ve hüküm kartı. Dosyalar içeriğinden tanınır; yalnızca "ANDROID!" imajında
    /// ROM mu recovery mi olduğu sorulur. Program dosyaları okur, cihaza ya da seçilen dosyalara hiçbir şey yazmaz;
    /// yalnızca istenirse ROM'un imajlarını seçilen klasöre çıkarır.
    /// </summary>
    public sealed class AnaPencere : Form
    {
        enum Rol { Rom, Recovery }

        /// <summary>Bir kutunun durumu. Yeni dosya seçilince eski okuma iptal edilir.</summary>
        sealed class Secim
        {
            public DosyaKutusu Kutu;
            public string Yol, Hata;
            public bool Okunuyor;
            public CancellationTokenSource Iptal;
            public RomBilgisi Rom;
            public RecoveryBilgisi Recovery;
            public bool Hazir => Rom != null || Recovery != null;
        }

        readonly Ayarlar ayar;
        readonly Secim rom = new Secim(), rec = new Secim();
        readonly SonucKarti kart;
        readonly Button kaydet, kopyala;
        readonly ProgressBar ilerleme;
        readonly Label durum;
        CihazTablolari tablolar;
        Hukum hukum;
        bool kaydediliyor, kapanmaBekliyor;
        CancellationTokenSource kayitIptal;

        public AnaPencere(Ayarlar ayar, string[] dosyalar)
        {
            this.ayar = ayar;
            SuspendLayout();
            Text = "PatchCheck";
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            Font = Tema.YaziTipi();
            ClientSize = new Size(920, 620);
            MinimumSize = new Size(700, 500);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Tema.Zemin_;
            ForeColor = Tema.Metin;
            Icon = ProgramSimgesi.Al();
            AllowDrop = true;
            Tema.BaslikCubugu(this);

            rom.Kutu = new DosyaKutusu("ROM", Dil.M("Drop the ROM here: OTA zip, payload.bin or the ROM's boot.img."));
            rec.Kutu = new DosyaKutusu("Recovery", Dil.M("Drop the recovery here: OrangeFox or TWRP zip, recovery.img, vendor_boot.img or a Samsung tar."));
            rom.Kutu.SecIstendi += () => DosyaSec(Rol.Rom);
            rec.Kutu.SecIstendi += () => DosyaSec(Rol.Recovery);
            rom.Kutu.KaldirIstendi += () => Kaldir(rom);
            rec.Kutu.KaldirIstendi += () => Kaldir(rec);
            rom.Kutu.Margin = new Padding(0, 0, 6, 0);
            rec.Kutu.Margin = new Padding(6, 0, 0, 0);

            var kutular = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 12) };
            kutular.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            kutular.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            kutular.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            kutular.Controls.Add(rom.Kutu, 0, 0);
            kutular.Controls.Add(rec.Kutu, 1, 0);

            kart = new SonucKarti(ayar.AyrintilarAcik) { Margin = new Padding(0, 0, 0, 10) };
            kart.AyrintilarDegisti += acik => { ayar.AyrintilarAcik = acik; ayar.Yaz(); };

            kaydet = Dugme(Dil.M("Save the ROM's images..."));
            kaydet.Click += async (s, e) => await ImajlariKaydet();
            kopyala = Dugme(Dil.M("Copy report"));
            kopyala.Click += (s, e) => RaporuKopyala();
            durum = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 6, 0), ForeColor = Tema.SonukMetin, UseMnemonic = false };
            ilerleme = new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Width = 140, Height = 14, Anchor = AnchorStyles.Right, Visible = false, Margin = new Padding(6, 0, 0, 0) };

            var alt = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.Controls.Add(kaydet, 0, 0);
            alt.Controls.Add(kopyala, 1, 0);
            alt.Controls.Add(durum, 2, 0);
            alt.Controls.Add(ilerleme, 3, 0);

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(14, 12, 14, 12) };
            ana.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(kutular, 0, 0);
            ana.Controls.Add(kart, 0, 1);
            ana.Controls.Add(alt, 0, 2);
            Controls.Add(ana);
            menu = MenuKur();
            Controls.Add(menu);
            MainMenuStrip = menu;
            ResumeLayout(true);

            foreach (var c in new Control[] { this, rom.Kutu, rec.Kutu }) SurukleBirak(c);
            Guncelle();
            Shown += (s, e) =>
            {
                MenuYazisiniEsitle();
                try { tablolar = CihazTablolari.Yukle(); }
                catch (UyumHatasi h)
                {
                    MessageBox.Show(this, h.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                    return;
                }
                if (dosyalar.Length > 0) DosyalarGeldi(dosyalar, null);
            };
            FormClosed += (s, e) => { rom.Iptal?.Cancel(); rec.Iptal?.Cancel(); kayitIptal?.Cancel(); };
        }

        static Button Dugme(string metin) => new Button
        {
            Text = metin, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(0, 0, 8, 0), UseVisualStyleBackColor = true, Enabled = false
        };

        // ------------------------------------------------------------------ menü

        readonly MenuStrip menu;

        /// <summary>
        /// Menünün yazısını pencerenin yazısına eşitler. MenuStrip yazısını birincil ekranın ölçeğiyle kurar, pencere başka
        /// ölçekteki ekranda açılınca ya da oraya taşınınca düzeltmez: %150'de yazı ufak kalıyordu.
        /// </summary>
        void MenuYazisiniEsitle()
        {
            if (!menu.Font.Equals(Font)) menu.Font = Font;
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            // Alt denetimler ölçeklerini pencereden sonra değiştirir; eşitleme onların ardından yapılır
            if (IsHandleCreated) BeginInvoke(new Action(MenuYazisiniEsitle));
        }

        MenuStrip MenuKur()
        {
            var m = new MenuStrip { BackColor = Tema.Zemin_, ForeColor = Tema.Metin };
            var dosya = new ToolStripMenuItem(Dil.M("&File"));
            dosya.DropDownItems.Add(new ToolStripMenuItem(Dil.M("Choose &ROM..."), null, (s, e) => DosyaSec(Rol.Rom), Keys.Control | Keys.O));
            dosya.DropDownItems.Add(new ToolStripMenuItem(Dil.M("Choose r&ecovery..."), null, (s, e) => DosyaSec(Rol.Recovery), Keys.Control | Keys.R));
            dosya.DropDownItems.Add(new ToolStripMenuItem(Dil.M("&Clear both"), null, (s, e) => { Kaldir(rom); Kaldir(rec); }));
            dosya.DropDownItems.Add(new ToolStripSeparator());
            dosya.DropDownItems.Add(new ToolStripMenuItem(Dil.M("E&xit"), null, (s, e) => Close()));

            var ayarlar = new ToolStripMenuItem(Dil.M("&Settings"));
            var dil = new ToolStripMenuItem(Dil.M("Language"));
            foreach (var (kod, ad) in Dil.Secenekler())
                dil.DropDownItems.Add(new ToolStripMenuItem(ad, null, (s, e) => { ayar.Dil = kod; YenidenBaslat(); }) { Checked = ayar.Dil == kod });
            var tema = new ToolStripMenuItem(Dil.M("Theme"));
            foreach (var (kod, ad) in new[] { ("otomatik", Dil.M("Follow Windows")), ("acik", Dil.M("Light")), ("koyu", Dil.M("Dark")) })
                tema.DropDownItems.Add(new ToolStripMenuItem(ad, null, (s, e) => { ayar.Tema = kod; YenidenBaslat(); }) { Checked = ayar.Tema == kod });
            ayarlar.DropDownItems.Add(dil);
            ayarlar.DropDownItems.Add(tema);

            var hakkinda = new ToolStripMenuItem(Dil.M("&About"), null, (s, e) => { using var f = new HakkindaForm(); f.ShowDialog(this); });
            m.Items.AddRange(new ToolStripItem[] { dosya, ayarlar, hakkinda });
            return m;
        }

        /// <summary>Dil ve tema yalnızca açılışta ayarlanabilir: program seçili dosyalarla yeniden açılır.</summary>
        void YenidenBaslat()
        {
            ayar.Yaz();
            if (kaydediliyor)
            {
                MessageBox.Show(this, Dil.M("The change takes effect the next time the program starts."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var p = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
            foreach (var s in new[] { rom, rec }) if (s.Yol != null) p.ArgumentList.Add(s.Yol);
            Process.Start(p);
            Close();
        }

        // ------------------------------------------------------------------ dosya seçme

        void SurukleBirak(Control c)
        {
            c.AllowDrop = true;
            Rol? ipucu = c == rom.Kutu ? Rol.Rom : c == rec.Kutu ? Rol.Recovery : (Rol?)null;
            c.DragEnter += (s, e) =>
            {
                bool dosyaVar = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
                e.Effect = dosyaVar ? DragDropEffects.Copy : DragDropEffects.None;
                if (dosyaVar) (c as DosyaKutusu)?.Vurgula(true);
            };
            c.DragLeave += (s, e) => (c as DosyaKutusu)?.Vurgula(false);
            c.DragDrop += (s, e) =>
            {
                (c as DosyaKutusu)?.Vurgula(false);
                var yollar = (e.Data?.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>()).Where(File.Exists).Take(2).ToArray();
                // Soru penceresi açılabilir; sürükleme işlemi bitmeden Gezgin kilitli kalmasın
                if (yollar.Length > 0) BeginInvoke(new Action(() => DosyalarGeldi(yollar, yollar.Length == 1 ? ipucu : null)));
            };
        }

        void DosyaSec(Rol rol)
        {
            using var d = new OpenFileDialog
            {
                Title = rol == Rol.Rom ? Dil.M("Choose the ROM") : Dil.M("Choose the recovery"),
                Filter = (rol == Rol.Rom ? Dil.M("ROM (zip, payload.bin, boot.img)") + "|*.zip;*.bin;*.img" : Dil.M("Recovery (zip, img, tar)") + "|*.zip;*.img;*.tar;*.md5")
                         + "|" + Dil.M("All files") + "|*.*"
            };
            if (d.ShowDialog(this) == DialogResult.OK) DosyalarGeldi(new[] { d.FileName }, rol);
        }

        async void DosyalarGeldi(string[] yollar, Rol? ipucu)
        {
            durum.Text = "";
            var turler = new DosyaTuru[yollar.Length];
            var roller = new Rol?[yollar.Length];
            for (int i = 0; i < yollar.Length; i++)
            {
                string yol = yollar[i];
                try { turler[i] = await Task.Run(() => DosyaOkuyucu.Tani(yol)); }
                catch (UyumHatasi e) { HataGoster(yol, e.Message); return; }
                if (IsDisposed) return;
                switch (turler[i])
                {
                    case DosyaTuru.RomPaketi: case DosyaTuru.Payload: roller[i] = Rol.Rom; break;
                    case DosyaTuru.RecoveryPaketi: case DosyaTuru.VendorBootImaji: roller[i] = Rol.Recovery; break;
                    case DosyaTuru.Bilinmiyor:
                        HataGoster(yol, Dil.M("This is neither a ROM nor a recovery: no payload.bin, boot.img or recovery image was found in it."));
                        return;
                }
            }
            for (int i = 0; i < yollar.Length; i++)
            {
                if (roller[i] != null) continue;
                // "ANDROID!" imajı: kutuya bırakıldıysa kullanıcı söylemiş olur; iki dosyadan biri belliyse öteki kalan kutunundur
                Rol? oteki = yollar.Length == 2 ? roller[1 - i] : null;
                if (ipucu != null) roller[i] = ipucu;
                else if (oteki != null) roller[i] = oteki == Rol.Rom ? Rol.Recovery : Rol.Rom;
                else
                {
                    string yol = yollar[i];
                    bool oneri = await Task.Run(() => DosyaOkuyucu.RecoveryOlabilir(yol));
                    if (IsDisposed) return;
                    roller[i] = RolSor(yol, oneri);
                    if (roller[i] == null) return;
                }
            }
            if (roller.Length == 2 && roller[0] == roller[1])
            {
                MessageBox.Show(this, roller[0] == Rol.Rom ? Dil.M("Both files are ROMs. Choose one ROM and one recovery.") : Dil.M("Both files are recoveries. Choose one ROM and one recovery."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (ipucu != null && roller[0] != ipucu)
                durum.Text = roller[0] == Rol.Rom ? Dil.M("This file is a ROM, so it was put in the ROM box.") : Dil.M("This file is a recovery, so it was put in the recovery box.");
            for (int i = 0; i < yollar.Length; i++) Oku(roller[i].Value, yollar[i]);
        }

        Rol? RolSor(string yol, bool recoveryOnerilir)
        {
            var romDugmesi = new TaskDialogCommandLinkButton(Dil.M("The ROM's boot image"));
            var recDugmesi = new TaskDialogCommandLinkButton(Dil.M("A recovery image"));
            var sayfa = new TaskDialogPage
            {
                Caption = Text,
                Heading = Dil.M("What is this file?"),
                Text = Path.GetFileName(yol) + "\n\n" + Dil.M("Boot and recovery images have the same header, so they cannot be told apart from the content."),
                AllowCancel = true
            };
            sayfa.Buttons.Add(romDugmesi);
            sayfa.Buttons.Add(recDugmesi);
            sayfa.Buttons.Add(TaskDialogButton.Cancel);
            sayfa.DefaultButton = recoveryOnerilir ? recDugmesi : romDugmesi;
            var b = TaskDialog.ShowDialog(this, sayfa);
            return b == romDugmesi ? Rol.Rom : b == recDugmesi ? Rol.Recovery : (Rol?)null;
        }

        void HataGoster(string yol, string ileti) =>
            MessageBox.Show(this, Path.GetFileName(yol) + "\n\n" + ileti, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

        // ------------------------------------------------------------------ okuma

        static void Sifirla(Secim s)
        {
            s.Iptal?.Cancel();
            s.Iptal = null;
            s.Yol = s.Hata = null;
            s.Rom = null;
            s.Recovery = null;
            s.Okunuyor = false;
        }

        void Kaldir(Secim s)
        {
            Sifirla(s);
            durum.Text = "";
            Guncelle();
        }

        async void Oku(Rol rol, string yol)
        {
            var s = rol == Rol.Rom ? rom : rec;
            Sifirla(s);
            var iptal = s.Iptal = new CancellationTokenSource();
            s.Yol = yol;
            s.Okunuyor = true;
            Guncelle();
            RomBilgisi r = null;
            RecoveryBilgisi c = null;
            string hata = null;
            try
            {
                if (rol == Rol.Rom) r = await Task.Run(() => DosyaOkuyucu.RomOku(yol, iptal.Token));
                else c = await Task.Run(() => DosyaOkuyucu.RecoveryOku(yol, iptal.Token));
            }
            catch (OperationCanceledException) { }
            catch (UyumHatasi e) { hata = e.Message; }
            catch (Exception e) { hata = Dil.M("Unexpected error: {0}", e.Message); }
            // Bu arada başka dosya seçildiyse ya da pencere kapandıysa sonuç atılır
            if (s.Iptal != iptal || IsDisposed) return;
            s.Okunuyor = false;
            s.Rom = r;
            s.Recovery = c;
            s.Hata = hata;
            Guncelle();
        }

        // ------------------------------------------------------------------ gösterme

        void Guncelle()
        {
            KutuyuGuncelle(rom);
            KutuyuGuncelle(rec);
            bool okunuyor = rom.Okunuyor || rec.Okunuyor;
            ilerleme.Visible = okunuyor || kaydediliyor;
            KaydetDugmesi();
            hukum = null;

            if (rom.Hata != null || rec.Hata != null)
                kart.Bilgi(Dil.M("No result: a file could not be read."), string.Join("\n\n", new[] { rom, rec }.Where(x => x.Hata != null).Select(x => Path.GetFileName(x.Yol) + ": " + x.Hata)), true);
            else if (okunuyor)
                kart.Bilgi(Dil.M("Reading..."), Dil.M("Nothing is unpacked to disk."));
            else if (rec.Recovery != null && rom.Rom != null)
                HukmuGoster(HukumVerici.Ver(rom.Rom, rec.Recovery, tablolar));
            else if (rec.Recovery != null && HukumVerici.RomsuzVer(rec.Recovery, tablolar) is Hukum h)
                HukmuGoster(h);
            else if (rec.Recovery != null)
                kart.Bilgi(Dil.M("Now choose the ROM you are going to install."), Dil.M("This recovery depends on the ROM build, so it cannot be checked on its own."));
            else if (rom.Rom != null)
                kart.Bilgi(Dil.M("Now choose the recovery."), "");
            else
                kart.Bilgi(Dil.M("Does this recovery fit the ROM you are going to install?"), Dil.M("Choose both files, or drop them anywhere on this window. The program only reads the files; it does not write to the phone."));
            kopyala.Enabled = hukum != null;
        }

        void HukmuGoster(Hukum h)
        {
            hukum = h;
            kart.Goster(h);
        }

        static void KutuyuGuncelle(Secim s)
        {
            if (s.Yol == null) { s.Kutu.Bosalt(); return; }
            string ad = Path.GetFileName(s.Yol);
            if (s.Hata != null) { s.Kutu.Goster(ad, s.Hata, true); return; }
            if (!s.Hazir) { s.Kutu.Goster(ad, Dil.M("Reading...")); return; }
            var i = s.Rom != null ? s.Rom.Boot : s.Recovery.Imaj;
            string cihaz = s.Rom != null ? s.Rom.Cihaz : i.Cihaz;
            string yama = s.Rom != null ? s.Rom.Yama : i.YamaTarihi;
            var p = new List<string>();
            if (cihaz != null) p.Add(cihaz);
            int android = s.Rom != null ? s.Rom.AndroidAna : i.AndroidAna;
            if (android > 0) p.Add("Android " + android);
            if (yama != null) p.Add(Dil.M("security patch {0}", yama));
            s.Kutu.Goster(ad, string.Join(", ", p));
        }

        // ------------------------------------------------------------------ rapor ve kaydetme

        void RaporuKopyala()
        {
            if (hukum == null) return;
            try
            {
                Clipboard.SetText(HukumVerici.Rapor(hukum, rom.Rom, rec.Recovery, HakkindaForm.Surum()));
                durum.Text = Dil.M("The report was copied to the clipboard.");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                durum.Text = Dil.M("The clipboard is in use by another program. Try again.");
            }
        }

        async Task ImajlariKaydet()
        {
            if (kaydediliyor)
            {
                kayitIptal.Cancel();
                kaydet.Enabled = false;
                durum.Text = Dil.M("Stopping...");
                return;
            }
            string yol = rom.Rom.Yol;
            List<string> secilen;
            string klasor;
            kaydet.Enabled = false;
            try
            {
                var liste = await Task.Run(() => ImajKaydedici.Listele(yol));
                if (IsDisposed) return;
                using var f = new ImajSecForm(yol, liste);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                secilen = f.Secilenler;
                klasor = f.Klasor;
            }
            catch (UyumHatasi e) { HataGoster(yol, e.Message); return; }
            finally { if (!IsDisposed) KaydetDugmesi(); }

            kayitIptal = new CancellationTokenSource();
            kaydediliyor = true;
            KaydetDugmesi();
            ilerleme.Style = ProgressBarStyle.Continuous;
            ilerleme.Value = 0;
            ilerleme.Visible = true;
            int yuzde = -1;
            var bildir = new Progress<double>(o =>
            {
                int y = (int)(o * 100);
                if (y == yuzde || !kaydediliyor || kayitIptal.IsCancellationRequested) return;
                yuzde = y;
                ilerleme.Value = y;
                durum.Text = Dil.M("Saving the images: {0}%", y);
            });
            string ileti = null;
            var simge = MessageBoxIcon.Information;
            try
            {
                var l = await Task.Run(() => ImajKaydedici.Kaydet(yol, klasor, secilen, bildir, kayitIptal.Token));
                var yazilan = l.Where(x => x.Yazildi).Select(x => Path.GetFileName(x.Yol)).ToList();
                var duran = l.Where(x => !x.Yazildi).Select(x => Path.GetFileName(x.Yol)).ToList();
                ileti = klasor;
                if (yazilan.Count > 0) ileti += "\n\n" + Dil.M("Saved and verified: {0}", string.Join(", ", yazilan));
                if (duran.Count > 0) ileti += "\n\n" + Dil.M("Not saved, because the file exists already: {0}", string.Join(", ", duran));
            }
            catch (OperationCanceledException) { }
            catch (UyumHatasi e) { ileti = e.Message; simge = MessageBoxIcon.Warning; }
            catch (Exception e) { ileti = Dil.M("Unexpected error: {0}", e.Message); simge = MessageBoxIcon.Warning; }
            kaydediliyor = false;
            if (kapanmaBekliyor) { Close(); return; }
            if (IsDisposed) return;
            durum.Text = ileti == null ? Dil.M("Stopped. No unfinished file was left behind.") : "";
            ilerleme.Style = ProgressBarStyle.Marquee;
            ilerleme.Visible = rom.Okunuyor || rec.Okunuyor;
            KaydetDugmesi();
            if (ileti != null) MessageBox.Show(this, ileti, Text, MessageBoxButtons.OK, simge);
        }

        void KaydetDugmesi()
        {
            kaydet.Text = kaydediliyor ? Dil.M("Stop saving") : Dil.M("Save the ROM's images...");
            kaydet.Enabled = kaydediliyor || (rom.Rom != null && rom.Rom.ImajlariKaydedilebilir);
        }

        /// <summary>Kaydetme sürerken kapatılırsa önce durdurulur; yarım dosyalar silinince pencere kapanır.</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (kaydediliyor)
            {
                kapanmaBekliyor = true;
                kayitIptal.Cancel();
                kaydet.Enabled = false;
                durum.Text = Dil.M("Stopping...");
                e.Cancel = true;
            }
            base.OnFormClosing(e);
        }
    }
}
