using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ChanSort.WinForms
{
  public class RecentFilesManager
  {
    private const int MaxFiles = 10;
    private readonly string _storePath;
    public List<string> Files { get; } = new List<string>();

    public RecentFilesManager()
    {
      var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChanSortPro");
      Directory.CreateDirectory(dir);
      _storePath = Path.Combine(dir, "recent_files.txt");
      Load();
    }

    public void Add(string filePath)
    {
      if (string.IsNullOrWhiteSpace(filePath)) return;
      Files.RemoveAll(f => string.Equals(f, filePath, StringComparison.OrdinalIgnoreCase));
      Files.Insert(0, filePath);
      if (Files.Count > MaxFiles)
        Files.RemoveRange(MaxFiles, Files.Count - MaxFiles);
      Save();
    }

    private void Load()
    {
      Files.Clear();
      if (!File.Exists(_storePath)) return;
      foreach (var line in File.ReadAllLines(_storePath))
      {
        var trimmed = line.Trim();
        if (!string.IsNullOrEmpty(trimmed) && File.Exists(trimmed) && !Files.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
          Files.Add(trimmed);
      }
    }

    private void Save()
    {
      try
      {
        File.WriteAllLines(_storePath, Files);
      }
      catch
      {
      }
    }
  }
}
