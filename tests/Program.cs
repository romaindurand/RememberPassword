using System;
using System.IO;
using System.Linq;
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

var world = new ResumeSelection("équipage | local", 17, ResumeKind.World, "monde | brume", worldId: 965);
var restoredWorld = ResumeSelection.Decode(world.Encode());
Check(restoredWorld.MatchesProfile("équipage | local", 17), "Continue must round-trip the exact character.");
Check(!restoredWorld.MatchesProfile("équipage | local", 18), "A replacement character with the same filename must not be used.");
Check(restoredWorld.MatchesWorld("monde | brume", 965), "Continue must round-trip a local world.");
Check(!restoredWorld.MatchesWorld("monde | brume", 966), "A replacement world with the same name must not be used.");

var dedicated = ResumeSelection.Decode(new ResumeSelection("character", 17, ResumeKind.Dedicated, "2001:db8::1", port: 2457).Encode());
Check(dedicated.Kind == ResumeKind.Dedicated && dedicated.Target == "2001:db8::1" && dedicated.Port == 2457,
    "Continue must preserve the dedicated endpoint and port.");
var steam = ResumeSelection.Decode(new ResumeSelection("character", 17, ResumeKind.Steam, "76561198000000000").Encode());
Check(steam.Kind == ResumeKind.Steam && steam.Target == "76561198000000000", "Continue must preserve a Steam server ID.");
var crossplay = ResumeSelection.Decode(new ResumeSelection("character", 17, ResumeKind.Crossplay, "playfab-id", owner: "Steam_123").Encode());
Check(crossplay.Kind == ResumeKind.Crossplay && crossplay.Target == "playfab-id" && crossplay.Owner == "Steam_123",
    "Continue must preserve the crossplay host ID and owner.");
Check(ResumeSelection.Decode("") == null && ResumeSelection.Decode("incorrect") == null,
    "Missing or malformed history must leave Continue unavailable.");
Check(ResumeSelection.Decode(new ResumeSelection("character", 17, ResumeKind.Dedicated, "server.example").Encode()) == null,
    "An incomplete dedicated endpoint must not be launched.");
Console.WriteLine("9 Continue history checks passed.");

if (OperatingSystem.IsLinux())
{
    string root = Path.Combine(Path.GetTempPath(), "rememberpassword-test-" + Guid.NewGuid().ToString("N"));
    var fileStore = new PasswordStore(root, warning => throw new Exception(warning));
    try
    {
        const string server = "address:[example.test]:2456";
        const string password = "mot-de-passe-é";
        Check(fileStore.IsPlaintext, "The fallback checkbox must disclose plain-text storage.");
        Check(fileStore.Read(server) == null, "A new fallback store must be empty.");
        fileStore.Save(server, password);
        string file = Directory.GetFiles(root).Single();
        Check(File.GetUnixFileMode(root) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute),
            "The fallback directory must only be accessible to its owner.");
        Check(File.GetUnixFileMode(file) == (UnixFileMode.UserRead | UnixFileMode.UserWrite),
            "The fallback file must only be readable and writable by its owner.");
        Check(File.ReadAllText(file) == password && fileStore.Read(server) == password,
            "The fallback must round-trip a non-ASCII password.");
        Check(fileStore.Read("address:[another.test]:2456") == null, "The fallback must isolate servers.");
        fileStore.Save(server, "replacement");
        Check(fileStore.Read(server) == "replacement" && Directory.GetFiles(root).Length == 1
            && File.GetUnixFileMode(file) == (UnixFileMode.UserRead | UnixFileMode.UserWrite),
            "Replacing a fallback password must leave a single updated file with private permissions.");
        Check(fileStore.Forget(server) && fileStore.Read(server) == null,
            "Rejecting a fallback password must let the mod remove it.");
        Console.WriteLine("8 Linux fallback storage checks passed.");
    }
    finally
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }
}
