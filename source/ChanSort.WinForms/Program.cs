using System;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ChanSort.WinForms
{
  internal static class Program
  {
    [STAThread]
    static int Main(string[] args)
    {
      // ChanSort yükleyicilerinin kullandığı iso-8859-9 vb. kod sayfalarını etkinleştir
      Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
      SQLitePCL.Batteries_V2.Init();

      if (args.Length >= 2 && args[0] == "--verify")
      {
        var loader = new PluginLoader();
        loader.DiscoverPlugins();
        using var ser = loader.OpenFile(args[1]);
        int total = 0;
        foreach (var l in ser.DataRoot.ChannelLists)
          total += l.Channels.Count;
        Console.WriteLine($"OK: {ser.GetType().FullName} | Lists={ser.DataRoot.ChannelLists.Count()} | Channels={total}");
        return total > 0 ? 0 : 1;
      }

      Application.EnableVisualStyles();
      Application.SetCompatibleTextRenderingDefault(false);
      Application.Run(new MainForm(args.Length > 0 ? args[0] : null));
      return 0;
    }
  }
}
