using Google.Cloud.Vision.V1;
using Google.Api.Gax.Grpc.Rest;

namespace Lab3_proje.Services.Ocr
{
    public class GoogleOcrServisi
    {
        public async Task<string> MetniOkuAsync(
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

            return sonuc.FullTextAnnotation?.Text ?? string.Empty;
        }
    }
}