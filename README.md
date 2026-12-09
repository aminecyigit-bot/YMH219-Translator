# YMH219-Translator — Çok Dilli Sözlük ve Çeviri Uygulaması (API)

**Öğrenci Adı-Soyadı:** Amine Ceren Yiğit  
**Öğrenci Numarası:** 250541048  
**Ders:** Nesne Tabanlı Programlama (YMH 219)  
**GitHub:** [aminecyigit-bot](https://github.com/aminecyigit-bot)

---

## 1. Proje Adı ve Kısa Açıklama
**YMH219-Translator**, C# Windows Forms ve `HttpClient` kullanılarak geliştirilen, harici çeviri web servislerine asenkron (`async/await`) istekler göndererek kullanıcının girdiği kelime veya cümleleri seçilen hedef dile çeviren, alternatif sözlük eşleşmelerini listeleyen, çevrilen metni sesli olarak okutabilen ve çeviri geçmişini dışa aktarabilen masaüstü uygulamasıdır.

---

## 2. Kullanılan Teknoloji / NuGet Paketleri ve Tercih Edilen API
* **Programlama Dili ve Arayüz Çatısı:** C# / .NET Windows Forms (WinForms)
* **Ağ ve JSON Kütüphaneleri:** `System.Net.Http.HttpClient`, `System.Text.Json` (`JsonDocument` / güvenli tip ayrıştırma)
* **Ses Sentezleme (NuGet):** `System.Speech` (`System.Speech.Synthesis.SpeechSynthesizer`)
* **Tercih Edilen Çeviri Servisi (API):**
  * **Birincil Servis:** Ücretsiz ve API anahtarı gerektirmeyen **MyMemory Translation API** (`https://api.mymemory.translated.net/get`). Hem ana çeviri sonucunu (`responseData.translatedText`) hem de alternatif sözlük karşılıklarını (`matches`) JSON formatında döndürür.
  * **Otomatik Yedek Servis (Fallback):** Kampüs/yurt ağlarındaki anlık DNS çözümleme veya kota kesintilerine karşı kesintisiz çeviri sağlamak amacıyla yedek web uç noktası desteği eklenmiştir.
* **Geliştirme Ortamı:** Visual Studio & Git/GitHub

---

## 3. Uygulamanın Temel Özellikleri
* **Asenkron Çeviri Mimarisi (`async/await`):** Tüm HTTP istekleri ve JSON çözümleme işlemleri `Services/CeviriServisi.cs` sınıfında kapsüllenmiştir; ağ isteği sürerken kullanıcı arayüzü (`Form1`) donmaz.
* **Hazır Dil Listesi ve Hızlı Dil Değiştirme (Swap):** Türkçe, İngilizce, Almanca, Fransızca, İspanyolca, İtalyanca, Rusça, Arapça, Japonca ve Korece dilleri arasında hazır menüden seçim yapılabilir; `⇄` butonu ile kaynak ve hedef diller tek tıkla yer değiştirilebilir.
* **Çok Dilli Sözlük Eşleşmeleri:** API yanıtındaki alternatif anlamlar ve eşleşme yüzdeleri özel çizimli kartlar halinde listelenir; seçilen karşılık doğrudan çeviri alanına aktarılabilir.
* **Metinden Sese Okuma (Text-to-Speech):** `System.Speech` kullanılarak hem kaynak metin hem de çevrilen metin ilgili dil kültürüyle sesli olarak dinlenebilir.
* **Çeviri Geçmişi ve Dosyaya Kaydetme:** Yapılan çeviriler oturum boyunca listelenir, tıklandığında ekrana geri yüklenir ve `.csv` veya `.txt` raporu olarak bilgisayara kaydedilebilir.
* **Ağ, Çevrimdışı Durum ve JSON Hata Yönetimi:** İnternet bağlantısı kesildiğinde (`NetworkInterface`), DNS/zaman aşımı hatalarında (`HttpRequestException`, `TaskCanceledException`) veya boş metin/aynı dil seçimlerinde uygulama kapanmadan kullanıcıya anlaşılır uyarı mesajları gösterir.

---

## 4. Kurulum ve Çalıştırma Adımları
1. Depoyu bilgisayarınıza klonlayın:
   ```bash
   git clone [https://github.com/aminecyigit-bot/YMH219-Translator.git](https://github.com/aminecyigit-bot/YMH219-Translator.git)
   ```
2. `YMH219-Translator.sln` dosyasını Visual Studio ile açın.
3. NuGet paketlerinin (`System.Speech`) geri yüklendiğinden ve aktif bir internet bağlantısının bulunduğundan emin olun (harici API anahtarı gerekmez).
4. `F5` tuşuna basarak uygulamayı çalıştırın:
   * Üst menüden **Kaynak Dil** ve **Hedef Dil** seçin.
   * Metni girip **Çevir** butonuna basın (veya `Ctrl + Enter` kısayolunu kullanın).
   * Sağ panelden alternatif sözlük anlamlarını inceleyin, **Seslendir** ile dinleyin veya **Geçmişi Kaydet** ile dışa aktarın.

---

## 5. Ekran Görüntüleri

### Çevrimiçi Çeviri, Sözlük Eşleşmeleri ve Çeviri Geçmişi
![Çevrimiçi Çeviri ve Sözlük Görünümü](screenshots/translator_online_success.png)

### Çevrimdışı / Ağ Hatası Durumunda Kullanıcı Uyarısı
![Çevrimdışı Hata Yönetimi](screenshots/translator_offline_error.png)

---

## 6. Bilinen Sınırlamalar / Geliştirme Notları
* **Teknik Sınırlama:** Ücretsiz MyMemory API katmanı günlük belirli sayıda karakter ve istek limitine sahiptir; ayrıca tek seferlik çeviri girişi 500 karakter ile sınırlandırılmıştır.
* **Geliştirme Önerisi:** Uygulama kapatılıp açıldığında da önceki çevirilerin korunması için çeviri geçmişinin yerel bir `JSON` veya `SQLite` veritabanında kalıcı olarak saklanması eklenebilir.
* Derleme çıktıları (`bin/`, `obj/`, `.vs/`) `.gitignore` dosyası ile sürüm kontrolü dışında tutulmuştur.