using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Stocko.Controllers;

// Page d'accueil : elle aiguille selon le rôle.
// Admin -> tableau de bord ; User et visiteur -> catalogue.
[AllowAnonymous]
public class AccueilController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole("Admin"))
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return RedirectToAction("Index", "Catalogue");
    }
}
