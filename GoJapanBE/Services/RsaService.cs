using System.Security.Cryptography;
using System.Text;

namespace GoJapanBE.Services;

public interface IRsaService
{
    string GetPublicKeyPem();
    string Decrypt(string cipherText);
}

public class RsaService : IRsaService, IDisposable
{
    private readonly RSA _rsa;

    public RsaService()
    {
        _rsa = RSA.Create(2048);
    }

    public string GetPublicKeyPem() => _rsa.ExportRSAPublicKeyPem();

    public string Decrypt(string cipherText)
    {
        if (string.IsNullOrWhiteSpace(cipherText))
            throw new CryptographicException("CipherText is empty.");

        var cipherBytes = Convert.FromBase64String(cipherText);
        var plainBytes = _rsa.Decrypt(cipherBytes, RSAEncryptionPadding.Pkcs1);
        return Encoding.UTF8.GetString(plainBytes);
    }

    public void Dispose() => _rsa.Dispose();
}
