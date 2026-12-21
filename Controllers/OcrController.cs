using Lab3_proje.Models.ViewModels;
using Lab3_proje.Services.Ocr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lab3_proje.Controllers
{
    [Authorize(Roles = "ROLE_ADMIN")]
    public class OcrController : Controller
    {
        private readonly GoogleOcrServisi _ocrServisi;
        private readonly ILogger<OcrController> _logger;

        public OcrController(
            GoogleOcrServisi ocrServisi,
            ILogger<OcrController> logger)
        {
            _ocrServisi = ocrServisi;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Deneme()
        {
            return View(new OcrDenemeViewModel { DocumentAiHazir = _ocrServisi.DocumentAiHazir });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Deneme(
            OcrDenemeViewModel model,
            CancellationToken cancellationToken)
        {
            model.DocumentAiHazir = _ocrServisi.DocumentAiHazir;
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var dosya = model.Dosya!;

            if (dosya.Length == 0 || dosya.Length > 5 * 1024 * 1024)
            {
                ModelState.AddModelError(
                    nameof(model.Dosya),
                    "Dosya boş olmamalı ve en fazla 5 MB olmalıdır.");

                return View(model);
            }

            var uzanti = Path.GetExtension(dosya.FileName)
                .ToLowerInvariant();

            if (uzanti != ".jpg" &&
                uzanti != ".jpeg" &&
                uzanti != ".png" &&
                uzanti != ".pdf")
            {
                ModelState.AddModelError(
                    nameof(model.Dosya),
                    "Bu deneme ekranında yalnızca PDF, JPEG ve PNG yükleyin.");

                return View(model);
            }

            using var bellek = new MemoryStream();
            await dosya.CopyToAsync(bellek, cancellationToken);
            var icerik = bellek.ToArray();

            bool jpegMi =
                icerik.Length >= 3 &&
                icerik[0] == 0xFF &&
                icerik[1] == 0xD8 &&
                icerik[2] == 0xFF;

            byte[] pngImzasi =
            {
                0x89, 0x50, 0x4E, 0x47,
                0x0D, 0x0A, 0x1A, 0x0A
            };

            bool pngMi = icerik.AsSpan().StartsWith(pngImzasi);
            bool pdfMi = icerik.AsSpan().StartsWith("%PDF-"u8);

            bool formatUyumlu =
                (uzanti == ".png" && pngMi) ||
                ((uzanti == ".jpg" || uzanti == ".jpeg") && jpegMi) ||
                (uzanti == ".pdf" && pdfMi);

            if (!formatUyumlu)
            {
                ModelState.AddModelError(
                    nameof(model.Dosya),
                    "Dosya içeriği seçilen formatla uyuşmuyor.");

                return View(model);
            }

            using var zamanAsimi =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            zamanAsimi.CancelAfter(TimeSpan.FromMinutes(3));

            try
            {
                model.OkunanMetin = uzanti == ".pdf"
                    ? (await _ocrServisi.PdfMetniVeKonumuOkuAsync(
                        icerik, zamanAsimi.Token, model.ElYazisiModu, model.SadeceVision)).Metin
                    : await _ocrServisi.MetniOkuAsync(
                        icerik, zamanAsimi.Token, model.ElYazisiModu, model.SadeceVision);

                model.OkumaYontemi = _ocrServisi.SonOkumaYontemi;
                model.IslemTamamlandi = true;
            }
            catch (Exception ex) when (
                ex is OperationCanceledException ||
                ex is Grpc.Core.RpcException
                {
                    StatusCode: Grpc.Core.StatusCode.Cancelled
                })
            {
                string mesaj;

                if (cancellationToken.IsCancellationRequested)
                {
                    mesaj = "Tarayıcı isteği sonlandığı için OCR işlemi iptal edildi.";
                }
                else if (zamanAsimi.IsCancellationRequested)
                {
                    mesaj = "OCR işlemi 3 dakika içinde tamamlanamadı. " +
                            "İstek süre sınırı nedeniyle iptal edildi.";
                }
                else
                {
                    mesaj = "OCR çağrısı iptal edildi; uygulamadaki süre sınırı " +
                            "ve tarayıcı iptali tetiklenmedi.";
                }

                _logger.LogWarning(ex, "{OcrIptalMesaji}", mesaj);
                ModelState.AddModelError(string.Empty, mesaj);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OCR deneme isteği başarısız oldu.");

                ModelState.AddModelError(
                    string.Empty,
                    "OCR tamamlanamadı. Teknik hata uygulamanın terminalinde bulunuyor.");
            }

            return View(model);
        }
    }
}
