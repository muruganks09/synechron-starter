using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CardControlApi;

public sealed class PanDecrypter
{
    private readonly RSA _rsa = RSA.Create();
    private readonly string _keyId;

    public PanDecrypter(IConfiguration configuration)
    {
        var section = configuration.GetSection("Encryption");
        _keyId = section["KeyId"] ?? throw new InvalidOperationException("Encryption:KeyId is required.");
        var path = section["PrivateKeyPath"] ?? throw new InvalidOperationException("Encryption:PrivateKeyPath is required.");
        var resolved = Path.IsPathRooted(path) ? Path.GetFullPath(path) : FindRelativeKey(path);
        if (resolved is null)
            throw new InvalidOperationException("The configured private key was not found.");
        _rsa.ImportFromPem(File.ReadAllText(resolved));
    }

    private static string? FindRelativeKey(string path)
    {
        var candidates = new[]
        {
            Path.GetFullPath(path),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", path)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", path))
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public string Decrypt(string compactJwe)
    {
        var parts = compactJwe.Split('.');
        if (parts.Length != 5)
            throw new FormatException("Compact JWE must contain five parts.");

        using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
        var header = document.RootElement;
        if (!header.TryGetProperty("alg", out var alg) || alg.GetString() != "RSA-OAEP-256")
            throw new CryptographicException("Unsupported JWE algorithm.");
        if (!header.TryGetProperty("enc", out var enc) || enc.GetString() != "A256GCM")
            throw new CryptographicException("Unsupported JWE encryption.");
        if (!header.TryGetProperty("kid", out var kid) || kid.GetString() != _keyId)
            throw new CryptographicException("Unknown JWE key.");

        var cek = _rsa.Decrypt(Base64Url.DecodeFromChars(parts[1]), RSAEncryptionPadding.OaepSHA256);
        try
        {
            var iv = Base64Url.DecodeFromChars(parts[2]);
            var ciphertext = Base64Url.DecodeFromChars(parts[3]);
            var tag = Base64Url.DecodeFromChars(parts[4]);
            if (cek.Length != 32 || iv.Length != 12 || tag.Length != 16)
                throw new CryptographicException("Invalid JWE component length.");

            var plaintext = new byte[ciphertext.Length];
            using var aes = new AesGcm(cek, 16);
            aes.Decrypt(iv, ciphertext, tag, plaintext, Encoding.ASCII.GetBytes(parts[0]));
            var result = Encoding.UTF8.GetString(plaintext);
            CryptographicOperations.ZeroMemory(plaintext);
            return result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(cek);
        }
    }
}
