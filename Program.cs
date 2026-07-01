if (args.Length >= 2 && args[0] == "--healthcheck")
{
    Environment.Exit(await RunHealthCheckAsync(args[1]));
}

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

ValidateProductionConfiguration(builder);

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
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "SleepOps",
    checkedAt = DateTimeOffset.UtcNow
}));
app.MapRazorPages().WithStaticAssets();

app.Run();

static void ValidateProductionConfiguration(WebApplicationBuilder builder)
{
    var adminPassword = builder.Configuration["DefaultAdmin:Password"];
    if (builder.Environment.IsDevelopment())
    {
        return;
    }

    var forbiddenPasswords = new HashSet<string>(StringComparer.Ordinal)
    {
        "",
        "ChangeMe-Admin-2026",
        "SleepOps-Dev-Admin-2026",
        "replace-with-a-long-random-password"
    };

    if (adminPassword is null || forbiddenPasswords.Contains(adminPassword) || adminPassword.Length < 16)
    {
        throw new InvalidOperationException(
            "Set DefaultAdmin__Password to a unique password with at least 16 characters before running SleepOps outside Development.");
    }
}

static async Task<int> RunHealthCheckAsync(string healthUrl)
{
    using var healthClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(4)
    };

    try
    {
        var response = await healthClient.GetAsync(healthUrl);
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch
    {
        return 1;
    }
}
