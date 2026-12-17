using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChanSort.Api;

namespace ChanSort.WinForms
{
  /// <summary>
  /// Çalışma dizinindeki tüm ChanSort.Loader.*.dll eklentilerini yükler ve uygun serileştiriciyi bulur.
  /// </summary>
  public class PluginLoader
  {
    public List<ISerializerPlugin> Plugins { get; } = new List<ISerializerPlugin>();

    public void DiscoverPlugins()
    {
      Plugins.Clear();
      var baseDir = AppDomain.CurrentDomain.BaseDirectory;
      var dlls = Directory.GetFiles(baseDir, "ChanSort.Loader.*.dll", SearchOption.TopDirectoryOnly)
        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);

      foreach (var dll in dlls)
      {
        // UI veya test DLL'lerini atla
        if (dll.EndsWith(".UI.dll", StringComparison.OrdinalIgnoreCase))
          continue;

        try
        {
          var asm = Assembly.LoadFrom(dll);
          foreach (var type in asm.GetTypes())
          {
            if (type.IsAbstract || type.IsInterface)
              continue;
            if (typeof(ISerializerPlugin).IsAssignableFrom(type))
            {
              if (Activator.CreateInstance(type) is ISerializerPlugin plugin)
              {
                plugin.DllName = Path.GetFileName(dll);
                Plugins.Add(plugin);
              }
            }
          }
        }
        catch
        {
          // Uyumsuz veya eksik bağımlılıklı eklenti varsa sessizce atla
        }
      }

      // RefList eklentisi de ChanSort.Loader.RefList.dll olarak otomatik yüklenir
    }

    public string BuildOpenFileFilter()
    {
      var allPatterns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var sb = new StringBuilder();

      foreach (var p in Plugins)
      {
        if (string.IsNullOrWhiteSpace(p.FileFilter))
          continue;
        foreach (var ext in p.FileFilter.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
          allPatterns.Add(ext.Trim());
      }

      sb.Append("Desteklenen Tüm TV Kanal Listeleri|");
      sb.Append(allPatterns.Count > 0 ? string.Join(";", allPatterns) : "*.*");

      foreach (var p in Plugins.OrderBy(x => x.PluginName))
      {
        if (!string.IsNullOrWhiteSpace(p.FileFilter))
          sb.Append($"|{p.PluginName} ({p.FileFilter})|{p.FileFilter}");
      }

      sb.Append("|Tüm Dosyalar (*.*)|*.*");
      return sb.ToString();
    }

    public SerializerBase OpenFile(string filePath, ISerializerPlugin preferredPlugin = null)
    {
      var ordered = new List<ISerializerPlugin>();
      if (preferredPlugin != null)
        ordered.Add(preferredPlugin);

      // Uzantıya göre eşleşenleri öne al
      var fileName = Path.GetFileName(filePath);
      foreach (var p in Plugins)
      {
        if (p == preferredPlugin) continue;
        if (MatchesFilter(fileName, p.FileFilter))
          ordered.Add(p);
      }
      foreach (var p in Plugins)
      {
        if (!ordered.Contains(p))
          ordered.Add(p);
      }

      Exception lastEx = null;
      var errors = new List<string>();
      foreach (var plugin in ordered)
      {
        try
        {
          var serializer = plugin.CreateSerializer(filePath);
          if (serializer != null)
          {
            serializer.Load();
            serializer.DataRoot.ValidateAfterLoad();
            serializer.DataRoot.ApplyCurrentProgramNumbers();
            if (!serializer.DataRoot.ChannelLists.Any())
            {
              serializer.Dispose();
              continue;
            }
            return serializer;
          }
        }
        catch (Exception ex)
        {
          lastEx = ex;
          if (MatchesFilter(fileName, plugin.FileFilter))
            errors.Add($"{plugin.PluginName}: {ex.Message}");
        }
      }

      var detail = errors.Count > 0 ? string.Join("\n", errors) : lastEx?.Message;
      throw new IOException($"Dosya formatı tanınamadı veya açılamadı: {filePath}\n{detail}", lastEx);
    }

    private static bool MatchesFilter(string fileName, string filter)
    {
      if (string.IsNullOrWhiteSpace(filter))
        return false;

      foreach (var pattern in filter.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
      {
        var p = pattern.Trim();
        if (p == "*.*" || p == "*")
          return true;
        if (p.StartsWith("*.") && fileName.EndsWith(p.Substring(1), StringComparison.OrdinalIgnoreCase))
          return true;
      }
      return false;
    }
  }
}
