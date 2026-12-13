using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.AuditLogs.DTOs;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class AuditLogQueryService : IAuditLogQueryService
{
    private readonly RetailPosDbContext _db;

    public AuditLogQueryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, AuditLogPagedResultDto? Data)> GetStoreAuditLogsAsync(
        string storeCode,
        int actingUserId,
        AuditLogQueryRequestDto query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || actingUserId <= 0)
        {
            return (false, "BAD_REQUEST", "Store code and acting user are required.", null);
        }

        int page = query.Page < 1 ? 1 : query.Page;
        int pageSize = query.PageSize < 1 ? 20 : Math.Min(query.PageSize, 100);

        if (query.From.HasValue && query.To.HasValue && query.From.Value > query.To.Value)
        {
            return (false, "BAD_REQUEST", "'From' date cannot be later than 'To' date.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == actingUserId
                  && access.StoreId == store.StoreId
                  && user.IsActive
                  && role.IsActive
                  && (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can view audit logs.", null);
        }

        var logsQuery =
            from log in _db.AuditLogs.AsNoTracking()
            join actor in _db.Users.AsNoTracking()
                on log.ActorUserId equals actor.UserId into actorGroup
            from actor in actorGroup.DefaultIfEmpty()
            where log.StoreId == store.StoreId
            select new
            {
                Log = log,
                ActorUserName = actor != null ? actor.UserName : null
            };

        if (!string.IsNullOrWhiteSpace(query.ActionCode))
        {
            string actionCode = query.ActionCode.Trim().ToUpperInvariant();
            logsQuery = logsQuery.Where(x => x.Log.ActionCode == actionCode);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            string entityType = query.EntityType.Trim();
            logsQuery = logsQuery.Where(x => x.Log.EntityType == entityType);
        }

        if (query.From.HasValue)
        {
            var fromVal = query.From.Value;
            logsQuery = logsQuery.Where(x => x.Log.OccurredAt >= fromVal);
        }

        if (query.To.HasValue)
        {
            var toVal = query.To.Value;
            logsQuery = logsQuery.Where(x => x.Log.OccurredAt <= toVal);
        }

        int totalCount = await logsQuery.CountAsync(cancellationToken);

        var items = await logsQuery
            .OrderByDescending(x => x.Log.OccurredAt)
            .ThenByDescending(x => x.Log.AuditLogId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AuditLogItemDto
            {
                AuditLogId = x.Log.AuditLogId,
                StoreCode = store.StoreCode,
                ActorUserId = x.Log.ActorUserId,
                ActorUserName = x.ActorUserName,
                ActionCode = x.Log.ActionCode,
                EntityType = x.Log.EntityType,
                EntityId = x.Log.EntityId,
                Outcome = x.Log.Outcome,
                DetailsJson = x.Log.DetailsJson,
                RequestId = x.Log.RequestId,
                OccurredAt = x.Log.OccurredAt
            })
            .ToListAsync(cancellationToken);

        return (true, "OK", null, new AuditLogPagedResultDto
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = items
        });
    }
}