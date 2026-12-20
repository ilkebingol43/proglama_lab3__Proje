using System.Security.Claims;
using Lab3_proje.Data;
using Lab3_proje.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lab3_proje.Controllers;

[Authorize(Roles = "ROLE_ADMIN,ROLE_STUDENT")]
public class BelgelerController : Controller
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _environment;

    public BelgelerController(AppDbContext context, IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Ac(int id)
    {
        var basvuru = await _context.StajBasvurulari
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id);

        if (basvuru == null)
        {
            return NotFound();
        }

        if (!User.IsInRole("ROLE_ADMIN"))
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var ogrenciId) ||
                basvuru.OgrenciId != ogrenciId)
            {
                return Forbid();
            }
        }

        var dosyaYolu = BelgeDeposu.KayitliDosyaYolu(_environment.ContentRootPath, basvuru.DosyaYolu);
        if (dosyaYolu == null)
        {
            return NotFound();
        }

        var icerikTuru = Path.GetExtension(dosyaYolu).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream"
        };

        return PhysicalFile(dosyaYolu, icerikTuru, enableRangeProcessing: true);
    }
}
