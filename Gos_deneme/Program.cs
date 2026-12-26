
using Gos_deneme.Data;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
// AppSettings'den şifreleme anahtarını oku
var encryptionKey = builder.Configuration["AppSettings:EncryptionKey"];

// SifrelemeHelper'ı "Singleton" olarak kaydet.
// Bu, tüm uygulama boyunca aynı anahtarla tek bir şifreleme nesnesi kullanılmasını sağlar.
builder.Services.AddSingleton(new SifrelemeHelper(encryptionKey));

// ? Veritabanı bağlantısı
builder.Services.AddDbContext<MyDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

//Şifre Hash'leme için gerekli olan servisleri ekle
builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();


// ? MVC ve Session servislerini ekle
builder.Services.AddControllersWithViews();
builder.Services.AddSession(options =>
{
    // Oturum çerezi JavaScript'ten okunamaz, yalnızca HTTPS üzerinden gönderilir
    // ve başka sitelerden gelen isteklere eklenmez.
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});



//Email servisi
builder.Services.AddScoped<EmailService>();

// Sistemde bekleyen paranın aktarımı / iadesi / dondurulması
builder.Services.AddScoped<EscrowService>();


//PDF
builder.Services.AddScoped<PdfService>();
QuestPDF.Settings.License = LicenseType.Community;



var app = builder.Build();

// ? Hata yönetimi ve güvenlik
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}


app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Rol kontrolü session'ı okuduğu için session, yetkilendirmeden önce eklenmelidir.
app.UseSession();

app.UseAuthorization();

// ? Default route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
