using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;
using System.Text;

namespace BrixCMS.Open.Services;

public class EncryptionService
{
    /// <summary>The value shipped in appsettings.json — public, so it protects nothing.</summary>
    // Split in two on purpose: "dotnet new" replaces the whole text with a generated key in every file,
    // and doing that here would make a new site refuse its own valid key outside Development.
    public const string PlaceholderKey = "BRIX_ENCRYPTION_KEY" + "_PLACEHOLDER";
    private const int MinKeyLength = 32;

    private readonly byte[] _key;

    public EncryptionService(IConfiguration config, IHostEnvironment env, ILogger<EncryptionService> logger)
    {
        var keyStr = config["EncryptionKey"];
        if (string.IsNullOrWhiteSpace(keyStr))
            throw new InvalidOperationException(
                "EncryptionKey is not configured. Set it in appsettings.json or user-secrets before starting.");

        if (keyStr == PlaceholderKey || keyStr.Length < MinKeyLength)
        {
            // Stored AI provider keys are only as secret as this value, and the placeholder is in the
            // public repo — refuse it anywhere but a developer machine.
            if (!env.IsDevelopment())
                throw new InvalidOperationException(
                    $"EncryptionKey is still the appsettings.json placeholder or shorter than {MinKeyLength} characters. " +
                    "Set a long random value (environment variable EncryptionKey, or user-secrets) before running outside Development. " +
                    "API keys saved under the old value can't be decrypted afterwards and have to be entered again.");

            logger.LogWarning("EncryptionKey is the placeholder or shorter than {Min} characters — acceptable for local development only.", MinKeyLength);
        }

        _key = SHA256.HashData(Encoding.UTF8.GetBytes(keyStr));
    }

    public (string EncryptedKey, string Iv, string AuthTag) Encrypt(string plaintext)
    {
        var iv = RandomNumberGenerator.GetBytes(12);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(iv, plaintextBytes, ciphertext, tag);

        return (
            Convert.ToHexString(ciphertext).ToLowerInvariant(),
            Convert.ToHexString(iv).ToLowerInvariant(),
            Convert.ToHexString(tag).ToLowerInvariant()
        );
    }

    public string Decrypt(string encryptedHex, string ivHex, string authTagHex)
    {
        var ciphertext = Convert.FromHexString(encryptedHex);
        var iv         = Convert.FromHexString(ivHex);
        var tag        = Convert.FromHexString(authTagHex);
        var plaintext  = new byte[ciphertext.Length];

        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(iv, ciphertext, tag, plaintext);

        return Encoding.UTF8.GetString(plaintext);
    }

    public string MaskKey(string key)
    {
        if (key.Length <= 8) return "****";
        return key[..4] + "..." + key[^4..];
    }
}
