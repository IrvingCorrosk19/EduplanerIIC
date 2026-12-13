using Microsoft.EntityFrameworkCore;
using SchoolManager.Helpers;
using SchoolManager.Models;

namespace SchoolManager.Tests;

public class SchoolTenantScopeTests
{
    private static readonly Guid SchoolA = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid SchoolB = Guid.Parse("22222222-2222-4222-8222-222222222002");

    private static SchoolDbContext Ctx()
    {
        var options = new DbContextOptionsBuilder<SchoolDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var ctx = new SchoolDbContext(options);
        ctx.Schools.AddRange(
            new School { Id = SchoolA, Name = "KS-QA-001", Address = "a", Phone = "1", IsActive = true },
            new School { Id = SchoolB, Name = "KS-QA-002", Address = "b", Phone = "2", IsActive = true });
        ctx.Users.AddRange(
            Staff(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001"), SchoolA, "admin", "Admin A", "QA-A"),
            Staff(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0002"), SchoolB, "admin", "Admin B", "QA-B"),
            Staff(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0003"), null, "superadmin", "Super", "QA-S"));
        ctx.SaveChanges();
        return ctx;
    }

    private static User Staff(Guid id, Guid? school, string role, string name, string document) => new()
    {
        Id = id,
        SchoolId = school,
        Name = name,
        LastName = "Sintetico",
        Email = document.ToLowerInvariant() + "@kronoschool.test",
        PasswordHash = "x",
        Role = role,
        DocumentId = document,
        CreatedAt = DateTime.UtcNow
    };

    [Fact]
    public async Task Admin_Todas_ListaSoloSuColegio_YNoAbreElOtro()
    {
        await using var ctx = Ctx();
        var actor = await ctx.Users.SingleAsync(u => u.DocumentId == "QA-A");

        Assert.True(SchoolTenantScope.AllowsSchoolFilter(actor, null));
        Assert.True(SchoolTenantScope.AllowsSchoolFilter(actor, SchoolA.ToString()));
        Assert.False(SchoolTenantScope.AllowsSchoolFilter(actor, SchoolB.ToString()));

        var people = await SchoolTenantScope.RestrictUsers(ctx.Users.AsNoTracking(), actor)
            .Select(u => u.DocumentId)
            .ToListAsync();
        Assert.Equal(new[] { "QA-A" }, people);

        var schools = await SchoolTenantScope.RestrictSchools(ctx.Schools.AsNoTracking(), actor)
            .Select(s => s.Name)
            .ToListAsync();
        Assert.Equal(new[] { "KS-QA-001" }, schools);
        Assert.True(SchoolTenantScope.CanAccessSchool(actor, SchoolA));
        Assert.False(SchoolTenantScope.CanAccessSchool(actor, SchoolB));
    }

    [Fact]
    public async Task AdminDelOtroColegio_QuedaFueraDelPrimero()
    {
        await using var ctx = Ctx();
        var actor = await ctx.Users.SingleAsync(u => u.DocumentId == "QA-B");
        var people = await SchoolTenantScope.RestrictUsers(ctx.Users.AsNoTracking(), actor)
            .Select(u => u.DocumentId)
            .ToListAsync();
        Assert.Equal(new[] { "QA-B" }, people);
        Assert.False(SchoolTenantScope.CanAccessSchool(actor, SchoolA));
        Assert.True(SchoolTenantScope.CanAccessSchool(actor, SchoolB));
    }

    [Fact]
    public async Task SuperAdmin_Todas_IncluyeAmbosColegios()
    {
        await using var ctx = Ctx();
        var actor = await ctx.Users.SingleAsync(u => u.DocumentId == "QA-S");
        Assert.True(SchoolTenantScope.AllowsSchoolFilter(actor, null));
        Assert.True(SchoolTenantScope.AllowsSchoolFilter(actor, SchoolA.ToString()));
        Assert.True(SchoolTenantScope.AllowsSchoolFilter(actor, SchoolB.ToString()));

        var people = await SchoolTenantScope.RestrictUsers(ctx.Users.AsNoTracking(), actor)
            .OrderBy(u => u.DocumentId)
            .Select(u => u.DocumentId)
            .ToListAsync();
        Assert.Equal(new[] { "QA-A", "QA-B", "QA-S" }, people);

        var schools = await SchoolTenantScope.RestrictSchools(ctx.Schools.AsNoTracking(), actor)
            .OrderBy(s => s.Name)
            .Select(s => s.Name)
            .ToListAsync();
        Assert.Equal(new[] { "KS-QA-001", "KS-QA-002" }, schools);
    }
}
