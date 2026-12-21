using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Vision.V1;
using Google.Protobuf;

namespace Lab3_proje.Services.Ocr;

// Document AI çıktısını mevcut kelime-konum denetimlerinin kullandığı biçime çevirir.
public sealed class DocumentAiOcrServisi
{
    private readonly HttpClient _http;
    private readonly ILogger<DocumentAiOcrServisi> _logger;
    private readonly string? _islemci;
    private readonly string? _bolge;

    public bool Hazir => _islemci != null;

    public DocumentAiOcrServisi(HttpClient http, IConfiguration configuration,
        ILogger<DocumentAiOcrServisi> logger)
    {
        _http = http;
        _logger = logger;
        var ad = configuration["DocumentAI:ProcessorName"]?.Trim();
        var eslesme = Regex.Match(ad ?? "",
            @"\Aprojects/([a-z0-9-]+)/locations/(us|eu)/processors/([a-z0-9-]+)(?:/processorVersions/([a-z0-9-]+))?\z",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (eslesme.Success)
        {
            _islemci = ad;
            _bolge = eslesme.Groups[2].Value;
        }
        else if (!string.IsNullOrEmpty(ad))
        {
            _logger.LogWarning("Document AI işlemci adı geçersiz. Vision kullanılacak.");
        }
    }

    public async Task<TextAnnotation?> OkuAsync(byte[] dosya, string mime,
        bool turkceIpucu, CancellationToken cancellationToken)
    {
        if (!Hazir) return null;
        try
        {
            var kimlik = await GoogleCredential.GetApplicationDefaultAsync(cancellationToken);
            if (kimlik.IsCreateScopedRequired)
                kimlik = kimlik.CreateScoped("https://www.googleapis.com/auth/cloud-platform");
            var token = await kimlik.UnderlyingCredential.GetAccessTokenForRequestAsync(
                cancellationToken: cancellationToken);

            var ocrAyar = new Dictionary<string, object>();
            if (mime == "application/pdf") ocrAyar["enableNativePdfParsing"] = true;
            if (turkceIpucu) ocrAyar["hints"] = new { languageHints = new[] { "tr" } };
            using var istek = new HttpRequestMessage(HttpMethod.Post,
                $"https://{_bolge}-documentai.googleapis.com/v1/{_islemci}:process");
            istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            istek.Content = JsonContent.Create(new
            {
                rawDocument = new { content = Convert.ToBase64String(dosya), mimeType = mime },
                processOptions = new { ocrConfig = ocrAyar }
            });
            using var yanit = await _http.SendAsync(istek, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!yanit.IsSuccessStatusCode)
            {
                _logger.LogWarning("Document AI HTTP {Durum} döndürdü. Vision denenecek.",
                    (int)yanit.StatusCode);
                return null;
            }
            await using var akis = await yanit.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(akis, cancellationToken: cancellationToken);
            if (!json.RootElement.TryGetProperty("document", out var belge)) return null;
            return Donustur(belge);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Belge içeriğini ve erişim belirtecini günlüğe yazma.
            _logger.LogWarning("Document AI işlemi başarısız ({HataTuru}). Vision denenecek.",
                ex.GetType().Name);
            return null;
        }
    }

    public static TextAnnotation? Donustur(JsonElement belge)
    {
        if (!belge.TryGetProperty("text", out var metinJson) ||
            !belge.TryGetProperty("pages", out var sayfalar)) return null;
        string metin = metinJson.GetString() ?? "";
        if (string.IsNullOrWhiteSpace(metin) || sayfalar.ValueKind != JsonValueKind.Array) return null;
        var karakterler = metin.EnumerateRunes().Select(r => r.ToString()).ToArray();
        var sonuc = new TextAnnotation { Text = metin };

        static double Sayi(JsonElement e, string ad) =>
            e.TryGetProperty(ad, out var v) && v.TryGetDouble(out var n) ? n : 0;
        static long Indeks(JsonElement e, string ad) => !e.TryGetProperty(ad, out var v) ? 0 :
            v.ValueKind == JsonValueKind.String && long.TryParse(v.GetString(), out var s) ? s :
            v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : -1;

        foreach (var sayfaJson in sayfalar.EnumerateArray())
        {
            if (!sayfaJson.TryGetProperty("dimension", out var boyut) ||
                !sayfaJson.TryGetProperty("tokens", out var tokenlar)) return null;
            double kaynakEn = Sayi(boyut, "width"), kaynakBoy = Sayi(boyut, "height");
            if (kaynakEn <= 0 || kaynakBoy <= 0) return null;
            const int en = 2000;
            int boy = (int)Math.Clamp(Math.Round(en * kaynakBoy / kaynakEn), 1, 10000);
            var sayfa = new Page { Width = en, Height = boy };
            var blok = new Block();
            var paragraf = new Paragraph();
            foreach (var token in tokenlar.EnumerateArray())
            {
                if (!token.TryGetProperty("layout", out var yer) ||
                    !yer.TryGetProperty("textAnchor", out var bag) ||
                    !bag.TryGetProperty("textSegments", out var parcalar) ||
                    !yer.TryGetProperty("boundingPoly", out var kutu)) return null;
                var sozcuk = new System.Text.StringBuilder();
                foreach (var parca in parcalar.EnumerateArray())
                {
                    long bas = Indeks(parca, "startIndex"), son = Indeks(parca, "endIndex");
                    if (bas < 0 || son < bas || son > karakterler.Length) return null;
                    for (long i = bas; i < son; i++) sozcuk.Append(karakterler[(int)i]);
                }
                string yazi = sozcuk.ToString().Trim();
                if (yazi.Length == 0) continue;
                bool normalize = kutu.TryGetProperty("normalizedVertices", out var noktalar);
                if (!normalize && !kutu.TryGetProperty("vertices", out noktalar)) return null;
                if (noktalar.ValueKind != JsonValueKind.Array || noktalar.GetArrayLength() < 4) return null;
                var sinir = new BoundingPoly();
                foreach (var nokta in noktalar.EnumerateArray())
                {
                    double x = Sayi(nokta, "x") / (normalize ? 1 : kaynakEn);
                    double y = Sayi(nokta, "y") / (normalize ? 1 : kaynakBoy);
                    sinir.Vertices.Add(new Vertex
                    {
                        X = (int)Math.Round(Math.Clamp(x, 0, 1) * en),
                        Y = (int)Math.Round(Math.Clamp(y, 0, 1) * boy)
                    });
                }
                var kelime = new Word { BoundingBox = sinir, Confidence = (float)Sayi(yer, "confidence") };
                foreach (var harf in yazi.EnumerateRunes())
                    kelime.Symbols.Add(new Symbol { Text = harf.ToString() });
                paragraf.Words.Add(kelime);
            }
            if (paragraf.Words.Count == 0) return null;
            blok.Paragraphs.Add(paragraf);
            sayfa.Blocks.Add(blok);
            sonuc.Pages.Add(sayfa);
        }
        return sonuc.Pages.Count > 0 ? sonuc : null;
    }
}
