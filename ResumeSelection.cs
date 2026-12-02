using System;
using System.Globalization;
using System.IO;

namespace RememberPassword
{
    internal enum ResumeKind : byte
    {
        World = 1,
        Steam,
        Crossplay,
        Dedicated
    }

    internal sealed class ResumeSelection
    {
        private const byte FormatVersion = 1;

        internal readonly string ProfileFile;
        internal readonly long PlayerId;
        internal readonly ResumeKind Kind;
        internal readonly string Target;
        internal readonly long WorldId;
        internal readonly ushort Port;
        internal readonly string Owner;

        internal ResumeSelection(string profileFile, long playerId, ResumeKind kind, string target,
            long worldId = 0, ushort port = 0, string owner = "")
        {
            ProfileFile = profileFile;
            PlayerId = playerId;
            Kind = kind;
            Target = target;
            WorldId = worldId;
            Port = port;
            Owner = owner;
        }

        internal bool MatchesProfile(string filename, long playerId) =>
            filename == ProfileFile && playerId == PlayerId;

        internal bool MatchesWorld(string filename, long worldId) =>
            Kind == ResumeKind.World && filename == Target && worldId == WorldId;

        internal bool TryGetSteamId(out ulong id) =>
            ulong.TryParse(Target, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id != 0;

        internal string Encode()
        {
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(FormatVersion);
                writer.Write(ProfileFile);
                writer.Write(PlayerId);
                writer.Write((byte)Kind);
                writer.Write(Target);
                writer.Write(WorldId);
                writer.Write(Port);
                writer.Write(Owner);
                return Convert.ToBase64String(bytes.ToArray());
            }
        }

        internal static ResumeSelection Decode(string encoded)
        {
            if (string.IsNullOrEmpty(encoded) || encoded.Length > 8192)
                return null;

            try
            {
                using (var bytes = new MemoryStream(Convert.FromBase64String(encoded)))
                using (var reader = new BinaryReader(bytes))
                {
                    if (reader.ReadByte() != FormatVersion)
                        return null;

                    var selection = new ResumeSelection(reader.ReadString(), reader.ReadInt64(),
                        (ResumeKind)reader.ReadByte(), reader.ReadString(), reader.ReadInt64(),
                        reader.ReadUInt16(), reader.ReadString());
                    return bytes.Position == bytes.Length && selection.IsValid() ? selection : null;
                }
            }
            catch (Exception error) when (error is IOException || error is FormatException)
            {
                return null;
            }
        }

        private bool IsValid()
        {
            if (string.IsNullOrWhiteSpace(ProfileFile) || string.IsNullOrWhiteSpace(Target))
                return false;

            switch (Kind)
            {
                case ResumeKind.World:
                    return WorldId != 0;
                case ResumeKind.Steam:
                    return TryGetSteamId(out _);
                case ResumeKind.Crossplay:
                    return true;
                case ResumeKind.Dedicated:
                    return Port != 0;
                default:
                    return false;
            }
        }
    }
}
