using Microsoft.AspNetCore.Mvc;
using ss.Models;
using Microsoft.EntityFrameworkCore;

namespace ss.Controllers
{
    public class DetailController : Controller
    {
        private readonly StorageShareContext _context;

        // Constructor để lấy DbContext từ hệ thống
        public DetailController(StorageShareContext context)
        {
            _context = context;
        }
        public IActionResult Index()
        {
            return View();
        }

              // Action xem chi tiết tài liệu thật từ CSDL
            public async Task<IActionResult> Detail(int? id)
            {
                if (id == null)
                {
                    return NotFound();
                }

                // Tìm tài liệu trong bảng TaiLieu (hoặc Documents) theo Id
                var taiLieu = await _context.Documents
                    .FirstOrDefaultAsync(m => m.DocumentId == id);

                if (taiLieu == null)
                {
                    return NotFound();
                }

                // Trả về View cùng với dữ liệu thật
                return View(taiLieu);
            }
        }
    }