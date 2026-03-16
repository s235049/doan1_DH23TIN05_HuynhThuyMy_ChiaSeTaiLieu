using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ss.Models;

namespace ss.Controllers
{
    public class CategoriesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        private readonly StorageShareContext _context;

        public CategoriesController(StorageShareContext context)
        {
            _context = context;
        }

        public IActionResult Categories()
        {
            // Truy vấn dữ liệu từ bảng Categories trong CSDL
            var categories = _context.Categories.ToList();
            return View(categories);
        }
    }
}
