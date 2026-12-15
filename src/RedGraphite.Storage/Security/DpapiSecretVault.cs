using System.Security.Cryptography;
using System.Text;
using RedGraphite.Core.Security;

namespace RedGraphite.Storage.Security;

public sealed class DpapiSecretVault : ISecretVault
{
    private readonly string _directory;

    public DpapiSecretVault(string? directory = null)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows DPAPI is required for this secret vault.");

        _directory = Path.GetFullPath(directory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RedGraphite", "Vault"));
        Directory.CreateDirectory(_directory);
    }

    public async Task<string> StoreAsync(string secret, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(secret);
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid().ToString("N");
        var plaintext = Encoding.UTF8.GetBytes(secret);
        byte[] protectedBytes;
        try
        {
            protectedBytes = ProtectedData.Protect(plaintext, null, DataProtectionScope.CurrentUser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }

        var target = GetPath(id);
        var temporary = target + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, protectedBytes, cancellationToken);
            File.Move(temporary, target, false);
            return id;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public async Task<string?> RetrieveAsync(string reference, CancellationToken cancellationToken = default)
    {
        var path = GetPath(reference);
        if (!File.Exists(path))
            return null;

        var protectedBytes = await File.ReadAllBytesAsync(path, cancellationToken);
        byte[] plaintext;
        try
        {
            plaintext = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
        }

        try
        {
            return Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public Task DeleteAsync(string reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = GetPath(reference);
        if (File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    private string GetPath(string reference)
    {
        if (!Guid.TryParseExact(reference, "N", out _))
            throw new ArgumentException("Invalid secret reference.", nameof(reference));
        return Path.Combine(_directory, reference + ".dpapi");
    }
}
