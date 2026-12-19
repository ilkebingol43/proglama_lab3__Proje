using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Lab3_proje.Models.Entities
{
    public class StajBasvuru
    {
        public int Id { get; set; }
        public int OgrenciId { get; set; }
        [ForeignKey("OgrenciId")]
        public virtual Ogrenci? Ogrenci { get; set; }

        [Required]
        public string DosyaAdi { get; set; } = string.Empty;
        [Required]
        public string DosyaYolu { get; set; } = string.Empty;
        public string? DosyaUzantisi { get; set; }
        public DateTime YuklemeTarihi { get; set; } = DateTime.Now;
        public string Statu { get; set; } = "Yuklendi";
        public string? raporMesajı { get; set; }
        public string? OcrMetni { get; set; }

        // null: Bu başvuruda OCR çalıştırılmadı.
        public string? OcrDurumu { get; set; }

        public string? OcrHataMesaji { get; set; }
        public DateTime? OcrIslemTarihi { get; set; }


        public DateTime StajBaslangicTarihi { get; set; }

        public DateTime StajBitisTarihi { get; set; }

        public string SecilenHaftalikGunler { get; set; } = string.Empty;
        public int HesaplanmısStajGunSayısı { get; set; } = 0;
        public bool DuzenlenebilirMi => Statu != "Tamamlandi";

        // Ek-17 ve Kurum / Dönem Bilgileri
        public string KurumAdi { get; set; } = string.Empty;
        public string? KurumAdresi { get; set; }
        public bool? YurtdisiStajMi { get; set; }
        public int? DevamEtmedigiGunSayisi { get; set; }
        public string OgretimYili { get; set; } = string.Empty;
        public string Yariyil { get; set; } = string.Empty;
        public int MuhendisSayisi { get; set; } = 1;
        public string? MuhendisMezuniyetBolumu { get; set; }
        // Google Form Otomatik Doldurma Alanları (Bölüm 4.6)
        public string? GoogleFormUrl { get; set; }
        public bool GoogleFormGonderildiMi { get; set; } = false;
        public DateTime? GoogleFormGonderimTarihi { get; set; }
        public string? GoogleFormHataMesaji { get; set; }
        
        public string? OcrSonucJson { get; set; }
        // null: Yönetici henüz incelemedi.
        // true: Yönetici belgede gördü.
        // false: Yönetici belgeyi inceledi, bulamadı.
        public bool? IsverenImzasiVarMi { get; set; }
        public bool? IsyeriKasesiVarMi { get; set; }
        public bool? OgrenciImzasiVarMi { get; set; }
        public bool? DanismanImzasiVarMi { get; set; }
        public DateTime? OnayIncelemeTarihi { get; set; }
    }
}
