using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Windows.Forms;
using YMH219_Translator.Models;
using YMH219_Translator.Services;

namespace YMH219_Translator
{
    public partial class Form1 : Form
    {
        private readonly CeviriServisi _ceviriServisi = new();
        private readonly SpeechSynthesizer _synthesizer = new();
        private readonly ToolTip _toolTip = new();
        private readonly List<CeviriSonucu> _ceviriGecmisi = new();

        // Üst Dil Seçim Kontrolleri
        private ComboBox cmbKaynakDil = null!;
        private ComboBox cmbHedefDil = null!;
        private Button btnSwapDil = null!;
        private Button btnCevir = null!;
        private Button btnTemizle = null!;

        // Sol Panel Kontrolleri
        private TextBox txtKaynakMetin = null!;
        private TextBox txtCevrilenMetin = null!;
        private Label lblKarakterSayaci = null!;
        private Button btnSesliKaynak = null!;
        private Button btnSesliHedef = null!;
        private Button btnKopyala = null!;

        // Sağ Panel Kontrolleri
        private ListBox lstSozlukAlternatifler = null!;
        private ListBox lstCeviriGecmisi = null!;
        private Button btnGecmisKaydet = null!;
        private Button btnGecmisTemizle = null!;
        private Label lblDurum = null!;

        // Renk Paleti
        private readonly Color _clrBg = Color.FromArgb(238, 242, 247);
        private readonly Color _clrCard = Color.White;
        private readonly Color _clrPrimary = Color.FromArgb(37, 99, 235);
        private readonly Color _clrSuccess = Color.FromArgb(16, 148, 92);
        private readonly Color _clrPurple = Color.FromArgb(109, 40, 217);
        private readonly Color _clrAmber = Color.FromArgb(217, 119, 6);
        private readonly Color _clrDanger = Color.FromArgb(220, 38, 38);
        private readonly Color _clrTextDark = Color.FromArgb(30, 41, 59);
        private readonly Color _clrTextMuted = Color.FromArgb(100, 116, 139);

        public Form1()
        {
            InitializeComponent();
            SetupCustomUI();
            LoadLanguages();
            BindEvents();
        }

        private void SetupCustomUI()
        {
            this.Text = "YMH219 — Çok Dilli Sözlük ve Çeviri Uygulaması (API)";
            this.Size = new Size(1160, 760);
            this.MinimumSize = new Size(980, 660);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = _clrBg;
            this.Font = new Font("Segoe UI", 9.5F);

            _toolTip.AutoPopDelay = 5000;
            _toolTip.InitialDelay = 300;
            _synthesizer.SetOutputToDefaultAudioDevice();

            // ==================== ALT DURUM ÇUBUĞU ====================
            Panel pnlStatus = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                BackColor = Color.FromArgb(226, 232, 240),
                Padding = new Padding(16, 8, 16, 8)
            };

            lblDurum = new Label
            {
                Text = "● Hazır — MyMemory Translation API bağlantısı aktif (Ctrl+Enter ile hızlı çeviri)",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = _clrPrimary
            };
            pnlStatus.Controls.Add(lblDurum);

            // ==================== ÜST DİL SEÇİM VE ÇEVİRİ ÇUBUĞU ====================
            Panel pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = _clrCard,
                Padding = new Padding(14, 12, 14, 12)
            };

            FlowLayoutPanel flpTop = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            Label lblKaynakSec = new Label
            {
                Text = "Kaynak Dil:",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = _clrTextDark,
                Margin = new Padding(0, 8, 6, 0)
            };

            cmbKaynakDil = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10F),
                Margin = new Padding(0, 3, 8, 0)
            };

            btnSwapDil = CreateActionButton("⇄", 44, Color.FromArgb(71, 85, 105), Color.White,
                "Kaynak ve hedef dilleri yer değiştirir");

            Label lblHedefSec = new Label
            {
                Text = "Hedef Dil:",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = _clrTextDark,
                Margin = new Padding(8, 8, 6, 0)
            };

            cmbHedefDil = new ComboBox
            {
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10F),
                Margin = new Padding(0, 3, 14, 0)
            };

            btnCevir = CreateActionButton("🌐 Çevir (Ctrl+Enter)", 175, _clrPrimary, Color.White,
                "Girilen metni seçilen hedef dile asenkron olarak çevirir");

            btnTemizle = CreateActionButton("🧹 Temizle", 105, Color.FromArgb(100, 116, 139), Color.White,
                "Kaynak ve çevrilen metin kutularını temizler");

            flpTop.Controls.AddRange(new Control[]
            {
                lblKaynakSec, cmbKaynakDil, btnSwapDil, lblHedefSec, cmbHedefDil, btnCevir, btnTemizle
            });
            pnlTopBar.Controls.Add(flpTop);

            // ==================== ANA 2 SÜTUNLU YAPI ====================
            TableLayoutPanel mainGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(12)
            };
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // ==================== SOL PANEL (METİN GİRİŞİ VE ÇEVİRİ SONUCU) ====================
            TableLayoutPanel leftStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, 6, 0)
            };
            leftStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));

            // Üst Kart: Kaynak Metin
            Panel pnlSourceCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _clrCard,
                Padding = new Padding(14),
                Margin = new Padding(0, 0, 0, 6)
            };

            Panel pnlSourceHeader = new Panel { Dock = DockStyle.Top, Height = 34 };
            Label lblSourceTitle = new Label
            {
                Text = "✍️ Kaynak Metin (Kelime veya Cümle)",
                Dock = DockStyle.Left,
                Width = 300,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = _clrTextDark
            };

            btnSesliKaynak = CreateActionButton("🔊 Dinle", 92, _clrPurple, Color.White,
                "Kaynak metni sesli olarak okur");
            btnSesliKaynak.Dock = DockStyle.Right;
            btnSesliKaynak.Height = 30;

            pnlSourceHeader.Controls.Add(btnSesliKaynak);
            pnlSourceHeader.Controls.Add(lblSourceTitle);

            lblKarakterSayaci = new Label
            {
                Text = "0 / 500 karakter",
                Dock = DockStyle.Bottom,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = _clrTextMuted
            };

            txtKaynakMetin = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                MaxLength = 500,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 12F),
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = _clrTextDark,
                PlaceholderText = "Çevirmek istediğiniz kelime veya cümleyi buraya yazın..."
            };

            pnlSourceCard.Controls.Add(txtKaynakMetin);
            pnlSourceCard.Controls.Add(lblKarakterSayaci);
            pnlSourceCard.Controls.Add(pnlSourceHeader);

            // Alt Kart: Çeviri Sonucu
            Panel pnlTargetCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _clrCard,
                Padding = new Padding(14),
                Margin = new Padding(0, 6, 0, 0)
            };

            Panel pnlTargetHeader = new Panel { Dock = DockStyle.Top, Height = 34 };
            Label lblTargetTitle = new Label
            {
                Text = "🌍 Çeviri Sonucu",
                Dock = DockStyle.Left,
                Width = 220,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = _clrSuccess
            };

            FlowLayoutPanel flpTargetBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 205,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            btnKopyala = CreateActionButton("📋 Kopyala", 95, Color.FromArgb(71, 85, 105), Color.White,
                "Çevrilen metni panoya kopyalar");
            btnKopyala.Height = 30;

            btnSesliHedef = CreateActionButton("🔊 Seslendir", 100, _clrSuccess, Color.White,
                "Çevrilen metni sesli olarak okutur");
            btnSesliHedef.Height = 30;

            flpTargetBtns.Controls.Add(btnKopyala);
            flpTargetBtns.Controls.Add(btnSesliHedef);

            pnlTargetHeader.Controls.Add(flpTargetBtns);
            pnlTargetHeader.Controls.Add(lblTargetTitle);

            txtCevrilenMetin = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(240, 253, 244),
                ForeColor = Color.FromArgb(20, 83, 45)
            };

            pnlTargetCard.Controls.Add(txtCevrilenMetin);
            pnlTargetCard.Controls.Add(pnlTargetHeader);

            leftStack.Controls.Add(pnlSourceCard, 0, 0);
            leftStack.Controls.Add(pnlTargetCard, 0, 1);

            // ==================== SAĞ PANEL (SÖZLÜK EŞLEŞMELERİ VE ÇEVİRİ GEÇMİŞİ) ====================
            TableLayoutPanel rightStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(6, 0, 0, 0)
            };
            rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));

            // Üst Kart: Sözlük Karşılıkları
            Panel pnlDictCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _clrCard,
                Padding = new Padding(14),
                Margin = new Padding(0, 0, 0, 6)
            };

            Label lblDictTitle = new Label
            {
                Text = "📖 Sözlük Eşleşmeleri & Alternatif Anlamlar",
                Dock = DockStyle.Top,
                Height = 30,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = _clrTextDark
            };

            lstSozlukAlternatifler = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 46,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            lstSozlukAlternatifler.DrawItem += LstSozlukAlternatifler_DrawItem;

            pnlDictCard.Controls.Add(lstSozlukAlternatifler);
            pnlDictCard.Controls.Add(lblDictTitle);

            // Alt Kart: Çeviri Geçmişi ve Dışa Aktarma
            Panel pnlHistoryCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = _clrCard,
                Padding = new Padding(14),
                Margin = new Padding(0, 6, 0, 0)
            };

            Panel pnlHistoryHeader = new Panel { Dock = DockStyle.Top, Height = 34 };
            Label lblHistoryTitle = new Label
            {
                Text = "🕘 Çeviri Geçmişi",
                Dock = DockStyle.Left,
                Width = 180,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = _clrTextDark
            };

            FlowLayoutPanel flpHistBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 225,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            btnGecmisTemizle = CreateActionButton("Sil", 62, _clrDanger, Color.White,
                "Çeviri geçmişi listesini temizler");
            btnGecmisTemizle.Height = 28;

            btnGecmisKaydet = CreateActionButton("💾 Geçmişi Kaydet", 148, _clrAmber, Color.White,
                "Çeviri geçmişini .csv veya .txt dosyası olarak kaydeder");
            btnGecmisKaydet.Height = 28;

            flpHistBtns.Controls.Add(btnGecmisTemizle);
            flpHistBtns.Controls.Add(btnGecmisKaydet);

            pnlHistoryHeader.Controls.Add(flpHistBtns);
            pnlHistoryHeader.Controls.Add(lblHistoryTitle);

            lstCeviriGecmisi = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 48,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            lstCeviriGecmisi.DrawItem += LstCeviriGecmisi_DrawItem;

            pnlHistoryCard.Controls.Add(lstCeviriGecmisi);
            pnlHistoryCard.Controls.Add(pnlHistoryHeader);

            rightStack.Controls.Add(pnlDictCard, 0, 0);
            rightStack.Controls.Add(pnlHistoryCard, 0, 1);

            mainGrid.Controls.Add(leftStack, 0, 0);
            mainGrid.Controls.Add(rightStack, 1, 0);

            this.Controls.Add(mainGrid);
            this.Controls.Add(pnlTopBar);
            this.Controls.Add(pnlStatus);
        }

        private Button CreateActionButton(string text, int width, Color backColor, Color foreColor, string tooltip)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, 36),
                Margin = new Padding(0, 2, 6, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                FlatAppearance = { BorderSize = 0 }
            };
            _toolTip.SetToolTip(btn, tooltip);
            return btn;
        }

        private void LoadLanguages()
        {
            var kaynakDiller = CeviriServisi.HazirDilleriGetir();
            var hedefDiller = CeviriServisi.HazirDilleriGetir();

            cmbKaynakDil.DataSource = kaynakDiller;
            cmbHedefDil.DataSource = hedefDiller;

            // Varsayılan: Türkçe -> İngilizce
            cmbKaynakDil.SelectedIndex = 0;
            cmbHedefDil.SelectedIndex = 1;
        }

        // ==================== ÖZEL ÇİZİM: SÖZLÜK EŞLEŞMELERİ ====================
        private void LstSozlukAlternatifler_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstSozlukAlternatifler.Items.Count) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush bg = new SolidBrush(Color.FromArgb(248, 250, 252)))
            {
                g.FillRectangle(bg, e.Bounds);
            }

            if (lstSozlukAlternatifler.Items[e.Index] is SozlukEslesmesi item)
            {
                Rectangle card = new Rectangle(e.Bounds.Left + 4, e.Bounds.Top + 3, e.Bounds.Width - 8, e.Bounds.Height - 6);
                using (SolidBrush cardBg = new SolidBrush(Color.White))
                using (Pen border = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    g.FillRectangle(cardBg, card);
                    g.DrawRectangle(border, card);
                }

                string skorText = $"%{item.EslesmePuani:F0} eşleşme";
                Rectangle badgeRect = new Rectangle(card.Right - 96, card.Top + 8, 88, 22);
                using (SolidBrush bBg = new SolidBrush(Color.FromArgb(219, 234, 254)))
                using (SolidBrush bFg = new SolidBrush(_clrPrimary))
                {
                    g.FillRectangle(bBg, badgeRect);
                    TextRenderer.DrawText(g, skorText, new Font("Segoe UI", 8F, FontStyle.Bold), badgeRect, _clrPrimary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                Rectangle mainRect = new Rectangle(card.Left + 8, card.Top + 4, badgeRect.Left - card.Left - 12, 20);
                TextRenderer.DrawText(g, item.HedefKarsilik, new Font("Segoe UI", 9.5F, FontStyle.Bold), mainRect, _clrTextDark,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle subRect = new Rectangle(card.Left + 8, card.Top + 23, badgeRect.Left - card.Left - 12, 16);
                TextRenderer.DrawText(g, $"Alan: {item.Kategori}", new Font("Segoe UI", 8F), subRect, _clrTextMuted,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // ==================== ÖZEL ÇİZİM: ÇEVİRİ GEÇMİŞİ ====================
        private void LstCeviriGecmisi_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstCeviriGecmisi.Items.Count) return;

            Graphics g = e.Graphics;
            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (SolidBrush bg = new SolidBrush(Color.FromArgb(248, 250, 252)))
            {
                g.FillRectangle(bg, e.Bounds);
            }

            if (lstCeviriGecmisi.Items[e.Index] is CeviriSonucu res)
            {
                Rectangle card = new Rectangle(e.Bounds.Left + 4, e.Bounds.Top + 2, e.Bounds.Width - 8, e.Bounds.Height - 4);
                using (SolidBrush cardBg = new SolidBrush(isSelected ? Color.FromArgb(219, 234, 254) : Color.White))
                using (Pen border = new Pen(isSelected ? _clrPrimary : Color.FromArgb(203, 213, 225)))
                {
                    g.FillRectangle(cardBg, card);
                    g.DrawRectangle(border, card);
                }

                string langBadge = $"{res.KaynakDil.Kod.ToUpperInvariant()} → {res.HedefDil.Kod.ToUpperInvariant()}";
                Rectangle bRect = new Rectangle(card.Right - 84, card.Top + 10, 76, 22);
                using (SolidBrush bBg = new SolidBrush(Color.FromArgb(220, 252, 231)))
                {
                    g.FillRectangle(bBg, bRect);
                    TextRenderer.DrawText(g, langBadge, new Font("Segoe UI", 8F, FontStyle.Bold), bRect,
                        Color.FromArgb(21, 128, 61), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                Rectangle r1 = new Rectangle(card.Left + 8, card.Top + 4, bRect.Left - card.Left - 12, 18);
                TextRenderer.DrawText(g, res.KaynakMetin, new Font("Segoe UI", 8.5F), r1, _clrTextMuted,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle r2 = new Rectangle(card.Left + 8, card.Top + 22, bRect.Left - card.Left - 12, 20);
                TextRenderer.DrawText(g, res.CevrilenMetin, new Font("Segoe UI", 9.5F, FontStyle.Bold), r2, _clrTextDark,
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private void BindEvents()
        {
            txtKaynakMetin.TextChanged += (s, e) =>
            {
                lblKarakterSayaci.Text = $"{txtKaynakMetin.Text.Length} / {txtKaynakMetin.MaxLength} karakter";
            };

            // Ctrl+Enter ile Hızlı Çeviri
            txtKaynakMetin.KeyDown += async (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await CeviriYapAsync();
                }
            };

            btnCevir.Click += async (s, e) => await CeviriYapAsync();

            // Dilleri Yer Değiştir (Swap)
            btnSwapDil.Click += (s, e) =>
            {
                int kIdx = cmbKaynakDil.SelectedIndex;
                int hIdx = cmbHedefDil.SelectedIndex;
                cmbKaynakDil.SelectedIndex = hIdx;
                cmbHedefDil.SelectedIndex = kIdx;

                if (!string.IsNullOrWhiteSpace(txtCevrilenMetin.Text))
                {
                    txtKaynakMetin.Text = txtCevrilenMetin.Text;
                    txtCevrilenMetin.Clear();
                }
            };

            // Temizle
            btnTemizle.Click += (s, e) =>
            {
                txtKaynakMetin.Clear();
                txtCevrilenMetin.Clear();
                lstSozlukAlternatifler.Items.Clear();
                UpdateStatus("Metin alanları temizlendi.", true);
            };

            // Kopyala
            btnKopyala.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(txtCevrilenMetin.Text))
                {
                    Clipboard.SetText(txtCevrilenMetin.Text);
                    UpdateStatus("Çevrilen metin panoya kopyalandı.", true);
                }
            };

            // Sesli Okuma (Kaynak ve Hedef)
            btnSesliKaynak.Click += (s, e) =>
            {
                if (cmbKaynakDil.SelectedItem is DilSecenegi dil)
                    MetniSeslendir(txtKaynakMetin.Text, dil);
            };

            btnSesliHedef.Click += (s, e) =>
            {
                if (cmbHedefDil.SelectedItem is DilSecenegi dil)
                    MetniSeslendir(txtCevrilenMetin.Text, dil);
            };

            // Sözlük Alternatifine Tıklayınca Hedef Kutuya Aktar
            lstSozlukAlternatifler.SelectedIndexChanged += (s, e) =>
            {
                if (lstSozlukAlternatifler.SelectedItem is SozlukEslesmesi secilen)
                {
                    txtCevrilenMetin.Text = secilen.HedefKarsilik;
                    UpdateStatus($"Alternatif karşılık seçildi: {secilen.HedefKarsilik}", true);
                }
            };

            // Geçmişten Satır Seçince Geri Yükle
            lstCeviriGecmisi.SelectedIndexChanged += (s, e) =>
            {
                if (lstCeviriGecmisi.SelectedItem is CeviriSonucu gecmisItem)
                {
                    txtKaynakMetin.Text = gecmisItem.KaynakMetin;
                    txtCevrilenMetin.Text = gecmisItem.CevrilenMetin;
                    lstSozlukAlternatifler.Items.Clear();
                    foreach (var alt in gecmisItem.Alternatifler)
                        lstSozlukAlternatifler.Items.Add(alt);
                }
            };

            // Geçmişi Dosyaya Kaydet
            btnGecmisKaydet.Click += (s, e) =>
            {
                if (_ceviriGecmisi.Count == 0)
                {
                    MessageBox.Show("Kaydedilecek çeviri geçmişi bulunmuyor.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                using SaveFileDialog sfd = new SaveFileDialog
                {
                    Title = "Çeviri Geçmişini Kaydet",
                    Filter = "CSV Tablosu (*.csv)|*.csv|Metin Belgesi (*.txt)|*.txt",
                    FileName = $"Ceviri_Gecmisi_{DateTime.Now:yyyyMMdd_HHmm}"
                };

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        _ceviriServisi.GecmisiDosyayaKaydet(_ceviriGecmisi, sfd.FileName);
                        UpdateStatus("Çeviri geçmişi dosyaya kaydedildi.", true);
                        MessageBox.Show("Çeviri geçmişi başarıyla kaydedildi.", "Kayıt Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Dosya kaydetme hatası:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };

            // Geçmişi Sil
            btnGecmisTemizle.Click += (s, e) =>
            {
                _ceviriGecmisi.Clear();
                lstCeviriGecmisi.Items.Clear();
                UpdateStatus("Çeviri geçmişi temizlendi.", true);
            };

            this.FormClosing += (s, e) =>
            {
                _synthesizer.Dispose();
                _ceviriServisi.Dispose();
            };
        }

        private async Task CeviriYapAsync()
        {
            if (cmbKaynakDil.SelectedItem is not DilSecenegi kaynakDil ||
                cmbHedefDil.SelectedItem is not DilSecenegi hedefDil)
                return;

            // Arayüzü bloklamadan yükleniyor durumuna al
            btnCevir.Enabled = false;
            btnCevir.Text = "⏳ Çevriliyor...";
            UpdateStatus($"API'ye asenkron istek gönderiliyor ({kaynakDil.Ad} → {hedefDil.Ad})...", true);

            try
            {
                var yanit = await _ceviriServisi.CevirAsync(txtKaynakMetin.Text, kaynakDil, hedefDil);

                if (yanit.Basarili && yanit.Sonuc != null)
                {
                    txtCevrilenMetin.Text = yanit.Sonuc.CevrilenMetin;

                    lstSozlukAlternatifler.Items.Clear();
                    foreach (var alt in yanit.Sonuc.Alternatifler)
                    {
                        lstSozlukAlternatifler.Items.Add(alt);
                    }

                    _ceviriGecmisi.Insert(0, yanit.Sonuc);
                    lstCeviriGecmisi.Items.Clear();
                    foreach (var g in _ceviriGecmisi)
                    {
                        lstCeviriGecmisi.Items.Add(g);
                    }

                    UpdateStatus($"Çeviri tamamlandı ({kaynakDil.Kod.ToUpperInvariant()} → {hedefDil.Kod.ToUpperInvariant()}) • {yanit.Sonuc.Alternatifler.Count} sözlük eşleşmesi bulundu.", true);
                }
                else
                {
                    UpdateStatus("Çeviri başarısız oldu.", false);
                    MessageBox.Show(yanit.HataMesaji, "Çeviri / Bağlantı Uyarısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                btnCevir.Enabled = true;
                btnCevir.Text = "🌐 Çevir (Ctrl+Enter)";
            }
        }

        private void MetniSeslendir(string metin, DilSecenegi dil)
        {
            if (string.IsNullOrWhiteSpace(metin)) return;

            try
            {
                _synthesizer.SpeakAsyncCancelAll();
                var sesler = _synthesizer.GetInstalledVoices(new CultureInfo(dil.KulturKodu));
                if (sesler.Any(v => v.Enabled))
                {
                    _synthesizer.SelectVoice(sesler.First(v => v.Enabled).VoiceInfo.Name);
                }
                _synthesizer.SpeakAsync(metin);
                UpdateStatus($"Sesli okuma başlatıldı ({dil.Ad})...", true);
            }
            catch (Exception ex)
            {
                UpdateStatus($"Sesli okuma hatası: {ex.Message}", false);
            }
        }

        private void UpdateStatus(string mesaj, bool basarili)
        {
            lblDurum.Text = $"● {mesaj}";
            lblDurum.ForeColor = basarili ? _clrPrimary : _clrDanger;
        }
    }
}