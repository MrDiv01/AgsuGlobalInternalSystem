using AgsuGlobalInternalSystem.Data;
using AgsuGlobalInternalSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.Configure<MailOptions>(builder.Configuration.GetSection("Mail"));
builder.Services.AddScoped<MailService>();
builder.Services.AddScoped<WarehouseEngine>();
builder.Services.AddHostedService<DebtReminderHostedService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "agsu.auth";
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(24);
        o.SlidingExpiration = false;
        o.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect("/");
            return Task.CompletedTask;
        };
        o.Events.OnRedirectToAccessDenied = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("""
        IF COL_LENGTH('SalaryPayments', 'IsAdvance') IS NULL
            ALTER TABLE SalaryPayments ADD IsAdvance bit NOT NULL CONSTRAINT DF_SalaryPayments_IsAdvance DEFAULT 0;
        IF COL_LENGTH('SalaryAssignments', 'PeriodStart') IS NULL
            ALTER TABLE SalaryAssignments ADD PeriodStart datetime2 NOT NULL CONSTRAINT DF_SalaryAssignments_PeriodStart DEFAULT '19000101';
        IF COL_LENGTH('CustomerDeals', 'Phone') IS NULL
            ALTER TABLE CustomerDeals ADD Phone nvarchar(40) NOT NULL CONSTRAINT DF_CustomerDeals_Phone DEFAULT '';
        IF COL_LENGTH('CustomerDeals', 'Email') IS NULL
            ALTER TABLE CustomerDeals ADD Email nvarchar(180) NOT NULL CONSTRAINT DF_CustomerDeals_Email DEFAULT '';
        IF COL_LENGTH('CustomerDeals', 'Fin') IS NULL
            ALTER TABLE CustomerDeals ADD Fin nvarchar(7) NOT NULL CONSTRAINT DF_CustomerDeals_Fin DEFAULT '';
        IF COL_LENGTH('CustomerDeals', 'Serial') IS NULL
            ALTER TABLE CustomerDeals ADD Serial nvarchar(40) NOT NULL CONSTRAINT DF_CustomerDeals_Serial DEFAULT '';
        IF COL_LENGTH('CustomerDeals', 'IdCardPath') IS NULL
            ALTER TABLE CustomerDeals ADD IdCardPath nvarchar(260) NULL;
        IF COL_LENGTH('StockMoves', 'ProductionOrderId') IS NULL
            ALTER TABLE StockMoves ADD ProductionOrderId int NULL;
        IF COL_LENGTH('WarehouseLoans', 'ProductionOrderId') IS NULL
            ALTER TABLE WarehouseLoans ADD ProductionOrderId int NULL;
        IF COL_LENGTH('ProductionOrders', 'IsCompleted') IS NULL
            ALTER TABLE ProductionOrders ADD IsCompleted bit NOT NULL CONSTRAINT DF_ProductionOrders_IsCompleted DEFAULT 0;
        IF COL_LENGTH('ProductionOrders', 'CompletedAt') IS NULL
            ALTER TABLE ProductionOrders ADD CompletedAt datetime2 NULL;
        IF COL_LENGTH('StockMoves', 'UsedQty') IS NULL
            ALTER TABLE StockMoves ADD UsedQty decimal(18,4) NULL;
        IF OBJECT_ID(N'dbo.PayablePayments', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.PayablePayments (
                Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                FactoryId int NOT NULL,
                PaidAt datetime2 NOT NULL,
                SupplierName nvarchar(180) NOT NULL,
                Category int NOT NULL,
                ProductName nvarchar(180) NOT NULL,
                Qty decimal(18,4) NOT NULL,
                UnitPriceQepik bigint NOT NULL,
                CashQepik bigint NOT NULL,
                BankQepik bigint NOT NULL,
                ReceiptPath nvarchar(260) NULL,
                Note nvarchar(400) NOT NULL
            );
            CREATE INDEX IX_PayablePayments_FactoryId_PaidAt ON dbo.PayablePayments (FactoryId, PaidAt);
        END
        IF OBJECT_ID(N'dbo.BlendSpiritStocks', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.BlendSpiritStocks (
                Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                FactoryId int NOT NULL,
                Liter decimal(18,4) NOT NULL,
                Ton decimal(18,4) NOT NULL,
                PriceQepik bigint NULL,
                ScaleMaxTon decimal(18,4) NOT NULL
            );
            CREATE UNIQUE INDEX IX_BlendSpiritStocks_FactoryId ON dbo.BlendSpiritStocks (FactoryId);
        END
        IF OBJECT_ID(N'dbo.BlendDrinks', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.BlendDrinks (
                Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                FactoryId int NOT NULL,
                Kind int NOT NULL,
                Liter decimal(18,4) NULL,
                Ton decimal(18,4) NULL,
                PriceQepik bigint NULL,
                At datetime2 NOT NULL,
                UpdatedAt datetime2 NOT NULL
            );
            CREATE INDEX IX_BlendDrinks_FactoryId_At ON dbo.BlendDrinks (FactoryId, At);
        END
        IF OBJECT_ID(N'dbo.BlendSpiritMoves', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.BlendSpiritMoves (
                Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                FactoryId int NOT NULL,
                Kind int NOT NULL,
                Liter decimal(18,4) NOT NULL,
                Ton decimal(18,4) NOT NULL,
                BalanceLiter decimal(18,4) NOT NULL,
                BalanceTon decimal(18,4) NOT NULL,
                Reason nvarchar(400) NOT NULL,
                DrinkId int NULL,
                At datetime2 NOT NULL
            );
            CREATE INDEX IX_BlendSpiritMoves_FactoryId_At ON dbo.BlendSpiritMoves (FactoryId, At);
        END
        """);
    await DbSeeder.SeedAsync(db);
    await DbSeeder.CollapseSalaryAssignmentsAsync(db);
    await DbSeeder.MigrateAssignmentAdvancesAsync(db);
    var web = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
    Directory.CreateDirectory(Path.Combine(web.WebRootPath, "uploads", "invoices"));
    Directory.CreateDirectory(Path.Combine(web.WebRootPath, "uploads", "idcards"));
    Directory.CreateDirectory(Path.Combine(web.WebRootPath, "uploads", "receipts"));
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/api/health", () => Results.Ok(new { ok = true }));
app.MapControllers();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
