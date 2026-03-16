using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ss.Controllers
{
    [Authorize(Roles = "Admin")] // Chỉ Admin mới được vào
    public class AdminController : Controller
    {
                  // 1. Trang Dashboard chính
            public IActionResult Index()
            {
                ViewBag.TotalUsers = 150;
                ViewBag.TotalDocs = 450;
                ViewBag.TotalDownloads = 1200;
                ViewBag.TotalUploads = 450;
                return View();
            }

            // 2. Quản lý người dùng
            public IActionResult ManageUsers() => View();

            // 3. Xem hồ sơ chi tiết người dùng
            public IActionResult UserProfile(int id) => View();

            // 4. Quản lý tài liệu
            public IActionResult ManageDocuments() => View();
    }
}
