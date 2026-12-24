using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ShellGF.Runtime.Saving
{
    /// <summary>AES-256-CBC + HMAC-SHA256，使用独立密钥，先认证整个文件再解密。</summary>
    internal sealed class SaveCipher : IDisposable
    {
        private static readonly byte[] Header = { (byte)'S', (byte)'G', (byte)'F', (byte)'S', 1 };
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private const int IvSize = 16;
        private const int TagSize = 32;
        private readonly byte[] encryptionKey = new byte[32];
        private readonly byte[] authenticationKey = new byte[32];
        private bool disposed;

        internal SaveCipher(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new InvalidOperationException("总存档模板缺少加密密钥，请在编辑器创建并保存默认存档资产。");
            var bytes = Convert.FromBase64String(key);
            if (bytes.Length != 64) throw new InvalidOperationException("存档密钥配置无效，必须为 64 字节随机密钥。");
            Buffer.BlockCopy(bytes, 0, encryptionKey, 0, 32);
            Buffer.BlockCopy(bytes, 32, authenticationKey, 0, 32);
            Array.Clear(bytes, 0, bytes.Length);
        }

        internal byte[] Encrypt(string json)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SaveCipher));
            if (json == null) throw new ArgumentNullException(nameof(json));
            using (var aes = CreateAes())
            {
                aes.GenerateIV();
                var plain = Utf8.GetBytes(json);
                byte[] encrypted;
                try
                {
                    using (var transform = aes.CreateEncryptor())
                        encrypted = transform.TransformFinalBlock(plain, 0, plain.Length);
                }
                finally { Array.Clear(plain, 0, plain.Length); }
                var result = new byte[Header.Length + IvSize + encrypted.Length + TagSize];
                Buffer.BlockCopy(Header, 0, result, 0, Header.Length);
                Buffer.BlockCopy(aes.IV, 0, result, Header.Length, IvSize);
                Buffer.BlockCopy(encrypted, 0, result, Header.Length + IvSize, encrypted.Length);
                using (var hmac = new HMACSHA256(authenticationKey))
                {
                    var tag = hmac.ComputeHash(result, 0, result.Length - TagSize);
                    Buffer.BlockCopy(tag, 0, result, result.Length - TagSize, TagSize);
                }
                return result;
            }
        }

        internal string Decrypt(byte[] file)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SaveCipher));
            if (file == null) throw new ArgumentNullException(nameof(file));
            int prefixSize = Header.Length + IvSize;
            int encryptedSize = file.Length - prefixSize - TagSize;
            if (encryptedSize < 16 || encryptedSize % 16 != 0)
                throw new InvalidDataException("存档文件长度无效，可能已损坏。");
            for (int index = 0; index < Header.Length; index++)
                if (file[index] != Header[index]) throw new InvalidDataException("存档文件格式不受支持或已损坏。");

            using (var hmac = new HMACSHA256(authenticationKey))
            {
                var tag = hmac.ComputeHash(file, 0, file.Length - TagSize);
                int difference = 0;
                for (int index = 0; index < TagSize; index++)
                    difference |= tag[index] ^ file[file.Length - TagSize + index];
                if (difference != 0) throw new InvalidDataException("存档无法通过完整性校验，文件可能已损坏、被修改或密钥不匹配。");
            }

            using (var aes = CreateAes())
            {
                var iv = new byte[IvSize];
                Buffer.BlockCopy(file, Header.Length, iv, 0, IvSize);
                aes.IV = iv;
                byte[] plain;
                try
                {
                    using (var transform = aes.CreateDecryptor())
                        plain = transform.TransformFinalBlock(file, prefixSize, encryptedSize);
                }
                catch (CryptographicException error) { throw new InvalidDataException("存档解密失败。", error); }
                try { return Utf8.GetString(plain); }
                catch (DecoderFallbackException error) { throw new InvalidDataException("存档文本编码无效。", error); }
                finally { Array.Clear(plain, 0, plain.Length); }
            }
        }

        private Aes CreateAes()
        {
            var aes = Aes.Create();
            aes.Key = encryptionKey;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            return aes;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Array.Clear(encryptionKey, 0, encryptionKey.Length);
            Array.Clear(authenticationKey, 0, authenticationKey.Length);
        }
    }
}
