namespace Lab3_proje.Models.Entities
{
    // NYP Kalıtım (Inheritance): Admin, soyut User sınıfından türer ve ayrı Admins tablosunda tutulur
    public class Admin : User
    {
        public Admin()
        {
            Role = "ROLE_ADMIN";
        }
    }
}
