using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ss.Models;

namespace ss.Controllers
{
    public class DownloadController : Controller
    {
        private readonly StorageShareContext _context;

        // Constructor để lấy DbContext từ hệ thống
        public DownloadController(StorageShareContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }
        public IActionResult Download(int id)
        {
            var doc = _context.Documents.Find(id);
            if (doc == null || string.IsNullOrEmpty(doc.FilePath))
            {
                return NotFound();
            }

            // Đường dẫn tuyệt đối đến file trên server
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", doc.FilePath);

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound("File không tồn tại trên hệ thống.");
            }

            // Lưu log lượt tải (nếu cần)
            var userId = int.Parse(User.FindFirst("UserId")?.Value ?? "0");
            if (userId > 0)
            {
                var downloadLog = new Download { DocumentId = id, UserId = userId, DownloadDate = DateTime.Now };
                _context.Downloads.Add(downloadLog);
                _context.SaveChanges();
            }

            // Trả file về trình duyệt
            var contentType = "application/octet-stream"; // Hoặc xác định theo đuôi file
            return PhysicalFile(filePath, contentType, doc.FilePath);
        }
    }
}
