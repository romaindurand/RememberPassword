namespace RememberPassword
{
    internal sealed class PasswordAttempt
    {
        private readonly string savedPassword;
        private bool submittedSavedPassword;

        internal PasswordAttempt(string savedPassword)
        {
            this.savedPassword = savedPassword;
        }

        internal bool HasSavedPassword => !string.IsNullOrEmpty(savedPassword);
        internal string PasswordToSave { get; private set; }

        internal string Submit(string password, bool remember)
        {
            if (HasSavedPassword && !submittedSavedPassword && string.IsNullOrEmpty(password))
            {
                submittedSavedPassword = true;
                return savedPassword;
            }

            if (remember && !string.IsNullOrEmpty(password))
                PasswordToSave = password;

            return password;
        }

        internal string RejectedPassword(bool incorrectPassword) =>
            incorrectPassword && submittedSavedPassword ? savedPassword : null;
    }
}
