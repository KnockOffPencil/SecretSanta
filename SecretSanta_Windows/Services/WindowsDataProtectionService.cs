using System.Security.Cryptography;

public sealed class WindowsDataProtectionService : IDataProtectionService {
  public string FilePrefix => "SecretSanta-DPAPI-v1\0";

  public Task<byte[]> ProtectAsync(
    byte[] plaintext,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(plaintext);
    cancellationToken.ThrowIfCancellationRequested();
    try {
      return Task.FromResult(ProtectedData.Protect(
        plaintext,
        null,
        DataProtectionScope.CurrentUser));
    } catch (CryptographicException exception) {
      throw new IOException("The data could not be encrypted.", exception);
    }
  }

  public Task<byte[]> UnprotectAsync(
    byte[] protectedData,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(protectedData);
    cancellationToken.ThrowIfCancellationRequested();
    try {
      return Task.FromResult(ProtectedData.Unprotect(
        protectedData,
        null,
        DataProtectionScope.CurrentUser));
    } catch (CryptographicException exception) {
      throw new System.Text.Json.JsonException(
        "The protected data could not be decrypted.",
        exception);
    }
  }
}
