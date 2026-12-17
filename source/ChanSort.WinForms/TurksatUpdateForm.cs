using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ChanSort.Api;
using ChanSort.Api.Turksat;

namespace ChanSort.WinForms
{
  public class TurksatUpdateForm : Form
  {
    private readonly DataRoot _dataRoot;
    private readonly ChannelList _targetList;
    private readonly TurksatFrequencyService _service = new TurksatFrequencyService();

    private List<TurksatChannelEntry> _rawEntries = new List<TurksatChannelEntry>();
    private List<TurksatMatchItem> _allMatches = new List<TurksatMatchItem>();

    private CheckBox chkT4A;
    private CheckBox chkT3A;
    private CheckBox chkT5B;
    private CheckBox chkT6A;
    private Button btnFetchOnline;
    private Button btnOpenLocalXlsx;
    private ComboBox cmbFilter;
    private TextBox txtSearch;
    private DataGridView dgvMatches;
    private Label lblStatus;
    private Button btnSelectAll;
    private Button btnSelectNone;
    private Button btnSelectUpdates;
    private Button btnApply;
    private Button btnCancel;

    public int AppliedUpdates { get; private set; }
    public int AppliedAdditions { get; private set; }

    public TurksatUpdateForm(DataRoot dataRoot, ChannelList targetList)
    {
      _dataRoot = dataRoot;
      _targetList = targetList ?? throw new ArgumentNullException(nameof(targetList));
      InitializeUi();
    }

    private void InitializeUi()
    {
      Text = "Türksat 4A / 3A Güncel Frekans Listesi (turksat.com.tr)";
      Size = new Size(1120, 680);
      StartPosition = FormStartPosition.CenterParent;
      MinimumSize = new Size(900, 520);

      // Üst araç paneli
      var topPanel = new Panel { Dock = DockStyle.Top, Height = 86, Padding = new Padding(10) };

      var lblSat = new Label { Text = "Uydular:", Location = new Point(12, 14), AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
      chkT4A = new CheckBox { Text = "Türksat 4A (T4A)", Checked = true, Location = new Point(80, 12), AutoSize = true };
      chkT3A = new CheckBox { Text = "Türksat 3A (T3A)", Checked = true, Location = new Point(210, 12), AutoSize = true };
      chkT5B = new CheckBox { Text = "Türksat 5B (T5B)", Checked = false, Location = new Point(340, 12), AutoSize = true };
      chkT6A = new CheckBox { Text = "Türksat 6A (T6A)", Checked = false, Location = new Point(470, 12), AutoSize = true };

      chkT4A.CheckedChanged += (_, _) => RebuildMatches();
      chkT3A.CheckedChanged += (_, _) => RebuildMatches();
      chkT5B.CheckedChanged += (_, _) => RebuildMatches();
      chkT6A.CheckedChanged += (_, _) => RebuildMatches();

      btnFetchOnline = new Button
      {
        Text = "Resmi Listeyi İndir (turksat.com.tr)",
        Location = new Point(620, 8),
        Size = new Size(240, 30),
        BackColor = Color.FromArgb(0, 102, 204),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat
      };
      btnFetchOnline.Click += async (_, _) => await FetchOnlineAsync();

      btnOpenLocalXlsx = new Button
      {
        Text = "Yerel Excel (.xlsx) Aç...",
        Location = new Point(870, 8),
        Size = new Size(180, 30)
      };
      btnOpenLocalXlsx.Click += (_, _) => OpenLocalXlsx();

      var lblFilter = new Label { Text = "Görünüm:", Location = new Point(12, 50), AutoSize = true };
      cmbFilter = new ComboBox
      {
        Location = new Point(80, 47),
        Width = 220,
        DropDownStyle = ComboBoxStyle.DropDownList
      };
      cmbFilter.Items.AddRange(new object[]
      {
        "Tümü (Güncelle + Yeni + Güncel)",
        "Sadece Güncellenecekler",
        "Sadece Yeni Eklenecekler",
        "Güncellenecek + Yeni Eklenecek",
        "Zaten Güncel Olanlar"
      });
      cmbFilter.SelectedIndex = 3; // Güncellenecek + Yeni Eklenecek
      cmbFilter.SelectedIndexChanged += (_, _) => RefreshGrid();

      var lblSearch = new Label { Text = "Kanal Ara:", Location = new Point(320, 50), AutoSize = true };
      txtSearch = new TextBox { Location = new Point(395, 47), Width = 240 };
      txtSearch.TextChanged += (_, _) => RefreshGrid();

      lblStatus = new Label
      {
        Text = "Başlamak için 'Resmi Listeyi İndir' butonuna tıklayın.",
        Location = new Point(650, 50),
        Size = new Size(430, 22),
        ForeColor = Color.DimGray
      };

      topPanel.Controls.AddRange(new Control[]
      {
        lblSat, chkT4A, chkT3A, chkT5B, chkT6A,
        btnFetchOnline, btnOpenLocalXlsx,
        lblFilter, cmbFilter, lblSearch, txtSearch, lblStatus
      });

      // Orta tablo
      dgvMatches = new DataGridView
      {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
        AutoGenerateColumns = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        RowHeadersVisible = false,
        BackgroundColor = SystemColors.Window
      };
      dgvMatches.RowTemplate.Height = 24;

      dgvMatches.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colSel", HeaderText = "Seç", Width = 44 });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colAction", HeaderText = "İşlem", Width = 95, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colName", HeaderText = "Kanal Adı", Width = 185, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSat", HeaderText = "Uydu", Width = 58, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFreq", HeaderText = "Frekans", Width = 72, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPol", HeaderText = "Pol.", Width = 45, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSr", HeaderText = "SR", Width = 65, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFec", HeaderText = "FEC", Width = 50, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colVpid", HeaderText = "V-PID", Width = 60, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colApid", HeaderText = "A-PID", Width = 60, ReadOnly = true });
      dgvMatches.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDiff", HeaderText = "Değişiklik / Açıklama", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });

      dgvMatches.CellValueChanged += DgvMatches_CellValueChanged;
      dgvMatches.CurrentCellDirtyStateChanged += (_, _) =>
      {
        if (dgvMatches.IsCurrentCellDirty)
          dgvMatches.CommitEdit(DataGridViewDataErrorContexts.Commit);
      };

      // Alt panel
      var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(10) };

      var leftBtns = new FlowLayoutPanel
      {
        Dock = DockStyle.Left,
        Width = 460,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false,
        Padding = new Padding(0, 2, 0, 0)
      };

      btnSelectAll = new Button { Text = "Görünürleri Seç", Size = new Size(125, 32), Margin = new Padding(0, 0, 8, 0) };
      btnSelectNone = new Button { Text = "Seçimi Temizle", Size = new Size(125, 32), Margin = new Padding(0, 0, 8, 0) };
      btnSelectUpdates = new Button { Text = "Sadece Güncellemeleri Seç", Size = new Size(185, 32), Margin = new Padding(0) };

      btnSelectAll.Click += (_, _) => SetVisibleSelection(_ => true);
      btnSelectNone.Click += (_, _) => SetVisibleSelection(_ => false);
      btnSelectUpdates.Click += (_, _) => SetVisibleSelection(m => m.Action == TurksatMatchAction.Update);

      leftBtns.Controls.AddRange(new Control[] { btnSelectAll, btnSelectNone, btnSelectUpdates });

      var rightBtns = new FlowLayoutPanel
      {
        Dock = DockStyle.Right,
        Width = 360,
        FlowDirection = FlowDirection.RightToLeft,
        WrapContents = false,
        Padding = new Padding(0, 2, 0, 0)
      };

      btnCancel = new Button
      {
        Text = "İptal",
        Size = new Size(95, 32),
        Margin = new Padding(8, 0, 0, 0),
        DialogResult = DialogResult.Cancel
      };

      btnApply = new Button
      {
        Text = "Seçilenleri Listeye Uygula",
        Size = new Size(235, 32),
        BackColor = Color.FromArgb(25, 135, 84),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat,
        Font = new Font(Font, FontStyle.Bold),
        Margin = new Padding(0),
        Enabled = false
      };
      btnApply.Click += (_, _) => ApplySelected();

      rightBtns.Controls.AddRange(new Control[] { btnCancel, btnApply });

      bottomPanel.Controls.Add(leftBtns);
      bottomPanel.Controls.Add(rightBtns);

      Controls.Add(dgvMatches);
      Controls.Add(topPanel);
      Controls.Add(bottomPanel);
    }

    private async System.Threading.Tasks.Task FetchOnlineAsync()
    {
      try
      {
        btnFetchOnline.Enabled = false;
        btnOpenLocalXlsx.Enabled = false;
        lblStatus.Text = "Türksat resmi frekans listesi indiriliyor...";
        lblStatus.ForeColor = Color.DarkBlue;

        _rawEntries = await _service.FetchOfficialListAsync();
        RebuildMatches();
      }
      catch (Exception ex)
      {
        lblStatus.Text = "İndirme başarısız!";
        lblStatus.ForeColor = Color.Crimson;
        MessageBox.Show(this,
          $"Türksat frekans listesi indirilirken hata oluştu:\n{ex.Message}",
          "Bağlantı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
      finally
      {
        btnFetchOnline.Enabled = true;
        btnOpenLocalXlsx.Enabled = true;
      }
    }

    private void OpenLocalXlsx()
    {
      using var ofd = new OpenFileDialog
      {
        Title = "Türksat Frekans Listesi Excel Dosyasını Seçin",
        Filter = "Excel Dosyaları (*.xlsx)|*.xlsx|Tüm Dosyalar (*.*)|*.*"
      };
      if (ofd.ShowDialog(this) != DialogResult.OK)
        return;

      try
      {
        using var fs = File.OpenRead(ofd.FileName);
        _rawEntries = _service.ParseXlsx(fs);
        RebuildMatches();
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, $"Excel dosyası okunamadı:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }

    private HashSet<string> GetSelectedSatellites()
    {
      var sats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      if (chkT4A.Checked) sats.Add("T4A");
      if (chkT3A.Checked) sats.Add("T3A");
      if (chkT5B.Checked) sats.Add("T5B");
      if (chkT6A.Checked) sats.Add("T6A");
      return sats;
    }

    private void RebuildMatches()
    {
      if (_rawEntries.Count == 0)
        return;

      var sats = GetSelectedSatellites();
      _allMatches = _service.MatchWithChannelList(_rawEntries, _targetList, sats);

      int upd = _allMatches.Count(m => m.Action == TurksatMatchAction.Update);
      int add = _allMatches.Count(m => m.Action == TurksatMatchAction.AddNew);
      int ok = _allMatches.Count(m => m.Action == TurksatMatchAction.UpToDate);

      lblStatus.Text = $"Toplam {_allMatches.Count} kayıt: {upd} güncelleme, {add} yeni kanal, {ok} güncel.";
      lblStatus.ForeColor = Color.DarkGreen;
      btnApply.Enabled = upd + add > 0;

      RefreshGrid();
    }

    private IEnumerable<TurksatMatchItem> GetFilteredMatches()
    {
      var query = _allMatches.AsEnumerable();
      switch (cmbFilter.SelectedIndex)
      {
        case 1: query = query.Where(m => m.Action == TurksatMatchAction.Update); break;
        case 2: query = query.Where(m => m.Action == TurksatMatchAction.AddNew); break;
        case 3: query = query.Where(m => m.Action != TurksatMatchAction.UpToDate); break;
        case 4: query = query.Where(m => m.Action == TurksatMatchAction.UpToDate); break;
      }

      var search = (txtSearch.Text ?? string.Empty).Trim();
      if (!string.IsNullOrEmpty(search))
      {
        query = query.Where(m =>
          m.TurksatEntry.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
          m.TurksatEntry.FreqInMhz.ToString().Contains(search, StringComparison.OrdinalIgnoreCase));
      }

      return query;
    }

    private void RefreshGrid()
    {
      dgvMatches.SuspendLayout();
      dgvMatches.Rows.Clear();

      foreach (var m in GetFilteredMatches())
      {
        var e = m.TurksatEntry;
        string actionText = m.Action switch
        {
          TurksatMatchAction.Update => "Güncelle",
          TurksatMatchAction.AddNew => "Yeni Ekle",
          _ => "Güncel"
        };

        int idx = dgvMatches.Rows.Add(
          m.Selected,
          actionText,
          e.Name,
          e.Satellite,
          e.FreqInMhz,
          e.Polarity,
          e.SymbolRate,
          e.Fec,
          e.VideoPid > 0 ? e.VideoPid.ToString() : "-",
          e.AudioPid > 0 ? e.AudioPid.ToString() : "-",
          m.DiffSummary
        );

        var row = dgvMatches.Rows[idx];
        row.Tag = m;

        if (m.Action == TurksatMatchAction.Update)
          row.DefaultCellStyle.BackColor = Color.FromArgb(255, 249, 219);
        else if (m.Action == TurksatMatchAction.AddNew)
          row.DefaultCellStyle.BackColor = Color.FromArgb(230, 247, 236);
        else
          row.DefaultCellStyle.ForeColor = Color.Gray;
      }

      dgvMatches.ResumeLayout();
    }

    private void DgvMatches_CellValueChanged(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || e.ColumnIndex != 0)
        return;

      if (dgvMatches.Rows[e.RowIndex].Tag is TurksatMatchItem item)
      {
        bool val = Convert.ToBoolean(dgvMatches.Rows[e.RowIndex].Cells[0].Value);
        item.Selected = val;
      }
    }

    private void SetVisibleSelection(Func<TurksatMatchItem, bool> predicate)
    {
      foreach (DataGridViewRow row in dgvMatches.Rows)
      {
        if (row.Tag is TurksatMatchItem item && item.Action != TurksatMatchAction.UpToDate)
        {
          bool sel = predicate(item);
          item.Selected = sel;
          row.Cells[0].Value = sel;
        }
      }
    }

    private void ApplySelected()
    {
      var (updated, added) = _service.ApplyMatches(_allMatches, _dataRoot, _targetList);
      AppliedUpdates = updated;
      AppliedAdditions = added;
      DialogResult = DialogResult.OK;
      Close();
    }
  }
}
