using Shouldly;
using uchat_server.Domain.Common;
using uchat_server.Domain.Users;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Domain;

public sealed class UserTests
{
    [Fact]
    public void Create_WithValidInput_TrimsFieldsAndSucceeds()
    {
        var hash = TestFakers.PasswordHash();
        var publicKey = TestFakers.PublicKey();
        var encryptedPrivateKey = TestFakers.EncryptedPrivateKey();

        var result = User.Create(hash, $"  {publicKey}  ", $"  {encryptedPrivateKey}  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value.PasswordHash.ShouldBe(hash);
        result.Value.PublicKey.ShouldBe(publicKey);
        result.Value.EncryptedPrivateKey.ShouldBe(encryptedPrivateKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyPasswordHash_ReturnsEmptyPasswordHashError(string invalidHash)
    {
        var result = User.Create(
            invalidHash,
            TestFakers.PublicKey(),
            TestFakers.EncryptedPrivateKey());

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.EmptyPasswordHash);
    }

    [Fact]
    public void Create_ExceedingPasswordHashMaxLength_ReturnsPasswordHashTooLongError()
    {
        var tooLongHash = new string('h', DomainConstraints.PasswordHashMaxLength + 1);

        var result = User.Create(
            tooLongHash,
            TestFakers.PublicKey(),
            TestFakers.EncryptedPrivateKey());

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.PasswordHashTooLong);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyPublicKey_ReturnsEmptyPublicKeyError(string invalidPublicKey)
    {
        var result = User.Create(
            TestFakers.PasswordHash(),
            invalidPublicKey,
            TestFakers.EncryptedPrivateKey());

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.EmptyPublicKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyEncryptedPrivateKey_ReturnsEmptyEncryptedPrivateKeyError(string invalidEncryptedPrivateKey)
    {
        var result = User.Create(
            TestFakers.PasswordHash(),
            TestFakers.PublicKey(),
            invalidEncryptedPrivateKey);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.EmptyEncryptedPrivateKey);
    }

    [Fact]
    public void ChangePassword_UpdatesFieldsWithoutChangingPublicKey()
    {
        var user = TestFakers.CreateUser();
        var originalPublicKey = user.PublicKey;
        var newHash = TestFakers.PasswordHash();
        var newEncryptedPrivateKey = TestFakers.EncryptedPrivateKey();

        user.ChangePassword(newHash, newEncryptedPrivateKey).IsSuccess.ShouldBeTrue();

        user.PasswordHash.ShouldBe(newHash);
        user.EncryptedPrivateKey.ShouldBe(newEncryptedPrivateKey);
        user.PublicKey.ShouldBe(originalPublicKey);
    }

    [Fact]
    public void ChangePassword_ExceedingPasswordHashMaxLength_ReturnsPasswordHashTooLongError()
    {
        var user = TestFakers.CreateUser();
        var tooLongHash = new string('h', DomainConstraints.PasswordHashMaxLength + 1);

        var result = user.ChangePassword(tooLongHash, TestFakers.EncryptedPrivateKey());

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(UserErrors.PasswordHashTooLong);
    }
}
