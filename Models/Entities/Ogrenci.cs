using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Lab3_proje.Models.Entities
{
    // NYP Kalıtım (Inheritance): Ogrenci, soyut User sınıfından türer ve ayrı Ogrenciler tablosunda tutulur
    public class Ogrenci : User
    {
        public Ogrenci()
        {
            Role = "ROLE_STUDENT";
        }

        public DateTime DogumTarihi { get; set; }

        public string TelefonNumarası { get; set; } = string.Empty;
        public string OkuduguBolum { get; set; } = string.Empty;

        [StringLength(11)]
        public string TCKimlik { get; set; } = string.Empty;

        public string BelgeTeslimYili { get; set; } = "2025-2026";
        public string IkametgahAdresi { get; set; } = string.Empty;

        public string SaglikYardimStatüsü { get; set; } = string.Empty;

        public string Uyruk { get; set; } = "TC";
        public string OgrenciNo { get; set; } = string.Empty;
        public int OncekiStajGünSayisi { get; set; } = 0;

        public virtual ICollection<StajBasvuru> StajBasvurulari { get; set; } = new List<StajBasvuru>();
    }
}
