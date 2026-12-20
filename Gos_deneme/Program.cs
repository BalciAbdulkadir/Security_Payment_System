
using Gos_deneme.Data;
using Gos_deneme.Helpers;
using Gos_deneme.Models;
using Gos_deneme.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
// SifrelemeHelper'ı "Singleton" olarak kaydet.
// Bu, tüm uygulama boyunca aynı anahtarla tek bir şifreleme nesnesi kullanılmasını sağlar.
// Anahtar yapılandırmadan (user-secrets / ortam değişkeni) okunur; nesne ilk ihtiyaçta oluşturulur
// ki "dotnet ef" gibi tasarım zamanı araçları anahtar olmadan da çalışabilsin.
builder.Services.AddSingleton(sp =>
    new SifrelemeHelper(sp.GetRequiredService<IConfiguration>()["AppSettings:EncryptionKey"]!));

// ? Veritabanı bağlantısı
builder.Services.AddDbContext<MyDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

//Şifre Hash'leme için gerekli olan servisleri ekle
builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();


// Kimlik doğrulama: giriş yapan kullanıcıya imzalı ve şifreli bir kimlik çerezi verilir;
// rol bilgisi bu çerezdeki claim'lerden okunur ve [Authorize(Roles = ...)] ile kontrol edilir.
// (Eskiden rol session'da düz bir string olarak tutuluyordu ve hiçbir yerde kontrol edilmiyordu.)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/GirisYap";
        options.Cookie.Name = "GOS.Kimlik";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        // Giriş yapmış ama yetkisi olmayan kullanıcı (ör. müşteri → admin paneli) 403 alır.
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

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



// Kaba kuvvet denemelerine karşı hız sınırı: giriş, kayıt, şifre sıfırlama ve doğrulama kodu
// gibi hassas POST'lar aynı IP'den dakikada en fazla 10 kez kabul edilir.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(HizSiniri.Hassas, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue("RateLimit:PermitLimit", 10),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Çok fazla deneme yaptınız. Lütfen bir dakika sonra tekrar deneyin.", token);
    };
});

//Email servisi
builder.Services.AddScoped<EmailService>();

// Sistemde bekleyen paranın aktarımı / iadesi / dondurulması
builder.Services.AddScoped<EscrowService>();


//PDF
builder.Services.AddScoped<PdfService>();
QuestPDF.Settings.License = LicenseType.Community;



var app = builder.Build();

// Anahtar eksik/hatalıysa uygulama ilk ödemede değil, açılışta hata versin.
app.Services.GetRequiredService<SifrelemeHelper>();

// ? Hata yönetimi ve güvenlik
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}


app.UseHttpsRedirection();

// Temel güvenlik başlıkları: MIME sniffing, clickjacking (iframe içine alma) ve referer sızıntısına karşı.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] = "frame-ancestors 'none'; object-src 'none'; base-uri 'self'";
    await next();
});
app.UseStaticFiles();

app.UseRouting();

// Session artık sadece kısa ömürlü akış bilgisi (şifre sıfırlama / ödeme doğrulama kodu) için kullanılıyor.
app.UseSession();

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// ? Default route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Hız sınırı politika adları (controller'larda [EnableRateLimiting] ile kullanılır).
public static class HizSiniri
{
    public const string Hassas = "hassas";
}

// Entegrasyon testlerinin (WebApplicationFactory) Program sınıfına erişebilmesi için.
public partial class Program { }
