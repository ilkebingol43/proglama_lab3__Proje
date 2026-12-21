using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Lab3_proje.Models.Entities;

namespace Lab3_proje.Services
{
    public class GoogleFormServisi
    {
        private record FormSorusu(string Baslik, bool Zorunlu, bool TarihSorusu);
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
                var eksikSorular = alanEslesmeleri
                    .Where(s => s.Value.Zorunlu && !formVerisi.ContainsKey(s.Key) &&
                        !(s.Value.TarihSorusu && formVerisi.ContainsKey(s.Key + "_year")))
                    .Select(s => s.Value.Baslik)
                    .ToList();
                if (eksikSorular.Count > 0)
                    return (false, "Zorunlu Google Form alanları doldurulamadı: " +
                        string.Join(", ", eksikSorular));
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
        private static Dictionary<string, FormSorusu> FormAlanlariniCikar(string html)
        {
            var sonuc = new Dictionary<string, FormSorusu>();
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
                                bool zorunlu = ilkAlan.GetArrayLength() > 2 &&
                                    ilkAlan[2].ValueKind == JsonValueKind.Number &&
                                    ilkAlan[2].TryGetInt32(out int zorunluDegeri) &&
                                    zorunluDegeri == 1;
                                bool tarihSorusu = soru[3].ValueKind == JsonValueKind.Number &&
                                    soru[3].TryGetInt32(out int soruTuru) && soruTuru == 9;
                                sonuc[$"entry.{entryId}"] = new FormSorusu(baslik, zorunlu, tarihSorusu);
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

        
        private static string BasligiHazirla(string baslik) =>
            Regex.Replace(baslik.Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i')
                .ToLowerInvariant().Replace('ç', 'c').Replace('ğ', 'g')
                .Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u'),
                @"[^a-z0-9]+", " ").Trim();

        private static string? AlanDegeri(string baslik, StajBasvuru basvuru)
        {
            var soru = BasligiHazirla(baslik);
            bool Icerir(string metin) => soru.Contains(metin, StringComparison.Ordinal);
            var ogr = basvuru.Ogrenci;
            var adSoyad = (ogr?.Name ?? "").Trim();
            int sonBosluk = adSoyad.LastIndexOf(' ');
            var ad = sonBosluk < 0 ? adSoyad : adSoyad[..sonBosluk];
            var soyad = sonBosluk < 0 ? "" : adSoyad[(sonBosluk + 1)..];
            bool isletme = Icerir("isletme") || Icerir("kurum") ||
                Icerir("firma") || Icerir("sirket") || Icerir("isyeri") || Icerir("is yeri");

            if (Icerir("saglik") && Icerir("statu"))
                return ogr?.SaglikYardimStatüsü;
            if (Icerir("yurtdisi") || Icerir("yurt disi"))
                return basvuru.YurtdisiStajMi.HasValue
                    ? (basvuru.YurtdisiStajMi.Value ? "E" : "H") : null;
            if (Icerir("devam etmedigi") || Icerir("devamsizlik"))
                return (basvuru.DevamEtmedigiGunSayisi ?? 0).ToString();
            if (Icerir("tc kimlik") || Icerir("t c kimlik") || Icerir("kimlik numara") ||
                Regex.IsMatch(soru, @"\bt c si\b") ||
                Regex.IsMatch(soru, @"\b(tc|t c|tckn|tckimlik)\b"))
            {
                var tc = ogr?.TCKimlik;
                if (Icerir("uyruk") && !string.IsNullOrWhiteSpace(ogr?.Uyruk) &&
                    ogr.Uyruk != "TC" && ogr.Uyruk != "T.C.")
                    return tc + " / " + ogr.Uyruk;
                return tc;
            }
            if (Icerir("uyruk"))
                return ogr?.Uyruk;
            if (Icerir("mail") || Icerir("e posta") || Icerir("eposta"))
                return isletme ? null : ogr?.Email;
            if (Icerir("telefon") || Icerir("tel no") || Icerir("iletisim"))
                return isletme ? null : ogr?.TelefonNumarası;
            if ((Icerir("ogrenci") && (Icerir("numara") || Icerir(" no"))) ||
                Icerir("okul no"))
                return !string.IsNullOrWhiteSpace(ogr?.OgrenciNo) ? ogr.OgrenciNo : ogr?.UserName;
            if (isletme && Icerir("adres"))
                return (Icerir("adi") || Icerir("ad adres"))
                    ? string.Join(Environment.NewLine, new[] { basvuru.KurumAdi, basvuru.KurumAdresi }
                        .Where(s => !string.IsNullOrWhiteSpace(s)))
                    : basvuru.KurumAdresi;
            if (Icerir("adres") || Icerir("ikamet"))
                return ogr?.IkametgahAdresi;
            if (Icerir("dogum tarihi"))
                return ogr != null && ogr.DogumTarihi != DateTime.MinValue
                    ? ogr.DogumTarihi.ToString("dd.MM.yyyy") : null;
            if (Icerir("dogum") && Icerir("tarih"))
                return ogr != null && ogr.DogumTarihi != DateTime.MinValue
                    ? ogr.DogumTarihi.ToString("dd.MM.yyyy") : null;
            if (Icerir("baslangic") || Icerir("baslama tarihi"))
                return basvuru.StajBaslangicTarihi.ToString("dd.MM.yyyy");
            if (Icerir("bitis"))
                return basvuru.StajBitisTarihi.ToString("dd.MM.yyyy");
            if (Icerir("haftalik") || Icerir("staj gunleri"))
                return basvuru.SecilenHaftalikGunler;
            if (Icerir("muhendis") && Icerir("sayisi"))
                return basvuru.MuhendisSayisi.ToString();
            if (Icerir("gun sayisi") || Icerir("sure") || Icerir("is gunu"))
                return basvuru.HesaplanmısStajGunSayısı.ToString();
            if (Icerir("ogretim") || Icerir("donem") || Icerir("yariyil"))
                return $"{basvuru.OgretimYili} {basvuru.Yariyil}".Trim();
            if (Icerir("bolum"))
                return ogr?.OkuduguBolum;
            if (isletme && (Icerir("adi") || Icerir("isim") || soru == "firma" ||
                soru == "kurum" || soru == "isletme" || soru == "sirket"))
                return basvuru.KurumAdi;
            if (Icerir("soyad") && (Icerir("ad soyad") || Icerir("adi soyadi") ||
                Icerir("ad ve soyad") || Icerir("ogrenci adi")))
                return adSoyad;
            if (soru == "soyadi" || soru == "soyad" || soru == "ogrenci soyadi" ||
                soru == "ogrencini soyadi" || soru == "ogrencinin soyadi")
                return soyad;
            if (soru == "adi" || soru == "ad" || soru == "ogrenci adi" || soru == "ogrenci ad" ||
                soru == "ogrencinin adi" || soru == "ogrencini adi")
                return ad;
            if (soru == "ad soyad" || soru == "adi soyadi")
                return adSoyad;
            return null;
        }

        private static Dictionary<string, string> VerileriEsle(
            Dictionary<string, FormSorusu> entryler, StajBasvuru basvuru)
        {
            var veriler = new Dictionary<string, string>();
            foreach (var entry in entryler)
            {
                var deger = AlanDegeri(entry.Value.Baslik, basvuru);
                if (string.IsNullOrWhiteSpace(deger))
                    continue;

                if (entry.Value.TarihSorusu)
                {
                    if (DateTime.TryParseExact(deger, "dd.MM.yyyy",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var tarih))
                    {
                        veriler[entry.Key + "_year"] = tarih.Year.ToString();
                        veriler[entry.Key + "_month"] = tarih.Month.ToString();
                        veriler[entry.Key + "_day"] = tarih.Day.ToString();
                    }
                }
                else
                    veriler[entry.Key] = deger;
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
