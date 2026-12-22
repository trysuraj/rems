using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Rems.Core.Domain;
using Rems.SharedKernel.Abstractions;
using Rems.SharedKernel.Domain;

namespace Rems.Infrastructure.Persistence;

/// <summary>
/// Writes append-only, hash-chained audit evidence for every persisted change.
/// The interceptor runs after soft-delete conversion so a soft delete is recorded as
/// a "Deleted" action with the original values preserved.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser, IClock clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> MaskedProperties =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "PasswordHash", "SecurityStamp", "RowVersion",
            "IdentificationNumber", "Bvn", "TaxId"
        };

    public bool IsSuppressed { get; set; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (!IsSuppressed && eventData.Context is { } context)
        {
            await AddAuditEntriesAsync(context, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (!IsSuppressed && eventData.Context is { } context)
        {
            AddAuditEntries(context);
        }

        return base.SavingChanges(eventData, result);
    }

    private async Task AddAuditEntriesAsync(DbContext context, CancellationToken cancellationToken)
    {
        var entries = Collect(context);
        if (entries.Count == 0) return;

        var previousHash = await context.Set<AuditEntry>().AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Select(x => x.RowHash)
            .FirstOrDefaultAsync(cancellationToken) ?? "GENESIS";

        foreach (var entry in entries)
        {
            previousHash = AddEntry(context, entry, previousHash);
        }
    }

    private void AddAuditEntries(DbContext context)
    {
        var entries = Collect(context);
        if (entries.Count == 0) return;

        var previousHash = context.Set<AuditEntry>().AsNoTracking()
            .OrderByDescending(x => x.Id)
            .Select(x => x.RowHash)
            .FirstOrDefault() ?? "GENESIS";

        foreach (var entry in entries)
        {
            previousHash = AddEntry(context, entry, previousHash);
        }
    }

    private static List<EntityEntry<Entity>> Collect(DbContext context) =>
        context.ChangeTracker.Entries<Entity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

    private string AddEntry(DbContext context, EntityEntry<Entity> entry, string previousHash)
    {
        var entity = entry.Entity;
        var isNewlyDeleted = entry.State != EntityState.Added &&
                             entity.IsDeleted &&
                             !(bool)(entry.OriginalValues[nameof(Entity.IsDeleted)] ?? false);

        var action = entry.State switch
        {
            EntityState.Added => "Created",
            _ when isNewlyDeleted => "Deleted",
            EntityState.Deleted => "Deleted",
            _ => "Updated"
        };

        var oldValues = entry.State is EntityState.Added or EntityState.Unchanged
            ? null
            : Serialize(entry.OriginalValues);
        var newValues = entry.State == EntityState.Deleted
            ? null
            : Serialize(entry.CurrentValues);

        var changedColumns = entry.State == EntityState.Modified
            ? entry.Properties
                .Where(p => !Equals(p.OriginalValue, p.CurrentValue))
                .Select(p => p.Metadata.Name)
                .Where(n => !MaskedProperties.Contains(n))
                .ToArray()
            : [];

        var entityId = entry.Property("Id").CurrentValue?.ToString();
        var occurredAt = clock.UtcNow;
        var payload = string.Join('|',
            previousHash,
            occurredAt.ToString("O"),
            entry.Metadata.ClrType.FullName,
            entityId,
            action,
            oldValues,
            newValues);

        var rowHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

        var audit = new AuditEntry
        {
            OccurredAt = occurredAt,
            UserId = currentUser.UserId,
            UserEmail = currentUser.Email,
            Action = action,
            EntityName = entry.Metadata.ClrType.Name,
            EntityId = entityId,
            ModuleCode = ResolveModule(entry.Metadata.ClrType),
            OldValues = oldValues,
            NewValues = newValues,
            ChangedColumns = changedColumns.Length == 0 ? null : JsonSerializer.Serialize(changedColumns),
            IpAddress = currentUser.IpAddress,
            UserAgent = currentUser.UserAgent,
            CorrelationId = currentUser.CorrelationId,
            PrevHash = previousHash,
            RowHash = rowHash
        };

        context.Add(audit);
        return rowHash;
    }

    private static string Serialize(PropertyValues values)
    {
        var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in values.Properties)
        {
            if (MaskedProperties.Contains(property.Name)) continue;
            var value = values[property];
            if (value is byte[] bytes) value = Convert.ToBase64String(bytes);
            dictionary[property.Name] = value;
        }

        return JsonSerializer.Serialize(dictionary);
    }

    private static string ResolveModule(Type type)
    {
        var ns = type.Namespace ?? string.Empty;
        if (ns.Contains(".Properties", StringComparison.OrdinalIgnoreCase)) return "properties";
        if (ns.Contains(".Crm", StringComparison.OrdinalIgnoreCase)) return "crm";
        if (ns.Contains(".Customers", StringComparison.OrdinalIgnoreCase)) return "customers";
        if (ns.Contains(".Sales", StringComparison.OrdinalIgnoreCase)) return "sales";
        if (ns.Contains(".Reports", StringComparison.OrdinalIgnoreCase)) return "reports";
        if (ns.Contains(".Settings", StringComparison.OrdinalIgnoreCase)) return "settings";
        return "core";
    }
}
