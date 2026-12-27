public interface IDataProtectionService {
  string FilePrefix { get; }

  Task<byte[]> ProtectAsync(
    byte[] plaintext,
    CancellationToken cancellationToken = default);

  Task<byte[]> UnprotectAsync(
    byte[] protectedData,
    CancellationToken cancellationToken = default);
}
