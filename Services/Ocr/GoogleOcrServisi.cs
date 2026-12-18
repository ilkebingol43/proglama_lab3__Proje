using Google.Cloud.Vision.V1;
using Google.Api.Gax.Grpc.Rest;
using Google.Protobuf;

namespace Lab3_proje.Services.Ocr
{
    public class GoogleOcrServisi
    {
        // Mevcut OCR deneme sayfası bu metodu kullanmaya devam eder.
        public async Task<string> MetniOkuAsync(
            byte[] dosyaIcerigi,
            CancellationToken cancellationToken = default)
        {
            var sonuc = await MetniVeKonumuOkuAsync(
                dosyaIcerigi,
                cancellationToken);

            return sonuc.Metin;
        }

        // Başvuruda metinle birlikte kelimelerin sayfadaki konumunu da saklarız.
        public async Task<(string Metin, string? KonumJson)>
            MetniVeKonumuOkuAsync(
                byte[] dosyaIcerigi,
                CancellationToken cancellationToken = default)
        {
            var istemci = await new ImageAnnotatorClientBuilder
            {
                GrpcAdapter = RestGrpcAdapter.Default
            }.BuildAsync(cancellationToken);

            var istek = new AnnotateImageRequest
            {
                Image = Image.FromBytes(dosyaIcerigi),
                Features =
                {
                    new Feature
                    {
                        Type = Feature.Types.Type.DocumentTextDetection
                    }
                }
            };

            var sonuc = await istemci.AnnotateAsync(
                istek,
                cancellationToken);

            if (sonuc.Error != null && sonuc.Error.Code != 0)
            {
                throw new InvalidOperationException(
                    "Google OCR işlemi başarısız oldu.");
            }

            var belge = sonuc.FullTextAnnotation;

            if (belge == null)
            {
                return (string.Empty, null);
            }

            var konumJson = JsonFormatter.Default.Format(belge);

            return (belge.Text ?? string.Empty, konumJson);
        }
    }
}