using DBus.Services.Secrets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace SecretSanta_avalonia.Services;

public sealed class LinuxDataProtectionService : IDataProtectionService {
  private const int NonceSize = 12;
  private const int TagSize = 16;
  private const int KeySize = 32;
  private static readonly Dictionary<string, string> KeyAttributes = new() {
    ["application"] = "SecretSanta",
    ["purpose"] = "data-encryption-key"
  };
  private readonly SemaphoreSlim _keyLock = new(1, 1);
  private byte[]? _key;

  public string FilePrefix => "SecretSanta-AESGCM-v1\0";

  public async Task<byte[]> ProtectAsync(
    byte[] plaintext,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(plaintext);
    var key = await GetKeyAsync(cancellationToken);
    var nonce = RandomNumberGenerator.GetBytes(NonceSize);
    var ciphertext = new byte[plaintext.Length];
    var tag = new byte[TagSize];
    using (var aes = new AesGcm(key, TagSize)) {
      aes.Encrypt(nonce, plaintext, ciphertext, tag);
    }
    CryptographicOperations.ZeroMemory(key);

    var result = new byte[NonceSize + ciphertext.Length + TagSize];
    nonce.CopyTo(result, 0);
    ciphertext.CopyTo(result, NonceSize);
    tag.CopyTo(result, NonceSize + ciphertext.Length);
    return result;
  }

  public async Task<byte[]> UnprotectAsync(
    byte[] protectedData,
    CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(protectedData);
    if (protectedData.Length < NonceSize + TagSize) {
      throw new System.Text.Json.JsonException("The encrypted data file is truncated.");
    }

    var key = await GetKeyAsync(cancellationToken);
    var plaintext = new byte[protectedData.Length - NonceSize - TagSize];
    var nonce = protectedData.AsSpan(0, NonceSize);
    var ciphertext = protectedData.AsSpan(
      NonceSize,
      protectedData.Length - NonceSize - TagSize);
    var tag = protectedData.AsSpan(
      protectedData.Length - TagSize,
      TagSize);
    try {
      using var aes = new AesGcm(key, TagSize);
      aes.Decrypt(nonce, ciphertext, tag, plaintext);
      return plaintext;
    } catch (CryptographicException exception) {
      throw new System.Text.Json.JsonException(
        "The encrypted data could not be authenticated.",
        exception);
    } finally {
      CryptographicOperations.ZeroMemory(key);
    }
  }

  private async Task<byte[]> GetKeyAsync(CancellationToken cancellationToken) {
    cancellationToken.ThrowIfCancellationRequested();
    await _keyLock.WaitAsync(cancellationToken);
    try {
      if (_key != null) {
        return _key.ToArray();
      }

      try {
        var service = await SecretService.ConnectAsync(EncryptionType.Dh);
        var collection = await service.GetDefaultCollectionAsync();
        if (collection == null) {
          throw new IOException(
            "No Secret Service default keyring is configured. Create and unlock a keyring, then retry.");
        }
        await collection.UnlockAsync();
        if (await collection.IsLockedAsync()) {
          throw new IOException(
            "The Secret Service keyring is locked. Unlock the keyring, then retry.");
        }

        var items = await collection.SearchItemsAsync(KeyAttributes);
        if (items.Length > 1) {
          throw new IOException("Multiple Secret Santa encryption keys were found in the keyring.");
        }

        byte[] key;
        if (items.Length == 1) {
          key = await items[0].GetSecretAsync();
        } else {
          key = RandomNumberGenerator.GetBytes(KeySize);
          var item = await collection.CreateItemAsync(
            "Secret Santa data encryption key",
            KeyAttributes,
            key,
            "application/octet-stream",
            true);
          if (item == null) {
            CryptographicOperations.ZeroMemory(key);
            throw new IOException(
              "The Secret Service did not save the encryption key. Unlock the keyring and retry.");
          }
        }

        if (key.Length != KeySize) {
          CryptographicOperations.ZeroMemory(key);
          throw new IOException("The Secret Service encryption key has an invalid length.");
        }

        _key = key.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        CryptographicOperations.ZeroMemory(key);
        return _key.ToArray();
      } catch (DBusExceptionBase exception) {
        throw new IOException(
          "Secret Service is unavailable. Ensure a D-Bus Secret Service such as GNOME Keyring or KWallet is running.",
          exception);
      }
    } finally {
      _keyLock.Release();
    }
  }
}
