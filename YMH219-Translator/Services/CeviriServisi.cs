using System;
using System.Collections.Generic;
using System.Globalization;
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
        private const string PrimaryApiUrl = "https://api.mymemory.translated.net/get";
        private const string FallbackApiUrl = "https://translate.googleapis.com/translate_a/single";

        public CeviriServisi()
        {
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(12)
            };
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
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
                return (false, null, "Lütfen çevrilecek bir kelime veya cümle girin.");

            if (kaynakDil.Kod.Equals(hedefDil.Kod, StringComparison.OrdinalIgnoreCase))
                return (false, null, "Kaynak dil ve hedef dil aynı olamaz. Lütfen farklı bir hedef dil seçin.");

            if (!NetworkInterface.GetIsNetworkAvailable())
                return (false, null, "İnternet bağlantısı bulunamadı (Çevrimdışı mod). Lütfen ağ bağlantınızı kontrol edip tekrar deneyin.");

            string temizMetin = metin.Trim();

            // 1. Öncelik: MyMemory Translation API
            var myMemoryResult = await TryMyMemoryAsync(temizMetin, kaynakDil, hedefDil, cancellationToken);
            if (myMemoryResult.Basarili)
                return myMemoryResult;

            // 2. Yedek (Yurt interneti DNS/kota sorunları için otomatik geçiş)
            var fallbackResult = await TryFallbackTranslateAsync(temizMetin, kaynakDil, hedefDil, cancellationToken);
            if (fallbackResult.Basarili)
                return fallbackResult;

            return (false, null, myMemoryResult.HataMesaji);
        }

        private async Task<(bool Basarili, CeviriSonucu? Sonuc, string HataMesaji)> TryMyMemoryAsync(
            string metin, DilSecenegi kaynakDil, DilSecenegi hedefDil, CancellationToken ct)
        {
            try
            {
                string encodedText = Uri.EscapeDataString(metin);
                string langPair = $"{kaynakDil.Kod}|{hedefDil.Kod}";
                string requestUrl = $"{PrimaryApiUrl}?q={encodedText}&langpair={Uri.EscapeDataString(langPair)}";

                using HttpResponseMessage response = await _httpClient.GetAsync(requestUrl, ct);
                string jsonContent = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                    return (false, null, $"Çeviri servisi HTTP {(int)response.StatusCode} hatası döndürdü.");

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
                    dataEl.ValueKind == JsonValueKind.Object &&
                    dataEl.TryGetProperty("translatedText", out JsonElement transEl))
                {
                    mainTranslation = SafeGetString(transEl);
                }

                if (responseStatus != 200 || string.IsNullOrWhiteSpace(mainTranslation))
                    return (false, null, $"API Servis Uyarısı ({responseStatus}): Geçerli çeviri alınamadı.");

                var alternatifler = new List<SozlukEslesmesi>();
                if (root.TryGetProperty("matches", out JsonElement matchesEl) && matchesEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in matchesEl.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;

                        string seg = item.TryGetProperty("segment", out JsonElement sEl) ? SafeGetString(sEl) : "";
                        string trn = item.TryGetProperty("translation", out JsonElement tEl) ? SafeGetString(tEl) : "";
                        string subj = item.TryGetProperty("subject", out JsonElement subEl) ? SafeGetString(subEl) : "Genel";

                        double matchVal = 0;
                        if (item.TryGetProperty("match", out JsonElement mEl))
                        {
                            if (mEl.ValueKind == JsonValueKind.Number)
                                matchVal = mEl.GetDouble() * 100.0;
                            else if (mEl.ValueKind == JsonValueKind.String &&
                                     double.TryParse(mEl.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
                                matchVal = d * 100.0;
                        }

                        if (!string.IsNullOrWhiteSpace(trn))
                        {
                            alternatifler.Add(new SozlukEslesmesi
                            {
                                KaynakIfade = seg,
                                HedefKarsilik = trn.Trim(),
                                EslesmePuani = Math.Min(100, Math.Max(0, matchVal)),
                                Kategori = string.IsNullOrWhiteSpace(subj) || subj.Equals("All", StringComparison.OrdinalIgnoreCase)
                                    ? "Genel Sözlük"
                                    : subj
                            });
                        }
                    }
                }

                var tekilAlternatifler = alternatifler
                    .GroupBy(a => a.HedefKarsilik, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.OrderByDescending(x => x.EslesmePuani).First())
                    .OrderByDescending(x => x.EslesmePuani)
                    .Take(6)
                    .ToList();

                return (true, new CeviriSonucu
                {
                    KaynakMetin = metin,
                    CevrilenMetin = mainTranslation.Trim(),
                    KaynakDil = kaynakDil,
                    HedefDil = hedefDil,
                    Alternatifler = tekilAlternatifler,
                    Tarih = DateTime.Now
                }, string.Empty);
            }
            catch (HttpRequestException ex)
            {
                return (false, null, $"Ağ Bağlantı Hatası: Çeviri sunucusuna ulaşılamadı. İnternet bağlantınızı kontrol edin.\nDetay: {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                return (false, null, "Zaman Aşımı: Çeviri sunucusu yanıt vermedi. Ağ bağlantınızı kontrol edip tekrar deneyin.");
            }
            catch (Exception ex)
            {
                return (false, null, $"Beklenmeyen bir hata oluştu: {ex.Message}");
            }
        }

        private async Task<(bool Basarili, CeviriSonucu? Sonuc, string HataMesaji)> TryFallbackTranslateAsync(
            string metin, DilSecenegi kaynakDil, DilSecenegi hedefDil, CancellationToken ct)
        {
            try
            {
                string url = $"{FallbackApiUrl}?client=gtx&sl={kaynakDil.Kod}&tl={hedefDil.Kod}&dt=t&q={Uri.EscapeDataString(metin)}";
                using HttpResponseMessage response = await _httpClient.GetAsync(url, ct);
                if (!response.IsSuccessStatusCode)
                    return (false, null, "Yedek çeviri servisine ulaşılamadı.");

                string json = await response.Content.ReadAsStringAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(json);

                StringBuilder sb = new StringBuilder();
                if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
                {
                    JsonElement sentences = doc.RootElement[0];
                    if (sentences.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement part in sentences.EnumerateArray())
                        {
                            if (part.ValueKind == JsonValueKind.Array && part.GetArrayLength() > 0)
                                sb.Append(SafeGetString(part[0]));
                        }
                    }
                }

                string ceviri = sb.ToString().Trim();
                if (string.IsNullOrWhiteSpace(ceviri))
                    return (false, null, "Boş çeviri döndü.");

                var alternatifler = new List<SozlukEslesmesi>
                {
                    new SozlukEslesmesi
                    {
                        KaynakIfade = metin,
                        HedefKarsilik = ceviri,
                        EslesmePuani = 98,
                        Kategori = "Birincil Çeviri"
                    }
                };

                return (true, new CeviriSonucu
                {
                    KaynakMetin = metin,
                    CevrilenMetin = ceviri,
                    KaynakDil = kaynakDil,
                    HedefDil = hedefDil,
                    Alternatifler = alternatifler,
                    Tarih = DateTime.Now
                }, string.Empty);
            }
            catch
            {
                return (false, null, "Yedek çeviri servisi yanıt vermedi.");
            }
        }

        private static string SafeGetString(JsonElement el)
        {
            return el.ValueKind switch
            {
                JsonValueKind.String => el.GetString() ?? string.Empty,
                JsonValueKind.Number => el.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => string.Empty,
                _ => string.Empty
            };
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