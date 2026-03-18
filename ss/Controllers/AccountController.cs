using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ss.Models;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using System.Text;
using System.Net.Mail;
using System.Net;
using System.IO;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace ss.Controllers
{
    public class AccountController : Controller
    {
        private readonly StorageShareContext _context;
        private readonly IConfiguration _configuration;

        public AccountController(StorageShareContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // (Token hashing removed per user request) 
        public IActionResult Index()
        {
            return View();
        }

        // Email not confirmed notice
        public IActionResult EmailNotConfirmed()
        {
            return View();
        }

        public IActionResult Profile()
        {
            // Nếu chưa đăng nhập thì chuyển về trang Login
            if (!User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Login");
            }

            // Lấy UserId từ claim
            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (!int.TryParse(userIdClaim, out var userId))
            {
                // Không lấy được user id -> trả về view với giá trị mặc định
                ViewBag.UploadedCount = 0;
                ViewBag.DownloadedCount = 0;
                return View();
            }

            // Lấy số lượng tài liệu đã đăng và đã tải từ CSDL
            var uploadedCount = _context.Documents.Count(d => d.UserId == userId);
            var downloadedCount = _context.Downloads.Count(d => d.UserId == userId);

            ViewBag.UploadedCount = uploadedCount;
            ViewBag.DownloadedCount = downloadedCount;

            // Có thể truyền thêm danh sách tài liệu nếu cần
            return View();
        }
            // ================= ĐĂNG NHẬP (LOGIN) =================

            public IActionResult Login() => View();

            [HttpPost]
            public async Task<IActionResult> Login(string email, string password)
            {
                // 1. Lấy dữ liệu từ CSDL, Include bảng Role để biết quyền
                // Hỗ trợ đăng nhập bằng Username hoặc Email
                var user = _context.Users
                    .Include(u => u.Role)
                    .FirstOrDefault(u => u.Username == email || u.Email == email);

                if (user != null)
                {
                    var hasher = new PasswordHasher<User>();

                    // Verify hashed password. Support migrate-on-login if stored plain-text.
                    var verify = PasswordVerificationResult.Failed;
                    try
                    {
                        verify = hasher.VerifyHashedPassword(user, user.Password ?? string.Empty, password);
                    }
                    catch
                    {
                        // If stored password is plain or malformed, VerifyHashedPassword may throw; keep as Failed
                        verify = PasswordVerificationResult.Failed;
                    }

                    if (verify == PasswordVerificationResult.Success || verify == PasswordVerificationResult.SuccessRehashNeeded)
                    {
                        // If rehash suggested, update stored hash
                        if (verify == PasswordVerificationResult.SuccessRehashNeeded)
                        {
                            user.Password = hasher.HashPassword(user, password);
                            _context.SaveChanges();
                        }

                        string roleName = user.Role?.RoleName ?? "User";
                        var claims = new List<Claim>
                        {
                            new Claim(ClaimTypes.Name, user.Username),
                            new Claim(ClaimTypes.Role, roleName),
                            new Claim("UserId", user.UserId.ToString()),
                            new Claim(ClaimTypes.Email, user.Email ?? "")
                        };

                        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                            new ClaimsPrincipal(claimsIdentity));

                        if (roleName == "Admin") return RedirectToAction("ManageUsers", "Admin");
                        return RedirectToAction("Index", "Home");
                    }

                    // Fallback: if stored value equals entered password (legacy plain-text), migrate to hash
                    if ((user.Password ?? string.Empty) == password)
                    {
                        user.Password = hasher.HashPassword(user, password);
                        _context.SaveChanges();

                        string roleName = user.Role?.RoleName ?? "User";
                        var claims = new List<Claim>
                        {
                            new Claim(ClaimTypes.Name, user.Username),
                            new Claim(ClaimTypes.Role, roleName),
                            new Claim("UserId", user.UserId.ToString()),
                            new Claim(ClaimTypes.Email, user.Email ?? "")
                        };
                        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                            new ClaimsPrincipal(claimsIdentity));

                        if (roleName == "Admin") return RedirectToAction("ManageUsers", "Admin");
                        return RedirectToAction("Index", "Home");
                    }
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

            // 1b. Kiểm tra mật khẩu theo chính sách: tối thiểu 8 ký tự, ít nhất 1 chữ hoa, 1 chữ thường, 1 chữ số, 1 ký tự đặc biệt
            var password = user.Password ?? string.Empty;
            var pwdPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$";
            if (!System.Text.RegularExpressions.Regex.IsMatch(password, pwdPattern))
            {
                ViewBag.Error = "Mật khẩu phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.";
                return View(user);
            }

            // 2. Gán các giá trị mặc định bắt buộc
            user.CreatedAt = DateTime.Now;
            user.IsLocked = false;
            var defaultRole = _context.Roles.FirstOrDefault(r => r.RoleName == "User");
            if (defaultRole != null) user.RoleId = defaultRole.RoleId;

            // 3. Lưu vào CSDL (hash mật khẩu trước khi lưu)
            var hasher = new PasswordHasher<User>();
            var plain = user.Password ?? string.Empty;
            user.Password = hasher.HashPassword(user, plain);
            user.EmailConfirmed = false;
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Tạo token xác nhận email
            var bytes = RandomNumberGenerator.GetBytes(32);
            var token = Convert.ToBase64String(bytes);
            var ect = new EmailConfirmationToken
            {
                UserId = user.UserId,
                Token = token,
                ExpiresAt = DateTime.UtcNow.AddDays(2),
                Used = false
            };
            _context.EmailConfirmationTokens.Add(ect);
            await _context.SaveChangesAsync();

            // Gửi email xác nhận
            var encoded = WebUtility.UrlEncode(token);
            var confirmLink = Url.Action("ConfirmEmail", "Account", new { token = encoded }, Request.Scheme);
            var subject = "Xác nhận email đăng ký";
            var body = $"Xin chào {user.Username},<br/><br/>Vui lòng nhấp vào liên kết sau để xác nhận email: <br/><a href=\"{confirmLink}\">Xác nhận email</a><br/><br/>Nếu bạn không đăng ký, bỏ qua email này.";
            try
            {
                await SendEmailAsync(user.Email ?? "", subject, body);
            }
            catch
            {
                // ignore
            }

            return View("RegisterConfirmation");
        }

        // ================= QUÊN MẬT KHẨU =================
        public IActionResult ForgotPassword()
        {
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            // Không tiết lộ thông tin người dùng trong response.
            var user = _context.Users.FirstOrDefault(u => u.Email == email);
            if (user != null)
            {
                // Tạo OTP ngắn (6 chữ số)
                var rng = RandomNumberGenerator.GetInt32(100000, 999999);
                var otp = rng.ToString();

                var prt = new PasswordResetToken
                {
                    UserId = user.UserId,
                    Token = otp,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(15),
                    Used = false
                };
                _context.PasswordResetTokens.Add(prt);
                await _context.SaveChangesAsync();

                // Gửi email OTP
                var subject = "Mã OTP đặt lại mật khẩu";
                var body = $"Xin chào {user.Username},<br/><br/>Mã OTP để đặt lại mật khẩu của bạn là: <strong>{otp}</strong><br/>Mã có hiệu lực trong 15 phút.<br/><br/>Nếu bạn không yêu cầu, hãy bỏ qua email này.";
                try
                {
                    await SendEmailAsync(user.Email ?? "", subject, body);
                }
                catch
                {
                    // Không tiết lộ lỗi gửi email cho người dùng
                }
            }

            // Luôn chuyển sang giao diện nhập OTP + mật khẩu (không tiết lộ trạng thái email)
            return RedirectToAction("ResetPassword", new { email = email });
        }

        // GET: reset form
        public IActionResult ResetPassword(string token, string email)
        {
            // If token provided via link, show token-driven reset
            if (!string.IsNullOrEmpty(token))
            {
                ViewBag.Token = token;
                return View();
            }

            // If email provided (flow after ForgotPassword), show OTP form
            ViewBag.Email = email;
            return View();
        }

        // Verify OTP step (user submits OTP first). If valid, return view showing password fields.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult VerifyOtp(string email, string otp)
        {
            // Do not reveal whether email exists; show generic invalid on failure
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(otp))
            {
                ViewBag.Error = "Mã OTP không hợp lệ hoặc đã hết hạn.";
                ViewBag.Email = email;
                return View("ResetPassword");
            }

            var user = _context.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                ViewBag.Error = "Mã OTP không hợp lệ hoặc đã hết hạn.";
                ViewBag.Email = email;
                return View("ResetPassword");
            }

            var prt = _context.PasswordResetTokens.FirstOrDefault(p => p.UserId == user.UserId && p.Token == otp && !p.Used && p.ExpiresAt > DateTime.UtcNow);
            if (prt == null)
            {
                ViewBag.Error = "Mã OTP không hợp lệ hoặc đã hết hạn.";
                ViewBag.Email = email;
                return View("ResetPassword");
            }

            // OTP valid — show password fields. Do NOT mark token used yet; it will be marked when password is set.
            ViewBag.Email = email;
            ViewBag.OtpVerified = true;
            ViewBag.Otp = otp; // include so view can post it back
            return View("ResetPassword");
        }

        // Resend OTP for given email
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendOtp(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction("ResetPassword");
            }

            var user = _context.Users.FirstOrDefault(u => u.Email == email);
            if (user == null)
            {
                // Do not reveal existence
                TempData["Success"] = "Mã OTP đã được gửi nếu email tồn tại.";
                return RedirectToAction("ResetPassword", new { email = email });
            }

            // Invalidate previous tokens for this user
            var oldTokens = _context.PasswordResetTokens.Where(p => p.UserId == user.UserId && !p.Used).ToList();
            foreach (var t in oldTokens)
            {
                t.Used = true;
            }

            // Generate new OTP
            var rng = RandomNumberGenerator.GetInt32(100000, 999999);
            var otp = rng.ToString();

            var prt = new PasswordResetToken
            {
                UserId = user.UserId,
                Token = otp,
                ExpiresAt = DateTime.UtcNow.AddMinutes(15),
                Used = false
            };
            _context.PasswordResetTokens.Add(prt);
            await _context.SaveChangesAsync();

            var subject = "Mã OTP đặt lại mật khẩu";
            var body = $"Xin chào {user.Username},<br/><br/>Mã OTP để đặt lại mật khẩu của bạn là: <strong>{otp}</strong><br/>Mã có hiệu lực trong 15 phút.<br/><br/>Nếu bạn không yêu cầu, hãy bỏ qua email này.";
            try
            {
                await SendEmailAsync(user.Email ?? "", subject, body);
            }
            catch
            {
                // swallow
            }

            TempData["Success"] = "Mã OTP mới đã được gửi tới email (nếu tồn tại).";
            return RedirectToAction("ResetPassword", new { email = email });
        }

        // CHANGE PASSWORD (for authenticated users)
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (!User.Identity.IsAuthenticated) return RedirectToAction("Login");

            var userIdClaim = User.FindFirst("UserId")?.Value;
            if (!int.TryParse(userIdClaim, out var userId))
            {
                return RedirectToAction("Login");
            }

            var user = _context.Users.Find(userId);
            if (user == null) return RedirectToAction("Login");

            // Kiểm tra mật khẩu hiện tại (hỗ trợ cả hashed và legacy plain-text)
            var hasher = new PasswordHasher<User>();
            var verify = PasswordVerificationResult.Failed;
            try
            {
                verify = hasher.VerifyHashedPassword(user, user.Password ?? string.Empty, currentPassword);
            }
            catch
            {
                verify = PasswordVerificationResult.Failed;
            }

            if (verify != PasswordVerificationResult.Success && verify != PasswordVerificationResult.SuccessRehashNeeded)
            {
                // Fallback legacy plain-text
                if ((user.Password ?? string.Empty) != currentPassword)
                {
                    ViewBag.Error = "Mật khẩu hiện tại không đúng.";
                    return View();
                }
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Mật khẩu mới và xác nhận mật khẩu không khớp.";
                return View();
            }

            // Kiểm tra chính sách mật khẩu giống khi đăng ký
            var pwdPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$";
            if (!System.Text.RegularExpressions.Regex.IsMatch(newPassword ?? string.Empty, pwdPattern))
            {
                ViewBag.Error = "Mật khẩu phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.";
                return View();
            }

            // Cập nhật mật khẩu (hash trước khi lưu)
            user.Password = hasher.HashPassword(user, newPassword);
            await _context.SaveChangesAsync();

            ViewBag.Success = "Mật khẩu đã được cập nhật.";
            return View();
        }

        // Email confirmation
        public async Task<IActionResult> ConfirmEmail(string token)
        {
            if (string.IsNullOrEmpty(token)) return View("ResetPasswordInvalid");
            var decoded = WebUtility.UrlDecode(token);
            var ect = _context.EmailConfirmationTokens.FirstOrDefault(e => e.Token == decoded && !e.Used && e.ExpiresAt > DateTime.UtcNow);
            if (ect == null) return View("ResetPasswordInvalid");

            var user = _context.Users.Find(ect.UserId);
            if (user == null) return View("ResetPasswordInvalid");

            user.EmailConfirmed = true;
            ect.Used = true;
            await _context.SaveChangesAsync();

            return View("ConfirmEmailConfirmation");
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword(string token, string email, string otp, string password, string confirmPassword)
        {
            // If OTP/email flow
            if (!string.IsNullOrEmpty(email))
            {
                if (password != confirmPassword)
                {
                    ViewBag.Error = "Mật khẩu và xác nhận mật khẩu không khớp.";
                    ViewBag.Email = email;
                    // keep OTP verified state so user can re-enter password without re-submitting OTP
                    ViewBag.OtpVerified = true;
                    ViewBag.Otp = otp;
                    return View("ResetPassword");
                }

                // Kiểm tra chính sách mật khẩu
                var pwdPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$";
                if (!System.Text.RegularExpressions.Regex.IsMatch(password ?? string.Empty, pwdPattern))
                {
                    ViewBag.Error = "Mật khẩu phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.";
                    ViewBag.Email = email;
                    // keep OTP verified state so user can re-enter password without re-submitting OTP
                    ViewBag.OtpVerified = true;
                    ViewBag.Otp = otp;
                    return View("ResetPassword");
                }

                var user = _context.Users.FirstOrDefault(u => u.Email == email);
                if (user == null)
                {
                    // Do not reveal; show generic invalid
                    ViewBag.Error = "Mã OTP không hợp lệ hoặc đã hết hạn.";
                    ViewBag.Email = email;
                    return View();
                }

                var prt = _context.PasswordResetTokens.FirstOrDefault(p => p.UserId == user.UserId && p.Token == otp && !p.Used && p.ExpiresAt > DateTime.UtcNow);
                if (prt == null)
                {
                    ViewBag.Error = "Mã OTP không hợp lệ hoặc đã hết hạn.";
                    ViewBag.Email = email;
                    return View();
                }

                // Update password
                var hasher = new PasswordHasher<User>();
                user.Password = hasher.HashPassword(user, password);
                prt.Used = true;
                await _context.SaveChangesAsync();
                return View("ResetPasswordConfirmation");
            }

            // Else token-based (link) flow
            if (string.IsNullOrEmpty(token)) return View("ResetPasswordInvalid");
            if (password != confirmPassword)
            {
                ViewBag.Error = "Mật khẩu và xác nhận mật khẩu không khớp.";
                ViewBag.Token = token;
                return View();
            }

            // Kiểm tra chính sách mật khẩu
            var pwdPattern2 = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$";
            if (!System.Text.RegularExpressions.Regex.IsMatch(password ?? string.Empty, pwdPattern2))
            {
                ViewBag.Error = "Mật khẩu phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt.";
                ViewBag.Token = token;
                return View();
            }

            var decoded = WebUtility.UrlDecode(token);
            var prt2 = _context.PasswordResetTokens.FirstOrDefault(p => p.Token == decoded && !p.Used && p.ExpiresAt > DateTime.UtcNow);
            if (prt2 == null)
            {
                return View("ResetPasswordInvalid");
            }

            var user2 = _context.Users.Find(prt2.UserId);
            if (user2 == null) return View("ResetPasswordInvalid");

            // Cập nhật mật khẩu (hash trước khi lưu)
            var hasher2 = new PasswordHasher<User>();
            user2.Password = hasher2.HashPassword(user2, password);
            prt2.Used = true;
            await _context.SaveChangesAsync();

            return View("ResetPasswordConfirmation");
        }

        private async Task SendEmailAsync(string toEmail, string subject, string htmlBody)
        {
            // Đọc cấu hình SMTP từ appsettings.json -> "Smtp"
            var smtpSection = _configuration.GetSection("Smtp");
            var host = smtpSection.GetValue<string>("Host");
            var port = smtpSection.GetValue<int?>("Port") ?? 25;
            var enableSsl = smtpSection.GetValue<bool?>("EnableSsl") ?? true;
            var username = smtpSection.GetValue<string>("Username");
            var password = smtpSection.GetValue<string>("Password");
            var from = smtpSection.GetValue<string>("From") ?? username;

            if (string.IsNullOrEmpty(toEmail))
                return;

            // If SMTP host is not configured, save the email to disk (wwwroot/sent_emails) as a fallback for development
            if (string.IsNullOrEmpty(host))
            {
                try
                {
                    var emailDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "sent_emails");
                    if (!Directory.Exists(emailDir)) Directory.CreateDirectory(emailDir);
                    var safeSubject = WebUtility.HtmlEncode(subject ?? "");
                    var fileName = $"email_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid()}.html";
                    var filePath = Path.Combine(emailDir, fileName);
                    var content = $"<h3>To: {WebUtility.HtmlEncode(toEmail)}</h3><h4>Subject: {safeSubject}</h4><hr/>" + htmlBody;
                    await System.IO.File.WriteAllTextAsync(filePath, content);
                }
                catch
                {
                    // ignore file write errors
                }
                return;
            }

            var message = new MailMessage();
            message.From = new MailAddress(from);
            message.To.Add(new MailAddress(toEmail));
            message.Subject = subject;
            message.Body = htmlBody;
            message.IsBodyHtml = true;

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl
            };
            if (!string.IsNullOrEmpty(username))
            {
                client.Credentials = new NetworkCredential(username, password);
            }

            await client.SendMailAsync(message);
        }

        // ================= ĐĂNG XUẤT =================

        public async Task<IActionResult> Logout()
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction("Login");
            }
        }
}
