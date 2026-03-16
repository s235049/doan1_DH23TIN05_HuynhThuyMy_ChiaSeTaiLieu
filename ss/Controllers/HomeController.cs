using Microsoft.AspNetCore.Mvc;
using ss.Models;
using System.Diagnostics;

namespace ss.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

       
    }
}
