using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace RememberPassword
{
    internal sealed class PasswordStore : IPasswordStore
    {
        private readonly string directory;
        private readonly Action<string> warn;
        private readonly Func<byte[], byte[], byte[]> protect;
        private readonly Func<byte[], byte[], byte[]> unprotect;

        internal PasswordStore(string directory, Action<string> warn,
            Func<byte[], byte[], byte[]> protect = null, Func<byte[], byte[], byte[]> unprotect = null)
        {
            this.directory = directory;
            this.warn = warn;
            this.protect = protect;
            this.unprotect = unprotect;
        }

        public bool IsPlaintext => protect == null;

        public string Read(string server)
        {
            try
            {
                byte[] key = KeyFor(server);
                byte[] data = File.ReadAllBytes(PathFor(key));
                byte[] password = IsPlaintext ? data : unprotect(data, key);
                return Encoding.UTF8.GetString(password);
            }
            catch (Exception error) when (error is FileNotFoundException || error is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                warn("Couldn't read the saved server password (" + error.GetType().Name + ").");
                return null;
            }
        }

        public void Save(string server, string password)
        {
            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            bool created = false;
            try
            {
                byte[] key = KeyFor(server);
                byte[] data = Encoding.UTF8.GetBytes(password);
                if (!IsPlaintext)
                    data = protect(data, key);

                string path = PathFor(key);
                Directory.CreateDirectory(directory);
                if (IsPlaintext)
                    SetPrivatePermissions(directory, 0x1C0); // 0700

                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    if (IsPlaintext)
                        SetPrivatePermissions(temporary, 0x180); // 0600
                    file.Write(data, 0, data.Length);
                }

                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            catch (Exception error) when (IsStorageError(error))
            {
                warn("Couldn't save the server password (" + error.GetType().Name + ").");
            }
            finally
            {
                if (created)
                    DeleteFile(temporary);
            }
        }

        public bool Forget(string server)
        {
            return DeleteFile(PathFor(KeyFor(server)));
        }

        private bool DeleteFile(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (DirectoryNotFoundException)
            {
                return true;
            }
            catch (Exception error) when (IsStorageError(error))
            {
                warn("Couldn't remove the password file (" + error.GetType().Name + ").");
                return false;
            }
        }

        private static byte[] KeyFor(string server)
        {
            using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(Encoding.UTF8.GetBytes(server));
        }

        private string PathFor(byte[] key) =>
            Path.Combine(directory, BitConverter.ToString(key).Replace("-", "") + (IsPlaintext ? ".txt" : ".bin"));

        private static void SetPrivatePermissions(string path, uint mode)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 || Chmod(path, mode) != 0)
                throw new IOException("Unable to set private permissions for password storage.");
        }

        [DllImport("libc", EntryPoint = "chmod")]
        private static extern int Chmod(string path, uint mode);

        private static bool IsStorageError(Exception error) =>
            error is IOException || error is UnauthorizedAccessException || error is CryptographicException
            || error is PlatformNotSupportedException || error is DllNotFoundException
            || error is EntryPointNotFoundException;
    }
}
