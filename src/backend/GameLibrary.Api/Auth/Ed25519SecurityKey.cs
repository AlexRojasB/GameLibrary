using Microsoft.IdentityModel.Tokens;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace GameLibrary.Api.Auth;

/// <summary>
/// Public Ed25519 key that plugs verification into Microsoft.IdentityModel. It cannot sign.
/// </summary>
internal sealed class Ed25519SecurityKey : AsymmetricSecurityKey
{
    internal const string EdDsa = "EdDSA";
    private readonly Ed25519PublicKeyParameters _publicKey;

    internal Ed25519SecurityKey(string keyId, byte[] publicKey)
    {
        _publicKey = new Ed25519PublicKeyParameters(publicKey);
        KeyId = keyId;
        CryptoProviderFactory = new CryptoProviderFactory
        {
            CustomCryptoProvider = new Provider(),
            CacheSignatureProviders = false,
        };
    }

    public override int KeySize => 256;
    public override PrivateKeyStatus PrivateKeyStatus => PrivateKeyStatus.DoesNotExist;
    [Obsolete("Use PrivateKeyStatus.")]
    public override bool HasPrivateKey => false;

    internal static Ed25519SecurityKey? TryCreate(JsonWebKey key)
    {
        if (key.Kty != "OKP" || key.Crv != "Ed25519" || string.IsNullOrEmpty(key.Kid) || string.IsNullOrEmpty(key.X))
            return null;
        try
        {
            var bytes = Base64UrlEncoder.DecodeBytes(key.X);
            return bytes.Length == Ed25519PublicKeyParameters.KeySize ? new Ed25519SecurityKey(key.Kid, bytes) : null;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            return null;
        }
    }

    private sealed class Provider : ICryptoProvider
    {
        public bool IsSupportedAlgorithm(string algorithm, params object[] args) =>
            algorithm == EdDsa && args is [Ed25519SecurityKey, ..];

        public object Create(string algorithm, params object[] args) =>
            IsSupportedAlgorithm(algorithm, args)
                ? new Verifier((Ed25519SecurityKey)args[0])
                : throw new NotSupportedException("Only Ed25519 verification is supported.");

        public void Release(object cryptoInstance) => (cryptoInstance as IDisposable)?.Dispose();
    }

    private sealed class Verifier(Ed25519SecurityKey key) : SignatureProvider(key, EdDsa)
    {
        public override byte[] Sign(byte[] input) => throw new NotSupportedException("This key only verifies.");

        public override bool Verify(byte[] input, byte[] signature) =>
            Verify(input, 0, input.Length, signature, 0, signature.Length);

        public override bool Verify(byte[] input, int inputOffset, int inputLength,
            byte[] signature, int signatureOffset, int signatureLength)
        {
            var signer = new Ed25519Signer();
            signer.Init(forSigning: false, key._publicKey);
            signer.BlockUpdate(input, inputOffset, inputLength);
            return signer.VerifySignature(signature.AsSpan(signatureOffset, signatureLength).ToArray());
        }

        protected override void Dispose(bool disposing) { }
    }
}
