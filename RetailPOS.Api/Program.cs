using System.Diagnostics;
using System.IO.Compression;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using RetailPOS.Api.Authorization;
using RetailPOS.Api.ExceptionHandling;
using RetailPOS.Api.Services;
using RetailPOS.Application.Authentication.Interfaces;
using RetailPOS.Application.CashierShifts.Interfaces;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Application.Products.Interfaces;
using RetailPOS.Application.Registers.Interfaces;
using RetailPOS.Application.Reports.Interfaces;
using RetailPOS.Application.Sales.Interfaces;
using RetailPOS.Application.Users.Interfaces;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;
using RetailPOS.Infrastructure.Persistence.Seeding;
using RetailPOS.Infrastructure.Services;








var builder = WebApplication.CreateBuilder(args);

// Lấy Connection String từ cấu hình / biến môi trường
var connectionString = builder.Configuration
    .GetConnectionString("RetailPosConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Không tìm thấy RetailPosConnection.");
}

if (!builder.Environment.IsDevelopment())
{
    if (connectionString.Contains("RetailPOS_Dev", StringComparison.OrdinalIgnoreCase) ||
        connectionString.Contains("TrustServerCertificate=True", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Security check failed: Production cannot use RetailPOS_Dev or TrustServerCertificate=True.");
    }

    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts == "*")
    {
        throw new InvalidOperationException(
            "Security check failed: AllowedHosts must be explicitly configured in Production.");
    }
}

// Đăng ký DbContext sử dụng SQL Server
builder.Services.AddDbContext<RetailPosDbContext>(options =>
    options.UseSqlServer(
        connectionString,
        sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(2),
                errorNumbersToAdd: new[] { 1205 });
        }));

builder.Services.AddScoped<
    IProductQueryService,
    ProductQueryService>();


builder.Services.AddScoped<
    IRegisterQueryService,
    RegisterQueryService>();

builder.Services.AddScoped<
    IRegisterManagementService,
    RegisterManagementService>();

builder.Services.AddScoped<
    IUserManagementService,
    UserManagementService>();

builder.Services.AddScoped<
    IAuditLogQueryService,
    AuditLogQueryService>();

builder.Services.AddScoped<
    ICashierShiftService,
    CashierShiftService>();
builder.Services.AddScoped<IAuditLogWriter, AuditLogWriter>();

// Password hashing for Retail POS users
builder.Services.AddScoped<
    IPasswordHasher<User>,
    PasswordHasher<User>>();

builder.Services.AddScoped<
    IEmployeeAuthenticationService,
    EmployeeAuthenticationService>();
builder.Services.AddScoped<
    IAuthorizationHandler,
    StoreRoleAuthorizationHandler>();

builder.Services.AddScoped<
    IInventoryReceiptService,
    InventoryReceiptService>();

builder.Services.AddScoped<
    IStockMovementHistoryService,
    StockMovementHistoryService>();
builder.Services.AddScoped<
    IStocktakeService,
    StocktakeService>();

builder.Services.AddScoped<
    IInventoryAdjustmentService,
    InventoryAdjustmentService>();

builder.Services.AddScoped<
    ISupplierService,
    SupplierService>();

builder.Services.AddScoped<
    IInventoryAlertService,
    InventoryAlertService>();


// Service tạo hóa đơn
builder.Services.AddScoped<ISaleService, SaleService>();
// Service tra cứu lịch sử hóa đơn
builder.Services.AddScoped<ISaleQueryService, SaleQueryService>();

builder.Services.AddScoped<
    IRevenueReportService,
    RevenueReportService>();


builder.Services.AddScoped<
    IProductManagementService,
    ProductManagementService>();

builder.Services.AddScoped<
    ICategoryQueryService,
    CategoryQueryService>();


builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        string partitionKey =
            httpContext.User.FindFirst("sub")?.Value
            ?? httpContext.Connection.RemoteIpAddress?.ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    options.AddFixedWindowLimiter("login", limiter =>
    {
        limiter.PermitLimit = 5;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
});
// JWT Configuration
var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "Missing JWT Issuer.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "Missing JWT Audience.");

var jwtSigningKey = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException(
        "Missing JWT SigningKey.");

byte[] keyBytes;

try
{
    keyBytes = Convert.FromBase64String(jwtSigningKey);
}
catch (FormatException)
{
    throw new InvalidOperationException(
        "JWT SigningKey must be Base64 encoded.");
}

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT SigningKey must contain at least 32 bytes.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(keyBytes),

                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidateLifetime = true,

                ClockSkew = TimeSpan.FromSeconds(30),

                NameClaimType = "preferred_username",
                RoleClaimType = "role"
            };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var revocationService = context.HttpContext.RequestServices
                    .GetRequiredService<ITokenRevocationService>();

                string? jti = context.Principal?.FindFirst("jti")?.Value;
                if (!string.IsNullOrWhiteSpace(jti) && revocationService.IsRevoked(jti))
                {
                    context.Fail("Token has been revoked.");
                    return;
                }

                string? sub = context.Principal?.FindFirst("sub")?.Value;
                string? storeCode = context.Principal?.FindFirst("store_code")?.Value;

                if (!int.TryParse(sub, out int userId) || string.IsNullOrWhiteSpace(storeCode))
                {
                    context.Fail("Invalid token subject or store.");
                    return;
                }

                var db = context.HttpContext.RequestServices
                    .GetRequiredService<RetailPosDbContext>();

                bool hasActiveAccess = await (
                    from access in db.UserStoreRoles.AsNoTracking()
                    join user in db.Users.AsNoTracking() on access.UserId equals user.UserId
                    join store in db.Stores.AsNoTracking() on access.StoreId equals store.StoreId
                    join role in db.Roles.AsNoTracking() on access.RoleId equals role.RoleId
                    where access.UserId == userId
                          && store.StoreCode == storeCode
                          && user.IsActive
                          && store.IsActive
                          && role.IsActive
                    select access.UserStoreRoleId
                ).AnyAsync(context.HttpContext.RequestAborted);

                if (!hasActiveAccess)
                {
                    context.Fail("User session is no longer active for this store.");
                }
            }
        };
    });


builder.Services.AddAuthorization(options =>
{
    // ADMIN, MANAGER, CASHIER: xem dữ liệu cửa hàng
    options.AddPolicy("StoreRead", policy =>
    {
        policy.RequireAuthenticatedUser();

        policy.AddRequirements(
            new StoreRoleRequirement(
                "ADMIN",
                "MANAGER",
                "CASHIER"));
    });

    // ADMIN, MANAGER: quản lý cửa hàng
    options.AddPolicy("StoreManage", policy =>
    {
        policy.RequireAuthenticatedUser();

        policy.AddRequirements(
            new StoreRoleRequirement(
                "ADMIN",
                "MANAGER"));
    });

    // Chỉ ADMIN
    options.AddPolicy("StoreAdmin", policy =>
    {
        policy.RequireAuthenticatedUser();

        policy.AddRequirements(
            new StoreRoleRequirement("ADMIN"));
    });
});




builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<ITokenRevocationService, InMemoryTokenRevocationService>();


// Add services to the container.

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB
});

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var problemDetails = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation Failed",
                Detail = "One or more input fields are invalid."
            };
            problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return new BadRequestObjectResult(problemDetails);
        };
    });

builder.Services.AddOpenApi(options =>
{
    // 1. Khai báo Bearer Authentication cho Swagger
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new OpenApiComponents();

        document.Components.SecuritySchemes ??=
            new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes["Bearer"] =
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description =
                    "Enter your JWT access token without the Bearer prefix."
            };

        return Task.CompletedTask;
    });

    // 2. Đánh dấu các API có [Authorize]
    options.AddOperationTransformer((operation, context, ct) =>
    {
        var metadata =
            context.Description.ActionDescriptor.EndpointMetadata;

        bool requiresAuth =
            metadata.OfType<IAuthorizeData>().Any();

        bool allowsAnonymous =
            metadata.OfType<IAllowAnonymous>().Any();

        if (requiresAuth && !allowsAnonymous)
        {
            operation.Security ??= [];

            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(
                    "Bearer",
                    context.Document)] = []
            });
        }

        return Task.CompletedTask;
    });
});

// Global exception handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// HTTP Problem Details
builder.Services.AddProblemDetails();

// Nén phản hồi JSON (Brotli & Gzip)
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

// CORS for Angular Development
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AngularDev", policy =>
        {
            policy
                .WithOrigins("http://localhost:4200")
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });
}


var app = builder.Build();

// Catch unhandled exceptions across the API
app.UseExceptionHandler();


// Configure the HTTP request pipeline.

if (app.Environment.IsDevelopment())
{
    // Tạo tài liệu OpenAPI
    app.MapOpenApi();

    // Bật giao diện Swagger UI
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "RetailPOS API v1"
        );
        // Ghi nhớ JWT khi tải lại Swagger
        options.EnablePersistAuthorization();
        options.RoutePrefix = "swagger";
    });
}




if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseHttpsRedirection();
app.UseResponseCompression();

// Giám sát và cảnh báo các API xử lý chậm (> 500ms)
app.Use(async (context, next) =>
{
    var sw = Stopwatch.StartNew();
    await next();
    sw.Stop();

    if (sw.ElapsedMilliseconds > 500)
    {
        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("RetailPOS.Performance");

        logger.LogWarning(
            "Slow API request: {Method} {Path} responded {StatusCode} in {ElapsedMs}ms (TraceId: {TraceId})",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            sw.ElapsedMilliseconds,
            context.TraceIdentifier);
    }
});

app.UseRouting();

// Giới hạn số lần gửi request

app.UseRateLimiter();

// Enable Angular CORS in Development
if (app.Environment.IsDevelopment())
{
    app.UseCors("AngularDev");
}


// Xác thực JWT
app.UseAuthentication();

// Kiểm tra quyền truy cập
app.UseAuthorization();

// Đăng ký các API Controller
app.MapControllers();

// Xác minh 100% endpoint đều có [Authorize] và route {storeCode} có policy cửa hàng
using (var verifyScope = app.Services.CreateScope())
{
    var endpointDataSource = verifyScope.ServiceProvider.GetRequiredService<EndpointDataSource>();
    var allowedStorePolicies = new HashSet<string>(StringComparer.Ordinal)
    {
        "StoreRead",
        "StoreManage",
        "StoreAdmin"
    };

    foreach (var endpoint in endpointDataSource.Endpoints.OfType<RouteEndpoint>())
    {
        var metadata = endpoint.Metadata;
        if (metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            continue;
        }

        var authorizeAttributes = metadata.GetOrderedMetadata<IAuthorizeData>();
        if (authorizeAttributes.Count == 0)
        {
            throw new InvalidOperationException(
                $"Security check failed: Endpoint '{endpoint.RoutePattern.RawText}' is missing [Authorize].");
        }

        string rawRoute = endpoint.RoutePattern.RawText ?? string.Empty;
        if (rawRoute.Contains("{storeCode}", StringComparison.OrdinalIgnoreCase) &&
            !authorizeAttributes.Any(a => a.Policy is not null && allowedStorePolicies.Contains(a.Policy)))
        {
            throw new InvalidOperationException(
                $"Security check failed: Store endpoint '{rawRoute}' is missing a store role policy.");
        }
    }
}



// Chỉ khởi tạo dữ liệu mẫu trong Development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<RetailPosDbContext>();

    await DevelopmentDataSeeder.SeedStoresAsync(db);

    await DevelopmentDataSeeder.SeedRegistersAsync(db);


    await DevelopmentDataSeeder.SeedCategoriesAsync(db);

    await DevelopmentDataSeeder.SeedProductsAsync(db);

    await DevelopmentDataSeeder.SeedProductBarcodesAsync(db);

    await DevelopmentDataSeeder.SeedProductPricesAsync(db);

    // Chay khoi tao ton kho trong ExecutionStrategy.
    var seedingStrategy = db.Database.CreateExecutionStrategy();

    await seedingStrategy.ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();

        await DevelopmentDataSeeder.SeedOpeningInventoryAsync(db);
    });

    // Đọc cấu hình ADMIN từ User Secrets
    var adminUserName =
        app.Configuration["BootstrapAdmin:UserName"];

    var adminPassword =
        app.Configuration["BootstrapAdmin:Password"];

    // Chỉ chạy khi có đủ cấu hình Development
    if (!string.IsNullOrWhiteSpace(adminUserName) &&
        !string.IsNullOrWhiteSpace(adminPassword))
    {
        var passwordHasher = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<User>>();

        await DevelopmentDataSeeder.SeedInitialAdminAsync(
            db,
            passwordHasher,
            adminUserName,
            adminPassword);
    }

    Console.WriteLine(
        "Development store seeding completed.");
}




// Khởi động Web API
app.Run();


