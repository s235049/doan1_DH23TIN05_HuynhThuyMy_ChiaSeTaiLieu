using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ss.Models;

namespace ss.Controllers
{
    [Authorize(Roles = "Admin")] // Chỉ Admin mới được vào
    public class AdminController : Controller
    {
        private readonly StorageShareContext _context;
        public AdminController(StorageShareContext context)
        {
            _context = context;
        }

        // 1. Trang Dashboard chính
        public IActionResult Index()
        {
            /*var totalUsers = _context.Users.Count();
            var totalDocs = _context.Documents.Count();
            var totalDownloads = _context.Downloads.Count();
            var totalUploads = totalDocs; // simple metric

            ViewBag.TotalUsers = totalUsers;
            ViewBag.TotalDocs = totalDocs;
            ViewBag.TotalDownloads = totalDownloads;
            ViewBag.TotalUploads = totalUploads;
            */

             // Dashboard view file is named "Dashboad.cshtml" in Views/Admin
            // return the specific view to avoid "Index not found" error
            return View();
        }

        // 2. Quản lý người dùng
        public IActionResult ManageUsers()
        {
            var users = _context.Users.ToList();
            return View(users);
        }

        [HttpPost]
        public IActionResult DeleteUser(int id)
        {
            var user = _context.Users.Find(id);
            if (user != null)
            {
                // Remove related data if necessary (documents/downloads) - simple remove user only
                _context.Users.Remove(user);
                _context.SaveChanges();
            }
            return RedirectToAction("ManageUsers");
        }

        // 3. Xem hồ sơ chi tiết người dùng
        public IActionResult UserProfile(int id)
        {
            var user = _context.Users
                .Include(u => u.Documents)
                .Include(u => u.Downloads)
                .FirstOrDefault(u => u.UserId == id);
            if (user == null) return NotFound();
            return View(user);
        }

        // Sửa người dùng (GET)
        public IActionResult EditUser(int id)
        {
            var user = _context.Users.Find(id);
            if (user == null) return NotFound();
            return View(user);
        }

        // Sửa người dùng (POST)
        [HttpPost]
        public IActionResult EditUser(Models.User user)
        {
            if (user == null) return BadRequest();
            var existing = _context.Users.Find(user.UserId);
            if (existing == null) return NotFound();

            existing.Username = user.Username;
            existing.Email = user.Email;
            existing.EmailConfirmed = user.EmailConfirmed;
            existing.IsLocked = user.IsLocked;
            // Note: do not update password here

            _context.Users.Update(existing);
            _context.SaveChanges();
            return RedirectToAction("ManageUsers");
        }

        // 4. Quản lý tài liệu
        public IActionResult ManageDocuments(string q)
        {
            var query = q?.Trim();
            var docsQuery = _context.Documents.Include(d => d.User).Include(d => d.Category).AsQueryable();

            if (!string.IsNullOrEmpty(query))
            {
                var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                docsQuery = docsQuery.Where(d => terms.Any(t => d.Title.Contains(t) || (d.Description ?? string.Empty).Contains(t) || (d.Category != null && d.Category.CategoryName.Contains(t))));
            }

            var docs = docsQuery.ToList();

            // Generate simple suggestions from matched docs
            var suggestions = new List<string>();
            if (!string.IsNullOrEmpty(query) && docs.Any())
            {
                var text = string.Join(' ', docs.Select(d => (d.Title ?? "") + " " + (d.Description ?? "")));
                var words = text.Split(new[] { ' ', '\r', '\n', '\t', ',', '.', ';', ':', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(w => w.Trim().ToLowerInvariant())
                    .Where(w => w.Length > 2 && !new[] { "the", "and", "for", "with", "that", "this", "from", "your", "have", "been", "will", "are" }.Contains(w))
                    .GroupBy(w => w)
                    .OrderByDescending(g => g.Count())
                    .Take(5)
                    .Select(g => g.Key)
                    .ToList();

                suggestions.AddRange(words);
            }

            ViewBag.SearchQuery = query ?? string.Empty;
            ViewBag.Suggestions = suggestions;
            return View(docs);
        }

        // 5. Quản lý danh mục (Categories)
        public IActionResult ManageCategories()
        {
            var cats = _context.Categories.ToList();
            return View(cats);
        }

        public IActionResult CreateCategory()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateCategory(Categories category)
        {
            if (category == null || string.IsNullOrWhiteSpace(category.CategoryName))
            {
                ViewBag.Error = "Tên danh mục không được để trống.";
                return View(category);
            }

            try
            {
                _context.Categories.Add(category);
                _context.SaveChanges();
                TempData["Success"] = "Danh mục đã được tạo.";
                return RedirectToAction("ManageCategories");
            }
            catch (Exception ex)
            {
                // Log exception if you have logging; surface message for development
                ViewBag.Error = "Lỗi khi lưu danh mục: " + ex.Message;
                return View(category);
            }
        }

        public IActionResult EditCategory(int id)
        {
            var cat = _context.Categories.Find(id);
            if (cat == null) return NotFound();
            return View(cat);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditCategory(Categories category)
        {
            if (category == null || string.IsNullOrWhiteSpace(category.CategoryName))
            {
                ViewBag.Error = "Tên danh mục không được để trống.";
                return View(category);
            }

            try
            {
                _context.Categories.Update(category);
                _context.SaveChanges();
                TempData["Success"] = "Danh mục đã được cập nhật.";
                return RedirectToAction("ManageCategories");
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi cập nhật danh mục: " + ex.Message;
                return View(category);
            }
        }

        [HttpPost]
        public IActionResult DeleteCategory(int id)
        {
            var cat = _context.Categories.Find(id);
            if (cat == null) return RedirectToAction("ManageCategories");

            // Nếu còn tài liệu thuộc danh mục này, thay vì ngăn xóa, bỏ liên kết danh mục
            var docs = _context.Documents.Where(d => d.CategoryId == id).ToList();
            if (docs.Any())
            {
                foreach (var d in docs)
                {
                    d.CategoryId = null; // disassociate documents from this category
                }
                _context.SaveChanges();
                TempData["Success"] = "Các tài liệu liên quan đã bị bỏ liên kết danh mục. Tiếp tục xóa danh mục.";
            }

            _context.Categories.Remove(cat);
            _context.SaveChanges();
            return RedirectToAction("ManageCategories");
        }
    }
}
