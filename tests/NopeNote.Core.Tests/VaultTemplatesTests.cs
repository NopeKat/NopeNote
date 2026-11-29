using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

public class VaultTemplatesTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    [Fact]
    public async Task SavingATemplateMakesItListAndReadBack()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await VaultTemplates.SaveAsync(store, "Meeting", "# Agenda\n");

            Assert.Equal(new[] { "Meeting" }, await VaultTemplates.ListAsync(store));
            Assert.Equal("# Agenda\n", await VaultTemplates.ReadAsync(store, "Meeting"));
        }
    }

    [Fact]
    public async Task SavingTheSameNameOverwrites()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await VaultTemplates.SaveAsync(store, "Meeting", "first");
            await VaultTemplates.SaveAsync(store, "Meeting", "second");

            Assert.Equal("second", await VaultTemplates.ReadAsync(store, "Meeting"));
            Assert.Single(await VaultTemplates.ListAsync(store));
        }
    }

    [Fact]
    public async Task NamesAreListedCaseInsensitivelySorted()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await VaultTemplates.SaveAsync(store, "beta", "b");
            await VaultTemplates.SaveAsync(store, "Alpha", "a");

            Assert.Equal(new[] { "Alpha", "beta" }, await VaultTemplates.ListAsync(store));
        }
    }

    [Fact]
    public async Task ReadingAnUnsafeNameReportsMissing()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await VaultTemplates.SaveAsync(store, "Meeting", "body");

            Assert.Null(await VaultTemplates.ReadAsync(store, "../Meeting"));
            Assert.Null(await VaultTemplates.ReadAsync(store, "../.nopenote"));
            Assert.Null(await VaultTemplates.ReadAsync(store, string.Empty));
            Assert.Null(await VaultTemplates.ReadAsync(store, "missing"));
        }
    }

    [Fact]
    public async Task AnEmptyNameCannotBeSaved()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => VaultTemplates.SaveAsync(store, "   ", "body"));
        }
    }

    [Fact]
    public async Task TemplatesLeftInTheOldFolderAreMovedOnFirstUse()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            fixture.Write(".templates/Legacy.md", "old body");

            Assert.Equal(new[] { "Legacy" }, await VaultTemplates.ListAsync(store));
            Assert.False(Directory.Exists(Path.Combine(fixture.Root, ".templates")));
            Assert.Equal("old body", await VaultTemplates.ReadAsync(store, "Legacy"));
        }
    }

    [Theory]
    [InlineData("Meeting", "Meeting")]
    [InlineData("  Meeting  ", "Meeting")]
    [InlineData("a/b", "a-b")]
    [InlineData("a:b*c?", "a-b-c-")]
    [InlineData("dots...", "dots")]
    public void SanitizeReplacesCharactersAndTrims(string name, string expected)
    {
        Assert.Equal(expected, VaultTemplates.SanitizeName(name));
    }

    [Fact]
    public void SanitizeCapsTheNameLength()
    {
        string sanitized = VaultTemplates.SanitizeName(new string('a', 200));

        Assert.Equal(80, sanitized.Length);
    }

    [Fact]
    public void SanitizeRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => VaultTemplates.SanitizeName(null!));
    }
}
