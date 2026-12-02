using System;
using RememberPassword;

string Key(string playFab = null, ulong steam = 0, string host = null, int port = 0) =>
    ServerIdentity.FromConnection(playFab, steam, host, port);

void Check(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

Check(Key() == null, "A connection without a target must not access the password store.");
Check(Key(host: "server.example", port: 0) == null, "A direct address must have a valid port.");
Check(Key(host: "server.example", port: 2456) == Key(host: "SERVER.EXAMPLE", port: 2456),
    "DNS case must not split one server into two keys.");
Check(Key(host: "[2001:0db8::1]", port: 2456) == Key(host: "2001:db8::1", port: 2456),
    "Equivalent IPv6 addresses should share a key.");
Check(Key(host: "::ffff:192.0.2.1", port: 2456) == Key(host: "192.0.2.1", port: 2456),
    "IPv4-mapped addresses must use the same key as the IPv4 address.");
Check(Key(host: "server.example", port: 2456) != Key(host: "server.example", port: 2457),
    "Servers sharing a host must keep separate credentials.");
Check(Key(host: "alpha.example", port: 2456) != Key(host: "beta.example", port: 2456),
    "Different hosts must keep separate credentials.");
Check(Key(steam: 42) != Key(playFab: "42"), "Different backends must keep separate credentials.");
Check(Key(steam: 42) != Key(steam: 43), "Steam accounts must keep separate credentials.");
Check(Key(playFab: "alpha") != Key(playFab: "beta"), "Crossplay hosts must keep separate credentials.");

Console.WriteLine("10 server identity checks passed.");

var automatic = new PasswordAttempt("saved");
Check(automatic.HasSavedPassword, "A stored password should skip the prompt.");
Check(automatic.RejectedPassword(true) == null, "A rejected connection must not forget a password it never used.");
Check(automatic.Submit("", false) == "saved", "The handshake must submit the stored password.");
Check(automatic.Submit("", false) == "", "Only the handshake's first submission should use the stored password.");
Check(automatic.RejectedPassword(false) == null, "Connection failures other than wrong passwords must keep the password.");
Check(automatic.RejectedPassword(true) == "saved", "The server's wrong-password response must forget the submitted password.");
Check(automatic.PasswordToSave == null, "An automatic join must not rewrite the saved password.");

var manual = new PasswordAttempt(null);
Check(!manual.HasSavedPassword, "A server without a saved password must still show the prompt.");
Check(manual.Submit("typed", false) == "typed" && manual.PasswordToSave == null,
    "A manual password must be submitted without saving when the checkbox is off.");
Check(manual.Submit("typed", true) == "typed" && manual.PasswordToSave == "typed",
    "An opted-in manual password must be submitted and made available to save on acceptance.");
Check(manual.RejectedPassword(true) == null, "A wrong manual password must not delete an existing credential.");

Console.WriteLine("11 password submission checks passed.");
