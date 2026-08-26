using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SoloEats.Api.Legal;

namespace SoloEats.Api.Pages.Legal;

public class LegalPageModel : PageModel
{
    public LegalDocument Document { get; private set; } = null!;

    public IActionResult OnGet(string key)
    {
        var doc = LegalDocuments.Get(key.ToLowerInvariant());
        if (doc is null) return NotFound();
        Document = doc;
        return Page();
    }
}
