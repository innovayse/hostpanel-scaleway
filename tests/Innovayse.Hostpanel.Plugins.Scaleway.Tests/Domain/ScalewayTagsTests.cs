using Innovayse.Hostpanel.Plugins.Scaleway.Domain;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Tests.Domain;

/// <summary>
/// The service tag and the SSH key tag.
/// </summary>
public sealed class ScalewayTagsTests
{
    /// <summary>
    /// The service tag names the service, and only the exact tag of the same service makes the server its own.
    /// </summary>
    [Fact]
    public void ServiceTag_IdentifiesTheServiceExactly()
    {
        Assert.Equal("hostpanel-service-42", ScalewayTags.ForService(42));
        Assert.True(ScalewayTags.IsOwnedBy(["x", "hostpanel-service-42"], 42));
        Assert.False(ScalewayTags.IsOwnedBy(["hostpanel-service-420"], 42));
        Assert.False(ScalewayTags.IsOwnedBy(["HOSTPANEL-SERVICE-42"], 42));
    }

    /// <summary>
    /// A key becomes the documented <c>AUTHORIZED_KEY</c> tag with an underscore for the space and no comment.
    /// </summary>
    [Fact]
    public void KeyTag_IsTypeUnderscoreBodyWithoutComment()
    {
        var tag = ScalewayTags.ForAuthorizedKey("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIabc+/= someone@example.test");

        Assert.Equal("AUTHORIZED_KEY=ssh-ed25519_AAAAC3NzaC1lZDI1NTE5AAAAIabc+/=", tag);
    }

    /// <summary>
    /// A text that is not one OpenSSH public key on one line gives no tag.
    /// </summary>
    /// <param name="key">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("ssh-ed25519")]
    [InlineData("ssh-dss AAAAB3NzaC1kc3M")]
    [InlineData("ssh-ed25519 AAAA_bad")]
    [InlineData("ssh-ed25519 AAAA comment more words")]
    [InlineData("ssh-ed25519 AAAA\nssh-rsa BBBB")]
    public void KeyTag_NotAKey_IsNull(string key)
    {
        Assert.Null(ScalewayTags.ForAuthorizedKey(key));
    }
}
