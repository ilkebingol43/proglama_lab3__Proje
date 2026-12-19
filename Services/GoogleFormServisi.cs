using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Lab3_proje.Models.Entities;

namespace Lab3_proje.Services
{
    public class GoogleFormServisi
    {
        private readonly HttpClient _httpClient;

        public GoogleFormServisi(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        // URL'nin geçerli bir Google Form linki olup olmadığını kontrol eder
        public static bool UrlGecerliMi(string? url)
        {
            if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps)
                return false;

            if (uri.Host.Equals("forms.gle", StringComparison.OrdinalIgnoreCase))
                return uri.AbsolutePath.Trim('/').Length > 0;

            if (!uri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase))
                return false;

            return Regex.IsMatch(
                uri.AbsolutePath.TrimEnd('/'),
                @"^/forms/(?:u/\d+/)?d/(?:e/)?[^/]+/viewform$",
                RegexOptions.IgnoreCase);
        }

        // Başvuru "Tamamlandi" olduğunda bilgileri Google Form'a otomatik gönderir
        public async Task<(bool Basarili, string Mesaj)> FormaGonderAsync(StajBasvuru basvuru)
        {
            if (string.IsNullOrWhiteSpace(basvuru.GoogleFormUrl) || !UrlGecerliMi(basvuru.GoogleFormUrl))
            {
                return (false, "Geçerli bir Google Form URL'si bulunamadı.");
            }

            try
            {
                // 1. Form sayfasını çek (forms.gle kısa link ise gerçek adrese yönlenir)
                using var getResponse = await _httpClient.GetAsync(basvuru.GoogleFormUrl.Trim());
                if (!getResponse.IsSuccessStatusCode)
                {
                    return (false, $"Google Form sayfasına ulaşılamadı (HTTP {(int)getResponse.StatusCode}).");
                }

                string gercekUrl = getResponse.RequestMessage?.RequestUri?.ToString() ?? basvuru.GoogleFormUrl.Trim();
                string html = await getResponse.Content.ReadAsStringAsync();

                // 2. HTML içindeki FB_PUBLIC_LOAD_DATA_ verisinden soru başlıklarını ve entry ID'lerini çıkar
                var alanEslesmeleri = FormAlanlariniCikar(html);
                if (alanEslesmeleri.Count == 0)
                {
                    return (false, "Google Form alanları (entry ID) okunamadı. Formun herkese açık olduğundan emin olun.");
                }

                // 3. Öğrenci + Ek-17 bilgilerini form sorularıyla eşleştir
                var formVerisi = VerileriEsle(alanEslesmeleri, basvuru);
                if (formVerisi.Count == 0)
                {
                    return (false, "Form soruları başvuru alanlarıyla eşleştirilemedi.");
                }

                // 4. Gönderim URL'sini oluştur (/viewform -> /formResponse)
                string postUrl = FormResponseUrlOlustur(gercekUrl);
                using var content = new FormUrlEncodedContent(formVerisi);
                using var postResponse = await _httpClient.PostAsync(postUrl, content);

                if (postResponse.IsSuccessStatusCode)
                {
                    string yanitSayfasi = await postResponse.Content.ReadAsStringAsync();
                    var sonAdres = postResponse.RequestMessage?.RequestUri;

                    bool onaySayfasi =
                        sonAdres?.Host.Equals("docs.google.com",
                            StringComparison.OrdinalIgnoreCase) == true &&
                        sonAdres.AbsolutePath.EndsWith("/formResponse",
                            StringComparison.OrdinalIgnoreCase) &&
                        (yanitSayfasi.Contains(
                            "freebirdFormviewerViewResponseConfirmationMessage",
                            StringComparison.OrdinalIgnoreCase) ||
                         yanitSayfasi.Contains(
                            "Your response has been recorded",
                            StringComparison.OrdinalIgnoreCase) ||
                         yanitSayfasi.Contains(
                            "Yanıtınız kaydedildi",
                            StringComparison.OrdinalIgnoreCase));

                    if (onaySayfasi)
                        return (true, "Google Form gönderim onayı alındı.");

                    return (false,
                        "Google Form yanıtı doğrulanamadı. Yeniden denemeden önce " +
                        "Formun Yanıtlar sekmesinde kayıt oluşup oluşmadığını kontrol edin.");
                }

                return (false, $"Google Form gönderimi reddedildi (HTTP {(int)postResponse.StatusCode}). Zorunlu form alanlarını ve yanıt doğrulamasını kontrol edin.");
            }
            catch (Exception ex)
            {
                return (false, $"Google Form gönderim hatası: {ex.Message}");
            }
        }

        // Google Form HTML'indeki FB_PUBLIC_LOAD_DATA_ JSON'undan (Soru Başlığı -> entry.12345) çıkarır
        private static Dictionary<string, string> FormAlanlariniCikar(string html)
        {
            var sonuc = new Dictionary<string, string>();
            var match = Regex.Match(html, @"var\s+FB_PUBLIC_LOAD_DATA_\s*=\s*(\[.*?\]);\s*</script>", RegexOptions.Singleline);
            if (!match.Success)
                return sonuc;

            try
            {
                using var doc = JsonDocument.Parse(match.Groups[1].Value);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2)
                    return sonuc;

                var formGovdesi = root[1];
                if (formGovdesi.ValueKind != JsonValueKind.Array || formGovdesi.GetArrayLength() < 2)
                    return sonuc;

                var sorular = formGovdesi[1];
                if (sorular.ValueKind != JsonValueKind.Array)
                    return sonuc;

                foreach (var soru in sorular.EnumerateArray())
                {
                    if (soru.ValueKind != JsonValueKind.Array || soru.GetArrayLength() < 5)
                        continue;

                    string baslik = soru[1].ValueKind == JsonValueKind.String ? soru[1].GetString() ?? "" : "";
                    var secenekler = soru[4];

                    if (secenekler.ValueKind == JsonValueKind.Array && secenekler.GetArrayLength() > 0)
                    {
                        var ilkAlan = secenekler[0];
                        if (ilkAlan.ValueKind == JsonValueKind.Array && ilkAlan.GetArrayLength() > 0 &&
                            ilkAlan[0].ValueKind == JsonValueKind.Number)
                        {
                            long entryId = ilkAlan[0].GetInt64();
                            if (!string.IsNullOrWhiteSpace(baslik))
                            {
                                sonuc[$"entry.{entryId}"] = baslik;
                            }
                        }
                    }
                }
            }
            catch
            {
                // JSON parse hatasında boş döner
            }

            return sonuc;
        }

        
        private static Dictionary<string, string> VerileriEsle(Dictionary<string, string> entryler, StajBasvuru basvuru)
        {
            var veriler = new Dictionary<string, string>();
            var ogr = basvuru.Ogrenci;

            string adSoyad = ogr?.Name ?? "";
            string ogrNo = !string.IsNullOrWhiteSpace(ogr?.OgrenciNo) ? ogr.OgrenciNo : (ogr?.UserName ?? "");
            string tc = ogr?.TCKimlik ?? "";
            string bolum = ogr?.OkuduguBolum ?? "";
            string telefon = ogr?.TelefonNumarası ?? "";
            string eposta = ogr?.Email ?? "";
            string adres = ogr?.IkametgahAdresi ?? "";

            foreach (var kv in entryler)
            {
                string key = kv.Key;
                string soru = kv.Value
                    .Replace("İ", "i").Replace("I", "i").Replace("ı", "i")
                    .ToLowerInvariant()
                    .Replace('ç', 'c').Replace('ğ', 'g').Replace('ö', 'o')
                    .Replace('ş', 's').Replace('ü', 'u');
                string deger = "";

                if (soru.Contains("tc") || soru.Contains("t.c") || soru.Contains("kimlik"))
                    deger = tc;
                else if (soru.Contains("e-posta") || soru.Contains("eposta") || soru.Contains("mail"))
                    deger = eposta;
                else if (soru.Contains("telefon") || soru.Contains("tel no") || soru.Contains("iletisim"))
                    deger = telefon;
                else if ((soru.Contains("ogrenci") && soru.Contains("numara")) ||
         soru.Contains("ogrenci no") ||
         soru.Contains("okul no"))
                    deger = ogrNo;
                else if (soru.Contains("kurum adres") ||
                         soru.Contains("firma adres") ||
                         soru.Contains("isyeri adres") ||
                         soru.Contains("is yeri adres"))
                    deger = basvuru.KurumAdresi ?? "";
                else if (soru.Contains("adres"))
                    deger = adres;
                else if (soru.Contains("dogum tarihi"))
                    deger = ogr != null && ogr.DogumTarihi != DateTime.MinValue
                        ? ogr.DogumTarihi.ToString("dd.MM.yyyy")
                        : "";
                else if ((soru.Contains("ad") && soru.Contains("soyad")) ||
                         soru.Contains("ogrenci ad"))
                    deger = adSoyad;
                else if (soru.Contains("bolum"))
                    deger = bolum;
                else if (soru.Contains("kurum") ||
                         soru.Contains("firma") ||
                         soru.Contains("sirket") ||
                         soru.Contains("isyeri"))
                    deger = basvuru.KurumAdi;
                else if (soru.Contains("baslangic") || soru.Contains("baslama tarihi"))
                    deger = basvuru.StajBaslangicTarihi.ToString("dd.MM.yyyy");
                else if (soru.Contains("bitis"))
                    deger = basvuru.StajBitisTarihi.ToString("dd.MM.yyyy");
                else if (soru.Contains("gun sayisi") ||
                         soru.Contains("sure") ||
                         soru.Contains("is gunu"))
                    deger = basvuru.HesaplanmısStajGunSayısı.ToString();
                else if (soru.Contains("haftalik") || soru.Contains("staj gunleri"))
                    deger = basvuru.SecilenHaftalikGunler;
                else if (soru.Contains("ogretim") ||
                         soru.Contains("donem") ||
                         soru.Contains("yariyil"))
                    deger = $"{basvuru.OgretimYili} {basvuru.Yariyil}".Trim();
                else if (soru.Contains("muhendis"))
                    deger = basvuru.MuhendisSayisi.ToString();

                if (!string.IsNullOrWhiteSpace(deger))
                {
                    veriler[key] = deger;
                }
            }

            return veriler;
        }

        private static string FormResponseUrlOlustur(string viewFormUrl)
        {
            var temiz = viewFormUrl.Split('?')[0].TrimEnd('/');
            if (temiz.EndsWith("/viewform", StringComparison.OrdinalIgnoreCase))
                return temiz.Substring(0, temiz.Length - "/viewform".Length) + "/formResponse";

            if (temiz.EndsWith("/formResponse", StringComparison.OrdinalIgnoreCase))
                return temiz;

            return temiz + "/formResponse";
        }
    }
}