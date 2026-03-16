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
            return View();
        }

        //UPLOAD: Upload tài liệu
        [HttpPost]
        public async Task<IActionResult> Upload(Document doc, IFormFile FileTaiLieu)
        {
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (userIdClaim == null) return RedirectToAction("Login", "Account");

            doc.UserId = int.Parse(userIdClaim);

            if (FileTaiLieu != null && FileTaiLieu.Length > 0)
            {
                string uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                if (!Directory.Exists(uploadDir)) Directory.CreateDirectory(uploadDir);

                string fileNameToSave = Guid.NewGuid().ToString() + "_" + Path.GetFileName(FileTaiLieu.FileName);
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
            return RedirectToAction("MyDocuments");
        }


        //MYDOCUMENTS: Tài liệu của tôi
        public IActionResult MyDocuments()
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (userIdStr == null) return RedirectToAction("Login", "Account");

            var userId = int.Parse(userIdStr);
            var myDocs = _context.Documents.Where(d => d.UserId == userId).ToList();
            return View(myDocs);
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
            return RedirectToAction("MyDocuments");
        }
    }

}
