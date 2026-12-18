# ChanSort Pro

Windows masaüstü uygulamasıyla TV kanal listelerini düzenleyin ve Türksat frekans bilgilerini güncelleyin. ChanSort Pro, uyumlu TV kanal dosyalarını açar; kanalları sıralamanıza, favorileri düzenlemenize ve değişiklikleri dosyaya kaydetmenize yardımcı olur.

> **Arayüz önizlemesi:** Aşağıdaki görsel, uygulamadaki gerçek menü ve kontroller temel alınarak hazırlanmış temsili bir çizimdir; gerçek uygulama ekran görüntüsü değildir. Kanal adları örnektir.

![ChanSort Pro arayüz önizlemesi — temsili görünüm, örnek kanal verileri](docs/chansortpro-ui.svg)

## Öne çıkanlar

- Uyumlu TV kanal listelerini otomatik algılayıp açma ve kaydetme.
- Kanal sırasını taşıma, yeniden numaralandırma, ada göre sıralama veya kanalları takas etme.
- Favori listelerini (Fav A–H), kilit, atla ve gizle durumlarını düzenleme.
- Kanal dosyasını referans listeyle eşleştirme; CSV, TXT ve M3U dışa aktarma.
- Frekans, polarizasyon, uydu ve PID gibi kanal bilgilerini ince ayar panelinden düzenleme.
- Türksat’ın resmi frekans listesini çevrimiçi indirme veya `.xlsx` dosyasından açma.
- Türksat 4A, 3A, 5B ve 6A kayıtlarını mevcut kanallarla eşleştirip değişiklikleri önizleme; seçilen kanalları ekleme veya güncelleme.
- Kurulum klasöründeki `ChanSort.Loader.*.dll` eklentilerini otomatik keşfetme.

## Kullanım

1. **Dosya > Aç** ile TV’den dışa aktardığınız kanal listesi dosyasını seçin.
2. Kanal ve favori sıralamasını düzenleyin; isterseniz **Araçlar** menüsünden ince ayar panelini açın.
3. Türksat bilgilerini yenilemek için **Türksat 4A/3A Güncelle** düğmesini kullanın. Uyduları seçin, eşleşmeleri ve değişiklikleri gözden geçirin, sonra seçilenleri listeye uygulayın. İnternet bağlantısı yoksa yerel `.xlsx` frekans dosyasını açabilirsiniz.
4. Sonucu **Farklı Kaydet** ile yeni bir dosyaya kaydedin ve TV’nizde denemeden önce listeyi kontrol edin.

## Gereksinimler

- Windows 10 veya üzeri
- .NET 8 Desktop Runtime (Windows)
- Türksat’ın güncel listesini çevrimiçi indirmek için internet bağlantısı

## Kaynaktan derleme

.NET 8 SDK yüklüyken depo kök dizininde:

```powershell
dotnet build source\ChanSort.WinForms\ChanSort.WinForms.csproj -c NoDevExpress_Debug
```

Derlenen uygulama `source\Debug\net8.0-windows\ChanSortPro.exe` konumuna çıkar. Çözümün derleme yapılandırmaları ve ek notlar için [kaynak koddan derleme yönergelerine](source/build.md) bakın.

## Önemli

Kanal listesi dosyalarının biçimi TV modeline ve yazılım sürümüne göre değişebilir. Değişiklik yapmadan önce orijinal dosyanızın yedeğini alın; düzenlenmiş listeyi TV’nizde kullanmadan önce dikkatlice doğrulayın. Yazılımı kendi sorumluluğunuzda kullanın.

## Lisans

ChanSort Pro, ChanSort projesi temel alınarak geliştirilmiştir. Lisans bilgileri ve kaynak kodu için [GPLv3 lisansını](https://www.gnu.org/licenses/gpl-3.0.html) ve depo içindeki lisans dosyalarını inceleyin.
