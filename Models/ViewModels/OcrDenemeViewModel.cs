using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Lab3_proje.Models.ViewModels
{
    public class OcrDenemeViewModel
    {
        [Required(ErrorMessage = "Lütfen bir görsel seçin.")]
        public IFormFile? Dosya { get; set; }

        public string? OkunanMetin { get; set; }

        public bool IslemTamamlandi { get; set; }
    }
}