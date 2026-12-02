using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace RememberPassword
{
    internal sealed class LinuxKeyring : IPasswordStore
    {
        private const int TimeoutMilliseconds = 500;
        private const string AttributeName = "fr.romaindurand.rememberpassword";
        private const string Secret = "libsecret-1.so.0";
        private const string Glib = "libglib-2.0.so.0";
        private const string Gio = "libgio-2.0.so.0";
        private const string GObject = "libgobject-2.0.so.0";
        private readonly Action<string> warn;

        internal LinuxKeyring(Action<string> warn)
        {
            this.warn = warn;
        }

        public bool IsPlaintext => false;

        internal bool TryRead(string server, out string password)
        {
            password = null;
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS")))
                return false;

            var result = Run(cancellable => WithAttributes(server, attributes =>
            {
                IntPtr value = secret_password_lookupv_sync(IntPtr.Zero, attributes, cancellable, out IntPtr error);
                try
                {
                    if (IsMissingService(error))
                        return new Lookup(false, null);

                    if (error != IntPtr.Zero)
                        warn("Couldn't read the password from the Linux keyring.");

                    return new Lookup(true, Marshal.PtrToStringAnsi(value));
                }
                finally
                {
                    if (error != IntPtr.Zero)
                        g_error_free(error);
                    if (value != IntPtr.Zero)
                        secret_password_free(value);
                }
            }), unavailable: new Lookup(false, null), timedOut: new Lookup(true, null));

            password = result.Password;
            return result.Available;
        }

        public string Read(string server)
        {
            TryRead(server, out string password);
            return password;
        }

        public void Save(string server, string password)
        {
            bool saved = Run(cancellable => WithAttributes(server, attributes =>
            {
                int result = secret_password_storev_sync(IntPtr.Zero, attributes, IntPtr.Zero,
                    "Valheim server password", password, cancellable, out IntPtr error);
                if (error != IntPtr.Zero)
                    g_error_free(error);
                return result != 0;
            }), unavailable: false, timedOut: false);

            if (!saved)
                warn("Couldn't save the password to the Linux keyring.");
        }

        public bool Forget(string server)
        {
            bool removed = Run(cancellable => WithAttributes(server, attributes =>
            {
                int result = secret_password_clearv_sync(IntPtr.Zero, attributes, cancellable, out IntPtr error);
                if (error != IntPtr.Zero)
                    g_error_free(error);
                return result != 0;
            }), unavailable: false, timedOut: false);

            if (!removed)
                warn("Couldn't remove the password from the Linux keyring.");

            return removed;
        }

        private readonly struct Lookup
        {
            internal readonly bool Available;
            internal readonly string Password;

            internal Lookup(bool available, string password)
            {
                Available = available;
                Password = password;
            }
        }

        private static bool IsMissingService(IntPtr error)
        {
            if (error == IntPtr.Zero)
                return false;

            IntPtr name = g_dbus_error_get_remote_error(error);
            try
            {
                string remote = Marshal.PtrToStringAnsi(name);
                return remote == "org.freedesktop.DBus.Error.ServiceUnknown"
                    || remote == "org.freedesktop.DBus.Error.NameHasNoOwner";
            }
            finally
            {
                g_free(name);
            }
        }

        // libsecret can wait for an unlock dialog. Bound that wait without treating a timeout as a missing service.
        private T Run<T>(Func<IntPtr, T> operation, T unavailable, T timedOut)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                CancellationToken token = cancellation.Token;
                Task<T> task = Task.Run(() =>
                {
                    try
                    {
                        IntPtr cancellable = g_cancellable_new();
                        try
                        {
                            using (token.Register(() => g_cancellable_cancel(cancellable)))
                                return operation(cancellable);
                        }
                        finally
                        {
                            g_object_unref(cancellable);
                        }
                    }
                    catch (Exception error) when (error is DllNotFoundException || error is EntryPointNotFoundException)
                    {
                        return unavailable;
                    }
                });

                if (task.Wait(TimeoutMilliseconds))
                    return task.GetAwaiter().GetResult();

                cancellation.Cancel();
                return timedOut;
            }
        }

        private static T WithAttributes<T>(string server, Func<IntPtr, T> operation)
        {
            IntPtr attributes = g_hash_table_new(IntPtr.Zero, IntPtr.Zero);
            IntPtr key = Marshal.StringToHGlobalAnsi(AttributeName);
            IntPtr value = Marshal.StringToHGlobalAnsi(server);
            try
            {
                g_hash_table_insert(attributes, key, value);
                return operation(attributes);
            }
            finally
            {
                g_hash_table_unref(attributes);
                Marshal.FreeHGlobal(value);
                Marshal.FreeHGlobal(key);
            }
        }

        [DllImport(Secret)]
        private static extern IntPtr secret_password_lookupv_sync(IntPtr schema, IntPtr attributes,
            IntPtr cancellable, out IntPtr error);

        [DllImport(Secret, CharSet = CharSet.Ansi)]
        private static extern int secret_password_storev_sync(IntPtr schema, IntPtr attributes, IntPtr collection,
            string label, string password, IntPtr cancellable, out IntPtr error);

        [DllImport(Secret)]
        private static extern int secret_password_clearv_sync(IntPtr schema, IntPtr attributes,
            IntPtr cancellable, out IntPtr error);

        [DllImport(Secret)]
        private static extern void secret_password_free(IntPtr password);

        [DllImport(Glib)]
        private static extern IntPtr g_hash_table_new(IntPtr hash, IntPtr equal);

        [DllImport(Glib)]
        private static extern int g_hash_table_insert(IntPtr table, IntPtr key, IntPtr value);

        [DllImport(Glib)]
        private static extern void g_hash_table_unref(IntPtr table);

        [DllImport(Glib)]
        private static extern void g_error_free(IntPtr error);

        [DllImport(Glib)]
        private static extern void g_free(IntPtr memory);

        [DllImport(Gio)]
        private static extern IntPtr g_dbus_error_get_remote_error(IntPtr error);

        [DllImport(Gio)]
        private static extern IntPtr g_cancellable_new();

        [DllImport(Gio)]
        private static extern void g_cancellable_cancel(IntPtr cancellable);

        [DllImport(GObject)]
        private static extern void g_object_unref(IntPtr instance);
    }
}
