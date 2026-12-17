using System;
using System.Drawing;
using System.Windows.Forms;
using ChanSort.Api;

namespace ChanSort.WinForms
{
  public class ReferenceListDialog : Form
  {
    private readonly CheckBox _chkAddProxy;
    private readonly CheckBox _chkOverwrite;
    private readonly CheckBox _chkConsecutive;
    private readonly NumericUpDown _numOffset;
    private readonly ComboBox _cmbRefList;
    private readonly ComboBox _cmbTargetList;

    public ChannelList SelectedRefList => (_cmbRefList.SelectedItem as ListItem)?.List;
    public ChannelList SelectedTargetList => (_cmbTargetList.SelectedItem as ListItem)?.List;
    public bool AddProxyChannels => _chkAddProxy.Checked;
    public bool OverwriteExisting => _chkOverwrite.Checked;
    public bool Consecutive => _chkConsecutive.Checked;
    public int PositionOffset => (int)_numOffset.Value;

    public ReferenceListDialog(DataRoot refData, DataRoot targetData, ChannelList currentTarget)
    {
      Text = "Referans Listesi Uygula";
      Size = new Size(460, 310);
      FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false;
      MinimizeBox = false;
      StartPosition = FormStartPosition.CenterParent;

      var lblRef = new Label { Text = "Referans Liste:", Location = new Point(16, 20), Size = new Size(120, 22) };
      _cmbRefList = new ComboBox { Location = new Point(145, 17), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
      foreach (var l in refData.ChannelLists)
        _cmbRefList.Items.Add(new ListItem(l));
      if (_cmbRefList.Items.Count > 0) _cmbRefList.SelectedIndex = 0;

      var lblTarget = new Label { Text = "Hedef Liste:", Location = new Point(16, 54), Size = new Size(120, 22) };
      _cmbTargetList = new ComboBox { Location = new Point(145, 51), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
      int selIdx = 0;
      int idx = 0;
      foreach (var l in targetData.ChannelLists)
      {
        _cmbTargetList.Items.Add(new ListItem(l));
        if (l == currentTarget) selIdx = idx;
        idx++;
      }
      if (_cmbTargetList.Items.Count > 0) _cmbTargetList.SelectedIndex = selIdx;

      _chkOverwrite = new CheckBox { Text = "Mevcut kanal numaralarının üzerine yaz", Checked = true, Location = new Point(16, 92), AutoSize = true };
      _chkConsecutive = new CheckBox { Text = "Boşluksuz ardışık numaralandır", Checked = false, Location = new Point(16, 120), AutoSize = true };
      _chkAddProxy = new CheckBox { Text = "Eşleşmeyen referans kanalları proxy olarak ekle", Checked = false, Location = new Point(16, 148), AutoSize = true };

      var lblOff = new Label { Text = "Başlangıç Numarası Kaydırma:", Location = new Point(16, 182), Size = new Size(195, 22) };
      _numOffset = new NumericUpDown { Location = new Point(220, 179), Width = 90, Minimum = 0, Maximum = 9999, Value = 0 };

      var btnOk = new Button { Text = "Uygula", DialogResult = DialogResult.OK, Location = new Point(240, 225), Size = new Size(90, 30) };
      var btnCancel = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, Location = new Point(336, 225), Size = new Size(90, 30) };

      Controls.AddRange(new Control[]
      {
        lblRef, _cmbRefList, lblTarget, _cmbTargetList,
        _chkOverwrite, _chkConsecutive, _chkAddProxy,
        lblOff, _numOffset, btnOk, btnCancel
      });

      AcceptButton = btnOk;
      CancelButton = btnCancel;
    }

    private sealed class ListItem
    {
      public ChannelList List { get; }
      public ListItem(ChannelList list) => List = list;
      public override string ToString() => $"{List.ShortCaption} ({List.Channels.Count})";
    }
  }
}
