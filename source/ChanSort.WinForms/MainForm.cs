using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ChanSort.Api;
using ChanSort.Api.Turksat;

namespace ChanSort.WinForms
{
  public class MainForm : Form
  {
    private readonly PluginLoader _pluginLoader = new PluginLoader();
    private readonly RecentFilesManager _recentFiles = new RecentFilesManager();
    private readonly Editor _editor = new Editor();

    private SerializerBase _serializer;
    private DataRoot _dataRoot;
    private ChannelList _currentList;
    private ChannelInfo _selectedChannel;
    private ChannelInfo _markedForSwap;
    private int _subListIndex; // 0 = Pr#, 1..8 = Fav A..H
    private bool _splitView = false; // Varsayılan: Orijinal ChanSort tek geniş tablo
    private Rectangle _dragBoxFromMouseDown = Rectangle.Empty;
    private bool _isPopulatingGrid;

    // Menü & Üst Barlar
    private ToolStripMenuItem _mnuRecentFiles;
    private ToolStripMenuItem _mnuSplitView;
    private ToolStripMenuItem _mnuFineTunePanel;
    private ToolStripMenuItem _mnuDeviceSettings;
    private ToolStripMenuItem _mnuCleanup;
    private ToolStripMenuItem _mnuRestoreBackup;

    // Ekleme modu şeridi
    private RadioButton _rbBefore;
    private RadioButton _rbAfter;
    private RadioButton _rbReplace;
    private NumericUpDown _numSlot;
    private CheckBox _chkCloseGap;

    // Sekmeler (Kaynak Liste & Pr#/Fav A..E)
    private TabControl _tabSources;
    private TabControl _tabSubLists;

    // Hızlı işlem barı
    private TextBox _txtSearch;

    // Ana Tablolar
    private SplitContainer _mainSplit;
    private DataGridView _dgvLeft;
    private Panel _rightListContainer;
    private CheckBox _chkOnlyUnassigned;
    private DataGridView _dgvRight;

    // İsteğe Bağlı Sağ İnce Ayar Paneli (varsayılan gizli)
    private Panel _fineTunePanel;
    private NumericUpDown _numProgNr;
    private TextBox _txtName;
    private NumericUpDown _numFreq;
    private ComboBox _cmbPolarity;
    private NumericUpDown _numSr;
    private ComboBox _cmbFec;
    private NumericUpDown _numVpid;
    private NumericUpDown _numApid;
    private TextBox _txtSatellite;
    private CheckBox _chkEncrypted;
    private CheckBox _chkSkip;
    private CheckBox _chkLock;
    private CheckBox _chkHidden;
    private Button _btnApplyFineTune;
    private Button _btnAddChannel;

    private StatusStrip _statusStrip;
    private ToolStripStatusLabel _lblStatus;

    public MainForm(string initialFile = null)
    {
      _pluginLoader.DiscoverPlugins();
      InitializeUi();
      if (!string.IsNullOrWhiteSpace(initialFile) && File.Exists(initialFile))
        OpenChannelFile(initialFile);
      else
        CreateEmptyList();
    }

    private void InitializeUi()
    {
      Text = "ChanSort Pro (.NET 8) - TV Kanal Listesi Editörü";
      Size = new Size(1380, 820);
      MinimumSize = new Size(1050, 620);
      StartPosition = FormStartPosition.CenterScreen;
      KeyPreview = true;
      KeyDown += MainForm_KeyDown;

      // 1. Üst Menü Çubuğu
      var menuStrip = new MenuStrip();

      var mnuFile = new ToolStripMenuItem("Dosya");
      mnuFile.DropDownItems.Add("Aç... (Ctrl+O)", null, (_, _) => OpenChannelFile());
      mnuFile.DropDownItems.Add("Yeni Boş Türksat Listesi", null, (_, _) => CreateEmptyList());
      _mnuRecentFiles = new ToolStripMenuItem("Son Açılan Dosyalar");
      mnuFile.DropDownItems.Add(_mnuRecentFiles);
      mnuFile.DropDownItems.Add(new ToolStripSeparator());
      mnuFile.DropDownItems.Add("Yenile", null, (_, _) => ReloadCurrentFile());
      _mnuRestoreBackup = new ToolStripMenuItem("Orijinal Yedeği (.bak) Geri Yükle", null, (_, _) => RestoreBackup());
      mnuFile.DropDownItems.Add(_mnuRestoreBackup);
      mnuFile.DropDownItems.Add(new ToolStripSeparator());
      mnuFile.DropDownItems.Add("Kaydet (Ctrl+S)", null, (_, _) => SaveChannelFile(false));
      mnuFile.DropDownItems.Add("Farklı Kaydet...", null, (_, _) => SaveChannelFile(true));
      mnuFile.DropDownItems.Add(new ToolStripSeparator());
      mnuFile.DropDownItems.Add("Referans Listesi Uygula...", null, (_, _) => ApplyReferenceList());
      mnuFile.DropDownItems.Add("Referans Listesi Kaydet (CSV)...", null, (_, _) => ExportRefList(true));
      mnuFile.DropDownItems.Add("Referans Listesi Kaydet (TXT)...", null, (_, _) => ExportRefList(false));
      mnuFile.DropDownItems.Add("M3U Olarak Dışa Aktar...", null, (_, _) => ExportM3u());
      mnuFile.DropDownItems.Add(new ToolStripSeparator());
      mnuFile.DropDownItems.Add("Dosya Bilgisi...", null, (_, _) => ShowFileInformation());
      mnuFile.DropDownItems.Add("Çıkış", null, (_, _) => Close());

      var mnuEdit = new ToolStripMenuItem("Düzenle");
      mnuEdit.DropDownItems.Add("Yukarı Taşı (Alt+Yukarı)", null, (_, _) => MoveSelectedChannels(true));
      mnuEdit.DropDownItems.Add("Aşağı Taşı (Alt+Aşağı)", null, (_, _) => MoveSelectedChannels(false));
      mnuEdit.DropDownItems.Add("Konum Belirle / Taşı...", null, (_, _) => MoveToSlotPrompt());
      mnuEdit.DropDownItems.Add("Takas İçin İşaretle", null, (_, _) => MarkSelectedForSwap());
      mnuEdit.DropDownItems.Add("İşaretliyle Takas Et", null, (_, _) => SwapWithMarkedChannel());
      mnuEdit.DropDownItems.Add(new ToolStripSeparator());
      mnuEdit.DropDownItems.Add("1..N Yeniden Numaralandır", null, (_, _) => RenumberSequential());
      mnuEdit.DropDownItems.Add("Seçilenleri Ada Göre Sırala (A-Z)", null, (_, _) => SortSelectedOrAllByName());
      mnuEdit.DropDownItems.Add("TV / Radyo / Veri Sırasını Zorla", null, (_, _) => EnforceTvRadioDataOrder());
      mnuEdit.DropDownItems.Add(new ToolStripSeparator());
      mnuEdit.DropDownItems.Add("Sil / Çıkar (Del)", null, (_, _) => RemoveOrDeleteSelected());
      mnuEdit.DropDownItems.Add("Silinenleri Geri Al", null, (_, _) => UndeleteSelected());
      mnuEdit.DropDownItems.Add(new ToolStripSeparator());
      mnuEdit.DropDownItems.Add("Ana Numaraları Favorilere Uygula", null, (_, _) => ApplyPrNrToFavorites());

      var mnuTools = new ToolStripMenuItem("Araçlar");
      mnuTools.DropDownItems.Add("Türksat 4A / 3A Güncel Frekansları Çek (Önizlemeli)...", null, (_, _) => OpenTurksatUpdater());
      mnuTools.DropDownItems.Add("Otomatik Tümünü Ekle/Güncelle (Türksat 4A/3A)", null, async (_, _) => await AutoApplyTurksatAsync());
      mnuTools.DropDownItems.Add(new ToolStripSeparator());
      var mnuCharset = new ToolStripMenuItem("Karakter Kodlaması (Encoding)");
      AddEncodingOption(mnuCharset, "Türkçe (ISO-8859-9)", "iso-8859-9");
      AddEncodingOption(mnuCharset, "Türkçe Windows (Windows-1254)", "windows-1254");
      AddEncodingOption(mnuCharset, "UTF-8", "utf-8");
      AddEncodingOption(mnuCharset, "Batı Avrupa (ISO-8859-1)", "iso-8859-1");
      AddEncodingOption(mnuCharset, "UTF-16 Little Endian", "utf-16");
      AddEncodingOption(mnuCharset, "UTF-16 Big Endian", "unicodeFFFE");
      mnuTools.DropDownItems.Add(mnuCharset);
      _mnuDeviceSettings = new ToolStripMenuItem("Cihaz Ayarları...", null, (_, _) => ShowDeviceSettings());
      _mnuCleanup = new ToolStripMenuItem("Kullanılmayan Kanal Verilerini Temizle", null, (_, _) => CleanUpChannelData());
      _mnuSplitView = new ToolStripMenuItem("Bölünmüş Çift Liste Görünümü", null, (_, _) => ToggleSplitView()) { Checked = false };
      _mnuFineTunePanel = new ToolStripMenuItem("Sağ İnce Ayar Panelini Göster", null, (_, _) => ToggleFineTunePanel()) { Checked = false };
      mnuTools.DropDownItems.Add(_mnuDeviceSettings);
      mnuTools.DropDownItems.Add(_mnuCleanup);
      mnuTools.DropDownItems.Add(new ToolStripSeparator());
      mnuTools.DropDownItems.Add(_mnuSplitView);
      mnuTools.DropDownItems.Add(_mnuFineTunePanel);

      menuStrip.Items.AddRange(new ToolStripItem[] { mnuFile, mnuEdit, mnuTools });
      MainMenuStrip = menuStrip;
      RefreshRecentFilesMenu();

      // 2. Üst İkonlu Araç Çubuğu
      var topBar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, BackColor = Color.FromArgb(245, 246, 248), Padding = new Padding(4, 2, 4, 2) };
      var btnOpen = new ToolStripButton("Aç") { ToolTipText = "Kanal Listesi Aç (Ctrl+O)" };
      btnOpen.Click += (_, _) => OpenChannelFile();
      var btnReload = new ToolStripButton("Yenile") { ToolTipText = "Dosyayı Yeniden Yükle" };
      btnReload.Click += (_, _) => ReloadCurrentFile();
      var btnSave = new ToolStripButton("Kaydet") { ToolTipText = "Kaydet (Ctrl+S)" };
      btnSave.Click += (_, _) => SaveChannelFile(false);
      var btnSaveAs = new ToolStripButton("Farklı Kaydet") { ToolTipText = "Farklı Kaydet" };
      btnSaveAs.Click += (_, _) => SaveChannelFile(true);
      var btnTurksat = new ToolStripButton("Türksat 4A/3A Güncelle")
      {
        BackColor = Color.FromArgb(0, 102, 204),
        ForeColor = Color.White,
        Font = new Font(Font, FontStyle.Bold)
      };
      btnTurksat.Click += (_, _) => OpenTurksatUpdater();
      var btnTurksatAuto = new ToolStripButton("Oto. Tümünü Ekle/Güncelle")
      {
        BackColor = Color.FromArgb(25, 135, 84),
        ForeColor = Color.White
      };
      btnTurksatAuto.Click += async (_, _) => await AutoApplyTurksatAsync();
      var btnFineTuneToggle = new ToolStripButton("İnce Ayar Paneli") { ToolTipText = "Sağ ince ayar panelini aç/kapat" };
      btnFineTuneToggle.Click += (_, _) => ToggleFineTunePanel();

      topBar.Items.AddRange(new ToolStripItem[]
      {
        btnOpen, btnReload, btnSave, btnSaveAs, new ToolStripSeparator(),
        btnTurksat, btnTurksatAuto, new ToolStripSeparator(),
        btnFineTuneToggle
      });

      // 3. Ekleme Modu Şeridi (Orijinal ChanSort)
      var modePanel = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = Color.FromArgb(248, 249, 250), BorderStyle = BorderStyle.FixedSingle };
      var lblMode = new Label { Text = "Ekleme modu:", Location = new Point(8, 7), AutoSize = true };
      _rbBefore = new RadioButton { Text = "önce", Location = new Point(95, 5), AutoSize = true };
      _rbAfter = new RadioButton { Text = "sonra", Location = new Point(155, 5), AutoSize = true, Checked = true };
      _rbReplace = new RadioButton { Text = "değiştir", Location = new Point(215, 5), AutoSize = true };
      var lblSlot = new Label { Text = "Konum belirle:", Location = new Point(305, 7), AutoSize = true };
      _numSlot = new NumericUpDown { Location = new Point(392, 4), Width = 62, Minimum = 1, Maximum = 99999, Value = 1 };
      var btnGoSlot = new Button { Text = "✓", Location = new Point(458, 3), Size = new Size(28, 23) };
      btnGoSlot.Click += (_, _) => MoveSelectedToSlot((int)_numSlot.Value);
      _chkCloseGap = new CheckBox { Text = "Bir kanalı taşırken / silerken boşluğu kapat", Checked = true, Location = new Point(510, 6), AutoSize = true };
      modePanel.Controls.AddRange(new Control[] { lblMode, _rbBefore, _rbAfter, _rbReplace, lblSlot, _numSlot, btnGoSlot, _chkCloseGap });

      // 4. Kaynak Liste Sekmeleri (tkgs, TV, Radyo vb.)
      _tabSources = new TabControl { Dock = DockStyle.Top, Height = 26 };
      _tabSources.SelectedIndexChanged += (_, _) => OnSourceTabChanged();

      // 5. Alt Liste Sekmeleri (Pr#, Fav A..E)
      _tabSubLists = new TabControl { Dock = DockStyle.Top, Height = 26 };
      _tabSubLists.TabPages.Add("Pr#");
      for (char c = 'A'; c <= 'H'; c++)
        _tabSubLists.TabPages.Add($"Fav {c}");
      _tabSubLists.SelectedIndexChanged += (_, _) => OnSubListTabChanged();

      // 6. Hızlı İşlem Araç Çubuğu (↑, ↓, X, 1..N, ±A..±H, 🔒, Filtre)
      var actionBar = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = Color.FromArgb(245, 246, 248) };
      int x = 6;
      Button AddActBtn(string txt, int w, string tip, Action onClick, Color? fg = null)
      {
        var b = new Button { Text = txt, Location = new Point(x, 4), Size = new Size(w, 24), FlatStyle = FlatStyle.Standard };
        if (fg.HasValue) b.ForeColor = fg.Value;
        b.Click += (_, _) => onClick();
        var tt = new ToolTip();
        tt.SetToolTip(b, tip);
        actionBar.Controls.Add(b);
        x += w + 3;
        return b;
      }

      AddActBtn("↑", 28, "Yukarı Taşı (Alt+Yukarı)", () => MoveSelectedChannels(true), Color.DarkGreen);
      AddActBtn("↓", 28, "Aşağı Taşı (Alt+Aşağı)", () => MoveSelectedChannels(false), Color.DarkGreen);
      AddActBtn("✕", 28, "Sil / Çıkar (Del)", () => RemoveOrDeleteSelected(), Color.Crimson);
      AddActBtn("1..N", 38, "1'den Başlayarak Yeniden Numaralandır", () => RenumberSequential());
      x += 6;
      for (int i = 0; i < 8; i++)
      {
        int favIdx = i;
        char favChar = (char)('A' + i);
        AddActBtn($"±{favChar}", 32, $"Favori {favChar} Aç/Kapat", () => ToggleFavoriteOnSelected(favIdx));
      }
      x += 6;
      AddActBtn("🔒", 30, "Kilit Aç/Kapat", () => SetFlagOnSelected(c => c.Lock = !c.Lock));

      var lblFilter = new Label { Text = "Filtre:", Location = new Point(x + 8, 8), AutoSize = true };
      _txtSearch = new TextBox { Location = new Point(x + 50, 5), Width = 220 };
      _txtSearch.TextChanged += (_, _) => RefreshGrids();
      var btnClearFilter = new Button { Text = "Temizle", Location = new Point(x + 275, 4), Size = new Size(64, 24) };
      btnClearFilter.Click += (_, _) => { _txtSearch.Text = string.Empty; };
      var lblHint = new Label { Text = "İpucu: Hücreyi seçip F2 ile yerinde düzenleyebilirsiniz", Location = new Point(x + 350, 8), AutoSize = true, ForeColor = Color.DimGray };

      actionBar.Controls.AddRange(new Control[] { lblFilter, _txtSearch, btnClearFilter, lblHint });

      // 7. Ana Tablolar
      _dgvLeft = CreateChannelGrid(multiSelect: true, allowEditCells: true);
      _dgvLeft.SelectionChanged += (_, _) =>
      {
        if (!_isPopulatingGrid && _dgvLeft.CurrentRow?.Tag is ChannelInfo ch)
          LoadChannelToFineTune(ch);
      };
      _dgvLeft.CellContentClick += DgvLeft_CellContentClick;
      _dgvLeft.CurrentCellDirtyStateChanged += (_, _) =>
      {
        if (_dgvLeft.IsCurrentCellDirty && _dgvLeft.CurrentCell is DataGridViewCheckBoxCell)
          _dgvLeft.CommitEdit(DataGridViewDataErrorContexts.Commit);
      };
      _dgvLeft.CellEndEdit += DgvLeft_CellEndEdit;
      SetupDragAndDrop(_dgvLeft, isLeftGrid: true);
      _dgvLeft.ContextMenuStrip = BuildGridContextMenu(isLeftGrid: true);

      _dgvRight = CreateChannelGrid(multiSelect: true, allowEditCells: false);
      _dgvRight.SelectionChanged += (_, _) =>
      {
        if (!_isPopulatingGrid && _dgvRight.CurrentRow?.Tag is ChannelInfo ch)
          LoadChannelToFineTune(ch);
      };
      _dgvRight.CellDoubleClick += (_, e) =>
      {
        if (e.RowIndex >= 0) AddRightSelectedToLeft();
      };
      SetupDragAndDrop(_dgvRight, isLeftGrid: false);
      _dgvRight.ContextMenuStrip = BuildGridContextMenu(isLeftGrid: false);

      var midActionPanel = new Panel { Dock = DockStyle.Left, Width = 86, BackColor = Color.FromArgb(236, 240, 245), Padding = new Padding(4) };
      var btnAddToLeft = new Button { Text = "◀ Ekle", Location = new Point(4, 30), Size = new Size(78, 30), BackColor = Color.FromArgb(0, 102, 204), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
      btnAddToLeft.Click += (_, _) => AddRightSelectedToLeft();
      var btnRemoveFromLeft = new Button { Text = "Çıkar ▶", Location = new Point(4, 68), Size = new Size(78, 30) };
      btnRemoveFromLeft.Click += (_, _) => RemoveOrDeleteSelected();
      midActionPanel.Controls.AddRange(new Control[] { btnAddToLeft, btnRemoveFromLeft });

      _rightListContainer = new Panel { Dock = DockStyle.Fill };
      var rightHeader = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.FromArgb(240, 242, 246) };
      var lblRightTitle = new Label { Text = "Tüm / Atanmamış Kanallar", AutoSize = true, Location = new Point(6, 6), Font = new Font(Font, FontStyle.Bold) };
      _chkOnlyUnassigned = new CheckBox { Text = "Sadece Atanmamışlar", Checked = true, AutoSize = true, Location = new Point(195, 5) };
      _chkOnlyUnassigned.CheckedChanged += (_, _) => RefreshRightGrid();
      rightHeader.Controls.AddRange(new Control[] { lblRightTitle, _chkOnlyUnassigned });
      _rightListContainer.Controls.Add(_dgvRight);
      _rightListContainer.Controls.Add(rightHeader);
      _rightListContainer.Controls.Add(midActionPanel);

      _mainSplit = new SplitContainer
      {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
        SplitterDistance = 760,
        Panel2Collapsed = true // Varsayılan tek geniş tablo
      };
      _mainSplit.Panel1.Controls.Add(_dgvLeft);
      _mainSplit.Panel2.Controls.Add(_rightListContainer);

      // 8. Sağ İnce Ayar Paneli (varsayılan gizli)
      _fineTunePanel = new Panel
      {
        Dock = DockStyle.Right,
        Width = 295,
        Padding = new Padding(10),
        BackColor = Color.FromArgb(245, 247, 250),
        BorderStyle = BorderStyle.FixedSingle,
        Visible = false
      };
      BuildFineTunePanel();

      _statusStrip = new StatusStrip();
      _lblStatus = new ToolStripStatusLabel("Hazır.");
      _statusStrip.Items.Add(_lblStatus);

      // Dock sırası önemli (alttan üste eklenir)
      Controls.Add(_mainSplit);
      Controls.Add(_fineTunePanel);
      Controls.Add(actionBar);
      Controls.Add(_tabSubLists);
      Controls.Add(_tabSources);
      Controls.Add(modePanel);
      Controls.Add(topBar);
      Controls.Add(menuStrip);
      Controls.Add(_statusStrip);
    }

    private DataGridView CreateChannelGrid(bool multiSelect, bool allowEditCells)
    {
      var dgv = new DataGridView
      {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        ColumnHeadersHeight = 26,
        AllowDrop = true,
        AutoGenerateColumns = false,
        ReadOnly = !allowEditCells,
        EditMode = allowEditCells ? DataGridViewEditMode.EditOnF2 : DataGridViewEditMode.EditProgrammatically,
        SelectionMode = allowEditCells ? DataGridViewSelectionMode.RowHeaderSelect : DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = multiSelect,
        RowHeadersVisible = false,
        BackgroundColor = SystemColors.Window,
        GridColor = Color.FromArgb(228, 231, 235),
        BorderStyle = BorderStyle.None
      };
      dgv.RowTemplate.Height = 22;

      if (allowEditCells)
      {
        // Hücre seçimi + satır vurgusu hissi için CellSelect kullan
        dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
      }

      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNr", HeaderText = "Yeni No", Width = 54, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "Kanal adı", Width = 160, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colShort", HeaderText = "Kısa adı", Width = 110, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFav", HeaderText = "Favoriler", Width = 64, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colLock", HeaderText = "Kilitli", Width = 46, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colSkip", HeaderText = "Atla", Width = 44, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colHidden", HeaderText = "Gizle", Width = 46, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colEnc", HeaderText = "Şifreli", Width = 50, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colServiceType", HeaderText = "Servis Türü", Width = 78, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFreq", HeaderText = "Frekans (MHz)", Width = 84, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPol", HeaderText = "Pol.", Width = 40, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSat", HeaderText = "Uydu", Width = 96, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colOnid", HeaderText = "Ağ (ONID)", Width = 64, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTsid", HeaderText = "TS Kimliği", Width = 68, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSid", HeaderText = "Servis Kimliği", Width = 76, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPcr", HeaderText = "PCR PID", Width = 62, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colVpid", HeaderText = "Görüntü PID", Width = 74, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colApid", HeaderText = "Ses PID", Width = 64, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSr", HeaderText = "Sembol oranı", Width = 78, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFec", HeaderText = "FEC", Width = 46, ReadOnly = !allowEditCells });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNet", HeaderText = "Ağ Adı", Width = 88, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNetOp", HeaderText = "Ağ Operatörü", Width = 92, ReadOnly = true });
      dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colProvider", HeaderText = "Sağlayıcı", Width = 110, ReadOnly = true });

      return dgv;
    }

    private void DgvLeft_CellContentClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || _isPopulatingGrid) return;
      if (_dgvLeft.Rows[e.RowIndex].Tag is not ChannelInfo ch) return;
      var colName = _dgvLeft.Columns[e.ColumnIndex].Name;
      if (colName is "colLock" or "colSkip" or "colHidden" or "colEnc")
      {
        _dgvLeft.CommitEdit(DataGridViewDataErrorContexts.Commit);
        bool val = Convert.ToBoolean(_dgvLeft.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
        switch (colName)
        {
          case "colLock": ch.Lock = val; break;
          case "colSkip": ch.Skip = val; break;
          case "colHidden": ch.Hidden = val; break;
          case "colEnc": ch.Encrypted = val; break;
        }
        LoadChannelToFineTune(ch);
      }
    }

    private void DgvLeft_CellEndEdit(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || _currentList == null || _isPopulatingGrid)
        return;

      var row = _dgvLeft.Rows[e.RowIndex];
      if (row.Tag is not ChannelInfo ch)
        return;

      var colName = _dgvLeft.Columns[e.ColumnIndex].Name;
      var raw = row.Cells[e.ColumnIndex].Value?.ToString()?.Trim() ?? string.Empty;

      switch (colName)
      {
        case "colNr":
          if (int.TryParse(raw, out int newSlot) && newSlot > 0)
          {
            _editor.DataRoot = _dataRoot;
            _editor.ChannelList = _currentList;
            _editor.SubListIndex = _subListIndex;
            _editor.SetSlotNumber(new[] { ch }, newSlot, swap: false, closeGap: _chkCloseGap.Checked);
            BeginInvoke((Action)RefreshGrids);
          }
          else
          {
            row.Cells[e.ColumnIndex].Value = ch.GetPosition(_subListIndex);
          }
          break;
        case "colName":
          if (!string.IsNullOrWhiteSpace(raw))
          {
            ch.Name = raw;
            ch.IsNameModified = true;
          }
          break;
        case "colShort":
          ch.ShortName = raw;
          break;
        case "colFreq":
          if (decimal.TryParse(raw.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal freq) && freq >= 0)
          {
            ch.FreqInMhz = freq;
            if (ch.Transponder != null) ch.Transponder.FrequencyInMhz = freq;
          }
          break;
        case "colPol":
          if (!string.IsNullOrEmpty(raw))
          {
            char p = char.ToUpperInvariant(raw[0]) == 'V' ? 'V' : 'H';
            ch.Polarity = p;
            row.Cells[e.ColumnIndex].Value = p.ToString();
            if (ch.Transponder != null) ch.Transponder.Polarity = p;
          }
          break;
        case "colSr":
          if (int.TryParse(raw, out int sr) && sr >= 0)
          {
            ch.SymbolRate = sr;
            if (ch.Transponder != null) ch.Transponder.SymbolRate = sr;
          }
          break;
        case "colFec":
          ch.Fec = raw == "-" ? string.Empty : raw;
          if (ch.Transponder != null) ch.Transponder.Fec = ch.Fec;
          break;
        case "colSat":
          ch.Satellite = raw;
          break;
        case "colVpid":
          if (int.TryParse(raw, out int vpid) && vpid >= 0) ch.VideoPid = vpid;
          break;
        case "colApid":
          if (int.TryParse(raw, out int apid) && apid >= 0) ch.AudioPid = apid;
          break;
      }

      LoadChannelToFineTune(ch);
      _lblStatus.Text = $"Güncellendi: {ch.Name}";
    }

    private void BuildFineTunePanel()
    {
      var lblTitle = new Label
      {
        Text = "İnce Ayar (Frekans / PID Düzenleme)",
        Location = new Point(10, 12),
        Size = new Size(275, 22),
        Font = new Font(Font, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 75, 150)
      };
      _fineTunePanel.Controls.Add(lblTitle);

      int y = 44;
      void AddRow(string label, Control ctrl)
      {
        var lbl = new Label { Text = label, Location = new Point(10, y + 3), Size = new Size(94, 20) };
        ctrl.Location = new Point(108, y);
        ctrl.Width = 174;
        _fineTunePanel.Controls.Add(lbl);
        _fineTunePanel.Controls.Add(ctrl);
        y += 30;
      }

      _numProgNr = new NumericUpDown { Minimum = -1, Maximum = 99999 };
      AddRow("Kanal No:", _numProgNr);
      _txtName = new TextBox();
      AddRow("Kanal Adı:", _txtName);
      _numFreq = new NumericUpDown { Minimum = 0, Maximum = 99999, DecimalPlaces = 2, Increment = 1 };
      AddRow("Frekans (MHz):", _numFreq);
      _cmbPolarity = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
      _cmbPolarity.Items.AddRange(new object[] { "H", "V" });
      _cmbPolarity.SelectedIndex = 0;
      AddRow("Pol.:", _cmbPolarity);
      _numSr = new NumericUpDown { Minimum = 0, Maximum = 99999, Increment = 500 };
      AddRow("SR (Sembol):", _numSr);
      _cmbFec = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
      _cmbFec.Items.AddRange(new object[] { "Otomatik", "1/2", "2/3", "3/4", "4/5", "5/6", "7/8", "8/9", "9/10" });
      AddRow("FEC:", _cmbFec);
      _numVpid = new NumericUpDown { Minimum = 0, Maximum = 8191 };
      AddRow("V-PID:", _numVpid);
      _numApid = new NumericUpDown { Minimum = 0, Maximum = 8191 };
      AddRow("A-PID:", _numApid);
      _txtSatellite = new TextBox();
      AddRow("Uydu:", _txtSatellite);

      _chkEncrypted = new CheckBox { Text = "Şifreli", Location = new Point(10, y), AutoSize = true };
      _chkSkip = new CheckBox { Text = "Atla (Skip)", Location = new Point(110, y), AutoSize = true };
      y += 24;
      _chkLock = new CheckBox { Text = "Kilitli", Location = new Point(10, y), AutoSize = true };
      _chkHidden = new CheckBox { Text = "Gizli", Location = new Point(110, y), AutoSize = true };
      y += 32;

      _btnApplyFineTune = new Button
      {
        Text = "İnce Ayarı Uygula",
        Location = new Point(10, y),
        Size = new Size(272, 32),
        BackColor = Color.FromArgb(25, 135, 84),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat,
        Font = new Font(Font, FontStyle.Bold),
        Enabled = false
      };
      _btnApplyFineTune.Click += (_, _) => ApplyFineTuning();

      y += 38;
      _btnAddChannel = new Button
      {
        Text = "Bu Değerlerle Yeni Kanal Ekle",
        Location = new Point(10, y),
        Size = new Size(272, 30)
      };
      _btnAddChannel.Click += (_, _) => AddManualChannel();

      _fineTunePanel.Controls.AddRange(new Control[]
      {
        _chkEncrypted, _chkSkip, _chkLock, _chkHidden, _btnApplyFineTune, _btnAddChannel
      });
    }

    private void AddEncodingOption(ToolStripMenuItem parent, string caption, string encodingName)
    {
      parent.DropDownItems.Add(caption, null, (_, _) =>
      {
        if (_serializer == null) return;
        try
        {
          _serializer.DefaultEncoding = Encoding.GetEncoding(encodingName);
          RefreshGrids();
          _lblStatus.Text = $"Karakter kodlaması değiştirildi: {caption}";
        }
        catch (Exception ex)
        {
          MessageBox.Show(this, ex.Message, "Kodlama Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      });
    }

    private void MainForm_KeyDown(object sender, KeyEventArgs e)
    {
      if (_dgvLeft.IsCurrentCellInEditMode) return;

      if (e.Control && e.KeyCode == Keys.O) { OpenChannelFile(); e.Handled = true; }
      else if (e.Control && e.KeyCode == Keys.S) { SaveChannelFile(false); e.Handled = true; }
      else if (e.Control && e.KeyCode == Keys.F) { _txtSearch.Focus(); e.Handled = true; }
      else if (e.Alt && e.KeyCode == Keys.Up) { MoveSelectedChannels(true); e.Handled = true; }
      else if (e.Alt && e.KeyCode == Keys.Down) { MoveSelectedChannels(false); e.Handled = true; }
      else if (e.KeyCode == Keys.Delete && !_txtSearch.Focused && !_txtName.Focused) { RemoveOrDeleteSelected(); e.Handled = true; }
      else if (e.KeyCode == Keys.F2 && _dgvLeft.Focused && _dgvLeft.CurrentCell != null)
      {
        if (!_dgvLeft.CurrentCell.ReadOnly)
        {
          _dgvLeft.BeginEdit(true);
          e.Handled = true;
        }
      }
    }

    private void CreateEmptyList()
    {
      _serializer?.Dispose();
      _serializer = null;
      _dataRoot = new DataRoot(null);
      var satList = new ChannelList(SignalSource.DvbS | SignalSource.Tv | SignalSource.Radio, "Türksat Uydu Listesi");
      _dataRoot.AddChannelList(satList);
      UpdateSerializerCapabilities();
      PopulateListSelector();
      _lblStatus.Text = $"Yeni boş liste hazır. Yüklü TV eklentisi: {_pluginLoader.Plugins.Count}.";
    }

    private void OpenChannelFile(string explicitPath = null)
    {
      string path = explicitPath;
      if (string.IsNullOrEmpty(path))
      {
        using var ofd = new OpenFileDialog
        {
          Title = "TV Kanal Listesi Dosyasını Seçin",
          Filter = _pluginLoader.BuildOpenFileFilter()
        };
        if (ofd.ShowDialog(this) != DialogResult.OK)
          return;
        path = ofd.FileName;
      }

      try
      {
        var serializer = _pluginLoader.OpenFile(path);
        _serializer?.Dispose();
        _serializer = serializer;
        _dataRoot = serializer.DataRoot;
        _recentFiles.Add(path);
        RefreshRecentFilesMenu();
        UpdateSerializerCapabilities();
        PopulateListSelector();
        Text = $"ChanSort Pro (.NET 8) - TV Kanal Listesi Editörü - {path}";
        _lblStatus.Text = $"Açıldı: {path}";
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, ex.Message, "Dosya Açma Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private void ReloadCurrentFile()
    {
      if (_serializer == null || string.IsNullOrEmpty(_serializer.FileName)) return;
      OpenChannelFile(_serializer.FileName);
    }

    private void RestoreBackup()
    {
      if (_serializer == null || string.IsNullOrEmpty(_serializer.FileName)) return;
      var bakPath = _serializer.FileName + ".bak";
      if (!File.Exists(bakPath))
      {
        MessageBox.Show(this, $"Yedek dosya bulunamadı:\n{bakPath}", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }
      if (MessageBox.Show(this, "Mevcut dosya orijinal .bak yedeğinden geri yüklensin mi?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        return;

      var target = _serializer.FileName;
      _serializer.Dispose();
      _serializer = null;
      File.Copy(bakPath, target, overwrite: true);
      OpenChannelFile(target);
    }

    private void UpdateSerializerCapabilities()
    {
      bool hasSerializer = _serializer != null;
      _mnuDeviceSettings.Enabled = hasSerializer && _serializer.Features.DeviceSettings;
      _mnuCleanup.Enabled = hasSerializer && _serializer.Features.CleanUpChannelData;
      _mnuRestoreBackup.Enabled = hasSerializer && !string.IsNullOrEmpty(_serializer.FileName) && File.Exists(_serializer.FileName + ".bak");
    }

    private void RefreshRecentFilesMenu()
    {
      _mnuRecentFiles.DropDownItems.Clear();
      if (_recentFiles.Files.Count == 0)
      {
        _mnuRecentFiles.DropDownItems.Add(new ToolStripMenuItem("(Yok)") { Enabled = false });
        return;
      }
      foreach (var file in _recentFiles.Files)
      {
        var f = file;
        _mnuRecentFiles.DropDownItems.Add(f, null, (_, _) => OpenChannelFile(f));
      }
    }

    private void SaveChannelFile(bool saveAs)
    {
      if (_serializer == null)
      {
        MessageBox.Show(this, "Şu anda bir TV formatı dosyası açık değil.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      try
      {
        if (saveAs)
        {
          using var sfd = new SaveFileDialog { Title = "Kanal Listesini Farklı Kaydet", FileName = Path.GetFileName(_serializer.FileName) };
          if (sfd.ShowDialog(this) != DialogResult.OK) return;
          _serializer.SaveAsFileName = sfd.FileName;
        }
        else if (!string.IsNullOrEmpty(_serializer.FileName) && File.Exists(_serializer.FileName) && !File.Exists(_serializer.FileName + ".bak"))
        {
          File.Copy(_serializer.FileName, _serializer.FileName + ".bak", overwrite: false);
        }

        _serializer.Save();
        UpdateSerializerCapabilities();
        _lblStatus.Text = "Dosya başarıyla kaydedildi.";
        MessageBox.Show(this, "Kanal listesi başarıyla kaydedildi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, $"Kaydetme sırasında hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private void ApplyReferenceList()
    {
      if (_dataRoot == null || _currentList == null) return;
      using var ofd = new OpenFileDialog { Title = "Referans Kanal Listesi Dosyasını Seçin", Filter = _pluginLoader.BuildOpenFileFilter() };
      if (ofd.ShowDialog(this) != DialogResult.OK) return;

      try
      {
        using var refSer = _pluginLoader.OpenFile(ofd.FileName);
        using var dlg = new ReferenceListDialog(refSer.DataRoot, _dataRoot, _currentList);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedRefList == null || dlg.SelectedTargetList == null) return;

        _editor.DataRoot = _dataRoot;
        _editor.ChannelList = dlg.SelectedTargetList;
        _editor.SubListIndex = _subListIndex;
        _editor.ApplyReferenceList(refSer.DataRoot, dlg.SelectedRefList, 0, dlg.SelectedTargetList, _subListIndex,
          addProxyChannels: dlg.AddProxyChannels, positionOffset: dlg.PositionOffset,
          overwrite: dlg.OverwriteExisting, consecutive: dlg.Consecutive);

        RefreshGrids();
        _lblStatus.Text = $"Referans listesi uygulandı: {Path.GetFileName(ofd.FileName)}";
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, $"Referans listesi uygulanamadı:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private void ShowFileInformation()
    {
      if (_serializer == null)
      {
        MessageBox.Show(this, "Açık bir TV formatı dosyası yok.", "Dosya Bilgisi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }
      var info = _serializer.GetFileInformation();
      MessageBox.Show(this, string.IsNullOrWhiteSpace(info) ? "Ek bilgi yok." : info, "Dosya Bilgisi", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowDeviceSettings() => _serializer?.ShowDeviceSettingsForm(this);

    private void CleanUpChannelData()
    {
      if (_serializer == null) return;
      var msg = _serializer.CleanUpChannelData();
      RefreshGrids();
      MessageBox.Show(this, string.IsNullOrWhiteSpace(msg) ? "Kanal verisi temizlendi." : msg, "Temizleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ToggleSplitView()
    {
      _splitView = !_splitView;
      _mnuSplitView.Checked = _splitView;
      _mainSplit.Panel2Collapsed = !_splitView;
      RefreshGrids();
    }

    private void ToggleFineTunePanel()
    {
      _fineTunePanel.Visible = !_fineTunePanel.Visible;
      _mnuFineTunePanel.Checked = _fineTunePanel.Visible;
    }

    private void PopulateListSelector()
    {
      _tabSources.TabPages.Clear();
      if (_dataRoot == null) return;

      int bestIdx = 0;
      int idx = 0;
      foreach (var list in _dataRoot.ChannelLists)
      {
        var tp = new TabPage($"{list.ShortCaption} ({list.Channels.Count})") { Tag = list };
        _tabSources.TabPages.Add(tp);
        if (bestIdx == 0 && list.Channels.Count > 0)
          bestIdx = idx;
        idx++;
      }

      if (_tabSources.TabPages.Count > 0)
      {
        _tabSources.SelectedIndex = bestIdx;
        OnSourceTabChanged();
      }
      else
      {
        _currentList = null;
        RefreshGrids();
      }
    }

    private void OnSourceTabChanged()
    {
      if (_tabSources.SelectedTab?.Tag is ChannelList list)
      {
        _currentList = list;
        _editor.DataRoot = _dataRoot;
        _editor.ChannelList = _currentList;
        _editor.SubListIndex = _subListIndex;
        RefreshGrids();
      }
    }

    private void OnSubListTabChanged()
    {
      _subListIndex = Math.Max(0, _tabSubLists.SelectedIndex);
      _editor.SubListIndex = _subListIndex;
      RefreshGrids();
    }

    private void RefreshGrids()
    {
      RefreshLeftGrid();
      if (_splitView)
        RefreshRightGrid();
    }

    private void RefreshLeftGrid()
    {
      var list = _currentList;
      if (list == null)
      {
        _dgvLeft.Rows.Clear();
        return;
      }

      var search = (_txtSearch.Text ?? string.Empty).Trim();
      IEnumerable<ChannelInfo> channels = list.Channels;

      if (_splitView)
      {
        channels = channels.Where(c => !c.IsDeleted && c.GetPosition(_subListIndex) >= 0)
          .OrderBy(c => c.GetPosition(_subListIndex));
      }
      else
      {
        channels = channels.OrderBy(c => c.GetPosition(_subListIndex) >= 0 ? c.GetPosition(_subListIndex) : int.MaxValue)
          .ThenBy(c => c.OldProgramNr >= 0 ? c.OldProgramNr : int.MaxValue);
      }

      if (!string.IsNullOrEmpty(search))
        channels = FilterBySearch(channels, search);

      int count = FillGrid(_dgvLeft, channels, _subListIndex);
      _lblStatus.Text = $"Liste: {list.ShortCaption} ({_tabSubLists.SelectedTab?.Text}) | Görüntülenen: {count} / Toplam: {list.Channels.Count}";
    }

    private void RefreshRightGrid()
    {
      var list = _currentList;
      if (list == null)
      {
        _dgvRight.Rows.Clear();
        return;
      }

      var search = (_txtSearch.Text ?? string.Empty).Trim();
      IEnumerable<ChannelInfo> channels = list.Channels.Where(c => !c.IsDeleted);
      if (_chkOnlyUnassigned.Checked)
        channels = channels.Where(c => c.GetPosition(_subListIndex) < 0);

      channels = channels.OrderBy(c => c.OldProgramNr >= 0 ? c.OldProgramNr : int.MaxValue).ThenBy(c => c.Name);
      if (!string.IsNullOrEmpty(search))
        channels = FilterBySearch(channels, search);

      FillGrid(_dgvRight, channels, _subListIndex);
    }

    private static IEnumerable<ChannelInfo> FilterBySearch(IEnumerable<ChannelInfo> channels, string search)
    {
      return channels.Where(c =>
        (c.Name != null && c.Name.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
        (c.ShortName != null && c.ShortName.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
        c.FreqInMhz.ToString(CultureInfo.InvariantCulture).Contains(search) ||
        c.VideoPid.ToString().Contains(search) ||
        c.AudioPid.ToString().Contains(search));
    }

    private int FillGrid(DataGridView dgv, IEnumerable<ChannelInfo> channels, int subListIndex)
    {
      ChannelInfo prevChan = dgv.CurrentRow?.Tag as ChannelInfo;
      int prevCol = dgv.CurrentCell?.ColumnIndex ?? 0;
      int prevScroll = dgv.FirstDisplayedScrollingRowIndex;

      _isPopulatingGrid = true;
      dgv.SuspendLayout();
      dgv.Rows.Clear();
      int count = 0;
      DataGridViewRow restoreRow = null;

      foreach (var ch in channels)
      {
        int pos = ch.GetPosition(subListIndex);
        int idx = dgv.Rows.Add(
          ch.IsDeleted ? "SİL" : (pos >= 0 ? pos.ToString() : "-"),
          ch.Name ?? "",
          ch.ShortName ?? "",
          ch.Favorites != 0 ? ch.Favorites.ToString() : "",
          ch.Lock,
          ch.Skip,
          ch.Hidden,
          ch.Encrypted == true,
          ch.ServiceTypeName ?? "",
          ch.FreqInMhz > 0 ? ch.FreqInMhz.ToString("0.##", CultureInfo.InvariantCulture) : "0",
          ch.Polarity != '\0' ? ch.Polarity.ToString() : "H",
          ch.Satellite ?? "",
          ch.OriginalNetworkId,
          ch.TransportStreamId,
          ch.ServiceId,
          ch.PcrPid,
          ch.VideoPid,
          ch.AudioPid,
          ch.SymbolRate,
          string.IsNullOrWhiteSpace(ch.Fec) ? "-" : ch.Fec,
          ch.NetworkName ?? "",
          ch.NetworkOperator ?? "",
          ch.Provider ?? ""
        );

        var row = dgv.Rows[idx];
        row.Tag = ch;
        row.Height = 22;
        if (ch.IsDeleted)
          row.DefaultCellStyle.ForeColor = Color.IndianRed;
        else if (ch.IsProxy)
          row.DefaultCellStyle.ForeColor = Color.DarkOrange;

        if (ReferenceEquals(ch, prevChan))
          restoreRow = row;

        count++;
      }

      if (prevScroll >= 0 && prevScroll < dgv.Rows.Count)
      {
        try { dgv.FirstDisplayedScrollingRowIndex = prevScroll; } catch { }
      }
      if (restoreRow != null && prevCol >= 0 && prevCol < dgv.Columns.Count)
      {
        try { dgv.CurrentCell = restoreRow.Cells[prevCol]; } catch { }
      }

      dgv.ResumeLayout();
      _isPopulatingGrid = false;
      return count;
    }

    private void SetupDragAndDrop(DataGridView dgv, bool isLeftGrid)
    {
      dgv.MouseDown += (_, e) =>
      {
        if (e.Button != MouseButtons.Left)
        {
          _dragBoxFromMouseDown = Rectangle.Empty;
          return;
        }
        var hit = dgv.HitTest(e.X, e.Y);
        if (hit.RowIndex >= 0)
        {
          var dragSize = SystemInformation.DragSize;
          _dragBoxFromMouseDown = new Rectangle(
            new Point(e.X - dragSize.Width / 2, e.Y - dragSize.Height / 2),
            dragSize);
        }
        else
        {
          _dragBoxFromMouseDown = Rectangle.Empty;
        }
      };

      dgv.MouseMove += (_, e) =>
      {
        if ((e.Button & MouseButtons.Left) == MouseButtons.Left &&
            _dragBoxFromMouseDown != Rectangle.Empty &&
            !_dragBoxFromMouseDown.Contains(e.X, e.Y) &&
            !dgv.IsCurrentCellInEditMode)
        {
          var selected = GetSelectedChannels(dgv);
          if (selected.Count > 0)
          {
            _dragBoxFromMouseDown = Rectangle.Empty;
            dgv.DoDragDrop(new DragPayload(isLeftGrid, selected), DragDropEffects.Move);
          }
        }
      };

      dgv.DragOver += (_, e) =>
      {
        e.Effect = e.Data != null && e.Data.GetDataPresent(typeof(DragPayload))
          ? DragDropEffects.Move
          : DragDropEffects.None;
      };

      dgv.DragDrop += (_, e) =>
      {
        if (_currentList == null || e.Data?.GetData(typeof(DragPayload)) is not DragPayload payload)
          return;

        var clientPt = dgv.PointToClient(new Point(e.X, e.Y));
        var hit = dgv.HitTest(clientPt.X, clientPt.Y);

        _editor.DataRoot = _dataRoot;
        _editor.ChannelList = _currentList;
        _editor.SubListIndex = _subListIndex;

        if (isLeftGrid)
        {
          int targetPos = 1;
          if (hit.RowIndex >= 0 && dgv.Rows[hit.RowIndex].Tag is ChannelInfo targetCh)
            targetPos = Math.Max(1, targetCh.GetPosition(_subListIndex));
          else if (dgv.Rows.Count > 0 && dgv.Rows[dgv.Rows.Count - 1].Tag is ChannelInfo lastCh)
            targetPos = Math.Max(1, lastCh.GetPosition(_subListIndex) + 1);

          if (payload.FromLeftGrid)
          {
            bool swap = _rbReplace.Checked || (ModifierKeys & Keys.Shift) == Keys.Shift;
            _editor.SetSlotNumber(payload.Channels, targetPos, swap: swap, closeGap: _chkCloseGap.Checked);
          }
          else
          {
            _currentList.InsertProgramNumber = targetPos;
            _editor.AddChannels(payload.Channels);
          }
          RefreshGrids();
        }
        else if (payload.FromLeftGrid && _splitView)
        {
          _editor.RemoveChannels(payload.Channels, _chkCloseGap.Checked);
          RefreshGrids();
        }
      };
    }

    private ContextMenuStrip BuildGridContextMenu(bool isLeftGrid)
    {
      var ctx = new ContextMenuStrip();
      if (isLeftGrid)
      {
        ctx.Items.Add("Hücreyi Düzenle (F2)", null, (_, _) => { if (_dgvLeft.CurrentCell != null && !_dgvLeft.CurrentCell.ReadOnly) _dgvLeft.BeginEdit(true); });
        ctx.Items.Add("Yukarı Taşı (Alt+Yukarı)", null, (_, _) => MoveSelectedChannels(true));
        ctx.Items.Add("Aşağı Taşı (Alt+Aşağı)", null, (_, _) => MoveSelectedChannels(false));
        ctx.Items.Add("Konum Belirle / Taşı...", null, (_, _) => MoveToSlotPrompt());
        ctx.Items.Add("Takas İçin İşaretle", null, (_, _) => MarkSelectedForSwap());
        ctx.Items.Add("İşaretliyle Takas Et", null, (_, _) => SwapWithMarkedChannel());
        ctx.Items.Add(new ToolStripSeparator());
        ctx.Items.Add("1..N Yeniden Numaralandır", null, (_, _) => RenumberSequential());
        ctx.Items.Add("Seçilenleri Ada Göre Sırala", null, (_, _) => SortSelectedOrAllByName());
        ctx.Items.Add("Sil / Çıkar (Del)", null, (_, _) => RemoveOrDeleteSelected());
        ctx.Items.Add(new ToolStripSeparator());
        ctx.Items.Add("Kilitle / Kilidi Aç", null, (_, _) => SetFlagOnSelected(c => c.Lock = !c.Lock));
        ctx.Items.Add("Atla / Atlamayı Kaldır", null, (_, _) => SetFlagOnSelected(c => c.Skip = !c.Skip));
        ctx.Items.Add("Gizle / Göster", null, (_, _) => SetFlagOnSelected(c => c.Hidden = !c.Hidden));
      }
      else
      {
        ctx.Items.Add("◀ Sol Listeye Ekle", null, (_, _) => AddRightSelectedToLeft());
      }
      return ctx;
    }

    private sealed class DragPayload
    {
      public bool FromLeftGrid { get; }
      public List<ChannelInfo> Channels { get; }
      public DragPayload(bool fromLeftGrid, List<ChannelInfo> channels)
      {
        FromLeftGrid = fromLeftGrid;
        Channels = channels;
      }
    }

    private List<ChannelInfo> GetSelectedChannels(DataGridView dgv)
    {
      var seen = new HashSet<ChannelInfo>();
      var list = new List<ChannelInfo>();
      foreach (DataGridViewRow row in dgv.SelectedRows)
      {
        if (row.Tag is ChannelInfo ch && seen.Add(ch))
          list.Add(ch);
      }
      foreach (DataGridViewCell cell in dgv.SelectedCells)
      {
        if (cell.OwningRow?.Tag is ChannelInfo ch && seen.Add(ch))
          list.Add(ch);
      }
      if (list.Count == 0 && dgv.CurrentRow?.Tag is ChannelInfo cur)
        list.Add(cur);

      return list.OrderBy(c => c.GetPosition(_subListIndex)).ToList();
    }

    private List<ChannelInfo> GetActiveSelectedChannels()
    {
      var left = GetSelectedChannels(_dgvLeft);
      return left.Count > 0 ? left : GetSelectedChannels(_dgvRight);
    }

    private void AddRightSelectedToLeft()
    {
      if (_currentList == null) return;
      var selected = GetSelectedChannels(_dgvRight);
      if (selected.Count == 0) return;

      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;
      _currentList.InsertProgramNumber = (int)_numSlot.Value;
      _editor.AddChannels(selected);
      RefreshGrids();
    }

    private void RemoveOrDeleteSelected()
    {
      if (_currentList == null) return;
      var selected = GetSelectedChannels(_dgvLeft);
      if (selected.Count == 0) return;

      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;

      if (_splitView)
        _editor.RemoveChannels(selected, _chkCloseGap.Checked);
      else
      {
        foreach (var ch in selected)
          ch.IsDeleted = !ch.IsDeleted;
      }
      RefreshGrids();
    }

    private void UndeleteSelected()
    {
      foreach (var ch in GetActiveSelectedChannels())
        ch.IsDeleted = false;
      RefreshGrids();
    }

    private void MoveSelectedChannels(bool up)
    {
      if (_currentList == null) return;
      var selected = GetSelectedChannels(_dgvLeft);
      if (selected.Count == 0) return;

      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;
      _editor.MoveChannels(selected, up);
      RefreshGrids();
    }

    private void MoveSelectedToSlot(int slot)
    {
      if (_currentList == null || slot <= 0) return;
      var selected = GetSelectedChannels(_dgvLeft);
      if (selected.Count == 0) return;

      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;
      _editor.SetSlotNumber(selected, slot, swap: _rbReplace.Checked, closeGap: _chkCloseGap.Checked);
      RefreshGrids();
    }

    private void MoveToSlotPrompt()
    {
      if (_currentList == null) return;
      var selected = GetSelectedChannels(_dgvLeft);
      if (selected.Count == 0) return;

      var input = Microsoft.VisualBasic.Interaction.InputBox("Hedef kanal numarasını girin:", "Konum Belirle", selected[0].GetPosition(_subListIndex).ToString());
      if (int.TryParse(input, out int slot) && slot > 0)
        MoveSelectedToSlot(slot);
    }

    private void MarkSelectedForSwap()
    {
      var sel = GetSelectedChannels(_dgvLeft);
      if (sel.Count == 0) return;
      _markedForSwap = sel[0];
      _lblStatus.Text = $"Takas için işaretlendi: {_markedForSwap.Name} (#{_markedForSwap.GetPosition(_subListIndex)})";
    }

    private void SwapWithMarkedChannel()
    {
      if (_markedForSwap == null || _currentList == null) return;
      var sel = GetSelectedChannels(_dgvLeft);
      if (sel.Count == 0) return;

      var target = sel[0];
      int posA = _markedForSwap.GetPosition(_subListIndex);
      int posB = target.GetPosition(_subListIndex);
      if (posA < 0 || posB < 0) return;

      _markedForSwap.SetPosition(_subListIndex, posB);
      target.SetPosition(_subListIndex, posA);
      _markedForSwap = null;
      RefreshGrids();
    }

    private void RenumberSequential()
    {
      if (_currentList == null) return;
      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;

      var ordered = _currentList.Channels
        .Where(c => !c.IsDeleted && c.GetPosition(_subListIndex) >= 0)
        .OrderBy(c => c.GetPosition(_subListIndex))
        .ToList();

      _editor.RenumberChannels(ordered);
      RefreshGrids();
      _lblStatus.Text = "Kanallar 1'den başlayarak yeniden numaralandırıldı.";
    }

    private void SortSelectedOrAllByName()
    {
      if (_currentList == null) return;
      var selected = GetSelectedChannels(_dgvLeft);
      if (selected.Count > 1)
      {
        _editor.DataRoot = _dataRoot;
        _editor.ChannelList = _currentList;
        _editor.SubListIndex = _subListIndex;
        _editor.SortSelectedChannels(selected);
      }
      else
      {
        int nr = 1;
        foreach (var ch in _currentList.Channels.Where(c => !c.IsDeleted && (!_splitView || c.GetPosition(_subListIndex) >= 0))
          .OrderBy(c => c.Name, StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), false)))
        {
          ch.SetPosition(_subListIndex, nr++);
        }
      }
      RefreshGrids();
    }

    private void EnforceTvRadioDataOrder()
    {
      if (_currentList == null) return;
      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SubListIndex = _subListIndex;
      _editor.EnforceTvBeforeRadioBeforeData();
      RefreshGrids();
    }

    private void SetFlagOnSelected(Action<ChannelInfo> action)
    {
      var sel = GetActiveSelectedChannels();
      if (sel.Count == 0) return;
      foreach (var ch in sel)
        action(ch);
      RefreshGrids();
    }

    private void ToggleFavoriteOnSelected(int favIndex)
    {
      var sel = GetActiveSelectedChannels();
      if (sel.Count == 0 || _currentList == null) return;
      var flag = (Favorites)(1 << favIndex);
      bool allSet = sel.All(c => (c.Favorites & flag) != 0);
      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.SetFavorites(sel, favIndex, !allSet);
      RefreshGrids();
    }

    private void ApplyPrNrToFavorites()
    {
      if (_currentList == null) return;
      _editor.DataRoot = _dataRoot;
      _editor.ChannelList = _currentList;
      _editor.ApplyPrNrToFavLists();
      RefreshGrids();
    }

    private void LoadChannelToFineTune(ChannelInfo ch)
    {
      _selectedChannel = ch;
      _btnApplyFineTune.Enabled = true;

      _numProgNr.Value = Clamp(_numProgNr, ch.GetPosition(_subListIndex));
      _txtName.Text = ch.Name ?? string.Empty;
      _numFreq.Value = Clamp(_numFreq, ch.FreqInMhz);
      _cmbPolarity.SelectedItem = char.ToUpperInvariant(ch.Polarity) == 'V' ? "V" : "H";
      _numSr.Value = Clamp(_numSr, ch.SymbolRate);
      _cmbFec.Text = string.IsNullOrWhiteSpace(ch.Fec) ? "Otomatik" : ch.Fec;
      _numVpid.Value = Clamp(_numVpid, ch.VideoPid);
      _numApid.Value = Clamp(_numApid, ch.AudioPid);
      _txtSatellite.Text = ch.Satellite ?? string.Empty;
      _chkEncrypted.Checked = ch.Encrypted == true;
      _chkSkip.Checked = ch.Skip;
      _chkLock.Checked = ch.Lock;
      _chkHidden.Checked = ch.Hidden;
    }

    private static decimal Clamp(NumericUpDown nud, decimal value)
    {
      if (value < nud.Minimum) return nud.Minimum;
      if (value > nud.Maximum) return nud.Maximum;
      return value;
    }

    private void ApplyFineTuning()
    {
      if (_selectedChannel == null) return;
      ApplyFieldsToChannel(_selectedChannel);
      RefreshGrids();
      _lblStatus.Text = $"İnce ayar uygulandı: {_selectedChannel.Name}";
    }

    private void AddManualChannel()
    {
      if (_currentList == null) return;
      int nr = (int)_numProgNr.Value;
      if (nr <= 0)
      {
        nr = _currentList.Channels.Count > 0
          ? _currentList.Channels.Max(c => Math.Max(c.NewProgramNr, c.OldProgramNr)) + 1
          : 1;
      }

      var ch = new ChannelInfo(SignalSource.DvbS | SignalSource.Tv, -1, -1, _txtName.Text.Trim())
      {
        NewProgramNr = nr,
        Source = "DVB-S",
        SatPosition = "42.0E"
      };
      ApplyFieldsToChannel(ch);

      if (_dataRoot != null) _dataRoot.AddChannel(_currentList, ch);
      else _currentList.Channels.Add(ch);

      RefreshGrids();
      _lblStatus.Text = $"Yeni kanal eklendi: {ch.Name}";
    }

    private void ApplyFieldsToChannel(ChannelInfo ch)
    {
      ch.SetPosition(_subListIndex, (int)_numProgNr.Value);
      ch.Name = _txtName.Text.Trim();
      ch.IsNameModified = true;
      ch.FreqInMhz = _numFreq.Value;
      ch.Polarity = (_cmbPolarity.SelectedItem?.ToString() == "V") ? 'V' : 'H';
      ch.SymbolRate = (int)_numSr.Value;
      var fecText = (_cmbFec.Text ?? string.Empty).Trim();
      ch.Fec = fecText.Equals("Otomatik", StringComparison.OrdinalIgnoreCase) ? string.Empty : fecText;
      ch.VideoPid = (int)_numVpid.Value;
      ch.AudioPid = (int)_numApid.Value;
      ch.Satellite = _txtSatellite.Text.Trim();
      ch.Encrypted = _chkEncrypted.Checked;
      ch.Skip = _chkSkip.Checked;
      ch.Lock = _chkLock.Checked;
      ch.Hidden = _chkHidden.Checked;

      if (ch.Transponder != null)
      {
        ch.Transponder.FrequencyInMhz = ch.FreqInMhz;
        ch.Transponder.Polarity = ch.Polarity;
        ch.Transponder.SymbolRate = ch.SymbolRate;
        ch.Transponder.Fec = ch.Fec;
      }
    }

    private void OpenTurksatUpdater()
    {
      if (_currentList == null)
      {
        MessageBox.Show(this, "Lütfen önce bir kanal listesi açın veya oluşturun.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      using var frm = new TurksatUpdateForm(_dataRoot, _currentList);
      if (frm.ShowDialog(this) == DialogResult.OK)
      {
        RefreshGrids();
        _lblStatus.Text = $"Türksat güncellemesi tamamlandı: {frm.AppliedUpdates} kanal güncellendi, {frm.AppliedAdditions} yeni kanal eklendi.";
      }
    }

    private async System.Threading.Tasks.Task AutoApplyTurksatAsync()
    {
      if (_currentList == null)
      {
        MessageBox.Show(this, "Lütfen önce bir kanal listesi açın veya oluşturun.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      try
      {
        UseWaitCursor = true;
        _lblStatus.Text = "Türksat 4A/3A güncel frekans listesi indiriliyor ve uygulanıyor...";

        var service = new TurksatFrequencyService();
        var entries = await service.FetchOfficialListAsync();
        var targetSats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "T4A", "T3A" };
        var matches = service.MatchWithChannelList(entries, _currentList, targetSats);

        foreach (var m in matches)
        {
          if (m.Action == TurksatMatchAction.Update || m.Action == TurksatMatchAction.AddNew)
            m.Selected = true;
        }

        var (updated, added) = service.ApplyMatches(matches, _dataRoot, _currentList);
        RefreshGrids();
        _lblStatus.Text = $"Türksat 4A/3A otomatik uygulandı: {updated} kanal güncellendi, {added} yeni kanal eklendi.";
        MessageBox.Show(this,
          $"Türksat 4A ve 3A kanalları otomatik olarak uygulandı:\n• Güncellenen kanal: {updated}\n• Yeni eklenen kanal: {added}",
          "Türksat Otomatik Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
      }
      catch (Exception ex)
      {
        _lblStatus.Text = "Türksat otomatik güncelleme başarısız.";
        MessageBox.Show(this, $"Türksat listesi alınırken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
      finally
      {
        UseWaitCursor = false;
      }
    }

    private void ExportRefList(bool csv)
    {
      if (_dataRoot == null) return;
      using var sfd = new SaveFileDialog
      {
        Filter = csv ? "CSV Referans Listesi (*.csv)|*.csv" : "TXT Referans Listesi (*.txt)|*.txt",
        FileName = csv ? "turksat_ref.csv" : "turksat_ref.txt"
      };
      if (sfd.ShowDialog(this) != DialogResult.OK) return;

      if (csv)
      {
        var sb = new StringBuilder();
        sb.AppendLine("No;Kanal Adı;Uydu;Frekans;Pol;SR;FEC;V-PID;A-PID;Şifreli");
        foreach (var ch in _currentList.Channels.Where(c => !c.IsDeleted).OrderBy(c => c.NewProgramNr))
          sb.AppendLine($"{ch.NewProgramNr};{ch.Name};{ch.Satellite};{ch.FreqInMhz};{ch.Polarity};{ch.SymbolRate};{ch.Fec};{ch.VideoPid};{ch.AudioPid};{(ch.Encrypted == true ? "Evet" : "Hayır")}");
        File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
      }
      else
      {
        var sb = new StringBuilder();
        foreach (var ch in _currentList.Channels.Where(c => !c.IsDeleted && c.NewProgramNr > 0).OrderBy(c => c.NewProgramNr))
          sb.AppendLine($"{ch.NewProgramNr},{ch.Name}");
        File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
      }
      _lblStatus.Text = $"Referans listesi kaydedildi: {sfd.FileName}";
    }

    private void ExportM3u()
    {
      if (_currentList == null) return;
      using var sfd = new SaveFileDialog { Filter = "M3U Çalma Listesi (*.m3u)|*.m3u", FileName = "turksat_kanallar.m3u" };
      if (sfd.ShowDialog(this) != DialogResult.OK) return;

      var sb = new StringBuilder();
      sb.AppendLine("#EXTM3U");
      foreach (var ch in _currentList.Channels.Where(c => !c.IsDeleted).OrderBy(c => c.NewProgramNr))
      {
        sb.AppendLine($"#EXTINF:-1 tvg-chno=\"{ch.NewProgramNr}\" group-title=\"{ch.Satellite}\",{ch.Name}");
        sb.AppendLine($"dvb-s://{ch.FreqInMhz}:{ch.Polarity}:{ch.SymbolRate}");
      }
      File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
      _lblStatus.Text = $"M3U dışa aktarıldı: {sfd.FileName}";
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
      _serializer?.Dispose();
      base.OnFormClosed(e);
    }
  }
}
