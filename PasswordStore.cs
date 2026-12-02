using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RememberPassword
{
    internal sealed class PasswordStore
    {
        private readonly string directory;
        private readonly Action<string> warn;

        internal PasswordStore(string directory, Action<string> warn)
        {
            this.directory = directory;
            this.warn = warn;
        }

        internal string Read(string server)
        {
            try
            {
                byte[] key = KeyFor(server);
                byte[] encrypted = File.ReadAllBytes(PathFor(key));
                byte[] password = ProtectedData.Unprotect(encrypted, key, DataProtectionScope.CurrentUser);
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

        internal void Save(string server, string password)
        {
            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                byte[] key = KeyFor(server);
                byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(password), key,
                    DataProtectionScope.CurrentUser);
                string path = PathFor(key);
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(temporary, encrypted);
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
                DeleteFile(temporary);
            }
        }

        internal bool Forget(string server)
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
            Path.Combine(directory, BitConverter.ToString(key).Replace("-", "") + ".bin");

        private static bool IsStorageError(Exception error) =>
            error is IOException || error is UnauthorizedAccessException || error is CryptographicException
            || error is PlatformNotSupportedException || error is DllNotFoundException
            || error is EntryPointNotFoundException;
    }
}
