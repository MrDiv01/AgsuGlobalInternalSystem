using Microsoft.AspNetCore.Mvc;

namespace AgsuGlobalInternalSystem.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();
}
