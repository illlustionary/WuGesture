using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using WuGesture.App;

namespace WuGesture.App.Configuration;

/// <summary>
/// WebDAV 密码的加密辅助：WebDAV 密码使用用户设置的加密密码经 PBKDF2-SHA256 派生密钥、AES-GCM 加密。
/// 加密密码本身使用 Windows DPAPI（当前用户）保护后保存在本机配置中，使自动备份和 WebDAV 操作无需再次输入；
/// 导出配置时会移除 DPAPI 保护的密钥，仅保留可被同一加密密码解密的密文。
/// </summary>
internal static class WebDavPasswordProtector
{
    public const string CipherPrefix = "wg-enc:v1:";
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Pbkdf2Iterations = 100_000;
    private const int CryptProtectUiForbidden = 0x1;

    public static bool IsEncryptedPayload(string? value)
    {
        return value is not null && value.StartsWith(CipherPrefix, StringComparison.Ordinal);
    }

    public static string Encrypt(string plaintext, string encryptionPassword)
    {
        if (string.IsNullOrEmpty(encryptionPassword))
        {
            throw new ArgumentException("加密密码不能为空。", nameof(encryptionPassword));
        }

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipherBytes = new byte[plaintextBytes.Length];
        var tag = new byte[TagSize];
        var key = DeriveKey(encryptionPassword, salt);
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintextBytes, cipherBytes, tag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }

        var payload = new byte[SaltSize + NonceSize + TagSize + cipherBytes.Length];
        salt.CopyTo(payload, 0);
        nonce.CopyTo(payload, SaltSize);
        tag.CopyTo(payload, SaltSize + NonceSize);
        cipherBytes.CopyTo(payload, SaltSize + NonceSize + TagSize);
        return CipherPrefix + Convert.ToBase64String(payload);
    }

    public static bool TryDecrypt(string payload, string encryptionPassword, out string plaintext)
    {
        plaintext = "";
        if (!IsEncryptedPayload(payload) || string.IsNullOrEmpty(encryptionPassword))
        {
            return false;
        }

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(payload[CipherPrefix.Length..]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (blob.Length < SaltSize + NonceSize + TagSize)
        {
            return false;
        }

        var salt = blob.AsSpan(0, SaltSize);
        var nonce = blob.AsSpan(SaltSize, NonceSize);
        var tag = blob.AsSpan(SaltSize + NonceSize, TagSize);
        var cipherBytes = blob.AsSpan(SaltSize + NonceSize + TagSize);
        var plainBytes = new byte[cipherBytes.Length];
        var key = DeriveKey(encryptionPassword, salt);
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
        }
        catch (CryptographicException)
        {
            CryptographicOperations.ZeroMemory(plainBytes);
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        plaintext = Encoding.UTF8.GetString(plainBytes);
        CryptographicOperations.ZeroMemory(plainBytes);
        return true;
    }

    public static string ProtectKey(string encryptionPassword)
    {
        if (string.IsNullOrEmpty(encryptionPassword))
        {
            throw new ArgumentException("加密密码不能为空。", nameof(encryptionPassword));
        }

        var bytes = Encoding.UTF8.GetBytes(encryptionPassword);
        try
        {
            return Convert.ToBase64String(ProtectBytes(bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public static bool TryUnprotectKey(string protectedKey, out string encryptionPassword)
    {
        encryptionPassword = "";
        if (string.IsNullOrWhiteSpace(protectedKey))
        {
            return false;
        }

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(protectedKey);
        }
        catch (FormatException)
        {
            return false;
        }

        if (!TryUnprotectBytes(blob, out var bytes))
        {
            return false;
        }

        try
        {
            encryptionPassword = Encoding.UTF8.GetString(bytes);
            return encryptionPassword.Length > 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>
    /// 在保存前整理 WebDAV 加密状态：编辑器传来的新加密密码立即用 DPAPI 保护，避免明文留在配置对象里；
    /// 关闭加密或缺少可用密钥时回退为明文保存，确保不会把用户以为已加密的密码以明文写盘。
    /// </summary>
    public static void PrepareSettings(WebDavUiSettings settings)
    {
        if (!settings.PasswordEncryptionEnabled)
        {
            settings.EncryptionKeyProtected = "";
            settings.EncryptionPassword = "";
            settings.CachedPasswordCiphertext = "";
            settings.CachedPasswordPlaintext = "";
            return;
        }

        if (!string.IsNullOrEmpty(settings.EncryptionPassword))
        {
            settings.EncryptionKeyProtected = ProtectKey(settings.EncryptionPassword);
            settings.EncryptionPassword = "";
            settings.CachedPasswordCiphertext = "";
            settings.CachedPasswordPlaintext = "";
        }

        if (string.IsNullOrWhiteSpace(settings.EncryptionKeyProtected) ||
            !TryUnprotectKey(settings.EncryptionKeyProtected, out _))
        {
            settings.PasswordEncryptionEnabled = false;
            settings.EncryptionKeyProtected = "";
            settings.EncryptionPassword = "";
            settings.CachedPasswordCiphertext = "";
            settings.CachedPasswordPlaintext = "";
        }
    }

    /// <summary>
    /// 从磁盘配置恢复时解密 WebDAV 密码。无法用当前用户的 DPAPI 密钥或加密密码解开时，
    /// 清空密码并关闭加密，避免把密文误当作明文继续使用或覆盖保存。
    /// </summary>
    public static void TryUnlockSettings(WebDavUiSettings settings)
    {
        // 持久化配置中的 encryptionPassword 只可能是手改/异常数据，加载时一律忽略。
        settings.EncryptionPassword = "";
        settings.CachedPasswordCiphertext = "";
        settings.CachedPasswordPlaintext = "";

        if (!settings.PasswordEncryptionEnabled)
        {
            settings.EncryptionKeyProtected = "";
            return;
        }

        if (string.IsNullOrEmpty(settings.Password))
        {
            if (string.IsNullOrWhiteSpace(settings.EncryptionKeyProtected) ||
                !TryUnprotectKey(settings.EncryptionKeyProtected, out _))
            {
                settings.PasswordEncryptionEnabled = false;
                settings.EncryptionKeyProtected = "";
            }

            return;
        }

        if (!TryUnprotectKey(settings.EncryptionKeyProtected, out var encryptionPassword) ||
            !TryDecrypt(settings.Password, encryptionPassword, out var plaintext))
        {
            AppLogger.Warning(
                "WebDavPasswordProtector",
                "webdav-password-unlock-failed",
                "Unable to decrypt the saved WebDAV password; clearing it and disabling password encryption.");
            settings.Password = "";
            settings.PasswordEncryptionEnabled = false;
            settings.EncryptionKeyProtected = "";
            return;
        }

        settings.CachedPasswordCiphertext = settings.Password;
        settings.CachedPasswordPlaintext = plaintext;
        settings.Password = plaintext;
    }

    /// <summary>
    /// 将 WebDAV 加密字段写入持久化 JSON 节点。调用前需要已执行 <see cref="PrepareSettings"/>。
    /// </summary>
    public static void WritePersistence(WebDavUiSettings settings, System.Text.Json.Nodes.JsonObject webDavNode)
    {
        webDavNode.Remove("encryptionPassword");
        if (!settings.PasswordEncryptionEnabled)
        {
            webDavNode.Remove("encryptionKeyProtected");
            return;
        }

        webDavNode["passwordEncryptionEnabled"] = true;
        webDavNode["encryptionKeyProtected"] = settings.EncryptionKeyProtected;

        if (string.IsNullOrEmpty(settings.Password))
        {
            webDavNode["password"] = "";
            return;
        }

        if (settings.CachedPasswordCiphertext.Length > 0 &&
            string.Equals(settings.CachedPasswordPlaintext, settings.Password, StringComparison.Ordinal))
        {
            webDavNode["password"] = settings.CachedPasswordCiphertext;
            return;
        }

        if (!TryUnprotectKey(settings.EncryptionKeyProtected, out var encryptionPassword))
        {
            throw new InvalidOperationException("无法读取 WebDAV 加密密钥，WebDAV 密码无法加密保存。");
        }

        var ciphertext = Encrypt(settings.Password, encryptionPassword);
        settings.CachedPasswordCiphertext = ciphertext;
        settings.CachedPasswordPlaintext = settings.Password;
        webDavNode["password"] = ciphertext;
    }

    private static byte[] DeriveKey(string encryptionPassword, ReadOnlySpan<byte> salt)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(encryptionPassword);
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(
                passwordBytes,
                salt,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                KeySize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static byte[] ProtectBytes(byte[] plaintext)
    {
        var inputPointer = Marshal.AllocHGlobal(plaintext.Length);
        try
        {
            Marshal.Copy(plaintext, 0, inputPointer, plaintext.Length);
            var input = new DataBlob { Size = plaintext.Length, Data = inputPointer };
            if (!CryptProtectData(
                    ref input,
                    "WuGesture WebDAV encryption key",
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out var output))
            {
                throw new CryptographicException($"DPAPI 加密失败（错误码 {Marshal.GetLastWin32Error()}）。");
            }

            try
            {
                var result = new byte[output.Size];
                Marshal.Copy(output.Data, result, 0, output.Size);
                return result;
            }
            finally
            {
                if (output.Data != IntPtr.Zero)
                {
                    LocalFree(output.Data);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }

    private static bool TryUnprotectBytes(byte[] blob, out byte[] plaintext)
    {
        plaintext = [];
        if (blob.Length == 0)
        {
            return false;
        }

        var inputPointer = Marshal.AllocHGlobal(blob.Length);
        try
        {
            Marshal.Copy(blob, 0, inputPointer, blob.Length);
            var input = new DataBlob { Size = blob.Length, Data = inputPointer };
            if (!CryptUnprotectData(
                    ref input,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    out var output))
            {
                return false;
            }

            try
            {
                plaintext = new byte[output.Size];
                Marshal.Copy(output.Data, plaintext, 0, output.Size);
                return true;
            }
            finally
            {
                if (output.Data != IntPtr.Zero)
                {
                    LocalFree(output.Data);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string? description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr prompt,
        int flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        IntPtr description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr prompt,
        int flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr memory);
}
