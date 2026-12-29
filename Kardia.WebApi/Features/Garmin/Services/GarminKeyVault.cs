using System.Security.Cryptography;
using System.Text;
using Kardia.WebApi.Features.Push.Repositories;
using Microsoft.Extensions.Options;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>
/// Encrypts Garmin keys before they reach the database (AES-256-GCM, bound to the account). The encryption key is
/// derived from two halves kept apart: Kardia's own API key (from .env, never in the database) and a random value in
/// dbo.AppSecret. A copy of the database alone can't open a Garmin key. If KARDIA_API_KEY changes, saved keys no longer
/// open and Settings asks for a new one.
/// </summary>
/// <param name="secretRepository">Keeps the random half.</param>
/// <param name="options">The options (Kardia's API key).</param>
internal sealed class GarminKeyVault(ISecretRepository secretRepository, IOptions<KardiaOptions> options)
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    /// <summary>Encrypts a key.</summary>
    /// <param name="userId">The account it belongs to.</param>
    /// <param name="key">The key.</param>
    /// <returns>Base64 of nonce, tag and ciphertext.</returns>
    public async Task<string> ProtectAsync(Guid userId, string key)
    {
        var plain = Encoding.UTF8.GetBytes(key);
        var sealedKey = new byte[NonceSize + TagSize + plain.Length];
        RandomNumberGenerator.Fill(sealedKey.AsSpan(0, NonceSize));
        using var aes = new AesGcm(await MasterAsync(), TagSize);
        aes.Encrypt(sealedKey.AsSpan(0, NonceSize), plain, sealedKey.AsSpan(NonceSize + TagSize), sealedKey.AsSpan(NonceSize, TagSize), userId.ToByteArray());
        return Convert.ToBase64String(sealedKey);
    }

    /// <summary>Opens a key.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="cipher">What <see cref="ProtectAsync"/> returned.</param>
    /// <returns>The key, or null when it can't be opened.</returns>
    public async Task<string?> OpenAsync(Guid userId, string cipher)
    {
        try
        {
            var sealedKey = Convert.FromBase64String(cipher);
            if (sealedKey.Length <= NonceSize + TagSize)
            {
                return null;
            }

            var plain = new byte[sealedKey.Length - NonceSize - TagSize];
            using var aes = new AesGcm(await MasterAsync(), TagSize);
            aes.Decrypt(sealedKey.AsSpan(0, NonceSize), sealedKey.AsSpan(NonceSize + TagSize), sealedKey.AsSpan(NonceSize, TagSize), plain, userId.ToByteArray());
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return null;
        }
    }

    private async Task<byte[]> MasterAsync()
    {
        var salt = await secretRepository.EnsureAsync("garmin-vault", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(options.Value.ApiKey), 32, Convert.FromBase64String(salt), "kardia garmin key"u8.ToArray());
    }
}
