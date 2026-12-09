using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YMH219_Translator.Models;

namespace YMH219_Translator.Services
{
    public class CeviriServisi : IDisposable
    {
        private readonly HttpClient _httpClient;
        private const string BaseApiUrl = "https://api.mymemory.translated.net/get";

        public CeviriServisi()
        {
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(12)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("YMH219-Translator/1.0");
        }

        public static List<DilSecenegi> HazirDilleriGetir()
        {
            return new List<DilSecenegi>
            {
                new DilSecenegi("Türkçe", "tr", "tr-TR"),
                new DilSecenegi("İngilizce", "en", "en-US"),
                new DilSecenegi("Almanca", "de", "de-DE"),
                new DilSecenegi("Fransızca", "fr", "fr-FR"),
                new DilSecenegi("İspanyolca", "es", "es-ES"),
                new DilSecenegi("İtalyanca", "it", "it-IT"),
                new DilSecenegi("Rusça", "ru", "ru-RU"),
                new DilSecenegi("Arapça", "ar", "ar-SA"),
                new DilSecenegi("Japonca", "ja", "ja-JP"),
                new DilSecenegi("Korece", "ko", "ko-KR")
            };
        }

        public async Task<(bool Basarili, CeviriSonucu? Sonuc, string HataMesaji)> CevirAsync(
            string metin,
            DilSecenegi kaynakDil,
            DilSecenegi hedefDil,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(metin))
            {
                return (false, null, "Lütfen çevrilecek bir kelime veya cümle girin.");
            }

            if (kaynakDil.Kod.Equals(hedefDil.Kod, StringComparison.OrdinalIgnoreCase))
            {
                return (false, null, "Kaynak dil ve hedef dil aynı olamaz. Lütfen farklı bir hedef dil seçin.");
            }

            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                return (false, null, "İnternet bağlantısı bulunamadı (Çevrimdışı mod). Lütfen ağ bağlantınızı kontrol edip tekrar deneyin.");
            }

            try
            {
                string encodedText = Uri.EscapeDataString(metin.Trim());
                string langPair = $"{kaynakDil.Kod}|{hedefDil.Kod}";
                string requestUrl = $"{BaseApiUrl}?q={encodedText}&langpair={Uri.EscapeDataString(langPair)}";

                using HttpResponseMessage response = await _httpClient.GetAsync(requestUrl, cancellationToken);
                string jsonContent = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    return (false, null, $"Çeviri servisi HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) hatası döndürdü.");
                }

                using JsonDocument doc = JsonDocument.Parse(jsonContent);
                JsonElement root = doc.RootElement;

                int responseStatus = 200;
                if (root.TryGetProperty("responseStatus", out JsonElement statusEl))
                {
                    if (statusEl.ValueKind == JsonValueKind.Number)
                        responseStatus = statusEl.GetInt32();
                    else if (statusEl.ValueKind == JsonValueKind.String && int.TryParse(statusEl.GetString(), out int parsed))
                        responseStatus = parsed;
                }

                string mainTranslation = string.Empty;
                if (root.TryGetProperty("responseData", out JsonElement dataEl) &&
                    dataEl.TryGetProperty("translatedText", out JsonElement transEl))
                {
                    mainTranslation = transEl.GetString() ?? string.Empty;
                }

                if (responseStatus != 200)
                {
                    string apiDetail = string.IsNullOrWhiteSpace(mainTranslation)
                        ? "Çeviri servisi geçerli bir yanıt üretemedi."
                        : mainTranslation;
                    return (false, null, $"API Servis Uyarısı ({responseStatus}): {apiDetail}");
                }

                if (string.IsNullOrWhiteSpace(mainTranslation))
                {
                    return (false, null, "Servisten boş çeviri yanıtı döndü.");
                }

                var alternatifler = new List<SozlukEslesmesi>();
                if (root.TryGetProperty("matches", out JsonElement matchesEl) && matchesEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in matchesEl.EnumerateArray())
                    {
                        string seg = item.TryGetProperty("segment", out JsonElement sEl) ? (sEl.GetString() ?? "") : "";
                        string trn = item.TryGetProperty("translation", out JsonElement tEl) ? (tEl.GetString() ?? "") : "";
                        string subj = item.TryGetProperty("subject", out JsonElement subEl) ? (subEl.GetString() ?? "Genel") : "Genel";

                        double matchVal = 0;
                        if (item.TryGetProperty("match", out JsonElement mEl))
                        {
                            if (mEl.ValueKind == JsonValueKind.Number)
                                matchVal = mEl.GetDouble() * 100.0;
                            else if (mEl.ValueKind == JsonValueKind.String &&
                                     double.TryParse(mEl.GetString(), System.Globalization.NumberStyles.Any,
                                     System.Globalization.CultureInfo.InvariantCulture, out double d))
                                matchVal = d * 100.0;
                        }

                        if (!string.IsNullOrWhiteSpace(trn))
                        {
                            alternatifler.Add(new SozlukEslesmesi
                            {
                                KaynakIfade = seg,
                                HedefKarsilik = trn.Trim(),
                                EslesmePuani = Math.Min(100, Math.Max(0, matchVal)),
                                Kategori = string.IsNullOrWhiteSpace(subj) || subj == "All" ? "Genel Sözlük" : subj
                            });
                        }
                    }
                }

                // Tekrarlanan karşılıkları temizle ve puana göre sırala
                var tekilAlternatifler = alternatifler
                    .GroupBy(a => a.HedefKarsilik, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.OrderByDescending(x => x.EslesmePuani).First())
                    .OrderByDescending(x => x.EslesmePuani)
                    .Take(6)
                    .ToList();

                var sonuc = new CeviriSonucu
                {
                    KaynakMetin = metin.Trim(),
                    CevrilenMetin = mainTranslation.Trim(),
                    KaynakDil = kaynakDil,
                    HedefDil = hedefDil,
                    Alternatifler = tekilAlternatifler,
                    Tarih = DateTime.Now
                };

                return (true, sonuc, string.Empty);
            }
            catch (HttpRequestException ex)
            {
                return (false, null, $"Ağ Bağlantı Hatası: Çeviri sunucusuna ulaşılamadı. İnternet bağlantınızı kontrol edin.\nDetay: {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                return (false, null, "Zaman Aşımı: Çeviri sunucusu 12 saniye içinde yanıt vermedi. Bağlantınızı kontrol edip tekrar deneyin.");
            }
            catch (JsonException ex)
            {
                return (false, null, $"JSON Çözümleme Hatası: Servisten beklenmeyen veri biçimi alındı.\nDetay: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (false, null, $"Beklenmeyen bir hata oluştu: {ex.Message}");
            }
        }

        public void GecmisiDosyayaKaydet(IEnumerable<CeviriSonucu> gecmis, string dosyaYolu)
        {
            using StreamWriter sw = new StreamWriter(dosyaYolu, false, Encoding.UTF8);
            bool isCsv = Path.GetExtension(dosyaYolu).Equals(".csv", StringComparison.OrdinalIgnoreCase);

            if (isCsv)
            {
                sw.WriteLine("Tarih;KaynakDil;HedefDil;KaynakMetin;CevrilenMetin;AlternatifKarsiliklar");
                foreach (var item in gecmis)
                {
                    string alt = string.Join(" | ", item.Alternatifler.Select(a => $"{a.HedefKarsilik} (%{a.EslesmePuani:F0})"));
                    string kMetin = item.KaynakMetin.Replace(";", ",");
                    string cMetin = item.CevrilenMetin.Replace(";", ",");
                    sw.WriteLine($"{item.Tarih:dd.MM.yyyy HH:mm:ss};{item.KaynakDil.Ad};{item.HedefDil.Ad};{kMetin};{cMetin};{alt}");
                }
            }
            else
            {
                sw.WriteLine("YMH219 — Çok Dilli Sözlük ve Çeviri Geçmişi Raporu");
                sw.WriteLine($"Oluşturma Tarihi: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
                sw.WriteLine(new string('=', 65));

                foreach (var item in gecmis)
                {
                    sw.WriteLine($"Tarih       : {item.Tarih:dd.MM.yyyy HH:mm:ss}");
                    sw.WriteLine($"Dil Çifti   : {item.KaynakDil.Ad} ({item.KaynakDil.Kod}) → {item.HedefDil.Ad} ({item.HedefDil.Kod})");
                    sw.WriteLine($"Kaynak Metin: {item.KaynakMetin}");
                    sw.WriteLine($"Çeviri      : {item.CevrilenMetin}");
                    if (item.Alternatifler.Count > 0)
                    {
                        sw.WriteLine("Sözlük Eşleşmeleri: " + string.Join(", ", item.Alternatifler.Select(a => $"{a.HedefKarsilik} (%{a.EslesmePuani:F0})")));
                    }
                    sw.WriteLine(new string('-', 65));
                }
            }
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}