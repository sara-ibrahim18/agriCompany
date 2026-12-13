using AgriCompany.Web.Data;
using AgriCompany.Web.Models;
using AgriCompany.Web.Repositories;
using AgriCompany.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Database ----------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found. Configure it in appsettings.json.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ---------- Identity (Admin authentication only - no public registration) ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Admin/Account/Login";
    options.LogoutPath = "/Admin/Account/Logout";
    options.AccessDeniedPath = "/Admin/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
    options.Cookie.Name = "AgriCompany.Admin.Auth";
});

// ---------- MVC ----------
builder.Services.AddControllersWithViews();

// Write Arabic text as-is in the HTML (titles, meta descriptions...) instead of &#x...; entities.
// Characters that matter for safety (< > & " ') are still encoded.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

// ---------- Repository / Unit of Work ----------
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// ---------- Application Services ----------
// Images go to Cloudinary when its keys are configured, otherwise to wwwroot/images as before.
builder.Services.AddScoped<FileUploadService>();
var cloudinaryConfig = builder.Configuration.GetSection("Cloudinary");
var cloudName = cloudinaryConfig["CloudName"];
var cloudApiKey = cloudinaryConfig["ApiKey"];
var cloudApiSecret = cloudinaryConfig["ApiSecret"];
if (!string.IsNullOrWhiteSpace(cloudName) && !string.IsNullOrWhiteSpace(cloudApiKey) && !string.IsNullOrWhiteSpace(cloudApiSecret))
{
    var cloudinary = new CloudinaryDotNet.Cloudinary(new CloudinaryDotNet.Account(cloudName, cloudApiKey, cloudApiSecret));
    cloudinary.Api.Secure = true;
    builder.Services.AddSingleton(cloudinary);
    builder.Services.AddScoped<IFileUploadService, CloudinaryUploadService>();
}
else
{
    builder.Services.AddScoped<IFileUploadService>(sp => sp.GetRequiredService<FileUploadService>());
}
builder.Services.AddScoped<ISlugService, SlugService>();
builder.Services.AddScoped<LocalImageMover>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ICompanyInfoService, CompanyInfoService>();
//builder.Services.AddScoped<ITestimonialService, TestimonialService>();
builder.Services.AddScoped<IFaqService, FaqService>();
builder.Services.AddScoped<IContactMessageService, ContactMessageService>();
builder.Services.AddScoped<IWebsiteSettingService, WebsiteSettingService>();
builder.Services.AddScoped<IHomepageService, HomepageService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

var app = builder.Build();

// ---------- Seed database (migrate + seed admin user + starter content) ----------
using (var scope = app.Services.CreateScope())
{
    await SeedData.InitializeAsync(scope.ServiceProvider, app.Configuration);
}

// ---------- Middleware pipeline ----------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/NotFound");

app.UseHttpsRedirection();

// One address for the whole site: www.elbrakah.com/... -> elbrakah.com/... (301), so Google
// doesn't see two copies of every page. Runs before static files so robots.txt/sitemap redirect too.
app.UseRewriter(new RewriteOptions().AddRedirectToNonWwwPermanent());

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Admin area route (must be registered before the default route)
//app.MapControllerRoute(
//    name: "admin",
//    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}",
//    defaults: new { area = "Admin" });

//app.MapControllerRoute(
//    name: "default",
//    pattern: "{controller=Home}/{action=Index}/{id?}");
//app.MapControllerRoute(
//    name: "admin",
//    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}",
//    defaults: new { area = "Admin" });

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
