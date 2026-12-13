
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Products.DTOs;
using RetailPOS.Application.Products.Interfaces;

using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;
using System.Security.Cryptography;

namespace RetailPOS.Infrastructure.Services;

public sealed class ProductManagementService
    : IProductManagementService
{
    private readonly RetailPosDbContext _db;
    private readonly IAuditLogWriter _auditLogWriter;

    public ProductManagementService(
        RetailPosDbContext db,
        IAuditLogWriter auditLogWriter)
    {
        _db = db;
        _auditLogWriter = auditLogWriter;
    }

    public async Task<CreateProductResult> CreateAsync(
        string storeCode,
        int userId,
        CreateProductRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // 1. Validate inputs before opening a transaction.
        if (request is null || string.IsNullOrWhiteSpace(storeCode))
            return new(CreateProductStatus.InvalidRequest,
                Message: "Invalid product information.");

        string sku = request.SKU?.Trim() ?? "";
        string name = request.ProductName?.Trim() ?? "";
        string unit = request.UnitName?.Trim() ?? "";
        string? barcode = request.PrimaryBarcode?.Trim();
        string? barcodeType = request.BarcodeType?.Trim();
        bool hasBarcode = !string.IsNullOrWhiteSpace(barcode);
        bool hasBarcodeType = !string.IsNullOrWhiteSpace(barcodeType);

        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 60 ||
            string.IsNullOrWhiteSpace(name) || name.Length > 200 ||
            string.IsNullOrWhiteSpace(unit) || unit.Length > 30 ||
            hasBarcode != hasBarcodeType ||
            (hasBarcode && barcode!.Length > 100) ||
            (hasBarcodeType && barcodeType!.Length > 30) ||
            request.SellingPrice <= 0 ||
            request.SellingPrice > 99999999999999.9999m ||
            decimal.Round(request.SellingPrice, 4) != request.SellingPrice ||
            (request.CategoryId.HasValue && request.CategoryId.Value < 1))
        {
            return new(CreateProductStatus.InvalidRequest,
                Message: "Invalid product information.");
        }

        // EnableRetryOnFailure requires ALL database operations within a
        // manually managed transaction to be executed inside this delegate.
        var strategy = _db.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                // A previous attempt might have left tracked entities behind.
                _db.ChangeTracker.Clear();

                // 2. Resolve store and permission again on each retry.
                var store = await _db.Stores.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.StoreCode == storeCode && x.IsActive,
                        cancellationToken);

                if (store is null)
                    return new CreateProductResult(CreateProductStatus.StoreNotFound);

                bool allowed = await (
                    from access in _db.UserStoreRoles.AsNoTracking()
                    join user in _db.Users.AsNoTracking()
                        on access.UserId equals user.UserId
                    join role in _db.Roles.AsNoTracking()
                        on access.RoleId equals role.RoleId
                    where access.UserId == userId &&
                          access.StoreId == store.StoreId &&
                          user.IsActive && role.IsActive &&
                          (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
                    select access.UserStoreRoleId
                ).AnyAsync(cancellationToken);

                if (!allowed)
                    return new CreateProductResult(CreateProductStatus.Forbidden);

                if (request.CategoryId.HasValue)
                {
                    bool categoryExists = await _db.Categories.AsNoTracking()
                        .AnyAsync(x => x.CategoryId == request.CategoryId.Value &&
                                       x.IsActive, cancellationToken);
                    if (!categoryExists)
                        return new CreateProductResult(CreateProductStatus.CategoryNotFound);
                }

                // These checks also run on retries. Database UNIQUE constraints
                // remain the final defense against races between two callers.
                if (await _db.Products.AsNoTracking()
                    .AnyAsync(x => x.SKU == sku, cancellationToken))
                    return new CreateProductResult(CreateProductStatus.DuplicateSku);

                if (hasBarcode && await _db.ProductBarcodes.AsNoTracking()
                    .AnyAsync(x => x.BarcodeValue == barcode, cancellationToken))
                    return new CreateProductResult(CreateProductStatus.DuplicateBarcode);

                DateTimeOffset now = DateTimeOffset.UtcNow;

                // 3. The transaction is created INSIDE the retry strategy.
                // If anything fails before Commit, disposing rolls it back.
                await using var transaction =
                    await _db.Database.BeginTransactionAsync(cancellationToken);

                var product = new Product
                {
                    SKU = sku,
                    ProductName = name,
                    CategoryId = request.CategoryId,
                    UnitName = unit,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                _db.Products.Add(product);
                await _db.SaveChangesAsync(cancellationToken);

                var price = new ProductPrice
                {
                    StoreId = store.StoreId,
                    ProductId = product.ProductId,
                    SellingPrice = request.SellingPrice,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.ProductPrices.Add(price);

                if (hasBarcode)
                {
                    _db.ProductBarcodes.Add(new ProductBarcode
                    {
                        ProductId = product.ProductId,
                        BarcodeValue = barcode!,
                        BarcodeType = barcodeType!,
                        IsPrimary = true,
                        IsActive = true
                    });
                }

                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return new CreateProductResult(
                    CreateProductStatus.Success,
                    new CreateProductResponseDto
                    {
                        ProductId = product.ProductId,
                        SKU = product.SKU,
                        ProductName = product.ProductName,
                        CategoryId = product.CategoryId,
                        UnitName = product.UnitName,
                        PrimaryBarcode = hasBarcode ? barcode : null,
                        StoreCode = store.StoreCode,
                        CurrencyCode = store.CurrencyCode,
                        SellingPrice = price.SellingPrice,
                        IsActive = product.IsActive,
                        CreatedAt = product.CreatedAt
                    });
            });
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sql &&
                  (sql.Number == 2601 || sql.Number == 2627))
        {
            // The transaction has been disposed before reaching this catch.
            _db.ChangeTracker.Clear();
            return new(CreateProductStatus.Conflict,
                Message: "SKU, barcode or another unique value already exists.");
        }
        catch
        {
            _db.ChangeTracker.Clear();
            throw;
        }
    }


    public async Task<UpdateProductResult> UpdateProductAsync(
        string storeCode,
        int productId,
        int userId,
        UpdateProductRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiem tra du lieu
        if (request is null || productId < 1)
            return new(UpdateProductStatus.InvalidRequest);
        if (!request.ExpectedProductUpdatedAt.HasValue)
        {
            return new(
                UpdateProductStatus.InvalidRequest,
                "Product version is required.");
        }


        string name = request.ProductName?.Trim() ?? "";
        string unit = request.UnitName?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(name) ||
            name.Length > 200 ||
            string.IsNullOrWhiteSpace(unit) ||
            unit.Length > 30 ||
            (request.CategoryId.HasValue &&
             request.CategoryId.Value < 1))
        {
            return new(UpdateProductStatus.InvalidRequest);
        }

        // 2. Xac dinh cua hang
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.StoreCode == storeCode && s.IsActive,
                cancellationToken);

        if (store is null)
            return new(UpdateProductStatus.StoreNotFound);

        // 3. Lay cac cua hang ma user co quyen ADMIN
        var adminStoreIds = await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && user.IsActive
                  && role.IsActive
                  && role.RoleCode == "ADMIN"
            select access.StoreId
        ).Distinct().ToListAsync(cancellationToken);

        if (!adminStoreIds.Contains(store.StoreId))
            return new(UpdateProductStatus.Forbidden);

        // 4. Tim san pham

        var product = await _db.Products
            .AsNoTracking()
            .SingleOrDefaultAsync(
                p => p.ProductId == productId,
                cancellationToken);


        if (product is null)
            return new(UpdateProductStatus.ProductNotFound);

        // 5. Xac dinh cac cua hang dang su dung
        // san pham theo bang ProductPrices
        var linkedStoreIds = await _db.ProductPrices
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .Select(p => p.StoreId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (!linkedStoreIds.Contains(store.StoreId))
            return new(UpdateProductStatus.ProductNotFound);

        // Chi cho sua thong tin dung chung khi co quyen
        // ADMIN o tat ca cua hang dang co gia san pham
        if (linkedStoreIds.Any(
            id => !adminStoreIds.Contains(id)))
        {
            return new(
                UpdateProductStatus.Forbidden,
                "Shared product requires ADMIN access in all linked stores.");
        }

        // 6. Kiem tra danh muc
        if (request.CategoryId.HasValue)
        {
            bool categoryExists = await _db.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => c.CategoryId == request.CategoryId.Value
                         && c.IsActive,
                    cancellationToken);

            if (!categoryExists)
                return new(UpdateProductStatus.CategoryNotFound);
        }


        // 7. Phien ban ma client da doc
        DateTimeOffset expectedVersion =
            request.ExpectedProductUpdatedAt.Value;

        // Dam bao phien ban moi lon hon phien ban cu
        DateTimeOffset newVersion = DateTimeOffset.UtcNow;

        if (newVersion <= expectedVersion)
        {
            newVersion = expectedVersion.AddTicks(1);
        }

        try
        {
            // UPDATE voi dieu kien phien ban cu phai khop
            int affectedRows = await _db.Products
                .Where(p =>
                    p.ProductId == productId &&
                    p.UpdatedAt == expectedVersion)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        p => p.ProductName, name)
                    .SetProperty(
                        p => p.CategoryId, request.CategoryId)
                    .SetProperty(
                        p => p.UnitName, unit)
                    .SetProperty(
                        p => p.UpdatedAt, newVersion),
                    cancellationToken);

            if (affectedRows != 1)
            {
                return new(
                    UpdateProductStatus.Conflict,
                    "Product was modified by another user. Reload before editing.");
            }

            return new(UpdateProductStatus.Success);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
            when (ex.Number == 547)
        {
            return new(
                UpdateProductStatus.Conflict,
                "Related data changed during the update.");
        }

    }

    public async Task<UpdateProductResult> UpdatePriceAsync(
        string storeCode,
        int productId,
        int userId,
        UpdateProductPriceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiem tra gia ban
        if (request is null ||
            productId < 1 ||
            request.SellingPrice <= 0m ||
            request.SellingPrice > 99999999999999.9999m ||
            decimal.Round(request.SellingPrice, 4)
                != request.SellingPrice)
        {
            return new(UpdateProductStatus.InvalidRequest);
        }

        // Kiem tra phien ban gia do Angular gui len
        if (string.IsNullOrWhiteSpace(
            request.ExpectedPriceRowVersion))
        {
            return new(
                UpdateProductStatus.InvalidRequest,
                "Price version is required.");
        }

        byte[] expectedRowVersion;

        try
        {
            expectedRowVersion = Convert.FromBase64String(
                request.ExpectedPriceRowVersion.Trim());
        }
        catch (FormatException)
        {
            return new(
                UpdateProductStatus.InvalidRequest,
                "Invalid price version.");
        }

        // SQL Server rowversion la 8 bytes
        if (expectedRowVersion.Length != 8)
        {
            return new(
                UpdateProductStatus.InvalidRequest,
                "Invalid price version length.");
        }

        // 2. Tim cua hang
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.StoreCode == storeCode && s.IsActive,
                cancellationToken);

        if (store is null)
            return new(UpdateProductStatus.StoreNotFound);

        // 3. Kiem tra quyen ADMIN / MANAGER
        bool allowed = await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && access.StoreId == store.StoreId
                  && user.IsActive
                  && role.IsActive
                  && (
                      role.RoleCode == "ADMIN" ||
                      role.RoleCode == "MANAGER"
                  )
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!allowed)
            return new(UpdateProductStatus.Forbidden);

        // 4. Kiem tra san pham ton tai
        bool productExists = await _db.Products
            .AsNoTracking()
            .AnyAsync(
                p => p.ProductId == productId,
                cancellationToken);

        if (!productExists)
            return new(UpdateProductStatus.ProductNotFound);

        // 5. Tim gia ban tai dung cua hang
        var price = await _db.ProductPrices
            .SingleOrDefaultAsync(
                p => p.StoreId == store.StoreId &&
                     p.ProductId == productId,
                cancellationToken);

        if (price is null)
            return new(UpdateProductStatus.PriceNotFound);
        // Dung phien ban client da doc,
        // khong dung phien ban vua lay tu database
        _db.Entry(price)
            .Property(p => p.RowVersion)
            .OriginalValue = expectedRowVersion;


        decimal oldSellingPrice = price.SellingPrice;

        // 6. Cap nhat gia
        price.SellingPrice = request.SellingPrice;
        price.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _db.SaveChangesAsync(cancellationToken);

            await _auditLogWriter.WriteAsync(
                storeId: store.StoreId,
                actorUserId: userId,
                actionCode: "PRODUCT_PRICE_UPDATED",
                entityType: "ProductPrice",
                entityId: productId.ToString(),
                outcome: "SUCCESS",
                details: new
                {
                    StoreCode = store.StoreCode,
                    ProductId = productId,
                    OldSellingPrice = oldSellingPrice,
                    NewSellingPrice = request.SellingPrice
                },
                cancellationToken: cancellationToken);

            return new(UpdateProductStatus.Success);
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();

            return new(
                UpdateProductStatus.Conflict,
                "Price was modified concurrently.");
        }
    }

    public async Task<GenerateBarcodeResult> GenerateBarcodeAsync(
        string storeCode,
        int productId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || productId < 1)
        {
            return new(
                GenerateBarcodeStatus.ProductNotFound,
                Message: "Invalid store or product.");
        }

        // 1. Xac dinh cua hang dang hoat dong
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.StoreCode == storeCode && s.IsActive,
                cancellationToken);

        if (store is null)
            return new(GenerateBarcodeStatus.StoreNotFound);

        // 2. Kiem tra quyen ADMIN / MANAGER tai cua hang
        bool allowed = await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && access.StoreId == store.StoreId
                  && user.IsActive
                  && role.IsActive
                  && (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!allowed)
            return new(GenerateBarcodeStatus.Forbidden);

        // 3. Kiem tra san pham ton tai va co lien ket voi cua hang
        bool productExists = await _db.Products
            .AsNoTracking()
            .AnyAsync(p => p.ProductId == productId, cancellationToken);

        if (!productExists)
            return new(GenerateBarcodeStatus.ProductNotFound);

        bool linkedToStore = await _db.ProductPrices
            .AsNoTracking()
            .AnyAsync(
                p => p.StoreId == store.StoreId && p.ProductId == productId,
                cancellationToken);

        if (!linkedToStore)
            return new(GenerateBarcodeStatus.ProductNotFound);

        // 4. Khong ghi de ma vach dang hoat dong hien co
        bool hasActiveBarcode = await _db.ProductBarcodes
            .AsNoTracking()
            .AnyAsync(
                b => b.ProductId == productId && b.IsActive,
                cancellationToken);

        if (hasActiveBarcode)
        {
            return new(
                GenerateBarcodeStatus.AlreadyHasBarcode,
                Message: "Product already has an active barcode.");
        }

        // 5. Sinh ma noi bo ngan (CODE128) va luu an toan dong thoi
        const string barcodeType = "CODE128";
        const int maxAttempts = 5;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            string candidate = BuildInternalBarcodeCandidate(productId, attempt);

            bool barcodeExists = await _db.ProductBarcodes
                .AsNoTracking()
                .AnyAsync(
                    b => b.BarcodeValue == candidate,
                    cancellationToken);

            if (barcodeExists)
                continue;

            _db.ProductBarcodes.Add(new ProductBarcode
            {
                ProductId = productId,
                BarcodeValue = candidate,
                BarcodeType = barcodeType,
                IsPrimary = true,
                IsActive = true
            });

            try
            {
                await _db.SaveChangesAsync(cancellationToken);

                return new(
                    GenerateBarcodeStatus.Success,
                    Barcode: candidate,
                    BarcodeType: barcodeType);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sql &&
                      (sql.Number == 2601 || sql.Number == 2627))
            {
                _db.ChangeTracker.Clear();

                // Kiem tra lai xem request dong thoi khac da kip cap ma cho san pham nay chua
                bool createdConcurrently = await _db.ProductBarcodes
                    .AsNoTracking()
                    .AnyAsync(
                        b => b.ProductId == productId && b.IsActive,
                        cancellationToken);

                if (createdConcurrently)
                {
                    return new(
                        GenerateBarcodeStatus.AlreadyHasBarcode,
                        Message: "Product already has an active barcode.");
                }

                // Neu khong phai do san pham da co ma, tuc la trung BarcodeValue -> thu ma khac
            }
            catch
            {
                _db.ChangeTracker.Clear();
                throw;
            }
        }

        return new(
            GenerateBarcodeStatus.Conflict,
            Message: "Unable to generate a unique barcode. Please try again.");
    }

    private static string BuildInternalBarcodeCandidate(int productId, int attempt)
    {
        if (attempt == 0)
            return $"RP{productId:D6}";

        int suffix = RandomNumberGenerator.GetInt32(1000, 10000);
        return $"RP{productId:D4}{suffix}";
    }
}
