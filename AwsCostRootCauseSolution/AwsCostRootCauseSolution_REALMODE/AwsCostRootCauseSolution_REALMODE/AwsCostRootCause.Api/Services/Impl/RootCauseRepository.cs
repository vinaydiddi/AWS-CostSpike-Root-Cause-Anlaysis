using AwsCostRootCause.Api.Data;
using AwsCostRootCause.Api.Domain;
using AwsCostRootCause.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AwsCostRootCause.Api.Services;

public class RootCauseRepository : IRootCauseRepository
{
    private readonly AppDbContext _db;

    public RootCauseRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task SaveRootCauseAsync(RootCause rootCause, CancellationToken ct = default)
    {
        _db.RootCauses.Add(rootCause);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RootCause>> GetLatestAsync(int count, CancellationToken ct = default)
    {
        return await _db.RootCauses
            .OrderByDescending(r => r.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
    }

    public async Task<RootCause?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        return await _db.RootCauses.FindAsync(new object?[] { id }, ct);
    }

    public IQueryable<RootCause> Query() => _db.RootCauses.AsQueryable();
}
