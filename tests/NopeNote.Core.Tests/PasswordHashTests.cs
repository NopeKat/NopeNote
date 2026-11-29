using NopeNote.Core.Security;
using System;
using Xunit;

namespace NopeNote.Core.Tests;

public class PasswordHashTests
{
    [Fact]
    public void CreateThenVerifyAcceptsTheSamePassword()
    {
        (string salt, string hash) = PasswordHash.Create("correct horse battery staple");

        Assert.True(PasswordHash.Verify("correct horse battery staple", salt, hash));
    }

    [Fact]
    public void VerifyRejectsAnotherPassword()
    {
        (string salt, string hash) = PasswordHash.Create("secret");

        Assert.False(PasswordHash.Verify("Secret", salt, hash));
        Assert.False(PasswordHash.Verify(string.Empty, salt, hash));
    }

    [Fact]
    public void EachCreateUsesAFreshSalt()
    {
        (string firstSalt, string firstHash) = PasswordHash.Create("secret");
        (string secondSalt, string secondHash) = PasswordHash.Create("secret");

        Assert.NotEqual(firstSalt, secondSalt);
        Assert.NotEqual(firstHash, secondHash);
        Assert.True(PasswordHash.Verify("secret", secondSalt, secondHash));
    }

    [Fact]
    public void VerifyReturnsFalseForMalformedSettings()
    {
        (string salt, string hash) = PasswordHash.Create("secret");

        Assert.False(PasswordHash.Verify("secret", "not base64!", hash));
        Assert.False(PasswordHash.Verify("secret", salt, "not base64!"));
        Assert.False(PasswordHash.Verify(null!, salt, hash));
    }
}
