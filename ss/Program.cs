using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using ss.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
// Thêm dịch vụ lưu bộ nhớ tạm (Cần thiết cho Session)
builder.Services.AddDistributedMemoryCache();
// Đăng ký chuỗi kết nối
builder.Services.AddDbContext<StorageShareContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Đăng ký dịch vụ Session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // Session hết hạn sau 30 phút
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

//Chuyển hướng trang chủ về Home/Index
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login"; // Tự chuyển hướng về đây nếu chưa đăng nhập
    });
// Đăng ký dịch vụ authorization (khuyến nghị)
builder.Services.AddAuthorization();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}


app.UseHttpsRedirection();

// Serve wwwroot static files
app.UseStaticFiles();

app.UseRouting();

// Session should be enabled before authentication if your app relies on session during sign-in
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

// Map controller routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Seed roles and admin user (safe for development/demo)
using (var scope = app.Services.CreateScope())
{
    try
    {
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<StorageShareContext>();
        // Ensure database is available
        context.Database.EnsureCreated();

        // Create roles if missing
        var adminRole = context.Roles.FirstOrDefault(r => r.RoleName == "Admin");
        if (adminRole == null)
        {
            adminRole = new Role { RoleName = "Admin" };
            context.Roles.Add(adminRole);
            context.SaveChanges();
        }
        var userRole = context.Roles.FirstOrDefault(r => r.RoleName == "User");
        if (userRole == null)
        {
            userRole = new Role { RoleName = "User" };
            context.Roles.Add(userRole);
            context.SaveChanges();
        }

        // Ensure an admin account exists
        var adminUser = context.Users.FirstOrDefault(u => u.Username == "Admin" || u.Email == "admin@example.com");
        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<User>();
        if (adminUser == null)
        {
            adminUser = new User
            {
                Username = "Admin",
                Email = "admin@example.com",
                CreatedAt = DateTime.UtcNow,
                IsLocked = false,
                EmailConfirmed = true,
                RoleId = adminRole.RoleId
            };
            // default password: Admin@123 (you should change it)
            adminUser.Password = hasher.HashPassword(adminUser, "Admin@123");
            context.Users.Add(adminUser);
            context.SaveChanges();
        }
        else
        {
            // Ensure role is Admin
            if (adminUser.RoleId != adminRole.RoleId)
            {
                adminUser.RoleId = adminRole.RoleId;
            }
            // If stored password appears plain equal to default, migrate to hash
            var verify = Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed;
            try { verify = hasher.VerifyHashedPassword(adminUser, adminUser.Password ?? string.Empty, "Admin@123"); } catch { verify = Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed; }
            if (verify == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed && (adminUser.Password ?? string.Empty) == "Admin@123")
            {
                adminUser.Password = hasher.HashPassword(adminUser, "Admin@123");
            }
            context.SaveChanges();
        }
    }
    catch
    {
        // ignore seeding errors in demo
    }
}

app.Run();
