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

        // Thêm vào trong CategoriesController.cs
        public IActionResult Details(int id)
        {
            // Tìm danh mục để lấy tên hiển thị
            var category = _context.Categories.Find(id);
            if (category == null) return NotFound();

            // Lọc các tài liệu có CategoryId tương ứng
            // Lưu ý: Đảm bảo trong bảng Documents của bạn có cột CategoryId
            var documents = _context.Documents
                .Where(d => d.CategoryId == id)
                .ToList();

            ViewBag.CategoryName = category.CategoryName;
            return View(documents);
        }
    }
}
