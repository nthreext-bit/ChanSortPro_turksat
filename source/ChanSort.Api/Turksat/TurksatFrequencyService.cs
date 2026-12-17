using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace ChanSort.Api.Turksat
{
  /// <summary>
  /// Türksat resmi frekans listesindeki bir kanal kaydını temsil eder.
  /// </summary>
  public class TurksatChannelEntry
  {
    public int RowNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal FreqInMhz { get; set; }
    public char Polarity { get; set; } // 'H' veya 'V'
    public string PolarityDisplay { get; set; } = string.Empty;
    public string Coverage { get; set; } = string.Empty;
    public int SymbolRate { get; set; }
    public string Fec { get; set; } = string.Empty;
    public int VideoPid { get; set; }
    public int AudioPid { get; set; }
    public string Satellite { get; set; } = string.Empty; // T3A, T4A, T5B, T6A
    public string Format { get; set; } = string.Empty;    // HD, SD, 4K, RD
    public string PackageName { get; set; } = string.Empty;
    public string Encryption { get; set; } = string.Empty;
    public bool IsEncrypted => !string.IsNullOrWhiteSpace(Encryption) &&
                               !Encryption.Equals("Şifresiz", StringComparison.OrdinalIgnoreCase);
    public bool IsRadio => Format.Equals("RD", StringComparison.OrdinalIgnoreCase);
  }

  public enum TurksatMatchAction
  {
    Update,
    AddNew,
    UpToDate
  }

  /// <summary>
  /// Mevcut TV kanal listesi ile Türksat kaydı arasındaki akıllı eşleştirme sonucu.
  /// </summary>
  public class TurksatMatchItem
  {
    public TurksatChannelEntry TurksatEntry { get; set; }
    public ChannelInfo ExistingChannel { get; set; }
    public TurksatMatchAction Action { get; set; }
    public bool Selected { get; set; }
    public string DiffSummary { get; set; } = string.Empty;
  }

  /// <summary>
  /// Türksat 4A/3A (ve isteğe bağlı diğer Türksat uyduları) güncel frekans listesini
  /// resmi Türksat kaynağından indirir, ayrıştırır ve kanal listesiyle eşleştirir.
  /// </summary>
  public class TurksatFrequencyService
  {
    public const string OfficialXlsxUrl = "https://www.turksat.com.tr/turksat-api/download/xlsx/frequency-list";
    public const string OfficialWebPageUrl = "https://www.turksat.com.tr/uydu/yayincilik-hizmetleri/turksat-frekans-listesi";

    private static readonly HttpClient HttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
      var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
      client.DefaultRequestHeaders.UserAgent.ParseAdd("ChanSortPro/1.0 (TurksatUpdater)");
      return client;
    }

    /// <summary>
    /// Resmi Türksat Excel API'sinden tüm güncel frekans listesini indirip ayrıştırır.
    /// </summary>
    public async Task<List<TurksatChannelEntry>> FetchOfficialListAsync(CancellationToken cancellationToken = default)
    {
      using var response = await HttpClient.GetAsync(OfficialXlsxUrl, cancellationToken).ConfigureAwait(false);
      response.EnsureSuccessStatusCode();
      await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
      using var ms = new MemoryStream();
      await stream.CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
      ms.Position = 0;
      return ParseXlsx(ms);
    }

    /// <summary>
    /// Yerel veya indirilmiş Türksat .xlsx dosyasını harici kütüphane olmadan OpenXML üzerinden ayrıştırır.
    /// </summary>
    public List<TurksatChannelEntry> ParseXlsx(Stream xlsxStream)
    {
      using var archive = new ZipArchive(xlsxStream, ZipArchiveMode.Read, leaveOpen: true);

      var sharedStrings = ReadSharedStrings(archive);
      var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml")
                       ?? archive.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));

      if (sheetEntry == null)
        throw new InvalidDataException("Excel dosyasında çalışma sayfası (sheet1.xml) bulunamadı.");

      using var sheetStream = sheetEntry.Open();
      var doc = XDocument.Load(sheetStream);
      XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;

      var rows = doc.Descendants(ns + "row").ToList();
      if (rows.Count == 0)
        return new List<TurksatChannelEntry>();

      // Başlık satırını oku
      var headerCells = ReadRowCells(rows[0], ns, sharedStrings);
      var colMap = BuildColumnMap(headerCells);

      var results = new List<TurksatChannelEntry>(rows.Count);
      for (int i = 1; i < rows.Count; i++)
      {
        var cells = ReadRowCells(rows[i], ns, sharedStrings);
        if (cells.Count == 0)
          continue;

        var name = GetCell(cells, colMap, "Kanal Adı", "Kanal");
        if (string.IsNullOrWhiteSpace(name))
          continue;

        var freqStr = GetCell(cells, colMap, "Frekans");
        var polRaw = GetCell(cells, colMap, "Polarizasyon", "Pol.");
        var srStr = GetCell(cells, colMap, "SR");
        var fec = GetCell(cells, colMap, "FEC");
        var vPidStr = GetCell(cells, colMap, "V-PID");
        var aPidStr = GetCell(cells, colMap, "A-PID");
        var sat = GetCell(cells, colMap, "Uydu");

        var entry = new TurksatChannelEntry
        {
          RowNumber = ParseInt(GetCell(cells, colMap, "Sıra")),
          Name = name.Trim(),
          FreqInMhz = ParseDecimal(freqStr),
          Polarity = ParsePolarity(polRaw),
          PolarityDisplay = polRaw.Trim(),
          Coverage = GetCell(cells, colMap, "Kapsama").Trim(),
          SymbolRate = ParseInt(srStr),
          Fec = fec.Trim(),
          VideoPid = ParseInt(vPidStr),
          AudioPid = ParseInt(aPidStr),
          Satellite = NormalizeSatelliteCode(sat),
          Format = GetCell(cells, colMap, "Format").Trim(),
          PackageName = GetCell(cells, colMap, "Paket Adı").Trim(),
          Encryption = GetCell(cells, colMap, "Şifre Durumu").Trim()
        };

        if (entry.FreqInMhz > 0)
          results.Add(entry);
      }

      return results;
    }

    /// <summary>
    /// Türksat kanallarını mevcut kanal listesiyle akıllı eşleştirir ve önizleme listesi üretir.
    /// </summary>
    public List<TurksatMatchItem> MatchWithChannelList(
      IEnumerable<TurksatChannelEntry> turksatEntries,
      ChannelList channelList,
      ISet<string> targetSatellites = null)
    {
      targetSatellites ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "T4A", "T3A" };

      var existingChannels = channelList?.Channels
        .Where(c => !c.IsDeleted)
        .ToList() ?? new List<ChannelInfo>();

      // Hızlı ad eşleştirme indeksi
      var byExactName = new Dictionary<string, List<ChannelInfo>>(StringComparer.OrdinalIgnoreCase);
      var byNormName = new Dictionary<string, List<ChannelInfo>>(StringComparer.OrdinalIgnoreCase);

      foreach (var ch in existingChannels)
      {
        var exactKey = (ch.Name ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(exactKey))
        {
          if (!byExactName.TryGetValue(exactKey, out var list))
            byExactName[exactKey] = list = new List<ChannelInfo>();
          list.Add(ch);
        }

        var normKey = NormalizeChannelName(ch.Name);
        if (!string.IsNullOrEmpty(normKey))
        {
          if (!byNormName.TryGetValue(normKey, out var list))
            byNormName[normKey] = list = new List<ChannelInfo>();
          list.Add(ch);
        }
      }

      var matches = new List<TurksatMatchItem>();

      foreach (var entry in turksatEntries)
      {
        if (targetSatellites.Count > 0 && !targetSatellites.Contains(entry.Satellite))
          continue;

        ChannelInfo matched = FindBestMatch(entry, byExactName, byNormName);

        if (matched == null)
        {
          matches.Add(new TurksatMatchItem
          {
            TurksatEntry = entry,
            ExistingChannel = null,
            Action = TurksatMatchAction.AddNew,
            Selected = true,
            DiffSummary = $"Yeni kanal ({entry.Satellite} {entry.FreqInMhz} {entry.Polarity} SR {entry.SymbolRate})"
          });
        }
        else
        {
          var diffs = CollectDifferences(matched, entry);
          var action = diffs.Count > 0 ? TurksatMatchAction.Update : TurksatMatchAction.UpToDate;
          matches.Add(new TurksatMatchItem
          {
            TurksatEntry = entry,
            ExistingChannel = matched,
            Action = action,
            Selected = action == TurksatMatchAction.Update,
            DiffSummary = diffs.Count > 0 ? string.Join(", ", diffs) : "Güncel"
          });
        }
      }

      return matches;
    }

    /// <summary>
    /// Kullanıcının onayladığı eşleştirme öğelerini hedef kanal listesine uygular.
    /// </summary>
    public (int updatedCount, int addedCount) ApplyMatches(
      IEnumerable<TurksatMatchItem> selectedItems,
      DataRoot dataRoot,
      ChannelList targetList)
    {
      int updated = 0;
      int added = 0;

      int nextProgNr = 1;
      if (targetList.Channels.Count > 0)
        nextProgNr = Math.Max(1, targetList.Channels.Max(c => Math.Max(c.NewProgramNr, c.OldProgramNr)) + 1);

      foreach (var item in selectedItems)
      {
        if (!item.Selected || item.Action == TurksatMatchAction.UpToDate)
          continue;

        var e = item.TurksatEntry;
        if (item.Action == TurksatMatchAction.Update && item.ExistingChannel != null)
        {
          ApplyEntryToChannel(item.ExistingChannel, e);
          updated++;
        }
        else if (item.Action == TurksatMatchAction.AddNew)
        {
          var sig = SignalSource.DvbS | (e.IsRadio ? SignalSource.Radio : SignalSource.Tv);
          var ch = new ChannelInfo(sig, -1, -1, e.Name)
          {
            NewProgramNr = nextProgNr++,
            Source = "DVB-S",
            SatPosition = "42.0E"
          };
          ApplyEntryToChannel(ch, e);

          if (dataRoot != null)
            dataRoot.AddChannel(targetList, ch);
          else
            targetList.Channels.Add(ch);

          added++;
        }
      }

      return (updated, added);
    }

    public static void ApplyEntryToChannel(ChannelInfo ch, TurksatChannelEntry e)
    {
      ch.FreqInMhz = e.FreqInMhz;
      ch.Polarity = e.Polarity;
      ch.SymbolRate = e.SymbolRate;
      ch.Fec = e.Fec;
      if (e.VideoPid > 0)
        ch.VideoPid = e.VideoPid;
      if (e.AudioPid > 0)
        ch.AudioPid = e.AudioPid;
      ch.Satellite = FormatSatelliteName(e.Satellite);
      ch.SatPosition = "42.0E";
      ch.Encrypted = e.IsEncrypted;
      if (!string.IsNullOrWhiteSpace(e.PackageName))
        ch.Provider = e.PackageName;

      if (ch.Transponder != null)
      {
        ch.Transponder.FrequencyInMhz = e.FreqInMhz;
        ch.Transponder.Polarity = e.Polarity;
        ch.Transponder.SymbolRate = e.SymbolRate;
        ch.Transponder.Fec = e.Fec;
      }
    }

    private static List<string> CollectDifferences(ChannelInfo ch, TurksatChannelEntry e)
    {
      var diffs = new List<string>();
      if (Math.Round(ch.FreqInMhz, 0) != Math.Round(e.FreqInMhz, 0))
        diffs.Add($"Frekans: {ch.FreqInMhz}→{e.FreqInMhz}");
      if (char.ToUpperInvariant(ch.Polarity) != char.ToUpperInvariant(e.Polarity))
        diffs.Add($"Pol: {ch.Polarity}→{e.Polarity}");
      if (ch.SymbolRate != e.SymbolRate && e.SymbolRate > 0)
        diffs.Add($"SR: {ch.SymbolRate}→{e.SymbolRate}");
      if (!string.Equals(ch.Fec ?? string.Empty, e.Fec ?? string.Empty, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(e.Fec))
        diffs.Add($"FEC: {ch.Fec ?? "-"}→{e.Fec}");
      if (e.VideoPid > 0 && ch.VideoPid != e.VideoPid)
        diffs.Add($"V-PID: {ch.VideoPid}→{e.VideoPid}");
      if (e.AudioPid > 0 && ch.AudioPid != e.AudioPid)
        diffs.Add($"A-PID: {ch.AudioPid}→{e.AudioPid}");
      return diffs;
    }

    private static ChannelInfo FindBestMatch(
      TurksatChannelEntry entry,
      Dictionary<string, List<ChannelInfo>> byExactName,
      Dictionary<string, List<ChannelInfo>> byNormName)
    {
      if (byExactName.TryGetValue(entry.Name, out var exactCandidates))
        return PickPreferredCandidate(exactCandidates, entry);

      var norm = NormalizeChannelName(entry.Name);
      if (!string.IsNullOrEmpty(norm) && byNormName.TryGetValue(norm, out var normCandidates))
        return PickPreferredCandidate(normCandidates, entry);

      return null;
    }

    private static ChannelInfo PickPreferredCandidate(List<ChannelInfo> candidates, TurksatChannelEntry entry)
    {
      return candidates.FirstOrDefault(c =>
               (c.SignalSource & SignalSource.MaskBcastMedium) == SignalSource.Sat &&
               ((c.SignalSource & SignalSource.Radio) != 0) == entry.IsRadio)
             ?? candidates.FirstOrDefault(c => (c.SignalSource & SignalSource.MaskBcastMedium) == SignalSource.Sat)
             ?? candidates.FirstOrDefault();
    }

    public static string NormalizeChannelName(string name)
    {
      if (string.IsNullOrWhiteSpace(name))
        return string.Empty;

      var sb = new StringBuilder(name.Length);
      foreach (var ch in name.Trim().ToUpper(CultureInfo.GetCultureInfo("tr-TR")))
      {
        switch (ch)
        {
          case 'Ç': sb.Append('C'); break;
          case 'Ğ': sb.Append('G'); break;
          case 'İ': sb.Append('I'); break;
          case 'Ö': sb.Append('O'); break;
          case 'Ş': sb.Append('S'); break;
          case 'Ü': sb.Append('U'); break;
          default:
            if (char.IsLetterOrDigit(ch))
              sb.Append(ch);
            break;
        }
      }
      return sb.ToString();
    }

    private static string NormalizeSatelliteCode(string sat)
    {
      if (string.IsNullOrWhiteSpace(sat))
        return string.Empty;
      var s = sat.Trim().ToUpperInvariant();
      if (s.Contains("4A")) return "T4A";
      if (s.Contains("3A")) return "T3A";
      if (s.Contains("5B")) return "T5B";
      if (s.Contains("6A")) return "T6A";
      return s;
    }

    private static string FormatSatelliteName(string code) => code switch
    {
      "T4A" => "Türksat 4A (42.0E)",
      "T3A" => "Türksat 3A (42.0E)",
      "T5B" => "Türksat 5B (42.0E)",
      "T6A" => "Türksat 6A (42.0E)",
      _ => code
    };

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
      var list = new List<string>();
      var entry = archive.GetEntry("xl/sharedStrings.xml");
      if (entry == null)
        return list;

      using var stream = entry.Open();
      var doc = XDocument.Load(stream);
      XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;

      foreach (var si in doc.Descendants(ns + "si"))
      {
        var t = si.Element(ns + "t");
        if (t != null)
        {
          list.Add(t.Value);
        }
        else
        {
          var sb = new StringBuilder();
          foreach (var r in si.Elements(ns + "r"))
            sb.Append(r.Element(ns + "t")?.Value);
          list.Add(sb.ToString());
        }
      }
      return list;
    }

    private static Dictionary<int, string> ReadRowCells(XElement row, XNamespace ns, List<string> sharedStrings)
    {
      var dict = new Dictionary<int, string>();
      int fallbackCol = 0;

      foreach (var c in row.Elements(ns + "c"))
      {
        var cellRef = c.Attribute("r")?.Value;
        int colIdx = !string.IsNullOrEmpty(cellRef) ? ParseColumnIndex(cellRef) : fallbackCol;
        fallbackCol = colIdx + 1;

        var type = c.Attribute("t")?.Value;
        var val = c.Element(ns + "v")?.Value ?? c.Element(ns + "is")?.Value ?? string.Empty;

        if (type == "s" && int.TryParse(val, out int ssIndex) && ssIndex >= 0 && ssIndex < sharedStrings.Count)
          val = sharedStrings[ssIndex];

        dict[colIdx] = val;
      }
      return dict;
    }

    private static int ParseColumnIndex(string cellRef)
    {
      int idx = 0;
      foreach (char ch in cellRef)
      {
        if (!char.IsLetter(ch))
          break;
        idx = idx * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
      }
      return Math.Max(0, idx - 1);
    }

    private static Dictionary<string, int> BuildColumnMap(Dictionary<int, string> headerCells)
    {
      var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
      foreach (var kv in headerCells)
      {
        var key = (kv.Value ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(key) && !map.ContainsKey(key))
          map[key] = kv.Key;
      }
      return map;
    }

    private static string GetCell(Dictionary<int, string> cells, Dictionary<string, int> colMap, params string[] names)
    {
      foreach (var name in names)
      {
        if (colMap.TryGetValue(name, out int idx) && cells.TryGetValue(idx, out var val))
          return val ?? string.Empty;
      }
      return string.Empty;
    }

    private static decimal ParseDecimal(string s)
    {
      if (string.IsNullOrWhiteSpace(s))
        return 0m;
      var cleaned = Regex.Replace(s.Trim(), @"[^\d\.,]", "").Replace(',', '.');
      return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) ? val : 0m;
    }

    private static int ParseInt(string s)
    {
      if (string.IsNullOrWhiteSpace(s))
        return 0;
      var cleaned = Regex.Replace(s.Trim(), @"[^\d]", "");
      return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val) ? val : 0;
    }

    private static char ParsePolarity(string s)
    {
      if (string.IsNullOrWhiteSpace(s))
        return 'H';
      var upper = s.Trim().ToUpperInvariant();
      if (upper.StartsWith("V") || upper.Contains("DİKEY") || upper.Contains("DIKEY"))
        return 'V';
      return 'H';
    }
  }
}
