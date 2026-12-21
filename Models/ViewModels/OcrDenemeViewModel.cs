using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Lab3_proje.Models.ViewModels
{
    public class OcrDenemeViewModel
    {
        [Required(ErrorMessage = "Lütfen bir PDF veya görsel seçin.")]
        public IFormFile? Dosya { get; set; }

        public bool ElYazisiModu { get; set; }
        public bool SadeceVision { get; set; }

        [BindNever]
        public bool DocumentAiHazir { get; set; }

        [BindNever]
        public string? OkumaYontemi { get; set; }

        public string? OkunanMetin { get; set; }

        public bool IslemTamamlandi { get; set; }
    }
}
