using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ss.Models;
using System.Security.Claims;

namespace ss.Controllers
{
    public class AccountController : Controller
    {
        private readonly StorageShareContext _context;

        public AccountController(StorageShareContext context)
        {
            _context = context;
        }
        public IActionResult Index()
        {
            return View();
        }
        public IActionResult Profile()
        {
            return View();
        }
            // ================= ĐĂNG NHẬP (LOGIN) =================

            public IActionResult Login() => View();

            [HttpPost]
            public async Task<IActionResult> Login(string username, string password)
            {
                // 1. Lấy dữ liệu từ CSDL, Include bảng Role để biết quyền
                var user = _context.Users
                    .Include(u => u.Role)
                    .FirstOrDefault(u => u.Username == username && u.Password == password);

                if (user != null)
                {
                    // Xác định quyền: Ưu tiên Role từ CSDL, mặc định là User
                    string roleName = user.Role?.RoleName ?? "User";

                    var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim(ClaimTypes.Role, roleName),
                    new Claim("UserId", user.UserId.ToString()),
                    // Sửa lỗi: Dùng Email hoặc Username thay cho FullName vì Model không có FullName
                    new Claim("DisplayEmail", user.Email ?? "")
                };

                    var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(claimsIdentity));

                    // Chuyển hướng: Nếu là Admin thì vào trang quản trị
                    if (roleName == "Admin") return RedirectToAction("Index", "Admin");

                    return RedirectToAction("Index", "Home");
                }

                ViewBag.Error = "Tài khoản hoặc mật khẩu không đúng!";
                return View();
            }

            // ================= ĐĂNG KÝ (REGISTER) =================

            public IActionResult Register() => View();
        [HttpPost]
        public async Task<IActionResult> Register(User user)
        {
            // Bỏ qua kiểm tra ModelState để tránh lỗi do các quan hệ bảng (virtual properties)
            // 1. Kiểm tra tài khoản đã tồn tại chưa
            var existingUser = _context.Users.Any(u => u.Username == user.Username);
            if (existingUser)
            {
                ViewBag.Error = "Tên đăng nhập này đã được sử dụng!";
                return View(user);
            }

            // 2. Gán các giá trị mặc định bắt buộc
            user.CreatedAt = DateTime.Now;
            user.IsLocked = false;
            var defaultRole = _context.Roles.FirstOrDefault(r => r.RoleName == "User");
            if (defaultRole != null) user.RoleId = defaultRole.RoleId;

            // 3. Lưu vào CSDL
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return RedirectToAction("Login");
        }

        // ================= ĐĂNG XUẤT =================

        public async Task<IActionResult> Logout()
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction("Login");
            }
        }
}
