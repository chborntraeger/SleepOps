var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SleepOps.Services.SleepOpsOptions>(
    builder.Configuration.GetSection("SleepOps"));
builder.Services.Configure<SleepOps.Services.AdminUserOptions>(
    builder.Configuration.GetSection("DefaultAdmin"));
builder.Services.Configure<SleepOps.Services.MailOptions>(
    builder.Configuration.GetSection("Mail"));
builder.Services.AddRazorPages();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".SleepOps.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.AddSingleton<SleepOps.Services.PasswordHasher>();
builder.Services.AddSingleton<SleepOps.Services.BookingRepository>();
builder.Services.AddSingleton<SleepOps.Services.UserRepository>();
builder.Services.AddSingleton<SleepOps.Services.UserMailer>();

var app = builder.Build();

await app.Services.GetRequiredService<SleepOps.Services.BookingRepository>().InitializeAsync();
await app.Services.GetRequiredService<SleepOps.Services.UserRepository>().InitializeAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseRouting();

app.UseSession();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();
