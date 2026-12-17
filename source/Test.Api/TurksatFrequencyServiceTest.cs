using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChanSort.Api;
using ChanSort.Api.Turksat;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Test.Api
{
  [TestClass]
  public class TurksatFrequencyServiceTest
  {
    [TestMethod]
    public void ParseAndMatchOfficialXlsx_UpdatesExistingAndAddsMissing()
    {
      var xlsxPath = Path.Combine(AppContext.BaseDirectory, "TestData", "turksat_freq.xlsx");
      if (!File.Exists(xlsxPath))
        Assert.Inconclusive("Test için turksat_freq.xlsx bulunamadı.");

      var service = new TurksatFrequencyService();
      List<TurksatChannelEntry> entries;
      using (var fs = File.OpenRead(xlsxPath))
        entries = service.ParseXlsx(fs);

      Assert.IsTrue(entries.Count > 100, $"Beklenen >100 kayıt, bulunan: {entries.Count}");
      Assert.IsTrue(entries.Any(e => e.Satellite == "T4A"), "T4A kanalları bulunamadı.");
      Assert.IsTrue(entries.Any(e => e.Satellite == "T3A"), "T3A kanalları bulunamadı.");

      var firstT4a = entries.First(e => e.Satellite == "T4A" && e.VideoPid > 0);

      // Mevcut listede ilk T4A kanalını eski/yanlış frekansla ekleyelim
      var dataRoot = new DataRoot(null);
      var list = new ChannelList(SignalSource.DvbS | SignalSource.Tv, "Uydu");
      dataRoot.AddChannelList(list);

      var existing = new ChannelInfo(SignalSource.DvbS | SignalSource.Tv, 0, 1, firstT4a.Name)
      {
        NewProgramNr = 1,
        FreqInMhz = 11000,
        Polarity = firstT4a.Polarity == 'H' ? 'V' : 'H',
        SymbolRate = 22000,
        Fec = "1/2",
        VideoPid = 999,
        AudioPid = 998
      };
      dataRoot.AddChannel(list, existing);

      var targetSats = new HashSet<string> { "T4A", "T3A" };
      var matches = service.MatchWithChannelList(entries, list, targetSats);

      var updateItem = matches.FirstOrDefault(m => m.ExistingChannel == existing);
      Assert.IsNotNull(updateItem);
      Assert.AreEqual(TurksatMatchAction.Update, updateItem.Action);
      Assert.IsTrue(matches.Any(m => m.Action == TurksatMatchAction.AddNew));

      var (updated, added) = service.ApplyMatches(matches, dataRoot, list);
      Assert.AreEqual(1, updated);
      Assert.IsTrue(added > 0);
      Assert.AreEqual(firstT4a.FreqInMhz, existing.FreqInMhz);
      Assert.AreEqual(firstT4a.Polarity, existing.Polarity);
      Assert.AreEqual(firstT4a.SymbolRate, existing.SymbolRate);
      Assert.AreEqual(firstT4a.Fec, existing.Fec);
      Assert.AreEqual(firstT4a.VideoPid, existing.VideoPid);
      Assert.AreEqual(firstT4a.AudioPid, existing.AudioPid);
    }
  }
}
