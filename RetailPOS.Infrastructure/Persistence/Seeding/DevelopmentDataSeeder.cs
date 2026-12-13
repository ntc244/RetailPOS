
using Microsoft.EntityFrameworkCore;
using RetailPOS.Domain.Entities;

using Microsoft.AspNetCore.Identity;

namespace RetailPOS.Infrastructure.Persistence.Seeding;

public static class DevelopmentDataSeeder
{
    public static async Task SeedStoresAsync(
        RetailPosDbContext db)
    {
        // Cửa hàng mẫu tại Đài Loan
        if (!await db.Stores.AnyAsync(
            x => x.StoreCode == "TW-001"))
        {
            db.Stores.Add(new Store
            {
                StoreCode = "TW-001",
                StoreName = "Taipei Demo Store",
                CountryCode = "TW",
                CurrencyCode = "TWD",
                TimeZoneId = "Asia/Taipei",
                IsActive = true
            });
        }

        // Cửa hàng mẫu tại Việt Nam
        if (!await db.Stores.AnyAsync(
            x => x.StoreCode == "VN-001"))
        {
            db.Stores.Add(new Store
            {
                StoreCode = "VN-001",
                StoreName = "Hanoi Demo Store",
                CountryCode = "VN",
                CurrencyCode = "VND",
                TimeZoneId = "Asia/Ho_Chi_Minh",
                IsActive = true
            });
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedRegistersAsync(
        RetailPosDbContext db)
    {
        // Tìm hai cửa hàng đã tạo
        var taipeiStore = await db.Stores
            .SingleAsync(x => x.StoreCode == "TW-001");

        var hanoiStore = await db.Stores
            .SingleAsync(x => x.StoreCode == "VN-001");

        // Tạo quầy thu ngân cho Taipei Store
        if (!await db.Registers.AnyAsync(x =>
            x.StoreId == taipeiStore.StoreId &&
            x.RegisterCode == "POS-01"))
        {
            db.Registers.Add(new Register
            {
                StoreId = taipeiStore.StoreId,
                RegisterCode = "POS-01",
                RegisterName = "Taipei POS 01",
                IsActive = true
            });
        }

        // Tạo quầy thu ngân cho Hanoi Store
        if (!await db.Registers.AnyAsync(x =>
            x.StoreId == hanoiStore.StoreId &&
            x.RegisterCode == "POS-01"))
        {
            db.Registers.Add(new Register
            {
                StoreId = hanoiStore.StoreId,
                RegisterCode = "POS-01",
                RegisterName = "Hanoi POS 01",
                IsActive = true
            });
        }

        // Lưu các quầy mới vào SQL Server
        await db.SaveChangesAsync();
    }

    public static async Task SeedCategoriesAsync(
        RetailPosDbContext db)
    {
        var now = DateTimeOffset.UtcNow;

        var categories = new[]
        {
        new Category
        {
            CategoryCode = "BEVERAGES",
            CategoryName = "Beverages",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new Category
        {
            CategoryCode = "SNACKS",
            CategoryName = "Snacks",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new Category
        {
            CategoryCode = "INSTANT_FOOD",
            CategoryName = "Instant Food",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        }
    };

        foreach (var category in categories)
        {
            bool exists = await db.Categories.AnyAsync(
                x => x.CategoryCode == category.CategoryCode);

            if (!exists)
            {
                db.Categories.Add(category);
            }
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedProductsAsync(
        RetailPosDbContext db)
    {
        var now = DateTimeOffset.UtcNow;

        // Tìm danh mục đã được tạo
        var beverages = await db.Categories.SingleAsync(
            x => x.CategoryCode == "BEVERAGES");

        var snacks = await db.Categories.SingleAsync(
            x => x.CategoryCode == "SNACKS");

        // Danh sách sản phẩm mẫu
        var products = new[]
        {
        new Product
        {
            SKU = "DEMO-WATER-500",
            ProductName = "Demo Water 500ml",
            CategoryId = beverages.CategoryId,
            UnitName = "Bottle",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new Product
        {
            SKU = "DEMO-COLA-330",
            ProductName = "Demo Cola 330ml",
            CategoryId = beverages.CategoryId,
            UnitName = "Can",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        },
        new Product
        {
            SKU = "DEMO-COOKIE-100",
            ProductName = "Demo Cookies 100g",
            CategoryId = snacks.CategoryId,
            UnitName = "Pack",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        }
    };

        foreach (var product in products)
        {
            bool exists = await db.Products.AnyAsync(
                x => x.SKU == product.SKU);

            if (!exists)
            {
                db.Products.Add(product);
            }
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedProductBarcodesAsync(
        RetailPosDbContext db)
    {
        // Danh sách mã vạch thử nghiệm
        var barcodes = new[]
        {
        new
        {
            SKU = "DEMO-WATER-500",
            Value = "POSDEMO-WATER-500"
        },
        new
        {
            SKU = "DEMO-COLA-330",
            Value = "POSDEMO-COLA-330"
        },
        new
        {
            SKU = "DEMO-COOKIE-100",
            Value = "POSDEMO-COOKIE-100"
        }
    };

        foreach (var item in barcodes)
        {
            // Tìm sản phẩm theo SKU
            var product = await db.Products.SingleAsync(
                x => x.SKU == item.SKU);

            // Kiểm tra mã vạch đã tồn tại chưa
            bool exists = await db.ProductBarcodes.AnyAsync(
                x => x.BarcodeValue == item.Value);

            if (!exists)
            {
                db.ProductBarcodes.Add(new ProductBarcode
                {
                    ProductId = product.ProductId,
                    BarcodeValue = item.Value,
                    BarcodeType = "CODE128",
                    IsPrimary = true,
                    IsActive = true
                });
            }
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedProductPricesAsync(
        RetailPosDbContext db)
    {
        var now = DateTimeOffset.UtcNow;

        // Giá bán mẫu tại hai cửa hàng
        var prices = new[]
        {
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-WATER-500",
            Price = 20m
        },
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-COLA-330",
            Price = 30m
        },
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-COOKIE-100",
            Price = 45m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-WATER-500",
            Price = 12000m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-COLA-330",
            Price = 18000m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-COOKIE-100",
            Price = 28000m
        }
    };

        foreach (var item in prices)
        {
            // Tìm cửa hàng
            var store = await db.Stores.SingleAsync(
                x => x.StoreCode == item.StoreCode);

            // Tìm sản phẩm
            var product = await db.Products.SingleAsync(
                x => x.SKU == item.SKU);

            // Kiểm tra giá đã tồn tại chưa
            bool exists = await db.ProductPrices.AnyAsync(
                x => x.StoreId == store.StoreId &&
                     x.ProductId == product.ProductId);

            if (!exists)
            {
                db.ProductPrices.Add(new ProductPrice
                {
                    StoreId = store.StoreId,
                    ProductId = product.ProductId,
                    SellingPrice = item.Price,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
        }

        await db.SaveChangesAsync();
    }

    public static async Task SeedOpeningInventoryAsync(
        RetailPosDbContext db)
    {
        var now = DateTimeOffset.UtcNow;

        // Số lượng tồn kho ban đầu cho từng cửa hàng
        var openingStocks = new[]
        {
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-WATER-500",
            Quantity = 100m
        },
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-COLA-330",
            Quantity = 80m
        },
        new
        {
            StoreCode = "TW-001",
            SKU = "DEMO-COOKIE-100",
            Quantity = 60m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-WATER-500",
            Quantity = 120m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-COLA-330",
            Quantity = 90m
        },
        new
        {
            StoreCode = "VN-001",
            SKU = "DEMO-COOKIE-100",
            Quantity = 70m
        }
    };

        // Tất cả thao tác nằm trong một Transaction
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        foreach (var item in openingStocks)
        {
            // Tìm cửa hàng
            var store = await db.Stores.SingleAsync(
                x => x.StoreCode == item.StoreCode);

            // Tìm sản phẩm
            var product = await db.Products.SingleAsync(
                x => x.SKU == item.SKU);

            // Mã cố định để chống nhập tồn trùng
            var requestId =
                $"DEV-OPEN-{item.StoreCode}-{item.SKU}";

            // Kiểm tra tồn kho hiện có
            bool balanceExists =
                await db.InventoryBalances.AnyAsync(x =>
                    x.StoreId == store.StoreId &&
                    x.ProductId == product.ProductId);

            // Kiểm tra lịch sử nhập tồn ban đầu
            bool movementExists =
                await db.StockMovements.AnyAsync(x =>
                    x.MovementRequestId == requestId);

            // Đã tạo đầy đủ trước đó thì bỏ qua
            if (balanceExists && movementExists)
            {
                continue;
            }

            // Phát hiện dữ liệu không nhất quán
            if (balanceExists || movementExists)
            {
                throw new InvalidOperationException(
                    $"Opening inventory is inconsistent: {requestId}");
            }

            // Bước 1: Tạo tồn kho
            var balance = new InventoryBalance
            {
                StoreId = store.StoreId,
                ProductId = product.ProductId,
                QuantityOnHand = item.Quantity,
                UpdatedAt = now
            };

            db.InventoryBalances.Add(balance);

            // Lưu để SQL Server sinh InventoryBalanceId
            await db.SaveChangesAsync();

            // Bước 2: Ghi lịch sử nhập tồn
            db.StockMovements.Add(new StockMovement
            {
                InventoryBalanceId =
                    balance.InventoryBalanceId,

                MovementType = "OPENING",
                QuantityChange = item.Quantity,

                SourceType = "DEMO_SEED",
                SourceId = null,

                MovementRequestId = requestId,
                Reason = "Development opening inventory",

                CreatedAt = now,
                PerformedByUserId = null
            });

            await db.SaveChangesAsync();
        }

        // Chỉ xác nhận khi mọi thao tác thành công
        await transaction.CommitAsync();
    }

    public static async Task SeedInitialAdminAsync(
        RetailPosDbContext db,
        IPasswordHasher<User> passwordHasher,
        string userName,
        string password)
    {
        if (string.IsNullOrWhiteSpace(userName) ||
            string.IsNullOrWhiteSpace(password) ||
            password.Length < 12)
        {
            throw new InvalidOperationException(
                "Bootstrap ADMIN requires a username " +
                "and a password of at least 12 characters.");
        }

        // Không tạo trùng hoặc sửa tài khoản đã tồn tại
        bool userExists = await db.Users
            .AnyAsync(u => u.UserName == userName);

        if (userExists)
        {
            return;
        }

        // Tìm vai trò ADMIN
        var adminRole = await db.Roles.SingleAsync(
            r => r.RoleCode == "ADMIN" && r.IsActive);

        // Lấy hai cửa hàng Development
        var stores = await db.Stores
            .Where(s =>
                s.IsActive &&
                (s.StoreCode == "TW-001" ||
                 s.StoreCode == "VN-001"))
            .ToListAsync();

        if (stores.Count != 2)
        {
            throw new InvalidOperationException(
                "Both demo stores must exist before " +
                "creating the initial administrator.");
        }

        var now = DateTimeOffset.UtcNow;

        // Tạo đối tượng nhân viên
        var user = new User
        {
            UserName = userName,
            DisplayName = "Retail POS Administrator",
            Email = "posadmin@retailpos.invalid",
            PasswordHash = string.Empty,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        // Băm mật khẩu trước khi lưu
        user.PasswordHash = passwordHasher.HashPassword(
            user,
            password);

        // Tạo tài khoản và gán quyền trong cùng giao dịch
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        db.Users.Add(user);
        await db.SaveChangesAsync();

        // Gán ADMIN cho hai cửa hàng mẫu
        foreach (var store in stores)
        {
            db.UserStoreRoles.Add(new UserStoreRole
            {
                UserId = user.UserId,
                StoreId = store.StoreId,
                RoleId = adminRole.RoleId,
                AssignedAt = now,
                AssignedByUserId = null
            });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

}
