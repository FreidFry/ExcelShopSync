using System.Security.Cryptography;
using System.Text;
using Ui.Utils;

namespace Tests.Update
{
    public class UpdateVerifierTest
    {
        private static readonly byte[] Sums = Encoding.UTF8.GetBytes(
            "abc123  ExShSy-1.2.3-win-x64.zip\ndef456 *ExShSy-1.2.3-linux-x64.tar.gz\n"
        );

        private static (string PublicPem, byte[] Signature) Sign(byte[] data)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            // DER — тот же формат, что выдаёт openssl dgst -sign в CI.
            var signature = key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            return (key.ExportSubjectPublicKeyInfoPem(), signature);
        }

        [Fact]
        public void VerifySignature_ValidSignature_Accepted()
        {
            var (pem, signature) = Sign(Sums);
            Assert.True(UpdateVerifier.VerifySignature(Sums, signature, pem));
        }

        [Fact]
        public void VerifySignature_TamperedData_Rejected()
        {
            var (pem, signature) = Sign(Sums);
            var tampered = (byte[])Sums.Clone();
            tampered[0] ^= 1;
            Assert.False(UpdateVerifier.VerifySignature(tampered, signature, pem));
        }

        [Fact]
        public void VerifySignature_OtherKey_Rejected()
        {
            var (_, signature) = Sign(Sums);
            var (otherPem, _) = Sign(Sums);
            Assert.False(UpdateVerifier.VerifySignature(Sums, signature, otherPem));
        }

        [Fact]
        public void VerifySignature_GarbageKey_Rejected()
        {
            var (_, signature) = Sign(Sums);
            Assert.False(UpdateVerifier.VerifySignature(Sums, signature, "not a key"));
        }

        [Theory]
        [InlineData("ExShSy-1.2.3-win-x64.zip", "abc123")]
        [InlineData("ExShSy-1.2.3-linux-x64.tar.gz", "def456")]
        [InlineData("ExShSy-9.9.9-win-x64.zip", null)]
        public void FindChecksum_ParsesSha256SumOutput(string asset, string? expected)
        {
            Assert.Equal(expected, UpdateVerifier.FindChecksum(Encoding.UTF8.GetString(Sums), asset));
        }
    }
}
