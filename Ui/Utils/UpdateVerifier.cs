using System.Security.Cryptography;

namespace Ui.Utils;

/// <summary>
/// Проверка подлинности релиза. CI подписывает <c>SHA256SUMS.txt</c> закрытым ключом
/// (ECDSA P-256, секрет репозитория), а приложение сверяет подпись с открытым ключом,
/// вшитым в сборку. Сумма из файла сама по себе ловит только повреждение при загрузке:
/// подменивший архив подменил бы и её, а подделать подпись без закрытого ключа нельзя.
/// </summary>
public static class UpdateVerifier
{
    public const string PublicKeyResourceName = "update-signing.pub.pem";

    /// <summary>Открытый ключ из ресурсов сборки или <c>null</c>, если сборка без ключа.</summary>
    public static string? LoadEmbeddedPublicKey()
    {
        using var stream = typeof(UpdateVerifier).Assembly.GetManifestResourceStream(PublicKeyResourceName);
        if (stream == null)
            return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Подпись в формате DER, как её выдаёт <c>openssl dgst -sha256 -sign</c>.</summary>
    public static bool VerifySignature(byte[] data, byte[] signature, string publicKeyPem)
    {
        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);
            return ecdsa.VerifyData(
                data,
                signature,
                HashAlgorithmName.SHA256,
                DSASignatureFormat.Rfc3279DerSequence
            );
        }
        // Битый PEM даёт ArgumentException, а не CryptographicException.
        catch (Exception e) when (e is CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Сумма файла из вывода <c>sha256sum</c> или <c>null</c>, если записи нет.</summary>
    public static string? FindChecksum(string checksums, string assetName) =>
        checksums
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2 && parts[1].TrimStart('*') == assetName)
            .Select(parts => parts[0])
            .FirstOrDefault();

    public static async Task<bool> FileMatchesChecksumAsync(string filePath, string expectedHex)
    {
        await using var file = File.OpenRead(filePath);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
        return string.Equals(actual, expectedHex, StringComparison.OrdinalIgnoreCase);
    }
}
