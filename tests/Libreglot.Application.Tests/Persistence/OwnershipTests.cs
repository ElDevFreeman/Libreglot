using Libreglot.Application.Sync;
using Libreglot.Application.Abstractions;
using Libreglot.Domain.Entities;
using Libreglot.Domain.Enums;
using Libreglot.Infrastructure.Persistence.Sqlite;
using Libreglot.Infrastructure.Persistence.Sqlite.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Libreglot.Application.Tests.Persistence;

/// <summary>Each learner (account or guest) only sees their own progress, and a guest's moves on sign-in.</summary>
public abstract class OwnershipTests : IAsyncLifetime
{
    private TestDatabase _factory = default!;

    protected abstract bool Postgres { get; }

    public async Task InitializeAsync() => _factory = await TestDatabase.CreateAsync(Postgres);

    public async Task DisposeAsync()
    {
        if (_factory is not null) await _factory.DisposeAsync();
    }

    [SkippableFact]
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

    [SkippableFact]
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

    [SkippableFact]
    public async Task Review_items_are_saved_per_owner_and_move_on_sign_in()
    {
        var now = DateTime.UtcNow;
        var guest = new ReviewRepository(_factory, new FixedUser("g:1"), new LocalChanges());
        var ana = new ReviewRepository(_factory, new FixedUser("u:ana"), new LocalChanges());

        var apple = new ReviewItem("en-es", ReviewKind.Word, "apple", now);
        apple.Fail(now);
        await guest.SaveAsync(apple);
        apple.Pass(now);
        await guest.SaveAsync(apple);
        var shared = new ReviewItem("en-es", ReviewKind.Word, "house", now);
        await guest.SaveAsync(shared);
        var anaHouse = new ReviewItem("en-es", ReviewKind.Word, "house", now);
        anaHouse.Fail(now);
        anaHouse.Fail(now);
        await ana.SaveAsync(anaHouse);

        var saved = await guest.FindAsync("en-es", ReviewKind.Word, "apple");
        Assert.Equal(1, saved!.Repetitions);
        Assert.Empty(await new ReviewRepository(_factory, new FixedUser("g:2"), new LocalChanges()).GetByCourseAsync("en-es"));

        await new ProgressTransfer(_factory).TransferAsync("g:1", "u:ana");

        var items = await ana.GetByCourseAsync("en-es");
        Assert.Equal(2, items.Count);
        Assert.Equal(anaHouse.Ease, items.Single(i => i.Key == "house").Ease);
        Assert.Empty(await guest.GetByCourseAsync("en-es"));
    }

    [SkippableFact]
    public async Task Dates_come_back_as_utc()
    {
        var (sessions, _) = For("u:ana");
        var completed = new DateTime(2026, 3, 1, 22, 30, 0, DateTimeKind.Utc);
        await sessions.AddAsync(new PracticeSession("en-es", PracticeActivity.Dictation, 1, 1, completed));

        var saved = Assert.Single(await sessions.GetAllAsync());

        Assert.Equal(completed, saved.CompletedAtUtc);
        Assert.Equal(DateTimeKind.Utc, saved.CompletedAtUtc.Kind);
    }

    private (PracticeSessionRepository, SqlitePreferenceStore) For(string owner)
    {
        var user = new FixedUser(owner);
        return (new PracticeSessionRepository(_factory, user, new LocalChanges()), new SqlitePreferenceStore(_factory, user, new LocalChanges()));
    }

    private static PracticeSession Session(string course) => new(course, PracticeActivity.Dictation, 3, 5, DateTime.UtcNow);

    private sealed class FixedUser(string owner) : IUserContext
    {
        public ValueTask<string> GetOwnerIdAsync(CancellationToken ct = default) => ValueTask.FromResult(owner);
    }
}

public sealed class SqliteOwnershipTests : OwnershipTests
{
    protected override bool Postgres => false;
}

public sealed class PostgresOwnershipTests : OwnershipTests
{
    protected override bool Postgres => true;
}
