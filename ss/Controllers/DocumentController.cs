using Microsoft.AspNetCore.Authorization; // Thêm thư viện này
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ss.Models;

namespace ss.Controllers
{
    [Authorize] // Bước 5: Thêm dòng này để bảo vệ toàn bộ DocumentController

    public class DocumentController : Controller
    {
        private readonly StorageShareContext _context;

        // File upload policy
        private static readonly string[] _permittedExtensions = new[] { ".pdf", ".doc", ".docx", ".zip", ".ppt", ".pptx", ".txt" };
        private const long _fileSizeLimit = 50 * 1024 * 1024; // 50 MB

        // 1. CẦN THIẾT: Khởi tạo Constructor để kết nối database
        public DocumentController(StorageShareContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Upload()
        {
            // Kiểm tra xác nhận email
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (userIdClaim == null) return RedirectToAction("Login", "Account");
            var userId = int.Parse(userIdClaim);
            var user = _context.Users.Find(userId);
            if (user == null) return RedirectToAction("Login", "Account");
            // Note: email confirmation check removed so authenticated users may upload immediately

            // Lấy danh sách chuyên ngành từ CSDL
            var categories = _context.Categories.ToList();
            ViewBag.Categories = categories;
            return View();
        }

        //UPLOAD: Upload tài liệu
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload(Document doc, IFormFile FileTaiLieu)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (userIdClaim == null) return RedirectToAction("Login", "Account");

            doc.UserId = int.Parse(userIdClaim);

            // Kiểm tra email đã xác nhận
            var user = _context.Users.Find(doc.UserId);
            if (user == null) return RedirectToAction("Login", "Account");
            // Note: email confirmation check removed so authenticated users may upload immediately

            if (FileTaiLieu != null && FileTaiLieu.Length > 0)
            {
                // Validate file size
                if (FileTaiLieu.Length > _fileSizeLimit)
                {
                    ViewBag.Error = $"Kích thước file quá lớn. Tối đa: {_fileSizeLimit / (1024 * 1024)} MB.";
                    ViewBag.Categories = _context.Categories.ToList();
                    return View(doc);
                }

                // Validate extension
                var ext = Path.GetExtension(FileTaiLieu.FileName).ToLowerInvariant();
                if (string.IsNullOrEmpty(ext) || !_permittedExtensions.Contains(ext))
                {
                    ViewBag.Error = "Loại file không được hỗ trợ. Vui lòng upload PDF, DOCX, ZIP, PPT, TXT.";
                    ViewBag.Categories = _context.Categories.ToList();
                    return View(doc);
                }

                string uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploadDir)) Directory.CreateDirectory(uploadDir);

                string safeFileName = Path.GetFileName(FileTaiLieu.FileName);
                string fileNameToSave = Guid.NewGuid().ToString() + "_" + safeFileName;
                string filePath = Path.Combine(uploadDir, fileNameToSave);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await FileTaiLieu.CopyToAsync(stream);
                }
                doc.FilePath = fileNameToSave;
            }

            if (doc.DocumentId == 0)
            {
                _context.Documents.Add(doc);
            }
            else
            {
                _context.Documents.Update(doc);
            }

            await _context.SaveChangesAsync();
            //return RedirectToAction("MyDocuments");
            if (User.IsInRole("Admin"))
            {
                return RedirectToAction("ManageDocuments", "Admin");
            }
            else
            {
                return RedirectToAction("MyDocuments", "Document");
            }
        }


        //MYDOCUMENTS: Tài liệu của tôi
        public IActionResult MyDocuments()
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (userIdStr == null) return RedirectToAction("Login", "Account");

            var userId = int.Parse(userIdStr);
            var myDocs = _context.Documents
                .Include(d => d.Category)
                .Where(d => d.UserId == userId)
                .ToList();

            // Nếu email chưa xác nhận, chuyển hướng tới thông báo
            // Email confirmation check removed so authenticated users can view their documents

            // Lấy danh sách các bản ghi download của user kèm theo thông tin Document
            var myDownloads = _context.Downloads
                .Include(dl => dl.Document)
                .Where(dl => dl.UserId == userId)
                .ToList();

            ViewBag.MyDownloads = myDownloads;
            return View(myDocs);
        }

        // SEARCH for documents (user-facing)
        public IActionResult Search(string q)
        {
            var query = q?.Trim();
            var docsQuery = _context.Documents.Include(d => d.Category).Include(d => d.User).AsQueryable();

            if (!string.IsNullOrEmpty(query))
            {
                var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                docsQuery = docsQuery.Where(d => terms.Any(t => d.Title.Contains(t) || (d.Description ?? string.Empty).Contains(t) || (d.Category != null && d.Category.CategoryName.Contains(t))));
            }

            var docs = docsQuery.ToList();

            // suggestions: top words from matched docs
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
            ViewBag.ResultCount = docs.Count;
            return View("SearchResults", docs);
        }
        // Chức năng Sửa: Truyền dữ liệu cũ quay lại trang Upload
        public IActionResult Edit(int id)
        {
            var document = _context.Documents.Find(id);
            if (document == null) return NotFound();
            return View("Upload", document);
        }
        // Chức năng Xóa
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Delete(int id) // Thêm async và Task
        {
            var document = await _context.Documents.FindAsync(id); // Thêm await
            if (document != null)
            {
                _context.Documents.Remove(document);
                await _context.SaveChangesAsync(); // Bây giờ code sẽ chạy đúng
            }
            //return RedirectToAction("MyDocuments");
            if (User.IsInRole("Admin"))
                return RedirectToAction("ManageDocuments", "Admin");

            return RedirectToAction("MyDocuments");
        }

        //chức nang xóa lịch sử download
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> DeleteHistory(int id)
        {
            var download = await _context.Downloads.FindAsync(id);
            if (download != null)
            {
                _context.Downloads.Remove(download);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction("MyDocuments");
        }
    }

}
