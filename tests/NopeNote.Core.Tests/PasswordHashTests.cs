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

    [Fact]
    public void VerifyRejectsMissingCredentials()
    {
        // 空 Base64 会解出空数组，空对空比较相等，所以必须先挡在算法之前。
        Assert.False(PasswordHash.Verify("secret", null, null));
        Assert.False(PasswordHash.Verify("secret", string.Empty, string.Empty));
        Assert.False(PasswordHash.Verify("secret", "   ", "   "));
        Assert.False(PasswordHash.Verify(string.Empty, string.Empty, string.Empty));
        Assert.False(PasswordHash.Verify("secret", Convert.ToBase64String(Array.Empty<byte>()), string.Empty));
    }
}
