using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador,Customer Services,Ejecutivo Comercial,Gerente comercial")]
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        return View("~/Views/Home/Dashboard.cshtml");
    }

    [HttpGet]
    public IActionResult Asistente()
    {
        return View("~/Views/Asistente/Chat.cshtml");
    }
}
