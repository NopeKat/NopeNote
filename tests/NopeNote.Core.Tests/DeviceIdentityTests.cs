using NopeNote.Core.Notes;
using Xunit;

namespace NopeNote.Core.Tests;

public class DeviceIdentityTests
{
    [Theory]
    [InlineData("a1b2c3d4")]
    [InlineData("00000000")]
    [InlineData("zzzzzzzz")]
    public void AcceptsEightLowercaseLettersOrDigits(string value)
    {
        Assert.True(DeviceIdentity.IsValid(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a1b2c3d")]
    [InlineData("a1b2c3d45")]
    [InlineData("A1B2C3D4")]
    [InlineData("a1b2c3d-")]
    public void RejectsAnythingElse(string? value)
    {
        Assert.False(DeviceIdentity.IsValid(value));
    }

    [Fact]
    public void GeneratesAValueThatValidates()
    {
        string first = DeviceIdentity.Generate();
        string second = DeviceIdentity.Generate();

        Assert.True(DeviceIdentity.IsValid(first));
        Assert.True(DeviceIdentity.IsValid(second));
        Assert.NotEqual(first, second);
    }
}
