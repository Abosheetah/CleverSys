using CleverSys.Application.Features.Backup;

namespace CleverSys.CostFlow.Tests;

/// <summary>
/// سياسة الاحتفاظ بالنسخ الاحتياطية: تحتفظ بالأحدث، ولا تمس أحدث نسخة أبداً
/// حتى لو المستخدم قلّل العدد لـ ١ أو صفر.
/// </summary>
public sealed class BackupRetentionPolicyTests
{
    private sealed record FakeBackup(string Name, DateTime CreatedAt);

    private static List<FakeBackup> MakeBackups(int count)
    {
        var start = new DateTime(2026, 1, 1, 9, 0, 0);
        return Enumerable.Range(0, count)
            .Select(i => new FakeBackup($"backup-{i}.bak", start.AddDays(i)))
            .ToList();
    }

    [Fact]
    public void KeepsTheNewestAndDeletesTheRestBeyondTheLimit()
    {
        var backups = MakeBackups(40);

        var obsolete = BackupRetentionPolicy.SelectForDeletion(backups, 30, b => b.CreatedAt);

        Assert.Equal(10, obsolete.Count);
        Assert.DoesNotContain(obsolete, b => b.Name == "backup-39.bak");
        Assert.Contains(obsolete, b => b.Name == "backup-0.bak");
    }

    [Fact]
    public void DoesNothingWhenCountIsWithinTheLimit()
    {
        var backups = MakeBackups(5);

        var obsolete = BackupRetentionPolicy.SelectForDeletion(backups, 30, b => b.CreatedAt);

        Assert.Empty(obsolete);
    }

    [Fact]
    public void LoweringTheLimitToZeroStillKeepsTheNewestCopy()
    {
        var backups = MakeBackups(3);

        var obsolete = BackupRetentionPolicy.SelectForDeletion(backups, 0, b => b.CreatedAt);

        Assert.Equal(2, obsolete.Count);
        Assert.DoesNotContain(obsolete, b => b.Name == "backup-2.bak");
    }

    [Fact]
    public void EmptyFolderDeletesNothing()
    {
        var obsolete = BackupRetentionPolicy.SelectForDeletion(Array.Empty<FakeBackup>(), 30, b => b.CreatedAt);

        Assert.Empty(obsolete);
    }

    [Fact]
    public void OrderComesFromCreationTimeNotFromListOrder()
    {
        var backups = new List<FakeBackup>
        {
            new("old.bak", new DateTime(2026, 1, 1)),
            new("newest.bak", new DateTime(2026, 3, 1)),
            new("middle.bak", new DateTime(2026, 2, 1)),
        };

        var obsolete = BackupRetentionPolicy.SelectForDeletion(backups, 1, b => b.CreatedAt);

        Assert.Equal(2, obsolete.Count);
        Assert.DoesNotContain(obsolete, b => b.Name == "newest.bak");
    }
}
