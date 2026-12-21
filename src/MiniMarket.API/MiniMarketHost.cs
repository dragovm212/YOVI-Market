using Microsoft.EntityFrameworkCore;
using MiniMarket.Application.Products;
using MiniMarket.Application.Inventory;
using MiniMarket.Application.Sales;
using MiniMarket.Application.Reports;
using MiniMarket.Application.Devices;
using MiniMarket.Application.Expenses;
using MiniMarket.Infrastructure.Persistence;
using MiniMarket.Infrastructure.Products;
using MiniMarket.Infrastructure.Sales;
using MiniMarket.Infrastructure.Reports;
using MiniMarket.Infrastructure.Devices;
using MiniMarket.Infrastructure.Expenses;

namespace MiniMarket.API;

public static class MiniMarketHost
{
    public static readonly object SaleStationKey = new();

    public static async Task<WebApplication> CreateAsync(WebApplicationOptions options,
        Action<WebApplicationBuilder>? configure = null, Action<WebApplication>? configurePipeline = null)
    {
        var builder = WebApplication.CreateBuilder(options);
        configure?.Invoke(builder);

        var settingsPath = builder.Configuration["StorageSettingsFile"] ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiniMarket", "settings.json");
        var storage = new StorageSettings(Path.GetFullPath(settingsPath),
            builder.Configuration.GetConnectionString("MiniMarket") ?? "Data Source=minimarket.db",
            builder.Configuration.GetSection("BackupOptions").Get<BackupOptions>());
        await storage.InitializeAsync();
        var connectionString = storage.ConnectionString;
        builder.Services.AddSingleton(storage);
        builder.Services.AddSingleton<GeminiClient>();
        builder.Services.AddDbContext<MiniMarketDbContext>(options => options.UseSqlite(connectionString));
        builder.Services.AddScoped<IProductRepository, SqliteProductRepository>();
        builder.Services.AddScoped<ProductService>();
        builder.Services.AddScoped<ExcelProductImport>();
        builder.Services.AddScoped<InventoryService>();
        builder.Services.AddScoped<ISaleRepository, SqliteSaleRepository>();
        builder.Services.AddScoped<SaleService>();
        builder.Services.AddScoped<ICashClosingRepository, SqliteCashClosingRepository>();
        builder.Services.AddScoped<CashClosingService>();
        builder.Services.AddScoped<IExcelReportService, ClosedXmlReportService>();
        builder.Services.AddSingleton<IPrinterStatusService, WindowsPrinterStatusService>();
        builder.Services.AddScoped<IExpenseRepository, SqliteExpenseRepository>();
        builder.Services.AddScoped<ExpenseService>();
        builder.Services.AddScoped<ReportSummaryService>();
        builder.Services.AddSingleton(new SqliteDailyBackup(connectionString, () => storage.Backup));
        builder.Services.AddHostedService<DailyBackupWorker>();

        builder.Services.AddMemoryCache();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ApiExceptionHandler>();

        var app = builder.Build();

        app.UseExceptionHandler();
        configurePipeline?.Invoke(app);

        app.UseStoreAccess();
        app.UseDefaultFiles();
        app.UseStaticFiles();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<MiniMarketDbContext>();
            await SqliteSchemaUpgrade.ApplyAsync(dbContext);
        }

        app.MapGet("/api/health", () => Results.Ok(new
        {
            name = "MiniMarket API",
            status = "En ejecución",
            database = "SQLite"
        }));

        app.MapGet("/api/products", async (ProductService products, HttpContext context, CancellationToken cancellationToken) =>
        {
            var rows = await products.GetAllAsync(cancellationToken);
            return Results.Ok(StoreAccess.IsCashier(context) ? rows.Select(p => p with { PurchaseCost = 0 }) : rows);
        });
        app.MapGet("/api/products/{id:int}", GetProductById);
        app.MapGet("/api/products/import-template.xlsx", () => Results.File(ExcelProductImport.Template(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "plantilla-productos.xlsx"));
        app.MapPost("/api/products/import", async (HttpRequest request, ExcelProductImport importer, CancellationToken cancellationToken) =>
        {
            if (!request.HasFormContentType || request.ContentLength is null or > 2_200_000)
                return Results.BadRequest(new { message = "Selecciona una plantilla .xlsx de hasta 2 MB." });
            var form = await request.ReadFormAsync(cancellationToken);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length is 0 or > 2_000_000 ||
                !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { message = "Selecciona una plantilla .xlsx de hasta 2 MB." });
            using var stream = file.OpenReadStream();
            return Results.Ok(new { imported = await importer.ImportAsync(stream, cancellationToken) });
        });
        app.MapPost("/api/products", CreateProduct);
        app.MapPut("/api/products/{id:int}", UpdateProduct);
        app.MapDelete("/api/products/{id:int}", DeactivateProduct);
        app.MapGet("/api/inventory/movements", async (int? productId, InventoryService inventory, CancellationToken cancellationToken) =>
            Results.Ok(await inventory.GetMovementsAsync(productId, cancellationToken)));
        app.MapPost("/api/inventory/products/{productId:int}/adjustments", AdjustStock);
        app.MapGet("/api/sales", async (SaleService sales, HttpContext context, CancellationToken cancellationToken) =>
            Results.Ok((await sales.GetRecentAsync(cancellationToken)).Select(s => StoreOperations.VisibleSale(context, s))));
        app.MapGet("/api/sales/period", GetSalesByPeriod);
        app.MapGet("/api/sales/history", SalesHistory.Read);
        app.MapGet("/api/sales/{id:int}", GetSaleById);
        app.MapPost("/api/sales", StoreOperations.Checkout);
        app.MapGet("/api/cash-closing", (CashClosingService closing, CancellationToken cancellationToken) =>
            closing.ReadAsync(cancellationToken));
        app.MapPost("/api/cash-closing", (CashClosingRequest request, CashClosingService closing, CancellationToken cancellationToken) =>
            closing.CloseAsync(request.Counted ?? throw new ArgumentException("Ingresa el efectivo contado."), cancellationToken));
        app.MapPost("/api/sales/{id:int}/cancel", async (int id, CancelSaleRequest request, SaleService sales, MiniMarketDbContext db, CancellationToken cancellationToken) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (await db.Collections.AnyAsync(c => c.SaleId == id, cancellationToken))
                throw new MiniMarket.Application.OperationConflictException("Hay abonos en esta venta. No se puede anular.");
            var sale = await sales.CancelAsync(id, request, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return sale is null ? Results.NotFound() : Results.Ok(sale);
        });
        app.MapGet("/api/reports/sales.xlsx", ExportSalesReport);
        app.MapGet("/api/reports/inventory.xlsx", ExportInventoryReport);
        app.MapGet("/api/reports/summary", async (DateOnly? from, DateOnly? to, ReportSummaryService reports, CancellationToken cancellationToken) =>
        {
            if (from > to || to == DateOnly.MaxValue)
                return Results.BadRequest(new { message = "Selecciona un rango de fechas válido." });

            return Results.Ok(await reports.GetAsync(from, to, cancellationToken));
        });
        app.MapGet("/api/devices/printers", GetPrinters);
        app.MapStorageEndpoints();
        app.MapStoreOperations();
        app.MapInsights();
        app.MapGemini();
        app.MapInventoryCounts();
        app.MapGet("/api/expenses/period", GetExpensesByPeriod);
        app.MapPost("/api/expenses", CreateExpense);
        app.MapGet("/api/reports/expenses.xlsx", ExportExpensesReport);

        return app;
    }

    static async Task<IResult> GetProductById(int id, ProductService products, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(id, cancellationToken);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    static async Task<IResult> CreateProduct(CreateProductRequest request, ProductService products, MiniMarketDbContext db, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var product = await products.CreateAsync(request, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Created($"/api/products/{product.Id}", product);
    }

    static async Task<IResult> UpdateProduct(int id, UpdateProductRequest request, ProductService products, CancellationToken cancellationToken)
    {
        var product = await products.UpdateAsync(id, request, cancellationToken);
        return product is null ? Results.NotFound() : Results.Ok(product);
    }

    static async Task<IResult> DeactivateProduct(int id, ProductService products, CancellationToken cancellationToken)
    {
        var deactivated = await products.DeactivateAsync(id, cancellationToken);
        return deactivated ? Results.NoContent() : Results.NotFound();
    }

    static async Task<IResult> AdjustStock(int productId, AdjustStockRequest request, InventoryService inventory, CancellationToken cancellationToken)
    {
        var movement = await inventory.AdjustAsync(productId, request, cancellationToken);
        return movement is null ? Results.NotFound() : Results.Created("/api/inventory/movements", movement);
    }

    static async Task<IResult> GetSaleById(int id, HttpContext context, SaleService sales, CancellationToken cancellationToken)
    {
        var sale = await sales.GetByIdAsync(id, cancellationToken);
        return sale is null ? Results.NotFound() : Results.Ok(StoreOperations.VisibleSale(context, sale));
    }

    static async Task<IResult> GetSalesByPeriod(HttpContext context, DateOnly? from, DateOnly? to, SaleService sales, CancellationToken cancellationToken)
    {
        return Results.Ok((await sales.GetBetweenAsync(from, to, cancellationToken)).Select(s => StoreOperations.VisibleSale(context, s)));
    }


    static async Task<IResult> ExportSalesReport(DateOnly? from, DateOnly? to, IExcelReportService reports, CancellationToken cancellationToken)
    {
        var file = await reports.ExportSalesAsync(from, to, cancellationToken);
        var filename = $"ventas-{from?.ToString("yyyyMMdd") ?? "inicio"}-{to?.ToString("yyyyMMdd") ?? DateTime.Now.ToString("yyyyMMdd")}.xlsx";
        return Results.File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }

    static async Task<IResult> ExportInventoryReport(IExcelReportService reports, CancellationToken cancellationToken)
    {
        var file = await reports.ExportInventoryAsync(cancellationToken);
        return Results.File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"inventario-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    static async Task<IResult> GetPrinters(IPrinterStatusService printers, CancellationToken cancellationToken) =>
        Results.Ok(await printers.GetPrintersAsync(cancellationToken));

    static async Task<IResult> GetExpensesByPeriod(DateOnly? from, DateOnly? to, ExpenseService expenses, CancellationToken cancellationToken)
    {
        return Results.Ok(await expenses.GetBetweenAsync(from, to, cancellationToken));
    }

    static async Task<IResult> CreateExpense(CreateExpenseRequest request, ExpenseService expenses, CancellationToken cancellationToken)
    {
        var expense = await expenses.CreateAsync(request, cancellationToken);
        return Results.Created($"/api/expenses/{expense.Id}", expense);
    }

    static async Task<IResult> ExportExpensesReport(DateOnly? from, DateOnly? to, IExcelReportService reports, CancellationToken cancellationToken)
    {
        var file = await reports.ExportExpensesAsync(from, to, cancellationToken);
        var filename = $"gastos-{from?.ToString("yyyyMMdd") ?? "inicio"}-{to?.ToString("yyyyMMdd") ?? DateTime.Now.ToString("yyyyMMdd")}.xlsx";
        return Results.File(file, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }
}

public sealed record CashClosingRequest(decimal? Counted);
