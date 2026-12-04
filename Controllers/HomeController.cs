using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MotoMaintenanceTracker.Models;
using System.Diagnostics;

namespace MotoMaintenanceTracker.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [Route("Home/Status/{code:int}")]
        public IActionResult StatusPage(int code)
        {
            if (HttpContext.Features.Get<IStatusCodeReExecuteFeature>() == null)
                return NotFound();

            if (code != StatusCodes.Status404NotFound)
                return StatusCode(code);

            Response.StatusCode = StatusCodes.Status404NotFound;
            ViewData["IsErrorPage"] = true;
            return View("NotFound");
        }

        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            if (HttpContext.Features.Get<IExceptionHandlerFeature>() == null)
                return NotFound();

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            ViewData["IsErrorPage"] = true;
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
