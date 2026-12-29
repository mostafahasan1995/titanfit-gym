using System.Security.Cryptography;
using System.Text.Json;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Services;
using Gym.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gym.Tests.Messages;

/// <summary>The password of the Syriatel account: encrypted for its own purpose, and in no text that anybody could store or show.</summary>
public class SmsSecretTests
{
    private const string Password = "S3cret&Word";

    [Fact]
    public void The_password_is_encrypted_and_only_this_key_reads_it()
    {
        var cipher = new FingerprintCipher(RandomNumberGenerator.GetBytes(32));
        var stored = cipher.ProtectText(Password, "sms");
        Assert.Equal(-1, stored.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(Password)));
        Assert.NotEqual(stored, cipher.ProtectText(Password, "sms"));
        Assert.Equal(Password, cipher.TryUnprotectText(stored, "sms"));

        // Another purpose, another PC, damaged bytes: no password, and no exception.
        Assert.Null(cipher.TryUnprotectText(stored, "other"));
        Assert.Null(new FingerprintCipher(RandomNumberGenerator.GetBytes(32)).TryUnprotectText(stored, "sms"));
        stored[^1] ^= 1;
        Assert.Null(cipher.TryUnprotectText(stored, "sms"));
        Assert.Null(cipher.TryUnprotectText([], "sms"));
        Assert.Null(cipher.TryUnprotectText(null, "sms"));
    }

    [Fact]
    public void Nothing_that_is_printed_has_it()
    {
        var request = new SaveSmsSettingsRequest(true, false, "user", Password, "SENDER", SmsWay.Template, new TimeOnly(9, 0), new TimeOnly(21, 0), 0);
        Assert.DoesNotContain(Password, request.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Password, new SmsAccount("user", Password, "SENDER").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("password\"", JsonSerializer.Serialize(new SmsSettingsDto(
            true, false, "user", true, false, "SENDER", SmsWay.Template, new TimeOnly(9, 0), new TimeOnly(21, 0), 0, new SmsGateway { PasswordParameter = "x" }, null, null, null, null)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_server_that_is_not_there_is_no_connection_and_gives_no_address_away()
    {
        // A port of this PC where nothing listens.
        var caller = new SmsCaller(NullLogger<SmsCaller>.Instance);
        var gateway = new SmsGateway { BaseAddress = "https://localhost:1/API/", TimeoutSeconds = 5 };
        var call = await caller.CheckAccountAsync(gateway, new SmsAccount("user", Password, "SENDER"), null, CancellationToken.None);
        Assert.Equal((SmsCallEnd.NotSent, (SmsError?)SmsError.NoConnection), (call.End, call.Error));
        Assert.DoesNotContain(Password, call.ToString(), StringComparison.Ordinal);
    }
}
