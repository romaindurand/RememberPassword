namespace RememberPassword
{
    internal interface IPasswordStore
    {
        bool IsPlaintext { get; }
        string Read(string server);
        void Save(string server, string password);
        bool Forget(string server);
    }
}
