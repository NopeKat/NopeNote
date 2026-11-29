using NopeNote.Core.Vault;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace NopeNote.Core.Tests;

/// <summary>
/// 校验器是用户排查仓库问题的唯一手段。它该报的是能造成数据错乱的事，
/// 不该把正常状态也标成错误，否则报告就是噪音。
/// </summary>
public class ValidatorTests
{
    private static async Task<(VaultFixture Fixture, IVaultStore Store)> OpenAsync()
    {
        VaultFixture fixture = new();
        VaultOpenResult opened = await VaultStoreFactory.OpenAsync(fixture.Root);
        Assert.Equal(VaultOpenStatus.Opened, opened.Status);
        return (fixture, opened.Store!);
    }

    private static VaultValidationIssue Single(VaultValidationReport report, string code)
        => Assert.Single(report.Issues, issue => issue.Code == code);

    [Fact]
    public async Task AHealthyVaultReportsNothing()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.True(report.IsValid);
            Assert.Empty(report.Issues);
        }
    }

    [Fact]
    public async Task ANoteThatIsBothLiveAndTrashedIsAnError()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.NoteId;
            fixture.Write($".trash/{id:D}.md", TrashedText(id));

            VaultValidationReport report = VaultValidator.Validate(store);

            VaultValidationIssue issue = Single(report, "ID_IN_BOTH");
            Assert.Equal(VaultIssueSeverity.Error, issue.Severity);
            Assert.False(report.IsValid);
        }
    }

    [Fact]
    public async Task ATrashEntryWithoutDeletedAtIsAnError()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            Guid id = VaultFixture.SecondNoteId;
            File.Delete(Path.Combine(fixture.Root, ".vault", "notes", $"{id:D}.md"));
            fixture.Write($".trash/{id:D}.md", fixture.NoteText(id, body: "orphaned in trash"));

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Error, Single(report, "TRASH_MISSING_DELETED_AT").Severity);
        }
    }

    [Fact]
    public async Task ATambushedAttachmentNameIsAnError()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string fakeHash = new('0', 64);
            fixture.Write($".vault/atts/{fakeHash}.png", "these bytes are not the hash");

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Error, Single(report, "ATT_HASH_MISMATCH").Severity);
            Assert.False(report.IsValid);
        }
    }

    [Fact]
    public async Task AReferencedAttachmentThatIsMissingIsAnError()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string missing = new string('a', 64);
            fixture.Write(
                $".vault/notes/{VaultFixture.NoteId:D}.md",
                fixture.NoteText(VaultFixture.NoteId, body: $"![shot](../atts/{missing}.png)"));

            VaultValidationReport report = VaultValidator.Validate(store);

            VaultValidationIssue issue = Single(report, "ATT_MISSING");
            Assert.Equal(VaultIssueSeverity.Error, issue.Severity);
            Assert.Contains(missing, issue.RelativePath);
        }
    }

    [Fact]
    public async Task AnUnreferencedAttachmentIsOnlyInformational()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string name = HashOf("nobody points here") + ".png";
            fixture.Write($".vault/atts/{name}", "nobody points here");

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Info, Single(report, "ATT_ORPHAN").Severity);
            Assert.True(report.IsValid);
        }
    }

    [Fact]
    public async Task AReferencedAttachmentIsNotReportedAtAll()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string content = "a real picture";
            string name = HashOf(content) + ".png";
            fixture.Write($".vault/atts/{name}", content);
            fixture.Write(
                $".vault/notes/{VaultFixture.NoteId:D}.md",
                fixture.NoteText(VaultFixture.NoteId, body: $"![shot](../atts/{name})"));

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Empty(report.Issues);
        }
    }

    [Fact]
    public async Task AStrayFileInTheRootIsOnlyAWarning()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            fixture.Write("notes-backup.txt", "stray");

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Warning, Single(report, "UNEXPECTED_ROOT_ENTRY").Severity);
            Assert.True(report.IsValid);
        }
    }

    [Fact]
    public async Task AFileThatIsNotANoteIsNamedButNotParsed()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            fixture.Write(".vault/notes/ideas.md", "just text");

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Warning, Single(report, "EXTERNAL_FILE").Severity);
            Assert.DoesNotContain(report.Issues, issue => issue.Code == "NOTE_PARSE_ERROR");
        }
    }

    [Fact]
    public async Task ACrlfNoteIsFlaggedButTheReportStaysValid()
    {
        (VaultFixture fixture, IVaultStore store) = await OpenAsync();
        using (fixture)
        {
            string text = fixture.NoteText(VaultFixture.NoteId, body: "line one\r\nline two");
            File.WriteAllText(
                Path.Combine(fixture.Root, ".vault", "notes", $"{VaultFixture.NoteId:D}.md"),
                text,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            VaultValidationReport report = VaultValidator.Validate(store);

            Assert.Equal(VaultIssueSeverity.Warning, Single(report, "CRLF_LINE_ENDING").Severity);
            Assert.True(report.IsValid);
        }
    }

    private static string HashOf(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static string TrashedText(Guid id) => $"""
        ---
        id: {id:D}
        created: 2026-11-21T09:00:00Z
        updated: 2026-11-21T09:10:00Z
        title: Trashed note
        tags: []
        pinned: false
        deletedAt: 2026-11-21T10:00:00Z
        ---

        Body text.
        """;
}
