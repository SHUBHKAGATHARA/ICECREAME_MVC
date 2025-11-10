using IceCreame_MVC.Services;

var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Services.AddLogging();

// MVC with Views
builder.Services.AddControllersWithViews();

// HttpClient setup (SSL ignore for dev)
builder.Services.AddHttpClient("IgnoreSSL", client =>
{
    client.BaseAddress = new Uri("https://localhost:7106/api/");
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    return new HttpClientHandler
    {
        ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
    };
});

// IHttpContextAccessor
builder.Services.AddHttpContextAccessor();

// AuthService
builder.Services.AddScoped<AuthService>();

// Session for JWT
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Add Authentication Services
builder.Services.AddAuthentication("CookieAuth")  // Example: Using cookie scheme
    .AddCookie("CookieAuth", options =>
    {
        options.LoginPath = "/Login/Login";
        options.Cookie.Name = "IceCreamAuthCookie";
    });

var app = builder.Build();

// Middleware pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Important order
app.UseSession();             // Session before auth
app.UseAuthentication();      // Add Authentication middleware
app.UseAuthorization();       // Then Authorization

// Default route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Login}/{id?}");

app.Run();
