using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Application.Tests.Persistence;

/// <summary>Each learner (account or guest) only sees their own progress, and a guest's moves on sign-in.</summary>
public sealed class OwnershipTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"libreglot-test-{Guid.NewGuid():N}.db");
    private Factory _factory = default!;

    public async Task InitializeAsync()
    {
        _factory = new Factory(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={_path};Pooling=False").Options);
        await using var db = _factory.CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync()
    {
        File.Delete(_path);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Sessions_and_preferences_are_kept_per_owner()
    {
        var (anaSessions, anaPrefs) = For("u:ana");
        var (guestSessions, guestPrefs) = For("g:1");

        await anaSessions.AddAsync(Session("en-es"));
        await anaPrefs.SetAsync("course", "fr-es");
        await guestPrefs.SetAsync("course", "en-es");

        Assert.Single(await anaSessions.GetAllAsync());
        Assert.Empty(await guestSessions.GetAllAsync());
        Assert.Equal("fr-es", await anaPrefs.GetAsync("course"));
        Assert.Equal("en-es", await guestPrefs.GetAsync("course"));
    }

    [Fact]
    public async Task Signing_in_moves_the_guest_progress_without_overwriting_the_account_choices()
    {
        var (guestSessions, guestPrefs) = For("g:1");
        var (anaSessions, anaPrefs) = For("u:ana");
        await guestSessions.AddAsync(Session("en-es"));
        await guestSessions.AddAsync(Session("fr-es"));
        await guestPrefs.SetAsync("course", "en-es");
        await guestPrefs.SetAsync("sound", "off");
        await anaSessions.AddAsync(Session("en-es"));
        await anaPrefs.SetAsync("course", "fr-es");

        await new ProgressTransfer(_factory).TransferAsync("g:1", "u:ana");

        Assert.Equal(3, (await anaSessions.GetAllAsync()).Count);
        Assert.Empty(await guestSessions.GetAllAsync());
        Assert.Equal("fr-es", await anaPrefs.GetAsync("course"));
        Assert.Equal("off", await anaPrefs.GetAsync("sound"));
        Assert.Null(await guestPrefs.GetAsync("course"));
    }

    private (PracticeSessionRepository, SqlitePreferenceStore) For(string owner)
    {
        var user = new FixedUser(owner);
        return (new PracticeSessionRepository(_factory, user), new SqlitePreferenceStore(_factory, user));
    }

    private static PracticeSession Session(string course) => new(course, PracticeActivity.Dictation, 3, 5, DateTime.UtcNow);

    private sealed class FixedUser(string owner) : IUserContext
    {
        public ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default) => ValueTask.FromResult(owner);
    }

    private sealed class Factory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(options);
    }
}
