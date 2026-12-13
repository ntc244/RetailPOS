using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Tests;

public sealed class SqliteTestDbContext : RetailPosDbContext
{
    public SqliteTestDbContext(DbContextOptions<RetailPosDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                var columnType = property.GetColumnType();
                if (!string.IsNullOrEmpty(columnType) &&
                    (columnType.Contains("(max)", StringComparison.OrdinalIgnoreCase) ||
                     columnType.Equals("rowversion", StringComparison.OrdinalIgnoreCase)))
                {
                    property.SetColumnType(null);
                }
            }

            // SQLite không tự sinh giá trị cho cột rowversion như SQL Server
            var rowVersion = entityType.FindProperty("RowVersion");
            if (rowVersion is not null && rowVersion.ClrType == typeof(byte[]))
            {
                rowVersion.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                rowVersion.SetDefaultValue(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });
            }

            // Gỡ bỏ Check Constraint dùng cú pháp SQL Server (N'...', ISJSON...) khi chạy trên SQLite
            foreach (var constraint in entityType.GetCheckConstraints().ToList())
            {
                entityType.RemoveCheckConstraint(constraint.Name);
            }
        }
    }
}

public sealed class TestDatabaseScope : IAsyncDisposable
{
    public SqliteConnection Connection { get; }
    public RetailPosDbContext Db { get; }

    public TestDatabaseScope(SqliteConnection connection, RetailPosDbContext db)
    {
        Connection = connection;
        Db = db;
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await Connection.DisposeAsync();
    }
}

public static class TestDbContextFactory
{
    public static async Task<TestDatabaseScope> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        // Đăng ký hàm ISJSON cho Check Constraint của bảng AuditLogs
        connection.CreateFunction("ISJSON", (string? value) =>
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0;

            try
            {
                using var _ = JsonDocument.Parse(value);
                return 1;
            }
            catch
            {
                return 0;
            }
        });

        var options = new DbContextOptionsBuilder<RetailPosDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new SqliteTestDbContext(options);
        await db.Database.EnsureCreatedAsync();

        return new TestDatabaseScope(connection, db);
    }
}